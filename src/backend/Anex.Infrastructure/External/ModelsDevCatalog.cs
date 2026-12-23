// Copyright (c) 2026 Anex contributors
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
// Modified for models.dev supplier and model selection (2026-12-22).
// Modified to ignore unconfigured synced catalog rows (2026-12-23).

using System.Collections.Concurrent;
using System.Text.Json;
using Anex.Application.Catalog;
using Anex.Application.Common;
using Anex.Contracts.Catalog;
using Anex.Contracts.Common;
using Anex.Domain;
using Anex.Domain.Catalog;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ApplicationException = Anex.Application.Common.ApplicationException;
using ContractsModelProtocol = Anex.Contracts.Catalog.ModelProtocol;
using EntityStatus = Anex.Domain.EntityStatus;
using ModelCapabilities = Anex.Domain.Catalog.ModelCapabilities;
using ModelProtocol = Anex.Domain.ModelProtocol;

namespace Anex.Infrastructure.External;

public sealed class ModelsDevCatalog(IUnitOfWork unitOfWork, IHttpClientFactory clients,
    IConfiguration configuration, IApplicationClock clock, ILogger logger) : IModelsDevCatalog
{
    private static readonly IReadOnlyDictionary<string, string> KnownEndpoints = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["@ai-sdk/openai"] = "https://api.openai.com/v1",
        ["@ai-sdk/anthropic"] = "https://api.anthropic.com",
        ["@ai-sdk/google"] = "https://generativelanguage.googleapis.com/v1beta/openai",
        ["@ai-sdk/perplexity"] = "https://api.perplexity.ai",
        ["@ai-sdk/groq"] = "https://api.groq.com/openai/v1",
        ["@ai-sdk/cerebras"] = "https://api.cerebras.ai/v1",
        ["@ai-sdk/deepinfra"] = "https://api.deepinfra.com/v1",
        ["@ai-sdk/togetherai"] = "https://api.together.xyz/v1",
        ["@ai-sdk/mistral"] = "https://api.mistral.ai/v1",
        ["@ai-sdk/xai"] = "https://api.x.ai/v1",
        ["@ai-sdk/cohere"] = "https://api.cohere.com/v1",
        ["venice-ai-sdk-provider"] = "https://api.venice.ai/api/v1",
        ["@ai-sdk/gateway"] = "https://ai-gateway.vercel.sh/v1",
    };

    private sealed record PreviewSnapshot(JsonElement Document, HashSet<string>? SupplierNames);
    private sealed record CatalogModelEntry(JsonProperty Supplier, JsonElement Model, ModelsDevModelPreview Preview);

    private readonly ConcurrentDictionary<string, PreviewSnapshot> _previews = new();

    public async Task<ModelsDevImportPreview> PreviewAsync(ModelsDevImportPreviewRequest request,
        CancellationToken cancellationToken = default)
    {
        var document = await FetchAsync(request.SourceUrl, cancellationToken);
        var selected = SelectSuppliers(document.RootElement, request.SupplierNames).ToArray();
        var supported = selected.Where(supplier => ResolveEndpoint(supplier.Value) is not null).ToArray();
        var existingSuppliers = unitOfWork.Repository<Supplier>().Query(supplier => supplier.Credentials, supplier => supplier.Models)
            .ToArray()
            .Where(supplier => supplier.Credentials.Count > 0 || supplier.Models.Any(model => model.ConfigurationSource != "ModelsDev"))
            .Select(supplier => new { supplier.Id, supplier.Name }).ToArray()
            .GroupBy(supplier => supplier.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key!, group => group.First().Id, StringComparer.OrdinalIgnoreCase);
        var existingModels = ExistingModelKeys();
        var supplierPreviews = supported.Select(supplier =>
        {
            var endpoint = ResolveEndpoint(supplier.Value)!;
            var displayName = ReadString(supplier.Value, "name") ?? supplier.Name;
            return new ModelsDevSupplierPreview(supplier.Name, displayName, endpoint,
                ReadString(supplier.Value, "doc"), EnumerateModels(supplier).Count(),
                existingSuppliers.ContainsKey(displayName),
                existingSuppliers.ContainsKey(displayName) ? existingSuppliers[displayName].ToString() : null);
        })
        .OrderBy(supplier => supplier.AlreadyConfigured ? 1 : 0)
        .ThenBy(supplier => supplier.Name, StringComparer.OrdinalIgnoreCase)
        .ToArray();
        var search = request.ModelSearch?.Trim();
        var modelEntries = supported.SelectMany(supplier => EnumerateModels(supplier).Select(model =>
        {
            var displayName = ReadString(supplier.Value, "name") ?? supplier.Name;
            var supplierId = existingSuppliers.GetValueOrDefault(displayName);
            var preview = BuildModelPreview(supplier.Value, model.Id, model.Model, supplierId, existingModels);
            return new CatalogModelEntry(supplier, model.Model, preview);
        }))
        .Where(entry => string.IsNullOrWhiteSpace(search) ||
            entry.Preview.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
            entry.Preview.Id.Contains(search, StringComparison.OrdinalIgnoreCase) ||
            entry.Preview.Description?.Contains(search, StringComparison.OrdinalIgnoreCase) == true)
        .OrderBy(entry => entry.Preview.Id, StringComparer.OrdinalIgnoreCase)
        .ToArray();
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        var excluded = selected.Length - supported.Length;
        var warnings = new List<string>
        {
            "Custom endpoint, credential, mapping, price, and status overrides are preserved."
        };
        if (excluded > 0)
        {
            warnings.Add($"{excluded} providers without a supported API endpoint were omitted. Add them as custom suppliers.");
        }

        var preview = new ModelsDevImportPreview(Guid.NewGuid().ToString(),
            supplierPreviews.Count(supplier => !supplier.AlreadyConfigured),
            modelEntries.Count(entry => !entry.Preview.AlreadyConfigured), 0, warnings,
            supplierPreviews, modelEntries.Skip((page - 1) * pageSize).Take(pageSize).Select(entry => entry.Preview).ToArray(),
            modelEntries.Length);
        _previews[preview.PreviewId] = new PreviewSnapshot(document.RootElement.Clone(),
            request.SupplierNames is { Count: > 0 } ? request.SupplierNames.ToHashSet(StringComparer.OrdinalIgnoreCase) : null);
        logger.LogInformation("Prepared models.dev import preview {PreviewId}: {Suppliers} suppliers, {Models} models",
            preview.PreviewId, supplierPreviews.Length, modelEntries.Length);
        return preview;
    }

    public async Task<OperationResponse> ImportAsync(ModelsDevImportRequest request, CancellationToken cancellationToken = default)
    {
        if (!_previews.TryGetValue(request.PreviewId, out var snapshot))
        {
            throw new ApplicationException(404, "preview-not-found", "The import preview has expired or does not exist.");
        }

        var supplierFilter = request.SupplierNames is { Count: > 0 }
            ? request.SupplierNames.ToHashSet(StringComparer.OrdinalIgnoreCase)
            : snapshot.SupplierNames;
        var modelFilter = request.ModelIds is { Count: > 0 }
            ? request.ModelIds.ToHashSet(StringComparer.OrdinalIgnoreCase)
            : null;
        var suppliers = unitOfWork.Repository<Supplier>().Query().ToArray();
        var suppliersByName = suppliers.GroupBy(supplier => supplier.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key!, group => group.First(), StringComparer.OrdinalIgnoreCase);
        var existingModels = ExistingModelKeys();
        var created = 0;
        foreach (var supplierProperty in snapshot.Document.EnumerateObject())
        {
            if ((supplierFilter is not null && !supplierFilter.Contains(supplierProperty.Name)) ||
                ResolveEndpoint(supplierProperty.Value) is not { } endpoint)
            {
                continue;
            }

            var displayName = ReadString(supplierProperty.Value, "name") ?? supplierProperty.Name;
            if (!suppliersByName.TryGetValue(displayName, out var supplier))
            {
                supplier = new Supplier(Guid.NewGuid(), displayName, ResolveSupplierProtocol(supplierProperty.Value),
                    new Uri(endpoint), "BearerToken");
                await unitOfWork.Repository<Supplier>().AddAsync(supplier);
                suppliersByName[displayName] = supplier;
                created++;
            }

            foreach (var model in EnumerateModels(supplierProperty))
            {
                var selectionId = $"{supplierProperty.Name}/{model.Id}";
                if ((modelFilter is not null && !modelFilter.Contains(selectionId)) ||
                    existingModels.Contains($"{supplier.Id}:{model.Id}"))
                {
                    continue;
                }

                var definition = CreateModel(supplierProperty.Value, supplier.Id, model.Id, model.Model);
                await unitOfWork.Repository<ModelDefinition>().AddAsync(definition);
                existingModels.Add($"{supplier.Id}:{model.Id}");
                created++;
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        _previews.TryRemove(request.PreviewId, out _);
        return new OperationResponse(request.PreviewId, "Completed", $"Imported {created} catalog entries without replacing custom overrides.");
    }

    private ModelsDevModelPreview BuildModelPreview(JsonElement supplier, string modelId,
        JsonElement model, Guid? existingSupplierId, HashSet<string> existingModels)
    {
        var protocol = ResolveModelProtocol(supplier, modelId);
        var capabilities = ResolveCapabilities(model, protocol);
        var cost = model.TryGetProperty("cost", out var costElement) ? costElement : default;
        return new ModelsDevModelPreview(modelId, ReadString(model, "name") ?? modelId, ReadString(model, "description"),
            (ContractsModelProtocol)protocol, ReadModelInt(model, 8192, "context"), ReadModelInt(model, 4096, "output"),
            ReadDecimal(cost, 0, "input"), ReadDecimal(cost, 0, "output"),
            ReadString(cost, "currency") ?? "USD", CapabilityNames(capabilities),
            ReadString(model, "status") ?? "active",
            existingSupplierId is not null && existingModels.Contains($"{existingSupplierId}:{modelId}"),
            protocol is ModelProtocol.OpenAiCompletions or ModelProtocol.OpenAiResponses or ModelProtocol.AnthropicMessages);
    }

    private ModelDefinition CreateModel(JsonElement supplier, Guid supplierId, string modelId, JsonElement model)
    {
        var protocol = ResolveModelProtocol(supplier, modelId);
        var definition = new ModelDefinition(Guid.NewGuid(), modelId, ReadString(model, "name") ?? modelId, supplierId,
            protocol, modelId, ResolveCapabilities(model, protocol), ReadModelInt(model, 8192, "context"),
            ReadModelInt(model, 4096, "output"));
        definition.SetConfigurationSource("ModelsDev");
        if (ReadString(model, "status")?.Equals("deprecated", StringComparison.OrdinalIgnoreCase) == true)
        {
            definition.SetStatus(EntityStatus.Disabled, clock.UtcNow);
        }

        if (model.TryGetProperty("cost", out var cost))
        {
            definition.AddPrice(ReadDecimal(cost, 0, "input"),
                ReadDecimal(cost, 0, "output"), ReadString(cost, "currency") ?? "USD", clock.UtcNow);
        }

        return definition;
    }

    private HashSet<string> ExistingModelKeys() => unitOfWork.Repository<ModelDefinition>().Query()
        .Where(model => model.ConfigurationSource != "ModelsDev" || model.IsCustomOverride)
        .Select(model => new { model.SupplierId, model.Code }).ToArray()
        .Select(model => $"{model.SupplierId}:{model.Code}").ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static IEnumerable<JsonProperty> SelectSuppliers(JsonElement document, IReadOnlyCollection<string>? supplierNames)
    {
        var selected = supplierNames is { Count: > 0 }
            ? supplierNames.ToHashSet(StringComparer.OrdinalIgnoreCase)
            : null;
        return document.EnumerateObject().Where(supplier => selected is null || selected.Contains(supplier.Name));
    }

    private static IEnumerable<(string Id, JsonElement Model)> EnumerateModels(JsonProperty supplier)
    {
        if (!supplier.Value.TryGetProperty("models", out var models) || models.ValueKind != JsonValueKind.Object)
        {
            yield break;
        }

        foreach (var model in models.EnumerateObject())
        {
            yield return (model.Name, model.Value);
        }
    }

    private static ModelProtocol ResolveSupplierProtocol(JsonElement supplier) =>
        ReadString(supplier, "npm") is { } sdk && sdk.Contains("anthropic", StringComparison.OrdinalIgnoreCase)
            ? ModelProtocol.AnthropicMessages
            : ModelProtocol.OpenAiCompletions;

    private static ModelProtocol ResolveModelProtocol(JsonElement supplier, string modelId)
    {
        if (modelId.Contains("embed", StringComparison.OrdinalIgnoreCase)) return ModelProtocol.Embeddings;
        if (modelId.Contains("rerank", StringComparison.OrdinalIgnoreCase)) return ModelProtocol.Rerank;
        return ResolveSupplierProtocol(supplier);
    }

    private static ModelCapabilities ResolveCapabilities(JsonElement model, ModelProtocol protocol)
    {
        var capabilities = protocol == ModelProtocol.Embeddings
            ? ModelCapabilities.Embedding | ModelCapabilities.Streaming
            : protocol == ModelProtocol.Rerank
                ? ModelCapabilities.Rerank
                : ModelCapabilities.Text | ModelCapabilities.Streaming;
        if (model.TryGetProperty("tool_call", out var toolCall) && toolCall.ValueKind == JsonValueKind.True)
            capabilities |= ModelCapabilities.ToolCalling;
        if (model.TryGetProperty("structured_output", out var structured) && structured.ValueKind == JsonValueKind.True)
            capabilities |= ModelCapabilities.StructuredOutput;
        if (model.TryGetProperty("modalities", out var modalities) &&
            modalities.TryGetProperty("input", out var input) && input.ValueKind == JsonValueKind.Array &&
            input.EnumerateArray().Any(value => value.GetString() == "image"))
            capabilities |= ModelCapabilities.Multimodal;
        return capabilities;
    }

    private static IReadOnlyList<string> CapabilityNames(ModelCapabilities capabilities)
    {
        var names = new List<string>();
        if (capabilities.HasFlag(ModelCapabilities.Text)) names.Add("text");
        if (capabilities.HasFlag(ModelCapabilities.Multimodal)) names.Add("vision");
        if (capabilities.HasFlag(ModelCapabilities.ToolCalling)) names.Add("tools");
        if (capabilities.HasFlag(ModelCapabilities.StructuredOutput)) names.Add("structured-output");
        if (capabilities.HasFlag(ModelCapabilities.Embedding)) names.Add("embedding");
        if (capabilities.HasFlag(ModelCapabilities.Rerank)) names.Add("rerank");
        return names;
    }

    private static string? ResolveEndpoint(JsonElement supplier)
    {
        var endpoint = ReadString(supplier, "api");
        if (endpoint is null && ReadString(supplier, "npm") is { } sdk && KnownEndpoints.TryGetValue(sdk, out var known))
        {
            endpoint = known;
        }

        return Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" ? uri.ToString() : null;
    }

    private async Task<JsonDocument> FetchAsync(string? sourceUrl, CancellationToken cancellationToken)
    {
        var url = sourceUrl ?? configuration["ModelsDev:SourceUrl"] ?? "https://models.dev/api.json";
        using var response = await clients.CreateClient("models-dev").GetAsync(url, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new ApplicationException(503, "models-dev-unavailable", "The models.dev catalog is unavailable.");
        }

        var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
    }

    private static string? ReadString(JsonElement element, params string[] names)
    {
        if (element.ValueKind != JsonValueKind.Object) return null;
        foreach (var name in names)
        {
            if (element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
            {
                return value.GetString();
            }
        }

        return null;
    }

    private static int ReadModelInt(JsonElement model, int fallback, string limitName)
    {
        if (model.TryGetProperty("limit", out var limit) && limit.ValueKind == JsonValueKind.Object &&
            limit.TryGetProperty(limitName, out var value) && value.TryGetInt32(out var number) && number > 0)
        {
            return number;
        }

        return fallback;
    }

    private static decimal ReadDecimal(JsonElement element, decimal fallback, params string[] names)
    {
        if (element.ValueKind != JsonValueKind.Object) return fallback;
        foreach (var name in names)
        {
            if (element.TryGetProperty(name, out var value) && value.TryGetDecimal(out var number))
            {
                return number;
            }
        }

        return fallback;
    }
}

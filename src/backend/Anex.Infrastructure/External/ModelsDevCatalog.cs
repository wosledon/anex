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
using ModelCapabilities = Anex.Domain.Catalog.ModelCapabilities;
using ModelProtocol = Anex.Domain.ModelProtocol;

namespace Anex.Infrastructure.External;

public sealed class ModelsDevCatalog(IUnitOfWork unitOfWork, IHttpClientFactory clients,
    IConfiguration configuration, IApplicationClock clock, ILogger logger) : IModelsDevCatalog
{
    private readonly ConcurrentDictionary<string, JsonElement> _previews = new();

    public async Task<ModelsDevImportPreview> PreviewAsync(string? sourceUrl, IReadOnlyCollection<string>? supplierNames,
        CancellationToken cancellationToken = default)
    {
        var document = await FetchAsync(sourceUrl, cancellationToken);
        var selected = supplierNames is null || supplierNames.Count == 0
            ? document.RootElement.EnumerateObject().ToArray()
            : document.RootElement.EnumerateObject().Where(p => supplierNames.Contains(p.Name, StringComparer.OrdinalIgnoreCase)).ToArray();
        var newSuppliers = selected.Count(p => !unitOfWork.Repository<Supplier>().Query().Any(s => s.Name == p.Name));
        var newModels = selected.Sum(p => CountNewModels(p.Value));
        var preview = new ModelsDevImportPreview(Guid.NewGuid().ToString(), newSuppliers, newModels, 0,
            ["Custom endpoint, credential, mapping, price, and status overrides are preserved."]);
        _previews[preview.PreviewId] = document.RootElement.Clone();
        logger.LogInformation("Prepared models.dev import preview {PreviewId}: {Suppliers} suppliers, {Models} models",
            preview.PreviewId, newSuppliers, newModels);
        return preview;
    }

    public async Task<OperationResponse> ImportAsync(ModelsDevImportRequest request, CancellationToken cancellationToken = default)
    {
        if (!_previews.TryGetValue(request.PreviewId, out var document))
        {
            throw new ApplicationException(404, "preview-not-found", "The import preview has expired or does not exist.");
        }

        var created = 0;
        foreach (var supplierProperty in document.EnumerateObject())
        {
            var supplier = unitOfWork.Repository<Supplier>().Query().FirstOrDefault(s => s.Name == supplierProperty.Name);
            if (supplier is null)
            {
                var endpoint = ReadString(supplierProperty.Value, "api", "endpoint") ?? "https://example.invalid/v1";
                if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri))
                {
                    continue;
                }

                supplier = new Supplier(Guid.NewGuid(), supplierProperty.Name, ModelProtocol.OpenAiCompletions,
                    uri, "BearerToken");
                await unitOfWork.Repository<Supplier>().AddAsync(supplier);
                created++;
            }

            if (!supplierProperty.Value.TryGetProperty("models", out var models) || models.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            foreach (var modelProperty in models.EnumerateObject())
            {
                if (unitOfWork.Repository<ModelDefinition>().Query().Any(m => m.Code == modelProperty.Name && m.SupplierId == supplier.Id))
                {
                    continue;
                }

                var model = new ModelDefinition(Guid.NewGuid(), modelProperty.Name, modelProperty.Name, supplier.Id,
                    ModelProtocol.OpenAiCompletions, modelProperty.Name, ModelCapabilities.Text | ModelCapabilities.Streaming,
                    ReadInt(modelProperty.Value, 8192, "context", "context_length"),
                    ReadInt(modelProperty.Value, 4096, "max_output", "max_tokens"));
                model.SetConfigurationSource("ModelsDev");
                if (modelProperty.Value.TryGetProperty("cost", out var cost))
                {
                    model.AddPrice(ReadDecimal(cost, 0, "input"), ReadDecimal(cost, 0, "output"),
                        ReadString(cost, "currency") ?? "USD", clock.UtcNow);
                }

                await unitOfWork.Repository<ModelDefinition>().AddAsync(model);
                created++;
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        _previews.TryRemove(request.PreviewId, out _);
        return new OperationResponse(request.PreviewId, "Completed", $"Imported {created} catalog entries without replacing custom overrides.");
    }

    private int CountNewModels(JsonElement supplier)
    {
        if (!supplier.TryGetProperty("models", out var models) || models.ValueKind != JsonValueKind.Object)
        {
            return 0;
        }

        return models.EnumerateObject().Count(p => !unitOfWork.Repository<ModelDefinition>().Query().Any(m => m.Code == p.Name));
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
        foreach (var name in names)
        {
            if (element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
            {
                return value.GetString();
            }
        }

        return null;
    }

    private static int ReadInt(JsonElement element, int fallback, params string[] names)
    {
        foreach (var name in names)
        {
            if (element.TryGetProperty(name, out var value) && value.TryGetInt32(out var number) && number > 0)
            {
                return number;
            }
        }

        return fallback;
    }

    private static decimal ReadDecimal(JsonElement element, decimal fallback, params string[] names)
    {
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

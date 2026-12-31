// Copyright 2026 Anex contributors
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
// http://www.apache.org/licenses/LICENSE-2.0
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
// Modified for buyer acceptance and live journey hardening (2026-12-22).
// Modified for models.dev supplier and model selection (2026-12-22).
// Modified to expose personal supplier policy readiness to route editors (2026-12-31).
// Modified to distinguish missing personal supplier prices from explicit zero prices (2026-12-31).

using System.Text.Json.Serialization;
using Anex.Contracts.Common;

namespace Anex.Contracts.Catalog;

public enum ModelProtocol
{
    OpenAiChatCompletions,
    OpenAiResponses,
    AnthropicMessages,
    Embeddings,
    Rerank
}

public enum SupplierAuthenticationMethod
{
    BearerToken,
    ApiKeyHeader,
    Mtls,
    SignedRequest,
    None
}

public enum ModelStatus
{
    Active,
    Inactive,
    Maintenance,
    Deprecated,
    Deleted
}

public sealed record SupplierSummary(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("protocol")] ModelProtocol Protocol,
    [property: JsonPropertyName("region")] string? Region,
    [property: JsonPropertyName("status")] EntityStatus Status,
    [property: JsonPropertyName("credentialCount")] int CredentialCount,
    [property: JsonPropertyName("modelCount")] int ModelCount,
    [property: JsonPropertyName("lastHealthCheckAt")] DateTimeOffset? LastHealthCheckAt = null,
    [property: JsonPropertyName("healthy")] bool? Healthy = null);

public sealed record SupplierDetail(
    [property: JsonPropertyName("supplier")] SupplierSummary Supplier,
    [property: JsonPropertyName("endpoint")] string Endpoint,
    [property: JsonPropertyName("authenticationMethod")] SupplierAuthenticationMethod AuthenticationMethod,
    [property: JsonPropertyName("credentialReferences")] IReadOnlyList<string> CredentialReferences,
    [property: JsonPropertyName("models")] IReadOnlyList<ModelSummary> Models,
    [property: JsonPropertyName("dataPolicy")] SupplierDataPolicy? DataPolicy = null,
    [property: JsonPropertyName("configurationSource")] string ConfigurationSource = "Custom",
    [property: JsonPropertyName("customOverrides")] IReadOnlyList<string>? CustomOverrides = null);

public sealed record CreateSupplierRequest(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("protocol")] ModelProtocol Protocol,
    [property: JsonPropertyName("endpoint")] string Endpoint,
    [property: JsonPropertyName("region")] string? Region,
    [property: JsonPropertyName("authenticationMethod")] SupplierAuthenticationMethod AuthenticationMethod,
    [property: JsonPropertyName("credentialReference")] string? CredentialReference = null,
    [property: JsonPropertyName("credentialSecret")] string? CredentialSecret = null,
    [property: JsonPropertyName("dataPolicy")] SupplierDataPolicy? DataPolicy = null);

public sealed record UpdateSupplierRequest(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("endpoint")] string Endpoint,
    [property: JsonPropertyName("region")] string? Region,
    [property: JsonPropertyName("authenticationMethod")] SupplierAuthenticationMethod AuthenticationMethod,
    [property: JsonPropertyName("status")] EntityStatus Status,
    [property: JsonPropertyName("dataPolicy")] SupplierDataPolicy? DataPolicy = null);

public sealed record SupplierCredentialSummary(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("endpoint")] string Endpoint,
    [property: JsonPropertyName("region")] string? Region,
    [property: JsonPropertyName("status")] EntityStatus Status,
    [property: JsonPropertyName("hasSecret")] bool HasSecret,
    [property: JsonPropertyName("lastRotatedAt")] DateTimeOffset? LastRotatedAt = null,
    [property: JsonPropertyName("lastUsedAt")] DateTimeOffset? LastUsedAt = null);

public sealed record CreateSupplierCredentialRequest(
    [property: JsonPropertyName("supplierId")] string SupplierId,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("endpoint")] string Endpoint,
    [property: JsonPropertyName("region")] string? Region,
    [property: JsonPropertyName("secret")] string? Secret = null,
    [property: JsonPropertyName("vaultReference")] string? VaultReference = null);

public sealed record ReplaceSupplierCredentialRequest(
    [property: JsonPropertyName("secret")] string? Secret = null,
    [property: JsonPropertyName("vaultReference")] string? VaultReference = null);

public sealed record SupplierHealthResponse(
    [property: JsonPropertyName("supplierId")] string SupplierId,
    [property: JsonPropertyName("healthy")] bool Healthy,
    [property: JsonPropertyName("checkedAt")] DateTimeOffset CheckedAt,
    [property: JsonPropertyName("latencyMilliseconds")] long? LatencyMilliseconds,
    [property: JsonPropertyName("errorRate")] decimal? ErrorRate,
    [property: JsonPropertyName("message")] string? Message = null);

public sealed record SupplierDataPolicy(
    [property: JsonPropertyName("trainsOnInputs")] bool TrainsOnInputs,
    [property: JsonPropertyName("retainsInputs")] bool RetainsInputs,
    [property: JsonPropertyName("retainsOutputs")] bool RetainsOutputs,
    [property: JsonPropertyName("zeroDataRetentionSupported")] bool ZeroDataRetentionSupported,
    [property: JsonPropertyName("retentionDays")] int? RetentionDays,
    [property: JsonPropertyName("complianceStatement")] string? ComplianceStatement);

public sealed record ModelCapabilities(
    [property: JsonPropertyName("text")] bool Text,
    [property: JsonPropertyName("multimodal")] bool Multimodal,
    [property: JsonPropertyName("toolCalling")] bool ToolCalling,
    [property: JsonPropertyName("structuredOutput")] bool StructuredOutput,
    [property: JsonPropertyName("embeddings")] bool Embeddings,
    [property: JsonPropertyName("rerank")] bool Rerank,
    [property: JsonPropertyName("audioInput")] bool AudioInput,
    [property: JsonPropertyName("audioOutput")] bool AudioOutput,
    [property: JsonPropertyName("imageInput")] bool ImageInput,
    [property: JsonPropertyName("imageOutput")] bool ImageOutput,
    [property: JsonPropertyName("promptCaching")] bool PromptCaching,
    [property: JsonPropertyName("contextWindow")] int ContextWindow,
    [property: JsonPropertyName("maxOutputTokens")] int MaxOutputTokens);

public sealed record ModelPrice(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("modelId")] string ModelId,
    [property: JsonPropertyName("inputPerMillionTokens")] decimal InputPerMillionTokens,
    [property: JsonPropertyName("outputPerMillionTokens")] decimal OutputPerMillionTokens,
    [property: JsonPropertyName("cachedInputPerMillionTokens")] decimal? CachedInputPerMillionTokens,
    [property: JsonPropertyName("currency")] string Currency,
    [property: JsonPropertyName("effectiveFrom")] DateTimeOffset EffectiveFrom,
    [property: JsonPropertyName("effectiveTo")] DateTimeOffset? EffectiveTo = null,
    [property: JsonPropertyName("exchangeRateToDefaultCurrency")] decimal? ExchangeRateToDefaultCurrency = null);

public sealed record ModelAlias(
    [property: JsonPropertyName("alias")] string Alias,
    [property: JsonPropertyName("version")] string? Version,
    [property: JsonPropertyName("status")] ModelStatus Status);

public sealed record ModelSummary(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("logicalName")] string LogicalName,
    [property: JsonPropertyName("upstreamModelId")] string UpstreamModelId,
    [property: JsonPropertyName("supplierId")] string SupplierId,
    [property: JsonPropertyName("protocol")] ModelProtocol Protocol,
    [property: JsonPropertyName("version")] string? Version,
    [property: JsonPropertyName("aliases")] IReadOnlyList<string> Aliases,
    [property: JsonPropertyName("capabilities")] ModelCapabilities Capabilities,
    [property: JsonPropertyName("status")] ModelStatus Status,
    [property: JsonPropertyName("successRate")] decimal? SuccessRate,
    [property: JsonPropertyName("averageLatencyMilliseconds")] decimal? AverageLatencyMilliseconds);

public sealed record ModelDetail(
    [property: JsonPropertyName("model")] ModelSummary Model,
    [property: JsonPropertyName("prices")] IReadOnlyList<ModelPrice> Prices,
    [property: JsonPropertyName("aliasDefinitions")] IReadOnlyList<ModelAlias> AliasDefinitions,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("configurationSource")] string ConfigurationSource,
    [property: JsonPropertyName("customOverrides")] IReadOnlyList<string> CustomOverrides);

public sealed record CreateModelRequest(
    [property: JsonPropertyName("supplierId")] string SupplierId,
    [property: JsonPropertyName("logicalName")] string LogicalName,
    [property: JsonPropertyName("upstreamModelId")] string UpstreamModelId,
    [property: JsonPropertyName("protocol")] ModelProtocol Protocol,
    [property: JsonPropertyName("version")] string? Version,
    [property: JsonPropertyName("aliases")] IReadOnlyList<string> Aliases,
    [property: JsonPropertyName("capabilities")] ModelCapabilities Capabilities,
    [property: JsonPropertyName("status")] ModelStatus Status,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("price")] ModelPrice? Price = null);

public sealed record UpdateModelRequest(
    [property: JsonPropertyName("logicalName")] string LogicalName,
    [property: JsonPropertyName("upstreamModelId")] string UpstreamModelId,
    [property: JsonPropertyName("version")] string? Version,
    [property: JsonPropertyName("aliases")] IReadOnlyList<string> Aliases,
    [property: JsonPropertyName("capabilities")] ModelCapabilities Capabilities,
    [property: JsonPropertyName("status")] ModelStatus Status,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("price")] ModelPrice? Price = null);

public sealed record PersonalSupplierSummary(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("employeeId")] string EmployeeId,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("protocol")] ModelProtocol Protocol,
    [property: JsonPropertyName("status")] EntityStatus Status,
    [property: JsonPropertyName("isEnterpriseDefault")] bool IsEnterpriseDefault,
    [property: JsonPropertyName("credentialConfigured")] bool CredentialConfigured,
    [property: JsonPropertyName("modelIds")] IReadOnlyList<string> ModelIds,
    [property: JsonPropertyName("healthy")] bool? Healthy = null,
    [property: JsonPropertyName("policyConfirmed")] bool PolicyConfirmed = false);

public sealed record PersonalSupplierDetail(
    [property: JsonPropertyName("supplier")] PersonalSupplierSummary Supplier,
    [property: JsonPropertyName("endpoint")] string? Endpoint,
    [property: JsonPropertyName("authenticationMethod")] SupplierAuthenticationMethod AuthenticationMethod,
    [property: JsonPropertyName("region")] string? Region,
    [property: JsonPropertyName("models")] IReadOnlyList<PersonalSupplierModel> Models,
    [property: JsonPropertyName("dataPolicy")] SupplierDataPolicy? DataPolicy);

public sealed record PersonalSupplierModel(
    [property: JsonPropertyName("modelId")] string ModelId,
    [property: JsonPropertyName("displayName")] string DisplayName,
    [property: JsonPropertyName("price")] ModelPrice? Price);

public sealed record PersonalSupplierOfferInput(
    [property: JsonPropertyName("modelId")] string ModelId,
    [property: JsonPropertyName("displayName")] string DisplayName,
    [property: JsonPropertyName("price")] PersonalSupplierPriceInput? Price);

public sealed record PersonalSupplierPriceInput(
    [property: JsonPropertyName("inputPerMillionTokens")] decimal? InputPerMillionTokens,
    [property: JsonPropertyName("outputPerMillionTokens")] decimal? OutputPerMillionTokens,
    [property: JsonPropertyName("cachedInputPerMillionTokens")] decimal? CachedInputPerMillionTokens,
    [property: JsonPropertyName("currency")] string Currency = "CNY");

public sealed record CreatePersonalSupplierRequest(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("protocol")] ModelProtocol Protocol,
    [property: JsonPropertyName("endpoint")] string Endpoint,
    [property: JsonPropertyName("authenticationMethod")] SupplierAuthenticationMethod AuthenticationMethod,
    [property: JsonPropertyName("secret")] string? Secret,
    [property: JsonPropertyName("region")] string? Region,
    [property: JsonPropertyName("models")] IReadOnlyList<PersonalSupplierOfferInput> Models,
    [property: JsonPropertyName("dataPolicyAccepted")] bool DataPolicyAccepted);

public sealed record UpdatePersonalSupplierRequest(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("endpoint")] string Endpoint,
    [property: JsonPropertyName("authenticationMethod")] SupplierAuthenticationMethod AuthenticationMethod,
    [property: JsonPropertyName("region")] string? Region,
    [property: JsonPropertyName("secret")] string? Secret,
    [property: JsonPropertyName("models")] IReadOnlyList<PersonalSupplierOfferInput> Models,
    [property: JsonPropertyName("status")] EntityStatus Status,
    [property: JsonPropertyName("dataPolicyAccepted")] bool DataPolicyAccepted);

public sealed record ModelsDevImportPreviewRequest(
    [property: JsonPropertyName("sourceUrl")] string? SourceUrl = null,
    [property: JsonPropertyName("supplierNames")] IReadOnlyList<string>? SupplierNames = null,
    [property: JsonPropertyName("modelSearch")] string? ModelSearch = null,
    [property: JsonPropertyName("page")] int Page = 1,
    [property: JsonPropertyName("pageSize")] int PageSize = 50);

public sealed record ModelsDevSupplierPreview(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("apiEndpoint")] string? ApiEndpoint,
    [property: JsonPropertyName("documentationUrl")] string? DocumentationUrl,
    [property: JsonPropertyName("modelCount")] int ModelCount,
    [property: JsonPropertyName("alreadyConfigured")] bool AlreadyConfigured,
    [property: JsonPropertyName("existingSupplierId")] string? ExistingSupplierId = null);

public sealed record ModelsDevModelPreview(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("protocol")] ModelProtocol Protocol,
    [property: JsonPropertyName("contextLength")] int ContextLength,
    [property: JsonPropertyName("maxOutputTokens")] int MaxOutputTokens,
    [property: JsonPropertyName("inputPrice")] decimal InputPrice,
    [property: JsonPropertyName("outputPrice")] decimal OutputPrice,
    [property: JsonPropertyName("currency")] string Currency,
    [property: JsonPropertyName("capabilities")] IReadOnlyList<string> Capabilities,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("alreadyConfigured")] bool AlreadyConfigured,
    [property: JsonPropertyName("supported")] bool Supported = true);

public sealed record ModelsDevImportPreview(
    [property: JsonPropertyName("previewId")] string PreviewId,
    [property: JsonPropertyName("newSupplierCount")] int NewSupplierCount,
    [property: JsonPropertyName("newModelCount")] int NewModelCount,
    [property: JsonPropertyName("updatedPriceCount")] int UpdatedPriceCount,
    [property: JsonPropertyName("warnings")] IReadOnlyList<string> Warnings,
    [property: JsonPropertyName("suppliers")] IReadOnlyList<ModelsDevSupplierPreview>? Suppliers = null,
    [property: JsonPropertyName("models")] IReadOnlyList<ModelsDevModelPreview>? Models = null,
    [property: JsonPropertyName("totalModelCount")] int TotalModelCount = 0);

public sealed record ModelsDevImportRequest(
    [property: JsonPropertyName("previewId")] string PreviewId,
    [property: JsonPropertyName("preserveCustomOverrides")] bool PreserveCustomOverrides = true,
    [property: JsonPropertyName("supplierNames")] IReadOnlyList<string>? SupplierNames = null,
    [property: JsonPropertyName("modelIds")] IReadOnlyList<string>? ModelIds = null);

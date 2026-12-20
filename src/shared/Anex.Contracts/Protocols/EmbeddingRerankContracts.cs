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

using System.Text.Json;

namespace Anex.Contracts.Protocols;

public sealed record OpenAiEmbeddingsRequest(
    string Model,
    JsonElement Input,
    string? EncodingFormat = null,
    int? Dimensions = null,
    string? User = null);

public sealed record OpenAiEmbeddingsResponse(
    string Object,
    IReadOnlyList<OpenAiEmbedding> Data,
    string Model,
    OpenAiEmbeddingUsage Usage,
    string? SystemFingerprint = null);

public sealed record OpenAiEmbedding(
    string Object,
    int Index,
    IReadOnlyList<float> Embedding);

public sealed record OpenAiEmbeddingUsage(
    int PromptTokens,
    int TotalTokens);

public sealed record RerankRequest(
    string Model,
    string Query,
    IReadOnlyList<string> Documents,
    int? TopN = null,
    bool? ReturnDocuments = null,
    JsonElement? RankFields = null);

public sealed record RerankDocument(
    string? Id = null,
    string? Text = null,
    JsonElement? Metadata = null);

public sealed record RerankRequestWithDocuments(
    string Model,
    string Query,
    IReadOnlyList<RerankDocument> Documents,
    int? TopN = null,
    bool? ReturnDocuments = null,
    JsonElement? RankFields = null);

public sealed record RerankResponse(
    string Object,
    IReadOnlyList<RerankResult> Results,
    string Model,
    RerankUsage? Usage = null,
    string? Id = null);

public sealed record RerankResult(
    int Index,
    decimal RelevanceScore,
    RerankDocument? Document = null);

public sealed record RerankUsage(
    int? InputTokens = null,
    int? TotalTokens = null);

public sealed record OpenAiModelListResponse(
    string Object,
    IReadOnlyList<OpenAiModelDescriptor> Data);

public sealed record OpenAiModelDescriptor(
    string Id,
    string Object,
    long Created,
    string OwnedBy);

public sealed record AnthropicModelListResponse(
    IReadOnlyList<AnthropicModelDescriptor> Data,
    string? FirstId = null,
    string? LastId = null,
    bool HasMore = false);

public sealed record AnthropicModelDescriptor(
    string Id,
    string Type,
    string DisplayName,
    DateTimeOffset CreatedAt);

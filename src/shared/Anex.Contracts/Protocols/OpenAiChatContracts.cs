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

public sealed record OpenAiChatCompletionRequest(
    string Model,
    IReadOnlyList<OpenAiChatMessage> Messages,
    decimal? Temperature = null,
    decimal? TopP = null,
    int? MaxTokens = null,
    int? MaxCompletionTokens = null,
    bool? Stream = null,
    OpenAiStreamOptions? StreamOptions = null,
    IReadOnlyList<string>? Stop = null,
    int? Seed = null,
    string? User = null,
    IReadOnlyList<OpenAiToolDefinition>? Tools = null,
    JsonElement? ToolChoice = null,
    bool? ParallelToolCalls = null,
    int? N = null,
    OpenAiResponseFormat? ResponseFormat = null,
    decimal? PresencePenalty = null,
    decimal? FrequencyPenalty = null,
    JsonElement? LogitBias = null,
    IReadOnlyDictionary<string, string>? Metadata = null,
    string? ServiceTier = null,
    bool? Store = null,
    JsonElement? ReasoningEffort = null);

public sealed record OpenAiChatMessage(
    string Role,
    JsonElement? Content,
    string? Name = null,
    IReadOnlyList<OpenAiToolCall>? ToolCalls = null,
    string? ToolCallId = null,
    JsonElement? FunctionCall = null,
    string? Refusal = null);

public sealed record OpenAiToolDefinition(
    string Type,
    OpenAiFunctionDefinition Function);

public sealed record OpenAiFunctionDefinition(
    string Name,
    string? Description = null,
    JsonElement? Parameters = null,
    bool? Strict = null);

public sealed record OpenAiToolCall(
    string Id,
    string Type,
    OpenAiFunctionCall Function);

public sealed record OpenAiFunctionCall(
    string Name,
    string Arguments);

public sealed record OpenAiResponseFormat(
    string Type,
    JsonElement? JsonSchema = null,
    string? Description = null);

public sealed record OpenAiStreamOptions(
    bool? IncludeUsage = null,
    bool? IncludeObfuscation = null);

public sealed record OpenAiChatCompletionResponse(
    string Id,
    string Object,
    long Created,
    string Model,
    IReadOnlyList<OpenAiChatChoice> Choices,
    OpenAiUsage? Usage = null,
    string? SystemFingerprint = null,
    string? ServiceTier = null);

public sealed record OpenAiChatChoice(
    int Index,
    OpenAiChatMessage Message,
    string? FinishReason = null,
    JsonElement? Logprobs = null);

public sealed record OpenAiChatCompletionChunk(
    string Id,
    string Object,
    long Created,
    string Model,
    IReadOnlyList<OpenAiChatChunkChoice> Choices,
    OpenAiUsage? Usage = null,
    string? SystemFingerprint = null,
    string? ServiceTier = null);

public sealed record OpenAiChatChunkChoice(
    int Index,
    OpenAiChatDelta Delta,
    string? FinishReason = null,
    JsonElement? Logprobs = null);

public sealed record OpenAiChatDelta(
    string? Role = null,
    JsonElement? Content = null,
    IReadOnlyList<OpenAiToolCallDelta>? ToolCalls = null,
    string? Refusal = null,
    OpenAiFunctionCallDelta? FunctionCall = null);

public sealed record OpenAiToolCallDelta(
    int Index,
    string? Id = null,
    string? Type = null,
    OpenAiFunctionCallDelta? Function = null);

public sealed record OpenAiFunctionCallDelta(
    string? Name = null,
    string? Arguments = null);

public sealed record OpenAiUsage(
    int PromptTokens,
    int CompletionTokens,
    int TotalTokens,
    OpenAiPromptTokensDetails? PromptTokensDetails = null,
    OpenAiCompletionTokensDetails? CompletionTokensDetails = null);

public sealed record OpenAiPromptTokensDetails(
    int CachedTokens = 0,
    int AudioTokens = 0);

public sealed record OpenAiCompletionTokensDetails(
    int ReasoningTokens = 0,
    int AudioTokens = 0,
    int? AcceptedPredictionTokens = null,
    int? RejectedPredictionTokens = null);

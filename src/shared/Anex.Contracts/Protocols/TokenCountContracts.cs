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
using System.Text.Json.Serialization;

namespace Anex.Contracts.Protocols;

public sealed record TokenCountRequest(
    [property: JsonPropertyName("model")] string Model,
    [property: JsonPropertyName("messages")] IReadOnlyList<OpenAiChatMessage> Messages,
    [property: JsonPropertyName("tools")] IReadOnlyList<OpenAiToolDefinition>? Tools = null,
    [property: JsonPropertyName("system")] JsonElement? System = null,
    [property: JsonPropertyName("maxTokens")] int? MaxTokens = null);

public sealed record TokenCountResponse(
    [property: JsonPropertyName("model")] string Model,
    [property: JsonPropertyName("inputTokens")] long InputTokens,
    [property: JsonPropertyName("totalTokens")] long TotalTokens,
    [property: JsonPropertyName("estimated")] bool Estimated,
    [property: JsonPropertyName("outputTokens")] long? OutputTokens = null,
    [property: JsonPropertyName("tokenizerVersion")] string? TokenizerVersion = null,
    [property: JsonPropertyName("truncated")] bool Truncated = false,
    [property: JsonPropertyName("message")] string? Message = null);

public sealed record OpenAiTokenCountRequest(
    [property: JsonPropertyName("model")] string Model,
    [property: JsonPropertyName("messages")] IReadOnlyList<OpenAiChatMessage> Messages,
    [property: JsonPropertyName("tools")] IReadOnlyList<OpenAiToolDefinition>? Tools = null,
    [property: JsonPropertyName("response_format")] OpenAiResponseFormat? ResponseFormat = null,
    [property: JsonPropertyName("add_prompt_overhead")] bool? AddPromptOverhead = null);

public sealed record OpenAiTokenCountResponse(
    [property: JsonPropertyName("input_tokens")] long InputTokens,
    [property: JsonPropertyName("total_tokens")] long? TotalTokens = null,
    [property: JsonPropertyName("estimated")] bool Estimated = true,
    [property: JsonPropertyName("model")] string? Model = null,
    [property: JsonPropertyName("tokenizer_version")] string? TokenizerVersion = null,
    [property: JsonPropertyName("truncated")] bool Truncated = false,
    [property: JsonPropertyName("message")] string? Message = null);

public sealed record AnthropicTokenCountRequest(
    [property: JsonPropertyName("model")] string Model,
    [property: JsonPropertyName("messages")] IReadOnlyList<AnthropicMessage> Messages,
    [property: JsonPropertyName("system")] JsonElement? System = null,
    [property: JsonPropertyName("tools")] IReadOnlyList<AnthropicToolDefinition>? Tools = null,
    [property: JsonPropertyName("thinking")] JsonElement? Thinking = null);

public sealed record AnthropicTokenCountResponse(
    [property: JsonPropertyName("input_tokens")] long InputTokens,
    [property: JsonPropertyName("model")] string? Model = null,
    [property: JsonPropertyName("estimated")] bool Estimated = false,
    [property: JsonPropertyName("tokenizer_version")] string? TokenizerVersion = null,
    [property: JsonPropertyName("truncated")] bool Truncated = false,
    [property: JsonPropertyName("message")] string? Message = null);

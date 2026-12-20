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

public sealed record AnthropicMessagesRequest(
    string Model,
    int MaxTokens,
    IReadOnlyList<AnthropicMessage> Messages,
    JsonElement? System = null,
    IReadOnlyList<AnthropicToolDefinition>? Tools = null,
    JsonElement? ToolChoice = null,
    decimal? Temperature = null,
    decimal? TopP = null,
    int? TopK = null,
    IReadOnlyList<string>? StopSequences = null,
    bool? Stream = null,
    JsonElement? Metadata = null,
    JsonElement? Thinking = null,
    string? ServiceTier = null,
    JsonElement? Container = null,
    JsonElement? McpServers = null,
    JsonElement? ContextManagement = null);

public sealed record AnthropicMessage(
    string Role,
    JsonElement Content);

public sealed record AnthropicToolDefinition(
    string Name,
    string? Description = null,
    JsonElement? InputSchema = null,
    bool? Strict = null,
    IReadOnlyList<string>? AllowedCallers = null,
    IReadOnlyList<string>? DisallowedCallers = null);

public sealed record AnthropicMessagesResponse(
    string Id,
    string Type,
    string Role,
    IReadOnlyList<AnthropicContentBlock> Content,
    string Model,
    string? StopReason,
    string? StopSequence,
    AnthropicUsage Usage,
    string? Container = null);

public sealed record AnthropicContentBlock(
    string Type,
    string? Text = null,
    string? Thinking = null,
    string? Signature = null,
    string? Data = null,
    string? Id = null,
    string? Name = null,
    JsonElement? Input = null,
    string? ToolUseId = null,
    JsonElement? Content = null,
    bool? IsError = null,
    JsonElement? Citations = null);

public sealed record AnthropicUsage(
    int InputTokens,
    int OutputTokens,
    int? CacheCreationInputTokens = null,
    int? CacheReadInputTokens = null,
    JsonElement? ServerToolUse = null,
    JsonElement? ServiceTier = null);

public sealed record AnthropicCacheUsage(
    int? Ephemeral5mInputTokens = null,
    int? Ephemeral1hInputTokens = null);

public abstract record AnthropicStreamEvent(string Type);

public sealed record AnthropicMessageStartEvent(
    string Type,
    AnthropicMessagesResponse Message,
    int? MessageIndex = null) : AnthropicStreamEvent(Type);

public sealed record AnthropicContentBlockStartEvent(
    string Type,
    int Index,
    AnthropicContentBlock ContentBlock) : AnthropicStreamEvent(Type);

public sealed record AnthropicContentBlockDeltaEvent(
    string Type,
    int Index,
    AnthropicContentBlockDelta Delta) : AnthropicStreamEvent(Type);

public sealed record AnthropicContentBlockStopEvent(
    string Type,
    int Index) : AnthropicStreamEvent(Type);

public sealed record AnthropicMessageDeltaEvent(
    string Type,
    AnthropicMessageDelta Delta,
    AnthropicUsage? Usage = null) : AnthropicStreamEvent(Type);

public sealed record AnthropicMessageStopEvent(string Type) : AnthropicStreamEvent(Type);

public sealed record AnthropicPingEvent(string Type) : AnthropicStreamEvent(Type);

public sealed record AnthropicErrorEvent(
    string Type,
    AnthropicErrorDetail Error) : AnthropicStreamEvent(Type);

public sealed record AnthropicContentBlockDelta(
    string Type,
    string? Text = null,
    string? PartialJson = null,
    JsonElement? InputJson = null,
    string? Thinking = null,
    string? Signature = null,
    JsonElement? Citation = null);

public sealed record AnthropicMessageDelta(
    string? StopReason = null,
    string? StopSequence = null);

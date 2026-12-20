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

public sealed record OpenAiResponsesRequest(
    string Model,
    JsonElement? Input,
    string? Instructions = null,
    string? PreviousResponseId = null,
    bool? Store = null,
    IReadOnlyDictionary<string, string>? Metadata = null,
    bool? Stream = null,
    decimal? Temperature = null,
    decimal? TopP = null,
    int? MaxOutputTokens = null,
    IReadOnlyList<OpenAiToolDefinition>? Tools = null,
    JsonElement? ToolChoice = null,
    JsonElement? Text = null,
    JsonElement? Reasoning = null,
    string? Truncation = null,
    IReadOnlyList<string>? Include = null,
    string? User = null,
    bool? Background = null,
    string? ServiceTier = null,
    bool? ParallelToolCalls = null);

public sealed record OpenAiResponsesResponse(
    string Id,
    string Object,
    long CreatedAt,
    string Status,
    string Model,
    IReadOnlyList<OpenAiResponsesOutputItem> Output,
    OpenAiUsage? Usage = null,
    OpenAiErrorDetail? Error = null,
    JsonElement? IncompleteDetails = null,
    string? Instructions = null,
    int? MaxOutputTokens = null,
    bool? ParallelToolCalls = null,
    string? PreviousResponseId = null,
    JsonElement? Reasoning = null,
    bool? Store = null,
    decimal? Temperature = null,
    JsonElement? Text = null,
    JsonElement? ToolChoice = null,
    IReadOnlyList<OpenAiToolDefinition>? Tools = null,
    decimal? TopP = null,
    string? Truncation = null,
    IReadOnlyDictionary<string, string>? Metadata = null,
    string? User = null);

public sealed record OpenAiResponsesOutputItem(
    string Id,
    string Type,
    string? Status = null,
    string? Role = null,
    IReadOnlyList<OpenAiResponsesOutputContent>? Content = null,
    string? Name = null,
    string? Arguments = null,
    string? CallId = null,
    JsonElement? Summary = null,
    JsonElement? EncryptedContent = null);

public sealed record OpenAiResponsesOutputContent(
    string Type,
    string? Text = null,
    JsonElement? Annotations = null,
    JsonElement? Logprobs = null,
    string? Refusal = null);

public sealed record OpenAiResponsesRequestItem(
    string Type,
    string? Id = null,
    string? Role = null,
    JsonElement? Content = null,
    string? Status = null,
    string? Name = null,
    string? Arguments = null,
    string? CallId = null,
    string? Output = null);

public abstract record OpenAiResponsesStreamEvent(string Type);

public sealed record ResponseCreatedEvent(string Type, OpenAiResponsesResponse Response, int? SequenceNumber = null) :
    OpenAiResponsesStreamEvent(Type);

public sealed record ResponseInProgressEvent(string Type, OpenAiResponsesResponse Response, int? SequenceNumber = null) :
    OpenAiResponsesStreamEvent(Type);

public sealed record ResponseCompletedEvent(string Type, OpenAiResponsesResponse Response, int? SequenceNumber = null) :
    OpenAiResponsesStreamEvent(Type);

public sealed record ResponseFailedEvent(string Type, OpenAiResponsesResponse Response, int? SequenceNumber = null) :
    OpenAiResponsesStreamEvent(Type);

public sealed record ResponseIncompleteEvent(string Type, OpenAiResponsesResponse Response, int? SequenceNumber = null) :
    OpenAiResponsesStreamEvent(Type);

public sealed record ResponseOutputItemAddedEvent(
    string Type,
    int OutputIndex,
    OpenAiResponsesOutputItem Item,
    int? SequenceNumber = null) : OpenAiResponsesStreamEvent(Type);

public sealed record ResponseOutputItemDoneEvent(
    string Type,
    int OutputIndex,
    OpenAiResponsesOutputItem Item,
    int? SequenceNumber = null) : OpenAiResponsesStreamEvent(Type);

public sealed record ResponseContentPartAddedEvent(
    string Type,
    string ItemId,
    int OutputIndex,
    int ContentIndex,
    OpenAiResponsesOutputContent Part,
    int? SequenceNumber = null) : OpenAiResponsesStreamEvent(Type);

public sealed record ResponseContentPartDoneEvent(
    string Type,
    string ItemId,
    int OutputIndex,
    int ContentIndex,
    OpenAiResponsesOutputContent Part,
    int? SequenceNumber = null) : OpenAiResponsesStreamEvent(Type);

public sealed record ResponseTextDeltaEvent(
    string Type,
    string ItemId,
    int OutputIndex,
    int ContentIndex,
    string Delta,
    IReadOnlyList<JsonElement>? Logprobs = null,
    int? SequenceNumber = null) : OpenAiResponsesStreamEvent(Type);

public sealed record ResponseTextDoneEvent(
    string Type,
    string ItemId,
    int OutputIndex,
    int ContentIndex,
    string Text,
    IReadOnlyList<JsonElement>? Logprobs = null,
    int? SequenceNumber = null) : OpenAiResponsesStreamEvent(Type);

public sealed record ResponseFunctionCallArgumentsDeltaEvent(
    string Type,
    string ItemId,
    int OutputIndex,
    string Delta,
    int? SequenceNumber = null) : OpenAiResponsesStreamEvent(Type);

public sealed record ResponseFunctionCallArgumentsDoneEvent(
    string Type,
    string ItemId,
    int OutputIndex,
    string Arguments,
    int? SequenceNumber = null) : OpenAiResponsesStreamEvent(Type);

public sealed record ResponseErrorEvent(
    string Type,
    string? Code,
    string Message,
    string? Param = null,
    int? SequenceNumber = null) : OpenAiResponsesStreamEvent(Type);

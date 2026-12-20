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
using Anex.Contracts.Catalog;
using Anex.Contracts.Protocols;
using Anex.Protocol.Json;
using Anex.Protocol.Streaming;

namespace Anex.Protocol.Adapters;

public sealed class OpenAiResponsesAdapter : NativeProtocolAdapter
{
    public OpenAiResponsesAdapter() : base(ModelProtocol.OpenAiResponses)
    {
    }

    public override object? ParseStreamEvent(SseEvent sseEvent)
    {
        ArgumentNullException.ThrowIfNull(sseEvent);
        if (sseEvent.IsDone)
        {
            return null;
        }

        return ReadEventType(sseEvent.Data) switch
        {
            "response.created" => Deserialize<ResponseCreatedEvent>(sseEvent.Data, AnexJsonOptions.OpenAi),
            "response.in_progress" => Deserialize<ResponseInProgressEvent>(sseEvent.Data, AnexJsonOptions.OpenAi),
            "response.completed" => Deserialize<ResponseCompletedEvent>(sseEvent.Data, AnexJsonOptions.OpenAi),
            "response.failed" => Deserialize<ResponseFailedEvent>(sseEvent.Data, AnexJsonOptions.OpenAi),
            "response.incomplete" => Deserialize<ResponseIncompleteEvent>(sseEvent.Data, AnexJsonOptions.OpenAi),
            "response.output_item.added" => Deserialize<ResponseOutputItemAddedEvent>(sseEvent.Data, AnexJsonOptions.OpenAi),
            "response.output_item.done" => Deserialize<ResponseOutputItemDoneEvent>(sseEvent.Data, AnexJsonOptions.OpenAi),
            "response.content_part.added" => Deserialize<ResponseContentPartAddedEvent>(sseEvent.Data, AnexJsonOptions.OpenAi),
            "response.content_part.done" => Deserialize<ResponseContentPartDoneEvent>(sseEvent.Data, AnexJsonOptions.OpenAi),
            "response.output_text.delta" => Deserialize<ResponseTextDeltaEvent>(sseEvent.Data, AnexJsonOptions.OpenAi),
            "response.output_text.done" => Deserialize<ResponseTextDoneEvent>(sseEvent.Data, AnexJsonOptions.OpenAi),
            "response.function_call_arguments.delta" => Deserialize<ResponseFunctionCallArgumentsDeltaEvent>(sseEvent.Data, AnexJsonOptions.OpenAi),
            "response.function_call_arguments.done" => Deserialize<ResponseFunctionCallArgumentsDoneEvent>(sseEvent.Data, AnexJsonOptions.OpenAi),
            "error" => Deserialize<ResponseErrorEvent>(sseEvent.Data, AnexJsonOptions.OpenAi),
            _ => null
        };
    }
}

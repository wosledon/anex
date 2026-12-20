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

using Anex.Contracts.Catalog;
using Anex.Contracts.Protocols;
using Anex.Protocol.Json;
using Anex.Protocol.Streaming;

namespace Anex.Protocol.Adapters;

public sealed class AnthropicMessagesAdapter : NativeProtocolAdapter
{
    public AnthropicMessagesAdapter() : base(ModelProtocol.AnthropicMessages, anthropic: true)
    {
    }

    public override object? ParseStreamEvent(SseEvent sseEvent)
    {
        ArgumentNullException.ThrowIfNull(sseEvent);
        return ReadEventType(sseEvent.Data) switch
        {
            "message_start" => Deserialize<AnthropicMessageStartEvent>(sseEvent.Data, AnexJsonOptions.Anthropic),
            "content_block_start" => Deserialize<AnthropicContentBlockStartEvent>(sseEvent.Data, AnexJsonOptions.Anthropic),
            "content_block_delta" => Deserialize<AnthropicContentBlockDeltaEvent>(sseEvent.Data, AnexJsonOptions.Anthropic),
            "content_block_stop" => Deserialize<AnthropicContentBlockStopEvent>(sseEvent.Data, AnexJsonOptions.Anthropic),
            "message_delta" => Deserialize<AnthropicMessageDeltaEvent>(sseEvent.Data, AnexJsonOptions.Anthropic),
            "message_stop" => Deserialize<AnthropicMessageStopEvent>(sseEvent.Data, AnexJsonOptions.Anthropic),
            "ping" => Deserialize<AnthropicPingEvent>(sseEvent.Data, AnexJsonOptions.Anthropic),
            "error" => Deserialize<AnthropicErrorEvent>(sseEvent.Data, AnexJsonOptions.Anthropic),
            _ => null
        };
    }
}

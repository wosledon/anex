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

public sealed class OpenAiChatCompletionsAdapter : NativeProtocolAdapter
{
    public OpenAiChatCompletionsAdapter() : base(ModelProtocol.OpenAiChatCompletions)
    {
    }

    public override object? ParseStreamEvent(SseEvent sseEvent)
    {
        ArgumentNullException.ThrowIfNull(sseEvent);
        return sseEvent.IsDone ? null : Deserialize<OpenAiChatCompletionChunk>(sseEvent.Data, AnexJsonOptions.OpenAi);
    }
}

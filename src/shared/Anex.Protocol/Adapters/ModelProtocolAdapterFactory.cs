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

namespace Anex.Protocol.Adapters;

public static class ModelProtocolAdapterFactory
{
    public static IModelProtocolAdapter Create(ModelProtocol protocol) => protocol switch
    {
        ModelProtocol.OpenAiChatCompletions => new OpenAiChatCompletionsAdapter(),
        ModelProtocol.OpenAiResponses => new OpenAiResponsesAdapter(),
        ModelProtocol.AnthropicMessages => new AnthropicMessagesAdapter(),
        ModelProtocol.Embeddings => new EmbeddingsAdapter(),
        ModelProtocol.Rerank => new RerankAdapter(),
        _ => throw new ArgumentOutOfRangeException(nameof(protocol), protocol, "Unsupported model protocol.")
    };
}

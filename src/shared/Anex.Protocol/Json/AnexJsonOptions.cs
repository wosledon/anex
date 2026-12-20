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
using Anex.Contracts.Common;

namespace Anex.Protocol.Json;

public static class AnexJsonOptions
{
    public static JsonSerializerOptions Default { get; } = ContractJson.DefaultOptions;

    public static JsonSerializerOptions OpenAi { get; } = NativeContractJson.OpenAiOptions;

    public static JsonSerializerOptions Anthropic { get; } = NativeContractJson.AnthropicOptions;

    public static JsonSerializerOptions ForProtocol(ModelProtocol protocol) => protocol switch
    {
        ModelProtocol.OpenAiChatCompletions or
        ModelProtocol.OpenAiResponses or
        ModelProtocol.Embeddings or
        ModelProtocol.Rerank => OpenAi,
        ModelProtocol.AnthropicMessages => Anthropic,
        _ => throw new ArgumentOutOfRangeException(nameof(protocol), protocol, "Unsupported model protocol.")
    };

    public static readonly JsonSerializerOptions ProblemDetails = new JsonSerializerOptions(Default)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };
}

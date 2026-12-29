// Copyright (c) 2026 Anex contributors
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using Anex.Application.Gateway;
using Anex.Domain;
using Anex.Gateway.Controllers;

namespace Anex.Gateway.Tests;

public sealed class NativeStreamUsageTests
{
    [Fact]
    public void ResponsesCompletedUsageIncludesNestedTokenDetails()
    {
        var usage = NativeStreamUsage.Merge(new StreamingUsage(),
            """{"type":"response.completed","response":{"usage":{"input_tokens":12,"output_tokens":4,"input_tokens_details":{"cached_tokens":3},"output_tokens_details":{"reasoning_tokens":2}}}}""",
            ModelProtocol.OpenAiResponses);

        Assert.Equal(12, usage.InputTokens);
        Assert.Equal(4, usage.OutputTokens);
        Assert.Equal(3, usage.CachedInputTokens);
        Assert.Equal(2, usage.ReasoningTokens);
    }

    [Fact]
    public void AnthropicMessageStartAndDeltaUsageAreCombined()
    {
        var usage = NativeStreamUsage.Merge(new StreamingUsage(),
            """{"type":"message_start","message":{"usage":{"input_tokens":12,"output_tokens":0,"cache_read_input_tokens":5}}}""",
            ModelProtocol.AnthropicMessages);
        usage = NativeStreamUsage.Merge(usage,
            """{"type":"message_delta","usage":{"output_tokens":4}}""", ModelProtocol.AnthropicMessages);

        Assert.Equal(12, usage.InputTokens);
        Assert.Equal(4, usage.OutputTokens);
        Assert.Equal(5, usage.CachedInputTokens);
    }

    [Fact]
    public void LaterEmptyUsageDoesNotEraseNestedUsage()
    {
        var usage = NativeStreamUsage.Merge(new StreamingUsage(12, 4, 3, 2),
            """{"type":"response.completed","response":{"usage":{}}}""", ModelProtocol.OpenAiResponses);

        Assert.Equal(12, usage.InputTokens);
        Assert.Equal(4, usage.OutputTokens);
        Assert.Equal(3, usage.CachedInputTokens);
        Assert.Equal(2, usage.ReasoningTokens);
    }
}

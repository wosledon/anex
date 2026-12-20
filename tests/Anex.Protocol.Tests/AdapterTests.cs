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

using System.Net;
using System.Text;
using System.Text.Json;
using Anex.Contracts.Protocols;
using Anex.Core.Primitives;
using Anex.Protocol.Adapters;
using Anex.Protocol.Streaming;

namespace Anex.Protocol.Tests;

public sealed class AdapterTests
{
    [Fact]
    public void OpenAiChatAdapter_SerializesNativeRequestAndParsesChunk()
    {
        var adapter = new OpenAiChatCompletionsAdapter();
        var request = new OpenAiChatCompletionRequest(
            "company-model",
            [new OpenAiChatMessage("user", JsonSerializer.SerializeToElement("hello"))],
            Stream: true,
            MaxCompletionTokens: 32);

        var json = Encoding.UTF8.GetString(adapter.SerializeRequest(request));
        var chunk = adapter.ParseStreamEvent(new SseEvent(
            string.Empty,
            """{"id":"chat-1","object":"chat.completion.chunk","created":1,"model":"company-model","choices":[{"index":0,"delta":{"role":"assistant","content":"Hi"},"finish_reason":null}]}"""));

        using var document = JsonDocument.Parse(json);
        Assert.Equal(32, document.RootElement.GetProperty("max_completion_tokens").GetInt32());
        var parsed = Assert.IsType<OpenAiChatCompletionChunk>(chunk);
        Assert.Equal("company-model", parsed.Model);
        Assert.Equal("Hi", parsed.Choices[0].Delta.Content?.GetString());
    }

    [Fact]
    public void ResponsesAndAnthropicAdapters_ParseNativeEventsWithoutConversion()
    {
        var responses = new OpenAiResponsesAdapter();
        var anthropic = new AnthropicMessagesAdapter();

        var responseEvent = responses.ParseStreamEvent(new SseEvent(
            "response.output_text.delta",
            """{"type":"response.output_text.delta","item_id":"item-1","output_index":0,"content_index":0,"delta":"Hello"}"""));
        var anthropicEvent = anthropic.ParseStreamEvent(new SseEvent(
            "content_block_delta",
            """{"type":"content_block_delta","index":0,"delta":{"type":"text_delta","text":"Hello"}}"""));

        var textDelta = Assert.IsType<ResponseTextDeltaEvent>(responseEvent);
        var blockDelta = Assert.IsType<AnthropicContentBlockDeltaEvent>(anthropicEvent);
        Assert.Equal("Hello", textDelta.Delta);
        Assert.Equal("Hello", blockDelta.Delta.Text);
    }

    [Fact]
    public void ErrorMapper_MapsNativeErrorsToProblemDetails()
    {
        var traceId = TraceId.New();
        var adapter = new OpenAiChatCompletionsAdapter();

        var problem = adapter.MapError(
            429,
            """{"error":{"message":"Rate limit exceeded","type":"rate_limit_error","code":"rate_limit_exceeded"}}""",
            traceId,
            "/v1/chat/completions");

        Assert.Equal(429, problem.Status);
        Assert.Equal("rate_limit_exceeded", problem.Code);
        Assert.Equal("Rate limit exceeded", problem.Detail);
        Assert.Equal(traceId, problem.TraceId);
        Assert.Equal("/v1/chat/completions", problem.Instance);
    }

    [Fact]
    public void ErrorMapper_HandlesMalformedNativeErrorWithoutLeakingBody()
    {
        var adapter = new OpenAiChatCompletionsAdapter();
        var traceId = TraceId.New();

        var missingFields = adapter.MapError(500, """{"error":{}}""", traceId);
        var malformed = adapter.MapError(502, "not-json", traceId);

        Assert.Equal(500, missingFields.Status);
        Assert.Equal("provider_error", missingFields.Code);
        Assert.Equal(502, malformed.Status);
        Assert.Equal("invalid_provider_response", malformed.Code);
        Assert.DoesNotContain("not-json", malformed.Detail);
    }

    [Fact]
    public async Task Adapter_SendAsync_ReturnsNativeResponseAndAddsTraceHeader()
    {
        var traceId = TraceId.New();
        var handler = new ImmediateHttpMessageHandler(request =>
        {
            Assert.Equal(traceId.Value, request.Headers.GetValues("X-Trace-Id").Single());
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"id":"chat-1","object":"chat.completion","created":1,"model":"company-model","choices":[{"index":0,"message":{"role":"assistant","content":"Hi"},"finish_reason":"stop"}],"usage":{"prompt_tokens":1,"completion_tokens":1,"total_tokens":2}}""",
                    Encoding.UTF8,
                    "application/json")
            };
        });
        using var client = new HttpClient(handler);
        var adapter = new OpenAiChatCompletionsAdapter();

        var response = await adapter.SendAsync<OpenAiChatCompletionResponse>(
            client,
            HttpMethod.Post,
            new Uri("https://provider.example/v1/chat/completions"),
            new OpenAiChatCompletionRequest("company-model", []),
            traceId);

        Assert.Equal("chat-1", response.Id);
        Assert.Equal(2, response.Usage!.TotalTokens);
    }

    [Fact]
    public async Task Adapter_SendAsync_MapsErrorResponse()
    {
        var handler = new ImmediateHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.TooManyRequests)
        {
            Content = new StringContent(
                """{"error":{"message":"Quota exceeded","type":"rate_limit_error","code":"quota_exceeded"}}""",
                Encoding.UTF8,
                "application/json")
        });
        using var client = new HttpClient(handler);
        var adapter = new OpenAiChatCompletionsAdapter();

        var exception = await Assert.ThrowsAsync<ModelProtocolException>(() => adapter.SendAsync<OpenAiChatCompletionResponse>(
            client,
            HttpMethod.Post,
            new Uri("https://provider.example/v1/chat/completions"),
            new OpenAiChatCompletionRequest("company-model", []),
            TraceId.New()));

        Assert.Equal(429, exception.ProblemDetails.Status);
        Assert.Equal("quota_exceeded", exception.ProblemDetails.Code);
    }

    [Fact]
    public async Task Adapter_SendAsync_PropagatesCancellation()
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));
        var handler = new StubHttpMessageHandler(async (_, cancellationToken) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        using var client = new HttpClient(handler);
        var adapter = new OpenAiChatCompletionsAdapter();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => adapter.SendAsync<OpenAiChatCompletionResponse>(
            client,
            HttpMethod.Post,
            new Uri("https://provider.example/v1/chat/completions"),
            new OpenAiChatCompletionRequest("company-model", []),
            TraceId.New(),
            cancellation.Token));
    }

    [Fact]
    public void EmbeddingsAndRerankAdapters_KeepTheirNativeShapes()
    {
        var embeddings = new EmbeddingsAdapter();
        var rerank = new RerankAdapter();
        var embeddingJson = Encoding.UTF8.GetString(embeddings.SerializeRequest(
            new OpenAiEmbeddingsRequest("embedding-model", JsonSerializer.SerializeToElement(new[] { "one", "two" }))));
        var rerankJson = Encoding.UTF8.GetString(rerank.SerializeRequest(
            new RerankRequest("rerank-model", "query", ["one", "two"], TopN: 1)));

        using var embeddingDocument = JsonDocument.Parse(embeddingJson);
        using var rerankDocument = JsonDocument.Parse(rerankJson);
        Assert.Equal("embedding-model", embeddingDocument.RootElement.GetProperty("model").GetString());
        Assert.Equal("query", rerankDocument.RootElement.GetProperty("query").GetString());
        Assert.Equal(1, rerankDocument.RootElement.GetProperty("top_n").GetInt32());
    }

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> sendAsync) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            sendAsync(request, cancellationToken);
    }

    private sealed class ImmediateHttpMessageHandler(
        Func<HttpRequestMessage, HttpResponseMessage> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(send(request));
    }
}

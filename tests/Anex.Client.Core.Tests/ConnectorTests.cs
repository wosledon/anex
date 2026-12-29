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
// Modified to cover chunked request forwarding without a content length (2026-12-29).

using System.Net;
using System.Text;
using Anex.Client.Core.Connector;

namespace Anex.Client.Core.Tests;

public sealed class ConnectorTests
{
    [Fact]
    public async Task OpenAiForwardingReplacesPlaceholderAndStreamsSse()
    {
        var tokens = new FakeTokenService();
        tokens.Enqueue("short-lived-token");
        string? capturedAuthorization = null;
        string? capturedBody = null;
        using var upstreamHandler = new StubHttpMessageHandler
        {
            Handler = async (request, _) =>
            {
                capturedAuthorization = request.Headers.Authorization?.Parameter;
                capturedBody = await request.Content!.ReadAsStringAsync();
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("data: {\"id\":\"one\"}\n\ndata: [DONE]\n\n", Encoding.UTF8, "text/event-stream")
                };
            }
        };
        using var upstreamClient = new HttpClient(upstreamHandler);
        await using var connector = new LoopbackConnectorHost(upstreamClient, TestUtilities.Options(), tokens);
        await connector.StartAsync();
        using var client = new HttpClient();

        var request = new HttpRequestMessage(HttpMethod.Post, new Uri(connector.Status.Address!, "/v1/chat/completions"))
        {
            Content = new StringContent("{\"model\":\"company-default\",\"stream\":true}", Encoding.UTF8, "application/json")
        };
        request.Headers.Add(ConnectorEndpointHandler.ConnectorKeyHeader, connector.Status.ConnectorKey);
        var response = await client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        Assert.True(connector.Status.Address!.IsLoopback);
        Assert.Equal("short-lived-token", capturedAuthorization);
        Assert.Contains("company-default", capturedBody);
        Assert.Equal("text/event-stream", response.Content.Headers.ContentType!.MediaType);
        Assert.Contains("data: [DONE]", body);
    }

    [Fact]
    public async Task ChunkedRequestBodyIsForwardedWithoutAContentLength()
    {
        var tokens = new FakeTokenService();
        tokens.Enqueue("short-lived-token");
        string? capturedBody = null;
        using var upstreamHandler = new StubHttpMessageHandler
        {
            Handler = async (request, _) =>
            {
                capturedBody = await request.Content!.ReadAsStringAsync();
                return TestUtilities.Json(HttpStatusCode.OK, new { ok = true });
            }
        };
        using var upstreamClient = new HttpClient(upstreamHandler);
        await using var connector = new LoopbackConnectorHost(upstreamClient, TestUtilities.Options(), tokens);
        await connector.StartAsync();
        using var client = new HttpClient();
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri(connector.Status.Address!, "/v1/chat/completions"))
        {
            Content = new StringContent("{\"model\":\"chunked-model\",\"messages\":[]}", Encoding.UTF8, "application/json")
        };
        request.Headers.TransferEncodingChunked = true;
        request.Headers.Add(ConnectorEndpointHandler.ConnectorKeyHeader, connector.Status.ConnectorKey);

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("{\"model\":\"chunked-model\",\"messages\":[]}", capturedBody);
    }

    [Fact]
    public async Task UpstreamTimeoutReturnsGatewayTimeout()
    {
        var tokens = new FakeTokenService();
        var options = TestUtilities.Options() with { RequestTimeout = TimeSpan.FromMilliseconds(100) };
        using var upstreamHandler = new StubHttpMessageHandler
        {
            Handler = async (_, cancellationToken) =>
            {
                await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken);
                return TestUtilities.Json(HttpStatusCode.OK, new { });
            }
        };
        using var upstreamClient = new HttpClient(upstreamHandler);
        await using var connector = new LoopbackConnectorHost(upstreamClient, options, tokens);
        await connector.StartAsync();
        using var client = new HttpClient();

        var request = new HttpRequestMessage(HttpMethod.Post, new Uri(connector.Status.Address!, "/v1/chat/completions"))
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json")
        };
        request.Headers.Add(ConnectorEndpointHandler.ConnectorKeyHeader, connector.Status.ConnectorKey);
        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.GatewayTimeout, response.StatusCode);
    }

    [Fact]
    public async Task MissingConnectorCredentialIsRejected()
    {
        var upstreamCalls = 0;
        using var upstreamHandler = new StubHttpMessageHandler
        {
            Handler = (_, _) =>
            {
                upstreamCalls++;
                return Task.FromResult(TestUtilities.Json(HttpStatusCode.OK, new { }));
            }
        };
        using var upstreamClient = new HttpClient(upstreamHandler);
        await using var connector = new LoopbackConnectorHost(upstreamClient, TestUtilities.Options(), new FakeTokenService());
        await connector.StartAsync();
        using var client = new HttpClient();

        var response = await client.PostAsync(
            new Uri(connector.Status.Address!, "/v1/chat/completions"),
            new StringContent("{}", Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, upstreamCalls);
    }

    [Fact]
    public async Task WrongConnectorCredentialIsRejected()
    {
        var upstreamCalls = 0;
        using var upstreamHandler = new StubHttpMessageHandler
        {
            Handler = (_, _) =>
            {
                upstreamCalls++;
                return Task.FromResult(TestUtilities.Json(HttpStatusCode.OK, new { }));
            }
        };
        using var upstreamClient = new HttpClient(upstreamHandler);
        await using var connector = new LoopbackConnectorHost(upstreamClient, TestUtilities.Options(), new FakeTokenService());
        await connector.StartAsync();
        using var client = new HttpClient();
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri(connector.Status.Address!, "/v1/chat/completions"))
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json")
        };
        request.Headers.Add(ConnectorEndpointHandler.ConnectorKeyHeader, "wrong-connector-key");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, upstreamCalls);
    }

    [Fact]
    public async Task WrongBearerTokenIsRejected()
    {
        var tokens = new FakeTokenService();
        tokens.Enqueue("current-access-token");
        var upstreamCalls = 0;
        using var upstreamHandler = new StubHttpMessageHandler
        {
            Handler = (_, _) =>
            {
                upstreamCalls++;
                return Task.FromResult(TestUtilities.Json(HttpStatusCode.OK, new { }));
            }
        };
        using var upstreamClient = new HttpClient(upstreamHandler);
        await using var connector = new LoopbackConnectorHost(upstreamClient, TestUtilities.Options(), tokens);
        await connector.StartAsync();
        using var client = new HttpClient();
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri(connector.Status.Address!, "/v1/chat/completions"))
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", "wrong-access-token");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, upstreamCalls);
    }

    [Fact]
    public async Task NonLoopbackHostIsRejected()
    {
        var upstreamCalls = 0;
        using var upstreamHandler = new StubHttpMessageHandler
        {
            Handler = (_, _) =>
            {
                upstreamCalls++;
                return Task.FromResult(TestUtilities.Json(HttpStatusCode.OK, new { }));
            }
        };
        using var upstreamClient = new HttpClient(upstreamHandler);
        await using var connector = new LoopbackConnectorHost(upstreamClient, TestUtilities.Options(), new FakeTokenService());
        await connector.StartAsync();
        using var client = new HttpClient();
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri(connector.Status.Address!, "/v1/chat/completions"))
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json")
        };
        request.Headers.Add(ConnectorEndpointHandler.ConnectorKeyHeader, connector.Status.ConnectorKey);
        request.Headers.Host = "rebinding.example";

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, upstreamCalls);
    }

    [Fact]
    public async Task UnexpectedOriginIsRejected()
    {
        var upstreamCalls = 0;
        using var upstreamHandler = new StubHttpMessageHandler
        {
            Handler = (_, _) =>
            {
                upstreamCalls++;
                return Task.FromResult(TestUtilities.Json(HttpStatusCode.OK, new { }));
            }
        };
        using var upstreamClient = new HttpClient(upstreamHandler);
        await using var connector = new LoopbackConnectorHost(upstreamClient, TestUtilities.Options(), new FakeTokenService());
        await connector.StartAsync();
        using var client = new HttpClient();
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri(connector.Status.Address!, "/v1/chat/completions"))
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json")
        };
        request.Headers.Add(ConnectorEndpointHandler.ConnectorKeyHeader, connector.Status.ConnectorKey);
        request.Headers.Add("Origin", "https://rebinding.example");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, upstreamCalls);
    }

    [Fact]
    public async Task SameLoopbackOriginIsAllowed()
    {
        var tokens = new FakeTokenService();
        tokens.Enqueue("short-lived-token");
        using var upstreamHandler = new StubHttpMessageHandler
        {
            Handler = (_, _) => Task.FromResult(TestUtilities.Json(HttpStatusCode.OK, new { ok = true }))
        };
        using var upstreamClient = new HttpClient(upstreamHandler);
        await using var connector = new LoopbackConnectorHost(upstreamClient, TestUtilities.Options(), tokens);
        await connector.StartAsync();
        using var client = new HttpClient();
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri(connector.Status.Address!, "/v1/chat/completions"))
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json")
        };
        request.Headers.Add(ConnectorEndpointHandler.ConnectorKeyHeader, connector.Status.ConnectorKey);
        request.Headers.Add("Origin", connector.Status.Address!.GetLeftPart(UriPartial.Authority));

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ConnectorCredentialRotatesForEachSession()
    {
        using var upstreamClient = new HttpClient(new StubHttpMessageHandler
        {
            Handler = (_, _) => Task.FromResult(TestUtilities.Json(HttpStatusCode.OK, new { }))
        });
        var connector = new LoopbackConnectorHost(upstreamClient, TestUtilities.Options(), new FakeTokenService());
        await connector.StartAsync();
        var firstKey = connector.Status.ConnectorKey;
        await connector.StopAsync();
        await connector.StartAsync();
        var secondKey = connector.Status.ConnectorKey;
        await connector.DisposeAsync();

        Assert.False(string.IsNullOrWhiteSpace(firstKey));
        Assert.False(string.IsNullOrWhiteSpace(secondKey));
        Assert.NotEqual(firstKey, secondKey);
    }

    [Fact]
    public async Task AnthropicMessagesForwardNativePathAndBody()
    {
        var tokens = new FakeTokenService();
        tokens.Enqueue("short-lived-token");
        string? capturedPath = null;
        string? capturedBody = null;
        using var upstreamHandler = new StubHttpMessageHandler
        {
            Handler = async (request, _) =>
            {
                capturedPath = request.RequestUri!.AbsolutePath;
                capturedBody = await request.Content!.ReadAsStringAsync();
                return TestUtilities.Json(HttpStatusCode.OK, new { id = "msg_1", content = Array.Empty<object>() });
            }
        };
        using var upstreamClient = new HttpClient(upstreamHandler);
        await using var connector = new LoopbackConnectorHost(upstreamClient, TestUtilities.Options(), tokens);
        await connector.StartAsync();
        using var client = new HttpClient();
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri(connector.Status.Address!, "/v1/messages"))
        {
            Content = new StringContent("{\"model\":\"company-default\",\"max_tokens\":10,\"messages\":[]}", Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", "short-lived-token");
        request.Headers.Add("anthropic-version", "2023-06-01");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("/v1/messages", capturedPath);
        Assert.Contains("max_tokens", capturedBody);
    }
}

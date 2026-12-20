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
using Anex.Client.Core.Api;
using Anex.Core.Primitives;

namespace Anex.Client.Core.Tests;

public sealed class AnexApiClientTests
{
    [Fact]
    public async Task UnauthorizedResponseRefreshesAndRetriesOnce()
    {
        var tokens = new FakeTokenService();
        tokens.Enqueue("expired-token");
        tokens.Enqueue("fresh-token");
        var authorization = new List<string?>();
        using var handler = new StubHttpMessageHandler
        {
            Handler = (request, _) =>
            {
                authorization.Add(request.Headers.Authorization?.Parameter);
                return Task.FromResult(authorization.Count == 1
                    ? new HttpResponseMessage(HttpStatusCode.Unauthorized)
                    : TestUtilities.Json(HttpStatusCode.OK, new { name = "model" }));
            }
        };
        using var httpClient = new HttpClient(handler);
        var client = new AnexApiClient(httpClient, TestUtilities.Options(), tokens);

        var result = await client.GetAsync<TestDto>("/api/v1/me/models");

        Assert.Equal("model", result!.Name);
        Assert.Equal(new[] { "expired-token", "fresh-token" }, authorization);
        Assert.Equal(1, tokens.InvalidateCount);
        Assert.True(result is not null);
    }

    [Fact]
    public async Task ProblemDetailsPreserveTraceId()
    {
        var tokens = new FakeTokenService();
        var traceId = TraceId.New();
        using var handler = new StubHttpMessageHandler
        {
            Handler = (_, _) => Task.FromResult(TestUtilities.Json(HttpStatusCode.Forbidden, new
            {
                type = "about:blank",
                title = "Forbidden",
                status = 403,
                traceId = traceId.Value
            }))
        };
        using var httpClient = new HttpClient(handler);
        var client = new AnexApiClient(httpClient, TestUtilities.Options(), tokens);

        var exception = await Assert.ThrowsAsync<ApiException>(() => client.GetAsync<TestDto>("/api/v1/me/models"));

        Assert.Equal(403, exception.StatusCode);
        Assert.Equal(traceId, exception.ProblemDetails!.TraceId);
    }

    private sealed record TestDto(string Name);
}

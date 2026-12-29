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
// Modified to test the gateway authorization-start flow (2026-12-25).
// Modified to test the selected sign-in provider is sent to gateway authorization (2026-12-25).
// Modified to cover unrelated browser requests before the authorization callback (2026-12-29).

using System.Net;
using System.Net.Http.Json;
using Anex.Client.Core.Authentication;
using Anex.Contracts.Auth;
using Anex.Contracts.Common;

namespace Anex.Client.Core.Tests;

public sealed class LoopbackCallbackTests
{
    [Fact]
    public async Task CallbackValidatesStateAndReturnsCode()
    {
        using var listener = new LoopbackCallbackListener(new Uri("http://127.0.0.1:0/callback"));
        var wait = listener.WaitAsync("expected-state", TimeSpan.FromSeconds(5));
        using var client = new HttpClient();

        var response = await client.GetAsync($"{listener.RedirectUri}?code=test-code&state=expected-state");
        var result = await wait;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("test-code", result.Code);
        Assert.Equal("expected-state", result.State);
    }

    [Fact]
    public async Task CallbackIgnoresUnrelatedBrowserRequestsBeforeAuthorizationResponse()
    {
        using var listener = new LoopbackCallbackListener(new Uri("http://127.0.0.1:0/callback"));
        var wait = listener.WaitAsync("expected-state", TimeSpan.FromSeconds(5));
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };

        var unrelated = await client.GetAsync(new Uri(listener.RedirectUri, "/favicon.ico"));
        Assert.Equal(HttpStatusCode.NotFound, unrelated.StatusCode);
        var response = await client.GetAsync($"{listener.RedirectUri}?code=test-code&state=expected-state");
        var result = await wait.WaitAsync(TimeSpan.FromSeconds(1));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("test-code", result.Code);
    }

    [Fact]
    public async Task CallbackRejectsMismatchedState()
    {
        using var listener = new LoopbackCallbackListener(new Uri("http://127.0.0.1:0/callback"));
        var wait = listener.WaitAsync("expected-state", TimeSpan.FromSeconds(5));
        using var client = new HttpClient();

        var response = await client.GetAsync($"{listener.RedirectUri}?code=test-code&state=wrong-state");

        await Assert.ThrowsAsync<AuthenticationRequiredException>(() => wait);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task LoginStartsAtGatewayAndExchangesItsReturnedVerifier()
    {
        var options = TestUtilities.Options();
        string? redirect = null;
        var handler = new StubHttpMessageHandler
        {
            Handler = async (request, cancellationToken) =>
            {
                if (request.RequestUri!.AbsolutePath == "/.well-known/openid-configuration")
                {
                    return TestUtilities.Json(HttpStatusCode.OK, new OidcDiscoveryDocument(
                        "http://127.0.0.1:59998", "http://127.0.0.1:59998/oauth/authorize",
                        "http://127.0.0.1:59998/oauth/token", "http://127.0.0.1:59998/oauth/jwks"));
                }

                if (request.RequestUri.AbsolutePath == "/api/v1/auth/authorize")
                {
                    Assert.Equal(options.GatewayBaseUri.Host, request.RequestUri.Host);
                    var start = await request.Content!.ReadFromJsonAsync<AuthorizationRequest>(ContractJson.DefaultOptions, cancellationToken);
                    Assert.Equal(options.ClientId, start!.ClientId);
                    Assert.Equal("feishu", start.ProviderId);
                    redirect = start.RedirectUri;
                    return TestUtilities.Json(HttpStatusCode.OK, new AuthorizationStartResponse(
                        "https://identity.example/authorize", "gateway-state", "gateway-verifier", DateTimeOffset.UtcNow.AddMinutes(5)));
                }

                Assert.Equal("/oauth/token", request.RequestUri.AbsolutePath);
                var form = await request.Content!.ReadAsStringAsync(cancellationToken);
                Assert.Contains("code_verifier=gateway-verifier", form);
                Assert.Contains("code=test-code", form);
                return TestUtilities.Json(HttpStatusCode.OK,
                    new TokenResponse(TestUtilities.CreateJwt(DateTimeOffset.UtcNow.AddMinutes(15)), 900));
            }
        };
        using var http = new HttpClient(handler);
        var launcher = new CallbackBrowser(() => redirect!);
        var service = new AuthenticationService(http, options, new OidcDiscoveryClient(http, options),
            new FakeTokenService(), launcher);

        var user = await service.LoginAuthorizationCodeAsync(providerId: "feishu");

        Assert.Equal("employee-1", user.EmployeeId);
        Assert.Equal("https://identity.example/authorize", launcher.OpenedUri?.ToString());
    }

    private sealed class CallbackBrowser(Func<string> redirect) : IBrowserLauncher
    {
        public Uri? OpenedUri { get; private set; }

        public async Task OpenAsync(Uri uri, CancellationToken cancellationToken = default)
        {
            OpenedUri = uri;
            using var client = new HttpClient();
            using var response = await client.GetAsync($"{redirect()}?code=test-code&state=gateway-state", cancellationToken);
            response.EnsureSuccessStatusCode();
        }
    }
}

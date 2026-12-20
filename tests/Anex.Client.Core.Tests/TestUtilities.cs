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
using Anex.Client.Core.Authentication;
using Anex.Client.Core.Configuration;

namespace Anex.Client.Core.Tests;

internal static class TestUtilities
{
    public static AnexClientOptions Options(int connectorPort = 0) => new()
    {
        GatewayBaseUri = new Uri("http://127.0.0.1:59999", UriKind.Absolute),
        Authority = new Uri("http://127.0.0.1:59998", UriKind.Absolute),
        ClientId = "test-client",
        DeviceId = "test-device",
        RedirectUri = "http://127.0.0.1:0/callback",
        ConnectorPort = connectorPort,
        RequestTimeout = TimeSpan.FromSeconds(5)
    };

    public static string CreateJwt(DateTimeOffset expiresAt, IReadOnlyDictionary<string, string>? claims = null)
    {
        var payload = new Dictionary<string, object?>
        {
            ["sub"] = "employee-1",
            ["org_node_id"] = "org-1",
            ["session_id"] = "session-1",
            ["device_id"] = "test-device",
            ["scope"] = "model:invoke",
            ["exp"] = expiresAt.ToUnixTimeSeconds()
        };
        if (claims is not null)
        {
            foreach (var claim in claims)
            {
                payload[claim.Key] = claim.Value;
            }
        }

        return $"{Base64Url("{\"alg\":\"none\"}")}.{Base64Url(JsonSerializer.Serialize(payload))}.signature";
    }

    public static string Base64Url(string value) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(value)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static string ProjectTestDirectory(string name)
    {
        var path = Path.Combine(Directory.GetCurrentDirectory(), ".test-data", name, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    public static HttpResponseMessage Json(HttpStatusCode statusCode, object value) =>
        new(statusCode)
        {
            Content = new StringContent(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json")
        };
}

internal sealed class StubHttpMessageHandler : HttpMessageHandler
{
    public required Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Handler { get; set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Handler(request, cancellationToken);
}

internal sealed class FakeTokenService : ITokenService
{
    private readonly Queue<string> _tokens = new();

    public event EventHandler? TokenRotated;

    public event EventHandler? AuthenticationRequired;

    public event EventHandler? SessionRevoked;

    public int InvalidateCount { get; private set; }

    public void RaiseTokenRotated() => TokenRotated?.Invoke(this, EventArgs.Empty);

    public void RaiseAuthenticationRequired() => AuthenticationRequired?.Invoke(this, EventArgs.Empty);

    public void RaiseSessionRevoked() => SessionRevoked?.Invoke(this, EventArgs.Empty);

    public string Enqueue(string token)
    {
        _tokens.Enqueue(token);
        return token;
    }

    public Task<string> GetAccessTokenAsync(bool forceRefresh = false, CancellationToken cancellationToken = default) =>
        Task.FromResult(_tokens.Count > 0 ? _tokens.Dequeue() : "test-access-token");

    public Task CompleteLoginAsync(Anex.Contracts.Auth.TokenResponse response, Anex.Contracts.Auth.UserInfoResponse? userInfo, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task<Anex.Contracts.Auth.TokenResponse> RefreshAsync(CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task InvalidateAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        InvalidateCount++;
        return Task.CompletedTask;
    }

    public Task RevokeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task ClearAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<ClientTokenStatus> GetStatusAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new ClientTokenStatus { IsAuthenticated = true, IsAccessTokenValid = true });
}

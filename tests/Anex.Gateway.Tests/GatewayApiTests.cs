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

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Anex.Application.Gateway;
using Anex.Contracts.Auth;
using Anex.Contracts.Catalog;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ModelProtocol = Anex.Domain.ModelProtocol;

namespace Anex.Gateway.Tests;

public sealed class GatewayApiTests : IClassFixture<GatewayFactory>
{
    private readonly GatewayFactory _factory;

    public GatewayApiTests(GatewayFactory factory) => _factory = factory;

    [Fact]
    public async Task HealthAndOpenApiAreAvailableWithoutAuthentication()
    {
        using var client = _factory.CreateClient();
        using var health = await client.GetAsync("/health/live");
        using var openApi = await client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal(HttpStatusCode.OK, openApi.StatusCode);
        var document = await openApi.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(document.GetProperty("paths").EnumerateObject().Count() > 100);
    }

    [Fact]
    public async Task EmployeeApiRequiresAuthenticationAndReturnsTraceId()
    {
        using var client = _factory.CreateClient();
        using var unauthorized = await client.GetAsync("/api/v1/me/models");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        Assert.True(unauthorized.Headers.Contains("X-Trace-Id"));

        var login = await LoginAsync(client, "dev-platform-admin");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/users");
        {
            var content = new StringContent("{}", Encoding.UTF8, "application/json");
            request.Content = content;
            request.Headers.Authorization = new("Bearer", login.AccessToken);
        }
        using var invalid = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var problem = await invalid.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("validation_error", problem.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task EmployeeCannotAccessAdministrativeApis()
    {
        using var client = _factory.CreateClient();
        var login = await LoginAsync(client, "dev-employee");
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/organizations");
        request.Headers.Authorization = new("Bearer", login.AccessToken);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task NativeChatSupportsJsonStreamingAndTraceHeaders()
    {
        using var client = _factory.CreateClient();
        var login = await LoginAsync(client, "dev-platform-admin");
        client.DefaultRequestHeaders.Authorization = new("Bearer", login.AccessToken);
        using var response = await client.PostAsJsonAsync("/v1/chat/completions", new
        {
            model = "company-default",
            messages = new[] { new { role = "user", content = "hello" } }
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.Contains("X-Trace-Id"));
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("mock-chat", json.GetProperty("model").GetString());

        using var streamResponse = await client.PostAsJsonAsync("/v1/chat/completions", new
        {
            model = "company-default",
            messages = new[] { new { role = "user", content = "hello" } },
            stream = true
        });
        Assert.Equal(HttpStatusCode.OK, streamResponse.StatusCode);
        Assert.StartsWith("text/event-stream", streamResponse.Content.Headers.ContentType?.ToString());
        var stream = await streamResponse.Content.ReadAsStringAsync();
        Assert.Contains("data: [DONE]", stream);
        Assert.Contains("chat.completion.chunk", stream);
    }

    [Fact]
    public async Task AnthropicErrorsKeepNativeEnvelope()
    {
        using var client = _factory.CreateClient();
        var login = await LoginAsync(client, "dev-platform-admin");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/v1/messages");
        request.Headers.Authorization = new("Bearer", login.AccessToken);
        request.Content = JsonContent.Create(new { model = "company-default", max_tokens = 10, messages = Array.Empty<object>() });
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("error", error.GetProperty("type").GetString());
        Assert.Equal("protocol_mismatch", error.GetProperty("error").GetProperty("type").GetString());
    }

    [Fact]
    public async Task RefreshTokenRotationDetectsReplayAndRevokesSession()
    {
        using var client = _factory.CreateClient();
        var login = await LoginAsync(client, "dev-platform-admin");
        using var refresh = await client.PostAsJsonAsync("/api/v1/auth/token/refresh", new RefreshTokenRequest(login.RefreshToken!));
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        var rotated = await refresh.Content.ReadFromJsonAsync<TokenResponse>();
        Assert.NotEqual(login.RefreshToken, rotated!.RefreshToken);

        using var replay = await client.PostAsJsonAsync("/api/v1/auth/token/refresh", new RefreshTokenRequest(login.RefreshToken!));
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        using var oldAccess = new HttpRequestMessage(HttpMethod.Get, "/api/v1/me/models");
        oldAccess.Headers.Authorization = new("Bearer", login.AccessToken);
        using var revoked = await client.SendAsync(oldAccess);
        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
    }

    [Fact]
    public async Task AdministrativeAndEmployeeReadSurfacesDoNotReturnServerErrors()
    {
        using var client = _factory.CreateClient();
        var login = await LoginAsync(client, "dev-platform-admin");
        client.DefaultRequestHeaders.Authorization = new("Bearer", login.AccessToken);
        string[] paths =
        [
            "/api/v1/admin/overview", "/api/v1/admin/calls", "/api/v1/admin/calls/analytics",
            "/api/v1/admin/calls/failures", "/api/v1/admin/calls/slow", "/api/v1/admin/calls/models",
            "/api/v1/admin/suppliers", "/api/v1/admin/models", "/api/v1/admin/routing",
            "/api/v1/admin/organizations", "/api/v1/admin/users", "/api/v1/admin/permissions",
            "/api/v1/admin/devices", "/api/v1/admin/devices/metrics", "/api/v1/admin/workloads",
            "/api/v1/admin/resources", "/api/v1/admin/assets", "/api/v1/admin/assets/observations",
            "/api/v1/admin/assets/insights", "/api/v1/admin/costs/summary", "/api/v1/admin/costs/trend",
            "/api/v1/admin/costs/models", "/api/v1/admin/costs/allocations", "/api/v1/admin/costs/budgets",
            "/api/v1/admin/quotas", "/api/v1/admin/quotas/usage", "/api/v1/admin/quotas/rate-limits",
            "/api/v1/admin/security/policies", "/api/v1/admin/security/events", "/api/v1/admin/audit-logs",
            "/api/v1/admin/alerts/rules", "/api/v1/admin/alerts", "/api/v1/admin/config-releases/versions",
            "/api/v1/admin/config-releases", "/api/v1/admin/settings", "/api/v1/admin/config-releases/diagnostics",
            "/api/v1/admin/developer-portal", "/api/v1/me", "/api/v1/me/workspace", "/api/v1/me/models",
            "/api/v1/me/routes", "/api/v1/me/suppliers", "/api/v1/me/usage", "/api/v1/me/quotas",
            "/api/v1/me/budgets", "/api/v1/me/devices", "/api/v1/me/approval-events", "/api/v1/cli/connector/status"
        ];
        foreach (var path in paths)
        {
            using var response = await client.GetAsync(path);
            Assert.True(response.StatusCode != HttpStatusCode.InternalServerError, $"{path}: {await response.Content.ReadAsStringAsync()}");
        }
    }

    [Fact]
    public async Task AuthorizationCodePkceAndDeviceFlowsIssueRotatingTokens()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var start = await client.PostAsJsonAsync("/api/v1/auth/authorize", new Anex.Contracts.Auth.AuthorizationRequest(
            "test-client", "http://127.0.0.1:5173/auth/callback", "openid profile model:invoke offline_access",
            "state", "nonce", "placeholder", "S256", "device", Anex.Contracts.Auth.ClientType.Web));
        start.EnsureSuccessStatusCode();
        var authorization = await start.Content.ReadFromJsonAsync<Anex.Contracts.Auth.AuthorizationStartResponse>();
        var query = QueryHelpers.ParseQuery(new Uri(authorization!.AuthorizationUrl).Query);
        var approval = await client.GetAsync($"/oauth/authorize?request_id={query["request_id"]}");
        Assert.Equal(HttpStatusCode.Redirect, approval.StatusCode);
        var location = approval.Headers.Location!;
        Assert.Equal(authorization.State, QueryHelpers.ParseQuery(location.Query)["state"].ToString());
        var code = QueryHelpers.ParseQuery(location.Query)["code"].ToString();
        var exchanged = await client.PostAsJsonAsync("/api/v1/auth/token", new Anex.Contracts.Auth.TokenRequest(
            "authorization_code", code, "http://127.0.0.1:5173/auth/callback", "test-client", authorization.CodeVerifier));
        exchanged.EnsureSuccessStatusCode();
        var tokens = await exchanged.Content.ReadFromJsonAsync<TokenResponse>();
        Assert.False(string.IsNullOrWhiteSpace(tokens!.RefreshToken));

        var device = await client.PostAsJsonAsync("/api/v1/auth/device/challenge", new Anex.Contracts.Auth.DeviceAuthorizationRequest(
            "test-client", "openid model:invoke", "device", Anex.Contracts.Auth.ClientType.CodeCli));
        device.EnsureSuccessStatusCode();
        var deviceResponse = await device.Content.ReadFromJsonAsync<Anex.Contracts.Auth.DeviceAuthorizationResponse>();
        using (var approveRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/device/approve"))
        {
            approveRequest.Headers.Authorization = new("Bearer", tokens.AccessToken);
            approveRequest.Content = JsonContent.Create(new { userCode = deviceResponse!.UserCode });
            using var approved = await client.SendAsync(approveRequest);
            approved.EnsureSuccessStatusCode();
        }

        var deviceTokens = await client.PostAsJsonAsync("/api/v1/auth/device/token", new Anex.Contracts.Auth.DeviceTokenRequest(
            deviceResponse.DeviceCode, "test-client"));
        deviceTokens.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task OidcDiscoveryAdvertisesPkceDeviceAndNativeFlows()
    {
        using var client = _factory.CreateClient();
        using var response = await client.GetAsync("/.well-known/openid-configuration");
        var document = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("http://localhost/oauth/token", document.GetProperty("token_endpoint").GetString());
        Assert.Contains(document.GetProperty("code_challenge_methods_supported").EnumerateArray(), value => value.GetString() == "S256");
        Assert.Contains("device_code", document.GetProperty("grant_types_supported").ToString());
    }

    private static async Task<TokenResponse> LoginAsync(HttpClient client, string subject)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/development/login", new { subject });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TokenResponse>())!;
    }
}

public sealed class GatewayFactory : WebApplicationFactory<Program>
{
    private readonly string _directory = Path.Combine(Directory.GetCurrentDirectory(), ".artifacts", "gateway-" + Guid.NewGuid().ToString("N"));
    private readonly string _connectionString;
    private readonly string _keys;
    private readonly SqliteConnection _keepAlive;

    public GatewayFactory()
    {
        Directory.CreateDirectory(_directory);
        var databaseName = Guid.NewGuid().ToString("N");
        _connectionString = $"Data Source=file:{databaseName}?mode=memory&cache=shared";
        _keepAlive = new SqliteConnection(_connectionString);
        _keepAlive.Open();
        _keys = Path.Combine(_directory, "keys");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("Database:Provider", "Sqlite")
            .UseSetting("Database:ConnectionString", _connectionString)
            .UseSetting("Database:AutoMigrate", "true")
            .UseSetting("Database:SeedDevelopmentData", "true")
            .UseSetting("Auth:DevelopmentIdentitiesEnabled", "true")
            .UseSetting("Auth:Issuer", "http://localhost")
            .UseSetting("Auth:Authority", string.Empty)
            .UseSetting("Security:KeysDirectory", _keys)
            .UseSetting("Seed:MockUpstreamBaseUrl", "http://127.0.0.1:5022/mock/v1")
            .UseSetting("Models:DefaultTimeoutSeconds", "1")
            .UseSetting("Models:FirstTokenTimeoutSeconds", "30")
            .UseSetting("Observability:Enabled", "false")
            .UseSetting("Cors:AllowedOrigins:0", "http://localhost:5173")
            .UseSetting("Logging:LogLevel:Microsoft.EntityFrameworkCore.Database.Command", "Warning");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IUpstreamTransport>();
            services.RemoveAll<IAuxiliaryUpstreamTransport>();
            services.AddSingleton<IUpstreamTransport, FakeUpstreamTransport>();
            services.AddSingleton<IAuxiliaryUpstreamTransport, FakeAuxiliaryUpstreamTransport>();
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _keepAlive.Dispose();
            SqliteConnection.ClearAllPools();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
        }
    }
}

internal sealed class FakeUpstreamTransport : IUpstreamTransport
{
    public Task<HttpResponseMessage> SendAsync(UpstreamRequest request, CancellationToken cancellationToken = default)
    {
        var stream = request.Body.TryGetProperty("stream", out var value) && value.ValueKind == JsonValueKind.True;
        var raw = request.Body.GetRawText();
        HttpContent content = raw.Contains("slow-stream", StringComparison.Ordinal)
            ? new DelayedHttpContent(StreamContent(request.Protocol).ReadAsStringAsync().GetAwaiter().GetResult(), true)
            : raw.Contains("slow-body", StringComparison.Ordinal)
                ? new DelayedHttpContent(JsonContent(request.Protocol).ReadAsStringAsync().GetAwaiter().GetResult(), false)
                : stream ? StreamContent(request.Protocol) : JsonContent(request.Protocol);
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        response.Headers.Add("X-Trace-Id", request.TraceId);
        return Task.FromResult(response);
    }

    private static HttpContent JsonContent(ModelProtocol protocol)
    {
        var json = protocol switch
        {
            ModelProtocol.AnthropicMessages => "{\"id\":\"msg_test\",\"type\":\"message\",\"role\":\"assistant\",\"content\":[{\"type\":\"text\",\"text\":\"mock\"}],\"model\":\"mock-anthropic\",\"stop_reason\":\"end_turn\",\"usage\":{\"input_tokens\":12,\"output_tokens\":4}}",
            ModelProtocol.OpenAiResponses => "{\"id\":\"resp_test\",\"object\":\"response\",\"created_at\":1,\"status\":\"completed\",\"model\":\"mock-responses\",\"output\":[],\"usage\":{\"input_tokens\":12,\"output_tokens\":4,\"total_tokens\":16}}",
            ModelProtocol.Embeddings => "{\"object\":\"list\",\"data\":[{\"object\":\"embedding\",\"index\":0,\"embedding\":[0.1,0.2]}],\"model\":\"mock-embeddings\",\"usage\":{\"prompt_tokens\":12,\"total_tokens\":12}}",
            ModelProtocol.Rerank => "{\"object\":\"list\",\"results\":[{\"index\":0,\"relevance_score\":0.9}],\"model\":\"mock-rerank\",\"usage\":{\"total_tokens\":12}}",
            _ => "{\"id\":\"chatcmpl_test\",\"object\":\"chat.completion\",\"created\":1,\"model\":\"mock-chat\",\"choices\":[{\"index\":0,\"message\":{\"role\":\"assistant\",\"content\":\"mock\"},\"finish_reason\":\"stop\"}],\"usage\":{\"prompt_tokens\":12,\"completion_tokens\":4,\"total_tokens\":16}}"
        };
        return new StringContent(json, Encoding.UTF8, "application/json");
    }

    private static HttpContent StreamContent(ModelProtocol protocol)
    {
        var body = protocol switch
        {
            ModelProtocol.AnthropicMessages => "event: message_start\ndata: {\"type\":\"message_start\",\"message\":{\"usage\":{\"input_tokens\":12,\"output_tokens\":0}}}\n\nevent: message_delta\ndata: {\"type\":\"message_delta\",\"usage\":{\"output_tokens\":4}}\n\nevent: message_stop\ndata: {\"type\":\"message_stop\"}\n\n",
            ModelProtocol.OpenAiResponses => "event: response.completed\ndata: {\"type\":\"response.completed\",\"response\":{\"usage\":{\"input_tokens\":12,\"output_tokens\":4}}}\n\n",
            _ => "data: {\"id\":\"chatcmpl_test\",\"object\":\"chat.completion.chunk\",\"choices\":[{\"index\":0,\"delta\":{\"content\":\"mock\"}}]}\n\ndata: {\"id\":\"chatcmpl_test\",\"object\":\"chat.completion.chunk\",\"choices\":[],\"usage\":{\"prompt_tokens\":12,\"completion_tokens\":4,\"total_tokens\":16}}\n\ndata: [DONE]\n\n"
        };
        return new StringContent(body, Encoding.UTF8, "text/event-stream");
    }

    private sealed class DelayedHttpContent(string payload, bool stream) : HttpContent
    {
        protected override bool TryComputeLength(out long length)
        {
            length = payload.Length;
            return true;
        }

        protected override Task SerializeToStreamAsync(Stream target, TransportContext? context) =>
            SerializeToStreamAsync(target, context, CancellationToken.None);

        protected override async Task SerializeToStreamAsync(Stream target, TransportContext? context,
            CancellationToken cancellationToken = default)
        {
            Headers.ContentType ??= new System.Net.Http.Headers.MediaTypeHeaderValue(stream ? "text/event-stream" : "application/json");
            if (stream)
            {
                var boundary = payload.IndexOf("\n\n", StringComparison.Ordinal);
                var prefix = Encoding.UTF8.GetBytes(payload[..(boundary + 2)]);
                await target.WriteAsync(prefix, cancellationToken);
                await target.FlushAsync(cancellationToken);
                await Task.Delay(TimeSpan.FromSeconds(2.5), cancellationToken);
                var suffix = Encoding.UTF8.GetBytes(payload[(boundary + 2)..]);
                await target.WriteAsync(suffix, cancellationToken);
                return;
            }

            await Task.Delay(TimeSpan.FromSeconds(2.5), cancellationToken);
            await target.WriteAsync(Encoding.UTF8.GetBytes(payload), cancellationToken);
        }
    }
}

internal sealed class FakeAuxiliaryUpstreamTransport : IAuxiliaryUpstreamTransport
{
    public Task<HttpResponseMessage> SendAsync(AuxiliaryUpstreamRequest request, CancellationToken cancellationToken = default)
    {
        var json = request.Method == HttpMethod.Post && request.Path == "/v1/files"
            ? "{\"id\":\"file-supplier-1\",\"object\":\"file\",\"status\":\"processed\",\"created_at\":1,\"expires_at\":4102444800}"
            : request.Method == HttpMethod.Post && request.Path == "/v1/batches"
                ? "{\"id\":\"batch-upstream-1\",\"status\":\"validating\",\"created_at\":1,\"request_counts\":{\"completed\":0,\"failed\":0,\"total\":2}}"
                : request.Path.EndsWith("/cancel", StringComparison.Ordinal)
                    ? "{\"id\":\"batch-upstream-1\",\"status\":\"cancelled\",\"created_at\":1,\"request_counts\":{\"completed\":0,\"failed\":0,\"total\":2}}"
                    : request.Path.StartsWith("/v1/batches/", StringComparison.Ordinal)
                        ? "{\"id\":\"batch-upstream-1\",\"status\":\"completed\",\"created_at\":1,\"request_counts\":{\"completed\":2,\"failed\":0,\"total\":2},\"output_file_id\":\"file-output-1\",\"completed_at\":2}"
                        : "{\"id\":\"file-supplier-1\",\"object\":\"file\",\"status\":\"processed\",\"created_at\":1}";
        HttpResponseMessage response;
        if (request.Path.EndsWith("/content", StringComparison.Ordinal))
        {
            var batchResult = request.Path.Contains("file-output-1", StringComparison.Ordinal);
            var content = batchResult
                ? "{\"custom_id\":\"1\",\"status\":\"completed\"}\n"
                : "batch input";
            response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(content, Encoding.UTF8, batchResult ? "application/jsonl" : "text/plain")
            };
        }
        else
        {
            response = new HttpResponseMessage(request.Method == HttpMethod.Delete ? HttpStatusCode.OK : HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
        }

        response.Headers.Add("X-Trace-Id", request.TraceId);
        return Task.FromResult(response);
    }
}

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
// Modified to cover identity provider scope and default selection (2026-12-25).
// Modified to test rollback when telemetry outbox publication fails (2026-12-25).
// Modified to verify successful calls retain reservations when telemetry persistence fails (2026-12-29).
// Modified to test transient supplier health recovery (2026-12-25).
// Modified to cover configured personal-route cost selection and failover (2026-12-25).
// Modified to require confirmed supplier policies for personal route targets (2026-12-31).
// Modified to exercise call outcome filters and historical supplier names through HTTP (2026-12-31).
// Modified to verify approval audit permissions and source policy metadata (2026-12-31).
// Modified to cover streaming concurrency permit lifetime (2026-12-25).
// Modified to verify device tokens retain the approving session's authentication context (2026-12-25).
// Modified to cover organization sync conflicts and departed users (2026-12-25).
// Modified to cover cached pricing, currency conversion, and calibrated supplier costs (2026-12-25).
// Modified to verify streaming holds usage reservations until completion (2026-12-25).
// Modified to add scoped API key authentication (2026-12-23).
// Modified to verify persisted role permission removal and nested streaming settlement (2026-12-29).

// Modified for organization and user CRUD tests (2026-12-23).
// Modified to cover multi-provider linking and local-password authentication (2026-12-24).
// Modified to verify scoped sign-in failure metrics exclude other authentication failures (2026-12-29).
// Modified to cover admin-managed identity provider configuration and discovery (2026-12-25).
// Modified to verify reviewed employee transfers and session invalidation (2026-12-31).
// Modified to exercise call analysis and paging with gateway query binding (2026-12-31).
// Modified to verify personal activity API binding, CSV export and model-only usage (2026-12-31).
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Anex.Application.Catalog;
using Anex.Application.Common;
using Anex.Application.Gateway;
using Anex.Application.Iam;
using Anex.Contracts.Auth;
using Anex.Contracts.Catalog;
using Anex.Contracts.Common;
using Anex.Contracts.Identity;
using Anex.Contracts.Telemetry;
using Anex.Core.Primitives;
using Anex.Domain.Catalog;
using Anex.Domain.Iam;
using Anex.Domain.Telemetry;
using Anex.Infrastructure.Jobs;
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
    public async Task AdminCanManageIdentityProvidersWithoutExposingSecrets()
    {
        using var factory = new GatewayFactory { ConfigureOidcProvider = true };
        using var client = factory.CreateClient();
        var admin = await LoginAsync(client, "dev-platform-admin");
        client.DefaultRequestHeaders.Authorization = new("Bearer", admin.AccessToken);

        var initial = await client.GetFromJsonAsync<PagedResponse<IdentityProviderResponse>>(
            "/api/v1/admin/identity-providers", ContractJson.DefaultOptions);
        var seeded = Assert.Single(initial!.Items);
        Assert.Equal("corp-sso", seeded.Id);
        Assert.False(seeded.SecretConfigured);

        using var createdResponse = await client.PostAsJsonAsync("/api/v1/admin/identity-providers",
            new CreateIdentityProviderRequest("feishu", "Feishu", "Feishu", "app-id", "app-secret", null,
                "auth:user.id:read user_profile", true, 1, "tenant-1", null, null, null));
        Assert.Equal(HttpStatusCode.Created, createdResponse.StatusCode);
        var createdBody = await createdResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain("app-secret", createdBody);
        var created = JsonSerializer.Deserialize<IdentityProviderResponse>(createdBody, ContractJson.DefaultOptions)!;
        Assert.Equal("feishu", created.Id);
        Assert.True(created.SecretConfigured);
        Assert.Equal("tenant-1", created.TenantRestriction);

        using var testResponse = await client.PostAsync("/api/v1/admin/identity-providers/feishu/test", null);
        Assert.Equal(HttpStatusCode.OK, testResponse.StatusCode);
        var tested = await testResponse.Content.ReadFromJsonAsync<IdentityProviderTestResponse>(ContractJson.DefaultOptions);
        Assert.True(tested!.Reachable);

        using var updateResponse = await client.PutAsJsonAsync("/api/v1/admin/identity-providers/corp-sso",
            new UpdateIdentityProviderRequest("Corporate SSO", "Oidc", "test-client", null, "https://identity.example",
                "openid profile", false, 0, null, null, null, null));
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var publicProviders = await client.GetFromJsonAsync<AuthProviderDiscoveryResponse>("/api/v1/auth/providers",
            ContractJson.DefaultOptions);
        Assert.Equal("feishu", Assert.Single(publicProviders!.Providers).Id);

        using var reorderResponse = await client.PutAsJsonAsync("/api/v1/admin/identity-providers/order",
            new ReorderIdentityProvidersRequest(["feishu", "corp-sso"]));
        Assert.Equal(HttpStatusCode.OK, reorderResponse.StatusCode);
        var reordered = await reorderResponse.Content.ReadFromJsonAsync<IdentityProviderResponse[]>(ContractJson.DefaultOptions);
        Assert.Equal(["feishu", "corp-sso"], reordered!.Select(provider => provider.Id).ToArray());

        using var employeeClient = factory.CreateClient();
        var employee = await LoginAsync(employeeClient, "dev-employee");
        employeeClient.DefaultRequestHeaders.Authorization = new("Bearer", employee.AccessToken);
        using var forbidden = await employeeClient.GetAsync("/api/v1/admin/identity-providers");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task AuthenticationRateLimitsArePartitionedByCaller()
    {
        using var client = _factory.CreateClient();
        async Task<HttpStatusCode> GetProvidersAsync(string address)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/providers");
            request.Headers.Add("X-Forwarded-For", address);
            using var response = await client.SendAsync(request);
            return response.StatusCode;
        }

        for (var index = 0; index < 60; index++)
        {
            Assert.Equal(HttpStatusCode.OK, await GetProvidersAsync("203.0.113.10"));
        }
        Assert.Equal(HttpStatusCode.TooManyRequests, await GetProvidersAsync("203.0.113.10"));
        Assert.Equal(HttpStatusCode.OK, await GetProvidersAsync("203.0.113.11"));
    }

    [Fact]
    public async Task LocalPasswordLoginAndExternalIdentityBindingRequireConfigurationAndAdmin()
    {
        using var factory = new GatewayFactory
        {
            LocalPasswordEnabled = true,
            ConfigureOidcProvider = true
        };
        using var client = factory.CreateClient();
        var providers = await client.GetFromJsonAsync<AuthProviderDiscoveryResponse>("/api/v1/auth/providers",
            ContractJson.DefaultOptions);
        Assert.True(providers!.LocalPasswordEnabled);
        Assert.Equal("corp-sso", Assert.Single(providers.Providers).Id);

        var admin = await LoginAsync(client, "dev-platform-admin");
        client.DefaultRequestHeaders.Authorization = new("Bearer", admin.AccessToken);
        using var scope = factory.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var employee = unitOfWork.Repository<User>().Query().Single(user => user.Subject == "dev-employee");
        var adminUser = unitOfWork.Repository<User>().Query().Single(user => user.Subject == "dev-platform-admin");
        using (var employeeClient = factory.CreateClient())
        {
            var employeeLogin = await LoginAsync(employeeClient, "dev-employee");
            employeeClient.DefaultRequestHeaders.Authorization = new("Bearer", employeeLogin.AccessToken);
            using var forbiddenLink = await employeeClient.PostAsJsonAsync(
                $"/api/v1/admin/users/{adminUser.Id}/auth/identities",
                new LinkExternalIdentityRequest("corp-sso", "subject-admin", "tenant-123"));
            Assert.Equal(HttpStatusCode.Forbidden, forbiddenLink.StatusCode);
        }

        using var setPassword = await client.PutAsJsonAsync(
            $"/api/v1/admin/users/{employee.Id}/auth/local-password",
            new SetLocalPasswordRequest("a-secure-password"));
        Assert.Equal(HttpStatusCode.OK, setPassword.StatusCode);
        var passwordStatus = await setPassword.Content.ReadFromJsonAsync<LocalPasswordStatus>(ContractJson.DefaultOptions);
        Assert.Equal("EMPLOYEE@ANEX.INVALID", passwordStatus!.Username);

        using var link = await client.PostAsJsonAsync(
            $"/api/v1/admin/users/{employee.Id}/auth/identities",
            new LinkExternalIdentityRequest("corp-sso", "subject-123", "tenant-123"));
        Assert.Equal(HttpStatusCode.Created, link.StatusCode);
        var linked = await link.Content.ReadFromJsonAsync<ExternalIdentitySummary>(ContractJson.DefaultOptions);
        Assert.Equal("subject-123", linked!.Subject);

        using var duplicate = await client.PostAsJsonAsync(
            $"/api/v1/admin/users/{employee.Id}/auth/identities",
            new LinkExternalIdentityRequest("corp-sso", "subject-123", "tenant-123"));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        client.DefaultRequestHeaders.Authorization = null;
        using var passwordLogin = await client.PostAsJsonAsync("/api/v1/auth/password",
            new PasswordLoginRequest("employee@anex.invalid", "a-secure-password"));
        Assert.Equal(HttpStatusCode.OK, passwordLogin.StatusCode);
        Assert.True(passwordLogin.Headers.Contains("Set-Cookie"));
        var token = await passwordLogin.Content.ReadFromJsonAsync<TokenResponse>(ContractJson.DefaultOptions);
        Assert.False(string.IsNullOrWhiteSpace(token!.AccessToken));
        Assert.Null(token.RefreshToken);

        using var wrongPassword = await client.PostAsJsonAsync("/api/v1/auth/password",
            new PasswordLoginRequest("employee@anex.invalid", "incorrect-password"));
        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);

        await scope.ServiceProvider.GetRequiredService<IAuditWriter>().WriteAsync("auth.token.rotate", "Session",
            Guid.NewGuid().ToString(), "Failure", "unrelated-auth-failure", category: "Authentication");
        client.DefaultRequestHeaders.Authorization = new("Bearer", admin.AccessToken);
        var metrics = await client.GetFromJsonAsync<DeviceSecurityMetrics>("/api/v1/admin/devices/metrics",
            ContractJson.DefaultOptions);
        Assert.Equal(1, metrics!.FailedLoginCount);
        var failure = unitOfWork.Repository<Anex.Domain.Security.AuditLog>().Query()
            .Single(log => log.Action == "auth.password.failure");
        Assert.Equal(employee.OrganizationId.ToString(), failure.OrganizationId);
    }

    [Fact]
    public async Task LocalPasswordSignInIsDisabledByDefault()
    {
        using var client = _factory.CreateClient();
        var providers = await client.GetFromJsonAsync<AuthProviderDiscoveryResponse>("/api/v1/auth/providers",
            ContractJson.DefaultOptions);
        Assert.False(providers!.LocalPasswordEnabled);

        using var response = await client.PostAsJsonAsync("/api/v1/auth/password",
            new PasswordLoginRequest("employee@anex.invalid", "a-secure-password"));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ExternalAuthorizationUsesProviderScopesAndSelectsTheOnlyProviderWhenDefaultIsBlank()
    {
        using var factory = new GatewayFactory { ConfigureOidcProvider = true };
        using var client = factory.CreateClient();
        var request = new Anex.Contracts.Auth.AuthorizationRequest("test-client", "http://127.0.0.1:5173/auth/callback",
            "openid profile model:invoke telemetry:write", "state", "nonce", "challenge", "S256", "device", ClientType.Web);

        using var response = await client.PostAsJsonAsync("/api/v1/auth/authorize", request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var start = await response.Content.ReadFromJsonAsync<AuthorizationStartResponse>();
        var query = QueryHelpers.ParseQuery(new Uri(start!.AuthorizationUrl).Query);
        Assert.Equal("openid profile custom-idp-scope", query["scope"].ToString());
    }

    [Fact]
    public async Task TelemetryBatchRollsBackWhenOutboxPublicationFails()
    {
        using var factory = new GatewayFactory { FailTelemetryOutbox = true };
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-employee");
        client.DefaultRequestHeaders.Authorization = new("Bearer", login.AccessToken);
        var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().ReadJwtToken(login.AccessToken);
        string Claim(string name) => token.Claims.Single(claim => claim.Type == name).Value;
        var eventId = Guid.NewGuid().ToString();
        using var payload = JsonDocument.Parse("""{"resource_id":"rollback-test","registered":true}""");
        var envelope = new EventEnvelope(eventId, 1, EventTypes.PromptUsed, DateTimeOffset.UtcNow,
            Claim("sub"), Claim("org_node_id"), Claim("session_id"), Claim("device_id"), null, null,
            TraceId.New(), payload.RootElement.Clone());

        using var response = await client.PostAsJsonAsync("/v1/events/batch", new EventBatchUploadRequest([envelope]),
            ContractJson.DefaultOptions);
        Assert.True(response.StatusCode == HttpStatusCode.InternalServerError, await response.Content.ReadAsStringAsync());

        using var scope = factory.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        Assert.False(unitOfWork.Repository<UsageEvent>().Query().Any(item => item.EventId == eventId));
        Assert.False(unitOfWork.Repository<Anex.Domain.Configuration.OutboxEvent>().Query()
            .Any(item => item.EventType == "telemetry.batch-accepted"));
    }

    [Fact]
    public async Task SuccessfulInvocationKeepsReservationWhenTelemetryPersistenceFails()
    {
        using var factory = new GatewayFactory { FailTelemetryOutbox = true };
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-employee");
        client.DefaultRequestHeaders.Authorization = new("Bearer", login.AccessToken);

        using var response = await client.PostAsJsonAsync("/v1/chat/completions", new
        {
            model = "company-default",
            max_tokens = 20,
            messages = new[] { new { role = "user", content = "hello" } }
        });

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var traceId = response.Headers.GetValues("X-Trace-Id").Single();
        using var scope = factory.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        Assert.False(unitOfWork.Repository<CallRecord>().Query().Any(item => item.TraceId == traceId));
        var reservation = Assert.Single(unitOfWork.Repository<Anex.Domain.Cost.UsageReservation>().Query()
            .Where(item => item.Status == Anex.Domain.Cost.UsageReservation.ReservedStatus));
        Assert.NotEqual(Guid.Empty, reservation.Id);
        Assert.True(reservation.HasPendingSettlement);
        Assert.False(string.IsNullOrWhiteSpace(reservation.PendingCallJson));
        Assert.False(string.IsNullOrWhiteSpace(reservation.PendingSettlementJson));
        var now = DateTimeOffset.UtcNow;
        var budget = unitOfWork.Repository<Anex.Domain.Cost.Budget>().Query()
            .Single(item => item.OrganizationId == reservation.OrganizationId && item.PeriodStart <= now &&
                item.PeriodEnd > now);
        Assert.True(budget.ReservedAmount > 0);
    }

    [Fact]
    public async Task TransientSupplierHealthFailureDoesNotDisablePersonalRoute()
    {
        using var factory = new GatewayFactory { UseControllableSupplierProbe = true };
        using var client = factory.CreateClient();
        Guid supplierId;
        Guid routeId;
        using (var scope = factory.Services.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var employee = unitOfWork.Repository<User>().Query().Single(item => item.Subject == "dev-employee");
            var supplier = new Anex.Domain.Catalog.PersonalSupplier(Guid.NewGuid(), employee.Id, "Personal",
                ModelProtocol.OpenAiCompletions, new Uri("http://127.0.0.1:8787/v1"), "BearerToken", "protected");
            supplier.AddModel("model", "upstream", 1, 2, "CNY", 4096);
            var route = new Anex.Domain.Routing.PersonalRoute(Guid.NewGuid(), employee.Id, "model",
                Anex.Domain.RouteStrategy.Priority, supplier.Id, supplier.Models.Single().Id, null, null);
            await unitOfWork.Repository<Anex.Domain.Catalog.PersonalSupplier>().AddAsync(supplier);
            await unitOfWork.Repository<Anex.Domain.Routing.PersonalRoute>().AddAsync(route);
            await unitOfWork.SaveChangesAsync();
            supplierId = supplier.Id;
            routeId = route.Id;
        }

        var probe = factory.Services.GetRequiredService<ControllableSupplierProbe>();
        using var jobScope = factory.Services.CreateScope();
        var job = jobScope.ServiceProvider.GetRequiredService<IHealthCheckJob>();
        probe.Healthy = false;
        await job.ExecuteAsync();
        using (var scope = factory.Services.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            Assert.False((await unitOfWork.Repository<Anex.Domain.Catalog.PersonalSupplier>().FindAsync(supplierId))!.Healthy);
            Assert.True((await unitOfWork.Repository<Anex.Domain.Routing.PersonalRoute>().FindAsync(routeId))!.IsUsable);
        }

        var login = await LoginAsync(client, "dev-employee");
        client.DefaultRequestHeaders.Authorization = new("Bearer", login.AccessToken);
        using (var testResponse = await client.PostAsync($"/api/v1/me/suppliers/{supplierId}/test", null))
        {
            Assert.True(testResponse.IsSuccessStatusCode, await testResponse.Content.ReadAsStringAsync());
        }

        using (var scope = factory.Services.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            Assert.False((await unitOfWork.Repository<Anex.Domain.Catalog.PersonalSupplier>().FindAsync(supplierId))!.Healthy);
            Assert.True((await unitOfWork.Repository<Anex.Domain.Routing.PersonalRoute>().FindAsync(routeId))!.IsUsable);
        }

        probe.Healthy = true;
        await job.ExecuteAsync();
        using var finalScope = factory.Services.CreateScope();
        var finalUnitOfWork = finalScope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        Assert.True((await finalUnitOfWork.Repository<Anex.Domain.Catalog.PersonalSupplier>().FindAsync(supplierId))!.Healthy);
        Assert.True((await finalUnitOfWork.Repository<Anex.Domain.Routing.PersonalRoute>().FindAsync(routeId))!.IsUsable);
    }

    [Fact]
    public async Task PersonalRoutingUsesEstimatedCostAndOnlyConfiguredOffersForFailover()
    {
        using var factory = new GatewayFactory();
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-employee");
        client.DefaultRequestHeaders.Authorization = new("Bearer", login.AccessToken);
        Guid backupId;
        using (var scope = factory.Services.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var employee = unitOfWork.Repository<User>().Query().Single(item => item.Subject == "dev-employee");
            var primary = new Anex.Domain.Catalog.PersonalSupplier(Guid.NewGuid(), employee.Id, "Primary",
                ModelProtocol.OpenAiCompletions, new Uri("http://127.0.0.1:5022/v1"), "BearerToken", "protected");
            primary.ConfirmPolicy(false, DateTimeOffset.UtcNow);
            primary.AddModel("company-default", "configured-primary", 10, 10, "CNY", 4096);
            primary.AddModel("other", "unconfigured-primary", 0, 0, "CNY", 4096);
            var backup = new Anex.Domain.Catalog.PersonalSupplier(Guid.NewGuid(), employee.Id, "Backup",
                ModelProtocol.OpenAiCompletions, new Uri("http://127.0.0.1:5022/v1"), "BearerToken", "protected");
            backup.ConfirmPolicy(false, DateTimeOffset.UtcNow);
            backupId = backup.Id;
            backup.AddModel("other", "unconfigured-backup", 0, 0, "CNY", 4096);
            backup.AddModel("company-default", "configured-backup", 1, 1, "CNY", 4096);
            var route = new Anex.Domain.Routing.PersonalRoute(Guid.NewGuid(), employee.Id, "company-default",
                Anex.Domain.RouteStrategy.LowestCost, primary.Id, primary.Models.First().Id,
                backup.Id, backup.Models.Last().Id);
            await unitOfWork.Repository<Anex.Domain.Catalog.PersonalSupplier>().AddAsync(primary);
            await unitOfWork.Repository<Anex.Domain.Catalog.PersonalSupplier>().AddAsync(backup);
            await unitOfWork.Repository<Anex.Domain.Routing.PersonalRoute>().AddAsync(route);
            await unitOfWork.SaveChangesAsync();
        }

        var transport = (FakeUpstreamTransport)factory.Services.GetRequiredService<IUpstreamTransport>();
        transport.FailedUpstreamModel = "configured-backup";
        using var response = await client.PostAsJsonAsync("/v1/chat/completions", new
        {
            model = "company-default",
            max_tokens = 20,
            messages = new[] { new { role = "user", content = "hello" } }
        });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        Assert.Equal(new[] { "configured-backup", "configured-primary" }, transport.RequestedModels.ToArray());

        using (var scope = factory.Services.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var backup = unitOfWork.Repository<Anex.Domain.Catalog.PersonalSupplier>().Query().Single(item => item.Id == backupId);
            backup.UpdateConnection(backup.Name, backup.Endpoint, backup.AuthenticationMode, null,
                Anex.Domain.EntityStatus.Enabled, false, DateTimeOffset.UtcNow);
            await unitOfWork.SaveChangesAsync();
        }
        using var afterRevocation = await client.PostAsJsonAsync("/v1/chat/completions", new
        {
            model = "company-default",
            max_tokens = 20,
            messages = new[] { new { role = "user", content = "hello" } }
        });
        Assert.True(afterRevocation.IsSuccessStatusCode, await afterRevocation.Content.ReadAsStringAsync());
        Assert.Equal(new[] { "configured-backup", "configured-primary", "configured-primary" }, transport.RequestedModels.ToArray());
    }

    [Fact]
    public async Task StreamingInvocationHoldsSupplierPermitUntilCompletion()
    {
        using var factory = new GatewayFactory { UseRecordingConcurrencyLimiter = true };
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-employee");
        var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().ReadJwtToken(login.AccessToken);
        Guid budgetId;
        decimal budgetBefore;
        using (var setupScope = factory.Services.CreateScope())
        {
            var setupUnitOfWork = setupScope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var employee = setupUnitOfWork.Repository<User>().Query().Single(item => item.Subject == "dev-employee");
            var now = DateTimeOffset.UtcNow;
            var budget = setupUnitOfWork.Repository<Anex.Domain.Cost.Budget>().Query()
                .Single(item => item.OrganizationId == employee.OrganizationId && item.PeriodStart <= now && item.PeriodEnd > now);
            budgetId = budget.Id;
            budgetBefore = budget.UsedAmount;
        }

        using var scope = factory.Services.CreateScope();
        var accessor = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Http.IHttpContextAccessor>();
        accessor.HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext
        {
            User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(token.Claims, "test"))
        };
        var invocations = scope.ServiceProvider.GetRequiredService<IModelInvocationService>();
        var limiter = factory.Services.GetRequiredService<RecordingConcurrencyLimiter>();
        using var body = JsonDocument.Parse("""{"model":"company-default","stream":true,"max_tokens":20,"messages":[{"role":"user","content":"hello"}]}""");
        var result = await invocations.InvokeAsync(new ModelInvocationRequest("/v1/chat/completions",
            ModelProtocol.OpenAiCompletions, body.RootElement.Clone(), true, TraceId.New().ToString(), null,
            new Dictionary<string, string>()));
        Assert.True(result.IsSuccess, result.Error?.ToString());
        var key = Assert.Single(limiter.Entered);
        Assert.Empty(limiter.Exited);
        using (var heldScope = factory.Services.CreateScope())
        {
            var heldBudget = heldScope.ServiceProvider.GetRequiredService<IUnitOfWork>()
                .Repository<Anex.Domain.Cost.Budget>().Query().Single(item => item.Id == budgetId);
            Assert.True(heldBudget.ReservedAmount > 0);
            Assert.Equal(budgetBefore, heldBudget.UsedAmount);
        }

        var completion = await invocations.CompleteStreamingAsync(result.Value, new StreamingUsage(12, 4), true, false);
        Assert.True(completion.IsSuccess, completion.Error?.ToString());
        Assert.Equal(key, Assert.Single(limiter.Exited));
        using (var settledScope = factory.Services.CreateScope())
        {
            var settledUnitOfWork = settledScope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var settledBudget = settledUnitOfWork.Repository<Anex.Domain.Cost.Budget>().Query().Single(item => item.Id == budgetId);
            Assert.Equal(0m, settledBudget.ReservedAmount);
            Assert.True(settledBudget.UsedAmount > budgetBefore);
            var reservation = settledUnitOfWork.Repository<Anex.Domain.Cost.UsageReservation>().Query()
                .Single(item => item.OrganizationId == settledBudget.OrganizationId);
            Assert.Equal(Anex.Domain.Cost.UsageReservation.SettledStatus, reservation.Status);
        }

        accessor.HttpContext = null;
    }

    [Fact]
    public async Task InvocationUsesCachedPriceLockedRateAndCalibratedSupplierCost()
    {
        using var factory = new GatewayFactory();
        using var client = factory.CreateClient();
        Guid organizationId;
        decimal budgetBefore;
        using (var scope = factory.Services.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var clock = scope.ServiceProvider.GetRequiredService<IApplicationClock>();
            var model = unitOfWork.Repository<Anex.Domain.Catalog.ModelDefinition>().Query(m => m.Prices)
                .Single(m => m.Code == "company-default");
            await unitOfWork.Repository<Anex.Domain.Catalog.ModelPrice>().AddAsync(new Anex.Domain.Catalog.ModelPrice
            {
                Id = Guid.NewGuid(),
                ModelId = model.Id,
                InputPerMillion = 2m,
                OutputPerMillion = 4m,
                CachedInputPerMillion = 0.5m,
                Currency = "USD",
                EffectiveFrom = clock.UtcNow
            });
            var employee = unitOfWork.Repository<User>().Query().Single(item => item.Subject == "dev-employee");
            organizationId = employee.OrganizationId;
            await unitOfWork.Repository<Anex.Domain.Cost.ExchangeRate>().AddAsync(new Anex.Domain.Cost.ExchangeRate
            {
                BaseCurrency = "USD",
                QuoteCurrency = "CNY",
                Rate = 7m,
                EffectiveAt = clock.UtcNow.AddMinutes(-10)
            });
            await unitOfWork.Repository<Anex.Domain.Cost.ExchangeRate>().AddAsync(new Anex.Domain.Cost.ExchangeRate
            {
                BaseCurrency = "EUR",
                QuoteCurrency = "CNY",
                Rate = 8m,
                EffectiveAt = clock.UtcNow.AddMinutes(-10)
            });
            await unitOfWork.SaveChangesAsync();
            budgetBefore = unitOfWork.Repository<Anex.Domain.Cost.Budget>().Query()
                .Single(b => b.OrganizationId == organizationId && b.PeriodStart <= clock.UtcNow && b.PeriodEnd > clock.UtcNow)
                .UsedAmount;
        }

        var transport = (FakeUpstreamTransport)factory.Services.GetRequiredService<IUpstreamTransport>();
        transport.CachedInputTokens = 8;
        transport.SupplierReportedCost = 0.001m;
        transport.SupplierReportedCurrency = "EUR";
        var login = await LoginAsync(client, "dev-employee");
        client.DefaultRequestHeaders.Authorization = new("Bearer", login.AccessToken);
        using (var response = await client.PostAsJsonAsync("/v1/chat/completions", new
        {
            model = "company-default",
            max_tokens = 20,
            messages = new[] { new { role = "user", content = "hello" } }
        }))
        {
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        }

        using (var scope = factory.Services.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var call = unitOfWork.Repository<CallRecord>().Query().Single(item => item.ModelCode == "company-default");
            Assert.Equal("USD", call.Currency);
            Assert.Equal("CNY", call.BaseCurrency);
            Assert.Equal(7m, call.ExchangeRate);
            Assert.Equal(0.000028m, call.EstimatedCost);
            Assert.Equal(0.008m, Math.Round(call.NormalizedCost, 9));
            Assert.Equal(0.000084m, Math.Round(call.NormalizedCachedSavings, 9));
            Assert.Equal(Math.Round(0.001m * 8m / 7m, 12), Math.Round(call.SupplierReportedCost!.Value, 12));
            var checkTime = DateTimeOffset.UtcNow;
            var budget = unitOfWork.Repository<Anex.Domain.Cost.Budget>().Query()
                .Single(b => b.OrganizationId == organizationId && b.PeriodStart <= checkTime && b.PeriodEnd > checkTime);
            Assert.Equal(0.008m, Math.Round(budget.UsedAmount - budgetBefore, 9));
        }

        client.DefaultRequestHeaders.Authorization = null;
        var admin = await LoginAsync(client, "dev-platform-admin");
        client.DefaultRequestHeaders.Authorization = new("Bearer", admin.AccessToken);
        var from = Uri.EscapeDataString(DateTimeOffset.UtcNow.AddHours(-1).ToString("O"));
        var to = Uri.EscapeDataString(DateTimeOffset.UtcNow.AddHours(1).ToString("O"));
        using var summaryResponse = await client.GetAsync($"/api/v1/admin/costs/summary?from={from}&to={to}");
        Assert.True(summaryResponse.IsSuccessStatusCode, await summaryResponse.Content.ReadAsStringAsync());
        var summary = await summaryResponse.Content.ReadFromJsonAsync<Anex.Contracts.Cost.CostSummary>(ContractJson.DefaultOptions);
        Assert.Equal("CNY", summary!.Currency);
        Assert.Equal(0.008m, Math.Round(summary.EstimatedCost, 9));
        Assert.Equal(0.000084m, Math.Round(summary.CachedTokenSavings.Amount, 9));
    }

    [Fact]
    public async Task InvocationRejectsPricedModelWhenExchangeRateIsMissing()
    {
        using var factory = new GatewayFactory();
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-employee");
        client.DefaultRequestHeaders.Authorization = new("Bearer", login.AccessToken);
        using (var scope = factory.Services.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var clock = scope.ServiceProvider.GetRequiredService<IApplicationClock>();
            var model = unitOfWork.Repository<Anex.Domain.Catalog.ModelDefinition>().Query(m => m.Prices)
                .Single(m => m.Code == "company-default");
            await unitOfWork.Repository<Anex.Domain.Catalog.ModelPrice>().AddAsync(new Anex.Domain.Catalog.ModelPrice
            {
                Id = Guid.NewGuid(),
                ModelId = model.Id,
                InputPerMillion = 2m,
                OutputPerMillion = 4m,
                CachedInputPerMillion = 0.5m,
                Currency = "USD",
                EffectiveFrom = clock.UtcNow
            });
            await unitOfWork.SaveChangesAsync();
        }

        var transport = (FakeUpstreamTransport)factory.Services.GetRequiredService<IUpstreamTransport>();
        using var response = await client.PostAsJsonAsync("/v1/chat/completions", new
        {
            model = "company-default",
            max_tokens = 20,
            messages = new[] { new { role = "user", content = "hello" } }
        });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Empty(transport.RequestedModels);
    }

    [Fact]
    public async Task OrganizationSyncTimeoutMarksTheRunAsFailed()
    {
        using var factory = new GatewayFactory();
        using var scope = factory.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var run = new OrganizationSyncRun(Guid.NewGuid(), "HrApi", "Manual", DateTimeOffset.UtcNow);
        await unitOfWork.Repository<OrganizationSyncRun>().AddAsync(run);
        await unitOfWork.SaveChangesAsync();
        using var http = new HttpClient(new TimeoutResponseHandler());
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["OrganizationSync:Endpoint"] = "https://hr.example/sync" }).Build();
        var job = new Anex.Infrastructure.Jobs.OrganizationSyncJob(unitOfWork, new FixedHttpClientFactory(http), configuration,
            scope.ServiceProvider.GetRequiredService<IApplicationClock>(), scope.ServiceProvider.GetRequiredService<IAuditWriter>());

        await Assert.ThrowsAsync<TaskCanceledException>(() => job.ExecuteAsync(run.Id));

        var failed = await unitOfWork.Repository<OrganizationSyncRun>().FindAsync(run.Id);
        Assert.Equal("Failed", failed!.Status);
        Assert.Equal("sync-failed", failed.ErrorCode);
        Assert.NotNull(failed.CompletedAt);
    }

    [Fact]
    public async Task OrganizationSyncPreservesConflictsUntilAnAuthorizedDecision()
    {
        using var factory = new GatewayFactory();
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-platform-admin");
        client.DefaultRequestHeaders.Authorization = new("Bearer", login.AccessToken);
        Guid organizationId;
        Guid apiKeyId;
        using (var scope = factory.Services.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var organization = new Organization(Guid.NewGuid(), "Local name", "SYNC-TEST", null, 0, "sync-test");
            await unitOfWork.Repository<Organization>().AddAsync(organization);
            var user = unitOfWork.Repository<User>().Query().Single(item => item.Subject == "dev-employee");
            var apiKey = new ApiKey(Guid.NewGuid(), "test", user.Id, null, user.OrganizationId,
                "test-prefix", "test-hash", "model.invoke", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(1));
            await unitOfWork.Repository<ApiKey>().AddAsync(apiKey);
            await unitOfWork.SaveChangesAsync();
            organizationId = organization.Id;
            apiKeyId = apiKey.Id;
        }

        async Task SyncAsync(string sourceName)
        {
            using var scope = factory.Services.CreateScope();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var run = new OrganizationSyncRun(Guid.NewGuid(), "HrApi", "Manual", DateTimeOffset.UtcNow);
            await unitOfWork.Repository<OrganizationSyncRun>().AddAsync(run);
            await unitOfWork.SaveChangesAsync();
            var payload = JsonSerializer.Serialize(new
            {
                organizations = new[] { new { externalId = "sync-test", name = sourceName, code = "SYNC-TEST" } },
                users = new[] { new { subject = "dev-employee", orgExternalId = "missing", status = "departed" } }
            });
            using var http = new HttpClient(new FixedResponseHandler(payload));
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { ["OrganizationSync:Endpoint"] = "https://hr.example/sync" }).Build();
            var job = new Anex.Infrastructure.Jobs.OrganizationSyncJob(unitOfWork, new FixedHttpClientFactory(http), configuration,
                scope.ServiceProvider.GetRequiredService<IApplicationClock>(), scope.ServiceProvider.GetRequiredService<IAuditWriter>());
            await job.ExecuteAsync(run.Id);
        }

        await SyncAsync("Source name");
        Guid conflictId;
        using (var scope = factory.Services.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var organization = (await unitOfWork.Repository<Organization>().FindAsync(organizationId))!;
            Assert.Equal("Local name", organization.Name);
            Assert.True(organization.SyncConflictPending);
            conflictId = unitOfWork.Repository<Anex.Domain.Iam.OrganizationSyncConflict>().Query()
                .Single(item => item.EntityId == organizationId.ToString()).Id;
            Assert.Equal(Anex.Domain.EntityStatus.Disabled,
                unitOfWork.Repository<User>().Query().Single(item => item.Subject == "dev-employee").Status);
            Assert.Equal(Anex.Domain.EntityStatus.Disabled,
                (await unitOfWork.Repository<ApiKey>().FindAsync(apiKeyId))!.Status);
        }

        await SyncAsync("Source name updated");
        using (var scope = factory.Services.CreateScope())
        {
            var conflict = await scope.ServiceProvider.GetRequiredService<IUnitOfWork>()
                .Repository<Anex.Domain.Iam.OrganizationSyncConflict>().FindAsync(conflictId);
            Assert.Equal("Source name updated", conflict!.SourceValue);
        }
        using (var response = await client.PostAsJsonAsync("/api/v1/admin/organizations/sync-conflicts/resolve",
                   new ResolveOrganizationConflictRequest(conflictId.ToString(), OrganizationConflictResolution.ManualOverride)))
        {
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        }
        await SyncAsync("Source name updated");
        using (var scope = factory.Services.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var organization = (await unitOfWork.Repository<Organization>().FindAsync(organizationId))!;
            Assert.Equal("Local name", organization.Name);
            Assert.False(organization.SyncConflictPending);
            Assert.Single(unitOfWork.Repository<Anex.Domain.Iam.OrganizationSyncConflict>().Query()
                .Where(item => item.EntityId == organizationId.ToString()));
        }

        await SyncAsync("New source name");
        using (var scope = factory.Services.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            conflictId = unitOfWork.Repository<Anex.Domain.Iam.OrganizationSyncConflict>().Query()
                .Single(item => item.EntityId == organizationId.ToString() && item.ResolvedAt == null).Id;
        }
        using (var response = await client.PostAsJsonAsync("/api/v1/admin/organizations/sync-conflicts/resolve",
                   new ResolveOrganizationConflictRequest(conflictId.ToString(), OrganizationConflictResolution.AuthoritativeSourceWins)))
        {
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        }
        using var finalScope = factory.Services.CreateScope();
        var finalOrganization = await finalScope.ServiceProvider.GetRequiredService<IUnitOfWork>()
            .Repository<Organization>().FindAsync(organizationId);
        Assert.Equal("New source name", finalOrganization!.Name);
        Assert.False(finalOrganization.SyncConflictPending);
    }

    [Fact]
    public async Task ExternalIdentityMustBeExplicitlyLinkedEvenWhenEmailMatches()
    {
        using var factory = new GatewayFactory { ConfigureOidcProvider = true };
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var admin = await LoginAsync(client, "dev-platform-admin");
        client.DefaultRequestHeaders.Authorization = new("Bearer", admin.AccessToken);

        var request = new Anex.Contracts.Auth.AuthorizationRequest("test-client", "http://127.0.0.1:5173/auth/callback",
            "openid profile model:invoke offline_access", "ignored-state", "ignored-nonce",
            "ignored-challenge", "S256", "device", ClientType.Web, ProviderId: "corp-sso");
        using var startResponse = await client.PostAsJsonAsync("/api/v1/auth/authorize", request);
        Assert.Equal(HttpStatusCode.OK, startResponse.StatusCode);
        var start = await startResponse.Content.ReadFromJsonAsync<AuthorizationStartResponse>();

        using var unlinked = await client.GetAsync(
            $"/oauth/authorize/callback?code=provider-code&state={Uri.EscapeDataString(start!.State)}");
        Assert.Equal(HttpStatusCode.Forbidden, unlinked.StatusCode);

        using var scope = factory.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var employee = unitOfWork.Repository<User>().Query().Single(user => user.Subject == "dev-employee");
        using var link = await client.PostAsJsonAsync(
            $"/api/v1/admin/users/{employee.Id}/auth/identities",
            new LinkExternalIdentityRequest("corp-sso", "external-subject", "external-tenant"));
        Assert.Equal(HttpStatusCode.Created, link.StatusCode);

        using var callback = await client.GetAsync(
            $"/oauth/authorize/callback?code=provider-code&state={Uri.EscapeDataString(start.State)}");
        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        var callbackParameters = QueryHelpers.ParseQuery(callback.Headers.Location!.Query);
        var authorizationCode = callbackParameters["code"].ToString();
        using var tokenResponse = await client.PostAsJsonAsync("/api/v1/auth/token",
            new TokenRequest("authorization_code", authorizationCode, request.RedirectUri, request.ClientId,
                start.CodeVerifier));
        Assert.Equal(HttpStatusCode.OK, tokenResponse.StatusCode);
        var tokens = await tokenResponse.Content.ReadFromJsonAsync<TokenResponse>();
        var claims = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().ReadJwtToken(tokens!.AccessToken).Claims;
        Assert.Equal(FakeExternalIdentityClient.AuthenticationTime.ToUnixTimeSeconds().ToString(),
            claims.Single(claim => claim.Type == "auth_time").Value);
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
    public async Task UpdatingARoleRemovesPersistedPermissions()
    {
        using var client = _factory.CreateClient();
        var login = await LoginAsync(client, "dev-platform-admin");
        client.DefaultRequestHeaders.Authorization = new("Bearer", login.AccessToken);
        using var create = await client.PostAsJsonAsync("/api/v1/admin/permissions/roles",
            new CreateRoleRequest("Temporary custom role", null,
                [Anex.Domain.Permissions.UserRead, Anex.Domain.Permissions.SessionRead]));
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var role = await create.Content.ReadFromJsonAsync<RoleSummary>(ContractJson.DefaultOptions);
        Assert.NotNull(role);

        using var update = await client.PutAsJsonAsync($"/api/v1/admin/permissions/roles/{role!.Id}",
            new UpdateRoleRequest("Updated custom role", "Updated description", [Anex.Domain.Permissions.UserRead]));
        Assert.True(update.StatusCode == HttpStatusCode.OK, await update.Content.ReadAsStringAsync());
        var updated = await update.Content.ReadFromJsonAsync<RoleSummary>(ContractJson.DefaultOptions);
        Assert.Equal("Updated custom role", updated!.Name);
        Assert.Equal("Updated description", updated.Description);
        using var scope = _factory.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var roleId = Guid.Parse(role.Id);
        Assert.Equal([Anex.Domain.Permissions.UserRead],
            unitOfWork.Repository<RolePermission>().Query().Where(permission => permission.RoleId == roleId)
                .Select(permission => permission.Permission).ToArray());
        using var clear = await client.PutAsJsonAsync($"/api/v1/admin/permissions/roles/{role.Id}",
            new UpdateRoleRequest("Updated custom role", "Updated description", []));
        Assert.True(clear.StatusCode == HttpStatusCode.OK, await clear.Content.ReadAsStringAsync());
        Assert.False(unitOfWork.Repository<RolePermission>().Query().Any(permission => permission.RoleId == roleId));
    }

    [Theory]
    [InlineData("/v1/responses", "company-responses")]
    [InlineData("/v1/messages", "company-anthropic")]
    public async Task NativeStreamingUsageIsSettledFromNestedProtocolEvents(string path, string model)
    {
        using var client = _factory.CreateClient();
        var login = await LoginAsync(client, "dev-platform-admin");
        client.DefaultRequestHeaders.Authorization = new("Bearer", login.AccessToken);
        object payload = path == "/v1/messages"
            ? new { model, max_tokens = 10, messages = new[] { new { role = "user", content = "hello" } }, stream = true }
            : new { model, input = "hello", stream = true };
        using var response = await client.PostAsJsonAsync(path, payload);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await response.Content.ReadAsStringAsync();
        var traceId = response.Headers.GetValues("X-Trace-Id").Single();
        using var scope = _factory.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var call = unitOfWork.Repository<CallRecord>().Query().Single(record => record.TraceId == traceId);
        Assert.Equal(12, call.InputTokens);
        Assert.Equal(4, call.OutputTokens);
    }

    [Fact]
    public async Task DuplicateModelCodesResolveTheRequestedProtocolAndRoute()
    {
        using var factory = new GatewayFactory();
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-platform-admin");
        client.DefaultRequestHeaders.Authorization = new("Bearer", login.AccessToken);
        using (var scope = factory.Services.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var anthropic = unitOfWork.Repository<ModelDefinition>().Query().Single(model => model.Code == "company-anthropic");
            var responses = unitOfWork.Repository<ModelDefinition>().Query().Single(model => model.Code == "company-responses");
            anthropic.Rename("shared-model", anthropic.DisplayName, anthropic.Version, DateTimeOffset.UtcNow);
            responses.Rename("shared-model", responses.DisplayName, responses.Version, DateTimeOffset.UtcNow);
            await unitOfWork.SaveChangesAsync();
        }

        using var response = await client.PostAsJsonAsync("/v1/responses", new { model = "shared-model", input = "hello" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var transport = (FakeUpstreamTransport)factory.Services.GetRequiredService<IUpstreamTransport>();
        Assert.Contains("mock-responses", transport.RequestedModels);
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
    public async Task ApiKeysAuthenticateScopedModelCallsAndRemainRevocable()
    {
        using var client = _factory.CreateClient();
        var login = await LoginAsync(client, "dev-platform-admin");
        client.DefaultRequestHeaders.Authorization = new("Bearer", login.AccessToken);

        using var create = await client.PostAsJsonAsync("/api/v1/me/api-keys", new CreateApiKeyRequest(
            "integration-key", ["model:invoke", "model:read"]));
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<CreateApiKeyResponse>(ContractJson.DefaultOptions);
        Assert.NotNull(created);
        Assert.StartsWith("anx_sk_", created!.Secret);
        Assert.Equal("integration-key", created.ApiKey.Name);
        Assert.Equal(["model:invoke", "model:read"], created.ApiKey.Scopes);
        Assert.Equal(EntityStatus.Active, created.ApiKey.Status);

        using var list = await client.GetAsync("/api/v1/me/api-keys");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        var listed = await list.Content.ReadFromJsonAsync<PagedResponse<ApiKeySummary>>(ContractJson.DefaultOptions);
        var listedKey = Assert.Single(listed!.Items, key => key.Id == created.ApiKey.Id);
        Assert.Equal(created.ApiKey.KeyPrefix, listedKey.KeyPrefix);
        Assert.DoesNotContain(created.Secret, await list.Content.ReadAsStringAsync());

        using var keyClient = _factory.CreateClient();
        using var modelsRequest = new HttpRequestMessage(HttpMethod.Get, "/v1/models");
        modelsRequest.Headers.Add("X-API-Key", created.Secret);
        using var modelsResponse = await keyClient.SendAsync(modelsRequest);
        Assert.True(modelsResponse.StatusCode == HttpStatusCode.OK,
            $"{modelsResponse.StatusCode}: {await modelsResponse.Content.ReadAsStringAsync()}");

        using var chatRequest = new HttpRequestMessage(HttpMethod.Post, "/v1/chat/completions");
        chatRequest.Headers.Authorization = new("Bearer", created.Secret);
        chatRequest.Content = JsonContent.Create(new
        {
            model = "company-default",
            messages = new[] { new { role = "user", content = "hello from api key" } }
        });
        using var chatResponse = await keyClient.SendAsync(chatRequest);
        Assert.True(chatResponse.StatusCode == HttpStatusCode.OK,
            $"{chatResponse.StatusCode}: {await chatResponse.Content.ReadAsStringAsync()}");
        Assert.True(chatResponse.Headers.Contains("X-Trace-Id"));

        using var adminRequest = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/users");
        adminRequest.Headers.Add("X-API-Key", created.Secret);
        using var adminResponse = await keyClient.SendAsync(adminRequest);
        Assert.Equal(HttpStatusCode.Forbidden, adminResponse.StatusCode);

        using var manageRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/me/api-keys");
        manageRequest.Headers.Add("X-API-Key", created.Secret);
        manageRequest.Content = JsonContent.Create(new { name = "nested" });
        using var manageResponse = await keyClient.SendAsync(manageRequest);
        Assert.Equal(HttpStatusCode.Forbidden, manageResponse.StatusCode);

        using var invalidScope = await client.PostAsJsonAsync("/api/v1/me/api-keys", new CreateApiKeyRequest(
            "escalated", ["platform:admin"]));
        Assert.Equal(HttpStatusCode.BadRequest, invalidScope.StatusCode);

        using var revoke = await client.PostAsJsonAsync($"/api/v1/me/api-keys/{created.ApiKey.Id}/revoke",
            new RevokeApiKeyRequest("test-complete"));
        Assert.Equal(HttpStatusCode.OK, revoke.StatusCode);
        var revoked = await revoke.Content.ReadFromJsonAsync<ApiKeySummary>(ContractJson.DefaultOptions);
        Assert.Equal(EntityStatus.Disabled, revoked!.Status);

        using var revokedRequest = new HttpRequestMessage(HttpMethod.Get, "/v1/models");
        revokedRequest.Headers.Add("X-API-Key", created.Secret);
        using var revokedResponse = await keyClient.SendAsync(revokedRequest);
        Assert.Equal(HttpStatusCode.Unauthorized, revokedResponse.StatusCode);

        using var jwtStillWorks = await client.GetAsync("/api/v1/admin/users");
        Assert.Equal(HttpStatusCode.OK, jwtStillWorks.StatusCode);
    }

    [Fact]
    public async Task WorkloadBoundApiKeyStopsWhenWorkloadIsDisabled()
    {
        using var client = _factory.CreateClient();
        using var scope = _factory.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var admin = unitOfWork.Repository<User>().Query().Single(user => user.Subject == "dev-platform-admin");
        var root = unitOfWork.Repository<Organization>().Query().Single(organization => organization.ParentId == null);
        var workload = new WorkloadIdentity(Guid.NewGuid(), "api-key-workload", admin.Id, root.Id, "thumbprint");
        await unitOfWork.Repository<WorkloadIdentity>().AddAsync(workload);
        await unitOfWork.SaveChangesAsync();

        var login = await LoginAsync(client, "dev-platform-admin");
        client.DefaultRequestHeaders.Authorization = new("Bearer", login.AccessToken);
        using var create = await client.PostAsJsonAsync("/api/v1/me/api-keys", new CreateApiKeyRequest(
            "workload-key", ["model:invoke", "model:read"], null, workload.Id.ToString()));
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<CreateApiKeyResponse>(ContractJson.DefaultOptions);
        Assert.Equal(workload.Id.ToString(), created!.ApiKey.WorkloadIdentityId);

        using var keyClient = _factory.CreateClient();
        using var allowed = new HttpRequestMessage(HttpMethod.Get, "/v1/models");
        allowed.Headers.Add("X-API-Key", created.Secret);
        using var allowedResponse = await keyClient.SendAsync(allowed);
        Assert.True(allowedResponse.StatusCode == HttpStatusCode.OK,
            $"{allowedResponse.StatusCode} | {string.Join(',', allowedResponse.Headers.Select(h => h.Key + "=" + string.Join(';', h.Value)))} | {await allowedResponse.Content.ReadAsStringAsync()}");

        using var disable = await client.PutAsJsonAsync($"/api/v1/admin/workloads/{workload.Id}", new UpdateWorkloadIdentityRequest(
            workload.Name, root.Id.ToString(), root.Id.ToString(), EntityStatus.Disabled));
        Assert.Equal(HttpStatusCode.OK, disable.StatusCode);

        using var denied = new HttpRequestMessage(HttpMethod.Get, "/v1/models");
        denied.Headers.Add("X-API-Key", created.Secret);
        using var deniedResponse = await keyClient.SendAsync(denied);
        Assert.Equal(HttpStatusCode.Unauthorized, deniedResponse.StatusCode);
    }

    [Fact]
    public async Task OrganizationsAndUsersSupportCrudWithRoleIdsAndDeleteGuards()
    {
        using var client = _factory.CreateClient();
        var login = await LoginAsync(client, "dev-platform-admin");
        client.DefaultRequestHeaders.Authorization = new("Bearer", login.AccessToken);

        var organizations = await client.GetFromJsonAsync<PagedResponse<OrganizationNodeResponse>>(
            "/api/v1/admin/organizations?pageSize=500", ContractJson.DefaultOptions);
        var root = organizations!.Items.Single(organization => organization.ParentId is null);

        using var createOrganization = await client.PostAsJsonAsync("/api/v1/admin/organizations",
            new CreateOrganizationNodeRequest(root.Id, "CRUD Organization", "CRUD-ORG", null, 7));
        Assert.Equal(HttpStatusCode.Created, createOrganization.StatusCode);
        var organization = await createOrganization.Content.ReadFromJsonAsync<OrganizationNodeResponse>(
            ContractJson.DefaultOptions);
        Assert.Equal("CRUD-ORG", organization!.Code);

        using var updateOrganization = await client.PutAsJsonAsync(
            $"/api/v1/admin/organizations/{organization.Id}",
            new UpdateOrganizationNodeRequest("CRUD Organization Updated", "CRUD-ORG", null, 12, EntityStatus.Active));
        Assert.Equal(HttpStatusCode.OK, updateOrganization.StatusCode);
        var updatedOrganization = await updateOrganization.Content.ReadFromJsonAsync<OrganizationNodeResponse>(
            ContractJson.DefaultOptions);
        Assert.Equal("CRUD Organization Updated", updatedOrganization!.Name);
        Assert.Equal(12, updatedOrganization.SortOrder);

        using var moveOrganization = await client.PostAsJsonAsync(
            $"/api/v1/admin/organizations/{organization.Id}/move",
            new MoveOrganizationNodeRequest(root.Id, 12, 0));
        Assert.Equal(HttpStatusCode.OK, moveOrganization.StatusCode);

        using var deleteRoot = await client.DeleteAsync($"/api/v1/admin/organizations/{root.Id}");
        Assert.Equal(HttpStatusCode.Conflict, deleteRoot.StatusCode);

        using var deleteOrganization = await client.DeleteAsync($"/api/v1/admin/organizations/{organization.Id}");
        Assert.Equal(HttpStatusCode.OK, deleteOrganization.StatusCode);
        var deletedOrganization = await deleteOrganization.Content.ReadFromJsonAsync<DeleteResponse>();
        Assert.True(deletedOrganization!.Deleted);

        var permissions = await client.GetFromJsonAsync<RolePermissionMatrix>("/api/v1/admin/permissions",
            ContractJson.DefaultOptions);
        var employeeRole = permissions!.Roles.Single(role => role.Name == "Employee");

        using var createUser = await client.PostAsJsonAsync("/api/v1/admin/users", new CreateUserRequest(
            null, "CRUD User", "crud.user@anex.invalid", root.Id, [employeeRole.Id], UserStatus.Active));
        Assert.Equal(HttpStatusCode.Created, createUser.StatusCode);
        var user = await createUser.Content.ReadFromJsonAsync<UserSummary>(ContractJson.DefaultOptions);
        Assert.Contains("Employee", user!.Roles);
        Assert.Contains(employeeRole.Id, user.RoleIds!);

        using var updateUser = await client.PutAsJsonAsync($"/api/v1/admin/users/{user.Id}", new UpdateUserRequest(
            "CRUD User Updated", "crud.updated@anex.invalid", root.Id, [employeeRole.Id], UserStatus.Disabled));
        Assert.Equal(HttpStatusCode.OK, updateUser.StatusCode);
        var updatedUser = await updateUser.Content.ReadFromJsonAsync<UserSummary>(ContractJson.DefaultOptions);
        Assert.Equal("CRUD User Updated", updatedUser!.DisplayName);
        Assert.Equal("crud.updated@anex.invalid", updatedUser.Email);
        Assert.Equal(UserStatus.Disabled, updatedUser.Status);

        var users = await client.GetFromJsonAsync<PagedResponse<UserSummary>>("/api/v1/admin/users?pageSize=500",
            ContractJson.DefaultOptions);
        var listedUser = users!.Items.Single(item => item.Id == user.Id);
        Assert.Equal(["Employee"], listedUser.Roles);
        Assert.Equal([employeeRole.Id], listedUser.RoleIds!);

        using var deleteUser = await client.DeleteAsync($"/api/v1/admin/users/{user.Id}");
        Assert.Equal(HttpStatusCode.OK, deleteUser.StatusCode);
        var deletedUser = await deleteUser.Content.ReadFromJsonAsync<DeleteResponse>();
        Assert.True(deletedUser!.Deleted);
    }

    [Fact]
    public async Task EmployeeMigrationUsesThePreviewTokenAndRevokesOnlyTheTransferredEmployee()
    {
        using var admin = _factory.CreateClient();
        using var employee = _factory.CreateClient();
        var adminLogin = await LoginAsync(admin, "dev-platform-admin");
        var employeeLogin = await LoginAsync(employee, "dev-employee");
        admin.DefaultRequestHeaders.Authorization = new("Bearer", adminLogin.AccessToken);
        employee.DefaultRequestHeaders.Authorization = new("Bearer", employeeLogin.AccessToken);
        using var scope = _factory.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var user = unitOfWork.Repository<User>().Query().Single(item => item.Subject == "dev-employee");
        var root = unitOfWork.Repository<Organization>().Query().Single(item => item.ParentId == null);
        var destination = new Organization(Guid.NewGuid(), "Transfer destination", Guid.NewGuid().ToString("N"), root.Id, 12);
        await unitOfWork.Repository<Organization>().AddAsync(destination);
        await unitOfWork.SaveChangesAsync();
        var originalOrganization = user.OrganizationId;

        using var bypass = await admin.PutAsJsonAsync($"/api/v1/admin/users/{user.Id}", new UpdateUserRequest(
            user.DisplayName, user.Email, destination.Id.ToString(), [], UserStatus.Active));
        Assert.Equal(HttpStatusCode.Conflict, bypass.StatusCode);
        using var previewResponse = await admin.PostAsJsonAsync("/api/v1/admin/organizations/migration/preview",
            new OrganizationMigrationPreviewRequest(originalOrganization.ToString(), EmployeeIds: [user.Id.ToString()],
                TargetOrganizationId: destination.Id.ToString()));
        Assert.Equal(HttpStatusCode.OK, previewResponse.StatusCode);
        var preview = await previewResponse.Content.ReadFromJsonAsync<OrganizationMigrationPreview>(ContractJson.DefaultOptions);
        Assert.Equal(1, preview!.AffectedEmployeeCount);
        Assert.Equal(1, preview.AffectedSessionCount);
        Assert.Equal(destination.Id.ToString(), Assert.Single(preview.Changes).ToOrgNodeId);
        using var execution = await admin.PostAsJsonAsync("/api/v1/admin/organizations/migration/execute",
            new ExecuteOrganizationMigrationRequest(preview.PreviewId, preview.ConfirmationToken));
        Assert.Equal(HttpStatusCode.OK, execution.StatusCode);
        using var retry = await admin.PostAsJsonAsync("/api/v1/admin/organizations/migration/execute",
            new ExecuteOrganizationMigrationRequest(preview.PreviewId, preview.ConfirmationToken));
        Assert.Equal(HttpStatusCode.BadRequest, retry.StatusCode);
        var moved = await admin.GetFromJsonAsync<UserDetail>($"/api/v1/admin/users/{user.Id}", ContractJson.DefaultOptions);
        Assert.Equal(destination.Id.ToString(), moved!.User.OrgNodeId);
        var parent = await admin.GetFromJsonAsync<OrganizationNodeDetail>(
            $"/api/v1/admin/organizations/{originalOrganization}", ContractJson.DefaultOptions);
        Assert.Equal(root.Id.ToString(), parent!.Node.ParentId);
        Assert.Equal(HttpStatusCode.Unauthorized, (await employee.GetAsync("/api/v1/me/devices")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/v1/admin/users")).StatusCode);
    }

    [Fact]
    public async Task OrganizationDeleteRejectsChildrenAndMembersUntilCleared()
    {
        using var client = _factory.CreateClient();
        var login = await LoginAsync(client, "dev-platform-admin");
        client.DefaultRequestHeaders.Authorization = new("Bearer", login.AccessToken);

        var organizations = await client.GetFromJsonAsync<PagedResponse<OrganizationNodeResponse>>(
            "/api/v1/admin/organizations?pageSize=500", ContractJson.DefaultOptions);
        var root = organizations!.Items.Single(organization => organization.ParentId is null);

        using var createParent = await client.PostAsJsonAsync("/api/v1/admin/organizations",
            new CreateOrganizationNodeRequest(root.Id, "Guard Parent", "GUARD-PARENT", null, 1));
        Assert.Equal(HttpStatusCode.Created, createParent.StatusCode);
        var parent = await createParent.Content.ReadFromJsonAsync<OrganizationNodeResponse>(ContractJson.DefaultOptions);

        using var createChild = await client.PostAsJsonAsync("/api/v1/admin/organizations",
            new CreateOrganizationNodeRequest(parent!.Id, "Guard Child", "GUARD-CHILD", null, 1));
        Assert.Equal(HttpStatusCode.Created, createChild.StatusCode);
        var child = await createChild.Content.ReadFromJsonAsync<OrganizationNodeResponse>(ContractJson.DefaultOptions);

        using var deleteWithChild = await client.DeleteAsync($"/api/v1/admin/organizations/{parent.Id}");
        Assert.Equal(HttpStatusCode.Conflict, deleteWithChild.StatusCode);
        using var deleteChild = await client.DeleteAsync($"/api/v1/admin/organizations/{child!.Id}");
        Assert.Equal(HttpStatusCode.OK, deleteChild.StatusCode);

        var permissions = await client.GetFromJsonAsync<RolePermissionMatrix>("/api/v1/admin/permissions",
            ContractJson.DefaultOptions);
        var employeeRole = permissions!.Roles.Single(role => role.Name == "Employee");
        using var createUser = await client.PostAsJsonAsync("/api/v1/admin/users", new CreateUserRequest(
            null, "Guard Member", "guard.member@anex.invalid", parent.Id, [employeeRole.Id], UserStatus.Active));
        Assert.Equal(HttpStatusCode.Created, createUser.StatusCode);
        var user = await createUser.Content.ReadFromJsonAsync<UserSummary>(ContractJson.DefaultOptions);

        using var deleteWithMember = await client.DeleteAsync($"/api/v1/admin/organizations/{parent.Id}");
        Assert.Equal(HttpStatusCode.Conflict, deleteWithMember.StatusCode);
        using var deleteUser = await client.DeleteAsync($"/api/v1/admin/users/{user!.Id}");
        Assert.Equal(HttpStatusCode.OK, deleteUser.StatusCode);
        using var deleteParent = await client.DeleteAsync($"/api/v1/admin/organizations/{parent.Id}");
        Assert.Equal(HttpStatusCode.OK, deleteParent.StatusCode);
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
    public async Task CallAnalysisAppliesScopedQueryParametersAndRejectsInvalidStatus()
    {
        var postgres = Environment.GetEnvironmentVariable("ANEX_TEST_POSTGRES_CONNECTION");
        using var template = new GatewayFactory();
        using var configured = string.IsNullOrWhiteSpace(postgres) ? null : template.WithWebHostBuilder(builder =>
            builder.UseSetting("Database:Provider", "Postgres").UseSetting("Database:ConnectionString", postgres));
        using var factory = configured ?? template;
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-platform-admin");
        client.DefaultRequestHeaders.Authorization = new("Bearer", login.AccessToken);
        var started = DateTimeOffset.UtcNow.AddMinutes(-1);
        var trace = Guid.NewGuid().ToString();
        using (var scope = factory.Services.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var employee = unitOfWork.Repository<User>().Query().Single(user => user.Subject == "dev-employee");
            var supplier = unitOfWork.Repository<Anex.Domain.Catalog.Supplier>().Query().First();
            var model = unitOfWork.Repository<ModelDefinition>().Query().Single(m => m.Code == "company-responses");
            await unitOfWork.Repository<Anex.Domain.Cost.ExchangeRate>().AddAsync(new Anex.Domain.Cost.ExchangeRate
            {
                BaseCurrency = "EUR",
                QuoteCurrency = "CNY",
                Rate = 4m,
                EffectiveAt = started.AddHours(-1)
            });
            foreach (var (index, latency) in new[] { 100, 10_000, 12_000, 13_000 }.Index())
            {
                var at = index == 3 ? started.AddDays(-8) : started.AddSeconds(index);
                var record = new CallRecord(Guid.NewGuid(), index == 1 ? trace : $"{trace}-{index}",
                    Anex.Domain.ModelProtocol.OpenAiResponses, model.Code, index >= 2 ? 500 : 200, at, at.AddMilliseconds(latency));
                record.SetIdentity(employee.Id, null, null, employee.OrganizationId);
                record.SetRoute(supplier.Id, index == 3 ? "Former supplier" : supplier.Name, model.UpstreamModelId, "{}");
                record.SetLatency(20, latency);
                record.RecordUsage(100, 200, 0, 0, 1m, index switch { 1 => "CAD", 2 => "EUR", _ => "CNY" },
                    exchangeRate: index switch { 1 => 7m, 2 => 2m, _ => 1m }, baseCurrency: index == 2 ? "EUR" : "CNY");
                await unitOfWork.Repository<CallRecord>().AddAsync(record);
            }
            await unitOfWork.SaveChangesAsync();
            string[] traces = [trace, $"{trace}-0", $"{trace}-2", $"{trace}-3"];
            var rows = unitOfWork.Repository<CallRecord>().Query().Where(c => traces.Contains(c.TraceId));
            Assert.Equal(4, rows.Count());
            Assert.Equal(11m, rows.Sum(c => c.NormalizedCost));
            Assert.Equal(9m, rows.Where(c => c.BaseCurrency == "CNY").Sum(c => c.NormalizedCost));
        }
        var from = Uri.EscapeDataString(started.AddMinutes(-1).ToString("O"));
        var filter = $"?from={from}&traceId={trace}&pageSize=1";
        var page = await client.GetFromJsonAsync<PagedResponse<CallDetail>>("/api/v1/admin/calls" + filter, ContractJson.DefaultOptions);
        var call = Assert.Single(page!.Items);
        Assert.Equal(trace, call.TraceId);
        Assert.False(string.IsNullOrWhiteSpace(call.EmployeeName));
        Assert.False(string.IsNullOrWhiteSpace(call.OrganizationName));
        Assert.False(string.IsNullOrWhiteSpace(call.SupplierName));
        var query = $"{filter.Replace($"traceId={trace}", "status=success&search=RESPONSES&model=company-responses")}&supplierId={call.SupplierId}";
        using var summaryResponse = await client.GetAsync("/api/v1/admin/calls/analytics" + query);
        Assert.True(summaryResponse.IsSuccessStatusCode, await summaryResponse.Content.ReadAsStringAsync());
        var analytics = await summaryResponse.Content.ReadFromJsonAsync<CallAnalyticsSummary>(ContractJson.DefaultOptions);
        Assert.Equal(2, analytics!.SuccessCount);
        Assert.Equal(10000m, analytics.P95DurationMilliseconds);
        Assert.Equal(1, analytics.SlowRequestCount);
        Assert.Equal(8m, analytics.EstimatedCost.Amount);
        using var modelResponse = await client.GetAsync("/api/v1/admin/calls/models" + query.Replace("status=success&", ""));
        Assert.True(modelResponse.IsSuccessStatusCode, await modelResponse.Content.ReadAsStringAsync());
        var models = await modelResponse.Content.ReadFromJsonAsync<PagedResponse<ModelUsageSummary>>(ContractJson.DefaultOptions);
        var modelUsage = Assert.Single(models!.Items);
        Assert.Equal(3, modelUsage.CallCount);
        Assert.Equal(1, modelUsage.ActiveCallerCount);
        Assert.Equal(16m, modelUsage.Cost.Amount);
        var slow = await client.GetFromJsonAsync<PagedResponse<CallDetail>>("/api/v1/admin/calls/slow" + query, ContractJson.DefaultOptions);
        Assert.Equal(2, slow!.TotalCount);
        Assert.Equal($"{trace}-2", Assert.Single(slow.Items).TraceId);
        var failedQuery = query.Replace("status=success", "status=slow&outcome=failed");
        var slowFailures = await client.GetFromJsonAsync<PagedResponse<CallDetail>>(
            "/api/v1/admin/calls/slow" + failedQuery, ContractJson.DefaultOptions);
        Assert.Equal($"{trace}-2", Assert.Single(slowFailures!.Items).TraceId);
        var failedSummary = await client.GetFromJsonAsync<CallAnalyticsSummary>(
            "/api/v1/admin/calls/analytics" + failedQuery, ContractJson.DefaultOptions);
        Assert.Equal((1, 0, 12000m), (failedSummary!.RequestCount, failedSummary.SuccessCount, failedSummary.P95DurationMilliseconds));
        var failedModels = await client.GetFromJsonAsync<PagedResponse<ModelUsageSummary>>(
            "/api/v1/admin/calls/models" + failedQuery, ContractJson.DefaultOptions);
        Assert.Equal(1, Assert.Single(failedModels!.Items).CallCount);
        var failedCsv = await client.GetStringAsync("/api/v1/admin/calls/export" + failedQuery);
        Assert.Equal(2, failedCsv.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
        Assert.Contains($"{trace}-2", failedCsv);
        var archive = await client.GetFromJsonAsync<PagedResponse<CallDetail>>(
            "/api/v1/admin/calls?search=FORMER%20SUPPLIER", ContractJson.DefaultOptions);
        Assert.Equal("Former supplier", Assert.Single(archive!.Items).SupplierName);
        using var invalidOutcome = await client.GetAsync("/api/v1/admin/calls/slow?outcome=unknown");
        Assert.Equal(HttpStatusCode.BadRequest, invalidOutcome.StatusCode);
        client.DefaultRequestHeaders.Authorization = new("Bearer", (await LoginAsync(client, "dev-employee")).AccessToken);
        var personal = await client.GetFromJsonAsync<PagedResponse<CallDetail>>("/api/v1/me/usage" + filter, ContractJson.DefaultOptions);
        var ownCall = Assert.Single(personal!.Items);
        Assert.Equal(trace, ownCall.TraceId);
        Assert.Equal(Guid.Empty.ToString(), ownCall.SupplierId);
        Assert.Null(ownCall.SupplierName);
        Assert.Null(ownCall.RouteDecision);
        client.DefaultRequestHeaders.Authorization = new("Bearer", login.AccessToken);
        using var export = await client.GetAsync("/api/v1/admin/calls/export" + query);
        export.EnsureSuccessStatusCode();
        var csv = await export.Content.ReadAsStringAsync();
        Assert.Contains(trace, csv);
        Assert.DoesNotContain($"{trace}-2", csv);
        using var invalid = await client.GetAsync("/api/v1/admin/calls?status=unknown");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task PersonalActivityApiBindsFiltersAndExportsAllPagesWhileUsageRemainsModelOnly()
    {
        var postgres = Environment.GetEnvironmentVariable("ANEX_TEST_POSTGRES_CONNECTION");
        using var template = new GatewayFactory();
        using var configured = string.IsNullOrWhiteSpace(postgres) ? null : template.WithWebHostBuilder(builder =>
            builder.UseSetting("Database:Provider", "Postgres").UseSetting("Database:ConnectionString", postgres));
        var factory = configured ?? template;
        using var client = factory.CreateClient();
        using var anonymous = await client.GetAsync("/api/v1/me/activity");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        var login = await LoginAsync(client, "dev-employee");
        client.DefaultRequestHeaders.Authorization = new("Bearer", login.AccessToken);
        var trace = TraceId.New();
        var now = DateTimeOffset.UtcNow;
        using (var scope = factory.Services.CreateScope())
        {
            var provider = scope.ServiceProvider.GetRequiredService<IDatabaseStatus>().ProviderName;
            Assert.Equal(string.IsNullOrWhiteSpace(postgres) ? "Sqlite" : "Postgres", provider, ignoreCase: true);
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var employee = unitOfWork.Repository<User>().Query().Single(u => u.Subject == "dev-employee");
            var model = new CallRecord(Guid.NewGuid(), trace.ToString(), ModelProtocol.OpenAiCompletions, "chat", 200, now, now);
            model.SetIdentity(employee.Id, null, null, employee.OrganizationId);
            model.RecordUsage(7, 11, 0, 0, 0.5m, "CNY");
            await unitOfWork.Repository<CallRecord>().AddAsync(model);
            var approval = new ApprovalEvent(Guid.NewGuid(), "approval", "source-1", employee.Id, employee.OrganizationId,
                Guid.NewGuid(), trace.ToString(), "publish", "approved", now, "source", "hash");
            approval.Resolve("approved", null, "private-reason", now.AddSeconds(1));
            approval.AttachMetadata(null, null, "low", null, "source-policy", "v2");
            await unitOfWork.Repository<ApprovalEvent>().AddAsync(approval);
            for (var index = 0; index < 501; index++)
            {
                await unitOfWork.Repository<UsageEvent>().AddAsync(new UsageEvent(new Guid(index, 0, 0, new byte[8]),
                    $"tool-{index}", 1, EventTypes.ToolCompleted, now.AddSeconds(2), employee.Id, employee.OrganizationId,
                    Guid.NewGuid(), "device", trace.ToString(),
                    """{"tool_name":"Build","duration_milliseconds":10001,"extra":"private-payload"}""", "hash"));
            }
            await unitOfWork.SaveChangesAsync();
        }

        var filter = $"?traceId={trace}&pageSize=1&page=2";
        using var activity = await client.GetAsync("/api/v1/me/activity" + filter);
        Assert.True(activity.IsSuccessStatusCode, await activity.Content.ReadAsStringAsync());
        var pageJson = await activity.Content.ReadAsStringAsync();
        Assert.Contains("\"items\":[{", pageJson);
        var page = JsonSerializer.Deserialize<PersonalActivityPage>(pageJson, ContractJson.DefaultOptions);
        Assert.Equal(503, page!.Records.TotalCount);
        Assert.Single(page.Records.Items);
        Assert.Equal(1m, page.SuccessRate);
        Assert.DoesNotContain("private-", JsonSerializer.Serialize(page));
        var tools = await client.GetFromJsonAsync<PersonalActivityPage>("/api/v1/me/activity" + filter +
            "&eventType=tool&search=BUILD&status=slow", ContractJson.DefaultOptions);
        Assert.Equal(501, tools!.Records.TotalCount);
        var tool = Assert.Single(tools.Records.Items);
        Assert.Equal((trace.ToString(), "Build", "tool", 10001), (tool.TraceId, tool.Resource, tool.Type, tool.DurationMilliseconds));
        var modelPage = await client.GetFromJsonAsync<PersonalActivityPage>("/api/v1/me/activity" + filter.Replace("page=2", "page=1") +
            "&eventType=model&status=success", ContractJson.DefaultOptions);
        var modelRow = Assert.Single(modelPage!.Records.Items);
        Assert.Equal((18, new Anex.Contracts.Common.Money(0.5m, "CNY")), (modelRow.Tokens, modelRow.Cost));
        using var export = await client.GetAsync("/api/v1/me/activity/export" + filter + "&eventType=tool&search=build&status=slow");
        export.EnsureSuccessStatusCode();
        Assert.Equal("text/csv", export.Content.Headers.ContentType?.MediaType);
        var csv = await export.Content.ReadAsStringAsync();
        Assert.Equal(502, csv.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
        Assert.DoesNotContain("private-", csv);
        Assert.DoesNotContain("source-1", csv);
        var allCsv = await client.GetStringAsync("/api/v1/me/activity/export" + filter);
        Assert.Equal(504, allCsv.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
        Assert.Contains("\"source-1\"", allCsv);
        Assert.Contains("\"chat\"", allCsv);
        Assert.DoesNotContain("private-", allCsv);
        using var invalid = await client.GetAsync("/api/v1/me/activity?eventType=invalid");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var usage = await client.GetFromJsonAsync<PagedResponse<CallDetail>>("/api/v1/me/usage" + filter.Replace("page=2", "page=1"), ContractJson.DefaultOptions);
        Assert.Equal(trace.ToString(), Assert.Single(usage!.Items).TraceId);
        var legacyCsv = await client.GetStringAsync("/api/v1/me/usage/export" + filter);
        Assert.Contains("chat", legacyCsv);
        Assert.DoesNotContain("Build", legacyCsv);

        var ownApprovals = await client.GetFromJsonAsync<PagedResponse<ApprovalEventSummary>>(
            $"/api/v1/me/approval-events?traceId={trace}", ContractJson.DefaultOptions);
        var ownApproval = Assert.Single(ownApprovals!.Items);
        Assert.Equal("source-1", ownApproval.SourceApprovalId);
        Assert.Null(ownApproval.EmployeeName);
        using var personalAudit = await client.GetAsync($"/v1/approval-events?traceId={trace}");
        Assert.Equal(HttpStatusCode.Forbidden, personalAudit.StatusCode);
        client.DefaultRequestHeaders.Authorization = new("Bearer", (await LoginAsync(client, "dev-platform-admin")).AccessToken);
        var audited = await client.GetFromJsonAsync<PagedResponse<ApprovalEventSummary>>(
            $"/v1/approval-events?traceId={trace}", ContractJson.DefaultOptions);
        var audit = Assert.Single(audited!.Items);
        Assert.Equal(("source-1", "source-policy", "v2"), (audit.SourceApprovalId, audit.SourcePolicyId, audit.SourcePolicyVersion));
        Assert.False(string.IsNullOrWhiteSpace(audit.EmployeeName));
        var adminPersonal = await client.GetFromJsonAsync<PagedResponse<ApprovalEventSummary>>(
            $"/api/v1/me/approval-events?traceId={trace}", ContractJson.DefaultOptions);
        Assert.Empty(adminPersonal!.Items);

        var document = await client.GetFromJsonAsync<JsonElement>("/openapi/v1.json");
        var paths = document.GetProperty("paths");
        var operation = paths.GetProperty("/api/v1/me/activity").GetProperty("get");
        Assert.Contains("PersonalActivityPage", operation.GetProperty("responses").GetProperty("200").ToString());
        Assert.Contains(operation.GetProperty("parameters").EnumerateArray(), p => p.GetProperty("name").GetString() == "eventType");
        var csvResponse = paths.GetProperty("/api/v1/me/activity/export").GetProperty("get").GetProperty("responses").GetProperty("200");
        Assert.True(csvResponse.GetProperty("content").TryGetProperty("text/csv", out _));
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
        var deviceToken = await deviceTokens.Content.ReadFromJsonAsync<TokenResponse>();
        var jwtReader = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler();
        var originalClaims = jwtReader.ReadJwtToken(tokens.AccessToken).Claims;
        var deviceClaims = jwtReader.ReadJwtToken(deviceToken!.AccessToken).Claims;
        Assert.Equal(originalClaims.Single(claim => claim.Type == "auth_time").Value,
            deviceClaims.Single(claim => claim.Type == "auth_time").Value);
        Assert.Equal(originalClaims.Where(claim => claim.Type == "amr").Select(claim => claim.Value),
            deviceClaims.Where(claim => claim.Type == "amr").Select(claim => claim.Value));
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

    public bool LocalPasswordEnabled { get; init; }
    public bool ConfigureOidcProvider { get; init; }
    public bool FailTelemetryOutbox { get; init; }
    public bool UseControllableSupplierProbe { get; init; }
    public bool UseRecordingConcurrencyLimiter { get; init; }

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
            .UseSetting("Auth:LocalPasswordEnabled", LocalPasswordEnabled.ToString())
            .UseSetting("Auth:Issuer", "http://localhost")
            .UseSetting("Auth:Authority", string.Empty)
            .UseSetting("Security:KeysDirectory", _keys)
            .UseSetting("Seed:MockUpstreamBaseUrl", "http://127.0.0.1:5022/mock/v1")
            .UseSetting("Models:DefaultTimeoutSeconds", "1")
            .UseSetting("Models:FirstTokenTimeoutSeconds", "30")
            .UseSetting("Observability:Enabled", "false")
            .UseSetting("Cors:AllowedOrigins:0", "http://localhost:5173")
            .UseSetting("Logging:LogLevel:Microsoft.EntityFrameworkCore.Database.Command", "Warning");
        if (ConfigureOidcProvider)
        {
            builder.UseSetting("Auth:DefaultProviderId", string.Empty);
            builder.UseSetting("Auth:ProvidersJson",
                """[{"id":"corp-sso","displayName":"Corporate SSO","kind":"Oidc","clientId":"test-client","clientSecret":"","authority":"https://identity.example","scopes":"openid profile custom-idp-scope"}]""");
        }

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IUpstreamTransport>();
            services.RemoveAll<IAuxiliaryUpstreamTransport>();
            services.AddSingleton<IUpstreamTransport, FakeUpstreamTransport>();
            services.AddSingleton<IAuxiliaryUpstreamTransport, FakeAuxiliaryUpstreamTransport>();
            if (ConfigureOidcProvider)
            {
                services.RemoveAll<IExternalIdentityClient>();
                services.AddSingleton<IExternalIdentityClient, FakeExternalIdentityClient>();
            }
            if (FailTelemetryOutbox)
            {
                services.RemoveAll<IOutboxWriter>();
                services.AddScoped<IOutboxWriter, FailingTelemetryOutbox>();
            }
            if (UseControllableSupplierProbe)
            {
                services.RemoveAll<ISupplierProbe>();
                services.AddSingleton<ControllableSupplierProbe>();
                services.AddSingleton<ISupplierProbe>(provider => provider.GetRequiredService<ControllableSupplierProbe>());
            }
            if (UseRecordingConcurrencyLimiter)
            {
                services.RemoveAll<IConcurrencyLimiter>();
                services.AddSingleton<RecordingConcurrencyLimiter>();
                services.AddSingleton<IConcurrencyLimiter>(provider => provider.GetRequiredService<RecordingConcurrencyLimiter>());
            }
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

internal sealed class FailingTelemetryOutbox : IOutboxWriter
{
    public Task PublishAsync(string eventType, object payload, CancellationToken cancellationToken = default) =>
        throw new IOException("Simulated outbox failure");
}

internal sealed class FixedResponseHandler(string payload) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json")
        });
}

internal sealed class TimeoutResponseHandler : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        throw new TaskCanceledException("The organization source timed out.");
}

internal sealed class FixedHttpClientFactory(HttpClient client) : IHttpClientFactory
{
    public HttpClient CreateClient(string name) => client;
}

internal sealed class RecordingConcurrencyLimiter : IConcurrencyLimiter
{
    public List<string> Entered { get; } = [];
    public List<string> Exited { get; } = [];
    public bool TryEnter(string key, int limit) { Entered.Add(key); return true; }
    public void Exit(string key) => Exited.Add(key);
}

internal sealed class ControllableSupplierProbe : ISupplierProbe
{
    public bool Healthy { get; set; }

    public Task<SupplierHealthResponse> ProbeAsync(Anex.Domain.Catalog.Supplier supplier,
        Anex.Domain.Catalog.SupplierCredential credential, CancellationToken cancellationToken = default) =>
        Task.FromResult(new SupplierHealthResponse(supplier.Id.ToString(), Healthy, DateTimeOffset.UtcNow, 1, 0));

    public Task<SupplierHealthResponse> ProbeAsync(Anex.Domain.Catalog.PersonalSupplier supplier,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new SupplierHealthResponse(supplier.Id.ToString(), Healthy, DateTimeOffset.UtcNow, 1, 0));
}

internal sealed class FakeExternalIdentityClient : IExternalIdentityClient
{
    public static DateTimeOffset AuthenticationTime { get; } = DateTimeOffset.FromUnixTimeSeconds(1_700_000_000);

    public string BuildAuthorizationUrl(ExternalIdentityProvider provider, Uri callbackUri, string codeChallenge,
        string state, string nonce, string scopes, string? loginHint) =>
        QueryHelpers.AddQueryString("https://identity.example/authorize", "scope", scopes);

    public Task<ExternalIdentityResult> ExchangeCodeAsync(ExternalIdentityProvider provider, string code,
        Uri callbackUri, string codeVerifier, string nonce, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ExternalIdentityResult("external-subject", "external-tenant", "Development Employee",
            "employee@anex.invalid", ["pwd", "mfa"], AuthenticationTime));

    public Task<string> TestAsync(ExternalIdentityProvider provider, CancellationToken cancellationToken = default) =>
        Task.FromResult("The identity provider configuration is reachable.");
}

internal sealed class FakeUpstreamTransport : IUpstreamTransport
{
    public string? FailedUpstreamModel { get; set; }
    public int CachedInputTokens { get; set; }
    public decimal? SupplierReportedCost { get; set; }
    public string? SupplierReportedCurrency { get; set; }
    public System.Collections.Concurrent.ConcurrentQueue<string> RequestedModels { get; } = new();

    public Task<HttpResponseMessage> SendAsync(UpstreamRequest request, CancellationToken cancellationToken = default)
    {
        RequestedModels.Enqueue(request.UpstreamModelId);
        if (request.UpstreamModelId == FailedUpstreamModel)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            {
                Content = new StringContent("{\"error\":{\"message\":\"unavailable\"}}", Encoding.UTF8, "application/json")
            });
        }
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

    private HttpContent JsonContent(ModelProtocol protocol)
    {
        var json = protocol switch
        {
            ModelProtocol.AnthropicMessages => "{\"id\":\"msg_test\",\"type\":\"message\",\"role\":\"assistant\",\"content\":[{\"type\":\"text\",\"text\":\"mock\"}],\"model\":\"mock-anthropic\",\"stop_reason\":\"end_turn\",\"usage\":{\"input_tokens\":12,\"output_tokens\":4}}",
            ModelProtocol.OpenAiResponses => "{\"id\":\"resp_test\",\"object\":\"response\",\"created_at\":1,\"status\":\"completed\",\"model\":\"mock-responses\",\"output\":[],\"usage\":{\"input_tokens\":12,\"output_tokens\":4,\"total_tokens\":16}}",
            ModelProtocol.Embeddings => "{\"object\":\"list\",\"data\":[{\"object\":\"embedding\",\"index\":0,\"embedding\":[0.1,0.2]}],\"model\":\"mock-embeddings\",\"usage\":{\"prompt_tokens\":12,\"total_tokens\":12}}",
            ModelProtocol.Rerank => "{\"object\":\"list\",\"results\":[{\"index\":0,\"relevance_score\":0.9}],\"model\":\"mock-rerank\",\"usage\":{\"total_tokens\":12}}",
            _ => "{\"id\":\"chatcmpl_test\",\"object\":\"chat.completion\",\"created\":1,\"model\":\"mock-chat\",\"choices\":[{\"index\":0,\"message\":{\"role\":\"assistant\",\"content\":\"mock\"},\"finish_reason\":\"stop\"}],\"usage\":{\"prompt_tokens\":12,\"completion_tokens\":4,\"total_tokens\":16}}"
        };
        if (CachedInputTokens > 0 && protocol == ModelProtocol.OpenAiCompletions)
        {
            json = json.Replace("\"usage\":{", $"\"usage\":{{\"prompt_tokens_details\":{{\"cached_tokens\":{CachedInputTokens}}},");
        }

        if (SupplierReportedCost is { } reported)
        {
            var currency = string.IsNullOrWhiteSpace(SupplierReportedCurrency) ? "USD" : SupplierReportedCurrency;
            json = json[..^1] +
                $",\"cost\":{reported.ToString(System.Globalization.CultureInfo.InvariantCulture)},\"currency\":\"{currency}\"}}";
        }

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

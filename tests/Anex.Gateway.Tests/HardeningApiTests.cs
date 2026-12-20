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
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Anex.Contracts.Auth;
using Anex.Domain;
using Anex.Domain.Catalog;
using Anex.Domain.Iam;
using Anex.Domain.Routing;
using Anex.Domain.Security;
using Anex.Domain.Telemetry;
using Anex.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Anex.Gateway.Tests;

public sealed class HardeningApiTests(GatewayFactory factory) : IClassFixture<GatewayFactory>
{
    [Fact]
    public async Task DeviceCodeCannotBeReplayedOrConsumedConcurrently()
    {
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-employee");
        var device = await StartDeviceAsync(client, login.AccessToken);
        using var first = await client.PostAsJsonAsync("/api/v1/auth/device/token", new DeviceTokenRequest(device.DeviceCode, "test-client"));
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        using var replay = await client.PostAsJsonAsync("/api/v1/auth/device/token", new DeviceTokenRequest(device.DeviceCode, "test-client"));
        Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);

        var concurrentDevice = await StartDeviceAsync(client, login.AccessToken);
        using var left = factory.CreateClient();
        using var right = factory.CreateClient();
        var leftTask = left.PostAsJsonAsync("/api/v1/auth/device/token", new DeviceTokenRequest(concurrentDevice.DeviceCode, "test-client"));
        var rightTask = right.PostAsJsonAsync("/api/v1/auth/device/token", new DeviceTokenRequest(concurrentDevice.DeviceCode, "test-client"));
        var responses = await Task.WhenAll(leftTask, rightTask);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task RefreshRotationPersistsReturnedTokenAndRejectsConcurrentReplay()
    {
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-platform-admin");
        using var refresh = await client.PostAsJsonAsync("/api/v1/auth/token/refresh", new RefreshTokenRequest(login.RefreshToken!));
        refresh.EnsureSuccessStatusCode();
        var rotated = (await refresh.Content.ReadFromJsonAsync<TokenResponse>())!;
        var replacementHash = Hash(rotated.RefreshToken!);
        using (var scope = factory.Services.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<Anex.Application.Common.IUnitOfWork>();
            var replacement = unitOfWork.Repository<RefreshToken>().Query().Single(token => token.TokenHash == replacementHash);
            var original = unitOfWork.Repository<RefreshToken>().Query().Single(token => token.TokenHash == Hash(login.RefreshToken!));
            Assert.Equal(EntityStatus.Enabled, replacement.Status);
            Assert.Equal(replacement.Id, original.ReplacedById);
        }

        var concurrentLogin = await LoginAsync(client, "dev-platform-admin");
        using var left = factory.CreateClient();
        using var right = factory.CreateClient();
        var leftTask = left.PostAsJsonAsync("/api/v1/auth/token/refresh", new RefreshTokenRequest(concurrentLogin.RefreshToken!));
        var rightTask = right.PostAsJsonAsync("/api/v1/auth/token/refresh", new RefreshTokenRequest(concurrentLogin.RefreshToken!));
        var responses = await Task.WhenAll(leftTask, rightTask);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task SessionOnlyRevocationRequiresOwnerOrPlatformAdmin()
    {
        using var client = factory.CreateClient();
        var employee = await LoginAsync(client, "dev-employee");
        Guid sessionId;
        using (var scope = factory.Services.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<Anex.Application.Common.IUnitOfWork>();
            var user = unitOfWork.Repository<User>().Query().Single(item => item.Subject == "dev-employee");
            sessionId = unitOfWork.Repository<Session>().Query().Where(item => item.UserId == user.Id)
                .OrderByDescending(item => item.StartedAt).First().Id;
        }

        using var anonymous = factory.CreateClient();
        using var denied = await anonymous.PostAsJsonAsync("/oauth/revoke", new RevokeTokenRequest(string.Empty, "refresh_token", sessionId.ToString()));
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        var admin = await LoginAsync(client, "dev-platform-admin");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", admin.AccessToken);
        using var allowed = await client.PostAsJsonAsync("/oauth/revoke", new RevokeTokenRequest(string.Empty, "refresh_token", sessionId.ToString()));
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);

        var tokenLogin = await LoginAsync(client, "dev-employee");
        using var tokenRevocation = await anonymous.PostAsJsonAsync("/oauth/revoke", new RevokeTokenRequest(tokenLogin.RefreshToken!, "refresh_token", null));
        Assert.Equal(HttpStatusCode.OK, tokenRevocation.StatusCode);
    }

    [Fact]
    public async Task RevokedSessionCannotApproveDeviceFlow()
    {
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-employee");
        var device = await StartDeviceAsync(client, login.AccessToken);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        using var logout = await client.PostAsJsonAsync("/api/v1/auth/logout", new { });
        logout.EnsureSuccessStatusCode();
        using var approve = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/device/approve");
        approve.Headers.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        approve.Content = JsonContent.Create(new { userCode = device.UserCode });
        using var response = await client.SendAsync(approve);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task DeviceRevocationDisablesEverySessionAndDevice()
    {
        using var client = factory.CreateClient();
        var first = await LoginAsync(client, "dev-employee", "shared-device");
        var second = await LoginAsync(client, "dev-platform-admin", "shared-device");
        Guid deviceId;
        using (var scope = factory.Services.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<Anex.Application.Common.IUnitOfWork>();
            deviceId = unitOfWork.Repository<Device>().Query().Single(device => device.Identifier == "shared-device").Id;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/me/devices/revoke");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", second.AccessToken);
        request.Content = JsonContent.Create(new { deviceId = deviceId.ToString(), reason = "test" });
        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        using var verificationScope = factory.Services.CreateScope();
        var verificationUnitOfWork = verificationScope.ServiceProvider.GetRequiredService<Anex.Application.Common.IUnitOfWork>();
        Assert.All(verificationUnitOfWork.Repository<Session>().Query().Where(session => session.DeviceId == deviceId).ToArray(),
            session => Assert.Equal(EntityStatus.Disabled, session.Status));
        Assert.Equal(EntityStatus.Disabled, verificationUnitOfWork.Repository<Device>().Query().Single(device => device.Id == deviceId).Status);
    }

    [Fact]
    public async Task SharedDeviceRevocationRequiresSessionRevokePermission()
    {
        using var client = factory.CreateClient();
        using (var scope = factory.Services.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<Anex.Application.Common.IUnitOfWork>();
            var engineering = unitOfWork.Repository<Organization>().Query().Single(item => item.Code == "ENG");
            await unitOfWork.Repository<User>().AddAsync(new User(Guid.NewGuid(), "dev-peer", "Peer", "peer@example.invalid", engineering.Id));
            await unitOfWork.Repository<User>().AddAsync(new User(Guid.NewGuid(), "revoke-user", "Revoke User", "revoke@example.invalid", engineering.Id));
            await unitOfWork.SaveChangesAsync();
        }

        var employee = await LoginAsync(client, "revoke-user", "shared-revoke-device");
        await LoginAsync(client, "dev-peer", "shared-revoke-device");
        Guid deviceId;
        using (var scope = factory.Services.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<Anex.Application.Common.IUnitOfWork>();
            deviceId = unitOfWork.Repository<Device>().Query().Single(device => device.Identifier == "shared-revoke-device").Id;
        }

        using var deniedRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/me/devices/revoke");
        deniedRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", employee.AccessToken);
        deniedRequest.Content = JsonContent.Create(new { deviceId = deviceId.ToString(), reason = "test" });
        using var denied = await client.SendAsync(deniedRequest);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<Anex.Application.Common.IUnitOfWork>();
            var role = unitOfWork.Repository<Role>().Query().Single(item => item.Name == "NodeAdmin");
            var user = unitOfWork.Repository<User>().Query().Single(item => item.Subject == "revoke-user");
            await unitOfWork.Repository<UserRole>().AddAsync(new UserRole { UserId = user.Id, RoleId = role.Id });
            await unitOfWork.SaveChangesAsync();
        }

        var manager = await LoginAsync(client, "revoke-user", "manager-device");
        using var allowedRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/me/devices/revoke");
        allowedRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", manager.AccessToken);
        allowedRequest.Content = JsonContent.Create(new { deviceId = deviceId.ToString(), reason = "test" });
        using var allowed = await client.SendAsync(allowedRequest);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }

    [Fact]
    public async Task WorkloadMutationsRequireOrganizationAndOwnerScope()
    {
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<Anex.Application.Common.IUnitOfWork>();
        var nodeAdmin = unitOfWork.Repository<Role>().Query().Single(role => role.Name == "NodeAdmin");
        var employee = unitOfWork.Repository<User>().Query().Single(user => user.Subject == "dev-employee");
        await unitOfWork.Repository<UserRole>().AddAsync(new UserRole { UserId = employee.Id, RoleId = nodeAdmin.Id });
        var root = unitOfWork.Repository<Organization>().Query().Single(organization => organization.ParentId == null);
        var engineering = unitOfWork.Repository<Organization>().Query().Single(organization => organization.Code == "ENG");
        var rootWorkload = new WorkloadIdentity(Guid.NewGuid(), "root-workload", employee.Id, root.Id, "root-thumbprint");
        var engineeringWorkload = new WorkloadIdentity(Guid.NewGuid(), "engineering-workload", employee.Id, engineering.Id, "engineering-thumbprint");
        await unitOfWork.Repository<WorkloadIdentity>().AddAsync(rootWorkload);
        await unitOfWork.Repository<WorkloadIdentity>().AddAsync(engineeringWorkload);
        await unitOfWork.SaveChangesAsync();
        var login = await LoginAsync(client, "dev-employee");

        using var denied = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/admin/workloads/{rootWorkload.Id}/certificate");
        denied.Headers.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        denied.Content = JsonContent.Create(new { certificateThumbprint = "new-thumbprint" });
        using var deniedResponse = await client.SendAsync(denied);
        Assert.Equal(HttpStatusCode.Forbidden, deniedResponse.StatusCode);
        using var allowed = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/admin/workloads/{engineeringWorkload.Id}/certificate");
        allowed.Headers.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        allowed.Content = JsonContent.Create(new { certificateThumbprint = "new-thumbprint" });
        using var allowedResponse = await client.SendAsync(allowed);
        Assert.Equal(HttpStatusCode.OK, allowedResponse.StatusCode);
        using var statusRequest = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/admin/workloads/{rootWorkload.Id}");
        statusRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        statusRequest.Content = JsonContent.Create(new
        {
            name = rootWorkload.Name,
            orgNodeId = root.Id.ToString(),
            costAttributionNodeId = root.Id.ToString(),
            status = "Active"
        });
        using var statusResponse = await client.SendAsync(statusRequest);
        Assert.Equal(HttpStatusCode.Forbidden, statusResponse.StatusCode);
    }

    [Fact]
    public async Task ModelGrantPolicyDeniesUngrantedModelWhenOtherGrantsExist()
    {
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-employee");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        Guid modelId;
        using (var scope = factory.Services.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<Anex.Application.Common.IUnitOfWork>();
            var supplier = unitOfWork.Repository<Supplier>().Query().First();
            var model = new ModelDefinition(Guid.NewGuid(), "ungranted-model", "Ungranted", supplier.Id,
                Anex.Domain.ModelProtocol.OpenAiCompletions, "upstream", ModelCapabilities.Text, 8192, 1024);
            modelId = model.Id;
            await unitOfWork.Repository<ModelDefinition>().AddAsync(model);
            await unitOfWork.SaveChangesAsync();
        }

        using var response = await client.PostAsJsonAsync("/v1/chat/completions", new
        {
            model = "ungranted-model",
            messages = new[] { new { role = "user", content = "hello" } }
        });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("model_access_denied", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task SecurityAuditorCannotMutateSecurityPolicies()
    {
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<Anex.Application.Common.IUnitOfWork>();
        var role = unitOfWork.Repository<Role>().Query().Single(item => item.Name == "SecurityAuditor");
        var user = unitOfWork.Repository<User>().Query().Single(item => item.Subject == "dev-employee");
        await unitOfWork.Repository<UserRole>().AddAsync(new UserRole { UserId = user.Id, RoleId = role.Id });
        await unitOfWork.SaveChangesAsync();
        var login = await LoginAsync(client, "dev-employee");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        using var response = await client.PostAsJsonAsync("/api/v1/admin/security/policies", new
        {
            name = "Auditor mutation",
            orgNodeIds = new[] { user.OrganizationId.ToString() },
            classification = "Internal",
            allowedSupplierIds = Array.Empty<string>(),
            blockedSupplierIds = Array.Empty<string>(),
            contentInspectionEnabled = true,
            promptInjectionProtectionEnabled = true,
            sensitiveDataDetectionEnabled = true,
            toolCallControlEnabled = true,
            outputComplianceEnabled = true,
            zeroDataRetention = false,
            rules = Array.Empty<object>()
        });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task NetworkPoliciesApplyOnlyToMatchingOrganizationScopes()
    {
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-employee");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        Guid scopedPolicyId;
        Guid combinedPolicyId;
        Guid globalPolicyId;
        Guid unrelatedId;
        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AnexDbContext>();
            var unrelated = new Organization(Guid.NewGuid(), "Unrelated", Guid.NewGuid().ToString("N"), null, 0);
            unrelatedId = unrelated.Id;
            await context.AddAsync(unrelated);
            var scoped = new NetworkPolicy
            {
                Id = Guid.NewGuid(),
                Name = "Scoped allow",
                AllowedCidrsJson = "[\"127.0.0.1/32\"]",
                OrgNodeIdsJson = JsonSerializer.Serialize(new[] { unrelated.Id.ToString() }),
                RoleIdsJson = "[]"
            };
            scopedPolicyId = scoped.Id;
            await context.AddAsync(scoped);
            var employeeRole = await context.Roles.SingleAsync(role => role.Name == "Employee");
            var combined = new NetworkPolicy
            {
                Id = Guid.NewGuid(),
                Name = "Org and global role deny",
                DeniedCidrsJson = "[\"127.0.0.1/32\"]",
                OrgNodeIdsJson = JsonSerializer.Serialize(new[] { unrelated.Id.ToString() }),
                RoleIdsJson = JsonSerializer.Serialize(new[] { employeeRole.Id.ToString() })
            };
            combinedPolicyId = combined.Id;
            await context.AddAsync(combined);
            await context.SaveChangesAsync();
        }

        using (var allowed = await client.GetAsync("/api/v1/me/models"))
        {
            Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        }

        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AnexDbContext>();
            var global = new NetworkPolicy
            {
                Id = Guid.NewGuid(),
                Name = "Global deny",
                DeniedCidrsJson = "[\"127.0.0.1/32\"]",
                OrgNodeIdsJson = "[]",
                RoleIdsJson = "[]"
            };
            globalPolicyId = global.Id;
            await context.AddAsync(global);
            await context.SaveChangesAsync();
        }

        try
        {
            using var denied = await client.GetAsync("/api/v1/me/models");
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        }
        finally
        {
            using var scope = factory.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AnexDbContext>();
            context.RemoveRange(context.NetworkPolicies.Where(policy => policy.Id == scopedPolicyId || policy.Id == combinedPolicyId || policy.Id == globalPolicyId));
            context.Remove((await context.Organizations.SingleAsync(organization => organization.Id == unrelatedId)));
            await context.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task BudgetEstimateUsesFullOutputTokenCount()
    {
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-platform-admin");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        Guid budgetId;
        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AnexDbContext>();
            var root = await context.Organizations.SingleAsync(organization => organization.Code == "ANEX");
            var now = DateTimeOffset.UtcNow;
            var budget = new Anex.Domain.Cost.Budget(Guid.NewGuid(), root.Id, null, "Budget test", 0.01m, "CNY", now.AddDays(-1), now.AddDays(1));
            budgetId = budget.Id;
            await context.AddAsync(budget);
            await context.SaveChangesAsync();
        }

        try
        {
            using var response = await client.PostAsJsonAsync("/v1/chat/completions", new
            {
                model = "company-default",
                messages = new[] { new { role = "user", content = "budget" } },
                max_tokens = 10000
            });
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Contains("budget-exceeded", await response.Content.ReadAsStringAsync());
        }
        finally
        {
            using var scope = factory.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AnexDbContext>();
            context.Remove((await context.Budgets.SingleAsync(budget => budget.Id == budgetId)));
            await context.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task BudgetPrecheckUsesMostExpensiveFailoverTarget()
    {
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-platform-admin");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        Guid routeNodeId;
        Guid routeEdgeId;
        Guid budgetId;
        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AnexDbContext>();
            var route = await context.RouteDefinitions.Include(r => r.Nodes).SingleAsync(item => item.Name == "company-default-route");
            var endpoint = new Uri("http://127.0.0.1:8787/v1");
            var secondary = new Supplier(Guid.NewGuid(), "Expensive failover", Anex.Domain.ModelProtocol.OpenAiCompletions, endpoint, "BearerToken");
            secondary.AddCredential(Guid.NewGuid(), "encrypted", null, endpoint, null);
            secondary.SetHealth(true, 0, 1, DateTimeOffset.UtcNow);
            var expensiveModel = new ModelDefinition(Guid.NewGuid(), "expensive-upstream", "Expensive", secondary.Id,
                Anex.Domain.ModelProtocol.OpenAiCompletions, "expensive-upstream", ModelCapabilities.Text, 8192, 1024);
            expensiveModel.AddPrice(0m, 10m, "CNY", DateTimeOffset.UtcNow);
            await context.AddAsync(secondary);
            await context.AddAsync(expensiveModel);
            var strategy = route.Nodes.Single(node => node.Kind == RouteNodeKind.Strategy);
            routeNodeId = Guid.NewGuid();
            routeEdgeId = Guid.NewGuid();
            await context.AddAsync(new RouteNode
            {
                Id = routeNodeId,
                RouteDefinitionId = route.Id,
                Kind = RouteNodeKind.Supplier,
                Name = secondary.Name,
                ConfigurationJson = JsonSerializer.Serialize(new { supplierId = secondary.Id, modelId = expensiveModel.Id })
            });
            await context.AddAsync(new RouteEdge
            {
                Id = routeEdgeId,
                RouteDefinitionId = route.Id,
                SourceNodeId = strategy.Id,
                TargetNodeId = routeNodeId,
                Priority = 10
            });
            var root = await context.Organizations.SingleAsync(organization => organization.Code == "ANEX");
            var now = DateTimeOffset.UtcNow;
            var budget = new Anex.Domain.Cost.Budget(Guid.NewGuid(), root.Id, null, "Failover budget", 0.05m, "CNY", now.AddDays(-1), now.AddDays(1));
            budgetId = budget.Id;
            await context.AddAsync(budget);
            await context.SaveChangesAsync();
        }

        try
        {
            using var response = await client.PostAsJsonAsync("/v1/chat/completions", new
            {
                model = "company-default",
                messages = new[] { new { role = "user", content = "failover budget" } },
                max_tokens = 10000
            });
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Contains("budget-exceeded", await response.Content.ReadAsStringAsync());
        }
        finally
        {
            using var scope = factory.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AnexDbContext>();
            context.RemoveRange(context.RouteEdges.Where(edge => edge.Id == routeEdgeId));
            context.RemoveRange(context.RouteNodes.Where(node => node.Id == routeNodeId));
            context.Remove((await context.Budgets.SingleAsync(budget => budget.Id == budgetId)));
            await context.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task FailoverFiltersEveryCandidateBySecurityPolicy()
    {
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-platform-admin");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        Guid secondarySupplierId;
        Guid routeNodeId;
        Guid routeEdgeId;
        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AnexDbContext>();
            var route = await context.RouteDefinitions.Include(r => r.Nodes).SingleAsync(item => item.Name == "company-default-route");
            var model = await context.Models.SingleAsync(item => item.Code == "company-default");
            var endpoint = new Uri("http://127.0.0.1:8787/v1");
            var secondary = new Supplier(Guid.NewGuid(), "Secondary", Anex.Domain.ModelProtocol.OpenAiCompletions, endpoint, "BearerToken");
            secondary.AddCredential(Guid.NewGuid(), "encrypted", null, endpoint, null);
            secondary.SetHealth(true, 0, 1, DateTimeOffset.UtcNow);
            secondarySupplierId = secondary.Id;
            await context.AddAsync(secondary);
            var strategy = route.Nodes.Single(node => node.Kind == RouteNodeKind.Strategy);
            routeNodeId = Guid.NewGuid();
            routeEdgeId = Guid.NewGuid();
            await context.AddAsync(new RouteNode
            {
                Id = routeNodeId,
                RouteDefinitionId = route.Id,
                Kind = RouteNodeKind.Supplier,
                Name = secondary.Name,
                ConfigurationJson = JsonSerializer.Serialize(new { supplierId = secondary.Id, modelId = model.Id })
            });
            await context.AddAsync(new RouteEdge
            {
                Id = routeEdgeId,
                RouteDefinitionId = route.Id,
                SourceNodeId = strategy.Id,
                TargetNodeId = routeNodeId
            });
            var policy = new SecurityPolicy(Guid.NewGuid(), "Secondary only", null, 30, 365, DateTimeOffset.UtcNow);
            policy.Configure(false, false, 30, 365, DataClassification.Sensitive,
                JsonSerializer.Serialize(new[] { secondary.Id.ToString() }), DateTimeOffset.UtcNow);
            await context.AddAsync(policy);
            await context.SaveChangesAsync();
        }

        try
        {
            using var response = await client.PostAsJsonAsync("/v1/chat/completions", new
            {
                model = "company-default",
                messages = new[] { new { role = "user", content = "failover" } }
            });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var traceId = response.Headers.GetValues("X-Trace-Id").Single();
            using var scope = factory.Services.CreateScope();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<Anex.Application.Common.IUnitOfWork>();
            var call = unitOfWork.Repository<CallRecord>().Query().Single(item => item.TraceId == traceId);
            Assert.Equal(secondarySupplierId, call.SupplierId);
        }
        finally
        {
            using var scope = factory.Services.CreateScope();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<Anex.Application.Common.IUnitOfWork>();
            unitOfWork.Repository<SecurityPolicy>().Remove(unitOfWork.Repository<SecurityPolicy>().Query().Single(policy => policy.Name == "Secondary only"));
            unitOfWork.Repository<RouteEdge>().Remove(unitOfWork.Repository<RouteEdge>().Query().Single(edge => edge.Id == routeEdgeId));
            unitOfWork.Repository<RouteNode>().Remove(unitOfWork.Repository<RouteNode>().Query().Single(node => node.Id == routeNodeId));
            await unitOfWork.SaveChangesAsync();
        }
    }

    private static async Task<DeviceAuthorizationResponse> StartDeviceAsync(HttpClient client, string accessToken)
    {
        using var challenge = await client.PostAsJsonAsync("/api/v1/auth/device/challenge", new DeviceAuthorizationRequest(
            "test-client", "openid model:invoke", "device", Anex.Contracts.Auth.ClientType.CodeCli));
        challenge.EnsureSuccessStatusCode();
        var device = (await challenge.Content.ReadFromJsonAsync<DeviceAuthorizationResponse>())!;
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/device/approve");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Content = JsonContent.Create(new { userCode = device.UserCode });
        using var approved = await client.SendAsync(request);
        approved.EnsureSuccessStatusCode();
        return device;
    }

    private static async Task<TokenResponse> LoginAsync(HttpClient client, string subject, string? deviceId = null)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/development/login", new { subject, clientId = "anex-cli", deviceId });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TokenResponse>())!;
    }

    private static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToUpperInvariant();
}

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
// Modified for buyer acceptance and live journey hardening (2026-12-22).
// Modified to verify personal supplier offer persistence across updates (2026-12-25).
// Modified to exercise renamed personal routes and their employee API projections (2026-12-31).
// Modified to check personal supplier validation and native connection settings (2026-12-31).

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Anex.Contracts.Auth;
using Anex.Contracts.Catalog;
using Anex.Contracts.Common;
using Anex.Contracts.Routing;
using Anex.Domain.Telemetry;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using CatalogModelProtocol = Anex.Contracts.Catalog.ModelProtocol;

namespace Anex.Gateway.Tests;

public sealed class GatewayRegressionTests(GatewayFactory factory) : IClassFixture<GatewayFactory>
{
    [Theory]
    [InlineData("/api/v1/admin/overview")]
    [InlineData("/api/v1/admin/organizations")]
    [InlineData("/api/v1/admin/users")]
    [InlineData("/api/v1/admin/permissions")]
    [InlineData("/api/v1/admin/devices")]
    [InlineData("/api/v1/admin/suppliers")]
    [InlineData("/api/v1/admin/models")]
    [InlineData("/api/v1/admin/routing")]
    [InlineData("/api/v1/admin/resources")]
    [InlineData("/api/v1/admin/costs/summary")]
    [InlineData("/api/v1/admin/quotas")]
    [InlineData("/api/v1/admin/security/policies")]
    [InlineData("/api/v1/admin/audit-logs")]
    [InlineData("/api/v1/admin/alerts")]
    [InlineData("/api/v1/admin/config-releases")]
    [InlineData("/api/v1/admin/settings")]
    [InlineData("/api/v1/admin/identity-providers")]
    [InlineData("/api/v1/admin/developer-portal")]
    public async Task EmployeeIsDeniedAcrossAdministrativeControllerGroups(string path)
    {
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-employee");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.True(response.Headers.Contains("X-Trace-Id"));
    }

    [Fact]
    public async Task ChildEmployeeInheritsRootModelGrantsForListingAndInvocation()
    {
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-employee");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        using (var scope = factory.Services.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<Anex.Application.Common.IUnitOfWork>();
            var user = unitOfWork.Repository<Anex.Domain.Iam.User>().Query()
                .Single(employee => employee.Subject == "dev-employee");
            var organization = unitOfWork.Repository<Anex.Domain.Iam.Organization>().Query()
                .Single(node => node.Id == user.OrganizationId);
            var root = unitOfWork.Repository<Anex.Domain.Iam.Organization>().Query()
                .Single(node => node.ParentId == null);
            Assert.Equal(root.Id, organization.ParentId);
            Assert.True(unitOfWork.Repository<Anex.Domain.Iam.ModelGrant>().Query().Any(grant =>
                grant.Enabled && grant.OrganizationId == root.Id));
        }

        using var modelsResponse = await client.GetAsync("/api/v1/me/models");
        Assert.Equal(HttpStatusCode.OK, modelsResponse.StatusCode);
        using var models = JsonDocument.Parse(await modelsResponse.Content.ReadAsStringAsync());
        var names = models.RootElement.GetProperty("items").EnumerateArray()
            .Select(model => model.GetProperty("logicalName").GetString()).ToArray();
        Assert.Contains("company-default", names);
        Assert.Contains("company-anthropic", names);
        Assert.Contains("company-responses", names);
        Assert.Contains("company-embeddings", names);
        Assert.Contains("company-rerank", names);

        using var suppliersResponse = await client.GetAsync("/api/v1/me/suppliers");
        Assert.Equal(HttpStatusCode.OK, suppliersResponse.StatusCode);
        using var suppliers = JsonDocument.Parse(await suppliersResponse.Content.ReadAsStringAsync());
        var enterpriseDefault = suppliers.RootElement.GetProperty("items").EnumerateArray()
            .Single(supplier => supplier.GetProperty("isEnterpriseDefault").GetBoolean());
        Assert.Contains("company-default", enterpriseDefault.GetProperty("modelIds").EnumerateArray()
            .Select(modelId => modelId.GetString()));

        using var invocation = await client.PostAsJsonAsync("/v1/messages", new
        {
            model = "company-anthropic",
            max_tokens = 10,
            messages = new[] { new { role = "user", content = "inherited grant" } }
        });
        Assert.Equal(HttpStatusCode.OK, invocation.StatusCode);
    }

    [Theory]
    [InlineData("NodeAdmin")]
    [InlineData("Finance")]
    [InlineData("ReadOnlyAuditor")]
    public async Task SeededRolePresetsResolveOrganizationAndDescendantScope(string roleName)
    {
        using var scope = factory.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<Anex.Application.Common.IUnitOfWork>();
        var role = unitOfWork.Repository<Anex.Domain.Iam.Role>().Query().Single(item => item.Name == roleName);
        var engineering = unitOfWork.Repository<Anex.Domain.Iam.Organization>().Query()
            .Single(item => item.Code == "ENG");
        var child = new Anex.Domain.Iam.Organization(Guid.NewGuid(), roleName + " child", Guid.NewGuid().ToString("N"), engineering.Id, 0);
        var user = new Anex.Domain.Iam.User(Guid.NewGuid(), "scope-" + roleName, roleName, roleName + "@example.invalid", engineering.Id);
        await unitOfWork.Repository<Anex.Domain.Iam.Organization>().AddAsync(child);
        await unitOfWork.Repository<Anex.Domain.Iam.User>().AddAsync(user);
        await unitOfWork.Repository<Anex.Domain.Iam.UserRole>().AddAsync(new Anex.Domain.Iam.UserRole
        {
            UserId = user.Id,
            RoleId = role.Id
        });
        await unitOfWork.SaveChangesAsync();

        var claims = new[]
        {
            new Claim("sub", user.Id.ToString()),
            new Claim("org_node_id", engineering.Id.ToString()),
            new Claim("session_id", Guid.NewGuid().ToString()),
            new Claim("device_id", "scope-test"),
            new Claim("role", roleName)
        };
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"))
        };
        var accessor = new Anex.Gateway.Auth.PermissionContextAccessor(
            new HttpContextAccessor { HttpContext = httpContext }, unitOfWork);
        var context = accessor.Current;
        Assert.Contains(engineering.Id, context.OrganizationScope);
        Assert.Contains(child.Id, context.OrganizationScope);
    }

    [Fact]
    public async Task SeededRolePresetsHaveExpectedLeastPrivilegePermissions()
    {
        using var scope = factory.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<Anex.Application.Common.IUnitOfWork>();
        var roles = unitOfWork.Repository<Anex.Domain.Iam.Role>().Query().ToArray();
        foreach (var name in new[] { "PlatformAdmin", "OrganizationAdmin", "NodeAdmin", "SecurityAuditor", "Employee", "WorkloadOwner", "Finance", "ReadOnlyAuditor" })
        {
            Assert.Contains(roles, role => role.Name == name);
        }

        foreach (var name in new[] { "Employee", "WorkloadOwner", "Finance", "ReadOnlyAuditor" })
        {
            var role = roles.Single(item => item.Name == name);
            var permissions = unitOfWork.Repository<Anex.Domain.Iam.RolePermission>().Query()
                .Where(permission => permission.RoleId == role.Id).Select(permission => permission.Permission).ToArray();
            Assert.DoesNotContain(permissions, permission => permission.EndsWith(":manage", StringComparison.Ordinal) ||
                permission == Anex.Domain.Permissions.SessionRevoke);
        }
    }

    [Fact]
    public async Task SupplierCreationPersistsRegionAndEncryptsWriteOnlyCredential()
    {
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-platform-admin");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        const string secret = "acceptance-write-only-secret";
        using var response = await client.PostAsJsonAsync("/api/v1/admin/suppliers", new CreateSupplierRequest(
            "Acceptance Supplier", CatalogModelProtocol.OpenAiChatCompletions,
            "https://93.184.216.34/v1", "cn-east", SupplierAuthenticationMethod.ApiKeyHeader,
            CredentialSecret: secret));
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        using var supplier = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("cn-east", supplier.RootElement.GetProperty("region").GetString());
        Assert.Equal(1, supplier.RootElement.GetProperty("credentialCount").GetInt32());
        Assert.DoesNotContain(secret, supplier.RootElement.GetRawText());

        var supplierId = Guid.Parse(supplier.RootElement.GetProperty("id").GetString()!);
        using var scope = factory.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<Anex.Application.Common.IUnitOfWork>();
        var credential = unitOfWork.Repository<Anex.Domain.Catalog.SupplierCredential>().Query()
            .Single(item => item.SupplierId == supplierId);
        Assert.NotEqual(secret, credential.EncryptedSecret);
        Assert.DoesNotContain(secret, credential.EncryptedSecret);
        Assert.Null(credential.SecretReference);
    }

    [Fact]
    public async Task PlatformAdminCanSaveValidateAndPublishRouteVersion()
    {
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-platform-admin");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        using var listResponse = await client.GetAsync("/api/v1/admin/routing");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var routes = JsonSerializer.Deserialize<PagedResponse<RouteDefinition>>(
            await listResponse.Content.ReadAsStringAsync(), new JsonSerializerOptions(JsonSerializerDefaults.Web)
            {
                Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
            });
        var current = Assert.IsAssignableFrom<IReadOnlyList<RouteDefinition>>(routes!.Items).First();

        using var saveResponse = await client.PostAsJsonAsync("/api/v1/admin/routing", new SaveRouteDefinitionRequest(
            current.Name, current.Nodes, current.Edges, current.Reliability, current.Version));
        Assert.True(saveResponse.StatusCode == HttpStatusCode.Created, await saveResponse.Content.ReadAsStringAsync());
        var draft = JsonSerializer.Deserialize<RouteDefinition>(
            await saveResponse.Content.ReadAsStringAsync(), new JsonSerializerOptions(JsonSerializerDefaults.Web)
            {
                Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
            });
        Assert.NotNull(draft);
        Assert.Equal(current.Version + 1, draft.Version);

        using var validation = await client.PostAsync($"/api/v1/admin/routing/{draft.Id}/validate", null);
        Assert.Equal(HttpStatusCode.OK, validation.StatusCode);
        using var publish = await client.PostAsJsonAsync($"/api/v1/admin/routing/{draft.Id}/publish",
            new PublishRouteRequest(draft.Version, "console-confirmed", "Acceptance regression"));
        Assert.Equal(HttpStatusCode.OK, publish.StatusCode);
    }

    [Fact]
    public async Task PlatformAdminOverviewSucceeds()
    {
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-platform-admin");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        using var response = await client.GetAsync("/api/v1/admin/overview");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task OverviewAppliesRequestedTimeRange()
    {
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-platform-admin");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        using var invocation = await client.PostAsJsonAsync("/v1/chat/completions", new
        {
            model = "company-default",
            messages = new[] { new { role = "user", content = "overview range" } }
        });
        Assert.Equal(HttpStatusCode.OK, invocation.StatusCode);

        var now = DateTimeOffset.UtcNow;
        var from = Uri.EscapeDataString(now.AddMinutes(-5).ToString("O"));
        var to = Uri.EscapeDataString(now.AddMinutes(5).ToString("O"));
        using var current = await client.GetAsync($"/api/v1/admin/overview?from={from}&to={to}");
        Assert.Equal(HttpStatusCode.OK, current.StatusCode);
        using var currentJson = JsonDocument.Parse(await current.Content.ReadAsStringAsync());
        Assert.True(currentJson.RootElement.GetProperty("analytics").GetProperty("requestCount").GetInt64() > 0);

        var futureFrom = Uri.EscapeDataString(now.AddDays(1).ToString("O"));
        var futureTo = Uri.EscapeDataString(now.AddDays(2).ToString("O"));
        using var future = await client.GetAsync($"/api/v1/admin/overview?from={futureFrom}&to={futureTo}");
        Assert.Equal(HttpStatusCode.OK, future.StatusCode);
        using var futureJson = JsonDocument.Parse(await future.Content.ReadAsStringAsync());
        Assert.Equal(0, futureJson.RootElement.GetProperty("analytics").GetProperty("requestCount").GetInt64());
    }

    [Fact]
    public async Task EmployeeModelProjectionsDoNotExposeUpstreamOrSupplierDetails()
    {
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-employee");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        foreach (var path in new[] { "/api/v1/me/models", "/api/v1/me" })
        {
            using var response = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var json = await response.Content.ReadAsStringAsync();
            Assert.DoesNotContain("upstreamModelId", json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("supplierId", json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("endpoint", json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("credential", json, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task OpenApiUsesDocumentedRoutesAndHidesDevelopmentEndpoints()
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/openapi/v1.json");
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var paths = document.RootElement.GetProperty("paths").EnumerateObject().Select(p => p.Name).ToArray();
        Assert.Contains("/v1/resources/usage", paths);
        Assert.Contains("/v1/events", paths);
        Assert.Contains("/v1/approval-events", paths);
        Assert.Contains("/v1/files", paths);
        Assert.Contains("/v1/batches", paths);
        Assert.Contains("/v1/token/count", paths);
        Assert.DoesNotContain(paths, path => path.StartsWith("/api/v1/v1/", StringComparison.Ordinal));
        Assert.DoesNotContain(paths, path => path.StartsWith("/mock/", StringComparison.Ordinal));
        Assert.DoesNotContain("/api/v1/auth/development/login", paths);
        foreach (var path in new[] { "/api/v1/admin/suppliers/{id}/test", "/api/v1/me/suppliers/{id}/test" })
        {
            var result = document.RootElement.GetProperty("paths").GetProperty(path).GetProperty("post")
                .GetProperty("responses").GetProperty("200").GetProperty("content").GetProperty("application/json");
            Assert.Equal("#/components/schemas/SupplierHealthResponse", result.GetProperty("schema").GetProperty("$ref").GetString());
        }

        var adminResponses = document.RootElement.GetProperty("paths").GetProperty("/api/v1/admin/users")
            .GetProperty("get").GetProperty("responses").EnumerateObject().Select(response => response.Name).ToArray();
        foreach (var status in new[] { "400", "401", "403", "404", "409", "429", "500" })
        {
            Assert.Contains(status, adminResponses);
        }

        foreach (var path in new[]
        {
            "/api/v1/admin/overview", "/api/v1/admin/developer-portal", "/api/v1/admin/settings",
            "/api/v1/admin/config-releases/diagnostics", "/api/v1/me", "/api/v1/me/help"
        })
        {
            var success = document.RootElement.GetProperty("paths").GetProperty(path)
                .GetProperty("get").GetProperty("responses").GetProperty("200");
            Assert.True(success.TryGetProperty("content", out _), $"Missing success content metadata for {path}");
            Assert.True(success.GetProperty("content").TryGetProperty("application/json", out var media));
            Assert.True(media.TryGetProperty("schema", out _), $"Missing success schema for {path}");
        }
    }

    [Theory]
    [InlineData("page=0", "invalid_pagination")]
    [InlineData("pageSize=501", "invalid_pagination")]
    [InlineData("pageSize=not-a-number", "validation_error")]
    public async Task PaginationBoundariesReturnDocumentedBadRequest(string query, string expectedCode)
    {
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-platform-admin");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        using var response = await client.GetAsync($"/api/v1/admin/users?{query}");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(response.Headers.Contains("X-Trace-Id"));
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(expectedCode, problem.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task NativeModelsAndAnthropicMessagesUseNativePropertyNames()
    {
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-platform-admin");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        using var models = await client.GetAsync("/v1/models");
        var modelJson = await models.Content.ReadAsStringAsync();
        Assert.Contains("\"owned_by\"", modelJson);
        Assert.DoesNotContain("logicalName", modelJson, StringComparison.OrdinalIgnoreCase);

        using var message = await client.PostAsJsonAsync("/v1/messages", new
        {
            model = "company-anthropic",
            max_tokens = 10,
            messages = new[] { new { role = "user", content = "hello" } }
        });
        Assert.Equal(HttpStatusCode.OK, message.StatusCode);
        var anthropic = await message.Content.ReadAsStringAsync();
        Assert.Contains("\"input_tokens\"", anthropic);
        Assert.DoesNotContain("inputTokens", anthropic);
    }

    [Fact]
    public async Task SuccessfulCallsAndTotalOnlyUsageAreMeteredCorrectly()
    {
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-platform-admin");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        var cases = new[]
        {
            ("/v1/chat/completions", "company-default", "{\"model\":\"company-default\",\"messages\":[{\"role\":\"user\",\"content\":\"hello\"}]}"),
            ("/v1/embeddings", "company-embeddings", "{\"model\":\"company-embeddings\",\"input\":\"hello\"}"),
            ("/v1/rerank", "company-rerank", "{\"model\":\"company-rerank\",\"query\":\"hello\",\"documents\":[\"hello\"]}")
        };
        foreach (var (path, _, body) in cases)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, path);
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");
            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var traceId = response.Headers.GetValues("X-Trace-Id").Single();
            using var scope = factory.Services.CreateScope();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<Anex.Application.Common.IUnitOfWork>();
            var records = unitOfWork.Repository<CallRecord>().Query().ToArray();
            var call = records.SingleOrDefault(record => record.TraceId == traceId);
            Assert.True(call is not null, $"Trace {traceId} was not persisted. Stored traces: {string.Join(", ", records.Select(r => r.TraceId))}");
            Assert.True(call!.Success);
            Assert.Null(call.ErrorCode);
            Assert.Null(call.ErrorCategory);
            Assert.Equal(12L, call.InputTokens);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TotalTimeoutStopsSlowBodiesAndStreams(bool stream)
    {
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-platform-admin");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/v1/chat/completions");
        request.Content = new StringContent(JsonSerializer.Serialize(new
        {
            model = "company-default",
            messages = new[] { new { role = "user", content = stream ? "slow-stream" : "slow-body" } },
            stream
        }), Encoding.UTF8, "application/json");
        using var response = await client.SendAsync(request);
        var content = await response.Content.ReadAsStringAsync();
        if (stream)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("request_timeout", content);
        }
        else
        {
            Assert.Equal(HttpStatusCode.GatewayTimeout, response.StatusCode);
            Assert.Contains("request_timeout", content);
        }
    }

    [Fact]
    public async Task PersonalRouteTakesPrecedenceOverEnterpriseRoute()
    {
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-employee");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        using var modelsResponse = await client.GetAsync("/api/v1/me/models");
        using var models = JsonDocument.Parse(await modelsResponse.Content.ReadAsStringAsync());
        var logicalModel = models.RootElement.GetProperty("items").EnumerateArray()
            .Single(model => model.GetProperty("logicalName").GetString() == "company-default");
        using var supplierResponse = await client.PostAsJsonAsync("/api/v1/me/suppliers", new CreatePersonalSupplierRequest(
            "Personal precedence", CatalogModelProtocol.OpenAiChatCompletions, "http://127.0.0.1:8787/v1",
            SupplierAuthenticationMethod.BearerToken, "test-only", null,
            [new PersonalSupplierOfferInput("offer", "Personal upstream", null)], true));
        supplierResponse.EnsureSuccessStatusCode();
        using var supplierScope = factory.Services.CreateScope();
        var supplierUnitOfWork = supplierScope.ServiceProvider.GetRequiredService<Anex.Application.Common.IUnitOfWork>();
        var supplier = supplierUnitOfWork.Repository<Anex.Domain.Catalog.PersonalSupplier>()
            .Query(s => s.Models).Single(s => s.Name == "Personal precedence");
        var modelId = logicalModel.GetProperty("id").GetString()!;
        using var routeResponse = await client.PostAsJsonAsync("/api/v1/me/routes", new CreatePersonalRouteRequest(
            modelId, "Daily coding", PersonalRouteStrategy.Priority, supplier.Id.ToString(), supplier.Models.Single().ModelName));
        routeResponse.EnsureSuccessStatusCode();
        var route = (await routeResponse.Content.ReadFromJsonAsync<PersonalRouteSummary>(ContractJson.DefaultOptions))!;
        Assert.Equal(modelId, route.ModelId);
        Assert.Equal("company-default", route.ModelCode);
        Assert.Equal("offer", route.PrimaryModelName);
        using var updateResponse = await client.PutAsJsonAsync($"/api/v1/me/routes/{route.Id}",
            new UpdatePersonalRouteRequest("Renamed route", PersonalRouteStrategy.Priority,
                supplier.Id.ToString(), "offer", EntityStatus.Active));
        updateResponse.EnsureSuccessStatusCode();
        client.DefaultRequestHeaders.Remove("Idempotency-Key");
        var detail = (await client.GetFromJsonAsync<PersonalRouteDetail>($"/api/v1/me/routes/{route.Id}", ContractJson.DefaultOptions))!;
        Assert.Equal("Renamed route", detail.Route.ModelName);
        Assert.Equal(modelId, detail.Route.ModelId);
        Assert.Equal("company-default", detail.Route.ModelCode);
        Assert.Equal(supplier.Models.Single().Id.ToString(), detail.PrimaryModelId);
        Assert.DoesNotContain("upstream", detail.Route.PrimarySupplierName, StringComparison.OrdinalIgnoreCase);
        using var invocation = await client.PostAsJsonAsync("/v1/chat/completions", new
        {
            model = "company-default",
            messages = new[] { new { role = "user", content = "personal route" } }
        });
        invocation.EnsureSuccessStatusCode();
        var traceId = invocation.Headers.GetValues("X-Trace-Id").Single();
        using var scope = factory.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<Anex.Application.Common.IUnitOfWork>();
        var call = unitOfWork.Repository<CallRecord>().Query().Single(record => record.TraceId == traceId);
        Assert.Contains("Employee personal route", call.RouteDecisionJson);
        Assert.Contains(route.Id, call.RouteDecisionJson);
        Assert.Equal(supplier.Id, call.SupplierId);

        using var stop = await client.PutAsJsonAsync($"/api/v1/me/routes/{route.Id}",
            new UpdatePersonalRouteRequest("Renamed route", PersonalRouteStrategy.Priority,
                supplier.Id.ToString(), "offer", EntityStatus.Inactive));
        stop.EnsureSuccessStatusCode();
        var stopped = (await client.GetFromJsonAsync<PersonalRouteDetail>($"/api/v1/me/routes/{route.Id}", ContractJson.DefaultOptions))!;
        Assert.Equal(EntityStatus.Disabled, stopped.Route.Status);
        Assert.Equal(modelId, stopped.Route.ModelId);
        using var deleted = await client.DeleteAsync($"/api/v1/me/routes/{route.Id}");
        deleted.EnsureSuccessStatusCode();
        using var missing = await client.GetAsync($"/api/v1/me/routes/{route.Id}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task PersonalSupplierRejectsAmbiguousOffersBeforeChangingTheConnection()
    {
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-employee");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        var name = "Personal validation " + Guid.NewGuid().ToString("N");
        var original = new PersonalSupplierOfferInput("Review", "Review", null);
        var duplicate = new PersonalSupplierOfferInput(" review ", "Review copy", null);
        using var invalidCreate = await client.PostAsJsonAsync("/api/v1/me/suppliers", new CreatePersonalSupplierRequest(
            name, CatalogModelProtocol.OpenAiResponses, "http://127.0.0.1:8787/v1",
            SupplierAuthenticationMethod.BearerToken, "test-only", null, [original, duplicate], true));
        Assert.Equal(HttpStatusCode.BadRequest, invalidCreate.StatusCode);

        using var create = await client.PostAsJsonAsync("/api/v1/me/suppliers", new CreatePersonalSupplierRequest(
            name, CatalogModelProtocol.OpenAiResponses, "http://127.0.0.1:8787/v1",
            SupplierAuthenticationMethod.BearerToken, "test-only", "personal-region", [original], true));
        create.EnsureSuccessStatusCode();
        var saved = (await create.Content.ReadFromJsonAsync<PersonalSupplierSummary>(ContractJson.DefaultOptions))!;
        Assert.True(saved.PolicyConfirmed);
        Assert.True(saved.Healthy);
        var path = $"/api/v1/me/suppliers/{saved.Id}";
        using var invalidUpdate = await client.PutAsJsonAsync(path, new UpdatePersonalSupplierRequest(
            name, "http://127.0.0.1:8787/v2", SupplierAuthenticationMethod.ApiKeyHeader, null, null,
            [original, duplicate], EntityStatus.Inactive, true));
        Assert.Equal(HttpStatusCode.BadRequest, invalidUpdate.StatusCode);
        var incompleteOffer = JsonSerializer.SerializeToElement(new
        {
            modelId = "Review",
            displayName = "Review",
            price = new { inputPerMillionTokens = 1, currency = "USD" }
        }, ContractJson.DefaultOptions).Deserialize<PersonalSupplierOfferInput>(ContractJson.DefaultOptions)!;
        using var missingOutput = await client.PutAsJsonAsync(path, new UpdatePersonalSupplierRequest(
            name, "http://127.0.0.1:8787/v2", SupplierAuthenticationMethod.ApiKeyHeader, null, null,
            [incompleteOffer], EntityStatus.Inactive, true));
        Assert.Equal(HttpStatusCode.BadRequest, missingOutput.StatusCode);

        var detail = (await client.GetFromJsonAsync<PersonalSupplierDetail>(path, ContractJson.DefaultOptions))!;
        Assert.Equal(CatalogModelProtocol.OpenAiResponses, detail.Supplier.Protocol);
        Assert.Equal(EntityStatus.Active, detail.Supplier.Status);
        Assert.Equal(SupplierAuthenticationMethod.BearerToken, detail.AuthenticationMethod);
        Assert.Equal("personal-region", detail.Region);
        Assert.Equal("http://127.0.0.1:8787/v1", detail.Endpoint);
        Assert.Equal("Review", Assert.Single(detail.Models).ModelId);
        Assert.Null(detail.Models[0].Price);
        Assert.DoesNotContain("test-only", JsonSerializer.Serialize(detail), StringComparison.Ordinal);
    }

    [Fact]
    public async Task PersonalSupplierUpdatePreservesOffersAndPersistsNewModels()
    {
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-employee");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        var name = "Personal update " + Guid.NewGuid().ToString("N");
        using var createResponse = await client.PostAsJsonAsync("/api/v1/me/suppliers", new CreatePersonalSupplierRequest(
            name, CatalogModelProtocol.OpenAiChatCompletions, "http://127.0.0.1:8787/v1",
            SupplierAuthenticationMethod.BearerToken, "test-only", null,
            [new PersonalSupplierOfferInput("keep-model", "Keep model", null)], true));
        createResponse.EnsureSuccessStatusCode();
        Guid supplierId;
        Guid originalOfferId;
        using (var scope = factory.Services.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<Anex.Application.Common.IUnitOfWork>();
            var supplier = unitOfWork.Repository<Anex.Domain.Catalog.PersonalSupplier>()
                .Query(s => s.Models).Single(item => item.Name == name);
            supplierId = supplier.Id;
            originalOfferId = supplier.Models.Single().Id;
        }

        using var updateResponse = await client.PutAsJsonAsync($"/api/v1/me/suppliers/{supplierId}",
            new UpdatePersonalSupplierRequest(name, "http://127.0.0.1:8787/v1",
                SupplierAuthenticationMethod.BearerToken, null, null,
                [
                    new PersonalSupplierOfferInput("keep-model", "Keep model", new PersonalSupplierPriceInput(0m, 3m, null, "CNY")),
                    new PersonalSupplierOfferInput("new-model", "New model", new PersonalSupplierPriceInput(1m, 2m, null, "CNY"))
                ],
                EntityStatus.Active, true));
        updateResponse.EnsureSuccessStatusCode();
        using var verifyScope = factory.Services.CreateScope();
        var verifyUnitOfWork = verifyScope.ServiceProvider.GetRequiredService<Anex.Application.Common.IUnitOfWork>();
        var updated = verifyUnitOfWork.Repository<Anex.Domain.Catalog.PersonalSupplier>()
            .Query(s => s.Models).Single(item => item.Id == supplierId);
        Assert.Equal(2, updated.Models.Count);
        Assert.Equal(originalOfferId, updated.Models.Single(model => model.ModelName == "keep-model").Id);
        Assert.Equal(0m, updated.Models.Single(model => model.ModelName == "keep-model").InputPricePerMillion);
        Assert.Contains(updated.Models, model => model.ModelName == "new-model");
    }

    [Fact]
    public async Task WebRefreshUsesRotatingHttpOnlyCookieAndReplayRevokesSession()
    {
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        var start = await client.PostAsJsonAsync("/api/v1/auth/authorize", new AuthorizationRequest(
            "anex-web", "http://localhost/auth/callback", "openid profile model:invoke offline_access",
            "web-state", "nonce", "placeholder", "S256", "device", ClientType.Web));
        start.EnsureSuccessStatusCode();
        var authorization = (await start.Content.ReadFromJsonAsync<AuthorizationStartResponse>())!;
        var query = QueryHelpers.ParseQuery(new Uri(authorization.AuthorizationUrl).Query);
        using var approval = await client.GetAsync($"/oauth/authorize?request_id={query["request_id"]}");
        Assert.Equal(HttpStatusCode.Redirect, approval.StatusCode);
        Assert.Equal(authorization.State, QueryHelpers.ParseQuery(approval.Headers.Location!.Query)["state"].ToString());
        var code = QueryHelpers.ParseQuery(approval.Headers.Location.Query)["code"].ToString();
        using var tokenResponse = await client.PostAsJsonAsync("/api/v1/auth/token", new TokenRequest(
            "authorization_code", code, "http://localhost/auth/callback", "anex-web", authorization.CodeVerifier));
        tokenResponse.EnsureSuccessStatusCode();
        var setCookie = tokenResponse.Headers.GetValues("Set-Cookie")
            .Single(cookie => cookie.StartsWith("anex_refresh=", StringComparison.Ordinal));
        Assert.Contains("anex_refresh=", setCookie);
        Assert.Contains("HttpOnly", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("SameSite=strict", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Path=/", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Secure", setCookie, StringComparison.OrdinalIgnoreCase);
        var tokens = await tokenResponse.Content.ReadFromJsonAsync<TokenResponse>();
        Assert.Null(tokens!.RefreshToken);

        using var refresh = await client.PostAsJsonAsync("/api/v1/auth/token/refresh", new { });
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        var rotated = await refresh.Content.ReadFromJsonAsync<TokenResponse>();
        Assert.False(string.IsNullOrWhiteSpace(rotated!.AccessToken));
        Assert.Null(rotated.RefreshToken);
        var oldCookie = setCookie.Split(';')[0];

        using var replayClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var replayRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/token/refresh");
        replayRequest.Content = JsonContent.Create(new { });
        replayRequest.Headers.Add("Cookie", oldCookie);
        using var replay = await replayClient.SendAsync(replayRequest);
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        using var accessRequest = new HttpRequestMessage(HttpMethod.Get, "/api/v1/me/models");
        accessRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", rotated.AccessToken);
        using var revoked = await client.SendAsync(accessRequest);
        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
    }

    [Fact]
    public async Task DevelopmentWebLoginUsesRefreshCookieAndRequestedDevice()
    {
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        using var login = await client.PostAsJsonAsync("/api/v1/auth/development/login", new
        {
            subject = "dev-employee",
            clientId = "anex-web",
            deviceId = "development-web-device"
        });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var cookies = login.Headers.GetValues("Set-Cookie").ToArray();
        var refreshCookie = cookies.Single(cookie => cookie.StartsWith("anex_refresh=", StringComparison.Ordinal));
        var accessCookie = cookies.Single(cookie => cookie.StartsWith("anex_access=", StringComparison.Ordinal));
        Assert.Contains("HttpOnly", refreshCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("HttpOnly", accessCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("SameSite=strict", accessCookie, StringComparison.OrdinalIgnoreCase);
        var tokens = await login.Content.ReadFromJsonAsync<TokenResponse>();
        Assert.False(string.IsNullOrWhiteSpace(tokens!.AccessToken));
        Assert.Null(tokens.RefreshToken);

        using var cookieClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var negotiateRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/realtime/dashboard/negotiate?negotiateVersion=1");
        negotiateRequest.Headers.Add("Cookie", accessCookie.Split(';')[0]);
        using var negotiate = await cookieClient.SendAsync(negotiateRequest);
        Assert.Equal(HttpStatusCode.OK, negotiate.StatusCode);
        using var unauthorizedApi = new HttpRequestMessage(HttpMethod.Get, "/api/v1/me/models");
        unauthorizedApi.Headers.Add("Cookie", accessCookie.Split(';')[0]);
        using var cookieOnlyApi = await cookieClient.SendAsync(unauthorizedApi);
        Assert.Equal(HttpStatusCode.Unauthorized, cookieOnlyApi.StatusCode);

        using var scope = factory.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<Anex.Application.Common.IUnitOfWork>();
        var device = unitOfWork.Repository<Anex.Domain.Iam.Device>().Query()
            .Single(item => item.Identifier == "development-web-device");
        Assert.Equal("anex-web", device.ClientType);
        Assert.Contains(unitOfWork.Repository<Anex.Domain.Iam.Session>().Query(),
            session => session.DeviceId == device.Id && session.ClientId == "anex-web");

        using var refresh = await client.PostAsJsonAsync("/api/v1/auth/token/refresh", new { });
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        var rotated = await refresh.Content.ReadFromJsonAsync<TokenResponse>();
        Assert.Null(rotated!.RefreshToken);
        Assert.False(string.IsNullOrWhiteSpace(rotated.AccessToken));
    }

    [Fact]
    public async Task DevelopmentMockSupportsFileAndBatchLifecycle()
    {
        using var client = factory.CreateClient();
        using var form = new MultipartFormDataContent();
        var content = new ByteArrayContent(Encoding.UTF8.GetBytes("mock upload"));
        content.Headers.ContentType = new MediaTypeHeaderValue("application/jsonl");
        form.Add(content, "file", "mock-input.jsonl");
        form.Add(new StringContent("batch"), "purpose");
        using var upload = await client.PostAsync("/mock/v1/files", form);
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        using var uploadJson = JsonDocument.Parse(await upload.Content.ReadAsStringAsync());
        var fileId = uploadJson.RootElement.GetProperty("id").GetString()!;

        using var list = await client.GetAsync("/mock/v1/files");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        using var fileContent = await client.GetAsync($"/mock/v1/files/{fileId}/content");
        Assert.Equal("mock file content", await fileContent.Content.ReadAsStringAsync());

        using var submit = await client.PostAsJsonAsync("/mock/v1/batches", new
        {
            input_file_id = fileId,
            endpoint = "/v1/chat/completions",
            completion_window = "24h"
        });
        Assert.Equal(HttpStatusCode.OK, submit.StatusCode);
        using var batchJson = JsonDocument.Parse(await submit.Content.ReadAsStringAsync());
        var batchId = batchJson.RootElement.GetProperty("id").GetString()!;
        var outputFileId = batchJson.RootElement.GetProperty("output_file_id").GetString()!;
        using var status = await client.GetAsync($"/mock/v1/batches/{batchId}");
        Assert.Contains("completed", await status.Content.ReadAsStringAsync());
        using var results = await client.GetAsync($"/mock/v1/files/{outputFileId}/content");
        Assert.Contains("custom_id", await results.Content.ReadAsStringAsync());
        using var retry = await client.PostAsJsonAsync("/mock/v1/batches", new
        {
            input_file_id = fileId,
            endpoint = "/v1/chat/completions",
            completion_window = "24h"
        });
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        using var cancel = await client.PostAsync($"/mock/v1/batches/{batchId}/cancel", null);
        Assert.Contains("cancelled", await cancel.Content.ReadAsStringAsync());
        using var delete = await client.DeleteAsync($"/mock/v1/files/{fileId}");
        Assert.Contains("\"deleted\":true", await delete.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task NativeFilesBatchesAndTokenCountUseMetadataOnlyContracts()
    {
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dev-platform-admin");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        using var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(Encoding.UTF8.GetBytes("batch input"));
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/jsonl");
        form.Add(fileContent, "file", "input.jsonl");
        form.Add(new StringContent("batch"), "purpose");
        using var upload = await client.PostAsync("/v1/files", form);
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        var file = await upload.Content.ReadFromJsonAsync<JsonElement>();
        var fileId = file.GetProperty("id").GetString()!;
        Assert.False(file.TryGetProperty("supplierFileId", out _));
        Assert.False(file.TryGetProperty("supplierId", out _));

        using var list = await client.GetAsync("/v1/files");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        using var batchResponse = await client.PostAsJsonAsync("/v1/batches", new
        {
            input_file_id = fileId,
            endpoint = "/v1/chat/completions",
            completion_window = "24h"
        });
        Assert.Equal(HttpStatusCode.OK, batchResponse.StatusCode);
        var batch = await batchResponse.Content.ReadFromJsonAsync<JsonElement>();
        var batchId = batch.GetProperty("id").GetString()!;
        Assert.NotEqual("batch-upstream-1", batchId);
        using var status = await client.GetAsync($"/v1/batches/{batchId}");
        Assert.Equal(HttpStatusCode.OK, status.StatusCode);
        var statusJson = await status.Content.ReadAsStringAsync();
        Assert.Contains("completed", statusJson);
        using var statusDocument = JsonDocument.Parse(statusJson);
        var outputFileId = statusDocument.RootElement.GetProperty("output_file_id").GetString()!;
        Assert.NotEqual("file-output-1", outputFileId);
        using var mappedOutput = await client.GetAsync($"/v1/files/{outputFileId}");
        Assert.Equal(HttpStatusCode.OK, mappedOutput.StatusCode);
        using var results = await client.GetAsync($"/v1/batches/{batchId}/results");
        Assert.Equal(HttpStatusCode.OK, results.StatusCode);
        Assert.Contains("custom_id", await results.Content.ReadAsStringAsync());

        using var count = await client.PostAsJsonAsync("/v1/token/count", new
        {
            model = "company-default",
            messages = new[] { new { role = "user", content = "hello" } }
        });
        Assert.Equal(HttpStatusCode.OK, count.StatusCode);
        var countJson = await count.Content.ReadAsStringAsync();
        Assert.Contains("input_tokens", countJson);

        using var scope = factory.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<Anex.Application.Common.IUnitOfWork>();
        var storedFile = unitOfWork.Repository<Anex.Domain.Gateway.FileRecord>().Query()
            .Single(file => file.SupplierFileId == "file-supplier-1");
        Assert.Equal("file-supplier-1", storedFile.SupplierFileId);
        Assert.Equal("input.jsonl", storedFile.FileName);
        Assert.Equal(64, storedFile.ContentSha256.Length);
        Assert.Null(typeof(Anex.Domain.Gateway.FileRecord).GetProperty("Content"));
    }

    private static async Task<TokenResponse> LoginAsync(HttpClient client, string subject)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/development/login", new { subject });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TokenResponse>())!;
    }
}

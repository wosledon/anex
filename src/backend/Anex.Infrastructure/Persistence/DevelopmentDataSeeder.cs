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

using System.Text.Json;
using Anex.Application.Common;
using Anex.Domain;
using Anex.Domain.Catalog;
using Anex.Domain.Configuration;
using Anex.Domain.Cost;
using Anex.Domain.Iam;
using Anex.Domain.Resources;
using Anex.Domain.Routing;
using Anex.Domain.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Anex.Infrastructure.Persistence;

public sealed class DevelopmentDataSeeder(IUnitOfWork unitOfWork, ISecretProtector secrets,
    IApplicationClock clock, IConfiguration configuration)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (await unitOfWork.Repository<User>().Query().AnyAsync(cancellationToken))
        {
            await SynchronizePresetPermissionsAsync(cancellationToken);
            return;
        }

        var now = clock.UtcNow;
        var root = new Organization(Guid.NewGuid(), "Anex Demo Enterprise", "ANEX", null, 0);
        var engineering = new Organization(Guid.NewGuid(), "Engineering", "ENG", root.Id, 0);
        await unitOfWork.Repository<Organization>().AddAsync(root);
        await unitOfWork.Repository<Organization>().AddAsync(engineering);

        var platformRole = new Role(Guid.NewGuid(), "PlatformAdmin", "Full platform administration");
        foreach (var permission in Anex.Domain.Permissions.All.Distinct())
        {
            platformRole.Permissions.Add(new RolePermission { RoleId = platformRole.Id, Permission = permission });
        }

        var employeeRole = new Role(Guid.NewGuid(), "Employee", "Employee self-service and model invocation");
        foreach (var permission in Anex.Domain.Permissions.Employee)
        {
            employeeRole.Permissions.Add(new RolePermission { RoleId = employeeRole.Id, Permission = permission });
        }

        var organizationRole = new Role(Guid.NewGuid(), "OrganizationAdmin", "Organization-scoped administration");
        foreach (var permission in Anex.Domain.Permissions.OrganizationAdmin.Distinct())
        {
            organizationRole.Permissions.Add(new RolePermission { RoleId = organizationRole.Id, Permission = permission });
        }

        var additionalPresets = new (string Name, string Description, IReadOnlyCollection<string> Permissions)[]
        {
            ("NodeAdmin", "Node-scoped member, device, model permission, and budget administration", Anex.Domain.Permissions.NodeAdmin),
            ("SecurityAuditor", "Security policy, audit, alert, and authorized call review", Anex.Domain.Permissions.SecurityAuditor),
            ("WorkloadOwner", "Workload model invocation and own usage review", Anex.Domain.Permissions.WorkloadOwner),
            ("Finance", "Cost, budget, quota, and allocation reporting", Anex.Domain.Permissions.Finance),
            ("ReadOnlyAuditor", "Read-only configuration, log, and report review", Anex.Domain.Permissions.ReadOnlyAuditor)
        };
        foreach (var preset in additionalPresets)
        {
            var role = new Role(Guid.NewGuid(), preset.Name, preset.Description);
            foreach (var permission in preset.Permissions.Distinct())
            {
                role.Permissions.Add(new RolePermission { RoleId = role.Id, Permission = permission });
            }

            await unitOfWork.Repository<Role>().AddAsync(role);
        }

        await unitOfWork.Repository<Role>().AddAsync(platformRole);
        await unitOfWork.Repository<Role>().AddAsync(employeeRole);
        await unitOfWork.Repository<Role>().AddAsync(organizationRole);
        var admin = new User(Guid.NewGuid(), "dev-platform-admin", "Development Administrator", "admin@anex.invalid", root.Id);
        var employee = new User(Guid.NewGuid(), "dev-employee", "Development Employee", "employee@anex.invalid", engineering.Id);
        await unitOfWork.Repository<User>().AddAsync(admin);
        await unitOfWork.Repository<User>().AddAsync(employee);
        await unitOfWork.Repository<UserRole>().AddAsync(new UserRole { UserId = admin.Id, RoleId = platformRole.Id });
        await unitOfWork.Repository<UserRole>().AddAsync(new UserRole { UserId = employee.Id, RoleId = employeeRole.Id });

        var endpoint = configuration["Seed:MockUpstreamBaseUrl"] ?? "http://127.0.0.1:5099/v1";
        var encrypted = await secrets.ProtectAsync("development-only-not-a-secret", cancellationToken);
        var supplier = new Supplier(Guid.NewGuid(), "Development Mock Supplier", ModelProtocol.OpenAiCompletions,
            new Uri(endpoint), "BearerToken");
        supplier.AddCredential(Guid.NewGuid(), encrypted, null, supplier.Endpoint, "local");
        supplier.SetHealth(true, 0, 25, now);
        await unitOfWork.Repository<Supplier>().AddAsync(supplier);
        var defaultModel = new ModelDefinition(Guid.NewGuid(), "company-default", "Company Default", supplier.Id,
            ModelProtocol.OpenAiCompletions, "mock-chat", ModelCapabilities.Text | ModelCapabilities.ToolCalling |
            ModelCapabilities.StructuredOutput | ModelCapabilities.Streaming, 128000, 8192);
        defaultModel.Update("Company Default", "General and code assistance using the local mock upstream.",
            defaultModel.Protocol, defaultModel.UpstreamModelId, defaultModel.Capabilities, defaultModel.ContextLength,
            defaultModel.MaxOutputTokens, now);
        defaultModel.AddPrice(1m, 2m, "CNY", now);
        await unitOfWork.Repository<ModelDefinition>().AddAsync(defaultModel);
        await unitOfWork.Repository<ModelGrant>().AddAsync(new ModelGrant { ModelId = defaultModel.Id, OrganizationId = root.Id });
        await unitOfWork.Repository<ModelGrant>().AddAsync(new ModelGrant { ModelId = defaultModel.Id, UserId = employee.Id });

        var personalDefault = new PersonalSupplier(Guid.NewGuid(), employee.Id, "Enterprise Default Supplier",
            ModelProtocol.OpenAiCompletions, new Uri(endpoint), "BearerToken", encrypted, true);
        personalDefault.ConfirmPolicy(false, now);
        personalDefault.AddModel("company-default", "mock-chat", 1m, 2m, "CNY", 128000);
        await unitOfWork.Repository<PersonalSupplier>().AddAsync(personalDefault);

        var route = new RouteDefinition(Guid.NewGuid(), "company-default-route", 1, now);
        route.SetReliability(JsonSerializer.Serialize(new
        {
            maxRetries = 2,
            connectTimeoutMilliseconds = 5000,
            firstTokenTimeoutMilliseconds = 30000,
            idleTimeoutMilliseconds = 30000,
            totalTimeoutMilliseconds = 120000,
            circuitBreakerErrorRate = 0.5,
            circuitBreakerMinimumSamples = 10,
            healthCheckIntervalSeconds = 60,
            removeUnhealthyUpstreams = true,
            maxConcurrentRequests = 10,
            queueCapacity = 20,
            degradationOrder = new[] { "backup", "cache", "error" }
        }));
        var entry = route.AddNode(RouteNodeKind.ExposedModel, "company-default",
            JsonSerializer.Serialize(new { modelId = defaultModel.Id.ToString() }), 0, 0);
        var strategy = route.AddNode(RouteNodeKind.Strategy, "Priority",
            JsonSerializer.Serialize(new { strategy = "Priority" }), 200, 0);
        var upstream = route.AddNode(RouteNodeKind.Supplier, supplier.Name,
            JsonSerializer.Serialize(new { supplierId = supplier.Id.ToString(), modelId = defaultModel.Id.ToString() }), 400, 0);
        route.AddEdge(entry.Id, strategy.Id);
        route.AddEdge(strategy.Id, upstream.Id, 1, 0);
        route.ValidateAndPublish(admin.Id, now, new HashSet<Guid> { defaultModel.Id },
            new HashSet<Guid> { supplier.Id }, new HashSet<Guid> { supplier.Id });
        await unitOfWork.Repository<RouteDefinition>().AddAsync(route);

        var anthropicSupplier = new Supplier(Guid.NewGuid(), "Development Mock Anthropic", ModelProtocol.AnthropicMessages,
            new Uri(endpoint), "ApiKeyHeader");
        anthropicSupplier.AddCredential(Guid.NewGuid(), encrypted, null, anthropicSupplier.Endpoint, "local");
        anthropicSupplier.SetHealth(true, 0, 20, now);
        await unitOfWork.Repository<Supplier>().AddAsync(anthropicSupplier);
        var anthropicModel = new ModelDefinition(Guid.NewGuid(), "company-anthropic", "Company Anthropic", anthropicSupplier.Id,
            ModelProtocol.AnthropicMessages, "mock-anthropic", ModelCapabilities.Text | ModelCapabilities.Streaming, 128000, 8192);
        anthropicModel.AddPrice(1m, 2m, "CNY", now);
        await unitOfWork.Repository<ModelDefinition>().AddAsync(anthropicModel);
        await unitOfWork.Repository<ModelGrant>().AddAsync(new ModelGrant { ModelId = anthropicModel.Id, OrganizationId = root.Id });

        var responsesModel = new ModelDefinition(Guid.NewGuid(), "company-responses", "Company Responses", supplier.Id,
            ModelProtocol.OpenAiResponses, "mock-responses", ModelCapabilities.Text | ModelCapabilities.Streaming, 128000, 8192);
        responsesModel.AddPrice(1m, 2m, "CNY", now);
        await unitOfWork.Repository<ModelDefinition>().AddAsync(responsesModel);
        await unitOfWork.Repository<ModelGrant>().AddAsync(new ModelGrant { ModelId = responsesModel.Id, OrganizationId = root.Id });

        var embeddingModel = new ModelDefinition(Guid.NewGuid(), "company-embeddings", "Company Embeddings", supplier.Id,
            ModelProtocol.Embeddings, "mock-embeddings", ModelCapabilities.Embedding | ModelCapabilities.Streaming, 8192, 1);
        embeddingModel.AddPrice(0.1m, 0m, "CNY", now);
        await unitOfWork.Repository<ModelDefinition>().AddAsync(embeddingModel);
        await unitOfWork.Repository<ModelGrant>().AddAsync(new ModelGrant { ModelId = embeddingModel.Id, OrganizationId = root.Id });
        var rerankModel = new ModelDefinition(Guid.NewGuid(), "company-rerank", "Company Rerank", supplier.Id,
            ModelProtocol.Rerank, "mock-rerank", ModelCapabilities.Rerank | ModelCapabilities.Streaming, 8192, 1);
        rerankModel.AddPrice(0.1m, 0m, "CNY", now);
        await unitOfWork.Repository<ModelDefinition>().AddAsync(rerankModel);
        await unitOfWork.Repository<ModelGrant>().AddAsync(new ModelGrant { ModelId = rerankModel.Id, OrganizationId = root.Id });

        foreach (var seededModel in new[] { anthropicModel, responsesModel, embeddingModel, rerankModel })
        {
            var seededRoute = new RouteDefinition(Guid.NewGuid(), seededModel.Code + "-route", 1, now);
            var seededEntry = seededRoute.AddNode(RouteNodeKind.ExposedModel, seededModel.Code,
                JsonSerializer.Serialize(new { modelId = seededModel.Id.ToString() }));
            var seededStrategy = seededRoute.AddNode(RouteNodeKind.Strategy, "Priority",
                JsonSerializer.Serialize(new { strategy = "Priority" }), 200, 0);
            var seededSupplier = seededModel.SupplierId == anthropicSupplier.Id ? anthropicSupplier : supplier;
            var seededUpstream = seededRoute.AddNode(RouteNodeKind.Supplier, seededSupplier.Name,
                JsonSerializer.Serialize(new { supplierId = seededModel.SupplierId.ToString(), modelId = seededModel.Id.ToString() }), 400, 0);
            seededRoute.AddEdge(seededEntry.Id, seededStrategy.Id);
            seededRoute.AddEdge(seededStrategy.Id, seededUpstream.Id);
            seededRoute.ValidateAndPublish(admin.Id, now, new HashSet<Guid> { seededModel.Id },
                new HashSet<Guid> { seededModel.SupplierId }, new HashSet<Guid> { seededModel.SupplierId });
            await unitOfWork.Repository<RouteDefinition>().AddAsync(seededRoute);
        }

        var monthStart = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
        await unitOfWork.Repository<Budget>().AddAsync(new Budget(Guid.NewGuid(), root.Id, null, "Enterprise monthly budget",
            10000m, "CNY", monthStart, monthStart.AddMonths(1)));
        await unitOfWork.Repository<Budget>().AddAsync(new Budget(Guid.NewGuid(), engineering.Id, null, "Engineering monthly budget",
            2000m, "CNY", monthStart, monthStart.AddMonths(1)));
        var employeeQuota = new Quota(Guid.NewGuid(), "Employee daily tokens", QuotaDimension.TotalTokens,
            QuotaPeriod.Day, 1_000_000, engineering.Id, employee.Id, null, null);
        await unitOfWork.Repository<Quota>().AddAsync(employeeQuota);
        await unitOfWork.Repository<Quota>().AddAsync(new Quota(Guid.NewGuid(), "Organization daily tokens",
            QuotaDimension.TotalTokens, QuotaPeriod.Day, 50_000_000, root.Id, null, null, null));

        await unitOfWork.Repository<SecurityPolicy>().AddAsync(new SecurityPolicy(Guid.NewGuid(), "Default enterprise policy",
            null, 30, 365, now));
        await unitOfWork.Repository<AlertRule>().AddAsync(new AlertRule(Guid.NewGuid(), "High upstream error rate",
            AlertCategory.Operational, "upstream.error_rate", 0.5m, 300, AlertSeverity.Critical, null, now));
        var snapshot = JsonSerializer.Serialize(new
        {
            runtime = new { operatingMode = "Normal" },
            models = new[] { defaultModel.Code },
            currency = "CNY"
        });
        await unitOfWork.Repository<ConfigVersion>().AddAsync(new ConfigVersion(Guid.NewGuid(), 1, snapshot,
            admin.Id.ToString(), RunMode.Normal, now));
        await unitOfWork.Repository<SystemSetting>().AddAsync(new SystemSetting
        {
            Key = "run-mode",
            ValueJson = "\"Normal\"",
            UpdatedAt = now,
            UpdatedBy = admin.Id.ToString()
        });
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task SynchronizePresetPermissionsAsync(CancellationToken cancellationToken)
    {
        var presets = new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal)
        {
            ["PlatformAdmin"] = Anex.Domain.Permissions.All,
            ["OrganizationAdmin"] = Anex.Domain.Permissions.OrganizationAdmin,
            ["Employee"] = Anex.Domain.Permissions.Employee,
            ["NodeAdmin"] = Anex.Domain.Permissions.NodeAdmin,
            ["SecurityAuditor"] = Anex.Domain.Permissions.SecurityAuditor,
            ["WorkloadOwner"] = Anex.Domain.Permissions.WorkloadOwner,
            ["Finance"] = Anex.Domain.Permissions.Finance,
            ["ReadOnlyAuditor"] = Anex.Domain.Permissions.ReadOnlyAuditor
        };
        var roles = (await unitOfWork.Repository<Role>().Query(r => r.Permissions).ToArrayAsync(cancellationToken))
            .Where(role => presets.ContainsKey(role.Name)).ToArray();
        foreach (var role in roles)
        {
            var expected = presets[role.Name].ToHashSet(StringComparer.Ordinal);
            foreach (var permission in role.Permissions.Where(permission => !expected.Contains(permission.Permission)).ToArray())
            {
                unitOfWork.Repository<RolePermission>().Remove(permission);
            }

            foreach (var permission in expected.Where(permission => role.Permissions.All(item => item.Permission != permission)))
            {
                role.Permissions.Add(new RolePermission { RoleId = role.Id, Permission = permission });
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}

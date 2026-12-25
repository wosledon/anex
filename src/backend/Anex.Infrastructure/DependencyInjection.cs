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
// Modified to stop automatic models.dev catalog sync (2026-12-23).
// Modified to add scoped API key authentication (2026-12-23).
// Modified to register cost currency conversion services (2026-12-25).
// Modified to register admin identity provider management (2026-12-25).

using Anex.Application.Catalog;
using Anex.Application.Common;
using Anex.Application.Configuration;
using Anex.Application.Cost;
using Anex.Application.Gateway;
using Anex.Application.Iam;
using Anex.Application.Resources;
using Anex.Application.Routing;
using Anex.Application.Security;
using Anex.Application.Telemetry;
using Anex.Infrastructure.External;
using Anex.Infrastructure.Jobs;
using Anex.Infrastructure.Persistence;
using Anex.Infrastructure.Secrets;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Anex.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddAnexInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection("Database").Get<DatabaseOptions>() ?? new DatabaseOptions();
        var resolver = new DatabaseProviderResolver(configuration);
        var provider = resolver.Resolve();
        services.AddSingleton(provider);
        services.AddSingleton<IDatabaseStatus, ProviderDatabaseStatus>();
        services.AddSingleton<PreviewStore>();
        services.AddMemoryCache();
        services.AddSingleton(sp => sp.GetRequiredService<ILoggerFactory>().CreateLogger("Anex.Infrastructure"));

        if (provider.IsSqlite)
        {
            services.AddDbContext<SqliteAnexDbContext>(builder => provider.ConfigureOptions(builder, options.ConnectionString));
            services.AddScoped<AnexDbContext>(sp => sp.GetRequiredService<SqliteAnexDbContext>());
        }
        else
        {
            services.AddDbContext<PostgresAnexDbContext>(builder => provider.ConfigureOptions(builder, options.ConnectionString));
            services.AddScoped<AnexDbContext>(sp => sp.GetRequiredService<PostgresAnexDbContext>());
        }

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IAuditWriter, AuditWriter>();
        services.AddScoped<IOutboxWriter, OutboxWriter>();
        services.AddScoped<DatabaseInitializer>();
        services.AddScoped<DevelopmentDataSeeder>();
        services.AddScoped<ISecretProtector, DataProtectionSecretProtector>();
        services.AddSingleton<EnvironmentSecretProvider>();
        services.AddSingleton<VaultSecretProvider>();
        services.AddSingleton<KmsSecretProvider>();
        services.AddSingleton<ISecretProvider>(sp => new CompositeSecretProvider(
        [
            sp.GetRequiredService<EnvironmentSecretProvider>(),
            sp.GetRequiredService<VaultSecretProvider>(),
            sp.GetRequiredService<KmsSecretProvider>()
        ]));
        services.AddSingleton<ITokenPolicy, TokenPolicyOptions>();
        services.AddSingleton<IAuthConfiguration, AuthConfiguration>();
        services.AddSingleton<ICostPolicy, CostPolicyOptions>();
        services.AddScoped<ICurrencyConverter, CurrencyConverter>();
        services.AddSingleton<IModelReliabilityPolicy, ReliabilityOptions>();
        services.AddSingleton<IOutboundEndpointPolicy, OutboundEndpointPolicy>();
        services.AddSingleton(sp => PinnedUpstreamHandler.Create(sp.GetRequiredService<IOutboundEndpointPolicy>()));
        services.AddSingleton(sp => new PinnedUpstreamClient(new HttpClient(sp.GetRequiredService<SocketsHttpHandler>())
        {
            Timeout = TimeSpan.FromSeconds(150)
        }));
        services.AddSingleton<IConcurrencyLimiter, InMemoryConcurrencyLimiter>();
        services.AddSingleton<ICircuitBreaker, InMemoryCircuitBreaker>();
        services.AddSingleton<IIdempotencyStore, InMemoryIdempotencyStore>();
        services.AddSingleton<IContentSecurityInspector, MetadataContentSecurityInspector>();
        services.AddScoped<UpstreamTransport>();
        services.AddScoped<IUpstreamTransport>(sp => sp.GetRequiredService<UpstreamTransport>());
        services.AddScoped<IAuxiliaryUpstreamTransport>(sp => sp.GetRequiredService<UpstreamTransport>());
        services.AddScoped<ISupplierProbe>(sp => sp.GetRequiredService<UpstreamTransport>());
        services.AddScoped<IModelsDevCatalog, ModelsDevCatalog>();
        services.AddSingleton<IAlertNotifier, AlertNotifier>();

        services.AddScoped<IIdentityService, IdentityService>();
        services.AddScoped<IAuthenticationService, AuthenticationService>();
        services.AddScoped<IIdentityProviderService, IdentityProviderService>();
        services.AddScoped<IApiKeyService, ApiKeyService>();
        services.AddScoped<ICatalogService, CatalogService>();
        services.AddScoped<IRoutingService, RoutingService>();
        services.AddScoped<IResourceService, ResourceService>();
        services.AddScoped<IResourceUsageCollector, ResourceService>();
        services.AddScoped<ITelemetryService, TelemetryService>();
        services.AddScoped<ICostService, CostService>();
        services.AddScoped<ISecurityService, SecurityService>();
        services.AddScoped<ISecurityEventWriter, SecurityEventWriter>();
        services.AddScoped<IAlertService, AlertService>();
        services.AddScoped<IConfigurationService, ConfigurationService>();
        services.AddScoped<IModelInvocationService, ModelInvocationService>();
        services.AddScoped<IAuxiliaryGatewayService, AuxiliaryGatewayService>();

        services.AddScoped<IOrganizationSyncJob, OrganizationSyncJob>();
        services.AddScoped<IOrganizationSyncSchedulerJob, OrganizationSyncSchedulerJob>();
        services.AddScoped<IHealthCheckJob, HealthCheckJob>();
        services.AddScoped<IOutboxDispatcher, OutboxDispatcher>();
        services.AddScoped<IRetentionCleanupJob, RetentionCleanupJob>();
        services.AddScoped<IAlertEscalationJob, AlertEscalationJob>();
        services.AddScoped<IAuditArchiveJob, AuditArchiveJob>();
        services.AddScoped<IQuotaRefreshJob, QuotaRefreshJob>();
        services.AddScoped<ICostCalibrationJob, CostCalibrationJob>();
        services.AddSingleton<IJobEnqueuer, HangfireJobEnqueuer>();

        services.AddHttpClient("models-dev", client => client.Timeout = TimeSpan.FromSeconds(30));
        services.AddHttpClient("organization-sync", client => client.Timeout = TimeSpan.FromSeconds(30));
        services.AddHttpClient("notifications", client => client.Timeout = TimeSpan.FromSeconds(15));
        services.AddHttpClient("vault", client => client.Timeout = TimeSpan.FromSeconds(15));
        services.AddHttpClient("kms", client => client.Timeout = TimeSpan.FromSeconds(15));
        services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database", tags: ["ready"]);
        return services;
    }
}

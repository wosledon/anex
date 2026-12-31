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
// Modified to preserve the catalog model reference on named personal routes (2026-12-31).
// Modified to index stable session pagination by employee and last activity (2026-12-31).
// Modified to persist admin-managed identity providers (2026-12-25).
// Modified to map reservation optimistic concurrency (2026-12-25).
// Modified to scope model codes to their supplier (2026-12-22).
// Modified to add scoped API key authentication (2026-12-23).
// Modified to map usage reservations and budget concurrency (2026-12-25).
// Modified to persist external identity links and local password credentials (2026-12-24).
// Modified to index call records by their usage reservation (2026-12-29).

using System.Text.Json;
using Anex.Domain;
using Anex.Domain.Catalog;
using Anex.Domain.Configuration;
using Anex.Domain.Cost;
using Anex.Domain.Gateway;
using Anex.Domain.Iam;
using Anex.Domain.Resources;
using Anex.Domain.Routing;
using Anex.Domain.Security;
using Anex.Domain.Telemetry;
using Microsoft.EntityFrameworkCore;

namespace Anex.Infrastructure.Persistence;

public class AnexDbContext(DbContextOptions options) : DbContext(options)
{
    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<OrganizationSyncRun> OrganizationSyncRuns => Set<OrganizationSyncRun>();
    public DbSet<OrganizationSyncConflict> OrganizationSyncConflicts => Set<OrganizationSyncConflict>();
    public DbSet<User> Users => Set<User>();
    public DbSet<ExternalIdentity> ExternalIdentities => Set<ExternalIdentity>();
    public DbSet<IdentityProvider> IdentityProviders => Set<IdentityProvider>();
    public DbSet<LocalPasswordCredential> LocalPasswordCredentials => Set<LocalPasswordCredential>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<DataScope> DataScopes => Set<DataScope>();
    public DbSet<ModelGrant> ModelGrants => Set<ModelGrant>();
    public DbSet<NetworkPolicy> NetworkPolicies => Set<NetworkPolicy>();
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<WorkloadIdentity> WorkloadIdentities => Set<WorkloadIdentity>();
    public DbSet<ApiKey> ApiKeys => Set<ApiKey>();
    public DbSet<AuthorizationRequest> AuthorizationRequests => Set<AuthorizationRequest>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<SupplierCredential> SupplierCredentials => Set<SupplierCredential>();
    public DbSet<ModelDefinition> Models => Set<ModelDefinition>();
    public DbSet<ModelAlias> ModelAliases => Set<ModelAlias>();
    public DbSet<ModelPrice> ModelPrices => Set<ModelPrice>();
    public DbSet<PersonalSupplier> PersonalSuppliers => Set<PersonalSupplier>();
    public DbSet<PersonalModelOffer> PersonalModelOffers => Set<PersonalModelOffer>();
    public DbSet<RouteDefinition> RouteDefinitions => Set<RouteDefinition>();
    public DbSet<RouteNode> RouteNodes => Set<RouteNode>();
    public DbSet<RouteEdge> RouteEdges => Set<RouteEdge>();
    public DbSet<PersonalRoute> PersonalRoutes => Set<PersonalRoute>();
    public DbSet<ResourceDefinition> ResourceDefinitions => Set<ResourceDefinition>();
    public DbSet<ResourceAuthorization> ResourceAuthorizations => Set<ResourceAuthorization>();
    public DbSet<ResourceContent> ResourceContents => Set<ResourceContent>();
    public DbSet<AssetObservation> AssetObservations => Set<AssetObservation>();
    public DbSet<AssetRecord> AssetRecords => Set<AssetRecord>();
    public DbSet<UsageEvent> UsageEvents => Set<UsageEvent>();
    public DbSet<WorkspaceContext> WorkspaceContexts => Set<WorkspaceContext>();
    public DbSet<ApprovalEvent> ApprovalEvents => Set<ApprovalEvent>();
    public DbSet<CallRecord> CallRecords => Set<CallRecord>();
    public DbSet<Budget> Budgets => Set<Budget>();
    public DbSet<Quota> Quotas => Set<Quota>();
    public DbSet<QuotaUsage> QuotaUsages => Set<QuotaUsage>();
    public DbSet<UsageReservation> UsageReservations => Set<UsageReservation>();
    public DbSet<ExchangeRate> ExchangeRates => Set<ExchangeRate>();
    public DbSet<CostAllocationRule> CostAllocationRules => Set<CostAllocationRule>();
    public DbSet<RateLimitRule> RateLimitRules => Set<RateLimitRule>();
    public DbSet<SecurityPolicy> SecurityPolicies => Set<SecurityPolicy>();
    public DbSet<SecurityEvent> SecurityEvents => Set<SecurityEvent>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<AlertRule> AlertRules => Set<AlertRule>();
    public DbSet<AlertEvent> AlertEvents => Set<AlertEvent>();
    public DbSet<ConfigVersion> ConfigVersions => Set<ConfigVersion>();
    public DbSet<ConfigRelease> ConfigReleases => Set<ConfigRelease>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
    public DbSet<OutboxEvent> OutboxEvents => Set<OutboxEvent>();
    public DbSet<FileRecord> Files => Set<FileRecord>();
    public DbSet<BatchRecord> Batches => Set<BatchRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Ignore<IDomainEvent>();
        modelBuilder.Entity<OrganizationSyncConflict>().Property(e => e.Id).ValueGeneratedNever();
        modelBuilder.Entity<AuditLog>().Property(e => e.Id).ValueGeneratedNever();
        modelBuilder.Entity<UsageEvent>().Property(e => e.Id).ValueGeneratedNever();
        modelBuilder.Entity<OutboxEvent>().Property(e => e.Id).ValueGeneratedNever();
        modelBuilder.Entity<CallRecord>().Property(e => e.Id).ValueGeneratedNever();

        foreach (var entity in modelBuilder.Model.GetEntityTypes().ToList())
        {
            if (typeof(AggregateRoot).IsAssignableFrom(entity.ClrType))
            {
                modelBuilder.Entity(entity.ClrType).Ignore(nameof(AggregateRoot.DomainEvents));
            }

            foreach (var property in entity.GetProperties().Where(p => p.ClrType == typeof(string) && p.Name.EndsWith("Json", StringComparison.Ordinal)))
            {
                property.SetColumnType("TEXT");
            }

            foreach (var property in entity.GetProperties().Where(p => p.ClrType.IsEnum || (Nullable.GetUnderlyingType(p.ClrType)?.IsEnum ?? false)))
            {
                modelBuilder.Entity(entity.ClrType).Property(property.Name).HasConversion<string>();
            }
        }

        modelBuilder.Entity<Organization>(entity =>
        {
            entity.ToTable("Organizations");
            entity.HasIndex(e => e.Code).IsUnique();
            entity.HasIndex(e => e.ParentId);
            entity.HasMany(e => e.Members).WithOne(u => u.Organization).HasForeignKey(u => u.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(e => e.SyncRuns).WithOne(r => r.Organization).HasForeignKey(r => r.OrganizationId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("Users");
            entity.HasIndex(e => e.Subject).IsUnique();
            entity.HasIndex(e => e.OrganizationId);
            entity.HasMany<ExternalIdentity>().WithOne(identity => identity.User).HasForeignKey(identity => identity.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany<LocalPasswordCredential>().WithOne(credential => credential.User).HasForeignKey(credential => credential.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(e => e.Roles).WithOne(r => r.User!).HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(e => e.Sessions).WithOne(s => s.User!).HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(e => e.PersonalSuppliers).WithOne(s => s.Employee!).HasForeignKey(s => s.EmployeeId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(e => e.PersonalRoutes).WithOne(r => r.Employee!).HasForeignKey(r => r.EmployeeId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<ExternalIdentity>(entity =>
        {
            entity.ToTable("ExternalIdentities");
            entity.HasIndex(identity => new { identity.ProviderId, identity.TenantId, identity.Subject }).IsUnique();
            entity.HasIndex(identity => identity.UserId);
        });
        modelBuilder.Entity<IdentityProvider>(entity =>
        {
            entity.ToTable("IdentityProviders");
            entity.HasIndex(provider => provider.ProviderId).IsUnique();
            entity.HasIndex(provider => new { provider.Enabled, provider.SortOrder });
        });
        modelBuilder.Entity<LocalPasswordCredential>(entity =>
        {
            entity.ToTable("LocalPasswordCredentials");
            entity.HasIndex(credential => credential.UserId).IsUnique();
            entity.HasIndex(credential => credential.NormalizedUsername).IsUnique();
        });

        modelBuilder.Entity<Role>(entity =>
        {
            entity.ToTable("Roles");
            entity.HasIndex(e => e.Name).IsUnique();
            entity.HasMany(e => e.Permissions).WithOne().HasForeignKey(p => p.RoleId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(e => e.Users).WithOne(r => r.Role!).HasForeignKey(r => r.RoleId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<RolePermission>(entity => entity.ToTable("RolePermissions").HasKey(e => new { e.RoleId, e.Permission }));
        modelBuilder.Entity<UserRole>(entity => entity.ToTable("UserRoles").HasKey(e => new { e.UserId, e.RoleId }));
        modelBuilder.Entity<DataScope>(entity => entity.ToTable("UserDataScopes").HasIndex(e => e.SubjectId));
        modelBuilder.Entity<ModelGrant>(entity => entity.ToTable("ModelAccessGrants").HasIndex(e => new { e.ModelId, e.OrganizationId, e.RoleId, e.UserId }));
        modelBuilder.Entity<NetworkPolicy>(entity => entity.ToTable("NetworkAccessPolicies"));

        modelBuilder.Entity<Device>(entity =>
        {
            entity.ToTable("Devices");
            entity.HasIndex(e => new { e.Identifier, e.ClientType }).IsUnique();
        });
        modelBuilder.Entity<Session>(entity =>
        {
            entity.ToTable("Sessions");
            entity.HasIndex(e => new { e.UserId, e.Status });
            entity.HasIndex(e => new { e.UserId, e.LastActivityAt, e.Id });
            entity.HasMany(e => e.RefreshTokens).WithOne(t => t.Session!).HasForeignKey(t => t.SessionId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.ToTable("RefreshTokens");
            entity.HasIndex(e => e.TokenHash).IsUnique();
            entity.Property(e => e.RowVersion).IsConcurrencyToken();
        });
        modelBuilder.Entity<WorkloadIdentity>(entity => entity.ToTable("WorkloadIdentities").HasIndex(e => e.Name).IsUnique());
        modelBuilder.Entity<ApiKey>(entity =>
        {
            entity.ToTable("ApiKeys");
            entity.HasIndex(e => e.KeyHash).IsUnique();
            entity.HasIndex(e => new { e.OwnerUserId, e.Status });
            entity.HasIndex(e => e.WorkloadIdentityId);
            entity.HasIndex(e => e.OrganizationId);
        });
        modelBuilder.Entity<AuthorizationRequest>(entity =>
        {
            entity.ToTable("AuthorizationRequests");
            entity.HasIndex(e => e.AuthorizationCodeHash).IsUnique();
            entity.HasIndex(e => e.UserCodeHash).IsUnique();
            entity.Property(e => e.ProviderId).HasDefaultValue("company");
            entity.Property(e => e.RowVersion).IsConcurrencyToken();
        });

        modelBuilder.Entity<Supplier>(entity =>
        {
            entity.ToTable("Suppliers");
            entity.HasIndex(e => e.Name);
            entity.HasMany(e => e.Credentials).WithOne(c => c.Supplier!).HasForeignKey(c => c.SupplierId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(e => e.Models).WithOne(m => m.Supplier!).HasForeignKey(m => m.SupplierId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<SupplierCredential>(entity =>
        {
            entity.ToTable("SupplierCredentials");
            entity.Property(e => e.Endpoint).HasConversion(v => v.ToString(), v => new Uri(v));
        });
        modelBuilder.Entity<ModelDefinition>(entity =>
        {
            entity.ToTable("Models");
            entity.HasIndex(e => new { e.SupplierId, e.Code }).IsUnique();
            entity.HasMany(e => e.Aliases).WithOne().HasForeignKey(a => a.ModelId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(e => e.Prices).WithOne().HasForeignKey(p => p.ModelId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<ModelAlias>(entity => entity.ToTable("ModelAliases").HasIndex(e => new { e.ModelId, e.Alias }).IsUnique());
        modelBuilder.Entity<ModelPrice>(entity => entity.ToTable("ModelPrices").HasIndex(e => new { e.ModelId, e.EffectiveFrom }));
        modelBuilder.Entity<PersonalSupplier>(entity =>
        {
            entity.ToTable("PersonalSuppliers");
            entity.Property(e => e.Endpoint).HasConversion(v => v.ToString(), v => new Uri(v));
            entity.HasIndex(e => new { e.EmployeeId, e.Name });
            entity.HasMany(e => e.Models).WithOne().HasForeignKey(m => m.SupplierId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<PersonalModelOffer>(entity => entity.ToTable("PersonalModelOffers").HasIndex(e => new { e.SupplierId, e.ModelName }));

        modelBuilder.Entity<RouteDefinition>(entity =>
        {
            entity.ToTable("RouteDefinitions");
            entity.HasIndex(e => new { e.Name, e.Version }).IsUnique();
            entity.HasMany(e => e.Nodes).WithOne(n => n.RouteDefinition!).HasForeignKey(n => n.RouteDefinitionId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(e => e.Edges).WithOne().HasForeignKey(e => e.RouteDefinitionId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<RouteNode>(entity =>
        {
            entity.ToTable("RouteNodes");
            entity.HasMany(e => e.OutgoingEdges).WithOne(e => e.SourceNode!).HasForeignKey(e => e.SourceNodeId).OnDelete(DeleteBehavior.NoAction);
            entity.HasMany(e => e.IncomingEdges).WithOne(e => e.TargetNode!).HasForeignKey(e => e.TargetNodeId).OnDelete(DeleteBehavior.NoAction);
        });
        modelBuilder.Entity<RouteEdge>(entity => entity.ToTable("RouteEdges").HasIndex(e => e.SourceNodeId));
        modelBuilder.Entity<PersonalRoute>(entity =>
        {
            entity.ToTable("PersonalRoutes");
            entity.HasIndex(e => new { e.EmployeeId, e.ModelName });
            entity.HasOne(e => e.ModelDefinition).WithMany().HasForeignKey(e => e.ModelDefinitionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.Employee!).WithMany().HasForeignKey(e => e.EmployeeId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(e => e.PrimarySupplier!).WithMany().HasForeignKey(e => e.PrimarySupplierId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(e => e.PrimaryModelOffer!).WithMany().HasForeignKey(e => e.PrimaryModelOfferId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(e => e.FallbackSupplier!).WithMany().HasForeignKey(e => e.FallbackSupplierId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(e => e.FallbackModelOffer!).WithMany().HasForeignKey(e => e.FallbackModelOfferId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<ResourceDefinition>(entity =>
        {
            entity.ToTable("ResourceDefinitions");
            entity.HasIndex(e => new { e.Kind, e.Name, e.Version }).IsUnique();
            entity.HasMany(e => e.Authorizations).WithOne().HasForeignKey(a => a.ResourceId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<ResourceAuthorization>(entity => entity.ToTable("ResourceAuthorizations").HasIndex(e => e.ResourceId));
        modelBuilder.Entity<ResourceContent>(entity => entity.ToTable("ResourceContents").HasIndex(e => new { e.ResourceId, e.Version }));
        modelBuilder.Entity<AssetObservation>(entity =>
        {
            entity.ToTable("AssetObservations");
            entity.HasIndex(e => new { e.Kind, e.ResourceKey }).IsUnique();
            entity.HasMany(e => e.Assets).WithOne(a => a.Observation!).HasForeignKey(a => a.ObservationId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<AssetRecord>(entity => entity.ToTable("AssetRecords").HasIndex(e => new { e.ResourceId, e.ResourceVersion }));

        // PostgreSQL uses (Id, OccurredAt) physical primary keys for partitioned high-volume tables;
        // EF retains Id as the logical entity key for provider-neutral access.
        modelBuilder.Entity<UsageEvent>(entity =>
        {
            entity.ToTable("UsageEvents");
            entity.HasIndex(e => new { e.EmployeeId, e.EventId }).IsUnique();
            entity.HasIndex(e => new { e.OrganizationId, e.OccurredAt });
            entity.HasIndex(e => e.TraceId);
        });
        modelBuilder.Entity<WorkspaceContext>(entity =>
        {
            entity.ToTable("WorkspaceContexts");
            entity.HasIndex(e => new { e.EmployeeId, e.WorkspaceId }).IsUnique();
        });
        modelBuilder.Entity<ApprovalEvent>(entity =>
        {
            entity.ToTable("ApprovalEvents");
            entity.HasIndex(e => e.EventId).IsUnique();
            entity.HasIndex(e => e.TraceId);
        });
        modelBuilder.Entity<CallRecord>(entity =>
        {
            entity.ToTable("CallDetails");
            entity.HasIndex(e => e.TraceId);
            entity.HasIndex(e => e.ReservationId);
            entity.HasIndex(e => new { e.OrganizationId, e.StartedAt });
            entity.HasIndex(e => new { e.EmployeeId, e.StartedAt });
            entity.HasIndex(e => new { e.WorkloadIdentityId, e.StartedAt });
        });

        modelBuilder.Entity<Budget>(entity =>
        {
            entity.ToTable("Budgets");
            entity.HasIndex(e => new { e.OrganizationId, e.PeriodStart, e.PeriodEnd });
            entity.Property(e => e.RowVersion).IsConcurrencyToken();
        });
        modelBuilder.Entity<Quota>(entity => entity.ToTable("Quotas").HasIndex(e => new { e.OrganizationId, e.EmployeeId, e.WorkloadIdentityId, e.ModelId }));
        modelBuilder.Entity<QuotaUsage>(entity =>
        {
            entity.ToTable("QuotaUsages");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.RowVersion).IsConcurrencyToken();
            entity.HasIndex(e => new { e.QuotaId, e.PeriodStart, e.PeriodEnd }).IsUnique();
            entity.HasOne(e => e.Quota!).WithMany().HasForeignKey(e => e.QuotaId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<UsageReservation>(entity =>
        {
            entity.ToTable("UsageReservations");
            entity.Property(e => e.RowVersion).IsConcurrencyToken();
            entity.HasIndex(e => new { e.Status, e.ExpiresAt });
            entity.HasIndex(e => e.TraceId);
        });
        modelBuilder.Entity<ExchangeRate>(entity => entity.ToTable("ExchangeRates").HasIndex(e => new { e.BaseCurrency, e.QuoteCurrency, e.EffectiveAt }));
        modelBuilder.Entity<CostAllocationRule>(entity => entity.ToTable("CostAllocationRules"));
        modelBuilder.Entity<RateLimitRule>(entity => entity.ToTable("RateLimitRules").HasIndex(e => new { e.SubjectType, e.SubjectId }));

        modelBuilder.Entity<SecurityPolicy>(entity => entity.ToTable("SecurityPolicies").HasIndex(e => e.OrganizationId));
        modelBuilder.Entity<SecurityEvent>(entity =>
        {
            entity.ToTable("SecurityEvents");
            entity.HasIndex(e => new { e.OrganizationId, e.OccurredAt });
            entity.HasIndex(e => e.TraceId);
        });
        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.ToTable("AuditLogs");
            entity.HasIndex(e => new { e.OrganizationId, e.OccurredAt });
            entity.HasIndex(e => e.TraceId);
        });
        modelBuilder.Entity<AlertRule>(entity => entity.ToTable("AlertRules").HasIndex(e => new { e.Category, e.Metric }));
        modelBuilder.Entity<AlertEvent>(entity =>
        {
            entity.ToTable("AlertEvents");
            entity.HasIndex(e => new { e.OrganizationId, e.Status });
            entity.HasOne(e => e.Rule).WithMany().HasForeignKey(e => e.RuleId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<ConfigVersion>(entity =>
        {
            entity.ToTable("ConfigVersions");
            entity.HasIndex(e => e.Version).IsUnique();
        });
        modelBuilder.Entity<ConfigRelease>(entity =>
        {
            entity.ToTable("ConfigReleases");
            entity.HasOne(e => e.ConfigVersion!).WithMany().HasForeignKey(e => e.ConfigVersionId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<SystemSetting>(entity =>
        {
            entity.ToTable("SystemSettings");
            entity.HasKey(e => e.Key);
            entity.Ignore(e => e.Id);
        });
        modelBuilder.Entity<FileRecord>(entity =>
        {
            entity.ToTable("Files");
            entity.HasIndex(e => new { e.EmployeeId, e.CreatedAt });
            entity.HasIndex(e => new { e.WorkloadIdentityId, e.CreatedAt });
            entity.HasIndex(e => new { e.OrganizationId, e.CreatedAt });
            entity.HasIndex(e => new { e.OwnerSubjectId, e.SupplierId, e.SupplierFileId }).IsUnique();
            entity.HasIndex(e => e.ContentSha256);
        });
        modelBuilder.Entity<BatchRecord>(entity =>
        {
            entity.ToTable("Batches");
            entity.HasIndex(e => new { e.EmployeeId, e.CreatedAt });
            entity.HasIndex(e => new { e.WorkloadIdentityId, e.CreatedAt });
            entity.HasIndex(e => new { e.OrganizationId, e.CreatedAt });
            entity.HasIndex(e => new { e.SupplierId, e.UpstreamBatchId }).IsUnique();
            entity.HasIndex(e => e.Status);
        });
        modelBuilder.Entity<OutboxEvent>(entity =>
        {
            entity.ToTable("OutboxEvents");
            entity.HasIndex(e => e.EventId).IsUnique();
            entity.HasIndex(e => new { e.Status, e.NextAttemptAt });
        });
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        CaptureDomainEvents();
        var result = base.SaveChanges(acceptAllChangesOnSuccess);
        ClearDomainEvents();
        return result;
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        CaptureDomainEvents();
        var result = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        ClearDomainEvents();
        return result;
    }

    private void CaptureDomainEvents()
    {
        var events = ChangeTracker.Entries<AggregateRoot>()
            .SelectMany(entry => entry.Entity.DomainEvents)
            .Where(domainEvent => !OutboxEvents.Local.Any(e => e.EventId == domainEvent.EventId.ToString()))
            .Select(domainEvent => new OutboxEvent(Guid.NewGuid(), domainEvent.EventId.ToString(), domainEvent.GetType().Name,
                JsonSerializer.Serialize(new
                {
                    eventId = domainEvent.EventId,
                    occurredAt = domainEvent.OccurredAt,
                    data = domainEvent
                }), domainEvent.OccurredAt))
            .ToArray();
        OutboxEvents.AddRange(events);
    }

    private void ClearDomainEvents()
    {
        foreach (var entry in ChangeTracker.Entries<AggregateRoot>())
        {
            entry.Entity.ClearDomainEvents();
        }
    }
}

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
// Modified to enforce organization scope for asset reads and moves (2026-12-29).

using System.Security.Cryptography;
using System.Text;
using Anex.Application.Common;
using Anex.Contracts.Common;
using Anex.Contracts.Resources;
using Anex.Contracts.Telemetry;
using Anex.Core.Primitives;
using Anex.Domain;
using Anex.Domain.Resources;
using Anex.Domain.Telemetry;
using ApplicationException = Anex.Application.Common.ApplicationException;
using EntityStatus = Anex.Domain.EntityStatus;
using ModelCapabilities = Anex.Domain.Catalog.ModelCapabilities;
using ModelProtocol = Anex.Domain.ModelProtocol;
using ResourceAuthorization = Anex.Contracts.Resources.ResourceAuthorization;
using ResourceAuthorizationEntity = Anex.Domain.Resources.ResourceAuthorization;
using ResourceDomain = Anex.Domain.Resources;

namespace Anex.Application.Resources;

public sealed class ResourceService(IUnitOfWork unitOfWork, IPermissionContextAccessor permissions,
    IAuditWriter auditWriter, IApplicationClock clock, ITraceContextAccessor traceContext)
    : ApplicationServiceBase(unitOfWork, permissions, auditWriter, clock, traceContext), IResourceService, IResourceUsageCollector
{
    public Task<Result<PagedResponse<ResourceSummary>>> GetResourcesAsync(string? type, string? search, int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.ResourceRead);
            var resources = UnitOfWork.Repository<ResourceDefinition>().Query()
                .Where(r => Permissions.Current.IsPlatformAdmin || Permissions.Current.OrganizationScope.Contains(r.OrganizationId) || r.OwnerUserId == Permissions.Current.SubjectId)
                .ToArray().Where(r => type is null || DtoMapping.ToContract(r.Kind).ToString().Equals(type, StringComparison.OrdinalIgnoreCase))
                .Where(r => string.IsNullOrWhiteSpace(search) || r.Name.Contains(search, StringComparison.OrdinalIgnoreCase))
                .Select(ToSummary).AsQueryable();
            return PageAsync(resources.OrderBy(r => r.Name), page, pageSize);
        }, Anex.Domain.Permissions.ResourceRead);

    public Task<Result<ResourceDetail>> GetResourceAsync(string id) =>
        ExecuteAsync(async () =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.ResourceRead);
            var resource = await UnitOfWork.Repository<ResourceDefinition>().FindAsync(ParseId(id)) ?? throw new KeyNotFoundException();
            EnsureResourceScope(resource);
            var contents = UnitOfWork.Repository<ResourceContent>().Query().Where(c => c.ResourceId == resource.Id).ToArray();
            return new ResourceDetail(ToSummary(resource), resource.ContentHash ?? Hash(string.Empty), null,
                contents.Select(c => new ResourceVersionSummary(resource.Id.ToString(), c.Version, c.ContentHash,
                    ResourcePublicationStatus.Published, c.CreatedAt, null)).ToArray(),
                UnitOfWork.Repository<ResourceAuthorizationEntity>().Query().Where(a => a.ResourceId == resource.Id).ToArray()
                    .Select(ToAuthorization).ToArray(), [], new Dictionary<string, string>());
        }, Anex.Domain.Permissions.ResourceRead);

    public Task<Result<ResourceSummary>> CreateResourceAsync(CreateResourceRequest request) =>
        ExecuteAsync(async () =>
        {
            var organizationId = ParseId(request.OrgNodeId);
            Permissions.Current.RequireOrganization(organizationId);
            var resource = new ResourceDefinition(Guid.NewGuid(), DtoMapping.ToDomain(request.Type), request.Name,
                request.Version, ParseNullableId(request.OwnerEmployeeId) ?? Permissions.Current.SubjectId, organizationId,
                request.ContentHash ?? (request.Content is null ? Hash(string.Empty) : Hash(request.Content)));
            resource.Update(request.Description, request.Configuration is null ? null : Serialize(request.Configuration), null, null,
                DataClassification.Internal, 0, 0, Clock.UtcNow);
            await UnitOfWork.Repository<ResourceDefinition>().AddAsync(resource);
            if (request.Content is not null)
            {
                await UnitOfWork.Repository<ResourceContent>().AddAsync(new ResourceContent
                {
                    ResourceId = resource.Id,
                    Version = resource.Version,
                    Content = request.Content,
                    ContentHash = resource.ContentHash!,
                    CreatedAt = Clock.UtcNow
                });
            }

            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("resource.create", "Resource", resource.Id.ToString(), Serialize(new { request.Type, request.Name }), organizationId: organizationId);
            return ToSummary(resource);
        }, Anex.Domain.Permissions.ResourceManage);

    public Task<Result<ResourceSummary>> UpdateResourceAsync(string id, UpdateResourceRequest request) =>
        ExecuteAsync(async () =>
        {
            var resource = await UnitOfWork.Repository<ResourceDefinition>().FindAsync(ParseId(id)) ?? throw new KeyNotFoundException();
            EnsureResourceScope(resource);
            var contentHash = request.ContentHash ?? (request.Content is null ? resource.ContentHash : Hash(request.Content));
            resource.Update(request.Description, request.Configuration is null ? null : Serialize(request.Configuration), null, null,
                DataClassification.Internal, resource.RequestQuotaPerPeriod, resource.ConcurrentQuota, Clock.UtcNow);
            if (request.Content is not null)
            {
                await UnitOfWork.Repository<ResourceContent>().AddAsync(new ResourceContent
                {
                    ResourceId = resource.Id,
                    Version = resource.Version,
                    Content = request.Content,
                    ContentHash = contentHash!,
                    CreatedAt = Clock.UtcNow
                });
            }

            if (request.Status == ResourcePublicationStatus.Published)
            {
                resource.Publish(resource.Version, contentHash!, Clock.UtcNow);
            }
            else if (request.Status is ResourcePublicationStatus.Archived or ResourcePublicationStatus.Deprecated)
            {
                resource.Disable(Clock.UtcNow);
            }

            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("resource.update", "Resource", id, Serialize(new { request.Status }), organizationId: resource.OrganizationId);
            return ToSummary(resource);
        }, Anex.Domain.Permissions.ResourceManage);

    public Task<Result<ResourceSummary>> PublishResourceAsync(string id, PublishResourceRequest request) =>
        ExecuteAsync(async () =>
        {
            var resource = await UnitOfWork.Repository<ResourceDefinition>().FindAsync(ParseId(id)) ?? throw new KeyNotFoundException();
            EnsureResourceScope(resource);
            resource.Publish(request.Version, resource.ContentHash ?? Hash(string.Empty), Clock.UtcNow);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("resource.publish", "Resource", id, Serialize(new { request.Version, request.ReleaseNotes }), organizationId: resource.OrganizationId);
            return ToSummary(resource);
        }, Anex.Domain.Permissions.ResourceManage);

    public Task<Result<Anex.Contracts.Resources.ResourceAuthorization>> AuthorizeResourceAsync(CreateResourceAuthorizationRequest request) =>
        ExecuteAsync(async () =>
        {
            var resource = await UnitOfWork.Repository<ResourceDefinition>().FindAsync(ParseId(request.ResourceId)) ?? throw new KeyNotFoundException();
            EnsureResourceScope(resource);
            var authorization = new ResourceAuthorizationEntity
            {
                ResourceId = resource.Id,
                OrganizationId = ParseNullableId(request.OrgNodeId),
                RoleId = request.SubjectType.Equals("role", StringComparison.OrdinalIgnoreCase) ? ParseId(request.SubjectId) : null,
                UserId = request.SubjectType.Equals("user", StringComparison.OrdinalIgnoreCase) ? ParseId(request.SubjectId) : null,
                CanViewContent = request.AccessLevels.Contains(ResourceAccessLevel.View),
                CanInvoke = request.AccessLevels.Contains(ResourceAccessLevel.Invoke),
                CanExport = request.AccessLevels.Contains(ResourceAccessLevel.Export)
            };
            await UnitOfWork.Repository<ResourceAuthorizationEntity>().AddAsync(authorization);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("resource.authorize", "Resource", resource.Id.ToString(), Serialize(request), organizationId: resource.OrganizationId);
            return ToAuthorization(authorization);
        }, Anex.Domain.Permissions.ResourceManage);

    public Task<Result<PagedResponse<ResourceObservation>>> GetObservationsAsync(string? type, int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.ResourceRead);
            var scope = Permissions.Current.OrganizationScope.Select(id => id.ToString()).ToHashSet();
            var observations = UnitOfWork.Repository<AssetObservation>().Query().ToArray()
                .Where(o => Permissions.Current.IsPlatformAdmin || scope.Contains(o.InferredOrganizationId ?? string.Empty))
                .Where(o => type is null || DtoMapping.ToContract(o.Kind).ToString().Equals(type, StringComparison.OrdinalIgnoreCase))
                .Select(ToObservation).AsQueryable();
            return PageAsync(observations.OrderByDescending(o => o.TodayInvocationCount), page, pageSize);
        }, Anex.Domain.Permissions.ResourceRead);

    public Task<Result<ResourceUsageInsights>> GetInsightsAsync() =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.ResourceRead);
            var scope = Permissions.Current.OrganizationScope.Select(id => id.ToString()).ToHashSet();
            var observations = UnitOfWork.Repository<AssetObservation>().Query().ToArray()
                .Where(o => Permissions.Current.IsPlatformAdmin || scope.Contains(o.InferredOrganizationId ?? string.Empty)).ToArray();
            var duplicates = observations.Where(o => !string.IsNullOrWhiteSpace(o.ContentHash))
                .GroupBy(o => new { o.Kind, o.ContentHash }).Where(g => g.Count() > 1)
                .Select(g => new DuplicateResourceGroup(DtoMapping.ToContract(g.Key.Kind), g.Select(o => o.Id.ToString()).ToArray(),
                    1, "Consolidate duplicate resources into a versioned enterprise asset.")).ToArray();
            var painPoints = observations.SelectMany(o =>
            {
                var points = new List<ResourcePainPoint>();
                if (o.CallCount > 0 && (double)o.SuccessCount / o.CallCount < 0.8)
                {
                    points.Add(new ResourcePainPoint("low-success-rate", o.ResourceKey, "warning", "Observed success rate is below 80%."));
                }

                if (o.AverageLatencyMs > 10000)
                {
                    points.Add(new ResourcePainPoint("high-latency", o.ResourceKey, "warning", "Observed latency exceeds 10 seconds."));
                }

                if (o.TotalCost > 100)
                {
                    points.Add(new ResourcePainPoint("high-cost", o.ResourceKey, "warning", "Observed cost is high relative to reuse."));
                }

                return points;
            }).ToArray();
            return Task.FromResult(new ResourceUsageInsights(observations.Length,
                observations.Count(o => o.LastSeenAt >= Clock.UtcNow.AddDays(-7)),
                observations.Count(o => o.Status == "Candidate"),
                UnitOfWork.Repository<AssetRecord>().Query().Count(a => a.Status != AssetLifecycle.Deleted && a.Status != AssetLifecycle.Archived),
                duplicates, painPoints));
        }, Anex.Domain.Permissions.ResourceRead);

    public Task<Result<AssetSummary>> PromoteAssetAsync(PromoteAssetRequest request) =>
        ExecuteAsync(async () =>
        {
            var observation = await UnitOfWork.Repository<AssetObservation>().FindAsync(ParseId(request.ObservationId)) ?? throw new KeyNotFoundException();
            var organizationId = ParseId(request.OrgNodeId);
            Permissions.Current.RequireOrganization(organizationId);
            var asset = new AssetRecord(Guid.NewGuid(), request.Name, observation.Kind, observation.Id,
                observation.ResourceId ?? observation.ResourceKey, request.ResourceVersion,
                ParseNullableId(request.OwnerEmployeeId) ?? Permissions.Current.SubjectId, organizationId,
                request.SharingScope.ToString());
            asset.UpdateGovernance(asset.Name, null, asset.OwnerUserId, asset.OrganizationId, asset.SharingScope,
                Serialize(request.ContentPermissions), Clock.UtcNow);
            asset.SetLifecycle(AssetLifecycle.Enabled, Clock.UtcNow);
            await UnitOfWork.Repository<AssetRecord>().AddAsync(asset);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("asset.promote", "Asset", asset.Id.ToString(), Serialize(new { observation.Id }), organizationId: organizationId);
            return ToAssetSummary(asset);
        }, Anex.Domain.Permissions.AssetManage);

    public Task<Result<PagedResponse<AssetSummary>>> GetAssetsAsync(int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.ResourceRead);
            return PageAsync(UnitOfWork.Repository<AssetRecord>().Query()
                .Where(a => Permissions.Current.IsPlatformAdmin || Permissions.Current.OrganizationScope.Contains(a.OrganizationId) || a.OwnerUserId == Permissions.Current.SubjectId)
                .ToArray().Select(ToAssetSummary).AsQueryable(), page, pageSize);
        }, Anex.Domain.Permissions.ResourceRead);

    public Task<Result<AssetDetail>> GetAssetAsync(string id) =>
        ExecuteAsync(async () =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.ResourceRead);
            var asset = await UnitOfWork.Repository<AssetRecord>().FindAsync(ParseId(id)) ?? throw new KeyNotFoundException();
            if (!Permissions.Current.IsPlatformAdmin && !Permissions.Current.OrganizationScope.Contains(asset.OrganizationId) &&
                asset.OwnerUserId != Permissions.Current.SubjectId)
            {
                throw new UnauthorizedAccessException();
            }
            var permissions = System.Text.Json.JsonSerializer.Deserialize<ResourceAuthorization[]>(asset.ContentPermissionsJson) ?? [];
            return new AssetDetail(ToAssetSummary(asset), asset.Description, asset.ContentHash, [asset.ObservationId.ToString()],
                permissions, asset.CreatedAt, asset.UpdatedAt);
        }, Anex.Domain.Permissions.ResourceRead);

    public Task<Result<AssetSummary>> CreateAssetAsync(CreateAssetRequest request) =>
        ExecuteAsync(async () =>
        {
            var organizationId = ParseId(request.OrgNodeId);
            Permissions.Current.RequireOrganization(organizationId);
            var observation = UnitOfWork.Repository<AssetObservation>().Query()
                .FirstOrDefault(o => o.ResourceId == request.ResourceId) ?? new AssetObservation(Guid.NewGuid(),
                    DtoMapping.ToDomain(request.Type), request.ResourceId, request.ResourceId, null, Clock.UtcNow);
            if (observation.Id == Guid.Empty || UnitOfWork.Repository<AssetObservation>().FindAsync(observation.Id).GetAwaiter().GetResult() is null)
            {
                await UnitOfWork.Repository<AssetObservation>().AddAsync(observation);
            }

            var asset = new AssetRecord(Guid.NewGuid(), request.Name, DtoMapping.ToDomain(request.Type), observation.Id,
                request.ResourceId, request.ResourceVersion, ParseNullableId(request.OwnerEmployeeId) ?? Permissions.Current.SubjectId,
                organizationId, request.SharingScope.ToString());
            asset.UpdateGovernance(asset.Name, request.Description, asset.OwnerUserId, asset.OrganizationId, asset.SharingScope,
                Serialize(request.ContentPermissions), Clock.UtcNow);
            asset.SetLifecycle(AssetLifecycle.Enabled, Clock.UtcNow);
            await UnitOfWork.Repository<AssetRecord>().AddAsync(asset);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("asset.create", "Asset", asset.Id.ToString(), Serialize(new { request.Name, request.ResourceId }), organizationId: organizationId);
            return ToAssetSummary(asset);
        }, Anex.Domain.Permissions.AssetManage);

    public Task<Result<AssetSummary>> UpdateAssetAsync(string id, UpdateAssetRequest request) =>
        ExecuteAsync(async () =>
        {
            var asset = await UnitOfWork.Repository<AssetRecord>().FindAsync(ParseId(id)) ?? throw new KeyNotFoundException();
            Permissions.Current.RequireOrganization(asset.OrganizationId);
            var targetOrganizationId = ParseId(request.OrgNodeId);
            Permissions.Current.RequireOrganization(targetOrganizationId);
            asset.UpdateGovernance(request.Name, asset.Description, ParseNullableId(request.OwnerEmployeeId) ?? asset.OwnerUserId,
                targetOrganizationId, request.SharingScope.ToString(), Serialize(request.ContentPermissions), Clock.UtcNow);
            asset.SetLifecycle(request.Status switch
            {
                AssetLifecycleStatus.Active => AssetLifecycle.Enabled,
                AssetLifecycleStatus.Inactive => AssetLifecycle.Disabled,
                AssetLifecycleStatus.Migrated => AssetLifecycle.Migrated,
                AssetLifecycleStatus.Archived => AssetLifecycle.Archived,
                AssetLifecycleStatus.Deleted => AssetLifecycle.Deleted,
                _ => AssetLifecycle.Draft
            }, Clock.UtcNow);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("asset.update", "Asset", id, Serialize(new { request.Status }), organizationId: asset.OrganizationId);
            return ToAssetSummary(asset);
        }, Anex.Domain.Permissions.AssetManage);

    public Task<Result<string>> ExportResourcesAsync() =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.ResourceRead);
            var csv = new System.Text.StringBuilder("id,type,name,version,orgNodeId,status\n");
            var scope = Permissions.Current.OrganizationScope;
            foreach (var resource in UnitOfWork.Repository<ResourceDefinition>().Query().ToArray()
                         .Where(r => Permissions.Current.IsPlatformAdmin || scope.Contains(r.OrganizationId) || r.OwnerUserId == Permissions.Current.SubjectId))
            {
                csv.AppendLine(Anex.Application.Common.CsvEncoder.Line(resource.Id, resource.Kind, resource.Name, resource.Version,
                    resource.OrganizationId, resource.Status));
            }

            return Task.FromResult(csv.ToString());
        }, Anex.Domain.Permissions.ResourceRead);

    public async Task CollectAsync(UsageEvent usageEvent, CancellationToken cancellationToken = default)
    {
        var kind = usageEvent.EventType switch
        {
            EventTypes.PromptUsed => ResourceKind.Prompt,
            EventTypes.SkillInvoked or EventTypes.SkillCompleted => ResourceKind.Skill,
            EventTypes.ToolRequested or EventTypes.ToolCompleted or EventTypes.ToolFailed => ResourceKind.Tool,
            EventTypes.McpToolCalled or EventTypes.McpToolCompleted or EventTypes.McpToolFailed => ResourceKind.Mcp,
            _ => (ResourceKind?)null
        };
        if (kind is null)
        {
            return;
        }

        using var document = System.Text.Json.JsonDocument.Parse(usageEvent.PayloadJson);
        var root = document.RootElement;
        string Read(params string[] keys)
        {
            foreach (var key in keys)
            {
                if (root.TryGetProperty(key, out var value))
                {
                    return value.ToString();
                }
            }

            return string.Empty;
        }

        var key = Read("resource_id", "tool_name", "server_id", "content_hash");
        if (string.IsNullOrWhiteSpace(key))
        {
            key = usageEvent.PayloadHash;
        }

        var observation = UnitOfWork.Repository<AssetObservation>().Query()
            .FirstOrDefault(o => o.Kind == kind && o.ResourceKey == key)
            ?? new AssetObservation(Guid.NewGuid(), kind.Value, key, Nullable(Read("resource_id")),
                Nullable(Read("content_hash")), usageEvent.ReceivedAt);
        if (UnitOfWork.Repository<AssetObservation>().FindAsync(observation.Id).GetAwaiter().GetResult() is null)
        {
            await UnitOfWork.Repository<AssetObservation>().AddAsync(observation, cancellationToken);
        }

        observation.InferOrganization(usageEvent.OrganizationId.ToString());
        var success = !usageEvent.EventType.Contains("failed", StringComparison.OrdinalIgnoreCase);
        long.TryParse(Read("duration_milliseconds"), out var duration);
        observation.RecordUsage(success, duration, 0, 1, 1, Clock.UtcNow);
        await UnitOfWork.SaveChangesAsync(cancellationToken);
    }

    private void EnsureResourceScope(ResourceDefinition resource)
    {
        if (!Permissions.Current.IsPlatformAdmin && !Permissions.Current.OrganizationScope.Contains(resource.OrganizationId) && resource.OwnerUserId != Permissions.Current.SubjectId)
        {
            throw new UnauthorizedAccessException();
        }
    }

    private static ResourceSummary ToSummary(ResourceDefinition resource) =>
        new(resource.Id.ToString(), DtoMapping.ToContract(resource.Kind), resource.Name, resource.Version,
            resource.OwnerUserId.ToString(), resource.OrganizationId.ToString(),
            resource.Status == EntityStatus.Enabled ? ResourcePublicationStatus.Published : ResourcePublicationStatus.Draft,
            resource.Description, 0, null);

    private static Anex.Contracts.Resources.ResourceAuthorization ToAuthorization(ResourceAuthorizationEntity authorization)
    {
        var levels = new List<ResourceAccessLevel>();
        if (authorization.CanViewContent)
        {
            levels.Add(ResourceAccessLevel.View);
        }

        if (authorization.CanInvoke)
        {
            levels.Add(ResourceAccessLevel.Invoke);
        }

        if (authorization.CanExport)
        {
            levels.Add(ResourceAccessLevel.Export);
        }

        return new ResourceAuthorization(authorization.UserId is null ? "role" : "user",
            authorization.UserId?.ToString() ?? authorization.RoleId?.ToString() ?? string.Empty,
            authorization.OrganizationId?.ToString(), levels, null);
    }

    private static ResourceObservation ToObservation(AssetObservation observation) =>
        new(observation.Id.ToString(), DtoMapping.ToContract(observation.Kind), observation.ResourceKey,
            observation.Assets.FirstOrDefault()?.ResourceVersion, observation.ContentHash, null,
            Nullable(observation.InferredOrganizationId), observation.CallCount, (int)observation.ActiveUserCount,
            observation.CallCount == 0 ? 0 : (decimal)observation.SuccessCount / observation.CallCount,
            (decimal)observation.AverageLatencyMs, new Money(observation.TotalCost, "CNY"), observation.Status == "Candidate");

    private static AssetSummary ToAssetSummary(AssetRecord asset) =>
        new(asset.Id.ToString(), asset.Name, DtoMapping.ToContract(asset.Kind), asset.ResourceId, asset.ResourceVersion,
            asset.OwnerUserId.ToString(), asset.OrganizationId.ToString(),
            Enum.TryParse<AssetSharingScope>(asset.SharingScope, out var scope) ? scope : AssetSharingScope.Private,
            asset.Status switch
            {
                AssetLifecycle.Enabled => AssetLifecycleStatus.Active,
                AssetLifecycle.Disabled => AssetLifecycleStatus.Inactive,
                AssetLifecycle.Migrated => AssetLifecycleStatus.Migrated,
                AssetLifecycle.Archived => AssetLifecycleStatus.Archived,
                AssetLifecycle.Deleted => AssetLifecycleStatus.Deleted,
                _ => AssetLifecycleStatus.Inactive
            }, 0);

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private static Guid? ParseNullableId(string? value) => string.IsNullOrWhiteSpace(value) ? null : ParseId(value);

    private static string? Nullable(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}

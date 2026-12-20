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

namespace Anex.Domain.Resources;

public sealed class AssetObservation : AggregateRoot
{
    public AssetObservation(Guid id, ResourceKind kind, string resourceKey, string? resourceId,
        string? contentHash, DateTimeOffset firstSeenAt) : base(id)
    {
        Kind = kind;
        ResourceKey = resourceKey;
        ResourceId = resourceId;
        ContentHash = contentHash;
        FirstSeenAt = firstSeenAt;
        LastSeenAt = firstSeenAt;
        Status = "Observed";
    }

    private AssetObservation() : base(Guid.NewGuid()) { }

    public ResourceKind Kind { get; private set; }
    public string ResourceKey { get; private set; } = string.Empty;
    public string? ResourceId { get; private set; }
    public string? ContentHash { get; private set; }
    public string? InferredOrganizationId { get; private set; }
    public DateTimeOffset FirstSeenAt { get; private set; }
    public DateTimeOffset LastSeenAt { get; private set; }
    public long CallCount { get; private set; }
    public long SuccessCount { get; private set; }
    public long ActiveUserCount { get; private set; }
    public long OrganizationCount { get; private set; }
    public double AverageLatencyMs { get; private set; }
    public decimal TotalCost { get; private set; }
    public double ReuseScore { get; private set; }
    public string Status { get; private set; } = string.Empty;
    public string? RecommendationJson { get; private set; }
    public ICollection<AssetRecord> Assets { get; private set; } = [];

    public void InferOrganization(string organizationId) => InferredOrganizationId = organizationId;

    public void RecordUsage(bool success, double latencyMs, decimal cost, int organizationCount,
        int activeUserCount, DateTimeOffset now)
    {
        CallCount++;
        if (success)
        {
            SuccessCount++;
        }

        AverageLatencyMs = CallCount == 1 ? latencyMs : ((CallCount - 1) * AverageLatencyMs + latencyMs) / CallCount;
        TotalCost += cost;
        OrganizationCount = organizationCount;
        ActiveUserCount = activeUserCount;
        LastSeenAt = now;
        var successRate = (double)SuccessCount / CallCount;
        ReuseScore = Math.Clamp(
            Math.Min(30, OrganizationCount * 5) + Math.Min(25, ActiveUserCount * 2) +
            Math.Min(20, CallCount / 10d) + successRate * 20 - (double)(TotalCost / 100m), 0, 100);
        Status = ReuseScore >= 60 ? "Candidate" : "Observed";
    }
}

public sealed class AssetRecord : AggregateRoot
{
    public AssetRecord(Guid id, string name, ResourceKind kind, Guid observationId, string resourceId,
        string resourceVersion, Guid ownerUserId, Guid organizationId, string sharingScope) : base(id)
    {
        Name = name;
        Kind = kind;
        ObservationId = observationId;
        ResourceId = resourceId;
        ResourceVersion = resourceVersion;
        OwnerUserId = ownerUserId;
        OrganizationId = organizationId;
        SharingScope = sharingScope;
        Status = AssetLifecycle.Draft;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    private AssetRecord() : base(Guid.NewGuid()) { }

    public string Name { get; private set; } = string.Empty;
    public ResourceKind Kind { get; private set; }
    public Guid ObservationId { get; private set; }
    public string ResourceId { get; private set; } = string.Empty;
    public string ResourceVersion { get; private set; } = string.Empty;
    public Guid OwnerUserId { get; private set; }
    public Guid OrganizationId { get; private set; }
    public string SharingScope { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public string ContentHash { get; private set; } = string.Empty;
    public string ContentPermissionsJson { get; private set; } = "[]";
    public AssetLifecycle Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public AssetObservation? Observation { get; private set; }

    public void UpdateGovernance(string name, string? description, Guid ownerUserId, Guid organizationId,
        string sharingScope, string contentPermissionsJson, DateTimeOffset now)
    {
        Name = name;
        Description = description;
        OwnerUserId = ownerUserId;
        OrganizationId = organizationId;
        SharingScope = sharingScope;
        ContentPermissionsJson = contentPermissionsJson;
        UpdatedAt = now;
        Raise(new AssetChangedEvent(Id, now));
    }

    public void SetLifecycle(AssetLifecycle lifecycle, DateTimeOffset now)
    {
        if (lifecycle == AssetLifecycle.Deleted && Status != AssetLifecycle.Archived)
        {
            throw new InvalidOperationException("An asset must be archived before deletion.");
        }

        Status = lifecycle;
        UpdatedAt = now;
        Raise(new AssetChangedEvent(Id, now));
    }

    public void Migrate(Guid organizationId, Guid ownerUserId, DateTimeOffset now)
    {
        OrganizationId = organizationId;
        OwnerUserId = ownerUserId;
        Status = AssetLifecycle.Migrated;
        UpdatedAt = now;
        Raise(new AssetChangedEvent(Id, now));
    }
}

public sealed record AssetChangedEvent(Guid AssetId, DateTimeOffset OccurredAt) : DomainEventBase(Guid.NewGuid(), OccurredAt);

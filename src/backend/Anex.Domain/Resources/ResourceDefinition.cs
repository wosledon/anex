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

public sealed class ResourceDefinition : AggregateRoot
{
    public ResourceDefinition(Guid id, ResourceKind kind, string name, string version, Guid ownerUserId,
        Guid organizationId, string contentHash) : base(id)
    {
        Kind = kind;
        Name = Require(name, nameof(name));
        Version = Require(version, nameof(version));
        OwnerUserId = ownerUserId;
        OrganizationId = organizationId;
        ContentHash = contentHash;
        Status = EntityStatus.Enabled;
        CreatedAt = DateTimeOffset.UtcNow;
        UpdatedAt = CreatedAt;
    }

    private ResourceDefinition() : base(Guid.NewGuid()) { }

    public ResourceKind Kind { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Version { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public string? ContentHash { get; private set; }
    public Guid OwnerUserId { get; private set; }
    public Guid OrganizationId { get; private set; }
    public EntityStatus Status { get; private set; }
    public int Priority { get; private set; }
    public string? Source { get; private set; }
    public string? DependenciesJson { get; private set; }
    public string? ParameterSchemaJson { get; private set; }
    public string? ConfigurationJson { get; private set; }
    public string? CredentialReference { get; private set; }
    public string? ContentStorageReference { get; private set; }
    public DataClassification Classification { get; private set; } = DataClassification.Internal;
    public int RequestQuotaPerPeriod { get; private set; }
    public int ConcurrentQuota { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public ICollection<ResourceAuthorization> Authorizations { get; private set; } = [];

    public void Update(string? description, string? configurationJson, string? parameterSchemaJson,
        string? contentStorageReference, DataClassification classification, int requestQuota, int concurrentQuota,
        DateTimeOffset now)
    {
        Description = description;
        ConfigurationJson = configurationJson;
        ParameterSchemaJson = parameterSchemaJson;
        ContentStorageReference = contentStorageReference;
        Classification = classification;
        RequestQuotaPerPeriod = Math.Max(0, requestQuota);
        ConcurrentQuota = Math.Max(0, concurrentQuota);
        UpdatedAt = now;
        Raise(new ResourceChangedEvent(Id, now));
    }

    public void Publish(string version, string contentHash, DateTimeOffset now)
    {
        Version = version;
        ContentHash = contentHash;
        Status = EntityStatus.Enabled;
        UpdatedAt = now;
        Raise(new ResourceChangedEvent(Id, now));
    }

    public void Disable(DateTimeOffset now)
    {
        Status = EntityStatus.Disabled;
        UpdatedAt = now;
        Raise(new ResourceChangedEvent(Id, now));
    }

    private static string Require(string value, string parameter) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("Resource identity is required.", parameter)
            : value.Trim();
}

public sealed class ResourceAuthorization
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ResourceId { get; set; }
    public Guid? OrganizationId { get; set; }
    public Guid? RoleId { get; set; }
    public Guid? UserId { get; set; }
    public bool CanViewContent { get; set; }
    public bool CanInvoke { get; set; } = true;
    public bool CanExport { get; set; }
    public int QuotaPerPeriod { get; set; }
    public bool Enabled { get; set; } = true;
}

public sealed record ResourceChangedEvent(Guid ResourceId, DateTimeOffset OccurredAt) : DomainEventBase(Guid.NewGuid(), OccurredAt);

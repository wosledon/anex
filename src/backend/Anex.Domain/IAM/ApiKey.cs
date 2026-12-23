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

namespace Anex.Domain.Iam;

public sealed class ApiKey : AggregateRoot
{
    public ApiKey(Guid id, string name, Guid ownerUserId, Guid? workloadIdentityId, Guid organizationId,
        string keyPrefix, string keyHash, string scopes, DateTimeOffset createdAt, DateTimeOffset? expiresAt)
        : base(id)
    {
        Name = Require(name, nameof(name));
        OwnerUserId = ownerUserId;
        WorkloadIdentityId = workloadIdentityId;
        OrganizationId = organizationId;
        KeyPrefix = Require(keyPrefix, nameof(keyPrefix));
        KeyHash = Require(keyHash, nameof(keyHash));
        Scopes = Require(scopes, nameof(scopes));
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
        Status = EntityStatus.Enabled;
    }

    private ApiKey() : base(Guid.NewGuid()) { }

    public string Name { get; private set; } = string.Empty;
    public Guid OwnerUserId { get; private set; }
    public Guid? WorkloadIdentityId { get; private set; }
    public Guid OrganizationId { get; private set; }
    public string KeyPrefix { get; private set; } = string.Empty;
    public string KeyHash { get; private set; } = string.Empty;
    public string Scopes { get; private set; } = string.Empty;
    public EntityStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ExpiresAt { get; private set; }
    public DateTimeOffset? LastUsedAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }
    public string? RevokedReason { get; private set; }

    public bool IsActive(DateTimeOffset now) =>
        Status == EntityStatus.Enabled && (ExpiresAt is null || now < ExpiresAt);

    public void Revoke(DateTimeOffset now, string reason)
    {
        if (Status != EntityStatus.Enabled)
        {
            return;
        }

        Status = EntityStatus.Disabled;
        RevokedAt = now;
        RevokedReason = string.IsNullOrWhiteSpace(reason) ? "revoked" : reason.Trim();
    }

    public void Touch(DateTimeOffset now)
    {
        LastUsedAt = now;
    }

    private static string Require(string value, string parameter)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("API key field is required.", parameter);
        }

        return value.Trim();
    }
}

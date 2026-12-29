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

// Modified to revoke API keys when accounts or workloads are disabled (2026-12-23).
// Modified for organization and user CRUD (2026-12-23).
// Modified to persist custom role profile updates (2026-12-29).

using Anex.Domain.Catalog;
using Anex.Domain.Routing;

namespace Anex.Domain.Iam;

public sealed class User : AggregateRoot
{
    public User(Guid id, string subject, string displayName, string email, Guid organizationId)
        : base(id)
    {
        SetSubject(subject);
        SetDisplayName(displayName);
        Email = email?.Trim() ?? string.Empty;
        OrganizationId = organizationId;
        Status = EntityStatus.Enabled;
    }

    private User() : base(Guid.NewGuid()) { }

    public string Subject { get; private set; } = string.Empty;
    public string DisplayName { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public Guid OrganizationId { get; private set; }
    public EntityStatus Status { get; private set; }
    public DateTimeOffset? LastLoginAt { get; private set; }
    public string? AuthenticationMethods { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public Organization? Organization { get; private set; }
    public ICollection<UserRole> Roles { get; private set; } = [];
    public ICollection<Session> Sessions { get; private set; } = [];
    public ICollection<PersonalSupplier> PersonalSuppliers { get; private set; } = [];
    public ICollection<PersonalRoute> PersonalRoutes { get; private set; } = [];

    public void SetSubject(string subject)
    {
        if (string.IsNullOrWhiteSpace(subject))
        {
            throw new ArgumentException("An immutable identity subject is required.", nameof(subject));
        }

        Subject = subject.Trim();
    }

    public void ChangeOrganization(Guid organizationId)
    {
        OrganizationId = organizationId;
        UpdatedAt = DateTimeOffset.UtcNow;
        Raise(new UserChangedEvent(Id, DateTimeOffset.UtcNow));
    }

    public void UpdateProfile(string displayName, string? email)
    {
        SetDisplayName(displayName);
        Email = email?.Trim() ?? string.Empty;
        UpdatedAt = DateTimeOffset.UtcNow;
        Raise(new UserChangedEvent(Id, DateTimeOffset.UtcNow));
    }

    private void SetDisplayName(string displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName))
        {
            throw new ArgumentException("A display name is required.", nameof(displayName));
        }

        DisplayName = displayName.Trim();
    }

    public void RecordLogin(DateTimeOffset now, string? authenticationMethods)
    {
        LastLoginAt = now;
        AuthenticationMethods = authenticationMethods;
        UpdatedAt = now;
    }

    public void Disable(DateTimeOffset now)
    {
        Status = EntityStatus.Disabled;
        UpdatedAt = now;
        foreach (var session in Sessions.Where(s => s.IsActive(now)))
        {
            session.Revoke(now, "account-disabled");
        }

        foreach (var route in PersonalRoutes.Where(r => r.Status == EntityStatus.Enabled))
        {
            route.Stop("account-disabled", now);
        }

        foreach (var supplier in PersonalSuppliers)
        {
            supplier.Disable(now);
        }

        Raise(new UserChangedEvent(Id, now));
    }

    public void Enable(DateTimeOffset now)
    {
        Status = EntityStatus.Enabled;
        UpdatedAt = now;
        Raise(new UserChangedEvent(Id, now));
    }
}

public sealed class Role : AggregateRoot
{
    public Role(Guid id, string name, string description, bool isSystem = true) : base(id)
    {
        Name = name.Trim();
        Description = description;
        IsSystem = isSystem;
    }

    private Role() : base(Guid.NewGuid()) { }

    public string Name { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public bool IsSystem { get; private set; }
    public ICollection<RolePermission> Permissions { get; private set; } = [];
    public ICollection<UserRole> Users { get; private set; } = [];

    public void Update(string name, string description)
    {
        Name = name.Trim();
        Description = description;
    }
}

public sealed class RolePermission
{
    public Guid RoleId { get; set; }
    public string Permission { get; set; } = string.Empty;
}

public sealed class UserRole
{
    public Guid UserId { get; set; }
    public Guid RoleId { get; set; }
    public User? User { get; set; }
    public Role? Role { get; set; }
}

public sealed class DataScope
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SubjectId { get; set; }
    public DataScopeKind Kind { get; set; }
    public Guid? OrganizationId { get; set; }
    public Guid? WorkloadIdentityId { get; set; }
    public string? CustomScopeJson { get; set; }
}

public sealed class ModelGrant
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ModelId { get; set; }
    public Guid? OrganizationId { get; set; }
    public Guid? RoleId { get; set; }
    public Guid? UserId { get; set; }
    public bool Enabled { get; set; } = true;
}

public sealed class NetworkPolicy
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string? AllowedCidrsJson { get; set; }
    public string? DeniedCidrsJson { get; set; }
    public string? OrgNodeIdsJson { get; set; }
    public string? RoleIdsJson { get; set; }
    public bool AllowPrivateNetworks { get; set; }
    public bool Enabled { get; set; } = true;
    public EntityStatus Status { get; set; } = EntityStatus.Enabled;
}

public sealed record UserChangedEvent(Guid UserId, DateTimeOffset OccurredAt) : DomainEventBase(Guid.NewGuid(), OccurredAt);

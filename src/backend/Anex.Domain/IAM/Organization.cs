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

// Modified to add scoped API key authentication (2026-12-23).
// Modified for organization and user CRUD (2026-12-23).

namespace Anex.Domain.Iam;

public sealed class Organization : AggregateRoot
{
    public Organization(Guid id, string name, string code, Guid? parentId, int sortOrder, string? externalId = null)
        : base(id)
    {
        SetName(name);
        SetCode(code);
        ParentId = parentId;
        SortOrder = sortOrder;
        ExternalId = externalId;
        Status = EntityStatus.Enabled;
        InheritsParentPolicy = true;
    }

    private Organization() : base(Guid.NewGuid()) { }

    public string Name { get; private set; } = string.Empty;
    public string Code { get; private set; } = string.Empty;
    public Guid? ParentId { get; private set; }
    public int SortOrder { get; private set; }
    public string? ExternalId { get; private set; }
    public Guid? ManagerEmployeeId { get; private set; }
    public string? InheritancePolicyJson { get; private set; }
    public EntityStatus Status { get; private set; }
    public bool InheritsParentPolicy { get; private set; }
    public bool SyncConflictPending { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public ICollection<User> Members { get; private set; } = [];
    public ICollection<OrganizationSyncRun> SyncRuns { get; private set; } = [];

    public void SetName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Organization name is required.", nameof(name));
        }

        Name = name.Trim();
    }

    public void SetCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new ArgumentException("Organization code is required.", nameof(code));
        }

        Code = code.Trim();
    }

    public void Move(Guid? parentId, int sortOrder)
    {
        if (parentId == Id)
        {
            throw new InvalidOperationException("An organization cannot be its own parent.");
        }

        ParentId = parentId;
        SortOrder = sortOrder;
        UpdatedAt = DateTimeOffset.UtcNow;
        Raise(new OrganizationChangedEvent(Id, DateTimeOffset.UtcNow));
    }

    public void Disable(DateTimeOffset now)
    {
        Status = EntityStatus.Disabled;
        UpdatedAt = now;
        Raise(new OrganizationChangedEvent(Id, now));
    }

    public void Enable(DateTimeOffset now)
    {
        Status = EntityStatus.Enabled;
        UpdatedAt = now;
        Raise(new OrganizationChangedEvent(Id, now));
    }

    public void Reorder(int sortOrder)
    {
        SortOrder = Math.Max(0, sortOrder);
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void Configure(Guid? managerEmployeeId, string? inheritancePolicyJson, DateTimeOffset now)
    {
        ManagerEmployeeId = managerEmployeeId;
        InheritancePolicyJson = inheritancePolicyJson;
        UpdatedAt = now;
        Raise(new OrganizationChangedEvent(Id, now));
    }

    public void MarkSyncConflict(bool pending = true)
    {
        SyncConflictPending = pending;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public static bool WouldCreateCycle(Guid nodeId, Guid? proposedParentId, IReadOnlyDictionary<Guid, Guid?> parents)
    {
        var current = proposedParentId;
        var visited = new HashSet<Guid>();
        while (current is { } parent)
        {
            if (parent == nodeId || !visited.Add(parent))
            {
                return true;
            }

            if (!parents.TryGetValue(parent, out current))
            {
                break;
            }
        }

        return false;
    }
}

public sealed record OrganizationChangedEvent(Guid OrganizationId, DateTimeOffset OccurredAt) : DomainEventBase(Guid.NewGuid(), OccurredAt);

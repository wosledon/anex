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
// Modified to refresh pending sync conflicts when source values change (2026-12-25).

namespace Anex.Domain.Iam;

public sealed class OrganizationSyncConflict : AggregateRoot
{
    public OrganizationSyncConflict(Guid id, string entityType, string entityId, string? sourceValue,
        string? localValue, string resolution = "MarkForConfirmation") : base(id)
    {
        EntityType = entityType;
        EntityId = entityId;
        SourceValue = sourceValue;
        LocalValue = localValue;
        Resolution = resolution;
    }

    private OrganizationSyncConflict() : base(Guid.NewGuid()) { }

    public string EntityType { get; private set; } = string.Empty;
    public string EntityId { get; private set; } = string.Empty;
    public string? SourceValue { get; private set; }
    public string? LocalValue { get; private set; }
    public string Resolution { get; private set; } = string.Empty;
    public DateTimeOffset? ResolvedAt { get; private set; }

    public void Refresh(string? sourceValue, string? localValue)
    {
        SourceValue = sourceValue;
        LocalValue = localValue;
    }

    public void Resolve(string resolution, DateTimeOffset now)
    {
        Resolution = resolution;
        ResolvedAt = now;
    }
}

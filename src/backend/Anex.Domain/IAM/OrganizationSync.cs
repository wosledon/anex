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

public sealed class OrganizationSyncRun : AggregateRoot
{
    public OrganizationSyncRun(Guid id, string source, string triggerType, DateTimeOffset startedAt) : base(id)
    {
        Source = source;
        TriggerType = triggerType;
        StartedAt = startedAt;
        Status = "Running";
    }

    private OrganizationSyncRun() : base(Guid.NewGuid()) { }

    public Guid? OrganizationId { get; set; }
    public string Source { get; private set; } = string.Empty;
    public string TriggerType { get; private set; } = string.Empty;
    public DateTimeOffset StartedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public string Status { get; private set; } = string.Empty;
    public int CreatedCount { get; private set; }
    public int UpdatedCount { get; private set; }
    public int DisabledCount { get; private set; }
    public int ConflictCount { get; private set; }
    public int FailedCount { get; private set; }
    public string? ErrorCode { get; private set; }
    public string? ErrorSummary { get; private set; }
    public string? ChangesJson { get; private set; }
    public Organization? Organization { get; set; }

    public void Complete(DateTimeOffset now, int created, int updated, int disabled, int conflicts, int failed,
        string? changesJson, string? errorCode = null, string? errorSummary = null)
    {
        CompletedAt = now;
        CreatedCount = created;
        UpdatedCount = updated;
        DisabledCount = disabled;
        ConflictCount = conflicts;
        FailedCount = failed;
        ChangesJson = changesJson;
        ErrorCode = errorCode;
        ErrorSummary = errorSummary;
        Status = failed > 0 ? "CompletedWithErrors" : "Completed";
    }

    public void Fail(DateTimeOffset now, string errorCode, string summary)
    {
        Complete(now, 0, 0, 0, 0, 1, null, errorCode, summary);
        Status = "Failed";
    }
}

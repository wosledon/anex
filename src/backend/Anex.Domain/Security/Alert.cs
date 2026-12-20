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

namespace Anex.Domain.Security;

public sealed class AlertRule : AggregateRoot
{
    public AlertRule(Guid id, string name, AlertCategory category, string metric, decimal threshold,
        int durationSeconds, AlertSeverity severity, Guid? organizationId, DateTimeOffset now) : base(id)
    {
        Name = name;
        Category = category;
        Metric = metric;
        Threshold = threshold;
        DurationSeconds = Math.Max(0, durationSeconds);
        Severity = severity;
        OrganizationId = organizationId;
        Enabled = true;
        CreatedAt = now;
    }

    private AlertRule() : base(Guid.NewGuid()) { }

    public string Name { get; private set; } = string.Empty;
    public AlertCategory Category { get; private set; }
    public string Metric { get; private set; } = string.Empty;
    public decimal Threshold { get; private set; }
    public int DurationSeconds { get; private set; }
    public AlertSeverity Severity { get; private set; }
    public Guid? OrganizationId { get; private set; }
    public string? ChannelsJson { get; private set; }
    public string? RecipientsJson { get; private set; }
    public int SuppressionSeconds { get; private set; }
    public int EscalationMinutes { get; private set; }
    public bool Enabled { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public void Configure(string channelsJson, string recipientsJson, int suppressionSeconds,
        int escalationMinutes)
    {
        ChannelsJson = channelsJson;
        RecipientsJson = recipientsJson;
        SuppressionSeconds = Math.Max(0, suppressionSeconds);
        EscalationMinutes = Math.Max(0, escalationMinutes);
    }

    public bool IsTriggered(decimal value) => Enabled && value >= Threshold;
}

public sealed class AlertEvent : AggregateRoot
{
    public AlertEvent(Guid id, Guid ruleId, string title, AlertCategory category, AlertSeverity severity,
        Guid? organizationId, string? securityEventId, DateTimeOffset triggeredAt) : base(id)
    {
        RuleId = ruleId;
        Title = title;
        Category = category;
        Severity = severity;
        OrganizationId = organizationId;
        SecurityEventId = securityEventId is null ? null : Guid.Parse(securityEventId);
        TriggeredAt = triggeredAt;
        Status = AlertStatus.Open;
        OccurrenceCount = 1;
    }

    private AlertEvent() : base(Guid.NewGuid()) { }

    public Guid RuleId { get; private set; }
    public AlertRule? Rule { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public AlertCategory Category { get; private set; }
    public AlertSeverity Severity { get; private set; }
    public Guid? OrganizationId { get; private set; }
    public Guid? SecurityEventId { get; private set; }
    public DateTimeOffset TriggeredAt { get; private set; }
    public AlertStatus Status { get; private set; }
    public string? AssignedTo { get; private set; }
    public string? Resolution { get; private set; }
    public DateTimeOffset? AcknowledgedAt { get; private set; }
    public DateTimeOffset? ResolvedAt { get; private set; }
    public int OccurrenceCount { get; private set; }
    public int EscalationLevel { get; private set; }
    public bool Suppressed { get; private set; }
    public DateTimeOffset? SuppressedUntil { get; private set; }
    public string? DeduplicationKey { get; private set; }

    public void Acknowledge(string actorId, DateTimeOffset now)
    {
        if (Status is AlertStatus.Closed or AlertStatus.Resolved)
        {
            throw new InvalidOperationException("A closed alert cannot be acknowledged.");
        }

        AssignedTo = actorId;
        AcknowledgedAt ??= now;
        Status = AlertStatus.Acknowledged;
    }

    public void Assign(string actorId)
    {
        AssignedTo = actorId;
        if (Status == AlertStatus.Open)
        {
            Status = AlertStatus.Investigating;
        }
    }

    public void Resolve(string resolution, DateTimeOffset now)
    {
        Resolution = resolution;
        ResolvedAt = now;
        Status = AlertStatus.Resolved;
    }

    public void Close(DateTimeOffset now)
    {
        if (Status != AlertStatus.Resolved)
        {
            throw new InvalidOperationException("Only resolved alerts can be closed.");
        }

        Status = AlertStatus.Closed;
        ResolvedAt = now;
    }

    public void Suppress(DateTimeOffset until, string deduplicationKey)
    {
        Suppressed = true;
        SuppressedUntil = until;
        DeduplicationKey = deduplicationKey;
    }

    public void MergeDuplicate(DateTimeOffset now)
    {
        OccurrenceCount++;
        TriggeredAt = now;
    }

    public void Escalate(DateTimeOffset now)
    {
        EscalationLevel++;
        if (Status == AlertStatus.Open)
        {
            Status = AlertStatus.Investigating;
        }

        AssignedTo ??= $"escalation-level-{EscalationLevel}";
        TriggeredAt = now;
    }

    public bool CanNotify(DateTimeOffset now) =>
        !Suppressed || SuppressedUntil is null || now >= SuppressedUntil;
}

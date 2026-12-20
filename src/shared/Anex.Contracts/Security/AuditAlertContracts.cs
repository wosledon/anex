// Copyright 2026 Anex contributors
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
// http://www.apache.org/licenses/LICENSE-2.0
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System.Text.Json.Serialization;

namespace Anex.Contracts.Security;

public enum AuditEventCategory
{
    ManagementOperation,
    Authentication,
    CredentialRotation,
    AuthorizationChange,
    SessionRevocation,
    AssetChange,
    ConfigurationChange,
    ToolApproval,
    SecurityEvent
}

public enum AuditResult
{
    Succeeded,
    Failed,
    Denied,
    Partial
}

public sealed record AuditLogEntry(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("category")] AuditEventCategory Category,
    [property: JsonPropertyName("eventType")] string EventType,
    [property: JsonPropertyName("occurredAt")] DateTimeOffset OccurredAt,
    [property: JsonPropertyName("actorEmployeeId")] string? ActorEmployeeId,
    [property: JsonPropertyName("actorWorkloadIdentityId")] string? ActorWorkloadIdentityId,
    [property: JsonPropertyName("actorDisplayName")] string? ActorDisplayName,
    [property: JsonPropertyName("orgNodeId")] string? OrgNodeId,
    [property: JsonPropertyName("resourceType")] string ResourceType,
    [property: JsonPropertyName("resourceId")] string ResourceId,
    [property: JsonPropertyName("operation")] string Operation,
    [property: JsonPropertyName("result")] AuditResult Result,
    [property: JsonPropertyName("traceId")] string TraceId,
    [property: JsonPropertyName("beforeValueHash")] string? BeforeValueHash,
    [property: JsonPropertyName("afterValueHash")] string? AfterValueHash,
    [property: JsonPropertyName("sourceSystem")] string? SourceSystem,
    [property: JsonPropertyName("sourceApprovalId")] string? SourceApprovalId,
    [property: JsonPropertyName("signatureOrHash")] string SignatureOrHash,
    [property: JsonPropertyName("legalHold")] bool LegalHold);

public sealed record AuditLogQuery(
    [property: JsonPropertyName("actorId")] string? ActorId = null,
    [property: JsonPropertyName("orgNodeId")] string? OrgNodeId = null,
    [property: JsonPropertyName("resourceType")] string? ResourceType = null,
    [property: JsonPropertyName("resourceId")] string? ResourceId = null,
    [property: JsonPropertyName("eventType")] string? EventType = null,
    [property: JsonPropertyName("category")] AuditEventCategory? Category = null,
    [property: JsonPropertyName("result")] AuditResult? Result = null,
    [property: JsonPropertyName("traceId")] string? TraceId = null,
    [property: JsonPropertyName("from")] DateTimeOffset? From = null,
    [property: JsonPropertyName("to")] DateTimeOffset? To = null);

public enum AlertCategory
{
    Operational,
    Cost,
    Security,
    Model
}

public enum AlertSeverity
{
    Info,
    Warning,
    Error,
    Critical
}

public enum AlertStatus
{
    Firing,
    Acknowledged,
    Investigating,
    Resolved,
    Closed,
    Suppressed
}

public enum NotificationChannelType
{
    Email,
    Webhook,
    Slack,
    Teams,
    Feishu,
    WeCom
}

public sealed record AlertRule(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("category")] AlertCategory Category,
    [property: JsonPropertyName("severity")] AlertSeverity Severity,
    [property: JsonPropertyName("metric")] string Metric,
    [property: JsonPropertyName("threshold")] decimal Threshold,
    [property: JsonPropertyName("durationSeconds")] int DurationSeconds,
    [property: JsonPropertyName("impactScope")] IReadOnlyList<string> ImpactScope,
    [property: JsonPropertyName("notificationChannels")] IReadOnlyList<NotificationChannelType> NotificationChannels,
    [property: JsonPropertyName("recipientEmployeeIds")] IReadOnlyList<string> RecipientEmployeeIds,
    [property: JsonPropertyName("status")] Anex.Contracts.Common.EntityStatus Status);

public sealed record CreateAlertRuleRequest(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("category")] AlertCategory Category,
    [property: JsonPropertyName("severity")] AlertSeverity Severity,
    [property: JsonPropertyName("metric")] string Metric,
    [property: JsonPropertyName("threshold")] decimal Threshold,
    [property: JsonPropertyName("durationSeconds")] int DurationSeconds,
    [property: JsonPropertyName("impactScope")] IReadOnlyList<string> ImpactScope,
    [property: JsonPropertyName("notificationChannels")] IReadOnlyList<NotificationChannelType> NotificationChannels,
    [property: JsonPropertyName("recipientEmployeeIds")] IReadOnlyList<string> RecipientEmployeeIds);

public sealed record AlertEvent(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("ruleId")] string RuleId,
    [property: JsonPropertyName("ruleName")] string RuleName,
    [property: JsonPropertyName("category")] AlertCategory Category,
    [property: JsonPropertyName("severity")] AlertSeverity Severity,
    [property: JsonPropertyName("status")] AlertStatus Status,
    [property: JsonPropertyName("objectType")] string ObjectType,
    [property: JsonPropertyName("objectId")] string ObjectId,
    [property: JsonPropertyName("orgNodeId")] string? OrgNodeId,
    [property: JsonPropertyName("securityEventId")] string? SecurityEventId,
    [property: JsonPropertyName("triggeredAt")] DateTimeOffset TriggeredAt,
    [property: JsonPropertyName("acknowledgedAt")] DateTimeOffset? AcknowledgedAt,
    [property: JsonPropertyName("resolvedAt")] DateTimeOffset? ResolvedAt,
    [property: JsonPropertyName("assigneeEmployeeId")] string? AssigneeEmployeeId,
    [property: JsonPropertyName("summary")] string Summary,
    [property: JsonPropertyName("currentValue")] decimal? CurrentValue,
    [property: JsonPropertyName("thresholdValue")] decimal ThresholdValue);

public sealed record AcknowledgeAlertRequest(
    [property: JsonPropertyName("alertId")] string AlertId,
    [property: JsonPropertyName("comment")] string? Comment = null);

public sealed record ResolveAlertRequest(
    [property: JsonPropertyName("alertId")] string AlertId,
    [property: JsonPropertyName("resolution")] string Resolution,
    [property: JsonPropertyName("comment")] string? Comment = null);

public sealed record AssignAlertRequest(
    [property: JsonPropertyName("alertId")] string AlertId,
    [property: JsonPropertyName("assigneeEmployeeId")] string AssigneeEmployeeId);

public sealed record AlertSuppressionRule(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("alertRuleIds")] IReadOnlyList<string> AlertRuleIds,
    [property: JsonPropertyName("startsAt")] DateTimeOffset StartsAt,
    [property: JsonPropertyName("endsAt")] DateTimeOffset EndsAt,
    [property: JsonPropertyName("reason")] string Reason);

public sealed record CreateAlertSuppressionRuleRequest(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("alertRuleIds")] IReadOnlyList<string> AlertRuleIds,
    [property: JsonPropertyName("startsAt")] DateTimeOffset StartsAt,
    [property: JsonPropertyName("endsAt")] DateTimeOffset EndsAt,
    [property: JsonPropertyName("reason")] string Reason);

public sealed record AlertEscalationPolicy(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("alertRuleId")] string AlertRuleId,
    [property: JsonPropertyName("levels")] IReadOnlyList<AlertEscalationLevel> Levels);

public sealed record AlertEscalationLevel(
    [property: JsonPropertyName("afterSeconds")] int AfterSeconds,
    [property: JsonPropertyName("recipientEmployeeIds")] IReadOnlyList<string> RecipientEmployeeIds,
    [property: JsonPropertyName("notificationChannels")] IReadOnlyList<NotificationChannelType> NotificationChannels);

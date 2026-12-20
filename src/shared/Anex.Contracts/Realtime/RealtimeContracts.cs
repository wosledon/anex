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

namespace Anex.Contracts.Realtime;

public static class SignalRGroups
{
    public const string Security = "security";
    public const string OrganizationPrefix = "org:";
    public const string EmployeePrefix = "employee:";
    public const string WorkloadPrefix = "workload:";

    public static string Organization(string orgNodeId) => $"{OrganizationPrefix}{orgNodeId}";

    public static string Employee(string employeeId) => $"{EmployeePrefix}{employeeId}";

    public static string Workload(string workloadIdentityId) => $"{WorkloadPrefix}{workloadIdentityId}";
}

public static class SignalRMethods
{
    public const string DashboardMetricsUpdated = "dashboardMetricsUpdated";
    public const string AlertTriggered = "alertTriggered";
    public const string AlertUpdated = "alertUpdated";
    public const string RouteUpdated = "routeUpdated";
    public const string UsageEventReceived = "usageEventReceived";
    public const string ConfigReleaseCompleted = "configReleaseCompleted";
    public const string SessionRevoked = "sessionRevoked";
    public const string PersonalRouteStatusChanged = "personalRouteStatusChanged";
    public const string Notification = "notification";
}

public sealed record SignalRMessage<TPayload>(
    [property: JsonPropertyName("messageId")] string MessageId,
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("occurredAt")] System.DateTimeOffset OccurredAt,
    [property: JsonPropertyName("traceId")] string TraceId,
    [property: JsonPropertyName("scope")] SignalRMessageScope Scope,
    [property: JsonPropertyName("payload")] TPayload Payload);

public sealed record SignalRMessageScope(
    [property: JsonPropertyName("orgNodeIds")] IReadOnlyList<string> OrgNodeIds,
    [property: JsonPropertyName("employeeIds")] IReadOnlyList<string> EmployeeIds,
    [property: JsonPropertyName("workloadIdentityIds")] IReadOnlyList<string> WorkloadIdentityIds);

public sealed record DashboardMetricsPayload(
    [property: JsonPropertyName("requestCount")] long RequestCount,
    [property: JsonPropertyName("activeEmployeeCount")] long ActiveEmployeeCount,
    [property: JsonPropertyName("successRate")] decimal SuccessRate,
    [property: JsonPropertyName("inputTokens")] long InputTokens,
    [property: JsonPropertyName("outputTokens")] long OutputTokens,
    [property: JsonPropertyName("cacheHitRate")] decimal CacheHitRate,
    [property: JsonPropertyName("estimatedCost")] decimal EstimatedCost,
    [property: JsonPropertyName("currency")] string Currency,
    [property: JsonPropertyName("p95LatencyMilliseconds")] decimal P95LatencyMilliseconds,
    [property: JsonPropertyName("updatedAt")] System.DateTimeOffset UpdatedAt);

public sealed record AlertTriggeredPayload(
    [property: JsonPropertyName("alertId")] string AlertId,
    [property: JsonPropertyName("ruleId")] string RuleId,
    [property: JsonPropertyName("category")] string Category,
    [property: JsonPropertyName("severity")] string Severity,
    [property: JsonPropertyName("summary")] string Summary,
    [property: JsonPropertyName("securityEventId")] string? SecurityEventId = null);

public sealed record RouteUpdatedPayload(
    [property: JsonPropertyName("routeDefinitionId")] string RouteDefinitionId,
    [property: JsonPropertyName("version")] long Version,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("modelIds")] IReadOnlyList<string> ModelIds);

public sealed record UsageEventReceivedPayload(
    [property: JsonPropertyName("eventId")] string EventId,
    [property: JsonPropertyName("eventType")] string EventType,
    [property: JsonPropertyName("occurredAt")] System.DateTimeOffset OccurredAt,
    [property: JsonPropertyName("traceId")] string TraceId,
    [property: JsonPropertyName("employeeId")] string EmployeeId,
    [property: JsonPropertyName("orgNodeId")] string OrgNodeId);

public sealed record ConfigReleaseCompletedPayload(
    [property: JsonPropertyName("releaseId")] string ReleaseId,
    [property: JsonPropertyName("configVersion")] long ConfigVersion,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("trafficPercent")] decimal TrafficPercent,
    [property: JsonPropertyName("completedAt")] System.DateTimeOffset CompletedAt);

public sealed record SessionRevokedPayload(
    [property: JsonPropertyName("sessionId")] string SessionId,
    [property: JsonPropertyName("deviceId")] string DeviceId,
    [property: JsonPropertyName("employeeId")] string EmployeeId,
    [property: JsonPropertyName("reason")] string Reason,
    [property: JsonPropertyName("revokedAt")] System.DateTimeOffset RevokedAt);

public sealed record PersonalRouteStatusChangedPayload(
    [property: JsonPropertyName("routeId")] string RouteId,
    [property: JsonPropertyName("employeeId")] string EmployeeId,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("reason")] string Reason);

public sealed record NotificationPayload(
    [property: JsonPropertyName("notificationId")] string NotificationId,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("message")] string Message,
    [property: JsonPropertyName("severity")] string Severity,
    [property: JsonPropertyName("actionUrl")] string? ActionUrl = null);

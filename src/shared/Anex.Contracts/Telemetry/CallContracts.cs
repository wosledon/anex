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
// Modified to share the call list and analysis filters (2026-12-31).
// Modified to retain the reported policy identity for approval audit queries (2026-12-31).

using System.Text.Json.Serialization;
using Anex.Contracts.Common;

namespace Anex.Contracts.Telemetry;

public enum CallStatus
{
    Succeeded,
    Failed,
    Rejected,
    Cancelled,
    TimedOut
}

public enum CallerType
{
    Employee,
    Workload
}

public sealed record TokenUsage(
    [property: JsonPropertyName("inputTokens")] long InputTokens,
    [property: JsonPropertyName("outputTokens")] long OutputTokens,
    [property: JsonPropertyName("totalTokens")] long TotalTokens,
    [property: JsonPropertyName("cachedInputTokens")] long CachedInputTokens = 0,
    [property: JsonPropertyName("cacheWriteTokens")] long CacheWriteTokens = 0,
    [property: JsonPropertyName("reasoningTokens")] long ReasoningTokens = 0);

public sealed record CallError(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("message")] string Message,
    [property: JsonPropertyName("type")] string? Type,
    [property: JsonPropertyName("retryable")] bool Retryable,
    [property: JsonPropertyName("upstreamStatus")] int? UpstreamStatus = null);

public sealed record ResourceUsageReference(
    [property: JsonPropertyName("resourceId")] string ResourceId,
    [property: JsonPropertyName("resourceVersion")] string ResourceVersion,
    [property: JsonPropertyName("resourceType")] string ResourceType,
    [property: JsonPropertyName("contentHash")] string? ContentHash);

public sealed record CallQuery(
    [property: JsonPropertyName("organizationId")] string? OrganizationId = null,
    [property: JsonPropertyName("model")] string? Model = null,
    [property: JsonPropertyName("supplierId")] string? SupplierId = null,
    [property: JsonPropertyName("status")] string? Status = null,
    [property: JsonPropertyName("outcome")] string? Outcome = null,
    [property: JsonPropertyName("traceId")] string? TraceId = null,
    [property: JsonPropertyName("from")] DateTimeOffset? From = null,
    [property: JsonPropertyName("to")] DateTimeOffset? To = null,
    [property: JsonPropertyName("page")] int Page = 1,
    [property: JsonPropertyName("pageSize")] int PageSize = 50,
    [property: JsonPropertyName("search")] string? Search = null);

public sealed record CallDetail(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("traceId")] string TraceId,
    [property: JsonPropertyName("occurredAt")] DateTimeOffset OccurredAt,
    [property: JsonPropertyName("callerType")] CallerType CallerType,
    [property: JsonPropertyName("employeeId")] string? EmployeeId,
    [property: JsonPropertyName("workloadIdentityId")] string? WorkloadIdentityId,
    [property: JsonPropertyName("orgNodeId")] string OrgNodeId,
    [property: JsonPropertyName("sessionId")] string? SessionId,
    [property: JsonPropertyName("deviceId")] string? DeviceId,
    [property: JsonPropertyName("workspaceId")] string? WorkspaceId,
    [property: JsonPropertyName("agentId")] string? AgentId,
    [property: JsonPropertyName("logicalModel")] string LogicalModel,
    [property: JsonPropertyName("upstreamModelId")] string UpstreamModelId,
    [property: JsonPropertyName("supplierId")] string SupplierId,
    [property: JsonPropertyName("protocol")] string Protocol,
    [property: JsonPropertyName("status")] CallStatus Status,
    [property: JsonPropertyName("httpStatus")] int HttpStatus,
    [property: JsonPropertyName("durationMilliseconds")] long DurationMilliseconds,
    [property: JsonPropertyName("timeToFirstTokenMilliseconds")] long? TimeToFirstTokenMilliseconds,
    [property: JsonPropertyName("retryCount")] int RetryCount,
    [property: JsonPropertyName("failoverCount")] int FailoverCount,
    [property: JsonPropertyName("usage")] TokenUsage Usage,
    [property: JsonPropertyName("cost")] Money Cost,
    [property: JsonPropertyName("routeDecision")] Anex.Contracts.Routing.RouteDecisionTrace? RouteDecision,
    [property: JsonPropertyName("resources")] IReadOnlyList<ResourceUsageReference> Resources,
    [property: JsonPropertyName("error")] CallError? Error = null,
    [property: JsonPropertyName("employeeName")] string? EmployeeName = null,
    [property: JsonPropertyName("organizationName")] string? OrganizationName = null,
    [property: JsonPropertyName("supplierName")] string? SupplierName = null);

public sealed record CallAnalyticsSummary(
    [property: JsonPropertyName("requestCount")] long RequestCount,
    [property: JsonPropertyName("successCount")] long SuccessCount,
    [property: JsonPropertyName("failureCount")] long FailureCount,
    [property: JsonPropertyName("successRate")] decimal SuccessRate,
    [property: JsonPropertyName("inputTokens")] long InputTokens,
    [property: JsonPropertyName("outputTokens")] long OutputTokens,
    [property: JsonPropertyName("cachedInputTokens")] long CachedInputTokens,
    [property: JsonPropertyName("estimatedCost")] Money EstimatedCost,
    [property: JsonPropertyName("averageDurationMilliseconds")] decimal AverageDurationMilliseconds,
    [property: JsonPropertyName("p50DurationMilliseconds")] decimal P50DurationMilliseconds,
    [property: JsonPropertyName("p95DurationMilliseconds")] decimal P95DurationMilliseconds,
    [property: JsonPropertyName("p99DurationMilliseconds")] decimal P99DurationMilliseconds,
    [property: JsonPropertyName("timeoutCount")] long TimeoutCount,
    [property: JsonPropertyName("slowRequestRate")] decimal SlowRequestRate,
    [property: JsonPropertyName("slowRequestCount")] long SlowRequestCount = 0);

public sealed record ModelUsageSummary(
    [property: JsonPropertyName("modelId")] string ModelId,
    [property: JsonPropertyName("logicalName")] string LogicalName,
    [property: JsonPropertyName("callCount")] long CallCount,
    [property: JsonPropertyName("activeCallerCount")] long ActiveCallerCount,
    [property: JsonPropertyName("successRate")] decimal SuccessRate,
    [property: JsonPropertyName("averageLatencyMilliseconds")] decimal AverageLatencyMilliseconds,
    [property: JsonPropertyName("cost")] Money Cost);

public sealed record FailureAnalysisSummary(
    [property: JsonPropertyName("errorCode")] string ErrorCode,
    [property: JsonPropertyName("errorType")] string? ErrorType,
    [property: JsonPropertyName("count")] long Count,
    [property: JsonPropertyName("affectedModelCount")] int AffectedModelCount,
    [property: JsonPropertyName("affectedOrganizationCount")] int AffectedOrganizationCount,
    [property: JsonPropertyName("retryable")] bool Retryable);

public sealed record ResourceUsageRecord(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("traceId")] string TraceId,
    [property: JsonPropertyName("occurredAt")] DateTimeOffset OccurredAt,
    [property: JsonPropertyName("employeeId")] string EmployeeId,
    [property: JsonPropertyName("orgNodeId")] string OrgNodeId,
    [property: JsonPropertyName("workspaceId")] string? WorkspaceId,
    [property: JsonPropertyName("agentId")] string? AgentId,
    [property: JsonPropertyName("resource")] ResourceUsageReference Resource,
    [property: JsonPropertyName("status")] CallStatus Status,
    [property: JsonPropertyName("durationMilliseconds")] long DurationMilliseconds,
    [property: JsonPropertyName("tokenUsage")] TokenUsage? TokenUsage,
    [property: JsonPropertyName("cost")] Money? Cost,
    [property: JsonPropertyName("errorCode")] string? ErrorCode);

public sealed record ApprovalEventSummary(
    [property: JsonPropertyName("eventId")] string EventId,
    [property: JsonPropertyName("sourceApprovalId")] string SourceApprovalId,
    [property: JsonPropertyName("traceId")] string TraceId,
    [property: JsonPropertyName("employeeId")] string EmployeeId,
    [property: JsonPropertyName("orgNodeId")] string OrgNodeId,
    [property: JsonPropertyName("toolName")] string ToolName,
    [property: JsonPropertyName("mcpServer")] string? McpServer,
    [property: JsonPropertyName("mcpTool")] string? McpTool,
    [property: JsonPropertyName("riskLevel")] string RiskLevel,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("approverId")] string? ApproverId,
    [property: JsonPropertyName("reason")] string? Reason,
    [property: JsonPropertyName("requestedAt")] DateTimeOffset RequestedAt,
    [property: JsonPropertyName("resolvedAt")] DateTimeOffset? ResolvedAt,
    [property: JsonPropertyName("sourceSystem")] string SourceSystem,
    [property: JsonPropertyName("signatureOrHash")] string SignatureOrHash,
    [property: JsonPropertyName("sourcePolicyId")] string? SourcePolicyId = null,
    [property: JsonPropertyName("sourcePolicyVersion")] string? SourcePolicyVersion = null,
    [property: JsonPropertyName("employeeName")] string? EmployeeName = null);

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

using System.Text.Json;
using System.Text.Json.Serialization;
using Anex.Core.Primitives;

namespace Anex.Contracts.Telemetry;

public static class EventTypes
{
    public const string SessionStarted = "session.started";
    public const string SessionEnded = "session.ended";
    public const string ContextHeartbeat = "context.heartbeat";
    public const string ContextChanged = "context.changed";
    public const string PromptUsed = "prompt.used";
    public const string SkillInvoked = "skill.invoked";
    public const string SkillCompleted = "skill.completed";
    public const string ToolRequested = "tool.requested";
    public const string ToolCompleted = "tool.completed";
    public const string ToolFailed = "tool.failed";
    public const string ToolApprovalRequested = "tool.approval_requested";
    public const string ToolApprovalResolved = "tool.approval_resolved";
    public const string McpServerConnected = "mcp.server_connected";
    public const string McpServerDisconnected = "mcp.server_disconnected";
    public const string McpToolCalled = "mcp.tool_called";
    public const string McpToolCompleted = "mcp.tool_completed";
    public const string McpToolFailed = "mcp.tool_failed";
    public const string ModelRequested = "model.requested";
    public const string ModelCompleted = "model.completed";
    public const string SecurityTriggered = "security.triggered";
}

public sealed record EventEnvelope<TPayload>(
    [property: JsonPropertyName("event_id")] string EventId,
    [property: JsonPropertyName("schema_version")] int SchemaVersion,
    [property: JsonPropertyName("event_type")] string EventType,
    [property: JsonPropertyName("occurred_at")] DateTimeOffset OccurredAt,
    [property: JsonPropertyName("employee_id")] string EmployeeId,
    [property: JsonPropertyName("org_node_id")] string OrgNodeId,
    [property: JsonPropertyName("session_id")] string SessionId,
    [property: JsonPropertyName("device_id")] string DeviceId,
    [property: JsonPropertyName("workspace_id")] string? WorkspaceId,
    [property: JsonPropertyName("agent_id")] string? AgentId,
    [property: JsonPropertyName("trace_id")] TraceId TraceId,
    [property: JsonPropertyName("payload")] TPayload Payload);

public sealed record EventEnvelope(
    [property: JsonPropertyName("event_id")] string EventId,
    [property: JsonPropertyName("schema_version")] int SchemaVersion,
    [property: JsonPropertyName("event_type")] string EventType,
    [property: JsonPropertyName("occurred_at")] DateTimeOffset OccurredAt,
    [property: JsonPropertyName("employee_id")] string EmployeeId,
    [property: JsonPropertyName("org_node_id")] string OrgNodeId,
    [property: JsonPropertyName("session_id")] string SessionId,
    [property: JsonPropertyName("device_id")] string DeviceId,
    [property: JsonPropertyName("workspace_id")] string? WorkspaceId,
    [property: JsonPropertyName("agent_id")] string? AgentId,
    [property: JsonPropertyName("trace_id")] TraceId TraceId,
    [property: JsonPropertyName("payload")] JsonElement Payload);

public sealed record EventBatchUploadRequest(
    [property: JsonPropertyName("events")] IReadOnlyList<EventEnvelope> Events);

public sealed record EventUploadItemResult(
    [property: JsonPropertyName("eventId")] string EventId,
    [property: JsonPropertyName("accepted")] bool Accepted,
    [property: JsonPropertyName("duplicate")] bool Duplicate,
    [property: JsonPropertyName("errorCode")] string? ErrorCode = null,
    [property: JsonPropertyName("errorMessage")] string? ErrorMessage = null);

public sealed record EventBatchUploadResponse(
    [property: JsonPropertyName("receivedCount")] int ReceivedCount,
    [property: JsonPropertyName("acceptedCount")] int AcceptedCount,
    [property: JsonPropertyName("duplicateCount")] int DuplicateCount,
    [property: JsonPropertyName("rejectedCount")] int RejectedCount,
    [property: JsonPropertyName("results")] IReadOnlyList<EventUploadItemResult> Results,
    [property: JsonPropertyName("serverReceivedAt")] DateTimeOffset ServerReceivedAt);

public sealed record WorkspaceContext(
    [property: JsonPropertyName("workspace_id")] string WorkspaceId,
    [property: JsonPropertyName("workspace_name")] string? WorkspaceName,
    [property: JsonPropertyName("project_code")] string? ProjectCode,
    [property: JsonPropertyName("project_name")] string? ProjectName,
    [property: JsonPropertyName("repo_remote_hash")] string? RepoRemoteHash,
    [property: JsonPropertyName("local_path_hash")] string? LocalPathHash,
    [property: JsonPropertyName("org_node_id")] string OrgNodeId,
    [property: JsonPropertyName("client_type")] string ClientType,
    [property: JsonPropertyName("started_at")] DateTimeOffset StartedAt,
    [property: JsonPropertyName("last_seen_at")] DateTimeOffset LastSeenAt);

public sealed record ActiveResourceSummary(
    [property: JsonPropertyName("resource_id")] string ResourceId,
    [property: JsonPropertyName("resource_type")] string ResourceType,
    [property: JsonPropertyName("version")] string? Version,
    [property: JsonPropertyName("content_hash")] string? ContentHash);

public sealed record ContextHeartbeatPayload(
    [property: JsonPropertyName("workspace")] WorkspaceContext Workspace,
    [property: JsonPropertyName("active_agent")] ActiveResourceSummary? ActiveAgent,
    [property: JsonPropertyName("active_prompts")] IReadOnlyList<ActiveResourceSummary> ActivePrompts,
    [property: JsonPropertyName("active_skills")] IReadOnlyList<ActiveResourceSummary> ActiveSkills,
    [property: JsonPropertyName("active_tools")] IReadOnlyList<ActiveResourceSummary> ActiveTools,
    [property: JsonPropertyName("active_mcp_servers")] IReadOnlyList<ActiveResourceSummary> ActiveMcpServers);

public sealed record ContextChangedPayload(
    [property: JsonPropertyName("workspace")] WorkspaceContext Workspace,
    [property: JsonPropertyName("change_type")] string ChangeType,
    [property: JsonPropertyName("previous")] ContextHeartbeatPayload? Previous,
    [property: JsonPropertyName("current")] ContextHeartbeatPayload Current);

public sealed record PromptUsedPayload(
    [property: JsonPropertyName("resource_id")] string? ResourceId,
    [property: JsonPropertyName("version")] string? Version,
    [property: JsonPropertyName("content_hash")] string ContentHash,
    [property: JsonPropertyName("content_length")] int ContentLength,
    [property: JsonPropertyName("variable_names")] IReadOnlyList<string> VariableNames,
    [property: JsonPropertyName("source_org_node_id")] string? SourceOrgNodeId,
    [property: JsonPropertyName("registered")] bool Registered);

public sealed record SkillInvokedPayload(
    [property: JsonPropertyName("resource_id")] string? ResourceId,
    [property: JsonPropertyName("version")] string? Version,
    [property: JsonPropertyName("content_hash")] string? ContentHash,
    [property: JsonPropertyName("source")] string? Source,
    [property: JsonPropertyName("dependencies")] IReadOnlyList<string> Dependencies);

public sealed record SkillCompletedPayload(
    [property: JsonPropertyName("resource_id")] string? ResourceId,
    [property: JsonPropertyName("version")] string? Version,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("duration_milliseconds")] long DurationMilliseconds,
    [property: JsonPropertyName("error_code")] string? ErrorCode);

public sealed record ToolRequestedPayload(
    [property: JsonPropertyName("tool_name")] string ToolName,
    [property: JsonPropertyName("tool_version")] string? ToolVersion,
    [property: JsonPropertyName("resource_id")] string? ResourceId,
    [property: JsonPropertyName("parameter_schema_hash")] string? ParameterSchemaHash,
    [property: JsonPropertyName("parameter_hash")] string? ParameterHash,
    [property: JsonPropertyName("source_system")] string SourceSystem);

public sealed record ToolCompletedPayload(
    [property: JsonPropertyName("tool_name")] string ToolName,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("duration_milliseconds")] long DurationMilliseconds,
    [property: JsonPropertyName("error_code")] string? ErrorCode,
    [property: JsonPropertyName("output_schema_hash")] string? OutputSchemaHash);

public sealed record ToolApprovalPayload(
    [property: JsonPropertyName("source_approval_id")] string SourceApprovalId,
    [property: JsonPropertyName("tool_name")] string ToolName,
    [property: JsonPropertyName("mcp_server")] string? McpServer,
    [property: JsonPropertyName("mcp_tool")] string? McpTool,
    [property: JsonPropertyName("risk_level")] string RiskLevel,
    [property: JsonPropertyName("parameter_summary")] string? ParameterSummary,
    [property: JsonPropertyName("source_policy_id")] string SourcePolicyId,
    [property: JsonPropertyName("source_policy_version")] string SourcePolicyVersion,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("approver_id")] string? ApproverId,
    [property: JsonPropertyName("reason")] string? Reason,
    [property: JsonPropertyName("requested_at")] DateTimeOffset RequestedAt,
    [property: JsonPropertyName("resolved_at")] DateTimeOffset? ResolvedAt,
    [property: JsonPropertyName("source_system")] string SourceSystem,
    [property: JsonPropertyName("signature_or_hash")] string SignatureOrHash);

public sealed record McpServerLifecyclePayload(
    [property: JsonPropertyName("server_id")] string ServerId,
    [property: JsonPropertyName("version")] string? Version,
    [property: JsonPropertyName("health_status")] string HealthStatus,
    [property: JsonPropertyName("tool_count")] int? ToolCount);

public sealed record McpToolCalledPayload(
    [property: JsonPropertyName("server_id")] string ServerId,
    [property: JsonPropertyName("tool_name")] string ToolName,
    [property: JsonPropertyName("parameter_schema_hash")] string? ParameterSchemaHash,
    [property: JsonPropertyName("parameter_hash")] string? ParameterHash);

public sealed record McpToolCompletedPayload(
    [property: JsonPropertyName("server_id")] string ServerId,
    [property: JsonPropertyName("tool_name")] string ToolName,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("duration_milliseconds")] long DurationMilliseconds,
    [property: JsonPropertyName("error_code")] string? ErrorCode);

public sealed record ModelRequestedPayload(
    [property: JsonPropertyName("logical_model")] string LogicalModel,
    [property: JsonPropertyName("protocol")] string Protocol,
    [property: JsonPropertyName("request_id")] string? RequestId,
    [property: JsonPropertyName("stream")] bool Stream,
    [property: JsonPropertyName("estimated_input_tokens")] long? EstimatedInputTokens);

public sealed record ModelCompletedPayload(
    [property: JsonPropertyName("logical_model")] string LogicalModel,
    [property: JsonPropertyName("protocol")] string Protocol,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("duration_milliseconds")] long DurationMilliseconds,
    [property: JsonPropertyName("usage")] TokenUsage Usage,
    [property: JsonPropertyName("cost")] Anex.Contracts.Common.Money Cost,
    [property: JsonPropertyName("error_code")] string? ErrorCode);

public sealed record SecurityTriggeredPayload(
    [property: JsonPropertyName("security_event_id")] string SecurityEventId,
    [property: JsonPropertyName("policy_id")] string PolicyId,
    [property: JsonPropertyName("policy_version")] string PolicyVersion,
    [property: JsonPropertyName("risk_level")] string RiskLevel,
    [property: JsonPropertyName("context_reference")] string? ContextReference,
    [property: JsonPropertyName("context_hash")] string? ContextHash);

public sealed record SessionLifecyclePayload(
    [property: JsonPropertyName("client_type")] string ClientType,
    [property: JsonPropertyName("reason")] string? Reason,
    [property: JsonPropertyName("device_id")] string? DeviceId);

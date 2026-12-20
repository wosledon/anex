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

using System.Text.Json;

namespace Anex.Domain.Telemetry;

public sealed class UsageEvent : AggregateRoot
{
    public UsageEvent(Guid id, string eventId, int schemaVersion, string eventType, DateTimeOffset occurredAt,
        Guid employeeId, Guid organizationId, Guid sessionId, string deviceId, string traceId,
        string payloadJson, string payloadHash) : base(id)
    {
        EventId = Require(eventId, nameof(eventId));
        SchemaVersion = schemaVersion > 0 ? schemaVersion : throw new ArgumentOutOfRangeException(nameof(schemaVersion));
        EventType = Require(eventType, nameof(eventType));
        OccurredAt = occurredAt.ToUniversalTime();
        EmployeeId = employeeId;
        OrganizationId = organizationId;
        SessionId = sessionId;
        DeviceId = Require(deviceId, nameof(deviceId));
        TraceId = Require(traceId, nameof(traceId));
        PayloadJson = ValidateMetadata(payloadJson);
        PayloadHash = Require(payloadHash, nameof(payloadHash));
        ReceivedAt = DateTimeOffset.UtcNow;
        Status = "Accepted";
    }

    private UsageEvent() : base(Guid.NewGuid()) { }

    public string EventId { get; private set; } = string.Empty;
    public int SchemaVersion { get; private set; }
    public string EventType { get; private set; } = string.Empty;
    public DateTimeOffset OccurredAt { get; private set; }
    public DateTimeOffset ReceivedAt { get; private set; }
    public Guid EmployeeId { get; private set; }
    public Guid OrganizationId { get; private set; }
    public Guid SessionId { get; private set; }
    public string DeviceId { get; private set; } = string.Empty;
    public string? WorkspaceId { get; private set; }
    public string? AgentId { get; private set; }
    public string TraceId { get; private set; } = string.Empty;
    public string PayloadJson { get; private set; } = "{}";
    public string PayloadHash { get; private set; } = string.Empty;
    public string Status { get; private set; } = string.Empty;

    public void SetWorkspace(string? workspaceId, string? agentId)
    {
        WorkspaceId = workspaceId;
        AgentId = agentId;
    }

    public static bool IsKnownType(string eventType) => eventType is
        "session.started" or "session.ended" or "context.heartbeat" or "context.changed" or
        "prompt.used" or "skill.invoked" or "skill.completed" or "tool.requested" or "tool.completed" or
        "tool.failed" or "tool.approval_requested" or "tool.approval_resolved" or "mcp.server_connected" or
        "mcp.server_disconnected" or "mcp.tool_called" or "mcp.tool_completed" or "mcp.tool_failed" or
        "model.requested" or "model.completed" or "security.triggered";

    private static string ValidateMetadata(string payloadJson)
    {
        try
        {
            using var document = JsonDocument.Parse(payloadJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new ArgumentException("Event payload must be a JSON object.", nameof(payloadJson));
            }

            var forbidden = new[] { "rawPrompt", "rawResponse", "authorization", "accessToken", "refreshToken", "password", "credential" };
            if (document.RootElement.EnumerateObject().Any(p => forbidden.Contains(p.Name, StringComparer.OrdinalIgnoreCase)))
            {
                throw new ArgumentException("Event payloads must contain metadata, hashes, or summaries only.", nameof(payloadJson));
            }
        }
        catch (JsonException exception)
        {
            throw new ArgumentException("Event payload must be valid JSON.", nameof(payloadJson), exception);
        }

        return payloadJson;
    }

    private static string Require(string value, string parameter) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("Event identity is required.", parameter)
            : value.Trim();
}

public sealed class WorkspaceContext : AggregateRoot
{
    public WorkspaceContext(Guid id, Guid employeeId, Guid organizationId, string workspaceId, string displayName,
        string? projectCode, string? repoRemoteHash, string? localPathHash, DateTimeOffset now) : base(id)
    {
        EmployeeId = employeeId;
        OrganizationId = organizationId;
        WorkspaceId = workspaceId;
        DisplayName = displayName;
        ProjectCode = projectCode;
        RepoRemoteHash = repoRemoteHash;
        LocalPathHash = localPathHash;
        StartedAt = now;
        LastSeenAt = now;
    }

    private WorkspaceContext() : base(Guid.NewGuid()) { }

    public Guid EmployeeId { get; private set; }
    public Guid OrganizationId { get; private set; }
    public string WorkspaceId { get; private set; } = string.Empty;
    public string DisplayName { get; private set; } = string.Empty;
    public string? ProjectCode { get; private set; }
    public string? RepoRemoteHash { get; private set; }
    public string? LocalPathHash { get; private set; }
    public string? ActiveAgentId { get; private set; }
    public string? ActiveResourcesJson { get; private set; }
    public DateTimeOffset StartedAt { get; private set; }
    public DateTimeOffset LastSeenAt { get; private set; }

    public void Heartbeat(DateTimeOffset now, string? activeAgentId, string? activeResourcesJson)
    {
        ActiveAgentId = activeAgentId;
        ActiveResourcesJson = activeResourcesJson;
        LastSeenAt = now;
    }
}

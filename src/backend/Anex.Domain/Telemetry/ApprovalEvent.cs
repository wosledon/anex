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
// Modified to retain revoked source decisions without inventing pending resolution times (2026-12-31).

namespace Anex.Domain.Telemetry;

public sealed class ApprovalEvent : AggregateRoot
{
    public ApprovalEvent(Guid id, string eventId, string sourceApprovalId, Guid employeeId, Guid organizationId,
        Guid sessionId, string traceId, string toolName, string status, DateTimeOffset requestedAt,
        string sourceSystem, string signatureOrHash) : base(id)
    {
        EventId = eventId;
        SourceApprovalId = sourceApprovalId;
        EmployeeId = employeeId;
        OrganizationId = organizationId;
        SessionId = sessionId;
        TraceId = traceId;
        ToolName = toolName;
        Status = ValidateStatus(status);
        RequestedAt = requestedAt;
        SourceSystem = sourceSystem;
        SignatureOrHash = signatureOrHash;
        ReceivedAt = DateTimeOffset.UtcNow;
    }

    private ApprovalEvent() : base(Guid.NewGuid()) { }

    public string EventId { get; private set; } = string.Empty;
    public string SourceApprovalId { get; private set; } = string.Empty;
    public Guid EmployeeId { get; private set; }
    public Guid OrganizationId { get; private set; }
    public Guid SessionId { get; private set; }
    public string TraceId { get; private set; } = string.Empty;
    public string ToolName { get; private set; } = string.Empty;
    public string? McpServer { get; private set; }
    public string? McpTool { get; private set; }
    public string RiskLevel { get; private set; } = "Unknown";
    public string? ParameterSummaryHash { get; private set; }
    public string? SourcePolicyId { get; private set; }
    public string? SourcePolicyVersion { get; private set; }
    public string Status { get; private set; } = string.Empty;
    public string? ApproverId { get; private set; }
    public string? Reason { get; private set; }
    public DateTimeOffset RequestedAt { get; private set; }
    public DateTimeOffset? ResolvedAt { get; private set; }
    public string SourceSystem { get; private set; } = string.Empty;
    public string SignatureOrHash { get; private set; } = string.Empty;
    public DateTimeOffset ReceivedAt { get; private set; }

    public void AttachMetadata(string? mcpServer, string? mcpTool, string riskLevel,
        string? parameterSummaryHash, string? sourcePolicyId, string? sourcePolicyVersion)
    {
        McpServer = mcpServer;
        McpTool = mcpTool;
        RiskLevel = string.IsNullOrWhiteSpace(riskLevel) ? "Unknown" : riskLevel;
        ParameterSummaryHash = parameterSummaryHash;
        SourcePolicyId = sourcePolicyId;
        SourcePolicyVersion = sourcePolicyVersion;
    }

    public void Resolve(string status, string? approverId, string? reason, DateTimeOffset resolvedAt)
    {
        Status = ValidateStatus(status);
        ApproverId = Status == "requested" ? null : approverId;
        Reason = Status == "requested" ? null : reason;
        ResolvedAt = Status == "requested" ? null : resolvedAt;
    }

    private static string ValidateStatus(string status) =>
        status.ToLowerInvariant() is "requested" or "approved" or "rejected" or "expired" or "cancelled" or "revoked"
            ? status.ToLowerInvariant()
            : throw new ArgumentException("Unknown source approval status.", nameof(status));
}

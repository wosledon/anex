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
using Anex.Contracts.Common;

namespace Anex.Contracts.Security;

public enum SecurityRiskLevel
{
    Low,
    Medium,
    High,
    Critical
}

public enum SecurityEventStatus
{
    Open,
    Investigating,
    Mitigated,
    Closed,
    Suppressed
}

public enum DataClassification
{
    Public,
    Internal,
    Confidential,
    Sensitive
}

public sealed record SecurityPolicy(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("status")] EntityStatus Status,
    [property: JsonPropertyName("orgNodeIds")] IReadOnlyList<string> OrgNodeIds,
    [property: JsonPropertyName("classification")] DataClassification Classification,
    [property: JsonPropertyName("allowedSupplierIds")] IReadOnlyList<string> AllowedSupplierIds,
    [property: JsonPropertyName("blockedSupplierIds")] IReadOnlyList<string> BlockedSupplierIds,
    [property: JsonPropertyName("contentInspectionEnabled")] bool ContentInspectionEnabled,
    [property: JsonPropertyName("promptInjectionProtectionEnabled")] bool PromptInjectionProtectionEnabled,
    [property: JsonPropertyName("sensitiveDataDetectionEnabled")] bool SensitiveDataDetectionEnabled,
    [property: JsonPropertyName("toolCallControlEnabled")] bool ToolCallControlEnabled,
    [property: JsonPropertyName("outputComplianceEnabled")] bool OutputComplianceEnabled,
    [property: JsonPropertyName("zeroDataRetention")] bool ZeroDataRetention,
    [property: JsonPropertyName("rules")] IReadOnlyList<SecurityPolicyRule> Rules);

public sealed record SecurityPolicyRule(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("ruleType")] string RuleType,
    [property: JsonPropertyName("action")] string Action,
    [property: JsonPropertyName("configuration")] IReadOnlyDictionary<string, string> Configuration,
    [property: JsonPropertyName("priority")] int Priority);

public sealed record CreateSecurityPolicyRequest(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("orgNodeIds")] IReadOnlyList<string> OrgNodeIds,
    [property: JsonPropertyName("classification")] DataClassification Classification,
    [property: JsonPropertyName("allowedSupplierIds")] IReadOnlyList<string> AllowedSupplierIds,
    [property: JsonPropertyName("blockedSupplierIds")] IReadOnlyList<string> BlockedSupplierIds,
    [property: JsonPropertyName("contentInspectionEnabled")] bool ContentInspectionEnabled,
    [property: JsonPropertyName("promptInjectionProtectionEnabled")] bool PromptInjectionProtectionEnabled,
    [property: JsonPropertyName("sensitiveDataDetectionEnabled")] bool SensitiveDataDetectionEnabled,
    [property: JsonPropertyName("toolCallControlEnabled")] bool ToolCallControlEnabled,
    [property: JsonPropertyName("outputComplianceEnabled")] bool OutputComplianceEnabled,
    [property: JsonPropertyName("zeroDataRetention")] bool ZeroDataRetention,
    [property: JsonPropertyName("rules")] IReadOnlyList<SecurityPolicyRule> Rules);

public sealed record SecurityEventSummary(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("eventType")] string EventType,
    [property: JsonPropertyName("traceId")] string TraceId,
    [property: JsonPropertyName("employeeId")] string? EmployeeId,
    [property: JsonPropertyName("workloadIdentityId")] string? WorkloadIdentityId,
    [property: JsonPropertyName("orgNodeId")] string? OrgNodeId,
    [property: JsonPropertyName("modelId")] string? ModelId,
    [property: JsonPropertyName("supplierId")] string? SupplierId,
    [property: JsonPropertyName("riskLevel")] SecurityRiskLevel RiskLevel,
    [property: JsonPropertyName("status")] SecurityEventStatus Status,
    [property: JsonPropertyName("policyId")] string PolicyId,
    [property: JsonPropertyName("policyVersion")] string PolicyVersion,
    [property: JsonPropertyName("actionTaken")] string ActionTaken,
    [property: JsonPropertyName("occurredAt")] DateTimeOffset OccurredAt,
    [property: JsonPropertyName("contextReference")] string? ContextReference = null);

public sealed record SecurityEventDetail(
    [property: JsonPropertyName("event")] SecurityEventSummary Event,
    [property: JsonPropertyName("contextHash")] string? ContextHash,
    [property: JsonPropertyName("redactedContext")] IReadOnlyDictionary<string, string>? RedactedContext,
    [property: JsonPropertyName("retentionExpiresAt")] DateTimeOffset? RetentionExpiresAt,
    [property: JsonPropertyName("legalHold")] bool LegalHold,
    [property: JsonPropertyName("investigation")] SecurityInvestigation? Investigation);

public sealed record SecurityInvestigation(
    [property: JsonPropertyName("assigneeId")] string? AssigneeId,
    [property: JsonPropertyName("findings")] IReadOnlyList<string> Findings,
    [property: JsonPropertyName("resolution")] string? Resolution,
    [property: JsonPropertyName("updatedAt")] DateTimeOffset UpdatedAt);

public sealed record UpdateSecurityEventRequest(
    [property: JsonPropertyName("status")] SecurityEventStatus Status,
    [property: JsonPropertyName("assigneeId")] string? AssigneeId,
    [property: JsonPropertyName("findings")] IReadOnlyList<string>? Findings,
    [property: JsonPropertyName("resolution")] string? Resolution);

public sealed record RetentionPolicy(
    [property: JsonPropertyName("rawPromptRetention")] string RawPromptRetention,
    [property: JsonPropertyName("rawResponseRetention")] string RawResponseRetention,
    [property: JsonPropertyName("securityContextRetentionDays")] int SecurityContextRetentionDays,
    [property: JsonPropertyName("auditRetentionDays")] int AuditRetentionDays,
    [property: JsonPropertyName("resourceContentRetentionDays")] int? ResourceContentRetentionDays,
    [property: JsonPropertyName("zeroDataRetentionPrecedence")] bool ZeroDataRetentionPrecedence = true,
    [property: JsonPropertyName("legalHoldPrecedence")] bool LegalHoldPrecedence = true);

public sealed record CreateLegalHoldRequest(
    [property: JsonPropertyName("resourceType")] string ResourceType,
    [property: JsonPropertyName("resourceId")] string ResourceId,
    [property: JsonPropertyName("reason")] string Reason,
    [property: JsonPropertyName("confirmationToken")] string ConfirmationToken,
    [property: JsonPropertyName("expiresAt")] DateTimeOffset? ExpiresAt = null);

public sealed record LegalHoldResponse(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("resourceType")] string ResourceType,
    [property: JsonPropertyName("resourceId")] string ResourceId,
    [property: JsonPropertyName("reason")] string Reason,
    [property: JsonPropertyName("createdBy")] string CreatedBy,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CreatedAt,
    [property: JsonPropertyName("expiresAt")] DateTimeOffset? ExpiresAt,
    [property: JsonPropertyName("active")] bool Active);

public sealed record ReleaseLegalHoldRequest(
    [property: JsonPropertyName("holdId")] string HoldId,
    [property: JsonPropertyName("reason")] string Reason,
    [property: JsonPropertyName("confirmationToken")] string ConfirmationToken);

public sealed record DataDeletionRequest(
    [property: JsonPropertyName("resourceType")] string ResourceType,
    [property: JsonPropertyName("resourceIds")] IReadOnlyList<string> ResourceIds,
    [property: JsonPropertyName("reason")] string Reason,
    [property: JsonPropertyName("confirmationToken")] string ConfirmationToken);

public sealed record DataDeletionResult(
    [property: JsonPropertyName("deletionId")] string DeletionId,
    [property: JsonPropertyName("deletedCount")] int DeletedCount,
    [property: JsonPropertyName("heldCount")] int HeldCount,
    [property: JsonPropertyName("completedAt")] DateTimeOffset CompletedAt);

public sealed record ComplianceReportRequest(
    [property: JsonPropertyName("standard")] string Standard,
    [property: JsonPropertyName("periodStart")] DateTimeOffset PeriodStart,
    [property: JsonPropertyName("periodEnd")] DateTimeOffset PeriodEnd,
    [property: JsonPropertyName("orgNodeIds")] IReadOnlyList<string>? OrgNodeIds = null);

public sealed record ComplianceReport(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("standard")] string Standard,
    [property: JsonPropertyName("periodStart")] DateTimeOffset PeriodStart,
    [property: JsonPropertyName("periodEnd")] DateTimeOffset PeriodEnd,
    [property: JsonPropertyName("generatedAt")] DateTimeOffset GeneratedAt,
    [property: JsonPropertyName("sections")] IReadOnlyList<ComplianceReportSection> Sections);

public sealed record ComplianceReportSection(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("itemCount")] int ItemCount,
    [property: JsonPropertyName("summary")] string Summary);

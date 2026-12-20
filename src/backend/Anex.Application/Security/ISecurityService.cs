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

using Anex.Contracts.Common;
using Anex.Core.Primitives;
using Anex.Domain;
using ApplicationException = Anex.Application.Common.ApplicationException;
using EntityStatus = Anex.Domain.EntityStatus;
using ModelCapabilities = Anex.Domain.Catalog.ModelCapabilities;
using ModelProtocol = Anex.Domain.ModelProtocol;

namespace Anex.Application.Security;

public interface ISecurityService
{
    Task<Result<PagedResponse<SecurityPolicyView>>> GetPoliciesAsync(int page, int pageSize);
    Task<Result<SecurityPolicyView>> CreatePolicyAsync(SaveSecurityPolicyRequest request);
    Task<Result<SecurityPolicyView>> UpdatePolicyAsync(string id, SaveSecurityPolicyRequest request);
    Task<Result<PagedResponse<SecurityEventView>>> GetEventsAsync(string? risk, string? status, int page, int pageSize);
    Task<Result<SecurityEventDetail>> GetEventAsync(string id);
    Task<Result<SecurityEventView>> ResolveEventAsync(string id, ResolveSecurityEventRequest request);
    Task<Result<PagedResponse<AuditLogView>>> GetAuditLogsAsync(string? actor, string? action, string? resource,
        string? result, DateTimeOffset? from, DateTimeOffset? to, int page, int pageSize);
    Task<Result<AuditLogView>> GetAuditLogAsync(string id);
    Task<Result<string>> ExportAuditLogsAsync(DateTimeOffset? from, DateTimeOffset? to);
    Task<Result<OperationResponse>> SetLegalHoldAsync(LegalHoldRequest request);
    Task<Result<OperationResponse>> RunRetentionCleanupAsync();
    Task<Result<ComplianceReport>> GetComplianceReportAsync(string standard, DateTimeOffset? from, DateTimeOffset? to);
    Task<Result<Anex.Contracts.Security.DataDeletionResult>> DeleteDataAsync(Anex.Contracts.Security.DataDeletionRequest request);
}

public interface ISecurityEventWriter
{
    Task<Guid> RecordAsync(string eventType, SecurityRisk risk, Guid? employeeId, Guid? workloadIdentityId,
        Guid organizationId, string traceId, string? policyId = null, string? metadataHash = null,
        string? contextReference = null, DateTimeOffset? retainUntil = null,
        CancellationToken cancellationToken = default);
}

public sealed record SecurityPolicyView(string Id, string Name, string? OrganizationId, bool Enabled,
    bool ZeroDataRetention, bool RecordRawContent, int SecurityContextRetentionDays, int AuditRetentionDays,
    DataClassification MaximumEgressClassification, string? AllowedSupplierIdsJson, DateTimeOffset UpdatedAt);

public sealed record SaveSecurityPolicyRequest(string Name, string? OrganizationId, bool ZeroDataRetention,
    bool RecordRawContent, int SecurityContextRetentionDays, int AuditRetentionDays,
    DataClassification MaximumEgressClassification, IReadOnlyCollection<string>? AllowedSupplierIds);

public sealed record SecurityEventView(string Id, string EventType, SecurityRisk Risk, string? EmployeeId,
    string? WorkloadIdentityId, string OrganizationId, string TraceId, string Status, DateTimeOffset OccurredAt,
    bool LegalHold);

public sealed record SecurityEventDetail(SecurityEventView Event, string? PolicyId, string? MetadataHash,
    string? ContextReference, DateTimeOffset? RetainUntil, string? AssignedTo, string? Resolution);

public sealed record ResolveSecurityEventRequest(string Resolution, string AssignedTo);

public sealed record AuditLogView(string Id, string Action, string ResourceType, string ResourceId, string ActorId,
    string Result, string TraceId, string Category, string? OrganizationId, string MetadataJson,
    DateTimeOffset OccurredAt, string? PreviousHash, string Checksum, bool LegalHold, bool IntegrityValid);

public sealed record LegalHoldRequest(string ResourceType, string ResourceId, bool Enabled);

public sealed record ComplianceReport(string Standard, DateTimeOffset GeneratedAt, int AccessEventCount,
    int ChangeEventCount, int PolicyEventCount, int IntegrityFailureCount, IReadOnlyCollection<string> Findings);

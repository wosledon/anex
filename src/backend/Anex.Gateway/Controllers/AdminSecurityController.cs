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

using Anex.Application.Security;
using Anex.Contracts.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ApplicationException = Anex.Application.Common.ApplicationException;

namespace Anex.Gateway.Controllers;

[Route("api/v1")]
[Authorize]
public sealed class AdminSecurityController(ISecurityService security) : ApiControllerBase
{
    [HttpGet("admin/security/policies")]
    public Task<ActionResult> PoliciesAsync([FromQuery] int page = 1, [FromQuery] int pageSize = 50) =>
        MappedPage(security.GetPoliciesAsync(page, pageSize), AdminContractMapper.ToPolicy);

    [HttpPost("admin/security/policies")]
    public Task<ActionResult> CreatePolicyAsync(CreateSecurityPolicyRequest request) => Mapped(
        security.CreatePolicyAsync(new SaveSecurityPolicyRequest(request.Name, request.OrgNodeIds.FirstOrDefault(),
            request.ZeroDataRetention, false, 30, 365, (Anex.Domain.DataClassification)request.Classification, request.AllowedSupplierIds)),
        AdminContractMapper.ToPolicy);

    [HttpPut("admin/security/policies/{id}")]
    public Task<ActionResult> UpdatePolicyAsync(string id, CreateSecurityPolicyRequest request) => Mapped(
        security.UpdatePolicyAsync(id, new SaveSecurityPolicyRequest(request.Name, request.OrgNodeIds.FirstOrDefault(),
            request.ZeroDataRetention, false, 30, 365, (Anex.Domain.DataClassification)request.Classification, request.AllowedSupplierIds)),
        AdminContractMapper.ToPolicy);

    [HttpGet("admin/security/events")]
    public Task<ActionResult> EventsAsync([FromQuery] string? risk, [FromQuery] string? status,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50) =>
        MappedPage(security.GetEventsAsync(risk, status, page, pageSize), AdminContractMapper.ToEvent);

    [HttpGet("admin/security/events/{id}")]
    public Task<ActionResult> EventAsync(string id) => Mapped(security.GetEventAsync(id), AdminContractMapper.ToEventDetail);

    [HttpPut("admin/security/events/{id}")]
    public Task<ActionResult> UpdateEventAsync(string id, UpdateSecurityEventRequest request) => Mapped(
        security.ResolveEventAsync(id, new ResolveSecurityEventRequest(request.Resolution ?? "Investigation updated", request.AssigneeId ?? "security-team")),
        AdminContractMapper.ToEvent);

    [HttpGet("admin/audit-logs")]
    public Task<ActionResult> AuditLogsAsync([FromQuery] string? actor, [FromQuery] string? action, [FromQuery] string? resource,
        [FromQuery] string? result, [FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50) =>
        MappedPage(security.GetAuditLogsAsync(actor, action, resource, result, from, to, page, pageSize), AdminContractMapper.ToAudit);

    [HttpGet("admin/audit-logs/{id}")]
    public Task<ActionResult> AuditLogAsync(string id) => Mapped(security.GetAuditLogAsync(id), AdminContractMapper.ToAudit);

    [ProducesResponseType(typeof(string), StatusCodes.Status200OK, "text/csv")]
    [HttpGet("admin/audit-logs/export")]
    public Task<ActionResult> ExportAuditAsync([FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to) =>
        FileCsv(security.ExportAuditLogsAsync(from, to), "anex-audit.csv");

    [HttpPost("admin/security/legal-holds")]
    public Task<ActionResult> CreateLegalHoldAsync(CreateLegalHoldRequest request) => CreateHold(request, true);

    [HttpPost("admin/security/legal-holds/release")]
    public Task<ActionResult> ReleaseLegalHoldAsync(ReleaseLegalHoldRequest request) => CreateHold(request, false);

    private Task<ActionResult> CreateHold(CreateLegalHoldRequest request, bool active)
    {
        if (string.IsNullOrWhiteSpace(request.ConfirmationToken))
        {
            return Task.FromResult<ActionResult>(Problem(new Anex.Core.Primitives.ResultError(
                Anex.Core.Primitives.ResultErrorKind.Validation, "confirmation-required", "A confirmation token is required.")));
        }

        return CreateHold(new LegalHoldRequest(request.ResourceType, request.ResourceId, active));
    }

    private Task<ActionResult> CreateHold(ReleaseLegalHoldRequest request, bool active)
    {
        if (string.IsNullOrWhiteSpace(request.ConfirmationToken))
        {
            return Task.FromResult<ActionResult>(Problem(new Anex.Core.Primitives.ResultError(
                Anex.Core.Primitives.ResultErrorKind.Validation, "confirmation-required", "A confirmation token is required.")));
        }

        var parts = request.HoldId.Split(':', 2);
        return CreateHold(new LegalHoldRequest(parts.Length == 2 ? parts[0] : "audit", parts.Length == 2 ? parts[1] : request.HoldId, active));
    }

    private async Task<ActionResult> CreateHold(LegalHoldRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ResourceId))
        {
            return Problem(new Anex.Core.Primitives.ResultError(Anex.Core.Primitives.ResultErrorKind.Validation,
                "invalid-hold", "A resource identifier is required."));
        }

        var result = await security.SetLegalHoldAsync(request);
        if (result.IsFailure)
        {
            return Handle(result);
        }

        return Ok(new LegalHoldResponse(request.ResourceType + ":" + request.ResourceId, request.ResourceType, request.ResourceId, "Administrative hold",
            "anex", DateTimeOffset.UtcNow, null, request.Enabled));
    }

    [HttpPost("admin/security/deletions")]
    public Task<ActionResult> DeleteDataAsync(DataDeletionRequest request) => Handle(security.DeleteDataAsync(request));

    [HttpGet("admin/security/retention")]
    public ActionResult Retention() => Ok(new RetentionPolicy("None", "None", 30, 365, null));

    [HttpPost("admin/security/compliance/report")]
    public Task<ActionResult> ComplianceAsync(ComplianceReportRequest request) => Compliance(request.Standard, request.PeriodStart, request.PeriodEnd);

    [HttpGet("admin/security/compliance/report")]
    public Task<ActionResult> ComplianceGetAsync([FromQuery] string standard = "ISO27001", [FromQuery] DateTimeOffset? from = null,
        [FromQuery] DateTimeOffset? to = null) => Compliance(standard, from, to);

    private async Task<ActionResult> Compliance(string standard, DateTimeOffset? from, DateTimeOffset? to)
    {
        var result = await security.GetComplianceReportAsync(standard, from, to);
        if (result.IsFailure)
        {
            return Handle(result);
        }

        var report = result.Value;
        return Ok(new Anex.Contracts.Security.ComplianceReport(Guid.NewGuid().ToString(), report.Standard,
            from ?? DateTimeOffset.UtcNow.AddDays(-30), to ?? DateTimeOffset.UtcNow, report.GeneratedAt,
            [
                new ComplianceReportSection("Access", "Reviewed", report.AccessEventCount, "Authentication and access events."),
                new ComplianceReportSection("Changes", "Reviewed", report.ChangeEventCount, "Management and configuration changes."),
                new ComplianceReportSection("Policies", report.IntegrityFailureCount == 0 ? "Compliant" : "Attention", report.PolicyEventCount,
                    string.Join(" ", report.Findings))
            ]));
    }
}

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

using Anex.Application.Common;
using Anex.Contracts.Common;
using Anex.Core.Primitives;
using Anex.Domain;
using Anex.Domain.Iam;
using Anex.Domain.Security;
using ApplicationException = Anex.Application.Common.ApplicationException;
using EntityStatus = Anex.Domain.EntityStatus;
using ModelCapabilities = Anex.Domain.Catalog.ModelCapabilities;
using ModelProtocol = Anex.Domain.ModelProtocol;
using SecurityDomain = Anex.Domain.Security;

namespace Anex.Application.Security;

public sealed class SecurityService(IUnitOfWork unitOfWork, IPermissionContextAccessor permissions,
    IAuditWriter auditWriter, IApplicationClock clock, ITraceContextAccessor traceContext)
    : ApplicationServiceBase(unitOfWork, permissions, auditWriter, clock, traceContext), ISecurityService
{
    public Task<Result<PagedResponse<SecurityPolicyView>>> GetPoliciesAsync(int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.SecurityRead);
            var ids = VisibleOrganizationIdsAsync().GetAwaiter().GetResult();
            return PageAsync(UnitOfWork.Repository<SecurityPolicy>().Query().Where(p => Permissions.Current.IsPlatformAdmin ||
                p.OrganizationId == null || (p.OrganizationId != null && ids.Contains(p.OrganizationId.Value)))
                .ToArray().Select(ToPolicy).AsQueryable(), page, pageSize);
        }, Anex.Domain.Permissions.SecurityRead);

    public Task<Result<SecurityPolicyView>> CreatePolicyAsync(SaveSecurityPolicyRequest request) =>
        ExecuteAsync(async () =>
        {
            EnsureSecurityMutationAllowed();
            var organizationId = ParseNullableId(request.OrganizationId);
            if (organizationId is { } org)
            {
                Permissions.Current.RequireOrganization(org);
            }
            else if (!Permissions.Current.IsPlatformAdmin)
            {
                throw new UnauthorizedAccessException();
            }

            var policy = new SecurityPolicy(Guid.NewGuid(), request.Name, organizationId,
                request.SecurityContextRetentionDays, request.AuditRetentionDays, Clock.UtcNow);
            policy.Configure(request.ZeroDataRetention, request.RecordRawContent, request.SecurityContextRetentionDays,
                request.AuditRetentionDays, request.MaximumEgressClassification,
                request.AllowedSupplierIds is null ? null : Serialize(request.AllowedSupplierIds), Clock.UtcNow);
            await UnitOfWork.Repository<SecurityPolicy>().AddAsync(policy);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("security-policy.create", "SecurityPolicy", policy.Id.ToString(), Serialize(new { request.Name }), category: "Security", organizationId: organizationId);
            return ToPolicy(policy);
        }, Anex.Domain.Permissions.SecurityManage);

    public Task<Result<SecurityPolicyView>> UpdatePolicyAsync(string id, SaveSecurityPolicyRequest request) =>
        ExecuteAsync(async () =>
        {
            EnsureSecurityMutationAllowed();
            var policy = await UnitOfWork.Repository<SecurityPolicy>().FindAsync(ParseId(id)) ?? throw new KeyNotFoundException();
            if (policy.OrganizationId is { } org)
            {
                Permissions.Current.RequireOrganization(org);
            }
            else if (!Permissions.Current.IsPlatformAdmin)
            {
                throw new UnauthorizedAccessException();
            }

            if (request.OrganizationId is null && !Permissions.Current.IsPlatformAdmin)
            {
                throw new UnauthorizedAccessException();
            }

            if (request.OrganizationId is { } targetOrg)
            {
                Permissions.Current.RequireOrganization(ParseId(targetOrg));
            }

            policy.Configure(request.ZeroDataRetention, request.RecordRawContent, request.SecurityContextRetentionDays,
                request.AuditRetentionDays, request.MaximumEgressClassification,
                request.AllowedSupplierIds is null ? null : Serialize(request.AllowedSupplierIds), Clock.UtcNow);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("security-policy.update", "SecurityPolicy", id, Serialize(new { request.ZeroDataRetention, request.RecordRawContent }), category: "Security", organizationId: policy.OrganizationId);
            return ToPolicy(policy);
        }, Anex.Domain.Permissions.SecurityManage);

    public Task<Result<PagedResponse<SecurityEventView>>> GetEventsAsync(string? risk, string? status, int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.SecurityRead);
            var events = UnitOfWork.Repository<SecurityEvent>().Query().Where(e => Permissions.Current.IsPlatformAdmin ||
                Permissions.Current.OrganizationScope.Contains(e.OrganizationId)).ToArray()
                .Where(e => risk is null || e.Risk.ToString().Equals(risk, StringComparison.OrdinalIgnoreCase))
                .Where(e => status is null || e.Status == status).Select(ToEvent).AsQueryable();
            return PageAsync(events.OrderByDescending(e => e.OccurredAt), page, pageSize);
        }, Anex.Domain.Permissions.SecurityRead);

    public Task<Result<SecurityEventDetail>> GetEventAsync(string id) =>
        ExecuteAsync(async () =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.SecurityRead);
            var securityEvent = await UnitOfWork.Repository<SecurityEvent>().FindAsync(ParseId(id)) ?? throw new KeyNotFoundException();
            if (!Permissions.Current.IsPlatformAdmin && !Permissions.Current.OrganizationScope.Contains(securityEvent.OrganizationId))
            {
                throw new UnauthorizedAccessException();
            }

            return new SecurityEventDetail(ToEvent(securityEvent), securityEvent.PolicyId, securityEvent.MetadataHash,
                securityEvent.ContextReference, securityEvent.RetainUntil, securityEvent.AssignedTo, securityEvent.Resolution);
        }, Anex.Domain.Permissions.SecurityRead);

    public Task<Result<SecurityEventView>> ResolveEventAsync(string id, ResolveSecurityEventRequest request) =>
        ExecuteAsync(async () =>
        {
            EnsureSecurityMutationAllowed();
            var securityEvent = await UnitOfWork.Repository<SecurityEvent>().FindAsync(ParseId(id)) ?? throw new KeyNotFoundException();
            if (!Permissions.Current.IsPlatformAdmin)
            {
                Permissions.Current.RequireOrganization(securityEvent.OrganizationId);
            }

            securityEvent.Resolve(request.Resolution, request.AssignedTo, Clock.UtcNow);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("security-event.resolve", "SecurityEvent", id, Serialize(request), category: "Security", organizationId: securityEvent.OrganizationId);
            return ToEvent(securityEvent);
        }, Anex.Domain.Permissions.SecurityManage);

    public Task<Result<PagedResponse<AuditLogView>>> GetAuditLogsAsync(string? actor, string? action, string? resource,
        string? result, DateTimeOffset? from, DateTimeOffset? to, int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.AuditRead);
            var scope = Permissions.Current.OrganizationScope.Select(id => id.ToString()).ToHashSet();
            var query = UnitOfWork.Repository<AuditLog>().Query().Where(a => Permissions.Current.IsPlatformAdmin ||
                a.OrganizationId == null || scope.Contains(a.OrganizationId!));
            if (!string.IsNullOrWhiteSpace(actor))
            {
                query = query.Where(a => a.ActorId == actor);
            }

            if (!string.IsNullOrWhiteSpace(action))
            {
                query = query.Where(a => a.Action == action);
            }

            if (!string.IsNullOrWhiteSpace(resource))
            {
                query = query.Where(a => a.ResourceType == resource || a.ResourceId == resource);
            }

            if (!string.IsNullOrWhiteSpace(result))
            {
                query = query.Where(a => a.Result == result);
            }

            if (from is { } start)
            {
                query = query.Where(a => a.OccurredAt >= start);
            }

            if (to is { } end)
            {
                query = query.Where(a => a.OccurredAt < end);
            }

            return PageAsync(query.OrderByDescending(a => a.OccurredAt).ToArray().Select(ToAudit).AsQueryable(), page, pageSize);
        }, Anex.Domain.Permissions.AuditRead);

    public Task<Result<AuditLogView>> GetAuditLogAsync(string id) =>
        ExecuteAsync(async () =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.AuditRead);
            var log = await UnitOfWork.Repository<AuditLog>().FindAsync(ParseId(id)) ?? throw new KeyNotFoundException();
            if (!Permissions.Current.IsPlatformAdmin && log.OrganizationId is { } org && !Permissions.Current.OrganizationScope.Contains(Guid.Parse(org)))
            {
                throw new UnauthorizedAccessException();
            }

            return ToAudit(log);
        }, Anex.Domain.Permissions.AuditRead);

    public Task<Result<string>> ExportAuditLogsAsync(DateTimeOffset? from, DateTimeOffset? to) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.AuditRead);
            var scope = Permissions.Current.OrganizationScope.Select(id => id.ToString()).ToHashSet();
            var logs = UnitOfWork.Repository<AuditLog>().Query().Where(a => Permissions.Current.IsPlatformAdmin ||
                a.OrganizationId == null || scope.Contains(a.OrganizationId!))
                .Where(a => a.OccurredAt >= (from ?? DateTimeOffset.MinValue) && a.OccurredAt < (to ?? DateTimeOffset.MaxValue))
                .OrderBy(a => a.OccurredAt).ToArray();
            var csv = new System.Text.StringBuilder("id,occurredAt,actor,action,resourceType,resourceId,result,traceId,checksum\n");
            foreach (var log in logs)
            {
                csv.AppendLine(Anex.Application.Common.CsvEncoder.Line(log.Id, log.OccurredAt.ToString("O"), log.ActorId, log.Action,
                    log.ResourceType, log.ResourceId, log.Result, log.TraceId, log.Checksum));
            }

            return Task.FromResult(csv.ToString());
        }, Anex.Domain.Permissions.AuditRead);

    public Task<Result<OperationResponse>> SetLegalHoldAsync(LegalHoldRequest request) =>
        ExecuteAsync(async () =>
        {
            EnsureSecurityMutationAllowed();
            var id = ParseId(request.ResourceId);
            if (request.ResourceType.Equals("audit", StringComparison.OrdinalIgnoreCase))
            {
                var log = await UnitOfWork.Repository<AuditLog>().FindAsync(id) ?? throw new KeyNotFoundException();
                RequireObjectScope(log.OrganizationId is null ? null : Guid.Parse(log.OrganizationId));
                log.LegalHold = request.Enabled;
            }
            else if (request.ResourceType.Equals("security", StringComparison.OrdinalIgnoreCase))
            {
                var securityEvent = await UnitOfWork.Repository<SecurityEvent>().FindAsync(id) ?? throw new KeyNotFoundException();
                RequireObjectScope(securityEvent.OrganizationId);
                securityEvent.LegalHold = request.Enabled;
            }
            else
            {
                throw new ApplicationException(400, "invalid-resource", "Legal holds support audit logs and security events.");
            }

            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("legal-hold.set", request.ResourceType, request.ResourceId, Serialize(new { request.Enabled }), category: "Security");
            return new OperationResponse(Guid.NewGuid().ToString(), "Updated");
        }, Anex.Domain.Permissions.SecurityManage);

    public Task<Result<OperationResponse>> RunRetentionCleanupAsync() =>
        ExecuteAsync(async () =>
        {
            if (!Permissions.Current.IsPlatformAdmin)
            {
                throw new UnauthorizedAccessException();
            }

            var auditLogs = UnitOfWork.Repository<AuditLog>().Query().Where(a => !a.LegalHold && a.RetainUntil != null && a.RetainUntil <= Clock.UtcNow).ToArray();
            var securityEvents = UnitOfWork.Repository<SecurityEvent>().Query().Where(e => !e.LegalHold).ToArray()
                .Where(e => e.CanDelete(Clock.UtcNow)).ToArray();
            foreach (var log in auditLogs)
            {
                UnitOfWork.Repository<AuditLog>().Remove(log);
            }

            foreach (var securityEvent in securityEvents)
            {
                UnitOfWork.Repository<SecurityEvent>().Remove(securityEvent);
            }

            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("retention.cleanup", "Security", "retention", Serialize(new { auditDeleted = auditLogs.Length, securityDeleted = securityEvents.Length }), category: "Security");
            return new OperationResponse(Guid.NewGuid().ToString(), "Completed", $"Deleted {auditLogs.Length + securityEvents.Length} expired records.");
        }, Anex.Domain.Permissions.SecurityManage);

    public Task<Result<ComplianceReport>> GetComplianceReportAsync(string standard, DateTimeOffset? from, DateTimeOffset? to) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.SecurityRead);
            var scope = Permissions.Current.OrganizationScope.Select(id => id.ToString()).ToHashSet();
            var logs = UnitOfWork.Repository<AuditLog>().Query().Where(a => Permissions.Current.IsPlatformAdmin ||
                a.OrganizationId == null || scope.Contains(a.OrganizationId!))
                .Where(a => a.OccurredAt >= (from ?? Clock.UtcNow.AddDays(-30)) && a.OccurredAt < (to ?? Clock.UtcNow)).ToArray();
            var integrityFailures = logs.Count(log => !log.VerifyIntegrity());
            var findings = new List<string>();
            if (integrityFailures > 0)
            {
                findings.Add($"{integrityFailures} audit records failed integrity verification.");
            }

            if (!UnitOfWork.Repository<SecurityPolicy>().Query().Any(p => p.ZeroDataRetention))
            {
                findings.Add("Zero-data-retention policy is not configured.");
            }

            return Task.FromResult(new ComplianceReport(standard, Clock.UtcNow,
                logs.Count(l => l.Category == "Authentication"), logs.Count(l => l.Category == "Management"),
                logs.Count(l => l.Category == "Configuration"), integrityFailures, findings));
        }, Anex.Domain.Permissions.SecurityRead);

    public Task<Result<Anex.Contracts.Security.DataDeletionResult>> DeleteDataAsync(Anex.Contracts.Security.DataDeletionRequest request) =>
        ExecuteAsync(async () =>
        {
            EnsureSecurityMutationAllowed();
            if (string.IsNullOrWhiteSpace(request.ConfirmationToken))
            {
                throw new ApplicationException(400, "confirmation-required", "Data deletion requires confirmation.");
            }

            var deleted = 0;
            var held = 0;
            foreach (var rawId in request.ResourceIds)
            {
                var id = ParseId(rawId);
                if (request.ResourceType.Equals("audit", StringComparison.OrdinalIgnoreCase))
                {
                    var log = await UnitOfWork.Repository<AuditLog>().FindAsync(id);
                    if (log is null) continue;
                    RequireObjectScope(log.OrganizationId is null ? null : Guid.Parse(log.OrganizationId));
                    if (log.LegalHold) { held++; continue; }
                    UnitOfWork.Repository<AuditLog>().Remove(log);
                    deleted++;
                }
                else if (request.ResourceType.Equals("security", StringComparison.OrdinalIgnoreCase))
                {
                    var securityEvent = await UnitOfWork.Repository<SecurityEvent>().FindAsync(id);
                    if (securityEvent is null) continue;
                    RequireObjectScope(securityEvent.OrganizationId);
                    if (securityEvent.LegalHold) { held++; continue; }
                    UnitOfWork.Repository<SecurityEvent>().Remove(securityEvent);
                    deleted++;
                }
                else
                {
                    throw new ApplicationException(400, "invalid-resource", "Deletion supports audit logs and security events.");
                }
            }

            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("data.delete", request.ResourceType, string.Join(',', request.ResourceIds), Serialize(new { deleted, held }), category: "Security");
            return new Anex.Contracts.Security.DataDeletionResult(Guid.NewGuid().ToString(), deleted, held, Clock.UtcNow);
        }, Anex.Domain.Permissions.SecurityManage);

    private void EnsureSecurityMutationAllowed()
    {
        if (!Permissions.Current.IsPlatformAdmin && Permissions.Current.Roles?.Contains("SecurityAuditor") == true)
        {
            throw new UnauthorizedAccessException();
        }

        Permissions.Current.Require(Anex.Domain.Permissions.SecurityManage);
    }

    private void RequireObjectScope(Guid? organizationId)
    {
        if (organizationId is { } organization)
        {
            Permissions.Current.RequireOrganization(organization);
        }
        else if (!Permissions.Current.IsPlatformAdmin)
        {
            throw new UnauthorizedAccessException();
        }
    }

    private async Task<HashSet<Guid>> VisibleOrganizationIdsAsync()
    {
        if (Permissions.Current.IsPlatformAdmin)
        {
            return UnitOfWork.Repository<Organization>().Query().Select(o => o.Id).ToHashSet();
        }

        await Task.CompletedTask;
        return Permissions.Current.OrganizationScope.ToHashSet();
    }

    private static Guid? ParseNullableId(string? value) => string.IsNullOrWhiteSpace(value) ? null : ParseId(value);

    private static SecurityPolicyView ToPolicy(SecurityPolicy policy) =>
        new(policy.Id.ToString(), policy.Name, policy.OrganizationId?.ToString(), policy.Enabled, policy.ZeroDataRetention,
            policy.RecordRawContent, policy.SecurityContextRetentionDays, policy.AuditRetentionDays,
            policy.MaximumEgressClassification, policy.AllowedSupplierIdsJson, policy.UpdatedAt);

    private static SecurityEventView ToEvent(SecurityEvent securityEvent) =>
        new(securityEvent.Id.ToString(), securityEvent.EventType, securityEvent.Risk, securityEvent.EmployeeId?.ToString(),
            securityEvent.WorkloadIdentityId?.ToString(), securityEvent.OrganizationId.ToString(), securityEvent.TraceId,
            securityEvent.Status, securityEvent.OccurredAt, securityEvent.LegalHold);

    private static AuditLogView ToAudit(AuditLog log) =>
        new(log.Id.ToString(), log.Action, log.ResourceType, log.ResourceId, log.ActorId, log.Result, log.TraceId,
            log.Category, log.OrganizationId, log.MetadataJson, log.OccurredAt, log.PreviousHash, log.Checksum,
            log.LegalHold, log.VerifyIntegrity());
}

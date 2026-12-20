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
using AlertDomain = Anex.Domain.Security;
using ApplicationException = Anex.Application.Common.ApplicationException;
using EntityStatus = Anex.Domain.EntityStatus;
using ModelCapabilities = Anex.Domain.Catalog.ModelCapabilities;
using ModelProtocol = Anex.Domain.ModelProtocol;

namespace Anex.Application.Security;

public sealed class AlertService(IUnitOfWork unitOfWork, IPermissionContextAccessor permissions,
    IAuditWriter auditWriter, IApplicationClock clock, ITraceContextAccessor traceContext,
    IAlertNotifier notifier, IOutboxWriter outbox) : ApplicationServiceBase(unitOfWork, permissions, auditWriter, clock, traceContext), IAlertService
{
    public Task<Result<PagedResponse<AlertRuleView>>> GetRulesAsync(int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.AlertRead);
            return PageAsync(UnitOfWork.Repository<AlertRule>().Query().Where(r => Permissions.Current.IsPlatformAdmin ||
                r.OrganizationId == null || Permissions.Current.OrganizationScope.Contains(r.OrganizationId.Value))
                .ToArray().Select(ToRule).AsQueryable(), page, pageSize);
        }, Anex.Domain.Permissions.AlertRead);

    public Task<Result<AlertRuleView>> CreateRuleAsync(SaveAlertRuleRequest request) =>
        ExecuteAsync(async () =>
        {
            var organizationId = ParseNullableId(request.OrganizationId);
            if (organizationId is { } org)
            {
                Permissions.Current.RequireOrganization(org);
            }

            var rule = new AlertRule(Guid.NewGuid(), request.Name, request.Category, request.Metric, request.Threshold,
                request.DurationSeconds, request.Severity, organizationId, Clock.UtcNow);
            rule.Configure(Serialize(request.Channels), Serialize(request.Recipients), request.SuppressionSeconds, request.EscalationMinutes);
            await UnitOfWork.Repository<AlertRule>().AddAsync(rule);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("alert-rule.create", "AlertRule", rule.Id.ToString(), Serialize(request), category: "Alert", organizationId: organizationId);
            return ToRule(rule);
        }, Anex.Domain.Permissions.AlertManage);

    public Task<Result<PagedResponse<AlertEventView>>> GetEventsAsync(string? category, string? status, int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.AlertRead);
            return PageAsync(UnitOfWork.Repository<AlertEvent>().Query().Where(e => Permissions.Current.IsPlatformAdmin ||
                e.OrganizationId == null || Permissions.Current.OrganizationScope.Contains(e.OrganizationId.Value))
                .ToArray().Where(e => category is null || e.Category.ToString().Equals(category, StringComparison.OrdinalIgnoreCase))
                .Where(e => status is null || e.Status.ToString().Equals(status, StringComparison.OrdinalIgnoreCase))
                .Select(ToEvent).AsQueryable(), page, pageSize);
        }, Anex.Domain.Permissions.AlertRead);

    public Task<Result<AlertEventView>> GetEventAsync(string id) =>
        ExecuteAsync(async () =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.AlertRead);
            var alert = await UnitOfWork.Repository<AlertEvent>().FindAsync(ParseId(id)) ?? throw new KeyNotFoundException();
            EnsureScope(alert);
            return ToEvent(alert);
        }, Anex.Domain.Permissions.AlertRead);

    public Task<Result<AlertEventView>> AcknowledgeAsync(string id) =>
        ExecuteAsync(async () =>
        {
            var alert = await UnitOfWork.Repository<AlertEvent>().FindAsync(ParseId(id)) ?? throw new KeyNotFoundException();
            EnsureScope(alert);
            alert.Acknowledge(Permissions.Current.SubjectId.ToString(), Clock.UtcNow);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("alert.acknowledge", "AlertEvent", id, category: "Alert", organizationId: alert.OrganizationId);
            return ToEvent(alert);
        }, Anex.Domain.Permissions.AlertManage);

    public Task<Result<AlertEventView>> AssignAsync(string id, string assignee) =>
        ExecuteAsync(async () =>
        {
            var alert = await UnitOfWork.Repository<AlertEvent>().FindAsync(ParseId(id)) ?? throw new KeyNotFoundException();
            EnsureScope(alert);
            alert.Assign(assignee);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("alert.assign", "AlertEvent", id, Serialize(new { assignee }), category: "Alert", organizationId: alert.OrganizationId);
            return ToEvent(alert);
        }, Anex.Domain.Permissions.AlertManage);

    public Task<Result<AlertEventView>> ResolveAsync(string id, string resolution) =>
        ExecuteAsync(async () =>
        {
            var alert = await UnitOfWork.Repository<AlertEvent>().FindAsync(ParseId(id)) ?? throw new KeyNotFoundException();
            EnsureScope(alert);
            alert.Resolve(resolution, Clock.UtcNow);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("alert.resolve", "AlertEvent", id, category: "Alert", organizationId: alert.OrganizationId);
            return ToEvent(alert);
        }, Anex.Domain.Permissions.AlertManage);

    public Task<Result<AlertEventView>> CloseAsync(string id) =>
        ExecuteAsync(async () =>
        {
            var alert = await UnitOfWork.Repository<AlertEvent>().FindAsync(ParseId(id)) ?? throw new KeyNotFoundException();
            EnsureScope(alert);
            alert.Close(Clock.UtcNow);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("alert.close", "AlertEvent", id, category: "Alert", organizationId: alert.OrganizationId);
            return ToEvent(alert);
        }, Anex.Domain.Permissions.AlertManage);

    public Task<Result<AlertEventView>> SuppressAsync(string id, int minutes) =>
        ExecuteAsync(async () =>
        {
            var alert = await UnitOfWork.Repository<AlertEvent>().FindAsync(ParseId(id)) ?? throw new KeyNotFoundException();
            EnsureScope(alert);
            alert.Suppress(Clock.UtcNow.AddMinutes(Math.Max(1, minutes)), alert.DeduplicationKey ?? id);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("alert.suppress", "AlertEvent", id, Serialize(new { minutes }), category: "Alert", organizationId: alert.OrganizationId);
            return ToEvent(alert);
        }, Anex.Domain.Permissions.AlertManage);

    public Task<Result<OperationResponse>> EscalateDueAsync() =>
        ExecuteAsync(async () =>
        {
            var due = UnitOfWork.Repository<AlertRule>().Query().Where(r => r.Enabled && r.EscalationMinutes > 0).ToArray();
            var count = 0;
            foreach (var rule in due)
            {
                foreach (var alert in UnitOfWork.Repository<AlertEvent>().Query().Where(e => e.RuleId == rule.Id &&
                             (e.Status == AlertStatus.Open || e.Status == AlertStatus.Acknowledged)).ToArray())
                {
                    if (Clock.UtcNow < alert.TriggeredAt.AddMinutes(rule.EscalationMinutes * (alert.EscalationLevel + 1)))
                    {
                        continue;
                    }

                    alert.Escalate(Clock.UtcNow);
                    await notifier.NotifyAsync(ToRule(rule), ToEvent(alert));
                    count++;
                }
            }

            await UnitOfWork.SaveChangesAsync();
            return new OperationResponse(Guid.NewGuid().ToString(), "Completed", $"Escalated {count} alerts.");
        });

    public Task<Result<OperationResponse>> EvaluateAsync(string metric, decimal value, string? organizationId) =>
        ExecuteAsync(async () =>
        {
            var orgId = ParseNullableId(organizationId);
            var rules = UnitOfWork.Repository<AlertRule>().Query().Where(r => r.Enabled && r.Metric == metric &&
                (r.OrganizationId == null || r.OrganizationId == orgId) && r.IsTriggered(value)).ToArray();
            var raised = new List<AlertEvent>();
            foreach (var rule in rules)
            {
                var key = $"{rule.Id}:{orgId}:{metric}";
                var existing = UnitOfWork.Repository<AlertEvent>().Query().FirstOrDefault(e => e.DeduplicationKey == key && e.Suppressed);
                if (existing is not null)
                {
                    existing.MergeDuplicate(Clock.UtcNow);
                    continue;
                }

                var alert = new AlertEvent(Guid.NewGuid(), rule.Id, $"{rule.Name}: {metric}={value}", rule.Category,
                    rule.Severity, rule.OrganizationId, null, Clock.UtcNow);
                alert.Suppress(Clock.UtcNow.AddSeconds(rule.SuppressionSeconds), key);
                await UnitOfWork.Repository<AlertEvent>().AddAsync(alert);
                raised.Add(alert);
                await notifier.NotifyAsync(ToRule(rule), ToEvent(alert));
            }

            await UnitOfWork.SaveChangesAsync();
            foreach (var alert in raised)
            {
                await outbox.PublishAsync("alert.triggered", new
                {
                    alertId = alert.Id,
                    ruleId = alert.RuleId,
                    category = alert.Category.ToString(),
                    severity = alert.Severity.ToString(),
                    summary = alert.Title,
                    securityEventId = alert.SecurityEventId,
                    orgNodeId = alert.OrganizationId
                });
            }

            return new OperationResponse(Guid.NewGuid().ToString(), "Evaluated", $"Evaluated {rules.Length} rules.");
        });

    public Task<Result<string>> ExportEventsAsync() =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.AlertRead);
            var csv = new System.Text.StringBuilder("id,ruleId,title,category,severity,status,orgNodeId,triggeredAt\n");
            foreach (var alert in UnitOfWork.Repository<AlertEvent>().Query().ToArray())
            {
                if (!Permissions.Current.IsPlatformAdmin && alert.OrganizationId is { } org &&
                    !Permissions.Current.OrganizationScope.Contains(org)) continue;
                csv.AppendLine(Anex.Application.Common.CsvEncoder.Line(alert.Id, alert.RuleId, alert.Title, alert.Category,
                    alert.Severity, alert.Status, alert.OrganizationId, alert.TriggeredAt.ToString("O")));
            }

            return Task.FromResult(csv.ToString());
        }, Anex.Domain.Permissions.AlertRead);

    private void EnsureScope(AlertEvent alert)
    {
        if (!Permissions.Current.IsPlatformAdmin && alert.OrganizationId is { } org && !Permissions.Current.OrganizationScope.Contains(org))
        {
            throw new UnauthorizedAccessException();
        }
    }

    private static Guid? ParseNullableId(string? value) => string.IsNullOrWhiteSpace(value) ? null : ParseId(value);

    private static AlertRuleView ToRule(AlertRule rule) =>
        new(rule.Id.ToString(), rule.Name, rule.Category, rule.Metric, rule.Threshold, rule.DurationSeconds,
            rule.Severity, rule.OrganizationId?.ToString(), rule.ChannelsJson, rule.RecipientsJson,
            rule.SuppressionSeconds, rule.EscalationMinutes, rule.Enabled);

    private static AlertEventView ToEvent(AlertEvent alert) =>
        new(alert.Id.ToString(), alert.RuleId.ToString(), alert.Title, alert.Category, alert.Severity,
            alert.OrganizationId?.ToString(), alert.SecurityEventId?.ToString(), alert.Status, alert.AssignedTo,
            alert.Resolution, alert.TriggeredAt, alert.OccurrenceCount, alert.EscalationLevel, alert.Suppressed);
}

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
using Anex.Application.Configuration;
using Anex.Application.Security;
using Anex.Contracts.Common;
using Anex.Contracts.Security;
using ApplicationException = Anex.Application.Common.ApplicationException;
using DomainSecurity = Anex.Domain.Security;

namespace Anex.Gateway.Controllers;

public static class AdminContractMapper
{
    public static Anex.Contracts.Security.SecurityPolicy ToPolicy(SecurityPolicyView policy) =>
        new(policy.Id, policy.Name, policy.Enabled ? EntityStatus.Active : EntityStatus.Disabled,
            policy.OrganizationId is null ? [] : [policy.OrganizationId], (Anex.Contracts.Security.DataClassification)policy.MaximumEgressClassification,
            ParseIds(policy.AllowedSupplierIdsJson), [], true, true, true, true, true, policy.ZeroDataRetention, []);

    public static Anex.Contracts.Security.SecurityEventSummary ToEvent(SecurityEventView securityEvent) =>
        new(securityEvent.Id, securityEvent.EventType, securityEvent.TraceId, securityEvent.EmployeeId,
            securityEvent.WorkloadIdentityId, securityEvent.OrganizationId, null, null, ToRisk(securityEvent.Risk),
            securityEvent.Status.Equals("Resolved", StringComparison.OrdinalIgnoreCase) ? SecurityEventStatus.Closed : SecurityEventStatus.Open,
            string.Empty, "1", securityEvent.EventType, securityEvent.OccurredAt);

    public static Anex.Contracts.Security.SecurityEventDetail ToEventDetail(Anex.Application.Security.SecurityEventDetail detail) =>
        new(ToEvent(detail.Event), detail.MetadataHash, null, detail.RetainUntil, detail.Event.LegalHold,
            string.IsNullOrWhiteSpace(detail.AssignedTo) ? null : new SecurityInvestigation(detail.AssignedTo, [],
                detail.Resolution, DateTimeOffset.UtcNow));

    public static AuditLogEntry ToAudit(AuditLogView log) =>
        new(log.Id, ToCategory(log.Category), log.Action, log.OccurredAt, GuidId(log.ActorId), null, null,
            log.OrganizationId, log.ResourceType, log.ResourceId, log.Action, ToResult(log.Result), log.TraceId,
            null, null, "anex", null, log.Checksum, log.LegalHold);

    public static Anex.Contracts.Security.AlertRule ToAlertRule(AlertRuleView rule) =>
        new(rule.Id, rule.Name, (Anex.Contracts.Security.AlertCategory)rule.Category, ToSeverity(rule.Severity),
            rule.Metric, rule.Threshold, rule.DurationSeconds,
            rule.OrganizationId is null ? [] : [rule.OrganizationId], ParseChannels(rule.ChannelsJson),
            ParseRecipients(rule.RecipientsJson), rule.Enabled ? EntityStatus.Active : EntityStatus.Disabled);

    public static Anex.Contracts.Security.AlertEvent ToAlertEvent(AlertEventView alert) =>
        new(alert.Id, alert.RuleId, alert.Title, (Anex.Contracts.Security.AlertCategory)alert.Category,
            ToSeverity(alert.Severity), ToAlertStatus(alert.Status), "alert", alert.Id, alert.OrganizationId,
            alert.SecurityEventId, alert.TriggeredAt, null, null, alert.AssignedTo, alert.Title, null, 0);

    public static Anex.Contracts.Configuration.ConfigVersion ToConfigVersion(ConfigVersionView version) =>
        new(version.Id, version.Version, "Gateway", ToConfigStatus(version.Status),
            version.ContentHash, version.CreatedBy, version.CreatedAt, null);

    public static Anex.Contracts.Configuration.ConfigRelease ToConfigRelease(ConfigReleaseView release) =>
        new(release.Id, release.ConfigVersionId, 0, ToConfigStatus(release.Status),
            new Anex.Contracts.Configuration.ConfigReleaseTarget([], [], [], 100), release.CreatedBy,
            release.ConfirmedBy, release.CreatedAt, release.CompletedAt, release.RollbackTargetVersion?.ToString(), null);

    private static IReadOnlyList<string> ParseIds(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try { return JsonSerializer.Deserialize<string[]>(json) ?? []; }
        catch (JsonException) { return []; }
    }

    private static IReadOnlyList<NotificationChannelType> ParseChannels(string? json) =>
        ParseIds(json).Select(value => Enum.TryParse<NotificationChannelType>(value, true, out var channel) ? channel : NotificationChannelType.Webhook).ToArray();

    private static IReadOnlyList<string> ParseRecipients(string? json) => ParseIds(json);

    private static Anex.Contracts.Configuration.ConfigReleaseStatus ToConfigStatus(Anex.Domain.ConfigStatus status) => status switch
    {
        Anex.Domain.ConfigStatus.Draft => Anex.Contracts.Configuration.ConfigReleaseStatus.Draft,
        Anex.Domain.ConfigStatus.Validated => Anex.Contracts.Configuration.ConfigReleaseStatus.Ready,
        Anex.Domain.ConfigStatus.Published => Anex.Contracts.Configuration.ConfigReleaseStatus.Published,
        _ => Anex.Contracts.Configuration.ConfigReleaseStatus.RolledBack
    };

    private static SecurityRiskLevel ToRisk(Anex.Domain.SecurityRisk risk) => risk switch
    {
        Anex.Domain.SecurityRisk.Low => SecurityRiskLevel.Low,
        Anex.Domain.SecurityRisk.Medium => SecurityRiskLevel.Medium,
        Anex.Domain.SecurityRisk.High => SecurityRiskLevel.High,
        _ => SecurityRiskLevel.Critical
    };

    private static AlertSeverity ToSeverity(Anex.Domain.AlertSeverity severity) => severity switch
    {
        Anex.Domain.AlertSeverity.Info => AlertSeverity.Info,
        Anex.Domain.AlertSeverity.Warning => AlertSeverity.Warning,
        Anex.Domain.AlertSeverity.Critical => AlertSeverity.Critical,
        _ => AlertSeverity.Critical
    };

    private static AlertStatus ToAlertStatus(Anex.Domain.AlertStatus status) => status switch
    {
        Anex.Domain.AlertStatus.Open => AlertStatus.Firing,
        Anex.Domain.AlertStatus.Acknowledged => AlertStatus.Acknowledged,
        Anex.Domain.AlertStatus.Investigating => AlertStatus.Investigating,
        Anex.Domain.AlertStatus.Resolved => AlertStatus.Resolved,
        _ => AlertStatus.Closed
    };

    private static AuditEventCategory ToCategory(string category) => category switch
    {
        "Authentication" => AuditEventCategory.Authentication,
        "Credential" => AuditEventCategory.CredentialRotation,
        "Configuration" => AuditEventCategory.ConfigurationChange,
        "Security" => AuditEventCategory.SecurityEvent,
        _ => AuditEventCategory.ManagementOperation
    };

    private static AuditResult ToResult(string result) => result switch
    {
        "Failure" or "Denied" => AuditResult.Failed,
        "Partial" => AuditResult.Partial,
        _ => AuditResult.Succeeded
    };

    private static string? GuidId(string value) => Guid.TryParse(value, out var id) ? id.ToString() : null;
}

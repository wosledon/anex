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

public interface IAlertService
{
    Task<Result<PagedResponse<AlertRuleView>>> GetRulesAsync(int page, int pageSize);
    Task<Result<AlertRuleView>> CreateRuleAsync(SaveAlertRuleRequest request);
    Task<Result<PagedResponse<AlertEventView>>> GetEventsAsync(string? category, string? status, int page, int pageSize);
    Task<Result<AlertEventView>> GetEventAsync(string id);
    Task<Result<AlertEventView>> AcknowledgeAsync(string id);
    Task<Result<AlertEventView>> AssignAsync(string id, string assignee);
    Task<Result<AlertEventView>> ResolveAsync(string id, string resolution);
    Task<Result<AlertEventView>> CloseAsync(string id);
    Task<Result<AlertEventView>> SuppressAsync(string id, int minutes);
    Task<Result<OperationResponse>> EscalateDueAsync();
    Task<Result<OperationResponse>> EvaluateAsync(string metric, decimal value, string? organizationId);
    Task<Result<string>> ExportEventsAsync();
}

public interface IAlertNotifier
{
    Task NotifyAsync(AlertRuleView rule, AlertEventView alert, CancellationToken cancellationToken = default);
}

public sealed record AlertRuleView(string Id, string Name, AlertCategory Category, string Metric, decimal Threshold,
    int DurationSeconds, AlertSeverity Severity, string? OrganizationId, string? ChannelsJson,
    string? RecipientsJson, int SuppressionSeconds, int EscalationMinutes, bool Enabled);

public sealed record SaveAlertRuleRequest(string Name, AlertCategory Category, string Metric, decimal Threshold,
    int DurationSeconds, AlertSeverity Severity, string? OrganizationId, IReadOnlyCollection<string> Channels,
    IReadOnlyCollection<string> Recipients, int SuppressionSeconds, int EscalationMinutes);

public sealed record AlertEventView(string Id, string RuleId, string Title, AlertCategory Category,
    AlertSeverity Severity, string? OrganizationId, string? SecurityEventId, AlertStatus Status,
    string? AssignedTo, string? Resolution, DateTimeOffset TriggeredAt, int OccurrenceCount,
    int EscalationLevel, bool Suppressed);

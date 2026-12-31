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

// Modified to restrict exported errors to safe codes and preserve source status filters (2026-12-31).

using System.Globalization;
using System.Text;
using Anex.Application.Common;
using Anex.Contracts.Common;
using Anex.Contracts.Telemetry;
using Anex.Core.Primitives;
using Anex.Domain.Telemetry;
using ApplicationException = Anex.Application.Common.ApplicationException;

namespace Anex.Application.Telemetry;

public sealed partial class TelemetryService
{
    public Task<Result<PersonalActivityPage>> GetMyActivityAsync(CallQuery filter, string? eventType = null) =>
        ExecuteAsync(() =>
        {
            var today = new DateTimeOffset(Clock.UtcNow.UtcDateTime.Date, TimeSpan.Zero);
            var todayCalls = MyCalls(new CallQuery(From: today, To: today.AddDays(1)));
            var todayCount = todayCalls.LongCount() + TerminalActivity(today, today.AddDays(1)).LongCount();
            var currency = converter.DefaultCurrency;
            var todayCost = new Money(ReportCost(todayCalls, currency), currency);
            var totals = Activity(filter, eventType, completedOnly: true).CompletedCalls();
            var rate = totals.Completed == 0 ? null : (decimal?)totals.Successful / totals.Completed;
            var records = Activity(filter, eventType).Page(filter.Page, filter.PageSize);
            return Task.FromResult(new PersonalActivityPage(records, todayCount, rate, todayCost));
        });

    public Task<Result<string>> ExportMyActivityAsync(CallQuery filter, string? eventType = null) =>
        ExecuteAsync(() =>
        {
            var csv = new StringBuilder("id,occurredAt,resource,type,result,tokens,cost,currency,durationMilliseconds,traceId,resourceId,version,errorCode\n");
            foreach (var row in Activity(filter, eventType).Export())
            {
                csv.AppendLine(CsvEncoder.Line(row.Id, row.OccurredAt.ToString("O"), row.Resource, row.Type, row.Result,
                    row.Tokens, row.Cost?.Amount.ToString(CultureInfo.InvariantCulture), row.Cost?.Currency,
                    row.DurationMilliseconds, row.TraceId, row.ResourceId, row.Version, row.ErrorCode));
            }
            return Task.FromResult(csv.ToString());
        });

    private IQueryable<UsageEvent> TerminalActivity(DateTimeOffset? from, DateTimeOffset? to)
    {
        var events = UnitOfWork.Repository<UsageEvent>().Query();
        if (Permissions.Current.EmployeeId is not { } employee) return events.Where(_ => false);
        events = events.Where(e => e.EmployeeId == employee &&
            (e.EventType == EventTypes.ToolCompleted || e.EventType == EventTypes.ToolFailed ||
             e.EventType == EventTypes.McpToolCompleted || e.EventType == EventTypes.McpToolFailed));
        if (from is { } start) events = events.Where(e => e.OccurredAt >= start);
        if (to is { } end) events = events.Where(e => e.OccurredAt < end);
        return events;
    }

    private PersonalActivityQuery Activity(CallQuery filter, string? eventType, bool completedOnly = false)
    {
        var type = eventType?.Trim().ToLowerInvariant() switch
        {
            null or "" or "all" => null,
            "model" or "tool" or "mcp" or "approval" => eventType.Trim().ToLowerInvariant(),
            _ => throw new ApplicationException(400, "invalid-event-type", "Choose model, tool, mcp or approval.")
        };
        var calls = MyCalls(completedOnly ? filter with { Status = null, Outcome = null } : filter);
        var events = TerminalActivity(filter.From, filter.To);
        var approvals = UnitOfWork.Repository<ApprovalEvent>().Query();
        approvals = Permissions.Current.EmployeeId is { } employee
            ? approvals.Where(a => a.EmployeeId == employee) : approvals.Where(_ => false);
        if (filter.From is { } from)
        {
            approvals = approvals.Where(a => (a.Status == "requested" ? a.RequestedAt : a.ResolvedAt ?? a.RequestedAt) >= from);
        }
        if (filter.To is { } to)
        {
            approvals = approvals.Where(a => (a.Status == "requested" ? a.RequestedAt : a.ResolvedAt ?? a.RequestedAt) < to);
        }
        if (!string.IsNullOrWhiteSpace(filter.TraceId))
        {
            events = events.Where(e => e.TraceId == filter.TraceId);
            approvals = approvals.Where(a => a.TraceId == filter.TraceId);
        }
        if (type is not (null or "model")) calls = calls.Where(_ => false);
        if (type == "tool") events = events.Where(e => e.EventType == EventTypes.ToolCompleted || e.EventType == EventTypes.ToolFailed);
        if (type == "mcp") events = events.Where(e => e.EventType == EventTypes.McpToolCompleted || e.EventType == EventTypes.McpToolFailed);
        var hasModel = !string.IsNullOrWhiteSpace(filter.Model);
        var includeEvents = type is null or "tool" or "mcp" && !hasModel;
        var includeApprovals = type is null or "approval" && !hasModel;
        if (!includeEvents) events = events.Where(_ => false);
        if (!includeApprovals) approvals = approvals.Where(_ => false);

        var search = string.IsNullOrWhiteSpace(filter.Search) ? null : filter.Search.Trim().ToLowerInvariant();
        if (search is not null && includeApprovals)
        {
            approvals = approvals.Where(a => a.TraceId.ToLower().Contains(search) || a.ToolName.ToLower().Contains(search) ||
                a.SourceApprovalId.ToLower().Contains(search) || (a.McpServer != null && a.McpServer.ToLower().Contains(search)) ||
                (a.McpTool != null && a.McpTool.ToLower().Contains(search)));
        }
        if (completedOnly) return new(calls, events, approvals.Where(_ => false), includeEvents ? search : null);

        static bool? Outcome(string? value) => value?.Trim().ToLowerInvariant() switch
        {
            "success" or "succeeded" => true,
            "failed" or "failure" => false,
            _ => null
        };
        var status = Outcome(filter.Status);
        var outcome = Outcome(filter.Outcome);
        var success = status ?? outcome;
        if (status.HasValue && outcome.HasValue && status != outcome)
        {
            events = events.Where(_ => false);
            approvals = approvals.Where(_ => false);
        }
        else if (success is { } expected)
        {
            events = expected
                ? events.Where(e => e.EventType == EventTypes.ToolCompleted || e.EventType == EventTypes.McpToolCompleted)
                : events.Where(e => e.EventType == EventTypes.ToolFailed || e.EventType == EventTypes.McpToolFailed);
            approvals = expected ? approvals.Where(a => a.Status == "approved")
                : approvals.Where(a => a.Status == "rejected" || a.Status == "expired" || a.Status == "cancelled" || a.Status == "revoked");
        }
        var minimumDuration = filter.Status?.Trim().Equals("slow", StringComparison.OrdinalIgnoreCase) == true ? SlowThresholdMs : 0;
        if (minimumDuration > 0) approvals = approvals.Where(_ => false);
        return new(calls, events, approvals, includeEvents ? search : null, minimumDuration);
    }
}

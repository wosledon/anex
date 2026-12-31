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
// Modified to commit telemetry batches and outbox events atomically (2026-12-25).
// Modified to aggregate costs in the configured base currency with locked historical rates (2026-12-25).
// Modified to persist reservation links for reliable expiry settlement (2026-12-29).
// Modified to page call records in the database before mapping DTOs (2026-12-29).
// Modified to distinguish slow calls from failures and share scoped analytics filters (2026-12-31).
// Modified to honor independent outcomes, date bounds and supplier snapshots (2026-12-31).
// Modified to scope approval audits independently from personal history (2026-12-31).

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Anex.Application.Common;
using Anex.Application.Cost;
using Anex.Application.Resources;
using Anex.Contracts.Common;
using Anex.Contracts.Telemetry;
using Anex.Core.Primitives;
using Anex.Domain;
using Anex.Domain.Iam;
using Anex.Domain.Security;
using Anex.Domain.Telemetry;
using ApplicationException = Anex.Application.Common.ApplicationException;
using EntityStatus = Anex.Domain.EntityStatus;
using ModelCapabilities = Anex.Domain.Catalog.ModelCapabilities;
using ModelDefinition = Anex.Domain.Catalog.ModelDefinition;
using ModelProtocol = Anex.Domain.ModelProtocol;
using TelemetryDomain = Anex.Domain.Telemetry;
using WorkspaceContext = Anex.Domain.Telemetry.WorkspaceContext;
using WorkspaceContextContract = Anex.Contracts.Telemetry.WorkspaceContext;

namespace Anex.Application.Telemetry;

public sealed partial class TelemetryService(IUnitOfWork unitOfWork, IPermissionContextAccessor permissions,
    IAuditWriter auditWriter, IApplicationClock clock, ITraceContextAccessor traceContext,
    IOutboxWriter outbox, IResourceUsageCollector resourceUsage, ICurrencyConverter converter)
    : ApplicationServiceBase(unitOfWork, permissions, auditWriter, clock, traceContext), ITelemetryService
{
    public Task<Result<EventBatchUploadResponse>> UploadEventsAsync(EventBatchUploadRequest request) =>
        ExecuteAsync(async () =>
        {
            var context = Permissions.Current;
            if (!context.Has(Anex.Domain.Permissions.TelemetryWrite))
            {
                throw new UnauthorizedAccessException();
            }

            if (request.Events.Count > 50)
            {
                throw new ApplicationException(400, "batch-too-large", "A maximum of 50 events may be uploaded per batch.");
            }

            var transaction = await UnitOfWork.InTransactionAsync(async () =>
            {
                var results = new List<EventUploadItemResult>();
                foreach (var envelope in request.Events)
                {
                    try
                    {
                        ValidateEnvelope(envelope, context);
                        var existing = UnitOfWork.Repository<UsageEvent>().Query().FirstOrDefault(e => e.EventId == envelope.EventId && e.EmployeeId == context.SubjectId);
                        if (existing is not null)
                        {
                            results.Add(new EventUploadItemResult(envelope.EventId, true, true));
                            continue;
                        }

                        var payloadJson = envelope.Payload.GetRawText();
                        if (Encoding.UTF8.GetByteCount(payloadJson) > 65536)
                        {
                            throw new ApplicationException(400, "event-too-large", "Event payload exceeds 64 KiB.");
                        }

                        var usageEvent = new UsageEvent(Guid.NewGuid(), envelope.EventId, envelope.SchemaVersion, envelope.EventType,
                            envelope.OccurredAt, context.SubjectId, context.OrganizationId ?? Guid.Empty,
                            context.SessionId!.Value, envelope.DeviceId, envelope.TraceId.ToString(), payloadJson, Hash(payloadJson));
                        usageEvent.SetWorkspace(envelope.WorkspaceId, envelope.AgentId);
                        await UnitOfWork.Repository<UsageEvent>().AddAsync(usageEvent);
                        await resourceUsage.CollectAsync(usageEvent, CancellationToken.None);
                        await CaptureApprovalAsync(envelope, context);
                        results.Add(new EventUploadItemResult(envelope.EventId, true, false));
                    }
                    catch (Exception exception) when (exception is ApplicationException or ArgumentException)
                    {
                        results.Add(new EventUploadItemResult(envelope.EventId, false, false,
                            exception is ApplicationException application ? application.Code : "validation-error", exception.Message));
                    }
                }

                await UnitOfWork.SaveChangesAsync();
                await outbox.PublishAsync("telemetry.batch-accepted", new
                {
                    received = results.Count,
                    orgNodeId = context.OrganizationId,
                    employeeId = context.SubjectId
                }, default);
                return Result.Success(new EventBatchUploadResponse(request.Events.Count, results.Count(r => r.Accepted && !r.Duplicate),
                    results.Count(r => r.Duplicate), results.Count(r => !r.Accepted), results, Clock.UtcNow));
            });
            if (transaction.IsFailure)
            {
                throw new ApplicationException(transaction.Error!.Kind == ResultErrorKind.Conflict ? 409 : 500,
                    transaction.Error.Code, transaction.Error.Message);
            }

            return transaction.Value;
        }, Anex.Domain.Permissions.TelemetryWrite);

    public Task<Result<OperationResponse>> HeartbeatAsync(ContextHeartbeatPayload payload) =>
        ExecuteAsync(async () =>
        {
            await UpsertWorkspaceAsync(payload.Workspace, payload.ActiveAgent, Serialize(new
            {
                prompts = payload.ActivePrompts,
                skills = payload.ActiveSkills,
                tools = payload.ActiveTools,
                mcp = payload.ActiveMcpServers
            }));
            await AuditAsync("workspace.heartbeat", "Workspace", payload.Workspace.WorkspaceId,
                Serialize(new { payload.Workspace.WorkspaceId }), category: "Telemetry", organizationId: Permissions.Current.OrganizationId);
            return new OperationResponse(Guid.NewGuid().ToString(), "Accepted");
        }, Anex.Domain.Permissions.WorkspaceReport);

    public Task<Result<OperationResponse>> ContextChangedAsync(ContextChangedPayload payload) =>
        ExecuteAsync(async () =>
        {
            await UpsertWorkspaceAsync(payload.Workspace, payload.Current.ActiveAgent, Serialize(new
            {
                changeType = payload.ChangeType,
                current = payload.Current
            }));
            await AuditAsync("workspace.changed", "Workspace", payload.Workspace.WorkspaceId,
                Serialize(new { payload.ChangeType }), category: "Telemetry", organizationId: Permissions.Current.OrganizationId);
            return new OperationResponse(Guid.NewGuid().ToString(), "Accepted");
        }, Anex.Domain.Permissions.WorkspaceReport);

    private IQueryable<CallRecord> MyCalls(CallQuery filter)
    {
        var context = Permissions.Current;
        IQueryable<CallRecord> query = UnitOfWork.Repository<CallRecord>().Query();
        query = context.WorkloadIdentityId is { } workloadId
            ? query.Where(c => c.WorkloadIdentityId == workloadId)
            : query.Where(c => c.EmployeeId == context.SubjectId);
        if (filter.From > filter.To)
        {
            throw new ApplicationException(400, "invalid-period", "The start must precede the end of the period.");
        }
        if (filter.From is { } from) query = query.Where(c => c.StartedAt >= from);
        if (filter.To is { } to) query = query.Where(c => c.StartedAt < to);
        query = FilterCallStatusAndOutcome(query, filter);
        if (!string.IsNullOrWhiteSpace(filter.Model)) query = query.Where(c => c.ModelCode == filter.Model);
        if (!string.IsNullOrWhiteSpace(filter.TraceId)) query = query.Where(c => c.TraceId == filter.TraceId);
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim().ToLowerInvariant();
            query = query.Where(c => c.ModelCode.ToLower().Contains(term) || c.TraceId.ToLower().Contains(term) ||
                (c.ResourceId != null && c.ResourceId.ToLower().Contains(term)));
        }
        return query;
    }

    public Task<Result<PagedResponse<CallDetail>>> GetMyCallsAsync(CallQuery filter, string? eventType = null) =>
        ExecuteAsync(() =>
        {
            var query = MyCalls(filter);
            if (eventType?.Trim().ToLowerInvariant() is "tool" or "mcp" or "approval") query = query.Where(_ => false);
            return PageAsync(CallRows(OrderCalls(query, filter), employeeView: true), filter.Page, filter.PageSize,
                row => ToCallDetail(row, true));
        });

    private const long SlowThresholdMs = 10_000;

    private static IOrderedQueryable<CallRecord> OrderCalls(IQueryable<CallRecord> calls, CallQuery filter) =>
        string.Equals(filter.Status?.Trim(), "slow", StringComparison.OrdinalIgnoreCase)
            ? calls.OrderByDescending(c => c.DurationMs).ThenByDescending(c => c.Id)
            : calls.OrderByDescending(c => c.StartedAt).ThenByDescending(c => c.Id);

    private static IQueryable<CallRecord> FilterCallStatus(IQueryable<CallRecord> query, string? status) =>
        status?.Trim().ToLowerInvariant() switch
        {
            null or "" => query,
            "success" or "succeeded" => query.Where(c => c.Success),
            "failed" or "failure" => query.Where(c => !c.Success),
            "slow" => query.Where(c => c.DurationMs >= SlowThresholdMs),
            _ => throw new ApplicationException(400, "invalid-call-status", "Choose success, failed or slow.")
        };

    private static IQueryable<CallRecord> FilterCallStatusAndOutcome(IQueryable<CallRecord> query, CallQuery filter)
    {
        query = FilterCallStatus(query, filter.Status);
        return filter.Outcome is { } outcome
            ? outcome.Trim().ToLowerInvariant() switch
            {
                "success" or "succeeded" => query.Where(c => c.Success),
                "failed" or "failure" => query.Where(c => !c.Success),
                _ => throw new ApplicationException(400, "invalid-call-outcome", "Choose success or failed.")
            }
            : query;
    }

    private IQueryable<CallRecord> FilteredCalls(CallQuery filter)
    {
        if (filter.From > filter.To)
        {
            throw new ApplicationException(400, "invalid-period", "The start must precede the end of the period.");
        }

        var query = ScopedCalls(filter.From ?? DateTimeOffset.MinValue, filter.To ?? DateTimeOffset.MaxValue, filter.OrganizationId);
        query = FilterCallStatusAndOutcome(query, filter);
        if (!string.IsNullOrWhiteSpace(filter.Model)) query = query.Where(c => c.ModelCode == filter.Model);
        if (!string.IsNullOrWhiteSpace(filter.SupplierId))
        {
            var supplierId = ParseId(filter.SupplierId);
            query = query.Where(c => c.SupplierId == supplierId);
        }
        if (!string.IsNullOrWhiteSpace(filter.TraceId)) query = query.Where(c => c.TraceId == filter.TraceId);
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim().ToLowerInvariant();
            query = query.Where(c => c.TraceId.ToLower().Contains(term) || c.ModelCode.ToLower().Contains(term) ||
                (c.SupplierName != null && c.SupplierName.ToLower().Contains(term)) ||
                (c.EmployeeId.HasValue && UnitOfWork.Repository<User>().Query().Any(u =>
                    u.Id == c.EmployeeId && u.DisplayName.ToLower().Contains(term))) ||
                UnitOfWork.Repository<Organization>().Query().Any(o =>
                    o.Id == c.OrganizationId && o.Name.ToLower().Contains(term)) ||
                (c.SupplierId.HasValue && UnitOfWork.Repository<Anex.Domain.Catalog.Supplier>().Query().Any(s =>
                    s.Id == c.SupplierId && s.Name.ToLower().Contains(term))));
        }
        return query;
    }

    public Task<Result<PagedResponse<CallDetail>>> GetCallsAsync(CallQuery filter) =>
        ExecuteAsync(() =>
        {
            var calls = OrderCalls(FilteredCalls(filter), filter);
            return PageAsync(CallRows(calls, employeeView: false), filter.Page, filter.PageSize, row => ToCallDetail(row, false));
        }, Anex.Domain.Permissions.CallRead);

    public Task<Result<CallAnalyticsSummary>> GetAnalyticsAsync(CallQuery filter) =>
        ExecuteAsync(async () =>
        {
            var calls = FilteredCalls(filter);
            var totals = calls.GroupBy(_ => 1).Select(group => new
            {
                Count = group.LongCount(),
                Success = group.LongCount(c => c.Success),
                Input = group.Sum(c => c.InputTokens),
                Output = group.Sum(c => c.OutputTokens),
                Cached = group.Sum(c => c.CachedInputTokens),
                Timeouts = group.LongCount(c => c.TimedOut),
                Slow = group.LongCount(c => c.DurationMs >= SlowThresholdMs)
            }).SingleOrDefault();
            var count = totals?.Count ?? 0;
            var success = totals?.Success ?? 0;
            var durations = calls.OrderBy(c => c.DurationMs).Select(c => (decimal)c.DurationMs);
            var reportCurrency = converter.DefaultCurrency;
            var cost = ReportCost(calls, reportCurrency);
            return await Task.FromResult(new CallAnalyticsSummary(count, success, count - success, count == 0 ? 0 : (decimal)success / count,
                totals?.Input ?? 0, totals?.Output ?? 0, totals?.Cached ?? 0, new Money(cost, reportCurrency),
                count == 0 ? 0 : durations.Average(), Percentile(durations, count, 0.50m), Percentile(durations, count, 0.95m),
                Percentile(durations, count, 0.99m), totals?.Timeouts ?? 0, count == 0 ? 0 : (decimal)(totals?.Slow ?? 0) / count,
                totals?.Slow ?? 0));
        }, Anex.Domain.Permissions.CallRead);

    public Task<Result<PagedResponse<ModelUsageSummary>>> GetModelUsageAsync(CallQuery filter) =>
        ExecuteAsync(async () =>
        {
            var calls = FilteredCalls(filter);
            var models = calls.GroupBy(c => c.ModelCode).Select(group => new
            {
                Model = group.Key,
                Count = group.LongCount(),
                Callers = group.Select(c => c.EmployeeId ?? c.WorkloadIdentityId).Distinct().LongCount(),
                Success = group.LongCount(c => c.Success),
                Average = (decimal)group.Average(c => c.DurationMs)
            }).OrderByDescending(m => m.Count).ThenBy(m => m.Model);
            var page = await PageAsync(models, filter.Page, filter.PageSize);
            var codes = page.Items.Select(m => m.Model).ToArray();
            var ids = UnitOfWork.Repository<ModelDefinition>().Query().Where(m => codes.Contains(m.Code))
                .Select(m => new { m.Id, m.Code }).ToArray().ToLookup(m => m.Code, m => m.Id.ToString());
            var reportCurrency = converter.DefaultCurrency;
            var pageCalls = calls.Where(c => codes.Contains(c.ModelCode));
            var costs = pageCalls.Where(c => c.BaseCurrency == reportCurrency).GroupBy(c => c.ModelCode)
                .Select(g => new { Model = g.Key, Cost = g.Sum(c => c.NormalizedCost) }).ToDictionary(g => g.Model, g => g.Cost);
            foreach (var call in HistoricalCosts(pageCalls, reportCurrency).ToArray())
            {
                costs[call.Model] = costs.GetValueOrDefault(call.Model) + CallCost(call, reportCurrency);
            }
            return new PagedResponse<ModelUsageSummary>(page.Items.Select(m => new ModelUsageSummary(
                ids[m.Model].Count() == 1 ? ids[m.Model].Single() : m.Model, m.Model, m.Count, m.Callers,
                (decimal)m.Success / m.Count, m.Average, new Money(costs.GetValueOrDefault(m.Model), reportCurrency)))
                .ToArray(), page.Page, page.PageSize, page.TotalCount);
        }, Anex.Domain.Permissions.CallRead);

    public Task<Result<PagedResponse<FailureAnalysisSummary>>> GetFailuresAsync(DateTimeOffset? from, DateTimeOffset? to, int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.CallRead);
            var failures = ScopedCalls(from ?? Clock.UtcNow.AddDays(-7), to ?? Clock.UtcNow, null).Where(c => !c.Success).ToArray()
                .GroupBy(c => c.ErrorCode ?? "unknown").Select(g => new FailureAnalysisSummary(g.Key,
                    g.Select(c => c.ErrorCategory).FirstOrDefault(), g.LongCount(), g.Select(c => c.ModelCode).Distinct().Count(),
                    g.Select(c => c.OrganizationId).Distinct().Count(), g.Any(c => c.StatusCode is 429 or >= 500))).AsQueryable();
            return PageAsync(failures.OrderByDescending(f => f.Count), page, pageSize);
        }, Anex.Domain.Permissions.CallRead);

    public Task<Result<PagedResponse<CallDetail>>> GetSlowCallsAsync(CallQuery filter) =>
        GetCallsAsync(filter with { Status = "slow" });

    public Task<Result<CallDetail>> GetCallAsync(string traceId) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.CallRead);
            var calls = ScopedCalls(DateTimeOffset.MinValue, DateTimeOffset.MaxValue, null).Where(c => c.TraceId == traceId);
            var call = CallRows(calls, employeeView: false).SingleOrDefault() ?? throw new KeyNotFoundException();
            return Task.FromResult(ToCallDetail(call, false));
        }, Anex.Domain.Permissions.CallRead);

    public Task<Result<PagedResponse<ApprovalEventSummary>>> GetMyApprovalEventsAsync(string? status, string? traceId, int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            var query = UnitOfWork.Repository<ApprovalEvent>().Query();
            query = Permissions.Current.EmployeeId is { } employee
                ? query.Where(e => e.EmployeeId == employee) : query.Where(_ => false);
            return ApprovalPageAsync(query, status, traceId, page, pageSize);
        });

    public Task<Result<PagedResponse<ApprovalEventSummary>>> GetApprovalEventsAsync(string? status, string? traceId, int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            var context = Permissions.Current;
            if (context.WorkloadIdentityId is not null) throw new UnauthorizedAccessException();
            var query = UnitOfWork.Repository<ApprovalEvent>().Query();
            if (!context.IsPlatformAdmin) query = query.Where(e => context.OrganizationScope.Contains(e.OrganizationId));
            return ApprovalPageAsync(query, status, traceId, page, pageSize, includeEmployeeNames: true);
        }, Anex.Domain.Permissions.AuditRead);

    private Task<PagedResponse<ApprovalEventSummary>> ApprovalPageAsync(IQueryable<ApprovalEvent> query,
        string? status, string? traceId, int page, int pageSize, bool includeEmployeeNames = false)
    {
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(e => e.Status == status);
        if (!string.IsNullOrWhiteSpace(traceId)) query = query.Where(e => e.TraceId == traceId);
        var ordered = query.OrderByDescending(e => e.RequestedAt).ThenByDescending(e => e.Id);
        if (!includeEmployeeNames) return PageAsync(ordered, page, pageSize, row => ToApprovalSummary(row));
        var users = UnitOfWork.Repository<User>().Query();
        var rows = ordered.Select(e => new
        {
            Event = e,
            EmployeeName = users.Where(u => u.Id == e.EmployeeId).Select(u => u.DisplayName).FirstOrDefault()
        });
        return PageAsync(rows, page, pageSize, row => ToApprovalSummary(row.Event, row.EmployeeName));
    }

    public Task<Result<PagedResponse<ResourceUsageRecord>>> GetResourceUsageAsync(string? resourceId, int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            var context = Permissions.Current;
            IQueryable<UsageEvent> query = UnitOfWork.Repository<UsageEvent>().Query();
            if (!context.IsPlatformAdmin)
            {
                query = query.Where(e => e.EmployeeId == context.SubjectId || context.OrganizationScope.Contains(e.OrganizationId));
            }

            if (!string.IsNullOrWhiteSpace(resourceId))
            {
                query = query.Where(e => e.PayloadJson.Contains(resourceId));
            }

            return PageAsync(query.OrderByDescending(e => e.OccurredAt).ToArray().Select(e =>
            {
                using var document = System.Text.Json.JsonDocument.Parse(e.PayloadJson);
                var id = document.RootElement.TryGetProperty("resource_id", out var resource) ? resource.GetString() : null;
                var version = document.RootElement.TryGetProperty("version", out var v) ? v.GetString() : null;
                return new ResourceUsageRecord(e.Id.ToString(), e.TraceId, e.OccurredAt, e.EmployeeId.ToString(),
                    e.OrganizationId.ToString(), e.WorkspaceId, e.AgentId,
                    new ResourceUsageReference(id ?? e.EventType, version ?? "1", e.EventType, e.PayloadHash),
                    e.EventType.Contains("failed", StringComparison.OrdinalIgnoreCase) ? CallStatus.Failed : CallStatus.Succeeded,
                    0, null, null, null);
            }).AsQueryable(), page, pageSize);
        });

    public Task<Result<string>> ExportMyCallsAsync(CallQuery filter) =>
        ExecuteAsync(() => Task.FromResult(ExportCsv(MyCalls(filter), filter)));

    public Task<Result<string>> ExportCallsAsync(CallQuery filter) =>
        ExecuteAsync(() =>
        {
            var calls = FilteredCalls(filter);
            return Task.FromResult(ExportCsv(calls, filter));
        }, Anex.Domain.Permissions.CallRead);

    private static string ExportCsv(IQueryable<CallRecord> calls, CallQuery filter)
    {
        var rows = OrderCalls(calls, filter).Select(c => new
        {
            c.TraceId,
            c.StartedAt,
            c.ModelCode,
            c.Protocol,
            c.Success,
            c.DurationMs,
            c.InputTokens,
            c.OutputTokens,
            Cost = c.SupplierReportedCost ?? c.EstimatedCost,
            c.Currency
        });
        var csv = new StringBuilder("traceId,occurredAt,model,protocol,status,durationMs,inputTokens,outputTokens,cost,currency\n");
        foreach (var call in rows)
        {
            csv.AppendLine(Anex.Application.Common.CsvEncoder.Line(call.TraceId, call.StartedAt.ToString("O"), call.ModelCode, call.Protocol,
                call.Success ? "success" : "failure", call.DurationMs, call.InputTokens, call.OutputTokens,
                call.Cost, call.Currency));
        }

        return csv.ToString();
    }

    public Task<Result<CallDetail>> RecordCallAsync(CallRecordInput input) =>
        ExecuteAsync(async () =>
        {
            if (input.ReservationId is { } reservationId)
            {
                var existing = UnitOfWork.Repository<CallRecord>().Query()
                    .FirstOrDefault(item => item.ReservationId == reservationId);
                if (existing is not null)
                {
                    return ToCallDetail(new CallRow(existing, null, null, null), false);
                }
            }

            var call = new CallRecord(Guid.NewGuid(), input.TraceId, input.Protocol, input.ModelCode,
                input.StatusCode, input.StartedAt ?? Clock.UtcNow.AddMilliseconds(-input.DurationMs), Clock.UtcNow);
            call.SetIdentity(input.EmployeeId, input.WorkloadIdentityId, input.SessionId, input.OrganizationId);
            call.SetDevice(Permissions.Current.DeviceId);
            call.SetReservation(input.ReservationId);
            call.SetRoute(input.SupplierId ?? Guid.Empty, input.SupplierName, input.UpstreamModelId, input.RouteDecisionJson);
            call.RecordUsage(input.InputTokens, input.OutputTokens, input.CachedInputTokens, input.ReasoningTokens,
                input.EstimatedCost, input.Currency, input.SupplierReportedCost, input.ExchangeRate,
                input.BaseCurrency, input.CachedSavings);
            call.SetLatency(input.FirstTokenLatencyMs, input.DurationMs);
            call.SetFailure(input.ErrorCode ?? "none", input.ErrorCategory ?? "none", input.RetryCount, input.FailoverCount,
                input.TimedOut, input.Cancelled);
            var result = await UnitOfWork.InTransactionAsync(async () =>
            {
                await UnitOfWork.Repository<CallRecord>().AddAsync(call);
                await UnitOfWork.SaveChangesAsync();
                await outbox.PublishAsync("model.completed", new
                {
                    input.TraceId,
                    input.ModelCode,
                    call.Success,
                    call.EstimatedCost,
                    orgNodeId = input.OrganizationId,
                    employeeId = input.EmployeeId,
                    workloadIdentityId = input.WorkloadIdentityId
                });
                return Result.Success(ToCallDetail(new CallRow(call, null, null, null), false));
            });
            if (result.IsFailure)
            {
                var status = result.Error!.Kind switch
                {
                    ResultErrorKind.Validation => 400,
                    ResultErrorKind.Unauthorized => 401,
                    ResultErrorKind.Forbidden => 403,
                    ResultErrorKind.NotFound => 404,
                    ResultErrorKind.Conflict => 409,
                    ResultErrorKind.Unavailable => 503,
                    _ => 500
                };
                throw new ApplicationException(status, result.Error.Code, result.Error.Message);
            }

            return result.Value;
        });

    public Task<Result<WorkspaceContextContract?>> GetWorkspaceAsync()
    {
        var workspace = UnitOfWork.Repository<WorkspaceContext>().Query()
            .Where(w => w.EmployeeId == Permissions.Current.SubjectId).OrderByDescending(w => w.LastSeenAt).FirstOrDefault();
        return Task.FromResult(Result.Success(workspace is null ? null : new WorkspaceContextContract(workspace.WorkspaceId,
            workspace.DisplayName, workspace.ProjectCode, null, workspace.RepoRemoteHash, workspace.LocalPathHash,
            workspace.OrganizationId.ToString(), Permissions.Current.DeviceId ?? "web", workspace.StartedAt, workspace.LastSeenAt)));
    }

    private async Task UpsertWorkspaceAsync(WorkspaceContextContract workspace, ActiveResourceSummary? agent, string resourcesJson)
    {
        var context = Permissions.Current;
        var existing = UnitOfWork.Repository<WorkspaceContext>().Query()
            .FirstOrDefault(w => w.EmployeeId == context.SubjectId && w.WorkspaceId == workspace.WorkspaceId);
        if (existing is null)
        {
            existing = new WorkspaceContext(Guid.NewGuid(), context.SubjectId, context.OrganizationId ?? Guid.Empty,
                workspace.WorkspaceId, workspace.WorkspaceName ?? workspace.WorkspaceId, workspace.ProjectCode,
                workspace.RepoRemoteHash, workspace.LocalPathHash, Clock.UtcNow);
            await UnitOfWork.Repository<WorkspaceContext>().AddAsync(existing);
        }

        existing.Heartbeat(Clock.UtcNow, agent?.ResourceId, resourcesJson);
        await UnitOfWork.SaveChangesAsync();
    }

    private async Task CaptureApprovalAsync(EventEnvelope envelope, PermissionContext context)
    {
        if (envelope.EventType is not (EventTypes.ToolApprovalRequested or EventTypes.ToolApprovalResolved))
        {
            return;
        }

        var root = envelope.Payload;
        string Read(string key) => root.TryGetProperty(key, out var value) ? value.ToString() : string.Empty;
        var existing = UnitOfWork.Repository<ApprovalEvent>().Query().FirstOrDefault(e => e.EventId == envelope.EventId);
        if (existing is not null)
        {
            return;
        }

        var approval = new ApprovalEvent(Guid.NewGuid(), envelope.EventId, Read("source_approval_id"), context.SubjectId,
            context.OrganizationId ?? Guid.Empty, context.SessionId!.Value, envelope.TraceId.ToString(), Read("tool_name"),
            Read("status"), DateTimeOffset.TryParse(Read("requested_at"), out var requested) ? requested : envelope.OccurredAt,
            Read("source_system"), Read("signature_or_hash"));
        approval.Resolve(Read("status"), Nullable(Read("approver_id")), Nullable(Read("reason")),
            DateTimeOffset.TryParse(Read("resolved_at"), out var resolved) ? resolved : Clock.UtcNow);
        approval.AttachMetadata(Nullable(Read("mcp_server")), Nullable(Read("mcp_tool")), Read("risk_level"),
            Nullable(Read("parameter_summary")), Nullable(Read("source_policy_id")), Nullable(Read("source_policy_version")));
        await UnitOfWork.Repository<ApprovalEvent>().AddAsync(approval);
        await outbox.PublishAsync("tool.approval-recorded", new
        {
            approval.EventId,
            approval.SourceApprovalId,
            approval.Status,
            orgNodeId = approval.OrganizationId,
            employeeId = approval.EmployeeId
        });
    }

    private static void ValidateEnvelope(EventEnvelope envelope, PermissionContext context)
    {
        if (!UsageEvent.IsKnownType(envelope.EventType))
        {
            throw new ApplicationException(400, "unsupported-event", "The event type is not supported.");
        }

        if (!Guid.TryParse(envelope.EmployeeId, out var employeeId) || employeeId != context.SubjectId ||
            !Guid.TryParse(envelope.SessionId, out var sessionId) || sessionId != context.SessionId ||
            !Guid.TryParse(envelope.OrgNodeId, out var orgId) || orgId != context.OrganizationId)
        {
            throw new ApplicationException(403, "identity-mismatch", "Event identity must match the authenticated employee, organization, and session.");
        }

        if (envelope.SchemaVersion <= 0 || envelope.OccurredAt > DateTimeOffset.UtcNow.AddMinutes(5))
        {
            throw new ApplicationException(400, "invalid-envelope", "The event version or timestamp is invalid.");
        }

        if (envelope.DeviceId != context.SessionId?.ToString() && !string.IsNullOrWhiteSpace(envelope.DeviceId))
        {
            // Device identifiers are validated against the bound session by the gateway accessor.
        }
    }

    private IQueryable<CallRecord> ScopedCalls(DateTimeOffset from, DateTimeOffset to, string? organizationId)
    {
        var context = Permissions.Current;
        IQueryable<CallRecord> query = UnitOfWork.Repository<CallRecord>().Query()
            .Where(c => c.StartedAt >= from && c.StartedAt < to);
        if (context.WorkloadIdentityId is { } workload)
        {
            query = query.Where(c => c.WorkloadIdentityId == workload);
        }
        else if (!context.IsPlatformAdmin)
        {
            var ids = VisibleOrganizationIdsAsync().GetAwaiter().GetResult();
            query = query.Where(c => ids.Contains(c.OrganizationId) || c.EmployeeId == context.SubjectId);
        }

        if (!string.IsNullOrWhiteSpace(organizationId))
        {
            var orgId = ParseId(organizationId);
            context.RequireOrganization(orgId);
            query = query.Where(c => c.OrganizationId == orgId);
        }

        if (context.Roles?.Contains("SecurityAuditor") == true && !context.IsPlatformAdmin &&
            context.Roles?.Contains("OrganizationAdmin") != true)
        {
            var securityTraces = UnitOfWork.Repository<SecurityEvent>().Query()
                .Where(e => context.OrganizationScope.Contains(e.OrganizationId)).Select(e => e.TraceId).ToArray();
            query = query.Where(c => securityTraces.Contains(c.TraceId));
        }

        return query;
    }

    private async Task<HashSet<Guid>> VisibleOrganizationIdsAsync()
    {
        if (Permissions.Current.IsPlatformAdmin)
        {
            return UnitOfWork.Repository<Organization>().Query().Select(o => o.Id).ToHashSet();
        }

        var all = UnitOfWork.Repository<Organization>().Query().ToArray();
        var result = new HashSet<Guid>();
        foreach (var root in Permissions.Current.OrganizationScope)
        {
            result.Add(root);
            var changed = true;
            while (changed)
            {
                changed = false;
                foreach (var organization in all.Where(o => o.ParentId is { } parent && result.Contains(parent)))
                {
                    changed |= result.Add(organization.Id);
                }
            }
        }

        await Task.CompletedTask;
        return result;
    }

    private static IQueryable<CallAmount> HistoricalCosts(IQueryable<CallRecord> calls, string currency) =>
        calls.Where(c => c.BaseCurrency != currency).Select(c => new CallAmount(c.ModelCode, c.NormalizedCost, c.BaseCurrency, c.StartedAt));

    private decimal ReportCost(IQueryable<CallRecord> calls, string currency)
    {
        var current = calls.Where(c => c.BaseCurrency == currency).Sum(c => (decimal?)c.NormalizedCost) ?? 0m;
        var previous = HistoricalCosts(calls, currency).ToArray();
        return previous.Aggregate(current, (total, call) => total + CallCost(call, currency));
    }

    private sealed record CallAmount(string Model, decimal Amount, string BaseCurrency, DateTimeOffset StartedAt);

    private decimal CallCost(CallAmount call, string targetCurrency) =>
        converter.Convert(call.Amount, call.BaseCurrency, targetCurrency, call.StartedAt)
              ?? throw new ApplicationException(409, "exchange-rate-missing",
                  $"No exchange rate from {call.BaseCurrency} to {targetCurrency} is effective at {call.StartedAt:O}.");

    private sealed record CallRow(CallRecord Call, string? EmployeeName, string? OrganizationName, string? SupplierName);

    private IQueryable<CallRow> CallRows(IQueryable<CallRecord> calls, bool employeeView)
    {
        var users = UnitOfWork.Repository<User>().Query();
        var organizations = UnitOfWork.Repository<Organization>().Query();
        return calls.Select(call => new CallRow(call,
            users.Where(user => user.Id == call.EmployeeId).Select(user => user.DisplayName).FirstOrDefault(),
            organizations.Where(org => org.Id == call.OrganizationId).Select(org => org.Name).FirstOrDefault(),
            employeeView || call.SupplierId == Guid.Empty ? null : call.SupplierName));
    }

    private static CallDetail ToCallDetail(CallRow row, bool employeeView)
    {
        var call = row.Call;
        return new(call.Id.ToString(), call.TraceId, call.StartedAt, call.EmployeeId is null ? CallerType.Workload : CallerType.Employee,
            call.EmployeeId?.ToString(), call.WorkloadIdentityId?.ToString(), call.OrganizationId.ToString(), call.SessionId?.ToString(),
            call.DeviceId, call.WorkspaceId, call.AgentId, call.ModelCode,
            employeeView ? call.ModelCode : call.UpstreamModelId, employeeView ? Guid.Empty.ToString() : call.SupplierId?.ToString() ?? string.Empty,
            call.Protocol.ToString(), call.Success ? CallStatus.Succeeded : call.Cancelled ? CallStatus.Cancelled : call.TimedOut ? CallStatus.TimedOut : CallStatus.Failed,
            call.StatusCode, call.DurationMs, call.FirstTokenLatencyMs, call.RetryCount, call.FailoverCount,
            new TokenUsage(call.InputTokens, call.OutputTokens, call.InputTokens + call.OutputTokens, call.CachedInputTokens, 0, call.ReasoningTokens),
            new Money(call.SupplierReportedCost ?? call.EstimatedCost, call.Currency), employeeView ? null : ToRouteDecision(call.RouteDecisionJson, call.TraceId),
            call.ResourceId is null ? [] : [new ResourceUsageReference(call.ResourceId, call.ResourceVersion ?? "", "model", null)],
            call.Success ? null : new CallError(call.ErrorCode ?? "upstream-error", "The model invocation failed.", call.ErrorCategory,
                call.StatusCode is 429 or >= 500, call.StatusCode), row.EmployeeName, row.OrganizationName, row.SupplierName);
    }

    private static Anex.Contracts.Routing.RouteDecisionTrace? ToRouteDecision(string? json, string traceId)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var path = root.TryGetProperty("path", out var pathElement) && pathElement.ValueKind == JsonValueKind.Array
                ? pathElement.EnumerateArray().Select(item => item.GetString() ?? string.Empty).ToArray() : [];
            var selected = root.TryGetProperty("selectedUpstreamId", out var selectedElement) ? selectedElement.GetString() : null;
            var modelId = string.Empty;
            var supplierId = string.Empty;
            if (root.TryGetProperty("candidates", out var candidates) && candidates.ValueKind == JsonValueKind.Array)
            {
                foreach (var candidate in candidates.EnumerateArray())
                {
                    var upstream = candidate.TryGetProperty("UpstreamId", out var upper) ? upper.GetString()
                        : candidate.TryGetProperty("upstreamId", out var lower) ? lower.GetString() : null;
                    if (upstream != selected) continue;
                    modelId = candidate.TryGetProperty("ModelId", out var upperModel) ? upperModel.GetString() ?? string.Empty
                        : candidate.TryGetProperty("modelId", out var lowerModel) ? lowerModel.GetString() ?? string.Empty : string.Empty;
                    supplierId = candidate.TryGetProperty("SupplierId", out var upperSupplier) ? upperSupplier.GetString() ?? string.Empty
                        : candidate.TryGetProperty("supplierId", out var lowerSupplier) ? lowerSupplier.GetString() ?? string.Empty : string.Empty;
                    break;
                }
            }

            var explanation = root.TryGetProperty("explanation", out var explanationElement) ? explanationElement.GetString() ?? string.Empty : string.Empty;
            return new Anex.Contracts.Routing.RouteDecisionTrace(traceId, string.Empty, 0, path, [], modelId, supplierId,
                0, 0, explanation);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static ApprovalEventSummary ToApprovalSummary(ApprovalEvent approval, string? employeeName = null) =>
        new(approval.EventId, approval.SourceApprovalId, approval.TraceId, approval.EmployeeId.ToString(), approval.OrganizationId.ToString(),
            approval.ToolName, approval.McpServer, approval.McpTool, approval.RiskLevel, approval.Status, approval.ApproverId,
            approval.Reason, approval.RequestedAt, approval.ResolvedAt, approval.SourceSystem, approval.SignatureOrHash,
            approval.SourcePolicyId, approval.SourcePolicyVersion, employeeName);

    private static decimal Percentile(IQueryable<decimal> orderedDurations, long count, decimal percentile)
    {
        var index = checked((int)Math.Ceiling(percentile * count) - 1);
        return index < 0 ? 0 : orderedDurations.Skip(index).FirstOrDefault();
    }

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private static string? Nullable(string value) => string.IsNullOrWhiteSpace(value) ? null : value;
}

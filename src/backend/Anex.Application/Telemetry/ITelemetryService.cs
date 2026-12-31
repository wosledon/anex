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
// Modified to associate call records with usage reservations (2026-12-29).
// Modified to apply common filters to call records and analysis (2026-12-31).
// Modified to expose personal activity records and filtered exports (2026-12-31).
// Modified to distinguish personal approval history from scoped audit queries (2026-12-31).

using Anex.Contracts.Common;
using Anex.Contracts.Telemetry;
using Anex.Core.Primitives;
using Anex.Domain;
using ApplicationException = Anex.Application.Common.ApplicationException;
using EntityStatus = Anex.Domain.EntityStatus;
using ModelCapabilities = Anex.Domain.Catalog.ModelCapabilities;
using ModelProtocol = Anex.Domain.ModelProtocol;

namespace Anex.Application.Telemetry;

public interface ITelemetryService
{
    Task<Result<EventBatchUploadResponse>> UploadEventsAsync(EventBatchUploadRequest request);
    Task<Result<OperationResponse>> HeartbeatAsync(ContextHeartbeatPayload payload);
    Task<Result<OperationResponse>> ContextChangedAsync(ContextChangedPayload payload);
    Task<Result<PagedResponse<CallDetail>>> GetMyCallsAsync(CallQuery filter, string? eventType = null);
    Task<Result<PersonalActivityPage>> GetMyActivityAsync(CallQuery filter, string? eventType = null);
    Task<Result<PagedResponse<CallDetail>>> GetCallsAsync(CallQuery filter);
    Task<Result<CallAnalyticsSummary>> GetAnalyticsAsync(CallQuery filter);
    Task<Result<PagedResponse<ModelUsageSummary>>> GetModelUsageAsync(CallQuery filter);
    Task<Result<PagedResponse<FailureAnalysisSummary>>> GetFailuresAsync(DateTimeOffset? from, DateTimeOffset? to, int page, int pageSize);
    Task<Result<PagedResponse<CallDetail>>> GetSlowCallsAsync(CallQuery filter);
    Task<Result<CallDetail>> GetCallAsync(string traceId);
    Task<Result<PagedResponse<ApprovalEventSummary>>> GetMyApprovalEventsAsync(string? status, string? traceId, int page, int pageSize);
    Task<Result<PagedResponse<ApprovalEventSummary>>> GetApprovalEventsAsync(string? status, string? traceId, int page, int pageSize);
    Task<Result<PagedResponse<ResourceUsageRecord>>> GetResourceUsageAsync(string? resourceId, int page, int pageSize);
    Task<Result<string>> ExportCallsAsync(CallQuery filter);
    Task<Result<string>> ExportMyCallsAsync(CallQuery filter);
    Task<Result<string>> ExportMyActivityAsync(CallQuery filter, string? eventType = null);
    Task<Result<CallDetail>> RecordCallAsync(CallRecordInput input);
    Task<Result<Anex.Contracts.Telemetry.WorkspaceContext?>> GetWorkspaceAsync();
}

public sealed record CallRecordInput(
    string TraceId,
    ModelProtocol Protocol,
    string ModelCode,
    string UpstreamModelId,
    Guid? EmployeeId,
    Guid? WorkloadIdentityId,
    Guid? SessionId,
    Guid OrganizationId,
    Guid? SupplierId,
    string SupplierName,
    string RouteDecisionJson,
    int StatusCode,
    bool Success,
    long InputTokens,
    long OutputTokens,
    long CachedInputTokens,
    long ReasoningTokens,
    decimal EstimatedCost,
    string Currency,
    decimal? SupplierReportedCost,
    long FirstTokenLatencyMs,
    long DurationMs,
    int RetryCount,
    int FailoverCount,
    bool TimedOut,
    bool Cancelled,
    string? ErrorCode,
    string? ErrorCategory,
    string? WorkspaceId,
    string? AgentId,
    string? ResourceId,
    string? ResourceVersion,
    string? IdempotencyKeyHash,
    decimal ExchangeRate = 1m,
    string? BaseCurrency = null,
    decimal CachedSavings = 0,
    Guid? ReservationId = null,
    DateTimeOffset? StartedAt = null);

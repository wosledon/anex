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
// Modified to expose atomic usage reservations and settlement (2026-12-25).
// Modified to expose durable pending settlement recovery (2026-12-29).
// Modified to accept an explicit model identity for quota evaluation (2026-12-29).

using Anex.Application.Telemetry;
using Anex.Contracts.Common;
using Anex.Contracts.Cost;
using Anex.Core.Primitives;
using ApplicationException = Anex.Application.Common.ApplicationException;
using EntityStatus = Anex.Domain.EntityStatus;
using ModelCapabilities = Anex.Domain.Catalog.ModelCapabilities;
using ModelProtocol = Anex.Domain.ModelProtocol;

namespace Anex.Application.Cost;

public interface ICostService
{
    Task<Result<CostSummary>> GetCostSummaryAsync(DateTimeOffset? from, DateTimeOffset? to, string? organizationId);
    Task<Result<PagedResponse<CostTrendPoint>>> GetCostTrendAsync(DateTimeOffset? from, DateTimeOffset? to, string granularity, int page, int pageSize);
    Task<Result<PagedResponse<ModelCostSummary>>> GetModelCostsAsync(DateTimeOffset? from, DateTimeOffset? to, int page, int pageSize);
    Task<Result<PagedResponse<OrganizationBudget>>> GetBudgetsAsync(int page, int pageSize);
    Task<Result<OrganizationBudget>> CreateBudgetAsync(CreateBudgetRequest request);
    Task<Result<OrganizationBudget>> UpdateBudgetAsync(string id, UpdateBudgetRequest request);
    Task<Result<PagedResponse<QuotaDefinition>>> GetQuotasAsync(int page, int pageSize);
    Task<Result<QuotaDefinition>> CreateQuotaAsync(CreateQuotaRequest request);
    Task<Result<QuotaDefinition>> UpdateQuotaAsync(string id, UpdateQuotaRequest request);
    Task<Result<PagedResponse<QuotaUsage>>> GetQuotaUsageAsync(int page, int pageSize);
    Task<Result<PagedResponse<QuotaUsage>>> GetMyQuotaUsageAsync();
    Task<Result<PagedResponse<RateLimitRule>>> GetRateLimitsAsync(int page, int pageSize);
    Task<Result<RateLimitRule>> CreateRateLimitAsync(CreateRateLimitRuleRequest request);
    Task<Result<PagedResponse<CostAllocation>>> GetAllocationsAsync(DateTimeOffset? from, DateTimeOffset? to, int page, int pageSize);
    Task<Result<CurrencyRate>> CreateCurrencyRateAsync(CurrencyRate request);
    Task<Result<CostEstimate>> EstimateAsync(string modelId, long inputTokens, long outputTokens, long cachedInputTokens);
    Task<Result<UsageCheckResult>> CheckUsageAsync(string modelCode, long inputTokens, long outputTokens, decimal estimatedCost,
        string estimatedCurrency = "CNY", Guid? modelId = null);
    Task<Result<UsageReservationLease>> ReserveUsageAsync(string modelCode, long inputTokens, long outputTokens,
        decimal estimatedCost, string estimatedCurrency, DateTimeOffset expiresAt, CancellationToken cancellationToken = default,
        Guid? modelId = null);
    Task<Result> MarkUsageSettlementPendingAsync(Guid reservationId, CallRecordInput call, UsageSettlement settlement,
        CancellationToken cancellationToken = default, DateTimeOffset? expiresAt = null);
    Task<Result> SettleUsageAsync(Guid reservationId, UsageSettlement settlement, CancellationToken cancellationToken = default);
    Task<Result> ReleaseUsageAsync(Guid reservationId, CancellationToken cancellationToken = default);
    Task<Result<int>> ReleaseExpiredReservationsAsync(CancellationToken cancellationToken = default);
    Task<Result<PagedResponse<OrganizationBudget>>> GetMyBudgetsAsync();
    Task RecordUsageAsync(Guid organizationId, decimal cost, string currency, CancellationToken cancellationToken = default,
        DateTimeOffset? rateAt = null);
    Task<Result<string>> ExportCostsAsync(DateTimeOffset? from, DateTimeOffset? to);
}

public sealed record UsageCheckResult(bool Allowed, string Reason, string Policy = "Reject");

public sealed record UsageReservationLease(Guid Id, bool Reserved, DateTimeOffset ExpiresAt);

public sealed record UsageSettlement(int Requests, long InputTokens, long OutputTokens, decimal Cost, string Currency);

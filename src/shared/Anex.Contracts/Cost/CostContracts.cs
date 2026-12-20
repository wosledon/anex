// Copyright 2026 Anex contributors
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
// http://www.apache.org/licenses/LICENSE-2.0
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System.Text.Json.Serialization;
using Anex.Contracts.Common;

namespace Anex.Contracts.Cost;

public enum QuotaPeriod
{
    Daily,
    Weekly,
    Monthly,
    Custom
}

public enum OverQuotaPolicy
{
    Deny,
    Queue,
    Degrade,
    ReadOnly,
    NotifyThenAllow
}

public enum QuotaDimension
{
    Requests,
    InputTokens,
    OutputTokens,
    TotalTokens,
    ConcurrentRequests,
    Money
}

public enum BudgetStatus
{
    Normal,
    ApproachingLimit,
    Exceeded,
    PredictedExceeded
}

public sealed record CostEstimate(
    [property: JsonPropertyName("modelId")] string ModelId,
    [property: JsonPropertyName("inputTokens")] long InputTokens,
    [property: JsonPropertyName("outputTokens")] long OutputTokens,
    [property: JsonPropertyName("cachedInputTokens")] long CachedInputTokens,
    [property: JsonPropertyName("amount")] Money Amount,
    [property: JsonPropertyName("estimatedAt")] DateTimeOffset EstimatedAt,
    [property: JsonPropertyName("priceId")] string? PriceId = null,
    [property: JsonPropertyName("calibrated")] bool Calibrated = false);

public sealed record CostSummary(
    [property: JsonPropertyName("periodStart")] DateTimeOffset PeriodStart,
    [property: JsonPropertyName("periodEnd")] DateTimeOffset PeriodEnd,
    [property: JsonPropertyName("currency")] string Currency,
    [property: JsonPropertyName("estimatedCost")] decimal EstimatedCost,
    [property: JsonPropertyName("previousPeriodCost")] decimal PreviousPeriodCost,
    [property: JsonPropertyName("changePercent")] decimal ChangePercent,
    [property: JsonPropertyName("cachedTokenSavings")] Money CachedTokenSavings,
    [property: JsonPropertyName("callCount")] long CallCount,
    [property: JsonPropertyName("tokenCount")] long TokenCount);

public sealed record CostTrendPoint(
    [property: JsonPropertyName("timestamp")] DateTimeOffset Timestamp,
    [property: JsonPropertyName("currency")] string Currency,
    [property: JsonPropertyName("amount")] decimal Amount,
    [property: JsonPropertyName("callCount")] long CallCount);

public sealed record ModelCostSummary(
    [property: JsonPropertyName("modelId")] string ModelId,
    [property: JsonPropertyName("currency")] string Currency,
    [property: JsonPropertyName("amount")] decimal Amount,
    [property: JsonPropertyName("costSharePercent")] decimal CostSharePercent,
    [property: JsonPropertyName("callCount")] long CallCount);

public sealed record OrganizationBudget(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("orgNodeId")] string OrgNodeId,
    [property: JsonPropertyName("period")] QuotaPeriod Period,
    [property: JsonPropertyName("periodStart")] DateTimeOffset PeriodStart,
    [property: JsonPropertyName("periodEnd")] DateTimeOffset PeriodEnd,
    [property: JsonPropertyName("totalBudget")] Money TotalBudget,
    [property: JsonPropertyName("usedAmount")] Money UsedAmount,
    [property: JsonPropertyName("remainingAmount")] Money RemainingAmount,
    [property: JsonPropertyName("usagePercent")] decimal UsagePercent,
    [property: JsonPropertyName("softLimitPercent")] decimal SoftLimitPercent,
    [property: JsonPropertyName("hardLimitPercent")] decimal HardLimitPercent,
    [property: JsonPropertyName("status")] BudgetStatus Status,
    [property: JsonPropertyName("overQuotaPolicy")] OverQuotaPolicy OverQuotaPolicy,
    [property: JsonPropertyName("predictedExceedanceAt")] DateTimeOffset? PredictedExceedanceAt = null);

public sealed record CreateBudgetRequest(
    [property: JsonPropertyName("orgNodeId")] string OrgNodeId,
    [property: JsonPropertyName("period")] QuotaPeriod Period,
    [property: JsonPropertyName("totalBudget")] Money TotalBudget,
    [property: JsonPropertyName("softLimitPercent")] decimal SoftLimitPercent,
    [property: JsonPropertyName("hardLimitPercent")] decimal HardLimitPercent,
    [property: JsonPropertyName("overQuotaPolicy")] OverQuotaPolicy OverQuotaPolicy);

public sealed record UpdateBudgetRequest(
    [property: JsonPropertyName("totalBudget")] Money TotalBudget,
    [property: JsonPropertyName("softLimitPercent")] decimal SoftLimitPercent,
    [property: JsonPropertyName("hardLimitPercent")] decimal HardLimitPercent,
    [property: JsonPropertyName("overQuotaPolicy")] OverQuotaPolicy OverQuotaPolicy);

public sealed record QuotaDefinition(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("subjectType")] string SubjectType,
    [property: JsonPropertyName("subjectId")] string SubjectId,
    [property: JsonPropertyName("orgNodeId")] string? OrgNodeId,
    [property: JsonPropertyName("dimension")] QuotaDimension Dimension,
    [property: JsonPropertyName("limit")] decimal Limit,
    [property: JsonPropertyName("currency")] string? Currency,
    [property: JsonPropertyName("period")] QuotaPeriod Period,
    [property: JsonPropertyName("customPeriodStart")] DateTimeOffset? CustomPeriodStart,
    [property: JsonPropertyName("customPeriodEnd")] DateTimeOffset? CustomPeriodEnd,
    [property: JsonPropertyName("overQuotaPolicy")] OverQuotaPolicy OverQuotaPolicy,
    [property: JsonPropertyName("status")] EntityStatus Status);

public sealed record CreateQuotaRequest(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("subjectType")] string SubjectType,
    [property: JsonPropertyName("subjectId")] string SubjectId,
    [property: JsonPropertyName("orgNodeId")] string? OrgNodeId,
    [property: JsonPropertyName("dimension")] QuotaDimension Dimension,
    [property: JsonPropertyName("limit")] decimal Limit,
    [property: JsonPropertyName("currency")] string? Currency,
    [property: JsonPropertyName("period")] QuotaPeriod Period,
    [property: JsonPropertyName("customPeriodStart")] DateTimeOffset? CustomPeriodStart,
    [property: JsonPropertyName("customPeriodEnd")] DateTimeOffset? CustomPeriodEnd,
    [property: JsonPropertyName("overQuotaPolicy")] OverQuotaPolicy OverQuotaPolicy);

public sealed record UpdateQuotaRequest(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("limit")] decimal Limit,
    [property: JsonPropertyName("period")] QuotaPeriod Period,
    [property: JsonPropertyName("customPeriodStart")] DateTimeOffset? CustomPeriodStart,
    [property: JsonPropertyName("customPeriodEnd")] DateTimeOffset? CustomPeriodEnd,
    [property: JsonPropertyName("overQuotaPolicy")] OverQuotaPolicy OverQuotaPolicy,
    [property: JsonPropertyName("status")] EntityStatus Status);

public sealed record QuotaUsage(
    [property: JsonPropertyName("quotaId")] string QuotaId,
    [property: JsonPropertyName("subjectType")] string SubjectType,
    [property: JsonPropertyName("subjectId")] string SubjectId,
    [property: JsonPropertyName("dimension")] QuotaDimension Dimension,
    [property: JsonPropertyName("limit")] decimal Limit,
    [property: JsonPropertyName("used")] decimal Used,
    [property: JsonPropertyName("remaining")] decimal Remaining,
    [property: JsonPropertyName("usagePercent")] decimal UsagePercent,
    [property: JsonPropertyName("currency")] string? Currency,
    [property: JsonPropertyName("periodStart")] DateTimeOffset PeriodStart,
    [property: JsonPropertyName("periodEnd")] DateTimeOffset PeriodEnd,
    [property: JsonPropertyName("nextResetAt")] DateTimeOffset? NextResetAt,
    [property: JsonPropertyName("status")] BudgetStatus Status);

public sealed record RateLimitRule(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("subjectType")] string SubjectType,
    [property: JsonPropertyName("subjectId")] string SubjectId,
    [property: JsonPropertyName("modelId")] string? ModelId,
    [property: JsonPropertyName("supplierId")] string? SupplierId,
    [property: JsonPropertyName("requestsPerSecond")] decimal? RequestsPerSecond,
    [property: JsonPropertyName("inputTokensPerMinute")] long? InputTokensPerMinute,
    [property: JsonPropertyName("outputTokensPerMinute")] long? OutputTokensPerMinute,
    [property: JsonPropertyName("maxConcurrentRequests")] int? MaxConcurrentRequests,
    [property: JsonPropertyName("queuePolicy")] string QueuePolicy,
    [property: JsonPropertyName("status")] EntityStatus Status);

public sealed record CreateRateLimitRuleRequest(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("subjectType")] string SubjectType,
    [property: JsonPropertyName("subjectId")] string SubjectId,
    [property: JsonPropertyName("modelId")] string? ModelId,
    [property: JsonPropertyName("supplierId")] string? SupplierId,
    [property: JsonPropertyName("requestsPerSecond")] decimal? RequestsPerSecond,
    [property: JsonPropertyName("inputTokensPerMinute")] long? InputTokensPerMinute,
    [property: JsonPropertyName("outputTokensPerMinute")] long? OutputTokensPerMinute,
    [property: JsonPropertyName("maxConcurrentRequests")] int? MaxConcurrentRequests,
    [property: JsonPropertyName("queuePolicy")] string QueuePolicy);

public sealed record CurrencyRate(
    [property: JsonPropertyName("baseCurrency")] string BaseCurrency,
    [property: JsonPropertyName("targetCurrency")] string TargetCurrency,
    [property: JsonPropertyName("rate")] decimal Rate,
    [property: JsonPropertyName("effectiveAt")] DateTimeOffset EffectiveAt,
    [property: JsonPropertyName("source")] string Source);

public sealed record CostAllocation(
    [property: JsonPropertyName("orgNodeId")] string OrgNodeId,
    [property: JsonPropertyName("currency")] string Currency,
    [property: JsonPropertyName("allocatedAmount")] decimal AllocatedAmount,
    [property: JsonPropertyName("allocationPercent")] decimal AllocationPercent,
    [property: JsonPropertyName("callCount")] long CallCount);

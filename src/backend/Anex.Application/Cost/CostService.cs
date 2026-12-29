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
// Modified to clear expired reservations before evaluating usage (2026-12-25).
// Modified to convert costs into the configured base currency with locked historical rates (2026-12-25).
// Modified to use explicit currencies for amount quotas and budgets (2026-12-25).
// Modified to reserve quota and budget usage atomically and settle or release it (2026-12-25).
// Modified to preserve fractional monetary quota limits (2026-12-29).
// Modified to prevent budget currency changes while reservations are active (2026-12-29).
// Modified to recover pending call records and settlements after persistence failures (2026-12-29).
// Modified to scope quota subjects and model matching to the invocation organization (2026-12-29).

using System.Text.Json;
using Anex.Application.Common;
using Anex.Application.Telemetry;
using Anex.Contracts.Common;
using Anex.Contracts.Cost;
using Anex.Contracts.Telemetry;
using Anex.Core.Primitives;
using Anex.Domain;
using Anex.Domain.Cost;
using Anex.Domain.Iam;
using Anex.Domain.Telemetry;
using ApplicationException = Anex.Application.Common.ApplicationException;
using CostDomain = Anex.Domain.Cost;
using EntityStatus = Anex.Domain.EntityStatus;
using ModelCapabilities = Anex.Domain.Catalog.ModelCapabilities;
using ModelDefinition = Anex.Domain.Catalog.ModelDefinition;
using ModelProtocol = Anex.Domain.ModelProtocol;
using QuotaDimension = Anex.Domain.QuotaDimension;
using QuotaPeriod = Anex.Domain.QuotaPeriod;
using QuotaUsageEntity = Anex.Domain.Cost.QuotaUsage;
using RateLimitRule = Anex.Domain.Cost.RateLimitRule;
using RateLimitRuleEntity = Anex.Domain.Cost.RateLimitRule;

namespace Anex.Application.Cost;

public sealed class CostService(IUnitOfWork unitOfWork, IPermissionContextAccessor permissions,
    IAuditWriter auditWriter, IApplicationClock clock, ITraceContextAccessor traceContext,
    ICurrencyConverter converter, ITelemetryService? telemetry = null)
    : ApplicationServiceBase(unitOfWork, permissions, auditWriter, clock, traceContext), ICostService
{
    public Task<Result<CostSummary>> GetCostSummaryAsync(DateTimeOffset? from, DateTimeOffset? to, string? organizationId) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.CostRead);
            var start = from ?? Clock.UtcNow.AddDays(-30);
            var end = to ?? Clock.UtcNow;
            var reportCurrency = converter.DefaultCurrency;
            var calls = ScopedCalls(start, end, organizationId).ToArray();
            var duration = end - start;
            var previous = ScopedCalls(start - duration, start, organizationId).ToArray().Sum(c => CallCost(c, reportCurrency));
            var total = calls.Sum(c => CallCost(c, reportCurrency));
            var cachedSavings = calls.Sum(c => CallCachedSavings(c, reportCurrency));
            return Task.FromResult(new CostSummary(start, end, reportCurrency, total, previous,
                previous == 0 ? 0 : (total - previous) / previous * 100, new Money(cachedSavings, reportCurrency), calls.Length,
                calls.Sum(c => c.InputTokens + c.OutputTokens)));
        }, Anex.Domain.Permissions.CostRead);

    public Task<Result<PagedResponse<CostTrendPoint>>> GetCostTrendAsync(DateTimeOffset? from, DateTimeOffset? to,
        string granularity, int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.CostRead);
            var start = from ?? Clock.UtcNow.AddDays(-30);
            var reportCurrency = converter.DefaultCurrency;
            var calls = ScopedCalls(start, to ?? Clock.UtcNow, null).ToArray();
            var points = calls.GroupBy(c => granularity.Equals("month", StringComparison.OrdinalIgnoreCase)
                ? new DateTimeOffset(c.StartedAt.Year, c.StartedAt.Month, 1, 0, 0, 0, TimeSpan.Zero)
                : granularity.Equals("week", StringComparison.OrdinalIgnoreCase)
                    ? new DateTimeOffset(c.StartedAt.Date.AddDays(-(((int)c.StartedAt.DayOfWeek + 6) % 7)))
                    : new DateTimeOffset(c.StartedAt.Year, c.StartedAt.Month, c.StartedAt.Day, 0, 0, 0, TimeSpan.Zero))
                .Select(g => new CostTrendPoint(g.Key, reportCurrency, g.Sum(c => CallCost(c, reportCurrency)), g.LongCount())).AsQueryable();
            return PageAsync(points.OrderBy(p => p.Timestamp), page, pageSize);
        }, Anex.Domain.Permissions.CostRead);

    public Task<Result<PagedResponse<ModelCostSummary>>> GetModelCostsAsync(DateTimeOffset? from, DateTimeOffset? to, int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.CostRead);
            var reportCurrency = converter.DefaultCurrency;
            var groups = ScopedCalls(from ?? Clock.UtcNow.AddDays(-30), to ?? Clock.UtcNow, null).ToArray().GroupBy(c => c.ModelCode).ToArray();
            var total = groups.Sum(g => g.Sum(c => CallCost(c, reportCurrency)));
            return PageAsync(groups.Select(g =>
            {
                var cost = g.Sum(c => CallCost(c, reportCurrency));
                return new ModelCostSummary(g.Key, reportCurrency, cost, total == 0 ? 0 : cost / total * 100, g.LongCount());
            }).AsQueryable(), page, pageSize);
        }, Anex.Domain.Permissions.CostRead);

    public Task<Result<PagedResponse<OrganizationBudget>>> GetBudgetsAsync(int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.CostRead);
            var ids = VisibleOrganizationIdsAsync().GetAwaiter().GetResult();
            return PageAsync(UnitOfWork.Repository<Budget>().Query()
                .Where(b => Permissions.Current.IsPlatformAdmin || (b.OrganizationId != null && ids.Contains(b.OrganizationId.Value)))
                .ToArray().Select(ToBudget).AsQueryable(), page, pageSize);
        }, Anex.Domain.Permissions.CostRead);

    public Task<Result<OrganizationBudget>> CreateBudgetAsync(CreateBudgetRequest request) =>
        ExecuteAsync(async () =>
        {
            var orgId = ParseId(request.OrgNodeId);
            Permissions.Current.RequireOrganization(orgId);
            var now = Clock.UtcNow;
            var start = request.Period switch
            {
                Contracts.Cost.QuotaPeriod.Daily => new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero),
                Contracts.Cost.QuotaPeriod.Weekly => new DateTimeOffset(now.UtcDateTime.Date.AddDays(-(((int)now.UtcDateTime.DayOfWeek + 6) % 7)), TimeSpan.Zero),
                _ => new DateTimeOffset(now.UtcDateTime.Year, now.UtcDateTime.Month, 1, 0, 0, 0, TimeSpan.Zero)
            };
            var end = request.Period == Contracts.Cost.QuotaPeriod.Daily ? start.AddDays(1)
                : request.Period == Contracts.Cost.QuotaPeriod.Weekly ? start.AddDays(7) : start.AddMonths(1);
            var budgetCurrency = CurrencyConverter.Normalize(request.TotalBudget.Currency)
                ?? throw new ApplicationException(400, "invalid-currency", "A three-letter ISO currency code is required.");
            var budget = new Budget(Guid.NewGuid(), orgId, null, request.OrgNodeId, request.TotalBudget.Amount,
                budgetCurrency, start, end);
            budget.ConfigurePolicy(DtoMapping.ToDomain(request.OverQuotaPolicy),
                request.OverQuotaPolicy == Contracts.Cost.OverQuotaPolicy.NotifyThenAllow,
                request.SoftLimitPercent / 100m);
            budget.RecordUsage(ScopedCalls(start, end, request.OrgNodeId).ToArray().Sum(c => CallCost(c, budgetCurrency)), budgetCurrency);
            await UnitOfWork.Repository<Budget>().AddAsync(budget);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("budget.create", "Budget", budget.Id.ToString(), Serialize(new { request.OrgNodeId, request.TotalBudget }), organizationId: orgId);
            return ToBudget(budget);
        }, Anex.Domain.Permissions.CostManage);

    public Task<Result<OrganizationBudget>> UpdateBudgetAsync(string id, UpdateBudgetRequest request) =>
        ExecuteAsync(async () =>
        {
            var budget = await UnitOfWork.Repository<Budget>().FindAsync(ParseId(id)) ?? throw new KeyNotFoundException();
            Permissions.Current.RequireOrganization(budget.OrganizationId!.Value);
            var budgetCurrency = CurrencyConverter.Normalize(request.TotalBudget.Currency)
                ?? throw new ApplicationException(400, "invalid-currency", "A three-letter ISO currency code is required.");
            if (budget.ReservedAmount != 0 && !string.Equals(budget.Currency, budgetCurrency, StringComparison.OrdinalIgnoreCase))
            {
                throw new ApplicationException(409, "budget-currency-reserved",
                    "The budget currency cannot be changed while usage reservations are active.");
            }

            var convertedUsed = string.Equals(budget.Currency, budgetCurrency, StringComparison.OrdinalIgnoreCase)
                ? (decimal?)null
                : ConvertOrThrow(budget.UsedAmount, budget.Currency, budgetCurrency, Clock.UtcNow);
            var convertedReserved = string.Equals(budget.Currency, budgetCurrency, StringComparison.OrdinalIgnoreCase)
                ? (decimal?)null
                : ConvertOrThrow(budget.ReservedAmount, budget.Currency, budgetCurrency, Clock.UtcNow);
            budget.UpdateLimit(request.TotalBudget.Amount, budgetCurrency, Clock.UtcNow, convertedUsed, convertedReserved);
            budget.ConfigurePolicy(DtoMapping.ToDomain(request.OverQuotaPolicy),
                request.OverQuotaPolicy == Contracts.Cost.OverQuotaPolicy.NotifyThenAllow,
                request.SoftLimitPercent / 100m);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("budget.update", "Budget", id, Serialize(request), organizationId: budget.OrganizationId);
            return ToBudget(budget);
        }, Anex.Domain.Permissions.CostManage);

    public Task<Result<PagedResponse<QuotaDefinition>>> GetQuotasAsync(int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.QuotaRead);
            var ids = VisibleOrganizationIdsAsync().GetAwaiter().GetResult();
            return PageAsync(UnitOfWork.Repository<Quota>().Query().Where(q => Permissions.Current.IsPlatformAdmin ||
                (q.OrganizationId != null && ids.Contains(q.OrganizationId.Value)) ||
                (q.OrganizationId == null && q.EmployeeId == Permissions.Current.SubjectId))
                .ToArray().Select(ToQuotaDefinition).AsQueryable(), page, pageSize);
        }, Anex.Domain.Permissions.QuotaRead);

    public Task<Result<QuotaDefinition>> CreateQuotaAsync(CreateQuotaRequest request) =>
        ExecuteAsync(async () =>
        {
            var organizationId = ParseNullableId(request.OrgNodeId);
            if (organizationId is { } org)
            {
                Permissions.Current.RequireOrganization(org);
            }

            var subjectId = ParseId(request.SubjectId);
            ValidateQuotaSubjectScope(request.SubjectType, subjectId, organizationId);
            var dimension = DtoMapping.ToDomain(request.Dimension);
            var quotaCurrency = dimension == QuotaDimension.Amount
                ? CurrencyConverter.Normalize(request.Currency ?? converter.DefaultCurrency)
                  ?? throw new ApplicationException(400, "invalid-currency", "A three-letter ISO currency code is required.")
                : null;
            var quota = new Quota(Guid.NewGuid(), request.Name, dimension,
                DtoMapping.ToDomain(request.Period), request.Limit, organizationId,
                request.SubjectType.Equals("employee", StringComparison.OrdinalIgnoreCase) ? subjectId : null,
                request.SubjectType.Equals("workload", StringComparison.OrdinalIgnoreCase) ? subjectId : null,
                request.SubjectType.Equals("model", StringComparison.OrdinalIgnoreCase) ? subjectId : null,
                quotaCurrency);
            quota.SetCustomPeriod(request.CustomPeriodStart, request.CustomPeriodEnd);
            quota.ConfigureRates(0, 0, 0, 0, DtoMapping.ToDomain(request.OverQuotaPolicy),
                request.OverQuotaPolicy == Contracts.Cost.OverQuotaPolicy.NotifyThenAllow);
            await UnitOfWork.Repository<Quota>().AddAsync(quota);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("quota.create", "Quota", quota.Id.ToString(), Serialize(new { request.Name, request.Limit }), organizationId: organizationId);
            return ToQuotaDefinition(quota);
        }, Anex.Domain.Permissions.QuotaManage);

    public Task<Result<QuotaDefinition>> UpdateQuotaAsync(string id, UpdateQuotaRequest request) =>
        ExecuteAsync(async () =>
        {
            var quota = await UnitOfWork.Repository<Quota>().FindAsync(ParseId(id)) ?? throw new KeyNotFoundException();
            if (quota.OrganizationId is { } org)
            {
                Permissions.Current.RequireOrganization(org);
            }
            ValidateQuotaSubjectScope(
                quota.EmployeeId is not null ? "employee" : quota.WorkloadIdentityId is not null ? "workload" : "model",
                quota.EmployeeId ?? quota.WorkloadIdentityId ?? quota.ModelId ?? Guid.Empty,
                quota.OrganizationId);

            var used = UsageFor(quota);
            quota.SetCustomPeriod(request.CustomPeriodStart, request.CustomPeriodEnd);
            quota.UpdateDefinition(request.Name, request.Limit, DtoMapping.ToDomain(request.Period),
                DtoMapping.ToDomain(request.OverQuotaPolicy),
                request.OverQuotaPolicy == Contracts.Cost.OverQuotaPolicy.NotifyThenAllow);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("quota.update", "Quota", id, Serialize(new { request.Limit, used }), organizationId: quota.OrganizationId);
            return ToQuotaDefinition(quota);
        }, Anex.Domain.Permissions.QuotaManage);

    public Task<Result<PagedResponse<Anex.Contracts.Cost.QuotaUsage>>> GetQuotaUsageAsync(int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.QuotaRead);
            return PageAsync(UnitOfWork.Repository<Quota>().Query().Where(q => Permissions.Current.IsPlatformAdmin ||
                (q.OrganizationId != null && Permissions.Current.OrganizationScope.Contains(q.OrganizationId.Value)) ||
                (q.OrganizationId == null && q.EmployeeId == Permissions.Current.SubjectId))
                .ToArray().Select(q => ToQuotaUsage(q)).AsQueryable(), page, pageSize);
        }, Anex.Domain.Permissions.QuotaRead);

    public Task<Result<PagedResponse<Anex.Contracts.Cost.QuotaUsage>>> GetMyQuotaUsageAsync() =>
        ExecuteAsync(() =>
        {
            var context = Permissions.Current;
            IQueryable<Quota> query = UnitOfWork.Repository<Quota>().Query();
            if (context.WorkloadIdentityId is { } workloadId)
            {
                query = query.Where(q =>
                    (q.OrganizationId == context.OrganizationId && q.EmployeeId == null && q.WorkloadIdentityId == null) ||
                    (q.WorkloadIdentityId == workloadId && (q.OrganizationId == null || q.OrganizationId == context.OrganizationId)));
            }
            else
            {
                query = query.Where(q =>
                    (q.OrganizationId == context.OrganizationId && q.EmployeeId == null && q.WorkloadIdentityId == null) ||
                    (q.EmployeeId == context.SubjectId && (q.OrganizationId == null || q.OrganizationId == context.OrganizationId)));
            }

            var quotas = query.ToArray();
            var items = quotas.Select(ToQuotaUsage).ToArray();
            return Task.FromResult(new PagedResponse<Anex.Contracts.Cost.QuotaUsage>(items, 1, Math.Max(1, items.Length), items.Length));
        });

    public Task<Result<PagedResponse<Anex.Contracts.Cost.RateLimitRule>>> GetRateLimitsAsync(int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.QuotaRead);
            return PageAsync(UnitOfWork.Repository<RateLimitRuleEntity>().Query().ToArray().Select(ToRateLimit).AsQueryable(), page, pageSize);
        }, Anex.Domain.Permissions.QuotaRead);

    public Task<Result<Anex.Contracts.Cost.RateLimitRule>> CreateRateLimitAsync(CreateRateLimitRuleRequest request) =>
        ExecuteAsync(async () =>
        {
            var rule = new RateLimitRuleEntity(Guid.NewGuid(), request.Name, request.SubjectType, ParseId(request.SubjectId),
                ParseNullableId(request.ModelId), ParseNullableId(request.SupplierId), request.RequestsPerSecond,
                request.InputTokensPerMinute, request.OutputTokensPerMinute, request.MaxConcurrentRequests, request.QueuePolicy);
            await UnitOfWork.Repository<RateLimitRule>().AddAsync(rule);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("rate-limit.create", "RateLimitRule", rule.Id.ToString(), Serialize(new { request.Name, request.SubjectType }));
            return ToRateLimit(rule);
        }, Anex.Domain.Permissions.QuotaManage);

    public Task<Result<PagedResponse<CostAllocation>>> GetAllocationsAsync(DateTimeOffset? from, DateTimeOffset? to, int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.CostRead);
            var reportCurrency = converter.DefaultCurrency;
            var calls = ScopedCalls(from ?? Clock.UtcNow.AddDays(-30), to ?? Clock.UtcNow, null).ToArray();
            var total = calls.Sum(c => CallCost(c, reportCurrency));
            return PageAsync(calls.GroupBy(c => c.OrganizationId).Select(g =>
            {
                var amount = g.Sum(c => CallCost(c, reportCurrency));
                return new CostAllocation(g.Key.ToString(), reportCurrency, amount, total == 0 ? 0 : amount / total * 100, g.LongCount());
            }).AsQueryable(), page, pageSize);
        }, Anex.Domain.Permissions.CostRead);

    public Task<Result<CurrencyRate>> CreateCurrencyRateAsync(CurrencyRate request) =>
        ExecuteAsync(async () =>
        {
            if (request.Rate <= 0)
            {
                throw new ApplicationException(400, "invalid-rate", "Exchange rates must be positive.");
            }

            var baseCurrency = CurrencyConverter.Normalize(request.BaseCurrency)
                ?? throw new ApplicationException(400, "invalid-currency", "A three-letter ISO currency code is required for the base currency.");
            var quoteCurrency = CurrencyConverter.Normalize(request.TargetCurrency)
                ?? throw new ApplicationException(400, "invalid-currency", "A three-letter ISO currency code is required for the target currency.");
            if (baseCurrency == quoteCurrency)
            {
                throw new ApplicationException(400, "invalid-currency-pair", "The base and target currencies must differ.");
            }

            var rate = new ExchangeRate
            {
                BaseCurrency = baseCurrency,
                QuoteCurrency = quoteCurrency,
                Rate = request.Rate,
                EffectiveAt = request.EffectiveAt,
                Source = request.Source
            };
            await UnitOfWork.Repository<ExchangeRate>().AddAsync(rate);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("currency-rate.create", "ExchangeRate", rate.Id.ToString(), Serialize(request));
            return request with { BaseCurrency = baseCurrency, TargetCurrency = quoteCurrency };
        }, Anex.Domain.Permissions.CostManage);

    public Task<Result<CostEstimate>> EstimateAsync(string modelId, long inputTokens, long outputTokens, long cachedInputTokens) =>
        ExecuteAsync(() =>
        {
            var model = UnitOfWork.Repository<ModelDefinition>().Query(m => m.Prices).SingleOrDefault(m => m.Id == ParseId(modelId))
                        ?? throw new KeyNotFoundException();
            var price = model.PriceAt(Clock.UtcNow);
            var amount = price is null ? 0 : ((inputTokens - Math.Min(inputTokens, cachedInputTokens)) * price.InputPerMillion +
                Math.Min(inputTokens, cachedInputTokens) * (price.CachedInputPerMillion ?? price.InputPerMillion) +
                outputTokens * price.OutputPerMillion) / 1_000_000m;
            return Task.FromResult(new CostEstimate(model.Id.ToString(), inputTokens, outputTokens, cachedInputTokens,
                new Money(amount, price?.Currency ?? converter.DefaultCurrency), Clock.UtcNow, price?.Id.ToString(), false));
        });

    public async Task<Result<UsageCheckResult>> CheckUsageAsync(string modelCode, long inputTokens, long outputTokens,
        decimal estimatedCost, string estimatedCurrency = "CNY", Guid? modelId = null)
    {
        var cleanup = await ReleaseExpiredReservationsAsync();
        if (cleanup.IsFailure)
        {
            return Result<UsageCheckResult>.Failure(cleanup.Error!);
        }

        return await ExecuteAsync(() =>
        {
            var evaluation = EvaluateUsage(modelCode, inputTokens, outputTokens, estimatedCost, estimatedCurrency, Clock.UtcNow, modelId);
            return Task.FromResult(new UsageCheckResult(evaluation.Allowed, evaluation.Reason, evaluation.Policy));
        });
    }

    public Task<Result<UsageReservationLease>> ReserveUsageAsync(string modelCode, long inputTokens, long outputTokens,
        decimal estimatedCost, string estimatedCurrency, DateTimeOffset expiresAt, CancellationToken cancellationToken = default,
        Guid? modelId = null) =>
        ExecuteWithRetryAsync(async () =>
        {
            var now = Clock.UtcNow;
            await ReleaseExpiredCoreAsync(now, cancellationToken);
            var evaluation = EvaluateUsage(modelCode, inputTokens, outputTokens, estimatedCost, estimatedCurrency, now, modelId);
            if (!evaluation.Allowed)
            {
                throw new ApplicationException(403, evaluation.Reason, "The request exceeds the configured quota or budget.");
            }

            if (evaluation.Lines.Count == 0)
            {
                await UnitOfWork.SaveChangesAsync(cancellationToken);
                return new UsageReservationLease(Guid.Empty, false, expiresAt);
            }

            var organizationId = Permissions.Current.OrganizationId
                                 ?? throw new ApplicationException(403, "organization-required", "An organization attribution is required.");
            foreach (var line in evaluation.Lines.Where(line => line.Kind == ReservationKinds.Quota))
            {
                var usage = await GetOrCreateQuotaUsageAsync(line.TargetId, line.PeriodStart, line.PeriodEnd, cancellationToken);
                usage.Reserve(line.Amount);
            }

            foreach (var line in evaluation.Lines.Where(line => line.Kind == ReservationKinds.Budget))
            {
                var budget = await UnitOfWork.Repository<Budget>().FindAsync(line.TargetId, cancellationToken)
                             ?? throw new ApplicationException(409, "budget-missing", "The reserved budget is no longer available.");
                budget.Reserve(line.Amount);
            }

            var traceId = string.IsNullOrWhiteSpace(TraceContext.TraceId) ? Guid.NewGuid().ToString() : TraceContext.TraceId;
            var reservation = new UsageReservation(Guid.NewGuid(), organizationId, traceId, now, expiresAt, now,
                JsonSerializer.Serialize(evaluation.Lines));
            await UnitOfWork.Repository<UsageReservation>().AddAsync(reservation, cancellationToken);
            await UnitOfWork.SaveChangesAsync(cancellationToken);
            return new UsageReservationLease(reservation.Id, true, expiresAt);
        }, cancellationToken);

    public Task<Result> MarkUsageSettlementPendingAsync(Guid reservationId, CallRecordInput call,
        UsageSettlement settlement, CancellationToken cancellationToken = default, DateTimeOffset? expiresAt = null) =>
        ExecuteWithRetryAsync(async () =>
        {
            var reservation = UnitOfWork.Repository<UsageReservation>().Query()
                .FirstOrDefault(item => item.Id == reservationId);
            if (reservation is null || !reservation.IsReserved)
            {
                return;
            }

            reservation.MarkPendingSettlement(JsonSerializer.Serialize(call with { ReservationId = reservationId }),
                JsonSerializer.Serialize(settlement));
            if (expiresAt is { } extendedExpiry)
            {
                reservation.Extend(extendedExpiry);
            }

            await UnitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

    public Task<Result> SettleUsageAsync(Guid reservationId, UsageSettlement settlement, CancellationToken cancellationToken = default) =>
        ExecuteWithRetryAsync(async () =>
        {
            var reservation = UnitOfWork.Repository<UsageReservation>().Query()
                .FirstOrDefault(item => item.Id == reservationId);
            if (reservation is null || !reservation.IsReserved)
            {
                return;
            }

            var now = Clock.UtcNow;
            ApplySettlement(reservation, settlement);
            reservation.Settle(now);
            await UnitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

    public Task<Result> ReleaseUsageAsync(Guid reservationId, CancellationToken cancellationToken = default) =>
        ExecuteWithRetryAsync(async () =>
        {
            var reservation = UnitOfWork.Repository<UsageReservation>().Query()
                .FirstOrDefault(item => item.Id == reservationId);
            if (reservation is null || !reservation.IsReserved || reservation.HasPendingSettlement)
            {
                return;
            }

            ApplyRelease(reservation);
            reservation.Release(Clock.UtcNow);
            await UnitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

    public Task<Result<int>> ReleaseExpiredReservationsAsync(CancellationToken cancellationToken = default) =>
        ExecuteWithRetryAsync(async () =>
        {
            var released = await ReleaseExpiredCoreAsync(Clock.UtcNow, cancellationToken);
            if (released > 0)
            {
                await UnitOfWork.SaveChangesAsync(cancellationToken);
            }

            return released;
        }, cancellationToken);

    public Task<Result<string>> ExportCostsAsync(DateTimeOffset? from, DateTimeOffset? to) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.CostRead);
            var csv = new System.Text.StringBuilder("traceId,occurredAt,orgNodeId,model,inputTokens,outputTokens,cost,currency,normalizedCost,baseCurrency\n");
            foreach (var call in ScopedCalls(from ?? Clock.UtcNow.AddDays(-30), to ?? Clock.UtcNow, null).ToArray())
            {
                csv.AppendLine(Anex.Application.Common.CsvEncoder.Line(call.TraceId, call.StartedAt.ToString("O"), call.OrganizationId,
                    call.ModelCode, call.InputTokens, call.OutputTokens, call.EstimatedCost, call.Currency,
                    call.NormalizedCost, call.BaseCurrency));
            }

            return Task.FromResult(csv.ToString());
        }, Anex.Domain.Permissions.CostRead);

    public async Task RecordUsageAsync(Guid organizationId, decimal cost, string currency,
        CancellationToken cancellationToken = default, DateTimeOffset? rateAt = null)
    {
        if (cost <= 0) return;
        var effectiveAt = rateAt ?? Clock.UtcNow;
        var baseAmount = ConvertOrThrow(cost, currency, converter.DefaultCurrency, effectiveAt);
        var budgets = UnitOfWork.Repository<Budget>().Query().Where(b => b.OrganizationId == organizationId &&
            b.PeriodStart <= Clock.UtcNow && b.PeriodEnd > Clock.UtcNow).ToArray();
        foreach (var budget in budgets)
        {
            var amount = ConvertOrThrow(baseAmount, converter.DefaultCurrency, budget.Currency, effectiveAt);
            budget.RecordUsage(amount, budget.Currency);
        }

        await UnitOfWork.SaveChangesAsync(cancellationToken);
    }

    public Task<Result<PagedResponse<OrganizationBudget>>> GetMyBudgetsAsync()
    {
        if (Permissions.Current.WorkloadIdentityId is not null)
        {
            return Task.FromResult(Result.Success(new PagedResponse<OrganizationBudget>([], 1, 1, 0)));
        }

        var organizationId = Permissions.Current.OrganizationId;
        var budgets = UnitOfWork.Repository<Budget>().Query().Where(b => b.OrganizationId == organizationId &&
            b.PeriodStart <= Clock.UtcNow && b.PeriodEnd > Clock.UtcNow).ToArray().Select(ToBudget).ToArray();
        return Task.FromResult(Result.Success(new PagedResponse<OrganizationBudget>(budgets, 1, Math.Max(1, budgets.Length), budgets.Length)));
    }

    private IQueryable<CallRecord> ScopedCalls(DateTimeOffset from, DateTimeOffset to, string? organizationId)
    {
        var context = Permissions.Current;
        IQueryable<CallRecord> query = UnitOfWork.Repository<CallRecord>().Query().Where(c => c.StartedAt >= from && c.StartedAt < to);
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

        return query;
    }

    internal static IQueryable<Quota> ScopeToInvocation(IQueryable<Quota> query, PermissionContext context,
        Guid organizationId, Guid modelId) =>
        context.WorkloadIdentityId is { } workloadId
            ? query.Where(q =>
                (q.OrganizationId == organizationId && q.EmployeeId == null && q.WorkloadIdentityId == null &&
                 (q.ModelId == null || q.ModelId == modelId)) ||
                (q.WorkloadIdentityId == workloadId && (q.OrganizationId == null || q.OrganizationId == organizationId) &&
                 (q.ModelId == null || q.ModelId == modelId)) ||
                (q.OrganizationId == null && q.EmployeeId == null && q.WorkloadIdentityId == null && q.ModelId == modelId))
            : query.Where(q =>
                (q.OrganizationId == organizationId && q.EmployeeId == null && q.WorkloadIdentityId == null &&
                 (q.ModelId == null || q.ModelId == modelId)) ||
                (q.EmployeeId == context.SubjectId && (q.OrganizationId == null || q.OrganizationId == organizationId) &&
                 (q.ModelId == null || q.ModelId == modelId)) ||
                (q.OrganizationId == null && q.EmployeeId == null && q.WorkloadIdentityId == null && q.ModelId == modelId));

    private void ValidateQuotaSubjectScope(string subjectType, Guid subjectId, Guid? organizationId)
    {
        if (!Permissions.Current.IsPlatformAdmin && organizationId is null)
        {
            throw new UnauthorizedAccessException();
        }

        if (subjectType.Equals("employee", StringComparison.OrdinalIgnoreCase))
        {
            var employee = UnitOfWork.Repository<User>().Query().SingleOrDefault(user => user.Id == subjectId)
                           ?? throw new ApplicationException(400, "quota-subject-not-found", "The quota employee was not found.");
            if (!Permissions.Current.IsPlatformAdmin)
            {
                Permissions.Current.RequireOrganization(employee.OrganizationId);
            }
            return;
        }

        if (subjectType.Equals("workload", StringComparison.OrdinalIgnoreCase))
        {
            var workload = UnitOfWork.Repository<WorkloadIdentity>().Query().SingleOrDefault(item => item.Id == subjectId)
                           ?? throw new ApplicationException(400, "quota-subject-not-found", "The quota workload was not found.");
            if (!Permissions.Current.IsPlatformAdmin)
            {
                Permissions.Current.RequireOrganization(workload.OrganizationId);
            }
            return;
        }

        if (subjectType.Equals("model", StringComparison.OrdinalIgnoreCase))
        {
            if (!UnitOfWork.Repository<ModelDefinition>().Query().Any(model => model.Id == subjectId))
            {
                throw new ApplicationException(400, "quota-subject-not-found", "The quota model was not found.");
            }
            return;
        }

        throw new ApplicationException(400, "quota-subject-invalid", "The quota subject type is invalid.");
    }

    private decimal UsageFor(Quota quota)
    {
        var (start, end) = PeriodWindow(quota);
        IQueryable<CallRecord> query = UnitOfWork.Repository<CallRecord>().Query().Where(c => c.StartedAt >= start && c.StartedAt < end);
        if (quota.EmployeeId is { } employee)
        {
            query = query.Where(c => c.EmployeeId == employee);
        }
        else if (quota.WorkloadIdentityId is { } workload)
        {
            query = query.Where(c => c.WorkloadIdentityId == workload);
        }
        else if (quota.OrganizationId is { } organization)
        {
            query = query.Where(c => c.OrganizationId == organization);
        }

        if (quota.ModelId is { } model)
        {
            var modelCode = UnitOfWork.Repository<ModelDefinition>().Query().Where(m => m.Id == model).Select(m => m.Code).FirstOrDefault();
            if (modelCode is not null)
            {
                query = query.Where(c => c.ModelCode == modelCode);
            }
        }

        var actual = quota.Dimension switch
        {
            QuotaDimension.Requests => (decimal)query.LongCount(),
            QuotaDimension.InputTokens => query.Sum(c => c.InputTokens),
            QuotaDimension.OutputTokens => query.Sum(c => c.OutputTokens),
            QuotaDimension.TotalTokens => query.Sum(c => c.InputTokens + c.OutputTokens),
            QuotaDimension.Amount => query.ToArray().Sum(c => CallCost(c, quota.Currency ?? converter.DefaultCurrency)),
            _ => 0m
        };
        return actual + (FindQuotaUsage(quota.Id, start, end)?.Reserved ?? 0m);
    }

    private UsageEvaluation EvaluateUsage(string modelCode, long inputTokens, long outputTokens,
        decimal estimatedCost, string estimatedCurrency, DateTimeOffset now, Guid? modelId = null)
    {
        var context = Permissions.Current;
        var modelQuery = UnitOfWork.Repository<ModelDefinition>().Query().Where(m => m.Code == modelCode);
        if (modelId is { } requestedModelId)
        {
            modelQuery = modelQuery.Where(m => m.Id == requestedModelId);
        }
        var model = modelQuery.FirstOrDefault()
                    ?? throw new ApplicationException(404, "model-not-found", "The model was not found.");
        if (context.OrganizationId is not { } organizationId)
        {
            throw new ApplicationException(403, "organization-required", "An organization attribution is required.");
        }

        var estimatedInBase = ConvertOrThrow(estimatedCost, estimatedCurrency, converter.DefaultCurrency, now);
        var lines = new List<ReservationLine>();
        var quotaQuery = ScopeToInvocation(UnitOfWork.Repository<Quota>().Query(), context, organizationId, model.Id);
        foreach (var quota in quotaQuery.ToArray().Where(q => q.Limit > 0))
        {
            decimal required = quota.Dimension switch
            {
                QuotaDimension.Requests => 1,
                QuotaDimension.InputTokens => inputTokens,
                QuotaDimension.OutputTokens => outputTokens,
                QuotaDimension.TotalTokens => inputTokens + outputTokens,
                QuotaDimension.Amount => ConvertOrThrow(estimatedInBase, converter.DefaultCurrency,
                    quota.Currency ?? converter.DefaultCurrency, now),
                _ => 0
            };
            if (!CanProceed(quota, UsageFor(quota), required))
            {
                return new UsageEvaluation(false, "quota-exceeded", quota.OverQuotaPolicy.ToString(), []);
            }

            if (required > 0)
            {
                var (periodStart, periodEnd) = PeriodWindow(quota);
                lines.Add(new ReservationLine(ReservationKinds.Quota, quota.Id, periodStart, periodEnd, required,
                    quota.Dimension == QuotaDimension.Amount ? quota.Currency ?? converter.DefaultCurrency : null));
            }
        }

        var budgets = UnitOfWork.Repository<Budget>().Query()
            .Where(b => b.OrganizationId == organizationId).ToArray()
            .Where(b => b.PeriodStart <= now && b.PeriodEnd > now);
        foreach (var budget in budgets)
        {
            var required = ConvertOrThrow(estimatedInBase, converter.DefaultCurrency, budget.Currency, now);
            if (!budget.Allows(required))
            {
                return new UsageEvaluation(false, "budget-exceeded", budget.OverQuotaPolicy.ToString(), []);
            }

            if (required > 0)
            {
                lines.Add(new ReservationLine(ReservationKinds.Budget, budget.Id, budget.PeriodStart, budget.PeriodEnd,
                    required, budget.Currency));
            }
        }

        return new UsageEvaluation(true, "allowed", "WithinLimits", lines);
    }

    private QuotaUsageEntity? FindQuotaUsage(Guid quotaId, DateTimeOffset periodStart, DateTimeOffset periodEnd) =>
        UnitOfWork.Repository<QuotaUsageEntity>().Query().Where(usage => usage.QuotaId == quotaId).ToArray()
            .FirstOrDefault(usage => usage.PeriodStart == periodStart && usage.PeriodEnd == periodEnd);

    private async Task<QuotaUsageEntity> GetOrCreateQuotaUsageAsync(Guid quotaId, DateTimeOffset periodStart,
        DateTimeOffset periodEnd, CancellationToken cancellationToken)
    {
        var usage = FindQuotaUsage(quotaId, periodStart, periodEnd);
        if (usage is not null)
        {
            return usage;
        }

        usage = new QuotaUsageEntity { QuotaId = quotaId, PeriodStart = periodStart, PeriodEnd = periodEnd };
        await UnitOfWork.Repository<QuotaUsageEntity>().AddAsync(usage, cancellationToken);
        return usage;
    }

    private async Task<int> ReleaseExpiredCoreAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var expired = UnitOfWork.Repository<UsageReservation>().Query()
            .Where(item => item.Status == UsageReservation.ReservedStatus).ToArray()
            .Where(item => item.ExpiresAt <= now).ToArray();
        foreach (var reservation in expired)
        {
            if (reservation.HasPendingSettlement)
            {
                if (telemetry is null)
                {
                    throw new ApplicationException(503, "settlement-recovery-unavailable",
                        "Pending settlement recovery is not available.");
                }

                var pendingCall = JsonSerializer.Deserialize<CallRecordInput>(reservation.PendingCallJson!)
                                  ?? throw new ApplicationException(409, "invalid-pending-call", "The pending call metadata is invalid.");
                var pendingSettlement = JsonSerializer.Deserialize<UsageSettlement>(reservation.PendingSettlementJson!)
                                        ?? throw new ApplicationException(409, "invalid-pending-settlement", "The pending settlement is invalid.");
                var recorded = await telemetry.RecordCallAsync(pendingCall with { ReservationId = reservation.Id });
                if (recorded.IsFailure)
                {
                    throw new ApplicationException(503, "settlement-recovery-failed",
                        "The pending call could not be persisted; the reservation remains active.");
                }

                ApplySettlement(reservation, pendingSettlement);
                reservation.Settle(now);
                continue;
            }

            var call = UnitOfWork.Repository<CallRecord>().Query()
                .Where(item => item.ReservationId == reservation.Id)
                .OrderByDescending(item => item.StartedAt).FirstOrDefault();
            if (call is not null)
            {
                ApplySettlement(reservation, new UsageSettlement(1, call.InputTokens, call.OutputTokens,
                    call.SupplierReportedCost ?? call.EstimatedCost, call.Currency));
                reservation.Settle(now);
            }
            else
            {
                ApplyRelease(reservation);
                reservation.Release(now);
            }
        }

        return expired.Length;
    }

    private void ApplySettlement(UsageReservation reservation, UsageSettlement settlement)
    {
        foreach (var line in DeserializeAllocations(reservation))
        {
            if (line.Kind == ReservationKinds.Quota)
            {
                FindQuotaUsage(line.TargetId, line.PeriodStart, line.PeriodEnd)?.Release(line.Amount);
                continue;
            }

            var budget = UnitOfWork.Repository<Budget>().Query().FirstOrDefault(item => item.Id == line.TargetId);
            if (budget is null)
            {
                continue;
            }

            var actual = ConvertOrThrow(settlement.Cost, settlement.Currency,
                line.Currency ?? budget.Currency, reservation.RateAt);
            budget.Settle(line.Amount, actual);
        }
    }

    private void ApplyRelease(UsageReservation reservation)
    {
        foreach (var line in DeserializeAllocations(reservation))
        {
            if (line.Kind == ReservationKinds.Quota)
            {
                FindQuotaUsage(line.TargetId, line.PeriodStart, line.PeriodEnd)?.Release(line.Amount);
                continue;
            }

            var budget = UnitOfWork.Repository<Budget>().Query().FirstOrDefault(item => item.Id == line.TargetId);
            budget?.Release(line.Amount);
        }
    }

    private static IReadOnlyList<ReservationLine> DeserializeAllocations(UsageReservation reservation) =>
        JsonSerializer.Deserialize<List<ReservationLine>>(reservation.AllocationsJson) ?? [];

    private async Task<Result<T>> ExecuteWithRetryAsync<T>(Func<Task<T>> operation, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 6; attempt++)
        {
            try
            {
                var result = await UnitOfWork.InTransactionAsync(async () => Result.Success(await operation()), cancellationToken);
                if (result.IsSuccess)
                {
                    return result;
                }

                if (result.Error?.Code is "concurrency" or "db-conflict")
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(25 * (attempt + 1)), cancellationToken);
                    continue;
                }

                return result;
            }
            catch (Exception exception)
            {
                return ResultFactory.FromException<T>(exception);
            }
        }

        return Result<T>.Failure(new ResultError(ResultErrorKind.Conflict, "concurrency",
            "The usage reservation conflicted with concurrent requests."));
    }

    private async Task<Result> ExecuteWithRetryAsync(Func<Task> operation, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 6; attempt++)
        {
            try
            {
                var result = await UnitOfWork.InTransactionAsync(async () =>
                {
                    await operation();
                    return Result.Success();
                }, cancellationToken);
                if (result.IsSuccess)
                {
                    return result;
                }

                if (result.Error?.Code is "concurrency" or "db-conflict")
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(25 * (attempt + 1)), cancellationToken);
                    continue;
                }

                return result;
            }
            catch (Exception exception)
            {
                return ResultFactory.FromException(exception);
            }
        }

        return Result.Failure(new ResultError(ResultErrorKind.Conflict, "concurrency",
            "The usage reservation conflicted with concurrent requests."));
    }

    private decimal ConvertOrThrow(decimal amount, string fromCurrency, string toCurrency, DateTimeOffset at)
    {
        var converted = converter.Convert(amount, fromCurrency, toCurrency, at);
        if (converted is null)
        {
            throw new ApplicationException(409, "exchange-rate-missing",
                $"No exchange rate from {fromCurrency} to {toCurrency} is effective at {at:O}.");
        }

        return converted.Value;
    }

    private decimal CallCost(CallRecord call, string targetCurrency) =>
        string.Equals(call.BaseCurrency, targetCurrency, StringComparison.OrdinalIgnoreCase)
            ? call.NormalizedCost
            : ConvertOrThrow(call.NormalizedCost, call.BaseCurrency, targetCurrency, call.StartedAt);

    private decimal CallCachedSavings(CallRecord call, string targetCurrency) =>
        string.Equals(call.BaseCurrency, targetCurrency, StringComparison.OrdinalIgnoreCase)
            ? call.NormalizedCachedSavings
            : ConvertOrThrow(call.NormalizedCachedSavings, call.BaseCurrency, targetCurrency, call.StartedAt);

    private static bool CanProceed(Quota quota, decimal used, decimal additional)
    {
        var withinLimit = quota.Limit <= 0 || used + additional <= quota.Limit;
        return withinLimit || quota.OverQuotaPolicy == Anex.Domain.OverQuotaPolicy.NotifyAndAllow &&
            quota.NotifyAndAllowExplicitlyConfigured;
    }

    private (DateTimeOffset Start, DateTimeOffset End) PeriodWindow(Quota quota)
    {
        if (quota.Period == QuotaPeriod.Custom)
        {
            if (quota.CustomPeriodStart is not { } customStart || quota.CustomPeriodEnd is not { } customEnd)
            {
                throw new ApplicationException(409, "custom-period-required", "The custom quota period is not configured.");
            }

            return (customStart, customEnd);
        }

        var now = Clock.UtcNow;
        var start = quota.Period switch
        {
            QuotaPeriod.Day => new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero),
            QuotaPeriod.Week => new DateTimeOffset(now.UtcDateTime.Date.AddDays(-(((int)now.UtcDateTime.DayOfWeek + 6) % 7)), TimeSpan.Zero),
            QuotaPeriod.Month => new DateTimeOffset(now.UtcDateTime.Year, now.UtcDateTime.Month, 1, 0, 0, 0, TimeSpan.Zero),
            _ => quota.CreatedAt
        };
        var end = quota.Period switch
        {
            QuotaPeriod.Day => start.AddDays(1),
            QuotaPeriod.Week => start.AddDays(7),
            QuotaPeriod.Month => start.AddMonths(1),
            _ => start.AddDays(1)
        };
        return (start, end);
    }

    private async Task<HashSet<Guid>> VisibleOrganizationIdsAsync()
    {
        if (Permissions.Current.IsPlatformAdmin)
        {
            return UnitOfWork.Repository<Organization>().Query().Select(o => o.Id).ToHashSet();
        }

        var all = UnitOfWork.Repository<Organization>().Query().ToArray();
        var result = Permissions.Current.OrganizationScope.ToHashSet();
        var changed = true;
        while (changed)
        {
            changed = false;
            foreach (var organization in all.Where(o => o.ParentId is { } parent && result.Contains(parent)))
            {
                changed |= result.Add(organization.Id);
            }
        }

        await Task.CompletedTask;
        return result;
    }

    private static OrganizationBudget ToBudget(Budget budget) =>
        new(budget.Id.ToString(), budget.OrganizationId?.ToString() ?? string.Empty, Contracts.Cost.QuotaPeriod.Monthly,
            budget.PeriodStart, budget.PeriodEnd, new Money(budget.Amount, budget.Currency), new Money(budget.UsedAmount, budget.Currency),
            new Money(budget.Remaining, budget.Currency), budget.UsageRatio * 100, budget.WarningThreshold * 100, 100,
            budget.IsExceeded ? BudgetStatus.Exceeded : budget.UsageRatio >= budget.WarningThreshold ? BudgetStatus.ApproachingLimit : BudgetStatus.Normal,
            DtoMapping.ToContract(budget.OverQuotaPolicy));

    private QuotaDefinition ToQuotaDefinition(Quota quota) =>
        new(quota.Id.ToString(), quota.Name, quota.EmployeeId is null ? quota.WorkloadIdentityId is null ? "organization" : "workload" : "employee",
            quota.EmployeeId?.ToString() ?? quota.WorkloadIdentityId?.ToString() ?? quota.OrganizationId?.ToString() ?? string.Empty,
            quota.OrganizationId?.ToString(), DtoMapping.ToContract(quota.Dimension), quota.Limit,
            quota.Dimension == QuotaDimension.Amount ? quota.Currency ?? converter.DefaultCurrency : null,
            DtoMapping.ToContract(quota.Period),
            quota.CustomPeriodStart, quota.CustomPeriodEnd,
            DtoMapping.ToContract(quota.OverQuotaPolicy), DtoMapping.ToContract(EntityStatus.Enabled));

    private Anex.Contracts.Cost.QuotaUsage ToQuotaUsage(Quota quota)
    {
        var (start, end) = PeriodWindow(quota);
        var used = UsageFor(quota);
        var subjectType = quota.EmployeeId is not null ? "employee" : quota.WorkloadIdentityId is not null ? "workload" : "organization";
        return new Contracts.Cost.QuotaUsage(quota.Id.ToString(), subjectType,
            quota.EmployeeId?.ToString() ?? quota.WorkloadIdentityId?.ToString() ?? quota.OrganizationId?.ToString() ?? string.Empty,
            DtoMapping.ToContract(quota.Dimension), quota.Limit, used, Math.Max(0, quota.Limit - used),
            quota.Limit == 0 ? 0 : used / quota.Limit * 100,
            quota.Dimension == QuotaDimension.Amount ? quota.Currency ?? converter.DefaultCurrency : null, start, end, end,
            CanProceed(quota, used, 0) ? BudgetStatus.Normal : BudgetStatus.Exceeded);
    }

    private static class ReservationKinds
    {
        public const string Quota = "quota";
        public const string Budget = "budget";
    }

    private sealed record ReservationLine(string Kind, Guid TargetId, DateTimeOffset PeriodStart,
        DateTimeOffset PeriodEnd, decimal Amount, string? Currency);

    private sealed record UsageEvaluation(bool Allowed, string Reason, string Policy,
        IReadOnlyList<ReservationLine> Lines);

    private static Guid? ParseNullableId(string? value) => string.IsNullOrWhiteSpace(value) ? null : ParseId(value);

    private static Anex.Contracts.Cost.RateLimitRule ToRateLimit(CostDomain.RateLimitRule rule) =>
        new(rule.Id.ToString(), rule.Name, rule.SubjectType, rule.SubjectId.ToString(), rule.ModelId?.ToString(),
            rule.SupplierId?.ToString(), rule.RequestsPerSecond, rule.InputTokensPerMinute, rule.OutputTokensPerMinute,
            rule.MaxConcurrentRequests, rule.QueuePolicy, DtoMapping.ToContract(rule.Status));
}

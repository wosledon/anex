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
// Modified to convert costs into the configured base currency with locked historical rates (2026-12-25).
// Modified to use explicit currencies for amount quotas and budgets (2026-12-25).

using Anex.Application.Common;
using Anex.Contracts.Common;
using Anex.Contracts.Cost;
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
using RateLimitRule = Anex.Domain.Cost.RateLimitRule;
using RateLimitRuleEntity = Anex.Domain.Cost.RateLimitRule;

namespace Anex.Application.Cost;

public sealed class CostService(IUnitOfWork unitOfWork, IPermissionContextAccessor permissions,
    IAuditWriter auditWriter, IApplicationClock clock, ITraceContextAccessor traceContext,
    ICurrencyConverter converter)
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
            var convertedUsed = string.Equals(budget.Currency, budgetCurrency, StringComparison.OrdinalIgnoreCase)
                ? (decimal?)null
                : ConvertOrThrow(budget.UsedAmount, budget.Currency, budgetCurrency, Clock.UtcNow);
            budget.UpdateLimit(request.TotalBudget.Amount, budgetCurrency, Clock.UtcNow, convertedUsed);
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
                (q.OrganizationId != null && ids.Contains(q.OrganizationId.Value)) || q.EmployeeId == Permissions.Current.SubjectId)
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
            var dimension = DtoMapping.ToDomain(request.Dimension);
            var quotaCurrency = dimension == QuotaDimension.Amount
                ? CurrencyConverter.Normalize(request.Currency ?? converter.DefaultCurrency)
                  ?? throw new ApplicationException(400, "invalid-currency", "A three-letter ISO currency code is required.")
                : null;
            var quota = new Quota(Guid.NewGuid(), request.Name, dimension,
                DtoMapping.ToDomain(request.Period), (long)request.Limit, organizationId,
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

            var used = UsageFor(quota);
            quota.SetCustomPeriod(request.CustomPeriodStart, request.CustomPeriodEnd);
            quota.UpdateDefinition(request.Name, (long)request.Limit, DtoMapping.ToDomain(request.Period),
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
                (q.OrganizationId != null && Permissions.Current.OrganizationScope.Contains(q.OrganizationId.Value)) || q.EmployeeId == Permissions.Current.SubjectId)
                .ToArray().Select(q => ToQuotaUsage(q)).AsQueryable(), page, pageSize);
        }, Anex.Domain.Permissions.QuotaRead);

    public Task<Result<PagedResponse<Anex.Contracts.Cost.QuotaUsage>>> GetMyQuotaUsageAsync() =>
        ExecuteAsync(() =>
        {
            var context = Permissions.Current;
            IQueryable<Quota> query = UnitOfWork.Repository<Quota>().Query();
            if (context.WorkloadIdentityId is { } workloadId)
            {
                query = query.Where(q => q.WorkloadIdentityId == workloadId || q.OrganizationId == context.OrganizationId);
            }
            else
            {
                query = query.Where(q => q.EmployeeId == context.SubjectId || q.OrganizationId == context.OrganizationId);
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

    public Task<Result<UsageCheckResult>> CheckUsageAsync(string modelCode, long inputTokens, long outputTokens,
        decimal estimatedCost, string estimatedCurrency = "CNY") =>
        ExecuteAsync(() =>
        {
            var context = Permissions.Current;
            var model = UnitOfWork.Repository<ModelDefinition>().Query().FirstOrDefault(m => m.Code == modelCode)
                        ?? throw new ApplicationException(404, "model-not-found", "The model was not found.");
            if (context.OrganizationId is not { } organizationId)
            {
                throw new ApplicationException(403, "organization-required", "An organization attribution is required.");
            }

            var now = Clock.UtcNow;
            var estimatedInBase = ConvertOrThrow(estimatedCost, estimatedCurrency, converter.DefaultCurrency, now);
            IQueryable<Quota> quotaQuery = UnitOfWork.Repository<Quota>().Query();
            quotaQuery = context.WorkloadIdentityId is { } workloadId
                ? quotaQuery.Where(q => q.WorkloadIdentityId == workloadId || q.OrganizationId == organizationId || q.ModelId == model.Id)
                : quotaQuery.Where(q => q.EmployeeId == context.SubjectId || q.OrganizationId == organizationId || q.ModelId == model.Id);

            foreach (var quota in quotaQuery.Where(q => q.Limit > 0).ToArray())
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
                    return Task.FromResult(new UsageCheckResult(false, "quota-exceeded", quota.OverQuotaPolicy.ToString()));
                }
            }

            foreach (var budget in UnitOfWork.Repository<Budget>().Query().Where(b => b.OrganizationId == organizationId &&
                         b.PeriodStart <= now && b.PeriodEnd > now).ToArray())
            {
                var required = ConvertOrThrow(estimatedInBase, converter.DefaultCurrency, budget.Currency, now);
                if (!budget.Allows(required))
                {
                    return Task.FromResult(new UsageCheckResult(false, "budget-exceeded", budget.OverQuotaPolicy.ToString()));
                }
            }

            return Task.FromResult(new UsageCheckResult(true, "allowed", "WithinLimits"));
        });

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

        return quota.Dimension switch
        {
            QuotaDimension.Requests => query.LongCount(),
            QuotaDimension.InputTokens => query.Sum(c => c.InputTokens),
            QuotaDimension.OutputTokens => query.Sum(c => c.OutputTokens),
            QuotaDimension.TotalTokens => query.Sum(c => c.InputTokens + c.OutputTokens),
            QuotaDimension.Amount => query.ToArray().Sum(c => CallCost(c, quota.Currency ?? converter.DefaultCurrency)),
            _ => 0
        };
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

    private static Guid? ParseNullableId(string? value) => string.IsNullOrWhiteSpace(value) ? null : ParseId(value);

    private static Anex.Contracts.Cost.RateLimitRule ToRateLimit(CostDomain.RateLimitRule rule) =>
        new(rule.Id.ToString(), rule.Name, rule.SubjectType, rule.SubjectId.ToString(), rule.ModelId?.ToString(),
            rule.SupplierId?.ToString(), rule.RequestsPerSecond, rule.InputTokensPerMinute, rule.OutputTokensPerMinute,
            rule.MaxConcurrentRequests, rule.QueuePolicy, DtoMapping.ToContract(rule.Status));
}

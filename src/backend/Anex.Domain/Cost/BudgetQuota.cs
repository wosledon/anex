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
// Modified to retain converted budget usage when the budget currency changes (2026-12-25).
// Modified to carry an explicit currency for amount quotas (2026-12-25).
// Modified to support atomic budget reservations with optimistic concurrency (2026-12-25).
// Modified to preserve fractional monetary quota limits (2026-12-29).

using Anex.Domain.Catalog;

namespace Anex.Domain.Cost;

public sealed class Budget : AggregateRoot
{
    public Budget(Guid id, Guid? organizationId, Guid? modelId, string name, decimal amount, string currency,
        DateTimeOffset periodStart, DateTimeOffset periodEnd) : base(id)
    {
        Name = name;
        OrganizationId = organizationId;
        ModelId = modelId;
        Amount = new Money(amount, currency).Validate().Amount;
        Currency = currency.Trim().ToUpperInvariant();
        PeriodStart = periodStart;
        PeriodEnd = periodEnd;
        OverQuotaPolicy = OverQuotaPolicy.Reject;
        WarningThreshold = 0.8m;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    private Budget() : base(Guid.NewGuid()) { }

    public string Name { get; private set; } = string.Empty;
    public Guid? OrganizationId { get; private set; }
    public Guid? ModelId { get; private set; }
    public decimal Amount { get; private set; }
    public decimal UsedAmount { get; private set; }
    public decimal ReservedAmount { get; private set; }
    public string Currency { get; private set; } = string.Empty;
    public uint RowVersion { get; private set; }
    public DateTimeOffset PeriodStart { get; private set; }
    public DateTimeOffset PeriodEnd { get; private set; }
    public decimal WarningThreshold { get; private set; }
    public bool LegalHold { get; set; }
    public OverQuotaPolicy OverQuotaPolicy { get; private set; }
    public bool NotifyAndAllowExplicitlyConfigured { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public decimal Remaining => Math.Max(0, Amount - UsedAmount);
    public decimal UsageRatio => Amount == 0 ? UsedAmount > 0 ? 1 : 0 : UsedAmount / Amount;
    public bool IsExceeded => UsedAmount >= Amount;

    public void ConfigurePolicy(OverQuotaPolicy policy, bool notifyAndAllowExplicitlyConfigured, decimal warningThreshold)
    {
        OverQuotaPolicy = policy;
        NotifyAndAllowExplicitlyConfigured = notifyAndAllowExplicitlyConfigured;
        WarningThreshold = Math.Clamp(warningThreshold, 0, 1);
    }

    public void UpdateLimit(decimal amount, string currency, DateTimeOffset now, decimal? usedAmount = null,
        decimal? reservedAmount = null)
    {
        Amount = new Money(amount, currency).Validate().Amount;
        Currency = currency.Trim().ToUpperInvariant();
        if (usedAmount is { } used)
        {
            UsedAmount = new Money(used, Currency).Validate().Amount;
        }

        if (reservedAmount is { } reserved)
        {
            ReservedAmount = new Money(reserved, Currency).Validate().Amount;
        }

        CreatedAt = now;
    }

    public void RecordUsage(decimal amount, string currency)
    {
        if (!string.Equals(currency, Currency, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Budget usage currency must match the budget currency.");
        }

        UsedAmount += new Money(amount, currency).Validate().Amount;
    }

    public bool Allows(decimal additionalAmount) =>
        UsedAmount + ReservedAmount + additionalAmount <= Amount ||
        (OverQuotaPolicy == OverQuotaPolicy.NotifyAndAllow && NotifyAndAllowExplicitlyConfigured);

    public void Reserve(decimal amount)
    {
        ReservedAmount += new Money(amount, Currency).Validate().Amount;
    }

    public void Settle(decimal reservedAmount, decimal actualAmount)
    {
        ReservedAmount = Math.Max(0, ReservedAmount - reservedAmount);
        UsedAmount += new Money(actualAmount, Currency).Validate().Amount;
    }

    public void Release(decimal reservedAmount)
    {
        ReservedAmount = Math.Max(0, ReservedAmount - Math.Max(0, reservedAmount));
    }
}

public sealed class Quota : AggregateRoot
{
    public Quota(Guid id, string name, QuotaDimension dimension, QuotaPeriod period, decimal limit,
        Guid? organizationId, Guid? employeeId, Guid? workloadIdentityId, Guid? modelId, string? currency = null) : base(id)
    {
        Name = name;
        Dimension = dimension;
        Period = period;
        Limit = ValidateLimit(dimension, limit);
        OrganizationId = organizationId;
        EmployeeId = employeeId;
        WorkloadIdentityId = workloadIdentityId;
        ModelId = modelId;
        if (dimension == QuotaDimension.Amount)
        {
            var normalized = string.IsNullOrWhiteSpace(currency) ? "CNY" : currency.Trim().ToUpperInvariant();
            new Money(0, normalized).Validate();
            Currency = normalized;
        }
        OverQuotaPolicy = OverQuotaPolicy.Reject;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    private Quota() : base(Guid.NewGuid()) { }

    public string Name { get; private set; } = string.Empty;
    public QuotaDimension Dimension { get; private set; }
    public QuotaPeriod Period { get; private set; }
    public decimal Limit { get; private set; }
    public Guid? OrganizationId { get; private set; }
    public Guid? EmployeeId { get; private set; }
    public Guid? WorkloadIdentityId { get; private set; }
    public Guid? ModelId { get; private set; }
    public string? Currency { get; private set; }
    public int RequestRatePerMinute { get; private set; }
    public int TokenRatePerMinute { get; private set; }
    public int ConcurrencyLimit { get; private set; }
    public int QueueLimit { get; private set; }
    public OverQuotaPolicy OverQuotaPolicy { get; private set; }
    public bool NotifyAndAllowExplicitlyConfigured { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? CustomPeriodStart { get; private set; }
    public DateTimeOffset? CustomPeriodEnd { get; private set; }

    public void SetCustomPeriod(DateTimeOffset? start, DateTimeOffset? end)
    {
        if (start is null != (end is null))
        {
            throw new ArgumentException("Custom quota periods require both a start and end.");
        }

        if (start is { } from && end is { } to && to <= from)
        {
            throw new ArgumentException("The custom quota period end must be after its start.");
        }

        CustomPeriodStart = start;
        CustomPeriodEnd = end;
    }

    public void UpdateDefinition(string name, decimal limit, QuotaPeriod period, OverQuotaPolicy policy,
        bool notifyAndAllowExplicitlyConfigured)
    {
        Name = name;
        Limit = ValidateLimit(Dimension, limit);
        Period = period;
        OverQuotaPolicy = policy;
        NotifyAndAllowExplicitlyConfigured = notifyAndAllowExplicitlyConfigured;
    }

    public void ConfigureRates(int requestsPerMinute, int tokensPerMinute, int concurrencyLimit, int queueLimit,
        OverQuotaPolicy policy, bool notifyAndAllowExplicitlyConfigured)
    {
        RequestRatePerMinute = Math.Max(0, requestsPerMinute);
        TokenRatePerMinute = Math.Max(0, tokensPerMinute);
        ConcurrencyLimit = Math.Max(0, concurrencyLimit);
        QueueLimit = Math.Max(0, queueLimit);
        OverQuotaPolicy = policy;
        NotifyAndAllowExplicitlyConfigured = notifyAndAllowExplicitlyConfigured;
    }

    public bool IsExceeded(decimal used, decimal additional = 0) =>
        Limit > 0 && used + additional > Limit;

    public bool CanProceed(decimal used, decimal additional) =>
        !IsExceeded(used, additional) ||
        (OverQuotaPolicy == OverQuotaPolicy.NotifyAndAllow && NotifyAndAllowExplicitlyConfigured);

    private static decimal ValidateLimit(QuotaDimension dimension, decimal limit)
    {
        if (limit < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(limit));
        }

        if (dimension != QuotaDimension.Amount && limit != decimal.Truncate(limit))
        {
            throw new ArgumentException("Request and token quotas must use whole-number limits.", nameof(limit));
        }

        return limit;
    }
}

public sealed class QuotaUsage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid QuotaId { get; set; }
    public DateTimeOffset PeriodStart { get; set; }
    public DateTimeOffset PeriodEnd { get; set; }
    public long Used { get; set; }
    public decimal Reserved { get; set; }
    public uint RowVersion { get; set; }
    public Quota? Quota { get; set; }

    public void Reserve(decimal amount)
    {
        if (amount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Reserved quota usage cannot be negative.");
        }

        Reserved += amount;
    }

    public void Release(decimal amount)
    {
        Reserved = Math.Max(0, Reserved - Math.Max(0, amount));
    }
}

public sealed record QuotaDecision(bool Allowed, string Reason, long Used, long Limit, OverQuotaPolicy Policy)
{
    public static QuotaDecision Allow(long used, long limit, OverQuotaPolicy policy) =>
        new(true, "within-quota", used, limit, policy);

    public static QuotaDecision Deny(string reason, long used, long limit, OverQuotaPolicy policy) =>
        new(false, reason, used, limit, policy);
}

public sealed class ExchangeRate
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string BaseCurrency { get; set; } = "CNY";
    public string QuoteCurrency { get; set; } = "CNY";
    public decimal Rate { get; set; } = 1;
    public DateTimeOffset EffectiveAt { get; set; }
    public string? Source { get; set; }
}

public sealed class CostAllocationRule
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public Guid OrganizationId { get; set; }
    public string AllocationJson { get; set; } = "[]";
    public bool Enabled { get; set; } = true;
}

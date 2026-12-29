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
// Modified to lock exchange rates and normalized billable cost on call records (2026-12-25).
// Modified to associate call records with usage reservations (2026-12-29).

using Anex.Domain.Catalog;

namespace Anex.Domain.Telemetry;

public sealed class CallRecord : AggregateRoot
{
    public CallRecord(Guid id, string traceId, ModelProtocol protocol, string modelCode, int statusCode,
        DateTimeOffset startedAt, DateTimeOffset completedAt) : base(id)
    {
        TraceId = traceId;
        Protocol = protocol;
        ModelCode = modelCode;
        StatusCode = statusCode;
        StartedAt = startedAt.ToUniversalTime();
        CompletedAt = completedAt.ToUniversalTime();
        Success = statusCode is >= 200 and < 300;
    }

    private CallRecord() : base(Guid.NewGuid()) { }

    public string TraceId { get; private set; } = string.Empty;
    public Guid? ReservationId { get; private set; }
    public ModelProtocol Protocol { get; private set; }
    public string ModelCode { get; private set; } = string.Empty;
    public string UpstreamModelId { get; private set; } = string.Empty;
    public string? DeviceId { get; private set; }
    public Guid? EmployeeId { get; private set; }
    public Guid? WorkloadIdentityId { get; private set; }
    public Guid? SessionId { get; private set; }
    public Guid OrganizationId { get; private set; }
    public Guid? SupplierId { get; private set; }
    public string? SupplierName { get; private set; }
    public string? RouteDecisionJson { get; private set; }
    public int StatusCode { get; private set; }
    public bool Success { get; private set; }
    public string? ErrorCode { get; private set; }
    public string? ErrorCategory { get; private set; }
    public int RetryCount { get; private set; }
    public int FailoverCount { get; private set; }
    public long InputTokens { get; private set; }
    public long OutputTokens { get; private set; }
    public long CachedInputTokens { get; private set; }
    public long ReasoningTokens { get; private set; }
    public decimal EstimatedCost { get; private set; }
    public string Currency { get; private set; } = "CNY";
    public decimal? SupplierReportedCost { get; private set; }
    public string BaseCurrency { get; private set; } = "CNY";
    public decimal ExchangeRate { get; private set; } = 1m;
    public decimal NormalizedCost { get; private set; }
    public decimal NormalizedCachedSavings { get; private set; }
    public long FirstTokenLatencyMs { get; private set; }
    public long DurationMs { get; private set; }
    public bool TimedOut { get; private set; }
    public bool Cancelled { get; private set; }
    public DateTimeOffset StartedAt { get; private set; }
    public DateTimeOffset CompletedAt { get; private set; }
    public string? WorkspaceId { get; private set; }
    public string? AgentId { get; private set; }
    public string? ResourceId { get; private set; }
    public string? ResourceVersion { get; private set; }
    public string? IdempotencyKeyHash { get; private set; }

    public void SetIdentity(Guid? employeeId, Guid? workloadIdentityId, Guid? sessionId, Guid organizationId)
    {
        if (employeeId is null && workloadIdentityId is null)
        {
            throw new InvalidOperationException("Calls require an employee or workload identity.");
        }

        EmployeeId = employeeId;
        WorkloadIdentityId = workloadIdentityId;
        SessionId = sessionId;
        OrganizationId = organizationId;
    }

    public void SetRoute(Guid supplierId, string supplierName, string upstreamModelId, string decisionJson)
    {
        SupplierId = supplierId;
        SupplierName = supplierName;
        UpstreamModelId = upstreamModelId;
        RouteDecisionJson = decisionJson;
    }

    public void SetDevice(string? deviceId) => DeviceId = deviceId;

    public void SetReservation(Guid? reservationId) => ReservationId = reservationId;

    public void RecordUsage(long inputTokens, long outputTokens, long cachedInputTokens, long reasoningTokens,
        decimal estimatedCost, string currency, decimal? supplierReportedCost = null,
        decimal exchangeRate = 1m, string? baseCurrency = null, decimal cachedSavings = 0)
    {
        InputTokens = Math.Max(0, inputTokens);
        OutputTokens = Math.Max(0, outputTokens);
        CachedInputTokens = Math.Max(0, cachedInputTokens);
        ReasoningTokens = Math.Max(0, reasoningTokens);
        EstimatedCost = Math.Max(0, estimatedCost);
        new Money(EstimatedCost, currency).Validate();
        if (supplierReportedCost < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(supplierReportedCost), "Supplier-reported costs cannot be negative.");
        }

        if (exchangeRate <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(exchangeRate), "Exchange rates must be positive.");
        }

        var normalizedBase = string.IsNullOrWhiteSpace(baseCurrency) ? currency : baseCurrency;
        new Money(0, normalizedBase).Validate();
        Currency = currency.Trim().ToUpperInvariant();
        BaseCurrency = normalizedBase.Trim().ToUpperInvariant();
        ExchangeRate = exchangeRate;
        SupplierReportedCost = supplierReportedCost;
        NormalizedCost = (SupplierReportedCost ?? EstimatedCost) * exchangeRate;
        NormalizedCachedSavings = Math.Max(0, cachedSavings) * exchangeRate;
    }

    public void SetFailure(string? errorCode, string? category, int retryCount, int failoverCount,
        bool timedOut, bool cancelled)
    {
        ErrorCode = NormalizeError(errorCode);
        ErrorCategory = NormalizeError(category);
        RetryCount = retryCount;
        FailoverCount = failoverCount;
        TimedOut = timedOut;
        Cancelled = cancelled;
        if (!Success || timedOut || cancelled || ErrorCode is not null)
        {
            Success = false;
        }
    }

    private static string? NormalizeError(string? value) =>
        string.IsNullOrWhiteSpace(value) || value.Equals("none", StringComparison.OrdinalIgnoreCase)
            ? null
            : value;

    public void SetLatency(long firstTokenLatencyMs, long durationMs)
    {
        FirstTokenLatencyMs = Math.Max(0, firstTokenLatencyMs);
        DurationMs = Math.Max(0, durationMs);
    }
}

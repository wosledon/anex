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
// Modified to protect reservation state transitions with optimistic concurrency (2026-12-25).
// Modified to retain pending call metadata for durable settlement recovery (2026-12-29).

namespace Anex.Domain.Cost;

public sealed class UsageReservation : AggregateRoot
{
    public const string ReservedStatus = "Reserved";
    public const string SettledStatus = "Settled";
    public const string ReleasedStatus = "Released";

    public UsageReservation(Guid id, Guid organizationId, string traceId, DateTimeOffset createdAt,
        DateTimeOffset expiresAt, DateTimeOffset rateAt, string allocationsJson) : base(id)
    {
        if (string.IsNullOrWhiteSpace(traceId))
        {
            throw new ArgumentException("A trace identifier is required for usage reservations.", nameof(traceId));
        }

        if (expiresAt <= createdAt)
        {
            throw new ArgumentException("A usage reservation must expire after it is created.", nameof(expiresAt));
        }

        if (string.IsNullOrWhiteSpace(allocationsJson))
        {
            throw new ArgumentException("A usage reservation requires allocation details.", nameof(allocationsJson));
        }

        OrganizationId = organizationId;
        TraceId = traceId.Trim();
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
        RateAt = rateAt;
        AllocationsJson = allocationsJson;
        Status = ReservedStatus;
    }

    private UsageReservation() : base(Guid.NewGuid()) { }

    public Guid OrganizationId { get; private set; }
    public string TraceId { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset RateAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public string Status { get; private set; } = ReservedStatus;
    public string AllocationsJson { get; private set; } = "[]";
    public string? PendingCallJson { get; private set; }
    public string? PendingSettlementJson { get; private set; }
    public uint RowVersion { get; private set; }

    public bool IsReserved => Status == ReservedStatus;
    public bool HasPendingSettlement => !string.IsNullOrWhiteSpace(PendingCallJson) &&
        !string.IsNullOrWhiteSpace(PendingSettlementJson);

    public void MarkPendingSettlement(string callJson, string settlementJson)
    {
        if (!IsReserved)
        {
            throw new InvalidOperationException("Only active reservations can retain pending settlement.");
        }

        if (string.IsNullOrWhiteSpace(callJson) || string.IsNullOrWhiteSpace(settlementJson))
        {
            throw new ArgumentException("Pending call and settlement payloads are required.");
        }

        PendingCallJson = callJson;
        PendingSettlementJson = settlementJson;
    }

    public void Extend(DateTimeOffset expiresAt)
    {
        if (IsReserved && expiresAt > ExpiresAt)
        {
            ExpiresAt = expiresAt;
        }
    }

    public void Settle(DateTimeOffset now)
    {
        if (!IsReserved)
        {
            return;
        }

        Status = SettledStatus;
        CompletedAt = now;
        PendingCallJson = null;
        PendingSettlementJson = null;
    }

    public void Release(DateTimeOffset now)
    {
        if (!IsReserved)
        {
            return;
        }

        Status = ReleasedStatus;
        CompletedAt = now;
        PendingCallJson = null;
        PendingSettlementJson = null;
    }
}

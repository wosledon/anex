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

using Anex.Domain.Catalog;
using Anex.Domain.Iam;

namespace Anex.Domain.Routing;

public sealed class PersonalRoute : AggregateRoot
{
    public PersonalRoute(Guid id, Guid employeeId, string modelName, RouteStrategy strategy,
        Guid primarySupplierId, Guid primaryModelOfferId, Guid? fallbackSupplierId,
        Guid? fallbackModelOfferId) : base(id)
    {
        EmployeeId = employeeId;
        ModelName = Require(modelName, nameof(modelName));
        Strategy = strategy;
        PrimarySupplierId = primarySupplierId;
        PrimaryModelOfferId = primaryModelOfferId;
        FallbackSupplierId = fallbackSupplierId;
        FallbackModelOfferId = fallbackModelOfferId;
        Status = EntityStatus.Enabled;
        CreatedAt = DateTimeOffset.UtcNow;
        UpdatedAt = CreatedAt;
        if (fallbackSupplierId is null != fallbackModelOfferId is null)
        {
            throw new ArgumentException("A fallback supplier and model must be configured together.");
        }
    }

    private PersonalRoute() : base(Guid.NewGuid()) { }

    public Guid EmployeeId { get; private set; }
    public string ModelName { get; private set; } = string.Empty;
    public RouteStrategy Strategy { get; private set; }
    public Guid PrimarySupplierId { get; private set; }
    public Guid PrimaryModelOfferId { get; private set; }
    public Guid? FallbackSupplierId { get; private set; }
    public Guid? FallbackModelOfferId { get; private set; }
    public EntityStatus Status { get; private set; }
    public string? StopReason { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public User? Employee { get; private set; }
    public PersonalSupplier? PrimarySupplier { get; private set; }
    public PersonalModelOffer? PrimaryModelOffer { get; private set; }
    public PersonalSupplier? FallbackSupplier { get; private set; }
    public PersonalModelOffer? FallbackModelOffer { get; private set; }

    public bool IsUsable => Status == EntityStatus.Enabled && StopReason is null;

    public void Update(string modelName, RouteStrategy strategy, Guid primarySupplierId, Guid primaryModelOfferId,
        Guid? fallbackSupplierId, Guid? fallbackModelOfferId, DateTimeOffset now)
    {
        ModelName = Require(modelName, nameof(modelName));
        Strategy = strategy;
        PrimarySupplierId = primarySupplierId;
        PrimaryModelOfferId = primaryModelOfferId;
        FallbackSupplierId = fallbackSupplierId;
        FallbackModelOfferId = fallbackModelOfferId;
        UpdatedAt = now;
        if (fallbackSupplierId is null != fallbackModelOfferId is null)
        {
            throw new ArgumentException("A fallback supplier and model must be configured together.");
        }
    }

    public void SetEnabled(bool enabled, DateTimeOffset now)
    {
        Status = enabled ? EntityStatus.Enabled : EntityStatus.Disabled;
        if (enabled)
        {
            StopReason = null;
        }
        else
        {
            StopReason ??= "disabled-by-employee";
        }

        UpdatedAt = now;
    }

    public void Stop(string reason, DateTimeOffset now)
    {
        Status = EntityStatus.Disabled;
        StopReason = reason;
        UpdatedAt = now;
        Raise(new PersonalRouteStoppedEvent(Id, EmployeeId, reason, now));
    }

    public PersonalModelOffer SelectOffer(IReadOnlyList<PersonalModelOffer> offers, long inputTokens, long outputTokens)
    {
        var candidates = offers.Where(o => o.Status == EntityStatus.Enabled && HasPrice(o)).ToArray();
        if (Strategy != RouteStrategy.LowestCost || candidates.Length == 0)
        {
            return offers.OrderBy(o => o.Id == PrimaryModelOfferId ? 0 : 1).First();
        }

        return candidates.OrderBy(o => Estimate(o, inputTokens, outputTokens)).ThenBy(o => o.Id).First();
    }

    public static decimal Estimate(PersonalModelOffer offer, long inputTokens, long outputTokens) =>
        (inputTokens * offer.InputPricePerMillion + outputTokens * offer.OutputPricePerMillion) / 1_000_000m ?? 0;

    private static bool HasPrice(PersonalModelOffer offer) =>
        offer.InputPricePerMillion is not null && offer.OutputPricePerMillion is not null;

    private static string Require(string value, string parameter) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("A personal route model name is required.", parameter)
            : value.Trim();
}

public sealed record PersonalRouteStoppedEvent(Guid RouteId, Guid EmployeeId, string Reason, DateTimeOffset OccurredAt)
    : DomainEventBase(Guid.NewGuid(), OccurredAt);

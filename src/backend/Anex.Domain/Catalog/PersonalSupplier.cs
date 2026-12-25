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
// Modified to treat cached prices as requiring base input and output prices (2026-12-25).
// Modified to support cached input pricing on personal model offers (2026-12-25).
// Modified to update and disable personal model offers in place (2026-12-25).

using Anex.Domain.Iam;

namespace Anex.Domain.Catalog;

public sealed class PersonalSupplier : AggregateRoot
{
    public PersonalSupplier(Guid id, Guid employeeId, string name, ModelProtocol protocol, Uri endpoint,
        string authenticationMode, string encryptedSecret, bool isEnterpriseDefault = false) : base(id)
    {
        EmployeeId = employeeId;
        Name = Require(name, nameof(name));
        Protocol = protocol;
        Endpoint = endpoint ?? throw new ArgumentNullException(nameof(endpoint));
        AuthenticationMode = authenticationMode;
        EncryptedSecret = encryptedSecret;
        IsEnterpriseDefault = isEnterpriseDefault;
        Status = EntityStatus.Enabled;
        Healthy = true;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    private PersonalSupplier() : base(Guid.NewGuid()) { }

    public Guid EmployeeId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public ModelProtocol Protocol { get; private set; }
    public Uri Endpoint { get; private set; } = null!;
    public string? Region { get; private set; }
    public string AuthenticationMode { get; private set; } = string.Empty;
    public string EncryptedSecret { get; private set; } = string.Empty;
    public bool IsEnterpriseDefault { get; private set; }
    public bool PolicyConfirmed { get; private set; }
    public bool ZeroDataRetention { get; private set; }
    public EntityStatus Status { get; private set; }
    public bool Healthy { get; private set; }
    public double AverageLatencyMs { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public DateTimeOffset? LastCheckedAt { get; private set; }
    public User? Employee { get; private set; }
    public ICollection<PersonalModelOffer> Models { get; private set; } = [];

    public bool CanDelete(DateTimeOffset now, int activeRouteCount)
    {
        if (IsEnterpriseDefault || activeRouteCount > 0)
        {
            return false;
        }

        return Status == EntityStatus.Disabled || Status == EntityStatus.Enabled;
    }

    public void UpdateConnection(string name, Uri endpoint, string authenticationMode, string? region,
        EntityStatus status, bool policyConfirmed, DateTimeOffset now)
    {
        Name = Require(name, nameof(name));
        Endpoint = endpoint;
        Region = region;
        AuthenticationMode = authenticationMode;
        PolicyConfirmed = policyConfirmed;
        Status = status;
        UpdatedAt = now;
    }

    public void ReplaceModels()
    {
        Models.Clear();
    }

    public void ReplaceCredential(string encryptedSecret, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(encryptedSecret))
        {
            throw new ArgumentException("A credential is required.", nameof(encryptedSecret));
        }

        EncryptedSecret = encryptedSecret;
        UpdatedAt = now;
    }

    public void ConfirmPolicy(bool zeroDataRetention, DateTimeOffset now)
    {
        PolicyConfirmed = true;
        ZeroDataRetention = zeroDataRetention;
        UpdatedAt = now;
    }

    public PersonalModelOffer AddModel(string modelName, string upstreamModelId, decimal? inputPrice, decimal? outputPrice,
        string currency, int contextLength, decimal? cachedInputPrice = null)
    {
        if (string.IsNullOrWhiteSpace(modelName))
        {
            throw new ArgumentException("A personal model name is required.", nameof(modelName));
        }

        var normalizedCurrency = ValidatePrice(inputPrice, outputPrice, cachedInputPrice, currency);
        var offer = new PersonalModelOffer
        {
            Id = Guid.NewGuid(),
            SupplierId = Id,
            ModelName = modelName.Trim(),
            UpstreamModelId = upstreamModelId,
            InputPricePerMillion = inputPrice,
            OutputPricePerMillion = outputPrice,
            CachedInputPerMillion = cachedInputPrice,
            Currency = normalizedCurrency,
            ContextLength = contextLength
        };
        Models.Add(offer);
        return offer;
    }

    public static string ValidatePrice(decimal? inputPrice, decimal? outputPrice, decimal? cachedInputPrice, string currency)
    {
        if (inputPrice < 0 || outputPrice < 0 || cachedInputPrice < 0)
        {
            throw new ArgumentException("Personal model prices cannot be negative.", nameof(inputPrice));
        }

        if (cachedInputPrice is not null && (inputPrice is null || outputPrice is null))
        {
            throw new ArgumentException("A cached input price requires input and output prices.", nameof(cachedInputPrice));
        }

        var normalizedCurrency = string.IsNullOrWhiteSpace(currency) ? "CNY" : currency.Trim().ToUpperInvariant();
        if (inputPrice is not null || outputPrice is not null)
        {
            new Money(inputPrice ?? 0, normalizedCurrency).Validate();
        }

        return normalizedCurrency;
    }

    public void Disable(DateTimeOffset now)
    {
        Status = EntityStatus.Disabled;
        UpdatedAt = now;
    }

    public void SetHealth(bool healthy, double latency, DateTimeOffset now)
    {
        Healthy = healthy;
        AverageLatencyMs = Math.Max(0, latency);
        LastCheckedAt = now;
    }

    private static string Require(string value, string parameter) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("Personal supplier identity is required.", parameter)
            : value.Trim();
}

public sealed class PersonalModelOffer
{
    public Guid Id { get; set; }
    public Guid SupplierId { get; set; }
    public string ModelName { get; set; } = string.Empty;
    public string UpstreamModelId { get; set; } = string.Empty;
    public decimal? InputPricePerMillion { get; set; }
    public decimal? OutputPricePerMillion { get; set; }
    public decimal? CachedInputPerMillion { get; set; }
    public string Currency { get; set; } = "CNY";
    public int ContextLength { get; set; }
    public EntityStatus Status { get; set; } = EntityStatus.Enabled;

    public void Update(string modelName, string upstreamModelId, decimal? inputPrice, decimal? outputPrice,
        string currency, int contextLength, decimal? cachedInputPrice = null)
    {
        if (string.IsNullOrWhiteSpace(modelName))
        {
            throw new ArgumentException("A personal model name is required.", nameof(modelName));
        }

        Currency = PersonalSupplier.ValidatePrice(inputPrice, outputPrice, cachedInputPrice, currency);
        ModelName = modelName.Trim();
        UpstreamModelId = upstreamModelId;
        InputPricePerMillion = inputPrice;
        OutputPricePerMillion = outputPrice;
        CachedInputPerMillion = cachedInputPrice;
        ContextLength = contextLength;
        Status = EntityStatus.Enabled;
    }

    public void Disable() => Status = EntityStatus.Disabled;
}

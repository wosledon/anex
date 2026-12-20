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

namespace Anex.Domain.Catalog;

[Flags]
public enum ModelCapabilities
{
    None = 0,
    Text = 1,
    Multimodal = 2,
    ToolCalling = 4,
    StructuredOutput = 8,
    Embedding = 16,
    Rerank = 32,
    Streaming = 64,
    Caching = 128
}

public sealed record Money(decimal Amount, string Currency)
{
    public Money Validate()
    {
        if (Amount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(Amount), "Monetary amounts cannot be negative.");
        }

        if (string.IsNullOrWhiteSpace(Currency) || Currency.Length != 3)
        {
            throw new ArgumentException("A three-letter ISO currency code is required.", nameof(Currency));
        }

        return this;
    }
}

public sealed class ModelDefinition : AggregateRoot
{
    public ModelDefinition(Guid id, string code, string displayName, Guid supplierId, ModelProtocol protocol,
        string upstreamModelId, ModelCapabilities capabilities, int contextLength, int maxOutputTokens)
        : base(id)
    {
        Code = Require(code, nameof(code));
        DisplayName = Require(displayName, nameof(displayName));
        SupplierId = supplierId;
        Protocol = protocol;
        UpstreamModelId = Require(upstreamModelId, nameof(upstreamModelId));
        Capabilities = capabilities;
        ContextLength = RequirePositive(contextLength, nameof(contextLength));
        MaxOutputTokens = RequirePositive(maxOutputTokens, nameof(maxOutputTokens));
        Status = EntityStatus.Enabled;
        Version = "1";
        ConfigurationSource = "Custom";
    }

    private ModelDefinition() : base(Guid.NewGuid()) { }

    public string Code { get; private set; } = string.Empty;
    public string DisplayName { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public Guid SupplierId { get; private set; }
    public ModelProtocol Protocol { get; private set; }
    public string UpstreamModelId { get; private set; } = string.Empty;
    public ModelCapabilities Capabilities { get; private set; }
    public int ContextLength { get; private set; }
    public int MaxOutputTokens { get; private set; }
    public string Version { get; private set; } = string.Empty;
    public EntityStatus Status { get; private set; }
    public string ConfigurationSource { get; private set; } = string.Empty;
    public bool IsCustomOverride { get; set; }
    public double AverageLatencyMs { get; set; }
    public double SuccessRate { get; set; } = 1;
    public DateTimeOffset UpdatedAt { get; private set; }
    public Supplier? Supplier { get; private set; }
    public ICollection<ModelAlias> Aliases { get; private set; } = [];
    public ICollection<ModelPrice> Prices { get; private set; } = [];

    public bool Supports(ModelCapabilities capability) => (Capabilities & capability) == capability;

    public void Update(string displayName, string? description, ModelProtocol protocol, string upstreamModelId,
        ModelCapabilities capabilities, int contextLength, int maxOutputTokens, DateTimeOffset now)
    {
        DisplayName = Require(displayName, nameof(displayName));
        Description = description;
        Protocol = protocol;
        UpstreamModelId = Require(upstreamModelId, nameof(upstreamModelId));
        Capabilities = capabilities;
        ContextLength = RequirePositive(contextLength, nameof(contextLength));
        MaxOutputTokens = RequirePositive(maxOutputTokens, nameof(maxOutputTokens));
        UpdatedAt = now;
        Raise(new ModelChangedEvent(Id, now));
    }

    public void SetConfigurationSource(string source) => ConfigurationSource = source;

    public void Rename(string code, string displayName, string version, DateTimeOffset now)
    {
        Code = Require(code, nameof(code));
        DisplayName = Require(displayName, nameof(displayName));
        Version = string.IsNullOrWhiteSpace(version) ? "1" : version;
        UpdatedAt = now;
        Raise(new ModelChangedEvent(Id, now));
    }

    public void ReplaceAliases(IEnumerable<string> aliases)
    {
        Aliases.Clear();
        foreach (var alias in aliases.Distinct().Where(a => !string.IsNullOrWhiteSpace(a)))
        {
            Aliases.Add(new ModelAlias { ModelId = Id, Alias = alias });
        }
    }

    public void SetStatus(EntityStatus status, DateTimeOffset now)
    {
        Status = status;
        UpdatedAt = now;
        Raise(new ModelChangedEvent(Id, now));
    }

    public void AddPrice(decimal inputPerMillion, decimal outputPerMillion, string currency,
        DateTimeOffset effectiveFrom, decimal? cachedInputPerMillion = null)
    {
        var price = new ModelPrice
        {
            Id = Guid.NewGuid(),
            ModelId = Id,
            InputPerMillion = inputPerMillion,
            OutputPerMillion = outputPerMillion,
            CachedInputPerMillion = cachedInputPerMillion,
            Currency = currency,
            EffectiveFrom = effectiveFrom
        };
        price.Validate();
        Prices.Add(price);
    }

    public ModelPrice? PriceAt(DateTimeOffset at) =>
        Prices.Where(p => p.EffectiveFrom <= at).OrderByDescending(p => p.EffectiveFrom).FirstOrDefault();

    private static string Require(string value, string parameter) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("Model identity is required.", parameter)
            : value.Trim();

    private static int RequirePositive(int value, string parameter) =>
        value <= 0 ? throw new ArgumentOutOfRangeException(parameter, "Value must be positive.") : value;
}

public sealed class ModelAlias
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ModelId { get; set; }
    public string Alias { get; set; } = string.Empty;
}

public sealed class ModelPrice
{
    public Guid Id { get; set; }
    public Guid ModelId { get; set; }
    public decimal InputPerMillion { get; set; }
    public decimal OutputPerMillion { get; set; }
    public decimal? CachedInputPerMillion { get; set; }
    public string Currency { get; set; } = "CNY";
    public DateTimeOffset EffectiveFrom { get; set; }

    public void Validate()
    {
        if (InputPerMillion < 0 || OutputPerMillion < 0 || CachedInputPerMillion < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(InputPerMillion), "Prices cannot be negative.");
        }

        new Money(InputPerMillion, Currency).Validate();
    }
}

public sealed record ModelChangedEvent(Guid ModelId, DateTimeOffset OccurredAt) : DomainEventBase(Guid.NewGuid(), OccurredAt);

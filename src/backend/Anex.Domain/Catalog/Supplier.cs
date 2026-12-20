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

public sealed class Supplier : AggregateRoot
{
    public Supplier(Guid id, string name, ModelProtocol protocol, Uri endpoint, string authenticationMode,
        bool zeroDataRetention = false) : base(id)
    {
        Name = Require(name, nameof(name));
        Protocol = protocol;
        Endpoint = endpoint ?? throw new ArgumentNullException(nameof(endpoint));
        if (endpoint.Scheme != Uri.UriSchemeHttps && endpoint.Scheme != Uri.UriSchemeHttp)
        {
            throw new ArgumentException("The supplier endpoint must be HTTP(S).", nameof(endpoint));
        }

        AuthenticationMode = Require(authenticationMode, nameof(authenticationMode));
        ZeroDataRetention = zeroDataRetention;
        Status = EntityStatus.Enabled;
    }

    private Supplier() : base(Guid.NewGuid()) { }

    public string Name { get; private set; } = string.Empty;
    public ModelProtocol Protocol { get; private set; }
    public Uri Endpoint { get; private set; } = null!;
    public string? Region { get; private set; }
    public string AuthenticationMode { get; private set; } = string.Empty;
    public bool ZeroDataRetention { get; private set; }
    public EntityStatus Status { get; private set; }
    public bool Healthy { get; private set; }
    public DateTimeOffset? LastCheckedAt { get; private set; }
    public double ErrorRate { get; private set; }
    public double AverageLatencyMs { get; private set; }
    public string DataPolicySummary { get; private set; } = string.Empty;
    public string? CredentialReference { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public ICollection<SupplierCredential> Credentials { get; private set; } = [];
    public ICollection<ModelDefinition> Models { get; private set; } = [];

    public void AddCredential(Guid credentialId, string encryptedSecret, string? secretReference,
        Uri endpoint, string? region)
    {
        Credentials.Add(new SupplierCredential(credentialId, Id, encryptedSecret, secretReference, endpoint, region)
        {
            AuthenticationMode = AuthenticationMode
        });
    }

    public void SetHealth(bool healthy, double errorRate, double averageLatencyMs, DateTimeOffset now)
    {
        Healthy = healthy;
        ErrorRate = Math.Clamp(errorRate, 0, 1);
        AverageLatencyMs = Math.Max(0, averageLatencyMs);
        LastCheckedAt = now;
    }

    public void UpdateConnection(string name, Uri endpoint, string? region, string authenticationMode,
        EntityStatus status, string? dataPolicySummary, bool zeroDataRetention, DateTimeOffset now)
    {
        Name = Require(name, nameof(name));
        Endpoint = endpoint;
        Region = region;
        AuthenticationMode = Require(authenticationMode, nameof(authenticationMode));
        Status = status;
        DataPolicySummary = dataPolicySummary ?? DataPolicySummary;
        ZeroDataRetention = zeroDataRetention;
        UpdatedAt = now;
        Raise(new SupplierChangedEvent(Id, now));
    }

    public void SetStatus(EntityStatus status, DateTimeOffset now)
    {
        Status = status;
        UpdatedAt = now;
        Raise(new SupplierChangedEvent(Id, now));
    }

    public void UpdatePolicy(string summary, bool zeroDataRetention, DateTimeOffset now)
    {
        DataPolicySummary = summary;
        ZeroDataRetention = zeroDataRetention;
        UpdatedAt = now;
    }

    private static string Require(string value, string parameter) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("Supplier identity is required.", parameter)
            : value.Trim();
}

public sealed class SupplierCredential : AggregateRoot
{
    public SupplierCredential(Guid id, Guid supplierId, string encryptedSecret, string? secretReference,
        Uri endpoint, string? region) : base(id)
    {
        if (string.IsNullOrWhiteSpace(encryptedSecret) && string.IsNullOrWhiteSpace(secretReference))
        {
            throw new ArgumentException("An encrypted secret or external reference is required.");
        }

        SupplierId = supplierId;
        EncryptedSecret = encryptedSecret;
        SecretReference = secretReference;
        Endpoint = endpoint;
        Region = region;
        Status = EntityStatus.Enabled;
    }

    private SupplierCredential() : base(Guid.NewGuid()) { }

    public Guid SupplierId { get; private set; }
    public string Name { get; set; } = string.Empty;
    public string AuthenticationMode { get; set; } = "BearerToken";
    public string EncryptedSecret { get; private set; } = string.Empty;
    public string? SecretReference { get; private set; }
    public Uri Endpoint { get; private set; } = null!;
    public string? Region { get; private set; }
    public EntityStatus Status { get; private set; }
    public int UsageCount { get; private set; }
    public DateTimeOffset? LastUsedAt { get; private set; }
    public Supplier? Supplier { get; private set; }

    public void Replace(string encryptedSecret, string? secretReference)
    {
        EncryptedSecret = encryptedSecret;
        SecretReference = secretReference;
    }

    public void RecordUse(DateTimeOffset now)
    {
        UsageCount++;
        LastUsedAt = now;
    }

    public void Disable()
    {
        Status = EntityStatus.Disabled;
    }
}

public sealed record SupplierChangedEvent(Guid SupplierId, DateTimeOffset OccurredAt) : DomainEventBase(Guid.NewGuid(), OccurredAt);

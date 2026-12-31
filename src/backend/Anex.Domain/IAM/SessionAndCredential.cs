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

// Modified to retain the selected identity provider and verified authentication context (2026-12-24).
// Modified to persist authentication time for the issued session (2026-12-24).
// Modified to snapshot the authentication methods for each individual session (2026-12-31).

namespace Anex.Domain.Iam;

public sealed class Device : AggregateRoot
{
    public Device(Guid id, string identifier, string clientType, string? displayName, string? operatingSystem)
        : base(id)
    {
        Identifier = Require(identifier, nameof(identifier));
        ClientType = Require(clientType, nameof(clientType));
        DisplayName = displayName;
        OperatingSystem = operatingSystem;
        FirstSeenAt = DateTimeOffset.UtcNow;
        LastSeenAt = FirstSeenAt;
        Status = EntityStatus.Enabled;
    }

    private Device() : base(Guid.NewGuid()) { }

    public string Identifier { get; private set; } = string.Empty;
    public string ClientType { get; private set; } = string.Empty;
    public string? DisplayName { get; private set; }
    public string? OperatingSystem { get; private set; }
    public string? LocationHash { get; private set; }
    public DateTimeOffset FirstSeenAt { get; private set; }
    public DateTimeOffset LastSeenAt { get; private set; }
    public EntityStatus Status { get; private set; }

    public void Touch(DateTimeOffset now)
    {
        LastSeenAt = now;
    }

    public void Revoke(DateTimeOffset now)
    {
        Status = EntityStatus.Disabled;
        LastSeenAt = now;
    }

    private static string Require(string value, string parameter)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Device identity is required.", parameter);
        }

        return value.Trim();
    }
}

public sealed class Session : AggregateRoot
{
    public Session(Guid id, Guid userId, Guid deviceId, Guid organizationId, string clientId,
        string scopes, DateTimeOffset accessExpiresAt, DateTimeOffset refreshExpiresAt,
        DateTimeOffset? authenticationTime = null, IReadOnlyCollection<string>? authenticationMethods = null)
        : base(id)
    {
        UserId = userId;
        DeviceId = deviceId;
        OrganizationId = organizationId;
        ClientId = Require(clientId, nameof(clientId));
        Scopes = Require(scopes, nameof(scopes));
        AccessExpiresAt = accessExpiresAt;
        RefreshExpiresAt = refreshExpiresAt;
        AuthenticationTime = authenticationTime?.ToUniversalTime();
        AuthenticationMethods = authenticationMethods is { Count: > 0 }
            ? string.Join(',', authenticationMethods.Where(method => !string.IsNullOrWhiteSpace(method)).Select(method => method.Trim()).Distinct())
            : null;
        StartedAt = DateTimeOffset.UtcNow;
        LastActivityAt = StartedAt;
        Status = EntityStatus.Enabled;
    }

    private Session() : base(Guid.NewGuid()) { }

    public Guid UserId { get; private set; }
    public Guid DeviceId { get; private set; }
    public Guid OrganizationId { get; private set; }
    public string ClientId { get; private set; } = string.Empty;
    public string Scopes { get; private set; } = string.Empty;
    public DateTimeOffset? AuthenticationTime { get; private set; }
    public string? AuthenticationMethods { get; private set; }
    public DateTimeOffset StartedAt { get; private set; }
    public DateTimeOffset AccessExpiresAt { get; private set; }
    public DateTimeOffset RefreshExpiresAt { get; private set; }
    public DateTimeOffset LastActivityAt { get; private set; }
    public EntityStatus Status { get; private set; }
    public string? RevocationReason { get; private set; }
    public int RefreshCount { get; private set; }
    public int ReplayCount { get; private set; }

    public User? User { get; private set; }
    public Device? Device { get; private set; }
    public ICollection<RefreshToken> RefreshTokens { get; private set; } = [];

    public bool IsActive(DateTimeOffset now) =>
        Status == EntityStatus.Enabled && now < RefreshExpiresAt;

    public IReadOnlyList<string> GetAuthenticationMethods() => string.IsNullOrWhiteSpace(AuthenticationMethods)
        ? [] : AuthenticationMethods.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public bool HasScope(string scope) =>
        Scopes.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Contains(scope);

    public void RotateAccessToken(DateTimeOffset now, DateTimeOffset expiresAt)
    {
        EnsureActive(now);
        AccessExpiresAt = expiresAt;
        LastActivityAt = now;
        RefreshCount++;
    }

    public void Touch(DateTimeOffset now)
    {
        EnsureActive(now);
        LastActivityAt = now;
    }

    public void Revoke(DateTimeOffset now, string reason)
    {
        Status = EntityStatus.Disabled;
        RevocationReason = reason;
        LastActivityAt = now;
        foreach (var token in RefreshTokens.Where(t => t.Status == EntityStatus.Enabled))
        {
            token.Revoke(now, reason);
        }

        Raise(new SessionRevokedEvent(Id, DeviceId, UserId, reason, now));
    }

    public void RecordReplay(DateTimeOffset now)
    {
        ReplayCount++;
        Revoke(now, "refresh-token-replay");
    }

    private void EnsureActive(DateTimeOffset now)
    {
        if (!IsActive(now))
        {
            throw new InvalidOperationException("The device session is no longer active.");
        }
    }

    private static string Require(string value, string parameter)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Session identity is required.", parameter);
        }

        return value;
    }
}

public sealed class RefreshToken : AggregateRoot
{
    public RefreshToken(Guid id, Guid sessionId, string tokenHash, DateTimeOffset expiresAt)
        : base(id)
    {
        if (string.IsNullOrWhiteSpace(tokenHash))
        {
            throw new ArgumentException("Only token hashes may be persisted.", nameof(tokenHash));
        }

        SessionId = sessionId;
        TokenHash = tokenHash;
        ExpiresAt = expiresAt;
        IssuedAt = DateTimeOffset.UtcNow;
        Status = EntityStatus.Enabled;
    }

    private RefreshToken() : base(Guid.NewGuid()) { }

    public Guid SessionId { get; private set; }
    public string TokenHash { get; private set; } = string.Empty;
    public DateTimeOffset IssuedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public EntityStatus Status { get; private set; }
    public Guid? ReplacedById { get; private set; }
    public string? RevocationReason { get; private set; }
    public DateTimeOffset? ConsumedAt { get; private set; }
    public uint RowVersion { get; private set; }

    public Session? Session { get; private set; }

    public void Consume(Guid replacementId, DateTimeOffset now)
    {
        if (Status != EntityStatus.Enabled)
        {
            throw new InvalidOperationException("A refresh token may be consumed only once.");
        }

        if (now >= ExpiresAt)
        {
            throw new InvalidOperationException("The refresh token has expired.");
        }

        Status = EntityStatus.Disabled;
        ConsumedAt = now;
        ReplacedById = replacementId;
        RevocationReason = "rotated";
    }

    public void Revoke(DateTimeOffset now, string reason)
    {
        Status = EntityStatus.Disabled;
        RevocationReason = reason;
        ConsumedAt ??= now;
    }
}

public sealed class WorkloadIdentity : AggregateRoot
{
    public WorkloadIdentity(Guid id, string name, Guid ownerUserId, Guid organizationId, string certificateThumbprint)
        : base(id)
    {
        Name = Require(name, nameof(name));
        OwnerUserId = ownerUserId;
        OrganizationId = organizationId;
        CertificateThumbprint = certificateThumbprint;
        CreatedAt = DateTimeOffset.UtcNow;
        Status = EntityStatus.Enabled;
    }

    private WorkloadIdentity() : base(Guid.NewGuid()) { }

    public string Name { get; private set; } = string.Empty;
    public Guid OwnerUserId { get; private set; }
    public Guid OrganizationId { get; private set; }
    public string CertificateThumbprint { get; private set; } = string.Empty;
    public Guid? QuotaId { get; set; }
    public EntityStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? LastUsedAt { get; private set; }

    public void Update(string name, Guid organizationId, Guid? quotaId)
    {
        Name = Require(name, nameof(name));
        OrganizationId = organizationId;
        QuotaId = quotaId;
    }

    public void RotateCertificate(string certificateThumbprint, DateTimeOffset now)
    {
        CertificateThumbprint = certificateThumbprint;
        LastUsedAt = now;
    }

    public void Disable(DateTimeOffset now)
    {
        Status = EntityStatus.Disabled;
        LastUsedAt = now;
    }

    private static string Require(string value, string parameter)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Workload identity is required.", parameter);
        }

        return value.Trim();
    }
}

public sealed class AuthorizationRequest : AggregateRoot
{
    public AuthorizationRequest(Guid id, string clientId, string? deviceId, string redirectUri,
        string codeChallenge, string codeChallengeMethod, string scopes, DateTimeOffset expiresAt,
        string protectedCodeVerifier, string nonce, bool deviceFlow = false, string providerId = "company")
        : base(id)
    {
        ClientId = clientId;
        DeviceId = deviceId;
        RedirectUri = redirectUri;
        CodeChallenge = codeChallenge;
        CodeChallengeMethod = codeChallengeMethod;
        Scopes = scopes;
        ProtectedCodeVerifier = protectedCodeVerifier;
        Nonce = nonce;
        ExpiresAt = expiresAt;
        DeviceFlow = deviceFlow;
        ProviderId = string.IsNullOrWhiteSpace(providerId) ? "company" : providerId.Trim();
        CreatedAt = DateTimeOffset.UtcNow;
        Status = EntityStatus.Enabled;
    }

    private AuthorizationRequest() : base(Guid.NewGuid()) { }

    public string ClientId { get; private set; } = string.Empty;
    public string? DeviceId { get; private set; }
    public string RedirectUri { get; private set; } = string.Empty;
    public string CodeChallenge { get; private set; } = string.Empty;
    public string CodeChallengeMethod { get; private set; } = string.Empty;
    public string ProtectedCodeVerifier { get; private set; } = string.Empty;
    public string Nonce { get; private set; } = string.Empty;
    public string Scopes { get; private set; } = string.Empty;
    public string? AuthorizationCodeHash { get; private set; }
    public string? UserCodeHash { get; private set; }
    public string? DeviceCodeHash { get; private set; }
    public Guid? UserId { get; private set; }
    public string? StateHash { get; private set; }
    public string? StateValue { get; private set; }
    public string? NonceHash { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public EntityStatus Status { get; private set; }
    public bool DeviceFlow { get; private set; }
    public string ProviderId { get; private set; } = "company";
    public string? AuthenticationMethods { get; private set; }
    public DateTimeOffset? AuthenticationTime { get; private set; }
    public uint RowVersion { get; private set; }

    public void AttachState(string stateHash)
    {
        StateHash = stateHash;
    }

    public void AttachStateValue(string state)
    {
        StateValue = state;
    }

    public void AttachUserCode(string userCodeHash)
    {
        UserCodeHash = userCodeHash;
    }

    public void AttachDeviceCode(string deviceCodeHash)
    {
        DeviceCodeHash = deviceCodeHash;
    }

    public void Approve(Guid userId, string authorizationCodeHash, string? userCodeHash,
        string? stateHash, string? nonceHash, DateTimeOffset now,
        IReadOnlyCollection<string>? authenticationMethods = null, DateTimeOffset? authenticationTime = null)
    {
        if (Status != EntityStatus.Enabled || now >= ExpiresAt)
        {
            throw new InvalidOperationException("The authorization request is not pending.");
        }

        UserId = userId;
        AuthorizationCodeHash = authorizationCodeHash;
        UserCodeHash = userCodeHash;
        StateHash = stateHash;
        NonceHash = nonceHash;
        AuthenticationMethods = authenticationMethods is { Count: > 0 }
            ? string.Join(',', authenticationMethods)
            : "oidc";
        AuthenticationTime = authenticationTime ?? now;
    }

    public void Complete(DateTimeOffset now)
    {
        if (Status != EntityStatus.Enabled || now >= ExpiresAt)
        {
            throw new InvalidOperationException("The authorization request is no longer pending.");
        }

        Status = EntityStatus.Disabled;
        ExpiresAt = now;
    }
}

public sealed record SessionRevokedEvent(Guid SessionId, Guid DeviceId, Guid UserId, string Reason, DateTimeOffset OccurredAt)
    : DomainEventBase(Guid.NewGuid(), OccurredAt);

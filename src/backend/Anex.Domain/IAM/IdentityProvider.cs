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

using System.Text.RegularExpressions;

namespace Anex.Domain.Iam;

public sealed partial class IdentityProvider : AggregateRoot
{
    public const string OidcKind = "Oidc";
    public const string FeishuKind = "Feishu";
    public const string DingTalkKind = "DingTalk";

    public IdentityProvider(Guid id, string providerId, string displayName, string kind, string clientId,
        string? protectedClientSecret, string? authority, string? scopes, bool enabled, int sortOrder,
        string? tenantRestriction, string? subjectClaim, string? emailClaim, string? displayNameClaim,
        DateTimeOffset now) : base(id)
    {
        ProviderId = NormalizeProviderId(providerId);
        Kind = NormalizeKind(kind);
        DisplayName = Require(displayName, nameof(displayName), 128);
        ClientId = Require(clientId, nameof(clientId), 256);
        ProtectedClientSecret = NormalizeOptional(protectedClientSecret, 4096);
        Authority = NormalizeAuthority(authority, Kind);
        Scopes = NormalizeOptional(scopes, 1024);
        Enabled = enabled;
        SortOrder = Math.Max(0, sortOrder);
        TenantRestriction = NormalizeOptional(tenantRestriction, 256);
        SubjectClaim = NormalizeOptional(subjectClaim, 128);
        EmailClaim = NormalizeOptional(emailClaim, 128);
        DisplayNameClaim = NormalizeOptional(displayNameClaim, 128);
        CreatedAt = now;
        UpdatedAt = now;
        ValidateSecretRequirement();
    }

    private IdentityProvider() : base(Guid.NewGuid()) { }

    public string ProviderId { get; private set; } = string.Empty;
    public string DisplayName { get; private set; } = string.Empty;
    public string Kind { get; private set; } = string.Empty;
    public string ClientId { get; private set; } = string.Empty;
    public string? ProtectedClientSecret { get; private set; }
    public string? Authority { get; private set; }
    public string? Scopes { get; private set; }
    public string? TenantRestriction { get; private set; }
    public string? SubjectClaim { get; private set; }
    public string? EmailClaim { get; private set; }
    public string? DisplayNameClaim { get; private set; }
    public bool Enabled { get; private set; }
    public int SortOrder { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public bool SecretConfigured => !string.IsNullOrWhiteSpace(ProtectedClientSecret);

    public void Update(string displayName, string kind, string clientId, string? protectedClientSecret,
        string? authority, string? scopes, bool enabled, int sortOrder, string? tenantRestriction,
        string? subjectClaim, string? emailClaim, string? displayNameClaim, DateTimeOffset now)
    {
        Kind = NormalizeKind(kind);
        DisplayName = Require(displayName, nameof(displayName), 128);
        ClientId = Require(clientId, nameof(clientId), 256);
        if (!string.IsNullOrWhiteSpace(protectedClientSecret))
        {
            ProtectedClientSecret = NormalizeOptional(protectedClientSecret, 4096);
        }

        Authority = NormalizeAuthority(authority, Kind);
        Scopes = NormalizeOptional(scopes, 1024);
        Enabled = enabled;
        SortOrder = Math.Max(0, sortOrder);
        TenantRestriction = NormalizeOptional(tenantRestriction, 256);
        SubjectClaim = NormalizeOptional(subjectClaim, 128);
        EmailClaim = NormalizeOptional(emailClaim, 128);
        DisplayNameClaim = NormalizeOptional(displayNameClaim, 128);
        UpdatedAt = now;
        ValidateSecretRequirement();
    }

    public void SetEnabled(bool enabled, DateTimeOffset now)
    {
        Enabled = enabled;
        UpdatedAt = now;
    }

    public void SetSortOrder(int sortOrder, DateTimeOffset now)
    {
        SortOrder = Math.Max(0, sortOrder);
        UpdatedAt = now;
    }

    public static string NormalizeProviderId(string providerId)
    {
        var value = Require(providerId, nameof(providerId), 64).ToLowerInvariant();
        if (!ProviderIdPattern().IsMatch(value))
        {
            throw new ArgumentException("Provider ID must contain only letters, digits, and hyphens.", nameof(providerId));
        }

        return value;
    }

    private void ValidateSecretRequirement()
    {
        if (!Kind.Equals(OidcKind, StringComparison.OrdinalIgnoreCase) && !SecretConfigured)
        {
            throw new ArgumentException("A client secret is required for this identity provider kind.", nameof(ProtectedClientSecret));
        }
    }

    private static string NormalizeKind(string kind)
    {
        var value = Require(kind, nameof(kind), 32);
        if (value.Equals(OidcKind, StringComparison.OrdinalIgnoreCase)) return OidcKind;
        if (value.Equals(FeishuKind, StringComparison.OrdinalIgnoreCase)) return FeishuKind;
        if (value.Equals(DingTalkKind, StringComparison.OrdinalIgnoreCase)) return DingTalkKind;
        throw new ArgumentException("Identity provider kind must be Oidc, Feishu, or DingTalk.", nameof(kind));
    }

    private static string? NormalizeAuthority(string? authority, string kind)
    {
        var value = NormalizeOptional(authority, 512);
        if (!kind.Equals(OidcKind, StringComparison.OrdinalIgnoreCase))
        {
            return value;
        }

        if (value is null || !Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && !(uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback)))
        {
            throw new ArgumentException("OIDC providers require an HTTPS Authority.", nameof(authority));
        }

        return value.TrimEnd('/');
    }

    private static string Require(string value, string parameter, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > maxLength)
        {
            throw new ArgumentException("The identity provider value is invalid.", parameter);
        }

        return value.Trim();
    }

    private static string? NormalizeOptional(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new ArgumentException("The identity provider value is too long.", nameof(value));
        }

        return trimmed;
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,63}$")]
    private static partial Regex ProviderIdPattern();
}

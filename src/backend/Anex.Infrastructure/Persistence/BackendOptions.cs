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
// Modified to load multi-provider and local-password authentication configuration (2026-12-24).
// Modified to treat a blank default provider as unset (2026-12-25).
// Modified to expose the validated default cost currency (2026-12-25).
// Modified to load identity provider tenant restrictions and claim mappings (2026-12-25).

using System.Text.Json;
using Anex.Application.Common;
using Anex.Application.Cost;
using Anex.Application.Gateway;
using Anex.Application.Iam;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Anex.Infrastructure.Persistence;

public sealed class TokenPolicyOptions(IConfiguration configuration) : ITokenPolicy
{
    public TimeSpan AccessTokenLifetime => TimeSpan.FromMinutes(Math.Clamp(configuration.GetValue("Auth:AccessTokenMinutes", 15), 1, 60));
    public TimeSpan RefreshTokenLifetime => TimeSpan.FromHours(Math.Clamp(configuration.GetValue("Auth:RefreshTokenHours", 8), 1, 720));
}

public sealed class AuthConfiguration(IConfiguration configuration) : IAuthConfiguration
{
    private readonly IReadOnlyCollection<ExternalIdentityProvider> _providers = LoadProviders(configuration);

    public bool DevelopmentIdentitiesEnabled => configuration.GetValue("Auth:DevelopmentIdentitiesEnabled", false);
    public string DevelopmentSubject => configuration["Auth:DevelopmentSubject"] ?? "dev-platform-admin";
    public string Issuer => configuration["Auth:Issuer"] ?? "http://127.0.0.1:5080";
    public string? DefaultProviderId => !string.IsNullOrWhiteSpace(configuration["Auth:DefaultProviderId"])
        ? configuration["Auth:DefaultProviderId"]
        : _providers.Count == 1 ? _providers.Single().Id : null;
    public bool LegacyOidcCompatibilityEnabled =>
        configuration.GetSection("Auth:Providers").GetChildren().Any() == false &&
        string.IsNullOrWhiteSpace(configuration["Auth:ProvidersJson"]) &&
        !string.IsNullOrWhiteSpace(configuration["Auth:Authority"]);
    public IReadOnlyCollection<string> AllowedRedirectUris => configuration.GetSection("Auth:AllowedRedirectUris").Get<string[]>() ?? [];
    public IReadOnlyCollection<ExternalIdentityProvider> ExternalIdentityProviders => _providers;
    public bool LocalPasswordEnabled => configuration.GetValue("Auth:LocalPasswordEnabled", false);

    private static IReadOnlyCollection<ExternalIdentityProvider> LoadProviders(IConfiguration configuration)
    {
        var sections = configuration.GetSection("Auth:Providers").GetChildren().ToArray();
        var providersJson = configuration["Auth:ProvidersJson"];
        if (sections.Length > 0 && !string.IsNullOrWhiteSpace(providersJson))
        {
            throw new InvalidOperationException("Configure authentication providers through either Auth:Providers or Auth:ProvidersJson, not both.");
        }

        var providers = new List<ExternalIdentityProvider>();
        if (!string.IsNullOrWhiteSpace(providersJson))
        {
            var providerOptions = JsonSerializer.Deserialize<ExternalIdentityProviderOptions[]>(providersJson,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? throw new InvalidOperationException("Auth:ProvidersJson must contain a JSON array.");
            providers.AddRange(providerOptions.Where(provider => provider is { Enabled: true }).Select(provider =>
                new ExternalIdentityProvider(provider!.Id ?? string.Empty,
                    provider.DisplayName ?? provider.Id ?? string.Empty, provider.Kind ?? string.Empty,
                    provider.ClientId ?? string.Empty, provider.ClientSecret ?? string.Empty,
                    provider.Authority, provider.Scopes, provider.TenantRestriction, provider.SubjectClaim,
                    provider.EmailClaim, provider.DisplayNameClaim)));
        }
        else
        {
            foreach (var section in sections)
            {
                var id = section["Id"] ?? section.Key;
                var kind = section["Kind"] ?? string.Empty;
                var enabled = section.GetValue("Enabled", true);
                if (!enabled)
                {
                    continue;
                }

                providers.Add(new ExternalIdentityProvider(id, section["DisplayName"] ?? id, kind,
                    section["ClientId"] ?? string.Empty, section["ClientSecret"] ?? string.Empty,
                    section["Authority"], section["Scopes"], section["TenantRestriction"], section["SubjectClaim"],
                    section["EmailClaim"], section["DisplayNameClaim"]));
            }
        }

        if (sections.Length == 0 && string.IsNullOrWhiteSpace(providersJson) &&
            !string.IsNullOrWhiteSpace(configuration["Auth:Authority"]))
        {
            providers.Add(new ExternalIdentityProvider("company", "Company SSO", "Oidc",
                configuration["Auth:ClientId"] ?? "anex-employee",
                configuration["Auth:ClientSecret"] ?? string.Empty,
                configuration["Auth:Authority"], configuration["Auth:Scopes"]));
        }

        foreach (var provider in providers)
        {
            var id = provider.Id;
            var kind = provider.Kind;
            var displayName = provider.DisplayName;
            var clientId = provider.ClientId;
            var clientSecret = provider.ClientSecret;
            if (string.IsNullOrWhiteSpace(id) ||
                !System.Text.RegularExpressions.Regex.IsMatch(id, "^[a-zA-Z0-9][a-zA-Z0-9-]{0,63}$") ||
                string.IsNullOrWhiteSpace(displayName) || string.IsNullOrWhiteSpace(clientId) ||
                string.IsNullOrWhiteSpace(kind) ||
                (string.IsNullOrWhiteSpace(clientSecret) && !kind.Equals("Oidc", StringComparison.OrdinalIgnoreCase)) ||
                !new[] { "Oidc", "Feishu", "DingTalk" }.Contains(kind, StringComparer.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Auth provider configuration '{id}' is incomplete or invalid.");
            }

            var authority = provider.Authority;
            if (kind.Equals("Oidc", StringComparison.OrdinalIgnoreCase) &&
                (string.IsNullOrWhiteSpace(authority) || !Uri.TryCreate(authority, UriKind.Absolute, out var authorityUri) ||
                 (authorityUri.Scheme != Uri.UriSchemeHttps &&
                  !(authorityUri.IsLoopback && authorityUri.Scheme == Uri.UriSchemeHttp))))
            {
                throw new InvalidOperationException($"OIDC provider '{id}' requires an HTTPS Authority.");
            }
        }

        if (providers.Select(provider => provider.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() != providers.Count)
        {
            throw new InvalidOperationException("Auth provider IDs must be unique.");
        }

        var defaultProviderId = configuration["Auth:DefaultProviderId"];
        if (!string.IsNullOrWhiteSpace(defaultProviderId) &&
            providers.All(provider => !provider.Id.Equals(defaultProviderId, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("Auth:DefaultProviderId must match an enabled authentication provider.");
        }

        return providers;
    }

    private sealed record ExternalIdentityProviderOptions(
        string? Id,
        string? DisplayName,
        string? Kind,
        string? ClientId,
        string? ClientSecret,
        string? Authority,
        string? Scopes,
        string? TenantRestriction = null,
        string? SubjectClaim = null,
        string? EmailClaim = null,
        string? DisplayNameClaim = null,
        bool Enabled = true);
}

public sealed class ProviderDatabaseStatus(IDatabaseProvider provider) : IDatabaseStatus
{
    public string ProviderName => provider.Name;
}

public sealed class DatabaseHealthCheck(AnexDbContext context) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext healthContext,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var canConnect = await context.Database.CanConnectAsync(cancellationToken);
            return canConnect ? HealthCheckResult.Healthy("Database is reachable.") : HealthCheckResult.Unhealthy("Database is unavailable.");
        }
        catch (Exception exception)
        {
            return HealthCheckResult.Unhealthy("Database health check failed.", exception);
        }
    }
}

public sealed class CostPolicyOptions(IConfiguration configuration) : ICostPolicy
{
    public string DefaultCurrency { get; } = Normalize(configuration["Cost:DefaultCurrency"] ?? "CNY");

    private static string Normalize(string currency)
    {
        var value = currency.Trim().ToUpperInvariant();
        if (value.Length != 3 || !value.All(char.IsLetter))
        {
            throw new InvalidOperationException("Cost:DefaultCurrency must be a three-letter ISO currency code.");
        }

        return value;
    }
}

public sealed class ReliabilityOptions(IConfiguration configuration) : IModelReliabilityPolicy
{
    public int MaxRetries => Math.Clamp(configuration.GetValue("Models:MaxRetries", 2), 0, 5);
    public int MaxConcurrentRequests => Math.Clamp(configuration.GetValue("Models:MaxConcurrentRequests", 10), 1, 1000);
    public TimeSpan TotalTimeout => TimeSpan.FromSeconds(Math.Clamp(configuration.GetValue("Models:DefaultTimeoutSeconds", 120), 1, 3600));
}

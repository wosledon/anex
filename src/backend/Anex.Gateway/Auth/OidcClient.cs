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

using System.Net.Http.Json;
using System.Text.Json;
using Anex.Application.Common;
using Anex.Application.Iam;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Tokens;
using ApplicationException = Anex.Application.Common.ApplicationException;

namespace Anex.Gateway.Auth;

public sealed class OidcClient(IHttpClientFactory clients, IConfiguration configuration,
    IMemoryCache cache, ILogger<OidcClient> logger) : IOidcClient
{
    public string BuildAuthorizationUrl(string requestId, Uri callbackUri, string codeChallenge,
        string state, string nonce, string scopes, string? loginHint)
    {
        var discovery = GetDiscovery();
        var values = new Dictionary<string, string?>
        {
            ["client_id"] = ClientId,
            ["response_type"] = "code",
            ["redirect_uri"] = callbackUri.ToString(),
            ["scope"] = scopes,
            ["state"] = state,
            ["nonce"] = nonce,
            ["code_challenge"] = codeChallenge,
            ["code_challenge_method"] = "S256",
            ["login_hint"] = loginHint
        };
        return QueryHelpers.AddQueryString(discovery.AuthorizationEndpoint, values);
    }

    public async Task<OidcIdentity> ExchangeCodeAsync(string code, Uri callbackUri, string codeVerifier,
        string nonce, CancellationToken cancellationToken = default)
    {
        var discovery = await GetDiscoveryAsync(cancellationToken);
        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = callbackUri.ToString(),
            ["client_id"] = ClientId,
            ["code_verifier"] = codeVerifier
        };
        var secret = configuration["Auth:ClientSecret"];
        if (!string.IsNullOrWhiteSpace(secret))
        {
            form["client_secret"] = secret;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, discovery.TokenEndpoint)
        {
            Content = new FormUrlEncodedContent(form)
        };
        using var response = await clients.CreateClient("oidc").SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("OIDC token exchange failed with status {Status}", (int)response.StatusCode);
            throw new ApplicationException(401, "oidc-exchange-failed", "The enterprise identity provider rejected the authorization code.");
        }

        var tokenResponse = await response.Content.ReadFromJsonAsync<OidcTokenResponse>(cancellationToken);
        if (string.IsNullOrWhiteSpace(tokenResponse?.IdToken))
        {
            throw new ApplicationException(401, "id-token-required", "The enterprise identity provider did not return an ID token.");
        }

        var jwks = await cache.GetOrCreateAsync("oidc-jwks", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1);
            using var document = JsonDocument.Parse(await clients.CreateClient("oidc").GetStringAsync(discovery.JwksUri, cancellationToken));
            return new JsonWebKeySet(document.RootElement.GetRawText());
        }) ?? throw new ApplicationException(503, "oidc-unavailable", "The enterprise signing keys are unavailable.");
        var validation = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = discovery.Issuer,
            ValidateAudience = true,
            ValidAudience = ClientId,
            ValidateIssuerSigningKey = true,
            IssuerSigningKeys = jwks.GetSigningKeys(),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256, SecurityAlgorithms.RsaSha384, SecurityAlgorithms.RsaSha512]
        };
        var validated = await new JsonWebTokenHandler().ValidateTokenAsync(tokenResponse.IdToken, validation);
        if (!validated.IsValid || validated.SecurityToken is not JsonWebToken token)
        {
            throw new ApplicationException(401, "invalid-id-token", "The enterprise ID token signature or claims are invalid.");
        }

        if (!token.TryGetClaim("nonce", out var nonceClaim) || nonceClaim.Value != nonce)
        {
            throw new ApplicationException(401, "invalid-nonce", "The enterprise ID token nonce is invalid.");
        }

        var methods = token.TryGetClaim("amr", out var amr)
            ? amr.Value.Trim('[', '"').Split(",", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToArray()
            : ["pwd"];
        long.TryParse(token.TryGetClaim("auth_time", out var authTime) ? authTime.Value : null, out var authenticationTime);
        return new OidcIdentity(token.Subject, token.TryGetClaim("name", out var name) ? name.Value : null,
            token.TryGetClaim("email", out var email) ? email.Value : null, methods,
            authenticationTime > 0 ? DateTimeOffset.FromUnixTimeSeconds(authenticationTime) : DateTimeOffset.UtcNow);
    }

    private async Task<OidcDiscovery> GetDiscoveryAsync(CancellationToken cancellationToken) =>
        await cache.GetOrCreateAsync("oidc-discovery", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1);
            var authority = configuration["Auth:Authority"] ?? throw new ApplicationException(503, "oidc-not-configured", "Auth:Authority is not configured.");
            var discovery = await clients.CreateClient("oidc").GetFromJsonAsync<OidcDiscovery>(
                authority.TrimEnd('/') + "/.well-known/openid-configuration", cancellationToken)
                ?? throw new ApplicationException(503, "oidc-unavailable", "The enterprise discovery document is unavailable.");
            if (string.IsNullOrWhiteSpace(discovery.Issuer) || string.IsNullOrWhiteSpace(discovery.AuthorizationEndpoint) ||
                string.IsNullOrWhiteSpace(discovery.TokenEndpoint) || string.IsNullOrWhiteSpace(discovery.JwksUri))
            {
                throw new ApplicationException(503, "oidc-invalid-discovery", "The enterprise discovery document is incomplete.");
            }

            return discovery;
        }) ?? throw new ApplicationException(503, "oidc-unavailable", "The enterprise discovery document is unavailable.");

    private OidcDiscovery GetDiscovery() => GetDiscoveryAsync(CancellationToken.None).GetAwaiter().GetResult();

    private string ClientId => configuration["Auth:ClientId"] ?? "anex-employee";

    private sealed record OidcTokenResponse([property: System.Text.Json.Serialization.JsonPropertyName("id_token")] string? IdToken);
    private sealed record OidcDiscovery(
        [property: System.Text.Json.Serialization.JsonPropertyName("issuer")] string Issuer,
        [property: System.Text.Json.Serialization.JsonPropertyName("authorization_endpoint")] string AuthorizationEndpoint,
        [property: System.Text.Json.Serialization.JsonPropertyName("token_endpoint")] string TokenEndpoint,
        [property: System.Text.Json.Serialization.JsonPropertyName("jwks_uri")] string JwksUri);
}

public sealed class ClientCertificateWorkloadAuthenticator(IHttpContextAccessor httpContext,
    IAuthConfiguration configuration) : IWorkloadAuthenticator
{
    public Task<bool> AuthenticateAsync(string certificateThumbprint, string? signedRequest,
        CancellationToken cancellationToken = default)
    {
        var certificate = httpContext.HttpContext?.Features.Get<ITlsConnectionFeature>()?.ClientCertificate;
        if (certificate is not null)
        {
            return Task.FromResult(string.Equals(certificate.Thumbprint, certificateThumbprint, StringComparison.OrdinalIgnoreCase));
        }

        return Task.FromResult(configuration.DevelopmentIdentitiesEnabled &&
            string.Equals(signedRequest, "development-workload-proof", StringComparison.Ordinal));
    }
}

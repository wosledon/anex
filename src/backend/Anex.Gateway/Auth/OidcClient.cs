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
// Modified to exchange OIDC, Feishu, and DingTalk authorization codes (2026-12-24).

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

public sealed class OidcClient(IHttpClientFactory clients, IMemoryCache cache,
    ILogger<OidcClient> logger) : IExternalIdentityClient
{
    public string BuildAuthorizationUrl(ExternalIdentityProvider provider, Uri callbackUri, string codeChallenge,
        string state, string nonce, string scopes, string? loginHint)
    {
        if (provider.Kind.Equals("Feishu", StringComparison.OrdinalIgnoreCase))
        {
            return QueryHelpers.AddQueryString("https://accounts.feishu.cn/open-apis/authen/v1/authorize",
                new Dictionary<string, string?>
                {
                    ["client_id"] = provider.ClientId,
                    ["redirect_uri"] = callbackUri.ToString(),
                    ["response_type"] = "code",
                    ["state"] = state,
                    ["scope"] = string.IsNullOrWhiteSpace(scopes) ? "auth:user.id:read user_profile" : scopes
                });
        }

        if (provider.Kind.Equals("DingTalk", StringComparison.OrdinalIgnoreCase))
        {
            return QueryHelpers.AddQueryString("https://login.dingtalk.com/oauth2/auth",
                new Dictionary<string, string?>
                {
                    ["client_id"] = provider.ClientId,
                    ["redirect_uri"] = callbackUri.ToString(),
                    ["response_type"] = "code",
                    ["scope"] = string.IsNullOrWhiteSpace(scopes) ? "openid" : scopes,
                    ["state"] = state,
                    ["prompt"] = "consent"
                });
        }

        var discovery = GetDiscoveryAsync(provider, CancellationToken.None).GetAwaiter().GetResult();
        return QueryHelpers.AddQueryString(discovery.AuthorizationEndpoint, new Dictionary<string, string?>
        {
            ["client_id"] = provider.ClientId,
            ["response_type"] = "code",
            ["redirect_uri"] = callbackUri.ToString(),
            ["scope"] = scopes,
            ["state"] = state,
            ["nonce"] = nonce,
            ["code_challenge"] = codeChallenge,
            ["code_challenge_method"] = "S256",
            ["login_hint"] = loginHint
        });
    }

    public Task<ExternalIdentityResult> ExchangeCodeAsync(ExternalIdentityProvider provider, string code,
        Uri callbackUri, string codeVerifier, string nonce, CancellationToken cancellationToken = default) =>
        provider.Kind.ToLowerInvariant() switch
        {
            "feishu" => ExchangeFeishuCodeAsync(provider, code, callbackUri, cancellationToken),
            "dingtalk" => ExchangeDingTalkCodeAsync(provider, code, cancellationToken),
            _ => ExchangeOidcCodeAsync(provider, code, callbackUri, codeVerifier, nonce, cancellationToken)
        };

    private async Task<ExternalIdentityResult> ExchangeOidcCodeAsync(ExternalIdentityProvider provider, string code,
        Uri callbackUri, string codeVerifier, string nonce, CancellationToken cancellationToken)
    {
        var discovery = await GetDiscoveryAsync(provider, cancellationToken);
        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = callbackUri.ToString(),
            ["client_id"] = provider.ClientId,
            ["code_verifier"] = codeVerifier
        };
        if (!string.IsNullOrWhiteSpace(provider.ClientSecret))
        {
            form["client_secret"] = provider.ClientSecret;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, discovery.TokenEndpoint)
        {
            Content = new FormUrlEncodedContent(form)
        };
        using var response = await clients.CreateClient("oidc").SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("OIDC token exchange failed for provider {ProviderId} with status {Status}",
                provider.Id, (int)response.StatusCode);
            throw new ApplicationException(401, "oidc-exchange-failed", "The identity provider rejected the authorization code.");
        }

        var tokenResponse = await response.Content.ReadFromJsonAsync<OidcTokenResponse>(cancellationToken);
        if (string.IsNullOrWhiteSpace(tokenResponse?.IdToken))
        {
            throw new ApplicationException(401, "id-token-required", "The identity provider did not return an ID token.");
        }

        var jwks = await cache.GetOrCreateAsync($"oidc-jwks:{provider.Id}:{discovery.JwksUri}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1);
            using var document = JsonDocument.Parse(await clients.CreateClient("oidc").GetStringAsync(discovery.JwksUri, cancellationToken));
            return new JsonWebKeySet(document.RootElement.GetRawText());
        }) ?? throw new ApplicationException(503, "oidc-unavailable", "The identity provider signing keys are unavailable.");
        var validation = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = discovery.Issuer,
            ValidateAudience = true,
            ValidAudience = provider.ClientId,
            ValidateIssuerSigningKey = true,
            IssuerSigningKeys = jwks.GetSigningKeys(),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256, SecurityAlgorithms.RsaSha384, SecurityAlgorithms.RsaSha512]
        };
        var validated = await new JsonWebTokenHandler().ValidateTokenAsync(tokenResponse.IdToken, validation);
        if (!validated.IsValid || validated.SecurityToken is not JsonWebToken token)
        {
            throw new ApplicationException(401, "invalid-id-token", "The identity provider ID token signature or claims are invalid.");
        }

        if (!token.TryGetClaim("nonce", out var nonceClaim) || nonceClaim.Value != nonce)
        {
            throw new ApplicationException(401, "invalid-nonce", "The identity provider ID token nonce is invalid.");
        }

        var methods = token.TryGetClaim("amr", out var amr)
            ? amr.Value.Trim('[', '"').Split(",", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToArray()
            : ["oidc"];
        long.TryParse(token.TryGetClaim("auth_time", out var authTime) ? authTime.Value : null, out var authenticationTime);
        return new ExternalIdentityResult(token.Subject, null,
            token.TryGetClaim("name", out var name) ? name.Value : null,
            token.TryGetClaim("email", out var email) ? email.Value : null, methods,
            authenticationTime > 0 ? DateTimeOffset.FromUnixTimeSeconds(authenticationTime) : DateTimeOffset.UtcNow);
    }

    private async Task<ExternalIdentityResult> ExchangeFeishuCodeAsync(ExternalIdentityProvider provider,
        string code, Uri callbackUri, CancellationToken cancellationToken)
    {
        using var response = await clients.CreateClient("oidc").PostAsJsonAsync(
            "https://open.feishu.cn/open-apis/authen/v2/oauth/token",
            new { grant_type = "authorization_code", client_id = provider.ClientId, client_secret = provider.ClientSecret, code, redirect_uri = callbackUri.ToString() },
            cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("Feishu token exchange failed for provider {ProviderId} with status {Status}",
                provider.Id, (int)response.StatusCode);
            throw new ApplicationException(401, "feishu-exchange-failed", "Feishu rejected the authorization code.");
        }

        using var tokenDocument = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        var tokenRoot = tokenDocument.RootElement;
        if (tokenRoot.TryGetProperty("code", out var errorCode) && errorCode.ValueKind == JsonValueKind.Number && errorCode.GetInt32() != 0)
        {
            throw new ApplicationException(401, "feishu-exchange-failed", "Feishu rejected the authorization code.");
        }

        var accessToken = tokenRoot.TryGetProperty("access_token", out var directToken)
            ? directToken.GetString()
            : tokenRoot.TryGetProperty("data", out var tokenData) && tokenData.TryGetProperty("access_token", out var nestedToken)
                ? nestedToken.GetString()
                : null;
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            throw new ApplicationException(401, "feishu-token-invalid", "Feishu did not return a user access token.");
        }

        using var userRequest = new HttpRequestMessage(HttpMethod.Get, "https://open.feishu.cn/open-apis/authen/v1/user_info");
        userRequest.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
        using var userResponse = await clients.CreateClient("oidc").SendAsync(userRequest, cancellationToken);
        if (!userResponse.IsSuccessStatusCode)
        {
            throw new ApplicationException(401, "feishu-user-info-failed", "Feishu user information could not be verified.");
        }

        using var userDocument = await JsonDocument.ParseAsync(await userResponse.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        var userData = userDocument.RootElement.TryGetProperty("data", out var data) ? data : userDocument.RootElement;
        var subject = ReadString(userData, "open_id") ?? ReadString(userData, "user_id");
        if (string.IsNullOrWhiteSpace(subject))
        {
            throw new ApplicationException(401, "feishu-user-invalid", "Feishu did not return a stable user identifier.");
        }

        return new ExternalIdentityResult(subject, ReadString(userData, "tenant_key"),
            ReadString(userData, "name") ?? ReadString(userData, "en_name"),
            ReadString(userData, "email"), ["oauth"], DateTimeOffset.UtcNow);
    }

    private async Task<ExternalIdentityResult> ExchangeDingTalkCodeAsync(ExternalIdentityProvider provider,
        string code, CancellationToken cancellationToken)
    {
        using var response = await clients.CreateClient("oidc").PostAsJsonAsync(
            "https://api.dingtalk.com/v1.0/oauth2/userAccessToken",
            new { clientId = provider.ClientId, clientSecret = provider.ClientSecret, code, grantType = "authorization_code" },
            cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("DingTalk token exchange failed for provider {ProviderId} with status {Status}",
                provider.Id, (int)response.StatusCode);
            throw new ApplicationException(401, "dingtalk-exchange-failed", "DingTalk rejected the authorization code.");
        }

        using var tokenDocument = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        var tokenRoot = tokenDocument.RootElement;
        var accessToken = ReadString(tokenRoot, "accessToken");
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            throw new ApplicationException(401, "dingtalk-token-invalid", "DingTalk did not return a user access token.");
        }

        using var userRequest = new HttpRequestMessage(HttpMethod.Get, "https://api.dingtalk.com/v1.0/contact/users/me");
        userRequest.Headers.Add("x-acs-dingtalk-access-token", accessToken);
        using var userResponse = await clients.CreateClient("oidc").SendAsync(userRequest, cancellationToken);
        if (!userResponse.IsSuccessStatusCode)
        {
            throw new ApplicationException(401, "dingtalk-user-info-failed", "DingTalk user information could not be verified.");
        }

        using var userDocument = await JsonDocument.ParseAsync(await userResponse.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        var userData = userDocument.RootElement;
        var subject = ReadString(userData, "unionId") ?? ReadString(userData, "openId");
        if (string.IsNullOrWhiteSpace(subject))
        {
            throw new ApplicationException(401, "dingtalk-user-invalid", "DingTalk did not return a stable user identifier.");
        }

        return new ExternalIdentityResult(subject, ReadString(tokenRoot, "corpId"),
            ReadString(userData, "name"), ReadString(userData, "email"), ["oauth"], DateTimeOffset.UtcNow);
    }

    private async Task<OidcDiscovery> GetDiscoveryAsync(ExternalIdentityProvider provider, CancellationToken cancellationToken) =>
        await cache.GetOrCreateAsync($"oidc-discovery:{provider.Id}:{provider.Authority}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1);
            var authority = provider.Authority ?? throw new ApplicationException(503, "oidc-not-configured", "The OIDC provider Authority is not configured.");
            var discovery = await clients.CreateClient("oidc").GetFromJsonAsync<OidcDiscovery>(
                authority.TrimEnd('/') + "/.well-known/openid-configuration", cancellationToken)
                ?? throw new ApplicationException(503, "oidc-unavailable", "The OIDC discovery document is unavailable.");
            if (string.IsNullOrWhiteSpace(discovery.Issuer) || string.IsNullOrWhiteSpace(discovery.AuthorizationEndpoint) ||
                string.IsNullOrWhiteSpace(discovery.TokenEndpoint) || string.IsNullOrWhiteSpace(discovery.JwksUri))
            {
                throw new ApplicationException(503, "oidc-invalid-discovery", "The OIDC discovery document is incomplete.");
            }

            return discovery;
        }) ?? throw new ApplicationException(503, "oidc-unavailable", "The OIDC discovery document is unavailable.");

    private static string? ReadString(JsonElement value, string property) =>
        value.TryGetProperty(property, out var item) && item.ValueKind == JsonValueKind.String ? item.GetString() : null;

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

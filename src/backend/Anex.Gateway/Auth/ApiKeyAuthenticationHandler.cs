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

using System.Security.Claims;
using System.Text.Encodings.Web;
using Anex.Application.Iam;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Anex.Gateway.Auth;

public static class ApiKeyCredentials
{
    public const string SchemeName = "ApiKey";
    public const string SecretPrefix = "anx_sk_";
    public const string HeaderName = "X-API-Key";

    public static bool IsApiKeyRequest(HttpRequest request) => TryRead(request, out _);

    public static bool TryRead(HttpRequest request, out string secret)
    {
        secret = string.Empty;
        if (request.Headers.TryGetValue(HeaderName, out var headerValue))
        {
            var value = headerValue.ToString().Trim();
            if (value.Length > 0)
            {
                secret = value;
                return true;
            }
        }

        if (!request.Headers.TryGetValue("Authorization", out var authorization))
        {
            return false;
        }

        var header = authorization.ToString().Trim();
        foreach (var prefix in new[] { "Bearer ", "ApiKey " })
        {
            if (header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                var token = header[prefix.Length..].Trim();
                if (token.StartsWith(SecretPrefix, StringComparison.Ordinal))
                {
                    secret = token;
                    return true;
                }
            }
        }

        return false;
    }
}

public sealed class ApiKeyAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IApiKeyService apiKeys)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = ApiKeyCredentials.SchemeName;

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!ApiKeyCredentials.TryRead(Request, out var secret))
        {
            return AuthenticateResult.NoResult();
        }

        var authentication = await apiKeys.AuthenticateAsync(secret, Context.RequestAborted);
        if (authentication is null)
        {
            return AuthenticateResult.Fail("Invalid API key.");
        }

        var claims = new List<Claim>
        {
            new("sub", authentication.SubjectId.ToString()),
            new("org_node_id", authentication.OrganizationId.ToString()),
            new("client_id", "api-key"),
            new("scope", authentication.Scopes),
            new("jti", authentication.ApiKeyId.ToString()),
            new("api_key_id", authentication.ApiKeyId.ToString()),
            new("role", "ApiKey"),
            new("name", authentication.Name)
        };
        if (authentication.WorkloadIdentityId is { } workloadIdentityId)
        {
            claims.Add(new Claim("workload_id", workloadIdentityId.ToString()));
        }

        foreach (var scope in authentication.Scopes.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            claims.Add(new Claim("permission", scope));
        }

        var identity = new ClaimsIdentity(claims, SchemeName, "sub", "role");
        var principal = new ClaimsPrincipal(identity);
        return AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName));
    }
}

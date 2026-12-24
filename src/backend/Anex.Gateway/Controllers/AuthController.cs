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
// Modified to expose provider discovery, local sign-in, and identity-management endpoints (2026-12-24).

using System.Text.Json;
using Anex.Application.Iam;
using Anex.Contracts.Auth;
using Anex.Contracts.Common;
using Anex.Contracts.Identity;
using Anex.Core.Primitives;
using Anex.Gateway.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Server;
using ApplicationException = Anex.Application.Common.ApplicationException;

namespace Anex.Gateway.Controllers;

[EnableRateLimiting("auth")]
public sealed class AuthController(IAuthenticationService authentication, IAuthConfiguration configuration,
    IOptionsMonitor<OpenIddictServerOptions> serverOptions) : ApiControllerBase
{
    private const string WebClientId = "anex-web";
    private const string RefreshCookieName = "anex_refresh";
    private const string AccessCookieName = "anex_access";

    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthProviderDiscoveryResponse), StatusCodes.Status200OK)]
    [HttpGet("api/v1/auth/providers")]
    public Task<ActionResult> ProvidersAsync() => Handle(authentication.GetAuthProvidersAsync());

    [AllowAnonymous]
    [HttpPost("api/v1/auth/password")]
    public async Task<ActionResult> PasswordLoginAsync(PasswordLoginRequest request)
    {
        var result = await authentication.LoginWithPasswordAsync(request with { ClientId = WebClientId });
        return TokenResult(result, WebClientId, cookieAuthentication: true);
    }

    [AllowAnonymous]
    [HttpPost("api/v1/auth/authorize")]
    public Task<ActionResult> StartAsync(AuthorizationRequest request) => Handle(authentication.StartAuthorizationAsync(request));

    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status302Found)]
    [HttpGet("oauth/authorize")]
    public async Task<IActionResult> AuthorizeAsync([FromQuery(Name = "request_id")] Guid requestId)
    {
        var result = await authentication.ApproveDevelopmentAuthorizationAsync(requestId);
        if (result.IsFailure)
        {
            return Handle(result);
        }

        var value = result.Value;
        var url = value.RedirectUri + (value.RedirectUri.Contains('?') ? "&" : "?") +
                  "code=" + Uri.EscapeDataString(value.AuthorizationCode!) + "&state=" + Uri.EscapeDataString(value.State!);
        return Redirect(url);
    }

    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status302Found)]
    [HttpGet("oauth/authorize/callback")]
    public async Task<IActionResult> ExternalCallbackAsync(string code, string state)
    {
        var callback = configuration.Issuer.TrimEnd('/') + "/oauth/authorize/callback";
        var result = await authentication.CompleteExternalAuthorizationAsync(state, code, callback);
        if (result.IsFailure)
        {
            return Handle(result);
        }

        var value = result.Value;
        var url = value.RedirectUri + (value.RedirectUri.Contains('?') ? "&" : "?") +
                  "code=" + Uri.EscapeDataString(value.AuthorizationCode!) + "&state=" + Uri.EscapeDataString(value.State!);
        return Redirect(url);
    }

    [AllowAnonymous]
    [HttpPost("api/v1/auth/callback")]
    public async Task<ActionResult> CallbackAsync(AuthorizationCallbackRequest request, [FromQuery] string? clientId = null)
    {
        var resolvedClientId = clientId ?? request.ClientId ?? request.DeviceId ?? request.ClientType.ToString();
        var result = await authentication.ExchangeAuthorizationCodeAsync(new AuthorizationCodeTokenRequest(
            request.Code, request.RedirectUri, resolvedClientId, request.CodeVerifier));
        return TokenResult(result, resolvedClientId);
    }

    [AllowAnonymous]
    [HttpPost("api/v1/auth/token")]
    public async Task<ActionResult> TokenAsync(TokenRequest request) =>
        TokenResult(await authentication.ExchangeTokenAsync(request), request.ClientId);

    [AllowAnonymous]
    [HttpPost("oauth/token")]
    public async Task<IActionResult> OAuthTokenAsync()
    {
        var form = Request.Form;
        var request = new TokenRequest(form["grant_type"].ToString(), Nullable(form["code"]), Nullable(form["redirect_uri"]),
            Nullable(form["client_id"]), Nullable(form["code_verifier"]), Nullable(form["refresh_token"]),
            Nullable(form["device_code"]), Nullable(form["client_assertion"]), Nullable(form["client_assertion_type"]),
            Nullable(form["scope"]));
        return TokenResult(await authentication.ExchangeTokenAsync(request), request.ClientId);
    }

    [AllowAnonymous]
    [HttpPost("oauth/device_authorization")]
    public Task<ActionResult> DeviceChallengeAsync(DeviceAuthorizationRequest request) => Handle(authentication.StartDeviceAuthorizationAsync(request));

    [AllowAnonymous]
    [HttpPost("api/v1/auth/device/challenge")]
    public Task<ActionResult> DeviceChallengeAliasAsync(DeviceAuthorizationRequest request) => Handle(authentication.StartDeviceAuthorizationAsync(request));

    [AllowAnonymous]
    [HttpPost("api/v1/auth/device/token")]
    public Task<ActionResult> DeviceTokenAsync(DeviceTokenRequest request) => Handle(authentication.ExchangeDeviceCodeAsync(request));

    [Authorize]
    [HttpPost("api/v1/auth/device/approve")]
    public Task<ActionResult> ApproveDeviceAsync(DeviceApprovalRequest request)
    {
        if (!string.IsNullOrWhiteSpace(request.UserCode))
        {
            return Handle(authentication.ApproveDeviceAuthorizationByUserCodeAsync(request.UserCode), 200);
        }

        if (Guid.TryParse(request.DeviceRequestId?.ToString(), out var requestId))
        {
            return Handle(authentication.ApproveDeviceAuthorizationAsync(requestId), 200);
        }

        return Task.FromResult<ActionResult>(Problem(new Anex.Core.Primitives.ResultError(
            Anex.Core.Primitives.ResultErrorKind.Validation, "invalid-device-request", "A user code or device request identifier is required.")));
    }

    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status302Found)]
    [HttpGet("oauth/device")]
    public IActionResult DeviceInstructions(string? user_code) =>
        Redirect(string.IsNullOrWhiteSpace(user_code)
            ? "/auth/device"
            : $"/auth/device?user_code={Uri.EscapeDataString(user_code)}");

    [AllowAnonymous]
    [HttpPost("api/v1/auth/token/refresh")]
    public async Task<ActionResult> RefreshAsync([FromBody] RefreshTokenBodyRequest? request)
    {
        var cookieToken = Request.Cookies[RefreshCookieName];
        var useCookie = string.IsNullOrWhiteSpace(request?.RefreshToken) && !string.IsNullOrWhiteSpace(cookieToken);
        var refreshToken = useCookie ? cookieToken! : request?.RefreshToken;
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return Problem(new Anex.Core.Primitives.ResultError(Anex.Core.Primitives.ResultErrorKind.Validation,
                "refresh-token-required", "A refresh token is required in the body or anex_refresh cookie."));
        }

        var result = await authentication.RefreshTokenAsync(new RefreshTokenRequest(refreshToken, request?.DeviceId, request?.SessionId));
        return TokenResult(result, useCookie ? WebClientId : null, useCookie);
    }

    [AllowAnonymous]
    [HttpPost("oauth/revoke")]
    public async Task<ActionResult> RevokeAsync(RevokeTokenRequest request)
    {
        var result = await authentication.RevokeAsync(request);
        ClearWebCookiesIfPresent();
        return Handle(result);
    }

    [Authorize]
    [HttpPost("api/v1/auth/logout")]
    public async Task<ActionResult> LogoutAsync(LogoutRequest request)
    {
        var result = await authentication.LogoutAsync(request);
        ClearWebCookiesIfPresent();

        return Handle(result);
    }

    [Authorize]
    [HttpGet("oauth/userinfo")]
    public Task<ActionResult> UserInfoAsync() => Handle(authentication.GetUserInfoAsync());

    [Authorize]
    [HttpGet("v1/sessions")]
    public Task<ActionResult> SessionsAsync([FromQuery] int page = 1, [FromQuery] int pageSize = 50) => Handle(authentication.GetMyDevicesAsync(page, pageSize));

    [Authorize]
    [HttpPost("v1/sessions/{id}/revoke")]
    public async Task<ActionResult> RevokeSessionAsync(string id)
    {
        var result = await authentication.RevokeAsync(new RevokeTokenRequest(string.Empty, "refresh_token", id));
        if (id == User.FindFirst("session_id")?.Value)
        {
            ClearWebCookiesIfPresent();
        }

        return Handle(result);
    }

    [AllowAnonymous]
    [ApiExplorerSettings(IgnoreApi = true)]
    [HttpPost("api/v1/auth/development/login")]
    public async Task<ActionResult> DevelopmentLoginAsync(DevelopmentLoginRequest request)
    {
        var result = await authentication.DevelopmentLoginAsync(request);
        return TokenResult(result, request.ClientId);
    }

    [AllowAnonymous]
    [HttpPost("api/v1/auth/workload/token")]
    public Task<ActionResult> WorkloadTokenAsync(WorkloadTokenRequest request) => Handle(authentication.IssueWorkloadTokenAsync(request));

    [Authorize]
    [HttpGet("api/v1/me/permissions")]
    public Task<ActionResult> PermissionsAsync() => Handle(authentication.ValidateCurrentSessionAsync());

    [Authorize]
    [HttpGet("api/v1/admin/users/{userId}/auth/local-password")]
    public Task<ActionResult> LocalPasswordStatusAsync(string userId) =>
        Handle(authentication.GetLocalPasswordStatusAsync(userId));

    [Authorize]
    [HttpPut("api/v1/admin/users/{userId}/auth/local-password")]
    public Task<ActionResult> SetLocalPasswordAsync(string userId, SetLocalPasswordRequest request) =>
        Handle(authentication.SetLocalPasswordAsync(userId, request));

    [Authorize]
    [HttpGet("api/v1/admin/users/{userId}/auth/identities")]
    public Task<ActionResult> ExternalIdentitiesAsync(string userId) =>
        Handle(authentication.GetExternalIdentitiesAsync(userId));

    [Authorize]
    [HttpPost("api/v1/admin/users/{userId}/auth/identities")]
    public Task<ActionResult> LinkExternalIdentityAsync(string userId, LinkExternalIdentityRequest request) =>
        Handle(authentication.LinkExternalIdentityAsync(userId, request), StatusCodes.Status201Created);

    [Authorize]
    [HttpDelete("api/v1/admin/users/{userId}/auth/identities/{identityId}")]
    public Task<ActionResult> RemoveExternalIdentityAsync(string userId, string identityId) =>
        Handle(authentication.RemoveExternalIdentityAsync(userId, identityId));

    [Authorize]
    [HttpPost("api/v1/me/sessions/heartbeat")]
    public Task<ActionResult> HeartbeatAsync(SessionHeartbeatRequest request) => Handle(authentication.HeartbeatAsync(request));

    [AllowAnonymous]
    [HttpGet(".well-known/openid-configuration")]
    [ProducesResponseType(typeof(OidcDiscoveryDocument), StatusCodes.Status200OK)]
    public IActionResult Discovery() => Ok(new OidcDiscoveryDocument(configuration.Issuer,
        configuration.Issuer.TrimEnd('/') + "/oauth/authorize", configuration.Issuer.TrimEnd('/') + "/oauth/token",
        configuration.Issuer.TrimEnd('/') + "/oauth/jwks", configuration.Issuer.TrimEnd('/') + "/oauth/device_authorization",
        configuration.Issuer.TrimEnd('/') + "/oauth/revoke", configuration.Issuer.TrimEnd('/') + "/oauth/userinfo",
        ["openid", "profile", "email", "offline_access", "model:invoke", "workspace:report", "telemetry:write", "tool:report", "mcp:report"],
        ["code"], ["query"], ["authorization_code", "refresh_token", "urn:ietf:params:oauth:grant-type:device_code"],
        ["public"], ["RS256"], ["none", "client_secret_post"], ["S256"]));

    [AllowAnonymous]
    [HttpGet("oauth/jwks")]
    [ProducesResponseType(typeof(JwksResponse), StatusCodes.Status200OK)]
    public IActionResult Jwks()
    {
        var keys = serverOptions.CurrentValue.SigningCredentials
            .Select(c => JsonSerializer.SerializeToElement(JsonWebKeyConverter.ConvertFromSecurityKey(c.Key))).ToArray();
        return Ok(new JwksResponse(keys));
    }

    private ActionResult TokenResult(Result<TokenResponse> result, string? clientId, bool cookieAuthentication = false)
    {
        var web = string.Equals(clientId, WebClientId, StringComparison.Ordinal) || cookieAuthentication;
        if (result.IsFailure)
        {
            if (web)
            {
                ClearWebCookies();
            }

            return Handle(result);
        }

        if (!web)
        {
            return Ok(result.Value);
        }

        SetRefreshCookie(result.Value.RefreshToken, result.Value.RefreshTokenExpiresIn);
        SetAccessCookie(result.Value.AccessToken, result.Value.ExpiresIn);
        return Ok(result.Value with { RefreshToken = null, RefreshTokenExpiresIn = null });
    }

    private void SetRefreshCookie(string? refreshToken, int? lifetimeSeconds)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return;
        }

        Response.Cookies.Append(RefreshCookieName, refreshToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Path = "/",
            Expires = lifetimeSeconds is > 0 ? DateTimeOffset.UtcNow.AddSeconds(lifetimeSeconds.Value) : null
        });
    }

    private void SetAccessCookie(string accessToken, int lifetimeSeconds)
    {
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            return;
        }

        Response.Cookies.Append(AccessCookieName, accessToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Path = "/",
            Expires = lifetimeSeconds > 0 ? DateTimeOffset.UtcNow.AddSeconds(lifetimeSeconds) : null
        });
    }

    private void ClearWebCookiesIfPresent()
    {
        if (Request.Cookies.ContainsKey(RefreshCookieName) || Request.Cookies.ContainsKey(AccessCookieName))
        {
            ClearWebCookies();
        }
    }

    private void ClearWebCookies()
    {
        foreach (var cookieName in new[] { RefreshCookieName, AccessCookieName })
        {
            Response.Cookies.Delete(cookieName, new CookieOptions
            {
                HttpOnly = true,
                Secure = Request.IsHttps,
                SameSite = SameSiteMode.Strict,
                Path = "/"
            });
        }
    }

    private static string? Nullable(Microsoft.Extensions.Primitives.StringValues value) =>
        string.IsNullOrWhiteSpace(value.ToString()) ? null : value.ToString();
}

public sealed record RefreshTokenBodyRequest(
    [property: System.Text.Json.Serialization.JsonPropertyName("refreshToken")] string? RefreshToken = null,
    [property: System.Text.Json.Serialization.JsonPropertyName("deviceId")] string? DeviceId = null,
    [property: System.Text.Json.Serialization.JsonPropertyName("sessionId")] string? SessionId = null);

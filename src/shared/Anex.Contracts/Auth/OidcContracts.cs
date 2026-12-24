// Copyright 2026 Anex contributors
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
// http://www.apache.org/licenses/LICENSE-2.0
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
// Modified to allow selecting a configured authentication provider (2026-12-24).

using System.Text.Json.Serialization;
using Anex.Core.Primitives;

namespace Anex.Contracts.Auth;

public enum ClientType
{
    AnexCli,
    AnexDesktop,
    CodeCli,
    DesktopAgent,
    IdePlugin,
    ZCode,
    Web,
    Service
}

public enum AuthenticationMethod
{
    AuthorizationCodePkce,
    DeviceCodePkce,
    ClientCertificate,
    SignedRequest
}

public enum TokenStatus
{
    Active,
    Revoked,
    Expired,
    ReplayDetected
}

public sealed record OidcDiscoveryDocument(
    [property: JsonPropertyName("issuer")] string Issuer,
    [property: JsonPropertyName("authorization_endpoint")] string AuthorizationEndpoint,
    [property: JsonPropertyName("token_endpoint")] string TokenEndpoint,
    [property: JsonPropertyName("jwks_uri")] string JwksUri,
    [property: JsonPropertyName("device_authorization_endpoint")] string? DeviceAuthorizationEndpoint = null,
    [property: JsonPropertyName("revocation_endpoint")] string? RevocationEndpoint = null,
    [property: JsonPropertyName("userinfo_endpoint")] string? UserInfoEndpoint = null,
    [property: JsonPropertyName("scopes_supported")] IReadOnlyList<string>? ScopesSupported = null,
    [property: JsonPropertyName("response_types_supported")] IReadOnlyList<string>? ResponseTypesSupported = null,
    [property: JsonPropertyName("response_modes_supported")] IReadOnlyList<string>? ResponseModesSupported = null,
    [property: JsonPropertyName("grant_types_supported")] IReadOnlyList<string>? GrantTypesSupported = null,
    [property: JsonPropertyName("subject_types_supported")] IReadOnlyList<string>? SubjectTypesSupported = null,
    [property: JsonPropertyName("id_token_signing_alg_values_supported")] IReadOnlyList<string>? IdTokenSigningAlgorithmsSupported = null,
    [property: JsonPropertyName("token_endpoint_auth_methods_supported")] IReadOnlyList<string>? TokenEndpointAuthenticationMethodsSupported = null,
    [property: JsonPropertyName("code_challenge_methods_supported")] IReadOnlyList<string>? CodeChallengeMethodsSupported = null);

public sealed record AuthorizationRequest(
    [property: JsonPropertyName("clientId")] string ClientId,
    [property: JsonPropertyName("redirectUri")] string RedirectUri,
    [property: JsonPropertyName("scope")] string Scope,
    [property: JsonPropertyName("state")] string State,
    [property: JsonPropertyName("nonce")] string Nonce,
    [property: JsonPropertyName("codeChallenge")] string CodeChallenge,
    [property: JsonPropertyName("codeChallengeMethod")] string CodeChallengeMethod = "S256",
    [property: JsonPropertyName("deviceId")] string? DeviceId = null,
    [property: JsonPropertyName("clientType")] ClientType ClientType = ClientType.Web,
    [property: JsonPropertyName("loginHint")] string? LoginHint = null,
    [property: JsonPropertyName("responseType")] string ResponseType = "code",
    [property: JsonPropertyName("providerId")] string? ProviderId = null);

public sealed record AuthorizationStartResponse(
    [property: JsonPropertyName("authorizationUrl")] string AuthorizationUrl,
    [property: JsonPropertyName("state")] string State,
    [property: JsonPropertyName("codeVerifier")] string CodeVerifier,
    [property: JsonPropertyName("expiresAt")] DateTimeOffset ExpiresAt);

public sealed record AuthorizationCallbackRequest(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("state")] string State,
    [property: JsonPropertyName("redirectUri")] string RedirectUri,
    [property: JsonPropertyName("codeVerifier")] string CodeVerifier,
    [property: JsonPropertyName("deviceId")] string? DeviceId = null,
    [property: JsonPropertyName("clientType")] ClientType ClientType = ClientType.Web,
    [property: JsonPropertyName("clientId")] string? ClientId = null);

public sealed record DevelopmentLoginRequest(
    [property: JsonPropertyName("subject")] string Subject,
    [property: JsonPropertyName("clientId")] string? ClientId = null,
    [property: JsonPropertyName("deviceId")] string? DeviceId = null);

public sealed record DeviceApprovalRequest(
    [property: JsonPropertyName("userCode")] string? UserCode = null,
    [property: JsonPropertyName("deviceRequestId")] string? DeviceRequestId = null);

public sealed record DeviceAuthorizationRequest(
    [property: JsonPropertyName("clientId")] string ClientId,
    [property: JsonPropertyName("scope")] string Scope,
    [property: JsonPropertyName("deviceId")] string? DeviceId = null,
    [property: JsonPropertyName("clientType")] ClientType ClientType = ClientType.CodeCli,
    [property: JsonPropertyName("loginHint")] string? LoginHint = null);

public sealed record DeviceAuthorizationResponse(
    [property: JsonPropertyName("device_code")] string DeviceCode,
    [property: JsonPropertyName("user_code")] string UserCode,
    [property: JsonPropertyName("verification_uri")] string VerificationUri,
    [property: JsonPropertyName("expires_in")] int ExpiresIn,
    [property: JsonPropertyName("verification_uri_complete")] string? VerificationUriComplete = null,
    [property: JsonPropertyName("interval")] int Interval = 5);

public sealed record DeviceTokenRequest(
    [property: JsonPropertyName("device_code")] string DeviceCode,
    [property: JsonPropertyName("client_id")] string ClientId,
    [property: JsonPropertyName("grant_type")] string GrantType = "urn:ietf:params:oauth:grant-type:device_code");

public sealed record AuthorizationCodeTokenRequest(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("redirectUri")] string RedirectUri,
    [property: JsonPropertyName("clientId")] string ClientId,
    [property: JsonPropertyName("codeVerifier")] string CodeVerifier,
    [property: JsonPropertyName("grantType")] string GrantType = "authorization_code");

public sealed record TokenRequest(
    [property: JsonPropertyName("grantType")] string GrantType,
    [property: JsonPropertyName("code")] string? Code = null,
    [property: JsonPropertyName("redirectUri")] string? RedirectUri = null,
    [property: JsonPropertyName("clientId")] string? ClientId = null,
    [property: JsonPropertyName("codeVerifier")] string? CodeVerifier = null,
    [property: JsonPropertyName("refreshToken")] string? RefreshToken = null,
    [property: JsonPropertyName("deviceCode")] string? DeviceCode = null,
    [property: JsonPropertyName("clientAssertion")] string? ClientAssertion = null,
    [property: JsonPropertyName("clientAssertionType")] string? ClientAssertionType = null,
    [property: JsonPropertyName("scope")] string? Scope = null);

public sealed record TokenResponse(
    [property: JsonPropertyName("access_token")] string AccessToken,
    [property: JsonPropertyName("expires_in")] int ExpiresIn,
    [property: JsonPropertyName("token_type")] string TokenType = "Bearer",
    [property: JsonPropertyName("refresh_token")] string? RefreshToken = null,
    [property: JsonPropertyName("refresh_token_expires_in")] int? RefreshTokenExpiresIn = null,
    [property: JsonPropertyName("scope")] string? Scope = null,
    [property: JsonPropertyName("id_token")] string? IdToken = null);

public sealed record RefreshTokenRequest(
    [property: JsonPropertyName("refreshToken")] string RefreshToken,
    [property: JsonPropertyName("deviceId")] string? DeviceId = null,
    [property: JsonPropertyName("sessionId")] string? SessionId = null);

public sealed record RevokeTokenRequest(
    [property: JsonPropertyName("token")] string Token,
    [property: JsonPropertyName("tokenTypeHint")] string? TokenTypeHint = null,
    [property: JsonPropertyName("sessionId")] string? SessionId = null);

public sealed record RevokeDeviceRequest(
    [property: JsonPropertyName("deviceId")] string DeviceId,
    [property: JsonPropertyName("sessionId")] string? SessionId = null,
    [property: JsonPropertyName("reason")] string? Reason = null);

public sealed record RevokeResponse(
    [property: JsonPropertyName("revoked")] bool Revoked,
    [property: JsonPropertyName("sessionId")] string? SessionId = null);

public sealed record UserInfoResponse(
    [property: JsonPropertyName("sub")] string Subject,
    [property: JsonPropertyName("employeeId")] string EmployeeId,
    [property: JsonPropertyName("orgNodeId")] string OrgNodeId,
    [property: JsonPropertyName("sessionId")] string SessionId,
    [property: JsonPropertyName("roles")] IReadOnlyList<string> Roles,
    [property: JsonPropertyName("scope")] string Scope,
    [property: JsonPropertyName("deviceId")] string? DeviceId = null,
    [property: JsonPropertyName("name")] string? Name = null,
    [property: JsonPropertyName("email")] string? Email = null);

public sealed record TokenClaims(
    [property: JsonPropertyName("sub")] string Subject,
    [property: JsonPropertyName("org_node_id")] string OrgNodeId,
    [property: JsonPropertyName("session_id")] string SessionId,
    [property: JsonPropertyName("device_id")] string DeviceId,
    [property: JsonPropertyName("client_id")] string ClientId,
    [property: JsonPropertyName("scope")] string Scope,
    [property: JsonPropertyName("aud")] string Audience,
    [property: JsonPropertyName("exp")] long ExpiresAtUnixSeconds,
    [property: JsonPropertyName("iat")] long IssuedAtUnixSeconds,
    [property: JsonPropertyName("jti")] string TokenId,
    [property: JsonPropertyName("auth_time")] long AuthenticationTimeUnixSeconds,
    [property: JsonPropertyName("amr")] IReadOnlyList<string> AuthenticationMethods);

public sealed record TokenMetadata(
    [property: JsonPropertyName("jti")] string TokenId,
    [property: JsonPropertyName("tokenType")] string TokenType,
    [property: JsonPropertyName("sessionId")] string SessionId,
    [property: JsonPropertyName("issuedAt")] DateTimeOffset IssuedAt,
    [property: JsonPropertyName("expiresAt")] DateTimeOffset ExpiresAt,
    [property: JsonPropertyName("status")] TokenStatus Status);

public sealed record LogoutRequest(
    [property: JsonPropertyName("sessionId")] string? SessionId = null,
    [property: JsonPropertyName("revokeAllDevices")] bool RevokeAllDevices = false);

public sealed record LogoutResponse(
    [property: JsonPropertyName("loggedOut")] bool LoggedOut,
    [property: JsonPropertyName("revokedSessionCount")] int RevokedSessionCount);

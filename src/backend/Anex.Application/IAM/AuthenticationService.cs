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

// Modified to add scoped API key authentication (2026-12-23).
// Modified to support multiple identity providers and optional local passwords (2026-12-24).
// Modified to separate external identity scopes from Anex authorization scopes (2026-12-25).
// Modified to preserve verified device approval authentication context (2026-12-25).
// Modified to resolve admin-managed identity providers from persistence (2026-12-25).
// Modified to throttle last-activity writes during session validation (2026-12-29).
// Modified to scope sign-in failure metrics and exclude non-login authentication failures (2026-12-29).
// Modified to isolate session revocation and preserve verified authentication context (2026-12-31).

using System.Security.Cryptography;
using System.Text;
using Anex.Application.Common;
using Anex.Contracts.Auth;
using Anex.Contracts.Common;
using Anex.Contracts.Identity;
using Anex.Core.Primitives;
using Anex.Domain;
using Anex.Domain.Iam;
using Anex.Domain.Security;
using ApplicationException = Anex.Application.Common.ApplicationException;
using AuthorizationRequestDomain = Anex.Domain.Iam.AuthorizationRequest;
using EntityStatus = Anex.Domain.EntityStatus;
using ModelCapabilities = Anex.Domain.Catalog.ModelCapabilities;
using ModelProtocol = Anex.Domain.ModelProtocol;

namespace Anex.Application.Iam;

public sealed class AuthenticationService(IUnitOfWork unitOfWork, IPermissionContextAccessor permissions,
    IAuditWriter auditWriter, IApplicationClock clock, ITraceContextAccessor traceContext,
    IEmployeeTokenIssuer employeeTokens, IWorkloadTokenIssuer workloadTokens, ITokenPolicy tokenPolicy,
    IAuthConfiguration configuration, IExternalIdentityClient externalIdentityClient, ISecretProtector secrets,
    IWorkloadAuthenticator workloadAuthenticator)
    : ApplicationServiceBase(unitOfWork, permissions, auditWriter, clock, traceContext), IAuthenticationService
{
    private const int PasswordIterations = 600_000;
    private const int PasswordSaltLength = 32;
    private const int PasswordHashLength = 32;
    private const string DefaultEmployeeScopes = "openid profile email offline_access model:invoke workspace:report telemetry:write tool:report mcp:report";
    private static readonly byte[] DummyPasswordSalt = RandomNumberGenerator.GetBytes(PasswordSaltLength);
    private static readonly byte[] DummyPasswordHash = Rfc2898DeriveBytes.Pbkdf2("anex-invalid-login",
        DummyPasswordSalt, PasswordIterations, HashAlgorithmName.SHA256, PasswordHashLength);

    public Task<Result<AuthProviderDiscoveryResponse>> GetAuthProvidersAsync() =>
        ExecuteAsync(async () =>
        {
            var providers = await GetEffectiveProvidersAsync();
            return new AuthProviderDiscoveryResponse(
                providers.Select(provider => new AuthProviderSummary(provider.Id, provider.DisplayName, provider.Kind))
                    .ToArray(),
                configuration.LocalPasswordEnabled);
        });

    public Task<Result<TokenResponse>> LoginWithPasswordAsync(PasswordLoginRequest request) =>
        ExecuteAsync(async () =>
        {
            if (!configuration.LocalPasswordEnabled)
            {
                throw new ApplicationException(404, "local-password-disabled", "Local password sign-in is not enabled.");
            }

            if (string.IsNullOrWhiteSpace(request.Username) || request.Username.Length > 320 ||
                string.IsNullOrWhiteSpace(request.Password) || request.Password.Length > 1024 ||
                request.DeviceId?.Length > 128)
            {
                throw new ApplicationException(401, "invalid-credentials", "The username or password is incorrect.");
            }

            var normalizedUsername = NormalizeUsername(request.Username);
            var credential = UnitOfWork.Repository<LocalPasswordCredential>().Query(c => c.User)
                .SingleOrDefault(c => c.NormalizedUsername == normalizedUsername);
            var validPassword = credential is null
                ? VerifyPassword(request.Password, DummyPasswordSalt, DummyPasswordHash, PasswordIterations)
                : VerifyPassword(request.Password, Convert.FromBase64String(credential.Salt),
                    Convert.FromBase64String(credential.PasswordHash), credential.Iterations);
            if (credential is null || credential.IsLocked(Clock.UtcNow) || !validPassword ||
                credential.User?.Status != EntityStatus.Enabled)
            {
                credential?.RecordFailure(Clock.UtcNow);
                await UnitOfWork.SaveChangesAsync();
                await AuditWriter.WriteAsync("auth.password.failure", "Identity", "local-password",
                    "Failure", TraceContext.TraceId, category: "Authentication",
                    organizationId: credential?.User?.OrganizationId);
                throw new ApplicationException(401, "invalid-credentials", "The username or password is incorrect.");
            }

            credential.ResetFailures(Clock.UtcNow);
            var user = credential.User!;
            var response = await IssueEmployeeSessionAsync(user,
                string.IsNullOrWhiteSpace(request.DeviceId) ? Guid.NewGuid().ToString("N") : request.DeviceId,
                request.ClientId ?? "anex-web", DefaultEmployeeScopes, Clock.UtcNow, ["pwd"]);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("auth.password.success", "Session", user.Id.ToString(),
                category: "Authentication", organizationId: user.OrganizationId);
            return response with { RefreshTokenExpiresIn = (int)tokenPolicy.RefreshTokenLifetime.TotalSeconds };
        });

    public Task<Result<LocalPasswordStatus>> GetLocalPasswordStatusAsync(string userId) =>
        ExecuteAsync(() =>
        {
            RequirePlatformAdmin();
            var id = ParseId(userId);
            var credential = UnitOfWork.Repository<LocalPasswordCredential>().Query()
                .SingleOrDefault(item => item.UserId == id);
            return Task.FromResult(new LocalPasswordStatus(configuration.LocalPasswordEnabled,
                credential?.NormalizedUsername, credential?.UpdatedAt));
        });

    public Task<Result<LocalPasswordStatus>> SetLocalPasswordAsync(string userId, SetLocalPasswordRequest request) =>
        ExecuteAsync(async () =>
        {
            RequirePlatformAdmin();
            if (!configuration.LocalPasswordEnabled)
            {
                throw new ApplicationException(409, "local-password-disabled", "Enable local password sign-in before setting a password.");
            }

            ValidateNewPassword(request.Password);
            var userIdValue = ParseId(userId);
            var user = await UnitOfWork.Repository<User>().FindAsync(userIdValue) ?? throw new KeyNotFoundException();
            if (string.IsNullOrWhiteSpace(user.Email))
            {
                throw new ApplicationException(400, "user-email-required", "A user email is required for local password sign-in.");
            }

            var username = NormalizeUsername(user.Email);
            if (UnitOfWork.Repository<LocalPasswordCredential>().Query()
                .Any(item => item.UserId != user.Id && item.NormalizedUsername == username))
            {
                throw new ApplicationException(409, "username-already-used", "Another account already uses this email for local sign-in.");
            }

            var (hash, salt) = HashPassword(request.Password);
            var credential = UnitOfWork.Repository<LocalPasswordCredential>().Query()
                .SingleOrDefault(item => item.UserId == user.Id);
            if (credential is null)
            {
                credential = new LocalPasswordCredential(Guid.NewGuid(), user.Id, username, hash, salt, PasswordIterations);
                await UnitOfWork.Repository<LocalPasswordCredential>().AddAsync(credential);
            }
            else
            {
                credential.ChangePassword(username, hash, salt, PasswordIterations, Clock.UtcNow);
            }

            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("auth.password.admin-reset", "User", user.Id.ToString(),
                category: "Authentication", organizationId: user.OrganizationId);
            return new LocalPasswordStatus(true, credential.NormalizedUsername, credential.UpdatedAt);
        });

    public Task<Result<IReadOnlyList<ExternalIdentitySummary>>> GetExternalIdentitiesAsync(string userId) =>
        ExecuteAsync(() =>
        {
            RequirePlatformAdmin();
            var id = ParseId(userId);
            var identities = UnitOfWork.Repository<ExternalIdentity>().Query()
                .Where(identity => identity.UserId == id)
                .OrderBy(identity => identity.ProviderId)
                .ToArray()
                .Select(ToExternalIdentitySummary)
                .ToArray();
            return Task.FromResult<IReadOnlyList<ExternalIdentitySummary>>(identities);
        });

    public Task<Result<ExternalIdentitySummary>> LinkExternalIdentityAsync(string userId, LinkExternalIdentityRequest request) =>
        ExecuteAsync(async () =>
        {
            RequirePlatformAdmin();
            var user = await UnitOfWork.Repository<User>().FindAsync(ParseId(userId)) ?? throw new KeyNotFoundException();
            var provider = await FindExternalProviderAsync(request.ProviderId);
            if (string.IsNullOrWhiteSpace(request.Subject) || request.Subject.Length > 512 ||
                request.TenantId?.Length > 256)
            {
                throw new ApplicationException(400, "invalid-external-identity", "The external identity is invalid.");
            }

            if (UnitOfWork.Repository<ExternalIdentity>().Query().Any(identity =>
                identity.ProviderId == provider.Id && identity.Subject == request.Subject.Trim() &&
                identity.TenantId == NormalizeTenantId(request.TenantId)))
            {
                throw new ApplicationException(409, "external-identity-linked", "This external identity is already linked.");
            }

            var identity = new ExternalIdentity(Guid.NewGuid(), user.Id, provider.Id, request.Subject, request.TenantId);
            await UnitOfWork.Repository<ExternalIdentity>().AddAsync(identity);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("auth.identity.link", "User", user.Id.ToString(),
                Serialize(new { providerId = provider.Id }), "Authentication", user.OrganizationId);
            return ToExternalIdentitySummary(identity);
        });

    public Task<Result> RemoveExternalIdentityAsync(string userId, string identityId) =>
        ExecuteAsync(async () =>
        {
            RequirePlatformAdmin();
            var user = await UnitOfWork.Repository<User>().FindAsync(ParseId(userId)) ?? throw new KeyNotFoundException();
            var identity = UnitOfWork.Repository<ExternalIdentity>().Query()
                .SingleOrDefault(item => item.Id == ParseId(identityId) && item.UserId == user.Id)
                ?? throw new KeyNotFoundException();
            UnitOfWork.Repository<ExternalIdentity>().Remove(identity);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("auth.identity.unlink", "User", user.Id.ToString(),
                Serialize(new { providerId = identity.ProviderId }), "Authentication", user.OrganizationId);
        });

    public Task<Result<AuthorizationStartResponse>> StartAuthorizationAsync(Anex.Contracts.Auth.AuthorizationRequest request) =>
        ExecuteAsync(async () =>
        {
            ValidateRedirectUri(new Uri(request.RedirectUri));
            ValidateScopes(request.Scope);
            var verifier = RandomToken();
            var challenge = PkceChallenge(verifier);
            var state = RandomToken();
            var nonce = RandomToken();
            var providers = await GetEffectiveProvidersAsync();
            ExternalIdentityProvider provider;
            if (string.IsNullOrWhiteSpace(request.ProviderId) &&
                configuration.DevelopmentIdentitiesEnabled && providers.Count == 0)
            {
                provider = new ExternalIdentityProvider("development", "Development", "Development", string.Empty,
                    string.Empty, null, null);
            }
            else
            {
                var requestedProviderId = string.IsNullOrWhiteSpace(request.ProviderId)
                    ? ResolveDefaultProviderId(providers)
                    : request.ProviderId;
                if (string.IsNullOrWhiteSpace(requestedProviderId))
                {
                    throw providers.Count == 0
                        ? new ApplicationException(404, "auth-provider-not-found", "No authentication provider is configured.")
                        : new ApplicationException(400, "auth-provider-required", "Select an authentication provider.");
                }

                provider = FindExternalProvider(providers, requestedProviderId);
            }

            var providerId = provider.Id;
            var callbackUri = new Uri(configuration.Issuer.TrimEnd('/') + "/oauth/authorize/callback");
            var pending = new AuthorizationRequestDomain(Guid.NewGuid(), request.ClientId, request.DeviceId,
                request.RedirectUri, challenge, "S256", request.Scope, Clock.UtcNow.AddMinutes(10),
                await secrets.ProtectAsync(verifier), nonce, providerId: provider.Id);
            pending.AttachState(Hash(state));
            pending.AttachStateValue(state);
            await UnitOfWork.Repository<AuthorizationRequestDomain>().AddAsync(pending);
            await UnitOfWork.SaveChangesAsync();
            var url = configuration.DevelopmentIdentitiesEnabled && provider.Kind.Equals("Development", StringComparison.OrdinalIgnoreCase)
                ? $"{configuration.Issuer.TrimEnd('/')}/oauth/authorize?request_id={pending.Id}"
                : externalIdentityClient.BuildAuthorizationUrl(provider, callbackUri, challenge, state, nonce,
                    !string.IsNullOrWhiteSpace(provider.Scopes) ? provider.Scopes :
                        provider.Kind.Equals("Oidc", StringComparison.OrdinalIgnoreCase) ? "openid profile email" : string.Empty,
                    request.LoginHint);
            return new AuthorizationStartResponse(url, state, verifier, pending.ExpiresAt);
        });

    public Task<Result<ExternalAuthorizationRedirect>> CompleteExternalAuthorizationAsync(string state, string code, string callbackUri) =>
        ExecuteAsync(async () =>
        {
            var pending = UnitOfWork.Repository<AuthorizationRequestDomain>().Query()
                .SingleOrDefault(r => r.StateHash == Hash(state)) ?? throw new ApplicationException(400, "invalid-state", "The authorization state is invalid.");
            var provider = await FindExternalProviderAsync(pending.ProviderId);
            var identity = await externalIdentityClient.ExchangeCodeAsync(provider, code, new Uri(callbackUri),
                await secrets.UnprotectAsync(pending.ProtectedCodeVerifier), pending.Nonce);
            var linkedIdentity = UnitOfWork.Repository<ExternalIdentity>().Query()
                .SingleOrDefault(item => item.ProviderId == provider.Id && item.Subject == identity.Subject &&
                    item.TenantId == NormalizeTenantId(identity.TenantId));
            var user = linkedIdentity is not null
                ? await UnitOfWork.Repository<User>().FindAsync(linkedIdentity.UserId)
                : configuration.LegacyOidcCompatibilityEnabled && provider.Id == "company"
                    ? UnitOfWork.Repository<User>().Query().SingleOrDefault(item => item.Subject == identity.Subject)
                    : null;
            if (user is null)
            {
                throw new ApplicationException(403, "identity-not-linked", "This identity is not linked to an Anex account.");
            }
            EnsureUserActive(user);
            var authorizationCode = RandomToken();
            pending.Approve(user.Id, Hash(authorizationCode), null, Hash(state), Hash(identity.Subject), Clock.UtcNow,
                identity.AuthenticationMethods, identity.AuthenticationTime);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("auth.external.success", "Session", user.Id.ToString(),
                Serialize(new { providerId = provider.Id }), "Authentication", user.OrganizationId);
            return new ExternalAuthorizationRedirect(pending.RedirectUri, authorizationCode, state);
        });

    public Task<Result<ExternalAuthorizationRedirect>> ApproveDevelopmentAuthorizationAsync(Guid requestId) =>
        ExecuteAsync(async () =>
        {
            if (!configuration.DevelopmentIdentitiesEnabled)
            {
                throw new ApplicationException(404, "not-found", "Development authorization is disabled.");
            }

            var pending = await UnitOfWork.Repository<AuthorizationRequestDomain>().FindAsync(requestId)
                          ?? throw new ApplicationException(404, "not-found", "The authorization request was not found.");
            var user = UnitOfWork.Repository<User>().Query().Single(u => u.Subject == configuration.DevelopmentSubject);
            EnsureUserActive(user);
            var authorizationCode = RandomToken();
            var state = pending.StateValue ?? throw new ApplicationException(409, "state-missing", "The authorization request has no original state.");
            pending.Approve(user.Id, Hash(authorizationCode), null, Hash(state), Hash(user.Subject), Clock.UtcNow);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("auth.login", "Session", user.Id.ToString(), category: "Authentication", organizationId: user.OrganizationId);
            return new ExternalAuthorizationRedirect(pending.RedirectUri, authorizationCode, state);
        });

    public Task<Result<TokenResponse>> ExchangeAuthorizationCodeAsync(AuthorizationCodeTokenRequest request) =>
        ExecuteAsync(async () =>
        {
            var pending = UnitOfWork.Repository<AuthorizationRequestDomain>().Query()
                .SingleOrDefault(r => r.AuthorizationCodeHash == Hash(request.Code) && r.ClientId == request.ClientId)
                ?? throw new ApplicationException(400, "invalid-code", "The authorization code is invalid.");
            if (pending.RedirectUri != request.RedirectUri || pending.ExpiresAt <= Clock.UtcNow || pending.Status != EntityStatus.Enabled)
            {
                throw new ApplicationException(400, "invalid-code", "The authorization code is invalid or expired.");
            }

            if (PkceChallenge(request.CodeVerifier) != pending.CodeChallenge)
            {
                throw new ApplicationException(400, "invalid-pkce", "The PKCE verifier is invalid.");
            }

            var user = await UnitOfWork.Repository<User>().FindAsync(pending.UserId!.Value) ?? throw new KeyNotFoundException();
            EnsureUserActive(user);
            var response = await IssueEmployeeSessionAsync(user, pending.DeviceId ?? Guid.NewGuid().ToString("N"),
                request.ClientId, pending.Scopes, pending.AuthenticationTime ?? Clock.UtcNow,
                (pending.AuthenticationMethods ?? "oidc").Split(',', StringSplitOptions.RemoveEmptyEntries));
            pending.Complete(Clock.UtcNow);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("auth.token.issue", "Session", response.RefreshToken is null ? user.Id.ToString() : user.Id.ToString(),
                category: "Authentication", organizationId: user.OrganizationId);
            return response;
        });

    public Task<Result<DeviceAuthorizationResponse>> StartDeviceAuthorizationAsync(DeviceAuthorizationRequest request) =>
        ExecuteAsync(async () =>
        {
            ValidateScopes(request.Scope);
            var deviceCode = RandomToken();
            var userCode = RandomToken(8);
            var pending = new AuthorizationRequestDomain(Guid.NewGuid(), request.ClientId, request.DeviceId,
                $"{configuration.Issuer.TrimEnd('/')}/oauth/device", PkceChallenge(deviceCode), "S256", request.Scope,
                Clock.UtcNow.AddMinutes(15), await secrets.ProtectAsync(deviceCode), RandomToken(), true);
            pending.AttachUserCode(Hash(userCode));
            pending.AttachDeviceCode(Hash(deviceCode));
            await UnitOfWork.Repository<AuthorizationRequestDomain>().AddAsync(pending);
            await UnitOfWork.SaveChangesAsync();
            var verification = $"{configuration.Issuer.TrimEnd('/')}/oauth/device";
            return new DeviceAuthorizationResponse(deviceCode, userCode, verification, 900,
                verification + "?user_code=" + userCode, 5);
        });

    public Task<Result<DeviceAuthorizationResponse>> ApproveDeviceAuthorizationAsync(Guid deviceRequestId) =>
        ExecuteAsync(async () =>
        {
            var pending = await UnitOfWork.Repository<AuthorizationRequestDomain>().FindAsync(deviceRequestId)
                          ?? throw new ApplicationException(404, "not-found", "The device request was not found.");
            return await ApproveDeviceRequestAsync(pending);
        });

    public Task<Result<DeviceAuthorizationResponse>> ApproveDeviceAuthorizationByUserCodeAsync(string userCode) =>
        ExecuteAsync(async () =>
        {
            var pending = UnitOfWork.Repository<AuthorizationRequestDomain>().Query()
                .SingleOrDefault(r => r.UserCodeHash == Hash(userCode))
                ?? throw new ApplicationException(404, "not-found", "The device request was not found.");
            return await ApproveDeviceRequestAsync(pending);
        });

    private async Task<DeviceAuthorizationResponse> ApproveDeviceRequestAsync(AuthorizationRequestDomain pending)
    {
        var context = Permissions.Current;
        if (context.SubjectId == Guid.Empty || context.SessionId is null)
        {
            throw new UnauthorizedAccessException();
        }

        var user = await UnitOfWork.Repository<User>().FindAsync(context.SubjectId) ?? throw new KeyNotFoundException();
        EnsureUserActive(user);
        var code = RandomToken();
        pending.Approve(user.Id, Hash(code), pending.UserCodeHash, null, Hash(user.Subject), Clock.UtcNow,
            context.AuthenticationMethods is { Count: > 0 } ? context.AuthenticationMethods : ["device_code"],
            context.AuthenticationTime);
        await UnitOfWork.SaveChangesAsync();
        return new DeviceAuthorizationResponse(pending.UserCodeHash ?? string.Empty, string.Empty,
            $"{configuration.Issuer.TrimEnd('/')}/oauth/device", 900, null, 5);
    }

    public Task<Result<TokenResponse>> ExchangeDeviceCodeAsync(DeviceTokenRequest request) =>
        ExecuteAsync(async () =>
        {
            var result = await UnitOfWork.InTransactionAsync(async () =>
            {
                var pending = UnitOfWork.Repository<AuthorizationRequestDomain>().Query()
                    .SingleOrDefault(r => r.DeviceFlow && r.Status == EntityStatus.Enabled &&
                        r.ExpiresAt > Clock.UtcNow && r.DeviceCodeHash == Hash(request.DeviceCode) && r.ClientId == request.ClientId)
                    ?? throw new ApplicationException(400, "invalid_grant", "The device code is invalid.");
                if (pending.UserId is null)
                {
                    throw new ApplicationException(400, "authorization_pending", "The user has not completed authorization.");
                }

                var user = await UnitOfWork.Repository<User>().FindAsync(pending.UserId.Value) ?? throw new KeyNotFoundException();
                EnsureUserActive(user);
                var response = await IssueEmployeeSessionAsync(user, pending.DeviceId ?? Guid.NewGuid().ToString("N"),
                    request.ClientId, pending.Scopes, pending.AuthenticationTime ?? Clock.UtcNow,
                    (pending.AuthenticationMethods ?? "device_code").Split(',', StringSplitOptions.RemoveEmptyEntries));
                pending.Complete(Clock.UtcNow);
                await UnitOfWork.SaveChangesAsync();
                return Result.Success(response);
            });
            if (result.IsFailure)
            {
                throw new ApplicationException(400, "invalid_grant", "The device code is invalid or was already consumed.");
            }

            return result.Value;
        });

    public Task<Result<TokenResponse>> RefreshTokenAsync(RefreshTokenRequest request) =>
        ExecuteAsync(() => RotateRefreshTokenAsync(request.RefreshToken, request.DeviceId));

    public async Task<Result<TokenResponse>> ExchangeTokenAsync(TokenRequest request)
    {
        try
        {
            return request.GrantType switch
            {
                "refresh_token" when !string.IsNullOrWhiteSpace(request.RefreshToken) =>
                    Result.Success(await RotateRefreshTokenAsync(request.RefreshToken, null)),
                "authorization_code" when !string.IsNullOrWhiteSpace(request.Code) => await ExchangeAuthorizationCodeAsync(
                    new AuthorizationCodeTokenRequest(request.Code, request.RedirectUri ?? string.Empty,
                        request.ClientId ?? string.Empty, request.CodeVerifier ?? string.Empty)),
                "urn:ietf:params:oauth:grant-type:device_code" when !string.IsNullOrWhiteSpace(request.DeviceCode) =>
                    await ExchangeDeviceCodeAsync(new DeviceTokenRequest(request.DeviceCode, request.ClientId ?? string.Empty)),
                _ => throw new ApplicationException(400, "unsupported_grant", "The requested grant is not supported.")
            };
        }
        catch (Exception exception)
        {
            return ResultFactory.FromException<TokenResponse>(exception);
        }
    }

    public Task<Result<RevokeResponse>> RevokeAsync(RevokeTokenRequest request) =>
        ExecuteAsync(async () =>
        {
            Session? session;
            if (!string.IsNullOrWhiteSpace(request.Token))
            {
                var token = UnitOfWork.Repository<RefreshToken>().Query(t => t.Session)
                    .SingleOrDefault(t => t.TokenHash == Hash(request.Token));
                session = token?.Session;
            }
            else if (!string.IsNullOrWhiteSpace(request.SessionId))
            {
                var context = Permissions.Current;
                if (context.SubjectId == Guid.Empty)
                {
                    throw new ApplicationException(401, "unauthorized", "Authentication is required to revoke by session identifier.");
                }

                session = UnitOfWork.Repository<Session>().Query().SingleOrDefault(s => s.Id == ParseId(request.SessionId));
                if (session is not null && !context.IsPlatformAdmin && session.UserId != context.SubjectId)
                {
                    throw new UnauthorizedAccessException();
                }
            }
            else
            {
                return new RevokeResponse(false, null);
            }

            if (session is null)
            {
                return new RevokeResponse(false, null);
            }

            session.Revoke(Clock.UtcNow, "token-revoked");
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("auth.token.revoke", "Session", session.Id.ToString(), category: "Authentication", organizationId: session.OrganizationId);
            return new RevokeResponse(true, session.Id.ToString());
        });

    public Task<Result<LogoutResponse>> LogoutAsync(LogoutRequest request) => RevokeOwnSessionsAsync(request, false);

    public Task<Result<LogoutResponse>> RevokeOtherSessionsAsync() => RevokeOwnSessionsAsync(new LogoutRequest(null, false), true);

    private Task<Result<LogoutResponse>> RevokeOwnSessionsAsync(LogoutRequest request, bool exceptCurrent) =>
        ExecuteAsync(async () =>
        {
            var context = Permissions.Current;
            if (context.SubjectId == Guid.Empty)
            {
                throw new UnauthorizedAccessException();
            }

            var query = UnitOfWork.Repository<Session>().Query(s => s.RefreshTokens)
                .Where(s => s.UserId == context.SubjectId && s.Status == EntityStatus.Enabled && s.RefreshExpiresAt > Clock.UtcNow);
            if (exceptCurrent)
            {
                var currentId = RequireCurrentSession(context);
                query = query.Where(s => s.Id != currentId);
            }
            else if (!request.RevokeAllDevices)
            {
                var sessionId = ParseId(request.SessionId ?? context.SessionId?.ToString() ?? string.Empty);
                query = query.Where(s => s.Id == sessionId);
            }

            var sessions = query.ToArray();
            var result = await UnitOfWork.InTransactionAsync(async () =>
            {
                foreach (var session in sessions)
                {
                    session.Revoke(Clock.UtcNow, exceptCurrent ? "revoke-others" : "logout");
                }

                await UnitOfWork.SaveChangesAsync();
                await AuditAsync(exceptCurrent ? "auth.sessions.revoke-others" : "auth.logout", "Session",
                    context.SessionId?.ToString() ?? string.Empty, Serialize(new { count = sessions.Length }),
                    category: "Authentication", organizationId: context.OrganizationId);
                return Result.Success(new LogoutResponse(true, sessions.Length));
            });
            if (result.IsFailure)
            {
                throw new ApplicationException(409, "session-revoke-conflict", "The session revocation conflicted with another request.");
            }

            return result.Value;
        });

    public Task<Result<UserInfoResponse>> GetUserInfoAsync() =>
        ExecuteAsync(async () =>
        {
            var context = Permissions.Current;
            if (context.SubjectId == Guid.Empty)
            {
                throw new UnauthorizedAccessException();
            }

            var user = await UnitOfWork.Repository<User>().FindAsync(context.SubjectId) ?? throw new KeyNotFoundException();
            var session = context.SessionId is { } sessionId
                ? UnitOfWork.Repository<Session>().Query(s => s.Device, s => s.User)
                    .SingleOrDefault(s => s.Id == sessionId)
                : null;
            var roles = UnitOfWork.Repository<UserRole>().Query(r => r.Role).Where(r => r.UserId == user.Id).Select(r => r.Role!.Name).ToArray();
            return new UserInfoResponse(user.Id.ToString(), user.Id.ToString(), user.OrganizationId.ToString(),
                session?.Id.ToString() ?? string.Empty, roles, session?.Scopes ?? string.Join(' ', context.Permissions),
                session?.Device?.Identifier, user.DisplayName, user.Email);
        });

    public Task<Result<PagedResponse<DeviceSessionResponse>>> GetMyDevicesAsync(int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            var context = Permissions.Current;
            if (context.SubjectId == Guid.Empty)
            {
                throw new UnauthorizedAccessException();
            }

            var query = UnitOfWork.Repository<Session>().Query(s => s.Device).Where(s => s.UserId == context.SubjectId)
                .OrderByDescending(s => s.LastActivityAt).ThenByDescending(s => s.Id);
            return PageAsync(query, page, pageSize, session => ToDeviceSession(session, context.SessionId));
        });

    public Task<Result<PagedResponse<DeviceSessionResponse>>> GetDevicesAsync(int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            var context = Permissions.Current;
            var query = VisibleSessions(context).OrderByDescending(s => s.LastActivityAt).ThenByDescending(s => s.Id);
            return PageAsync(query, page, pageSize, session => ToDeviceSession(session, context.SessionId));
        }, Anex.Domain.Permissions.SessionRead);

    private IQueryable<Session> VisibleSessions(PermissionContext context)
    {
        context.Require(Anex.Domain.Permissions.SessionRead);
        var query = UnitOfWork.Repository<Session>().Query(s => s.Device);
        return context.IsPlatformAdmin ? query : query.Where(s =>
            s.UserId == context.SubjectId || context.OrganizationScope.Contains(s.OrganizationId));
    }

    public Task<Result<string>> ExportDevicesAsync() =>
        ExecuteAsync(() =>
        {
            var csv = new System.Text.StringBuilder("sessionId,employeeId,orgNodeId,clientType,device,lastActivityAt,status\n");
            foreach (var session in VisibleSessions(Permissions.Current).OrderByDescending(s => s.LastActivityAt).ThenByDescending(s => s.Id).ToArray())
            {
                csv.AppendLine(Anex.Application.Common.CsvEncoder.Line(session.Id, session.UserId, session.OrganizationId, session.ClientId,
                    session.Device?.DisplayName, session.LastActivityAt.ToString("O"), SessionStatus(session)));
            }

            return Task.FromResult(csv.ToString());
        }, Anex.Domain.Permissions.SessionRead);

    private static Guid RequireCurrentSession(PermissionContext context) =>
        context.SessionId is { } id && id != Guid.Empty ? id : throw new UnauthorizedAccessException();

    public Task<Result<RevokeResponse>> RevokeDeviceAsync(RevokeDeviceRequest request) =>
        ExecuteAsync(async () =>
        {
            var context = Permissions.Current;
            if (context.SubjectId == Guid.Empty)
            {
                throw new UnauthorizedAccessException();
            }

            var deviceId = ParseId(request.DeviceId);
            if (request.SessionId is not null)
            {
                var selectedId = ParseId(request.SessionId);
                if (selectedId == RequireCurrentSession(context))
                {
                    throw new ApplicationException(409, "current-session", "Use sign out to end the current session.");
                }

                var selected = UnitOfWork.Repository<Session>().Query(s => s.RefreshTokens).SingleOrDefault(s =>
                    s.Id == selectedId && s.DeviceId == deviceId && s.UserId == context.SubjectId);
                if (selected is null || !selected.IsActive(Clock.UtcNow))
                {
                    return new RevokeResponse(false, selectedId.ToString());
                }

                var revocation = await UnitOfWork.InTransactionAsync(async () =>
                {
                    selected.Revoke(Clock.UtcNow, "session-revoked");
                    await UnitOfWork.SaveChangesAsync();
                    await AuditAsync("auth.session.revoke", "Session", selectedId.ToString(),
                        category: "Authentication", organizationId: selected.OrganizationId);
                    return Result.Success(new RevokeResponse(true, selectedId.ToString()));
                });
                if (revocation.IsFailure)
                {
                    throw new ApplicationException(409, "session-revoke-conflict", "The session revocation conflicted with another request.");
                }

                return revocation.Value;
            }

            var device = await UnitOfWork.Repository<Device>().FindAsync(deviceId);
            var sessions = UnitOfWork.Repository<Session>().Query(s => s.RefreshTokens).Where(s => s.DeviceId == deviceId).ToArray();
            if (sessions.Length == 0 && device is null)
            {
                return new RevokeResponse(false, null);
            }

            var organizationId = sessions.FirstOrDefault()?.OrganizationId;
            var exclusivelyOwn = sessions.Length > 0 && sessions.All(session => session.UserId == context.SubjectId);
            if (!exclusivelyOwn && !context.Has(Anex.Domain.Permissions.SessionRevoke))
            {
                throw new ApplicationException(403, "session-revoke-required", "Device-wide or shared-device revocation requires session revocation permission.");
            }

            if (!context.IsPlatformAdmin && (sessions.Length == 0 || !sessions.All(session => session.UserId == context.SubjectId ||
                context.OrganizationScope.Contains(session.OrganizationId))))
            {
                throw new UnauthorizedAccessException();
            }

            var result = await UnitOfWork.InTransactionAsync(async () =>
            {
                foreach (var session in sessions)
                {
                    session.Revoke(Clock.UtcNow, request.Reason ?? "device-revoked");
                }

                device?.Revoke(Clock.UtcNow);
                await UnitOfWork.SaveChangesAsync();
                await AuditAsync("auth.device.revoke", "Device", deviceId.ToString(), category: "Authentication", organizationId: organizationId);
                return Result.Success();
            });
            if (result.IsFailure)
            {
                throw new ApplicationException(409, "device-revoke-conflict", "The device revocation conflicted with another request.");
            }

            return new RevokeResponse(true, sessions.Length == 1 ? sessions[0].Id.ToString() : null);
        });

    public Task<Result<DeviceSecurityMetrics>> GetDeviceSecurityMetricsAsync() =>
        ExecuteAsync(() =>
        {
            var context = Permissions.Current;
            var sessions = VisibleSessions(context);
            var totals = sessions.GroupBy(_ => 1).Select(group => new
            {
                Renewals = group.Sum(s => (long)s.RefreshCount),
                Replays = group.Sum(s => (long)s.ReplayCount),
                Revoked = group.Count(s => s.Status == EntityStatus.Disabled),
            }).SingleOrDefault();
            var reportedMethods = sessions.Where(s => s.Status == EntityStatus.Enabled && s.RefreshExpiresAt > Clock.UtcNow &&
                    (s.Device == null || s.Device.Status == EntityStatus.Enabled) && s.AuthenticationMethods != null && s.AuthenticationMethods != "")
                .Select(s => s.AuthenticationMethods!).ToArray();
            decimal? mfaCoverage = reportedMethods.Length == 0 ? null
                : (decimal)reportedMethods.Count(methods => methods.Split(',').Contains("mfa", StringComparer.Ordinal)) / reportedMethods.Length;
            var organizationScope = context.OrganizationScope.Select(id => id.ToString()).ToHashSet();
            var failedLogins = UnitOfWork.Repository<AuditLog>().Query().Count(a =>
                a.Action == "auth.password.failure" && a.Result == "Failure" &&
                (context.IsPlatformAdmin || (a.OrganizationId != null && organizationScope.Contains(a.OrganizationId))));
            return Task.FromResult(new DeviceSecurityMetrics(totals?.Renewals ?? 0, totals?.Replays ?? 0,
                totals?.Revoked ?? 0, failedLogins, mfaCoverage));
        }, Anex.Domain.Permissions.SessionRead);

    public Task<Result<SessionHeartbeatResponse>> HeartbeatAsync(SessionHeartbeatRequest request) =>
        ExecuteAsync(async () =>
        {
            var context = Permissions.Current;
            var session = await UnitOfWork.Repository<Session>().FindAsync(ParseId(request.SessionId)) ?? throw new KeyNotFoundException();
            if (session.UserId != context.SubjectId && !context.IsPlatformAdmin)
            {
                throw new UnauthorizedAccessException();
            }

            session.Touch(request.OccurredAt ?? Clock.UtcNow);
            session.Device?.Touch(Clock.UtcNow);
            await UnitOfWork.SaveChangesAsync();
            return new SessionHeartbeatResponse(session.Id.ToString(), session.LastActivityAt, Clock.UtcNow);
        });

    public Task<Result<TokenResponse>> DevelopmentLoginAsync(DevelopmentLoginRequest request) =>
        ExecuteAsync(async () =>
        {
            if (!configuration.DevelopmentIdentitiesEnabled)
            {
                throw new ApplicationException(404, "not-found", "Development login is disabled.");
            }

            var user = UnitOfWork.Repository<User>().Query().SingleOrDefault(u => u.Subject == request.Subject)
                       ?? throw new ApplicationException(404, "not-found", "The development identity was not found.");
            EnsureUserActive(user);
            user.RecordLogin(Clock.UtcNow, "pwd,mfa");
            var response = await IssueEmployeeSessionAsync(user, request.DeviceId ?? "development-device",
                request.ClientId ?? "anex-cli", string.Join(' ', Anex.Domain.Permissions.Employee), Clock.UtcNow, ["pwd", "mfa"]);
            await UnitOfWork.SaveChangesAsync();
            return response;
        });

    public Task<Result<WorkloadTokenResponse>> IssueWorkloadTokenAsync(WorkloadTokenRequest request) =>
        ExecuteAsync(async () =>
        {
            var workload = await UnitOfWork.Repository<WorkloadIdentity>().FindAsync(ParseId(request.WorkloadIdentityId))
                          ?? throw new ApplicationException(404, "not-found", "The workload identity was not found.");
            if (workload.Status != EntityStatus.Enabled)
            {
                throw new ApplicationException(403, "workload-disabled", "The workload identity is disabled.");
            }

            if (!await workloadAuthenticator.AuthenticateAsync(workload.CertificateThumbprint, request.SignedRequest))
            {
                throw new ApplicationException(403, "workload-authentication-failed", "The workload proof is invalid.");
            }

            if (!request.Scope.Split(' ').All(s => s == Anex.Domain.Permissions.ModelInvoke))
            {
                throw new ApplicationException(403, "invalid-workload-scope", "Workload tokens support model invocation only.");
            }

            var result = await workloadTokens.IssueAsync(workload, request.Scope);
            workload.RotateCertificate(workload.CertificateThumbprint, Clock.UtcNow);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("workload.token.issue", "WorkloadIdentity", workload.Id.ToString(), category: "Authentication", organizationId: workload.OrganizationId);
            return result;
        });

    public Task<Result<PagedResponse<WorkloadIdentitySummary>>> GetWorkloadsAsync(int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            var context = Permissions.Current;
            if (!context.Has(Anex.Domain.Permissions.PermissionRead) && context.SubjectId == Guid.Empty)
            {
                throw new UnauthorizedAccessException();
            }

            return PageAsync(UnitOfWork.Repository<WorkloadIdentity>().Query()
                .Where(w => context.IsPlatformAdmin || w.OwnerUserId == context.SubjectId)
                .ToArray().Select(ToWorkloadSummary).AsQueryable(), page, pageSize);
        });

    public Task<Result<WorkloadIdentitySummary>> CreateWorkloadAsync(CreateWorkloadIdentityRequest request) =>
        ExecuteAsync(async () =>
        {
            var organizationId = ParseId(request.OrgNodeId);
            Permissions.Current.RequireOrganization(organizationId);
            if (request.CertificateThumbprints is null || request.CertificateThumbprints.Count == 0)
            {
                throw new ApplicationException(400, "certificate-required", "A workload certificate thumbprint is required.");
            }

            var owner = await UnitOfWork.Repository<User>().FindAsync(ParseId(request.OwnerEmployeeId))
                ?? throw new ApplicationException(404, "owner-not-found", "The workload owner was not found.");
            if (owner.OrganizationId != organizationId)
            {
                throw new ApplicationException(400, "owner-organization-mismatch", "The workload owner must belong to the workload organization.");
            }

            if (!Permissions.Current.IsPlatformAdmin && owner.Id != Permissions.Current.SubjectId &&
                !Permissions.Current.CanAccessOrganization(organizationId))
            {
                throw new UnauthorizedAccessException();
            }

            var workload = new WorkloadIdentity(Guid.NewGuid(), request.Name, owner.Id,
                organizationId, request.CertificateThumbprints[0])
            { QuotaId = ParseNullableId(request.QuotaId) };
            await UnitOfWork.Repository<WorkloadIdentity>().AddAsync(workload);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("workload.create", "WorkloadIdentity", workload.Id.ToString(), Serialize(new { request.Name }), organizationId: organizationId);
            return ToWorkloadSummary(workload);
        }, Anex.Domain.Permissions.PermissionManage);

    public Task<Result<WorkloadIdentitySummary>> RotateWorkloadCertificateAsync(string id, RotateWorkloadCertificateRequest request) =>
        ExecuteAsync(async () =>
        {
            var workload = await UnitOfWork.Repository<WorkloadIdentity>().FindAsync(ParseId(id)) ?? throw new KeyNotFoundException();
            EnsureWorkloadMutationAllowed(workload);
            if (string.IsNullOrWhiteSpace(request.CertificateThumbprint))
            {
                throw new ApplicationException(400, "certificate-required", "A certificate thumbprint is required.");
            }

            workload.RotateCertificate(request.CertificateThumbprint, Clock.UtcNow);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("workload.certificate.rotate", "WorkloadIdentity", id, category: "Credential", organizationId: workload.OrganizationId);
            return ToWorkloadSummary(workload);
        }, Anex.Domain.Permissions.PermissionManage);

    public Task<Result<WorkloadIdentitySummary>> SetWorkloadStatusAsync(string id, UpdateWorkloadIdentityRequest request) =>
        ExecuteAsync(async () =>
        {
            var workload = await UnitOfWork.Repository<WorkloadIdentity>().FindAsync(ParseId(id)) ?? throw new KeyNotFoundException();
            EnsureWorkloadMutationAllowed(workload);
            var organizationId = ParseId(request.OrgNodeId);
            Permissions.Current.RequireOrganization(organizationId);
            var owner = await UnitOfWork.Repository<User>().FindAsync(workload.OwnerUserId)
                ?? throw new KeyNotFoundException();
            if (owner.OrganizationId != organizationId)
            {
                throw new ApplicationException(400, "owner-organization-mismatch", "The workload owner must belong to the workload organization.");
            }

            workload.Update(request.Name, organizationId, ParseNullableId(request.QuotaId));
            if (DtoMapping.ToDomain(request.Status) == EntityStatus.Disabled)
            {
                workload.Disable(Clock.UtcNow);
                foreach (var apiKey in UnitOfWork.Repository<ApiKey>().Query()
                             .Where(key => key.WorkloadIdentityId == workload.Id && key.Status == EntityStatus.Enabled)
                             .ToArray())
                {
                    apiKey.Revoke(Clock.UtcNow, "workload-disabled");
                }
            }

            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("workload.update", "WorkloadIdentity", id, Serialize(new { request.Status }), organizationId: workload.OrganizationId);
            return ToWorkloadSummary(workload);
        }, Anex.Domain.Permissions.PermissionManage);

    private void EnsureWorkloadMutationAllowed(WorkloadIdentity workload)
    {
        var context = Permissions.Current;
        if (!context.IsPlatformAdmin && workload.OwnerUserId != context.SubjectId &&
            !context.OrganizationScope.Contains(workload.OrganizationId))
        {
            throw new UnauthorizedAccessException();
        }

        context.RequireOrganization(workload.OrganizationId);
    }

    public Task<Result<PermissionSetResponse>> ValidateCurrentSessionAsync() =>
        ExecuteAsync(async () =>
        {
            var context = Permissions.Current;
            if (context.ApiKeyId is not null)
            {
                return new PermissionSetResponse(context.SubjectId.ToString(),
                    context.OrganizationId?.ToString() ?? string.Empty,
                    context.Roles?.ToArray() ?? ["ApiKey"], context.Permissions.ToArray(), [], []);
            }

            if (context.SessionId is null)
            {
                throw new ApplicationException(401, "session-required", "An employee session is required.");
            }

            var session = UnitOfWork.Repository<Session>().Query(s => s.User, s => s.Device)
                .SingleOrDefault(s => s.Id == context.SessionId.Value) ?? throw new KeyNotFoundException();
            if (!session.IsActive(Clock.UtcNow) || session.User?.Status != EntityStatus.Enabled)
            {
                throw new ApplicationException(401, "session-inactive", "The session is no longer active.");
            }

            if (Clock.UtcNow - session.LastActivityAt >= TimeSpan.FromMinutes(5))
            {
                session.Touch(Clock.UtcNow);
                await UnitOfWork.SaveChangesAsync();
            }
            return new PermissionSetResponse(context.SubjectId.ToString(), session.OrganizationId.ToString(),
                UnitOfWork.Repository<UserRole>().Query(r => r.Role).Where(r => r.UserId == session.UserId).Select(r => r.Role!.Name).ToArray(),
                context.Permissions.ToArray(), [], []);
        });

    private async Task<TokenResponse> RotateRefreshTokenAsync(string rawToken, string? deviceId)
    {
        var token = UnitOfWork.Repository<RefreshToken>().Query(t => t.Session, t => t.Session!).SingleOrDefault(t => t.TokenHash == Hash(rawToken))
                    ?? throw new ApplicationException(401, "invalid-refresh-token", "The refresh token is invalid.");
        var session = token.Session!;
        var user = session.User ?? await UnitOfWork.Repository<User>().FindAsync(session.UserId);
        var device = session.Device ?? await UnitOfWork.Repository<Device>().FindAsync(session.DeviceId);
        if (token.Status != EntityStatus.Enabled)
        {
            if (token.RevocationReason == "rotated")
            {
                session.RecordReplay(Clock.UtcNow);
            }

            await UnitOfWork.SaveChangesAsync();
            await AuditWriter.WriteAsync("auth.refresh.replay", "Session", session.Id.ToString(), "Failure", TraceContext.TraceId,
                category: "Authentication", organizationId: session.OrganizationId);
            throw new ApplicationException(401, "refresh-token-replay", "Refresh token replay was detected; the session was revoked.");
        }

        if (!session.IsActive(Clock.UtcNow) || Clock.UtcNow >= token.ExpiresAt)
        {
            throw new ApplicationException(401, "invalid-refresh-token", "The refresh token is expired or revoked.");
        }

        if (deviceId is not null && device?.Identifier != deviceId)
        {
            throw new ApplicationException(403, "device-mismatch", "The refresh token is bound to another device.");
        }

        var result = await UnitOfWork.InTransactionAsync(async () =>
        {
            var replacementId = Guid.NewGuid();
            token.Consume(replacementId, Clock.UtcNow);
            session.RotateAccessToken(Clock.UtcNow, Clock.UtcNow.Add(tokenPolicy.AccessTokenLifetime));
            var response = await employeeTokens.IssueAsync(user!, device!, session, session.Scopes,
                session.AuthenticationTime ?? session.StartedAt, session.GetAuthenticationMethods());
            var replacement = new RefreshToken(replacementId, session.Id, Hash(response.RefreshToken!), token.ExpiresAt);
            await UnitOfWork.Repository<RefreshToken>().AddAsync(replacement);
            await UnitOfWork.SaveChangesAsync();
            return Result.Success(response with { RefreshTokenExpiresIn = (int)tokenPolicy.RefreshTokenLifetime.TotalSeconds });
        });
        if (result.IsFailure)
        {
            session.RecordReplay(Clock.UtcNow);
            await UnitOfWork.SaveChangesAsync(CancellationToken.None);
            await AuditWriter.WriteAsync("auth.refresh.replay", "Session", session.Id.ToString(), "Failure", TraceContext.TraceId,
                category: "Authentication", organizationId: session.OrganizationId);
            throw new ApplicationException(401, "refresh-token-concurrent", "The refresh token was already used by a concurrent request.");
        }

        await AuditAsync("auth.token.rotate", "Session", session.Id.ToString(), category: "Authentication", organizationId: session.OrganizationId);
        return result.Value;
    }

    private async Task<TokenResponse> IssueEmployeeSessionAsync(User user, string deviceIdentifier, string clientId,
        string scopes, DateTimeOffset authenticationTime, IReadOnlyCollection<string> methods)
    {
        var device = UnitOfWork.Repository<Device>().Query().FirstOrDefault(d => d.Identifier == deviceIdentifier && d.ClientType == clientId);
        if (device is null)
        {
            device = new Device(Guid.NewGuid(), deviceIdentifier, clientId, deviceIdentifier, Environment.OSVersion.VersionString);
            await UnitOfWork.Repository<Device>().AddAsync(device);
        }

        if (device.Status != EntityStatus.Enabled)
        {
            throw new ApplicationException(403, "device-revoked", "The device has been revoked.");
        }

        device.Touch(Clock.UtcNow);
        var session = new Session(Guid.NewGuid(), user.Id, device.Id, user.OrganizationId, clientId, scopes,
            Clock.UtcNow.Add(tokenPolicy.AccessTokenLifetime), Clock.UtcNow.Add(tokenPolicy.RefreshTokenLifetime),
            authenticationTime, methods);
        await UnitOfWork.Repository<Session>().AddAsync(session);
        var response = await employeeTokens.IssueAsync(user, device, session, scopes, authenticationTime, session.GetAuthenticationMethods());
        await UnitOfWork.Repository<RefreshToken>().AddAsync(new RefreshToken(Guid.NewGuid(), session.Id,
            Hash(response.RefreshToken!), session.RefreshExpiresAt));
        user.RecordLogin(Clock.UtcNow, string.Join(',', methods));
        return response;
    }

    private TokenStatus SessionStatus(Session session) => session.Status != EntityStatus.Enabled ||
        session.Device is { Status: not EntityStatus.Enabled } ? TokenStatus.Revoked
        : session.IsActive(Clock.UtcNow) ? TokenStatus.Active : TokenStatus.Expired;

    private static ClientType SessionClientType(string clientId) =>
        Enum.TryParse<ClientType>(clientId.Replace("-", string.Empty), true, out var type) ? type : ClientType.Web;

    private DeviceSessionResponse ToDeviceSession(Session session, Guid? currentSessionId)
    {
        var clientType = SessionClientType(session.ClientId);
        return new DeviceSessionResponse(
            new DeviceSummary(session.DeviceId.ToString(), session.UserId.ToString(), session.Device?.DisplayName ?? session.DeviceId.ToString(),
                clientType, session.Device?.OperatingSystem, null,
                session.Device?.Status == EntityStatus.Enabled ? DeviceStatus.Active : DeviceStatus.Revoked,
                session.Device?.FirstSeenAt ?? session.StartedAt, session.Device?.LastSeenAt ?? session.LastActivityAt,
                session.Id == currentSessionId),
            new SessionSummary(session.Id.ToString(), session.UserId.ToString(), session.OrganizationId.ToString(),
                session.Device?.Identifier ?? session.DeviceId.ToString(), clientType, session.Scopes,
                session.GetAuthenticationMethods(), session.StartedAt, session.RefreshExpiresAt, session.LastActivityAt,
                SessionStatus(session), session.Id == currentSessionId));
    }

    private static WorkloadIdentitySummary ToWorkloadSummary(WorkloadIdentity workload) =>
        new(workload.Id.ToString(), workload.Name, workload.OwnerUserId.ToString(), workload.OrganizationId.ToString(),
            workload.OrganizationId.ToString(), [WorkloadAuthenticationMethod.MutualTls, WorkloadAuthenticationMethod.SignedRequest],
            [workload.CertificateThumbprint], DtoMapping.ToContract(workload.Status), workload.CreatedAt, workload.LastUsedAt);

    private async Task<IReadOnlyList<ExternalIdentityProvider>> GetEffectiveProvidersAsync(
        CancellationToken cancellationToken = default)
    {
        var stored = UnitOfWork.Repository<IdentityProvider>().Query()
            .OrderBy(provider => provider.SortOrder).ThenBy(provider => provider.ProviderId).ToArray();
        if (stored.Length == 0)
        {
            return configuration.ExternalIdentityProviders.ToArray();
        }

        var providers = new List<ExternalIdentityProvider>();
        foreach (var provider in stored.Where(provider => provider.Enabled))
        {
            var clientSecret = string.IsNullOrWhiteSpace(provider.ProtectedClientSecret)
                ? string.Empty
                : await secrets.UnprotectAsync(provider.ProtectedClientSecret, cancellationToken);
            providers.Add(new ExternalIdentityProvider(provider.ProviderId, provider.DisplayName, provider.Kind,
                provider.ClientId, clientSecret, provider.Authority, provider.Scopes, provider.TenantRestriction,
                provider.SubjectClaim, provider.EmailClaim, provider.DisplayNameClaim));
        }

        return providers;
    }

    private async Task<ExternalIdentityProvider> FindExternalProviderAsync(string providerId,
        CancellationToken cancellationToken = default) =>
        FindExternalProvider(await GetEffectiveProvidersAsync(cancellationToken), providerId);

    private string? ResolveDefaultProviderId(IReadOnlyList<ExternalIdentityProvider> providers)
    {
        var configured = configuration.DefaultProviderId;
        if (!string.IsNullOrWhiteSpace(configured) &&
            providers.Any(provider => provider.Id.Equals(configured, StringComparison.OrdinalIgnoreCase)))
        {
            return configured;
        }

        return providers.Count == 1 ? providers[0].Id : null;
    }

    private static ExternalIdentityProvider FindExternalProvider(IReadOnlyList<ExternalIdentityProvider> providers,
        string providerId) =>
        providers.SingleOrDefault(provider =>
            provider.Id.Equals(providerId, StringComparison.OrdinalIgnoreCase))
        ?? throw new ApplicationException(404, "auth-provider-not-found", "The requested authentication provider is not configured.");

    private static ExternalIdentitySummary ToExternalIdentitySummary(ExternalIdentity identity) =>
        new(identity.Id.ToString(), identity.UserId.ToString(), identity.ProviderId, identity.Subject,
            string.IsNullOrEmpty(identity.TenantId) ? null : identity.TenantId, identity.CreatedAt);

    private void RequirePlatformAdmin() =>
        Permissions.Current.Require(Anex.Domain.Permissions.PlatformAdmin);

    private static string NormalizeUsername(string username) => username.Trim().ToUpperInvariant();

    private static string NormalizeTenantId(string? tenantId) =>
        string.IsNullOrWhiteSpace(tenantId) ? string.Empty : tenantId.Trim();

    private static void ValidateNewPassword(string password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < 12 || password.Length > 128)
        {
            throw new ApplicationException(400, "invalid-password",
                "Passwords must be between 12 and 128 characters.");
        }
    }

    private static (string Hash, string Salt) HashPassword(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(PasswordSaltLength);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, PasswordIterations,
            HashAlgorithmName.SHA256, PasswordHashLength);
        return (Convert.ToBase64String(hash), Convert.ToBase64String(salt));
    }

    private static bool VerifyPassword(string password, byte[] salt, byte[] expectedHash, int iterations)
    {
        var actualHash = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations,
            HashAlgorithmName.SHA256, expectedHash.Length);
        return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
    }

    private void EnsureUserActive(User user)
    {
        if (user.Status != EntityStatus.Enabled)
        {
            throw new ApplicationException(403, "account-disabled", "The employee account is disabled.");
        }
    }

    private void ValidateRedirectUri(Uri redirectUri)
    {
        var value = redirectUri.ToString();
        var loopback = redirectUri.IsLoopback && (redirectUri.Scheme == "http" || redirectUri.Scheme == "https");
        if (!loopback && !configuration.AllowedRedirectUris.Contains(value, StringComparer.OrdinalIgnoreCase))
        {
            throw new ApplicationException(400, "invalid-redirect-uri", "The redirect URI is not registered.");
        }
    }

    private static void ValidateScopes(string scopes)
    {
        var allowed = new[] { Anex.Domain.Permissions.ModelInvoke, Anex.Domain.Permissions.WorkspaceReport, Anex.Domain.Permissions.TelemetryWrite, Anex.Domain.Permissions.ToolReport, Anex.Domain.Permissions.McpReport, "openid", "profile", "email", "offline_access" };
        if (scopes.Split(' ', StringSplitOptions.RemoveEmptyEntries).Any(scope => !allowed.Contains(scope)))
        {
            throw new ApplicationException(400, "invalid-scope", "The requested scope is not supported.");
        }
    }

    private static string RandomToken(int bytes = 32) =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(bytes)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private static string PkceChallenge(string verifier) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static Guid? ParseNullableId(string? value) => string.IsNullOrWhiteSpace(value) ? null : ParseId(value);
}

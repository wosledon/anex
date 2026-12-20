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

using System.Net.Http.Headers;
using System.Text.Json;
using Anex.Client.Core.Configuration;
using Anex.Client.Core.Security;
using Anex.Contracts.Auth;
using Anex.Contracts.Common;
using Anex.Core.Primitives;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Anex.Client.Core.Authentication;

public sealed class TokenService : ITokenService
{
    private readonly HttpClient _httpClient;
    private readonly AnexClientOptions _options;
    private readonly ISecureCredentialStore _credentialStore;
    private readonly IClock _clock;
    private readonly ILogger<TokenService> _logger;
    private readonly OidcDiscoveryClient? _discoveryClient;
    private readonly SemaphoreSlim _sync = new(1, 1);
    private StoredCredential? _credential;
    private string? _accessToken;
    private DateTimeOffset? _accessTokenExpiresAt;
    private TokenResponse? _lastTokenResponse;
    private DateTimeOffset? _lastRefreshedAt;
    private bool _replayDetected;
    private bool _loaded;

    public TokenService(
        HttpClient httpClient,
        AnexClientOptions options,
        ISecureCredentialStore credentialStore,
        IClock? clock = null,
        ILogger<TokenService>? logger = null,
        OidcDiscoveryClient? discoveryClient = null)
    {
        _httpClient = httpClient;
        _options = options;
        _credentialStore = credentialStore;
        _clock = clock ?? SystemClock.Instance;
        _logger = logger ?? NullLogger<TokenService>.Instance;
        _discoveryClient = discoveryClient;
    }

    public event EventHandler? TokenRotated;

    public event EventHandler? AuthenticationRequired;

    public event EventHandler? SessionRevoked;

    public async Task CompleteLoginAsync(TokenResponse response, UserInfoResponse? userInfo, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(response.AccessToken))
        {
            throw new ArgumentException("The token response did not contain an access token.", nameof(response));
        }

        if (string.IsNullOrWhiteSpace(response.RefreshToken))
        {
            throw new AuthenticationRequiredException("The token response did not contain a rotating refresh token.");
        }

        await _sync.WaitAsync(cancellationToken);
        try
        {
            var claims = JwtPayloadReader.GetStringClaims(response.AccessToken);
            var now = _clock.UtcNow;
            var refreshExpiresAt = response.RefreshTokenExpiresIn is { } seconds
                ? now.AddSeconds(seconds)
                : now.AddHours(8);
            var credential = new StoredCredential
            {
                RefreshToken = response.RefreshToken,
                DeviceId = userInfo?.DeviceId ?? claims.GetValueOrDefault("device_id") ?? _options.DeviceId,
                SessionId = userInfo?.SessionId ?? claims.GetValueOrDefault("session_id"),
                EmployeeId = userInfo?.EmployeeId ?? claims.GetValueOrDefault("sub"),
                OrgNodeId = userInfo?.OrgNodeId ?? claims.GetValueOrDefault("org_node_id"),
                Scope = userInfo?.Scope ?? response.Scope ?? claims.GetValueOrDefault("scope"),
                RefreshExpiresAt = refreshExpiresAt,
                LastUpdatedAt = now
            };

            await _credentialStore.SetAsync(CredentialKey, credential, cancellationToken);
            _credential = credential;
            _accessToken = response.AccessToken;
            _accessTokenExpiresAt = JwtPayloadReader.GetExpiry(response.AccessToken) ?? now.AddSeconds(response.ExpiresIn);
            _lastTokenResponse = response;
            _lastRefreshedAt = now;
            _loaded = true;
            _replayDetected = false;
            TokenRotated?.Invoke(this, EventArgs.Empty);
        }
        finally
        {
            _sync.Release();
        }
    }

    public async Task<string> GetAccessTokenAsync(bool forceRefresh = false, CancellationToken cancellationToken = default)
    {
        var response = await RefreshCoreAsync(forceRefresh, cancellationToken);
        return response.AccessToken;
    }

    public Task<TokenResponse> RefreshAsync(CancellationToken cancellationToken = default) =>
        RefreshCoreAsync(force: true, cancellationToken);

    private async Task<TokenResponse> RefreshCoreAsync(bool force, CancellationToken cancellationToken)
    {
        await EnsureLoadedAsync(cancellationToken);
        await _sync.WaitAsync(cancellationToken);
        try
        {
            if (!force && _lastTokenResponse is not null && _accessToken is not null && _accessTokenExpiresAt > _clock.UtcNow.Add(_options.RefreshSkew))
            {
                return _lastTokenResponse;
            }

            var current = _credential ?? throw new AuthenticationRequiredException("Sign in to Anex before refreshing credentials.");
            if (current.RefreshExpiresAt is { } expiresAt && expiresAt <= _clock.UtcNow)
            {
                await ClearLocalAsync();
                AuthenticationRequired?.Invoke(this, EventArgs.Empty);
                throw new AuthenticationRequiredException("The Anex session has expired. Sign in again.");
            }

            using var request = new HttpRequestMessage(HttpMethod.Post, await GetTokenEndpointAsync(cancellationToken))
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "refresh_token",
                    ["refresh_token"] = current.RefreshToken,
                    ["client_id"] = _options.ClientId,
                    ["device_id"] = current.DeviceId,
                    ["session_id"] = current.SessionId ?? string.Empty
                })
            };
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var error = await ReadErrorAsync(response, cancellationToken);
                if (response.StatusCode == System.Net.HttpStatusCode.BadRequest && IsReplay(error))
                {
                    _replayDetected = true;
                    await ClearLocalAsync();
                    SessionRevoked?.Invoke(this, EventArgs.Empty);
                    throw new SessionRevokedException("Anex detected refresh-token replay and revoked the session. Sign in again.");
                }

                if (response.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden)
                {
                    await ClearLocalAsync();
                    AuthenticationRequired?.Invoke(this, EventArgs.Empty);
                }

                throw new AuthenticationRequiredException($"Anex credential rotation failed ({(int)response.StatusCode}). Sign in again if the problem persists.");
            }

            var tokenResponse = await JsonSerializer.DeserializeAsync<TokenResponse>(
                await response.Content.ReadAsStreamAsync(cancellationToken),
                ContractJson.DefaultOptions,
                cancellationToken) ?? throw new AuthenticationRequiredException("Anex returned an invalid token response.");

            var now = _clock.UtcNow;
            var updated = current with
            {
                RefreshToken = tokenResponse.RefreshToken ?? current.RefreshToken,
                RefreshExpiresAt = tokenResponse.RefreshTokenExpiresIn is { } seconds
                    ? now.AddSeconds(seconds)
                    : current.RefreshExpiresAt,
                Scope = tokenResponse.Scope ?? current.Scope,
                LastUpdatedAt = now
            };

            await PersistRotationAsync(updated, cancellationToken);
            _credential = updated;
            _accessToken = tokenResponse.AccessToken;
            _accessTokenExpiresAt = JwtPayloadReader.GetExpiry(tokenResponse.AccessToken) ?? now.AddSeconds(tokenResponse.ExpiresIn);
            _lastTokenResponse = tokenResponse;
            _lastRefreshedAt = now;
            _replayDetected = false;
            _logger.LogInformation("Anex credentials rotated.");
            TokenRotated?.Invoke(this, EventArgs.Empty);
            return tokenResponse;
        }
        finally
        {
            _sync.Release();
        }
    }

    public async Task InvalidateAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        _accessToken = null;
        _accessTokenExpiresAt = null;
        _lastTokenResponse = null;
        await Task.CompletedTask;
    }

    public async Task RevokeAsync(CancellationToken cancellationToken = default)
    {
        await EnsureLoadedAsync(cancellationToken);
        StoredCredential? current;
        await _sync.WaitAsync(cancellationToken);
        try
        {
            current = _credential;
        }
        finally
        {
            _sync.Release();
        }

        if (current is not null)
        {
            var revocationEndpoint = _options.EffectiveRevocationEndpoint;
            if (_discoveryClient is not null)
            {
                try
                {
                    revocationEndpoint = (await _discoveryClient.GetAsync(cancellationToken)).RevocationEndpoint ?? revocationEndpoint;
                }
                catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or AuthenticationRequiredException)
                {
                    _logger.LogWarning(exception, "OIDC discovery was unavailable during revocation. The configured revocation endpoint will be used.");
                }
            }

            using var request = new HttpRequestMessage(HttpMethod.Post, revocationEndpoint)
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["token"] = current.RefreshToken,
                    ["token_type_hint"] = "refresh_token",
                    ["client_id"] = _options.ClientId,
                    ["session_id"] = current.SessionId ?? string.Empty
                })
            };
            try
            {
                using var response = await _httpClient.SendAsync(request, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Remote Anex session revocation returned {StatusCode}. Local credentials will still be removed.", (int)response.StatusCode);
                }
            }
            catch (HttpRequestException exception)
            {
                _logger.LogWarning(exception, "Remote Anex session revocation failed. Local credentials will still be removed.");
            }
            catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning(exception, "Remote Anex session revocation timed out. Local credentials will still be removed.");
            }
        }

        await ClearLocalAsync();
        SessionRevoked?.Invoke(this, EventArgs.Empty);
    }

    public async Task ClearAsync(CancellationToken cancellationToken = default)
    {
        await ClearLocalAsync();
        AuthenticationRequired?.Invoke(this, EventArgs.Empty);
    }

    public async Task<ClientTokenStatus> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        await EnsureLoadedAsync(cancellationToken);
        var now = _clock.UtcNow;
        return new ClientTokenStatus
        {
            IsAuthenticated = _credential is not null,
            IsAccessTokenValid = _accessToken is not null && _accessTokenExpiresAt > now,
            EmployeeId = _credential?.EmployeeId,
            OrganizationId = _credential?.OrgNodeId,
            DeviceId = _credential?.DeviceId,
            SessionId = _credential?.SessionId,
            Scope = _credential?.Scope,
            AccessTokenExpiresAt = _accessTokenExpiresAt,
            RefreshTokenExpiresAt = _credential?.RefreshExpiresAt,
            LastRefreshedAt = _lastRefreshedAt,
            ReplayDetected = _replayDetected
        };
    }

    private string CredentialKey => $"{_options.CredentialServiceName}:{_options.ClientId}:{_options.DeviceId}";

    private async Task<string> GetTokenEndpointAsync(CancellationToken cancellationToken) =>
        _discoveryClient is null
            ? _options.EffectiveTokenEndpoint
            : (await _discoveryClient.GetAsync(cancellationToken)).TokenEndpoint;

    private async Task EnsureLoadedAsync(CancellationToken cancellationToken)
    {
        if (_loaded)
        {
            return;
        }

        await _sync.WaitAsync(cancellationToken);
        try
        {
            if (!_loaded)
            {
                _credential = await _credentialStore.GetAsync(CredentialKey, cancellationToken);
                _loaded = true;
            }
        }
        finally
        {
            _sync.Release();
        }
    }

    private async Task PersistRotationAsync(StoredCredential credential, CancellationToken cancellationToken)
    {
        try
        {
            await _credentialStore.SetAsync(CredentialKey, credential, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Unable to persist rotated Anex credentials. The current process will continue with in-memory credentials; another process may require sign-in again.");
            _credential = credential;
        }
    }

    private async Task ClearLocalAsync()
    {
        try
        {
            await _credentialStore.DeleteAsync(CredentialKey);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Unable to remove the Anex credential from the operating system credential manager.");
        }
        finally
        {
            _credential = null;
            _accessToken = null;
            _accessTokenExpiresAt = null;
            _lastTokenResponse = null;
            _lastRefreshedAt = null;
            _loaded = true;
        }
    }

    private static async Task<string> ReadErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        return body;
    }

    private static bool IsReplay(string error) =>
        error.Contains("replay", StringComparison.OrdinalIgnoreCase)
        || error.Contains("token_reused", StringComparison.OrdinalIgnoreCase)
        || error.Contains("invalid_grant", StringComparison.OrdinalIgnoreCase) && error.Contains("refresh", StringComparison.OrdinalIgnoreCase);
}

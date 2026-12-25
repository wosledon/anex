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
// Modified to start authorization through the Anex gateway (2026-12-25).
// Modified to send the selected sign-in provider to gateway authorization (2026-12-25).

using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Anex.Client.Core.Configuration;
using Anex.Contracts.Auth;
using Anex.Contracts.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Anex.Client.Core.Authentication;

public sealed class AuthenticationService : IAuthenticationService
{
    private readonly HttpClient _httpClient;
    private readonly AnexClientOptions _options;
    private readonly OidcDiscoveryClient _discoveryClient;
    private readonly ITokenService _tokenService;
    private readonly IBrowserLauncher _browserLauncher;
    private readonly ILogger<AuthenticationService> _logger;

    public AuthenticationService(
        HttpClient httpClient,
        AnexClientOptions options,
        OidcDiscoveryClient discoveryClient,
        ITokenService tokenService,
        IBrowserLauncher? browserLauncher = null,
        ILogger<AuthenticationService>? logger = null)
    {
        _httpClient = httpClient;
        _options = options;
        _discoveryClient = discoveryClient;
        _tokenService = tokenService;
        _browserLauncher = browserLauncher ?? new SystemBrowserLauncher();
        _logger = logger ?? NullLogger<AuthenticationService>.Instance;
    }

    public async Task<UserInfoResponse> LoginAuthorizationCodeAsync(
        bool openBrowser = true,
        CancellationToken cancellationToken = default,
        string? providerId = null)
    {
        var discovery = await _discoveryClient.GetAsync(cancellationToken);
        var verifier = Base64Url(RandomNumberGenerator.GetBytes(32));
        var challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        var state = Base64Url(RandomNumberGenerator.GetBytes(32));
        var nonce = Base64Url(RandomNumberGenerator.GetBytes(32));
        using var listener = new LoopbackCallbackListener(new Uri(_options.RedirectUri));
        using var startResponse = await _httpClient.PostAsJsonAsync(new Uri(_options.GatewayBaseUri, "/api/v1/auth/authorize"),
            new AuthorizationRequest(_options.ClientId, listener.RedirectUri.AbsoluteUri, _options.Scope,
                state, nonce, challenge, "S256", _options.DeviceId, _options.ClientType,
                ProviderId: providerId ?? _options.ProviderId),
            ContractJson.DefaultOptions, cancellationToken);
        if (!startResponse.IsSuccessStatusCode)
        {
            throw new AuthenticationRequiredException($"Authorization could not start (status {(int)startResponse.StatusCode}).");
        }

        var start = await startResponse.Content.ReadFromJsonAsync<AuthorizationStartResponse>(ContractJson.DefaultOptions, cancellationToken)
            ?? throw new AuthenticationRequiredException("Authorization returned an invalid response.");
        var authorizationUri = start.AuthorizationUrl;
        var callbackTask = listener.WaitAsync(start.State, TimeSpan.FromMinutes(5), cancellationToken);

        _logger.LogInformation("Company sign-in URL: {AuthorizationUrl}", authorizationUri);
        if (openBrowser)
        {
            await _browserLauncher.OpenAsync(new Uri(authorizationUri), cancellationToken);
        }

        _logger.LogInformation("Complete company sign-in in the browser.");
        var callback = await callbackTask;
        using var tokenRequest = new HttpRequestMessage(HttpMethod.Post, discovery.TokenEndpoint)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["code"] = callback.Code,
                ["redirect_uri"] = listener.RedirectUri.AbsoluteUri,
                ["client_id"] = _options.ClientId,
                ["code_verifier"] = start.CodeVerifier
            })
        };
        var tokenResponse = await SendTokenRequestAsync(tokenRequest, cancellationToken);
        var userInfo = await FetchUserInfoAsync(discovery.UserInfoEndpoint, tokenResponse.AccessToken, cancellationToken);
        await _tokenService.CompleteLoginAsync(tokenResponse, userInfo, cancellationToken);
        _logger.LogInformation("Company sign-in completed for {EmployeeId}.", userInfo?.EmployeeId ?? "employee");
        return userInfo ?? new UserInfoResponse(
            JwtPayloadReader.GetStringClaims(tokenResponse.AccessToken).GetValueOrDefault("sub", "employee"),
            JwtPayloadReader.GetStringClaims(tokenResponse.AccessToken).GetValueOrDefault("sub", "employee"),
            JwtPayloadReader.GetStringClaims(tokenResponse.AccessToken).GetValueOrDefault("org_node_id", string.Empty),
            JwtPayloadReader.GetStringClaims(tokenResponse.AccessToken).GetValueOrDefault("session_id", string.Empty),
            Roles: Array.Empty<string>(),
            Scope: tokenResponse.Scope ?? _options.Scope,
            DeviceId: _options.DeviceId);
    }

    public async Task<UserInfoResponse> LoginDeviceAsync(
        IUserCodePresenter presenter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(presenter);
        var discovery = await _discoveryClient.GetAsync(cancellationToken);
        using var deviceRequest = new HttpRequestMessage(
            HttpMethod.Post,
            discovery.DeviceAuthorizationEndpoint ?? _options.EffectiveDeviceAuthorizationEndpoint)
        {
            Content = JsonContent.Create(new DeviceAuthorizationRequest(
                _options.ClientId,
                _options.Scope,
                _options.DeviceId,
                _options.ClientType), options: ContractJson.DefaultOptions)
        };
        using var deviceResponse = await _httpClient.SendAsync(deviceRequest, cancellationToken);
        if (!deviceResponse.IsSuccessStatusCode)
        {
            throw new AuthenticationRequiredException($"Device authorization failed with status {(int)deviceResponse.StatusCode}.");
        }

        var authorization = await JsonSerializer.DeserializeAsync<DeviceAuthorizationResponse>(
            await deviceResponse.Content.ReadAsStreamAsync(cancellationToken),
            ContractJson.DefaultOptions,
            cancellationToken) ?? throw new AuthenticationRequiredException("Device authorization returned an invalid response.");
        await presenter.PresentAsync(authorization, cancellationToken);
        var expiresAt = DateTimeOffset.UtcNow.AddSeconds(authorization.ExpiresIn);
        var interval = TimeSpan.FromSeconds(Math.Max(1, authorization.Interval));

        while (DateTimeOffset.UtcNow < expiresAt)
        {
            await Task.Delay(interval, cancellationToken);
            using var tokenRequest = new HttpRequestMessage(HttpMethod.Post, discovery.TokenEndpoint)
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "urn:ietf:params:oauth:grant-type:device_code",
                    ["device_code"] = authorization.DeviceCode,
                    ["client_id"] = _options.ClientId
                })
            };
            using var response = await _httpClient.SendAsync(tokenRequest, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                var tokenResponse = await JsonSerializer.DeserializeAsync<TokenResponse>(
                    await response.Content.ReadAsStreamAsync(cancellationToken),
                    ContractJson.DefaultOptions,
                    cancellationToken) ?? throw new AuthenticationRequiredException("Device token exchange returned an invalid response.");
                var userInfo = await FetchUserInfoAsync(discovery.UserInfoEndpoint, tokenResponse.AccessToken, cancellationToken);
                await _tokenService.CompleteLoginAsync(tokenResponse, userInfo, cancellationToken);
                _logger.LogInformation("Company device sign-in completed.");
                return userInfo ?? CreateFallbackUserInfo(tokenResponse);
            }

            var error = await ReadOAuthErrorAsync(response, cancellationToken);
            if (error == "authorization_pending")
            {
                continue;
            }

            if (error == "slow_down")
            {
                interval += TimeSpan.FromSeconds(5);
                continue;
            }

            throw new AuthenticationRequiredException($"Device sign-in ended with error '{error}'.");
        }

        throw new AuthenticationRequiredException("The device sign-in code expired. Start again.");
    }

    public async Task<UserInfoResponse?> GetUserInfoAsync(CancellationToken cancellationToken = default)
    {
        var accessToken = await _tokenService.GetAccessTokenAsync(cancellationToken: cancellationToken);
        var discovery = await _discoveryClient.GetAsync(cancellationToken);
        return await FetchUserInfoAsync(discovery.UserInfoEndpoint, accessToken, cancellationToken);
    }

    private async Task<TokenResponse> SendTokenRequestAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        using var response = await _httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var error = await ReadOAuthErrorAsync(response, cancellationToken);
            throw new AuthenticationRequiredException($"Token exchange failed with error '{error}'.");
        }

        return await JsonSerializer.DeserializeAsync<TokenResponse>(
            await response.Content.ReadAsStreamAsync(cancellationToken),
            ContractJson.DefaultOptions,
            cancellationToken) ?? throw new AuthenticationRequiredException("Token exchange returned an invalid response.");
    }

    private async Task<UserInfoResponse?> FetchUserInfoAsync(
        string? endpoint,
        string accessToken,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(endpoint))
        {
            return null;
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await _httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("User info request returned {StatusCode}. Token claims will be used for status.", (int)response.StatusCode);
            return null;
        }

        return await JsonSerializer.DeserializeAsync<UserInfoResponse>(
            await response.Content.ReadAsStreamAsync(cancellationToken),
            ContractJson.DefaultOptions,
            cancellationToken);
    }

    private UserInfoResponse CreateFallbackUserInfo(TokenResponse response)
    {
        var claims = JwtPayloadReader.GetStringClaims(response.AccessToken);
        var subject = claims.GetValueOrDefault("sub", "employee");
        return new UserInfoResponse(
            subject,
            subject,
            claims.GetValueOrDefault("org_node_id", string.Empty),
            claims.GetValueOrDefault("session_id", string.Empty),
            Roles: Array.Empty<string>(),
            Scope: response.Scope ?? _options.Scope,
            DeviceId: claims.GetValueOrDefault("device_id", _options.DeviceId));
    }

    private static async Task<string> ReadOAuthErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.TryGetProperty("error", out var error)
                ? error.GetString() ?? "unknown_error"
                : "unknown_error";
        }
        catch (JsonException)
        {
            return "unknown_error";
        }
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

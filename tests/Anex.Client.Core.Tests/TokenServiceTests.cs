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

using System.Net;
using System.Text;
using Anex.Client.Core.Authentication;
using Anex.Client.Core.Security;
using Anex.Contracts.Auth;
using Anex.Core.Primitives;

namespace Anex.Client.Core.Tests;

public sealed class TokenServiceTests
{
    [Fact]
    public async Task CompleteLoginStoresOnlyRotatingRefreshCredential()
    {
        var options = TestUtilities.Options();
        var store = new InMemoryCredentialStore();
        using var handler = new StubHttpMessageHandler { Handler = (_, _) => throw new InvalidOperationException() };
        using var httpClient = new HttpClient(handler);
        var service = new TokenService(httpClient, options, store);
        var accessToken = TestUtilities.CreateJwt(DateTimeOffset.UtcNow.AddMinutes(15));
        var user = new UserInfoResponse("employee-1", "employee-1", "org-1", "session-1", Array.Empty<string>(), "model:invoke", "test-device");

        await service.CompleteLoginAsync(new TokenResponse(accessToken, 900, RefreshToken: "refresh-1", RefreshTokenExpiresIn: 28800), user);

        var credential = await store.GetAsync($"{options.CredentialServiceName}:{options.ClientId}:{options.DeviceId}");
        Assert.NotNull(credential);
        Assert.Equal("refresh-1", credential.RefreshToken);
        Assert.DoesNotContain(accessToken, System.Text.Json.JsonSerializer.Serialize(credential));
        Assert.Equal(accessToken, await service.GetAccessTokenAsync());
    }

    [Fact]
    public async Task RefreshRotatesCredentialAndRaisesEvent()
    {
        var options = TestUtilities.Options();
        var store = new InMemoryCredentialStore();
        var requests = 0;
        using var handler = new StubHttpMessageHandler
        {
            Handler = async (request, _) =>
            {
                requests++;
                var body = await request.Content!.ReadAsStringAsync();
                Assert.Contains("refresh_token=refresh-1", body);
                return TestUtilities.Json(HttpStatusCode.OK, new
                {
                    access_token = TestUtilities.CreateJwt(DateTimeOffset.UtcNow.AddMinutes(15)),
                    expires_in = 900,
                    refresh_token = "refresh-2",
                    refresh_token_expires_in = 28800
                });
            }
        };
        using var httpClient = new HttpClient(handler);
        var service = new TokenService(httpClient, options, store);
        await service.CompleteLoginAsync(
            new TokenResponse(TestUtilities.CreateJwt(DateTimeOffset.UtcNow.AddMinutes(1)), 60, RefreshToken: "refresh-1"),
            null);
        var rotated = false;
        service.TokenRotated += (_, _) => rotated = true;

        await service.RefreshAsync();

        Assert.True(rotated);
        Assert.Equal(1, requests);
        var credential = await store.GetAsync($"{options.CredentialServiceName}:{options.ClientId}:{options.DeviceId}");
        Assert.Equal("refresh-2", credential!.RefreshToken);
    }

    [Fact]
    public async Task RevokeUsesRefreshTokenAndRemovesLocalCredential()
    {
        var options = TestUtilities.Options();
        var store = new InMemoryCredentialStore();
        string? revocationBody = null;
        using var handler = new StubHttpMessageHandler
        {
            Handler = async (request, _) =>
            {
                revocationBody = await request.Content!.ReadAsStringAsync();
                return new HttpResponseMessage(HttpStatusCode.OK);
            }
        };
        using var httpClient = new HttpClient(handler);
        var service = new TokenService(httpClient, options, store);
        await service.CompleteLoginAsync(
            new TokenResponse(TestUtilities.CreateJwt(DateTimeOffset.UtcNow.AddMinutes(15)), 900, RefreshToken: "refresh-1"),
            null);

        await service.RevokeAsync();

        Assert.Contains("token=refresh-1", revocationBody);
        Assert.Contains("token_type_hint=refresh_token", revocationBody);
        Assert.Null(await store.GetAsync($"{options.CredentialServiceName}:{options.ClientId}:{options.DeviceId}"));
    }

    [Fact]
    public async Task ConcurrentRefreshesUseOneRotatingCredential()
    {
        var options = TestUtilities.Options();
        var store = new InMemoryCredentialStore();
        var requests = 0;
        using var handler = new StubHttpMessageHandler
        {
            Handler = async (_, cancellationToken) =>
            {
                Interlocked.Increment(ref requests);
                await Task.Delay(50, cancellationToken);
                return TestUtilities.Json(HttpStatusCode.OK, new
                {
                    access_token = TestUtilities.CreateJwt(DateTimeOffset.UtcNow.AddMinutes(15)),
                    expires_in = 900,
                    refresh_token = "refresh-2"
                });
            }
        };
        using var httpClient = new HttpClient(handler);
        var service = new TokenService(httpClient, options, store);
        await service.CompleteLoginAsync(
            new TokenResponse(TestUtilities.CreateJwt(DateTimeOffset.UtcNow.AddSeconds(30)), 30, RefreshToken: "refresh-1"),
            null);

        var tokens = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => service.GetAccessTokenAsync()));

        Assert.Equal(1, requests);
        Assert.All(tokens, token => Assert.StartsWith("eyJ", token));
        Assert.Equal("refresh-2", (await store.GetAsync($"{options.CredentialServiceName}:{options.ClientId}:{options.DeviceId}"))!.RefreshToken);
    }

    [Fact]
    public async Task ReplayDetectedClearsCredentialAndRevokesSession()
    {
        var options = TestUtilities.Options();
        var store = new InMemoryCredentialStore();
        using var handler = new StubHttpMessageHandler
        {
            Handler = (_, _) => Task.FromResult(TestUtilities.Json(HttpStatusCode.BadRequest, new
            {
                error = "invalid_grant",
                error_description = "refresh token replay detected"
            }))
        };
        using var httpClient = new HttpClient(handler);
        var service = new TokenService(httpClient, options, store);
        await service.CompleteLoginAsync(
            new TokenResponse(TestUtilities.CreateJwt(DateTimeOffset.UtcNow.AddMinutes(1)), 60, RefreshToken: "refresh-1"),
            null);
        var revoked = false;
        service.SessionRevoked += (_, _) => revoked = true;

        await Assert.ThrowsAsync<SessionRevokedException>(() => service.RefreshAsync());

        Assert.True(revoked);
        Assert.Null(await store.GetAsync($"{options.CredentialServiceName}:{options.ClientId}:{options.DeviceId}"));
        var status = await service.GetStatusAsync();
        Assert.True(status.ReplayDetected);
        Assert.False(status.IsAuthenticated);
    }
}

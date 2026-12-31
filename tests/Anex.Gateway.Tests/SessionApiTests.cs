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

using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Anex.Application.Common;
using Anex.Contracts.Auth;
using Anex.Contracts.Common;
using Anex.Domain;
using Anex.Domain.Iam;
using Microsoft.Extensions.DependencyInjection;

namespace Anex.Gateway.Tests;

public sealed class SessionApiTests(GatewayFactory factory) : IClassFixture<GatewayFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public async Task SessionActionsKeepTheCurrentLoginAndNeverAffectAnotherEmployee()
    {
        using var client = factory.CreateClient();
        var owner = await CreateAccountAsync();
        var unrelated = await CreateAccountAsync();
        var current = await LoginAsync(client, owner.Subject, "browser", "web");
        var other = await LoginAsync(client, owner.Subject, "browser", "anex-cli");
        var unrelatedLogin = await LoginAsync(client, unrelated.Subject, "unrelated");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", current.AccessToken);

        var first = await client.GetFromJsonAsync<PagedResponse<DeviceSessionResponse>>("/api/v1/me/devices?pageSize=1", Json);
        var second = await client.GetFromJsonAsync<PagedResponse<DeviceSessionResponse>>("/api/v1/me/devices?page=2&pageSize=1", Json);
        Assert.Equal(2, first!.TotalCount);
        Assert.Equal(2, second!.TotalCount);
        var rows = first.Items.Concat(second.Items).ToArray();
        Assert.Equal(2, rows.Select(row => row.Session.Id).Distinct().Count());
        var mine = Assert.Single(rows, row => row.Session.IsCurrent);
        var peer = Assert.Single(rows, row => !row.Session.IsCurrent);
        Assert.NotEqual(mine.Device.Id, peer.Device.Id);
        Assert.Equal(mine.Session.DeviceId, peer.Session.DeviceId);
        Assert.Equal(ClientType.AnexCli, peer.Session.ClientType);

        using var protectedSession = await client.PostAsJsonAsync("/api/v1/me/devices/revoke", new { deviceId = mine.Device.Id, sessionId = mine.Session.Id });
        Assert.Equal(HttpStatusCode.Conflict, protectedSession.StatusCode);
        var foreignId = SessionId(unrelatedLogin);
        var wrongPair = await RevokeAsync(client, mine.Device.Id, peer.Session.Id);
        var foreign = await RevokeAsync(client, peer.Device.Id, foreignId);
        Assert.False(wrongPair.Revoked);
        Assert.False(foreign.Revoked);
        Assert.Equal(HttpStatusCode.OK, await AccessStatusAsync(client, other));
        Assert.Equal(HttpStatusCode.OK, await AccessStatusAsync(client, unrelatedLogin));

        var revoked = await RevokeAsync(client, peer.Device.Id, peer.Session.Id);
        Assert.True(revoked.Revoked);
        Assert.Equal(peer.Session.Id, revoked.SessionId);
        Assert.False((await RevokeAsync(client, peer.Device.Id, peer.Session.Id)).Revoked);
        Assert.Equal(HttpStatusCode.Unauthorized, await AccessStatusAsync(client, other));
        Assert.Equal(HttpStatusCode.Unauthorized, await RefreshStatusAsync(client, other));
        Assert.Equal(HttpStatusCode.OK, await AccessStatusAsync(client, current));

        var next = await LoginAsync(client, owner.Subject, "browser", "anex-cli");
        Assert.Equal(1, await RevokeOthersAsync(client));
        Assert.Equal(HttpStatusCode.Unauthorized, await AccessStatusAsync(client, next));
        Assert.Equal(HttpStatusCode.OK, await AccessStatusAsync(client, unrelatedLogin));
        Assert.Equal(0, await RevokeOthersAsync(client));
        var refreshed = await client.PostAsJsonAsync("/api/v1/auth/token/refresh", new RefreshTokenRequest(current.RefreshToken!));
        refreshed.EnsureSuccessStatusCode();
        var rotated = (await refreshed.Content.ReadFromJsonAsync<TokenResponse>())!;
        Assert.Equal(HttpStatusCode.OK, await AccessStatusAsync(client, rotated));

        using var logout = await client.PostAsJsonAsync("/api/v1/auth/logout", new LogoutRequest(null, true));
        logout.EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, await AccessStatusAsync(client, rotated));
        Assert.Equal(HttpStatusCode.Unauthorized, await RefreshStatusAsync(client, rotated));
        Assert.Equal(HttpStatusCode.OK, await AccessStatusAsync(client, unrelatedLogin));
    }

    [Fact]
    public async Task ScopedMetricsAndRefreshUseIndividualSessionEvidence()
    {
        using var client = factory.CreateClient();
        var manager = await CreateAccountAsync("NodeAdmin");
        var employee = await CreateAccountAsync(organizationId: manager.OrganizationId);
        var outside = await CreateAccountAsync();
        var now = DateTimeOffset.UtcNow;
        var authenticatedAt = now.AddMinutes(-30);
        var refreshToken = Guid.NewGuid().ToString("N");
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var work = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var device = new Device(Guid.NewGuid(), "evidence-device", "anex-cli", "CLI", null);
            var verified = NewSession(employee, device.Id, now, authenticatedAt, ["pwd"]);
            await work.Repository<Device>().AddAsync(device);
            await work.Repository<Session>().AddAsync(verified);
            await work.Repository<RefreshToken>().AddAsync(new RefreshToken(Guid.NewGuid(), verified.Id, Hash(refreshToken), verified.RefreshExpiresAt));
            await work.Repository<Session>().AddAsync(NewSession(employee, device.Id, now, now, ["pwd", "mfa"]));
            await work.Repository<Session>().AddAsync(NewSession(employee, device.Id, now, null, null));
            await work.Repository<Session>().AddAsync(NewSession(employee, device.Id, now.AddHours(-9), now.AddHours(-9), ["mfa"]));
            await work.Repository<Session>().AddAsync(NewSession(outside, device.Id, now, now, ["pwd"]));
            await work.SaveChangesAsync();
        }

        var login = await LoginAsync(client, manager.Subject, "manager");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        var sessions = await client.GetFromJsonAsync<PagedResponse<DeviceSessionResponse>>("/api/v1/admin/devices", Json);
        Assert.Equal(5, sessions!.TotalCount);
        Assert.DoesNotContain(sessions.Items, row => row.Device.EmployeeId == outside.Id.ToString());
        var expired = Assert.Single(sessions.Items, row => row.Session.Status == TokenStatus.Expired);
        Assert.Equal(["mfa"], expired.Session.AuthenticationMethods);
        var legacy = Assert.Single(sessions.Items, row => row.Session.AuthenticationMethods.Count == 0);
        Assert.Equal(TokenStatus.Active, legacy.Session.Status);
        var metrics = await client.GetFromJsonAsync<DeviceSecurityMetrics>("/api/v1/admin/devices/metrics");
        Assert.Equal(2m / 3, metrics!.MfaCoverage);

        using var refresh = await client.PostAsJsonAsync("/api/v1/auth/token/refresh", new RefreshTokenRequest(refreshToken));
        refresh.EnsureSuccessStatusCode();
        var rotated = (await refresh.Content.ReadFromJsonAsync<TokenResponse>())!;
        var claims = new JwtSecurityTokenHandler().ReadJwtToken(rotated.AccessToken).Claims;
        Assert.Equal(authenticatedAt.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture),
            claims.Single(claim => claim.Type == "auth_time").Value);
        Assert.Equal(["pwd"], claims.Where(claim => claim.Type == "amr").Select(claim => claim.Value));
    }

    private async Task<User> CreateAccountAsync(string role = "Employee", Guid? organizationId = null)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var work = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        if (organizationId is null)
        {
            var organization = new Organization(Guid.NewGuid(), "Session tests", Guid.NewGuid().ToString("N")[..12], null, 0);
            await work.Repository<Organization>().AddAsync(organization);
            organizationId = organization.Id;
        }

        var subject = Guid.NewGuid().ToString("N");
        var user = new User(Guid.NewGuid(), subject, "Session tester", subject + "@example.invalid", organizationId.Value);
        await work.Repository<User>().AddAsync(user);
        if (role != "Employee")
        {
            var roleId = work.Repository<Role>().Query().Single(item => item.Name == role).Id;
            await work.Repository<UserRole>().AddAsync(new UserRole { UserId = user.Id, RoleId = roleId });
        }

        await work.SaveChangesAsync();
        return user;
    }

    private static Session NewSession(User user, Guid deviceId, DateTimeOffset now, DateTimeOffset? authenticatedAt, string[]? methods) =>
        new(Guid.NewGuid(), user.Id, deviceId, user.OrganizationId, "anex-cli", "model:invoke",
            now.AddMinutes(15), now.AddHours(8), authenticatedAt, methods);

    private static async Task<TokenResponse> LoginAsync(HttpClient client, string subject, string device, string clientId = "anex-cli")
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/development/login", new { subject, clientId, deviceId = device });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TokenResponse>())!;
    }

    private static async Task<RevokeResponse> RevokeAsync(HttpClient client, string deviceId, string sessionId)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/me/devices/revoke", new { deviceId, sessionId });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RevokeResponse>())!;
    }

    private static async Task<int> RevokeOthersAsync(HttpClient client)
    {
        using var response = await client.PostAsync("/api/v1/me/devices/revoke-others", null);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<LogoutResponse>())!.RevokedSessionCount;
    }

    private static async Task<HttpStatusCode> AccessStatusAsync(HttpClient client, TokenResponse token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }

    private static async Task<HttpStatusCode> RefreshStatusAsync(HttpClient client, TokenResponse token)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/token/refresh", new RefreshTokenRequest(token.RefreshToken!));
        return response.StatusCode;
    }

    private static string SessionId(TokenResponse token) => new JwtSecurityTokenHandler().ReadJwtToken(token.AccessToken)
        .Claims.Single(claim => claim.Type == "session_id").Value;

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}

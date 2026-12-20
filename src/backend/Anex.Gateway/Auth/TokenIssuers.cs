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
using System.Security.Claims;
using System.Security.Cryptography;
using Anex.Application.Common;
using Anex.Application.Iam;
using Anex.Contracts.Auth;
using Anex.Domain;
using Anex.Domain.Iam;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Server;
using ApplicationException = Anex.Application.Common.ApplicationException;

namespace Anex.Gateway.Auth;

public sealed class EmployeeTokenIssuer(IUnitOfWork unitOfWork, IOptionsMonitor<OpenIddictServerOptions> options,
    ITokenPolicy tokenPolicy, IAuthConfiguration configuration) : IEmployeeTokenIssuer
{
    public Task<TokenResponse> IssueAsync(User user, Device device, Session session, string scopes,
        DateTimeOffset authenticationTime, IReadOnlyCollection<string> authenticationMethods,
        CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        var roles = unitOfWork.Repository<UserRole>().Query(r => r.Role).Where(r => r.UserId == user.Id)
            .Select(r => r.Role!.Name).ToArray();
        var roleIds = unitOfWork.Repository<UserRole>().Query().Where(r => r.UserId == user.Id).Select(r => r.RoleId).ToArray();
        var permissions = unitOfWork.Repository<RolePermission>().Query().Where(p => roleIds.Contains(p.RoleId))
            .Select(p => p.Permission).Distinct().ToArray();
        var descriptor = CreateDescriptor(user.Id.ToString(), now, now.Add(tokenPolicy.AccessTokenLifetime), scopes);
        descriptor.Claims["external_subject"] = user.Subject;
        descriptor.Claims["org_node_id"] = user.OrganizationId.ToString();
        descriptor.Claims["session_id"] = session.Id.ToString();
        descriptor.Claims["device_id"] = device.Identifier;
        descriptor.Claims["client_id"] = session.ClientId;
        descriptor.Claims["employee_id"] = user.Id.ToString();
        descriptor.Claims["auth_time"] = authenticationTime.ToUnixTimeSeconds();
        descriptor.Claims["amr"] = authenticationMethods.ToArray();
        descriptor.Claims["role"] = roles;
        descriptor.Claims["permission"] = permissions;
        var accessToken = new JsonWebTokenHandler().CreateToken(descriptor);
        return Task.FromResult(new TokenResponse(accessToken, (int)tokenPolicy.AccessTokenLifetime.TotalSeconds,
            "Bearer", RandomToken(), (int)tokenPolicy.RefreshTokenLifetime.TotalSeconds, scopes));
    }

    private SecurityTokenDescriptor CreateDescriptor(string subject, DateTimeOffset issuedAt, DateTimeOffset expiresAt, string scope)
    {
        var signingCredentials = options.CurrentValue.SigningCredentials.FirstOrDefault()
                                 ?? throw new InvalidOperationException("No token signing credential is configured.");
        return new SecurityTokenDescriptor
        {
            Issuer = configuration.Issuer,
            Audience = "anex-api",
            Subject = new ClaimsIdentity([new Claim("sub", subject)]),
            IssuedAt = issuedAt.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            NotBefore = issuedAt.UtcDateTime,
            SigningCredentials = signingCredentials,
            Claims = new Dictionary<string, object>
            {
                ["scope"] = scope,
                ["jti"] = Guid.NewGuid().ToString()
            },
            TokenType = "JWT"
        };
    }

    private static string RandomToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}

public sealed class WorkloadTokenIssuer(IOptionsMonitor<OpenIddictServerOptions> options,
    IAuthConfiguration configuration) : IWorkloadTokenIssuer
{
    public Task<WorkloadTokenResponse> IssueAsync(WorkloadIdentity workload, string scope,
        CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = configuration.Issuer,
            Audience = "anex-api",
            Subject = new ClaimsIdentity([new Claim("sub", workload.Id.ToString())]),
            IssuedAt = now.UtcDateTime,
            Expires = now.Add(TimeSpan.FromMinutes(5)).UtcDateTime,
            NotBefore = now.UtcDateTime,
            SigningCredentials = options.CurrentValue.SigningCredentials.First(),
            Claims = new Dictionary<string, object>
            {
                ["workload_id"] = workload.Id.ToString(),
                ["org_node_id"] = workload.OrganizationId.ToString(),
                ["scope"] = scope,
                ["client_id"] = "workload",
                ["jti"] = Guid.NewGuid().ToString(),
                ["role"] = new[] { "WorkloadOwner" },
                ["permission"] = Anex.Domain.Permissions.WorkloadOwner.ToArray()
            },
            TokenType = "JWT"
        };
        return Task.FromResult(new WorkloadTokenResponse(new JsonWebTokenHandler().CreateToken(descriptor), 300,
            workload.Id.ToString(), scope));
    }
}

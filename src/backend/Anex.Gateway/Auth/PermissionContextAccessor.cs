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
// Modified to preserve verified authentication context for device authorization (2026-12-25).

// Modified to add scoped API key authentication (2026-12-23).

using System.Security.Claims;
using Anex.Application.Common;
using Anex.Domain;
using Anex.Domain.Iam;
using Microsoft.AspNetCore.Http;
using ApplicationException = Anex.Application.Common.ApplicationException;

namespace Anex.Gateway.Auth;

public sealed class PermissionContextAccessor(IHttpContextAccessor httpContext, IUnitOfWork unitOfWork) : IPermissionContextAccessor
{
    public PermissionContext Current
    {
        get
        {
            var user = httpContext.HttpContext?.User;
            if (user?.Identity?.IsAuthenticated != true)
            {
                return new PermissionContext(Guid.Empty, null, DataScopeKind.Self, [], []);
            }

            var subject = Parse(user.FindFirst("sub")?.Value ?? user.FindFirst(ClaimTypes.NameIdentifier)?.Value);
            var organization = ParseNullable(user.FindFirst("org_node_id")?.Value);
            var session = ParseNullable(user.FindFirst("session_id")?.Value);
            var workload = ParseNullable(user.FindFirst("workload_id")?.Value);
            var apiKey = ParseNullable(user.FindFirst("api_key_id")?.Value);
            var device = user.FindFirst("device_id")?.Value;
            var scopes = (user.FindFirst("scope")?.Value ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries).ToArray();
            var permissions = user.FindAll("permission").Select(c => c.Value).ToList();
            var roles = user.FindAll("role").Select(c => c.Value).ToArray();
            var authTime = long.TryParse(user.FindFirst("auth_time")?.Value, out var seconds) &&
                           seconds >= DateTimeOffset.MinValue.ToUnixTimeSeconds() && seconds <= DateTimeOffset.MaxValue.ToUnixTimeSeconds()
                ? DateTimeOffset.FromUnixTimeSeconds(seconds) : (DateTimeOffset?)null;
            var authMethods = user.FindAll("amr").Select(claim => claim.Value).ToArray();
            if (apiKey is not null)
            {
                var apiKeyPermissions = scopes.Concat(permissions).Distinct().ToArray();
                return new PermissionContext(subject, organization,
                    workload is not null ? DataScopeKind.Workload : DataScopeKind.Self,
                    apiKeyPermissions, [], workload, null, device, roles, apiKey);
            }

            if (subject != Guid.Empty && workload is null)
            {
                var dbUser = unitOfWork.Repository<User>().Query(u => u.Roles).SingleOrDefault(u => u.Id == subject);
                if (dbUser is not null)
                {
                    foreach (var role in dbUser.Roles)
                    {
                        if (role.Role is null)
                        {
                            continue;
                        }

                        var rolePermissions = unitOfWork.Repository<RolePermission>().Query()
                            .Where(p => p.RoleId == role.RoleId).Select(p => p.Permission).ToArray();
                        permissions.AddRange(rolePermissions);
                    }
                }

                var dataScopes = unitOfWork.Repository<DataScope>().Query().Where(s => s.SubjectId == subject).ToArray();
                if (dataScopes.Length > 0)
                {
                    permissions.AddRange(scopes);
                    return new PermissionContext(subject, organization,
                        dataScopes.OrderBy(s => s.Kind).Select(s => s.Kind).First(), permissions.Distinct().ToArray(),
                        dataScopes.Where(s => s.OrganizationId is not null).Select(s => s.OrganizationId!.Value).ToArray(),
                        null, session, device, roles, AuthenticationTime: authTime, AuthenticationMethods: authMethods);
                }
            }

            permissions.AddRange(scopes);
            if (workload is not null)
            {
                permissions.AddRange(Anex.Domain.Permissions.WorkloadOwner);
            }

            var organizationScope = GetOrganizationScope(subject, organization, roles);
            return new PermissionContext(subject, organization,
                workload is not null ? DataScopeKind.Workload : roles.Contains("Employee") ? DataScopeKind.Self : DataScopeKind.Organization,
                permissions.Distinct().ToArray(), organizationScope, workload, session, device, roles,
                AuthenticationTime: authTime, AuthenticationMethods: authMethods);
        }
    }

    private HashSet<Guid> GetOrganizationScope(Guid subject, Guid? organization, IReadOnlyCollection<string> roles)
    {
        if (roles.Contains("PlatformAdmin"))
        {
            return unitOfWork.Repository<Organization>().Query().Select(o => o.Id).ToHashSet();
        }

        if (roles.Contains("OrganizationAdmin") || roles.Contains("NodeAdmin") ||
            roles.Contains("SecurityAuditor") || roles.Contains("Finance") || roles.Contains("ReadOnlyAuditor"))
        {
            if (organization is null)
            {
                return [];
            }

            var all = unitOfWork.Repository<Organization>().Query().ToArray();
            var result = new HashSet<Guid> { organization.Value };
            var changed = true;
            while (changed)
            {
                changed = false;
                foreach (var node in all.Where(o => o.ParentId is { } parent && result.Contains(parent)))
                {
                    changed |= result.Add(node.Id);
                }
            }

            return result;
        }

        return [];
    }

    private static Guid Parse(string? value) => Guid.TryParse(value, out var id) ? id : Guid.Empty;

    private static Guid? ParseNullable(string? value) => Guid.TryParse(value, out var id) ? id : null;
}

public sealed class HttpTraceContextAccessor(IHttpContextAccessor httpContext) : ITraceContextAccessor
{
    public string TraceId => Anex.Protocol.Http.HttpTraceHeaders.ReadOrCreate(httpContext.HttpContext!).ToString();
}

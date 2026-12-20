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

using System.Net;
using System.Text.Json;
using Anex.Application.Common;
using Anex.Contracts.Common;
using Anex.Domain.Iam;
using Anex.Protocol.Http;
using SharedProblemDetails = Anex.Contracts.Common.ProblemDetails;

namespace Anex.Gateway.Middleware;

public sealed class NetworkAccessMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IUnitOfWork unitOfWork)
    {
        if (context.User.Identity?.IsAuthenticated != true || context.Request.Path.StartsWithSegments("/health"))
        {
            await next(context);
            return;
        }

        var subjectId = Guid.TryParse(context.User.FindFirst("sub")?.Value, out var parsedSubject) ? parsedSubject : (Guid?)null;
        var organizationId = Guid.TryParse(context.User.FindFirst("org_node_id")?.Value, out var parsedOrganization) ? parsedOrganization : (Guid?)null;
        var organizationIds = OrganizationHierarchy.GetSelfAndAncestorIds(unitOfWork, organizationId).ToHashSet();
        var roleIds = subjectId is { } subject
            ? unitOfWork.Repository<UserRole>().Query().Where(role => role.UserId == subject).Select(role => role.RoleId).ToHashSet()
            : [];
        var policies = unitOfWork.Repository<NetworkPolicy>().Query().Where(policy => policy.Enabled).ToArray()
            .Where(policy => Applies(policy, organizationIds, roleIds)).ToArray();
        if (policies.Length == 0)
        {
            await next(context);
            return;
        }

        var address = context.Connection.RemoteIpAddress;
        if (address is null)
        {
            await RejectAsync(context);
            return;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (policies.Any(policy => MatchesCidrs(Parse(policy.DeniedCidrsJson), address)))
        {
            await RejectAsync(context);
            return;
        }

        var allowed = policies.Any(policy => Matches(policy, address));
        if (!allowed)
        {
            await RejectAsync(context);
            return;
        }

        await next(context);
    }

    private static bool Applies(NetworkPolicy policy, IReadOnlySet<Guid> organizationIds, IReadOnlySet<Guid> roleIds)
    {
        var policyOrganizations = ParseGuids(policy.OrgNodeIdsJson);
        var policyRoles = ParseGuids(policy.RoleIdsJson);
        var organizationMatches = policyOrganizations.Any(organizationIds.Contains);
        var roleMatches = policyRoles.Count == 0 || policyRoles.Any(roleIds.Contains);
        if (policyOrganizations.Count > 0)
        {
            return organizationMatches && roleMatches;
        }

        return roleMatches;
    }

    private static bool Matches(NetworkPolicy policy, IPAddress address)
    {
        if (policy.AllowPrivateNetworks && IsPrivate(address))
        {
            return true;
        }

        return MatchesCidrs(Parse(policy.AllowedCidrsJson), address);
    }

    private static bool MatchesCidrs(IEnumerable<string> cidrs, IPAddress address)
    {
        foreach (var cidr in cidrs)
        {
            var parts = cidr.Split('/');
            if (parts.Length == 1 && IPAddress.TryParse(parts[0], out var exact) && exact.Equals(address))
            {
                return true;
            }

            if (parts.Length == 2 && IPAddress.TryParse(parts[0], out var network) && int.TryParse(parts[1], out var prefix))
            {
                var networkBytes = network.GetAddressBytes();
                var addressBytes = address.GetAddressBytes();
                if (networkBytes.Length != addressBytes.Length)
                {
                    continue;
                }

                var fullBytes = prefix / 8;
                var remaining = prefix % 8;
                var matches = networkBytes.Take(fullBytes).SequenceEqual(addressBytes.Take(fullBytes));
                if (matches && remaining > 0)
                {
                    var mask = (byte)(0xff << (8 - remaining));
                    matches = (networkBytes[fullBytes] & mask) == (addressBytes[fullBytes] & mask);
                }

                if (matches)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsPrivate(IPAddress address)
    {
        var bytes = address.GetAddressBytes();
        return address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork &&
            (bytes[0] == 10 || bytes[0] == 127 || (bytes[0] == 172 && bytes[1] is >= 16 and <= 31) ||
             (bytes[0] == 192 && bytes[1] == 168)) || address.IsIPv6LinkLocal || address.IsIPv6SiteLocal;
    }

    private static HashSet<Guid> ParseGuids(string? json) =>
        Parse(json).Where(value => Guid.TryParse(value, out _)).Select(Guid.Parse).ToHashSet();

    private static IEnumerable<string> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            yield break;
        }

        string[]? values = null;
        try
        {
            values = JsonSerializer.Deserialize<string[]>(json);
        }
        catch (JsonException)
        {
        }

        foreach (var value in values ?? [])
        {
            yield return value;
        }
    }

    private static async Task RejectAsync(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsJsonAsync(SharedProblemDetails.Create(403, "Network access denied",
            "https://anex.example/problems/network-access-denied", HttpTraceHeaders.ReadOrCreate(context),
            "The client network is not allowed by policy.", context.Request.Path, "network_access_denied"),
            ContractJson.DefaultOptions);
    }
}

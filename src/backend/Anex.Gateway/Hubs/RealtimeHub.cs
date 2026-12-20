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

using Anex.Application.Common;
using Anex.Contracts.Realtime;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using ApplicationException = Anex.Application.Common.ApplicationException;

namespace Anex.Gateway.Hubs;

[Authorize]
public sealed class RealtimeHub(IPermissionContextAccessor permissions) : Hub
{
    public override async Task OnConnectedAsync()
    {
        var context = permissions.Current;
        if (context.Has(Anex.Domain.Permissions.SecurityRead))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, SignalRGroups.Security);
        }

        foreach (var organization in context.OrganizationScope)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, SignalRGroups.Organization(organization.ToString()));
        }

        if (context.EmployeeId is { } employee)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, SignalRGroups.Employee(employee.ToString()));
        }

        if (context.WorkloadIdentityId is { } workload)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, SignalRGroups.Workload(workload.ToString()));
        }

        await base.OnConnectedAsync();
    }
}

public sealed class SignalRRealtimePublisher(IHubContext<RealtimeHub> hub) : IRealtimePublisher
{
    public async Task PublishAsync(string method, SignalRMessageScope scope, object payload,
        CancellationToken cancellationToken = default)
    {
        var groups = scope.OrgNodeIds.Select(SignalRGroups.Organization)
            .Concat(scope.EmployeeIds.Select(SignalRGroups.Employee))
            .Concat(scope.WorkloadIdentityIds.Select(SignalRGroups.Workload)).Distinct().ToArray();
        if (groups.Length == 0)
        {
            await hub.Clients.All.SendAsync(method, payload, cancellationToken);
            return;
        }

        foreach (var group in groups)
        {
            await hub.Clients.Group(group).SendAsync(method, payload, cancellationToken);
        }
    }
}

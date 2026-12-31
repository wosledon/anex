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

// Modified for organization and user CRUD (2026-12-23).
// Modified to publish the organization migration preview and execution contracts (2026-12-31).
// Modified to publish device revocation results and paginated session responses (2026-12-31).

using Anex.Application.Iam;
using Anex.Contracts.Auth;
using Anex.Contracts.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ApplicationException = Anex.Application.Common.ApplicationException;

namespace Anex.Gateway.Controllers;

[Route("api/v1")]
[Authorize]
public sealed class AdminIdentityController(IIdentityService identity, IAuthenticationService authentication) : ApiControllerBase
{
    [HttpGet("admin/organizations")]
    public Task<ActionResult> OrganizationsAsync([FromQuery] int page = 1, [FromQuery] int pageSize = 50) => Handle(identity.GetOrganizationsAsync(page, pageSize));

    [HttpGet("admin/organizations/{id}")]
    public Task<ActionResult> OrganizationAsync(string id) => Handle(identity.GetOrganizationAsync(id));

    [HttpPost("admin/organizations")]
    public Task<ActionResult> CreateOrganizationAsync(CreateOrganizationNodeRequest request) => Handle(identity.CreateOrganizationAsync(request), 201);

    [HttpPut("admin/organizations/{id}")]
    public Task<ActionResult> UpdateOrganizationAsync(string id, UpdateOrganizationNodeRequest request) => Handle(identity.UpdateOrganizationAsync(id, request));

    [HttpPost("admin/organizations/{id}/move")]
    public Task<ActionResult> MoveOrganizationAsync(string id, MoveOrganizationNodeRequest request) => Handle(identity.MoveOrganizationAsync(id, request));

    [HttpDelete("admin/organizations/{id}")]
    public Task<ActionResult> DeleteOrganizationAsync(string id) => Handle(identity.DeleteOrganizationAsync(id));

    [HttpPost("admin/organizations/migration/preview")]
    [ProducesResponseType(typeof(OrganizationMigrationPreview), StatusCodes.Status200OK)]
    public Task<ActionResult> PreviewMigrationAsync(OrganizationMigrationPreviewRequest request) => Handle(identity.PreviewMigrationAsync(request));

    [HttpPost("admin/organizations/migration/execute")]
    [ProducesResponseType(typeof(OrganizationMigrationResult), StatusCodes.Status200OK)]
    public Task<ActionResult> ExecuteMigrationAsync(ExecuteOrganizationMigrationRequest request) => Handle(identity.ExecuteMigrationAsync(request));

    [HttpPost("admin/organizations/sync")]
    public Task<ActionResult> SyncAsync(TriggerOrganizationSyncRequest request) => Handle(identity.TriggerSyncAsync(request), 202);

    [HttpGet("admin/organizations/sync-jobs")]
    public Task<ActionResult> SyncJobsAsync([FromQuery] int page = 1, [FromQuery] int pageSize = 50) => Handle(identity.GetSyncJobsAsync(page, pageSize));

    [HttpGet("admin/organizations/sync-conflicts")]
    public Task<ActionResult> SyncConflictsAsync([FromQuery] int page = 1, [FromQuery] int pageSize = 50) => Handle(identity.GetSyncConflictsAsync(page, pageSize));

    [HttpPost("admin/organizations/sync-conflicts/resolve")]
    public Task<ActionResult> ResolveConflictAsync(ResolveOrganizationConflictRequest request) => Handle(identity.ResolveSyncConflictAsync(request));

    [HttpGet("admin/users")]
    public Task<ActionResult> UsersAsync([FromQuery] string? search, [FromQuery] string? organizationId,
        [FromQuery] string? roleId, [FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 50) =>
        Handle(identity.GetUsersAsync(search, organizationId, roleId, status, page, pageSize));

    [ProducesResponseType(typeof(string), StatusCodes.Status200OK, "text/csv")]
    [HttpGet("admin/users/export")]
    public Task<ActionResult> ExportUsersAsync([FromQuery] string? search, [FromQuery] string? organizationId) =>
        FileCsv(identity.ExportUsersAsync(search, organizationId), "anex-users.csv");

    [HttpGet("admin/users/{id}")]
    public Task<ActionResult> UserAsync(string id) => Handle(identity.GetUserAsync(id));

    [HttpPost("admin/users")]
    public Task<ActionResult> CreateUserAsync(CreateUserRequest request) => Handle(identity.CreateUserAsync(request), 201);

    [HttpPut("admin/users/{id}")]
    public Task<ActionResult> UpdateUserAsync(string id, UpdateUserRequest request) => Handle(identity.UpdateUserAsync(id, request));

    [HttpPost("admin/users/{id}/status")]
    public Task<ActionResult> SetUserStatusAsync(string id, SetUserStatusRequest request) => Handle(identity.SetUserStatusAsync(id, request));

    [HttpDelete("admin/users/{id}")]
    public Task<ActionResult> DeleteUserAsync(string id) => Handle(identity.DeleteUserAsync(id));

    [HttpGet("admin/permissions")]
    public Task<ActionResult> PermissionsAsync() => Handle(identity.GetPermissionMatrixAsync());

    [ProducesResponseType(typeof(string), StatusCodes.Status200OK, "text/csv")]
    [HttpGet("admin/permissions/export")]
    public Task<ActionResult> ExportPermissionsAsync() => FileCsv(identity.ExportPermissionsAsync(), "anex-permissions.csv");

    [HttpPost("admin/permissions/roles")]
    public Task<ActionResult> CreateRoleAsync(CreateRoleRequest request) => Handle(identity.CreateRoleAsync(request), 201);

    [HttpPut("admin/permissions/roles/{id}")]
    public Task<ActionResult> UpdateRoleAsync(string id, UpdateRoleRequest request) => Handle(identity.UpdateRoleAsync(id, request));

    [HttpPost("admin/permissions/model-grants")]
    public Task<ActionResult> GrantModelAsync(CreateModelAccessGrantRequest request) => Handle(identity.GrantModelAccessAsync(request), 201);

    [HttpPost("admin/permissions/network-rules")]
    public Task<ActionResult> CreateNetworkRuleAsync(CreateNetworkAccessRuleRequest request) => Handle(identity.CreateNetworkRuleAsync(request), 201);

    [HttpGet("admin/devices")]
    [ProducesResponseType(typeof(Anex.Contracts.Common.PagedResponse<DeviceSessionResponse>), StatusCodes.Status200OK)]
    public Task<ActionResult> DevicesAsync([FromQuery] int page = 1, [FromQuery] int pageSize = 50) => Handle(authentication.GetDevicesAsync(page, pageSize));

    [ProducesResponseType(typeof(string), StatusCodes.Status200OK, "text/csv")]
    [HttpGet("admin/devices/export")]
    public Task<ActionResult> ExportDevicesAsync() => FileCsv(authentication.ExportDevicesAsync(), "anex-devices.csv");

    [HttpGet("admin/devices/metrics")]
    [ProducesResponseType(typeof(DeviceSecurityMetrics), StatusCodes.Status200OK)]
    public Task<ActionResult> DeviceMetricsAsync() => Handle(authentication.GetDeviceSecurityMetricsAsync());

    [HttpPost("admin/devices/{id}/revoke")]
    [ProducesResponseType(typeof(RevokeResponse), StatusCodes.Status200OK)]
    public Task<ActionResult> RevokeDeviceAsync(string id) => Handle(authentication.RevokeDeviceAsync(new RevokeDeviceRequest(id, null, "admin-revoked")));

    [HttpGet("admin/workloads")]
    public Task<ActionResult> WorkloadsAsync([FromQuery] int page = 1, [FromQuery] int pageSize = 50) => Handle(authentication.GetWorkloadsAsync(page, pageSize));

    [HttpPost("admin/workloads")]
    public Task<ActionResult> CreateWorkloadAsync(CreateWorkloadIdentityRequest request) => Handle(authentication.CreateWorkloadAsync(request), 201);

    [HttpPost("admin/workloads/{id}/certificate")]
    public Task<ActionResult> RotateCertificateAsync(string id, RotateWorkloadCertificateRequest request) => Handle(authentication.RotateWorkloadCertificateAsync(id, request));

    [HttpPut("admin/workloads/{id}")]
    public Task<ActionResult> UpdateWorkloadAsync(string id, UpdateWorkloadIdentityRequest request) => Handle(authentication.SetWorkloadStatusAsync(id, request));
}

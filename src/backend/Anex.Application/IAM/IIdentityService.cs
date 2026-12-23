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

using Anex.Contracts.Common;
using Anex.Contracts.Identity;
using Anex.Core.Primitives;
using ApplicationException = Anex.Application.Common.ApplicationException;
using EntityStatus = Anex.Domain.EntityStatus;
using ModelCapabilities = Anex.Domain.Catalog.ModelCapabilities;
using ModelProtocol = Anex.Domain.ModelProtocol;

namespace Anex.Application.Iam;

public interface IIdentityService
{
    Task<Result<PagedResponse<OrganizationNodeResponse>>> GetOrganizationsAsync(int page, int pageSize);
    Task<Result<OrganizationNodeDetail>> GetOrganizationAsync(string id);
    Task<Result<OrganizationNodeResponse>> CreateOrganizationAsync(CreateOrganizationNodeRequest request);
    Task<Result<OrganizationNodeResponse>> UpdateOrganizationAsync(string id, UpdateOrganizationNodeRequest request);
    Task<Result<OrganizationNodeResponse>> MoveOrganizationAsync(string id, MoveOrganizationNodeRequest request);
    Task<Result<DeleteResponse>> DeleteOrganizationAsync(string id);
    Task<Result<OrganizationMigrationPreview>> PreviewMigrationAsync(OrganizationMigrationPreviewRequest request);
    Task<Result<OrganizationMigrationResult>> ExecuteMigrationAsync(ExecuteOrganizationMigrationRequest request);
    Task<Result<OrganizationSyncJob>> TriggerSyncAsync(TriggerOrganizationSyncRequest request);
    Task<Result<PagedResponse<OrganizationSyncJob>>> GetSyncJobsAsync(int page, int pageSize);
    Task<Result<PagedResponse<OrganizationSyncConflict>>> GetSyncConflictsAsync(int page, int pageSize);
    Task<Result<OrganizationSyncConflict>> ResolveSyncConflictAsync(ResolveOrganizationConflictRequest request);
    Task<Result<PagedResponse<UserSummary>>> GetUsersAsync(string? search, string? organizationId, string? roleId, string? status, int page, int pageSize);
    Task<Result<UserSummary>> CreateUserAsync(CreateUserRequest request);
    Task<Result<UserDetail>> GetUserAsync(string id);
    Task<Result<UserSummary>> UpdateUserAsync(string id, UpdateUserRequest request);
    Task<Result<UserSummary>> SetUserStatusAsync(string id, SetUserStatusRequest request);
    Task<Result<DeleteResponse>> DeleteUserAsync(string id);
    Task<Result<RolePermissionMatrix>> GetPermissionMatrixAsync();
    Task<Result<RoleSummary>> CreateRoleAsync(CreateRoleRequest request);
    Task<Result<RoleSummary>> UpdateRoleAsync(string id, UpdateRoleRequest request);
    Task<Result<PermissionSetResponse>> GetMyPermissionsAsync();
    Task<Result<ModelAccessGrant>> GrantModelAccessAsync(CreateModelAccessGrantRequest request);
    Task<Result<NetworkAccessRule>> CreateNetworkRuleAsync(CreateNetworkAccessRuleRequest request);
    Task<Result<string>> ExportUsersAsync(string? search, string? organizationId);
    Task<Result<string>> ExportPermissionsAsync();
}

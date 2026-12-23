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

// Modified for organization and user CRUD (2026-12-23).
using System.Text.Json.Serialization;
using Anex.Contracts.Common;

namespace Anex.Contracts.Identity;

public enum UserStatus
{
    Active,
    Disabled,
    Pending,
    Departed
}

public enum DataScopeType
{
    Enterprise,
    OrganizationNodeAndDescendants,
    Self,
    WorkloadIdentity,
    Custom
}

public sealed record UserSummary(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("employeeNumber")] string? EmployeeNumber,
    [property: JsonPropertyName("displayName")] string DisplayName,
    [property: JsonPropertyName("email")] string? Email,
    [property: JsonPropertyName("orgNodeId")] string OrgNodeId,
    [property: JsonPropertyName("roles")] IReadOnlyList<string> Roles,
    [property: JsonPropertyName("status")] UserStatus Status,
    [property: JsonPropertyName("lastLoginAt")] DateTimeOffset? LastLoginAt,
    [property: JsonPropertyName("roleIds")] IReadOnlyList<string>? RoleIds = null);

public sealed record UserDetail(
    [property: JsonPropertyName("user")] UserSummary User,
    [property: JsonPropertyName("dataScopes")] IReadOnlyList<DataScopeResponse> DataScopes,
    [property: JsonPropertyName("modelGrants")] IReadOnlyList<ModelAccessGrant> ModelGrants,
    [property: JsonPropertyName("workloadIdentityIds")] IReadOnlyList<string> WorkloadIdentityIds);

public sealed record CreateUserRequest(
    [property: JsonPropertyName("employeeNumber")] string? EmployeeNumber,
    [property: JsonPropertyName("displayName")] string DisplayName,
    [property: JsonPropertyName("email")] string? Email,
    [property: JsonPropertyName("orgNodeId")] string OrgNodeId,
    [property: JsonPropertyName("roleIds")] IReadOnlyList<string> RoleIds,
    [property: JsonPropertyName("status")] UserStatus Status = UserStatus.Active);

public sealed record UpdateUserRequest(
    [property: JsonPropertyName("displayName")] string DisplayName,
    [property: JsonPropertyName("email")] string? Email,
    [property: JsonPropertyName("orgNodeId")] string OrgNodeId,
    [property: JsonPropertyName("roleIds")] IReadOnlyList<string> RoleIds,
    [property: JsonPropertyName("status")] UserStatus Status);

public sealed record SetUserStatusRequest(
    [property: JsonPropertyName("status")] UserStatus Status,
    [property: JsonPropertyName("reason")] string? Reason = null,
    [property: JsonPropertyName("confirmationToken")] string? ConfirmationToken = null);

public sealed record RoleSummary(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("isSystemRole")] bool IsSystemRole,
    [property: JsonPropertyName("permissions")] IReadOnlyList<string> Permissions);

public sealed record PermissionDefinition(
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("category")] string Category,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("fieldScopes")] IReadOnlyList<string> FieldScopes);

public sealed record RolePermissionMatrix(
    [property: JsonPropertyName("roles")] IReadOnlyList<RoleSummary> Roles,
    [property: JsonPropertyName("permissions")] IReadOnlyList<PermissionDefinition> Permissions);

public sealed record CreateRoleRequest(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("permissions")] IReadOnlyList<string> Permissions);

public sealed record UpdateRoleRequest(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("permissions")] IReadOnlyList<string> Permissions);

public sealed record DataScopeResponse(
    [property: JsonPropertyName("type")] DataScopeType Type,
    [property: JsonPropertyName("orgNodeIds")] IReadOnlyList<string> OrgNodeIds,
    [property: JsonPropertyName("workloadIdentityIds")] IReadOnlyList<string> WorkloadIdentityIds,
    [property: JsonPropertyName("fieldPermissions")] IReadOnlyDictionary<string, IReadOnlyList<string>> FieldPermissions);

public sealed record AssignDataScopeRequest(
    [property: JsonPropertyName("employeeId")] string EmployeeId,
    [property: JsonPropertyName("scope")] DataScopeResponse Scope);

public sealed record ModelAccessGrant(
    [property: JsonPropertyName("modelId")] string ModelId,
    [property: JsonPropertyName("subjectType")] string SubjectType,
    [property: JsonPropertyName("subjectId")] string SubjectId,
    [property: JsonPropertyName("orgNodeId")] string? OrgNodeId = null,
    [property: JsonPropertyName("expiresAt")] DateTimeOffset? ExpiresAt = null);

public sealed record CreateModelAccessGrantRequest(
    [property: JsonPropertyName("modelId")] string ModelId,
    [property: JsonPropertyName("subjectType")] string SubjectType,
    [property: JsonPropertyName("subjectId")] string SubjectId,
    [property: JsonPropertyName("orgNodeId")] string? OrgNodeId = null,
    [property: JsonPropertyName("expiresAt")] DateTimeOffset? ExpiresAt = null);

public sealed record NetworkAccessRule(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("effect")] string Effect,
    [property: JsonPropertyName("cidrRanges")] IReadOnlyList<string> CidrRanges,
    [property: JsonPropertyName("orgNodeIds")] IReadOnlyList<string> OrgNodeIds,
    [property: JsonPropertyName("roleIds")] IReadOnlyList<string> RoleIds,
    [property: JsonPropertyName("status")] EntityStatus Status);

public sealed record CreateNetworkAccessRuleRequest(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("effect")] string Effect,
    [property: JsonPropertyName("cidrRanges")] IReadOnlyList<string> CidrRanges,
    [property: JsonPropertyName("orgNodeIds")] IReadOnlyList<string> OrgNodeIds,
    [property: JsonPropertyName("roleIds")] IReadOnlyList<string> RoleIds);

public sealed record PermissionSetResponse(
    [property: JsonPropertyName("employeeId")] string EmployeeId,
    [property: JsonPropertyName("orgNodeId")] string OrgNodeId,
    [property: JsonPropertyName("roles")] IReadOnlyList<string> Roles,
    [property: JsonPropertyName("permissions")] IReadOnlyList<string> Permissions,
    [property: JsonPropertyName("dataScopes")] IReadOnlyList<DataScopeResponse> DataScopes,
    [property: JsonPropertyName("modelIds")] IReadOnlyList<string> ModelIds);

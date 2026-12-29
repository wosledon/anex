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
// Modified to carry verified authentication context for device authorization (2026-12-25).
// Modified to add scoped API key authentication (2026-12-23).

namespace Anex.Domain;

public static class Permissions
{
    public const string PlatformAdmin = "platform:admin";
    public const string OrganizationRead = "organization:read";
    public const string OrganizationManage = "organization:manage";
    public const string UserRead = "user:read";
    public const string UserManage = "user:manage";
    public const string PermissionRead = "permission:read";
    public const string PermissionManage = "permission:manage";
    public const string SessionRead = "session:read";
    public const string SessionRevoke = "session:revoke";
    public const string SupplierRead = "supplier:read";
    public const string SupplierManage = "supplier:manage";
    public const string ModelRead = "model:read";
    public const string ModelManage = "model:manage";
    public const string RouteRead = "route:read";
    public const string RouteManage = "route:manage";
    public const string ResourceRead = "resource:read";
    public const string ResourceManage = "resource:manage";
    public const string AssetManage = "asset:manage";
    public const string CostRead = "cost:read";
    public const string CostManage = "cost:manage";
    public const string QuotaRead = "quota:read";
    public const string QuotaManage = "quota:manage";
    public const string SecurityRead = "security:read";
    public const string SecurityManage = "security:manage";
    public const string AuditRead = "audit:read";
    public const string AlertRead = "alert:read";
    public const string AlertManage = "alert:manage";
    public const string ConfigRead = "config:read";
    public const string ConfigManage = "config:manage";
    public const string CallRead = "call:read";
    public const string ModelInvoke = "model:invoke";
    public const string WorkspaceReport = "workspace:report";
    public const string TelemetryWrite = "telemetry:write";
    public const string ToolReport = "tool:report";
    public const string McpReport = "mcp:report";

    public static IReadOnlyCollection<string> Employee =>
    [
        ModelInvoke, WorkspaceReport, TelemetryWrite, ToolReport, McpReport, ModelRead, QuotaRead, SessionRead
    ];

    public static IReadOnlyCollection<string> OrganizationAdmin =>
    [
        .. Employee, OrganizationRead, UserRead, SessionRead, SupplierRead, ModelRead, RouteRead,
        ResourceRead, CostRead, QuotaRead, AuditRead, AlertRead, CallRead
    ];

    public static IReadOnlyCollection<string> NodeAdmin =>
    [
        .. Employee, OrganizationRead, UserRead, UserManage, SessionRead, SessionRevoke,
        ModelRead, ModelManage, PermissionRead, PermissionManage, CostRead, CostManage, QuotaRead, QuotaManage
    ];

    public static IReadOnlyCollection<string> SecurityAuditor =>
    [
        .. Employee, SecurityRead, AuditRead, AlertRead, CallRead, ConfigRead
    ];

    public static IReadOnlyCollection<string> Finance =>
    [
        CostRead, QuotaRead
    ];

    public static IReadOnlyCollection<string> ReadOnlyAuditor =>
    [
        OrganizationRead, UserRead, SupplierRead, ModelRead, RouteRead, ResourceRead,
        CostRead, QuotaRead, SecurityRead, AuditRead, AlertRead, CallRead, ConfigRead
    ];

    public static IReadOnlyCollection<string> WorkloadOwner =>
    [
        ModelInvoke, ModelRead, QuotaRead, CallRead
    ];

    public static IReadOnlyCollection<string> ApiKeyAllowed =>
    [
        ModelInvoke, ModelRead, QuotaRead, CallRead, WorkspaceReport, TelemetryWrite, ToolReport, McpReport
    ];

    public static IReadOnlyCollection<string> All =>
    [
        .. OrganizationAdmin, .. SecurityAuditor, .. WorkloadOwner,
        OrganizationManage, UserManage, PermissionRead, PermissionManage, SessionRevoke,
        SupplierManage, ModelManage, RouteManage, ResourceManage, AssetManage, CostManage,
        QuotaManage, SecurityManage, AlertManage, ConfigManage, PlatformAdmin
    ];
}

public sealed record PermissionContext(
    Guid SubjectId,
    Guid? OrganizationId,
    DataScopeKind Scope,
    IReadOnlyCollection<string> Permissions,
    IReadOnlyCollection<Guid> OrganizationScope,
    Guid? WorkloadIdentityId = null,
    Guid? SessionId = null,
    string? DeviceId = null,
    IReadOnlyCollection<string>? Roles = null,
    Guid? ApiKeyId = null,
    DateTimeOffset? AuthenticationTime = null,
    IReadOnlyCollection<string>? AuthenticationMethods = null)
{
    public Guid? EmployeeId => WorkloadIdentityId is null && SubjectId != Guid.Empty ? SubjectId : null;

    public bool IsPlatformAdmin => Permissions.Contains(Anex.Domain.Permissions.PlatformAdmin);

    public bool Has(string permission) => IsPlatformAdmin || Permissions.Contains(permission);

    public bool CanAccessOrganization(Guid organizationId) =>
        IsPlatformAdmin || OrganizationId == organizationId || OrganizationScope.Contains(organizationId);

    public void Require(string permission)
    {
        if (!Has(permission))
        {
            throw new UnauthorizedAccessException($"Permission '{permission}' is required.");
        }
    }

    public void RequireOrganization(Guid organizationId)
    {
        if (!CanAccessOrganization(organizationId))
        {
            throw new UnauthorizedAccessException("The organization is outside the caller's data scope.");
        }
    }
}

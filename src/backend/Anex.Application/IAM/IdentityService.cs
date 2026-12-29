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
// Modified to revoke API keys when accounts or workloads are disabled (2026-12-23).

// Modified for organization and user CRUD (2026-12-23).
// Modified to apply and scope organization sync conflict decisions (2026-12-25).
// Modified to scope conflict lists and replace persisted role permissions (2026-12-29).
using System.Text;
using Anex.Application.Common;
using Anex.Contracts.Common;
using Anex.Contracts.Identity;
using Anex.Core.Primitives;
using Anex.Domain;
using Anex.Domain.Cost;
using Anex.Domain.Iam;
using Anex.Domain.Resources;
using Anex.Domain.Security;
using Anex.Domain.Telemetry;
using ApplicationException = Anex.Application.Common.ApplicationException;
using EntityStatus = Anex.Domain.EntityStatus;
using IdentityDomain = Anex.Domain.Iam;
using ModelCapabilities = Anex.Domain.Catalog.ModelCapabilities;
using ModelProtocol = Anex.Domain.ModelProtocol;
using SyncConflictEntity = Anex.Domain.Iam.OrganizationSyncConflict;

namespace Anex.Application.Iam;

public sealed class IdentityService(IUnitOfWork unitOfWork, IPermissionContextAccessor permissions,
    IAuditWriter auditWriter, IApplicationClock clock, ITraceContextAccessor traceContext,
    IJobEnqueuer jobs, PreviewStore previews) : ApplicationServiceBase(unitOfWork, permissions, auditWriter, clock, traceContext), IIdentityService
{
    public Task<Result<PagedResponse<OrganizationNodeResponse>>> GetOrganizationsAsync(int page, int pageSize) =>
        ExecuteAsync(async () =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.OrganizationRead);
            var ids = await VisibleOrganizationIdsAsync();
            var organizations = UnitOfWork.Repository<Organization>().Query()
                .Where(o => Permissions.Current.IsPlatformAdmin || ids.Contains(o.Id)).OrderBy(o => o.SortOrder).ToArray();
            var users = UnitOfWork.Repository<User>().Query().ToArray();
            var responses = organizations.Select(o =>
            {
                var descendants = Descendants(o.Id, organizations);
                return new OrganizationNodeResponse(o.Id.ToString(), o.ParentId?.ToString(), o.Name, o.Code,
                    o.ManagerEmployeeId?.ToString(), o.SortOrder, DtoMapping.ToContract(o.Status),
                    users.Count(u => u.OrganizationId == o.Id), users.Count(u => descendants.Contains(u.OrganizationId)), null);
            }).AsQueryable();
            return await PageAsync(responses, page, pageSize);
        }, Anex.Domain.Permissions.OrganizationRead);

    public Task<Result<OrganizationNodeDetail>> GetOrganizationAsync(string id) =>
        ExecuteAsync(async () =>
        {
            var organizationId = ParseId(id);
            Permissions.Current.RequireOrganization(organizationId);
            var organization = await UnitOfWork.Repository<Organization>().FindAsync(organizationId)
                               ?? throw new KeyNotFoundException();
            var ids = await VisibleOrganizationIdsAsync();
            var calls = UnitOfWork.Repository<CallRecord>().Query();
            var today = Clock.UtcNow.Date;
            var todayCalls = calls.Where(c => ids.Contains(c.OrganizationId) && c.StartedAt >= today && c.StartedAt < today.AddDays(1)).ToArray();
            var budgets = UnitOfWork.Repository<Budget>().Query().Where(b => b.OrganizationId == organizationId).ToArray();
            var budget = budgets.OrderByDescending(b => b.PeriodStart).FirstOrDefault();
            var children = UnitOfWork.Repository<Organization>().Query().Where(o => o.ParentId == organizationId).ToArray()
                .Select(ToNode).ToArray();
            return new OrganizationNodeDetail(ToNode(organization),
                children,
                UnitOfWork.Repository<ModelGrant>().Query().Where(g => g.Enabled && g.OrganizationId == organizationId).Select(g => g.ModelId.ToString()).ToArray(),
                [organizationId.ToString()], todayCalls.Sum(c => c.InputTokens + c.OutputTokens),
                todayCalls.Sum(c => c.EstimatedCost), budget?.Currency ?? "CNY", budget?.Amount ?? 0,
                budget is null ? 0 : budget.UsageRatio * 100);
        }, Anex.Domain.Permissions.OrganizationRead);

    public Task<Result<OrganizationNodeResponse>> CreateOrganizationAsync(CreateOrganizationNodeRequest request) =>
        ExecuteAsync(async () =>
        {
            var parentId = request.ParentId is null ? (Guid?)null : ParseId(request.ParentId);
            if (parentId is { } parent)
            {
                Permissions.Current.RequireOrganization(parent);
                if (await UnitOfWork.Repository<Organization>().FindAsync(parent) is null)
                {
                    throw new ApplicationException(404, "parent-not-found", "The parent organization was not found.");
                }
            }

            var name = request.Name?.Trim() ?? string.Empty;
            if (name.Length < 2)
            {
                throw new ApplicationException(400, "invalid-name", "An organization name is required.");
            }

            var code = string.IsNullOrWhiteSpace(request.Code) ? Guid.NewGuid().ToString("N") : request.Code.Trim();
            if (UnitOfWork.Repository<Organization>().Query().Any(o => o.Code == code))
            {
                throw new ApplicationException(409, "organization-code-exists", "An organization with this code already exists.");
            }

            var organization = new Organization(Guid.NewGuid(), name, code, parentId, Math.Max(0, request.SortOrder));
            organization.Configure(ParseNullableId(request.ManagerEmployeeId),
                request.InheritancePolicy is null ? null : Serialize(request.InheritancePolicy), Clock.UtcNow);
            await UnitOfWork.Repository<Organization>().AddAsync(organization);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("organization.create", "Organization", organization.Id.ToString(),
                Serialize(new { organization.Name, organization.Code }), organizationId: parentId);
            return ToNode(organization);
        }, Anex.Domain.Permissions.OrganizationManage);

    public Task<Result<OrganizationNodeResponse>> UpdateOrganizationAsync(string id, UpdateOrganizationNodeRequest request) =>
        ExecuteAsync(async () =>
        {
            var organizationId = ParseId(id);
            Permissions.Current.RequireOrganization(organizationId);
            var organization = await UnitOfWork.Repository<Organization>().FindAsync(organizationId)
                               ?? throw new KeyNotFoundException();
            var name = request.Name?.Trim() ?? string.Empty;
            if (name.Length < 2)
            {
                throw new ApplicationException(400, "invalid-name", "An organization name is required.");
            }

            var code = string.IsNullOrWhiteSpace(request.Code) ? organization.Code : request.Code.Trim();
            if (UnitOfWork.Repository<Organization>().Query().Any(o => o.Id != organizationId && o.Code == code))
            {
                throw new ApplicationException(409, "organization-code-exists", "An organization with this code already exists.");
            }

            organization.SetName(name);
            organization.SetCode(code);
            organization.Configure(ParseNullableId(request.ManagerEmployeeId),
                request.InheritancePolicy is null ? organization.InheritancePolicyJson : Serialize(request.InheritancePolicy), Clock.UtcNow);
            organization.Reorder(request.SortOrder);
            if (DtoMapping.ToDomain(request.Status) == EntityStatus.Disabled)
            {
                organization.Disable(Clock.UtcNow);
            }
            else
            {
                organization.Enable(Clock.UtcNow);
            }

            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("organization.update", "Organization", id,
                Serialize(new { organization.Name, organization.Code, organization.SortOrder, request.Status }),
                organizationId: organizationId);
            return ToNode(organization);
        }, Anex.Domain.Permissions.OrganizationManage);

    public Task<Result<OrganizationNodeResponse>> MoveOrganizationAsync(string id, MoveOrganizationNodeRequest request) =>
        ExecuteAsync(async () =>
        {
            var organizationId = ParseId(id);
            Permissions.Current.RequireOrganization(organizationId);
            var parentId = request.ParentId is null ? (Guid?)null : ParseId(request.ParentId);
            if (parentId is { } parent)
            {
                Permissions.Current.RequireOrganization(parent);
                if (await UnitOfWork.Repository<Organization>().FindAsync(parent) is null)
                {
                    throw new ApplicationException(404, "parent-not-found", "The parent organization was not found.");
                }
            }

            var parents = UnitOfWork.Repository<Organization>().Query().ToDictionary(o => o.Id, o => o.ParentId);
            if (Organization.WouldCreateCycle(organizationId, parentId, parents))
            {
                throw new ApplicationException(409, "organization-cycle", "The move would create an organization cycle.");
            }

            var organization = await UnitOfWork.Repository<Organization>().FindAsync(organizationId)
                               ?? throw new KeyNotFoundException();
            organization.Move(parentId, request.SortOrder);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("organization.move", "Organization", id, Serialize(new { parentId, request.SortOrder }), organizationId: organizationId);
            return ToNode(organization);
        }, Anex.Domain.Permissions.OrganizationManage);

    public Task<Result<DeleteResponse>> DeleteOrganizationAsync(string id) =>
        ExecuteAsync(async () =>
        {
            var organizationId = ParseId(id);
            Permissions.Current.RequireOrganization(organizationId);
            var organization = await UnitOfWork.Repository<Organization>().FindAsync(organizationId)
                               ?? throw new KeyNotFoundException();
            if (organization.ParentId is null)
            {
                throw new ApplicationException(409, "root-organization", "The root organization cannot be deleted.");
            }

            if (UnitOfWork.Repository<Organization>().Query().Any(o => o.ParentId == organizationId))
            {
                throw new ApplicationException(409, "organization-has-children", "Move or delete child organization nodes first.");
            }

            if (UnitOfWork.Repository<User>().Query().Any(u => u.OrganizationId == organizationId))
            {
                throw new ApplicationException(409, "organization-has-members", "Move or delete organization members first.");
            }

            if (UnitOfWork.Repository<WorkloadIdentity>().Query().Any(w => w.OrganizationId == organizationId) ||
                UnitOfWork.Repository<ApiKey>().Query().Any(k => k.OrganizationId == organizationId) ||
                UnitOfWork.Repository<Budget>().Query().Any(b => b.OrganizationId == organizationId) ||
                UnitOfWork.Repository<Quota>().Query().Any(q => q.OrganizationId == organizationId) ||
                UnitOfWork.Repository<ModelGrant>().Query().Any(g => g.OrganizationId == organizationId) ||
                UnitOfWork.Repository<SecurityPolicy>().Query().Any(p => p.OrganizationId == organizationId) ||
                UnitOfWork.Repository<AlertRule>().Query().Any(a => a.OrganizationId == organizationId))
            {
                throw new ApplicationException(409, "organization-in-use",
                    "Move or delete organization workloads, budgets, quotas, policies and grants first.");
            }

            foreach (var run in UnitOfWork.Repository<OrganizationSyncRun>().Query()
                         .Where(run => run.OrganizationId == organizationId).ToArray())
            {
                run.OrganizationId = null;
            }

            UnitOfWork.Repository<Organization>().Remove(organization);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("organization.delete", "Organization", id,
                Serialize(new { organization.Name, organization.Code }), organizationId: organization.ParentId);
            return new DeleteResponse(id, true);
        }, Anex.Domain.Permissions.OrganizationManage);

    public Task<Result<OrganizationMigrationPreview>> PreviewMigrationAsync(OrganizationMigrationPreviewRequest request) =>
        ExecuteAsync(() =>
        {
            var organizationId = ParseId(request.OrganizationNodeId);
            Permissions.Current.RequireOrganization(organizationId);
            var parentId = request.TargetParentId is null ? (Guid?)null : ParseId(request.TargetParentId);
            var ids = Descendants(organizationId, UnitOfWork.Repository<Organization>().Query().ToArray()).ToHashSet();
            var requestedEmployees = request.EmployeeIds?.ToHashSet();
            var employees = UnitOfWork.Repository<User>().Query().Where(u => ids.Contains(u.OrganizationId)).ToArray()
                .Where(u => requestedEmployees is null || requestedEmployees.Contains(u.Id.ToString())).ToArray();
            var previewId = Guid.NewGuid().ToString();
            var changes = new List<OrganizationMigrationChange>
            {
                new("Organization", organizationId.ToString(), organizationId.ToString(), parentId?.ToString(), "Move organization subtree")
            };
            changes.AddRange(employees.Select(u => new OrganizationMigrationChange("User", u.Id.ToString(),
                u.OrganizationId.ToString(), parentId?.ToString() ?? organizationId.ToString(), "Employee attribution follows organization policy")));
            var preview = new OrganizationMigrationPreview(previewId, ids.Count, employees.Length,
                UnitOfWork.Repository<ResourceDefinition>().Query().Count(r => ids.Contains(r.OrganizationId)), changes, true);
            previews.Set(previewId, new MigrationPreviewState(request, parentId, Guid.NewGuid().ToString("N")));
            return Task.FromResult(preview);
        }, Anex.Domain.Permissions.OrganizationManage);

    public Task<Result<OrganizationMigrationResult>> ExecuteMigrationAsync(ExecuteOrganizationMigrationRequest request) =>
        ExecuteAsync(async () =>
        {
            var state = previews.Get<MigrationPreviewState>(request.PreviewId)
                        ?? throw new ApplicationException(404, "preview-not-found", "The migration preview no longer exists.");
            if (state.Token != request.ConfirmationToken)
            {
                throw new ApplicationException(400, "invalid-confirmation", "The confirmation token is invalid.");
            }

            var organizationId = ParseId(state.Request.OrganizationNodeId);
            Permissions.Current.RequireOrganization(organizationId);
            var organization = await UnitOfWork.Repository<Organization>().FindAsync(organizationId)
                               ?? throw new KeyNotFoundException();
            var parents = UnitOfWork.Repository<Organization>().Query().ToDictionary(o => o.Id, o => o.ParentId);
            if (Organization.WouldCreateCycle(organizationId, state.ParentId, parents))
            {
                throw new ApplicationException(409, "organization-cycle", "The move would create an organization cycle.");
            }

            organization.Move(state.ParentId, organization.SortOrder);
            if (state.Request.EmployeeIds is not null)
            {
                foreach (var user in UnitOfWork.Repository<User>().Query()
                             .Where(u => state.Request.EmployeeIds.Contains(u.Id.ToString())).ToArray())
                {
                    user.ChangeOrganization(organizationId);
                }
            }

            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("organization.migrate", "Organization", organizationId.ToString(), Serialize(new { request.PreviewId }), organizationId: organizationId);
            return new OrganizationMigrationResult(Guid.NewGuid().ToString(), Clock.UtcNow, 1,
                state.Request.EmployeeIds?.Count ?? UnitOfWork.Repository<User>().Query().Count(u => u.OrganizationId == organizationId));
        }, Anex.Domain.Permissions.OrganizationManage);

    public Task<Result<OrganizationSyncJob>> TriggerSyncAsync(TriggerOrganizationSyncRequest request) =>
        ExecuteAsync(async () =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.OrganizationManage);
            var run = new OrganizationSyncRun(Guid.NewGuid(), request.Source ?? "HrApi", "Manual", Clock.UtcNow);
            await UnitOfWork.Repository<OrganizationSyncRun>().AddAsync(run);
            await UnitOfWork.SaveChangesAsync();
            await jobs.EnqueueOrganizationSyncAsync(run.Id);
            await AuditAsync("organization.sync", "OrganizationSyncRun", run.Id.ToString());
            return ToSyncJob(run);
        }, Anex.Domain.Permissions.OrganizationManage);

    public Task<Result<PagedResponse<OrganizationSyncJob>>> GetSyncJobsAsync(int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.OrganizationRead);
            var ids = VisibleOrganizationIdsAsync().GetAwaiter().GetResult();
            return PageAsync(UnitOfWork.Repository<OrganizationSyncRun>().Query()
                .Where(r => Permissions.Current.IsPlatformAdmin || r.OrganizationId == null || ids.Contains(r.OrganizationId.Value))
                .OrderByDescending(r => r.StartedAt).ToArray().Select(ToSyncJob).AsQueryable(), page, pageSize);
        }, Anex.Domain.Permissions.OrganizationRead);

    public Task<Result<PagedResponse<Anex.Contracts.Identity.OrganizationSyncConflict>>> GetSyncConflictsAsync(int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.OrganizationRead);
            var visibleOrganizationIds = VisibleOrganizationIdsAsync().GetAwaiter().GetResult()
                .Select(id => id.ToString()).ToArray();
            return PageAsync(UnitOfWork.Repository<SyncConflictEntity>().Query()
                .Where(c => Permissions.Current.IsPlatformAdmin || visibleOrganizationIds.Contains(c.EntityId))
                .OrderByDescending(c => c.Id).ToArray()
                .Select(c => new Anex.Contracts.Identity.OrganizationSyncConflict(c.Id.ToString(), c.EntityType, c.EntityId, c.SourceValue,
                    c.LocalValue, Enum.Parse<OrganizationConflictResolution>(c.Resolution), c.ResolvedAt)).AsQueryable(), page, pageSize);
        }, Anex.Domain.Permissions.OrganizationRead);

    public Task<Result<Anex.Contracts.Identity.OrganizationSyncConflict>> ResolveSyncConflictAsync(ResolveOrganizationConflictRequest request) =>
        ExecuteAsync(async () =>
        {
            var conflict = await UnitOfWork.Repository<SyncConflictEntity>().FindAsync(ParseId(request.ConflictId))
                          ?? throw new KeyNotFoundException();
            if (conflict.EntityType != "Organization")
            {
                throw new ApplicationException(400, "unsupported-conflict", "This conflict type cannot be resolved.");
            }

            var organization = await UnitOfWork.Repository<Organization>().FindAsync(ParseId(conflict.EntityId))
                               ?? throw new KeyNotFoundException();
            Permissions.Current.RequireOrganization(organization.Id);
            if (conflict.ResolvedAt is not null || organization.Name != conflict.LocalValue)
            {
                throw new ApplicationException(409, "stale-conflict", "The conflict has already been resolved or the organization has changed.");
            }

            if (!Enum.IsDefined(request.Resolution))
            {
                throw new ApplicationException(400, "invalid-resolution", "The conflict resolution is invalid.");
            }
            if (request.Resolution == OrganizationConflictResolution.AuthoritativeSourceWins)
            {
                organization.SetName(conflict.SourceValue ?? throw new ApplicationException(400, "invalid-conflict", "The source value is unavailable."));
            }
            if (request.Resolution != OrganizationConflictResolution.MarkForConfirmation)
            {
                conflict.Resolve(request.Resolution.ToString(), Clock.UtcNow);
                var otherPending = UnitOfWork.Repository<SyncConflictEntity>().Query().Any(item =>
                    item.Id != conflict.Id && item.EntityType == "Organization" &&
                    item.EntityId == conflict.EntityId && item.ResolvedAt == null);
                organization.MarkSyncConflict(otherPending);
            }
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("organization.conflict.resolve", "OrganizationSyncConflict", request.ConflictId,
                Serialize(new { request.Resolution }), organizationId: ParseNullableId(conflict.EntityId));
            return new Anex.Contracts.Identity.OrganizationSyncConflict(conflict.Id.ToString(), conflict.EntityType, conflict.EntityId,
                conflict.SourceValue, conflict.LocalValue, request.Resolution, conflict.ResolvedAt);
        }, Anex.Domain.Permissions.OrganizationManage);

    public Task<Result<PagedResponse<UserSummary>>> GetUsersAsync(string? search, string? organizationId,
        string? roleId, string? status, int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.UserRead);
            var ids = VisibleOrganizationIdsAsync().GetAwaiter().GetResult();
            var orgId = ParseNullableId(organizationId);
            if (orgId is { } id)
            {
                Permissions.Current.RequireOrganization(id);
            }

            IQueryable<User> query = UnitOfWork.Repository<User>().Query(u => u.Roles);
            query = query.Where(u => Permissions.Current.IsPlatformAdmin || ids.Contains(u.OrganizationId));
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.ToLowerInvariant();
                query = query.Where(u => u.DisplayName.ToLower().Contains(term) || u.Email.ToLower().Contains(term) || u.Subject.ToLower().Contains(term));
            }

            if (orgId is not null)
            {
                query = query.Where(u => u.OrganizationId == orgId);
            }

            if (roleId is not null)
            {
                query = query.Where(u => u.Roles.Any(r => r.RoleId == ParseId(roleId)));
            }

            if (status is not null && Enum.TryParse<UserStatus>(status, true, out var parsedStatus))
            {
                var enabled = parsedStatus == UserStatus.Active;
                query = query.Where(u => u.Status == (enabled ? EntityStatus.Enabled : EntityStatus.Disabled));
            }

            var users = query.OrderBy(u => u.DisplayName).ToArray();
            return PageAsync(ToUserSummaries(users).AsQueryable(), page, pageSize);
        }, Anex.Domain.Permissions.UserRead);

    public Task<Result<UserSummary>> CreateUserAsync(CreateUserRequest request) =>
        ExecuteAsync(async () =>
        {
            var organizationId = ParseId(request.OrgNodeId);
            Permissions.Current.RequireOrganization(organizationId);
            if (await UnitOfWork.Repository<Organization>().FindAsync(organizationId) is null)
            {
                throw new ApplicationException(404, "organization-not-found", "The organization was not found.");
            }

            var displayName = request.DisplayName?.Trim() ?? string.Empty;
            if (displayName.Length < 2)
            {
                throw new ApplicationException(400, "invalid-name", "A display name is required.");
            }

            var user = new User(Guid.NewGuid(), Guid.NewGuid().ToString("N"), displayName,
                request.Email ?? string.Empty, organizationId);
            if (request.Status == UserStatus.Disabled || request.Status == UserStatus.Departed)
            {
                user.Disable(Clock.UtcNow);
            }

            await UnitOfWork.Repository<User>().AddAsync(user);
            await AssignRolesAsync(user, request.RoleIds);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("user.create", "User", user.Id.ToString(), Serialize(new { user.DisplayName, user.Email }),
                organizationId: organizationId);
            return ToUserSummaries([user])[0];
        }, Anex.Domain.Permissions.UserManage);

    public Task<Result<UserDetail>> GetUserAsync(string id) =>
        ExecuteAsync(async () =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.UserRead);
            var user = await UnitOfWork.Repository<User>().FindAsync(ParseId(id)) ?? throw new KeyNotFoundException();
            Permissions.Current.RequireOrganization(user.OrganizationId);
            var workloads = UnitOfWork.Repository<WorkloadIdentity>().Query().Where(w => w.OwnerUserId == user.Id).ToArray();
            return new UserDetail(ToUserSummaries([user])[0], [], [],
                workloads.Select(w => w.Id.ToString()).ToArray());
        }, Anex.Domain.Permissions.UserRead);

    public Task<Result<UserSummary>> UpdateUserAsync(string id, UpdateUserRequest request) =>
        ExecuteAsync(async () =>
        {
            var user = UnitOfWork.Repository<User>().Query(u => u.Sessions, u => u.PersonalRoutes, u => u.PersonalSuppliers)
                .SingleOrDefault(u => u.Id == ParseId(id)) ?? throw new KeyNotFoundException();
            Permissions.Current.RequireOrganization(user.OrganizationId);
            Permissions.Current.RequireOrganization(ParseId(request.OrgNodeId));
            if (await UnitOfWork.Repository<Organization>().FindAsync(ParseId(request.OrgNodeId)) is null)
            {
                throw new ApplicationException(404, "organization-not-found", "The organization was not found.");
            }

            user.UpdateProfile(request.DisplayName, request.Email);
            user.ChangeOrganization(ParseId(request.OrgNodeId));
            await AssignRolesAsync(user, request.RoleIds);
            if ((request.Status == UserStatus.Disabled || request.Status == UserStatus.Departed) && user.Status == EntityStatus.Enabled)
            {
                user.Disable(Clock.UtcNow);
                RevokeUserApiKeys(user.Id);
            }
            else if (request.Status == UserStatus.Active && user.Status != EntityStatus.Enabled)
            {
                user.Enable(Clock.UtcNow);
            }

            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("user.update", "User", id,
                Serialize(new { user.DisplayName, user.Email, request.OrgNodeId, request.RoleIds, request.Status }),
                organizationId: user.OrganizationId);
            return ToUserSummaries([user])[0];
        }, Anex.Domain.Permissions.UserManage);

    public Task<Result<UserSummary>> SetUserStatusAsync(string id, SetUserStatusRequest request) =>
        ExecuteAsync(async () =>
        {
            var user = UnitOfWork.Repository<User>().Query(u => u.Sessions, u => u.PersonalRoutes, u => u.PersonalSuppliers)
                .SingleOrDefault(u => u.Id == ParseId(id)) ?? throw new KeyNotFoundException();
            Permissions.Current.RequireOrganization(user.OrganizationId);
            if ((request.Status is UserStatus.Disabled or UserStatus.Departed) && string.IsNullOrWhiteSpace(request.ConfirmationToken))
            {
                throw new ApplicationException(400, "confirmation-required", "Disabling an account requires a confirmation token.");
            }

            if (request.Status is UserStatus.Disabled or UserStatus.Departed)
            {
                user.Disable(Clock.UtcNow);
                RevokeUserApiKeys(user.Id);
            }
            else
            {
                user.Enable(Clock.UtcNow);
            }

            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("user.status", "User", id, Serialize(new { request.Status, request.Reason }), organizationId: user.OrganizationId);
            return ToUserSummaries([user])[0];
        }, Anex.Domain.Permissions.UserManage);

    public Task<Result<DeleteResponse>> DeleteUserAsync(string id) =>
        ExecuteAsync(async () =>
        {
            var userId = ParseId(id);
            Permissions.Current.Require(Anex.Domain.Permissions.UserManage);
            var user = UnitOfWork.Repository<User>().Query(u => u.Sessions, u => u.PersonalRoutes, u => u.PersonalSuppliers)
                .SingleOrDefault(u => u.Id == userId) ?? throw new KeyNotFoundException();
            Permissions.Current.RequireOrganization(user.OrganizationId);
            if (user.Id == Permissions.Current.SubjectId)
            {
                throw new ApplicationException(409, "cannot-delete-self", "You cannot delete your own account.");
            }

            var userRoleIds = UnitOfWork.Repository<UserRole>().Query().Where(r => r.UserId == userId)
                .Select(r => r.RoleId).ToArray();
            var roleNames = UnitOfWork.Repository<Role>().Query().Where(r => userRoleIds.Contains(r.Id))
                .Select(r => r.Name).ToArray();
            if (roleNames.Contains("PlatformAdmin", StringComparer.OrdinalIgnoreCase))
            {
                var platformRole = UnitOfWork.Repository<Role>().Query()
                    .SingleOrDefault(r => r.Name == "PlatformAdmin");
                if (platformRole is not null)
                {
                    var otherAdminIds = UnitOfWork.Repository<UserRole>().Query()
                        .Where(r => r.RoleId == platformRole.Id && r.UserId != userId)
                        .Select(r => r.UserId).ToArray();
                    var activeOtherAdmins = UnitOfWork.Repository<User>().Query()
                        .Count(u => otherAdminIds.Contains(u.Id) && u.Status == EntityStatus.Enabled);
                    if (activeOtherAdmins == 0)
                    {
                        throw new ApplicationException(409, "last-platform-admin",
                            "At least one active platform administrator is required.");
                    }
                }
            }

            if (UnitOfWork.Repository<WorkloadIdentity>().Query().Any(w => w.OwnerUserId == userId))
            {
                throw new ApplicationException(409, "user-owns-workloads",
                    "Reassign or delete owned workload identities first.");
            }

            foreach (var apiKey in UnitOfWork.Repository<ApiKey>().Query().Where(k => k.OwnerUserId == userId).ToArray())
            {
                UnitOfWork.Repository<ApiKey>().Remove(apiKey);
            }

            foreach (var scope in UnitOfWork.Repository<DataScope>().Query().Where(s => s.SubjectId == userId).ToArray())
            {
                UnitOfWork.Repository<DataScope>().Remove(scope);
            }

            foreach (var grant in UnitOfWork.Repository<ModelGrant>().Query().Where(g => g.UserId == userId).ToArray())
            {
                UnitOfWork.Repository<ModelGrant>().Remove(grant);
            }

            UnitOfWork.Repository<User>().Remove(user);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("user.delete", "User", id, Serialize(new { user.DisplayName, user.Email }),
                organizationId: user.OrganizationId);
            return new DeleteResponse(id, true);
        }, Anex.Domain.Permissions.UserManage);

    public Task<Result<RolePermissionMatrix>> GetPermissionMatrixAsync() =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.PermissionRead);
            var roles = UnitOfWork.Repository<Role>().Query(r => r.Permissions).OrderBy(r => r.Name).ToArray();
            return Task.FromResult(new RolePermissionMatrix(roles.Select(r => new RoleSummary(r.Id.ToString(), r.Name,
                r.Description, r.IsSystem, r.Permissions.Select(p => p.Permission).ToArray())).ToArray(),
                Anex.Domain.Permissions.All.Distinct().Select(p => new PermissionDefinition(p, p, p.Split(':')[0],
                    "Backend-enforced permission", ["metadata"])).ToArray()));
        }, Anex.Domain.Permissions.PermissionRead);

    public Task<Result<RoleSummary>> CreateRoleAsync(CreateRoleRequest request) =>
        ExecuteAsync(async () =>
        {
            if (string.IsNullOrWhiteSpace(request.Name))
            {
                throw new ApplicationException(400, "role-name-required", "The role name is required.");
            }

            var roleName = request.Name.Trim();
            if (request.Permissions.Any(permission => !Anex.Domain.Permissions.All.Contains(permission)))
            {
                throw new ApplicationException(400, "invalid-permission", "The role contains an unknown permission.");
            }

            if (!Permissions.Current.IsPlatformAdmin && roleName.Equals("PlatformAdmin", StringComparison.OrdinalIgnoreCase))
            {
                throw new ApplicationException(403, "platform-admin-reserved", "Only platform administrators can create the PlatformAdmin role.");
            }

            EnsureDelegablePermissions(request.Permissions, false);
            var role = new Role(Guid.NewGuid(), roleName, request.Description ?? string.Empty, false);
            foreach (var permission in request.Permissions.Distinct())
            {
                role.Permissions.Add(new RolePermission { RoleId = role.Id, Permission = permission });
            }

            await UnitOfWork.Repository<Role>().AddAsync(role);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("role.create", "Role", role.Id.ToString(), Serialize(new { request.Name, request.Permissions }));
            return new RoleSummary(role.Id.ToString(), role.Name, role.Description, false, request.Permissions);
        }, Anex.Domain.Permissions.PermissionManage);

    public Task<Result<RoleSummary>> UpdateRoleAsync(string id, UpdateRoleRequest request) =>
        ExecuteAsync(async () =>
        {
            var role = UnitOfWork.Repository<Role>().Query(r => r.Permissions)
                .SingleOrDefault(r => r.Id == ParseId(id)) ?? throw new KeyNotFoundException();
            if (role.IsSystem)
            {
                throw new ApplicationException(409, "system-role", "Built-in roles cannot be modified.");
            }
            if (string.IsNullOrWhiteSpace(request.Name))
            {
                throw new ApplicationException(400, "role-name-required", "The role name is required.");
            }
            var roleName = request.Name.Trim();
            if (!Permissions.Current.IsPlatformAdmin && roleName.Equals("PlatformAdmin", StringComparison.OrdinalIgnoreCase))
            {
                throw new ApplicationException(403, "platform-admin-reserved", "Only platform administrators can use the PlatformAdmin role name.");
            }

            if (request.Permissions.Any(permission => !Anex.Domain.Permissions.All.Contains(permission)))
            {
                throw new ApplicationException(400, "invalid-permission", "The role contains an unknown permission.");
            }

            EnsureDelegablePermissions(request.Permissions, false);
            role.Update(roleName, request.Description ?? string.Empty);
            role.Permissions.Clear();
            foreach (var permission in request.Permissions.Distinct())
            {
                role.Permissions.Add(new RolePermission { RoleId = role.Id, Permission = permission });
            }

            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("role.update", "Role", id, Serialize(new { request.Name, request.Description, request.Permissions }));
            return new RoleSummary(role.Id.ToString(), role.Name, role.Description, false, request.Permissions);
        }, Anex.Domain.Permissions.PermissionManage);

    public Task<Result<PermissionSetResponse>> GetMyPermissionsAsync() =>
        ExecuteAsync(() =>
        {
            var context = Permissions.Current;
            var roles = UnitOfWork.Repository<UserRole>().Query().Where(r => r.UserId == context.SubjectId)
                .Select(r => r.Role!.Name).ToArray();
            var organizationIds = OrganizationHierarchy.GetSelfAndAncestorIds(UnitOfWork, context.OrganizationId);
            var roleIds = UnitOfWork.Repository<UserRole>().Query().Where(r => r.UserId == context.SubjectId)
                .Select(r => r.RoleId).ToArray();
            var models = UnitOfWork.Repository<ModelGrant>().Query().Where(g => g.Enabled &&
                (g.UserId == context.SubjectId ||
                 (g.OrganizationId != null && organizationIds.Contains(g.OrganizationId.Value)) ||
                 (g.RoleId != null && roleIds.Contains(g.RoleId.Value)) || context.IsPlatformAdmin))
                .Select(g => g.ModelId.ToString()).ToArray();
            return Task.FromResult(new PermissionSetResponse(context.SubjectId.ToString(), context.OrganizationId?.ToString() ?? string.Empty,
                roles, context.Permissions.ToArray(), [], models));
        });

    public Task<Result<ModelAccessGrant>> GrantModelAccessAsync(CreateModelAccessGrantRequest request) =>
        ExecuteAsync(async () =>
        {
            var modelId = ParseId(request.ModelId);
            if (request.OrgNodeId is { } orgId)
            {
                Permissions.Current.RequireOrganization(ParseId(orgId));
            }

            var grant = new ModelGrant
            {
                ModelId = modelId,
                OrganizationId = ParseNullableId(request.OrgNodeId),
                RoleId = request.SubjectType.Equals("role", StringComparison.OrdinalIgnoreCase) ? ParseId(request.SubjectId) : null,
                UserId = request.SubjectType.Equals("user", StringComparison.OrdinalIgnoreCase) ? ParseId(request.SubjectId) : null
            };
            UnitOfWork.Repository<ModelGrant>().AddAsync(grant).GetAwaiter().GetResult();
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("model.grant", "Model", request.ModelId, Serialize(request), organizationId: grant.OrganizationId);
            return new ModelAccessGrant(request.ModelId, request.SubjectType, request.SubjectId, request.OrgNodeId, request.ExpiresAt);
        }, Anex.Domain.Permissions.PermissionManage);

    public Task<Result<NetworkAccessRule>> CreateNetworkRuleAsync(CreateNetworkAccessRuleRequest request) =>
        ExecuteAsync(async () =>
        {
            var allow = request.Effect.Equals("allow", StringComparison.OrdinalIgnoreCase);
            var organizationIds = request.OrgNodeIds.Select(ParseId).ToArray();
            foreach (var organizationId in organizationIds)
            {
                Permissions.Current.RequireOrganization(organizationId);
            }

            var roleIds = request.RoleIds.Select(ParseId).ToArray();
            var roles = UnitOfWork.Repository<Role>().Query(r => r.Permissions).Where(r => roleIds.Contains(r.Id)).ToArray();
            if (roles.Length != roleIds.Length)
            {
                throw new ApplicationException(404, "role-not-found", "A requested network-policy role does not exist.");
            }

            foreach (var role in roles)
            {
                if (!Permissions.Current.IsPlatformAdmin &&
                    (role.Name.Equals("PlatformAdmin", StringComparison.OrdinalIgnoreCase) ||
                     role.Permissions.Any(permission => permission.Permission == Anex.Domain.Permissions.PlatformAdmin)))
                {
                    throw new ApplicationException(403, "platform-admin-reserved", "Only platform administrators can target the PlatformAdmin role.");
                }

                EnsureDelegablePermissions(role.Permissions.Select(permission => permission.Permission), false);
            }

            if (organizationIds.Length == 0 && !Permissions.Current.IsPlatformAdmin)
            {
                throw new ApplicationException(403, "global-network-policy", "Non-platform network policies must target at least one authorized organization.");
            }

            var policy = new NetworkPolicy
            {
                Name = request.Name,
                AllowedCidrsJson = allow ? Serialize(request.CidrRanges) : null,
                DeniedCidrsJson = allow ? null : Serialize(request.CidrRanges),
                OrgNodeIdsJson = Serialize(organizationIds),
                RoleIdsJson = Serialize(roleIds),
                AllowPrivateNetworks = allow
            };
            await UnitOfWork.Repository<NetworkPolicy>().AddAsync(policy);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("network-rule.create", "NetworkPolicy", policy.Id.ToString(), Serialize(request));
            return new NetworkAccessRule(policy.Id.ToString(), policy.Name, request.Effect, request.CidrRanges,
                request.OrgNodeIds, request.RoleIds, DtoMapping.ToContract(policy.Status));
        }, Anex.Domain.Permissions.PermissionManage);

    public Task<Result<string>> ExportUsersAsync(string? search, string? organizationId) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.UserRead);
            var ids = VisibleOrganizationIdsAsync().GetAwaiter().GetResult();
            var orgId = ParseNullableId(organizationId);
            var users = UnitOfWork.Repository<User>().Query(u => u.Roles)
                .Where(u => (Permissions.Current.IsPlatformAdmin || ids.Contains(u.OrganizationId)) && (orgId == null || u.OrganizationId == orgId))
                .ToArray();
            var csv = new StringBuilder("id,displayName,email,orgNodeId,roles,status,lastLoginAt\n");
            foreach (var user in users)
            {
                csv.AppendLine(string.Join(",", Csv(user.Id.ToString()), Csv(user.DisplayName), Csv(user.Email),
                    Csv(user.OrganizationId.ToString()), Csv(string.Join(';', user.Roles.Select(r => r.Role?.Name ?? string.Empty))),
                    Csv(user.Status.ToString()), Csv(user.LastLoginAt?.ToString("O") ?? string.Empty)));
            }

            return Task.FromResult(csv.ToString());
        }, Anex.Domain.Permissions.UserRead);

    public Task<Result<string>> ExportPermissionsAsync() =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.PermissionRead);
            var csv = new StringBuilder("role,permission\n");
            foreach (var role in UnitOfWork.Repository<Role>().Query(r => r.Permissions).ToArray())
            {
                foreach (var permission in role.Permissions)
                {
                    csv.AppendLine(Csv(role.Name) + "," + Csv(permission.Permission));
                }
            }

            return Task.FromResult(csv.ToString());
        }, Anex.Domain.Permissions.PermissionRead);

    private async Task<HashSet<Guid>> VisibleOrganizationIdsAsync()
    {
        if (Permissions.Current.IsPlatformAdmin)
        {
            return UnitOfWork.Repository<Organization>().Query().Select(o => o.Id).ToHashSet();
        }

        var all = UnitOfWork.Repository<Organization>().Query().ToArray();
        var roots = Permissions.Current.OrganizationScope.ToArray();
        return DescendantsMany(roots, all);
    }

    private async Task<OrganizationNodeResponse> ToNodeAsync(Organization organization)
    {
        await Task.CompletedTask;
        return ToNode(organization);
    }

    private static OrganizationNodeResponse ToNode(Organization organization) =>
        new(organization.Id.ToString(), organization.ParentId?.ToString(), organization.Name, organization.Code,
            organization.ManagerEmployeeId?.ToString(), organization.SortOrder, DtoMapping.ToContract(organization.Status), 0, 0, null);

    private static HashSet<Guid> Descendants(Guid root, Organization[] organizations)
    {
        var result = new HashSet<Guid> { root };
        var changed = true;
        while (changed)
        {
            changed = false;
            foreach (var organization in organizations.Where(o => o.ParentId is { } parent && result.Contains(parent)))
            {
                changed |= result.Add(organization.Id);
            }
        }

        return result;
    }

    private static HashSet<Guid> DescendantsMany(IEnumerable<Guid> roots, Organization[] organizations)
    {
        var result = new HashSet<Guid>();
        foreach (var root in roots)
        {
            result.UnionWith(Descendants(root, organizations));
        }

        return result;
    }

    private void RevokeUserApiKeys(Guid userId)
    {
        foreach (var apiKey in UnitOfWork.Repository<ApiKey>().Query()
                     .Where(key => key.OwnerUserId == userId && key.Status == EntityStatus.Enabled)
                     .ToArray())
        {
            apiKey.Revoke(Clock.UtcNow, "owner-disabled");
        }
    }

    private UserSummary[] ToUserSummaries(IReadOnlyCollection<User> users)
    {
        if (users.Count == 0)
        {
            return [];
        }

        var userIds = users.Select(user => user.Id).ToArray();
        var assignments = UnitOfWork.Repository<UserRole>().Query()
            .Where(role => userIds.Contains(role.UserId)).ToArray();
        var roleIds = assignments.Select(role => role.RoleId).Distinct().ToArray();
        var roleNamesById = new Dictionary<Guid, string>();
        if (roleIds.Length > 0)
        {
            foreach (var role in UnitOfWork.Repository<Role>().Query().Where(role => roleIds.Contains(role.Id)).ToArray())
            {
                roleNamesById[role.Id] = role.Name;
            }
        }

        return users.Select(user =>
        {
            var userAssignments = assignments.Where(role => role.UserId == user.Id).ToArray();
            var roles = userAssignments
                .Select(role => roleNamesById.GetValueOrDefault(role.RoleId))
                .Where(roleName => !string.IsNullOrWhiteSpace(roleName))
                .Select(roleName => roleName!)
                .ToArray();
            var roleIdsForUser = userAssignments.Select(role => role.RoleId.ToString()).ToArray();
            return new UserSummary(user.Id.ToString(), null, user.DisplayName, user.Email,
                user.OrganizationId.ToString(), roles,
                user.Status == EntityStatus.Enabled ? UserStatus.Active : UserStatus.Disabled,
                user.LastLoginAt, roleIdsForUser);
        }).ToArray();
    }

    private async Task AssignRolesAsync(User user, IReadOnlyCollection<string> roleIds)
    {
        var parsedRoleIds = roleIds.Distinct().Select(ParseId).ToArray();
        var roles = UnitOfWork.Repository<Role>().Query(r => r.Permissions).Where(r => parsedRoleIds.Contains(r.Id)).ToArray();
        if (roles.Length != parsedRoleIds.Length)
        {
            throw new ApplicationException(404, "role-not-found", "A requested role does not exist.");
        }

        foreach (var role in roles)
        {
            if (!Permissions.Current.IsPlatformAdmin &&
                (role.Name.Equals("PlatformAdmin", StringComparison.OrdinalIgnoreCase) ||
                 role.Permissions.Any(permission => permission.Permission == Anex.Domain.Permissions.PlatformAdmin)))
            {
                throw new ApplicationException(403, "platform-admin-reserved", "Only platform administrators can assign the PlatformAdmin role.");
            }

            EnsureDelegablePermissions(role.Permissions.Select(permission => permission.Permission), user.Id == Permissions.Current.SubjectId);
        }

        var existing = UnitOfWork.Repository<UserRole>().Query().Where(r => r.UserId == user.Id).ToArray();
        foreach (var role in existing)
        {
            UnitOfWork.Repository<UserRole>().Remove(role);
        }

        foreach (var role in roles)
        {
            UnitOfWork.Repository<UserRole>().AddAsync(new UserRole { UserId = user.Id, RoleId = role.Id }).GetAwaiter().GetResult();
        }
    }

    private void EnsureDelegablePermissions(IEnumerable<string> permissions, bool selfAssignment)
    {
        var current = Permissions.Current;
        var requested = permissions.Distinct().ToArray();
        if (!current.IsPlatformAdmin && requested.Any(permission => !current.Has(permission)))
        {
            throw new ApplicationException(403, selfAssignment ? "self-escalation" : "permission-delegation",
                selfAssignment ? "A role cannot grant permissions the caller does not already possess." : "A role can only delegate permissions the caller already possesses.");
        }

        if (!current.IsPlatformAdmin && requested.Contains(Anex.Domain.Permissions.PlatformAdmin))
        {
            throw new ApplicationException(403, "platform-admin-reserved", "Only platform administrators can grant platform administration.");
        }
    }

    private static Guid? ParseNullableId(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : Guid.TryParse(value, out var id) ? id : throw new ApplicationException(400, "invalid-id", "The identifier is invalid.");

    private static OrganizationSyncJob ToSyncJob(OrganizationSyncRun run) =>
        new(run.Id.ToString(), run.Source, run.TriggerType, run.Status switch
        {
            "Running" => OrganizationSyncStatus.Running,
            "Failed" => OrganizationSyncStatus.Failed,
            "CompletedWithErrors" => OrganizationSyncStatus.PartiallySucceeded,
            _ => OrganizationSyncStatus.Succeeded
        }, run.StartedAt, run.CompletedAt, run.CreatedCount, run.UpdatedCount, run.DisabledCount, run.ConflictCount, run.ErrorSummary);

    private static string Csv(string value) => Anex.Application.Common.CsvEncoder.Encode(value);

    private sealed record MigrationPreviewState(OrganizationMigrationPreviewRequest Request, Guid? ParentId, string Token);
}

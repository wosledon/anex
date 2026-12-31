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
// Modified to separate reviewed employee transfers from organization subtree moves (2026-12-31).

using Anex.Application.Common;
using Anex.Contracts.Identity;
using Anex.Core.Primitives;
using Anex.Domain.Iam;
using Anex.Domain.Resources;
using ApplicationException = Anex.Application.Common.ApplicationException;
using EntityStatus = Anex.Domain.EntityStatus;
using IamPermissions = Anex.Domain.Permissions;

namespace Anex.Application.Iam;

public sealed partial class IdentityService
{
    private static readonly TimeSpan MigrationPreviewLifetime = TimeSpan.FromMinutes(10);

    public Task<Result<OrganizationMigrationPreview>> PreviewMigrationAsync(OrganizationMigrationPreviewRequest request) =>
        ExecuteAsync(async () =>
        {
            var actor = Permissions.Current.SubjectId;
            if (actor == Guid.Empty)
            {
                throw new UnauthorizedAccessException();
            }

            var plan = await LoadMigrationPlanAsync(request);
            var previewId = Guid.NewGuid().ToString();
            var token = Guid.NewGuid().ToString("N");
            var expiresAt = Clock.UtcNow.Add(MigrationPreviewLifetime);
            var changes = plan.MoveEmployees
                ? plan.Employees.Select(user => new OrganizationMigrationChange("User", user.Id.ToString(),
                    plan.Source.Id.ToString(), plan.Target.Id.ToString(), "Change direct organization")).ToArray()
                : [new OrganizationMigrationChange("Organization", plan.Source.Id.ToString(), plan.Source.ParentId?.ToString(),
                    plan.Target.Id.ToString(), "Change parent organization")];
            var state = new MigrationPreviewState(actor, token, expiresAt,
                request with { EmployeeIds = request.EmployeeIds?.ToArray() }, plan.Snapshot());
            previews.Set(previewId, state, expiresAt);
            return new OrganizationMigrationPreview(previewId, plan.AffectedOrganizationCount, plan.Employees.Length,
                plan.ResourceCount, changes, true, token, expiresAt, plan.Sessions.Length, plan.Source.Name, plan.Target.Name);
        }, IamPermissions.OrganizationManage);

    public Task<Result<OrganizationMigrationResult>> ExecuteMigrationAsync(ExecuteOrganizationMigrationRequest request) =>
        ExecuteAsync<OrganizationMigrationResult>(async () =>
        {
            var actor = Permissions.Current.SubjectId;
            var state = previews.Take<MigrationPreviewState>(request.PreviewId, preview =>
                preview.ActorId == actor && preview.Token == request.ConfirmationToken);
            if (state is null || state.ExpiresAt <= Clock.UtcNow)
            {
                throw new ApplicationException(400, "invalid-confirmation", "The migration preview is invalid or expired. Review the migration again.");
            }

            OrganizationMigrationResult? applied = null;
            var transaction = await UnitOfWork.InTransactionAsync(async () =>
            {
                var plan = await LoadMigrationPlanAsync(state.Request);
                if (plan.Snapshot() != state.Snapshot)
                {
                    throw new ApplicationException(409, "stale-preview", "The migration impact has changed. Review the migration again.");
                }

                if (plan.MoveEmployees)
                {
                    foreach (var employee in plan.Employees)
                    {
                        employee.ChangeOrganization(plan.Target.Id);
                    }
                }
                else
                {
                    plan.Source.Move(plan.Target.Id, state.Request.SortOrder ?? plan.Source.SortOrder);
                }

                foreach (var session in plan.Sessions)
                {
                    session.Revoke(Clock.UtcNow, "organization-changed");
                }

                await AuditAsync("organization.migrate", plan.MoveEmployees ? "User" : "Organization", plan.Source.Id.ToString(),
                    Serialize(new
                    {
                        PreviewId = request.PreviewId,
                        SourceOrganizationId = plan.Source.Id,
                        TargetOrganizationId = plan.Target.Id,
                        EmployeeIds = plan.Employees.Select(employee => employee.Id),
                        plan.AffectedOrganizationCount,
                        RevokedSessionCount = plan.Sessions.Length
                    }), organizationId: plan.Source.Id);
                applied = new OrganizationMigrationResult(Guid.NewGuid().ToString(), Clock.UtcNow,
                    plan.AffectedOrganizationCount, plan.Employees.Length);
                return Result.Success();
            });
            if (transaction.IsFailure)
            {
                throw new ApplicationException(409, "migration-conflict", "The migration conflicted with another change. Review it again.");
            }

            return applied!;
        }, IamPermissions.OrganizationManage);

    private async Task<MigrationPlan> LoadMigrationPlanAsync(OrganizationMigrationPreviewRequest request)
    {
        var moveEmployees = request.TargetOrganizationId is not null;
        var selectedIds = request.EmployeeIds;
        var selectedCount = selectedIds?.Count ?? 0;
        if ((request.TargetParentId is null) == (request.TargetOrganizationId is null) || request.SortOrder < 0 ||
            (moveEmployees && (selectedCount == 0 || request.SortOrder is not null)) ||
            (!moveEmployees && selectedIds is not null))
        {
            throw new ApplicationException(400, "invalid-migration", "Choose either an organization subtree or employees and one destination.");
        }

        var sourceId = ParseId(request.OrganizationNodeId);
        var targetId = ParseId((moveEmployees ? request.TargetOrganizationId : request.TargetParentId)!);
        Permissions.Current.RequireOrganization(sourceId);
        Permissions.Current.RequireOrganization(targetId);
        var organizations = UnitOfWork.Repository<Organization>();
        var source = await organizations.FindAsync(sourceId) ?? throw new KeyNotFoundException();
        var target = await organizations.FindAsync(targetId) ?? throw new KeyNotFoundException();
        if (sourceId == targetId)
        {
            throw new ApplicationException(400, "invalid-migration", "Choose a different destination organization.");
        }

        if (target.Status != EntityStatus.Enabled)
        {
            throw new ApplicationException(409, "inactive-migration-target", "The destination organization is disabled.");
        }

        var users = UnitOfWork.Repository<User>().Query(user => user.Sessions);
        IQueryable<User> affectedUsers;
        int affectedOrganizationCount;
        int resourceCount = 0;
        if (moveEmployees)
        {
            Permissions.Current.Require(IamPermissions.UserManage);
            var employeeIds = selectedIds!.Select(ParseId).ToHashSet();
            if (employeeIds.Count != selectedCount)
            {
                throw new ApplicationException(400, "invalid-migration", "Each employee can only be selected once.");
            }

            affectedUsers = users.Where(user => employeeIds.Contains(user.Id));
            affectedOrganizationCount = 2;
        }
        else
        {
            var all = organizations.Query().ToArray();
            if (source.ParentId is null || source.ParentId == targetId || Organization.WouldCreateCycle(sourceId, targetId,
                    all.ToDictionary(node => node.Id, node => node.ParentId)))
            {
                throw new ApplicationException(409, "invalid-migration-parent", "Choose a different parent outside this organization subtree.");
            }

            var subtree = Descendants(sourceId, all);
            foreach (var id in subtree)
            {
                Permissions.Current.RequireOrganization(id);
            }

            affectedUsers = users.Where(user => subtree.Contains(user.OrganizationId));
            affectedOrganizationCount = subtree.Count;
            resourceCount = UnitOfWork.Repository<ResourceDefinition>().Query().Count(resource => subtree.Contains(resource.OrganizationId));
        }

        var employees = affectedUsers.OrderBy(user => user.Id).ToArray();
        if (moveEmployees && (employees.Length != selectedCount || employees.Any(user => user.OrganizationId != sourceId)))
        {
            throw new ApplicationException(409, "migration-members-changed", "The selected employees no longer belong to the source organization.");
        }

        var sessions = employees.SelectMany(user => user.Sessions).Where(session => session.IsActive(Clock.UtcNow))
            .OrderBy(session => session.Id).ToArray();
        return new MigrationPlan(source, target, moveEmployees, affectedOrganizationCount, employees, resourceCount, sessions);
    }

    private sealed record MigrationPreviewState(Guid ActorId, string Token, DateTimeOffset ExpiresAt,
        OrganizationMigrationPreviewRequest Request, string Snapshot);

    private sealed record MigrationPlan(Organization Source, Organization Target, bool MoveEmployees,
        int AffectedOrganizationCount, User[] Employees, int ResourceCount, Session[] Sessions)
    {
        public string Snapshot() => Serialize(new
        {
            Source = new { Source.Id, Source.ParentId, Source.Status, Source.UpdatedAt },
            Target = new { Target.Id, Target.ParentId, Target.Status, Target.UpdatedAt },
            Employees = Employees.Select(user => new { user.Id, user.OrganizationId, user.Status, user.UpdatedAt }),
            SessionIds = Sessions.Select(session => session.Id),
            AffectedOrganizationCount,
            ResourceCount
        });
    }
}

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
using Anex.Domain;
using Anex.Domain.Catalog;
using Anex.Domain.Iam;

namespace Anex.Application.Catalog;

internal static class ModelAccess
{
    public static IQueryable<ModelDefinition> ForSubject(IUnitOfWork unitOfWork, PermissionContext context, Guid? organizationId)
    {
        var models = unitOfWork.Repository<ModelDefinition>().Query();
        if (context.IsPlatformAdmin)
        {
            return models;
        }

        var organizationIds = OrganizationHierarchy.GetSelfAndAncestorIds(unitOfWork, organizationId);
        var roleIds = unitOfWork.Repository<UserRole>().Query().Where(r => r.UserId == context.SubjectId)
            .Select(r => r.RoleId).ToArray();
        var grants = unitOfWork.Repository<ModelGrant>().Query().Where(g => g.Enabled &&
            (g.UserId == context.SubjectId ||
             (g.OrganizationId != null && organizationIds.Contains(g.OrganizationId.Value)) ||
             (g.RoleId != null && roleIds.Contains(g.RoleId.Value)))).ToArray();
        if (grants.Length == 0)
        {
            return models;
        }

        var grantedIds = grants.Select(g => g.ModelId).ToArray();
        return models.Where(m => grantedIds.Contains(m.Id));
    }
}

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

using Anex.Domain.Iam;

namespace Anex.Application.Common;

public static class OrganizationHierarchy
{
    public static Guid[] GetSelfAndAncestorIds(IUnitOfWork unitOfWork, Guid? organizationId)
    {
        if (organizationId is not { } current)
        {
            return [];
        }

        var ids = new List<Guid>();
        var visited = new HashSet<Guid>();
        while (visited.Add(current))
        {
            ids.Add(current);
            current = unitOfWork.Repository<Organization>().Query()
                .Where(organization => organization.Id == current)
                .Select(organization => organization.ParentId)
                .FirstOrDefault() ?? Guid.Empty;
            if (current == Guid.Empty)
            {
                break;
            }
        }

        return ids.ToArray();
    }
}

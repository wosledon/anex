// Copyright 2026 Anex contributors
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
// Modified to resolve current organization names independently of optional sync history (2026-12-31).

import { useMemo } from 'react'
import { useApiQuery } from '../shared/api/hooks'
import { queryKeys } from '../shared/api/queryKeys'
import type { OrganizationView, QueryPage, UserView } from '../shared/api/view-models'

export function useOrganizations() {
  return useApiQuery<QueryPage<OrganizationView>>(
    queryKeys.admin('organizations', 'directory'), '/api/v1/admin/organizations?pageSize=500',
  )
}

export function useOrganizationDirectory(includeUsers = true) {
  const organizationsQuery = useOrganizations()
  const usersQuery = useApiQuery<QueryPage<UserView>>(
    queryKeys.admin('users'), '/api/v1/admin/users?pageSize=500', { enabled: includeUsers },
  )
  const organizations = useMemo(() => organizationsQuery.data?.items ?? [], [organizationsQuery.data])
  const organizationNames = useMemo(() => new Map(organizations.map((item) => [item.id, item.name])), [organizations])
  const users = useMemo(() => (usersQuery.data?.items ?? []).map((user) => {
    const organization = user.organizationId ? organizationNames.get(user.organizationId) : undefined
    return organization ? { ...user, organization } : user
  }), [organizationNames, usersQuery.data])
  return { organizationsQuery, usersQuery, organizations, organizationNames, users }
}

type DirectorySync = {
  syncHistory: {
    id: string
    startedAt: string
    trigger: string
    status: string
    added: number
    updated: number
    conflicts: number
  }[]
}

export function useDirectorySync() {
  return useApiQuery<DirectorySync>(queryKeys.admin('organizations', 'sync'), '/api/v1/admin/organizations/sync-jobs')
}

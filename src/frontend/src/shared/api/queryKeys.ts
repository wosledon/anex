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
// Modified to distinguish resource-wide invalidation from a concrete query scope (2026-12-31).
// Modified to refresh session lists and overview after device changes (2026-12-31).

export const queryKeys = {
  all: ['anex'] as const,
  admin: (resource: string, scope = 'all') => ['anex', 'admin', resource, scope] as const,
  adminResource: (resource: string) => ['anex', 'admin', resource] as const,
  employee: (resource: string, scope = 'self') => ['anex', 'employee', resource, scope] as const,
  employeeResource: (resource: string) => ['anex', 'employee', resource] as const,
  session: ['anex', 'session'] as const,
}

export const sessionQueryKeys = [
  queryKeys.session,
  queryKeys.adminResource('devices'),
  queryKeys.employeeResource('devices'),
  queryKeys.employee('overview'),
]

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

// Modified to centralize workspace destinations and safe return paths (2026-12-30).
// Modified to distinguish read-only session access from device revocation (2026-12-31).

export type Role =
  'platform-admin' | 'org-admin' | 'node-admin' | 'security-auditor' | 'employee' | 'developer' | 'read-only'

export type Permission =
  | 'admin:access'
  | 'overview:read'
  | 'calls:read'
  | 'suppliers:manage'
  | 'suppliers:read'
  | 'models:manage'
  | 'routing:manage'
  | 'routing:read'
  | 'organizations:manage'
  | 'users:manage'
  | 'permissions:manage'
  | 'devices:manage'
  | 'devices:revoke'
  | 'assets:manage'
  | 'resources:manage'
  | 'costs:read'
  | 'budgets:manage'
  | 'quotas:manage'
  | 'security:read'
  | 'security:manage'
  | 'alerts:manage'
  | 'audit:read'
  | 'developer:access'
  | 'settings:manage'
  | 'releases:manage'
  | 'diagnostics:read'
  | 'employee:access'
  | 'workspace:read'
  | 'models:read'
  | 'personal-routes:write'
  | 'personal-suppliers:write'
  | 'usage:read-self'
  | 'approvals:read-self'
  | 'quotas:read-self'
  | 'devices:manage-self'
  | 'help:read'

export type SessionUser = {
  id: string
  name: string
  email: string
  organization: string
  roles: Role[]
  permissions: Permission[]
  scopes: string[]
}

const adminPermissions: Permission[] = [
  'admin:access',
  'overview:read',
  'calls:read',
  'suppliers:manage',
  'models:manage',
  'routing:manage',
  'organizations:manage',
  'users:manage',
  'permissions:manage',
  'devices:manage',
  'devices:revoke',
  'assets:manage',
  'resources:manage',
  'costs:read',
  'budgets:manage',
  'quotas:manage',
  'security:read',
  'security:manage',
  'alerts:manage',
  'audit:read',
  'developer:access',
  'settings:manage',
  'releases:manage',
  'diagnostics:read',
]

const employeePermissions: Permission[] = [
  'employee:access',
  'workspace:read',
  'models:read',
  'personal-routes:write',
  'personal-suppliers:write',
  'usage:read-self',
  'approvals:read-self',
  'quotas:read-self',
  'devices:manage-self',
  'help:read',
]

export const rolePermissions: Record<Role, Permission[]> = {
  'platform-admin': adminPermissions,
  'org-admin': [
    'admin:access',
    'overview:read',
    'calls:read',
    'suppliers:read',
    'routing:read',
    'organizations:manage',
    'users:manage',
    'devices:manage',
    'assets:manage',
    'resources:manage',
    'costs:read',
    'budgets:manage',
    'quotas:manage',
    'security:read',
    'alerts:manage',
    'audit:read',
    'developer:access',
    'diagnostics:read',
  ],
  'node-admin': [
    'admin:access',
    'overview:read',
    'calls:read',
    'organizations:manage',
    'users:manage',
    'devices:manage',
    'devices:revoke',
    'costs:read',
    'quotas:manage',
    'alerts:manage',
    'developer:access',
  ],
  'security-auditor': [
    'admin:access',
    'overview:read',
    'calls:read',
    'devices:manage',
    'security:read',
    'security:manage',
    'alerts:manage',
    'audit:read',
    'diagnostics:read',
  ],
  employee: employeePermissions,
  developer: ['admin:access', 'developer:access', 'costs:read', 'quotas:manage'],
  'read-only': [
    'admin:access',
    'overview:read',
    'calls:read',
    'suppliers:read',
    'routing:read',
    'costs:read',
    'security:read',
    'audit:read',
    'developer:access',
    'diagnostics:read',
  ],
}

export function permissionsForRoles(roles: Role[]): Permission[] {
  return [...new Set(roles.flatMap((role) => rolePermissions[role] ?? []))]
}

export function can(user: Pick<SessionUser, 'permissions'> | null, permission: Permission) {
  return Boolean(user?.permissions.includes(permission))
}

export function canAny(user: Pick<SessionUser, 'permissions'> | null, permissions: Permission[]) {
  return permissions.some((permission) => can(user, permission))
}

export function defaultRouteForUser(user: Pick<SessionUser, 'permissions'> | null) {
  if (!user) return '/login'
  return can(user, 'admin:access') ? '/admin' : '/employee'
}

export function safeReturnPath(value: unknown) {
  if (
    typeof value !== 'string' ||
    !value.startsWith('/') ||
    value.startsWith('//') ||
    value.includes('\\') ||
    value.startsWith('/login') ||
    value.startsWith('/auth/callback')
  ) {
    return null
  }
  return value
}

export function canAccessRoute(user: Pick<SessionUser, 'permissions'> | null, path: string | null | undefined) {
  const safe = safeReturnPath(path)
  if (!user || !safe) return false
  if (safe === '/auth/device' || safe.startsWith('/auth/device?')) return true
  if (safe === '/admin' || safe.startsWith('/admin/') || safe.startsWith('/admin?')) return can(user, 'admin:access')
  if (safe === '/employee' || safe.startsWith('/employee/') || safe.startsWith('/employee?')) {
    return can(user, 'employee:access')
  }
  return false
}

export function rolesFromBackend(names: string[]): Role[] {
  const roles = names.map((name) => name.toLowerCase().replaceAll(/[^a-z]/g, ''))
  const mapped: Role[] = []
  if (roles.some((role) => role.includes('platformadmin'))) mapped.push('platform-admin')
  if (roles.some((role) => role.includes('organizationadmin') || role.includes('orgadmin'))) mapped.push('org-admin')
  if (roles.some((role) => role.includes('nodeadmin'))) mapped.push('node-admin')
  if (roles.some((role) => role.includes('security'))) mapped.push('security-auditor')
  if (roles.some((role) => role.includes('developer') || role.includes('workload'))) mapped.push('developer')
  if (
    roles.some((role) => role.includes('readonly') || role.includes('auditor')) &&
    !roles.some((role) => role.includes('security'))
  )
    mapped.push('read-only')
  if (roles.some((role) => role === 'employee') || mapped.length === 0) mapped.push('employee')
  return [...new Set(mapped)]
}

export function permissionsFromBackend(values: string[]): Permission[] {
  const permissions = new Set<Permission>(['employee:access', 'help:read'])
  const has = (permission: string) => values.includes(permission)
  if (has('platform:admin')) {
    adminPermissions.forEach((permission) => permissions.add(permission))
    employeePermissions.forEach((permission) => permissions.add(permission))
  }
  if (has('call:read')) {
    permissions.add('admin:access')
    permissions.add('overview:read')
    permissions.add('calls:read')
  }
  if (has('supplier:read') || has('route:read')) permissions.add('admin:access')
  if (has('supplier:read')) permissions.add('suppliers:read')
  if (has('route:read')) permissions.add('routing:read')
  if (has('supplier:manage')) permissions.add('suppliers:manage')
  if (has('model:manage')) permissions.add('models:manage')
  if (has('route:manage')) permissions.add('routing:manage')
  if (has('organization:manage')) permissions.add('organizations:manage')
  if (has('user:manage')) permissions.add('users:manage')
  if (has('permission:manage')) permissions.add('permissions:manage')
  if (has('session:revoke')) permissions.add('devices:revoke')
  if (has('session:read')) {
    permissions.add('devices:manage-self')
    if (has('call:read') || has('platform:admin') || has('session:revoke')) permissions.add('devices:manage')
  }
  if (has('asset:manage')) permissions.add('assets:manage')
  if (has('resource:manage')) permissions.add('resources:manage')
  if (has('cost:read')) permissions.add('costs:read')
  if (has('cost:manage')) {
    permissions.add('costs:read')
    permissions.add('budgets:manage')
  }
  if (has('quota:manage')) permissions.add('quotas:manage')
  if (has('quota:read')) permissions.add('quotas:read-self')
  if (has('security:read')) permissions.add('security:read')
  if (has('security:manage')) {
    permissions.add('security:read')
    permissions.add('security:manage')
  }
  if (has('alert:manage')) permissions.add('alerts:manage')
  if (has('audit:read')) permissions.add('audit:read')
  if (has('config:manage')) {
    permissions.add('settings:manage')
    permissions.add('releases:manage')
  }
  if (has('config:read') || has('platform:admin')) permissions.add('diagnostics:read')
  if (has('model:invoke') || has('model:read')) {
    permissions.add('models:read')
    permissions.add('usage:read-self')
    permissions.add('personal-routes:write')
    permissions.add('personal-suppliers:write')
    permissions.add('developer:access')
  }
  if (has('workspace:report')) permissions.add('workspace:read')
  if (has('tool:report') || has('mcp:report') || has('model:invoke')) permissions.add('approvals:read-self')
  return [...permissions]
}

export const demoAdmin: SessionUser = {
  id: 'u-1',
  name: 'Lin Wei',
  email: 'lin.wei@anex.example',
  organization: 'Platform Engineering',
  roles: ['platform-admin'],
  permissions: permissionsForRoles(['platform-admin']),
  scopes: ['model:invoke', 'workspace:report', 'telemetry:write', 'tool:report', 'mcp:report'],
}

export const demoEmployee: SessionUser = {
  ...demoAdmin,
  roles: ['employee'],
  permissions: permissionsForRoles(['employee']),
}

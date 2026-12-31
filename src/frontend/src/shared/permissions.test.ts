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
// Modified to separate session inspection from device revocation (2026-12-31).

import { describe, expect, it } from 'vitest'
import {
  can,
  canAny,
  canAccessRoute,
  defaultRouteForUser,
  demoAdmin,
  demoEmployee,
  permissionsFromBackend,
  permissionsForRoles,
  rolePermissions,
  rolesFromBackend,
  safeReturnPath,
} from './permissions'

describe('permission mapping', () => {
  it('grants platform administrators management capabilities', () => {
    expect(can(demoAdmin, 'routing:manage')).toBe(true)
    expect(can(demoAdmin, 'settings:manage')).toBe(true)
    expect(can(demoAdmin, 'security:manage')).toBe(true)
  })

  it('keeps employees inside their own data boundary', () => {
    expect(can(demoEmployee, 'personal-routes:write')).toBe(true)
    expect(can(demoEmployee, 'usage:read-self')).toBe(true)
    expect(can(demoEmployee, 'admin:access')).toBe(false)
    expect(can(demoEmployee, 'costs:read')).toBe(false)
    expect(can(demoEmployee, 'security:read')).toBe(false)
  })

  it('does not grant global settings or enterprise writes to organization administrators', () => {
    const permissions = permissionsForRoles(['org-admin'])
    expect(can({ permissions }, 'users:manage')).toBe(true)
    expect(can({ permissions }, 'suppliers:read')).toBe(true)
    expect(can({ permissions }, 'routing:read')).toBe(true)
    expect(can({ permissions }, 'models:manage')).toBe(false)
    expect(can({ permissions }, 'routing:manage')).toBe(false)
    expect(can({ permissions }, 'settings:manage')).toBe(false)
    expect(can({ permissions }, 'releases:manage')).toBe(false)
  })

  it('maps backend read permissions without granting management access', () => {
    const permissions = permissionsFromBackend(['supplier:read', 'model:read', 'route:read', 'call:read'])
    expect(can({ permissions }, 'admin:access')).toBe(true)
    expect(can({ permissions }, 'suppliers:read')).toBe(true)
    expect(can({ permissions }, 'routing:read')).toBe(true)
    expect(can({ permissions }, 'models:manage')).toBe(false)
    expect(can({ permissions }, 'routing:manage')).toBe(false)

    const modelManager = permissionsFromBackend(['model:manage', 'call:read'])
    expect(can({ permissions: modelManager }, 'models:manage')).toBe(true)
    expect(can({ permissions: modelManager }, 'suppliers:manage')).toBe(false)
  })

  it('supports any-of checks and role deduplication', () => {
    expect(canAny(demoEmployee, ['admin:access', 'models:read'])).toBe(true)
    expect(permissionsForRoles(['employee', 'employee'])).toEqual(rolePermissions.employee)
  })

  it('maps backend role names into frontend route roles', () => {
    expect(rolesFromBackend(['PlatformAdmin'])).toEqual(['platform-admin'])
    expect(rolesFromBackend(['OrganizationAdmin', 'Employee'])).toEqual(['org-admin', 'employee'])
    expect(rolesFromBackend(['SecurityAuditor'])).toEqual(['security-auditor'])
    expect(rolesFromBackend([])).toEqual(['employee'])
  })

  it('selects a workspace destination and validates internal return paths', () => {
    const orgAdminEmployee = {
      permissions: [...permissionsForRoles(['org-admin']), ...permissionsForRoles(['employee'])],
    }
    expect(defaultRouteForUser(null)).toBe('/login')
    expect(defaultRouteForUser(orgAdminEmployee)).toBe('/admin')
    expect(defaultRouteForUser(demoEmployee)).toBe('/employee')
    expect(canAccessRoute(orgAdminEmployee, '/admin/users')).toBe(true)
    expect(canAccessRoute(demoEmployee, '/admin/users')).toBe(false)
    expect(canAccessRoute(demoEmployee, '/employee/models?range=7d')).toBe(true)
    expect(canAccessRoute(demoEmployee, '/auth/device?user_code=code-1')).toBe(true)
    expect(canAccessRoute(demoEmployee, 'https://evil.example')).toBe(false)
    expect(safeReturnPath('//evil.example')).toBeNull()
    expect(safeReturnPath('/login?next=/admin')).toBeNull()
    expect(safeReturnPath('/employee/models')).toBe('/employee/models')
  })

  it('keeps session inspection separate from administrator device revocation', () => {
    const auditor = permissionsFromBackend(['call:read', 'session:read'])
    expect(can({ permissions: auditor }, 'devices:manage')).toBe(true)
    expect(can({ permissions: auditor }, 'devices:revoke')).toBe(false)
    expect(can({ permissions: permissionsForRoles(['org-admin']) }, 'devices:revoke')).toBe(false)
    expect(can({ permissions: permissionsForRoles(['node-admin']) }, 'devices:revoke')).toBe(true)
    expect(can({ permissions: permissionsFromBackend(['session:revoke']) }, 'devices:revoke')).toBe(true)
  })

  it('maps backend permission keys into frontend capabilities', () => {
    const admin = permissionsFromBackend(['platform:admin', 'model:invoke', 'workspace:report'])
    expect(can({ permissions: admin }, 'settings:manage')).toBe(true)
    expect(can({ permissions: admin }, 'routing:manage')).toBe(true)
    expect(can({ permissions: admin }, 'workspace:read')).toBe(true)

    const employee = permissionsFromBackend(['model:invoke', 'quota:read', 'session:read', 'tool:report'])
    expect(can({ permissions: employee }, 'models:read')).toBe(true)
    expect(can({ permissions: employee }, 'usage:read-self')).toBe(true)
    expect(can({ permissions: employee }, 'devices:manage-self')).toBe(true)
    expect(can({ permissions: employee }, 'admin:access')).toBe(false)
    expect(can({ permissions: employee }, 'security:read')).toBe(false)
  })
})

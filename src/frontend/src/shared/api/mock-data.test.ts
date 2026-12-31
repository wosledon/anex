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
// Modified for buyer acceptance and live journey hardening (2026-12-22).
// Modified for the cross-surface Anex console redesign (2026-12-20).
// Modified for models.dev supplier and model selection (2026-12-22).
// Modified to add scoped API key authentication (2026-12-23).
// Modified for organization and user CRUD (2026-12-23).
// Modified to cover admin identity provider mock operations (2026-12-25).
// Modified to exercise supplier probe results, personal supplier changes and distinct organization IDs (2026-12-31).
// Modified to verify case-only model ID changes preserve dependent routes (2026-12-31).
// Modified to verify reviewed migrations, impact counts and membership invariants (2026-12-31).
// Modified to verify owner-only session actions and multi-session devices (2026-12-31).
// Modified to check scoped call totals, pagination and complete filtered exports (2026-12-31).
// Modified to cover historical calls and slow outcome combinations (2026-12-31).

import { describe, expect, it, vi } from 'vitest'
import type { components } from '../api-schema'
import { getMockResponse } from './mock-data'
import type { DeviceView, OrganizationView, PersonalRouteView, PersonalSupplierView, QueryPage, UserView } from './view-models'

const paths = [
  '/api/v1/admin/overview',
  '/api/v1/admin/calls',
  '/api/v1/admin/calls/analytics',
  '/api/v1/admin/calls/slow',
  '/api/v1/admin/calls/models',
  '/api/v1/admin/suppliers',
  '/api/v1/admin/models',
  '/api/v1/admin/routing',
  '/api/v1/admin/organizations',
  '/api/v1/admin/users',
  '/api/v1/admin/permissions',
  '/api/v1/admin/devices',
  '/api/v1/admin/assets/insights',
  '/api/v1/admin/assets',
  '/api/v1/admin/resources?type=Prompt',
  '/api/v1/admin/resources?type=McpServer',
  '/api/v1/admin/costs/summary',
  '/api/v1/admin/costs/budgets',
  '/api/v1/admin/quotas',
  '/api/v1/admin/quotas/rate-limits',
  '/api/v1/admin/security/policies',
  '/api/v1/admin/security/retention',
  '/api/v1/admin/security/compliance/report',
  '/api/v1/admin/alerts',
  '/api/v1/admin/audit-logs',
  '/api/v1/admin/workloads',
  '/api/v1/admin/organizations/sync-jobs',
  '/api/v1/admin/developer-portal',
  '/api/v1/admin/settings',
  '/api/v1/admin/identity-providers',
  '/api/v1/admin/config-releases',
  '/api/v1/admin/config-releases/diagnostics',
  '/api/v1/me',
  '/api/v1/me/workspace',
  '/api/v1/me/models',
  '/api/v1/me/routes',
  '/api/v1/me/suppliers',
  '/api/v1/me/usage',
  '/api/v1/me/activity',
  '/api/v1/me/approval-events',
  '/api/v1/me/quotas',
  '/api/v1/me/devices',
  '/api/v1/me/api-keys',
  '/api/v1/me/permissions',
]

describe('mock API fixture coverage', () => {
  it.each(paths)('returns a realistic fixture for %s', (path) => {
    const result = getMockResponse<Record<string, unknown>>(path)
    expect(result).toBeDefined()
    expect(Object.keys(result).length).toBeGreaterThan(0)
  })

  it('uses full filtered calls for analytics and export, not just the requested page', () => {
    const calls = '/api/v1/admin/calls'
    const second = getMockResponse<QueryPage<{ traceId: string }>>(`${calls}?page=2&pageSize=1`)
    expect(second.total).toBe(25)
    expect(second.items).toHaveLength(1)
    const all = getMockResponse<{ requests: number; successes: number; slow: number; p95: number }>(`${calls}/analytics`)
    expect(all).toMatchObject({ requests: 25, successes: 21, slow: 7 })
    expect(getMockResponse<typeof all>(`${calls}/analytics?status=failed`)).toMatchObject({ requests: 4, successes: 0, slow: 4 })
    const summary = getMockResponse<typeof all>(`${calls}/analytics?status=slow&pageSize=1`)
    expect(summary).toMatchObject({ requests: 7, successes: 3, p95: 12400 })
    expect(getMockResponse<QueryPage<unknown>>(`${calls}/slow?pageSize=1`).total).toBe(summary.requests)
    expect(summary.requests).toBeGreaterThan(summary.successes)
    const csv = getMockResponse<string>(`${calls}/export?status=slow&pageSize=1`)
    expect(csv.trim().split('\n')).toHaveLength(8)
    expect(csv.match(/"failure"/g)).toHaveLength(4)
    const failed = getMockResponse<string>(`${calls}/export?status=slow&outcome=failed`)
    expect(failed.match(/"failure"/g)).toHaveLength(4)
    expect(failed).not.toContain('"success"')
    expect(getMockResponse<QueryPage<unknown>>('/api/v1/me/activity?search=RES-2').total).toBeGreaterThan(0)
    const filtered = getMockResponse<{ todayCount: number; successRate: number }>('/api/v1/me/activity?eventType=tool')
    expect(filtered.todayCount).toBe(14)
    expect(filtered.successRate).toBe(80)
    const resource = getMockResponse<typeof filtered>('/api/v1/me/activity?search=RES-2')
    expect(resource.todayCount).toBe(14)
    expect(resource.successRate).toBe(100)
    expect(getMockResponse<typeof filtered>('/api/v1/me/activity?eventType=approval').successRate).toBeNull()
    const period = 'from=2026-12-13T14%3A00%3A00.000Z&to=2026-12-20T14%3A00%3A01.000Z'
    const model = `${period}&model=aurora-4.1`
    expect(getMockResponse<QueryPage<unknown>>(`${calls}/models?${period}`).items).toContainEqual(expect.objectContaining({ model: 'aurora-4.1', calls: 4 }))
    expect(getMockResponse<typeof all>(`${calls}/analytics?${model}`).requests).toBe(4)
    expect(getMockResponse<QueryPage<unknown>>(`${calls}?${model}`).total).toBe(4)
    const usage = getMockResponse<QueryPage<unknown>>('/api/v1/me/usage?search=aurora-4.1')
    expect(usage.total).toBeGreaterThan(0)
    expect(usage.items).toContainEqual(expect.objectContaining({ type: 'model' }))
    expect(getMockResponse<QueryPage<unknown>>('/api/v1/me/usage?eventType=tool').total).toBe(0)
    expect(getMockResponse<string>('/api/v1/me/usage/export?search=aurora-4.1').trim().split('\n')).toHaveLength((usage.total ?? 0) + 1)
  })

  it('builds overview fixtures for each requested time range', () => {
    const today = getMockResponse<{ trend: { requests: number }[] }>('/api/v1/admin/overview?range=today')
    const week = getMockResponse<{ trend: { requests: number }[] }>('/api/v1/admin/overview?range=7d')
    const month = getMockResponse<{ trend: { requests: number }[] }>('/api/v1/admin/overview?range=30d')
    const explicitWindow = getMockResponse<{ trend: { label: string }[] }>(
      '/api/v1/admin/overview?from=2026-12-13T00%3A00%3A00Z&to=2026-12-20T00%3A00%3A00Z',
    )

    expect(today.trend).toHaveLength(1)
    expect(week.trend).toHaveLength(7)
    expect(month.trend).toHaveLength(30)
    expect(explicitWindow.trend.at(-1)?.label).toBe('20 Dec')
  })

  it('returns route simulation results and mutation acknowledgements', () => {
    expect(
      getMockResponse<{ pathNodeIds: string[] }>('/api/v1/admin/routing/simulate', { method: 'POST' }).pathNodeIds
        .length,
    ).toBeGreaterThan(0)
    expect(getMockResponse<{ healthy: boolean }>('/api/v1/admin/suppliers/sup-1/test', { method: 'POST' }).healthy).toBe(true)
  })

  it('persists supplier edits in mock mode and guards dependent routes without retaining credentials', () => {
    const path = '/api/v1/me/suppliers'
    const created = getMockResponse<PersonalSupplierView>(path, {
      method: 'POST', body: JSON.stringify({
        name: 'Native Responses', protocol: 'openAiResponses', endpoint: 'https://native.example/v1',
        authenticationMethod: 'bearerToken', region: 'custom', secret: 'local-only-test-value', dataPolicyAccepted: true,
        models: [{ modelId: 'review', price: { inputPerMillionTokens: 0, outputPerMillionTokens: 2, currency: 'JPY' } }],
      }),
    })
    expect(created).toMatchObject({ protocol: 'openai-responses', status: 'active', dataPolicyAccepted: true })
    expect(JSON.stringify(created)).not.toContain('local-only-test-value')
    expect(getMockResponse<QueryPage<PersonalSupplierView>>(path).items).toContainEqual(expect.objectContaining({ id: created.id }))
    const detail = `${path}/${created.id}`
    expect(getMockResponse<PersonalSupplierView>(detail)).toMatchObject({ region: 'custom', authenticationMethod: 'bearerToken' })
    const stopped = getMockResponse<PersonalSupplierView>(detail, {
      method: 'PUT', body: JSON.stringify({ name: 'Renamed', endpoint: 'https://unreachable.invalid/v1',
        authenticationMethod: 'bearerToken', region: 'custom', models: [{ modelId: 'review', price: null }], status: 'inactive', dataPolicyAccepted: true }),
    })
    expect(stopped).toMatchObject({ name: 'Renamed', protocol: 'openai-responses', status: 'stopped' })
    expect(getMockResponse<{ healthy: boolean }>(`${detail}/test`, { method: 'POST' }).healthy).toBe(false)
    expect(getMockResponse<QueryPage<PersonalSupplierView>>(path).items.find((item) => item.id === created.id)?.health).toBe('unhealthy')
    getMockResponse(detail, { method: 'DELETE' })
    expect(() => getMockResponse(detail)).toThrow(/no longer exists/)
    getMockResponse(`${path}/ps-1`, {
      method: 'PUT', body: JSON.stringify({ name: 'My private pool', endpoint: 'https://llm.home.internal/v1',
        authenticationMethod: 'bearerToken', region: 'home', models: [{ modelId: 'QWEN-coder-32b' }, { modelId: 'deepseek-r1' }],
        status: 'active', dataPolicyAccepted: true }),
    })
    const daily = getMockResponse<QueryPage<PersonalRouteView>>('/api/v1/me/routes').items.find((route) => route.id === 'pr-1')
    expect(daily?.status).toBe('active')
    expect(() => getMockResponse(`${path}/ps-1`, { method: 'DELETE' })).toThrow(/personal routes/)
  })

  it('creates and revokes API keys without exposing secrets in the list', () => {
    const created = getMockResponse<{ apiKey: { id: string }; secret: string }>('/api/v1/me/api-keys', {
      method: 'POST',
      body: JSON.stringify({ name: 'E2E key', scopes: ['model:invoke'] }),
    })
    expect(created.secret).toMatch(/^anx_sk_/)
    const list = getMockResponse<{ items: { id: string }[] }>('/api/v1/me/api-keys')
    expect(list.items.some((item) => item.id === created.apiKey.id)).toBe(true)
    expect(JSON.stringify(list)).not.toContain(created.secret)
    const revoked = getMockResponse<{ status: string }>(`/api/v1/me/api-keys/${created.apiKey.id}/revoke`, {
      method: 'POST',
      body: JSON.stringify({ reason: 'test' }),
    })
    expect(revoked.status).toBe('disabled')
  })

  it('applies models.dev imports to the mock catalog idempotently', () => {
    const before = getMockResponse<{ items: unknown[] }>('/api/v1/admin/models').items.length
    const first = getMockResponse<{ message: string }>('/api/v1/admin/models/models-dev/import', { method: 'POST' })
    const second = getMockResponse<{ message: string }>('/api/v1/admin/models/models-dev/import', { method: 'POST' })
    const after = getMockResponse<{ items: unknown[] }>('/api/v1/admin/models').items.length
    expect(first.message).toContain('5 models')
    expect(second.message).toContain('0 models')
    expect(after).toBe(before + 5)
  })

  it('supports organization CRUD with hierarchy and reference guards', () => {
    const created = getMockResponse<{ id: string; code: string; sortOrder: number; parentId: string }>(
      '/api/v1/admin/organizations',
      {
        method: 'POST',
        body: JSON.stringify({
          parentId: 'org-root',
          name: 'CRUD Organization',
          code: 'CRUD-ORG',
          sortOrder: 5,
        }),
      },
    )
    expect(created).toMatchObject({ code: 'CRUD-ORG', sortOrder: 5, parentId: 'org-root' })

    const updated = getMockResponse<{ name: string; sortOrder: number; status: string }>(
      `/api/v1/admin/organizations/${created.id}`,
      {
        method: 'PUT',
        body: JSON.stringify({
          name: 'CRUD Organization Updated',
          code: 'CRUD-ORG',
          sortOrder: 15,
          status: 'disabled',
        }),
      },
    )
    expect(updated).toMatchObject({ name: 'CRUD Organization Updated', sortOrder: 15, status: 'disabled' })

    const move = `/api/v1/admin/organizations/${created.id}/move`
    expect(() => getMockResponse(move, {
      method: 'POST',
      body: JSON.stringify({ parentId: 'org-platform', sortOrder: 2, expectedVersion: 0 }),
    })).toThrow(/preview/)
    const sorted = getMockResponse<{ parentId: string; sortOrder: number }>(move, {
      method: 'POST', body: JSON.stringify({ parentId: 'org-root', sortOrder: 2 }),
    })
    expect(sorted).toMatchObject({ parentId: 'org-root', sortOrder: 2 })

    const child = getMockResponse<{ id: string }>('/api/v1/admin/organizations', {
      method: 'POST',
      body: JSON.stringify({ parentId: created.id, name: 'CRUD Child', code: 'CRUD-CHILD' }),
    })
    expect(child.id).not.toBe(created.id)
    expect(() => getMockResponse(`/api/v1/admin/organizations/${created.id}`, { method: 'DELETE' })).toThrow(
      /child organization/,
    )
    expect(
      getMockResponse<{ deleted: boolean }>(`/api/v1/admin/organizations/${child.id}`, { method: 'DELETE' }).deleted,
    ).toBe(true)
    expect(
      getMockResponse<{ deleted: boolean }>(`/api/v1/admin/organizations/${created.id}`, { method: 'DELETE' }).deleted,
    ).toBe(true)
    expect(() => getMockResponse('/api/v1/admin/organizations/org-root', { method: 'DELETE' })).toThrow(/root/)
  })

  it('revokes only matching employee sessions and keeps the current login on repeat sign-out', async () => {
    vi.resetModules()
    const { getMockResponse: request } = await import('./mock-data')
    const sessions = () => request<QueryPage<DeviceView>>('/api/v1/me/devices').items
    const revoke = (deviceId: string, sessionId: string) => request<{ revoked: boolean }>('/api/v1/me/devices/revoke', {
      method: 'POST', body: JSON.stringify({ deviceId, sessionId }),
    })
    const signOutOthers = () => request<{ revokedSessionCount: number }>('/api/v1/me/devices/revoke-others', { method: 'POST' })
    expect(sessions().map((row) => row.employeeId)).toEqual(['u-1', 'u-1', 'u-1', 'u-1'])
    expect(() => revoke('device-1', 'dev-1')).toThrow(/current session/)
    expect(revoke('device-1', 'dev-5').revoked).toBe(false)
    expect(revoke('device-2', 'dev-2').revoked).toBe(false)
    expect(revoke('device-5', 'dev-5')).toEqual({ revoked: true, sessionId: 'dev-5' })
    expect(revoke('device-5', 'dev-5').revoked).toBe(false)
    expect(sessions().find((row) => row.id === 'dev-7')?.status).toBe('active')
    expect(signOutOthers().revokedSessionCount).toBe(1)
    expect(signOutOthers().revokedSessionCount).toBe(0)
    expect(sessions().filter((row) => row.status === 'active').map((row) => row.id)).toEqual(['dev-1'])
    expect(request<QueryPage<DeviceView>>('/api/v1/admin/devices').items.find((row) => row.id === 'dev-2')?.status).toBe('active')
  })

  it('applies an employee preview once, rejects invalid targets and preserves the organization hierarchy', () => {
    const base = '/api/v1/admin/organizations/migration'
    const post = (body: unknown) => ({ method: 'POST', body: JSON.stringify(body) })
    const preview = (request: components['schemas']['OrganizationMigrationPreviewRequest']) =>
      getMockResponse<components['schemas']['OrganizationMigrationPreview']>(`${base}/preview`, post(request))
    const execute = ({ previewId, confirmationToken }: components['schemas']['OrganizationMigrationPreview']) =>
      getMockResponse<components['schemas']['OrganizationMigrationResult']>(`${base}/execute`, post({ previewId, confirmationToken }))
    const org = (id: string) => getMockResponse<QueryPage<OrganizationView>>('/api/v1/admin/organizations').items.find((item) => item.id === id)!
    const user = () => getMockResponse<QueryPage<UserView>>('/api/v1/admin/users').items.find((item) => item.id === 'u-1')!
    const request = { organizationNodeId: 'org-platform', employeeIds: ['u-1'], targetOrganizationId: 'org-research' }
    const before = { user: user(), source: org('org-platform'), target: org('org-research') }
    expect(() => preview({ ...request, targetOrganizationId: 'org-platform' })).toThrow(/different/)
    expect(() => preview({ ...request, employeeIds: ['u-1', 'u-2'] })).toThrow(/no longer belong/)
    const confirmation = preview(request)
    expect(confirmation).toMatchObject({
      affectedEmployeeCount: 1, affectedOrganizationCount: 2, affectedSessionCount: 3, affectedResourceCount: 0,
      changes: [{ entityType: 'User', entityId: 'u-1', fromOrgNodeId: 'org-platform', toOrgNodeId: 'org-research' }],
    })
    expect(user()).toEqual(before.user)
    expect(() => execute({ ...confirmation, confirmationToken: 'invalid' })).toThrow(/invalid or expired/)
    expect(execute(confirmation)).toMatchObject({ affectedEmployeeCount: 1, affectedOrganizationCount: 2 })
    expect(() => execute(confirmation)).toThrow(/invalid or expired/)
    expect(user()).toMatchObject({ organizationId: 'org-research', organization: 'Applied Research' })
    expect(org('org-platform')).toEqual({ ...before.source, members: before.source.members - 1 })
    expect(org('org-research')).toMatchObject({ parentId: 'org-platform', members: before.target.members + 1 })
    expect(() => execute(preview(request))).toThrow(/no longer belong/)
    expect(() => preview({ organizationNodeId: 'org-platform', targetParentId: 'org-research' })).toThrow(/subtree/)
    const expired = preview({ ...request, organizationNodeId: 'org-research', targetOrganizationId: 'org-platform' })
    vi.useFakeTimers()
    try {
      vi.setSystemTime(Date.parse(expired.expiresAt))
      expect(() => execute(expired)).toThrow(/expired/)
    } finally {
      vi.useRealTimers()
    }
    execute(preview({ ...request, organizationNodeId: 'org-research', targetOrganizationId: 'org-platform' }))
    expect(user()).toEqual(before.user)
  })

  it('rechecks a subtree preview and moves only the parent and subtree totals', () => {
    const base = '/api/v1/admin/organizations/migration'
    const post = (body: unknown) => ({ method: 'POST', body: JSON.stringify(body) })
    const preview = () => getMockResponse<components['schemas']['OrganizationMigrationPreview']>(`${base}/preview`,
      post({ organizationNodeId: 'org-platform', targetParentId: 'org-data', sortOrder: 12 }))
    const organizations = () => getMockResponse<QueryPage<OrganizationView>>('/api/v1/admin/organizations').items
    const users = () => getMockResponse<QueryPage<UserView>>('/api/v1/admin/users').items
    const before = organizations()
    const stale = preview()
    getMockResponse('/api/v1/admin/organizations/org-research', {
      method: 'PUT', body: JSON.stringify({ name: 'Changed', status: 'active', sortOrder: 10 }),
    })
    const execute = ({ previewId, confirmationToken }: components['schemas']['OrganizationMigrationPreview']) =>
      getMockResponse(`${base}/execute`, post({ previewId, confirmationToken }))
    expect(() => execute(stale)).toThrow(/impact has changed/)
    const currentMembers = users()
    const confirmation = preview()
    expect(confirmation).toMatchObject({ affectedOrganizationCount: 2, affectedResourceCount: 2,
      changes: [{ entityType: 'Organization', entityId: 'org-platform' }] })
    execute(confirmation)
    expect(users()).toEqual(currentMembers)
    expect(organizations().find((item) => item.id === 'org-platform')).toMatchObject({ parentId: 'org-data', sortOrder: 12 })
    expect(organizations().find((item) => item.id === 'org-research')?.parentId).toBe('org-platform')
    expect(organizations().find((item) => item.id === 'org-data')?.descendantMembers)
      .toBe(before.find((item) => item.id === 'org-data')!.descendantMembers + Number(confirmation.affectedEmployeeCount))
    const undo = getMockResponse<components['schemas']['OrganizationMigrationPreview']>(`${base}/preview`,
      post({ organizationNodeId: 'org-platform', targetParentId: 'org-root', sortOrder: 10 }))
    execute(undo)
    getMockResponse('/api/v1/admin/organizations/org-research', {
      method: 'PUT', body: JSON.stringify({ name: 'Applied Research', status: 'active', sortOrder: 10, managerEmployeeId: 'u-5' }),
    })
    expect(organizations()).toEqual(before)
  })

  it('supports user CRUD and exposes role ids and role options', () => {
    const createdOrg = getMockResponse<{ id: string }>('/api/v1/admin/organizations', {
      method: 'POST',
      body: JSON.stringify({ parentId: 'org-root', name: 'User CRUD Org', code: 'USER-CRUD' }),
    })
    const created = getMockResponse<{
      id: string
      organizationId: string
      roles: string[]
      roleIds: string[]
      status: string
    }>('/api/v1/admin/users', {
      method: 'POST',
      body: JSON.stringify({
        displayName: 'CRUD User',
        email: 'crud.user@anex.invalid',
        orgNodeId: createdOrg.id,
        roleIds: ['role-employee'],
        status: 'active',
      }),
    })
    expect(created).toMatchObject({
      organizationId: createdOrg.id,
      roles: ['Employee'],
      roleIds: ['role-employee'],
      status: 'active',
    })
    expect(() => getMockResponse(`/api/v1/admin/organizations/${createdOrg.id}`, { method: 'DELETE' })).toThrow(
      /members/,
    )

    const updateUser = (orgNodeId: string) => getMockResponse<{ name: string; email: string; roles: string[]; status: string }>(
      `/api/v1/admin/users/${created.id}`,
      {
        method: 'PUT',
        body: JSON.stringify({
          displayName: 'CRUD User Updated',
          email: 'crud.updated@anex.invalid',
          orgNodeId,
          roleIds: ['role-organization-admin'],
          status: 'disabled',
        }),
      },
    )
    expect(() => updateUser('org-platform')).toThrow(/preview/)
    expect(updateUser(createdOrg.id)).toMatchObject({
      name: 'CRUD User Updated',
      email: 'crud.updated@anex.invalid',
      roles: ['Organization admin'],
      status: 'disabled',
    })

    const enabled = getMockResponse<{ status: string }>(`/api/v1/admin/users/${created.id}/status`, {
      method: 'POST',
      body: JSON.stringify({ status: 'active' }),
    })
    expect(enabled.status).toBe('active')

    const list = getMockResponse<{ items: { id: string; roleIds: string[] }[] }>('/api/v1/admin/users')
    expect(list.items.find((item) => item.id === created.id)?.roleIds).toEqual(['role-organization-admin'])
    const permissions = getMockResponse<{ roleOptions: { id: string; name: string }[] }>('/api/v1/admin/permissions')
    expect(permissions.roleOptions).toContainEqual(expect.objectContaining({ id: 'role-employee', name: 'Employee' }))

    expect(getMockResponse<{ deleted: boolean }>(`/api/v1/admin/users/${created.id}`, { method: 'DELETE' }).deleted).toBe(
      true,
    )
    expect(
      getMockResponse<{ deleted: boolean }>(`/api/v1/admin/organizations/${createdOrg.id}`, { method: 'DELETE' }).deleted,
    ).toBe(true)
  })
  it('manages identity providers in mock mode with write-only secrets', () => {
    const created = getMockResponse<{
      id: string
      secretConfigured: boolean
      tenantRestriction: string | null
      enabled: boolean
    }>('/api/v1/admin/identity-providers', {
      method: 'POST',
      body: JSON.stringify({
        id: 'Feishu',
        displayName: 'Feishu Login',
        kind: 'Feishu',
        clientId: 'feishu-app',
        clientSecret: 'feishu-secret',
        enabled: true,
        sortOrder: 1,
        tenantRestriction: 'tenant-1',
      }),
    })
    expect(created).toMatchObject({
      id: 'feishu',
      secretConfigured: true,
      tenantRestriction: 'tenant-1',
      enabled: true,
    })
    expect(() =>
      getMockResponse('/api/v1/admin/identity-providers', {
        method: 'POST',
        body: JSON.stringify({ id: 'feishu' }),
      }),
    ).toThrow(/already exists/)
    expect(() =>
      getMockResponse('/api/v1/admin/identity-providers', {
        method: 'POST',
        body: JSON.stringify({}),
      }),
    ).toThrow(/provider ID/)

    const updated = getMockResponse<{
      displayName: string
      enabled: boolean
      secretConfigured: boolean
      authority: string | null
      tenantRestriction: string | null
    }>('/api/v1/admin/identity-providers/feishu', {
      method: 'PUT',
      body: JSON.stringify({
        displayName: 'Feishu Updated',
        kind: 'Oidc',
        clientId: 'client-2',
        authority: 'https://idp.example',
        scopes: 'openid profile',
        enabled: false,
        tenantRestriction: null,
      }),
    })
    expect(updated).toMatchObject({
      displayName: 'Feishu Updated',
      enabled: false,
      secretConfigured: true,
      authority: 'https://idp.example',
      tenantRestriction: null,
    })
    expect(() =>
      getMockResponse('/api/v1/admin/identity-providers/missing', {
        method: 'PUT',
        body: JSON.stringify({ displayName: 'Missing' }),
      }),
    ).toThrow(/not found/)

    const claimsUpdated = getMockResponse<{
      authority: string | null
      scopes: string | null
      subjectClaim: string | null
      emailClaim: string | null
      displayNameClaim: string | null
      enabled: boolean
    }>('/api/v1/admin/identity-providers/feishu', {
      method: 'PUT',
      body: JSON.stringify({
        displayName: 'Feishu Claims',
        kind: 'Feishu',
        clientId: 'feishu-app',
        authority: null,
        scopes: null,
        enabled: true,
        tenantRestriction: 'tenant-2',
        subjectClaim: 'open_id',
        emailClaim: 'email',
        displayNameClaim: 'name',
      }),
    })
    expect(claimsUpdated).toMatchObject({
      authority: null,
      scopes: null,
      enabled: true,
      subjectClaim: 'open_id',
      emailClaim: 'email',
      displayNameClaim: 'name',
    })
    const minimal = getMockResponse<{ authority: string | null; enabled: boolean; sortOrder: number }>(
      '/api/v1/admin/identity-providers',
      {
        method: 'POST',
        body: JSON.stringify({ id: 'minimal', displayName: 'Minimal', kind: 'Oidc', clientId: 'client' }),
      },
    )
    expect(minimal).toMatchObject({ authority: null, enabled: true, sortOrder: 2 })
    const tested = getMockResponse<{ reachable: boolean }>('/api/v1/admin/identity-providers/feishu/test', {
      method: 'POST',
    })
    expect(tested.reachable).toBe(true)
    const reordered = getMockResponse<{ id: string; sortOrder: number }[]>(
      '/api/v1/admin/identity-providers/order',
      {
        method: 'PUT',
        body: JSON.stringify({ providerIds: ['feishu', 'company-sso', 'minimal'] }),
      },
    )
    expect(reordered.map((provider) => provider.id)).toEqual(['feishu', 'company-sso', 'minimal'])
    expect(reordered.map((provider) => provider.sortOrder)).toEqual([0, 1, 2])
  })

})

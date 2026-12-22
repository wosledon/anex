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

import { describe, expect, it } from 'vitest'
import { getMockResponse } from './mock-data'

const paths = [
  '/api/v1/admin/overview',
  '/api/v1/admin/calls',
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
  '/api/v1/admin/config-releases',
  '/api/v1/admin/config-releases/diagnostics',
  '/api/v1/me',
  '/api/v1/me/workspace',
  '/api/v1/me/models',
  '/api/v1/me/routes',
  '/api/v1/me/suppliers',
  '/api/v1/me/usage',
  '/api/v1/me/approval-events',
  '/api/v1/me/quotas',
  '/api/v1/me/devices',
  '/api/v1/me/permissions',
]

describe('mock API fixture coverage', () => {
  it.each(paths)('returns a realistic fixture for %s', (path) => {
    const result = getMockResponse<Record<string, unknown>>(path)
    expect(result).toBeDefined()
    expect(Object.keys(result).length).toBeGreaterThan(0)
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
    expect(getMockResponse<{ ok: boolean }>('/api/v1/admin/suppliers/sup-1/test', { method: 'POST' }).ok).toBe(true)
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
})

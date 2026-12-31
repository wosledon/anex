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
// Modified for the mind-map routing hierarchy (2026-12-23).
// Modified for organization and user CRUD (2026-12-23).
// Modified to map admin-managed identity providers (2026-12-25).
// Modified to cover named personal routes, legacy offers and supplier policy readiness (2026-12-31).
// Modified to separate supplier summaries from complete editable configurations (2026-12-31).
// Modified to cover legacy offer repair and paginated route dependency checks (2026-12-31).
// Modified to check complete administrator directories and independent sync history (2026-12-31).
// Modified to verify paginated device sessions and nullable MFA evidence (2026-12-31).
// Modified to avoid inferring an active session from the first device in a page (2026-12-31).
// Modified to verify call status, latency boundaries and report currency (2026-12-31).
// Modified to verify scoped source approval evidence without claiming verification (2026-12-31).

import { describe, expect, it, vi } from 'vitest'
import { adaptLiveResponse } from './live-adapter'
import type {
  ActivityPageView,
  CallView,
  DeviceView,
  EmployeeModelView,
  EmployeeOverviewView,
  IdentityProviderView,
  OrganizationDetailView,
  OrganizationView,
  PersonalRouteView,
  PersonalSupplierView,
  QueryPage,
  RouteGraphView,
  UserView,
} from './view-models'

const capabilities = {
  text: true,
  multimodal: false,
  toolCalling: true,
  structuredOutput: false,
  embeddings: false,
  rerank: false,
  audioInput: false,
  audioOutput: false,
  imageInput: false,
  imageOutput: false,
  promptCaching: false,
  contextWindow: 128000,
  maxOutputTokens: 8192,
}

const request = async <T>(path: string): Promise<T> => {
  const pathname = path.split('?')[0]
  if (pathname === '/api/v1/admin/suppliers')
    return {
      items: [
        {
          id: 'sup-1',
          name: 'Northstar',
          protocol: 'openAiResponses',
          region: 'cn-east',
          status: 'active',
          credentialCount: 1,
          modelCount: 1,
          healthy: true,
        },
      ],
      totalCount: 1,
    } as T
  if (pathname === '/api/v1/admin/models') return { items: [] } as T
  if (pathname === '/api/v1/admin/models/model-1')
    return {
      model: {},
      prices: [
        {
          id: 'price-1',
          modelId: 'model-1',
          inputPerMillionTokens: 2.5,
          outputPerMillionTokens: 10,
          cachedInputPerMillionTokens: null,
          currency: 'USD',
          effectiveFrom: '2026-12-20T00:00:00Z',
        },
      ],
    } as T
  if (pathname === '/api/v1/admin/organizations')
    return {
      items: [
        {
          id: 'org-1',
          parentId: null,
          name: 'Engineering',
          code: 'ENG',
          managerEmployeeId: 'user-1',
          sortOrder: 5,
          status: 'active',
          memberCount: 10,
          descendantMemberCount: 10,
        },
      ],
      totalCount: 1,
    } as T
  if (pathname === '/api/v1/admin/users')
    return {
      items: [
        {
          id: 'user-1',
          displayName: 'Lin Wei',
          email: 'lin@example.com',
          orgNodeId: 'org-1',
          roles: ['Employee'],
          roleIds: ['role-employee'],
          status: 'active',
        },
      ],
      totalCount: 1,
    } as T
  return { items: [], totalCount: 0 } as T
}

describe('live API adapters', () => {
  it('maps call DTOs and falls back to recorded IDs when display names are unavailable', async () => {
    const result = await adaptLiveResponse<QueryPage<CallView>>(
      '/api/v1/admin/calls',
      {
        items: [
          {
            id: 'call-1',
            traceId: 'trace-1',
            occurredAt: '2026-12-20T00:00:00Z',
            callerType: 'employee',
            employeeId: 'user-1',
            orgNodeId: 'org-1',
            logicalModel: 'aurora',
            supplierId: 'sup-1',
            status: 'succeeded',
            durationMilliseconds: 820,
            retryCount: 0,
            failoverCount: 0,
            usage: { totalTokens: 1200 },
            cost: { amount: 0.12, currency: 'CNY' },
          },
        ],
        totalCount: 1,
      },
      request,
    )
    expect(result.items[0]).toMatchObject({
      actor: 'user-1',
      organization: 'org-1',
      supplier: 'sup-1',
      status: 'success',
      tokens: 1200,
      cost: 0.12,
    })
  })

  it('never turns a slow failure into a successful call', async () => {
    const row = {
      id: 'call', occurredAt: '2026-12-20T00:00:00Z', orgNodeId: 'org-1', logicalModel: 'model',
      status: 'failed', durationMilliseconds: '10000', cost: { amount: '0.00001', currency: 'USD' },
      error: { code: 'timeout' }, failoverCount: 2, timeToFirstTokenMilliseconds: null,
      routeDecision: { explanation: 'Priority rule matched' },
    }
    const result = await adaptLiveResponse<QueryPage<CallView>>('/api/v1/admin/calls', {
      items: [row, { ...row, status: 'succeeded', error: null }], totalCount: 2,
    }, request)
    expect(result.items[0]).toMatchObject({
      status: 'failed', errorCode: 'timeout', latency: 10_000, cost: 0.00001, currency: 'USD',
      failovers: 2, firstTokenLatency: null, route: { explanation: 'Priority rule matched' },
    })
    expect(result.items[1].status).toBe('slow')
  })

  it('uses scoped call labels without requesting administrative directories', async () => {
    const unrelated = vi.fn()
    const result = await adaptLiveResponse<QueryPage<CallView>>('/api/v1/admin/calls', {
      items: [{ id: 'c', occurredAt: '2026-12-20T10:00:00Z', logicalModel: 'model', employeeId: 'e',
        employeeName: 'Employee', orgNodeId: 'org', organizationName: 'Support', supplierId: 's',
        supplierName: 'Approved provider', status: 'succeeded', durationMilliseconds: 100,
        cost: { amount: 0, currency: 'CNY' } }], totalCount: 1,
    }, (path) => {
      unrelated(path)
      return request(path)
    })
    expect(unrelated).not.toHaveBeenCalled()
    expect(result.items[0]).toMatchObject({ actor: 'Employee', organization: 'Support', supplier: 'Approved provider' })
  })

  it('keeps daily totals and nullable personal activity usage separate from source decisions', async () => {
    const result = await adaptLiveResponse<ActivityPageView>('/api/v1/me/activity', {
      records: { items: [{ id: 'a', occurredAt: '2026-12-20T00:00:00Z', traceId: 'trace', type: 'approval',
        resource: 'Publish', result: 'pending', tokens: 0, cost: null, durationMilliseconds: 0, resourceId: 'source' }], totalCount: 1 },
      todayCount: 3, successRate: 0.5, todayCost: { amount: '0.00001', currency: 'USD' },
    }, request)
    expect(result).toMatchObject({ todayCount: 3, successRate: 50, todayCost: 0.00001, currency: 'USD', total: 1,
      items: [{ status: 'pending', cost: null, type: 'approval', resourceId: 'source' }] })
  })

  it('maps organization metadata, user role ids and permission role options', async () => {
    const organizations = await adaptLiveResponse<QueryPage<OrganizationView>>(
      '/api/v1/admin/organizations',
      {
        items: [
          {
            id: 'org-1',
            parentId: null,
            name: 'Engineering',
            code: 'ENG',
            managerEmployeeId: 'user-1',
            sortOrder: 5,
            status: 'active',
            memberCount: 2,
            descendantMemberCount: 3,
          },
        ],
      },
      request,
    )
    expect(organizations.items[0]).toMatchObject({
      code: 'ENG',
      managerEmployeeId: 'user-1',
      sortOrder: 5,
      members: 2,
      descendantMembers: 3,
    })

    const users = await adaptLiveResponse<QueryPage<UserView>>(
      '/api/v1/admin/users',
      {
        items: [
          {
            id: 'user-1',
            displayName: 'Lin Wei',
            email: 'lin@example.com',
            orgNodeId: 'org-1',
            roles: ['Employee'],
            roleIds: ['role-employee'],
            status: 'active',
          },
        ],
      },
      request,
    )
    expect(users.items[0]).toMatchObject({
      organizationId: 'org-1',
      organization: 'Engineering',
      roles: ['Employee'],
      roleIds: ['role-employee'],
    })

    const permissions = await adaptLiveResponse<{
      roles: string[]
      roleOptions: { id: string; name: string; description: string }[]
    }>(
      '/api/v1/admin/permissions',
      {
        roles: [
          {
            id: 'role-employee',
            name: 'Employee',
            description: 'Use authorized models',
            permissions: ['model:invoke'],
          },
        ],
      },
      request,
    )
    expect(permissions.roles).toEqual(['Employee'])
    expect(permissions.roleOptions).toEqual([
      { id: 'role-employee', name: 'Employee', description: 'Use authorized models' },
    ])

    const detail = await adaptLiveResponse<OrganizationDetailView>(
      '/api/v1/admin/organizations/org-1',
      {
        node: { id: 'org-1' },
        children: [],
        availableModels: ['aurora-4.1'],
        resourceOwnershipScopes: ['org-1'],
        todayTokenUsage: 1200,
        todayEstimatedCost: 3.5,
        currency: 'CNY',
        monthlyBudget: 1000,
        monthlyBudgetUsagePercent: 42,
      },
      request,
    )
    expect(detail).toEqual({
      todayTokens: 1200,
      todayCost: 3.5,
      currency: 'CNY',
      monthlyBudget: 1000,
      budgetUsage: 42,
      availableModels: ['aurora-4.1'],
      resourceScopes: ['Engineering'],
    })
  })

  it('reads every directory page without depending on optional admin resources or sync history', async () => {
    const paths: string[] = []
    let repeatFirstPage = false
    const directoryRequest = async <T>(path: string): Promise<T> => {
      paths.push(path)
      const isUser = path.startsWith('/api/v1/admin/users')
      const second = path.includes('page=2') && !repeatFirstPage
      const item = isUser
        ? { id: second ? 'user-2' : 'user-1', displayName: 'Employee', roles: [], status: 'active', orgNodeId: 'org-2' }
        : { id: second ? 'org-2' : 'org-1', name: 'Organization', parentId: null, status: 'active' }
      return { items: [item], totalCount: 2 } as T
    }
    for (const resource of ['organizations', 'users']) {
      repeatFirstPage = false
      const result = await adaptLiveResponse<QueryPage<{ id: string }>>(
        `/api/v1/admin/${resource}?pageSize=500`, undefined, directoryRequest,
      )
      expect(result.items).toHaveLength(2)
      expect(result.total).toBe(2)
      repeatFirstPage = true
      await expect(adaptLiveResponse(`/api/v1/admin/${resource}?pageSize=500`, undefined, directoryRequest))
        .rejects.toThrow('Incomplete catalog')
    }
    expect(paths).toEqual(['organizations', 'users'].flatMap((resource) => [1, 2, 1, 2].map((page) =>
      `/api/v1/admin/${resource}?pageSize=${page === 1 ? 500 : 1}&page=${page}`,
    )))
  })

  it('maps employee models without exposing supplier details', async () => {
    const result = await adaptLiveResponse<QueryPage<EmployeeModelView>>(
      '/api/v1/me/models',
      {
        items: [
          {
            id: 'model-1',
            logicalName: 'aurora',
            upstreamModelId: 'aurora',
            supplierId: 'sup-1',
            protocol: 'openAiResponses',
            capabilities,
            status: 'active',
            successRate: 1,
            averageLatencyMilliseconds: 820,
          },
        ],
        totalCount: 1,
      },
      request,
    )
    expect(result.items[0]).toMatchObject({ name: 'aurora', protocol: 'openai-responses', successRate: 100, capabilities: ['text', 'tools'] })
    expect(result.items[0]).not.toHaveProperty('supplierName')
  })

  it('maps backend retention fields into the frontend view model', async () => {
    const result = await adaptLiveResponse<{
      retention: { prompts: string; securityContextDays: number; auditDays: number; zeroRetention: boolean }
    }>(
      '/api/v1/admin/security/retention',
      {
        rawPromptRetention: 'None',
        rawResponseRetention: 'None',
        securityContextRetentionDays: 30,
        auditRetentionDays: 365,
        zeroDataRetentionPrecedence: true,
        legalHoldPrecedence: true,
      },
      request,
    )
    expect(result.retention).toEqual({ prompts: 'None', securityContextDays: 30, auditDays: 365, zeroRetention: true })
  })

  it('builds overview metrics, trends and scoped supplier distribution', async () => {
    const overviewRequest = async <T>(path: string): Promise<T> => {
      if (path.startsWith('/api/v1/admin/calls?'))
        expect(path).toContain('from=2026-12-13T00%3A00%3A00.000Z')
      if (path === '/api/v1/admin/calls' || path.startsWith('/api/v1/admin/calls?'))
        return {
          items: [
            {
              id: 'call-1',
              traceId: 'trace-1',
              occurredAt: '2026-12-20T00:00:00Z',
              callerType: 'employee',
              employeeId: 'user-1',
              orgNodeId: 'org-1',
              logicalModel: 'aurora',
              supplierId: 'sup-1',
              status: 'succeeded',
              durationMilliseconds: 820,
              retryCount: 0,
              failoverCount: 0,
              usage: { totalTokens: 1200 },
              cost: { amount: 0.12, currency: 'CNY' },
            },
          ],
        } as T
      if (path === '/api/v1/admin/costs/budgets')
        return {
          items: [
            {
              id: 'budget-1',
              orgNodeId: 'org-1',
              totalBudget: { amount: 1000, currency: 'CNY' },
              usedAmount: { amount: 250, currency: 'CNY' },
              remainingAmount: { amount: 750, currency: 'CNY' },
              usagePercent: 25,
              status: 'normal',
            },
          ],
        } as T
      if (path === '/api/v1/admin/audit-logs')
        return { items: [{ id: 'audit-1', category: 'toolApproval', result: 'succeeded' }] } as T
      return request<T>(path)
    }
    const result = await adaptLiveResponse<{
      metrics: { requests: number; activeEmployees: number; budgetUsage: number }
      trend: unknown[]
      suppliers: { name: string; value: number }[]
      organizations: { name: string; activeEmployees: number }[]
      serviceHealth: { name: string; status: string }[]
    }>(
      '/api/v1/admin/overview',
      {
        analytics: {
          requestCount: 10,
          successRate: 0.99,
          inputTokens: 1000,
          outputTokens: 200,
          cachedInputTokens: 100,
          estimatedCost: { amount: 0.5, currency: 'CNY' },
          p95DurationMilliseconds: 900,
        },
        suppliers: [{ id: 'sup-1', name: 'Northstar', healthy: true }],
        checkedAt: '2026-12-20T00:00:00Z',
      },
      overviewRequest,
    )
    expect(result.metrics).toMatchObject({ requests: 10, activeEmployees: 1, budgetUsage: 25 })
    expect(result.trend).toHaveLength(7)
    expect(result.suppliers[0]).toMatchObject({ name: 'Northstar', value: 100 })
    expect(result.organizations).toEqual([{ name: 'Engineering', activeEmployees: 1 }])
    expect(result.serviceHealth.every((service) => service.status === 'healthy')).toBe(true)

    await adaptLiveResponse(
      '/api/v1/admin/overview?from=2026-12-13T00%3A00%3A00Z&to=2026-12-20T23%3A59%3A59Z',
      { analytics: {}, suppliers: [], checkedAt: '2026-12-20T00:00:00Z' },
      overviewRequest,
    )
  })

  it('keeps empty overview data neutral and does not treat members as active employees', async () => {
    const emptyOverviewRequest = async <T>(path: string): Promise<T> => {
      if (path.startsWith('/api/v1/admin/calls')) return { items: [] } as T
      return request<T>(path)
    }
    const result = await adaptLiveResponse<{
      metrics: { requests: number; activeEmployees: number; successRate: number; p95Latency: number }
      trend: { requests: number; p95: number }[]
      organizations: unknown[]
      serviceHealth: { status: string }[]
    }>(
      '/api/v1/admin/overview?range=7d&from=2026-12-14T00%3A00%3A00Z&to=2026-12-20T23%3A59%3A59Z',
      {
        analytics: { requestCount: 0, successRate: 0, p95DurationMilliseconds: 0 },
        suppliers: [{ id: 'sup-1', name: 'Northstar', healthy: true }],
        checkedAt: '2026-12-20T00:00:00Z',
      },
      emptyOverviewRequest,
    )
    expect(result.metrics).toMatchObject({ requests: 0, activeEmployees: 0, successRate: 0, p95Latency: 0 })
    expect(result.trend).toHaveLength(7)
    expect(result.trend.every((point) => point.requests === 0 && point.p95 === 0)).toBe(true)
    expect(result.organizations).toEqual([])
    expect(result.serviceHealth.every((service) => service.status === 'healthy')).toBe(true)
  })

  it('maps enterprise route definitions without treating priority weights as percentages', async () => {
    const routingRequest = async <T>(path: string): Promise<T> => {
      if (path === '/api/v1/admin/calls') return { items: [] } as T
      return request<T>(path)
    }
    const result = await adaptLiveResponse<RouteGraphView>(
      '/api/v1/admin/routing',
      {
        items: [
          {
            id: 'route-1',
            name: 'aurora-route',
            version: 3,
            status: 'published',
            nodes: [
              { id: 'entry', kind: 'modelEntry', name: 'aurora', modelId: 'model-1' },
              { id: 'strategy', kind: 'strategy', name: 'Priority', strategy: 'priority' },
              { id: 'supplier', kind: 'supplier', name: 'Northstar', supplierId: 'sup-1' },
            ],
            edges: [
              {
                id: 'edge-1',
                fromNodeId: 'entry',
                toNodeId: 'strategy',
                weight: 1,
                conditions: [{ kind: 'RequestTag', operator: 'equals', field: 'workload', value: 'core' }],
              },
              { id: 'edge-2', fromNodeId: 'strategy', toNodeId: 'supplier', weight: 1 },
            ],
            reliability: {
              maxRetries: 2,
              connectTimeoutMilliseconds: 5000,
              firstTokenTimeoutMilliseconds: 30000,
              circuitBreakerErrorRate: 0.05,
            },
          },
        ],
      },
      routingRequest,
    )
    expect(result.routeId).toBe('route-1')
    expect(result.nodes.map((node) => node.kind)).toEqual(['gateway', 'model', 'strategy', 'supplier'])
    expect(result.edges.find((edge) => edge.id === 'edge-1')?.weight).toBeUndefined()
    expect(result.edges.find((edge) => edge.id === 'edge-1')?.storedWeight).toBe(1)
    expect(result.edges.find((edge) => edge.id === 'edge-1')?.conditions?.[0].kind).toBe('requestTag')
    expect(result.reliability.degradationOrder).toEqual(['explicit error'])
  })

  it('builds one mind-map graph from latest routes and normalizes only weighted branches', async () => {
    const reliability = { maxRetries: 1, circuitBreakerErrorRate: 0.05, degradationOrder: ['error'] }
    const selectedRouteRequest = async <T>(path: string): Promise<T> => {
      if (path === '/api/v1/admin/calls') return {
        items: [
          { logicalModel: 'second-model', status: 'succeeded', failoverCount: 1 },
          { logicalModel: 'first-model', status: 'failed', failoverCount: 0 },
        ],
      } as T
      return request<T>(path)
    }
    const result = await adaptLiveResponse<RouteGraphView>(
      '/api/v1/admin/routing?routeId=route-2',
      {
        items: [
          {
            id: 'route-1',
            name: 'first-model',
            version: 1,
            status: 'published',
            nodes: [{ id: 'first-entry', kind: 'modelEntry', name: 'first-model' }],
            edges: [],
            reliability,
          },
          {
            id: 'route-2',
            name: 'second-model',
            version: 4,
            status: 'draft',
            nodes: [
              { id: 'second-entry', kind: 'modelEntry', name: 'second-model', modelId: 'model-1' },
              { id: 'weighted', kind: 'strategy', name: 'Weighted', strategy: 'weighted' },
              { id: 'primary', kind: 'supplier', name: 'Northstar', supplierId: 'sup-1' },
              { id: 'backup', kind: 'supplier', name: 'Backup', supplierId: 'sup-2' },
            ],
            edges: [
              { id: 'entry-edge', fromNodeId: 'second-entry', toNodeId: 'weighted', weight: 1 },
              { id: 'primary-edge', fromNodeId: 'weighted', toNodeId: 'primary', weight: 1 },
              { id: 'backup-edge', fromNodeId: 'weighted', toNodeId: 'backup', weight: 3 },
            ],
            reliability,
          },
        ],
      },
      selectedRouteRequest,
    )
    expect(result.routeId).toBe('route-1')
    expect(result.name).toBe('Enterprise route graph')
    expect(result.routes).toHaveLength(2)
    expect(result.nodes.map((node) => node.id)).toEqual([
      'gateway',
      'first-entry',
      'second-entry',
      'weighted',
      'primary',
      'backup',
    ])
    expect(result.edges.find((edge) => edge.source === 'gateway' && edge.target === 'second-entry')).toBeTruthy()
    expect(result.edges.find((edge) => edge.id === 'entry-edge')?.weight).toBeUndefined()
    expect(result.edges.find((edge) => edge.id === 'primary-edge')?.weight).toBe(25)
    expect(result.edges.find((edge) => edge.id === 'backup-edge')?.weight).toBe(75)
    expect(result.nodes.find((node) => node.id === 'primary')?.label).toBe('Northstar')
    expect(result.nodes.find((node) => node.id === 'second-entry')?.routeName).toBe('second-model')
    expect(result.nodes.find((node) => node.id === 'second-entry')?.subtitle).toBe('Public model')
    expect(result.nodes[0].metric).toBe('2 calls')
    expect(result.metrics.models).toBe(2)
    expect(result.metrics.failovers).toBe(1)
    expect(result.published).toBe(false)
  })

  it('never requests administrator references for employee quota and device views', async () => {
    const employeeRequest = async <T>(path: string): Promise<T> => {
      expect(path.startsWith('/api/v1/admin/')).toBe(false)
      if (path === '/api/v1/me/budgets') return { items: [] } as T
      if (path === '/api/v1/me/usage') return { items: [] } as T
      throw new Error(`Unexpected employee request: ${path}`)
    }
    const quotas = await adaptLiveResponse<{ quotas: unknown[] }>('/api/v1/me/quotas', { items: [] }, employeeRequest)
    expect(quotas.quotas).toEqual([])
    const devices = await adaptLiveResponse<{ items: unknown[] }>('/api/v1/me/devices', { items: [] }, employeeRequest)
    expect(devices.items).toEqual([])
  })

  it('maps personal route details without organization conditions', async () => {
    const routeRequest = async <T>(path: string): Promise<T> => {
      if (path === '/api/v1/me/routes/pr-1')
        return {
          route: {
            id: 'pr-1',
            modelId: 'model-1',
            modelName: 'Coding',
            strategy: 'lowestCost',
            primarySupplierId: 'ps-1',
            primarySupplierName: 'Personal',
            backupSupplierId: null,
            backupSupplierName: null,
            status: 'active',
          },
          primaryModelId: 'coder',
          backupModelId: null,
        } as T
      return { items: [] } as T
    }
    const result = await adaptLiveResponse<QueryPage<PersonalRouteView>>(
      '/api/v1/me/routes',
      {
        items: [
          {
            id: 'pr-1',
            modelId: 'model-1',
            modelName: 'Coding',
            strategy: 'lowestCost',
            primarySupplierId: 'ps-1',
            primarySupplierName: 'Personal',
            backupSupplierId: null,
            backupSupplierName: null,
            status: 'active',
          },
        ],
      },
      routeRequest,
    )
    expect(result.items[0]).toMatchObject({ strategy: 'lowest-cost', primaryModel: 'coder', status: 'active' })
    expect(result.items[0]).not.toHaveProperty('organizationId')
  })

  it('uses personal route summaries without exposing offer GUIDs as upstream model names', async () => {
    const primaryOfferId = '3c0959eb-d816-4bcc-b3f8-cb0df146fe12'
    const backupOfferId = '3c0959eb-d816-4bcc-b3f8-cb0df146fe13'
    const route = {
      id: 'route', modelId: 'catalog-id', modelName: 'Daily coding', modelCode: 'company-code',
      strategy: 'priority', primarySupplierId: 'ps-1', primarySupplierName: 'Personal', status: 'active',
      primaryModelName: 'upstream-code',
    }
    const result = await adaptLiveResponse<QueryPage<PersonalRouteView>>(
      '/api/v1/me/routes',
      { totalCount: 1, items: [route] },
      async <T>(path: string): Promise<T> => { throw new Error(`Unexpected detail request: ${path}`) },
    )
    expect(result.total).toBe(1)
    expect(result.items[0]).toMatchObject({
      name: 'Daily coding', modelCode: 'company-code', modelId: 'catalog-id',
      primarySupplierId: 'ps-1', primaryModel: 'upstream-code',
    })
    const legacy = await adaptLiveResponse<QueryPage<PersonalRouteView>>(
      '/api/v1/me/routes',
      { items: [{ ...route, modelId: primaryOfferId, modelCode: null, primaryModelName: null }] },
      async <T>() => ({ primaryModelId: primaryOfferId, backupModelId: backupOfferId }) as T,
    )
    expect(legacy.items[0]).toMatchObject({ primaryModel: '', primaryOfferId, backupModel: '', backupOfferId })
  })

  it('loads supplier lists without per-row detail requests and protects the enterprise endpoint', async () => {
    const enterprise = {
      id: 'default', name: 'Enterprise Default', protocol: 'openAiResponses', status: 'active',
      isEnterpriseDefault: true, credentialConfigured: true, modelIds: ['company-default'], healthy: true,
    }
    const personal = {
      id: 'personal', name: 'Personal', protocol: 'openAiResponses', status: 'active',
      isEnterpriseDefault: false, credentialConfigured: true, modelIds: ['reasoner'], healthy: true, policyConfirmed: false,
    }
    const result = await adaptLiveResponse<{ items: PersonalSupplierView[]; total: number }>(
      '/api/v1/me/suppliers?pageSize=500', { items: [enterprise, personal], totalCount: 2 },
      async <T>(path: string): Promise<T> => { throw new Error(`Unexpected detail request: ${path}`) },
    )
    expect(result.total).toBe(2)
    expect(result.items[0].endpoint).toBeUndefined()
    expect(result.items[1].endpoint).toBeUndefined()
    expect(result.items[1]).toMatchObject({ protocol: 'openai-responses', dataPolicyAccepted: false })
    const hidden = await adaptLiveResponse<PersonalSupplierView>(
      '/api/v1/me/suppliers/default', { supplier: enterprise, endpoint: 'https://hidden.internal', models: [] }, request,
    )
    expect(hidden.endpoint).toBeUndefined()
  })

  it('requires complete supplier details and retains original prices, currency and authentication', async () => {
    const supplier = {
      id: 'personal', name: 'Personal', protocol: 'openAiResponses', status: 'active',
      isEnterpriseDefault: false, credentialConfigured: true, modelIds: ['reasoner'], healthy: true, policyConfirmed: true,
    }
    const path = '/api/v1/me/suppliers/personal'
    const detail = {
      supplier, endpoint: 'https://personal.example/v1', region: 'custom-region', authenticationMethod: 'bearerToken',
      models: [{ modelId: 'reasoner', price: {
        inputPerMillionTokens: 0, outputPerMillionTokens: '1.75', cachedInputPerMillionTokens: 0, currency: 'JPY',
      } }],
    }
    const result = await adaptLiveResponse<PersonalSupplierView>(path, detail, request)
    expect(result).toMatchObject({
      protocol: 'openai-responses', endpoint: detail.endpoint, region: 'custom-region', authenticationMethod: 'bearerToken',
      modelPricing: [{ modelId: 'reasoner', inputPrice: 0, outputPrice: 1.75, cachedInputPrice: 0, currency: 'JPY' }],
    })
    expect(result).not.toHaveProperty('secret')
    const invalidPrice = { ...detail.models[0], price: { ...detail.models[0].price, outputPerMillionTokens: null } }
    for (const incomplete of [
      { models: [] }, { models: undefined }, { models: [invalidPrice] }, { endpoint: null }, { authenticationMethod: undefined },
    ]) {
      await expect(adaptLiveResponse(path, { ...detail, ...incomplete }, request)).rejects.toThrow('Incomplete personal supplier')
    }
  })

  it('allows legacy offer lists to be repaired without treating a missing detail response as empty', async () => {
    const supplier = { id: 'legacy', name: 'Legacy', protocol: 'openAiResponses', isEnterpriseDefault: false, status: 'active' }
    const path = '/api/v1/me/suppliers/legacy'
    const detail = { supplier, endpoint: 'https://legacy.example/v1', region: null, authenticationMethod: 'bearerToken', models: [] }
    await expect(adaptLiveResponse(path, { ...detail, supplier: { ...supplier, modelIds: ['old'] } }, request)).rejects.toThrow('Incomplete')
    await expect(adaptLiveResponse(path, detail, request)).resolves.toMatchObject({ models: [], modelPricing: [], region: null })
    const models = [{ modelId: 'Review' }, { modelId: ' review ' }]
    await expect(adaptLiveResponse(path, { ...detail, models }, request)).resolves.toMatchObject({ models: ['Review', ' review '] })
  })

  it('loads later catalog pages for supplier and route dependencies and rejects incomplete pages', async () => {
    const paths: string[] = []
    const summary = (id: string) => ({
      id, status: 'active', strategy: 'priority', primaryModelName: 'offer', protocol: 'openAiResponses',
      isEnterpriseDefault: false, modelIds: ['offer'], policyConfirmed: true,
    })
    const pageRequest = async <T>(path: string): Promise<T> => {
      paths.push(path)
      return { items: [summary('next')], totalCount: 2 } as T
    }
    for (const resource of ['routes', 'suppliers']) {
      const path = `/api/v1/me/${resource}`
      const result = await adaptLiveResponse<{ items: Array<{ id: string }>; total: number }>(
        `${path}?pageSize=500`, { items: [summary('first')], totalCount: 2 }, pageRequest,
      )
      expect(result.items.map((item) => item.id)).toEqual(['first', 'next'])
      expect(result.total).toBe(2)
      for (const payload of [{ items: [], totalCount: 1 }, { totalCount: 0 }, { items: [summary('next')] }, { items: [summary('next')], totalCount: 2 }]) {
        await expect(adaptLiveResponse(`${path}?pageSize=500`, payload, pageRequest)).rejects.toThrow('Incomplete catalog')
      }
    }
    expect(paths).toEqual(['routes', 'routes', 'suppliers', 'suppliers'].map((resource) =>
      `/api/v1/me/${resource}?pageSize=1&page=2`,
    ))
  })

  it('maps catalog, identity, resource, asset and device summaries', async () => {
    await expect(
      adaptLiveResponse<unknown>(
        '/api/v1/admin/suppliers',
        {
          items: [
            {
              id: 'sup-1',
              name: 'Northstar',
              protocol: 'openAiResponses',
              region: 'cn-east',
              status: 'active',
              credentialCount: 1,
              modelCount: 2,
              healthy: true,
            },
          ],
        },
        request,
      ),
    ).resolves.toMatchObject({ items: [{ name: 'Northstar', protocol: 'openai-responses', models: 2 }] })
    await expect(
      adaptLiveResponse<unknown>(
        '/api/v1/admin/models',
        {
          items: [
            {
              id: 'model-1',
              logicalName: 'aurora',
              upstreamModelId: 'aurora-upstream',
              supplierId: 'sup-1',
              protocol: 'openAiResponses',
              capabilities,
              status: 'active',
              successRate: 0.99,
              averageLatencyMilliseconds: 820,
            },
          ],
        },
        request,
      ),
    ).resolves.toMatchObject({
      items: [
        {
          name: 'aurora',
          code: 'aurora-upstream',
          supplierName: 'Northstar',
          successRate: 99,
          inputPrice: 2.5,
          outputPrice: 10,
          currency: 'USD',
        },
      ],
    })
    await expect(
      adaptLiveResponse<unknown>(
        '/api/v1/admin/organizations',
        { items: [{ id: 'org-1', name: 'Engineering', status: 'active', memberCount: 10, descendantMemberCount: 12 }] },
        request,
      ),
    ).resolves.toMatchObject({ items: [{ name: 'Engineering', members: 10 }] })
    await expect(
      adaptLiveResponse<unknown>(
        '/api/v1/admin/users',
        {
          items: [
            {
              id: 'user-1',
              displayName: 'Lin Wei',
              email: 'lin@example.com',
              orgNodeId: 'org-1',
              roles: ['Employee'],
              status: 'active',
              lastLoginAt: '2026-12-20T00:00:00Z',
            },
          ],
        },
        request,
      ),
    ).resolves.toMatchObject({ items: [{ name: 'Lin Wei', organization: 'Engineering' }] })
    await expect(
      adaptLiveResponse<unknown>(
        '/api/v1/admin/resources',
        {
          items: [
            {
              id: 'res-1',
              type: 'prompt',
              name: 'Review',
              version: 'v1',
              ownerEmployeeId: 'user-1',
              orgNodeId: 'org-1',
              status: 'published',
              description: 'Review prompt',
              todayInvocationCount: 12,
              successRate: 0.98,
            },
          ],
        },
        request,
      ),
    ).resolves.toMatchObject({ items: [{ name: 'Review', kind: 'prompt', owner: 'Lin Wei', callsToday: 12 }] })
    await expect(
      adaptLiveResponse<unknown>(
        '/api/v1/admin/assets',
        {
          items: [
            {
              id: 'asset-1',
              name: 'Review asset',
              type: 'prompt',
              resourceId: 'res-1',
              resourceVersion: 'v1',
              ownerEmployeeId: 'user-1',
              orgNodeId: 'org-1',
              sharingScope: 'enterprise',
              status: 'active',
              todayInvocationCount: 12,
            },
          ],
        },
        request,
      ),
    ).resolves.toMatchObject({ items: [{ name: 'Review asset', owner: 'Lin Wei', status: 'active' }] })
    await expect(
      adaptLiveResponse<unknown>(
        '/api/v1/admin/devices',
        {
          items: [
            {
              device: {
                id: 'device-1',
                employeeId: 'user-1',
                name: 'Laptop',
                clientType: 'web',
                operatingSystem: 'Windows',
                status: 'active',
                isCurrent: true,
              },
              session: {
                id: 'session-1',
                orgNodeId: 'org-1',
                scope: 'model:invoke telemetry:write',
                expiresAt: '2026-12-20T01:00:00Z',
                lastActivityAt: '2026-12-20T00:00:00Z',
                status: 'active',
                isCurrent: true,
              },
            },
          ],
        },
        request,
      ),
    ).resolves.toMatchObject({
      items: [{ id: 'session-1', deviceId: 'device-1', employee: 'Lin Wei', organization: 'Engineering', client: 'web', current: true, authenticationMethods: [] }],
      metrics: { mfaCoverage: null },
    })
  })

  it('pages by session ID, preserves repeated devices and keeps employee requests scoped', async () => {
    const device = { id: 'device-1', name: 'Laptop', clientType: 'anexCli', status: 'active' }
    const session = {
      id: 'session-1', orgNodeId: 'org-1', scope: 'model:invoke', issuedAt: '2026-12-20T00:00:00Z',
      expiresAt: '2026-12-20T08:00:00Z', lastActivityAt: '2026-12-20T01:00:00Z',
      status: 'active', authenticationMethods: ['pwd'], isCurrent: false,
    }
    const paths: string[] = []
    const employeeRequest = async <T>(path: string): Promise<T> => {
      paths.push(path)
      const items = new URL(path, 'https://anex.internal').searchParams.get('page') === '2'
        ? [{ device, session: { ...session, id: 'session-2', status: 'expired', authenticationMethods: [] } }]
        : [{ device, session }]
      return { items, totalCount: 2 } as T
    }
    const result = await adaptLiveResponse<QueryPage<DeviceView>>('/api/v1/me/devices?pageSize=500', {
      items: [{ device, session }], totalCount: 2,
    }, employeeRequest)
    expect(paths).toEqual(['/api/v1/me/devices?pageSize=1&page=2'])
    expect(result.items).toMatchObject([
      { id: 'session-1', deviceId: 'device-1', status: 'active', authenticationMethods: ['pwd'] },
      { id: 'session-2', deviceId: 'device-1', status: 'expired', authenticationMethods: [] },
    ])
    const repeatedPage = async <T>() => ({ items: [{ device, session }], totalCount: 2 } as T)
    await expect(adaptLiveResponse('/api/v1/me/devices?pageSize=500', {
      items: [{ device, session }], totalCount: 2,
    }, repeatedPage)).rejects.toThrow(/incomplete catalog/i)
  })

  it('maps costs, budgets, quotas and rate limits', async () => {
    await expect(
      adaptLiveResponse<unknown>(
        '/api/v1/admin/costs/summary',
        { currency: 'CNY', estimatedCost: 12, changePercent: 5, cachedTokenSavings: { amount: 2, currency: 'CNY' } },
        request,
      ),
    ).resolves.toMatchObject({ insights: { today: 12, change: 5, cacheSavings: 2 } })
    await expect(
      adaptLiveResponse<unknown>(
        '/api/v1/admin/costs/budgets',
        {
          items: [
            {
              id: 'budget-1',
              orgNodeId: 'org-1',
              totalBudget: { amount: 1000, currency: 'CNY' },
              usedAmount: { amount: 850, currency: 'CNY' },
              remainingAmount: { amount: 150, currency: 'CNY' },
              usagePercent: 85,
              status: 'approachingLimit',
            },
          ],
        },
        request,
      ),
    ).resolves.toMatchObject({ items: [{ organization: 'Engineering', usage: 85, status: 'near-limit' }] })
    await expect(
      adaptLiveResponse<unknown>(
        '/api/v1/admin/quotas',
        {
          items: [
            {
              id: 'quota-1',
              name: 'Tokens',
              subjectType: 'employee',
              subjectId: 'user-1',
              dimension: 'totalTokens',
              limit: 1000,
              period: 'daily',
              overQuotaPolicy: 'deny',
              status: 'active',
            },
          ],
        },
        request,
      ),
    ).resolves.toMatchObject({ items: [{ scope: 'Lin Wei', dimension: 'tokens', overagePolicy: 'reject' }] })
    await expect(
      adaptLiveResponse<unknown>(
        '/api/v1/admin/quotas/rate-limits',
        { items: [{ id: 'rl-1', name: 'Requests', subjectId: 'user-1', requestsPerSecond: 10 }] },
        request,
      ),
    ).resolves.toMatchObject({ rateLimits: [{ dimension: 'requests', limit: 10 }] })
  })

  it('maps security, compliance, alerts and audit records', async () => {
    await expect(
      adaptLiveResponse<unknown>(
        '/api/v1/admin/security/policies',
        { items: [{ name: 'Default', zeroDataRetention: true }] },
        request,
      ),
    ).resolves.toMatchObject({ policies: ['Default'], retention: { securityContextDays: 30, auditDays: 365 } })
    await expect(
      adaptLiveResponse<unknown>(
        '/api/v1/admin/security/compliance/report',
        { standard: 'ISO27001', periodStart: '2026-10-01T00:00:00Z', periodEnd: '2026-12-31T00:00:00Z' },
        request,
      ),
    ).resolves.toMatchObject({ reports: [{ name: 'ISO27001 report', status: 'ready' }] })
    await expect(
      adaptLiveResponse<unknown>(
        '/api/v1/admin/alerts',
        {
          items: [
            {
              id: 'alert-1',
              ruleName: 'Latency',
              category: 'operational',
              severity: 'error',
              status: 'open',
              objectType: 'gateway',
              objectId: 'gateway-1',
              assigneeEmployeeId: 'user-1',
              triggeredAt: '2026-12-20T00:00:00Z',
            },
          ],
        },
        request,
      ),
    ).resolves.toMatchObject({
      items: [{ category: 'runtime', severity: 'critical', status: 'firing', owner: 'Lin Wei' }],
    })
    await expect(
      adaptLiveResponse<unknown>(
        '/api/v1/admin/audit-logs',
        {
          items: [
            {
              id: 'audit-1',
              eventType: 'auth.login',
              occurredAt: '2026-12-20T00:00:00Z',
              actorEmployeeId: 'user-1',
              resourceType: 'Session',
              resourceId: 'session-1',
              result: 'succeeded',
              traceId: 'trace-1',
              signatureOrHash: 'hash',
              category: 'authentication',
            },
          ],
        },
        request,
      ),
    ).resolves.toMatchObject({
      items: [{ actor: 'Lin Wei', result: 'success', integrity: 'verified', type: 'management' }],
    })
  })

  it('maps developer portal, settings, releases and diagnostics', async () => {
    await expect(
      adaptLiveResponse<unknown>(
        '/api/v1/admin/developer-portal',
        {
          openApiUrl: '/openapi/v1.json',
          models: [],
          workloads: [],
          calls: [],
          commands: ['anex login'],
          protocols: ['OpenAI Responses'],
        },
        request,
      ),
    ).resolves.toMatchObject({
      commands: ['anex login'],
      protocols: [{ name: 'OpenAI Responses', path: '/v1/responses' }],
    })
    await expect(
      adaptLiveResponse<unknown>(
        '/api/v1/admin/settings',
        {
          runtime: { logLevel: 'Information', operatingMode: 'normal' },
          organizationSync: { source: 'HrApi', frequency: 'Daily', authenticationMethod: 'bearer' },
          security: {
            retention: { rawPromptRetention: 'None', securityContextRetentionDays: 30, auditRetentionDays: 365 },
            accessTokenMinutes: 15,
            refreshTokenHours: 8,
          },
          notifications: { channels: [] },
          keyManagement: { enabled: false },
        },
        request,
      ),
    ).resolves.toMatchObject({ logLevel: 'Information', promptRetention: 'none', accessTokenMinutes: 15 })
    await expect(
      adaptLiveResponse<unknown>(
        '/api/v1/admin/config-releases',
        {
          items: [
            {
              id: 'release-1',
              configVersionId: 'version-1',
              status: 'published',
              createdBy: 'admin',
              createdAt: '2026-12-20T00:00:00Z',
            },
          ],
        },
        request,
      ),
    ).resolves.toMatchObject({ items: [{ status: 'published', author: 'admin' }] })
    await expect(
      adaptLiveResponse<unknown>(
        '/api/v1/admin/config-releases/diagnostics',
        {
          serviceHealthy: true,
          configurationLoaded: true,
          activeVersion: 2,
          instances: [
            { instanceId: 'node-1', healthy: true, activeVersion: 2, lastHeartbeatAt: '2026-12-20T00:00:00Z' },
          ],
          errors: [],
          checkedAt: '2026-12-20T00:00:00Z',
        },
        request,
      ),
    ).resolves.toMatchObject({
      items: [
        { service: 'Gateway API', status: 'healthy' },
        { service: 'Configuration', status: 'healthy' },
        { service: 'node-1', status: 'healthy' },
      ],
    })
  })

  it('maps employee workspace, usage, approvals, quotas and devices', async () => {
    await expect(
      adaptLiveResponse<unknown>(
        '/api/v1/me/workspace',
        { workspace_id: 'ws-1', workspace_name: 'repo', project_code: 'P-1', last_seen_at: '2026-12-20T00:00:00Z' },
        request,
      ),
    ).resolves.toMatchObject({ name: 'repo', status: 'healthy' })
    await expect(
      adaptLiveResponse<unknown>(
        '/api/v1/me/usage',
        {
          items: [
            {
              id: 'call-1',
              traceId: 'trace-1',
              occurredAt: '2026-12-20T00:00:00Z',
              logicalModel: 'aurora',
              status: 'succeeded',
              durationMilliseconds: 820,
              usage: { totalTokens: 1200 },
              cost: { amount: 0.12, currency: 'CNY' },
            },
          ],
        },
        request,
      ),
    ).resolves.toMatchObject({ items: [{ resource: 'aurora', type: 'model', status: 'success' }] })
    await expect(
      adaptLiveResponse<unknown>(
        '/api/v1/me/approval-events',
        {
          items: [
            {
              eventId: 'event-1',
              sourceApprovalId: 'approval-1',
              toolName: 'shell',
              status: 'approved',
              approverId: 'user-1',
              requestedAt: '2026-12-20T00:00:00Z',
              traceId: 'trace-1',
              signatureOrHash: 'hash',
            },
          ],
        },
        request,
      ),
    ).resolves.toMatchObject({ items: [{ tool: 'shell', result: 'approved', integrity: 'reported' }] })
    await expect(
      adaptLiveResponse<unknown>(
        '/v1/approval-events?traceId=trace-2&page=1',
        {
          totalCount: 1,
          items: [{
            eventId: 'event-2', employeeId: 'user-1', employeeName: 'Lin Wei', sourceApprovalId: 'approval-2', traceId: 'trace-2',
            toolName: 'publish', mcpServer: 'docs', mcpTool: 'write', status: 'revoked', approverId: 'reviewer',
            requestedAt: '2026-12-20T00:00:00Z', resolvedAt: '2026-12-20T00:01:00Z', reason: 'Access changed',
            sourceSystem: 'code-cli', sourcePolicyId: 'publish', sourcePolicyVersion: 'v2', signatureOrHash: 'reported-hash',
          }],
        },
        request,
      ),
    ).resolves.toMatchObject({ total: 1, items: [{
      result: 'revoked', employee: 'Lin Wei', sourceSystem: 'code-cli', sourcePolicyId: 'publish', sourcePolicyVersion: 'v2',
      approver: 'reviewer', reason: 'Access changed', integrity: 'reported',
    }] })
    await expect(
      adaptLiveResponse<unknown>(
        '/api/v1/me/quotas',
        {
          items: [
            {
              quotaId: 'quota-1',
              subjectType: 'employee',
              dimension: 'totalTokens',
              limit: 1000,
              used: 250,
              usagePercent: 25,
              periodStart: '2026-12-01T00:00:00Z',
              periodEnd: '2027-01-01T00:00:00Z',
              status: 'normal',
            },
          ],
        },
        request,
      ),
    ).resolves.toMatchObject({ quotas: [{ subjectType: 'employee', dimension: 'tokens', used: 250, total: 1000 }] })
    await expect(
      adaptLiveResponse<unknown>(
        '/api/v1/me/devices',
        {
          items: [
            {
              device: {
                id: 'device-1',
                employeeId: 'user-1',
                name: 'Laptop',
                clientType: 'web',
                operatingSystem: 'Windows',
                status: 'active',
                isCurrent: true,
              },
              session: {
                id: 'session-1',
                orgNodeId: 'org-1',
                scope: 'model:invoke',
                expiresAt: '2026-12-20T01:00:00Z',
                lastActivityAt: '2026-12-20T00:00:00Z',
                status: 'active',
                isCurrent: true,
              },
            },
          ],
        },
        request,
      ),
    ).resolves.toMatchObject({ items: [{ device: 'Laptop · Windows', current: true }] })
  })

  it('returns unknown payloads unchanged for unhandled endpoints', async () => {
    const payload = { items: [{ id: '1' }] }
    await expect(adaptLiveResponse<unknown>('/api/v1/unknown', payload, request)).resolves.toBe(payload)
  })

  it('passes through scoped API key summaries without secrets', async () => {
    const payload = {
      items: [
        {
          id: 'key-1',
          name: 'CI key',
          keyPrefix: 'anx_sk_8f2c1a4d',
          scopes: ['model:invoke', 'model:read'],
          status: 'active',
        },
      ],
      totalCount: 1,
    }
    await expect(adaptLiveResponse<unknown>('/api/v1/me/api-keys', payload, request)).resolves.toBe(payload)
  })

  it('maps employee overview data without company routing or cost details', async () => {
    const employeeRequest = async <T>(path: string): Promise<T> => {
      if (path === '/api/v1/me/models')
        return {
          items: [
            {
              id: 'model-1',
              logicalName: 'aurora',
              upstreamModelId: 'aurora',
              supplierId: 'sup-1',
              protocol: 'openAiResponses',
              capabilities,
              status: 'active',
              successRate: 1,
              averageLatencyMilliseconds: 820,
            },
          ],
        } as T
      if (path === '/api/v1/me/devices') return { items: [] } as T
      if (path === '/api/v1/me/budgets')
        return {
          items: [
            {
              id: 'budget-1',
              orgNodeId: 'org-1',
              totalBudget: { amount: 1000, currency: 'CNY' },
              usedAmount: { amount: 250, currency: 'CNY' },
              remainingAmount: { amount: 750, currency: 'CNY' },
              usagePercent: 25,
              status: 'normal',
            },
          ],
        } as T
      if (path === '/api/v1/me/usage')
        return {
          items: [
            {
              id: 'call-1',
              traceId: 'trace-1',
              occurredAt: '2026-12-20T00:00:00Z',
              logicalModel: 'aurora',
              status: 'succeeded',
              durationMilliseconds: 820,
              usage: { totalTokens: 1200 },
              cost: { amount: 0.12, currency: 'CNY' },
            },
          ],
        } as T
      return { items: [] } as T
    }
    const result = await adaptLiveResponse<EmployeeOverviewView>(
      '/api/v1/me',
      {
        user: { displayName: 'Lin Wei', orgNodeId: 'org-1' },
        workspace: {
          workspace_id: 'ws-1',
          workspace_name: 'repo',
          project_code: 'P-1',
          last_seen_at: '2026-12-20T00:00:00Z',
        },
        availableModelCount: 1,
        quotaUsage: [{ used: 1200 }],
        recentCalls: [],
      },
      employeeRequest,
    )
    expect(result.metrics).toMatchObject({
      tokensToday: 1200,
      costToday: 0.12,
      budgetRemaining: 75,
      availableModels: 1,
    })
    expect(result.session).toEqual({ client: '', device: '', status: 'Not reported' })
    expect(result).not.toHaveProperty('companyRoutes')
    expect(result).not.toHaveProperty('upstreamSuppliers')
  })
  it('maps admin identity provider metadata without exposing client secrets', async () => {
    const result = await adaptLiveResponse<QueryPage<IdentityProviderView>>(
      '/api/v1/admin/identity-providers',
      {
        items: [
          {
            id: 'corp-sso',
            displayName: 'Corporate SSO',
            kind: 'Oidc',
            clientId: 'anex-web',
            secretConfigured: true,
            authority: 'https://idp.example',
            scopes: 'openid profile email',
            enabled: true,
            sortOrder: 0,
            tenantRestriction: 'tenant-1',
            subjectClaim: 'sub',
            emailClaim: 'email',
            displayNameClaim: 'name',
            createdAt: '2026-12-20T00:00:00Z',
            updatedAt: '2026-12-21T00:00:00Z',
          },
          {
            id: 'feishu',
            displayName: 'Feishu',
            kind: 'Feishu',
            clientId: 'app-id',
            secretConfigured: false,
            authority: null,
            scopes: null,
            enabled: false,
            sortOrder: 1,
            tenantRestriction: null,
            subjectClaim: null,
            emailClaim: null,
            displayNameClaim: null,
            createdAt: '2026-12-20T00:00:00Z',
            updatedAt: '2026-12-20T00:00:00Z',
          },
        ],
        totalCount: 2,
      },
      request,
    )
    expect(result.total).toBe(2)
    expect(result.items[0]).toMatchObject({
      id: 'corp-sso',
      secretConfigured: true,
      enabled: true,
      authority: 'https://idp.example',
      tenantRestriction: 'tenant-1',
      subjectClaim: 'sub',
      emailClaim: 'email',
      displayNameClaim: 'name',
    })
    expect(result.items[1]).toMatchObject({
      id: 'feishu',
      secretConfigured: false,
      enabled: false,
      authority: null,
      scopes: null,
      tenantRestriction: null,
      subjectClaim: null,
      emailClaim: null,
      displayNameClaim: null,
    })
  })

})

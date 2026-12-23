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
// Modified to add scoped API key authentication (2026-12-23).
// Modified for organization and user CRUD (2026-12-23).

import { describe, expect, it } from 'vitest'
import {
  apiKeyCreateRequest,
  organizationMoveRequest,
  organizationRequest,
  organizationUpdateRequest,
  portalTestRequest,
  resourceRequest,
  routeDefinitionRequest,
  securityPolicyRequest,
  settingsRequest,
  supplierRequest,
  userCreateRequest,
  userUpdateRequest,
  workloadRequest,
} from './payloads'
import type { OrganizationFormValues, SettingsFormValues, SupplierFormValues, UserFormValues } from '../forms/schemas'
import type { DagEdge, DagNode, RouteGraphView } from './view-models'

const reliability: RouteGraphView['reliability'] = {
  retries: 3,
  connectionTimeout: 8,
  firstTokenTimeout: 20,
  circuitBreaker: 5,
  circuitBreakerMinimumSamples: 20,
  idleTimeout: 30,
  totalTimeout: 120,
  healthCheckInterval: 30,
  removeUnhealthyUpstreams: true,
  maxConcurrentRequests: 100,
  queueCapacity: 100,
  degradation: 'backup → cache → explicit error',
  degradationOrder: ['backup', 'cache', 'explicit error'],
}

describe('supplierRequest', () => {
  it('sends a write-only secret instead of storing it as a credential reference', () => {
    const values: SupplierFormValues = {
      name: 'Supplier',
      protocol: 'openai',
      endpoint: 'https://supplier.example/v1',
      region: 'cn-east',
      credential: 'write-only-secret',
    }
    const request = supplierRequest(values)
    expect(request.credentialSecret).toBe('write-only-secret')
    expect(request.credentialReference).toBeNull()
  })
})

describe('apiKeyCreateRequest', () => {
  it('sends scoped API key metadata without a plaintext secret', () => {
    const request = apiKeyCreateRequest({
      name: 'CI key',
      scopes: ['model:invoke', 'model:read'],
      expiresAt: '2027-03-23T23:59:59Z',
    })
    expect(request).toEqual({
      name: 'CI key',
      scopes: ['model:invoke', 'model:read'],
      expiresAt: '2027-03-23T23:59:59Z',
      workloadIdentityId: null,
    })
  })
})

describe('organization and user requests', () => {
  const organization: OrganizationFormValues = {
    name: 'AI Platform',
    code: 'AIPLAT',
    parentId: 'org-root',
    managerEmployeeId: 'user-1',
    sortOrder: 20,
    active: true,
  }
  const user: UserFormValues = {
    displayName: 'Ada Lovelace',
    email: 'ada@anex.invalid',
    orgNodeId: 'org-root',
    roleIds: ['role-employee'],
    active: true,
  }

  it('maps organization create, update and move payloads', () => {
    expect(organizationRequest(organization)).toEqual({
      parentId: 'org-root',
      name: 'AI Platform',
      code: 'AIPLAT',
      managerEmployeeId: 'user-1',
      sortOrder: 20,
      inheritancePolicy: null,
    })
    expect(organizationRequest({ ...organization, code: '  ', managerEmployeeId: '' })).toMatchObject({
      code: null,
      managerEmployeeId: null,
    })
    expect(organizationUpdateRequest({ ...organization, active: false })).toEqual({
      name: 'AI Platform',
      code: 'AIPLAT',
      managerEmployeeId: 'user-1',
      sortOrder: 20,
      status: 'disabled',
      inheritancePolicy: null,
    })
    expect(organizationMoveRequest({ parentId: 'org-platform', sortOrder: 5 })).toEqual({
      parentId: 'org-platform',
      sortOrder: 5,
      expectedVersion: 0,
    })
  })

  it('maps user create and update payloads with role ids and status', () => {
    expect(userCreateRequest(user)).toEqual({
      employeeNumber: null,
      displayName: 'Ada Lovelace',
      email: 'ada@anex.invalid',
      orgNodeId: 'org-root',
      roleIds: ['role-employee'],
      status: 'active',
    })
    expect(userUpdateRequest({ ...user, active: false, roleIds: ['role-employee', 'role-organization-admin'] })).toEqual({
      displayName: 'Ada Lovelace',
      email: 'ada@anex.invalid',
      orgNodeId: 'org-root',
      roleIds: ['role-employee', 'role-organization-admin'],
      status: 'disabled',
    })
  })
})

describe('routeDefinitionRequest', () => {
  it('persists editable nodes and edges without synthetic gateway data', () => {
    const nodes: DagNode[] = [
      { id: 'gateway', kind: 'gateway', label: 'Anex Gateway' },
      { id: 'model', kind: 'model', label: 'aurora', modelId: 'model-1' },
      { id: 'strategy', kind: 'strategy', label: 'Lowest cost', strategy: 'lowest-cost' },
    ]
    const edges: DagEdge[] = [
      { id: 'gateway-edge', source: 'gateway', target: 'model', weight: 100 },
      {
        id: 'edge',
        source: 'model',
        target: 'strategy',
        weight: 100,
        storedWeight: 1,
        conditions: [{ kind: 'requestTag', operator: 'equals', field: 'workload', value: 'core' }],
      },
    ]

    const request = routeDefinitionRequest({ name: 'enterprise-route', version: 42, nodes, edges, reliability })

    expect(request.expectedVersion).toBe(42)
    expect(request.nodes).toHaveLength(2)
    expect(request.nodes[1].strategy).toBe('lowestCost')
    expect(request.edges).toHaveLength(1)
    expect(request.edges[0].weight).toBe(1)
    expect(request.edges[0].conditions?.[0].kind).toBe('requestTag')
    expect(request.reliability).toMatchObject({
      maxRetries: 3,
      connectTimeoutMilliseconds: 8000,
      firstTokenTimeoutMilliseconds: 20000,
      healthCheckIntervalSeconds: 30,
      removeUnhealthyUpstreams: true,
    })
  })

  it('submits the edited retention values and precedence flag', () => {
    const values: SettingsFormValues = {
      environment: 'Production',
      logLevel: 'Information',
      syncSource: 'HR',
      syncFrequency: 'daily',
      promptRetention: 'security-events',
      securityRetentionDays: 45,
      auditRetentionDays: 400,
      accessTokenMinutes: 15,
      refreshTokenHours: 8,
    }
    const request = settingsRequest(values, { zeroDataRetentionPrecedence: false })
    expect(request.security.retention).toMatchObject({
      rawPromptRetention: 'securityEvents',
      rawResponseRetention: 'securityEvents',
      securityContextRetentionDays: 45,
      auditRetentionDays: 400,
      zeroDataRetentionPrecedence: false,
    })
  })

  it('maps selected security, workload and resource options to request fields', () => {
    expect(securityPolicyRequest({ name: 'Injection guard', type: 'injection' })).toMatchObject({
      contentInspectionEnabled: false,
      promptInjectionProtectionEnabled: true,
      toolCallControlEnabled: false,
      outputComplianceEnabled: false,
    })
    expect(
      workloadRequest({ name: 'billing', owner: 'emp-1', organization: 'org-1', quota: 1000, auth: 'signed' })
        .authenticationMethods,
    ).toEqual(['signedRequest'])
    const resource = resourceRequest({
      name: 'Review agent',
      id: '',
      owner: 'org-1',
      version: 'v1',
      description: '',
      kind: 'agent',
      status: 'published',
      configuration: { defaultModel: 'aurora-4.1' },
    })
    expect(resource.status).toBe('published')
    expect(resource.configuration).toEqual({ defaultModel: 'aurora-4.1' })
  })

  it('builds native developer portal requests for each protocol', () => {
    expect(portalTestRequest('openai', 'aurora', 'hello')).toMatchObject({
      path: '/v1/chat/completions',
      body: { model: 'aurora', messages: [{ role: 'user', content: 'hello' }] },
    })
    expect(portalTestRequest('responses', 'aurora', 'hello')).toMatchObject({
      path: '/v1/responses',
      body: { model: 'aurora', input: 'hello' },
    })
    expect(portalTestRequest('anthropic', 'aurora', 'hello')).toMatchObject({
      path: '/v1/messages',
      body: { model: 'aurora', max_tokens: 1024, messages: [{ role: 'user', content: 'hello' }] },
    })
  })

  it('maps runtime, notification and key management overrides', () => {
    const values: SettingsFormValues = {
      environment: 'Production',
      logLevel: 'Information',
      syncSource: 'HR',
      syncFrequency: 'daily',
      promptRetention: 'none',
      securityRetentionDays: 30,
      auditRetentionDays: 365,
      accessTokenMinutes: 15,
      refreshTokenHours: 8,
    }
    const request = settingsRequest(values, {
      internalBaseUrl: 'https://gateway.example',
      debugMode: true,
      notificationChannels: ['Email', 'WeCom'],
      defaultRecipientEmployeeIds: ['emp-1'],
      vaultEnabled: true,
      credentialReference: 'anex://production',
      observabilityEnabled: true,
      otlpEndpoint: 'https://collector.example:4317',
    })
    expect(request.runtime).toMatchObject({ internalBaseUrl: 'https://gateway.example', debugMode: true })
    expect(request.notifications.channels.map((channel) => channel.type)).toEqual(['email', 'weCom'])
    expect(request.notifications.defaultRecipientEmployeeIds).toEqual(['emp-1'])
    expect(request.keyManagement).toMatchObject({ provider: 'external', enabled: true, credentialReference: 'anex://production' })
    expect(request.observability).toMatchObject({ enabled: true, otlpEndpoint: 'https://collector.example:4317' })
  })
})

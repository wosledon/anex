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
// Modified to check stable catalog IDs across personal route updates (2026-12-31).
// Modified to verify personal supplier native protocols and price payloads (2026-12-31).
// Modified to preserve null supplier regions on edits (2026-12-31).

import { describe, expect, it } from 'vitest'
import {
  personalRouteRequest,
  personalSupplierRequest,
  quotaRequest,
  resourceRequest,
  routeDefinitionRequest,
  securityPolicyRequest,
  supplierRequest,
  workloadRequest,
} from './payloads'
import type { PersonalRouteFormValues, PersonalSupplierFormValues, QuotaFormValues, SupplierFormValues } from '../forms/schemas'
import type { RouteGraphView } from './view-models'

const reliability: RouteGraphView['reliability'] = {
  retries: 0,
  connectionTimeout: 5,
  firstTokenTimeout: 10,
  circuitBreaker: 5,
  circuitBreakerMinimumSamples: 10,
  idleTimeout: 10,
  totalTimeout: 60,
  healthCheckInterval: 30,
  removeUnhealthyUpstreams: true,
  maxConcurrentRequests: 10,
  queueCapacity: 10,
  degradation: 'backup → error',
  degradationOrder: ['backup', 'error'],
}

const supplier: SupplierFormValues = {
  name: 'Supplier',
  protocol: 'openai',
  endpoint: 'https://supplier.example/v1',
  region: 'cn',
  credential: 'secret-value',
}

const personalSupplier: PersonalSupplierFormValues = {
  ...supplier,
  authenticationMethod: 'bearerToken',
  enabled: true,
  dataPolicyAccepted: true,
  models: [
    { modelId: 'chat', inputPrice: 0, outputPrice: 2, cachedInputPrice: 0, currency: 'USD' },
    { modelId: 'local', inputPrice: null, outputPrice: null, cachedInputPrice: null, currency: 'JPY' },
  ],
}

const quota: QuotaFormValues = {
  scope: 'emp-1',
  dimension: 'requests',
  limit: 100,
  period: 'day',
  overagePolicy: 'reject',
}

const route: PersonalRouteFormValues = {
  name: 'Route',
  modelId: 'catalog-1',
  strategy: 'priority',
  primarySupplierId: 'supplier-1',
  primaryModel: 'upstream-1',
  enabled: true,
}

describe('payload option mapping', () => {
  it.each([
    ['openai', 'openAiChatCompletions'],
    ['openai-responses', 'openAiResponses'],
    ['anthropic', 'anthropicMessages'],
  ] as const)('creates a native %s supplier and preserves connection settings on edit', (protocol, expected) => {
    const values = { ...personalSupplier, protocol }
    expect(personalSupplierRequest(values)).toMatchObject({
      protocol: expected, authenticationMethod: 'bearerToken', region: 'cn',
      models: [
        { modelId: 'chat', price: { inputPerMillionTokens: 0, outputPerMillionTokens: 2, cachedInputPerMillionTokens: 0, currency: 'USD' } },
        { modelId: 'local', price: null },
      ],
    })
    const update = personalSupplierRequest({ ...values, credential: '', enabled: false }, true)
    expect(update).toMatchObject({ authenticationMethod: 'bearerToken', region: 'cn', secret: null, status: 'inactive' })
    expect(update).not.toHaveProperty('protocol')
    expect(personalSupplierRequest({ ...values, region: null }, true)).toHaveProperty('region', null)
    expect(personalSupplierRequest({ ...values, region: null })).toHaveProperty('region', 'personal')
  })

  it.each([
    ['priority', 'priority'],
    ['weighted', 'weighted'],
    ['lowest-cost', 'lowestCost'],
    ['lowest-latency', 'lowestLatency'],
    ['affinity', 'affinity'],
    [undefined, 'priority'],
  ])('maps route strategy %s to %s', (strategy, expected) => {
    const request = routeDefinitionRequest({
      name: 'route',
      version: 1,
      nodes: [{ id: 'strategy', kind: 'strategy', label: 'Strategy', strategy }],
      edges: [],
      reliability,
    })
    expect(request.nodes[0].strategy).toBe(expected)
  })

  it.each(['openai', 'openai-responses', 'anthropic'] as const)('maps supplier protocol %s', (protocol) => {
    expect(supplierRequest({ ...supplier, protocol }).protocol).toBe(
      protocol === 'openai' ? 'openAiChatCompletions' : protocol === 'openai-responses' ? 'openAiResponses' : 'anthropicMessages',
    )
  })

  it.each([
    ['content', { contentInspectionEnabled: true, promptInjectionProtectionEnabled: false, toolCallControlEnabled: false, outputComplianceEnabled: false }],
    ['tool-control', { contentInspectionEnabled: false, promptInjectionProtectionEnabled: false, toolCallControlEnabled: true, outputComplianceEnabled: false }],
    ['output-compliance', { contentInspectionEnabled: false, promptInjectionProtectionEnabled: false, toolCallControlEnabled: false, outputComplianceEnabled: true }],
  ])('maps security policy type %s', (type, expected) => {
    expect(securityPolicyRequest({ name: 'Policy', type })).toMatchObject(expected)
  })

  it.each([
    ['mtls', 'mutualTls'],
    ['signed', 'signedRequest'],
    ['token', 'shortLivedToken'],
  ])('maps workload authentication %s', (auth, expected) => {
    expect(workloadRequest({ name: 'Workload', owner: 'emp-1', organization: 'org-1', quota: 100, auth }).authenticationMethods).toEqual([expected])
  })

  it('maps MCP resources and draft defaults', () => {
    const request = resourceRequest({ name: 'MCP', id: '', owner: 'org-1', version: 'v1', description: '', kind: 'mcp' })
    expect(request.type).toBe('mcpServer')
    expect(request.status).toBe('draft')
    expect(request.configuration).toBeNull()
  })

  it.each([
    ['requests', 'requests'],
    ['tokens', 'totalTokens'],
    ['concurrency', 'concurrentRequests'],
    ['calls', 'calls'],
  ] as const)('maps quota dimension %s', (dimension, expected) => {
    expect(quotaRequest({ ...quota, dimension }).dimension).toBe(expected)
  })

  it.each([
    ['reject', 'deny'],
    ['read-only', 'readOnly'],
    ['notify-and-allow', 'notifyThenAllow'],
    ['queue', 'queue'],
    ['degrade', 'degrade'],
  ] as const)('maps overage policy %s', (overagePolicy, expected) => {
    expect(quotaRequest({ ...quota, overagePolicy }).overQuotaPolicy).toBe(expected)
  })

  it.each([
    ['priority', 'priority'],
    ['lowest-cost', 'lowestCost'],
    ['lowest-latency', 'lowestLatency'],
  ] as const)('maps personal route strategy %s', (strategy, expected) => {
    expect(personalRouteRequest({ ...route, strategy }).strategy).toBe(expected)
  })

  it('sends the selected catalog ID on creation and preserves the binding on update', () => {
    expect(personalRouteRequest(route)).toMatchObject({ modelId: 'catalog-1', modelName: 'Route', primaryModelId: 'upstream-1' })
    const request = personalRouteRequest({ ...route, enabled: false }, true)
    expect(request).not.toHaveProperty('modelId')
    expect(request.status).toBe('inactive')
  })
})

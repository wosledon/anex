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
// Modified to verify the selected catalog ID for personal routes (2026-12-31).
// Modified to cover personal supplier model and credential validation (2026-12-31).

import { describe, expect, it } from 'vitest'
import { personalRouteSchema, personalSupplierCreateSchema, personalSupplierSchema, quotaSchema, alertRuleSchema, supplierModelSchema } from './schemas'

const route = {
  name: 'Coding',
  modelId: 'em-3',
  strategy: 'priority',
  primarySupplierId: 'default',
  primaryModel: 'atlas-code-70b',
  backupSupplierId: '',
  backupModel: '',
  enabled: true,
}

describe('frontend form schemas', () => {
  it('requires supplier connection and model mapping fields together', () => {
    const catalog = {
      name: 'Northstar',
      supplierProtocol: 'openai',
      protocol: 'openai-responses',
      modelName: 'Northstar reasoning',
      endpoint: 'https://northstar.example/v1',
      region: 'cn-east',
      credential: '',
      code: 'northstar-model',
      contextLength: 128000,
      capabilities: ['text'],
      inputPrice: 1,
      outputPrice: 2,
      currency: 'USD',
      status: 'active',
    }
    expect(supplierModelSchema.safeParse(catalog).success).toBe(true)
    expect(supplierModelSchema.safeParse({ ...catalog, endpoint: '' }).success).toBe(false)
    expect(supplierModelSchema.safeParse({ ...catalog, modelName: '' }).success).toBe(false)
  })

  it('accepts a personal route without organization conditions', () => {
    expect(personalRouteSchema.safeParse(route).success).toBe(true)
  })

  it('requires a backup model when a backup supplier is selected', () => {
    const result = personalRouteSchema.safeParse({ ...route, backupSupplierId: 'personal' })
    expect(result.success).toBe(false)
    if (!result.success) expect(result.error.issues.some((issue) => issue.path[0] === 'backupModel')).toBe(true)
  })

  it('requires personal supplier policy confirmation and at least one model', () => {
    const supplier = {
      name: 'Private',
      protocol: 'openai',
      endpoint: 'https://private.example/v1',
      region: 'personal',
      authenticationMethod: 'apiKeyHeader',
      credential: 'secret-value',
      models: [],
      dataPolicyAccepted: false,
      enabled: true,
    }
    const result = personalSupplierSchema.safeParse(supplier)
    expect(result.success).toBe(false)
    expect(
      personalSupplierSchema.safeParse({
        ...supplier,
        models: [
          { modelId: 'private-model', inputPrice: null, outputPrice: null, cachedInputPrice: null, currency: 'CNY' },
        ],
        dataPolicyAccepted: true,
      }).success,
    ).toBe(true)
    expect(
      personalSupplierSchema.safeParse({
        ...supplier,
        models: [{ modelId: 'private-model', inputPrice: 1, outputPrice: null, cachedInputPrice: null, currency: 'USD' }],
        dataPolicyAccepted: true,
      }).success,
    ).toBe(false)
    expect(
      personalSupplierSchema.safeParse({
        ...supplier,
        models: [
          { modelId: 'private-model', inputPrice: 1, outputPrice: 2, cachedInputPrice: 0.5, currency: 'USD' },
        ],
        dataPolicyAccepted: true,
      }).success,
    ).toBe(true)
  })

  it('requires a new supplier credential and rejects duplicate model IDs after trimming', () => {
    const model = { modelId: 'Reasoner', inputPrice: 0, outputPrice: 0, cachedInputPrice: 0, currency: 'JPY' }
    const supplier = {
      name: 'Research', protocol: 'openai-responses', endpoint: 'http://127.0.0.1:8787/v1',
      authenticationMethod: 'bearerToken', region: 'personal', credential: '',
      models: [model], enabled: true, dataPolicyAccepted: true,
    }
    expect(personalSupplierSchema.safeParse(supplier).success).toBe(true)
    expect(personalSupplierCreateSchema.safeParse(supplier).success).toBe(false)
    expect(personalSupplierCreateSchema.safeParse({ ...supplier, credential: 'test-only' }).success).toBe(true)
    expect(personalSupplierSchema.safeParse({ ...supplier, endpoint: 'file:///invalid' }).success).toBe(false)
    const duplicate = personalSupplierSchema.safeParse({ ...supplier, models: [model, { ...model, modelId: ' reasoner ' }] })
    expect(duplicate.error?.issues).toContainEqual(expect.objectContaining({ path: ['models', 1, 'modelId'] }))
  })

  it('rejects non-positive quotas and permits explicit notification-then-allow', () => {
    expect(
      quotaSchema.safeParse({ scope: 'team', dimension: 'tokens', limit: 0, period: 'month', overagePolicy: 'reject' })
        .success,
    ).toBe(false)
    expect(
      quotaSchema.safeParse({
        scope: 'team',
        dimension: 'tokens',
        limit: 1000,
        period: 'month',
        overagePolicy: 'notify-and-allow',
      }).success,
    ).toBe(true)
  })

  it('requires at least one alert notification channel', () => {
    expect(
      alertRuleSchema.safeParse({
        name: 'Latency',
        category: 'runtime',
        metric: 'p95',
        threshold: 1000,
        durationMinutes: 5,
        severity: 'warning',
        channels: [],
      }).success,
    ).toBe(false)
  })
})

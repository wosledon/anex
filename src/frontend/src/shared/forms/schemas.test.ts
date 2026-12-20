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

import { describe, expect, it } from 'vitest'
import { personalRouteSchema, personalSupplierSchema, quotaSchema, alertRuleSchema } from './schemas'

const route = {
  name: 'Coding',
  modelCode: 'atlas-code-70b',
  strategy: 'priority',
  primarySupplierId: 'default',
  primaryModel: 'atlas-code-70b',
  backupSupplierId: '',
  backupModel: '',
  enabled: true,
}

describe('frontend form schemas', () => {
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
      credential: 'secret-value',
      models: [],
      dataPolicyAccepted: false,
      enabled: true,
    }
    const result = personalSupplierSchema.safeParse(supplier)
    expect(result.success).toBe(false)
    expect(
      personalSupplierSchema.safeParse({ ...supplier, models: ['private-model'], dataPolicyAccepted: true }).success,
    ).toBe(true)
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

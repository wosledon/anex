// Copyright 2026 Anex contributors
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
// Modified to cover bilingual search, model status and native protocol handling (2026-12-31).

import { describe, expect, it } from 'vitest'
import type { EmployeeModelView } from '../shared/api/view-models'
import { translate } from '../shared/i18n'
import { capabilityLabel, matchesModel, modelCategories, modelReadiness } from './model-center'

const model: EmployeeModelView = {
  id: 'stable-id', name: 'Everyday assistant', code: 'code-reason-decoy', protocol: 'openai-responses',
  description: '', capabilities: ['text', 'tools', 'structured_output'], contextLength: 64000,
  health: 'healthy', successRate: 99, latency: 200, status: 'active',
}

describe('employee model discovery', () => {
  it('uses capabilities and use cases instead of inferring categories from model codes', () => {
    expect(modelCategories(model)).toEqual(['general'])
    const coding = { ...model, code: 'opaque', description: 'Everyday coding and operational tasks.' }
    const reasoning = { ...coding, capabilities: [...coding.capabilities, 'reasoning'], description: '复杂规划、编程与推理' }
    expect(modelCategories(coding)).toEqual(['code'])
    expect(modelCategories(reasoning)).toEqual(['code', 'reasoning'])
    expect(matchesModel(coding, '  PROGRAMMING  ', 'code', translate)).toBe(false)
    expect(matchesModel(coding, ' TOOL calling ', 'reasoning', translate)).toBe(false)
    expect(matchesModel(coding, '结构化输出', 'code', (key) => translate(key, 'zh-CN'))).toBe(true)
    expect(matchesModel(reasoning, '推理', 'reasoning', (key) => translate(key, 'zh-CN'))).toBe(true)
    expect(capabilityLabel('structured_output')).toBe('Structured output')
  })

  it('separates permission to run a paid test from health warnings', () => {
    expect(modelReadiness(model)).toMatchObject({ label: 'Ready to test', canTest: true })
    expect(modelReadiness({ ...model, health: 'degraded' })).toMatchObject({ label: 'Degraded', canTest: true })
    for (const unavailable of [
      { ...model, health: 'unhealthy' as const },
      { ...model, status: 'maintenance' as const },
      { ...model, status: 'disabled' as const },
      { ...model, protocol: undefined },
    ]) {
      expect(modelReadiness(unavailable)).toMatchObject({ canTest: false, detail: expect.any(String) })
    }
  })
})

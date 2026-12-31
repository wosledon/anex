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
// Modified to separate employee model discovery, readiness and route eligibility (2026-12-31).

import type { EmployeeModelView } from '../shared/api/view-models'

export const categoryLabels = { general: 'General', code: 'Coding', reasoning: 'Reasoning' }
export type ModelCategory = keyof typeof categoryLabels

const modelProtocolLabels = {
  openai: 'OpenAI Chat Completions',
  'openai-responses': 'OpenAI Responses',
  anthropic: 'Anthropic Messages',
  embeddings: 'Embeddings',
  rerank: 'Rerank',
}

export function modelProtocolLabel(model: EmployeeModelView) {
  return model.protocol && Object.hasOwn(modelProtocolLabels, model.protocol) ? modelProtocolLabels[model.protocol] : undefined
}

const capabilityLabels: Record<string, string> = {
  text: 'Text',
  vision: 'Vision',
  multimodal: 'Multimodal',
  tools: 'Tool calling',
  'structured-output': 'Structured output',
  embedding: 'Embedding',
  rerank: 'Rerank',
  audio: 'Audio',
  code: 'Coding',
  reasoning: 'Reasoning',
}

export function capabilityLabel(value: string) {
  const key = value.trim().toLowerCase().replaceAll('_', '-')
  return Object.hasOwn(capabilityLabels, key) ? capabilityLabels[key] : value
}

export function modelCategories(model: EmployeeModelView): ModelCategory[] {
  const signals = [...model.capabilities, model.description ?? ''].join(' ').replaceAll('_', ' ').toLowerCase()
  const categories: ModelCategory[] = []
  if (/\b(cod(e|ing)|programming|software development)\b|代码|编程|编码/.test(signals)) categories.push('code')
  if (/\b(reason(ing|er)?|thinking|chain-of-thought)\b|推理|思考/.test(signals)) categories.push('reasoning')
  return categories.length ? categories : ['general']
}

export function matchesModel(model: EmployeeModelView, search: string, category: string, t: (key: string) => string) {
  const categories = modelCategories(model)
  if (category && !categories.some((item) => item === category)) return false
  const query = search.trim().toLowerCase()
  if (!query) return true
  const protocol = modelProtocolLabel(model)
  return [
    model.id, model.name, model.code, model.description ?? '', t(model.description ?? ''),
    ...(model.protocol && protocol ? [model.protocol, t(protocol)] : []),
    ...model.capabilities.flatMap((value) => [value, t(capabilityLabel(value))]),
    ...categories.flatMap((value) => [value, t(categoryLabels[value])]),
  ].some((value) => value.toLowerCase().includes(query))
}

export function modelReadiness(model: EmployeeModelView) {
  if (model.status === 'maintenance') {
    return { label: 'Maintenance', tone: 'warning', canTest: false, detail: 'Testing and new routes are paused during maintenance.' } as const
  }
  if (model.status !== 'active') {
    return { label: 'Disabled', tone: 'default', canTest: false, detail: 'This model is not accepting requests.' } as const
  }
  if (model.health === 'unhealthy') {
    return { label: 'Unavailable', tone: 'error', canTest: false, detail: 'Wait for the model to recover before testing or creating a route.' } as const
  }
  if (!modelProtocolLabel(model) || !model.code.trim()) {
    return { label: 'Protocol unavailable', tone: 'warning', canTest: false, detail: 'Ask your administrator to check the model’s native protocol and code.' } as const
  }
  if (model.health === 'degraded') {
    return { label: 'Degraded', tone: 'warning', canTest: true, detail: 'This model is active, but tests may be slower or fail.' } as const
  }
  return { label: 'Ready to test', tone: 'success', canTest: true } as const
}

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
// Modified to verify native model tests and bounded response summaries (2026-12-31).

import { describe, expect, it } from 'vitest'
import { ApiError } from '../shared/api/client'
import { getMockResponse } from '../shared/api/mock-data'
import { employeeModelTestRequest, modelTestFailure, newModelTraceId, summarizeModelTest } from './model-test'

const code = 'public-model-code'
const nativeRequests = [
  {
    protocol: 'openai', path: '/v1/chat/completions',
    body: { model: code, messages: [{ role: 'user', content: expect.any(String) }], stream: false, max_tokens: expect.any(Number), store: false },
    output: { kind: 'text', text: 'Mock response.' }, usage: { input: 12, output: 4, total: 16 },
  },
  {
    protocol: 'openai-responses', path: '/v1/responses',
    body: { model: code, input: expect.any(String), stream: false, max_output_tokens: expect.any(Number), store: false },
    output: { kind: 'text', text: 'Mock response.' }, usage: { input: 12, output: 4, total: 16 },
  },
  {
    protocol: 'anthropic', path: '/v1/messages',
    body: { model: code, messages: [{ role: 'user', content: expect.any(String) }], stream: false, max_tokens: expect.any(Number) },
    output: { kind: 'text', text: 'Mock response.' }, usage: { input: 12, output: 4, total: 16 },
  },
  {
    protocol: 'embeddings', path: '/v1/embeddings',
    body: { model: code, input: expect.any(String) },
    output: { kind: 'embedding', dimensions: 3, values: [0.1, 0.2, 0.3] }, usage: { input: 12, total: 12 },
  },
  {
    protocol: 'rerank', path: '/v1/rerank',
    body: { model: code, query: expect.any(String), documents: [expect.any(String), expect.any(String)], top_n: 1, return_documents: false },
    output: { kind: 'rerank', index: 0, score: 0.9 }, usage: { input: 12, total: 12 },
  },
] as const

describe('bounded employee model tests', () => {
  it.each(nativeRequests)('sends and summarizes the native $protocol sample without returning upstream metadata', ({ protocol, path, body, output, usage }) => {
    const request = employeeModelTestRequest({ code, protocol })
    expect(request).toEqual({ path, body })
    const payload = getMockResponse(request!.path, { method: 'POST', body: JSON.stringify(request!.body) })
    const summary = summarizeModelTest(protocol, payload)
    expect(summary).toMatchObject({ output, usage })
    expect(JSON.stringify(summary)).not.toContain(code)
  })

  it('extracts only bounded visible text and reported usage, never reasoning, raw errors or full payloads', () => {
    const summary = summarizeModelTest('openai-responses', {
      output_text: 'x'.repeat(2000), model: 'internal-id', route: { endpoint: 'https://private.invalid' },
      usage: { input_tokens: 0, output_tokens: 3 },
    })
    expect(summary?.truncated).toBe(true)
    expect(summary?.output).toEqual({ kind: 'text', text: `${'x'.repeat(320)}…` })
    expect(summary?.usage).toEqual({ input: 0, output: 3, total: 3 })
    expect(summarizeModelTest('anthropic', {
      content: [{ type: 'thinking', thinking: 'hidden' }, { type: 'text', text: 'Visible' }, { type: 'tool_use', input: 'hidden' }],
      usage: { input_tokens: -1, output_tokens: 'unknown' },
    })).toMatchObject({ output: { kind: 'text', text: 'Visible' }, usage: { input: undefined, output: undefined, total: undefined } })
    expect(summarizeModelTest('embeddings', { data: [{ embedding: [1, 2, 3, 4] }] })?.output)
      .toEqual({ kind: 'embedding', dimensions: 4, values: [1, 2, 3] })
    expect(summarizeModelTest('rerank', { results: [{ index: 1, relevance_score: 0.7, document: { text: 'hidden' } }] })?.output)
      .toEqual({ kind: 'rerank', index: 1, score: 0.7 })
  })

  it('does not guess Chat Completions or mistake errors and acknowledgements for successful output', () => {
    expect(employeeModelTestRequest({ code, protocol: undefined })).toBeNull()
    expect(summarizeModelTest('openai', { ok: true })).toBeUndefined()
    expect(summarizeModelTest('openai-responses', { status: 'failed', output_text: 'partial', error: { message: 'private' } })).toBeUndefined()
    expect(summarizeModelTest('embeddings', { data: [{ embedding: [] }] })).toBeUndefined()
    expect(summarizeModelTest('rerank', { results: [{ index: 0 }] })).toBeUndefined()
  })

  it('gives recoverable feedback without displaying service diagnostics', () => {
    expect(modelTestFailure(new ApiError('private', 503))).toMatch(/Try again later/)
    expect(modelTestFailure(new ApiError('private', 504))).toMatch(/timed out/)
    expect(modelTestFailure(new DOMException('private', 'TimeoutError'))).toMatch(/timed out/)
    expect(modelTestFailure(new TypeError('private'))).toMatch(/Check your connection/)
  })

  it('creates distinct gateway-compatible request traces', () => {
    const trace = newModelTraceId()
    expect(trace).toHaveLength(26)
    expect(trace).toMatch(/^[0-7][0-9A-HJKMNP-TV-Z]{25}$/)
    expect(newModelTraceId()).not.toBe(trace)
  })
})

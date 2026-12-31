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
// Modified to send bounded native model tests and summarize safe results (2026-12-31).

import { ApiError } from '../shared/api/client'
import { modelTestRequest } from '../shared/api/payloads'
import type { EmployeeModelView } from '../shared/api/view-models'

export const readinessPrompt = 'Return a one-sentence readiness summary for the Anex gateway.'
export const retrievalSample = 'Anex gateway readiness check.'
export const rerankSamples = [retrievalSample, 'A short weather forecast.']
export const modelTestOutputLimit = 128
const previewLimit = 320
// Leave time for the gateway's default 120-second timeout to return its native error.
export const modelTestTimeoutMs = 125_000

type Model = Pick<EmployeeModelView, 'code' | 'protocol'>

export function employeeModelTestRequest({ code: model, protocol }: Model) {
  if (!model.trim()) return null
  switch (protocol) {
    case 'openai':
      return {
        path: '/v1/chat/completions',
        body: { ...modelTestRequest(model, readinessPrompt), max_tokens: modelTestOutputLimit, store: false },
      }
    case 'openai-responses':
      return {
        path: '/v1/responses',
        body: { model, input: readinessPrompt, max_output_tokens: modelTestOutputLimit, stream: false, store: false },
      }
    case 'anthropic':
      return {
        path: '/v1/messages',
        body: { model, messages: [{ role: 'user', content: readinessPrompt }], max_tokens: modelTestOutputLimit, stream: false },
      }
    case 'embeddings':
      return { path: '/v1/embeddings', body: { model, input: retrievalSample } }
    case 'rerank':
      return {
        path: '/v1/rerank',
        body: { model, query: retrievalSample, documents: rerankSamples, top_n: 1, return_documents: false },
      }
    default:
      return null
  }
}

// The gateway accepts a client-supplied ULID even when CORS hides the response header.
export function newModelTraceId() {
  let value = BigInt(Date.now())
  for (const byte of crypto.getRandomValues(new Uint8Array(10))) value = (value << 8n) | BigInt(byte)
  const alphabet = '0123456789ABCDEFGHJKMNPQRSTVWXYZ'
  let id = ''
  while (value) {
    id = alphabet[Number(value & 31n)] + id
    value >>= 5n
  }
  return id.padStart(26, '0')
}

function record(value: unknown): Record<string, unknown> | undefined {
  return value && typeof value === 'object' && !Array.isArray(value) ? value as Record<string, unknown> : undefined
}

function finite(value: unknown) {
  return typeof value === 'number' && Number.isFinite(value) ? value : undefined
}

function count(value: unknown) {
  const tokens = finite(value)
  return tokens != null && Number.isSafeInteger(tokens) && tokens >= 0 ? tokens : undefined
}

function textPreview(content: unknown): string {
  const parts = typeof content === 'string' ? [content] : Array.isArray(content)
    ? content.filter((part) => part?.type === 'text' || part?.type === 'output_text').map((part) => part.text)
    : []
  let text = ''
  for (const part of parts) {
    if (typeof part !== 'string' || !part) continue
    text += `${text ? '\n' : ''}${part.slice(0, previewLimit + 1)}`
    if (text.length > previewLimit) break
  }
  text = text.trim()
  return text.length > previewLimit ? `${text.slice(0, previewLimit)}…` : text
}

type TestOutput =
  | { kind: 'text'; text: string }
  | { kind: 'embedding'; dimensions: number; values: number[] }
  | { kind: 'rerank'; index: number; score: number }

type TestSummary = {
  output: TestOutput
  truncated: boolean
  usage: { input?: number; output?: number; total?: number }
}

export function summarizeModelTest(protocol: Model['protocol'], payload: unknown): TestSummary | undefined {
  const root = record(payload)
  if (!root || root.error || root.type === 'error' || root.ok === false || root.status === 'failed' || root.status === 'cancelled') return
  const usage = record(root.usage)
  const input = count(usage?.input_tokens) ?? count(usage?.prompt_tokens)
  const output = count(usage?.output_tokens) ?? count(usage?.completion_tokens)
  const total = count(usage?.total_tokens) ?? (input != null && output != null ? input + output : undefined)
  let preview: TestOutput | undefined
  let truncated = root.status === 'incomplete'
  if (protocol === 'openai') {
    const choice = Array.isArray(root.choices) ? record(root.choices[0]) : undefined
    const message = record(choice?.message)
    const text = textPreview(message?.content)
    if (text) preview = { kind: 'text', text }
    truncated ||= choice?.finish_reason === 'length'
  } else if (protocol === 'openai-responses') {
    const text = textPreview(root.output_text) || (Array.isArray(root.output)
      ? textPreview(root.output.flatMap((item) => item?.type === 'message' && Array.isArray(item.content) ? item.content : []))
      : '')
    if (text) preview = { kind: 'text', text }
  } else if (protocol === 'anthropic') {
    const text = textPreview(root.content)
    if (text) preview = { kind: 'text', text }
    truncated ||= root.stop_reason === 'max_tokens'
  } else if (protocol === 'embeddings' && Array.isArray(root.data)) {
    const vector = record(root.data[0])?.embedding
    if (Array.isArray(vector) && vector.length && vector.every((item) => finite(item) != null)) {
      preview = { kind: 'embedding', dimensions: vector.length, values: vector.slice(0, 3) }
    }
  } else if (protocol === 'rerank' && Array.isArray(root.results)) {
    const top = record(root.results[0])
    const index = count(top?.index)
    const score = finite(top?.relevance_score)
    if (index != null && score != null) preview = { kind: 'rerank', index, score }
  }
  if (!preview) return
  if (preview.kind === 'text' && preview.text.length > previewLimit) truncated = true
  return { output: preview, usage: { input, output, total }, truncated }
}

export class UnexpectedTestResult extends Error {}

export function modelTestFailure(error: unknown) {
  if (error instanceof UnexpectedTestResult) {
    return 'The gateway returned an unexpected response. Check usage records before retrying.'
  }
  if (error instanceof ApiError) {
    switch (error.status) {
      case 400:
      case 422:
        return 'The gateway rejected this test. Check the model’s native protocol or contact your administrator.'
      case 401:
        return 'Your session expired. Sign in again before testing.'
      case 403:
        return 'Model access or a security policy blocked this test. Contact your administrator.'
      case 404:
        return 'This model is no longer available. Refresh the model center.'
      case 408:
      case 504:
        return 'The model test timed out. Check usage records before retrying.'
      case 409:
        return 'The request conflicts with current model or quota settings. Check your quota before retrying.'
      case 429:
        return 'A rate or quota limit was reached. Check your quota and try again later.'
    }
    if (error.status >= 500) {
      return 'The gateway could not complete this test. Try again later or share the trace ID with your administrator.'
    }
  }
  if ((error instanceof Error || error instanceof DOMException) && (error.name === 'TimeoutError' || error.name === 'AbortError')) {
    return 'The model test timed out. Check usage records before retrying.'
  }
  return 'No test result was received. Check your connection and usage records before retrying.'
}

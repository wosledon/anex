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
// Modified to preserve explicit request content types and form encoding (2026-12-29).

import { mockRequest } from './mock-data'
import { adaptLiveResponse } from './live-adapter'
import { getLocale, translate } from '../i18n'

export type ApiProblem = {
  title?: string
  detail?: string
  status?: number
  traceId?: string
}

export class ApiError extends Error {
  status: number
  traceId?: string

  constructor(message: string, status: number, traceId?: string) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.traceId = traceId
  }
}

let accessToken: string | null = null

export function setAccessToken(token: string | null) {
  accessToken = token
}

export function getAccessToken() {
  return accessToken
}

const apiBase = import.meta.env.VITE_API_BASE_URL ?? ''
const useMockApi = import.meta.env.VITE_API_MODE !== 'live'
let refreshPromise: Promise<string | null> | null = null

export async function refreshAccessToken() {
  if (!refreshPromise) {
    refreshPromise = fetch(`${apiBase}/api/v1/auth/token/refresh`, {
      method: 'POST',
      credentials: 'include',
      headers: { Accept: 'application/json' },
    })
      .then(async (response) => {
        if (!response.ok) return null
        const token = (await response.json()) as { access_token?: string; accessToken?: string }
        return token.access_token ?? token.accessToken ?? null
      })
      .catch(() => null)
      .finally(() => {
        refreshPromise = null
      })
  }
  return refreshPromise
}

async function requestRaw<T>(path: string, init: RequestInit = {}): Promise<T> {
  const headers = new Headers(init.headers)
  headers.set('Accept', 'application/json')
  if (
    init.body &&
    !(init.body instanceof FormData) &&
    !(init.body instanceof URLSearchParams) &&
    !headers.has('Content-Type')
  ) {
    headers.set('Content-Type', 'application/json')
  }
  if (accessToken) headers.set('Authorization', `Bearer ${accessToken}`)

  let response = await fetch(`${apiBase}${path}`, { ...init, headers, credentials: 'include' })
  if (response.status === 401 && accessToken && path !== '/api/v1/auth/token/refresh') {
    const renewed = await refreshAccessToken()
    if (renewed) {
      accessToken = renewed
      headers.set('Authorization', `Bearer ${renewed}`)
      response = await fetch(`${apiBase}${path}`, { ...init, headers, credentials: 'include' })
    }
  }
  const traceId = response.headers.get('X-Trace-Id') ?? undefined
  if (!response.ok) {
    let problem: ApiProblem = {}
    try {
      problem = (await response.json()) as ApiProblem
    } catch {
      problem = {}
    }
    const fallback =
      response.status === 401
        ? 'Your session has expired. Please sign in again.'
        : response.status === 403
          ? 'You do not have permission to perform this action.'
          : response.status >= 500
            ? 'The service is temporarily unavailable. Please try again.'
            : 'The request could not be completed. Please check the input and try again.'
    throw new ApiError(translate(fallback, getLocale()), response.status, traceId ?? problem.traceId)
  }
  if (response.status === 204) return undefined as T
  return (await response.json()) as T
}

export async function apiRequest<T>(path: string, init: RequestInit = {}): Promise<T> {
  if (useMockApi) return mockRequest<T>(path, init)
  const payload = await requestRaw<unknown>(path, init)
  const method = (init.method ?? 'GET').toUpperCase()
  const isViewEndpoint =
    method === 'GET' && path.startsWith('/api/v1/') && !path.includes('/auth/') && path !== '/api/v1/me/permissions'
  return isViewEndpoint ? adaptLiveResponse<T>(path, payload, requestRaw) : (payload as T)
}

export async function exchangeAuthorizationCode(code: string, verifier: string, redirectUri: string) {
  const body = new URLSearchParams({
    grant_type: 'authorization_code',
    code,
    code_verifier: verifier,
    client_id: import.meta.env.VITE_OIDC_CLIENT_ID ?? 'anex-web',
    redirect_uri: redirectUri,
  })
  return apiRequest<{ access_token: string; token_type: string; expires_in: number }>('/oauth/token', {
    method: 'POST',
    body,
    headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
  })
}

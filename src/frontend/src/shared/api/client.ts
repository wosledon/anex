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
// Modified to report expired sessions and distinguish refresh outcomes (2026-12-30).
// Modified to download filtered CSV exports with the shared authenticated client (2026-12-31).
// Modified to adapt the scoped approval audit endpoint through the authenticated client (2026-12-31).

import { mockRequest } from './mock-data'
import { adaptLiveResponse } from './live-adapter'
import { getLocale, translate } from '../i18n'
import { downloadFile } from '../format'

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
let sessionExpiredHandler: (() => void) | null = null
let sessionExpiredNotified = false

export function setAccessToken(token: string | null) {
  accessToken = token
  if (token) sessionExpiredNotified = false
}

export function setSessionExpiredHandler(handler: (() => void) | null) {
  sessionExpiredHandler = handler
}

function notifySessionExpired() {
  if (sessionExpiredNotified) return
  sessionExpiredNotified = true
  sessionExpiredHandler?.()
}

const publicAuthPaths = [
  '/api/v1/auth/providers',
  '/api/v1/auth/password',
  '/api/v1/auth/authorize',
  '/api/v1/auth/callback',
  '/api/v1/auth/token',
  '/api/v1/auth/token/refresh',
  '/api/v1/auth/device/challenge',
  '/api/v1/auth/device/token',
  '/api/v1/auth/development/login',
  '/api/v1/auth/workload/token',
]

function isSessionBoundRequest(path: string) {
  const pathname = path.split('?')[0]
  if (pathname.startsWith('/oauth/')) return false
  return !publicAuthPaths.includes(pathname)
}

function shouldRefreshSession(path: string) {
  const pathname = path.split('?')[0]
  return pathname !== '/api/v1/auth/token/refresh' && !publicAuthPaths.includes(pathname)
}

export function getAccessToken() {
  return accessToken
}

const apiBase = import.meta.env.VITE_API_BASE_URL ?? ''
export const isMockApi = import.meta.env.VITE_API_MODE !== 'live'
type RefreshOutcome = { token: string | null; sessionExpired: boolean }
let refreshPromise: Promise<RefreshOutcome> | null = null

async function refreshAccessTokenOutcome(): Promise<RefreshOutcome> {
  if (!refreshPromise) {
    refreshPromise = fetch(`${apiBase}/api/v1/auth/token/refresh`, {
      method: 'POST',
      credentials: 'include',
      headers: { Accept: 'application/json' },
    })
      .then(async (response): Promise<RefreshOutcome> => {
        if (response.status === 401 || response.status === 403) {
          return { token: null, sessionExpired: true }
        }
        if (!response.ok) return { token: null, sessionExpired: false }
        try {
          const token = (await response.json()) as { access_token?: string; accessToken?: string }
          return { token: token.access_token ?? token.accessToken ?? null, sessionExpired: false }
        } catch {
          return { token: null, sessionExpired: false }
        }
      })
      .catch((): RefreshOutcome => ({ token: null, sessionExpired: false }))
      .finally(() => {
        refreshPromise = null
      })
  }
  return refreshPromise
}

export async function refreshAccessToken() {
  return (await refreshAccessTokenOutcome()).token
}

async function requestRaw<T>(path: string, init: RequestInit = {}): Promise<T> {
  const headers = new Headers(init.headers)
  if (!headers.has('Accept')) headers.set('Accept', 'application/json')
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
  let shouldNotifyExpired = false
  if (response.status === 401 && shouldRefreshSession(path)) {
    if (accessToken) {
      const outcome = await refreshAccessTokenOutcome()
      if (outcome.token) {
        accessToken = outcome.token
        headers.set('Authorization', `Bearer ${outcome.token}`)
        response = await fetch(`${apiBase}${path}`, { ...init, headers, credentials: 'include' })
        shouldNotifyExpired = response.status === 401 && isSessionBoundRequest(path)
      } else {
        shouldNotifyExpired = outcome.sessionExpired && isSessionBoundRequest(path)
      }
    } else {
      shouldNotifyExpired = isSessionBoundRequest(path)
    }
  }
  if (shouldNotifyExpired) notifySessionExpired()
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
  if (headers.get('Accept') === 'text/csv') return (await response.text()) as T
  return (await response.json()) as T
}

export async function apiRequest<T>(path: string, init: RequestInit = {}): Promise<T> {
  if (isMockApi) return mockRequest<T>(path, init)
  const payload = await requestRaw<unknown>(path, init)
  const method = (init.method ?? 'GET').toUpperCase()
  if (new Headers(init.headers).get('Accept') === 'text/csv') return payload as T
  const isViewEndpoint =
    method === 'GET' && ((path.startsWith('/api/v1/') && !path.includes('/auth/') && path !== '/api/v1/me/permissions') ||
      path.split('?')[0] === '/v1/approval-events')
  return isViewEndpoint ? adaptLiveResponse<T>(path, payload, requestRaw) : (payload as T)
}

export async function exportActivity(path: '/api/v1/admin/calls/export' | '/api/v1/me/activity/export' | '/api/v1/me/usage/export', filters: URLSearchParams) {
  const csv = await apiRequest<string>(`${path}?${filters}`, { headers: { Accept: 'text/csv' } })
  downloadFile(path.includes('/admin/') ? 'anex-calls.csv' : path.includes('/activity/') ? 'anex-activity.csv' : 'anex-usage.csv', csv)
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

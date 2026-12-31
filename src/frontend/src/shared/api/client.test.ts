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
// Modified to cover authorization-code form encoding (2026-12-29).
// Modified to verify authenticated CSV text and filtered downloads (2026-12-31).
// Modified to cover scoped approval view adaptation through the live client (2026-12-31).

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'

const jsonResponse = (body: unknown, status = 200, headers: Record<string, string> = {}) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json', ...headers } })

describe('API client', () => {
  beforeEach(() => {
    vi.resetModules()
    vi.stubEnv('VITE_API_BASE_URL', 'http://api.test')
    vi.stubGlobal('fetch', vi.fn())
  })

  afterEach(() => {
    vi.unstubAllGlobals()
    vi.unstubAllEnvs()
  })

  it('uses seeded mock responses in preview mode', async () => {
    vi.stubEnv('VITE_API_MODE', 'mock')
    const { apiRequest } = await import('./client')
    const result = await apiRequest<{ items: { id: string }[] }>('/api/v1/me/models')
    expect(result.items.length).toBeGreaterThan(0)
    expect(fetch).not.toHaveBeenCalled()
  })

  it('sends credentials and the in-memory bearer token in live mode', async () => {
    vi.stubEnv('VITE_API_MODE', 'live')
    vi.mocked(fetch).mockResolvedValue(jsonResponse({ sub: 'employee-1' }))
    const { apiRequest, setAccessToken } = await import('./client')
    setAccessToken('access-token')
    const result = await apiRequest<{ sub: string }>('/oauth/userinfo')
    expect(result.sub).toBe('employee-1')
    expect(fetch).toHaveBeenCalledWith(
      'http://api.test/oauth/userinfo',
      expect.objectContaining({ credentials: 'include' }),
    )
    const headers = vi.mocked(fetch).mock.calls[0]?.[1]?.headers as Headers
    expect(headers.get('Authorization')).toBe('Bearer access-token')
  })

  it('uses the approval view adapter on the authenticated audit route', async () => {
    vi.stubEnv('VITE_API_MODE', 'live')
    vi.mocked(fetch).mockResolvedValue(jsonResponse({
      totalCount: 1,
      items: [{ eventId: 'event-1', traceId: 'trace-1', status: 'requested', signatureOrHash: '' }],
    }))
    const { apiRequest } = await import('./client')
    await expect(apiRequest('/v1/approval-events?traceId=trace-1&page=1')).resolves.toMatchObject({
      total: 1, items: [{ id: 'event-1', result: 'pending', integrity: 'missing' }],
    })
    expect(fetch).toHaveBeenCalledWith('http://api.test/v1/approval-events?traceId=trace-1&page=1', expect.objectContaining({ credentials: 'include' }))
  })

  it('downloads filtered CSV as text with the same authentication and refresh flow', async () => {
    vi.stubEnv('VITE_API_MODE', 'live')
    const format = await import('../format')
    const download = vi.spyOn(format, 'downloadFile').mockImplementation(() => {})
    try {
      vi.mocked(fetch)
        .mockResolvedValueOnce(jsonResponse({}, 401))
        .mockResolvedValueOnce(jsonResponse({ accessToken: 'renewed' }))
        .mockResolvedValueOnce(new Response('traceId,status\nabc,success\n', { headers: { 'Content-Type': 'text/csv' } }))
      const { exportActivity, setAccessToken } = await import('./client')
      setAccessToken('expired')
      await exportActivity('/api/v1/admin/calls/export', new URLSearchParams({ status: 'success', search: 'a b' }))
      const [url, init] = vi.mocked(fetch).mock.calls[2]
      expect(url).toBe('http://api.test/api/v1/admin/calls/export?status=success&search=a+b')
      expect(new Headers(init?.headers).get('Authorization')).toBe('Bearer renewed')
      expect(download).toHaveBeenCalledWith('anex-calls.csv', 'traceId,status\nabc,success\n')
    } finally {
      download.mockRestore()
    }
  })

  it('quotes formula-like audit text without changing numeric CSV values', async () => {
    const { csvLine } = await import('../format')
    expect(csvLine(['  =tool("write")', -2])).toBe(`"'  =tool(""write"")","-2"`)
  })

  it('preserves form encoding for authorization-code exchange', async () => {
    vi.stubEnv('VITE_API_MODE', 'live')
    vi.mocked(fetch).mockResolvedValue(
      jsonResponse({
        access_token: 'token',
        token_type: 'Bearer',
        expires_in: 300,
      }),
    )
    const { exchangeAuthorizationCode } = await import('./client')
    await exchangeAuthorizationCode('code', 'verifier', 'http://localhost/auth/callback')
    const init = vi.mocked(fetch).mock.calls[0]?.[1]
    const headers = init?.headers as Headers
    expect(headers.get('Content-Type')).toBe('application/x-www-form-urlencoded')
    expect(init?.body).toBeInstanceOf(URLSearchParams)
  })

  it('surfaces a safe localized error and Trace ID without leaking response text', async () => {
    vi.stubEnv('VITE_API_MODE', 'live')
    vi.stubGlobal('localStorage', { getItem: () => 'zh-CN' })
    vi.mocked(fetch).mockResolvedValue(
      jsonResponse({ title: 'Forbidden', detail: 'Scope denied: internal secret', traceId: 'trace-1' }, 403, {
        'X-Trace-Id': 'header-trace',
      }),
    )
    const { apiRequest } = await import('./client')
    await expect(apiRequest('/oauth/userinfo')).rejects.toMatchObject({
      name: 'ApiError',
      status: 403,
      traceId: 'header-trace',
      message: '您没有执行此操作的权限。',
    })
  })

  it('refreshes once through the HttpOnly cookie and retries the original request', async () => {
    vi.stubEnv('VITE_API_MODE', 'live')
    vi.mocked(fetch)
      .mockResolvedValueOnce(jsonResponse({ title: 'Unauthorized' }, 401))
      .mockResolvedValueOnce(jsonResponse({ access_token: 'renewed-token' }))
      .mockResolvedValueOnce(jsonResponse({ sub: 'employee-1' }))
    const { apiRequest, setAccessToken } = await import('./client')
    setAccessToken('expired-token')
    const result = await apiRequest<{ sub: string }>('/oauth/userinfo')
    expect(result.sub).toBe('employee-1')
    expect(fetch).toHaveBeenCalledTimes(3)
    expect(vi.mocked(fetch).mock.calls[1]?.[0]).toBe('http://api.test/api/v1/auth/token/refresh')
    const retryHeaders = vi.mocked(fetch).mock.calls[2]?.[1]?.headers as Headers
    expect(retryHeaders.get('Authorization')).toBe('Bearer renewed-token')
  })

  it('notifies once when a protected request cannot renew an expired session', async () => {
    vi.stubEnv('VITE_API_MODE', 'live')
    vi.mocked(fetch)
      .mockResolvedValueOnce(jsonResponse({ title: 'Unauthorized' }, 401))
      .mockResolvedValueOnce(jsonResponse({ title: 'Invalid refresh' }, 401))
    const { apiRequest, setAccessToken, setSessionExpiredHandler } = await import('./client')
    const expired = vi.fn()
    setSessionExpiredHandler(expired)
    setAccessToken('expired-token')

    await expect(apiRequest('/api/v1/me/models')).rejects.toMatchObject({ status: 401 })

    expect(expired).toHaveBeenCalledTimes(1)
  })

  it('does not treat a transient refresh failure as an expired session', async () => {
    vi.stubEnv('VITE_API_MODE', 'live')
    vi.mocked(fetch)
      .mockResolvedValueOnce(jsonResponse({ title: 'Unauthorized' }, 401))
      .mockRejectedValueOnce(new TypeError('Network request failed'))
    const { apiRequest, setAccessToken, setSessionExpiredHandler } = await import('./client')
    const expired = vi.fn()
    setSessionExpiredHandler(expired)
    setAccessToken('expired-token')

    await expect(apiRequest('/api/v1/me/models')).rejects.toMatchObject({ status: 401 })

    expect(expired).not.toHaveBeenCalled()
  })

  it('does not treat a rejected password sign-in as an expired session', async () => {
    vi.stubEnv('VITE_API_MODE', 'live')
    vi.mocked(fetch).mockResolvedValueOnce(jsonResponse({ title: 'Invalid credentials' }, 401))
    const { apiRequest, setAccessToken, setSessionExpiredHandler } = await import('./client')
    const expired = vi.fn()
    setSessionExpiredHandler(expired)
    setAccessToken('stale-token')

    await expect(apiRequest('/api/v1/auth/password', { method: 'POST', body: '{}' })).rejects.toMatchObject({ status: 401 })

    expect(fetch).toHaveBeenCalledTimes(1)
    expect(expired).not.toHaveBeenCalled()
  })

  it('returns the original unauthorized response when refresh fails', async () => {
    vi.stubEnv('VITE_API_MODE', 'live')
    vi.mocked(fetch)
      .mockResolvedValueOnce(jsonResponse({ title: 'Unauthorized' }, 401))
      .mockResolvedValueOnce(jsonResponse({ title: 'Invalid refresh' }, 401))
    const { apiRequest, setAccessToken } = await import('./client')
    setAccessToken('expired-token')
    await expect(apiRequest('/oauth/userinfo')).rejects.toMatchObject({ status: 401 })
    expect(fetch).toHaveBeenCalledTimes(2)
  })
})

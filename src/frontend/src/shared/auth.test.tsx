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
// Modified to cover interactive device authorization (2026-12-25).

import { beforeEach, describe, expect, it, vi } from 'vitest'
import { act, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { AuthProvider, beginAuthorization, useAuth } from './auth'
import { DeviceApprovalPage } from './components/DeviceApprovalPage'
import { demoAdmin } from './permissions'
import { apiRequest, refreshAccessToken, setAccessToken, setSessionExpiredHandler } from './api/client'

vi.mock('./api/client', () => ({
  apiRequest: vi.fn(),
  refreshAccessToken: vi.fn(),
  setAccessToken: vi.fn(),
  setSessionExpiredHandler: vi.fn(),
}))

function Probe() {
  const { user, ready } = useAuth()
  return <div>{ready ? (user?.name ?? 'signed-out') : 'loading'}</div>
}

function LogoutProbe() {
  const { logout } = useAuth()
  return <button onClick={() => void logout()}>logout</button>
}

function LoginProbe() {
  const { loginDevelopment } = useAuth()
  return <button onClick={() => void loginDevelopment('dev-platform-admin')}>login</button>
}

function CallbackProbe() {
  const { completeAuthorization } = useAuth()
  return <button onClick={() => void completeAuthorization()}>callback</button>
}

function AuthorizeProbe() {
  return <button onClick={() => void beginAuthorization(undefined, '/auth/device?user_code=code-123')}>authorize</button>
}

describe('live session startup', () => {
  beforeEach(() => {
    const values = new Map<string, string>()
    const storage: Storage = {
      get length() {
        return values.size
      },
      clear: () => values.clear(),
      getItem: (key) => values.get(key) ?? null,
      key: (index) => [...values.keys()][index] ?? null,
      removeItem: (key) => {
        values.delete(key)
      },
      setItem: (key, value) => {
        values.set(key, value)
      },
    }
    vi.stubGlobal('localStorage', storage)
    const sessionValues = new Map<string, string>()
    vi.stubGlobal('sessionStorage', {
      get length() {
        return sessionValues.size
      },
      clear: () => sessionValues.clear(),
      getItem: (key: string) => sessionValues.get(key) ?? null,
      key: (index: number) => [...sessionValues.keys()][index] ?? null,
      removeItem: (key: string) => {
        sessionValues.delete(key)
      },
      setItem: (key: string, value: string) => {
        sessionValues.set(key, value)
      },
    } satisfies Storage)
    window.history.replaceState({}, '', '/')
    vi.clearAllMocks()
    vi.stubEnv('VITE_API_MODE', 'live')
  })

  it('clears a stale stored session when cookie refresh fails', async () => {
    localStorage.setItem('anex.session', JSON.stringify(demoAdmin))
    vi.mocked(refreshAccessToken).mockResolvedValue(null)
    render(
      <AuthProvider>
        <Probe />
      </AuthProvider>,
    )
    await waitFor(() => expect(screen.getByText('signed-out')).toBeInTheDocument())
    expect(localStorage.getItem('anex.session')).toBeNull()
    expect(setAccessToken).not.toHaveBeenCalled()
  })

  it('clears the local session and marks expiry when the API client reports an expired session', async () => {
    localStorage.setItem('anex.session', JSON.stringify(demoAdmin))
    vi.mocked(refreshAccessToken).mockResolvedValue('renewed-token')
    render(
      <AuthProvider>
        <Probe />
      </AuthProvider>,
    )
    await waitFor(() => expect(screen.getByText(demoAdmin.name)).toBeInTheDocument())
    const handler = vi.mocked(setSessionExpiredHandler).mock.calls.find(([value]) => typeof value === 'function')?.[0]
    expect(handler).toBeTypeOf('function')
    act(() => handler?.())
    await waitFor(() => expect(screen.getByText('signed-out')).toBeInTheDocument())
    expect(localStorage.getItem('anex.session')).toBeNull()
    expect(sessionStorage.getItem('anex.session_expired')).toBe('1')
  })

  it('restores the access token when cookie refresh succeeds', async () => {
    localStorage.setItem('anex.session', JSON.stringify(demoAdmin))
    vi.mocked(refreshAccessToken).mockResolvedValue('renewed-token')
    render(
      <AuthProvider>
        <Probe />
      </AuthProvider>,
    )
    await waitFor(() => expect(screen.getByText(demoAdmin.name)).toBeInTheDocument())
    expect(setAccessToken).toHaveBeenCalledWith('renewed-token')
    expect(localStorage.getItem('anex.session')).not.toBeNull()
  })

  it('completes local logout even when the backend returns 401', async () => {
    vi.stubEnv('VITE_API_MODE', 'mock')
    localStorage.setItem('anex.session', JSON.stringify(demoAdmin))
    vi.mocked(apiRequest).mockRejectedValue(new Error('unauthorized'))
    render(
      <AuthProvider>
        <LogoutProbe />
      </AuthProvider>,
    )
    fireEvent.click(screen.getByRole('button', { name: 'logout' }))
    await waitFor(() => expect(localStorage.getItem('anex.session')).toBeNull())
  })

  it('sends a stable browser device id with web development login', async () => {
    vi.stubEnv('VITE_API_MODE', 'mock')
    vi.mocked(apiRequest).mockImplementation(async (path) => {
      if (path === '/api/v1/auth/development/login')
        return { access_token: 'token', token_type: 'Bearer', expires_in: 900 }
      if (path === '/oauth/userinfo')
        return {
          sub: 'admin',
          employeeId: 'admin',
          orgNodeId: 'org',
          sessionId: 'session',
          roles: ['PlatformAdmin'],
          scope: 'model:invoke',
          name: 'Admin',
          email: 'admin@example.com',
        }
      if (path === '/api/v1/me/permissions')
        return {
          employeeId: 'admin',
          orgNodeId: 'org',
          roles: ['PlatformAdmin'],
          permissions: ['platform:admin'],
          modelIds: [],
        }
      return { items: [] }
    })
    render(
      <AuthProvider>
        <LoginProbe />
      </AuthProvider>,
    )
    fireEvent.click(screen.getByRole('button', { name: 'login' }))
    await waitFor(() => expect(localStorage.getItem('anex.session')).not.toBeNull())
    const firstBody = JSON.parse(String(vi.mocked(apiRequest).mock.calls[0]?.[1]?.body))
    expect(firstBody).toMatchObject({ subject: 'dev-platform-admin', clientId: 'anex-web' })
    expect(firstBody.deviceId).toBe(localStorage.getItem('anex.browserDeviceId'))
    expect(firstBody.deviceId).toBeTruthy()
  })

  it('starts the Anex-mediated authorization flow with PKCE', async () => {
    const assign = vi.fn()
    const originalLocation = window.location
    Object.defineProperty(window, 'location', { configurable: true, value: { ...originalLocation, assign } })
    vi.mocked(apiRequest).mockResolvedValue({
      authorizationUrl: 'http://idp.test/authorize',
      state: 'state-1',
      codeVerifier: 'verifier-1',
      expiresAt: '2026-12-20T01:00:00Z',
    })

    render(
      <AuthProvider>
        <AuthorizeProbe />
      </AuthProvider>,
    )
    fireEvent.click(screen.getByRole('button', { name: 'authorize' }))
    await waitFor(() => expect(assign).toHaveBeenCalledWith('http://idp.test/authorize'))
    const body = JSON.parse(String(vi.mocked(apiRequest).mock.calls[0]?.[1]?.body))
    expect(body).toMatchObject({
      clientId: 'anex-web',
      codeChallengeMethod: 'S256',
      clientType: 'web',
      responseType: 'code',
    })
    expect(sessionStorage.getItem('anex.pkce_verifier')).toBe('verifier-1')
    expect(sessionStorage.getItem('anex.auth_return_to')).toBe('/auth/device?user_code=code-123')
    Object.defineProperty(window, 'location', { configurable: true, value: originalLocation })
  })

  it('requires explicit confirmation of the device code', async () => {
    vi.mocked(apiRequest).mockResolvedValue({})
    render(
      <MemoryRouter initialEntries={['/auth/device?user_code=code-123']}>
        <DeviceApprovalPage />
      </MemoryRouter>,
    )
    expect(screen.getByRole('textbox', { name: /Device code/ })).toHaveValue('code-123')
    expect(apiRequest).not.toHaveBeenCalled()
    fireEvent.click(screen.getByRole('button', { name: 'Authorize device' }))
    await waitFor(() => expect(apiRequest).toHaveBeenCalledWith('/api/v1/auth/device/approve', {
      method: 'POST',
      body: JSON.stringify({ userCode: 'code-123' }),
    }))
    expect(await screen.findByText('Device authorized. You can return to your application.')).toBeInTheDocument()
  })

  it('completes the web callback with the configured client id and PKCE verifier', async () => {
    sessionStorage.setItem('anex.oauth_state', 'state-1')
    sessionStorage.setItem('anex.pkce_verifier', 'verifier-1')
    sessionStorage.setItem('anex.redirect_uri', 'http://localhost/auth/callback')
    window.history.replaceState({}, '', '/auth/callback?code=code-1&state=state-1')
    vi.mocked(apiRequest).mockImplementation(async (path) => {
      if (path.startsWith('/api/v1/auth/callback'))
        return { access_token: 'token', token_type: 'Bearer', expires_in: 900 }
      if (path === '/oauth/userinfo')
        return {
          sub: 'admin',
          employeeId: 'admin',
          orgNodeId: 'org',
          sessionId: 'session',
          roles: ['PlatformAdmin'],
          scope: 'model:invoke',
          name: 'Admin',
          email: 'admin@example.com',
        }
      if (path === '/api/v1/me/permissions')
        return {
          employeeId: 'admin',
          orgNodeId: 'org',
          roles: ['PlatformAdmin'],
          permissions: ['platform:admin'],
          modelIds: [],
        }
      return { items: [] }
    })
    render(
      <AuthProvider>
        <CallbackProbe />
      </AuthProvider>,
    )
    fireEvent.click(screen.getByRole('button', { name: 'callback' }))
    await waitFor(() => expect(localStorage.getItem('anex.session')).not.toBeNull())
    const callbackCall = vi.mocked(apiRequest).mock.calls.find(([path]) => path.startsWith('/api/v1/auth/callback'))
    expect(callbackCall?.[0]).toContain('clientId=anex-web')
    expect(JSON.parse(String(callbackCall?.[1]?.body))).toMatchObject({
      code: 'code-1',
      state: 'state-1',
      codeVerifier: 'verifier-1',
    })
  })
})

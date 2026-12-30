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

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom'
import { AuthProvider } from '../auth'
import { apiRequest } from '../api/client'
import { LocaleProvider } from '../i18n'
import { AuthCallbackPage } from './AuthPages'

vi.mock('../api/client', () => ({
  apiRequest: vi.fn(),
  refreshAccessToken: vi.fn(),
  setAccessToken: vi.fn(),
  setSessionExpiredHandler: vi.fn(),
}))

function LocationProbe() {
  const location = useLocation()
  return <span data-testid="location">{location.pathname + location.search}</span>
}

function renderCallback() {
  return render(
    <LocaleProvider>
      <AuthProvider>
        <MemoryRouter initialEntries={['/auth/callback?code=code-1&state=state-1']}>
          <Routes>
            <Route path="/auth/callback" element={<AuthCallbackPage />} />
            <Route path="/employee/models" element={<LocationProbe />} />
            <Route path="/employee" element={<LocationProbe />} />
          </Routes>
        </MemoryRouter>
      </AuthProvider>
    </LocaleProvider>,
  )
}

describe('auth callback recovery', () => {
  beforeEach(() => {
    localStorage.clear()
    sessionStorage.clear()
    window.history.replaceState({}, '', '/auth/callback?code=code-1&state=state-1')
    vi.clearAllMocks()
    vi.mocked(apiRequest).mockImplementation(async (path) => {
      if (path.startsWith('/api/v1/auth/callback')) {
        return { access_token: 'token', token_type: 'Bearer', expires_in: 900 } as never
      }
      if (path === '/oauth/userinfo') {
        return {
          sub: 'employee-1',
          employeeId: 'employee-1',
          orgNodeId: 'org-1',
          sessionId: 'session-1',
          roles: ['Employee'],
          scope: 'openid model:invoke',
          name: 'Test Employee',
          email: 'employee@example.com',
        } as never
      }
      if (path === '/api/v1/me/permissions') {
        return {
          employeeId: 'employee-1',
          orgNodeId: 'org-1',
          roles: ['Employee'],
          permissions: ['employee:access'],
          modelIds: [],
        } as never
      }
      return {} as never
    })
  })

  afterEach(() => {
    window.history.replaceState({}, '', '/')
  })

  it('returns to the requested internal page after the OAuth callback', async () => {
    sessionStorage.setItem('anex.oauth_state', 'state-1')
    sessionStorage.setItem('anex.pkce_verifier', 'verifier-1')
    sessionStorage.setItem('anex.redirect_uri', 'http://localhost/auth/callback')
    sessionStorage.setItem('anex.auth_return_to', '/employee/models?range=7d')

    renderCallback()

    await waitFor(() => expect(screen.getByTestId('location')).toHaveTextContent('/employee/models?range=7d'))
  })

  it('falls back to the default workspace when the saved route is outside permissions', async () => {
    sessionStorage.setItem('anex.oauth_state', 'state-1')
    sessionStorage.setItem('anex.pkce_verifier', 'verifier-1')
    sessionStorage.setItem('anex.redirect_uri', 'http://localhost/auth/callback')
    sessionStorage.setItem('anex.auth_return_to', '/admin/users')

    renderCallback()

    await waitFor(() => expect(screen.getByTestId('location')).toHaveTextContent('/employee'))
  })
})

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

import { beforeEach, describe, expect, it, vi } from 'vitest'
import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { SnackbarProvider } from '../../components/ui/SnackbarProvider'
import { apiRequest } from '../api/client'
import { AuthProvider } from '../auth'
import { LocaleProvider } from '../i18n'
import { LoginPage } from './LoginPage'

vi.mock('../api/client', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../api/client')>()
  return { ...actual, apiRequest: vi.fn() }
})

function renderLogin() {
  return render(
    <LocaleProvider>
      <SnackbarProvider>
        <AuthProvider>
          <MemoryRouter>
            <LoginPage />
          </MemoryRouter>
        </AuthProvider>
      </SnackbarProvider>
    </LocaleProvider>,
  )
}

describe('live login options', () => {
  beforeEach(() => {
    localStorage.clear()
    sessionStorage.clear()
    vi.clearAllMocks()
    vi.stubEnv('VITE_API_MODE', 'live')
    vi.mocked(apiRequest).mockImplementation(async (path) => {
      if (path === '/api/v1/auth/providers') {
        return {
          providers: [{ id: 'feishu', displayName: 'Feishu', kind: 'Feishu' }],
          localPasswordEnabled: true,
        } as never
      }
      if (path === '/api/v1/auth/password') {
        return { access_token: 'access-token', token_type: 'Bearer', expires_in: 900 } as never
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

  it('renders only configured live sign-in methods', async () => {
    const authorization = vi.spyOn(await import('../auth'), 'beginAuthorization').mockResolvedValue()
    renderLogin()

    await screen.findByRole('button', { name: 'Continue with Feishu' })
    expect(screen.getByLabelText(/Email|邮箱/)).toBeInTheDocument()
    expect(screen.getByLabelText(/Sign-in password|密码/)).toHaveAttribute('type', 'password')
    expect(screen.queryByRole('button', { name: 'Explore employee workspace' })).not.toBeInTheDocument()

    fireEvent.click(screen.getByRole('button', { name: 'Continue with Feishu' }))
    await waitFor(() => expect(authorization).toHaveBeenCalledWith('feishu'))
  })

  it('completes local password login through the shared session flow', async () => {
    renderLogin()
    const email = await screen.findByLabelText(/Email|邮箱/)
    const password = screen.getByLabelText(/Sign-in password|密码/)

    fireEvent.change(email, { target: { value: 'employee@example.com' } })
    fireEvent.change(password, { target: { value: 'correct-password' } })
    fireEvent.click(screen.getByRole('button', { name: /Sign in|登录/ }))

    await waitFor(() => expect(localStorage.getItem('anex.session')).not.toBeNull())
    expect(apiRequest).toHaveBeenCalledWith(
      '/api/v1/auth/password',
      expect.objectContaining({ method: 'POST' }),
    )
  })
})

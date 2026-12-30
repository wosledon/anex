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
import { MemoryRouter, Route, Routes, useLocation, type MemoryRouterProps } from 'react-router-dom'
import { SnackbarProvider } from '../../components/ui/SnackbarProvider'
import { ApiError, apiRequest } from '../api/client'
import { AuthProvider } from '../auth'
import { LocaleProvider } from '../i18n'
import { LoginPage } from './LoginPage'

vi.mock('../api/client', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../api/client')>()
  return { ...actual, apiRequest: vi.fn() }
})

let passwordLoginError: unknown = null
let providerDiscovery = {
  providers: [{ id: 'feishu', displayName: 'Feishu', kind: 'Feishu' }],
  localPasswordEnabled: true,
}

function CurrentPath() {
  return <span data-testid="current-path">{useLocation().pathname}</span>
}

function renderLogin(initialEntries: MemoryRouterProps['initialEntries'] = ['/login']) {
  return render(
    <LocaleProvider>
      <SnackbarProvider>
        <AuthProvider>
          <MemoryRouter initialEntries={initialEntries}>
            <Routes>
              <Route path="/login" element={<LoginPage />} />
            </Routes>
            <CurrentPath />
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
    passwordLoginError = null
    providerDiscovery = {
      providers: [{ id: 'feishu', displayName: 'Feishu', kind: 'Feishu' }],
      localPasswordEnabled: true,
    }
    vi.stubEnv('VITE_API_MODE', 'live')
    vi.mocked(apiRequest).mockImplementation(async (path) => {
      if (path === '/api/v1/auth/providers') {
        return providerDiscovery as never
      }
      if (path === '/api/v1/auth/password') {
        if (passwordLoginError) throw passwordLoginError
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
    expect(screen.getByLabelText(/Username or email|用户名或邮箱/)).toBeInTheDocument()
    expect(screen.getByLabelText(/Sign-in password|密码/)).toHaveAttribute('type', 'password')
    expect(screen.queryByRole('button', { name: 'Explore employee workspace' })).not.toBeInTheDocument()

    fireEvent.click(screen.getByRole('button', { name: 'Continue with Feishu' }))
    await waitFor(() => expect(authorization).toHaveBeenCalledWith('feishu'))
  })

  it('explains when no live sign-in method is configured', async () => {
    providerDiscovery = { providers: [], localPasswordEnabled: false }
    renderLogin()

    expect(await screen.findByRole('status')).toHaveTextContent('No sign-in method is configured')
    expect(screen.queryByLabelText(/Username or email|用户名或邮箱/)).not.toBeInTheDocument()
  })

  it('reports provider discovery failures and lets the user retry', async () => {
    vi.mocked(apiRequest).mockRejectedValueOnce(new Error('Provider options are unavailable.'))
    renderLogin()

    expect(await screen.findByRole('alert')).toHaveTextContent('Provider options are unavailable.')
    fireEvent.click(screen.getByRole('button', { name: 'Try again' }))
    expect(await screen.findByRole('button', { name: 'Continue with Feishu' })).toBeInTheDocument()
  })

  it('shows progress only on the provider being started', async () => {
    providerDiscovery = {
      providers: [
        { id: 'company', displayName: 'Company SSO', kind: 'Oidc' },
        { id: 'feishu', displayName: 'Feishu', kind: 'Feishu' },
      ],
      localPasswordEnabled: false,
    }
    let resolveAuthorization: (() => void) | undefined
    const authorization = vi.spyOn(await import('../auth'), 'beginAuthorization').mockImplementation(
      () => new Promise<void>((resolve) => {
        resolveAuthorization = resolve
      }),
    )
    renderLogin()

    const company = await screen.findByRole('button', { name: 'Continue with Company SSO' })
    const feishu = screen.getByRole('button', { name: 'Continue with Feishu' })
    fireEvent.click(company)

    await waitFor(() => expect(company).toHaveAttribute('aria-busy', 'true'))
    expect(feishu).not.toHaveAttribute('aria-busy', 'true')
    expect(authorization).toHaveBeenCalledWith('company')
    resolveAuthorization?.()
  })

  it('shows an expired-session notice and preserves a safe return path', async () => {
    sessionStorage.setItem('anex.session_expired', '1')
    renderLogin([{ pathname: '/login', state: { from: '/employee/models' } }])

    expect(await screen.findByText('Your session has expired. Please sign in again.')).toBeInTheDocument()
    fireEvent.change(await screen.findByLabelText(/Username or email|用户名或邮箱/), {
      target: { value: 'employee@example.com' },
    })
    fireEvent.change(screen.getByLabelText(/Sign-in password|密码/), { target: { value: 'correct-password' } })
    fireEvent.click(screen.getByRole('button', { name: /Sign in|登录/ }))

    await waitFor(() => expect(screen.getByTestId('current-path')).toHaveTextContent('/employee/models'))
    expect(sessionStorage.getItem('anex.session_expired')).toBeNull()
  })

  it('offers a local password form when no external provider is configured', async () => {
    providerDiscovery = { providers: [], localPasswordEnabled: true }
    renderLogin()

    expect(await screen.findByLabelText(/Username or email|用户名或邮箱/)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /Sign in|登录/ })).toHaveAttribute('type', 'submit')
    expect(screen.queryByText('Or sign in with an account')).not.toBeInTheDocument()
  })

  it('renders additional identity providers as secondary options', async () => {
    providerDiscovery = {
      providers: [
        { id: 'company', displayName: 'Company SSO', kind: 'Oidc' },
        { id: 'feishu', displayName: 'Feishu', kind: 'Feishu' },
      ],
      localPasswordEnabled: false,
    }
    const authorization = vi.spyOn(await import('../auth'), 'beginAuthorization').mockResolvedValue()
    renderLogin()

    const additionalProvider = await screen.findByRole('button', { name: 'Continue with Feishu' })
    expect(additionalProvider.className).toContain('MuiButton-outlined')
    fireEvent.click(additionalProvider)
    await waitFor(() => expect(authorization).toHaveBeenCalledWith('feishu'))
  })

  it('shows demo shortcuts only in mock mode', async () => {
    vi.stubEnv('VITE_API_MODE', 'mock')
    renderLogin()

    fireEvent.click(await screen.findByRole('button', { name: 'Explore employee workspace' }))

    expect(JSON.parse(localStorage.getItem('anex.session') ?? '{}').roles).toContain('employee')
  })

  it('shows a generic message when local credentials are rejected', async () => {
    passwordLoginError = new ApiError('invalid credentials', 401)
    renderLogin()

    fireEvent.change(await screen.findByLabelText(/Username or email|用户名或邮箱/), { target: { value: 'employee@example.com' } })
    fireEvent.change(screen.getByLabelText(/Sign-in password|密码/), { target: { value: 'wrong-password' } })
    fireEvent.click(screen.getByRole('button', { name: /Sign in|登录/ }))

    expect(await screen.findByRole('alert')).toHaveTextContent('The sign-in details are incorrect.')
  })

  it('surfaces unexpected local sign-in errors', async () => {
    passwordLoginError = new Error('The authentication service is unavailable.')
    renderLogin()

    fireEvent.change(await screen.findByLabelText(/Username or email|用户名或邮箱/), { target: { value: 'employee@example.com' } })
    fireEvent.change(screen.getByLabelText(/Sign-in password|密码/), { target: { value: 'correct-password' } })
    fireEvent.click(screen.getByRole('button', { name: /Sign in|登录/ }))

    expect(await screen.findByRole('alert')).toHaveTextContent('The authentication service is unavailable.')
  })

  it('surfaces an identity-provider authorization error', async () => {
    vi.spyOn(await import('../auth'), 'beginAuthorization').mockRejectedValue(new Error('Provider unavailable.'))
    renderLogin()

    fireEvent.click(await screen.findByRole('button', { name: 'Continue with Feishu' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Provider unavailable.')
  })

  it('completes local password login through the shared session flow', async () => {
    renderLogin([{ pathname: '/login', state: { from: '/employee/models' } }])
    const email = await screen.findByLabelText(/Username or email|用户名或邮箱/)
    const password = screen.getByLabelText(/Sign-in password|密码/)

    fireEvent.change(email, { target: { value: 'employee@example.com' } })
    fireEvent.change(password, { target: { value: 'correct-password' } })
    fireEvent.click(screen.getByRole('button', { name: /Sign in|登录/ }))

    await waitFor(() => expect(localStorage.getItem('anex.session')).not.toBeNull())
    await waitFor(() => expect(screen.getByTestId('current-path')).toHaveTextContent('/employee/models'))
    expect(apiRequest).toHaveBeenCalledWith(
      '/api/v1/auth/password',
      expect.objectContaining({ method: 'POST' }),
    )
  })

  it('redirects existing employees away from routes outside their permissions', async () => {
    vi.stubEnv('VITE_API_MODE', 'mock')
    localStorage.setItem(
      'anex.session',
      JSON.stringify({
        id: 'employee-1',
        name: 'Test Employee',
        email: 'employee@example.com',
        organization: 'org-1',
        roles: ['employee'],
        permissions: ['employee:access'],
        scopes: [],
      }),
    )
    renderLogin([{ pathname: '/login', state: { from: '/admin/models' } }])

    await waitFor(() => expect(screen.getByTestId('current-path')).toHaveTextContent('/employee'))
  })
})

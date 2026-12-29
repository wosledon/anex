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

import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter, useNavigate } from 'react-router-dom'
import { ThemeProvider } from '@mui/material/styles'
import { describe, expect, it, vi } from 'vitest'
import theme from '../../theme/theme'
import { ConsoleLayout } from './ConsoleLayout'

vi.mock('../../shared/auth', () => ({
  useAuth: () => ({
    user: {
      id: 'admin-1',
      name: 'Admin',
      email: 'admin@anex.example',
      organization: 'Platform',
      roles: ['platform-admin'],
      permissions: ['organizations:manage', 'users:manage', 'overview:read'],
      scopes: [],
    },
    logout: vi.fn(),
  }),
}))

vi.mock('../../shared/realtime', () => ({
  useRealtime: () => ({ connected: true, simulated: false }),
}))

function NavigationProbe() {
  const navigate = useNavigate()
  return (
    <>
      <button onClick={() => navigate('/admin/users')}>Go to users</button>
      <button onClick={() => navigate(-1)}>Go back</button>
    </>
  )
}

function renderLayout() {
  return render(
    <MemoryRouter initialEntries={['/admin']}>
      <ThemeProvider theme={theme}>
        <ConsoleLayout variant="admin">
          <NavigationProbe />
        </ConsoleLayout>
      </ThemeProvider>
    </MemoryRouter>,
  )
}

describe('ConsoleLayout navigation', () => {
  it('opens the parent section when a child route becomes active', async () => {
    renderLayout()
    const parent = screen.getAllByRole('button', { name: 'Organizations & users' })[0]
    expect(parent).toHaveAttribute('aria-expanded', 'false')
    expect(parent).toHaveAttribute('aria-controls')

    fireEvent.click(screen.getByRole('button', { name: 'Go to users' }))

    await waitFor(() => expect(parent).toHaveAttribute('aria-expanded', 'true'))
    expect(screen.getAllByRole('link', { name: 'Users' }).length).toBeGreaterThan(0)
    expect(document.getElementById(parent.getAttribute('aria-controls')!)).toBeInTheDocument()
  })

  it('updates the document title with the active route', async () => {
    renderLayout()
    await waitFor(() => expect(document.title).toBe('Overview · Anex'))

    fireEvent.click(screen.getByRole('button', { name: 'Go to users' }))

    await waitFor(() => expect(document.title).toBe('Users · Anex'))
  })

  it('exposes and closes the mobile navigation drawer', async () => {
    renderLayout()
    const openButton = screen.getByLabelText('Open navigation')
    expect(openButton).toHaveAttribute('aria-expanded', 'false')
    expect(openButton).toHaveAttribute('aria-controls', 'mobile-navigation')

    fireEvent.click(openButton)
    expect(openButton).toHaveAttribute('aria-expanded', 'true')
    fireEvent.click(await screen.findByLabelText('Close navigation'))

    await waitFor(() => expect(openButton).toHaveAttribute('aria-expanded', 'false'))
  })

  it('closes the mobile drawer after navigation', async () => {
    renderLayout()
    const openButton = screen.getByLabelText('Open navigation')
    fireEvent.click(openButton)
    fireEvent.click(screen.getByText('Go to users'))

    await waitFor(() => expect(openButton).toHaveAttribute('aria-expanded', 'false'))
    fireEvent.click(screen.getByText('Go back'))
    await waitFor(() => expect(openButton).toHaveAttribute('aria-expanded', 'false'))
  })
})

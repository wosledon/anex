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
// Modified to exercise keyboard search and permitted navigation destinations (2026-12-31).

import { act, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter, useNavigate } from 'react-router-dom'
import { ThemeProvider } from '@mui/material/styles'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import theme from '../../theme/theme'
import { ConsoleLayout } from './ConsoleLayout'
import { RouteNavigationEffects } from './RouteNavigationEffects'

vi.mock('../../shared/auth', () => ({
  useAuth: () => ({
    user: {
      id: 'admin-1',
      name: 'Admin',
      email: 'admin@anex.example',
      organization: 'Platform',
      roles: ['platform-admin'],
      permissions: ['admin:access', 'organizations:manage', 'users:manage', 'overview:read'],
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
      <RouteNavigationEffects />
      <ThemeProvider theme={theme}>
        <ConsoleLayout variant="admin">
          <NavigationProbe />
        </ConsoleLayout>
      </ThemeProvider>
    </MemoryRouter>,
  )
}

beforeEach(() => {
  vi.spyOn(window, 'scrollTo').mockImplementation(() => {})
})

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

  it('finds a grouped page by path and restores focus when search is dismissed', async () => {
    renderLayout()
    const search = screen.getByRole('button', { name: 'Find page' })
    act(() => search.focus())
    fireEvent.keyDown(window, { key: 'k', ctrlKey: true })
    const input = await screen.findByRole('combobox', { name: 'Search pages' })
    expect(input).toHaveFocus()
    expect(screen.queryByRole('option', { name: /Audit logs/ })).not.toBeInTheDocument()
    fireEvent.change(input, { target: { value: '/admin/users' } })
    const option = screen.getByRole('option', { name: /Users/ })
    expect(option).toHaveAttribute('aria-selected', 'true')
    fireEvent.keyDown(input, { key: 'Escape' })
    await waitFor(() => expect(search).toHaveFocus())
    fireEvent.click(search)
    const reopened = await screen.findByRole('combobox', { name: 'Search pages' })
    expect(reopened).toHaveValue('')
    fireEvent.change(reopened, { target: { value: '/admin/users' } })
    fireEvent.keyDown(reopened, { key: 'Enter' })
    expect(document.title).toBe('Users · Anex')
    await waitFor(() => expect(screen.getByRole('main')).toHaveFocus())
  })

  it('does not open search over an active dialog or a text field', async () => {
    renderLayout()
    const search = screen.getByRole('button', { name: 'Find page' })
    fireEvent.click(search)
    await screen.findByRole('combobox', { name: 'Search pages' })
    fireEvent.keyDown(window, { key: 'k', ctrlKey: true })
    expect(screen.getAllByRole('dialog')).toHaveLength(1)
    fireEvent.keyDown(screen.getByRole('dialog'), { key: 'Escape' })
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    fireEvent.keyDown(document.body, { key: 'k', ctrlKey: true })
    const field = await screen.findByRole('combobox', { name: 'Search pages' })
    fireEvent.keyDown(field, { key: 'Escape' })
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    const input = document.createElement('input')
    document.body.appendChild(input)
    fireEvent.keyDown(input, { key: 'k', ctrlKey: true })
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    input.remove()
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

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
// Modified to check confirmation integrity, permissions and locale changes (2026-12-31).

import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, expect, it, vi } from 'vitest'
import { SnackbarProvider } from '../../components/ui/SnackbarProvider'
import { ApiError, apiRequest } from '../api/client'
import { getMockResponse } from '../api/mock-data'
import { queryKeys } from '../api/queryKeys'
import type { DeviceView, QueryPage } from '../api/view-models'
import { LocaleProvider, useI18n } from '../i18n'
import { DeviceSessionsPanel } from './DeviceSessionsPanel'

const auth = vi.hoisted(() => ({ permissions: ['devices:manage', 'devices:revoke'] }))
vi.mock('../auth', () => ({ useAuth: () => ({ user: { id: 'u-1', ...auth } }) }))
vi.mock('../api/client', async (importOriginal) => ({
  ...await importOriginal<typeof import('../api/client')>(), apiRequest: vi.fn(),
}))

const [current, peer] = getMockResponse<QueryPage<DeviceView>>('/api/v1/me/devices').items
const key = queryKeys.employee('devices', 'u-1')
const openBulkReview = () => fireEvent.click(screen.getByRole('button', { name: 'Sign out other devices' }))

function LocaleSwitch() {
  const { setLocale } = useI18n()
  return <button onClick={() => setLocale('zh-CN')}>中文</button>
}

function renderSessions(items: DeviceView[]) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false, staleTime: Infinity } } })
  client.setQueryData(key, { items, total: items.length })
  render(
    <QueryClientProvider client={client}>
      <LocaleProvider>
        <SnackbarProvider>
          <MemoryRouter><LocaleSwitch /><DeviceSessionsPanel audience="employee" /></MemoryRouter>
        </SnackbarProvider>
      </LocaleProvider>
    </QueryClientProvider>,
  )
  return client
}

afterEach(() => {
  vi.mocked(apiRequest).mockReset()
  auth.permissions = ['devices:manage', 'devices:revoke']
  localStorage.removeItem('anex.locale')
})

it('localizes missing device details after a locale switch without translating reported names', async () => {
  renderSessions([{ ...current, device: '', client: 'web', location: '' }, { ...peer, device: 'Web browser' }])
  const grid = within(screen.getByRole('grid'))
  expect(grid.getAllByText('Web browser')).toHaveLength(2)
  fireEvent.click(screen.getByRole('button', { name: '中文' }))
  expect(grid.getAllByText('Web browser')).toHaveLength(1)
  fireEvent.click(grid.getByText('浏览器'))
  expect(within(await screen.findByRole('dialog')).getByText('未上报')).toBeVisible()
})

it('does not offer a bulk sign-out without another active session', () => {
  renderSessions([current, { ...peer, status: 'expired' }])
  expect(screen.getByRole('button', { name: 'Sign out other devices' })).toBeDisabled()
})

it('requires another review when the affected sessions change while confirming', async () => {
  const client = renderSessions([current, peer])
  const additional = { ...peer, id: 'new-session' }
  vi.mocked(apiRequest).mockResolvedValue({ items: [current, peer, additional], total: 3 })
  openBulkReview()
  const dialog = within(await screen.findByRole('dialog', { name: 'Sign out other devices?' }))
  expect(dialog.getByRole('button', { name: 'Sign out other devices' })).toBeEnabled()
  act(() => { client.setQueryData(key, { items: [current, peer, additional], total: 3 }) })
  await waitFor(() => expect(dialog.getByRole('button', { name: 'Sign out other devices' })).toBeDisabled())
  expect(dialog.getByText(/session list changed/)).toBeVisible()
  fireEvent.click(dialog.getByRole('button', { name: 'Cancel' }))
  expect(vi.mocked(apiRequest).mock.calls.some(([, init]) => init?.method === 'POST')).toBe(false)
})

it('locks pending sign-out, surfaces failures and keeps the current session available', async () => {
  let rejectPost!: (error: Error) => void
  const pending = new Promise<never>((_resolve, reject) => { rejectPost = reject })
  vi.mocked(apiRequest).mockReturnValue(pending)
  renderSessions([current, peer])
  openBulkReview()
  const dialog = within(await screen.findByRole('dialog'))
  const confirm = dialog.getByRole('button', { name: 'Sign out other devices' })
  fireEvent.click(confirm)
  fireEvent.click(confirm)
  await waitFor(() => expect(dialog.getByRole('button', { name: 'Cancel' })).toBeDisabled())
  expect(apiRequest).toHaveBeenCalledOnce()
  rejectPost(new ApiError('The service is temporarily unavailable. Please try again.', 503))
  expect(await dialog.findByText(/temporarily unavailable/)).toBeVisible()
  expect(dialog.getByRole('button', { name: 'Cancel' })).toBeEnabled()
  expect(dialog.getByRole('button', { name: 'Sign out other devices' })).toBeEnabled()
  expect(dialog.queryByText(/session list changed/)).not.toBeInTheDocument()
})

it.each([
  { reason: 'without revocation permission', permissions: ['devices:manage'], includeCurrent: true },
  { reason: 'when the current device is unknown', permissions: ['devices:manage', 'devices:revoke'], includeCurrent: false },
])('keeps administrator session inspection read-only $reason', ({ permissions, includeCurrent }) => {
  auth.permissions = permissions
  const items = includeCurrent ? [current, peer] : [{ ...peer, current: false }]
  const client = new QueryClient({ defaultOptions: { queries: { retry: false, staleTime: Infinity } } })
  client.setQueryData(queryKeys.admin('devices', 'u-1'), { items, total: items.length, metrics: null })
  render(
    <QueryClientProvider client={client}>
      <LocaleProvider>
        <SnackbarProvider>
          <MemoryRouter><DeviceSessionsPanel audience="admin" /></MemoryRouter>
        </SnackbarProvider>
      </LocaleProvider>
    </QueryClientProvider>,
  )
  expect(screen.getByText('Session metrics unavailable.')).toBeVisible()
  expect(screen.queryByRole('button', { name: /Revoke/ })).not.toBeInTheDocument()
})

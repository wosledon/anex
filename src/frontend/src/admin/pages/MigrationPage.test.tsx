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
// Modified to cover stale migration previews, expiry and failure recovery (2026-12-31).
// Modified to check destination removal and restoration during directory refresh (2026-12-31).

import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, expect, it, vi } from 'vitest'
import { SnackbarProvider } from '../../components/ui/SnackbarProvider'
import { ApiError, apiRequest } from '../../shared/api/client'
import { getMockResponse } from '../../shared/api/mock-data'
import { queryKeys } from '../../shared/api/queryKeys'
import type { components } from '../../shared/api-schema'
import { MigrationPage } from './MigrationPage'

vi.mock('../../shared/auth', () => ({ useAuth: () => ({ user: { permissions: ['users:manage', 'organizations:manage'] } }) }))
vi.mock('../../shared/api/client', async (importOriginal) => ({
  ...await importOriginal<typeof import('../../shared/api/client')>(), apiRequest: vi.fn(),
}))

type Preview = components['schemas']['OrganizationMigrationPreview']
const base = '/api/v1/admin/organizations/migration'
const executePath = `${base}/execute`
const submit = () => fireEvent.click(screen.getByRole('button', { name: 'Review migration' }))
const confirm = () => screen.getByRole('button', { name: 'Confirm employee transfer' })

function employeePreview(): Preview {
  return {
    previewId: 'preview-1', confirmationToken: 'one-time-token', requiresConfirmation: true,
    expiresAt: new Date(Date.now() + 60_000).toISOString(),
    sourceOrganizationName: 'Platform Engineering', targetOrganizationName: 'Applied Research',
    affectedOrganizationCount: 2, affectedEmployeeCount: 1, affectedSessionCount: '0', affectedResourceCount: 0,
    changes: [{ entityId: 'u-1', entityType: 'User', description: 'Transfer', fromOrgNodeId: 'org-platform', toOrgNodeId: 'org-research' }],
  }
}

function renderMigration(entry = '/admin/migration?user=u-1') {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false, staleTime: Infinity } } })
  render(
    <QueryClientProvider client={client}>
      <SnackbarProvider>
        <MemoryRouter initialEntries={[entry]}><MigrationPage /></MemoryRouter>
      </SnackbarProvider>
    </QueryClientProvider>,
  )
  return client
}

async function choose(label: string, name: string) {
  fireEvent.mouseDown(await screen.findByRole('combobox', { name: label }))
  fireEvent.click(await screen.findByRole('option', { name: new RegExp(name) }))
}

function executions() {
  return vi.mocked(apiRequest).mock.calls.filter(([path]) => path === executePath)
}

afterEach(() => {
  vi.useRealTimers()
  vi.mocked(apiRequest).mockReset()
})

it('uses the current employee organization, rejects unrelated changes and never executes on cancellation', async () => {
  vi.mocked(apiRequest).mockImplementation(async (path, init) => path === `${base}/preview`
    ? { ...employeePreview(), changes: [...employeePreview().changes, ...employeePreview().changes] } as never
    : getMockResponse(path, init) as never)
  renderMigration()
  await screen.findByText('Lin Wei')
  expect(screen.getByRole('button', { name: 'Review migration' })).toBeDisabled()
  await choose('Destination organization', '— Applied Research')
  submit()
  expect(await screen.findByText(/preview is incomplete/)).toBeVisible()
  expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  expect(JSON.parse(String(vi.mocked(apiRequest).mock.calls.find(([path]) => path === `${base}/preview`)?.[1]?.body)))
    .toEqual({ organizationNodeId: 'org-platform', targetOrganizationId: 'org-research', employeeIds: ['u-1'] })
  vi.mocked(apiRequest).mockResolvedValueOnce(employeePreview())
  fireEvent.click(screen.getByRole('button', { name: 'Try again' }))
  fireEvent.click(await screen.findByRole('button', { name: 'Back to review' }))
  await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
  expect(executions()).toHaveLength(0)
})

it('disables a failed confirmation and requires a fresh preview before another attempt', async () => {
  vi.mocked(apiRequest).mockImplementation(async (path, init) => {
    if (path === `${base}/preview`) return employeePreview() as never
    if (path === executePath) throw new ApiError('The impact changed.', 409)
    return getMockResponse(path, init) as never
  })
  renderMigration()
  await choose('Destination organization', '— Applied Research')
  submit()
  fireEvent.click(await screen.findByRole('button', { name: 'Confirm employee transfer' }))
  expect(await screen.findByText(/The impact changed/)).toBeVisible()
  expect(confirm()).toBeDisabled()
  expect(JSON.parse(String(executions()[0][1]?.body))).toEqual({ previewId: 'preview-1', confirmationToken: 'one-time-token' })
  fireEvent.click(screen.getByRole('button', { name: 'Back to review' }))
  await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
  submit()
  await waitFor(() => expect(confirm()).toBeEnabled())
  expect(executions()).toHaveLength(1)
  expect(vi.mocked(apiRequest).mock.calls.filter(([path]) => path === `${base}/preview`)).toHaveLength(2)
})

it('disables confirmation when the preview expires while the dialog is open', async () => {
  vi.mocked(apiRequest).mockImplementation(async (path, init) => path === `${base}/preview`
    ? employeePreview() as never : getMockResponse(path, init) as never)
  renderMigration()
  await choose('Destination organization', '— Applied Research')
  vi.useFakeTimers()
  await act(async () => { submit() })
  await act(async () => { await vi.advanceTimersByTimeAsync(1) })
  expect(confirm()).toBeEnabled()
  act(() => { vi.advanceTimersByTime(60_001) })
  expect(confirm()).toBeDisabled()
  expect(screen.getByText(/This preview has expired/)).toBeVisible()
  expect(executions()).toHaveLength(0)
})

it('discards the review if the destination disappears and does not reopen it on refresh', async () => {
  let missing = false
  vi.mocked(apiRequest).mockImplementation(async (path, init) => {
    if (path === `${base}/preview`) return employeePreview() as never
    const result = getMockResponse<Record<string, unknown>>(path, init)
    if (missing && path.startsWith('/api/v1/admin/organizations?')) {
      const items = (result.items as { id: string }[]).filter((item) => item.id !== 'org-research')
      return { ...result, items, total: items.length, totalCount: items.length } as never
    }
    return result as never
  })
  const client = renderMigration()
  await choose('Destination organization', '— Applied Research')
  submit()
  await waitFor(() => expect(confirm()).toBeEnabled())
  const refresh = () => act(async () => { await client.invalidateQueries({ queryKey: queryKeys.adminResource('organizations') }) })
  missing = true
  await refresh()
  await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
  expect(await screen.findByText(/selected organization is no longer available/)).toBeVisible()
  expect(screen.getByRole('button', { name: 'Review migration' })).toBeDisabled()
  missing = false
  await refresh()
  await waitFor(() => expect(screen.getByRole('button', { name: 'Review migration' })).toBeEnabled())
  expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  expect(executions()).toHaveLength(0)
})

it('excludes the current parent, descendants and inactive destinations for subtree moves', async () => {
  const original = getMockResponse
  vi.mocked(apiRequest).mockImplementation(async (path, init) => {
    const result = original<Record<string, unknown>>(path, init)
    if (path.startsWith('/api/v1/admin/organizations?')) {
      const items = result.items as { id: string; status: string }[]
      items.find((item) => item.id === 'org-data')!.status = 'disabled'
    }
    return result as never
  })
  renderMigration('/admin/migration?organization=org-platform')
  await screen.findByText('Platform Engineering')
  expect(screen.queryByRole('combobox', { name: 'Employee' })).not.toBeInTheDocument()
  fireEvent.mouseDown(screen.getByRole('combobox', { name: 'New parent organization' }))
  const list = within(await screen.findByRole('listbox'))
  expect(list.queryByText('Applied Research')).not.toBeInTheDocument()
  expect(list.queryByText('Anex Industries')).not.toBeInTheDocument()
  expect(list.queryByText('Data Intelligence')).not.toBeInTheDocument()
  expect(list.getByRole('option', { name: /Customer Operations/ })).toBeVisible()
})

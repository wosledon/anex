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
// Modified to cover model filters, readiness, test results and route handoff (2026-12-31).

import { beforeEach, describe, expect, it, vi } from 'vitest'
import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { createMemoryRouter, RouterProvider } from 'react-router-dom'
import { ApiError, apiRequest } from '../../shared/api/client'
import { getMockResponse } from '../../shared/api/mock-data'
import type { EmployeeModelView, QueryPage } from '../../shared/api/view-models'
import { LocaleProvider } from '../../shared/i18n'
import { ModelsPage } from './ModelsPage'

vi.mock('../../shared/api/client', async (importOriginal) => ({
  ...await importOriginal<typeof import('../../shared/api/client')>(),
  apiRequest: vi.fn(),
}))

const catalog = getMockResponse<QueryPage<EmployeeModelView>>('/api/v1/me/models').items
const searchLabel = 'Model, capability or use case'

function renderModels(url: string, models = catalog) {
  vi.mocked(apiRequest).mockImplementation(async (path, init) => (
    path === '/api/v1/me/models' ? { items: models, total: models.length } : getMockResponse(path, init)
  ) as never)
  const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } })
  const router = createMemoryRouter([{ path: '/employee/models', element: <ModelsPage /> }], { initialEntries: [url] })
  render(
    <QueryClientProvider client={client}>
      <LocaleProvider>
        <RouterProvider router={router} />
      </LocaleProvider>
    </QueryClientProvider>,
  )
  return router
}

describe('employee model center', () => {
  beforeEach(() => {
    localStorage.clear()
    vi.mocked(apiRequest).mockReset()
  })

  it('restores URL filters and selection on same-page navigation without treating a stable ID as a keyword', async () => {
    const router = renderModels('/employee/models?category=reasoning&scope=self', [
      ...catalog,
      { ...catalog[0], id: 'other-id', name: 'Same code, different model' },
    ])
    expect(await screen.findByRole('article', { name: 'Meridian Reason' })).toBeVisible()
    await act(() => router.navigate('/employee/models?model=em-1&scope=self'))
    expect(await screen.findByRole('article', { name: 'Aurora 4.1' })).toHaveAttribute('aria-current', 'true')
    expect(screen.queryByRole('article', { name: 'Same code, different model' })).not.toBeInTheDocument()
    expect(screen.getByLabelText(searchLabel)).toHaveValue('')
    expect(screen.getByRole('link', { name: 'Use in route' })).toHaveAttribute('href', '/employee/routing?model=em-1')
    await act(() => router.navigate(-1))
    expect(await screen.findByRole('article', { name: 'Meridian Reason' })).toBeVisible()
    expect(screen.getByRole('combobox', { name: 'Category' })).toHaveTextContent('Reasoning')
    fireEvent.change(screen.getByLabelText(searchLabel), { target: { value: 'planning' } })
    expect(await screen.findByRole('article', { name: 'Meridian Reason' })).toBeVisible()
    expect(router.state.location.search).toBe('?category=reasoning&scope=self&q=planning')
    fireEvent.click(screen.getByRole('button', { name: 'Clear search' }))
    expect(screen.getByLabelText(searchLabel)).toHaveFocus()
    expect(screen.getByRole('combobox', { name: 'Category' })).toHaveTextContent('Reasoning')
    fireEvent.click(screen.getByRole('button', { name: 'Reset' }))
    expect(await screen.findByRole('article', { name: 'Aurora 4.1' })).toBeVisible()
    expect(screen.getByRole('button', { name: 'Reset' })).toBeDisabled()
    expect(router.state.location.search).toBe('?scope=self')
  })

  it('previews a native Anthropic test, sends only on confirmation and clears the result on close', async () => {
    renderModels('/employee/models?model=model%2F1', [{
      ...catalog[2], protocol: 'anthropic', description: '', code: 'public/code', id: 'model/1',
    }])
    const card = await screen.findByRole('article', { name: 'Atlas Code 70B' })
    expect(card).toHaveTextContent('Authorized Anthropic Messages model with 64,000 token context.')
    expect(within(card).getByRole('link', { name: 'Use in route' })).toHaveAttribute('href', '/employee/routing?model=model%2F1')
    fireEvent.click(within(card).getByRole('button', { name: 'Test model' }))
    const dialog = screen.getByRole('dialog', { name: 'Test Atlas Code 70B' })
    expect(dialog).toHaveAccessibleDescription(/personal token quota and estimated cost/)
    expect(dialog).toHaveTextContent('Anthropic Messages')
    expect(vi.mocked(apiRequest).mock.calls.every(([, init]) => !init?.method)).toBe(true)
    vi.mocked(apiRequest).mockClear()
    fireEvent.click(within(dialog).getByRole('button', { name: 'Run test' }))
    expect(await within(dialog).findByText('Mock response.')).toBeVisible()
    expect(dialog).toHaveTextContent('12 input · 4 output · 16 total')
    expect(dialog).toHaveTextContent(/Trace ID: [0-9A-HJKMNP-TV-Z]{26}/)
    expect(apiRequest).toHaveBeenCalledWith('/v1/messages', expect.objectContaining({
      method: 'POST', headers: expect.objectContaining({ 'anthropic-version': '2023-06-01' }),
    }))
    const body = JSON.parse(String(vi.mocked(apiRequest).mock.calls[0]?.[1]?.body))
    expect(body).toMatchObject({ model: 'public/code', stream: false, messages: [{ role: 'user' }] })
    expect(body).not.toHaveProperty('input')
    fireEvent.click(within(dialog).getByRole('button', { name: 'Done' }))
    fireEvent.click(within(card).getByRole('button', { name: 'Test model' }))
    expect(screen.getByRole('dialog')).not.toHaveTextContent('Mock response.')
    expect(screen.queryByText(/Trace ID:/)).not.toBeInTheDocument()
  })

  it('blocks duplicate paid tests and dismissal while pending, then allows a safe retry without a route supplier', async () => {
    renderModels('/employee/models?model=em-5')
    const card = await screen.findByRole('article', { name: 'Private Embed v3' })
    expect(within(card).getByRole('link', { name: 'Use in route' })).toHaveAttribute('aria-disabled', 'true')
    fireEvent.click(within(card).getByRole('button', { name: 'Test model' }))
    const dialog = screen.getByRole('dialog')
    let reject!: (error: Error) => void
    vi.mocked(apiRequest).mockClear().mockReturnValueOnce(new Promise((_, fail) => { reject = fail }) as never)
    const run = within(dialog).getByRole('button', { name: 'Run test' })
    fireEvent.click(run)
    fireEvent.click(run)
    await waitFor(() => expect(run).toBeDisabled())
    expect(within(dialog).getByRole('button', { name: 'Close' })).toBeDisabled()
    expect(within(dialog).getByRole('button', { name: 'Cancel' })).toBeDisabled()
    fireEvent.keyDown(dialog, { key: 'Escape' })
    expect(dialog).toBeVisible()
    expect(apiRequest).toHaveBeenCalledTimes(1)
    expect(apiRequest).toHaveBeenCalledWith('/v1/embeddings', expect.objectContaining({ method: 'POST' }))
    reject(new ApiError('Sensitive gateway diagnostic at https://private.invalid', 429, '01ARZ3NDEKTSV4RRFFQ69G5FAV'))
    expect(await within(dialog).findByText(/A rate or quota limit was reached/)).toBeVisible()
    expect(dialog).not.toHaveTextContent('Sensitive gateway diagnostic')
    expect(dialog).not.toHaveTextContent('private.invalid')
    expect(dialog).toHaveTextContent('01ARZ3NDEKTSV4RRFFQ69G5FAV')
    fireEvent.click(within(dialog).getByRole('button', { name: 'Test again' }))
    expect(await within(dialog).findByText(/3 dimensions/)).toBeVisible()
    expect(dialog).toHaveTextContent('12 total')
    expect(dialog).not.toHaveTextContent('01ARZ3NDEKTSV4RRFFQ69G5FAV')
    expect(vi.mocked(apiRequest).mock.calls.filter(([, init]) => init?.method === 'POST')).toHaveLength(2)
  })

  it('does not offer paid tests or new routes for unavailable or unidentifiable models', async () => {
    renderModels('/employee/models', [
      { ...catalog[0], status: 'maintenance' },
      { ...catalog[1], status: 'disabled' },
      { ...catalog[2], health: 'unhealthy' },
      { ...catalog[3], protocol: undefined },
    ])
    await screen.findByRole('article', { name: 'Aurora 4.1' })
    for (const name of ['Maintenance', 'Disabled', 'Unavailable', 'Protocol unavailable']) {
      expect(screen.getByText(name)).toBeVisible()
    }
    for (const button of screen.getAllByRole('button', { name: 'Test model' })) expect(button).toBeDisabled()
    for (const link of screen.getAllByRole('link', { name: 'Use in route' })) expect(link).toHaveAttribute('aria-disabled', 'true')
    expect(screen.queryByText(/undefined/)).not.toBeInTheDocument()
    expect(screen.getByRole('article', { name: 'Atlas Code 70B' })).not.toHaveTextContent('No compatible supplier')
  })
})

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
// Modified to exercise supplier detail, probe and write failure recovery (2026-12-31).
// Modified to cover route lookup failures, preflight locking and legacy offer repair (2026-12-31).

import { beforeEach, describe, expect, it, vi } from 'vitest'
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter } from 'react-router-dom'
import { SnackbarProvider } from '../../components/ui/SnackbarProvider'
import { apiRequest } from '../../shared/api/client'
import { getMockResponse } from '../../shared/api/mock-data'
import type { PersonalSupplierView } from '../../shared/api/view-models'
import { LocaleProvider } from '../../shared/i18n'
import { SuppliersPage } from './SuppliersPage'

vi.mock('../../shared/api/client', async (importOriginal) => ({
  ...await importOriginal<typeof import('../../shared/api/client')>(),
  apiRequest: vi.fn(),
}))

function renderSuppliers() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } })
  render(
    <QueryClientProvider client={client}>
      <LocaleProvider>
        <SnackbarProvider>
          <MemoryRouter initialEntries={['/employee/suppliers']}>
            <SuppliersPage />
          </MemoryRouter>
        </SnackbarProvider>
      </LocaleProvider>
    </QueryClientProvider>,
  )
}

function createSupplier(name: string) {
  return getMockResponse<PersonalSupplierView>('/api/v1/me/suppliers', {
    method: 'POST', body: JSON.stringify({
      name, endpoint: 'https://unreachable.invalid/v1', protocol: 'openAiResponses',
      authenticationMethod: 'bearerToken', region: 'private', secret: 'test-only-value', dataPolicyAccepted: true,
      models: [{ modelId: 'review', price: { inputPerMillionTokens: 0, outputPerMillionTokens: 1.5, currency: 'JPY' } }],
    }),
  })
}

describe('personal supplier workflow', () => {
  beforeEach(() => {
    localStorage.clear()
    vi.mocked(apiRequest).mockReset().mockImplementation(async (path, init) => getMockResponse(path, init) as never)
  })

  it('does not edit a partial configuration and shows the exact route impact of removing a model', async () => {
    renderSuppliers()
    const edit = await screen.findByRole('button', { name: 'Edit My private pool' })
    await screen.findByRole('link', { name: 'View route Daily coding' })
    expect(apiRequest).not.toHaveBeenCalledWith('/api/v1/me/suppliers/ps-1')
    expect(screen.getByRole('button', { name: 'Delete My private pool' })).toBeDisabled()
    vi.mocked(apiRequest).mockRejectedValueOnce(new Error('Offline'))
    fireEvent.click(edit)
    expect(await screen.findByText('Could not load the full supplier configuration. No changes were made.')).toBeVisible()
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Try again' }))
    expect(await screen.findByRole('combobox', { name: 'Protocol' })).toHaveTextContent('OpenAI Responses')
    expect(screen.getByRole('combobox', { name: 'Protocol' })).toHaveAttribute('aria-disabled', 'true')
    expect(screen.getByRole('combobox', { name: 'Authentication method' })).toHaveTextContent('Bearer token')
    expect(screen.getByLabelText('Replace credential (optional)')).toHaveValue('')
    expect(screen.getByLabelText('1: Input price / 1M')).toHaveValue(0.3)
    expect(screen.getAllByRole('textbox', { name: /Model ID/ }).map((input) => (input as HTMLInputElement).value)).toEqual(['qwen-coder-32b', 'deepseek-r1'])
    fireEvent.change(screen.getAllByRole('textbox', { name: /Model ID/ })[0], { target: { value: 'QWEN-coder-32b' } })
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Remove model 2' }))
    await waitFor(() => expect(screen.getAllByRole('textbox', { name: /Model ID/ })).toHaveLength(1))
    expect(screen.getByRole('textbox', { name: /Model ID/ })).toHaveValue('QWEN-coder-32b')
    expect(await screen.findByRole('alert')).toHaveTextContent(/^These routes will stop when you save: Deep research\./)
    expect(vi.mocked(apiRequest).mock.calls.some(([, init]) => init?.method === 'PUT')).toBe(false)
  })

  it('preserves a failed draft and prevents duplicate saves and accidental dismissal', async () => {
    renderSuppliers()
    fireEvent.click(await screen.findByRole('button', { name: 'Edit Research sandbox' }))
    const name = await screen.findByRole('textbox', { name: /Supplier name/ })
    fireEvent.change(name, { target: { value: 'Updated research' } })
    fireEvent.click(screen.getByRole('checkbox', { name: 'Enable supplier' }))
    fireEvent.click(screen.getByRole('checkbox', { name: /I confirm/ }))
    const save = screen.getByRole('button', { name: 'Save supplier' })
    const form = document.getElementById(save.getAttribute('form')!)!
    fireEvent.submit(form)
    expect(await screen.findByText('Enter a supplier credential.')).toBeVisible()
    const credential = screen.getByLabelText('Replace credential (optional)')
    fireEvent.change(credential, { target: { value: 'replacement-test-value' } })
    let rejectSave!: (reason: Error) => void
    const pending = new Promise((_, reject) => { rejectSave = reject })
    vi.mocked(apiRequest).mockClear().mockReturnValueOnce(pending as never)
    fireEvent.submit(form)
    fireEvent.submit(form)
    await waitFor(() => expect(screen.getByRole('button', { name: 'Close' })).toBeDisabled())
    expect(apiRequest).toHaveBeenCalledTimes(1)
    rejectSave(new Error('Offline'))
    expect(await screen.findByText('Could not save this supplier. Your changes have been kept.')).toBeVisible()
    expect(name).toHaveValue('Updated research')
    expect(credential).toHaveValue('replacement-test-value')
    fireEvent.submit(form)
    expect(await screen.findByRole('heading', { name: 'Updated research' })).toBeVisible()
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })

  it('retains prices and authentication when retrying a failed stop and a pending deletion', async () => {
    const supplier = createSupplier('Independent supplier')
    renderSuppliers()
    fireEvent.click(await screen.findByRole('button', { name: 'Stop Independent supplier' }))
    vi.mocked(apiRequest).mockRejectedValueOnce(new Error('Offline'))
    fireEvent.click(screen.getByRole('button', { name: 'Stop supplier' }))
    expect(await screen.findByText('Could not change the supplier status. Please try again.')).toBeVisible()
    expect(vi.mocked(apiRequest).mock.calls.some(([, init]) => init?.method === 'PUT')).toBe(false)
    fireEvent.click(screen.getByRole('button', { name: 'Stop supplier' }))
    expect(await screen.findByText('Supplier stopped.')).toBeVisible()
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    const [, update] = vi.mocked(apiRequest).mock.calls.find(([, init]) => init?.method === 'PUT')!
    expect(JSON.parse(String(update?.body))).toMatchObject({
      authenticationMethod: 'bearerToken', region: 'private', secret: null, status: 'inactive',
      models: [{ price: { inputPerMillionTokens: 0, outputPerMillionTokens: 1.5, currency: 'JPY' } }],
    })
    fireEvent.click(screen.getByRole('button', { name: 'Enable Independent supplier' }))
    expect(screen.getByRole('dialog')).toHaveAccessibleDescription(/Routes that already stopped will stay stopped/)
    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    fireEvent.click(screen.getByRole('button', { name: 'Delete Independent supplier' }))
    let rejectDelete!: (reason: Error) => void
    vi.mocked(apiRequest).mockReturnValueOnce(new Promise((_, reject) => { rejectDelete = reject }) as never)
    const confirm = screen.getByRole('button', { name: 'Delete supplier' })
    vi.mocked(apiRequest).mockClear()
    fireEvent.click(confirm)
    fireEvent.click(confirm)
    await waitFor(() => expect(screen.getByRole('button', { name: 'Cancel' })).toBeDisabled())
    expect(apiRequest).toHaveBeenCalledTimes(1)
    fireEvent.keyDown(screen.getByRole('dialog'), { key: 'Escape' })
    expect(confirm).toBeDisabled()
    rejectDelete(new Error('Offline'))
    expect(await screen.findByText('Could not delete this supplier. Check its routes and try again.')).toBeVisible()
    expect(confirm).toBeEnabled()
    fireEvent.click(confirm)
    expect(await screen.findByText('Personal supplier deleted.')).toBeVisible()
    expect(screen.queryByRole('article', { name: supplier.name })).not.toBeInTheDocument()
  })

  it('blocks configuration changes until route dependencies can be checked', async () => {
    createSupplier('Guarded supplier')
    vi.mocked(apiRequest).mockImplementation(async (path, init) => {
      if (path === '/api/v1/me/routes?pageSize=500') throw new Error('Routes unavailable')
      return getMockResponse(path, init) as never
    })
    renderSuppliers()
    const edit = await screen.findByRole('button', { name: 'Edit Guarded supplier' })
    expect(await screen.findByText('Could not check which personal routes use these suppliers.')).toBeVisible()
    expect(edit).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Delete Guarded supplier' })).toBeDisabled()
    vi.mocked(apiRequest).mockImplementation(async (path, init) => getMockResponse(path, init) as never)
    fireEvent.click(screen.getByRole('button', { name: 'Try again' }))
    await waitFor(() => expect(edit).toBeEnabled())
  })

  it('locks a status confirmation during the detail read and submits only one update', async () => {
    const supplier = createSupplier('Delayed status')
    renderSuppliers()
    fireEvent.click(await screen.findByRole('button', { name: 'Stop Delayed status' }))
    let release!: () => void
    vi.mocked(apiRequest).mockClear().mockReturnValueOnce(new Promise((resolve) => {
      release = () => resolve(getMockResponse(`/api/v1/me/suppliers/${supplier.id}`))
    }) as never)
    const confirm = screen.getByRole('button', { name: 'Stop supplier' })
    fireEvent.click(confirm)
    fireEvent.click(confirm)
    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))
    await waitFor(() => expect(confirm).toBeDisabled())
    fireEvent.keyDown(screen.getByRole('dialog'), { key: 'Escape' })
    expect(screen.getByRole('dialog')).toBeVisible()
    expect(apiRequest).toHaveBeenCalledTimes(1)
    release()
    expect(await screen.findByText('Supplier stopped.')).toBeVisible()
    expect(vi.mocked(apiRequest).mock.calls.filter(([, init]) => init?.method === 'PUT')).toHaveLength(1)
  })

  it.each([
    { kind: 'empty', models: [] },
    { kind: 'duplicate', models: ['Review', ' review '] },
  ])('allows repairing a legacy $kind offer list', async ({ kind, models }) => {
    const supplier = createSupplier(`Legacy ${kind} supplier`)
    vi.mocked(apiRequest).mockImplementation(async (path, init) => {
      if (path === `/api/v1/me/suppliers/${supplier.id}`) {
        if (init?.method === 'PUT') return {} as never
        return { ...supplier, models, modelPricing: [] } as never
      }
      return getMockResponse(path, init) as never
    })
    renderSuppliers()
    fireEvent.click(await screen.findByRole('button', { name: `Stop ${supplier.name}` }))
    fireEvent.click(screen.getByRole('button', { name: 'Stop supplier' }))
    expect(await screen.findByText(/Edit the supplier to fix missing or duplicate models/)).toBeVisible()
    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    fireEvent.click(screen.getByRole('button', { name: `Edit ${supplier.name}` }))
    if (models.length) fireEvent.click(await screen.findByRole('button', { name: 'Remove model 2' }))
    else fireEvent.click(await screen.findByRole('button', { name: 'Add model' }))
    fireEvent.change(screen.getByRole('textbox', { name: /Model ID/ }), { target: { value: 'Fixed model' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save supplier' }))
    expect(await screen.findByText('Personal supplier updated.')).toBeVisible()
    const [, update] = vi.mocked(apiRequest).mock.calls.find(([, init]) => init?.method === 'PUT')!
    expect(JSON.parse(String(update?.body)).models).toEqual([{ modelId: 'Fixed model', displayName: 'Fixed model', price: null }])
  })

  it('reports a rejected probe instead of HTTP success and refreshes the supplier list', async () => {
    const supplier = createSupplier('Rejected probe')
    renderSuppliers()
    const row = await screen.findByRole('article', { name: supplier.name })
    fireEvent.click(within(row).getByRole('button', { name: 'Test Rejected probe' }))
    const run = screen.getByRole('button', { name: 'Run test' })
    let release!: () => void
    vi.mocked(apiRequest).mockClear().mockReturnValueOnce(new Promise((resolve) => {
      release = () => resolve(getMockResponse(`/api/v1/me/suppliers/${supplier.id}/test`, { method: 'POST' }))
    }) as never)
    fireEvent.click(run)
    fireEvent.click(run)
    await waitFor(() => expect(screen.getByRole('button', { name: 'Done' })).toBeDisabled())
    expect(apiRequest).toHaveBeenCalledTimes(1)
    release()
    expect(await screen.findByText(/The supplier could not be reached/)).toBeVisible()
    expect(screen.queryByText('Supplier connection test passed.')).not.toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Done' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(screen.getByRole('article', { name: supplier.name })).toHaveTextContent('unhealthy')
    expect(apiRequest).toHaveBeenCalledWith('/api/v1/me/suppliers?pageSize=500')
  })
})

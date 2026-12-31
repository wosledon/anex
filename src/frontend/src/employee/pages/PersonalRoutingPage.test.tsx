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
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter } from 'react-router-dom'
import { SnackbarProvider } from '../../components/ui/SnackbarProvider'
import { apiRequest } from '../../shared/api/client'
import { getMockResponse } from '../../shared/api/mock-data'
import { LocaleProvider } from '../../shared/i18n'
import { PersonalRoutingPage } from './PersonalRoutingPage'

vi.mock('../../shared/api/client', async (importOriginal) => ({
  ...await importOriginal<typeof import('../../shared/api/client')>(),
  apiRequest: vi.fn(),
}))

function renderRoutes() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } })
  render(
    <QueryClientProvider client={client}>
      <LocaleProvider>
        <SnackbarProvider>
          <MemoryRouter initialEntries={['/employee/routing']}>
            <PersonalRoutingPage />
          </MemoryRouter>
        </SnackbarProvider>
      </LocaleProvider>
    </QueryClientProvider>,
  )
}

describe('personal route recovery', () => {
  beforeEach(() => {
    localStorage.clear()
    vi.mocked(apiRequest).mockReset().mockImplementation(async (path, init) => getMockResponse(path, init) as never)
  })

  it('prevents duplicate pending submissions and keeps the draft after a failed save', async () => {
    renderRoutes()
    fireEvent.click(await screen.findByRole('button', { name: 'New personal route' }))
    const name = screen.getByLabelText('Route name')
    fireEvent.change(name, { target: { value: 'Retry route' } })
    fireEvent.mouseDown(screen.getByRole('combobox', { name: 'Model' }))
    fireEvent.click(await screen.findByRole('option', { name: 'Atlas Code 70B · atlas-code-70b' }))
    fireEvent.mouseDown(screen.getByRole('combobox', { name: 'Primary upstream model' }))
    fireEvent.click(await screen.findByRole('option', { name: 'atlas-code-70b' }))

    let rejectSave!: (error: Error) => void
    const pending = new Promise((_, reject) => { rejectSave = reject })
    vi.mocked(apiRequest).mockClear().mockReturnValueOnce(pending as never)
    const save = screen.getByRole('button', { name: 'Save route' })
    const form = document.getElementById(save.getAttribute('form')!)!
    fireEvent.submit(form)
    fireEvent.submit(form)
    await waitFor(() => expect(save).toBeDisabled())
    expect(apiRequest).toHaveBeenCalledTimes(1)
    await waitFor(() => expect(screen.getByRole('button', { name: 'Close' })).toBeDisabled())
    rejectSave(new Error('Offline'))
    expect(await screen.findByText('Could not save this route. Your changes have been kept.')).toBeVisible()
    expect(name).toHaveValue('Retry route')
    expect(name).toBeEnabled()
    fireEvent.submit(form)
    expect(await screen.findByRole('heading', { name: 'Retry route' })).toBeVisible()
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })

  it('keeps the current route on failed status changes and failed deletions', async () => {
    renderRoutes()
    const stop = await screen.findByRole('button', { name: 'Stop' })
    vi.mocked(apiRequest).mockRejectedValueOnce(new Error('Offline'))
    fireEvent.click(stop)
    expect(await screen.findByText('Could not change the route status. Please try again.')).toBeVisible()
    expect(stop).toBeEnabled()
    fireEvent.click(screen.getByRole('button', { name: 'Delete' }))
    vi.mocked(apiRequest).mockRejectedValueOnce(new Error('Offline'))
    fireEvent.click(screen.getByRole('button', { name: 'Delete route' }))
    expect(await screen.findByText('Could not delete this route. Please try again.')).toBeVisible()
    expect(screen.getByRole('dialog')).toHaveAccessibleDescription(/Daily coding/)
    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(screen.getByRole('heading', { name: 'Daily coding' })).toBeVisible()
  })
})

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
// Modified to verify unsuccessful supplier probe feedback in the admin catalog (2026-12-31).
// Modified to check that the open drawer reflects refreshed health (2026-12-31).

import { expect, it, vi } from 'vitest'
import { fireEvent, render, screen, within } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter } from 'react-router-dom'
import { SnackbarProvider } from '../../components/ui/SnackbarProvider'
import { apiRequest } from '../../shared/api/client'
import { getMockResponse } from '../../shared/api/mock-data'
import type { QueryPage, SupplierView } from '../../shared/api/view-models'
import { LocaleProvider } from '../../shared/i18n'
import { SupplierModelCatalog } from './SupplierModelCatalog'

vi.mock('../../shared/auth', () => ({ useAuth: () => ({ user: { permissions: ['suppliers:manage'] } }) }))
vi.mock('../../shared/api/client', async (importOriginal) => ({
  ...await importOriginal<typeof import('../../shared/api/client')>(),
  apiRequest: vi.fn(),
}))

it('shows a failed supplier probe even when the API request succeeded', async () => {
  vi.mocked(apiRequest).mockImplementation(async (path, init) => {
    if (path === '/api/v1/admin/suppliers/sup-1/test') {
      const probe = getMockResponse<Record<string, unknown>>(path, init)
      const list = getMockResponse<QueryPage<SupplierView>>('/api/v1/admin/suppliers')
      list.items.find((supplier) => supplier.id === 'sup-1')!.health = 'unhealthy'
      return { ...probe, healthy: false, message: 'The supplier is unreachable.' } as never
    }
    return getMockResponse(path, init) as never
  })
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(
    <QueryClientProvider client={client}>
      <LocaleProvider>
        <SnackbarProvider>
          <MemoryRouter initialEntries={['/admin/suppliers']}>
            <SupplierModelCatalog />
          </MemoryRouter>
        </SnackbarProvider>
      </LocaleProvider>
    </QueryClientProvider>,
  )
  fireEvent.click(await screen.findByRole('button', { name: 'Supplier actions for Northstar Inference' }))
  fireEvent.click(await screen.findByRole('menuitem', { name: 'Configure supplier' }))
  fireEvent.click(await screen.findByRole('button', { name: 'Test connection' }))
  expect(await screen.findByText('The supplier could not be reached.')).toBeVisible()
  expect(screen.queryByText('Connection test completed successfully.')).not.toBeInTheDocument()
  expect(await within(screen.getByRole('dialog')).findByText('Unhealthy')).toBeVisible()
})

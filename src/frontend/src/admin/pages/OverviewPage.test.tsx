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
// Modified for the cross-surface Anex console redesign (2026-12-20).
// Modified to cover singular service-health status copy (2026-12-29).

import { fireEvent, render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { ThemeProvider } from '@mui/material/styles'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import theme from '../../theme/theme'
import type { OverviewView } from '../../shared/api/view-models'
import { OverviewPage } from './OverviewPage'

const mocks = vi.hoisted(() => ({
  useApiQuery: vi.fn(),
  showSnackbar: vi.fn(),
}))

vi.mock('../../shared/api/hooks', () => ({ useApiQuery: mocks.useApiQuery }))
vi.mock('../../components/ui/SnackbarProvider', () => ({
  useSnackbar: () => ({ showSnackbar: mocks.showSnackbar }),
  useOptionalSnackbar: () => ({ showSnackbar: mocks.showSnackbar }),
}))
vi.mock('@mui/x-charts/LineChart', () => ({
  LineChart: () => <div data-testid="line-chart" />,
}))
vi.mock('@mui/x-charts/PieChart', () => ({
  PieChart: () => <div data-testid="pie-chart" />,
}))
vi.mock('../../shared/i18n', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../shared/i18n')>()
  return {
    ...actual,
    useI18n: () => ({
      locale: 'en' as const,
      setLocale: vi.fn(),
      t: (source: string, variables: Record<string, string | number> = {}) =>
        Object.entries(variables).reduce(
          (text, [key, value]) => text.replaceAll(`{${key}}`, String(value)),
          source,
        ),
    }),
  }
})

const emptyOverview: OverviewView = {
  metrics: {
    requests: 0,
    activeEmployees: 0,
    tokens: 0,
    cacheHitRate: 0,
    cost: 0,
    budgetUsage: 0,
    successRate: 0,
    p95Latency: 0,
    approvals: 0,
  },
  trend: Array.from({ length: 7 }, (_, index) => ({
    label: `Dec ${14 + index}`,
    requests: 0,
    p95: 0,
    firstToken: 0,
    cost: 0,
  })),
  suppliers: [],
  approvals: { approved: 0, rejected: 0, timedOut: 0, revoked: 0, sources: [] },
  organizations: [],
  serviceHealth: [
    { name: 'Authentication', status: 'healthy', checkedAt: '2026-12-20T00:00:00Z' },
    { name: 'Model gateway', status: 'healthy', checkedAt: '2026-12-20T00:00:00Z' },
    { name: 'Event ingestion', status: 'healthy', checkedAt: '2026-12-20T00:00:00Z' },
    { name: 'Cost calibration', status: 'healthy', checkedAt: '2026-12-20T00:00:00Z' },
  ],
  alerts: [],
}

const overviewWithTraffic: OverviewView = {
  metrics: {
    requests: 120,
    activeEmployees: 12,
    tokens: 8400,
    cacheHitRate: 32,
    cost: 18.5,
    budgetUsage: 62,
    successRate: 99.2,
    p95Latency: 820,
    approvals: 8,
  },
  trend: [
    { label: 'Dec 19', requests: 40, p95: 760, firstToken: 240, cost: 6 },
    { label: 'Dec 20', requests: 80, p95: 880, firstToken: 310, cost: 12.5 },
  ],
  suppliers: [
    { name: 'Northstar', value: 70, latency: 700, health: 'healthy' },
    { name: 'Atlas', value: 30, latency: 900, health: 'degraded' },
  ],
  approvals: {
    approved: 5,
    rejected: 1,
    timedOut: 1,
    revoked: 1,
    sources: [{ name: 'Code CLI', value: 75, latency: 0, health: 'healthy' }],
  },
  organizations: [
    { name: 'Engineering', activeEmployees: 8 },
    { name: 'Operations', activeEmployees: 4 },
  ],
  serviceHealth: [
    { name: 'Authentication', status: 'healthy', checkedAt: '2026-12-20T00:00:00Z' },
    { name: 'Model gateway', status: 'degraded', checkedAt: '2026-12-20T00:00:00Z' },
  ],
  alerts: [{
    id: 'alert-1',
    rule: 'Latency above threshold',
    object: 'Northstar',
    severity: 'warning',
    status: 'firing',
    triggeredAt: '2026-12-20T00:00:00Z',
  }],
}

function renderOverview() {
  return render(
    <MemoryRouter>
      <ThemeProvider theme={theme}>
        <OverviewPage />
      </ThemeProvider>
    </MemoryRouter>,
  )
}

describe('OverviewPage', () => {
  beforeEach(() => {
    mocks.useApiQuery.mockReset()
    mocks.useApiQuery.mockReturnValue({
      data: emptyOverview,
      isLoading: false,
      isError: false,
      refetch: vi.fn(),
    })
  })

  it('replaces empty charts with a compact setup state and neutral metrics', () => {
    renderOverview()

    expect(screen.getByRole('heading', { name: 'Start with your first model request' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: /Configure suppliers & models/ })).toHaveAttribute('href', '/admin/suppliers')
    expect(screen.getByRole('link', { name: /Connect a client/ })).toHaveAttribute('href', '/admin/developer-portal')
    expect(screen.getByRole('link', { name: /Verify service health/ })).toHaveAttribute('href', '/admin/diagnostics')
    expect(screen.queryByRole('heading', { name: 'Upstream distribution' })).not.toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'Response latency' })).not.toBeInTheDocument()
    expect(screen.getByText('No active employees in this range')).toBeInTheDocument()
    expect(screen.getByText('No approval events in this range')).toBeInTheDocument()
    expect(screen.queryByText('degraded', { exact: true })).not.toBeInTheDocument()
    expect(screen.getAllByText('—')).toHaveLength(2)
    expect(screen.getByText(/Statistics period:/)).toBeInTheDocument()
  })

  it('renders traffic charts, supplier distribution and governance signals when data exists', () => {
    mocks.useApiQuery.mockReturnValue({
      data: overviewWithTraffic,
      isLoading: false,
      isError: false,
      refetch: vi.fn(),
    })
    renderOverview()

    expect(screen.getAllByTestId('line-chart')).toHaveLength(2)
    expect(screen.getByTestId('pie-chart')).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Upstream distribution' })).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Response latency' })).toBeInTheDocument()
    expect(screen.getByText('Northstar')).toBeInTheDocument()
    expect(screen.getByText('70%')).toBeInTheDocument()
    expect(screen.getByText('Latency above threshold')).toBeInTheDocument()
    expect(screen.getByText('1 service needs attention')).toBeInTheDocument()
    expect(screen.getByRole('progressbar', { name: 'Engineering Active employees' })).toBeInTheDocument()
    expect(screen.getByRole('progressbar', { name: 'Code CLI traffic share' })).toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'Start with your first model request' })).not.toBeInTheDocument()
  })

  it('shows a compact empty state when traffic exists without successful supplier calls', () => {
    mocks.useApiQuery.mockReturnValue({
      data: { ...overviewWithTraffic, suppliers: [] },
      isLoading: false,
      isError: false,
      refetch: vi.fn(),
    })
    renderOverview()

    expect(screen.getByText('No successful calls in this range')).toBeInTheDocument()
    expect(screen.queryByTestId('pie-chart')).not.toBeInTheDocument()
  })

  it('offers a retry when the overview request fails', () => {
    const refetch = vi.fn()
    mocks.useApiQuery.mockReturnValue({
      data: undefined,
      isLoading: false,
      isError: true,
      refetch,
    })
    renderOverview()

    expect(screen.getByText('This view could not be loaded')).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Try again' }))
    expect(refetch).toHaveBeenCalledOnce()
  })

  it('updates the overview query when the time range changes', () => {
    renderOverview()

    fireEvent.mouseDown(screen.getByRole('combobox', { name: /Time range/ }))
    fireEvent.click(screen.getByRole('option', { name: 'Today' }))

    expect(mocks.useApiQuery).toHaveBeenLastCalledWith(
      expect.any(Array),
      expect.stringContaining('range=today'),
    )
  })
})

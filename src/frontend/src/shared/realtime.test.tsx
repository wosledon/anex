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
// Modified for buyer acceptance and live journey hardening (2026-12-22).
// Modified to verify scoped realtime invalidation (2026-12-29).
// Modified to verify session revocation refreshes both device views (2026-12-31).
// Modified to verify directory notifications refresh only the affected query prefixes (2026-12-31).

import { afterEach, describe, expect, it, vi } from 'vitest'
import { act, render, waitFor } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { RealtimeProvider, useRealtime } from './realtime'
import { queryKeys } from './api/queryKeys'

const hub = vi.hoisted(() => {
  const handlers = new Map<string, (payload?: { eventType: string }) => void>()
  const connection = {
    on: vi.fn((event: string, callback: (payload?: { eventType: string }) => void) => {
      handlers.set(event, callback)
      return connection
    }),
    onreconnected: vi.fn((callback: () => void) => {
      handlers.set('reconnected', callback)
      return connection
    }),
    onclose: vi.fn((callback: () => void) => {
      handlers.set('close', callback)
      return connection
    }),
    start: vi.fn().mockResolvedValue(undefined),
    stop: vi.fn().mockResolvedValue(undefined),
  }
  const builder = {
    withUrl: vi.fn((_url: string, _options?: unknown) => builder),
    withAutomaticReconnect: vi.fn(() => builder),
    configureLogging: vi.fn(() => builder),
    build: vi.fn(() => connection),
  }
  return { handlers, connection, builder }
})

vi.mock('@microsoft/signalr', () => ({
  HubConnectionBuilder: vi.fn(function () {
    return hub.builder
  }),
  LogLevel: { Warning: 2 },
}))

const auth = vi.hoisted(() => ({
  user: { id: 'employee-1' },
  ready: true,
  loginDemo: vi.fn(),
  loginDevelopment: vi.fn(),
  completeAuthorization: vi.fn(),
  logout: vi.fn(),
}))

vi.mock('./auth', () => ({ useAuth: () => auth }))

const token = vi.hoisted(() => ({ value: 'access-token' as string | null, refreshed: 'renewed-token' as string | null }))
const refresh = vi.hoisted(() => vi.fn(async () => token.refreshed))
vi.mock('./api/client', () => ({ getAccessToken: () => token.value, refreshAccessToken: refresh }))

function RealtimeStatus() {
  const { connected } = useRealtime()
  return <div>{connected ? 'connected' : 'disconnected'}</div>
}

function renderRealtime() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  const invalidate = vi.spyOn(client, 'invalidateQueries')
  const view = render(
    <QueryClientProvider client={client}>
      <RealtimeProvider>
        <RealtimeStatus />
      </RealtimeProvider>
    </QueryClientProvider>,
  )
  return { client, invalidate, unmount: view.unmount, ...view }
}

describe('realtime query invalidation', () => {
  afterEach(() => {
    vi.clearAllMocks()
    vi.unstubAllEnvs()
  })

  it('registers backend event names and invalidates scoped query keys', async () => {
    vi.stubEnv('VITE_API_MODE', 'live')
    vi.stubEnv('VITE_SIGNALR_URL', 'http://api.test/api/v1/realtime/dashboard')
    const { client, invalidate } = renderRealtime()
    const rangedOverviewKey = queryKeys.admin('overview', '7d')
    client.setQueryData(rangedOverviewKey, {})
    await waitFor(() => expect(hub.connection.start).toHaveBeenCalled())
    expect(hub.builder.withUrl).toHaveBeenCalledWith('http://api.test/api/v1/realtime/dashboard', {
      withCredentials: true,
      accessTokenFactory: expect.any(Function),
    })
    const options = hub.builder.withUrl.mock.calls[0][1] as { accessTokenFactory: () => Promise<string | null> }
    expect(await options.accessTokenFactory()).toBe('access-token')
    expect(refresh).not.toHaveBeenCalled()

    token.value = null
    expect(await options.accessTokenFactory()).toBe('renewed-token')
    expect(refresh).toHaveBeenCalledOnce()
    token.value = 'access-token'

    hub.handlers.get('dashboardMetricsUpdated')?.()
    expect(invalidate).toHaveBeenCalledWith({ queryKey: ['anex', 'admin', 'overview'] })
    expect(invalidate).toHaveBeenCalledWith({ queryKey: ['anex', 'employee', 'overview'] })
    expect(invalidate).not.toHaveBeenCalledWith({ queryKey: ['anex'] })
    expect(invalidate).not.toHaveBeenCalledWith({ queryKey: ['anex', 'employee'] })
    await waitFor(() => expect(client.getQueryState(rangedOverviewKey)?.isInvalidated).toBe(true))
    hub.handlers.get('alertTriggered')?.()
    expect(invalidate).toHaveBeenCalledWith({ queryKey: ['anex', 'admin', 'alerts'] })
    hub.handlers.get('routeUpdated')?.()
    expect(invalidate).toHaveBeenCalledWith({ queryKey: ['anex', 'admin', 'routing'] })
    hub.handlers.get('usageEventReceived')?.()
    for (const resource of ['overview', 'usage', 'approval-events', 'costs', 'quotas', 'workspace']) {
      expect(invalidate).toHaveBeenCalledWith({ queryKey: queryKeys.employee(resource) })
    }
    expect(invalidate).not.toHaveBeenCalledWith({ queryKey: queryKeys.employee('devices') })
    expect(invalidate).not.toHaveBeenCalledWith({ queryKey: queryKeys.employee('suppliers') })
    expect(invalidate).not.toHaveBeenCalledWith({ queryKey: queryKeys.employee('api-keys') })
    hub.handlers.get('configReleaseCompleted')?.()
    expect(invalidate).toHaveBeenCalledWith({ queryKey: ['anex', 'admin', 'config-releases'] })
    hub.handlers.get('sessionRevoked')?.()
    hub.handlers.get('notification')?.({ eventType: 'OrganizationChangedEvent' })
    for (const queryKey of [queryKeys.session, queryKeys.adminResource('organizations'), queryKeys.adminResource('users'),
      queryKeys.adminResource('devices'), queryKeys.employeeResource('devices'), queryKeys.employee('overview')]) {
      expect(invalidate).toHaveBeenCalledWith({ queryKey })
    }
    hub.handlers.get('personalRouteStatusChanged')?.()
    expect(invalidate).toHaveBeenCalledWith({ queryKey: queryKeys.employee('routes') })
  })

  it('reflects disconnects and successful reconnects in the connection state', async () => {
    vi.stubEnv('VITE_API_MODE', 'live')
    vi.stubEnv('VITE_SIGNALR_URL', 'http://api.test/api/v1/realtime/dashboard')
    const { getByText } = renderRealtime()
    await waitFor(() => expect(getByText('connected')).toBeInTheDocument())

    await act(async () => {
      hub.handlers.get('close')?.()
    })
    expect(getByText('disconnected')).toBeInTheDocument()

    await act(async () => {
      hub.handlers.get('reconnected')?.()
    })
    await waitFor(() => expect(getByText('connected')).toBeInTheDocument())
  })

  it('uses the API base fallback and skips connections in mock mode', async () => {
    vi.stubEnv('VITE_API_MODE', 'live')
    vi.stubEnv('VITE_SIGNALR_URL', '')
    vi.stubEnv('VITE_API_BASE_URL', 'http://api.test')
    const live = renderRealtime()
    await waitFor(() =>
      expect(hub.builder.withUrl).toHaveBeenCalledWith('http://api.test/api/v1/realtime/dashboard', {
        withCredentials: true,
        accessTokenFactory: expect.any(Function),
      }),
    )
    live.unmount()
    hub.connection.start.mockClear()
    vi.stubEnv('VITE_API_MODE', 'mock')
    renderRealtime()
    expect(hub.connection.start).not.toHaveBeenCalled()
  })
})

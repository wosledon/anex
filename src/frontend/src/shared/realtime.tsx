/* eslint-disable react-refresh/only-export-components */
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
// Modified to invalidate only query families affected by each realtime event (2026-12-29).
// Modified to refresh device sessions and the current-session overview on revocation (2026-12-31).
// Modified to handle scoped organization and user notification events (2026-12-31).

import { HubConnectionBuilder, LogLevel, type HubConnection } from '@microsoft/signalr'
import { createContext, useContext, useEffect, useRef, useState, type ReactNode } from 'react'
import { useQueryClient, type QueryKey } from '@tanstack/react-query'
import { useAuth } from './auth'
import { queryKeys, sessionQueryKeys } from './api/queryKeys'
import { getAccessToken, refreshAccessToken } from './api/client'

type RealtimeContextValue = { connected: boolean; simulated: boolean }
const RealtimeContext = createContext<RealtimeContextValue>({ connected: false, simulated: false })

const topicKeys: Record<string, QueryKey[]> = {
  metrics: [['anex', 'admin', 'overview'], ['anex', 'employee', 'overview']],
  alerts: [['anex', 'admin', 'alerts']],
  routing: [['anex', 'admin', 'routing']],
  usage: [
    queryKeys.employee('overview'),
    queryKeys.employee('usage'),
    queryKeys.employee('approval-events'),
    queryKeys.employee('costs'),
    queryKeys.employee('quotas'),
    queryKeys.employee('workspace'),
  ],
  config: [['anex', 'admin', 'config-releases']],
  session: sessionQueryKeys,
  directory: [
    queryKeys.adminResource('organizations'), queryKeys.adminResource('users'),
    queryKeys.adminResource('devices'), queryKeys.employeeResource('devices'), queryKeys.employee('overview'),
  ],
  personalRoutes: [queryKeys.employee('routes')],
}

export function RealtimeProvider({ children }: { children: ReactNode }) {
  const { user } = useAuth()
  const queryClient = useQueryClient()
  const connectionRef = useRef<HubConnection | null>(null)
  const [connected, setConnected] = useState(false)
  const simulated = import.meta.env.VITE_API_MODE !== 'live'

  useEffect(() => {
    const realtimeUrl =
      import.meta.env.VITE_SIGNALR_URL ||
      (import.meta.env.VITE_API_BASE_URL ? `${import.meta.env.VITE_API_BASE_URL}/api/v1/realtime/dashboard` : '')
    if (!user || simulated || !realtimeUrl) return
    let active = true
    const connection = new HubConnectionBuilder()
      .withUrl(realtimeUrl, {
        withCredentials: true,
        accessTokenFactory: async () => getAccessToken() ?? (await refreshAccessToken()) ?? '',
      })
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build()
    connectionRef.current = connection
    const invalidate = (topic: string) => {
      const keys = topicKeys[topic]
      if (keys) {
        for (const key of keys) void queryClient.invalidateQueries({ queryKey: key })
      }
    }
    connection.on('dashboardMetricsUpdated', () => invalidate('metrics'))
    connection.on('alertTriggered', () => invalidate('alerts'))
    connection.on('alertUpdated', () => invalidate('alerts'))
    connection.on('routeUpdated', () => invalidate('routing'))
    connection.on('usageEventReceived', () => invalidate('usage'))
    connection.on('configReleaseCompleted', () => invalidate('config'))
    connection.on('sessionRevoked', () => invalidate('session'))
    connection.on('notification', (payload?: { eventType?: string }) => {
      if (payload?.eventType === 'UserChangedEvent' || payload?.eventType === 'OrganizationChangedEvent') invalidate('directory')
    })
    connection.on('personalRouteStatusChanged', () => invalidate('personalRoutes'))
    connection.onclose(() => active && setConnected(false))
    connection.onreconnected(() => {
      if (!active) return
      setConnected(true)
      invalidate('metrics')
    })
    connection
      .start()
      .then(() => active && setConnected(true))
      .catch(() => active && setConnected(false))
    return () => {
      active = false
      setConnected(false)
      void connection.stop()
      connectionRef.current = null
    }
  }, [user, simulated, queryClient, setConnected])

  return <RealtimeContext.Provider value={{ connected, simulated }}>{children}</RealtimeContext.Provider>
}

export function useRealtime() {
  return useContext(RealtimeContext)
}

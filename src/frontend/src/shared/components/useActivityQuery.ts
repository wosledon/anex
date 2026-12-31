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
// Modified to keep activity filters, paging and CSV exports on the same query (2026-12-31).
// Modified to retain slow thresholds and normalize legacy search parameters (2026-12-31).
// Modified to isolate scoped approval audit queries from personal activity caches (2026-12-31).

import { startTransition, useEffect, useMemo, useOptimistic, useRef, useState } from 'react'
import { useSearchParams } from 'react-router-dom'
import { keepPreviousData } from '@tanstack/react-query'
import { isMockApi } from '../api/client'
import { useApiQuery } from '../api/hooks'
import { queryKeys } from '../api/queryKeys'

export const activityRanges = { '24h': 1, '7d': 7, '30d': 30, all: 0 } as const
export type ActivityRange = keyof typeof activityRanges
export type ActivityArea = 'admin' | 'employee' | 'approvals' | 'audit-approvals'
export type CallTab = 'details' | 'failures' | 'slow' | 'models'
const mockNow = Date.parse('2026-12-20T14:00:00Z')

function positiveInt(value: string | null, fallback: number, max: number) {
  const parsed = Number(value)
  return Number.isSafeInteger(parsed) && parsed > 0 ? Math.min(parsed, max) : fallback
}

export function useActivityQuery(area: ActivityArea) {
  const [params, setParams] = useSearchParams()
  const [visibleParams, setVisibleParams] = useOptimistic(params)
  const timer = useRef<number | undefined>(undefined)
  const [draft, setDraft] = useState<string>()
  const [asOf, setAsOf] = useState(() => isMockApi ? mockNow : Date.now())
  useEffect(() => () => window.clearTimeout(timer.current), [])
  const admin = area === 'admin' || area === 'audit-approvals'
  const audit = area === 'audit-approvals'
  const approvals = area === 'approvals' || audit
  const defaultRange = area === 'admin' ? '7d' : 'all'
  const requestedRange = visibleParams.get('range') ?? defaultRange
  const range: ActivityRange = Object.hasOwn(activityRanges, requestedRange) ? requestedRange as ActivityRange : defaultRange
  const requestedTab = visibleParams.get('tab')
  const tab: CallTab = requestedTab === 'models' || requestedTab === 'slow' || requestedTab === 'failures' || requestedTab === 'details'
    ? requestedTab : visibleParams.get('status') === 'slow' ? 'slow' : 'details'
  const statusKey = admin && tab === 'slow' ? 'outcome' : 'status'
  const rawStatus = visibleParams.get(audit ? 'result' : 'status') ?? ''
  const requestedStatus = approvals ? rawStatus : tab === 'failures' ? 'failed'
    : visibleParams.get(statusKey) ?? (tab === 'slow' && rawStatus === 'slow' ? '' : rawStatus)
  const status = approvals ? requestedStatus
    : requestedStatus === 'success' || requestedStatus === 'failed' || (tab !== 'slow' && requestedStatus === 'slow') ? requestedStatus : ''
  const eventType = visibleParams.get('eventType') ?? ''
  const type = ['model', 'tool', 'mcp', 'approval'].includes(eventType) ? eventType : ''
  const search = visibleParams.get('search') ?? visibleParams.get('q') ?? ''
  const model = visibleParams.get('model') ?? ''
  const organizationId = admin ? visibleParams.get('organizationId') ?? '' : ''
  const supplierId = admin ? visibleParams.get('supplierId') ?? '' : ''
  const traceKey = audit ? 'trace' : 'traceId'
  const traceId = visibleParams.get(traceKey) ?? ''
  const pageSize = positiveInt(visibleParams.get('pageSize'), 10, 100)
  const page = positiveInt(visibleParams.get('page'), 1, 1_000_000)
  const debouncing = draft !== undefined && draft !== (traceId || search)
  const query = useMemo(() => {
    const next = new URLSearchParams()
    if (approvals) {
      if (traceId) next.set('traceId', traceId)
      if (status) next.set('status', audit && status === 'pending' ? 'requested' : status)
      return next.toString()
    }
    const days = activityRanges[range]
    if (days) {
      next.set('from', new Date(asOf - days * 86_400_000).toISOString())
      next.set('to', new Date(asOf + 1000).toISOString())
    }
    if (search.trim()) next.set('search', search.trim())
    if (traceId) next.set('traceId', traceId)
    if (model) next.set('model', model)
    if (organizationId) next.set('organizationId', organizationId)
    if (supplierId) next.set('supplierId', supplierId)
    if (tab === 'slow') {
      next.set('status', 'slow')
      if (status) next.set('outcome', status)
    } else if (status) next.set('status', status)
    if (type) next.set('eventType', type)
    return next.toString()
  }, [approvals, audit, asOf, range, search, traceId, model, organizationId, supplierId, status, tab, type])
  const callEndpoint = tab === 'models' ? '/api/v1/admin/calls/models' : tab === 'slow' ? '/api/v1/admin/calls/slow' : '/api/v1/admin/calls'
  const endpoint = audit ? '/v1/approval-events' : approvals ? '/api/v1/me/approval-events'
    : admin ? callEndpoint : '/api/v1/me/activity'
  const filtered = Boolean(search || traceId || model || organizationId || supplierId || type || status || range !== defaultRange ||
    (audit && visibleParams.get('type') === 'approval'))
  const update = (change: (next: URLSearchParams) => void, replace = false) => {
    window.clearTimeout(timer.current)
    setDraft(undefined)
    const next = new URLSearchParams(visibleParams)
    const legacySearch = next.get('q')
    if (legacySearch !== null && !next.has('search')) next.set('search', legacySearch)
    next.delete('q')
    next.delete('page')
    change(next)
    startTransition(() => {
      setVisibleParams(next)
      setParams(next, { replace: replace || audit })
    })
  }
  const setFilter = (key: string, value: string) => update((next) => {
    if (value) next.set(key, value)
    else next.delete(key)
    if (key === 'status' && tab === 'failures' && value !== 'failed') next.delete('tab')
    if (key === 'model' && tab === 'models' && value) next.set('tab', 'details')
  })
  const setSearch = (value: string) => {
    window.clearTimeout(timer.current)
    setDraft(value)
    const commit = () => update((next) => {
      next.delete('traceId')
      next.delete(audit ? 'trace' : 'search')
      if (value) next.set(audit ? 'trace' : 'search', value)
    }, true)
    if (!value || value === (traceId || search)) commit()
    else timer.current = window.setTimeout(commit, 250)
  }
  const setTab = (value: CallTab) => update((next) => {
    if (value === 'details' && visibleParams.get('status') !== 'slow') next.delete('tab')
    else next.set('tab', value)
    next.delete('outcome')
    if (value === 'failures') next.delete('status')
    else if (value === 'slow') {
      next.delete('status')
      if (tab !== 'failures' && (status === 'success' || status === 'failed')) next.set('outcome', status)
    } else if (tab === 'slow' && status) {
      next.set('status', status)
    }
  })
  const reset = () => update((next) => {
    if (audit) {
      for (const key of ['trace', 'type', 'result']) next.delete(key)
      return
    }
    for (const key of ['search', 'traceId', 'range', 'model', 'status', 'outcome', 'organizationId', 'supplierId', 'eventType']) next.delete(key)
  })
  return {
    area, tab, setTab, range, status, statusKey, type, model, organizationId, supplierId,
    search: draft ?? (traceId || search), setSearch, setFilter, reset, filtered, query, endpoint, page, pageSize, debouncing,
    refreshWindow: () => {
      if (isMockApi) return false
      setAsOf(Date.now())
      return true
    },
    setPage: (nextPage: number, nextSize: number) => update((next) => {
      next.set('page', String(nextPage + 1))
      next.set('pageSize', String(nextSize))
    }),
  }
}

export type ActivityQuery = ReturnType<typeof useActivityQuery>

export function useActivityPage<T extends { items: unknown[]; total?: number }>(activity: ActivityQuery, enabled = true) {
  const { area, endpoint, page, pageSize, query, debouncing } = activity
  const key = area === 'audit-approvals' ? queryKeys.admin('audit-logs')
    : area === 'admin' ? queryKeys.admin('calls') : queryKeys.employee(area === 'approvals' ? 'approval-events' : 'usage')
  return useApiQuery<T>(
    [...key, endpoint, query, page, pageSize], `${endpoint}?${query}&page=${page}&pageSize=${pageSize}`,
    {
      placeholderData: (previous, previousQuery) => previousQuery?.queryKey.includes(endpoint) ? keepPreviousData(previous) : undefined,
      enabled: enabled && !debouncing,
    },
  )
}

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
// Modified to share scoped session review, safe sign-out and verified MFA metrics (2026-12-31).

import { startTransition, useMemo, useOptimistic, useRef, useState, type ReactNode } from 'react'
import { useSearchParams } from 'react-router-dom'
import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Chip from '@mui/material/Chip'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { AppButton } from '../../components/ui/AppButton'
import { AppDataGrid, type GridColDef } from '../../components/ui/AppDataGrid'
import { AppDialog } from '../../components/ui/AppDialog'
import { MetricRail } from '../../components/ui/MetricRail'
import { PageHeader } from '../../components/ui/PageHeader'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import { EmptyState, ErrorState, LoadingState } from '../../components/ui/StatePanels'
import { StatusChip } from '../../components/ui/StatusChip'
import { tokens } from '../../theme/tokens'
import { useApiMutation, useApiQuery } from '../api/hooks'
import { deviceRevokeRequest } from '../api/payloads'
import { queryKeys, sessionQueryKeys } from '../api/queryKeys'
import type { components } from '../api-schema'
import type { DeviceMetricsView, DeviceView, QueryPage } from '../api/view-models'
import { useAuth } from '../auth'
import { downloadCsv, formatDate, number, percent } from '../format'
import { localeTag, useI18n } from '../i18n'
import { can } from '../permissions'
import { deviceLabel, sessionClientLabel } from '../device-labels'
import { DetailDrawer } from './DetailDrawer'
import { FilterBar } from './FilterBar'
import { Panel } from './Panel'

type Schema = components['schemas']
type DevicesResponse = QueryPage<DeviceView> & { metrics?: DeviceMetricsView | null }
type Target = { kind: 'others'; ids: string[] } | { kind: 'single'; row: DeviceView; ids: string[] }

const statusLabels = { active: 'Active', expired: 'Expired', revoked: 'Revoked' }
const shortId = (id: string) => id.slice(0, 8)

function SessionDetails({ row, admin, onRevoke }: { row: DeviceView; admin: boolean; onRevoke?: () => void }) {
  const { t, locale } = useI18n()
  const date = new Intl.DateTimeFormat(localeTag(locale), { dateStyle: 'medium', timeStyle: 'medium' })
  const timestamp = (value?: string) => value && Number.isFinite(Date.parse(value)) ? date.format(new Date(value)) : t('Not reported')
  const owner: [string, ReactNode][] = admin ? [['Employee', row.employee], ['Organization', row.organization]] : []
  const fields: [string, ReactNode][] = [
    ...owner, ['Device', deviceLabel(row, t)], ['Client', t(sessionClientLabel(row.client))], ['Location', row.location || t('Not reported')],
    ['Session ID', row.id], ['Device ID', row.deviceId],
    ['Signed in', timestamp(row.issuedAt)], ['Last activity', timestamp(row.lastActivity)],
    ['Credential expiry', timestamp(row.expiresAt)],
    ['Authentication methods', row.authenticationMethods?.join(', ') || t('Not reported')],
  ]
  return (
    <>
      <StatusChip label={statusLabels[row.status]} />
      <Box component="dl" sx={{ my: 3 }}>
        {fields.map(([label, value]) => (
          <Box key={label} sx={{ mb: 2 }}>
            <Typography component="dt" variant="caption" color="text.secondary">{t(label)}</Typography>
            <Typography component="dd" variant="body2" sx={{ m: 0, mt: 0.5, fontFamily: tokens.font.mono }}>{value}</Typography>
          </Box>
        ))}
        <Typography component="dt" variant="caption" color="text.secondary">{t('Scopes')}</Typography>
        <Stack component="dd" direction="row" useFlexGap flexWrap="wrap" spacing={0.75} sx={{ m: 0, mt: 0.75 }}>
          {row.scopes.map((scope) => <Chip key={scope} label={scope} size="small" variant="outlined" />)}
        </Stack>
      </Box>
      {onRevoke ? (
        <AppButton variant="outlined" color="error" onClick={onRevoke}>
          {admin ? t('Revoke device') : t('Sign out this session')}
        </AppButton>
      ) : null}
    </>
  )
}

export function DeviceSessionsPanel({ audience }: { audience: 'admin' | 'employee' }) {
  const admin = audience === 'admin'
  const { t } = useI18n()
  const { user } = useAuth()
  const { showSnackbar } = useSnackbar()
  const canRevoke = !admin || can(user, 'devices:revoke')
  const path = admin ? '/api/v1/admin/devices' : '/api/v1/me/devices'
  const { data, isLoading, isFetching, isError, refetch } = useApiQuery<DevicesResponse>(
    queryKeys[audience]('devices', user?.id), `${path}?pageSize=500`, { refetchInterval: 60_000 },
  )
  const [params, setParams] = useSearchParams()
  const [visibleParams, setVisibleParams] = useOptimistic(params)
  const search = visibleParams.get('q') ?? ''
  const client = visibleParams.get('client') ?? ''
  const requestedStatus = visibleParams.get('status') ?? ''
  const status = ['all', 'expired', 'revoked'].includes(requestedStatus) ? requestedStatus : ''
  const [pagination, setPagination] = useState({ page: 0, pageSize: 10 })
  const [detailId, setDetailId] = useState<string>()
  const [target, setTarget] = useState<Target | null>(null)
  const [actionError, setActionError] = useState('')
  const submitting = useRef(false)
  const revokeSession = useApiMutation<Schema['RevokeDeviceRequest'], Schema['RevokeResponse']>({
    path: '/api/v1/me/devices/revoke', invalidate: sessionQueryKeys,
  })
  const revokeDevice = useApiMutation<{ id: string }, Schema['RevokeResponse']>({
    path: ({ id }) => `/api/v1/admin/devices/${encodeURIComponent(id)}/revoke`, invalidate: sessionQueryKeys,
  })
  const revokeOthers = useApiMutation<Record<string, never>, Schema['LogoutResponse']>({
    path: '/api/v1/me/devices/revoke-others', invalidate: sessionQueryKeys,
  })
  const pending = revokeSession.isPending || revokeDevice.isPending || revokeOthers.isPending
  const { items, current, others, byDevice, clients, counts } = useMemo(() => {
    const items = data?.items ?? []
    const counts = { active: 0, expired: 0, revoked: 0 }
    const others: string[] = []
    const byDevice = new Map<string, string[]>()
    const clients = new Map<string, string | null>()
    for (const row of items) {
      if (!clients.has(row.client)) clients.set(row.client, sessionClientLabel(row.client))
      counts[row.status]++
      if (row.status !== 'active') continue
      if (!row.current) others.push(row.id)
      const ids = byDevice.get(row.deviceId)
      if (ids) ids.push(row.id)
      else byDevice.set(row.deviceId, [row.id])
    }
    if (client && !clients.has(client)) clients.set(client, null)
    return { items, current: items.find((row) => row.current), others, byDevice, clients, counts }
  }, [data, client])
  const rows = useMemo(() => {
    const query = search.trim().toLowerCase()
    return items.filter((row) => {
      if (status !== 'all' && row.status !== (status || 'active')) return false
      if (client && client !== row.client) return false
      return !query || [row.employee, row.organization, deviceLabel(row, t), row.location, row.client, t(sessionClientLabel(row.client)),
        row.id, row.deviceId, ...(row.authenticationMethods ?? [])].join(' ').toLowerCase().includes(query)
    }).sort((left, right) => Number(Boolean(right.current)) - Number(Boolean(left.current)))
  }, [items, search, client, status, t])
  const detail = items.find((row) => row.id === detailId)
  const currentActive = current?.status === 'active'
  const eligible = (row: DeviceView) => !isError && row.status === 'active' && (admin
    ? canRevoke && currentActive && row.deviceId !== current.deviceId : !row.current)
  const review = (selection: Target) => {
    if (pending || (selection.kind === 'single' ? !eligible(selection.row) : !currentActive || !others.length)) return
    setActionError('')
    setTarget(selection)
  }
  const reviewedIds = useMemo(() => new Set(target?.ids), [target])
  const affected = target?.kind === 'others' ? others
    : target?.kind === 'single' && admin ? byDevice.get(target.row.deviceId) ?? [] : target?.ids ?? []
  const selected = target?.kind === 'single' ? items.find((row) => row.id === target.row.id) : undefined
  const changed = Boolean(target && (isError || target.ids.length !== affected.length || affected.some((id) => !reviewedIds.has(id)) ||
    (target.kind === 'single' && (!selected || selected.deviceId !== target.row.deviceId || !eligible(selected))) ||
    (target.kind === 'others' && !currentActive)))

  const filter = (next: Record<string, string>) => {
    const values = new URLSearchParams(visibleParams)
    for (const [key, value] of Object.entries(next)) {
      if (value) values.set(key, value)
      else values.delete(key)
    }
    setPagination((previous) => ({ ...previous, page: 0 }))
    startTransition(() => {
      setVisibleParams(values)
      setParams(values, { replace: true })
    })
  }
  const closeReview = () => {
    if (submitting.current) return
    setTarget(null)
    setActionError('')
    if (changed || actionError) void refetch()
  }
  const confirm = async () => {
    if (!target || changed || submitting.current || pending) return
    submitting.current = true
    setActionError('')
    try {
      let message: string
      if (target.kind === 'others') {
        const result = await revokeOthers.mutateAsync({})
        const count = Number(result.revokedSessionCount)
        message = count === 0 ? t('No other active sessions remained.')
          : count === 1 ? t('Signed out one other session.') : t('Signed out {count} other sessions.', { count })
      } else {
        const result = admin
          ? await revokeDevice.mutateAsync({ id: target.row.deviceId })
          : await revokeSession.mutateAsync(deviceRevokeRequest(target.row.deviceId, target.row.id))
        message = admin ? result.revoked ? t('Device revoked. Its sessions have ended.')
          : t('This device is no longer active. The list has been refreshed.')
          : result.revoked ? t('Device session revoked.') : t('This session is no longer active. The list has been refreshed.')
      }
      setTarget(null)
      setDetailId(undefined)
      showSnackbar(message)
    } catch (error) {
      setActionError(error instanceof Error && error.message ? error.message : t('The action could not be completed. Please try again.'))
    } finally {
      submitting.current = false
    }
  }

  const columns: GridColDef<DeviceView>[] = [
    ...(admin ? [{ field: 'employee', headerName: t('Employee'), flex: 1, minWidth: 150 }] : []),
    {
      field: 'device', headerName: t('Device'), flex: 1.4, minWidth: 190,
      renderCell: ({ row }) => (
        <Stack sx={{ minWidth: 0 }}>
          <Typography variant="body2" noWrap title={deviceLabel(row, t)}>{deviceLabel(row, t)}</Typography>
          <Typography variant="caption" noWrap color={row.current ? 'primary.main' : 'text.secondary'}>
            {row.current ? `${t('Current session')} · ` : ''}{shortId(row.id)}
          </Typography>
        </Stack>
      ),
    },
    { field: 'client', headerName: t('Client'), flex: 0.8, minWidth: 120, valueFormatter: (value) => t(sessionClientLabel(String(value))) },
    { field: 'lastActivity', headerName: t('Last activity'), width: 150, valueFormatter: (value) => formatDate(String(value)) },
    { field: 'expiresAt', headerName: t('Credential expiry'), width: 150, valueFormatter: (value) => formatDate(String(value)) },
    { field: 'status', headerName: t('Status'), width: 112, renderCell: ({ row }) => <StatusChip label={statusLabels[row.status]} /> },
    ...(canRevoke ? [{
      field: 'actions', headerName: '', width: 112, sortable: false, filterable: false,
      renderCell: ({ row }: { row: DeviceView }) => !pending && eligible(row) ? (
        <AppButton size="small" color="error" aria-label={`${admin ? t('Revoke device') : t('Sign out session')} ${shortId(row.id)}`}
          onClick={(event) => {
            event.stopPropagation()
            review({ kind: 'single', row, ids: admin ? byDevice.get(row.deviceId) ?? [] : [row.id] })
          }}>
          {admin ? t('Revoke') : t('Sign out')}
        </AppButton>
      ) : null,
    }] : []),
  ]
  const clientOptions = Array.from(clients, ([value, label]) => ({ value, label: label ? t(label) : <>{value}</> }))
    .sort((left, right) => left.value.localeCompare(right.value))
  const metrics = data?.metrics
  return (
    <>
      <PageHeader
        title={admin ? t('Login & devices') : t('Login devices')}
        description={admin ? t('Review sign-ins in your scope. Select a session to inspect its permissions.')
          : t('Check where you are signed in. Signing out other devices keeps this session active.')}
        actions={admin ? (
          <AppButton variant="outlined" disabled={!rows.length || isError} onClick={() => {
            downloadCsv('anex-devices.csv', rows.map((row) => ({ ...row, device: deviceLabel(row, t),
              client: t(sessionClientLabel(row.client)), location: row.location || t('Not reported'), status: t(statusLabels[row.status]),
              scopes: row.scopes.join(' '), authenticationMethods: row.authenticationMethods?.join(' ') })))
            showSnackbar(t('Device list exported.'))
          }}>{t('Export sessions')}</AppButton>
        ) : (
          <AppButton variant="outlined" color="error" disabled={!currentActive || !others.length || isError || pending}
            onClick={() => review({ kind: 'others', ids: others })}>
            {t('Sign out other devices')}
          </AppButton>
        )}
      />
      {data && !isError ? admin ? metrics ? (
        <MetricRail dense metrics={[
          { label: t('Automatic renewals'), value: number(metrics.renewals) },
          { label: t('Replay detections'), value: number(metrics.replays), tone: metrics.replays ? 'warning' : 'default' },
          { label: t('Forced revocations'), value: number(metrics.revoked) },
          { label: t('Failed sign-ins'), value: number(metrics.failedLogins), tone: metrics.failedLogins ? 'warning' : 'default' },
          { label: t('MFA coverage'), value: metrics.mfaCoverage == null ? t('Not reported') : percent(metrics.mfaCoverage * 100),
            valueKind: metrics.mfaCoverage == null ? 'text' : 'metric', detail: t('Active sessions with reported sign-in methods'),
            tone: metrics.mfaCoverage == null ? 'default' : metrics.mfaCoverage < 1 ? 'warning' : 'positive' },
        ]} />
      ) : <ErrorState title={t('Session metrics unavailable.')} onRetry={() => void refetch()} /> : (
        <MetricRail dense metrics={[
          { label: t('Active sessions'), value: counts.active },
          { label: t('Other active sessions'), value: others.length },
          { label: t('Current session'), value: t(sessionClientLabel(current?.client ?? 'Not reported')), valueKind: 'text',
            detail: current ? <>{deviceLabel(current, t)}</> : undefined },
          { label: t('Credential expiry'), valueKind: 'text',
            value: current ? <time dateTime={current.expiresAt}>{formatDate(current.expiresAt)}</time> : '—',
            detail: current?.issuedAt ? t('Signed in {date}', { date: formatDate(current.issuedAt) }) : undefined },
        ]} />
      ) : null}
      <Panel
        title={admin ? t('Session inventory') : t('Your sessions')}
        description={admin ? t('Device revocation ends every session on that device in your scope.')
          : t('Access tokens renew automatically. Refresh tokens rotate on every use.')}
        actions={<>
          <Chip size="small" variant="outlined" label={t('Sessions: {shown} / {total}', { shown: rows.length, total: items.length })} />
          <AppButton variant="text" size="small" loading={isFetching && !isLoading} onClick={() => void refetch()}>{t('Refresh')}</AppButton>
        </>}
        sx={{ mt: 2.5 }}
      >
        {isLoading ? <LoadingState /> : isError || !data ? <ErrorState onRetry={() => void refetch()} /> : (
          <Stack spacing={2}>
            <FilterBar search={search} searchLabel={admin ? t('Employee, device or organization') : t('Device, client or session ID')}
              onSearchChange={(q) => filter({ q })}
              onReset={() => filter({ q: '', client: '', status: '' })}
              filters={[
                { name: 'status', label: t('Status'), value: status, onChange: (value) => filter({ status: value }),
                  options: [
                    { value: '', label: t('Active ({count})', { count: counts.active }) },
                    { value: 'all', label: t('All statuses') },
                    ...(['expired', 'revoked'] as const).map((value) => ({ value,
                      label: t('{status} ({count})', { status: t(statusLabels[value]), count: counts[value] }) })),
                  ] },
                { name: 'client', label: t('Client'), value: client, onChange: (value) => filter({ client: value }),
                  options: [{ value: '', label: t('All clients') }, ...clientOptions] },
              ]}
            />
            {rows.length ? (
              <AppDataGrid aria-label={admin ? t('Session inventory') : t('Your sessions')} rows={rows} columns={columns}
                getRowId={(row) => row.id} rowHeight={64} onRowClick={({ row }) => setDetailId(row.id)}
                paginationModel={{ ...pagination, page: Math.min(pagination.page, Math.max(0, Math.ceil(rows.length / pagination.pageSize) - 1)) }}
                onPaginationModelChange={setPagination} />
            ) : <EmptyState compact title={t('No matching sessions')} />}
          </Stack>
        )}
      </Panel>
      <DetailDrawer open={Boolean(detail) && !target} title={t('Session details')} onClose={() => setDetailId(undefined)}>
        {detail ? <SessionDetails row={detail} admin={admin} onRevoke={!pending && eligible(detail) ? () => review({ kind: 'single', row: detail,
          ids: admin ? byDevice.get(detail.deviceId) ?? [] : [detail.id] }) : undefined} /> : null}
      </DetailDrawer>
      <AppDialog open={Boolean(target)} onClose={closeReview} dismissDisabled={pending} size="xs"
        title={target?.kind === 'others' ? t('Sign out other devices?') : admin ? t('Revoke this device?') : t('Sign out this session?')}
        actions={<>
          <AppButton color="inherit" disabled={pending} onClick={closeReview}>{t('Cancel')}</AppButton>
          <AppButton color="error" variant="contained" disabled={changed} loading={pending} onClick={() => void confirm()}>
            {target?.kind === 'others' ? t('Sign out other devices') : admin ? t('Revoke device') : t('Sign out')}
          </AppButton>
        </>}
      >
        <Stack spacing={2}>
          {target?.kind === 'single' ? (
            <Box>
              {admin ? <Typography variant="subtitle2">{target.row.employee}</Typography> : null}
              <Typography variant="body2">{deviceLabel(target.row, t)} · {t(sessionClientLabel(target.row.client))}</Typography>
              <Typography variant="caption" color="text.secondary">{admin ? target.row.deviceId : target.row.id}</Typography>
            </Box>
          ) : null}
          <Alert severity="warning">
            {target?.kind === 'others' ? t('All other active sessions will end, including any that start before you confirm.')
              : admin ? t('All active sessions on this device will end. New sign-ins from this device will be blocked.')
                : t('Only the selected session will end. This session stays active.')}
          </Alert>
          {target?.kind === 'others' || (target?.kind === 'single' && admin) ? (
            <Typography variant="body2">{target.ids.length === 1 ? t('1 active session will be revoked.')
              : t('{count} active sessions will be revoked.', { count: target.ids.length })}</Typography>
          ) : null}
          {changed ? <Alert severity="error">{t('The session list changed. Close this dialog and review the latest list.')}</Alert> : null}
          {actionError ? <Alert severity="error">{actionError}</Alert> : null}
        </Stack>
      </AppDialog>
    </>
  )
}

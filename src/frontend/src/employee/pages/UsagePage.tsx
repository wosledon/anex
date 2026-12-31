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
// Modified to space detail values (2026-12-30).
// Modified to show currency-aware usage costs (2026-12-31).
// Modified to show scoped daily metrics and searchable, paginated personal activity (2026-12-31).
// Modified to keep the all-time selection explicit in shared activity URLs (2026-12-31).

import { useMemo, useState } from 'react'
import { personalQuotaSummary } from '../personal-quota'
import { useI18n } from '../../shared/i18n'
import { Link } from 'react-router-dom'
import type { UseQueryResult } from '@tanstack/react-query'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { PageHeader } from '../../components/ui/PageHeader'
import type { AppDataGridProps } from '../../components/ui/AppDataGrid'
import { AppButton } from '../../components/ui/AppButton'
import { StatusChip } from '../../components/ui/StatusChip'
import { MetricRail } from '../../components/ui/MetricRail'
import { ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { FilterBar } from '../../shared/components/FilterBar'
import { DetailDrawer } from '../../shared/components/DetailDrawer'
import { DetailField } from '../../shared/components/DetailField'
import { ActivityTable } from '../../shared/components/ActivityTable'
import { useActivityPage, useActivityQuery } from '../../shared/components/useActivityQuery'
import { exportActivity } from '../../shared/api/client'
import { useApiQuery } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { compact, currency, formatDate, number, percent } from '../../shared/format'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type { ActivityPageView, QuotaView, UsageView } from '../../shared/api/view-models'
import { tokens } from '../../theme/tokens'

function UsageMetrics({ data, quotas }: {
  data?: ActivityPageView
  quotas: UseQueryResult<{ quotas: QuotaView[] }, Error>
}) {
  const { t } = useI18n()
  const { primary: quota, remaining, unit } = personalQuotaSummary(quotas.data?.quotas ?? [])
  return (
    <MetricRail
      dense
      metrics={[
        { label: t('Calls today'), value: data ? number(data.todayCount) : '—' },
        { label: t('Success rate'), value: data?.successRate == null ? '—' : percent(data.successRate), tone: 'positive' },
        { label: t('Estimated cost today'), value: data ? currency.format(data.todayCost, data.currency) : '—', valueKind: 'text' },
        { label: t('Quota remaining'), value: quota && unit && remaining !== undefined ? percent(remaining) : '—',
          detail: quota && unit ? `${compact(quota.used)} / ${compact(quota.total)} ${t(unit)}` : quotas.isError ? t('Quota unavailable') : t('No personal quota configured'),
          tone: remaining === 0 ? 'critical' : remaining !== undefined && remaining <= 20 ? 'warning' : 'default' },
      ]}
    />
  )
}

export function UsagePage() {
  const { t } = useI18n()
  const [selected, setSelected] = useState<UsageView | null>(null)
  const { showSnackbar } = useSnackbar()
  const activity = useActivityQuery('employee')
  const page = useActivityPage<ActivityPageView>(activity)
  const quotas = useApiQuery<{ quotas: QuotaView[] }>(queryKeys.employee('quotas'), '/api/v1/me/quotas')
  const columns = useMemo<AppDataGridProps<UsageView>['columns']>(() => [
    { field: 'resource', headerName: t('Model / resource'), width: 240, compact: 'primary', renderCell: ({ row }) => (
      <Stack sx={{ minWidth: 0 }}>
        <Typography variant="body2" noWrap title={row.resource}>{row.resource}</Typography>
        <Typography variant="caption" color="text.secondary" noWrap>
          {t(row.type === 'approval' ? 'Approval' : row.type)} · {formatDate(row.occurredAt)}
        </Typography>
      </Stack>
    ) },
    { field: 'status', headerName: t('Status'), width: 136, compact: 'secondary', renderCell: ({ row }) => (
      <Stack sx={{ minWidth: 0 }}>
        <StatusChip label={t(row.status)} />
        {row.latency >= 10_000 ? <Typography variant="caption" noWrap color="warning.main">{t('Slow')} · {number(row.latency)} ms</Typography> : null}
      </Stack>
    ) },
    { field: 'occurredAt', headerName: t('Time'), compact: 'detail', width: 165, valueFormatter: (value) => formatDate(String(value)) },
    { field: 'type', headerName: t('Type'), width: 130,
      renderCell: ({ value }) => <StatusChip label={value === 'mcp' ? 'MCP' : t(String(value))} tone="info" variant="outlined" /> },
    {
      field: 'tokens',
      headerName: t('Tokens'),
      width: 110,
      type: 'number',
      valueFormatter: (value, row) => row.type !== 'model' && !value ? '—' : number(Number(value)),
    },
    { field: 'cost', headerName: t('Est. cost'), width: 125, type: 'number',
      valueFormatter: (value, row) => value == null ? '—' : currency.format(Number(value), row.currency) },
    { field: 'latency', headerName: t('Latency'), width: 120, type: 'number',
      valueFormatter: (value) => value ? `${number(Number(value))} ms` : '—' },
    { field: 'traceId', headerName: t('Trace ID'), width: 190, renderCell: ({ row }) => (
      <Box component="code" sx={{ fontFamily: tokens.font.mono, overflow: 'hidden', textOverflow: 'ellipsis' }}>{row.traceId}</Box>
    ) },
  ], [t])
  const { data } = page
  const refresh = () => {
    if (!activity.refreshWindow()) void page.refetch()
    void quotas.refetch()
  }
  return (
    <>
      <PageHeader
        title={t('Usage records')}
        description={t(
          'Your model, tool, MCP and tool-reported approval activity. Anex records metadata and hashes, not raw prompts or responses.',
        )}
        actions={
          <>
            <AppButton component={Link} to="/employee/approval-events" variant="outlined">
              {t('Approval events')}
            </AppButton>
            <AppButton variant="outlined" disabled={activity.debouncing || page.isPlaceholderData || !data?.total}
              onClick={async () => {
                await exportActivity('/api/v1/me/activity/export', new URLSearchParams(activity.query))
                showSnackbar(t('Usage records exported.'))
              }}>
              {t('Export usage')}
            </AppButton>
          </>
        }
      />
      <UsageMetrics data={activity.debouncing ? undefined : data} quotas={quotas} />
      <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mt: 1.5 }}>
        {t('Today’s totals cover all your completed calls. Approvals are excluded.')}
      </Typography>
      {quotas.isError ? <ErrorState title="Quota unavailable" detail="Retry to check your remaining quota." onRetry={() => void quotas.refetch()} /> : null}
      <Panel inlineActions title={t('My activity')} sx={{ mt: 2.5 }}
        description={data && !activity.debouncing ? t('{count} matching records', { count: number(data.total ?? data.items.length) }) : undefined}
        actions={<AppButton size="small" variant="text" loading={page.isFetching || quotas.isFetching} disabled={activity.debouncing} onClick={refresh}>
          {t('Refresh')}
        </AppButton>}>
        <Stack spacing={2.5} sx={{ minWidth: 0 }}>
          <FilterBar compact search={activity.search} onSearchChange={activity.setSearch} searchLabel="Resource or Trace ID"
            onReset={activity.reset} filters={[
              { name: 'eventType', label: t('Event type'), value: activity.type, emptyLabel: t('All event types'),
                onChange: (value) => activity.setFilter('eventType', value), options: [
                  { value: 'model', label: t('Model') }, { value: 'tool', label: t('Tool') },
                  { value: 'mcp', label: 'MCP' }, { value: 'approval', label: t('Approval') },
                ] },
              { name: 'status', label: t('Status'), value: activity.status, emptyLabel: t('All statuses'),
                onChange: (value) => activity.setFilter('status', value), options: [
                  { value: 'success', label: t('Success') }, { value: 'failed', label: t('Failed') }, { value: 'slow', label: t('Slow (≥10 s)') },
                ] },
              { name: 'range', label: t('Time range'), value: activity.range, width: 155,
                onChange: (value) => activity.setFilter('range', value), options: [
                  { value: '24h', label: t('Last 24 hours') }, { value: '7d', label: t('Last 7 days') },
                  { value: '30d', label: t('Last 30 days') }, { value: 'all', label: t('All time') },
                ] },
            ]} />
          <ActivityTable<UsageView> activity={activity} page={page} columns={columns} label={t('My activity')} onRowClick={setSelected}
            emptyTitle="No matching activity" emptyDetail="Try another status, event type or Trace ID." />
        </Stack>
      </Panel>
      <DetailDrawer
        open={Boolean(selected)}
        onClose={() => setSelected(null)}
        title={selected?.resource ?? 'Usage record'}
        subtitle={selected?.traceId}
      >
        {selected ? (
          <Stack spacing={2}>
            <Stack direction="row" spacing={1} useFlexGap flexWrap="wrap">
              <StatusChip label={t(selected.status)} />
              <StatusChip label={t(selected.type === 'approval' ? 'Approval' : selected.type)} tone="info" variant="outlined" />
              {selected.latency >= 10_000 ? <StatusChip label={t('Slow (≥10 s)')} tone="warning" /> : null}
            </Stack>
            <DetailField label="Time:">{formatDate(selected.occurredAt)}</DetailField>
            {selected.type === 'approval' ? (
              <DetailField label="Source approval ID:">{selected.resourceId ?? '—'}</DetailField>
            ) : <>
              <DetailField label="Resource ID:">{selected.resourceId ?? selected.resource}</DetailField>
              <DetailField label="Version:">{selected.version ?? '—'}</DetailField>
              <DetailField label="Latency:">{selected.latency ? `${number(selected.latency)} ms` : '—'}</DetailField>
              <DetailField label="Tokens:">
                {selected.type === 'model' ? number(selected.tokens) : '—'} {t('· Cost:')} {selected.cost == null ? '—' : currency.format(selected.cost, selected.currency)}
              </DetailField>
              {selected.error ? <DetailField label="Error code:">{t(selected.error)}</DetailField> : null}
            </>}
            <Typography variant="body2" color="text.secondary">
              {t(selected.type === 'approval' ? 'Anex records source approval events; it does not decide or route approvals.'
                : 'Parameters are represented by schema summaries or hashes. Raw prompt and response content is not retained.')}
            </Typography>
            {selected.type === 'approval' ? (
              <AppButton component={Link} to={`/employee/approval-events?traceId=${encodeURIComponent(selected.traceId)}`}
                size="small" onClick={() => setSelected(null)}>
                {t('View approval events')}
              </AppButton>
            ) : null}
          </Stack>
        ) : null}
      </DetailDrawer>
    </>
  )
}

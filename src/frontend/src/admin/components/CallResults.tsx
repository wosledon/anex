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
// Modified to show paginated model usage and separate call outcomes from latency (2026-12-31).

import { useMemo } from 'react'
import type { UseQueryResult } from '@tanstack/react-query'
import Box from '@mui/material/Box'
import LinearProgress from '@mui/material/LinearProgress'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { AppButton } from '../../components/ui/AppButton'
import type { AppDataGridProps } from '../../components/ui/AppDataGrid'
import { MetricRail } from '../../components/ui/MetricRail'
import { ErrorState, LoadingState } from '../../components/ui/StatePanels'
import { StatusChip } from '../../components/ui/StatusChip'
import type { CallAnalyticsView, CallView, ModelUsageView, QueryPage } from '../../shared/api/view-models'
import { ActivityTable } from '../../shared/components/ActivityTable'
import type { ActivityQuery } from '../../shared/components/useActivityQuery'
import { currency, formatDate, number, percent } from '../../shared/format'
import { useI18n } from '../../shared/i18n'
import { tokens } from '../../theme/tokens'

export function CallMetrics({ activity, summary }: {
  activity: ActivityQuery
  summary: UseQueryResult<CallAnalyticsView, Error>
}) {
  const { t } = useI18n()
  if (summary.isPending || activity.debouncing) return <LoadingState />
  if (summary.isError || !summary.data) return <ErrorState title="Call metrics could not be loaded." onRetry={() => void summary.refetch()} />
  const data = summary.data
  const requests = number(data.requests)
  return (
    <MetricRail
      dense
      metrics={[
        { label: t('Requests'), value: requests, detail: `${number(data.tokens)} ${t('Tokens')}` },
        { label: t('Success rate'), value: data.requests ? percent(data.successRate) : '—',
          detail: t('{count} succeeded', { count: number(data.successes) }), tone: 'positive' },
        { label: t('Failures'), value: number(data.failures), tone: data.failures ? 'warning' : 'default',
          detail: <AppButton size="small" variant="text" disabled={!data.failures || activity.tab === 'failures'}
            onClick={() => activity.setTab('failures')}>{t('Failure analysis')}</AppButton> },
        { label: t('P95 latency'), value: data.requests ? `${number(data.p95)} ms` : '—',
          detail: <AppButton size="small" variant="text" disabled={!data.slow || activity.tab === 'slow'}
            onClick={() => activity.setTab('slow')}>{t('{count} slow (≥10 s)', { count: number(data.slow) })}</AppButton> },
      ]}
    />
  )
}

function CallOutcome({ row }: { row: CallView }) {
  const { t } = useI18n()
  const failed = row.status === 'failed'
  return (
    <Stack sx={{ minWidth: 0 }}>
      <StatusChip label={failed ? t('Failed') : t('Success')} />
      {row.latency >= 10_000 ? (
        <Typography variant="caption" noWrap color="warning.main">{t('Slow')} · {number(row.latency)} ms</Typography>
      ) : null}
    </Stack>
  )
}

export function CallRows({ activity, page, onSelect }: {
  activity: ActivityQuery
  page: UseQueryResult<QueryPage<CallView>, Error>
  onSelect: (row: CallView) => void
}) {
  const { t } = useI18n()
  const columns = useMemo<AppDataGridProps<CallView>['columns']>(() => [
    { field: 'model', headerName: t('Model'), width: 190, compact: 'primary', renderCell: ({ row }) => (
      <Stack sx={{ minWidth: 0 }}>
        <Typography variant="body2" noWrap title={row.model}>{row.model}</Typography>
        <Typography variant="caption" noWrap color="text.secondary">{row.actor} · {formatDate(row.occurredAt)}</Typography>
      </Stack>
    ) },
    { field: 'status', headerName: t('Outcome'), width: 140, compact: 'secondary', renderCell: ({ row }) => <CallOutcome row={row} /> },
    { field: 'actor', headerName: t('Employee / workload'), width: 205 },
    { field: 'organization', headerName: t('Organization / service'), width: 195 },
    { field: 'latency', headerName: t('Latency'), compact: 'detail', width: 115, type: 'number', align: 'left', headerAlign: 'left',
      valueFormatter: (value) => `${number(Number(value))} ms` },
    { field: 'occurredAt', headerName: t('Time'), width: 150, valueFormatter: (value) => formatDate(String(value)) },
    { field: 'supplier', headerName: t('Final supplier'), width: 180 },
    { field: 'tokens', headerName: t('Tokens'), width: 105, type: 'number', valueFormatter: (value) => number(Number(value)) },
    { field: 'cost', headerName: t('Est. cost'), width: 125, type: 'number',
      valueFormatter: (_value, row) => currency.format(row.cost, row.currency) },
    { field: 'traceId', headerName: t('Trace ID'), width: 190, renderCell: ({ row }) => (
      <Box component="code" sx={{ fontFamily: tokens.font.mono, overflow: 'hidden', textOverflow: 'ellipsis' }}>{row.traceId}</Box>
    ) },
  ], [t])
  return <ActivityTable activity={activity} page={page} columns={columns} label={t('Request details')} onRowClick={onSelect}
    emptyTitle={activity.tab === 'slow' ? 'No slow requests in this view' : 'No calls match these filters'}
    emptyDetail={activity.tab === 'slow' ? 'Slow requests take at least 10 seconds, whether they succeed or fail.' : 'Reset the filters or widen the time range.'} />
}

export function ModelRows({ activity, page }: {
  activity: ActivityQuery
  page: UseQueryResult<QueryPage<ModelUsageView>, Error>
}) {
  const { t } = useI18n()
  const max = Math.max(1, ...(page.data?.items.map((row) => row.calls) ?? []))
  const columns = useMemo<AppDataGridProps<ModelUsageView>['columns']>(() => [
    { field: 'model', headerName: t('Model'), compact: 'primary', minWidth: 150, flex: 1,
      renderCell: ({ row }) => <Stack sx={{ minWidth: 0 }}>
        <Typography variant="body2" noWrap title={row.model}>{row.model}</Typography>
        <Typography component="span" variant="caption" color="primary.main">{t('View requests →')}</Typography>
      </Stack> },
    { field: 'calls', headerName: t('Requests'), width: 170, compact: 'secondary', renderCell: ({ row }) => (
      <Stack spacing={0.5} sx={{ width: '100%', pr: 1 }}>
        <Typography variant="body2">{number(row.calls)}</Typography>
        <LinearProgress variant="determinate" value={row.calls / max * 100} aria-hidden="true" />
      </Stack>
    ) },
    { field: 'callers', headerName: t('Active callers'), width: 140, type: 'number', valueFormatter: (value) => number(Number(value)) },
    { field: 'successRate', headerName: t('Success rate'), compact: 'detail', width: 145, type: 'number', valueFormatter: (value) => percent(Number(value)) },
    { field: 'averageLatency', headerName: t('Avg latency'), width: 140, type: 'number', valueFormatter: (value) => `${number(Math.round(Number(value)))} ms` },
    { field: 'cost', headerName: t('Est. cost'), width: 135, type: 'number', valueFormatter: (_value, row) => currency.format(row.cost, row.currency) },
    { field: 'actions', headerName: t('Actions'), width: 155, renderCell: ({ row }) => (
      <AppButton variant="text" size="small" aria-label={t('View requests for {model}', { model: row.model })}
        onClick={() => activity.setFilter('model', row.model)}>{t('View requests')}</AppButton>
    ) },
  ], [activity, max, t])
  return <ActivityTable activity={activity} page={page} columns={columns} getRowId={(row) => row.model}
    onRowClick={({ model }) => activity.setFilter('model', model)}
    label={t('Model usage')} emptyTitle="No model usage in this view" emptyDetail="Reset the filters or widen the time range." />
}

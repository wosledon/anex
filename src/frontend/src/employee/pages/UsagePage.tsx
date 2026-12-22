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
import { useI18n } from '../../shared/i18n'

import { useMemo, useState } from 'react'
import { Link } from 'react-router-dom'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppDataGrid, type GridColDef } from '../../components/ui/AppDataGrid'
import { AppButton } from '../../components/ui/AppButton'
import { StatusChip } from '../../components/ui/StatusChip'
import { MetricRail } from '../../components/ui/MetricRail'
import { LoadingState, ErrorState, EmptyState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { FilterBar } from '../../shared/components/FilterBar'
import { DetailDrawer } from '../../shared/components/DetailDrawer'
import { useApiQuery } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { compact, currency, downloadCsv, formatDate, number, percent } from '../../shared/format'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type { QuotaView, QueryPage, UsageView } from '../../shared/api/view-models'

export function UsagePage() {
  const { t } = useI18n()

  const [search, setSearch] = useState('')
  const [status, setStatus] = useState('')
  const [type, setType] = useState('')
  const [selected, setSelected] = useState<UsageView | null>(null)
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<QueryPage<UsageView>>(
    queryKeys.employee('usage'),
    '/api/v1/me/usage',
  )
  const quotas = useApiQuery<{ quotas: QuotaView[] }>(queryKeys.employee('quotas'), '/api/v1/me/quotas')
  const tokenQuota = quotas.data?.quotas.find((quota) => quota.dimension === 'tokens') ?? quotas.data?.quotas[0]
  const rows = useMemo(
    () =>
      data?.items.filter(
        (item) =>
          (!search || `${item.resource} ${item.traceId}`.toLowerCase().includes(search.toLowerCase())) &&
          (!status || item.status === status) &&
          (!type || item.type === type),
      ) ?? [],
    [data, search, status, type],
  )
  const columns: GridColDef<UsageView>[] = [
    { field: 'occurredAt', headerName: t('Time'), width: 170, valueFormatter: (value) => formatDate(String(value)) },
    { field: 'resource', headerName: t('Model / resource'), width: 240 },
    {
      field: 'type',
      headerName: t('Type'),
      width: 130,
      renderCell: ({ value }) => <StatusChip label={t(String(value))} tone="info" variant="outlined" />,
    },
    {
      field: 'status',
      headerName: t('Status'),
      width: 120,
      renderCell: ({ value }) => <StatusChip label={t(String(value))} />,
    },
    {
      field: 'tokens',
      headerName: t('Tokens'),
      width: 110,
      type: 'number',
      valueFormatter: (value) => number(Number(value)),
    },
    {
      field: 'cost',
      headerName: t('Est. cost'),
      width: 120,
      type: 'number',
      valueFormatter: (value) => currency.format(Number(value)),
    },
    {
      field: 'latency',
      headerName: t('Latency'),
      width: 120,
      type: 'number',
      valueFormatter: (value) => `${number(Number(value))} ms`,
    },
    { field: 'traceId', headerName: t('Trace ID'), width: 180 },
  ]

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
            <AppButton
              variant="outlined"
              onClick={() => {
                downloadCsv('my-anex-usage.csv', rows)
                showSnackbar(t('Usage records exported.'))
              }}
            >
              {t('Export usage')}
            </AppButton>
          </>
        }
      />
      {data ? (
        <MetricRail
          metrics={[
            {
              label: t('Recorded calls'),
              value: data.total ?? data.items.length,
              detail: t('Latest {count} records shown', { count: data.items.length }),
            },
            {
              label: t('Success rate'),
              value: data.items.length
                ? percent((data.items.filter((item) => item.status === 'success').length / data.items.length) * 100)
                : '—',
              detail: t('Latest loaded records'),
              tone: 'positive',
            },
            {
              label: t('Estimated cost'),
              value: currency.format(data.items.reduce((sum, item) => sum + item.cost, 0)),
              detail: t('Latest loaded records'),
            },
            {
              label: t('Quota remaining'),
              value:
                tokenQuota && tokenQuota.total > 0
                  ? percent(Math.max(0, 100 - (tokenQuota.used / tokenQuota.total) * 100))
                  : '—',
              detail: tokenQuota
                ? t('{used} / {total} tokens', {
                    used: compact(tokenQuota.used),
                    total: compact(tokenQuota.total),
                  })
                : t('No personal quota configured'),
              tone: tokenQuota?.status === 'exceeded' ? 'critical' : 'warning',
            },
          ]}
        />
      ) : null}
      <Panel title={t('My activity')} bodySx={{ p: 2.5 }} sx={{ mt: 2.5 }}>
        <FilterBar
          search={search}
          onSearchChange={setSearch}
          searchLabel={t('Resource or Trace ID')}
          filters={[
            {
              name: 'status',
              label: t('Status'),
              value: status,
              onChange: setStatus,
              options: [
                { value: 'success', label: t('Success') },
                { value: 'failed', label: t('Failed') },
              ],
            },
            {
              name: 'type',
              label: t('Event type'),
              value: type,
              onChange: setType,
              options: ['model', 'tool', 'mcp', 'approval'].map((value) => ({
                value,
                label: value === 'mcp' ? 'MCP' : value[0].toUpperCase() + value.slice(1),
              })),
            },
          ]}
        />
        {isLoading ? (
          <LoadingState />
        ) : isError || !data ? (
          <ErrorState onRetry={() => void refetch()} />
        ) : rows.length === 0 ? (
          <EmptyState title={t('No matching activity')} detail={t('Try another status, event type or Trace ID.')} />
        ) : (
          <AppDataGrid rows={rows} columns={columns} onRowClick={({ row }) => setSelected(row)} sx={{ mt: 2 }} />
        )}
      </Panel>
      <DetailDrawer
        open={Boolean(selected)}
        onClose={() => setSelected(null)}
        title={selected?.resource ?? 'Usage record'}
        subtitle={selected?.traceId}
      >
        {selected ? (
          <Stack spacing={2}>
            <StatusChip label={t(String(selected.status))} />
            <StatusChip label={t(String(selected.type))} tone="info" variant="outlined" />
            <Typography variant="body2">
              {t('Resource ID:')}
              {selected.resourceId ?? 'Model call'}
            </Typography>
            <Typography variant="body2">
              {t('Version:')}
              {selected.version ?? '—'}
            </Typography>
            <Typography variant="body2">
              {t('Latency:')}
              {number(selected.latency)} ms
            </Typography>
            <Typography variant="body2">
              {t('Tokens:')}
              {number(selected.tokens)}
              {t('· Cost:')}
              {currency.format(selected.cost)}
            </Typography>
            {selected.error ? (
              <Typography variant="body2" color="error.main">
                {selected.error}
              </Typography>
            ) : null}
            <Typography variant="body2" color="text.secondary">
              {t(
                'Parameters are represented by schema summaries or hashes. Raw prompt and response content is not retained.',
              )}
            </Typography>
            {selected.type === 'approval' ? (
              <AppButton component={Link} to="/employee/approval-events" size="small" onClick={() => setSelected(null)}>
                {t('View approval events')}
              </AppButton>
            ) : null}
          </Stack>
        ) : null}
      </DetailDrawer>
    </>
  )
}

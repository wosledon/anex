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
// Modified to space detail values (2026-12-30).
// Modified to preserve audit drill-down filters in the URL (2026-12-31).
import { useI18n } from '../../shared/i18n'

import { useState } from 'react'
import { useSearchParams } from 'react-router-dom'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppDataGrid, type GridColDef } from '../../components/ui/AppDataGrid'
import { AppButton } from '../../components/ui/AppButton'
import { StatusChip } from '../../components/ui/StatusChip'
import { MetricRail } from '../../components/ui/MetricRail'
import { EmptyState, LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { FilterBar } from '../../shared/components/FilterBar'
import { DetailDrawer } from '../../shared/components/DetailDrawer'
import { DetailField } from '../../shared/components/DetailField'
import { useApiQuery } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { downloadCsv, formatDate, percent } from '../../shared/format'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type { AuditView, QueryPage } from '../../shared/api/view-models'

type AuditResponse = QueryPage<AuditView> & { integrity: { algorithm: string; verified: number; lastArchive: string } }

export function AuditLogsPage() {
  const { t } = useI18n()

  const [params, setParams] = useSearchParams()
  const search = params.get('trace') ?? ''
  const auditType = params.get('type')
  const auditResult = params.get('result')
  const type = auditType === 'management' || auditType === 'approval' ? auditType : ''
  const result = auditResult === 'success' || auditResult === 'failed' ? auditResult : ''
  const setFilter = (key: 'trace' | 'type' | 'result', value: string) => {
    const next = new URLSearchParams(params)
    if (value) next.set(key, value)
    else next.delete(key)
    setParams(next, { replace: true })
  }
  const resetFilters = () => {
    const next = new URLSearchParams(params)
    next.delete('trace')
    next.delete('type')
    next.delete('result')
    setParams(next, { replace: true })
  }
  const [selected, setSelected] = useState<AuditView | null>(null)
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<AuditResponse>(
    queryKeys.admin('audit-logs'),
    '/api/v1/admin/audit-logs',
  )
  const rows =
    data?.items.filter(
      (item) =>
        (!search ||
          `${item.actor} ${item.event} ${item.object} ${item.traceId}`.toLowerCase().includes(search.toLowerCase())) &&
        (!type || item.type === type) &&
        (!result || item.result === result),
    ) ?? []
  const columns: GridColDef<AuditView>[] = [
    { field: 'occurredAt', headerName: t('Time'), width: 170, valueFormatter: (value) => formatDate(String(value)) },
    { field: 'actor', headerName: t('Actor / source'), width: 190 },
    { field: 'event', headerName: t('Event'), width: 280 },
    { field: 'object', headerName: t('Object'), width: 210 },
    {
      field: 'result',
      headerName: t('Result'),
      width: 120,
      renderCell: ({ value }) => <StatusChip label={t(String(value))} />,
    },
    {
      field: 'integrity',
      headerName: t('Integrity'),
      width: 120,
      renderCell: ({ value }) => <StatusChip label={t(String(value))} variant="outlined" />,
    },
    { field: 'traceId', headerName: t('Trace ID'), width: 180 },
  ]

  return (
    <>
      <PageHeader
        title={t('Audit logs')}
        description={t(
          'Append-only records of management changes, credential activity and tool-reported approval events. Anex never decides approvals.',
        )}
        actions={
          <AppButton
            variant="outlined"
            onClick={() => {
              downloadCsv('anex-audit.csv', rows)
              showSnackbar(t('Audit records exported.'))
            }}
          >
            {t('Export audit')}
          </AppButton>
        }
      />
      {data ? (
        <MetricRail
          metrics={[
            { label: t('Records'), value: data.total },
            { label: t('Verified integrity'), value: percent(data.integrity.verified, 2), tone: 'positive' },
            { label: t('Signature algorithm'), value: data.integrity.algorithm },
            { label: t('Last archive'), value: data.integrity.lastArchive.slice(0, 10) },
          ]}
        />
      ) : null}
      <Panel
        title={t('Audit trail')}
        description={t(
          'Filter by actor, object, event type, result or Trace ID. Raw content is not part of the audit contract.',
        )}
        bodySx={{ p: 2.5 }}
        sx={{ mt: 2.5 }}
      >
        <FilterBar
          search={search}
          onSearchChange={(value) => setFilter('trace', value)}
          onReset={resetFilters}
          searchLabel={t('Actor, event, object or trace')}
          filters={[
            {
              name: 'type',
              label: t('Audit type'),
              value: type,
              onChange: (value) => setFilter('type', value),
              options: [
                { value: 'management', label: t('Management operations') },
                { value: 'approval', label: t('Tool approval events') },
              ],
            },
            {
              name: 'result',
              label: t('Result'),
              value: result,
              onChange: (value) => setFilter('result', value),
              options: [
                { value: 'success', label: t('Success') },
                { value: 'failed', label: t('Failed') },
              ],
            },
          ]}
        />
        {isLoading ? (
          <LoadingState />
        ) : isError || !data ? (
          <ErrorState onRetry={() => void refetch()} />
        ) : rows.length === 0 ? (
          <EmptyState
            title={search || type || result ? 'No audit records match these filters' : 'No audit records yet'}
            action={
              search || type || result ? (
                <AppButton variant="outlined" onClick={resetFilters}>
                  {t('Clear filters')}
                </AppButton>
              ) : undefined
            }
          />
        ) : (
          <AppDataGrid
            aria-label={t('Audit trail')}
            rows={rows}
            columns={columns}
            onRowClick={({ row }) => setSelected(row)}
            sx={{ mt: 2 }}
          />
        )}
      </Panel>
      <DetailDrawer
        open={Boolean(selected)}
        onClose={() => setSelected(null)}
        title={selected?.event ?? 'Audit record'}
        subtitle={selected?.traceId}
      >
        {selected ? (
          <Stack spacing={2}>
            <StatusChip label={t(String(selected.result))} />
            <StatusChip label={t(String(selected.integrity))} variant="outlined" />
            <DetailField label="Actor / source:">{selected.actor}</DetailField>
            <DetailField label="Object:">{selected.object}</DetailField>
            <DetailField label="Time:">{formatDate(selected.occurredAt)}</DetailField>
            <DetailField label="Type:">{t(String(selected.type))}</DetailField>
            <Typography variant="body2" color="text.secondary">
              {t(
                'Stored with append-only integrity metadata. Source approval records include source policy, approver, reason and signature/hash when reported by the tool.',
              )}
            </Typography>
          </Stack>
        ) : null}
      </DetailDrawer>
    </>
  )
}

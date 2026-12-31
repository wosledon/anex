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
// Modified to display and export scoped source-reported approval evidence (2026-12-31).
import { useI18n } from '../../shared/i18n'

import { useState } from 'react'
import { useSearchParams } from 'react-router-dom'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppDataGrid, type AppDataGridProps } from '../../components/ui/AppDataGrid'
import { AppButton } from '../../components/ui/AppButton'
import { StatusChip } from '../../components/ui/StatusChip'
import { MetricRail } from '../../components/ui/MetricRail'
import { EmptyState, LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { FilterBar } from '../../shared/components/FilterBar'
import { DetailDrawer } from '../../shared/components/DetailDrawer'
import { DetailField } from '../../shared/components/DetailField'
import { apiRequest } from '../../shared/api/client'
import { useApiQuery } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { downloadCsv, formatDate } from '../../shared/format'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import { ApprovalEventsTable } from '../../shared/components/ApprovalEventsTable'
import { useActivityPage, useActivityQuery } from '../../shared/components/useActivityQuery'
import type { ApprovalEventView, AuditView, QueryPage } from '../../shared/api/view-models'

async function approvalExportRows(query: string) {
  const filters = new URLSearchParams(query)
  filters.set('pageSize', '500')
  const rows: Record<string, unknown>[] = []
  for (let page = 1; ; page++) {
    filters.set('page', String(page))
    const result = await apiRequest<QueryPage<ApprovalEventView>>(`/v1/approval-events?${filters}`)
    rows.push(...result.items.map((event) => ({
      id: event.id, occurredAt: event.resolvedAt ?? event.requestedAt, actor: event.employee, event: 'tool.approval-recorded',
      object: event.tool, result: event.result, traceId: event.traceId, integrity: event.integrity, type: 'approval',
      sourceApprovalId: event.sourceApprovalId, sourceSystem: event.sourceSystem, sourcePolicyId: event.sourcePolicyId,
      sourcePolicyVersion: event.sourcePolicyVersion, approver: event.approver,
    })))
    if (result.items.length < 500 || rows.length >= (result.total ?? 0)) return rows
  }
}

export function AuditLogsPage() {
  const { t } = useI18n()

  const [params, setParams] = useSearchParams()
  const approvals = useActivityQuery('audit-approvals')
  const auditType = params.get('type')
  const type = auditType === 'management' || auditType === 'approval' ? auditType : ''
  const approvalOnly = type === 'approval'
  const search = approvalOnly ? approvals.search : params.get('trace') ?? ''
  const resultOptions = approvalOnly ? ['approved', 'rejected', 'pending', 'expired', 'cancelled', 'revoked'] : ['success', 'failed']
  const rawResult = params.get('result') ?? ''
  const result = resultOptions.includes(rawResult) ? rawResult : ''
  const showApprovals = approvalOnly || (!type && !result)
  const approvalPage = useActivityPage<QueryPage<ApprovalEventView>>(approvals, showApprovals)
  const setFilter = (key: 'type' | 'result', value: string) => {
    if (approvalOnly && key === 'result') return approvals.setFilter(key, value)
    const next = new URLSearchParams(params)
    next.delete('page')
    if (key === 'type') next.delete('result')
    if (value) next.set(key, value)
    else next.delete(key)
    setParams(next, { replace: true })
  }
  const [selected, setSelected] = useState<AuditView | null>(null)
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<QueryPage<AuditView>>(
    queryKeys.admin('audit-logs', 'management'),
    '/api/v1/admin/audit-logs',
    { enabled: !approvalOnly },
  )
  const rows = approvalOnly ? [] : data?.items.filter((item) =>
    (!search || `${item.actor} ${item.event} ${item.object} ${item.traceId}`.toLowerCase().includes(search.toLowerCase())) &&
    (!type || item.type === type) && (!result || item.result === result),
  ) ?? []
  const approvalRows = showApprovals ? approvalPage.data?.items ?? [] : []
  const managementCount = approvalOnly ? 0 : data?.total
  const approvalCount = showApprovals ? approvalPage.data?.total : 0
  const total = managementCount == null || approvalCount == null ? undefined : managementCount + approvalCount
  const reported = rows.filter((row) => row.integrity === 'verified').length + approvalRows.filter((row) => row.integrity === 'reported').length
  const exportRows = async () => {
    const records: Record<string, unknown>[] = [...rows]
    if (showApprovals) records.push(...await approvalExportRows(approvals.query))
    if (records.length) downloadCsv('anex-audit.csv', records)
    showSnackbar(t('Audit records exported.'))
  }
  const approvalsReady = !showApprovals || (!approvals.debouncing && !approvalPage.isPending && !approvalPage.isPlaceholderData && !approvalPage.isError)
  const canExport = approvalsReady && (approvalOnly ? approvalCount : !isLoading && !isError && (rows.length || approvalCount))
  const columns: AppDataGridProps<AuditView>['columns'] = [
    { field: 'occurredAt', headerName: t('Time'), width: 170, compact: 'detail', valueFormatter: (value) => formatDate(String(value)) },
    { field: 'actor', headerName: t('Actor / source'), width: 190 },
    { field: 'event', headerName: t('Event'), width: 280, compact: 'primary' },
    { field: 'object', headerName: t('Object'), width: 210 },
    {
      field: 'result',
      headerName: t('Result'),
      compact: 'secondary',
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
          <AppButton variant="outlined" disabled={!canExport} onClick={exportRows}>
            {t('Export audit')}
          </AppButton>
        }
      />
      {!search && !result ? (
        <MetricRail
          dense
          metrics={[
            { label: t('Records'), value: total ?? '—' },
            ...(!approvalOnly ? [{ label: t('Management operations'), value: managementCount ?? '—' }] : []),
            ...(showApprovals ? [{ label: t('Tool approval events'), value: approvalCount ?? '—' }] : []),
            { label: t('Integrity reported'), value: total == null || !total ? '—' : `${reported}/${rows.length + approvalRows.length}`,
              detail: t('Current page') },
          ]}
        />
      ) : null}
      <Panel
        title={approvalOnly ? t('Tool approval events') : t('Audit trail')}
        description={approvalOnly && approvalPage.data
          ? t('{count} matching records', { count: approvalPage.data.total ?? approvalPage.data.items.length })
          : t('Filter by actor, object, event type, result or Trace ID. Raw content is not part of the audit contract.')}
        bodySx={{ p: 2.5 }}
        sx={{ mt: 2.5 }}
      >
        <FilterBar
          search={search}
          onSearchChange={approvals.setSearch}
          onReset={approvals.reset}
          searchLabel={t(approvalOnly ? 'Exact Trace ID' : 'Actor, event, object or trace')}
          filters={[
            {
              name: 'type',
              label: t('Audit type'),
              value: type,
              emptyLabel: t('All event types'),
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
              emptyLabel: t('All outcomes'),
              onChange: (value) => setFilter('result', value),
              options: resultOptions.map((value) => ({ value, label: value.charAt(0).toUpperCase() + value.slice(1) })),
            },
          ]}
        />
        {approvalOnly ? <ApprovalEventsTable activity={approvals} page={approvalPage} />
          : isLoading ? <LoadingState />
          : isError || !data ? <ErrorState onRetry={() => void refetch()} />
          : rows.length ? (
            <AppDataGrid aria-label={t('Audit trail')} rows={rows} columns={columns} onRowClick={({ row }) => setSelected(row)} sx={{ mt: 2 }} />
          ) : !showApprovals || (!approvalPage.isPending && !approvalPage.isError && !approvalPage.data?.total) ? (
            <EmptyState
              title={search || type || result ? 'No audit records match these filters' : 'No audit records yet'}
              action={search || type || result ? <AppButton variant="outlined" onClick={approvals.reset}>{t('Clear filters')}</AppButton> : undefined}
            />
          ) : null}
        {showApprovals && !approvalOnly && (!approvalPage.data || approvalPage.isError || approvalPage.data.total !== 0) ? (
          <Stack spacing={1.5} sx={{ mt: 2.5 }}>
            <Typography variant="h4" component="h3">{t('Tool approval events')}</Typography>
            <ApprovalEventsTable activity={approvals} page={approvalPage} />
          </Stack>
        ) : null}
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

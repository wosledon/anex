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
// Modified to share source-reported approval evidence between personal history and scoped audits (2026-12-31).

import { useMemo, useState } from 'react'
import type { UseQueryResult } from '@tanstack/react-query'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import type { AppDataGridProps } from '../../components/ui/AppDataGrid'
import { StatusChip } from '../../components/ui/StatusChip'
import type { ApprovalEventView, QueryPage } from '../api/view-models'
import { formatDate } from '../format'
import { useI18n } from '../i18n'
import { ActivityTable } from './ActivityTable'
import { DetailDrawer } from './DetailDrawer'
import { DetailField } from './DetailField'
import type { ActivityQuery } from './useActivityQuery'

export function ApprovalEventsTable({ activity, page }: {
  activity: ActivityQuery
  page: UseQueryResult<QueryPage<ApprovalEventView>, Error>
}) {
  const { t } = useI18n()
  const [selected, setSelected] = useState<ApprovalEventView | null>(null)
  const audit = activity.area === 'audit-approvals'
  const columns = useMemo<AppDataGridProps<ApprovalEventView>['columns']>(() => [
    { field: 'tool', headerName: t('Tool / resource'), width: 240, compact: 'primary' },
    ...(audit ? [{ field: 'employee', headerName: t('Employee'), width: 180 }] : []),
    { field: 'result', headerName: t('Result'), width: 140, compact: 'secondary', renderCell: ({ value }) => (
      <StatusChip label={t(String(value))} tone={value === 'approved' ? 'success' : value === 'rejected' ? 'error' : 'warning'} />
    ) },
    { field: 'approver', headerName: t('Reported approver'), width: 180 },
    { field: 'requestedAt', headerName: t('Requested'), width: 180, compact: 'detail',
      valueFormatter: (value) => formatDate(String(value)) },
    { field: 'resolvedAt', headerName: t('Resolved'), width: 180,
      valueFormatter: (value) => formatDate(String(value ?? '—')) },
    { field: 'integrity', headerName: t('Integrity'), width: 130, renderCell: ({ value }) => (
      <StatusChip label={t(value === 'reported' ? 'Reported' : 'Not reported')} variant="outlined" />
    ) },
    { field: 'traceId', headerName: t('Trace ID'), width: 190 },
  ], [audit, t])
  const policy = [selected?.sourcePolicyId, selected?.sourcePolicyVersion].filter(Boolean).join(' · ')
  return (
    <>
      <ActivityTable<ApprovalEventView> activity={activity} page={page} columns={columns} label={t('Reported approval chain')}
        emptyTitle={activity.search ? 'No approvals match this Trace ID' : audit ? 'No audit records match these filters' : 'Approval events reported by tools will appear here.'}
        emptyDetail={t('Anex records source approval events; it does not decide or route approvals.')} onRowClick={setSelected} />
      <DetailDrawer open={Boolean(selected)} onClose={() => setSelected(null)} title={selected?.tool ?? 'Approval event'} subtitle={selected?.traceId}>
        {selected ? (
          <Stack spacing={2}>
            <StatusChip label={t(selected.result)} tone={selected.result === 'approved' ? 'success' : selected.result === 'rejected' ? 'error' : 'warning'} />
            {audit ? <DetailField label="Employee:">{selected.employee ?? '—'}</DetailField> : null}
            <DetailField label="Source approval ID:">{selected.sourceApprovalId}</DetailField>
            {audit ? <DetailField label="Source system:">{selected.sourceSystem || '—'}</DetailField> : null}
            <DetailField label="Source policy:">{policy || '—'}</DetailField>
            <DetailField label="Reported approver:">{selected.approver}</DetailField>
            {audit ? <DetailField label="Reported reason:">{selected.reason || '—'}</DetailField> : null}
            <DetailField label="Requested:">{formatDate(selected.requestedAt)}</DetailField>
            <DetailField label="Resolved:">{formatDate(selected.resolvedAt ?? '—')}</DetailField>
            <DetailField label="Integrity:">{t(selected.integrity === 'reported' ? 'Reported' : 'Not reported')}</DetailField>
            <Typography variant="body2" color="text.secondary">
              {t('The source system owns approval policy and decision. Anex records source policy, approver, result, reason, timestamps and signature/hash when provided.')}
            </Typography>
          </Stack>
        ) : null}
      </DetailDrawer>
    </>
  )
}

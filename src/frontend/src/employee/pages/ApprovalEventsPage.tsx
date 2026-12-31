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
// Modified to open the exact source approval trace from personal activity (2026-12-31).

import { useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { useI18n } from '../../shared/i18n'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppButton } from '../../components/ui/AppButton'
import type { AppDataGridProps } from '../../components/ui/AppDataGrid'
import { StatusChip } from '../../components/ui/StatusChip'
import { ActivityTable } from '../../shared/components/ActivityTable'
import { useActivityPage, useActivityQuery } from '../../shared/components/useActivityQuery'
import { Panel } from '../../shared/components/Panel'
import { DetailDrawer } from '../../shared/components/DetailDrawer'
import { DetailField } from '../../shared/components/DetailField'
import { formatDate } from '../../shared/format'
import type { ApprovalEventView, QueryPage } from '../../shared/api/view-models'

export function ApprovalEventsPage() {
  const { t } = useI18n()

  const [params] = useSearchParams()
  const traceId = params.get('traceId') ?? ''
  const [selected, setSelected] = useState<ApprovalEventView | null>(null)
  const activity = useActivityQuery('approvals')
  const page = useActivityPage<QueryPage<ApprovalEventView>>(activity)
  const columns: AppDataGridProps<ApprovalEventView>['columns'] = [
    { field: 'tool', headerName: t('Tool / resource'), width: 240, compact: 'primary' },
    {
      field: 'result',
      compact: 'secondary',
      headerName: t('Result'),
      width: 140,
      renderCell: ({ value }) => (
        <StatusChip
          label={t(String(value))}
          tone={value === 'approved' ? 'success' : value === 'rejected' ? 'error' : 'warning'}
        />
      ),
    },
    { field: 'approver', headerName: t('Reported approver'), width: 180 },
    {
      field: 'requestedAt',
      headerName: t('Requested'),
      compact: 'detail',
      width: 180,
      valueFormatter: (value) => formatDate(String(value)),
    },
    {
      field: 'resolvedAt',
      headerName: t('Resolved'),
      width: 180,
      valueFormatter: (value) => formatDate(String(value ?? '—')),
    },
    {
      field: 'integrity',
      headerName: t('Integrity'),
      width: 130,
      renderCell: ({ value }) => <StatusChip label={t(value === 'reported' ? 'Reported' : 'Not reported')} variant="outlined" />,
    },
    { field: 'traceId', headerName: t('Trace ID'), width: 190 },
  ]

  return (
    <>
      <PageHeader
        title={t('Tool approval events')}
        description={t(
          'These events are reported by your tools. Anex preserves the source approval chain but never creates, decides or notifies approvals.',
        )}
        actions={<Stack direction="row" spacing={1} useFlexGap flexWrap="wrap">
          {traceId ? <AppButton component={Link} to="/employee/approval-events" variant="outlined">{t('Show all approvals')}</AppButton> : null}
          <AppButton component={Link} to="/employee/usage" variant="outlined">{t('View usage records')}</AppButton>
        </Stack>}
      />
      <Panel title={t('Reported approval chain')} description={traceId ? `Trace ID: ${traceId}` : undefined}
        sx={{ '& .MuiTypography-root': { overflowWrap: 'anywhere' } }} bodySx={{ p: 2.5 }}>
        <ActivityTable<ApprovalEventView> activity={activity} page={page} columns={columns} label={t('Reported approval chain')}
          emptyTitle={traceId ? 'No approvals match this Trace ID' : 'Approval events reported by tools will appear here.'}
          emptyDetail={t('Anex records source approval events; it does not decide or route approvals.')} onRowClick={setSelected} />
      </Panel>
      <DetailDrawer
        open={Boolean(selected)}
        onClose={() => setSelected(null)}
        title={selected?.tool ?? 'Approval event'}
        subtitle={selected?.traceId}
      >
        {selected ? (
          <Stack spacing={2}>
            <StatusChip
              label={t(String(selected.result))}
              tone={selected.result === 'approved' ? 'success' : selected.result === 'rejected' ? 'error' : 'warning'}
            />
            <DetailField label="Source approval ID:">{selected.sourceApprovalId}</DetailField>
            <DetailField label="Reported approver:">{selected.approver}</DetailField>
            <DetailField label="Requested:">{formatDate(selected.requestedAt)}</DetailField>
            <DetailField label="Resolved:">{formatDate(selected.resolvedAt ?? '—')}</DetailField>
            <DetailField label="Integrity:">{t(selected.integrity === 'reported' ? 'Reported' : 'Not reported')}</DetailField>
            <Typography variant="body2" color="text.secondary">
              {t(
                'The source system owns approval policy and decision. Anex records source policy, approver, result, reason, timestamps and signature/hash when provided.',
              )}
            </Typography>
          </Stack>
        ) : null}
      </DetailDrawer>
    </>
  )
}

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
import { useI18n } from '../../shared/i18n'

import { useState } from 'react'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppDataGrid, type GridColDef } from '../../components/ui/AppDataGrid'
import { StatusChip } from '../../components/ui/StatusChip'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { DetailDrawer } from '../../shared/components/DetailDrawer'
import { useApiQuery } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { formatDate } from '../../shared/format'
import type { ApprovalEventView, QueryPage } from '../../shared/api/view-models'

export function ApprovalEventsPage() {
  const { t } = useI18n()

  const [selected, setSelected] = useState<ApprovalEventView | null>(null)
  const { data, isLoading, isError, refetch } = useApiQuery<QueryPage<ApprovalEventView>>(
    queryKeys.employee('approval-events'),
    '/api/v1/me/approval-events',
  )
  const columns: GridColDef<ApprovalEventView>[] = [
    { field: 'tool', headerName: t('Tool / resource'), width: 240 },
    {
      field: 'result',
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
      renderCell: ({ value }) => <StatusChip label={t(String(value))} variant="outlined" />,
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
      />
      <Panel title={t('Reported approval chain')} bodySx={{ p: 2.5 }}>
        {isLoading ? (
          <LoadingState />
        ) : isError || !data ? (
          <ErrorState onRetry={() => void refetch()} />
        ) : (
          <AppDataGrid rows={data.items} columns={columns} onRowClick={({ row }) => setSelected(row)} />
        )}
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
              tone={selected.result === 'approved' ? 'success' : 'error'}
            />
            <Typography variant="body2">
              {t('Source approval ID:')}
              {selected.sourceApprovalId}
            </Typography>
            <Typography variant="body2">
              {t('Reported approver:')}
              {selected.approver}
            </Typography>
            <Typography variant="body2">
              {t('Requested:')}
              {formatDate(selected.requestedAt)}
            </Typography>
            <Typography variant="body2">
              {t('Resolved:')}
              {formatDate(selected.resolvedAt ?? '—')}
            </Typography>
            <Typography variant="body2">
              {t('Integrity:')}
              {selected.integrity}
            </Typography>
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

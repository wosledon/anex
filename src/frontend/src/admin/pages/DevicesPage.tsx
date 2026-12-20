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
import Typography from '@mui/material/Typography'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppDataGrid, type GridColDef } from '../../components/ui/AppDataGrid'
import { AppButton } from '../../components/ui/AppButton'
import { StatusChip } from '../../components/ui/StatusChip'
import { MetricRail } from '../../components/ui/MetricRail'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { FilterBar } from '../../shared/components/FilterBar'
import { ConfirmDialog } from '../../shared/components/ConfirmDialog'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { downloadCsv, formatDate, number, percent } from '../../shared/format'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type { DeviceView, QueryPage } from '../../shared/api/view-models'

type DevicesResponse = QueryPage<DeviceView> & {
  metrics: { renewals: number; replays: number; revoked: number; failedLogins: number; mfaCoverage: number }
}

export function DevicesPage() {
  const { t } = useI18n()

  const [search, setSearch] = useState('')
  const [client, setClient] = useState('')
  const [selected, setSelected] = useState<DeviceView | null>(null)
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<DevicesResponse>(
    queryKeys.admin('devices'),
    '/api/v1/admin/devices',
  )
  const revoke = useApiMutation<{ id: string }>({
    path: (body) => `/api/v1/admin/devices/${body.id}/revoke`,
    method: 'POST',
    invalidate: [queryKeys.admin('devices')],
  })
  const rows =
    data?.items.filter(
      (device) =>
        (!search ||
          `${device.employee} ${device.device} ${device.organization}`.toLowerCase().includes(search.toLowerCase())) &&
        (!client || device.client === client),
    ) ?? []
  const columns: GridColDef<DeviceView>[] = [
    { field: 'employee', headerName: t('Employee'), width: 160 },
    { field: 'organization', headerName: t('Organization'), width: 190 },
    { field: 'client', headerName: t('Client'), width: 150 },
    { field: 'device', headerName: t('Device'), width: 220 },
    { field: 'location', headerName: t('Location'), width: 150 },
    {
      field: 'scopes',
      headerName: t('Scopes'),
      width: 270,
      renderCell: ({ value }) => <Typography variant="caption">{(value as string[]).join(', ')}</Typography>,
    },
    {
      field: 'expiresAt',
      headerName: t('Credential expiry'),
      width: 170,
      valueFormatter: (value) => formatDate(String(value)),
    },
    {
      field: 'lastActivity',
      headerName: t('Last activity'),
      width: 170,
      valueFormatter: (value) => formatDate(String(value)),
    },
    {
      field: 'status',
      headerName: t('Status'),
      width: 120,
      renderCell: ({ value }) => <StatusChip label={t(String(value))} />,
    },
    {
      field: 'actions',
      headerName: '',
      width: 110,
      sortable: false,
      filterable: false,
      renderCell: ({ row }) => (
        <AppButton
          size="small"
          color="error"
          disabled={row.status !== 'active'}
          onClick={(event) => {
            event.stopPropagation()
            setSelected(row)
          }}
        >
          {t('Revoke')}
        </AppButton>
      ),
    },
  ]

  return (
    <>
      <PageHeader
        title={t('Login & devices')}
        description={t(
          'Inspect client sessions, authorization scopes and short-lived credential health. Revocation invalidates access immediately.',
        )}
        actions={
          <AppButton
            variant="outlined"
            onClick={() => {
              downloadCsv('anex-devices.csv', rows)
              showSnackbar(t('Device list exported.'))
            }}
          >
            {t('Export sessions')}
          </AppButton>
        }
      />
      {data ? (
        <MetricRail
          metrics={[
            { label: t('Automatic renewals'), value: number(data.metrics.renewals) },
            {
              label: t('Replay detections'),
              value: data.metrics.replays,
              tone: data.metrics.replays ? 'warning' : 'default',
            },
            { label: t('Forced revocations'), value: data.metrics.revoked },
            { label: t('Failed sign-ins'), value: data.metrics.failedLogins, tone: 'warning' },
            { label: t('MFA coverage'), value: percent(data.metrics.mfaCoverage), tone: 'positive' },
          ]}
        />
      ) : null}
      <Panel
        title={t('Active sessions')}
        description={t(
          'Access tokens default to 15 minutes. Refresh tokens rotate on every use and remain in the OS credential manager.',
        )}
        bodySx={{ p: 2.5 }}
        sx={{ mt: 2.5 }}
      >
        <FilterBar
          search={search}
          onSearchChange={setSearch}
          searchLabel={t('Employee, device or organization')}
          filters={[
            {
              name: 'client',
              label: t('Client'),
              value: client,
              onChange: setClient,
              options: [...new Set(data?.items.map((device) => device.client) ?? [])].map((value) => ({
                value,
                label: value,
              })),
            },
          ]}
        />
        {isLoading ? (
          <LoadingState />
        ) : isError || !data ? (
          <ErrorState onRetry={() => void refetch()} />
        ) : (
          <AppDataGrid rows={rows} columns={columns} sx={{ mt: 2 }} />
        )}
      </Panel>
      <ConfirmDialog
        open={Boolean(selected)}
        onClose={() => setSelected(null)}
        title={t('Revoke device session?')}
        description={t(
          '{employee} on {device} will be signed out immediately. Related access and refresh credentials become invalid.',
          { employee: selected?.employee ?? '', device: selected?.device ?? '' },
        )}
        confirmLabel={t('Revoke session')}
        tone="error"
        loading={revoke.isPending}
        onConfirm={async () => {
          if (!selected) return
          await revoke.mutateAsync({ id: selected.id })
          showSnackbar(t('Device session revoked.'))
          setSelected(null)
        }}
      />
    </>
  )
}

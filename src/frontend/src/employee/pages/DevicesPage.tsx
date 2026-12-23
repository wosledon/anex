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
// Modified to add scoped API key authentication (2026-12-23).
import { useI18n } from '../../shared/i18n'

import { useState } from 'react'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppDataGrid, type GridColDef } from '../../components/ui/AppDataGrid'
import { AppButton } from '../../components/ui/AppButton'
import { StatusChip } from '../../components/ui/StatusChip'
import { MetricRail } from '../../components/ui/MetricRail'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { ConfirmDialog } from '../../shared/components/ConfirmDialog'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { formatDate } from '../../shared/format'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type { DeviceView, QueryPage } from '../../shared/api/view-models'
import { deviceRevokeRequest } from '../../shared/api/payloads'

export function DevicesPage() {
  const { t } = useI18n()

  const [confirm, setConfirm] = useState(false)
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<QueryPage<DeviceView>>(
    queryKeys.employee('devices'),
    '/api/v1/me/devices',
  )
  const revoke = useApiMutation<ReturnType<typeof deviceRevokeRequest>>({
    path: '/api/v1/me/devices/revoke',
    method: 'POST',
    invalidate: [queryKeys.employee('devices')],
  })
  const revokeOthers = useApiMutation<Record<string, never>>({
    path: '/api/v1/me/devices/revoke-others',
    method: 'POST',
    invalidate: [queryKeys.employee('devices')],
  })
  const columns: GridColDef<DeviceView>[] = [
    {
      field: 'device',
      headerName: t('Device'),
      width: 260,
      renderCell: ({ row }) => (
        <Stack>
          <Typography variant="body2">{row.device}</Typography>
          {row.current ? (
            <Typography variant="caption" color="primary.main">
              {t('This device')}
            </Typography>
          ) : null}
        </Stack>
      ),
    },
    { field: 'client', headerName: t('Client'), width: 160 },
    { field: 'location', headerName: t('Location'), width: 160 },
    {
      field: 'lastActivity',
      headerName: t('Last activity'),
      width: 180,
      valueFormatter: (value) => formatDate(String(value)),
    },
    {
      field: 'expiresAt',
      headerName: t('Credential expiry'),
      width: 180,
      valueFormatter: (value) => formatDate(String(value)),
    },
    {
      field: 'status',
      headerName: t('Status'),
      width: 130,
      renderCell: ({ value }) => <StatusChip label={t(String(value))} />,
    },
    {
      field: 'actions',
      headerName: '',
      width: 130,
      sortable: false,
      filterable: false,
      renderCell: ({ row }) => (
        <AppButton
          size="small"
          color="error"
          disabled={row.current || row.status !== 'active'}
          onClick={(event) => {
            event.stopPropagation()
            void revoke.mutateAsync(deviceRevokeRequest(row.id)).then(() => showSnackbar(t('Device session revoked.')))
          }}
        >
          {t('Sign out')}
        </AppButton>
      ),
    },
  ]

  return (
    <>
      <PageHeader
        title={t('Login devices')}
        description={t(
          'Review your active sessions. Access tokens refresh automatically; refresh tokens rotate on every use and are invalidated when a device is signed out.',
        )}
        actions={
          <AppButton variant="outlined" color="error" onClick={() => setConfirm(true)}>
            {t('Sign out other devices')}
          </AppButton>
        }
      />
      {data ? (
        <MetricRail
          metrics={[
            { label: t('Active sessions'), value: data.items.filter((item) => item.status === 'active').length },
            { label: t('Current device'), value: data.items.find((item) => item.current)?.client ?? 'Web' },
            { label: t('Credential policy'), value: '15 min access', detail: t('8 hour rotating refresh') },
            { label: t('API key authentication'), value: t('Optional · scoped'), tone: 'positive' },
          ]}
        />
      ) : null}
      <Panel title={t('Your sessions')} bodySx={{ p: 2.5 }} sx={{ mt: 2.5 }}>
        {isLoading ? (
          <LoadingState />
        ) : isError || !data ? (
          <ErrorState onRetry={() => void refetch()} />
        ) : (
          <AppDataGrid rows={data.items} columns={columns} />
        )}
      </Panel>
      <ConfirmDialog
        open={confirm}
        onClose={() => setConfirm(false)}
        title={t('Sign out other devices?')}
        description={t(
          'Every session except this one will be revoked immediately. Related access and refresh credentials become invalid.',
        )}
        confirmLabel={t('Sign out other devices')}
        tone="error"
        loading={revokeOthers.isPending}
        onConfirm={async () => {
          await revokeOthers.mutateAsync({})
          showSnackbar(t('Other devices signed out.'))
          setConfirm(false)
        }}
      />
    </>
  )
}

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
// Modified for the responsive dialog system (2026-12-23).
import { useI18n } from '../../shared/i18n'

import { useState } from 'react'
import Stack from '@mui/material/Stack'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppDataGrid, type GridColDef } from '../../components/ui/AppDataGrid'
import { AppButton } from '../../components/ui/AppButton'
import { AppTextField } from '../../components/ui/AppTextField'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppDialog } from '../../components/ui/AppDialog'
import { StatusChip } from '../../components/ui/StatusChip'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type { components } from '../../shared/api-schema'
import { workloadRequest } from '../../shared/api/payloads'

type Workload = {
  id: string
  name: string
  owner: string
  organization: string
  auth: string
  quota: string
  status: string
}
type WorkloadResponse = { workloads: Workload[] }

export function WorkloadsPage() {
  const { t } = useI18n()

  const [open, setOpen] = useState(false)
  const [name, setName] = useState('')
  const [owner, setOwner] = useState('')
  const [organization, setOrganization] = useState('')
  const [quota, setQuota] = useState(200000)
  const [auth, setAuth] = useState('mtls')
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<WorkloadResponse>(
    queryKeys.admin('workloads'),
    '/api/v1/admin/workloads',
  )
  const mutation = useApiMutation<ReturnType<typeof workloadRequest>>({
    path: '/api/v1/admin/workloads',
    method: 'POST',
    invalidate: [queryKeys.admin('workloads')],
  })
  const rotate = useApiMutation<components['schemas']['RotateWorkloadCertificateRequest'] & { id: string }>({
    path: (body) => `/api/v1/admin/workloads/${body.id}/certificate`,
    method: 'POST',
    invalidate: [queryKeys.admin('workloads')],
  })
  const columns: GridColDef<Workload>[] = [
    { field: 'name', headerName: t('Workload'), width: 190 },
    { field: 'owner', headerName: t('Owner'), width: 190 },
    { field: 'organization', headerName: t('Cost attribution'), width: 210 },
    { field: 'auth', headerName: t('Authentication'), width: 170 },
    { field: 'quota', headerName: t('Quota'), width: 160 },
    {
      field: 'status',
      headerName: t('Status'),
      width: 120,
      renderCell: ({ value }) => <StatusChip label={t(String(value))} />,
    },
    {
      field: 'actions',
      headerName: '',
      width: 150,
      sortable: false,
      filterable: false,
      renderCell: ({ row }) => (
        <AppButton
          size="small"
          onClick={() =>
            void rotate
              .mutateAsync({ id: row.id, certificateThumbprint: 'rotated-from-console', revokePrevious: true })
              .then(() => showSnackbar(t('Workload credential rotation queued.')))
          }
        >
          {t('Rotate')}
        </AppButton>
      ),
    },
  ]

  return (
    <>
      <PageHeader
        title={t('Workload identities')}
        description={t(
          'Bind service callers to an owner, organization, quota and cost attribution node. Services can use workload identity, mTLS, signed requests, short-lived tokens or scoped API keys.',
        )}
        actions={
          <AppButton variant="contained" onClick={() => setOpen(true)}>
            {t('Create identity')}
          </AppButton>
        }
      />
      <Panel
        title={t('Registered identities')}
        description={t(
          'Rotation immediately invalidates the previous credential. Calls appear in service logs, not employee usage records.',
        )}
        bodySx={{ p: 2.5 }}
      >
        {isLoading ? (
          <LoadingState />
        ) : isError || !data ? (
          <ErrorState onRetry={() => void refetch()} />
        ) : (
          <AppDataGrid rows={data.workloads} columns={columns} />
        )}
      </Panel>
      <AppDialog
        open={open}
        onClose={() => setOpen(false)}
        title={t('Create workload identity')}
        size="md"
        actions={
          <>
            <AppButton color="inherit" onClick={() => setOpen(false)}>
              {t('Cancel')}
            </AppButton>
            <AppButton
              variant="contained"
              loading={mutation.isPending}
              onClick={async () => {
                await mutation.mutateAsync(workloadRequest({ name, owner, organization, quota, auth }))
                showSnackbar(t('Workload identity created with {auth}.', { auth: t(auth === 'mtls' ? 'mTLS' : auth === 'signed' ? 'signed requests' : 'short-lived tokens') }))
                setOpen(false)
              }}
            >
              {t('Create identity')}
            </AppButton>
          </>
        }
      >
        <Stack spacing={2.5} sx={{ pt: 1 }}>
          <AppTextField
            label={t('Workload name')}
            value={name}
            onChange={(event) => setName(event.target.value)}
            autoFocus
          />
          <AppTextField label={t('Owner')} value={owner} onChange={(event) => setOwner(event.target.value)} />
          <AppSelect
            label={t('Organization')}
            value={organization}
            onChange={(event) => setOrganization(event.target.value)}
            options={['Platform Engineering', 'Data Intelligence', 'Customer Operations'].map((value) => ({
              value,
              label: value,
            }))}
          />
          <AppSelect
            label={t('Authentication')}
            value={auth}
            onChange={(event) => setAuth(event.target.value)}
            options={[
              { value: 'mtls', label: t('mTLS certificate') },
              { value: 'signed', label: t('Signed request') },
              { value: 'token', label: t('Short-lived token') },
            ]}
          />
          <AppTextField
            label={t('Daily token quota')}
            type="number"
            value={quota}
            onChange={(event) => setQuota(Number(event.target.value))}
          />
        </Stack>
      </AppDialog>
    </>
  )
}

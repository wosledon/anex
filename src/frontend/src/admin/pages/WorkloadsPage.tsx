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

type Workload = { id: string; name: string; owner: string; organization: string; auth: string; quota: string; status: string }
type WorkloadResponse = { workloads: Workload[] }

export function WorkloadsPage() {
  const [open, setOpen] = useState(false)
  const [name, setName] = useState('')
  const [owner, setOwner] = useState('')
  const [organization, setOrganization] = useState('')
  const [quota, setQuota] = useState(200000)
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<WorkloadResponse>(queryKeys.admin('workloads'), '/api/v1/admin/workloads')
  const mutation = useApiMutation<ReturnType<typeof workloadRequest>>({ path: '/api/v1/admin/workloads', method: 'POST', invalidate: [queryKeys.admin('workloads')] })
  const rotate = useApiMutation<components['schemas']['RotateWorkloadCertificateRequest'] & { id: string }>({ path: (body) => `/api/v1/admin/workloads/${body.id}/certificate`, method: 'POST', invalidate: [queryKeys.admin('workloads')] })
  const columns: GridColDef<Workload>[] = [
    { field: 'name', headerName: 'Workload', width: 190 },
    { field: 'owner', headerName: 'Owner', width: 190 },
    { field: 'organization', headerName: 'Cost attribution', width: 210 },
    { field: 'auth', headerName: 'Authentication', width: 170 },
    { field: 'quota', headerName: 'Quota', width: 160 },
    { field: 'status', headerName: 'Status', width: 120, renderCell: ({ value }) => <StatusChip label={String(value)} /> },
    { field: 'actions', headerName: '', width: 150, sortable: false, filterable: false, renderCell: ({ row }) => <AppButton size="small" onClick={() => void rotate.mutateAsync({ id: row.id, certificateThumbprint: 'rotated-from-console', revokePrevious: true }).then(() => showSnackbar('Workload credential rotation queued.'))}>Rotate</AppButton> },
  ]

  return (
    <>
      <PageHeader title="Workload identities" description="Bind service callers to an owner, organization, quota and cost attribution node without issuing long-term static API keys." actions={<AppButton variant="contained" onClick={() => setOpen(true)}>Create identity</AppButton>} />
      <Panel title="Registered identities" description="Rotation immediately invalidates the previous credential. Calls appear in service logs, not employee usage records." bodySx={{ p: 2.5 }}>
        {isLoading ? <LoadingState /> : isError || !data ? <ErrorState onRetry={() => void refetch()} /> : <AppDataGrid rows={data.workloads} columns={columns} />}
      </Panel>
      <AppDialog open={open} onClose={() => setOpen(false)} title="Create workload identity" maxWidth="sm" actions={<><AppButton color="inherit" onClick={() => setOpen(false)}>Cancel</AppButton><AppButton variant="contained" loading={mutation.isPending} onClick={async () => { await mutation.mutateAsync(workloadRequest({ name, owner, organization, quota })); showSnackbar('Workload identity created with mTLS.'); setOpen(false) }}>Create identity</AppButton></>}>
        <Stack spacing={2.5} sx={{ pt: 1 }}><AppTextField label="Workload name" value={name} onChange={(event) => setName(event.target.value)} autoFocus /><AppTextField label="Owner" value={owner} onChange={(event) => setOwner(event.target.value)} /><AppSelect label="Organization" value={organization} onChange={(event) => setOrganization(event.target.value)} options={['Platform Engineering', 'Data Intelligence', 'Customer Operations'].map((value) => ({ value, label: value }))} /><AppSelect label="Authentication" value="mtls" onChange={() => undefined} options={[{ value: 'mtls', label: 'mTLS certificate' }, { value: 'signed', label: 'Signed request' }, { value: 'token', label: 'Short-lived token' }]} /><AppTextField label="Daily token quota" type="number" value={quota} onChange={(event) => setQuota(Number(event.target.value))} /></Stack>
      </AppDialog>
    </>
  )
}


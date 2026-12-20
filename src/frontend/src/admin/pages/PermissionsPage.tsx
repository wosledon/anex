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
import { Link } from 'react-router-dom'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppDataGrid, type GridColDef } from '../../components/ui/AppDataGrid'
import { AppButton } from '../../components/ui/AppButton'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppTextField } from '../../components/ui/AppTextField'
import { AppDialog } from '../../components/ui/AppDialog'
import { StatusChip } from '../../components/ui/StatusChip'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type { components } from '../../shared/api-schema'

type RoleRow = { role: string; scope: string; models: string; network: string; workloads: string }
type ModelAccess = { id: string; model: string; scope: string; mode: string }
type NetworkRule = { id: string; name: string; type: string; cidr: string; status: string }
type PermissionResponse = { roles: string[]; matrix: RoleRow[]; modelAccess: ModelAccess[]; networkRules: NetworkRule[]; workloads: { id: string; name: string; owner: string; organization: string; auth: string; quota: string; status: string }[] }

export function PermissionsPage() {
  const [open, setOpen] = useState(false)
  const [policyName, setPolicyName] = useState('')
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<PermissionResponse>(queryKeys.admin('permissions'), '/api/v1/admin/permissions')
  const createRole = useApiMutation<components['schemas']['CreateRoleRequest']>({ path: '/api/v1/admin/permissions/roles', method: 'POST', invalidate: [queryKeys.admin('permissions')] })
  const roleColumns: GridColDef<RoleRow>[] = [
    { field: 'role', headerName: 'Role', width: 230 },
    { field: 'scope', headerName: 'Data scope', width: 300 },
    { field: 'models', headerName: 'Model access', width: 170 },
    { field: 'network', headerName: 'Network control', width: 170 },
    { field: 'workloads', headerName: 'Workloads', width: 150 },
  ]
  const accessColumns: GridColDef<ModelAccess>[] = [
    { field: 'model', headerName: 'Model', width: 220 },
    { field: 'scope', headerName: 'Authorized scope', width: 240 },
    { field: 'mode', headerName: 'Mode', width: 140 },
  ]
  const networkColumns: GridColDef<NetworkRule>[] = [
    { field: 'name', headerName: 'Rule', width: 220 },
    { field: 'type', headerName: 'Type', width: 120, renderCell: ({ value }) => <StatusChip label={String(value)} tone={value === 'allow' ? 'success' : 'error'} variant="outlined" /> },
    { field: 'cidr', headerName: 'CIDR / network', width: 220 },
    { field: 'status', headerName: 'Status', width: 120, renderCell: ({ value }) => <StatusChip label={String(value)} /> },
  ]

  return (
    <>
      <PageHeader title="Permissions & access control" description="Frontend controls improve the experience only. Every API independently enforces identity, role, data scope and field-level permission." actions={<><AppButton component={Link} to="/admin/workloads" variant="outlined">Workload identities</AppButton><AppButton variant="contained" onClick={() => setOpen(true)}>Create access policy</AppButton></>} />
      {isLoading ? <LoadingState /> : isError || !data ? <ErrorState onRetry={() => void refetch()} /> : <Stack spacing={2.5}>
        <Panel title="Role and scope matrix" description="Management and data-view permissions are separate. High-risk operations require confirmation and are audited." bodySx={{ px: 0, py: 0 }}>
          <AppDataGrid rows={data.matrix} columns={roleColumns} sx={{ border: 0, borderRadius: 0 }} />
        </Panel>
        <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', xl: '1.2fr 1fr' }, gap: 2.5 }}>
          <Panel title="Model authorization" description="Models can be granted by organization, role or user." bodySx={{ px: 0, py: 0 }}>
            <AppDataGrid rows={data.modelAccess} columns={accessColumns} sx={{ border: 0, borderRadius: 0 }} />
          </Panel>
          <Panel title="Network access" description="Trusted internal egress and denied ranges." bodySx={{ px: 0, py: 0 }}>
            <AppDataGrid rows={data.networkRules} columns={networkColumns} sx={{ border: 0, borderRadius: 0 }} />
          </Panel>
        </Box>
        <Panel title="Service authentication" description="Use workload identity, signed requests or mTLS. Employees never receive long-term Anex identity API keys.">
          <Stack direction="row" spacing={2} flexWrap="wrap">
            {['Workload identity', 'mTLS certificate', 'Signed request', 'Short-lived token'].map((method) => <StatusChip key={method} label={method} tone="info" variant="outlined" />)}
          </Stack>
          <Typography variant="body2" color="text.secondary" sx={{ mt: 2 }}>Workload records bind an owner, organization, quota and cost attribution node. Service calls use service logs rather than the employee event envelope.</Typography>
        </Panel>
      </Stack>}
      <AppDialog open={open} onClose={() => setOpen(false)} title="Create access policy" maxWidth="sm" actions={<><AppButton color="inherit" onClick={() => setOpen(false)}>Cancel</AppButton><AppButton variant="contained" loading={createRole.isPending} onClick={async () => { await createRole.mutateAsync({ name: policyName, description: 'Created from Anex access console', permissions: ['model:read'] }); showSnackbar('Access role created.'); setOpen(false); setPolicyName('') }}>Save policy</AppButton></>}>
        <Stack spacing={2.5} sx={{ pt: 1 }}>
          <AppTextField label="Policy name" value={policyName} onChange={(event) => setPolicyName(event.target.value)} autoFocus />
          <AppSelect label="Role" value="" onChange={() => undefined} options={data?.roles.map((role) => ({ value: role, label: role })) ?? []} />
          <AppSelect label="Data scope" value="" onChange={() => undefined} options={['All organizations', 'Organization + descendants', 'Node + descendants', 'Self', 'Own workload', 'Custom'].map((value) => ({ value, label: value }))} />
          <AppSelect label="Model access" value="" onChange={() => undefined} options={['Invoke authorized', 'Read only', 'No access'].map((value) => ({ value, label: value }))} />
        </Stack>
      </AppDialog>
    </>
  )
}

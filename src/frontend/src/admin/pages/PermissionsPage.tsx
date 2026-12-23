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
// Modified for built-in role localization (2026-12-23).
import { useI18n } from '../../shared/i18n'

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
const rolePermissionTemplates: Record<string, string[]> = {
  platform: ['platform:admin'],
  organization: ['organization:read', 'user:read', 'supplier:read', 'model:read', 'route:read', 'resource:read', 'cost:read', 'quota:read', 'audit:read', 'alert:read', 'call:read'],
  node: ['organization:read', 'user:read', 'user:manage', 'model:read', 'cost:read', 'quota:read'],
  security: ['security:read', 'audit:read', 'alert:read', 'call:read'],
  employee: ['model:invoke', 'model:read', 'quota:read', 'session:read'],
  developer: ['model:invoke', 'model:read', 'quota:read', 'call:read'],
}

type PermissionResponse = {
  roles: string[]
  matrix: RoleRow[]
  modelAccess: ModelAccess[]
  networkRules: NetworkRule[]
  workloads: {
    id: string
    name: string
    owner: string
    organization: string
    auth: string
    quota: string
    status: string
  }[]
}

export function PermissionsPage() {
  const { t } = useI18n()

  const [open, setOpen] = useState(false)
  const [policyName, setPolicyName] = useState('')
  const [policyRole, setPolicyRole] = useState('')
  const [modelAccess, setModelAccess] = useState('read')
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<PermissionResponse>(
    queryKeys.admin('permissions'),
    '/api/v1/admin/permissions',
  )
  const createRole = useApiMutation<components['schemas']['CreateRoleRequest']>({
    path: '/api/v1/admin/permissions/roles',
    method: 'POST',
    invalidate: [queryKeys.admin('permissions')],
  })
  const roleColumns: GridColDef<RoleRow>[] = [
    { field: 'role', headerName: t('Role'), width: 230, renderCell: ({ value }) => t(String(value)) },
    { field: 'scope', headerName: t('Data scope'), width: 300 },
    { field: 'models', headerName: t('Model access'), width: 170 },
    { field: 'network', headerName: t('Network control'), width: 170 },
    { field: 'workloads', headerName: t('Workloads'), width: 150 },
  ]
  const accessColumns: GridColDef<ModelAccess>[] = [
    { field: 'model', headerName: t('Model'), width: 220 },
    { field: 'scope', headerName: t('Authorized scope'), width: 240 },
    { field: 'mode', headerName: t('Mode'), width: 140 },
  ]
  const networkColumns: GridColDef<NetworkRule>[] = [
    { field: 'name', headerName: t('Rule'), width: 220 },
    {
      field: 'type',
      headerName: t('Type'),
      width: 120,
      renderCell: ({ value }) => (
        <StatusChip label={t(String(value))} tone={value === 'allow' ? 'success' : 'error'} variant="outlined" />
      ),
    },
    { field: 'cidr', headerName: t('CIDR / network'), width: 220 },
    {
      field: 'status',
      headerName: t('Status'),
      width: 120,
      renderCell: ({ value }) => <StatusChip label={t(String(value))} />,
    },
  ]

  return (
    <>
      <PageHeader
        title={t('Permissions & access control')}
        description={t(
          'Frontend controls improve the experience only. Every API independently enforces identity, role, data scope and field-level permission.',
        )}
        actions={
          <>
            <AppButton component={Link} to="/admin/workloads" variant="outlined">
              {t('Workload identities')}
            </AppButton>
            <AppButton variant="contained" onClick={() => setOpen(true)}>
              {t('Create access policy')}
            </AppButton>
          </>
        }
      />
      {isLoading ? (
        <LoadingState />
      ) : isError || !data ? (
        <ErrorState onRetry={() => void refetch()} />
      ) : (
        <Stack spacing={2.5}>
          <Panel
            title={t('Role and scope matrix')}
            description={t(
              'Management and data-view permissions are separate. High-risk operations require confirmation and are audited.',
            )}
            bodySx={{ px: 0, py: 0 }}
          >
            <AppDataGrid rows={data.matrix} columns={roleColumns} getRowId={(row) => row.role} sx={{ border: 0, borderRadius: 0 }} />
          </Panel>
          <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', xl: '1.2fr 1fr' }, gap: 2.5 }}>
            <Panel
              title={t('Model authorization')}
              description={t('Models can be granted by organization, role or user.')}
              bodySx={{ px: 0, py: 0 }}
            >
              <AppDataGrid rows={data.modelAccess} columns={accessColumns} sx={{ border: 0, borderRadius: 0 }} />
            </Panel>
            <Panel
              title={t('Network access')}
              description={t('Trusted internal egress and denied ranges.')}
              bodySx={{ px: 0, py: 0 }}
            >
              <AppDataGrid rows={data.networkRules} columns={networkColumns} sx={{ border: 0, borderRadius: 0 }} />
            </Panel>
          </Box>
          <Panel
            title={t('Service authentication')}
            description={t(
              'Use workload identity, signed requests or mTLS. Scoped API keys are available for API clients with model invocation and read scopes; administrative access still requires interactive sign-in.',
            )}
          >
            <Stack direction="row" spacing={2} flexWrap="wrap">
              {['Workload identity', 'mTLS certificate', 'Signed request', 'Short-lived token', 'Scoped API key'].map((method) => (
                <StatusChip key={method} label={method} tone="info" variant="outlined" />
              ))}
            </Stack>
            <Typography variant="body2" color="text.secondary" sx={{ mt: 2 }}>
              {t(
                'Workload records bind an owner, organization, quota and cost attribution node. Service calls use service logs rather than the employee event envelope.',
              )}
            </Typography>
          </Panel>
        </Stack>
      )}
      <AppDialog
        open={open}
        onClose={() => setOpen(false)}
        title={t('Create access policy')}
        size="md"
        actions={
          <>
            <AppButton color="inherit" onClick={() => setOpen(false)}>
              {t('Cancel')}
            </AppButton>
            <AppButton
              variant="contained"
              loading={createRole.isPending}
              onClick={async () => {
                if (!policyName.trim() || !policyRole) {
                  showSnackbar(t('Enter a policy name and choose a role template.'), 'error')
                  return
                }
                const template = Object.entries(rolePermissionTemplates).find(([key]) =>
                  policyRole.toLowerCase().includes(key),
                )?.[1] ?? []
                const modelPermissions = modelAccess === 'invoke' ? ['model:read', 'model:invoke'] : modelAccess === 'read' ? ['model:read'] : []
                await createRole.mutateAsync({
                  name: policyName,
                  description: t('Created from Anex access console'),
                  permissions: [...new Set([...template, ...modelPermissions])],
                })
                showSnackbar(t('Access role created.'))
                setOpen(false)
                setPolicyName('')
                setPolicyRole('')
              }}
            >
              {t('Save policy')}
            </AppButton>
          </>
        }
      >
        <Stack spacing={2.5} sx={{ pt: 1 }}>
          <AppTextField
            label={t('Policy name')}
            value={policyName}
            onChange={(event) => setPolicyName(event.target.value)}
            autoFocus
          />
          <AppSelect
            label={t('Role')}
            value={policyRole}
            onChange={(event) => setPolicyRole(event.target.value)}
            options={data?.roles.map((role) => ({ value: role, label: role })) ?? []}
          />
          <Typography variant="caption" color="text.secondary">
            {t('Data scope is assigned per user and is not inherited from a role.')}
          </Typography>
          <AppSelect
            label={t('Model access')}
            value={modelAccess}
            onChange={(event) => setModelAccess(event.target.value)}
            options={[
              { value: 'invoke', label: t('Invoke authorized') },
              { value: 'read', label: t('Read only') },
              { value: 'none', label: t('No access') },
            ]}
          />
        </Stack>
      </AppDialog>
    </>
  )
}

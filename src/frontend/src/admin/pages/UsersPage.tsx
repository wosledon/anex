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

import { useMemo, useState } from 'react'
import { AppDataGrid, type GridColDef } from '../../components/ui/AppDataGrid'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppButton } from '../../components/ui/AppButton'
import { StatusChip } from '../../components/ui/StatusChip'
import { LoadingState, ErrorState, EmptyState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { FilterBar } from '../../shared/components/FilterBar'
import { DetailDrawer } from '../../shared/components/DetailDrawer'
import { ConfirmDialog } from '../../shared/components/ConfirmDialog'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { downloadCsv, formatDate } from '../../shared/format'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type { QueryPage, UserView } from '../../shared/api/view-models'
import { userStatusRequest } from '../../shared/api/payloads'

export function UsersPage() {
  const { t } = useI18n()

  const [search, setSearch] = useState('')
  const [organization, setOrganization] = useState('')
  const [role, setRole] = useState('')
  const [status, setStatus] = useState('')
  const [selected, setSelected] = useState<UserView | null>(null)
  const [confirm, setConfirm] = useState(false)
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<QueryPage<UserView>>(
    queryKeys.admin('users'),
    '/api/v1/admin/users',
  )
  const update = useApiMutation<ReturnType<typeof userStatusRequest> & { id: string }>({
    path: (body) => `/api/v1/admin/users/${body.id}/status`,
    method: 'POST',
    invalidate: [queryKeys.admin('users')],
  })
  const rows = useMemo(
    () =>
      data?.items.filter(
        (user) =>
          (!search || `${user.name} ${user.email}`.toLowerCase().includes(search.toLowerCase())) &&
          (!organization || user.organization === organization) &&
          (!role || user.role === role) &&
          (!status || user.status === status),
      ) ?? [],
    [data, search, organization, role, status],
  )

  const columns: GridColDef<UserView>[] = [
    {
      field: 'name',
      headerName: t('User'),
      width: 190,
      renderCell: ({ row }) => (
        <>
          <span>{row.name}</span>
          <br />
          <small>{row.email}</small>
        </>
      ),
    },
    { field: 'organization', headerName: t('Organization'), width: 210 },
    { field: 'role', headerName: t('Role'), width: 200 },
    {
      field: 'status',
      headerName: t('Status'),
      width: 130,
      renderCell: ({ value }) => <StatusChip label={t(String(value))} />,
    },
    {
      field: 'lastLogin',
      headerName: t('Last login'),
      width: 170,
      valueFormatter: (value) => formatDate(String(value)),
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
          onClick={(event) => {
            event.stopPropagation()
            setSelected(row)
          }}
        >
          {t('Manage')}
        </AppButton>
      ),
    },
  ]

  return (
    <>
      <PageHeader
        title={t('User management')}
        description={t(
          'Search identities, adjust organization and role assignments, and enforce offboarding. Disabling an account immediately stops personal routes and supplier credentials.',
        )}
        actions={
          <AppButton
            variant="outlined"
            onClick={() => {
              downloadCsv('anex-users.csv', rows)
              showSnackbar(t('User list exported.'))
            }}
          >
            {t('Export users')}
          </AppButton>
        }
      />
      <Panel title={t('Directory users')} bodySx={{ p: 2.5 }}>
        <FilterBar
          search={search}
          onSearchChange={setSearch}
          searchLabel={t('Name or email')}
          filters={[
            {
              name: 'organization',
              label: t('Organization'),
              value: organization,
              onChange: setOrganization,
              options: [...new Set(data?.items.map((user) => user.organization) ?? [])].map((value) => ({
                value,
                label: value,
              })),
            },
            {
              name: 'role',
              label: t('Role'),
              value: role,
              onChange: setRole,
              options: [...new Set(data?.items.map((user) => user.role) ?? [])].map((value) => ({
                value,
                label: value,
              })),
            },
            {
              name: 'status',
              label: t('Status'),
              value: status,
              onChange: setStatus,
              options: [
                { value: 'active', label: t('Active') },
                { value: 'disabled', label: t('Disabled') },
                { value: 'invited', label: t('Invited') },
              ],
            },
          ]}
        />
        {isLoading ? (
          <LoadingState />
        ) : isError || !data ? (
          <ErrorState onRetry={() => void refetch()} />
        ) : rows.length === 0 ? (
          <EmptyState title={t('No users found')} detail={t('Try another name, organization or role.')} />
        ) : (
          <AppDataGrid rows={rows} columns={columns} onRowClick={({ row }) => setSelected(row)} sx={{ mt: 2 }} />
        )}
      </Panel>
      <DetailDrawer
        open={Boolean(selected)}
        onClose={() => setSelected(null)}
        title={selected?.name ?? t('User')}
        subtitle={selected?.email}
        actions={
          <>
            <AppButton variant="outlined" onClick={() => setSelected(null)}>
              {t('Close')}
            </AppButton>
            <AppButton color="error" variant="contained" onClick={() => setConfirm(true)}>
              {selected?.status === 'disabled' ? 'Enable account' : 'Disable account'}
            </AppButton>
          </>
        }
      >
        {selected ? (
          <>
            <StatusChip label={t(String(selected.status))} />
            <p>
              {t('Organization:')}
              {selected.organization}
            </p>
            <p>
              {t('Role:')}
              {selected.role}
            </p>
            <p>
              {t('Last login:')}
              {formatDate(selected.lastLogin)}
            </p>
            <p>
              {t(
                'Disabling this account stops all active sessions, personal routes and personal supplier credentials.',
              )}
            </p>
          </>
        ) : null}
      </DetailDrawer>
      <ConfirmDialog
        open={confirm}
        onClose={() => setConfirm(false)}
        title={selected?.status === 'disabled' ? 'Enable account?' : 'Disable account?'}
        description={
          selected?.status === 'disabled'
            ? 'The user will be able to sign in again with existing role assignments.'
            : 'All sessions and personal resources will be stopped immediately. This action is audited.'
        }
        confirmLabel={selected?.status === 'disabled' ? 'Enable account' : 'Disable account'}
        tone={selected?.status === 'disabled' ? 'primary' : 'error'}
        loading={update.isPending}
        onConfirm={async () => {
          if (!selected) return
          await update.mutateAsync({ id: selected.id, ...userStatusRequest(selected.status === 'disabled') })
          showSnackbar(t(selected.status === 'disabled' ? 'Account enabled.' : 'Account disabled.'))
          setConfirm(false)
          setSelected(null)
        }}
      />
    </>
  )
}

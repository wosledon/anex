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
// Modified for organization and user CRUD (2026-12-23).
// Modified to protect unsaved user edits and pending saves (2026-12-29).
// Modified to hide the editor beneath discard confirmations (2026-12-29).
// Modified to preserve organization filters and route employee transfers through review (2026-12-31).
// Modified to retain selected organizations while directory results refresh (2026-12-31).
// Modified to preserve keyboard focus when enabling an account from its detail drawer (2026-12-31).

import { useI18n } from '../../shared/i18n'

import { useId, useMemo, useRef, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import Alert from '@mui/material/Alert'
import { useForm, Controller } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { AppDataGrid, type GridColDef } from '../../components/ui/AppDataGrid'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppButton } from '../../components/ui/AppButton'
import { AppTextField } from '../../components/ui/AppTextField'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppSwitch } from '../../components/ui/AppSwitch'
import { AppCheckboxGroup } from '../../components/ui/AppCheckboxGroup'
import { AppDialog } from '../../components/ui/AppDialog'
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
import { userCreateRequest, userStatusRequest, userUpdateRequest } from '../../shared/api/payloads'
import { userSchema, type UserFormValues } from '../../shared/forms/schemas'
import { useDiscardChanges } from '../../shared/forms/useDiscardChanges'
import { useOrganizationDirectory } from '../use-organizations'
import { displayOrganizationCode } from '../../shared/organization-tree'
import { useAuth } from '../../shared/auth'
import { can } from '../../shared/permissions'
import type { RoleOptionView, UserView } from '../../shared/api/view-models'
import type { components } from '../../shared/api-schema'

type Schema = components['schemas']
type PermissionResponse = {
  roles: string[]
  roleOptions?: RoleOptionView[]
}
type UserDialog = { kind: 'create' } | { kind: 'edit'; user: UserView }

export function UsersPage() {
  const { t } = useI18n()
  const { showSnackbar } = useSnackbar()
  const { user: currentUser } = useAuth()
  const canMove = can(currentUser, 'organizations:manage') && can(currentUser, 'users:manage')
  const [searchParams, setSearchParams] = useSearchParams()
  const formId = useId()
  const submitting = useRef(false)

  const [search, setSearch] = useState('')
  const organization = searchParams.get('organization') ?? ''
  const setOrganizationFilter = (value: string) => {
    const next = new URLSearchParams(searchParams)
    if (value) next.set('organization', value)
    else next.delete('organization')
    setSearchParams(next, { replace: true })
  }
  const [role, setRole] = useState('')
  const [status, setStatus] = useState('')
  const [selectedId, setSelectedId] = useState<string | null>(null)
  const [dialog, setDialog] = useState<UserDialog | null>(null)
  const [disableDraft, setDisableDraft] = useState<UserFormValues | null>(null)
  const [saveError, setSaveError] = useState<string>()
  const [statusTarget, setStatusTarget] = useState<UserView | null>(null)
  const [deleteTarget, setDeleteTarget] = useState<UserView | null>(null)

  const { usersQuery, organizationsQuery, users, organizations, organizationNames } = useOrganizationDirectory()
  const { data, isLoading, isError, refetch } = usersQuery
  const permissionsQuery = useApiQuery<PermissionResponse>(
    queryKeys.admin('permissions'),
    '/api/v1/admin/permissions',
  )

  const createMutation = useApiMutation<Schema['CreateUserRequest'], UserView>({
    path: '/api/v1/admin/users',
    method: 'POST',
    invalidate: [queryKeys.adminResource('users'), queryKeys.adminResource('organizations')],
  })
  const updateMutation = useApiMutation<Schema['UpdateUserRequest'] & { id: string }, UserView>({
    path: ({ id }) => `/api/v1/admin/users/${id}`,
    method: 'PUT',
    invalidate: [queryKeys.adminResource('users'), queryKeys.adminResource('organizations')],
  })
  const statusMutation = useApiMutation<ReturnType<typeof userStatusRequest> & { id: string }, UserView>({
    path: ({ id }) => `/api/v1/admin/users/${id}/status`,
    method: 'POST',
    invalidate: [queryKeys.adminResource('users')],
  })
  const deleteMutation = useApiMutation<{ id: string }>({
    path: ({ id }) => `/api/v1/admin/users/${id}`,
    method: 'DELETE',
    invalidate: [queryKeys.adminResource('users'), queryKeys.adminResource('organizations')],
  })

  const userForm = useForm<UserFormValues>({
    resolver: zodResolver(userSchema),
    defaultValues: {
      displayName: '',
      email: '',
      orgNodeId: '',
      roleIds: [],
      active: true,
    },
  })
  const saving = createMutation.isPending || updateMutation.isPending
  const closeGuard = useDiscardChanges(userForm.formState.isDirty, () => setDialog(null))

  const canEdit = permissionsQuery.isSuccess && organizationsQuery.isSuccess && Boolean(permissionsQuery.data?.roleOptions?.length)
  const roleOptions = useMemo(() => {
    if (permissionsQuery.data?.roleOptions?.length) return permissionsQuery.data.roleOptions
    return (permissionsQuery.data?.roles ?? []).map((name) => ({ id: name, name }))
  }, [permissionsQuery.data])
  const selected = users.find((user) => user.id === selectedId) ?? null

  const rows = useMemo(
    () =>
      users.filter(
        (user) =>
          (!search || `${user.name} ${user.email}`.toLowerCase().includes(search.toLowerCase())) &&
          (!organization ||
            user.organizationId === organization ||
            user.organization === organization) &&
          (!role || user.roles.includes(role) || user.role === role) &&
          (!status || user.status === status),
      ),
    [users, search, organization, role, status],
  )

  const organizationOptions = useMemo(
    () => [...organizations]
      .sort((left, right) => left.name.localeCompare(right.name))
      .map((item) => {
        const code = displayOrganizationCode(item.code)
        return { value: item.id, label: <>{item.name}{code ? ` · ${code}` : ''}</> }
      }),
    [organizations],
  )
  const editOrganization = dialog?.kind === 'edit' ? dialog.user : undefined
  const editorOrganizations = editOrganization?.organizationId && !organizations.some((item) => item.id === editOrganization.organizationId)
    ? [{ value: editOrganization.organizationId, label: editOrganization.organization }, ...organizationOptions]
    : organizationOptions
  const filterOrganizationOptions = useMemo(() => {
    if (organizationOptions.length && (!organization || organizationNames.has(organization))) return organizationOptions
    const fallback = new Map(users.filter((item) => item.organizationId && !organizationNames.has(item.organizationId))
      .map((item) => [item.organizationId!, item.organization]))
    if (organization && !organizationNames.has(organization)) fallback.set(organization, organization)
    const missingOptions = Array.from(fallback, ([value, label]) => ({ value, label: <>{label}</> }))
    return [...missingOptions, ...organizationOptions]
  }, [organization, organizationNames, organizationOptions, users])
  const filterRoleOptions = useMemo(
    () =>
      [...new Set(users.flatMap((user) => (user.roles.length ? user.roles : [user.role])))].map((name) => ({
        value: name,
        label: name,
      })),
    [users],
  )

  const openCreate = () => {
    if (!canEdit) return
    setSaveError(undefined)
    const defaultOrganization = organizations.find((item) => item.id === organization && item.status === 'active')?.id
      ?? organizations.find((item) => item.status === 'active')?.id ?? ''
    const defaultRole = roleOptions.find((item) => item.name.toLowerCase() === 'employee')?.id
    userForm.reset({
      displayName: '',
      email: '',
      orgNodeId: defaultOrganization,
      roleIds: defaultRole ? [defaultRole] : [],
      active: true,
    })
    setDialog({ kind: 'create' })
  }

  const openEdit = (user: UserView) => {
    if (!canEdit) return
    setSaveError(undefined)
    const roleIds = user.roleIds.length
      ? user.roleIds
      : roleOptions.filter((item) => user.roles.includes(item.name)).map((item) => item.id)
    userForm.reset({
      displayName: user.name,
      email: user.email,
      orgNodeId:
        user.organizationId ?? organizations.find((item) => item.name === user.organization)?.id ?? '',
      roleIds,
      active: user.status !== 'disabled',
    })
    setDialog({ kind: 'edit', user })
  }

  const saveUser = async (values: UserFormValues) => {
    if (!dialog || !canEdit || submitting.current) return
    submitting.current = true
    setSaveError(undefined)
    try {
      if (dialog.kind === 'edit') {
        await updateMutation.mutateAsync({ id: dialog.user.id, ...userUpdateRequest(values) })
        showSnackbar(t('User updated.'))
      } else {
        await createMutation.mutateAsync(userCreateRequest(values))
        showSnackbar(t('User created.'))
      }
      setDialog(null)
      setDisableDraft(null)
    } catch (error) {
      setSaveError(error instanceof Error ? error.message : t('The user could not be saved. Please try again.'))
    } finally {
      submitting.current = false
    }
  }

  const submitUser = (values: UserFormValues) => {
    if (dialog?.kind === 'edit' && dialog.user.status === 'active' && !values.active) {
      setDisableDraft(values)
      return
    }
    return saveUser(values)
  }

  const toggleStatus = async (user: UserView) => {
    if (submitting.current) return
    if (user.status !== 'disabled') {
      setStatusTarget(user)
      return
    }
    submitting.current = true
    try {
      await statusMutation.mutateAsync({ id: user.id, ...userStatusRequest(true) })
      showSnackbar(t('Account enabled.'))
    } catch (error) {
      showSnackbar(error instanceof Error ? error.message : t('The account could not be updated.'), 'error')
    } finally {
      submitting.current = false
    }
  }

  const columns: GridColDef<UserView>[] = [
    {
      field: 'name',
      headerName: t('User'),
      width: 230,
      renderCell: ({ row }) => (
        <Box sx={{ minWidth: 0, lineHeight: 1.35 }}>
          <Typography variant="body2" noWrap>
            {row.name}
          </Typography>
          <Typography variant="caption" color="text.secondary" noWrap sx={{ display: 'block' }}>
            {row.email || '—'}
          </Typography>
        </Box>
      ),
    },
    {
      field: 'organization',
      headerName: t('Organization'),
      width: 210,
      renderCell: ({ value }) => (
        <Typography variant="body2" noWrap>
          {String(value)}
        </Typography>
      ),
    },
    {
      field: 'role',
      headerName: t('Roles'),
      width: 240,
      valueGetter: (_value, row) => (row.roles?.length ? row.roles.join(', ') : row.role),
      renderCell: ({ row }) => (
        <Stack direction="row" spacing={0.5} flexWrap="wrap" useFlexGap sx={{ py: 0.5 }}>
          {(row.roles?.length ? row.roles : [row.role]).map((item) => (
            <StatusChip key={item} label={item} tone="info" />
          ))}
        </Stack>
      ),
    },
    {
      field: 'status',
      headerName: t('Status'),
      width: 120,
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
      width: canMove ? 162 : 110,
      sortable: false,
      filterable: false,
      renderCell: ({ row }) => (
        <Stack direction="row" spacing={0.5} alignItems="center">
          <AppButton size="small" disabled={!canEdit} onClick={(event) => {
            event.stopPropagation()
            openEdit(row)
          }}>
            {t('Edit')}
          </AppButton>
          {canMove && row.organizationId ? (
            <AppButton size="small" component={Link} to={`/admin/migration?user=${encodeURIComponent(row.id)}`}
              onClick={(event) => event.stopPropagation()}>
              {t('Move')}
            </AppButton>
          ) : null}
        </Stack>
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
          <>
            <AppButton
              variant="outlined"
              onClick={() => {
                downloadCsv('anex-users.csv', rows)
                showSnackbar(t('User list exported.'))
              }}
            >
              {t('Export users')}
            </AppButton>
            <AppButton variant="contained" onClick={openCreate}
              disabled={!canEdit || !organizations.some((item) => item.status === 'active')}>
              {t('Add user')}
            </AppButton>
          </>
        }
      />
      {!canEdit ? <Alert severity="warning" action={
        <AppButton color="inherit" size="small" onClick={() => {
          if (!organizationsQuery.isSuccess) void organizationsQuery.refetch()
          if (!permissionsQuery.isSuccess || !permissionsQuery.data?.roleOptions?.length) void permissionsQuery.refetch()
        }}>{t('Retry')}</AppButton>
      }>{t('Loading roles and organizations. Editing will be available when both are ready.')}</Alert> : null}
      <Panel title={t('Directory users')} bodySx={{ p: 2.5 }}>
        <FilterBar
          search={search}
          onSearchChange={setSearch}
          searchLabel={t('Name or email')}
          onReset={() => {
            setSearch('')
            setRole('')
            setStatus('')
            const next = new URLSearchParams(searchParams)
            next.delete('organization')
            setSearchParams(next, { replace: true })
          }}
          filters={[
            {
              name: 'organization',
              label: t('Organization'),
              value: organization,
              onChange: setOrganizationFilter,
              options: filterOrganizationOptions,
            },
            {
              name: 'role',
              label: t('Role'),
              value: role,
              onChange: setRole,
              options: filterRoleOptions,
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
        <Stack direction="row" justifyContent="space-between" alignItems="center" sx={{ mt: 2, mb: 1 }}>
          <Typography variant="caption" color="text.secondary">
            {t('Showing {shown} of {total} users', { shown: rows.length, total: users.length })}
          </Typography>
        </Stack>
        {isLoading ? (
          <LoadingState />
        ) : isError || !data ? (
          <ErrorState onRetry={() => void refetch()} />
        ) : rows.length === 0 ? (
          <EmptyState
            title={t('No users found')}
            detail={t('Try another name, organization or role.')}
            action={
              <AppButton variant="outlined" onClick={openCreate} disabled={!canEdit || !organizations.some((item) => item.status === 'active')}>
                {t('Add user')}
              </AppButton>
            }
          />
        ) : (
          <AppDataGrid
            rows={rows}
            columns={columns}
            density="standard"
            rowHeight={68}
            onRowClick={({ row }) => setSelectedId(row.id)}
            sx={{ mt: 1 }}
          />
        )}
      </Panel>
      <DetailDrawer
        open={Boolean(selected) && !dialog && !statusTarget && !deleteTarget}
        onClose={() => setSelectedId(null)}
        title={selected?.name ?? t('User')}
        subtitle={selected?.email}
        actions={
          selected ? (
            <>
              <AppButton variant="outlined" onClick={() => setSelectedId(null)}>
                {t('Close')}
              </AppButton>
              {canMove && selected.organizationId ? (
                <AppButton variant="outlined" component={Link} to={`/admin/migration?user=${encodeURIComponent(selected.id)}`}>
                  {t('Move')}
                </AppButton>
              ) : null}
              <AppButton variant="contained" onClick={() => openEdit(selected)} disabled={!canEdit}>
                {t('Edit user')}
              </AppButton>
              <AppButton
                variant="outlined"
                color={selected.status === 'disabled' ? 'primary' : 'error'}
                loading={statusMutation.isPending}
                preserveFocusWhileLoading
                onClick={() => toggleStatus(selected)}
              >
                {selected.status === 'disabled' ? t('Enable account') : t('Disable account')}
              </AppButton>
              <AppButton color="error" variant="outlined" onClick={() => setDeleteTarget(selected)}>
                {t('Delete user')}
              </AppButton>
            </>
          ) : null
        }
      >
        {selected ? (
          <Stack spacing={2.5}>
            <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap">
              <StatusChip label={t(selected.status)} />
              <Typography variant="caption" color="text.secondary">
                {selected.id}
              </Typography>
            </Stack>
            <Box>
              <Typography variant="caption" color="text.secondary">
                {t('Organization')}
              </Typography>
              <Typography variant="body2">{selected.organization}</Typography>
            </Box>
            <Box>
              <Typography variant="caption" color="text.secondary">
                {t('Roles')}
              </Typography>
              <Stack direction="row" spacing={1} flexWrap="wrap" useFlexGap sx={{ mt: 0.5 }}>
                {(selected.roles.length ? selected.roles : [selected.role]).map((item) => (
                  <StatusChip key={item} label={item} tone="info" />
                ))}
              </Stack>
            </Box>
            <Box>
              <Typography variant="caption" color="text.secondary">
                {t('Last login')}
              </Typography>
              <Typography variant="body2">{formatDate(selected.lastLogin)}</Typography>
            </Box>
            <Typography variant="body2" color="text.secondary">
              {t(
                'Disabling this account stops all active sessions, personal routes, personal supplier credentials and API keys.',
              )}
            </Typography>
          </Stack>
        ) : null}
      </DetailDrawer>
      <AppDialog
        open={dialog !== null && !closeGuard.discardOpen && !disableDraft}
        onClose={closeGuard.requestClose}
        dismissDisabled={saving}
        title={dialog?.kind === 'edit' ? t('Edit user') : t('Create user')}
        description={
          dialog?.kind === 'edit'
            ? t('Update profile, roles and account status.')
            : t('Add an employee account and assign its organization and roles.')
        }
        size="lg"
        actions={
          <>
            <AppButton color="inherit" onClick={closeGuard.requestClose} disabled={saving}>
              {t('Cancel')}
            </AppButton>
            <AppButton
              variant="contained"
              loading={saving}
              disabled={!canEdit}
              type="submit"
              form={formId}
            >
              {dialog?.kind === 'edit' ? t('Save changes') : t('Create user')}
            </AppButton>
          </>
        }
      >
        <Stack spacing={3} component="form" id={formId} onSubmit={(event) => void userForm.handleSubmit(submitUser)(event)}>
          {saveError ? <Alert severity="error">{saveError}</Alert> : null}
          <Box
            sx={{
              display: 'grid',
              gridTemplateColumns: { xs: '1fr', sm: 'repeat(2, minmax(0, 1fr))' },
              gap: 2.5,
            }}
          >
            <Typography
              variant="overline"
              color="text.secondary"
              sx={{ gridColumn: { sm: '1 / -1' }, lineHeight: 1 }}
            >
              {t('Profile')}
            </Typography>
            <Controller
              name="displayName"
              control={userForm.control}
              render={({ field, fieldState }) => (
                <AppTextField
                  {...field}
                  label={t('Display name')}
                  autoFocus
                  error={fieldState.invalid}
                  helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                />
              )}
            />
            <Controller
              name="email"
              control={userForm.control}
              render={({ field, fieldState }) => (
                <AppTextField
                  {...field}
                  label={t('Email')}
                  type="email"
                  error={fieldState.invalid}
                  helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                />
              )}
            />
            <Typography
              variant="overline"
              color="text.secondary"
              sx={{ gridColumn: { sm: '1 / -1' }, lineHeight: 1, mt: 0.5 }}
            >
              {t('Organization & access')}
            </Typography>
            <Controller
              name="orgNodeId"
              control={userForm.control}
              render={({ field, fieldState }) => (
                <AppSelect
                  {...field}
                  label={t('Organization')}
                  options={editorOrganizations}
                  disabled={saving || dialog?.kind === 'edit'}
                  error={fieldState.invalid}
                  helperText={
                    fieldState.error?.message
                      ? t(fieldState.error.message)
                      : dialog?.kind === 'edit'
                        ? t('Use Move to transfer this user after reviewing the impact.')
                        : t('The user inherits access from this organization node.')
                  }
                />
              )}
            />
            <Controller
              name="active"
              control={userForm.control}
              render={({ field }) => (
                <Stack spacing={0.5} sx={{ alignSelf: 'start' }}>
                  <AppSwitch checked={field.value} onChange={field.onChange} disabled={saving} label={t('Account enabled')} />
                  <Typography variant="caption" color="text.secondary">
                    {t('Disabling the account stops sessions, personal routes and API keys immediately.')}
                  </Typography>
                </Stack>
              )}
            />
            <Controller
              name="roleIds"
              control={userForm.control}
              render={({ field, fieldState }) => (
                <Box sx={{ gridColumn: { sm: '1 / -1' } }}>
                  <AppCheckboxGroup
                    label={t('Roles')}
                    value={field.value}
                    onChange={field.onChange}
                    options={roleOptions.map((item) => ({ value: item.id, label: item.name }))}
                    error={fieldState.invalid}
                    helperText={
                      fieldState.error?.message
                        ? t(fieldState.error.message)
                        : t('Choose one or more roles. Data scope is assigned separately.')
                    }
                  />
                </Box>
              )}
            />
          </Box>
        </Stack>
      </AppDialog>
      <ConfirmDialog
        open={closeGuard.discardOpen}
        onClose={closeGuard.keepEditing}
        title={t('Discard unsaved changes?')}
        description={t('Your user profile, organization and role changes will be lost. This cannot be undone.')}
        cancelLabel={t('Keep editing')}
        confirmLabel={t('Discard changes')}
        tone="error"
        onConfirm={closeGuard.discardChanges}
      />
      <ConfirmDialog
        open={statusTarget !== null || disableDraft !== null}
        onClose={() => {
          setStatusTarget(null)
          setDisableDraft(null)
          setSaveError(undefined)
        }}
        title={t('Disable account?')}
        description={t('Disable {name}? All sessions, personal routes, personal supplier credentials and API keys will be stopped immediately.', {
          name: statusTarget?.name ?? (dialog?.kind === 'edit' ? dialog.user.name : ''),
        })}
        confirmLabel={t('Disable account')}
        tone="error"
        error={disableDraft ? saveError : undefined}
        loading={statusMutation.isPending || (Boolean(disableDraft) && saving)}
        onConfirm={async () => {
          if (disableDraft) return saveUser(disableDraft)
          if (!statusTarget) return
          try {
            await statusMutation.mutateAsync({ id: statusTarget.id, ...userStatusRequest(false) })
            showSnackbar(t('Account disabled.'))
            setStatusTarget(null)
          } catch (error) {
            showSnackbar(error instanceof Error ? error.message : t('The account could not be updated.'), 'error')
          }
        }}
      />
      <ConfirmDialog
        open={deleteTarget !== null}
        onClose={() => setDeleteTarget(null)}
        title={t('Delete user?')}
        description={
          deleteTarget
            ? t(
                '{name} will be permanently removed from the directory. Sessions, personal routes, suppliers and API keys are removed. This action is audited.',
                { name: deleteTarget.name },
              )
            : ''
        }
        confirmLabel={t('Delete user')}
        tone="error"
        loading={deleteMutation.isPending}
        onConfirm={async () => {
          if (!deleteTarget) return
          try {
            await deleteMutation.mutateAsync({ id: deleteTarget.id })
            showSnackbar(t('User deleted.'))
            if (selectedId === deleteTarget.id) setSelectedId(null)
            setDeleteTarget(null)
          } catch (error) {
            showSnackbar(error instanceof Error ? error.message : t('The user could not be deleted.'), 'error')
          }
        }}
      />
    </>
  )
}

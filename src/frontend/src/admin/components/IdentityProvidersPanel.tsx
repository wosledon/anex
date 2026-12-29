// Copyright 2026 Anex contributors
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
// Modified to protect unsaved identity provider edits and surface async failures (2026-12-29).
// Modified to hide the editor beneath discard confirmations (2026-12-29).

import { useState } from 'react'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { AppButton } from '../../components/ui/AppButton'
import { AppDataGrid, type GridColDef } from '../../components/ui/AppDataGrid'
import { AppDialog } from '../../components/ui/AppDialog'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppSwitch } from '../../components/ui/AppSwitch'
import { AppTextField } from '../../components/ui/AppTextField'
import { EmptyState, ErrorState, LoadingState } from '../../components/ui/StatePanels'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import { Panel } from '../../shared/components/Panel'
import { ConfirmDialog } from '../../shared/components/ConfirmDialog'
import { useDiscardChanges } from '../../shared/forms/useDiscardChanges'
import { useApiMutation, useApiQuery } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import type { IdentityProviderView, QueryPage } from '../../shared/api/view-models'
import { useI18n } from '../../shared/i18n'

type ProviderDraft = {
  id: string
  displayName: string
  kind: string
  clientId: string
  clientSecret: string
  authority: string
  scopes: string
  tenantRestriction: string
  subjectClaim: string
  emailClaim: string
  displayNameClaim: string
  enabled: boolean
}

const emptyDraft: ProviderDraft = {
  id: '',
  displayName: '',
  kind: 'Oidc',
  clientId: '',
  clientSecret: '',
  authority: '',
  scopes: '',
  tenantRestriction: '',
  subjectClaim: '',
  emailClaim: '',
  displayNameClaim: '',
  enabled: true,
}

function draftFrom(provider: IdentityProviderView): ProviderDraft {
  return {
    id: provider.id,
    displayName: provider.displayName,
    kind: provider.kind,
    clientId: provider.clientId,
    clientSecret: '',
    authority: provider.authority ?? '',
    scopes: provider.scopes ?? '',
    tenantRestriction: provider.tenantRestriction ?? '',
    subjectClaim: provider.subjectClaim ?? '',
    emailClaim: provider.emailClaim ?? '',
    displayNameClaim: provider.displayNameClaim ?? '',
    enabled: provider.enabled,
  }
}

function updatePayload(provider: IdentityProviderView, overrides: Partial<IdentityProviderView> = {}, clientSecret: string | null = null) {
  const merged = { ...provider, ...overrides }
  return {
    displayName: merged.displayName,
    kind: merged.kind,
    clientId: merged.clientId,
    clientSecret,
    authority: merged.authority || null,
    scopes: merged.scopes || null,
    enabled: merged.enabled,
    sortOrder: merged.sortOrder,
    tenantRestriction: merged.tenantRestriction || null,
    subjectClaim: merged.subjectClaim || null,
    emailClaim: merged.emailClaim || null,
    displayNameClaim: merged.displayNameClaim || null,
  }
}

export function IdentityProvidersPanel() {
  const { t } = useI18n()
  const { showSnackbar } = useSnackbar()
  const [dialogOpen, setDialogOpen] = useState(false)
  const [editingId, setEditingId] = useState<string | null>(null)
  const [draft, setDraft] = useState<ProviderDraft>(emptyDraft)
  const [initialDraft, setInitialDraft] = useState<ProviderDraft>(emptyDraft)

  const { data, isLoading, isError, refetch } = useApiQuery<QueryPage<IdentityProviderView>>(
    queryKeys.admin('identity-providers'),
    '/api/v1/admin/identity-providers',
  )
  const invalidate = [queryKeys.admin('identity-providers')]
  const createMutation = useApiMutation<Record<string, unknown>, IdentityProviderView>({
    path: '/api/v1/admin/identity-providers',
    method: 'POST',
    invalidate,
  })
  const updateMutation = useApiMutation<ReturnType<typeof updatePayload> & { id: string }, IdentityProviderView>({
    path: ({ id }) => `/api/v1/admin/identity-providers/${encodeURIComponent(id)}`,
    method: 'PUT',
    invalidate,
  })
  const testMutation = useApiMutation<{ id: string }, { reachable: boolean; message: string }>({
    path: ({ id }) => `/api/v1/admin/identity-providers/${encodeURIComponent(id)}/test`,
    method: 'POST',
  })
  const reorderMutation = useApiMutation<{ providerIds: string[] }, IdentityProviderView[]>({
    path: '/api/v1/admin/identity-providers/order',
    method: 'PUT',
    invalidate,
  })
  const saving = createMutation.isPending || updateMutation.isPending
  const closeGuard = useDiscardChanges(
    dialogOpen && JSON.stringify(draft) !== JSON.stringify(initialDraft),
    () => setDialogOpen(false),
  )

  if (isLoading) return <LoadingState label={t('Loading identity providers…')} />
  if (isError || !data) return <ErrorState onRetry={() => void refetch()} />

  const providers = data.items ?? []

  const openCreate = () => {
    setEditingId(null)
    setDraft(emptyDraft)
    setInitialDraft(emptyDraft)
    setDialogOpen(true)
  }
  const openEdit = (provider: IdentityProviderView) => {
    const nextDraft = draftFrom(provider)
    setEditingId(provider.id)
    setDraft(nextDraft)
    setInitialDraft(nextDraft)
    setDialogOpen(true)
  }
  const save = async () => {
    if (editingId) {
      const current = providers.find((provider) => provider.id === editingId)
      if (!current) return
      await updateMutation.mutateAsync({
        id: editingId,
        ...updatePayload(
          current,
          {
            displayName: draft.displayName,
            kind: draft.kind,
            clientId: draft.clientId,
            authority: draft.authority,
            scopes: draft.scopes,
            enabled: draft.enabled,
            tenantRestriction: draft.tenantRestriction,
            subjectClaim: draft.subjectClaim,
            emailClaim: draft.emailClaim,
            displayNameClaim: draft.displayNameClaim,
          },
          draft.clientSecret || null,
        ),
      })
    } else {
      await createMutation.mutateAsync({
        id: draft.id,
        displayName: draft.displayName,
        kind: draft.kind,
        clientId: draft.clientId,
        clientSecret: draft.clientSecret || null,
        authority: draft.authority || null,
        scopes: draft.scopes || null,
        enabled: draft.enabled,
        sortOrder: providers.length,
        tenantRestriction: draft.tenantRestriction || null,
        subjectClaim: draft.subjectClaim || null,
        emailClaim: draft.emailClaim || null,
        displayNameClaim: draft.displayNameClaim || null,
      })
    }
    setDialogOpen(false)
    showSnackbar(t('Identity provider saved.'))
  }
  const move = async (provider: IdentityProviderView, offset: number) => {
    const index = providers.findIndex((item) => item.id === provider.id)
    const target = index + offset
    if (index < 0 || target < 0 || target >= providers.length) return
    const ids = providers.map((item) => item.id)
    ;[ids[index], ids[target]] = [ids[target], ids[index]]
    await reorderMutation.mutateAsync({ providerIds: ids })
  }
  const test = async (provider: IdentityProviderView) => {
    const result = await testMutation.mutateAsync({ id: provider.id })
    showSnackbar(result.message, result.reachable ? 'success' : 'error')
  }

  const columns: GridColDef<IdentityProviderView>[] = [
    { field: 'displayName', headerName: 'Display name', flex: 1.2, minWidth: 150 },
    { field: 'id', headerName: 'Provider ID', flex: 1, minWidth: 130 },
    { field: 'kind', headerName: 'Kind', width: 110 },
    { field: 'clientId', headerName: 'Client ID', flex: 1, minWidth: 140 },
    {
      field: 'enabled',
      headerName: 'Enabled',
      width: 100,
      valueGetter: (_value, row) => (row.enabled ? t('Enabled') : t('Disabled')),
    },
    {
      field: 'secretConfigured',
      headerName: 'Client secret',
      width: 130,
      valueGetter: (_value, row) => (row.secretConfigured ? t('Configured') : t('Not set')),
    },
    {
      field: 'actions',
      headerName: 'Actions',
      width: 360,
      sortable: false,
      renderCell: ({ row }) => (
        <Stack direction="row" spacing={0.5}>
          <AppButton size="small" variant="text" onClick={() => openEdit(row)}>
            {t('Edit')}
          </AppButton>
          <AppButton size="small" variant="text" onClick={() => test(row)}>
            {t('Test')}
          </AppButton>
          <AppButton
            size="small"
            variant="text"
            disabled={!row.enabled}
            onClick={() =>
              updateMutation.mutateAsync({
                id: row.id,
                ...updatePayload(row, { enabled: false }),
              })
            }
          >
            {t('Disable')}
          </AppButton>
          <AppButton
            size="small"
            variant="text"
            disabled={row.enabled}
            onClick={() =>
              updateMutation.mutateAsync({
                id: row.id,
                ...updatePayload(row, { enabled: true }),
              })
            }
          >
            {t('Enable')}
          </AppButton>
          <AppButton size="small" variant="text" onClick={() => move(row, -1)}>
            {t('Up')}
          </AppButton>
          <AppButton size="small" variant="text" onClick={() => move(row, 1)}>
            {t('Down')}
          </AppButton>
        </Stack>
      ),
    },
  ]

  return (
    <Panel
      title={t('Authentication providers')}
      actions={
        <AppButton variant="contained" onClick={openCreate}>
          {t('Add provider')}
        </AppButton>
      }
      bodySx={{ p: 0 }}
    >
      <Stack spacing={2} sx={{ p: 2.5 }}>
        <Typography variant="body2" color="text.secondary">
          {t(
            'Manage OIDC, Feishu, and DingTalk sign-in providers. Client secrets are encrypted, write-only, and never returned to the browser.',
          )}
        </Typography>
        {providers.length === 0 ? (
          <EmptyState title={t('No identity providers configured')} detail={t('Add a provider to enable external sign-in.')} />
        ) : (
          <Box>
            <AppDataGrid
              rows={providers}
              columns={columns}
              getRowId={(row) => row.id}
              disableRowSelectionOnClick
              autoHeight
            />
          </Box>
        )}
      </Stack>
      <AppDialog
        open={dialogOpen && !closeGuard.discardOpen}
        onClose={closeGuard.requestClose}
        dismissDisabled={saving}
        title={editingId ? 'Edit identity provider' : 'Add identity provider'}
        description="Only the platform administrator can configure identity providers. Secrets are write-only."
        actions={
          <>
            <AppButton variant="outlined" onClick={closeGuard.requestClose} disabled={saving}>
              {t('Cancel')}
            </AppButton>
            <AppButton variant="contained" loading={saving} onClick={() => save()}>
              {t('Save')}
            </AppButton>
          </>
        }
      >
        <Stack spacing={2} sx={{ pt: 1 }}>
          <AppTextField
            label="Provider ID"
            value={draft.id}
            disabled={Boolean(editingId)}
            onChange={(event) => setDraft({ ...draft, id: event.target.value })}
            helperText="Lowercase letters, digits, and hyphens; used as the stable provider identifier."
          />
          <AppTextField
            label="Display name"
            value={draft.displayName}
            onChange={(event) => setDraft({ ...draft, displayName: event.target.value })}
          />
          <AppSelect
            label="Kind"
            value={draft.kind}
            onChange={(event) => setDraft({ ...draft, kind: event.target.value })}
            options={[
              { value: 'Oidc', label: 'OIDC / Enterprise SSO' },
              { value: 'Feishu', label: 'Feishu' },
              { value: 'DingTalk', label: 'DingTalk' },
            ]}
          />
          <AppTextField
            label="Client ID"
            value={draft.clientId}
            onChange={(event) => setDraft({ ...draft, clientId: event.target.value })}
          />
          <AppTextField
            label="Client secret"
            type="password"
            value={draft.clientSecret}
            onChange={(event) => setDraft({ ...draft, clientSecret: event.target.value })}
            helperText={editingId ? 'Leave blank to keep the existing secret.' : 'Required for Feishu and DingTalk.'}
          />
          {draft.kind === 'Oidc' ? (
            <AppTextField
              label="Authority"
              value={draft.authority}
              onChange={(event) => setDraft({ ...draft, authority: event.target.value })}
              helperText="HTTPS OIDC issuer used for discovery."
            />
          ) : null}
          <AppTextField
            label="Scopes"
            value={draft.scopes}
            onChange={(event) => setDraft({ ...draft, scopes: event.target.value })}
            helperText="External identity provider scopes, separate from Anex authorization scopes."
          />
          <AppTextField
            label="Tenant or enterprise restriction"
            value={draft.tenantRestriction}
            onChange={(event) => setDraft({ ...draft, tenantRestriction: event.target.value })}
            helperText="Optional. Reject logins from other tenants or enterprises."
          />
          {draft.kind === 'Oidc' ? (
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
              <AppTextField
                label="Subject claim"
                value={draft.subjectClaim}
                onChange={(event) => setDraft({ ...draft, subjectClaim: event.target.value })}
                helperText="Defaults to sub."
              />
              <AppTextField
                label="Email claim"
                value={draft.emailClaim}
                onChange={(event) => setDraft({ ...draft, emailClaim: event.target.value })}
                helperText="Defaults to email."
              />
              <AppTextField
                label="Display name claim"
                value={draft.displayNameClaim}
                onChange={(event) => setDraft({ ...draft, displayNameClaim: event.target.value })}
                helperText="Defaults to name."
              />
            </Stack>
          ) : null}
          <AppSwitch
            label="Enabled"
            checked={draft.enabled}
            onChange={(checked) => setDraft({ ...draft, enabled: checked })}
          />
        </Stack>
      </AppDialog>
      <ConfirmDialog
        open={closeGuard.discardOpen}
        onClose={closeGuard.keepEditing}
        title={t('Discard unsaved changes?')}
        description={t('Your identity provider changes and any entered client secret will be lost. This cannot be undone.')}
        cancelLabel={t('Keep editing')}
        confirmLabel={t('Discard changes')}
        tone="error"
        onConfirm={closeGuard.discardChanges}
      />
    </Panel>
  )
}

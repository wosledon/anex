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
// Modified for buyer acceptance and live journey hardening (2026-12-22).
// Modified for the responsive dialog system (2026-12-23).
// Modified to configure personal supplier model prices and cached input prices (2026-12-25).
// Modified to confirm before discarding unsaved supplier details or credentials (2026-12-29).
// Modified to hide the editor beneath discard confirmations (2026-12-29).
// Modified to space supplier labels and align supplier headings (2026-12-30).
// Modified to preserve supplier settings, show route impact and recover from failed actions (2026-12-31).
// Modified to protect dependency checks and the entire status-change preflight (2026-12-31).

import { useMemo, useRef, useState } from 'react'
import { Link } from 'react-router-dom'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import Alert from '@mui/material/Alert'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppButton } from '../../components/ui/AppButton'
import { StatusChip } from '../../components/ui/StatusChip'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { DetailField } from '../../shared/components/DetailField'
import { ConfirmDialog } from '../../shared/components/ConfirmDialog'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { personalSupplierSchema, type PersonalSupplierFormValues } from '../../shared/forms/schemas'
import { personalSupplierRequest } from '../../shared/api/payloads'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import { useI18n } from '../../shared/i18n'
import type { PersonalRouteView, PersonalSupplierView, QueryPage } from '../../shared/api/view-models'
import { PersonalSupplierEditor } from '../PersonalSupplierEditor'
import { SupplierConnectionTest } from '../SupplierConnectionTest'
import { affectedSupplierRoutes, personalSupplierValues, supplierProtocolLabels } from '../personal-supplier'
import { usePersonalSupplierConfiguration, usePersonalSuppliers } from '../use-personal-suppliers'

type SupplierUpdate = ReturnType<typeof personalSupplierRequest> & { id: string }

export function SuppliersPage() {
  const { t } = useI18n()
  const { showSnackbar } = useSnackbar()
  const [editor, setEditor] = useState<{ supplier?: PersonalSupplierView } | null>(null)
  const [testing, setTesting] = useState<PersonalSupplierView | null>(null)
  const [deleting, setDeleting] = useState<PersonalSupplierView | null>(null)
  const [statusChanging, setStatusChanging] = useState<PersonalSupplierView | null>(null)
  const [loadingId, setLoadingId] = useState<string>()
  const [checkingStatus, setCheckingStatus] = useState(false)
  const statusInFlight = useRef(false)
  const deletionInFlight = useRef(false)
  const [detailErrorId, setDetailErrorId] = useState<string>()
  const [saveError, setSaveError] = useState<string>()
  const { data, isLoading, isError, refetch } = usePersonalSuppliers()
  const routes = useApiQuery<QueryPage<PersonalRouteView>>(queryKeys.employee('routes'), '/api/v1/me/routes?pageSize=500')
  const loadConfiguration = usePersonalSupplierConfiguration()
  const invalidate = [queryKeys.employee('suppliers'), queryKeys.employee('routes')]
  const save = useApiMutation<ReturnType<typeof personalSupplierRequest>>({
    path: '/api/v1/me/suppliers', invalidate,
  })
  const update = useApiMutation<SupplierUpdate>({
    path: ({ id }) => `/api/v1/me/suppliers/${encodeURIComponent(id)}`, method: 'PUT', invalidate,
  })
  const remove = useApiMutation<{ id: string }>({
    path: ({ id }) => `/api/v1/me/suppliers/${encodeURIComponent(id)}`, method: 'DELETE', invalidate,
  })
  const saving = save.isPending || update.isPending
  const confirmingStatus = checkingStatus || saving
  const busy = confirmingStatus || remove.isPending || Boolean(loadingId)
  const canCheckRoutes = Boolean(routes.data) && !routes.isError
  const enterprise = data?.items.find((supplier) => supplier.kind === 'enterprise-default')
  const personal = data?.items.filter((supplier) => supplier.kind === 'personal') ?? []
  const routesBySupplier = useMemo(() => {
    const groups = new Map<string, PersonalRouteView[]>()
    for (const route of routes.data?.items ?? []) {
      for (const id of new Set([route.primarySupplierId, route.backupSupplierId])) {
        if (!id) continue
        const group = groups.get(id) ?? []
        group.push(route)
        groups.set(id, group)
      }
    }
    return groups
  }, [routes.data])
  const stopping = statusChanging?.status === 'active'
  const dependencyNames = statusChanging
    ? affectedSupplierRoutes(routes.data?.items ?? [], statusChanging.id).map((route) => route.name)
    : []
  const activeDependencies = dependencyNames.slice(0, 2).join(' · ') +
    (dependencyNames.length > 2 ? ` +${dependencyNames.length - 2}` : '')

  const changeStatus = async () => {
    if (!statusChanging || busy || !canCheckRoutes || !statusChanging.dataPolicyAccepted || statusInFlight.current) return
    statusInFlight.current = true
    setCheckingStatus(true)
    setSaveError(undefined)
    try {
      const current = await loadConfiguration(statusChanging.id)
      const values = { ...personalSupplierValues(current), enabled: statusChanging.status === 'stopped' }
      if (!personalSupplierSchema.safeParse(values).success) {
        setSaveError(t('Edit the supplier to fix missing or duplicate models before changing its status.'))
        return
      }
      await update.mutateAsync({ id: current.id, ...personalSupplierRequest(values, true) })
      setStatusChanging(null)
      showSnackbar(t(values.enabled ? 'Supplier enabled.' : 'Supplier stopped.'))
    } catch {
      setSaveError(t('Could not change the supplier status. Please try again.'))
    } finally {
      statusInFlight.current = false
      setCheckingStatus(false)
    }
  }

  const openEditor = async (supplier?: PersonalSupplierView) => {
    setSaveError(undefined)
    setDetailErrorId(undefined)
    if (!supplier) {
      setEditor({})
      return
    }
    if (busy || !canCheckRoutes) return
    setLoadingId(supplier.id)
    try {
      const current = await loadConfiguration(supplier.id)
      setEditor({ supplier: current })
    } catch {
      setDetailErrorId(supplier.id)
    } finally {
      setLoadingId(undefined)
    }
  }

  const saveSupplier = async (values: PersonalSupplierFormValues) => {
    const supplier = editor?.supplier
    if (supplier && !canCheckRoutes) {
      setSaveError(t('Could not check which personal routes use these suppliers.'))
      return
    }
    const body = personalSupplierRequest(values, Boolean(supplier))
    try {
      if (supplier) await update.mutateAsync({ ...body, id: supplier.id })
      else await save.mutateAsync(body)
      setEditor(null)
      showSnackbar(t(supplier ? 'Personal supplier updated.' : 'Personal supplier created.'))
    } catch {
      setSaveError(t('Could not save this supplier. Your changes have been kept.'))
    }
  }

  return (
    <>
      <PageHeader
        title={t('Supplier configuration')}
        description={t('Manage connections for your personal routes. Credentials are encrypted and write-only.')}
        actions={
          <AppButton variant="contained" disabled={busy} onClick={() => openEditor()}>
            {t('Add personal supplier')}
          </AppButton>
        }
      />
      {isLoading ? (
        <LoadingState />
      ) : isError || !data ? (
        <ErrorState onRetry={() => void refetch()} />
      ) : (
        <Stack spacing={2.5}>
          {enterprise ? (
            <Panel
              title={t('Enterprise default supplier')}
              description={t(
                'Company-provided logical dependency. It does not represent the hidden upstream of company models.',
              )}
              actions={<StatusChip label={t('company managed')} tone="info" variant="outlined" />}
            >
              <Stack spacing={1}>
                <Stack direction="row" spacing={1} alignItems="center" useFlexGap flexWrap="wrap">
                  <Typography variant="h4" component="h3" sx={{ overflowWrap: 'anywhere' }}>{enterprise.name}</Typography>
                  <StatusChip label={enterprise.health} />
                </Stack>
                <DetailField label="Available models:" color="text.secondary" sx={{ overflowWrap: 'anywhere' }}>
                  {enterprise.models.join(', ')}
                </DetailField>
                <Typography variant="body2" color="text.secondary">
                  {t('Endpoint and credentials are not exposed. This supplier cannot be deleted.')}
                </Typography>
              </Stack>
            </Panel>
          ) : null}
          <Panel
            title={t('Personal suppliers')}
            description={t(
              'Personal suppliers only affect your personal routes. They remain subject to organization egress, quota and security policy.',
            )}
          >
            {routes.isLoading ? <Typography role="status" variant="body2">{t('Checking route dependencies…')}</Typography> : null}
            {routes.isError ? (
              <Alert severity="warning" action={<AppButton size="small" color="inherit" onClick={() => void routes.refetch()}>{t('Try again')}</AppButton>}>
                {t('Could not check which personal routes use these suppliers.')}
              </Alert>
            ) : null}
            {personal.length === 0 ? (
              <Typography color="text.secondary">
                {t('No personal suppliers yet. Add one to use your own upstream in a personal route.')}
              </Typography>
            ) : (
              <Stack divider={<Box sx={{ borderBottom: 1, borderColor: 'divider' }} />}>
                {personal.map((supplier) => {
                  const dependencies = routesBySupplier.get(supplier.id) ?? []
                  const active = supplier.status === 'active'
                  const configured = supplier.credentialStatus === 'configured'
                  return (
                    <Stack key={supplier.id} component="article" aria-label={supplier.name} spacing={1.5} sx={{ py: 2.25 }}>
                      <Stack direction={{ xs: 'column', lg: 'row' }} spacing={2} justifyContent="space-between" alignItems={{ lg: 'center' }}>
                        <Box sx={{ minWidth: 0 }}>
                          <Stack direction="row" spacing={1} alignItems="center" useFlexGap flexWrap="wrap">
                            <Typography variant="h4" component="h3" sx={{ overflowWrap: 'anywhere' }}>{supplier.name}</Typography>
                            <StatusChip label={supplier.health} />
                            <StatusChip label={supplier.status} tone={active ? 'success' : 'default'} />
                          </Stack>
                          <Typography variant="body2" color="text.secondary" sx={{ overflowWrap: 'anywhere' }}>
                            {t(supplierProtocolLabels[supplier.protocol])} · {configured ? t('Credential configured') : t('Credential missing')}
                          </Typography>
                          <DetailField label="Models:" variant="caption" color="text.secondary" sx={{ overflowWrap: 'anywhere' }}>
                            {supplier.models.join(', ')}
                          </DetailField>
                        </Box>
                        <Box sx={{ display: 'grid', gridTemplateColumns: { xs: 'repeat(2, minmax(0, 1fr))', sm: 'repeat(4, auto)' }, gap: 0.5, flexShrink: 0 }}>
                          <AppButton size="small" disabled={busy || !configured} aria-label={t('Test {name}', { name: supplier.name })}
                            onClick={() => setTesting(supplier)}>{t('Test')}</AppButton>
                          <AppButton size="small" disabled={busy || !canCheckRoutes} loading={loadingId === supplier.id}
                            aria-label={t('Edit {name}', { name: supplier.name })} onClick={() => openEditor(supplier)}>{t('Edit')}</AppButton>
                          <AppButton size="small" color={active ? 'inherit' : 'primary'}
                            disabled={busy || !canCheckRoutes || !supplier.dataPolicyAccepted || (!active && !configured)}
                            aria-label={t(active ? 'Stop {name}' : 'Enable {name}', { name: supplier.name })}
                            onClick={() => { setSaveError(undefined); setStatusChanging(supplier) }}>
                            {active ? t('Stop') : t('Enable')}
                          </AppButton>
                          <AppButton size="small" color="error" disabled={busy || !canCheckRoutes || dependencies.length > 0}
                            aria-label={t('Delete {name}', { name: supplier.name })} onClick={() => setDeleting(supplier)}>{t('Delete')}</AppButton>
                        </Box>
                      </Stack>
                      {detailErrorId === supplier.id ? (
                        <Alert severity="error" action={
                          <AppButton color="inherit" size="small" disabled={busy} onClick={() => openEditor(supplier)}>{t('Try again')}</AppButton>
                        }>{t('Could not load the full supplier configuration. No changes were made.')}</Alert>
                      ) : null}
                      {!supplier.dataPolicyAccepted ? (
                        <Typography variant="body2" color="text.secondary">
                          {t('Edit this supplier to confirm its data policy and add a credential before enabling it.')}
                        </Typography>
                      ) : null}
                      {dependencies.length ? (
                        <Stack direction="row" spacing={1} alignItems="center" useFlexGap flexWrap="wrap">
                          <Typography variant="caption" color="text.secondary">
                            {dependencies.length === 1
                              ? t('Used by {name}. Remove this dependency before deleting the supplier.', { name: dependencies[0].name })
                              : t('Used by {count} personal routes. Remove these dependencies before deleting the supplier.', { count: dependencies.length })}
                          </Typography>
                          <AppButton component={Link} size="small" to={`/employee/routing?route=${encodeURIComponent(dependencies[0].id)}`}
                            aria-label={t('View route {name}', { name: dependencies[0].name })}>
                            {dependencies.length === 1 ? t('View route') : t('View first route')}
                          </AppButton>
                        </Stack>
                      ) : null}
                    </Stack>
                  )
                })}
              </Stack>
            )}
          </Panel>
          <Panel title={t('Credential and privacy rules')} bodySx={{ p: 2.5 }}>
            <Stack spacing={1}>
              <Typography variant="body2">
                {t('• Credentials can be replaced, stopped or deleted, but never read.')}
              </Typography>
              <Typography variant="body2">
                {t('• Remove the supplier from all personal routes before deleting it.')}
              </Typography>
              <Typography variant="body2">
                {t('• Account disablement immediately stops personal suppliers and routes.')}
              </Typography>
              <Typography variant="body2">
                {t('• Credential use, replacement and deletion are audited without plaintext values.')}
              </Typography>
            </Stack>
          </Panel>
        </Stack>
      )}
      {editor ? (
        <PersonalSupplierEditor
          supplier={editor.supplier}
          routes={routes.data?.items ?? []}
          saving={saving}
          saveDisabled={!canCheckRoutes}
          saveError={saveError}
          onSaveErrorReset={() => setSaveError(undefined)}
          onSave={saveSupplier}
          onClose={() => setEditor(null)}
        />
      ) : null}
      {testing ? <SupplierConnectionTest supplier={testing} onClose={() => setTesting(null)} /> : null}
      <ConfirmDialog
        open={Boolean(statusChanging)}
        onClose={() => { if (!confirmingStatus) setStatusChanging(null) }}
        title={t(stopping ? 'Stop personal supplier?' : 'Enable personal supplier?')}
        description={stopping
          ? activeDependencies
            ? t('Stopping {name} will also stop: {routes}. Re-enabling the supplier will not restart these routes.', {
                name: statusChanging?.name ?? '', routes: activeDependencies,
              })
            : t('Stop {name}? You can enable it again later.', { name: statusChanging?.name ?? '' })
          : t('Enable {name}? Routes that already stopped will stay stopped.', { name: statusChanging?.name ?? '' })}
        confirmLabel={t(stopping ? 'Stop supplier' : 'Enable supplier')}
        loading={confirmingStatus}
        error={saveError}
        onConfirm={changeStatus}
      />
      <ConfirmDialog
        open={Boolean(deleting)}
        onClose={() => { if (!remove.isPending) setDeleting(null) }}
        title={t('Delete personal supplier?')}
        description={t('Delete {name} and its encrypted credential? This cannot be undone.', { name: deleting?.name ?? '' })}
        confirmLabel={t('Delete supplier')}
        tone="error"
        loading={remove.isPending}
        error={remove.isError ? t('Could not delete this supplier. Check its routes and try again.') : undefined}
        onConfirm={async () => {
          if (!deleting || !canCheckRoutes || deletionInFlight.current) return
          deletionInFlight.current = true
          try {
            await remove.mutateAsync({ id: deleting.id })
            showSnackbar(t('Personal supplier deleted.'))
            setDeleting(null)
          } catch {
            // Keep the confirmation open so the employee can retry or cancel.
          } finally {
            deletionInFlight.current = false
          }
        }}
      />
    </>
  )
}

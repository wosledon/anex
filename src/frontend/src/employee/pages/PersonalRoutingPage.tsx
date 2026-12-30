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
// Modified for the responsive dialog system (2026-12-23).
// Modified to confirm before discarding unsaved personal route edits (2026-12-29).
// Modified to hide the editor beneath discard confirmations (2026-12-29).
// Modified to make Re-layout reset the DAG view and improve mobile semantics (2026-12-30).
import { useI18n } from '../../shared/i18n'

import { useMemo, useState } from 'react'
import { useSearchParams } from 'react-router-dom'
import { useForm, Controller, useWatch } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppButton } from '../../components/ui/AppButton'
import { AppTextField } from '../../components/ui/AppTextField'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppSwitch } from '../../components/ui/AppSwitch'
import { AppDialog } from '../../components/ui/AppDialog'
import { StatusChip } from '../../components/ui/StatusChip'
import { LoadingState, ErrorState, EmptyState } from '../../components/ui/StatePanels'
import { RouteDag } from '../../shared/dag/RouteDag'
import { ConfirmDialog } from '../../shared/components/ConfirmDialog'
import { DetailField } from '../../shared/components/DetailField'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { personalRouteSchema, type PersonalRouteFormValues } from '../../shared/forms/schemas'
import { useDiscardChanges } from '../../shared/forms/useDiscardChanges'
import { personalRouteRequest } from '../../shared/api/payloads'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type {
  DagEdge,
  DagNode,
  EmployeeModelView,
  PersonalRouteView,
  PersonalSupplierView,
  QueryPage,
} from '../../shared/api/view-models'

const strategyLabels: Record<PersonalRouteView['strategy'], string> = {
  priority: 'Priority failover',
  'lowest-cost': 'Lowest cost',
  'lowest-latency': 'Lowest latency',
}

export function PersonalRoutingPage() {
  const { t } = useI18n()

  const [searchParams] = useSearchParams()
  const requestedModel = searchParams.get('model')
  const [selectedId, setSelectedId] = useState<string | null>(null)
  const [layoutReset, setLayoutReset] = useState(0)
  const [editing, setEditing] = useState<PersonalRouteView | null>(null)
  const [open, setOpen] = useState(false)
  const [deleteOpen, setDeleteOpen] = useState(false)
  const { showSnackbar } = useSnackbar()
  const routes = useApiQuery<QueryPage<PersonalRouteView>>(queryKeys.employee('routes'), '/api/v1/me/routes')
  const suppliers = useApiQuery<QueryPage<PersonalSupplierView>>(
    queryKeys.employee('suppliers'),
    '/api/v1/me/suppliers',
  )
  const models = useApiQuery<QueryPage<EmployeeModelView>>(queryKeys.employee('models'), '/api/v1/me/models')
  const save = useApiMutation<ReturnType<typeof personalRouteRequest> & { id?: string }>({
    path: '/api/v1/me/routes',
    method: 'POST',
    invalidate: [queryKeys.employee('routes')],
  })
  const update = useApiMutation<ReturnType<typeof personalRouteRequest> & { id?: string }>({
    path: (body) => `/api/v1/me/routes/${(body as { id?: string }).id}`,
    method: 'PUT',
    invalidate: [queryKeys.employee('routes')],
  })
  const remove = useApiMutation<{ id: string }>({
    path: (body) => `/api/v1/me/routes/${body.id}`,
    method: 'DELETE',
    invalidate: [queryKeys.employee('routes')],
  })
  const selected =
    routes.data?.items.find((route) => route.id === selectedId) ??
    routes.data?.items.find((route) => route.modelCode === requestedModel) ??
    routes.data?.items[0]
  const form = useForm<PersonalRouteFormValues>({
    resolver: zodResolver(personalRouteSchema),
    defaultValues: {
      name: '',
      modelCode: '',
      strategy: 'priority',
      primarySupplierId: 'ps-default',
      primaryModel: '',
      backupSupplierId: '',
      backupModel: '',
      enabled: true,
    },
  })
  const primarySupplierId = useWatch({ control: form.control, name: 'primarySupplierId' })
  const backupSupplierId = useWatch({ control: form.control, name: 'backupSupplierId' })
  const primarySupplier = suppliers.data?.items.find((supplier) => supplier.id === primarySupplierId)
  const backupSupplier = suppliers.data?.items.find((supplier) => supplier.id === backupSupplierId)
  const saving = save.isPending || update.isPending
  const closeGuard = useDiscardChanges(form.formState.isDirty, () => setOpen(false))

  const graph = useMemo<{ nodes: DagNode[]; edges: DagEdge[] }>(() => {
    if (!selected) return { nodes: [], edges: [] }
    const nodes: DagNode[] = [
      {
        id: `model-${selected.id}`,
        kind: 'model',
        label: selected.modelCode,
        subtitle: selected.name,
        status: selected.status === 'active' ? 'active' : 'unhealthy',
      },
      {
        id: `strategy-${selected.id}`,
        kind: 'strategy',
        label: strategyLabels[selected.strategy],
        subtitle: 'Personal policy',
        status: 'active',
      },
      {
        id: `primary-${selected.id}`,
        kind: 'supplier',
        label: selected.primarySupplier,
        subtitle: selected.primaryModel,
        status: 'healthy',
      },
    ]
    const edges: DagEdge[] = [
      { id: `e1-${selected.id}`, source: nodes[0].id, target: nodes[1].id },
      { id: `e2-${selected.id}`, source: nodes[1].id, target: nodes[2].id, priority: 1 },
    ]
    if (selected.backupSupplier) {
      nodes.push({
        id: `backup-${selected.id}`,
        kind: 'supplier',
        label: selected.backupSupplier,
        subtitle: selected.backupModel,
        status: 'healthy',
      })
      edges.push({ id: `e3-${selected.id}`, source: nodes[1].id, target: nodes[3].id, priority: 2, failover: true })
    }
    return { nodes, edges }
  }, [selected])

  const openCreate = () => {
    setEditing(null)
    form.reset({
      name: '',
      modelCode: '',
      strategy: 'priority',
      primarySupplierId: suppliers.data?.items[0]?.id ?? '',
      primaryModel: '',
      backupSupplierId: '',
      backupModel: '',
      enabled: true,
    })
    setOpen(true)
  }

  const openEdit = (route: PersonalRouteView) => {
    setEditing(route)
    form.reset({
      name: route.name,
      modelCode: route.modelCode,
      strategy: route.strategy,
      primarySupplierId: suppliers.data?.items.find((supplier) => supplier.name === route.primarySupplier)?.id ?? '',
      primaryModel: route.primaryModel,
      backupSupplierId: suppliers.data?.items.find((supplier) => supplier.name === route.backupSupplier)?.id ?? '',
      backupModel: route.backupModel,
      enabled: route.status === 'active',
    })
    setOpen(true)
  }

  if (routes.isLoading || suppliers.isLoading || models.isLoading)
    return <LoadingState label={t('Loading personal route topology…')} />
  if (routes.isError || suppliers.isError || models.isError)
    return (
      <ErrorState
        onRetry={() => {
          void routes.refetch()
          void suppliers.refetch()
          void models.refetch()
        }}
      />
    )

  return (
    <>
      <PageHeader
        title={t('Personal routes')}
        description={t(
          'Your topology is always model → strategy → supplier. Personal routes follow your account and remain subject to organization quota and security policy.',
        )}
        actions={
          <>
            <AppButton
              variant="outlined"
              onClick={() => {
                setLayoutReset((value) => value + 1)
                const next = routes.data?.items[0]
                if (next) setSelectedId(next.id)
                showSnackbar(t('Personal layout recalculated.'))
              }}
            >
              {t('Re-layout')}
            </AppButton>
            <AppButton variant="contained" onClick={openCreate}>
              {t('New personal route')}
            </AppButton>
          </>
        }
      />
      {routes.data?.items.length === 0 ? (
        <EmptyState
          title={t('Create your first personal route')}
          detail={t('Choose a company model, a routing strategy and one or two suppliers.')}
          action={
            <AppButton variant="contained" onClick={openCreate}>
              {t('Create route')}
            </AppButton>
          }
        />
      ) : (
        <RouteDag
          key={layoutReset}
          nodes={graph.nodes}
          edges={graph.edges}
          selectedId={selected ? `model-${selected.id}` : undefined}
          onSelect={(node) => {
            const route = routes.data?.items.find((item) => node.id.endsWith(item.id))
            if (route) setSelectedId(route.id)
          }}
          variant="employee"
          minHeight={570}
          ariaLabel="Personal route DAG"
          overlay={
            <Stack spacing={1.25} sx={{ maxWidth: 650 }}>
              <Box
                sx={{
                  display: 'grid',
                  gridTemplateColumns: { xs: 'repeat(3, 1fr)', md: 'repeat(3, 1fr)' },
                  bgcolor: 'background.paper',
                  border: 1,
                  borderColor: 'divider',
                  borderRadius: 1.5,
                  overflow: 'hidden',
                }}
              >
                {[
                  ['Routes', routes.data?.items.length ?? 0],
                  ['Enabled', routes.data?.items.filter((route) => route.status === 'active').length ?? 0],
                  ['Suppliers', suppliers.data?.items.filter((supplier) => supplier.status === 'active').length ?? 0],
                ].map(([label, value]) => (
                  <Box key={String(label)} sx={{ p: 1.25, borderRight: 1, borderColor: 'divider' }}>
                    <Typography variant="caption" color="text.secondary">
                      {label}
                    </Typography>
                    <Typography variant="h4" component="p">{value}</Typography>
                  </Box>
                ))}
              </Box>
              {selected ? (
                <Box
                  sx={{
                    bgcolor: 'background.paper',
                    border: 1,
                    borderColor: 'divider',
                    borderRadius: 1.5,
                    p: 1.5,
                    maxWidth: 560,
                  }}
                >
                  <Stack direction="row" justifyContent="space-between" alignItems="center">
                    <Typography variant="h4" component="h2">{selected.name}</Typography>
                    <StatusChip label={t(String(selected.status))} />
                  </Stack>
                  <Typography variant="body2" color="text.secondary">
                    {selected.model} · {strategyLabels[selected.strategy]}
                  </Typography>
                  <DetailField label="Primary:" variant="caption" color="text.secondary">
                    {selected.primarySupplier} / {selected.primaryModel}
                    {selected.backupSupplier
                      ? t(' · Backup: {supplier} / {model}', {
                          supplier: selected.backupSupplier,
                          model: selected.backupModel,
                        })
                      : ' · ' + t('No backup configured')}
                  </DetailField>
                  {selected.reason ? (
                    <Typography variant="caption" color="warning.main">
                      {t(String(selected.reason))}
                    </Typography>
                  ) : null}
                  <Stack direction="row" spacing={1} sx={{ mt: 1.25 }}>
                    <AppButton size="small" onClick={() => openEdit(selected)}>
                      {t('Edit')}
                    </AppButton>
                    <AppButton
                      size="small"
                      onClick={() =>
                        void update
                          .mutateAsync({
                            id: selected.id,
                            ...personalRouteRequest(
                              {
                                name: selected.name,
                                modelCode: selected.modelCode,
                                strategy: selected.strategy,
                                primarySupplierId:
                                  suppliers.data?.items.find((item) => item.name === selected.primarySupplier)?.id ??
                                  '',
                                primaryModel: selected.primaryModel,
                                backupSupplierId:
                                  suppliers.data?.items.find((item) => item.name === selected.backupSupplier)?.id ?? '',
                                backupModel: selected.backupModel,
                                enabled: selected.status !== 'active',
                              },
                              selected.modelCode,
                              true,
                            ),
                          })
                          .then(() =>
                            showSnackbar(t(selected.status === 'active' ? 'Route stopped.' : 'Route enabled.')),
                          )
                      }
                    >
                      {selected.status === 'active' ? t('Stop') : t('Enable')}
                    </AppButton>
                    <AppButton size="small" color="error" onClick={() => setDeleteOpen(true)}>
                      {t('Delete')}
                    </AppButton>
                  </Stack>
                </Box>
              ) : null}
            </Stack>
          }
        />
      )}
      <AppDialog
        open={open && !closeGuard.discardOpen}
        onClose={closeGuard.requestClose}
        dismissDisabled={saving}
        title={editing ? t('Edit personal route') : t('Create personal route')}
        description={t(
          'Complete route structure: model → model routing strategy → primary supplier → optional backup supplier.',
        )}
        size="lg"
        actions={
          <>
            <AppButton color="inherit" onClick={closeGuard.requestClose} disabled={saving}>
              {t('Cancel')}
            </AppButton>
            <AppButton
              variant="contained"
              loading={saving}
              onClick={form.handleSubmit(async (values) => {
                const model = models.data?.items.find((item) => item.code === values.modelCode)
                if (!model) {
                  showSnackbar(t('Choose an available model.'), 'error')
                  return
                }
                const body = { ...personalRouteRequest(values, model.id, Boolean(editing)), id: editing?.id }
                await (editing ? update.mutateAsync(body) : save.mutateAsync(body))
                showSnackbar(editing ? t('Personal route updated.') : t('Personal route created.'))
                setOpen(false)
              })}
            >
              {t('Save route')}
            </AppButton>
          </>
        }
      >
        <Stack component="form" spacing={2.5} sx={{ pt: 1 }}>
          <Stack direction={{ xs: 'column', md: 'row' }} spacing={2}>
            <Controller
              name="name"
              control={form.control}
              render={({ field, fieldState }) => (
                <AppTextField
                  {...field}
                  label={t('Route name')}
                  error={fieldState.invalid}
                  helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                />
              )}
            />
            <Controller
              name="modelCode"
              control={form.control}
              render={({ field, fieldState }) => (
                <AppSelect
                  {...field}
                  label={t('Model')}
                  error={fieldState.invalid}
                  helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                  options={models.data?.items.map((model) => ({ value: model.code, label: model.name })) ?? []}
                />
              )}
            />
          </Stack>
          <Controller
            name="strategy"
            control={form.control}
            render={({ field }) => (
              <AppSelect
                {...field}
                label={t('Model routing strategy')}
                options={[
                  { value: 'priority', label: t('Priority failover') },
                  { value: 'lowest-cost', label: t('Lowest cost') },
                  { value: 'lowest-latency', label: t('Lowest latency') },
                ]}
                helperText={t(
                  'Lowest cost applies only when prices are configured; otherwise priority routing is used.',
                )}
              />
            )}
          />
          <Stack direction={{ xs: 'column', md: 'row' }} spacing={2}>
            <Controller
              name="primarySupplierId"
              control={form.control}
              render={({ field, fieldState }) => (
                <AppSelect
                  {...field}
                  label={t('Primary supplier')}
                  error={fieldState.invalid}
                  helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                  options={
                    suppliers.data?.items
                      .filter((supplier) => supplier.status === 'active')
                      .map((supplier) => ({ value: supplier.id, label: supplier.name })) ?? []
                  }
                />
              )}
            />
            <Controller
              name="primaryModel"
              control={form.control}
              render={({ field, fieldState }) => (
                <AppSelect
                  {...field}
                  label={t('Primary upstream model')}
                  error={fieldState.invalid}
                  helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                  options={primarySupplier?.models.map((model) => ({ value: model, label: model })) ?? []}
                />
              )}
            />
          </Stack>
          <Stack direction={{ xs: 'column', md: 'row' }} spacing={2}>
            <Controller
              name="backupSupplierId"
              control={form.control}
              render={({ field, fieldState }) => (
                <AppSelect
                  {...field}
                  label={t('Backup supplier (optional)')}
                  error={fieldState.invalid}
                  helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                  options={[
                    { value: '', label: t('No backup') },
                    ...(suppliers.data?.items
                      .filter((supplier) => supplier.status === 'active')
                      .map((supplier) => ({ value: supplier.id, label: supplier.name })) ?? []),
                  ]}
                />
              )}
            />
            <Controller
              name="backupModel"
              control={form.control}
              render={({ field, fieldState }) => (
                <AppSelect
                  {...field}
                  label={t('Backup upstream model')}
                  error={fieldState.invalid}
                  helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                  options={backupSupplier?.models.map((model) => ({ value: model, label: model })) ?? []}
                />
              )}
            />
          </Stack>
          <Controller
            name="enabled"
            control={form.control}
            render={({ field }) => (
              <AppSwitch checked={field.value} onChange={field.onChange} label={t('Enable this route')} />
            )}
          />
        </Stack>
      </AppDialog>
      <ConfirmDialog
        open={closeGuard.discardOpen}
        onClose={closeGuard.keepEditing}
        title={t('Discard unsaved changes?')}
        description={t('Your personal route changes will be lost. This cannot be undone.')}
        cancelLabel={t('Keep editing')}
        confirmLabel={t('Discard changes')}
        tone="error"
        onConfirm={closeGuard.discardChanges}
      />
      <ConfirmDialog
        open={deleteOpen}
        onClose={() => setDeleteOpen(false)}
        title={t('Delete personal route?')}
        description={t('“{name}” will stop immediately. Company routes and supplier credentials are not changed.', {
          name: selected?.name ?? '',
        })}
        confirmLabel={t('Delete route')}
        tone="error"
        loading={remove.isPending}
        onConfirm={async () => {
          if (!selected) return
          await remove.mutateAsync({ id: selected.id })
          showSnackbar(t('Personal route deleted.'))
          setDeleteOpen(false)
          setSelectedId(routes.data?.items.find((route) => route.id !== selected.id)?.id ?? null)
        }}
      />
    </>
  )
}

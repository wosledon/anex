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
// Modified to support route selection, model prefill, and recoverable route changes (2026-12-31).
// Modified to share the personal supplier summary query (2026-12-31).

import { useMemo, useState } from 'react'
import { Link, Navigate, useLocation, useSearchParams } from 'react-router-dom'
import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppButton } from '../../components/ui/AppButton'
import { AppSelect } from '../../components/ui/AppSelect'
import { MetricRail } from '../../components/ui/MetricRail'
import { StatusChip } from '../../components/ui/StatusChip'
import { LoadingState, ErrorState, EmptyState } from '../../components/ui/StatePanels'
import { RouteDag } from '../../shared/dag/RouteDag'
import { ConfirmDialog } from '../../shared/components/ConfirmDialog'
import { DetailField } from '../../shared/components/DetailField'
import { Panel } from '../../shared/components/Panel'
import { ApiError } from '../../shared/api/client'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import type { PersonalRouteFormValues } from '../../shared/forms/schemas'
import { personalRouteRequest } from '../../shared/api/payloads'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import { useI18n } from '../../shared/i18n'
import type {
  DagEdge,
  DagNode,
  EmployeeModelView,
  PersonalRouteView,
  PersonalSupplierView,
  QueryPage,
} from '../../shared/api/view-models'
import { PersonalRouteEditor } from '../PersonalRouteEditor'
import { usePersonalSuppliers } from '../use-personal-suppliers'
import { availableRouteSuppliers, existingRouteValues, routeModel, strategyLabels } from '../personal-route'

type EditorState = { route?: PersonalRouteView; initialModel?: EmployeeModelView }
type RouteChange = ReturnType<typeof personalRouteRequest> & { id: string }

export function PersonalRoutingPage() {
  const { t } = useI18n()
  const routes = useApiQuery<QueryPage<PersonalRouteView>>(queryKeys.employee('routes'), '/api/v1/me/routes?pageSize=500')
  const suppliers = usePersonalSuppliers()
  const models = useApiQuery<QueryPage<EmployeeModelView>>(queryKeys.employee('models'), '/api/v1/me/models')

  if (!routes.data || !suppliers.data || !models.data) {
    if (routes.isError || suppliers.isError || models.isError) {
      return (
        <ErrorState
          onRetry={() => {
            void routes.refetch()
            void suppliers.refetch()
            void models.refetch()
          }}
        />
      )
    }
    return <LoadingState label={t('Loading personal route topology…')} />
  }

  return (
    <PersonalRouteWorkspace
      routes={routes.data.items}
      total={routes.data.total ?? routes.data.items.length}
      models={models.data.items.filter((model) => model.status === 'active')}
      suppliers={suppliers.data.items}
    />
  )
}

function PersonalRouteWorkspace({ routes, total, models, suppliers: allSuppliers }: {
  routes: PersonalRouteView[]
  total: number
  models: EmployeeModelView[]
  suppliers: PersonalSupplierView[]
}) {
  const { t } = useI18n()
  const [params, setParams] = useSearchParams()
  const { state } = useLocation()
  const requestedRoute = params.get('route')
  const requestedModel = params.get('model')
  const model = models.find((item) => item.id === requestedModel) ?? models.find((item) => item.code === requestedModel)
  const matchingRoute = requestedModel
    ? routes.find((route) => route.modelId === requestedModel) ??
      routes.find((route) => route.modelId === route.modelCode && route.modelCode === requestedModel)
    : undefined
  const selected = requestedRoute ? routes.find((route) => route.id === requestedRoute) ?? routes[0] : matchingRoute ?? routes[0]
  const suppliers = useMemo(() => availableRouteSuppliers(allSuppliers), [allSuppliers])
  const selectedModel = useMemo(() => routeModel(selected, models, suppliers), [selected, models, suppliers])
  const [layoutReset, setLayoutReset] = useState(0)
  const [selectedNode, setSelectedNode] = useState<string>()
  const [editor, setEditor] = useState<EditorState | null>(() =>
    model && !matchingRoute ? { initialModel: model } : null,
  )
  const [saveError, setSaveError] = useState<string>()
  const [actionError, setActionError] = useState<string>()
  const [deleteTarget, setDeleteTarget] = useState<PersonalRouteView | null>(null)
  const { showSnackbar } = useSnackbar()
  const save = useApiMutation<ReturnType<typeof personalRouteRequest>, { id: string }>({
    path: '/api/v1/me/routes',
    method: 'POST',
    invalidate: [queryKeys.employee('routes')],
  })
  const update = useApiMutation<RouteChange, { id: string }>({
    path: (body) => `/api/v1/me/routes/${encodeURIComponent(body.id)}`,
    method: 'PUT',
    invalidate: [queryKeys.employee('routes')],
  })
  const remove = useApiMutation<{ id: string }>({
    path: (body) => `/api/v1/me/routes/${encodeURIComponent(body.id)}`,
    method: 'DELETE',
    invalidate: [queryKeys.employee('routes')],
  })
  const saving = save.isPending || update.isPending
  const busy = saving || remove.isPending
  const canCreate = models.length > 0 && suppliers.length > 0
  const compatibleSuppliers = useMemo(() => availableRouteSuppliers(suppliers, selectedModel), [suppliers, selectedModel])
  const canEnable = Boolean(selectedModel) && compatibleSuppliers.some((supplier) =>
    supplier.id === selected?.primarySupplierId && supplier.models.includes(selected.primaryModel),
  ) && (!selected?.backupSupplierId || compatibleSuppliers.some((supplier) =>
    supplier.id === selected.backupSupplierId && supplier.models.includes(selected.backupModel),
  ))

  const graph = useMemo<{ nodes: DagNode[]; edges: DagEdge[] }>(() => {
    if (!selected) return { nodes: [], edges: [] }
    const nodes: DagNode[] = [
      {
        id: `model-${selected.id}`,
        kind: 'model',
        label: selected.modelCode,
        subtitle: selected.name,
        status: selected.status === 'active' ? 'active' : selected.reason?.startsWith('referenced-') ? 'unhealthy' : undefined,
      },
      {
        id: `strategy-${selected.id}`,
        kind: 'strategy',
        label: t(strategyLabels[selected.strategy]),
        subtitle: t('Personal policy'),
        status: selected.status === 'active' ? 'active' : undefined,
      },
      {
        id: `primary-${selected.id}`,
        kind: 'supplier',
        label: selected.primarySupplier,
        subtitle: selected.primaryModel || t('Unavailable'),
        status: compatibleSuppliers.find((supplier) => supplier.id === selected.primarySupplierId)?.health ?? 'unhealthy',
      },
    ]
    const edges: DagEdge[] = [
      { id: `e1-${selected.id}`, source: nodes[0].id, target: nodes[1].id },
      { id: `e2-${selected.id}`, source: nodes[1].id, target: nodes[2].id, priority: 1 },
    ]
    if (selected.backupSupplierId || selected.backupSupplier) {
      nodes.push({
        id: `backup-${selected.id}`,
        kind: 'supplier',
        label: selected.backupSupplier || t('Backup supplier'),
        subtitle: selected.backupModel || t('Unavailable'),
        status: compatibleSuppliers.find((supplier) => supplier.id === selected.backupSupplierId)?.health ?? 'unhealthy',
      })
      edges.push({ id: `e3-${selected.id}`, source: nodes[1].id, target: nodes[3].id, priority: 2, failover: true })
    }
    return { nodes, edges }
  }, [selected, compatibleSuppliers, t])

  const selectRoute = (id?: string) => {
    const next = new URLSearchParams(params)
    next.delete('model')
    if (id) next.set('route', id)
    else next.delete('route')
    setParams(next, { replace: true, state })
    setSelectedNode(undefined)
    setActionError(undefined)
  }

  const openEditor = (route?: PersonalRouteView) => {
    setSaveError(undefined)
    setEditor({ route, initialModel: model ?? selectedModel })
  }

  const closeEditor = (savedId?: string) => {
    setEditor(null)
    setSaveError(undefined)
    if (savedId || params.has('model')) selectRoute(savedId ?? selected?.id)
  }

  const saveRoute = async (values: PersonalRouteFormValues) => {
    if (!editor || saving) return
    const editing = editor.route
    setSaveError(undefined)
    try {
      const result = editing
        ? await update.mutateAsync({ ...personalRouteRequest(values, true), id: editing.id })
        : await save.mutateAsync(personalRouteRequest(values))
      showSnackbar(t(editing ? 'Personal route updated.' : 'Personal route created.'))
      closeEditor(result.id)
    } catch (error) {
      setSaveError(error instanceof ApiError ? error.message : t('Could not save this route. Your changes have been kept.'))
    }
  }

  const changeStatus = async () => {
    if (!selected || busy) return
    const stopping = selected.status === 'active'
    setActionError(undefined)
    try {
      await update.mutateAsync({ ...personalRouteRequest(existingRouteValues(selected, !stopping), true), id: selected.id })
      showSnackbar(t(stopping ? 'Route stopped.' : 'Route enabled.'))
    } catch (error) {
      setActionError(error instanceof ApiError ? error.message : t('Could not change the route status. Please try again.'))
    }
  }

  const deleteRoute = async () => {
    if (!deleteTarget || busy) return
    const index = routes.findIndex((route) => route.id === deleteTarget.id)
    if (index < 0) {
      setDeleteTarget(null)
      return
    }
    try {
      await remove.mutateAsync({ id: deleteTarget.id })
      showSnackbar(t('Personal route deleted.'))
      setDeleteTarget(null)
      selectRoute((routes[index + 1] ?? routes[index - 1])?.id)
    } catch (error) {
      showSnackbar(error instanceof ApiError ? error.message : t('Could not delete this route. Please try again.'), 'error')
    }
  }

  if (!requestedRoute && requestedModel && matchingRoute) {
    const next = new URLSearchParams(params)
    next.delete('model')
    next.set('route', matchingRoute.id)
    return <Navigate to={{ search: next.toString() }} replace state={state} />
  }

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
              disabled={busy || !selected}
              onClick={() => {
                setLayoutReset((value) => value + 1)
                selectRoute(routes[0]?.id)
                showSnackbar(t('Personal layout recalculated.'))
              }}
            >
              {t('Re-layout')}
            </AppButton>
            <AppButton variant="contained" disabled={busy || !canCreate} onClick={() => openEditor()}>
              {t('New personal route')}
            </AppButton>
          </>
        }
      />
      <MetricRail
        dense
        sx={{ mb: 3 }}
        metrics={[
          { label: 'Personal routes', value: total, detail: total > routes.length ? t('Showing the first {count} routes.', { count: routes.length }) : undefined },
          { label: 'Enabled', value: routes.filter((route) => route.status === 'active').length, tone: 'positive' },
          { label: 'Suppliers', value: suppliers.length, detail: t('Available for personal routes') },
        ]}
      />
      {!canCreate ? (
        <Alert
          severity="info"
          sx={{ mb: 2.5 }}
          action={
            <AppButton component={Link} to={models.length ? '/employee/suppliers' : '/employee/models'} color="inherit" size="small">
              {models.length ? t('Manage suppliers') : t('Model center')}
            </AppButton>
          }
        >
          {models.length ? t('Enable a supplier with at least one model and an accepted data policy before creating a route.') : t('No company models are available for personal routes.')}
        </Alert>
      ) : null}
      {selected ? (
        <Panel bodySx={{ p: { xs: 2, md: 2.5 } }}>
          <Stack spacing={2.5}>
            <AppSelect
              label={t('Select personal route')}
              size="small"
              value={selected.id}
              disabled={busy}
              onChange={(event) => selectRoute(event.target.value)}
              options={routes.map((route) => ({
                value: route.id,
                label: <span>{route.name} · {route.modelCode} · {route.status === 'active' ? t('Active') : t('Stopped')}</span>,
              }))}
            />
            <Stack direction={{ xs: 'column', md: 'row' }} spacing={2} justifyContent="space-between">
              <Box sx={{ minWidth: 0, overflowWrap: 'anywhere' }}>
                <Stack direction="row" spacing={1.5} alignItems="center" useFlexGap flexWrap="wrap">
                  <Typography variant="h3" component="h2">{selected.name}</Typography>
                  <StatusChip label={selected.status} />
                </Stack>
                <Typography variant="body2" color="text.secondary" sx={{ mt: 0.75 }}>
                  {selectedModel?.name ?? selected.model} · {selected.modelCode} · {t(strategyLabels[selected.strategy])}
                </Typography>
                <Stack direction={{ xs: 'column', sm: 'row' }} useFlexGap spacing={{ xs: 0.5, sm: 3 }} sx={{ mt: 1.5 }}>
                  <DetailField label="Primary:">
                    {selected.primarySupplier} / {selected.primaryModel || t('Unavailable')}
                  </DetailField>
                  <DetailField label="Backup:">
                    {selected.backupSupplierId || selected.backupSupplier
                      ? `${selected.backupSupplier || t('Backup supplier')} / ${selected.backupModel || t('Unavailable')}`
                      : t('No backup configured')}
                  </DetailField>
                </Stack>
              </Box>
              <Stack direction="row" spacing={1} useFlexGap flexWrap="wrap" alignItems="flex-start" sx={{ flexShrink: 0 }}>
                <AppButton size="small" variant="outlined" disabled={busy || !canCreate} onClick={() => openEditor(selected)}>
                  {t('Edit')}
                </AppButton>
                <AppButton
                  size="small"
                  variant="outlined"
                  disabled={busy || (!canEnable && selected.status !== 'active')}
                  loading={update.isPending && !editor}
                  onClick={changeStatus}
                >
                  {selected.status === 'active' ? t('Stop') : t('Enable')}
                </AppButton>
                <AppButton size="small" color="error" disabled={busy} onClick={() => setDeleteTarget(selected)}>
                  {t('Delete')}
                </AppButton>
              </Stack>
            </Stack>
            {actionError ? <Alert severity="error" onClose={() => setActionError(undefined)}>{actionError}</Alert> : null}
            {!canEnable ? (
              <Alert severity="warning">{t('This route has an unavailable model or supplier. Edit the route to choose available options before enabling it.')}</Alert>
            ) : selected.reason && selected.reason !== 'disabled-by-employee' ? (
              <Alert severity="warning">{t(selected.reason)}</Alert>
            ) : null}
            <RouteDag
              key={`${selected.id}:${layoutReset}`}
              nodes={graph.nodes}
              edges={graph.edges}
              selectedId={selectedNode ?? `model-${selected.id}`}
              onSelect={(node) => setSelectedNode(node.id)}
              variant="employee"
              minHeight={200}
              ariaLabel="Personal route DAG"
            />
          </Stack>
        </Panel>
      ) : (
        <EmptyState
          title={t('Create your first personal route')}
          detail={t('Choose a company model, a routing strategy and one or two suppliers.')}
          action={canCreate ? (
            <AppButton variant="contained" onClick={() => openEditor()}>
              {t('Create route')}
            </AppButton>
          ) : undefined}
        />
      )}
      {editor ? (
        <PersonalRouteEditor
          route={editor.route}
          initialModel={editor.initialModel}
          models={models}
          suppliers={suppliers}
          saving={saving}
          saveError={saveError}
          onSaveErrorReset={() => setSaveError(undefined)}
          onSave={saveRoute}
          onClose={() => closeEditor()}
        />
      ) : null}
      <ConfirmDialog
        open={Boolean(deleteTarget)}
        onClose={() => setDeleteTarget(null)}
        title={t('Delete personal route?')}
        description={t('“{name}” will stop immediately. Company routes and supplier credentials are not changed.', {
          name: deleteTarget?.name ?? '',
        })}
        confirmLabel={t('Delete route')}
        tone="error"
        loading={remove.isPending}
        onConfirm={deleteRoute}
      />
    </>
  )
}

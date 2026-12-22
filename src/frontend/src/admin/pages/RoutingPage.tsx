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
import { useI18n } from '../../shared/i18n'

import { useMemo, useState } from 'react'
import { useSearchParams } from 'react-router-dom'
import { useForm, Controller, useWatch } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import Divider from '@mui/material/Divider'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppButton } from '../../components/ui/AppButton'
import { AppTextField } from '../../components/ui/AppTextField'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppSwitch } from '../../components/ui/AppSwitch'
import { AppDialog } from '../../components/ui/AppDialog'
import { StatusChip } from '../../components/ui/StatusChip'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { RouteDag } from '../../shared/dag/RouteDag'
import { validateDag } from '../../shared/dag/layout'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { simulateRouteSchema, type SimulateRouteFormValues } from '../../shared/forms/schemas'
import { ConfirmDialog } from '../../shared/components/ConfirmDialog'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import { useAuth } from '../../shared/auth'
import { can } from '../../shared/permissions'
import type { DagNode, ModelView, OrganizationView, QueryPage, RouteGraphView, SupplierView } from '../../shared/api/view-models'
import { routeDefinitionRequest, routePublishRequest, routeSimulationRequest } from '../../shared/api/payloads'
type SavedRoute = { id: string; version: number; status: string }
type RouteValidationResult = { valid: boolean; issues: Array<{ message: string }> }

type NodeFormValues = {
  kind: DagNode['kind']
  label: string
  subtitle: string
  modelId: string
  supplierId: string
  strategy: string
}

const emptyNode: NodeFormValues = {
  kind: 'model',
  label: '',
  subtitle: '',
  modelId: '',
  supplierId: '',
  strategy: 'priority',
}

const emptyReliability: RouteGraphView['reliability'] = {
  retries: 0,
  connectionTimeout: 8,
  firstTokenTimeout: 20,
  circuitBreaker: 5,
  circuitBreakerMinimumSamples: 20,
  idleTimeout: 30,
  totalTimeout: 120,
  healthCheckInterval: 30,
  removeUnhealthyUpstreams: true,
  maxConcurrentRequests: 100,
  queueCapacity: 100,
  degradation: 'backup → cache → explicit error',
  degradationOrder: ['backup', 'cache', 'explicit error'],
}

export function RoutingPage() {
  const { t } = useI18n()
  const { user } = useAuth()
  const canManage = can(user, 'routing:manage')

  const [nodes, setNodes] = useState<DagNode[]>([])
  const [edges, setEdges] = useState<RouteGraphView['edges']>([])
  const [selected, setSelected] = useState<DagNode | null>(null)
  const [addOpen, setAddOpen] = useState(false)
  const [editOpen, setEditOpen] = useState(false)
  const [simulateOpen, setSimulateOpen] = useState(false)
  const [publishOpen, setPublishOpen] = useState(false)
  const [searchParams, setSearchParams] = useSearchParams()
  const selectedRouteId = searchParams.get('routeId') ?? ''
  const [simulation, setSimulation] = useState<{ path: string[]; final: string; reason: string } | null>(null)
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<RouteGraphView>(
    queryKeys.admin('routing', selectedRouteId || 'all'),
    selectedRouteId ? `/api/v1/admin/routing?routeId=${encodeURIComponent(selectedRouteId)}` : '/api/v1/admin/routing',
  )
  const organizations = useApiQuery<QueryPage<OrganizationView>>(
    queryKeys.admin('organizations'),
    '/api/v1/admin/organizations',
  )
  const catalogModels = useApiQuery<QueryPage<ModelView>>(queryKeys.admin('models'), '/api/v1/admin/models')
  const catalogSuppliers = useApiQuery<QueryPage<SupplierView>>(queryKeys.admin('suppliers'), '/api/v1/admin/suppliers')
  const save = useApiMutation<ReturnType<typeof routeDefinitionRequest>, SavedRoute>({
    path: '/api/v1/admin/routing',
    method: 'POST',
    invalidate: [['anex', 'admin', 'routing']],
  })
  const validate = useApiMutation<{ id: string }, RouteValidationResult>({
    path: (body) => `/api/v1/admin/routing/${body.id}/validate`,
    method: 'POST',
  })
  const publish = useApiMutation<ReturnType<typeof routePublishRequest> & { id: string }>({
    path: (body) => `/api/v1/admin/routing/${body.id}/publish`,
    method: 'POST',
    invalidate: [['anex', 'admin', 'routing']],
  })
  const simulate = useApiMutation<
    ReturnType<typeof routeSimulationRequest>,
    { pathNodeIds: string[]; finalModelId?: string | null; finalSupplierId?: string | null; explanation: string }
  >({ path: '/api/v1/admin/routing/simulate', method: 'POST' })
  const simulator = useForm<SimulateRouteFormValues>({
    resolver: zodResolver(simulateRouteSchema),
    defaultValues: { model: 'aurora-4.1', organization: 'Platform Engineering', tags: 'core,region:cn-east' },
  })
  const nodeForm = useForm<NodeFormValues>({ defaultValues: emptyNode })
  const editForm = useForm<NodeFormValues>({ defaultValues: emptyNode })
  const reliabilityForm = useForm<RouteGraphView['reliability']>({ defaultValues: emptyReliability, values: data?.reliability })
  const nodeKind = useWatch({ control: nodeForm.control, name: 'kind' })
  const nodeSupplierId = useWatch({ control: nodeForm.control, name: 'supplierId' })
  const circuitBreaker = useWatch({ control: reliabilityForm.control, name: 'circuitBreaker' })
  const degradation = useWatch({ control: reliabilityForm.control, name: 'degradation' })
  const issues = useMemo(
    () => validateDag(nodes.length ? nodes : (data?.nodes ?? []), edges.length ? edges : (data?.edges ?? [])),
    [nodes, edges, data],
  )

  const activeNodes = nodes.length ? nodes : (data?.nodes ?? [])
  const activeEdges = edges.length ? edges : (data?.edges ?? [])
  const hasDraftChanges = nodes.length > 0 || edges.length > 0 || reliabilityForm.formState.isDirty
  const nodeModels = (supplierId?: string) =>
    (catalogModels.data?.items ?? []).filter((model) => !supplierId || model.supplierId === supplierId)

  const addNode = (values: NodeFormValues) => {
    const id = `${values.kind}-${activeNodes.length + 1}-${values.label.toLowerCase().replaceAll(/[^a-z0-9]+/g, '-')}`
    const node: DagNode = {
      id,
      kind: values.kind,
      label: values.label,
      subtitle: values.subtitle,
      status: 'active',
      metric: 'new',
      modelId: values.kind === 'strategy' ? undefined : values.modelId || undefined,
      supplierId: values.kind === 'supplier' ? values.supplierId || undefined : undefined,
      strategy: values.kind === 'strategy' ? values.strategy : undefined,
    }
    const source =
      selected?.id ??
      (values.kind === 'model' ? undefined : activeNodes.find((item) => item.kind === 'strategy')?.id ?? activeNodes.find((item) => item.kind === 'model')?.id)
    setNodes([...activeNodes, node])
    if (source) {
      setEdges([...activeEdges, { id: `edge-${id}`, source, target: id, weight: 50 }])
    } else {
      setEdges(activeEdges)
    }
    setAddOpen(false)
    nodeForm.reset(emptyNode)
    showSnackbar(
      t('{kind} node added. Review and validate before publishing.', {
        kind: `${values.kind[0].toUpperCase()}${values.kind.slice(1)}`,
      }),
    )
  }

  const openEditNode = () => {
    if (!selected) return
    editForm.reset({
      kind: selected.kind,
      label: selected.label,
      subtitle: selected.subtitle ?? '',
      modelId: selected.modelId ?? '',
      supplierId: selected.supplierId ?? '',
      strategy: selected.strategy ?? 'priority',
    })
    setEditOpen(true)
  }

  const updateNode = (values: NodeFormValues) => {
    if (!selected) return
    setNodes(
      activeNodes.map((node) =>
        node.id === selected.id
          ? {
              ...node,
              label: values.label,
              subtitle: values.subtitle,
              modelId: values.kind === 'strategy' ? undefined : values.modelId || undefined,
              supplierId: values.kind === 'supplier' ? values.supplierId || undefined : undefined,
              strategy: values.kind === 'strategy' ? values.strategy : undefined,
            }
          : node,
      ),
    )
    setEditOpen(false)
    showSnackbar(t('Route node updated. Save the draft to persist it.'))
  }

  const persistDraft = async () => {
    if (!data) throw new Error(t('No route draft is available to save.'))
    if (!hasDraftChanges && data.routeId) {
      const version = Number(data.version.replace('v', '')) || 0
      const result = await validate.mutateAsync({ id: data.routeId })
      if (!result.valid) {
        showSnackbar(result.issues.map((issue) => issue.message).join(' '), 'error')
        return null
      }
      return { id: data.routeId, version, status: data.published ? 'published' : 'draft' }
    }
    const saved = await save.mutateAsync(
      routeDefinitionRequest({
        name: data.name ?? 'enterprise-route',
        version: Number(data.version.replace('v', '')) || 0,
        nodes: activeNodes,
        edges: activeEdges,
        reliability: reliabilityForm.getValues(),
      }),
    )
    const result = await validate.mutateAsync({ id: saved.id })
    if (!result.valid) {
      showSnackbar(result.issues.map((issue) => issue.message).join(' '), 'error')
      return null
    }
    setNodes([])
    setEdges([])
    setSearchParams({ routeId: saved.id })
    return saved
  }

  return (
    <>
      <PageHeader
        title={t('Routing & reliability')}
        description={t(
          'Edit the complete enterprise topology, validate decisions and simulate a request before publishing.',
        )}
        meta={
          <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap" useFlexGap>
            {(data?.routes?.length ?? 0) > 1 ? (
              <AppSelect
                size="small"
                label={t('Model route')}
                value={data?.routeId ?? ''}
                sx={{ minWidth: 200 }}
                onChange={(event) => {
                  setSearchParams({ routeId: event.target.value })
                  setNodes([])
                  setEdges([])
                  setSelected(null)
                }}
                options={(data?.routes ?? []).map((route) => ({
                  value: route.id,
                  label: t('{name} · {status} v{version}', {
                    name: route.name,
                    status: route.status,
                    version: route.version,
                  }),
                }))}
              />
            ) : null}
            <StatusChip label={data?.published ? t('Published') : t('Draft')} />
            <Typography variant="caption" color="text.secondary">
              {t('Version')}
              {data?.version ?? '—'}
            </Typography>
          </Stack>
        }
        actions={
          <>
            {canManage ? (
              <AppButton variant="outlined" onClick={() => setAddOpen(true)}>
                {t('Add node')}
              </AppButton>
            ) : null}
            <AppButton
              variant="outlined"
              onClick={() => {
                setSimulateOpen(true)
                setSimulation(null)
              }}
            >
              {t('Simulate request')}
            </AppButton>
            {canManage ? (
              <>
                <AppButton
                  variant="outlined"
                  loading={save.isPending || validate.isPending}
                  onClick={() =>
                    void persistDraft()
                      .then((saved) => {
                        if (saved) showSnackbar(t('Route draft saved and validated.'))
                      })
                      .catch((error: unknown) => showSnackbar(error instanceof Error ? error.message : t('The route draft could not be saved.'), 'error'))
                  }
                >
                  {t('Save draft')}
                </AppButton>
                <AppButton
                  variant="outlined"
                  loading={save.isPending || validate.isPending}
                  onClick={() => {
                    const result = validateDag(activeNodes, activeEdges)
                    if (result.length) {
                      showSnackbar(result[0].message, 'error')
                      return
                    }
                    void persistDraft()
                      .then((saved) => {
                        if (saved) showSnackbar(t('Route graph is valid and ready to publish.'))
                      })
                      .catch((error: unknown) => showSnackbar(error instanceof Error ? error.message : t('The route graph could not be validated.'), 'error'))
                  }}
                >
                  {t('Validate')}
                </AppButton>
                <AppButton
                  variant="contained"
                  disabled={issues.length > 0 || (data?.published === true && !hasDraftChanges)}
                  onClick={() => setPublishOpen(true)}
                >
                  {t('Publish')}
                </AppButton>
              </>
            ) : null}
          </>
        }
      />
      {isLoading ? (
        <LoadingState label={t('Loading route graph…')} />
      ) : isError || !data ? (
        <ErrorState onRetry={() => void refetch()} />
      ) : (
        <RouteDag
          nodes={activeNodes}
          edges={activeEdges}
          selectedId={selected?.id}
          onSelect={setSelected}
          minHeight={690}
          ariaLabel="Enterprise route DAG editor"
          overlay={
            <Stack spacing={1.5} sx={{ maxWidth: 780 }}>
              <Box
                sx={{
                  display: 'grid',
                  gridTemplateColumns: { xs: 'repeat(2, 1fr)', md: 'repeat(5, 1fr)' },
                  bgcolor: 'background.paper',
                  border: 1,
                  borderColor: 'divider',
                  borderRadius: 1.5,
                  overflow: 'hidden',
                }}
              >
                {[
                  ['Models', data.metrics.models],
                  ['Strategies', data.metrics.strategies],
                  [
                    'Healthy upstreams',
                    `${data.metrics.healthyUpstreams}/${data.nodes.filter((node) => node.kind === 'supplier').length}`,
                  ],
                  ['Success rate', `${data.metrics.successRate}%`],
                  ['Failovers today', data.metrics.failovers],
                ].map(([label, value]) => (
                  <Box key={String(label)} sx={{ p: 1.25, borderRight: 1, borderColor: 'divider' }}>
                    <Typography variant="caption" color="text.secondary">
                      {label}
                    </Typography>
                    <Typography variant="h4">{value}</Typography>
                  </Box>
                ))}
              </Box>
              <Box
                sx={{
                  bgcolor: 'background.paper',
                  border: 1,
                  borderColor: 'divider',
                  borderRadius: 1.5,
                  p: 1.5,
                  display: 'flex',
                  gap: 2,
                  flexWrap: 'wrap',
                  alignItems: 'center',
                }}
              >
                <Typography variant="body2" fontWeight={600}>
                  {t('Reliability')}
                </Typography>
                <Controller
                  name="retries"
                  control={reliabilityForm.control}
                  render={({ field }) => (
                    <AppSelect
                      {...field}
                      label={t('Retries')}
                      disabled={!canManage}
                      options={['0', '1', '2', '3'].map((value) => ({ value, label: value }))}
                      sx={{ width: 90 }}
                    />
                  )}
                />
                <Controller
                  name="connectionTimeout"
                  control={reliabilityForm.control}
                  render={({ field }) => (
                    <AppTextField
                      {...field}
                      label={t('Connect timeout (s)')}
                      disabled={!canManage}
                      type="number"
                      onChange={(event) => field.onChange(Number(event.target.value))}
                      sx={{ width: 150 }}
                    />
                  )}
                />
                <Controller
                  name="firstTokenTimeout"
                  control={reliabilityForm.control}
                  render={({ field }) => (
                    <AppTextField
                      {...field}
                      label={t('First token (s)')}
                      disabled={!canManage}
                      type="number"
                      onChange={(event) => field.onChange(Number(event.target.value))}
                      sx={{ width: 140 }}
                    />
                  )}
                />
                <Controller
                  name="healthCheckInterval"
                  control={reliabilityForm.control}
                  render={({ field }) => (
                    <AppTextField
                      {...field}
                      label={t('Health check interval (s)')}
                      disabled={!canManage}
                      type="number"
                      onChange={(event) => field.onChange(Number(event.target.value))}
                      sx={{ width: 170 }}
                    />
                  )}
                />
                <Controller
                  name="removeUnhealthyUpstreams"
                  control={reliabilityForm.control}
                  render={({ field }) => (
                    <AppSwitch checked={field.value} onChange={field.onChange} disabled={!canManage} label={t('Auto health checks')} />
                  )}
                />
                <Typography variant="caption" color="text.secondary">
                  {t('Circuit breaker')}
                  {circuitBreaker}% · {degradation}
                </Typography>
              </Box>
              {selected ? (
                <Box
                  sx={{
                    bgcolor: 'background.paper',
                    border: 1,
                    borderColor: 'primary.main',
                    borderRadius: 1.5,
                    p: 1.5,
                    maxWidth: 420,
                  }}
                >
                  <Stack direction="row" justifyContent="space-between" alignItems="center">
                    <Typography variant="h4">{selected.label}</Typography>
                    <StatusChip label={selected.status ?? 'active'} variant="outlined" />
                  </Stack>
                  <Typography variant="body2" color="text.secondary">
                    {selected.subtitle}
                  </Typography>
                  <Divider sx={{ my: 1 }} />
                  {canManage ? (
                  <Stack direction="row" spacing={1}>
                    <AppButton size="small" onClick={openEditNode}>
                      {t('Edit node')}
                    </AppButton>
                    <AppButton
                      size="small"
                      color="error"
                      onClick={() => {
                        setNodes(activeNodes.filter((node) => node.id !== selected.id))
                        setEdges(
                          activeEdges.filter((edge) => edge.source !== selected.id && edge.target !== selected.id),
                        )
                        setSelected(null)
                        showSnackbar(t('Node removed from draft.'))
                      }}
                    >
                      {t('Remove')}
                    </AppButton>
                  </Stack>
                  ) : null}
                </Box>
              ) : null}
            </Stack>
          }
        />
      )}
      <AppDialog
        open={addOpen}
        onClose={() => setAddOpen(false)}
        title={t('Add route node')}
        maxWidth="sm"
        actions={
          <>
            <AppButton color="inherit" onClick={() => setAddOpen(false)}>
              {t('Cancel')}
            </AppButton>
            <AppButton variant="contained" onClick={nodeForm.handleSubmit(addNode)}>
              {t('Add node')}
            </AppButton>
          </>
        }
      >
        <Stack component="form" spacing={2.5} sx={{ pt: 1 }}>
          <Controller
            name="kind"
            control={nodeForm.control}
            render={({ field }) => (
              <AppSelect
                {...field}
                label={t('Node type')}
                options={[
                  { value: 'model', label: t('Public model') },
                  { value: 'strategy', label: t('Strategy / condition') },
                  { value: 'supplier', label: t('Supplier / upstream model') },
                ]}
              />
            )}
          />
          {nodeKind === 'strategy' ? (
            <Controller
              name="strategy"
              control={nodeForm.control}
              rules={{ required: t('Select a routing strategy.') }}
              render={({ field, fieldState }) => (
                <AppSelect
                  {...field}
                  label={t('Routing strategy')}
                  error={fieldState.invalid}
                  helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                  options={['priority', 'weighted', 'lowest-cost', 'lowest-latency', 'affinity'].map((value) => ({
                    value,
                    label: t(value),
                  }))}
                />
              )}
            />
          ) : (
            <>
              {nodeKind === 'supplier' ? (
                <Controller
                  name="supplierId"
                  control={nodeForm.control}
                  rules={{ required: t('Select a supplier.') }}
                  render={({ field, fieldState }) => (
                    <AppSelect
                      {...field}
                      label={t('Supplier')}
                      error={fieldState.invalid}
                      helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                      options={(catalogSuppliers.data?.items ?? []).map((supplier) => ({
                        value: supplier.id,
                        label: supplier.name,
                      }))}
                    />
                  )}
                />
              ) : null}
              <Controller
                name="modelId"
                control={nodeForm.control}
                rules={{ required: t('Select a model.') }}
                render={({ field, fieldState }) => (
                  <AppSelect
                    {...field}
                    label={t('Referenced model')}
                    error={fieldState.invalid}
                    helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                    options={nodeModels(nodeKind === 'supplier' ? nodeSupplierId : undefined).map((model) => ({
                      value: model.id,
                      label: `${model.name} (${model.code})`,
                    }))}
                  />
                )}
              />
            </>
          )}
          <Controller
            name="label"
            control={nodeForm.control}
            rules={{ required: t('Enter a node label.') }}
            render={({ field, fieldState }) => (
              <AppTextField
                {...field}
                label={t('Node label')}
                error={fieldState.invalid}
                helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                autoFocus
              />
            )}
          />
          <Controller
            name="subtitle"
            control={nodeForm.control}
            render={({ field }) => <AppTextField {...field} label={t('Description')} />}
          />
        </Stack>
      </AppDialog>
      <AppDialog
        open={editOpen}
        onClose={() => setEditOpen(false)}
        title={t('Edit route node')}
        maxWidth="sm"
        actions={
          <>
            <AppButton color="inherit" onClick={() => setEditOpen(false)}>
              {t('Cancel')}
            </AppButton>
            <AppButton variant="contained" onClick={editForm.handleSubmit(updateNode)}>
              {t('Apply changes')}
            </AppButton>
          </>
        }
      >
        <Stack spacing={2.5} sx={{ pt: 1 }}>
          <Controller
            name="label"
            control={editForm.control}
            rules={{ required: t('Enter a node label.') }}
            render={({ field, fieldState }) => (
              <AppTextField
                {...field}
                label={t('Node label')}
                error={fieldState.invalid}
                helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
              />
            )}
          />
          <Controller
            name="subtitle"
            control={editForm.control}
            render={({ field }) => <AppTextField {...field} label={t('Description')} />}
          />
          {selected?.kind === 'strategy' ? (
            <Controller
              name="strategy"
              control={editForm.control}
              render={({ field }) => (
                <AppSelect
                  {...field}
                  label={t('Routing strategy')}
                  options={['priority', 'weighted', 'lowest-cost', 'lowest-latency', 'affinity'].map((value) => ({
                    value,
                    label: t(value),
                  }))}
                />
              )}
            />
          ) : null}
        </Stack>
      </AppDialog>
      <AppDialog
        open={simulateOpen}
        onClose={() => setSimulateOpen(false)}
        title={t('Route simulator')}
        description={t('Preview the decision path without sending an upstream request.')}
        maxWidth="sm"
        actions={
          <>
            <AppButton color="inherit" onClick={() => setSimulateOpen(false)}>
              {t('Close')}
            </AppButton>
            <AppButton
              variant="contained"
              loading={simulate.isPending}
              onClick={simulator.handleSubmit(async (values) => {
                const modelNode = activeNodes.find((node) => node.kind === 'model' && node.label === values.model)
                const organization = organizations.data?.items.find((item) => item.name === values.organization)
                if (!modelNode?.modelId || !organization || !data?.routeId) {
                  showSnackbar(t('Select a model and organization with a published route.'), 'error')
                  return
                }
                const result = await simulate.mutateAsync(
                  routeSimulationRequest(values, data.routeId, modelNode.modelId, organization.id),
                )
                const path = result.pathNodeIds.map((id) => activeNodes.find((node) => node.id === id)?.label ?? id)
                setSimulation({
                  path,
                  final: `${result.finalModelId ?? values.model} @ ${result.finalSupplierId ?? 'resolved upstream'}`,
                  reason: result.explanation,
                })
              })}
            >
              {t('Run simulation')}
            </AppButton>
          </>
        }
      >
        <Stack component="form" spacing={2.5} sx={{ pt: 1 }}>
          <Controller
            name="model"
            control={simulator.control}
            render={({ field, fieldState }) => (
              <AppSelect
                {...field}
                label={t('Public model')}
                error={fieldState.invalid}
                helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                options={activeNodes
                  .filter((node) => node.kind === 'model')
                  .map((node) => ({ value: node.label, label: node.label }))}
              />
            )}
          />
          <Controller
            name="organization"
            control={simulator.control}
            render={({ field, fieldState }) => (
              <AppSelect
                {...field}
                label={t('Request organization')}
                error={fieldState.invalid}
                helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                options={organizations.data?.items.map((item) => ({ value: item.name, label: item.name })) ?? []}
              />
            )}
          />
          <Controller
            name="tags"
            control={simulator.control}
            render={({ field }) => (
              <AppTextField
                {...field}
                label={t('Request tags')}
                helperText={t('Comma-separated labels, for example core,region:cn-east.')}
              />
            )}
          />
          {simulation ? (
            <Box sx={{ p: 2, bgcolor: 'background.default', borderRadius: 1.5 }}>
              <Typography variant="h4">{t('Matched path')}</Typography>
              <Stack direction="row" spacing={1} flexWrap="wrap" sx={{ my: 1 }}>
                {simulation.path.map((step) => (
                  <StatusChip key={step} label={step} tone="info" variant="outlined" />
                ))}
              </Stack>
              <Typography variant="body2">
                <strong>{t('Final upstream:')}</strong> {simulation.final}
              </Typography>
              <Typography variant="body2" color="text.secondary" sx={{ mt: 1 }}>
                {simulation.reason}
              </Typography>
            </Box>
          ) : null}
        </Stack>
      </AppDialog>
      <ConfirmDialog
        open={publishOpen}
        onClose={() => setPublishOpen(false)}
        title={t('Publish route graph?')}
        description={t(
          'Version {version} of {route} will be validated, audited and published for every employee and workload that uses this model. Personal routes are not changed. You can roll back from Config releases.',
          { version: data?.version ?? t('Draft'), route: data?.name ?? t('the selected route') },
        )}
        confirmLabel={t('Publish graph')}
        loading={publish.isPending || save.isPending || validate.isPending}
        onConfirm={async () => {
          try {
            const saved = await persistDraft()
            if (!saved) return
            await publish.mutateAsync({
              id: saved.id,
              ...routePublishRequest(saved.version),
            })
            setPublishOpen(false)
            showSnackbar(t('Route graph published.'))
          } catch (error: unknown) {
            showSnackbar(error instanceof Error ? error.message : t('The route graph could not be published.'), 'error')
          }
        }}
      />
      {issues.length ? (
        <Box sx={{ mt: 2 }}>
          <Typography variant="body2" color="error.main">
            {t('Resolve {count} validation issue(s) before publishing: {message}', {
              count: issues.length,
              message: issues[0].message,
            })}
          </Typography>
        </Box>
      ) : null}
    </>
  )
}

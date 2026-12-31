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
// Modified for the full-canvas routing DAG (2026-12-23).
// Modified for the mind-map routing hierarchy (2026-12-23).
// Modified for the responsive dialog system (2026-12-23).
// Modified to align drawer headings (2026-12-30).
// Modified to share the complete organization directory for routing simulation (2026-12-31).
import { useI18n } from '../../shared/i18n'

import { useMemo, useState } from 'react'
import { useForm, Controller, useWatch } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import Divider from '@mui/material/Divider'
import { tokens } from '../../theme/tokens'
import { AppButton } from '../../components/ui/AppButton'
import { AppTextField } from '../../components/ui/AppTextField'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppSwitch } from '../../components/ui/AppSwitch'
import { AppDialog } from '../../components/ui/AppDialog'
import { StatusChip } from '../../components/ui/StatusChip'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { RouteDag } from '../../shared/dag/RouteDag'
import { validateRoutingDag } from '../../shared/dag/layout'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { simulateRouteSchema, type SimulateRouteFormValues } from '../../shared/forms/schemas'
import { ConfirmDialog } from '../../shared/components/ConfirmDialog'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import { useAuth } from '../../shared/auth'
import { can } from '../../shared/permissions'
import { useOrganizations } from '../use-organizations'
import type { DagEdge, DagNode, ModelView, QueryPage, RouteGraphView, SupplierView } from '../../shared/api/view-models'
import { routeDefinitionRequest, routePublishRequest, routeSimulationRequest } from '../../shared/api/payloads'
type SavedRoute = { id: string; version: number; status: string }
type RouteValidationResult = { valid: boolean; issues: Array<{ message: string }> }

type NodeFormValues = {
  kind: DagNode['kind']
  modelSource: 'configured' | 'custom'
  label: string
  subtitle: string
  modelId: string
  supplierId: string
  strategy: string
}

const emptyNode: NodeFormValues = {
  kind: 'model',
  modelSource: 'configured',
  label: '',
  subtitle: '',
  modelId: '',
  supplierId: '',
  strategy: 'priority',
}

const strategyOptions = ['priority', 'weighted', 'lowest-cost', 'lowest-latency', 'affinity']

const slugify = (value: string) =>
  value.trim().toLowerCase().replaceAll(/[^a-z0-9]+/g, '-').replaceAll(/^-|-$/g, '') || 'node'

const defaultChildKind = (node: DagNode | null): DagNode['kind'] => {
  if (!node || node.kind === 'gateway') return 'model'
  if (node.kind === 'model') return 'strategy'
  return 'supplier'
}

const parentOf = (id: string, edges: DagEdge[]) => edges.find((edge) => edge.target === id)?.source

const modelAncestor = (id: string, nodes: DagNode[], edges: DagEdge[]) => {
  let current = nodes.find((node) => node.id === id)
  const seen = new Set<string>()
  while (current && current.kind !== 'model' && !seen.has(current.id)) {
    seen.add(current.id)
    const parentId = parentOf(current.id, edges)
    current = nodes.find((node) => node.id === parentId)
  }
  return current?.kind === 'model' ? current : undefined
}

const collectBranch = (rootId: string, nodes: DagNode[], edges: DagEdge[]) => {
  const included = new Set([rootId])
  const queue = [rootId]
  while (queue.length) {
    const id = queue.shift()
    if (!id) continue
    for (const edge of edges) {
      if (edge.source === id && !included.has(edge.target)) {
        included.add(edge.target)
        queue.push(edge.target)
      }
    }
  }
  return {
    nodes: nodes.filter((node) => included.has(node.id)),
    edges: edges.filter((edge) => included.has(edge.source) && included.has(edge.target)),
  }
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
  const [simulation, setSimulation] = useState<{ path: string[]; final: string; reason: string } | null>(null)
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<RouteGraphView>(
    queryKeys.admin('routing', 'all'),
    '/api/v1/admin/routing',
  )
  const organizations = useOrganizations()
  const catalogModels = useApiQuery<QueryPage<ModelView>>(
    queryKeys.admin('models', 'routing'),
    '/api/v1/admin/models?pageSize=500',
  )
  const catalogSuppliers = useApiQuery<QueryPage<SupplierView>>(
    queryKeys.admin('suppliers', 'routing'),
    '/api/v1/admin/suppliers?pageSize=500',
  )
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
  const nodeModelSource = useWatch({ control: nodeForm.control, name: 'modelSource' })
  const nodeSupplierId = useWatch({ control: nodeForm.control, name: 'supplierId' })
  const editSupplierId = useWatch({ control: editForm.control, name: 'supplierId' })
  const circuitBreaker = useWatch({ control: reliabilityForm.control, name: 'circuitBreaker' })
  const degradation = useWatch({ control: reliabilityForm.control, name: 'degradation' })
  const activeNodes = useMemo(() => (nodes.length ? nodes : (data?.nodes ?? [])), [nodes, data])
  const activeEdges = useMemo(() => (edges.length ? edges : (data?.edges ?? [])), [edges, data])
  const issues = useMemo(() => validateRoutingDag(activeNodes, activeEdges), [activeNodes, activeEdges])
  const hasDraftChanges = nodes.length > 0 || edges.length > 0 || reliabilityForm.formState.isDirty
  const nodeModels = (supplierId?: string) =>
    (catalogModels.data?.items ?? []).filter((model) => !supplierId || model.supplierId === supplierId)

  const openAddNode = (kind?: DagNode['kind']) => {
    nodeForm.reset({ ...emptyNode, kind: kind ?? defaultChildKind(selected) })
    setAddOpen(true)
  }

  const findParentFor = (kind: DagNode['kind']) => {
    if (kind === 'model') return activeNodes.find((node) => node.kind === 'gateway')?.id ?? 'gateway'
    if (kind === 'strategy') {
      if (selected?.kind === 'model') return selected.id
      if (selected?.kind === 'strategy') return modelAncestor(selected.id, activeNodes, activeEdges)?.id
      return activeNodes.find((node) => node.kind === 'model')?.id
    }
    if (kind === 'supplier') {
      if (selected?.kind === 'strategy') return selected.id
      if (selected?.kind === 'supplier') {
        const parentStrategy = parentOf(selected.id, activeEdges)
        if (parentStrategy) return parentStrategy
      }
      if (selected?.kind === 'model') {
        const strategyEdge = activeEdges.find(
          (edge) => edge.source === selected.id && activeNodes.find((node) => node.id === edge.target)?.kind === 'strategy',
        )
        if (strategyEdge) return strategyEdge.target
      }
      return activeNodes.find((node) => node.kind === 'strategy')?.id
    }
    return undefined
  }

  const addNode = (values: NodeFormValues) => {
    const kind = values.kind
    if (kind === 'gateway') return
    let label = values.label.trim()
    let subtitle = values.subtitle.trim()
    const modelId = values.modelId || undefined
    const supplierId = kind === 'supplier' ? values.supplierId || undefined : undefined
    const strategy = kind === 'strategy' ? values.strategy : undefined
    const modelSource = kind === 'model' ? values.modelSource : undefined
    let configuration: Record<string, string> | undefined
    let targetSupplier: SupplierView | undefined
    if (kind === 'model') {
      if (values.modelSource === 'configured') {
        const model = (catalogModels.data?.items ?? []).find((item) => item.id === modelId)
        if (!model) {
          showSnackbar(t('Select a configured model.'), 'error')
          return
        }
        label = model.code || model.name
        subtitle = subtitle || model.name
        configuration = { modelId: model.id }
      } else {
        if (!label) {
          showSnackbar(t('Enter a public model name.'), 'error')
          return
        }
        if (!modelId) {
          showSnackbar(t('Select a base configured model.'), 'error')
          return
        }
        const model = (catalogModels.data?.items ?? []).find((item) => item.id === modelId)
        subtitle = subtitle || model?.name || t('Custom public model')
        configuration = { modelId }
      }
      if (
        activeNodes.some(
          (node) => node.kind === 'model' && node.label.trim().toLowerCase() === label.trim().toLowerCase(),
        )
      ) {
        showSnackbar(t('A public model with this name already exists.'), 'error')
        return
      }
    } else if (kind === 'strategy') {
      if (!label) {
        showSnackbar(t('Enter a node label.'), 'error')
        return
      }
      subtitle = subtitle || strategy || 'priority'
    } else if (kind === 'supplier') {
      targetSupplier = (catalogSuppliers.data?.items ?? []).find((item) => item.id === supplierId)
      const model = (catalogModels.data?.items ?? []).find((item) => item.id === modelId)
      if (!targetSupplier || !model) {
        showSnackbar(t('Select a supplier and upstream model.'), 'error')
        return
      }
      label = `${targetSupplier.name} · ${model.code || model.name}`
      subtitle = model.name
      configuration = { supplierId: targetSupplier.id, modelId: model.id }
    }
    const parentId = findParentFor(kind)
    if (!parentId) {
      showSnackbar(t('Add a parent node before adding this node.'), 'error')
      return
    }
    if (kind === 'supplier') {
      const duplicate = activeEdges.some((edge) => {
        if (edge.source !== parentId) return false
        const target = activeNodes.find((node) => node.id === edge.target)
        return target?.kind === 'supplier' && target.supplierId === supplierId && target.modelId === modelId
      })
      if (duplicate) {
        showSnackbar(t('This supplier and model is already attached to this routing node.'), 'error')
        return
      }
    }
    const parent = activeNodes.find((node) => node.id === parentId)
    const branchModel =
      kind === 'model'
        ? undefined
        : parent?.kind === 'model'
          ? parent
          : parent
            ? modelAncestor(parent.id, activeNodes, activeEdges)
            : undefined
    const routeMeta =
      kind === 'model'
        ? { routeName: `enterprise-${slugify(label)}`, routeVersion: 0, routePublished: false }
        : branchModel
          ? {
              routeId: branchModel.routeId,
              routeName: branchModel.routeName,
              routeVersion: branchModel.routeVersion,
              routePublished: branchModel.routePublished,
            }
          : {}
    const baseId = `${kind}-${activeNodes.length + 1}-${slugify(label)}`
    let id = baseId
    let suffix = 1
    while (activeNodes.some((node) => node.id === id)) {
      suffix += 1
      id = `${baseId}-${suffix}`
    }
    const node: DagNode = {
      id,
      kind,
      label,
      subtitle,
      status: kind === 'strategy' ? 'active' : kind === 'supplier' ? targetSupplier?.health ?? 'healthy' : 'healthy',
      metric: 'new',
      modelId,
      supplierId,
      strategy,
      configuration,
      modelSource,
      ...routeMeta,
    }
    setNodes([...activeNodes, node])
    setEdges([
      ...activeEdges,
      {
        id: `edge-${id}`,
        source: parentId,
        target: id,
        weight: parent?.kind === 'gateway' ? undefined : 50,
      },
    ])
    setAddOpen(false)
    nodeForm.reset(emptyNode)
    showSnackbar(
      t('{kind} node added. Review and validate before publishing.', {
        kind: `${kind[0].toUpperCase()}${kind.slice(1)}`,
      }),
    )
  }

  const openEditNode = () => {
    if (!selected) return
    editForm.reset({
      kind: selected.kind,
      modelSource: selected.modelSource ?? (selected.modelId ? 'configured' : 'custom'),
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
    let next: DagNode = { ...selected }
    if (selected.kind === 'model') {
      const label = values.label.trim()
      if (!label) {
        showSnackbar(t('Enter a public model name.'), 'error')
        return
      }
      if (
        activeNodes.some(
          (node) =>
            node.id !== selected.id &&
            node.kind === 'model' &&
            node.label.trim().toLowerCase() === label.toLowerCase(),
        )
      ) {
        showSnackbar(t('A public model with this name already exists.'), 'error')
        return
      }
      const modelId = values.modelId || undefined
      next = {
        ...selected,
        label,
        subtitle: values.subtitle.trim(),
        modelId,
        configuration: modelId ? { ...selected.configuration, modelId } : selected.configuration,
      }
    } else if (selected.kind === 'strategy') {
      next = {
        ...selected,
        label: values.label.trim() || selected.label,
        subtitle: values.subtitle.trim() || values.strategy,
        strategy: values.strategy,
      }
    } else if (selected.kind === 'supplier') {
      const supplier = (catalogSuppliers.data?.items ?? []).find((item) => item.id === values.supplierId)
      const model = (catalogModels.data?.items ?? []).find((item) => item.id === values.modelId)
      if (!supplier || !model) {
        showSnackbar(t('Select a supplier and upstream model.'), 'error')
        return
      }
      const parentId = parentOf(selected.id, activeEdges)
      const duplicate = activeEdges.some((edge) => {
        if (edge.source !== parentId || edge.target === selected.id) return false
        const target = activeNodes.find((node) => node.id === edge.target)
        return target?.kind === 'supplier' && target.supplierId === supplier.id && target.modelId === model.id
      })
      if (duplicate) {
        showSnackbar(t('This supplier and model is already attached to this routing node.'), 'error')
        return
      }
      next = {
        ...selected,
        label: `${supplier.name} · ${model.code || model.name}`,
        subtitle: model.name,
        supplierId: supplier.id,
        modelId: model.id,
        configuration: { supplierId: supplier.id, modelId: model.id },
        status: supplier.health,
      }
    }
    setNodes(activeNodes.map((node) => (node.id === selected.id ? next : node)))
    setSelected(next)
    setEditOpen(false)
    showSnackbar(t('Route node updated. Save the draft to persist it.'))
  }

  const removeSelected = () => {
    if (!selected) return
    const removed = new Set([selected.id])
    const queue = [selected.id]
    while (queue.length) {
      const id = queue.shift()
      if (!id) continue
      for (const edge of activeEdges) {
        if (edge.source === id && !removed.has(edge.target)) {
          removed.add(edge.target)
          queue.push(edge.target)
        }
      }
    }
    setNodes(activeNodes.filter((node) => !removed.has(node.id)))
    setEdges(activeEdges.filter((edge) => !removed.has(edge.source) && !removed.has(edge.target)))
    setSelected(null)
    showSnackbar(t('Node removed from draft.'))
  }

  const persistDraft = async (): Promise<SavedRoute[] | null> => {
    if (!data) throw new Error(t('No route draft is available to save.'))
    const models = activeNodes.filter((node) => node.kind === 'model')
    if (!hasDraftChanges) {
      const saved: SavedRoute[] = []
      const seen = new Set<string>()
      for (const model of models) {
        if (!model.routeId || seen.has(model.routeId)) continue
        seen.add(model.routeId)
        const result = await validate.mutateAsync({ id: model.routeId })
        if (!result.valid) {
          showSnackbar(result.issues.map((issue) => issue.message).join(' '), 'error')
          return null
        }
        saved.push({
          id: model.routeId,
          version: model.routeVersion ?? 0,
          status: model.routePublished ? 'published' : 'draft',
        })
      }
      return saved
    }
    if (models.length === 0) throw new Error(t('Add a public model before saving the route graph.'))
    const reliability = reliabilityForm.getValues()
    const saved: SavedRoute[] = []
    for (const model of models) {
      const branch = collectBranch(model.id, activeNodes, activeEdges)
      const savedRoute = await save.mutateAsync(
        routeDefinitionRequest({
          name: model.routeName || `enterprise-${slugify(model.label)}`,
          version: model.routeVersion ?? 0,
          nodes: branch.nodes,
          edges: branch.edges,
          reliability,
        }),
      )
      const result = await validate.mutateAsync({ id: savedRoute.id })
      if (!result.valid) {
        showSnackbar(result.issues.map((issue) => issue.message).join(' '), 'error')
        return null
      }
      saved.push(savedRoute)
    }
    setNodes([])
    setEdges([])
    setSelected(null)
    reliabilityForm.reset(reliability)
    return saved
  }

  return (
    <>
      {isLoading ? (
        <Box sx={{ position: 'relative', flex: 1, display: 'grid', placeItems: 'center', p: 2 }}>
          <Box
            sx={{
              bgcolor: 'background.paper',
              border: 1,
              borderColor: 'divider',
              borderRadius: `${tokens.radius.large}px`,
              boxShadow: tokens.shadow.menu,
              p: 2.5,
              minWidth: 280,
            }}
          >
            <LoadingState label={t('Loading route graph…')} />
          </Box>
        </Box>
      ) : isError || !data ? (
        <Box sx={{ position: 'relative', flex: 1, display: 'grid', placeItems: 'center', p: 2 }}>
          <Box
            sx={{
              bgcolor: 'background.paper',
              border: 1,
              borderColor: 'divider',
              borderRadius: `${tokens.radius.large}px`,
              boxShadow: tokens.shadow.menu,
              p: 2.5,
              width: '100%',
              maxWidth: 460,
            }}
          >
            <ErrorState onRetry={() => void refetch()} />
          </Box>
        </Box>
      ) : (
        <Box
          sx={{
            position: 'relative',
            display: 'flex',
            flexDirection: 'column',
            gap: { xs: 1.5, md: 0 },
            width: '100%',
            height: { xs: 'auto', md: '100%' },
            minHeight: 0,
            flex: { xs: '0 0 auto', md: 1 },
            p: { xs: 1.5, md: 0 },
            overflow: { xs: 'auto', md: 'hidden' },
            bgcolor: 'background.default',
          }}
        >
          <Box
            sx={{
              bgcolor: 'background.paper',
              border: 1,
              borderColor: 'divider',
              borderRadius: `${tokens.radius.large}px`,
              boxShadow: tokens.shadow.menu,
              position: { xs: 'static', md: 'absolute' },
              top: 20,
              left: 20,
              right: 20,
              zIndex: 4,
              p: { xs: 1.75, md: 2 },
              display: 'flex',
              flexDirection: { xs: 'column', lg: 'row' },
              alignItems: { lg: 'center' },
              justifyContent: 'space-between',
              gap: 1.5,
            }}
          >
            <Box sx={{ minWidth: 0 }}>
              <Stack direction="row" spacing={1.25} alignItems="center" flexWrap="wrap" useFlexGap>
                <Box aria-hidden="true" sx={{ width: 20, height: 2, bgcolor: 'primary.main' }} />
                <Typography
                  variant="h2"
                  component="h1"
                  sx={{ fontSize: { xs: 22, md: 24 }, letterSpacing: '-0.035em' }}
                >
                  {t('Routing & reliability')}
                </Typography>
                <StatusChip label={data.published ? t('Published') : t('Draft')} />
                <Typography variant="caption" color="text.secondary" sx={{ fontFamily: tokens.font.mono }}>
                  {t('Version')} {data.version ?? '—'}
                </Typography>
              </Stack>
              <Stack direction="row" spacing={1.25} alignItems="center" flexWrap="wrap" useFlexGap sx={{ mt: 1 }}>
                <Typography variant="body2" color="text.secondary" noWrap>
                  {t(data.name ?? 'Enterprise route graph')}
                </Typography>
                <Typography variant="caption" color="text.secondary" sx={{ fontFamily: tokens.font.mono }}>
                  · {t('{count} public models', { count: data.metrics.models })}
                </Typography>
              </Stack>
              {issues.length ? (
                <Typography variant="caption" color="error.main" sx={{ display: 'block', mt: 1 }}>
                  {t('Resolve {count} validation issue(s) before publishing: {message}', {
                    count: issues.length,
                    message: issues[0].message,
                  })}
                </Typography>
              ) : null}
            </Box>
            <Stack
              direction="row"
              spacing={1}
              flexWrap="wrap"
              useFlexGap
              sx={{ alignItems: 'center', justifyContent: { xs: 'flex-start', lg: 'flex-end' } }}
            >
              {canManage ? (
                <AppButton variant="outlined" onClick={() => openAddNode()}>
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
                        .catch((error: unknown) =>
                          showSnackbar(
                            error instanceof Error ? error.message : t('The route draft could not be saved.'),
                            'error',
                          ),
                        )
                    }
                  >
                    {t('Save draft')}
                  </AppButton>
                  <AppButton
                    variant="outlined"
                    loading={save.isPending || validate.isPending}
                    onClick={() => {
                      const result = validateRoutingDag(activeNodes, activeEdges)
                      if (result.length) {
                        showSnackbar(result[0].message, 'error')
                        return
                      }
                      void persistDraft()
                        .then((saved) => {
                          if (saved) showSnackbar(t('Route graph is valid and ready to publish.'))
                        })
                        .catch((error: unknown) =>
                          showSnackbar(
                            error instanceof Error ? error.message : t('The route graph could not be validated.'),
                            'error',
                          ),
                        )
                    }}
                  >
                    {t('Validate')}
                  </AppButton>
                  <AppButton
                    variant="contained"
                    disabled={issues.length > 0 || (data.published === true && !hasDraftChanges)}
                    onClick={() => setPublishOpen(true)}
                  >
                    {t('Publish')}
                  </AppButton>
                </>
              ) : null}
            </Stack>
          </Box>

          <Box
            sx={{
              position: 'relative',
              width: '100%',
              height: { xs: 520, md: 'auto' },
              minHeight: 0,
              flexShrink: 0,
              flex: { md: 1 },
            }}
          >
            <RouteDag
              nodes={activeNodes}
              edges={activeEdges}
              selectedId={selected?.id}
              onSelect={setSelected}
              fill
              hideLegend
              ariaLabel="Enterprise route DAG editor"
            />
          </Box>

          <Box
            sx={{
              bgcolor: 'background.paper',
              border: 1,
              borderColor: 'divider',
              borderRadius: `${tokens.radius.large}px`,
              boxShadow: tokens.shadow.menu,
              position: { xs: 'static', md: 'absolute' },
              left: { md: 20 },
              bottom: { md: 20 },
              zIndex: 3,
              width: { xs: '100%', md: 'min(440px, calc(50% - 28px))' },
              p: 1.75,
            }}
          >
            <Typography
              variant="caption"
              sx={{ display: 'block', color: 'text.secondary', fontFamily: tokens.font.mono, fontSize: 10.5 }}
            >
              {t('Health & performance')}
            </Typography>
            <Box
              sx={{
                display: 'grid',
                gridTemplateColumns: 'repeat(3, minmax(0, 1fr))',
                columnGap: 2,
                rowGap: 1.25,
                mt: 1,
              }}
            >
              {[
                ['Models', activeNodes.filter((node) => node.kind === 'model').length],
                ['Strategies', activeNodes.filter((node) => node.kind === 'strategy').length],
                [
                  'Healthy upstreams',
                  `${activeNodes.filter((node) => node.kind === 'supplier' && node.status === 'healthy').length}/${activeNodes.filter((node) => node.kind === 'supplier').length}`,
                ],
                ['Success rate', `${data.metrics.successRate}%`],
                ['Failovers today', data.metrics.failovers],
              ].map(([label, value]) => (
                <Box key={String(label)} sx={{ minWidth: 0 }}>
                  <Typography variant="caption" color="text.secondary" sx={{ display: 'block', fontSize: 11.5 }}>
                    {t(String(label))}
                  </Typography>
                  <Typography
                    sx={{
                      mt: 0.25,
                      fontSize: 20,
                      fontWeight: 500,
                      letterSpacing: '-0.03em',
                      fontVariantNumeric: 'tabular-nums',
                    }}
                  >
                    {value}
                  </Typography>
                </Box>
              ))}
            </Box>
            <Typography
              variant="caption"
              color="text.secondary"
              sx={{ display: 'block', mt: 1.25, fontFamily: tokens.font.mono, fontSize: 10 }}
            >
              {t('Gateway → public models → routing nodes → supplier + model.')}
            </Typography>
            <Typography
              variant="caption"
              color="text.secondary"
              sx={{ display: 'block', mt: 0.5, fontFamily: tokens.font.mono, fontSize: 10 }}
            >
              {t('Solid edges show weighted decisions. Dashed edges show failover order.')}
            </Typography>
          </Box>

          <Box
            sx={{
              bgcolor: 'background.paper',
              border: 1,
              borderColor: 'divider',
              borderRadius: `${tokens.radius.large}px`,
              boxShadow: tokens.shadow.menu,
              position: { xs: 'static', md: 'absolute' },
              right: { md: 20 },
              bottom: { md: 20 },
              zIndex: 3,
              width: { xs: '100%', md: 'min(560px, calc(50% - 28px))' },
              p: 1.75,
            }}
          >
            <Stack direction="row" justifyContent="space-between" alignItems="center" spacing={1} sx={{ mb: 1.25 }}>
              <Typography variant="body2" fontWeight={600}>
                {t('Reliability')}
              </Typography>
              <Typography variant="caption" color="text.secondary" noWrap>
                {t('Circuit breaker')} {circuitBreaker}% · {degradation}
              </Typography>
            </Stack>
            <Box
              sx={{
                display: 'grid',
                gridTemplateColumns: { xs: '1fr', sm: 'repeat(2, minmax(0, 1fr))' },
                gap: 1.25,
              }}
            >
              <Controller
                name="retries"
                control={reliabilityForm.control}
                render={({ field }) => (
                  <AppSelect
                    {...field}
                    label={t('Retries')}
                    disabled={!canManage}
                    options={['0', '1', '2', '3'].map((value) => ({ value, label: value }))}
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
                  />
                )}
              />
            </Box>
            <Box sx={{ mt: 1.25 }}>
              <Controller
                name="removeUnhealthyUpstreams"
                control={reliabilityForm.control}
                render={({ field }) => (
                  <AppSwitch
                    checked={field.value}
                    onChange={field.onChange}
                    disabled={!canManage}
                    label={t('Auto health checks')}
                  />
                )}
              />
            </Box>
          </Box>

          {selected ? (
            <Box
              sx={{
                bgcolor: 'background.paper',
                border: 1,
                borderColor: 'primary.main',
                borderRadius: `${tokens.radius.large}px`,
                boxShadow: tokens.shadow.menu,
                position: { xs: 'static', md: 'absolute' },
                right: { md: 20 },
                top: { md: 200, lg: 132 },
                zIndex: 3,
                width: { xs: '100%', md: 320 },
                p: 2,
              }}
            >
              <Typography
                variant="caption"
                sx={{ display: 'block', mt: 1, color: 'text.secondary', fontFamily: tokens.font.mono, fontSize: 10.5 }}
              >
                {selected.kind === 'gateway'
                  ? t('Gateway root')
                  : selected.kind === 'model'
                    ? t('Level 2 · Public model')
                    : selected.kind === 'strategy'
                      ? t('Level 3 · Routing')
                      : t('Level 4 · Supplier + model')}
              </Typography>
              <Stack direction="row" justifyContent="space-between" alignItems="center" spacing={1} sx={{ mt: 0.25 }}>
                <Typography variant="h4" component="h2" noWrap>
                  {selected.label}
                </Typography>
                <StatusChip label={selected.status ?? 'active'} variant="outlined" />
              </Stack>
              <Typography variant="body2" color="text.secondary" sx={{ mt: 0.5 }}>
                {selected.subtitle}
              </Typography>
              <Divider sx={{ my: 1.5 }} />
              {canManage ? (
                <Stack direction="row" spacing={1} flexWrap="wrap" useFlexGap>
                  <AppButton size="small" onClick={openEditNode}>
                    {t('Edit node')}
                  </AppButton>
                  <AppButton
                    size="small"
                    variant="outlined"
                    onClick={() => openAddNode(selected.kind === 'supplier' ? 'supplier' : defaultChildKind(selected))}
                  >
                    {selected.kind === 'supplier' ? t('Add target') : t('Add child node')}
                  </AppButton>
                  <AppButton size="small" color="error" onClick={removeSelected}>
                    {t('Remove')}
                  </AppButton>
                </Stack>
              ) : null}
            </Box>
          ) : null}
        </Box>
      )}

      <AppDialog
        open={addOpen}
        onClose={() => setAddOpen(false)}
        title={t('Add route node')}
        size="lg"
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
          {nodeKind === 'model' ? (
            <>
              <Controller
                name="modelSource"
                control={nodeForm.control}
                render={({ field }) => (
                  <AppSelect
                    {...field}
                    label={t('Model source')}
                    options={[
                      { value: 'configured', label: t('Configured model') },
                      { value: 'custom', label: t('Custom model name') },
                    ]}
                  />
                )}
              />
              {nodeModelSource === 'configured' ? (
                <Controller
                  name="modelId"
                  control={nodeForm.control}
                  rules={{ required: t('Select a configured model.') }}
                  render={({ field, fieldState }) => (
                    <AppSelect
                      {...field}
                      label={t('Configured model')}
                      error={fieldState.invalid}
                      helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                      options={(catalogModels.data?.items ?? []).map((model) => ({
                        value: model.id,
                        label: `${model.name} (${model.code})`,
                      }))}
                    />
                  )}
                />
              ) : (
                <>
                  <Controller
                    name="modelId"
                    control={nodeForm.control}
                    rules={{ required: t('Select a base configured model.') }}
                    render={({ field, fieldState }) => (
                      <AppSelect
                        {...field}
                        label={t('Base configured model')}
                        error={fieldState.invalid}
                        helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                        options={(catalogModels.data?.items ?? []).map((model) => ({
                          value: model.id,
                          label: `${model.name} (${model.code})`,
                        }))}
                      />
                    )}
                  />
                  <Controller
                    name="label"
                    control={nodeForm.control}
                    rules={{ required: t('Enter a public model name.') }}
                    render={({ field, fieldState }) => (
                      <AppTextField
                        {...field}
                        label={t('Public model name')}
                        error={fieldState.invalid}
                        helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                        autoFocus
                      />
                    )}
                  />
                </>
              )}
              <Controller
                name="subtitle"
                control={nodeForm.control}
                render={({ field }) => <AppTextField {...field} label={t('Description')} />}
              />
            </>
          ) : nodeKind === 'strategy' ? (
            <>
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
                    options={strategyOptions.map((value) => ({
                      value,
                      label: t(value),
                    }))}
                  />
                )}
              />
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
            </>
          ) : (
            <>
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
              <Controller
                name="modelId"
                control={nodeForm.control}
                rules={{ required: t('Select a model.') }}
                render={({ field, fieldState }) => (
                  <AppSelect
                    {...field}
                    label={t('Upstream model')}
                    error={fieldState.invalid}
                    helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                    options={nodeModels(nodeSupplierId).map((model) => ({
                      value: model.id,
                      label: `${model.name} (${model.code})`,
                    }))}
                  />
                )}
              />
            </>
          )}
        </Stack>
      </AppDialog>
      <AppDialog
        open={editOpen}
        onClose={() => setEditOpen(false)}
        title={t('Edit route node')}
        size="lg"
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
          {selected?.kind === 'supplier' ? (
            <>
              <Controller
                name="supplierId"
                control={editForm.control}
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
              <Controller
                name="modelId"
                control={editForm.control}
                rules={{ required: t('Select a model.') }}
                render={({ field, fieldState }) => (
                  <AppSelect
                    {...field}
                    label={t('Upstream model')}
                    error={fieldState.invalid}
                    helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                    options={nodeModels(editSupplierId).map((model) => ({
                      value: model.id,
                      label: `${model.name} (${model.code})`,
                    }))}
                  />
                )}
              />
            </>
          ) : (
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
          )}
          {selected?.kind !== 'supplier' ? (
            <Controller
              name="subtitle"
              control={editForm.control}
              render={({ field }) => <AppTextField {...field} label={t('Description')} />}
            />
          ) : null}
          {selected?.kind === 'strategy' ? (
            <Controller
              name="strategy"
              control={editForm.control}
              render={({ field }) => (
                <AppSelect
                  {...field}
                  label={t('Routing strategy')}
                  options={strategyOptions.map((value) => ({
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
        size="lg"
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
                const routeDefinitionId = modelNode?.routeId ?? data?.routeId
                if (!modelNode?.modelId || !organization || !routeDefinitionId) {
                  showSnackbar(t('Select a model and organization with a published route.'), 'error')
                  return
                }
                const result = await simulate.mutateAsync(
                  routeSimulationRequest(values, routeDefinitionId, modelNode.modelId, organization.id),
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
              <Typography variant="h4" component="h3">{t('Matched path')}</Typography>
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
        title={t('Publish the enterprise route graph?')}
        description={t(
          'The enterprise route graph will be validated, audited and published for every employee and workload that uses these models. Personal routes are not changed. You can roll back from Config releases.',
        )}
        confirmLabel={t('Publish graph')}
        loading={publish.isPending || save.isPending || validate.isPending}
        onConfirm={async () => {
          try {
            const savedRoutes = await persistDraft()
            if (!savedRoutes) return
            if (savedRoutes.length === 0) {
              showSnackbar(t('Add a public model before publishing the route graph.'), 'error')
              return
            }
            for (const saved of savedRoutes) {
              await publish.mutateAsync({
                id: saved.id,
                ...routePublishRequest(saved.version),
              })
            }
            setPublishOpen(false)
            showSnackbar(t('Route graph published.'))
          } catch (error: unknown) {
            showSnackbar(error instanceof Error ? error.message : t('The route graph could not be published.'), 'error')
          }
        }}
      />
    </>
  )
}

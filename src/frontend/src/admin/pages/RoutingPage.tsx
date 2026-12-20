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
import { useForm, Controller } from 'react-hook-form'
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
import type { DagNode, OrganizationView, QueryPage, RouteGraphView } from '../../shared/api/view-models'
import { routePublishRequest, routeSimulationRequest } from '../../shared/api/payloads'

export function RoutingPage() {
  const { t } = useI18n()

  const [nodes, setNodes] = useState<DagNode[]>([])
  const [edges, setEdges] = useState<RouteGraphView['edges']>([])
  const [selected, setSelected] = useState<DagNode | null>(null)
  const [addOpen, setAddOpen] = useState(false)
  const [simulateOpen, setSimulateOpen] = useState(false)
  const [publishOpen, setPublishOpen] = useState(false)
  const [simulation, setSimulation] = useState<{ path: string[]; final: string; reason: string } | null>(null)
  const [autoHealthCheck, setAutoHealthCheck] = useState(true)
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<RouteGraphView>(
    queryKeys.admin('routing'),
    '/api/v1/admin/routing',
  )
  const organizations = useApiQuery<QueryPage<OrganizationView>>(
    queryKeys.admin('organizations'),
    '/api/v1/admin/organizations',
  )
  const publish = useApiMutation<ReturnType<typeof routePublishRequest> & { id: string }>({
    path: (body) => `/api/v1/admin/routing/${(body as { id?: string }).id}/publish`,
    method: 'POST',
    invalidate: [queryKeys.admin('routing')],
  })
  const simulate = useApiMutation<
    ReturnType<typeof routeSimulationRequest>,
    { pathNodeIds: string[]; finalModelId?: string | null; finalSupplierId?: string | null; explanation: string }
  >({ path: '/api/v1/admin/routing/simulate', method: 'POST' })
  const simulator = useForm<SimulateRouteFormValues>({
    resolver: zodResolver(simulateRouteSchema),
    defaultValues: { model: 'aurora-4.1', organization: 'Platform Engineering', tags: 'core,region:cn-east' },
  })
  const nodeForm = useForm<{ kind: DagNode['kind']; label: string; subtitle: string }>({
    defaultValues: { kind: 'model', label: '', subtitle: '' },
  })
  const issues = useMemo(
    () => validateDag(nodes.length ? nodes : (data?.nodes ?? []), edges.length ? edges : (data?.edges ?? [])),
    [nodes, edges, data],
  )

  const activeNodes = nodes.length ? nodes : (data?.nodes ?? [])
  const activeEdges = edges.length ? edges : (data?.edges ?? [])

  const addNode = (values: { kind: DagNode['kind']; label: string; subtitle: string }) => {
    const id = `${values.kind}-${activeNodes.length + 1}-${values.label.toLowerCase().replaceAll(/[^a-z0-9]+/g, '-')}`
    const node: DagNode = {
      id,
      kind: values.kind,
      label: values.label,
      subtitle: values.subtitle,
      status: 'active',
      metric: 'new',
    }
    setNodes([...activeNodes, node])
    setEdges([...activeEdges, { id: `edge-${id}`, source: selected?.id ?? 'gateway', target: id, weight: 50 }])
    setAddOpen(false)
    nodeForm.reset()
    showSnackbar(
      t('{kind} node added. Review and validate before publishing.', {
        kind: `${values.kind[0].toUpperCase()}${values.kind.slice(1)}`,
      }),
    )
  }

  return (
    <>
      <PageHeader
        title={t('Routing & reliability')}
        description={t(
          'Edit the complete enterprise topology, validate decisions and simulate a request before publishing.',
        )}
        meta={
          <Stack direction="row" spacing={1} alignItems="center">
            <StatusChip label={data?.published ? t('Published') : t('Draft')} />
            <Typography variant="caption" color="text.secondary">
              {t('Version')}
              {data?.version ?? '—'}
            </Typography>
          </Stack>
        }
        actions={
          <>
            <AppButton variant="outlined" onClick={() => setAddOpen(true)}>
              {t('Add node')}
            </AppButton>
            <AppButton
              variant="outlined"
              onClick={() => {
                setSimulateOpen(true)
                setSimulation(null)
              }}
            >
              {t('Simulate request')}
            </AppButton>
            <AppButton
              variant="outlined"
              onClick={() => {
                const result = validateDag(activeNodes, activeEdges)
                showSnackbar(
                  result.length ? result[0].message : 'Route graph is valid and ready to publish.',
                  result.length ? 'error' : 'success',
                )
              }}
            >
              {t('Validate')}
            </AppButton>
            <AppButton variant="contained" onClick={() => setPublishOpen(true)}>
              {t('Publish')}
            </AppButton>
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
                <AppSelect
                  label={t('Retries')}
                  value={String(data.reliability.retries)}
                  onChange={() => undefined}
                  options={['0', '1', '2', '3'].map((value) => ({ value, label: value }))}
                  sx={{ width: 90 }}
                />
                <AppTextField
                  label={t('Connect timeout (s)')}
                  value={data.reliability.connectionTimeout}
                  type="number"
                  onChange={() => undefined}
                  sx={{ width: 150 }}
                />
                <AppTextField
                  label={t('First token (s)')}
                  value={data.reliability.firstTokenTimeout}
                  type="number"
                  onChange={() => undefined}
                  sx={{ width: 140 }}
                />
                <AppSwitch checked={autoHealthCheck} onChange={setAutoHealthCheck} label={t('Auto health checks')} />
                <Typography variant="caption" color="text.secondary">
                  {t('Circuit breaker')}
                  {data.reliability.circuitBreaker}% · {data.reliability.degradation}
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
                  <Stack direction="row" spacing={1}>
                    <AppButton
                      size="small"
                      onClick={() =>
                        showSnackbar(
                          t(
                            'Node inspector opened. Weight, priority and conditions are editable in the configuration release draft.',
                          ),
                        )
                      }
                    >
                      {t('Edit conditions')}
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
          <Controller
            name="label"
            control={nodeForm.control}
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
          'Version {version} will be validated, audited and released to the configured scope. You can roll back from Config releases.',
          { version: data?.version ?? t('Draft') },
        )}
        confirmLabel={t('Publish graph')}
        loading={publish.isPending}
        onConfirm={async () => {
          if (!data?.routeId) {
            showSnackbar(t('No published route is available to version.'), 'error')
            return
          }
          await publish.mutateAsync({
            id: data.routeId,
            ...routePublishRequest(Number(data.version.replace('v', '')) || 0),
          })
          setPublishOpen(false)
          showSnackbar(t('Route graph published.'))
        }}
      />
      {issues.length ? (
        <Box sx={{ mt: 2 }}>
          <Typography variant="body2" color="error.main">
            {issues[0].message}
          </Typography>
        </Box>
      ) : null}
    </>
  )
}

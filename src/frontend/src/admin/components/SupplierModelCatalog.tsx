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

import { useState } from 'react'
import { useForm, Controller } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import SyncOutlinedIcon from '@mui/icons-material/SyncOutlined'
import Avatar from '@mui/material/Avatar'
import Box from '@mui/material/Box'
import Divider from '@mui/material/Divider'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { AppButton } from '../../components/ui/AppButton'
import { AppCheckboxGroup } from '../../components/ui/AppCheckboxGroup'
import { AppDataGrid, type GridColDef } from '../../components/ui/AppDataGrid'
import { AppDialog } from '../../components/ui/AppDialog'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppSwitch } from '../../components/ui/AppSwitch'
import { AppTextField } from '../../components/ui/AppTextField'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { PageHeader } from '../../components/ui/PageHeader'
import { StatusChip } from '../../components/ui/StatusChip'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import { DetailDrawer } from '../../shared/components/DetailDrawer'
import { FilterBar } from '../../shared/components/FilterBar'
import { Panel } from '../../shared/components/Panel'
import { useApiMutation, useApiQuery } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { modelRequest, modelStatusRequest, supplierRequest } from '../../shared/api/payloads'
import type { ModelView, QueryPage, SupplierView } from '../../shared/api/view-models'
import { compact, formatDate, money, number, percent } from '../../shared/format'
import { supplierModelSchema, type SupplierModelFormValues } from '../../shared/forms/schemas'
import { useI18n } from '../../shared/i18n'

type CatalogRow =
  | { kind: 'supplier'; id: string; supplier: SupplierView; modelCount: number }
  | { kind: 'model'; id: string; model: ModelView }

type CatalogDialog =
  { mode: 'create' } | { mode: 'model'; supplier: SupplierView } | { mode: 'edit-model'; model: ModelView }

type ModelsDevPreview = {
  previewId: string
  newSupplierCount: number
  newModelCount: number
  updatedPriceCount: number
  warnings: string[]
}

const emptyCatalog: SupplierModelFormValues = {
  name: '',
  supplierProtocol: 'openai',
  protocol: 'openai',
  modelName: '',
  endpoint: '',
  region: '',
  credential: '',
  code: '',
  contextLength: 128000,
  capabilities: ['text'],
  inputPrice: 0,
  outputPrice: 0,
  currency: 'CNY',
  status: 'active',
}

const capabilityLabels: Record<string, string> = {
  text: 'Text',
  vision: 'Multimodal',
  tools: 'Tools',
  'structured-output': 'Structured output',
  embedding: 'Embedding',
  rerank: 'Rerank',
  audio: 'Audio',
}

const protocolLabels = {
  openai: 'OpenAI Chat Completions',
  'openai-responses': 'OpenAI Responses',
  anthropic: 'Anthropic Messages',
}

export function SupplierModelCatalog() {
  const { t } = useI18n()
  const { showSnackbar } = useSnackbar()
  const [search, setSearch] = useState('')
  const [health, setHealth] = useState('')
  const [status, setStatus] = useState('')
  const [grouped, setGrouped] = useState(true)
  const [dialog, setDialog] = useState<CatalogDialog | null>(null)
  const [selectedSupplier, setSelectedSupplier] = useState<SupplierView | null>(null)
  const [preview, setPreview] = useState<ModelsDevPreview | null>(null)
  const [lastSyncedAt, setLastSyncedAt] = useState<string | null>(null)

  const suppliers = useApiQuery<QueryPage<SupplierView>>(
    queryKeys.admin('suppliers'),
    '/api/v1/admin/suppliers?page=1&pageSize=100',
  )
  const models = useApiQuery<QueryPage<ModelView>>(
    queryKeys.admin('models'),
    '/api/v1/admin/models?page=1&pageSize=100',
  )
  const supplierMutation = useApiMutation<ReturnType<typeof supplierRequest>, { id: string }>({
    path: '/api/v1/admin/suppliers',
    method: 'POST',
    invalidate: [queryKeys.admin('suppliers')],
  })
  const modelMutation = useApiMutation<ReturnType<typeof modelRequest>, { id: string }>({
    path: '/api/v1/admin/models',
    method: 'POST',
    invalidate: [queryKeys.admin('models'), queryKeys.admin('suppliers')],
  })
  const updateModelMutation = useApiMutation<ReturnType<typeof modelRequest> & { id: string }, { id: string }>({
    path: (body) => `/api/v1/admin/models/${body.id}`,
    method: 'PUT',
    invalidate: [queryKeys.admin('models'), queryKeys.admin('suppliers')],
  })
  const statusMutation = useApiMutation<ReturnType<typeof modelStatusRequest> & { id: string }>({
    path: (body) => `/api/v1/admin/models/${body.id}/status`,
    method: 'POST',
    invalidate: [queryKeys.admin('models'), queryKeys.admin('suppliers')],
  })
  const previewMutation = useApiMutation<{ sourceUrl: null; supplierNames: null }, ModelsDevPreview>({
    path: '/api/v1/admin/models/models-dev/preview',
    method: 'POST',
  })
  const importMutation = useApiMutation<{
    previewId: string
    preserveCustomOverrides: boolean
  }>({
    path: '/api/v1/admin/models/models-dev/import',
    method: 'POST',
    invalidate: [queryKeys.admin('models'), queryKeys.admin('suppliers')],
  })
  const testMutation = useApiMutation<{ id: string }>({
    path: (body) => `/api/v1/admin/suppliers/${body.id}/test`,
    method: 'POST',
    invalidate: [queryKeys.admin('suppliers')],
  })
  const form = useForm<SupplierModelFormValues>({
    resolver: zodResolver(supplierModelSchema),
    defaultValues: emptyCatalog,
  })

  const normalizedSearch = search.trim().toLowerCase()
  const supplierItems = suppliers.data?.items ?? []
  const modelItems = models.data?.items ?? []
  const supplierMatches = (supplier: SupplierView) =>
    !normalizedSearch ||
    `${supplier.name} ${supplier.region} ${supplier.protocol}`.toLowerCase().includes(normalizedSearch)
  const modelMatches = (model: ModelView) =>
    (!normalizedSearch ||
      `${model.name} ${model.code} ${model.supplierName} ${model.capabilities.join(' ')}`
        .toLowerCase()
        .includes(normalizedSearch)) &&
    (!status || model.status === status)
  const visibleSuppliers = supplierItems.filter(
    (supplier) => (!health || supplier.health === health) && supplierMatches(supplier),
  )
  const visibleSupplierIds = new Set(visibleSuppliers.map((supplier) => supplier.id))
  const visibleModels = modelItems.filter((model) => visibleSupplierIds.has(model.supplierId) && modelMatches(model))
  const displayedSuppliers = visibleSuppliers.filter((supplier) => {
    const supplierModels = modelItems.filter((model) => model.supplierId === supplier.id)
    if (!normalizedSearch && !status) return true
    if (!status && supplierMatches(supplier) && supplierModels.length > 0) return true
    return visibleModels.some((model) => model.supplierId === supplier.id)
  })
  const rows: CatalogRow[] = grouped
    ? displayedSuppliers.flatMap((supplier) => {
        const supplierModels = visibleModels.filter((model) => model.supplierId === supplier.id)
        return [
          {
            kind: 'supplier',
            id: supplier.id,
            supplier,
            modelCount: supplierModels.length,
          },
          ...supplierModels.map((model) => ({ kind: 'model', id: model.id, model }) as CatalogRow),
        ]
      })
    : visibleModels.map((model) => ({ kind: 'model', id: model.id, model }))

  const openCreate = () => {
    form.reset(emptyCatalog)
    setDialog({ mode: 'create' })
  }
  const openModel = (supplier?: SupplierView, model?: ModelView) => {
    form.reset({
      ...emptyCatalog,
      name: model?.supplierName ?? supplier?.name ?? '',
      supplierProtocol: supplier?.protocol ?? model?.protocol ?? 'openai',
      protocol: model?.protocol ?? supplier?.protocol ?? 'openai',
      modelName: model?.name ?? '',
      endpoint: 'https://supplier.invalid',
      region: supplier?.region ?? 'not-applicable',
      code: model?.code ?? '',
      contextLength: model?.contextLength ?? 128000,
      capabilities: model?.capabilities ?? ['text'],
      inputPrice: model?.inputPrice ?? 0,
      outputPrice: model?.outputPrice ?? 0,
      currency:
        model.currency === 'USD' || model.currency === 'EUR' || model.currency === 'CNY' ? model.currency : 'CNY',
      status: model?.status ?? 'active',
    })
    setSelectedSupplier(null)
    setDialog(model ? { mode: 'edit-model', model } : { mode: 'model', supplier: supplier! })
  }
  const save = form.handleSubmit(async (values) => {
    if (!dialog) return
    try {
      if (dialog.mode === 'create') {
        const supplier = await supplierMutation.mutateAsync(supplierRequest({ ...values, protocol: values.supplierProtocol }))
        await modelMutation.mutateAsync(modelRequest({ ...values, name: values.modelName, supplierId: supplier.id }))
        showSnackbar(t('Supplier and model created.'))
      } else if (dialog.mode === 'model') {
        await modelMutation.mutateAsync(modelRequest({ ...values, name: values.modelName, supplierId: dialog.supplier.id }))
        showSnackbar(t('Model created.'))
      } else {
        await updateModelMutation.mutateAsync({
          ...modelRequest({ ...values, name: values.modelName, supplierId: dialog.model.supplierId }),
          id: dialog.model.id,
        })
        showSnackbar(t('Model updated.'))
      }
      setDialog(null)
    } catch (error) {
      showSnackbar(
        error instanceof Error ? error.message : t('The request could not be completed. Please try again.'),
        'error',
      )
    }
  })

  const healthLabel = (value: 'healthy' | 'degraded' | 'unhealthy') =>
    t(value === 'healthy' ? 'Healthy' : value === 'degraded' ? 'Degraded' : 'Unhealthy')
  const columns: GridColDef<CatalogRow>[] = [
    {
      field: 'catalog',
      headerName: t('Supplier / model'),
      width: 280,
      renderCell: ({ row }) =>
        row.kind === 'supplier' ? (
          <Stack direction="row" spacing={1.5} alignItems="center">
            <Avatar
              sx={{
                width: 32,
                height: 32,
                bgcolor: 'primary.main',
                fontSize: 14,
              }}
            >
              {row.supplier.name.slice(0, 1).toUpperCase()}
            </Avatar>
            <Box>
              <Typography variant="body2" fontWeight={600}>
                {row.supplier.name}
              </Typography>
              <Typography variant="caption" color="text.secondary">
                {t(protocolLabels[row.supplier.protocol])} · {row.supplier.region}
              </Typography>
            </Box>
          </Stack>
        ) : (
          <Stack sx={{ pl: 5 }}>
            <Typography variant="body2">{row.model.name}</Typography>
            <Typography variant="caption" color="text.secondary">
              {row.model.code} · {row.model.status === 'active' ? t('Enabled') : t('Disabled')}
            </Typography>
          </Stack>
        ),
    },
    {
      field: 'upstream',
      headerName: t('Actual model ID'),
      width: 190,
      renderCell: ({ row }) =>
        row.kind === 'supplier' ? (
          <Typography variant="body2" color="text.secondary">
            {t('{count} models').replace('{count}', number(row.modelCount))}
          </Typography>
        ) : (
          <Typography variant="body2">{row.model.code}</Typography>
        ),
    },
    {
      field: 'protocol',
      headerName: t('Protocol'),
      width: 210,
      renderCell: ({ row }) => (row.kind === 'model' ? t(protocolLabels[row.model.protocol]) : null),
    },
    {
      field: 'capabilities',
      headerName: t('Capabilities'),
      width: 230,
      renderCell: ({ row }) =>
        row.kind === 'model' ? (
          <Stack direction="row" spacing={0.5} flexWrap="wrap">
            {row.model.capabilities.map((capability) => (
              <StatusChip
                key={capability}
                label={t(capabilityLabels[capability] ?? capability)}
                tone="info"
                variant="outlined"
              />
            ))}
          </Stack>
        ) : null,
    },
    {
      field: 'context',
      headerName: t('Context'),
      width: 110,
      renderCell: ({ row }) => (row.kind === 'model' ? `${compact(row.model.contextLength)}k` : null),
    },
    {
      field: 'price',
      headerName: t('Input / output price'),
      width: 210,
      renderCell: ({ row }) =>
        row.kind === 'model' ? (
          <Typography variant="body2">
            {money(row.model.inputPrice, row.model.currency)} / {money(row.model.outputPrice, row.model.currency)}
          </Typography>
        ) : null,
    },
    {
      field: 'metrics',
      headerName: t('Health & performance'),
      width: 250,
      renderCell: ({ row }) =>
        row.kind === 'supplier' ? (
          <Stack direction="row" spacing={1.5} alignItems="center" flexWrap="wrap">
            <StatusChip label={healthLabel(row.supplier.health)} />
            {row.supplier.requests > 0 ? (
              <Typography variant="caption" color="text.secondary">
                {t('{requests} requests · {latency} ms')
                  .replace('{requests}', compact(row.supplier.requests))
                  .replace('{latency}', number(row.supplier.latency))}
              </Typography>
            ) : null}
          </Stack>
        ) : (
          <Stack direction="row" spacing={1.5} alignItems="center" flexWrap="wrap">
            <StatusChip label={healthLabel(row.model.health)} />
            <Typography variant="caption" color="text.secondary">
              {t('{rate} success · {latency} ms')
                .replace('{rate}', percent(row.model.successRate, 2))
                .replace('{latency}', number(row.model.latency))}
            </Typography>
          </Stack>
        ),
    },
    {
      field: 'actions',
      headerName: t('Status / actions'),
      width: 250,
      sortable: false,
      renderCell: ({ row }) =>
        row.kind === 'supplier' ? (
          <Stack direction="row" spacing={1}>
            <AppButton size="small" onClick={() => setSelectedSupplier(row.supplier)}>
              {t('Configure')}
            </AppButton>
            <AppButton size="small" onClick={() => openModel(row.supplier)}>
              {t('Add model')}
            </AppButton>
          </Stack>
        ) : (
          <Stack direction="row" spacing={1} alignItems="center">
            <AppSwitch
              checked={row.model.status === 'active'}
              onChange={(checked) => {
                void statusMutation
                  .mutateAsync({
                    id: row.model.id,
                    ...modelStatusRequest(checked),
                  })
                  .then(() => showSnackbar(t(checked ? 'Model enabled.' : 'Model disabled.')))
                  .catch((error: unknown) =>
                    showSnackbar(error instanceof Error ? error.message : t('Please try again.'), 'error'),
                  )
              }}
              inputProps={{ 'aria-label': `${row.model.name} ${t('Status')}` }}
            />
            <AppButton size="small" onClick={() => openModel(undefined, row.model)}>
              {t('Configure')}
            </AppButton>
          </Stack>
        ),
    },
  ]

  const isLoading = suppliers.isLoading || models.isLoading
  const isError = suppliers.isError || models.isError

  return (
    <>
      <PageHeader
        title={t('Suppliers & models')}
        description={t(
          'Configure supplier connections and their models in one place. models.dev provides the initial catalog template; custom settings always take precedence.',
        )}
        actions={
          <>
            <AppButton
              variant="outlined"
              startIcon={<SyncOutlinedIcon />}
              loading={previewMutation.isPending}
              onClick={async () => {
                try {
                  setPreview(
                    await previewMutation.mutateAsync({
                      sourceUrl: null,
                      supplierNames: null,
                    }),
                  )
                } catch (error) {
                  showSnackbar(error instanceof Error ? error.message : t('Please try again.'), 'error')
                }
              }}
            >
              {t('Sync models.dev')}
            </AppButton>
            <AppButton variant="contained" onClick={openCreate}>
              {t('Add supplier & model')}
            </AppButton>
          </>
        }
        meta={
          <Typography variant="caption" color="text.secondary">
            {lastSyncedAt
              ? t('Last synced: {time}').replace('{time}', formatDate(lastSyncedAt))
              : t('Last synced: not yet in this session')}
          </Typography>
        }
      />
      <Panel
        title={t('Supplier & model catalog')}
        description={t(
          'Models are grouped under their supplier. Configure the connection once, then maintain each upstream model below it.',
        )}
        bodySx={{ p: 0 }}
        actions={
          <Stack direction="row" spacing={1}>
            <AppButton size="small" variant={grouped ? 'contained' : 'outlined'} onClick={() => setGrouped(true)}>
              {t('Grouped by supplier')}
            </AppButton>
            <AppButton size="small" variant={!grouped ? 'contained' : 'outlined'} onClick={() => setGrouped(false)}>
              {t('Unified list')}
            </AppButton>
          </Stack>
        }
      >
        <Box sx={{ px: { xs: 2, sm: 2.5 }, py: 2 }}>
          <FilterBar
            search={search}
            onSearchChange={setSearch}
            searchLabel={t('Supplier, model, ID or capability')}
            filters={[
              {
                name: 'health',
                label: t('Health'),
                value: health,
                onChange: setHealth,
                options: [
                  { value: 'healthy', label: t('Healthy') },
                  { value: 'degraded', label: t('Degraded') },
                  { value: 'unhealthy', label: t('Unhealthy') },
                ],
              },
              {
                name: 'status',
                label: t('Model status'),
                value: status,
                onChange: setStatus,
                options: [
                  { value: 'active', label: t('Active') },
                  { value: 'maintenance', label: t('Maintenance') },
                  { value: 'disabled', label: t('Disabled') },
                ],
              },
            ]}
          />
        </Box>
        {isLoading ? (
          <LoadingState />
        ) : isError ? (
          <ErrorState
            onRetry={() => {
              void suppliers.refetch()
              void models.refetch()
            }}
          />
        ) : (
          <AppDataGrid
            rows={rows}
            columns={columns}
            getRowId={(row) => `${row.kind}-${row.id}`}
            getRowClassName={(params) => (String(params.id).startsWith('supplier-') ? 'supplier-group-row' : '')}
            rowHeight={54}
            sx={{
              '& .supplier-group-row': {
                bgcolor: 'background.default',
                '& .MuiDataGrid-cell': { borderTop: 1, borderColor: 'divider' },
              },
            }}
          />
        )}
      </Panel>

      <AppDialog
        open={Boolean(dialog)}
        onClose={() => setDialog(null)}
        title={
          dialog?.mode === 'create'
            ? t('Add supplier & model')
            : dialog?.mode === 'edit-model'
              ? t('Configure model')
              : t('Add model')
        }
        description={
          dialog?.mode === 'create' ? t('Create the supplier connection and its first model in one step.') : undefined
        }
        maxWidth="md"
        actions={
          <>
            <AppButton color="inherit" onClick={() => setDialog(null)}>
              {t('Cancel')}
            </AppButton>
            <AppButton
              variant="contained"
              loading={supplierMutation.isPending || modelMutation.isPending || updateModelMutation.isPending}
              onClick={() => void save()}
            >
              {dialog?.mode === 'edit-model' ? t('Save model') : t('Save supplier & model')}
            </AppButton>
          </>
        }
      >
        <Stack component="form" spacing={3} sx={{ pt: 1 }}>
          {dialog?.mode === 'create' ? (
            <Stack spacing={2.5}>
              <Typography variant="h3" component="h3">
                {t('Supplier connection')}
              </Typography>
              <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
                <Controller
                  name="name"
                  control={form.control}
                  render={({ field, fieldState }) => (
                    <AppTextField
                      {...field}
                      label={t('Supplier name')}
                      error={fieldState.invalid}
                      helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                    />
                  )}
                />
                <Controller
                  name="supplierProtocol"
                  control={form.control}
                  render={({ field, fieldState }) => (
                    <AppSelect
                      {...field}
                      label={t('Protocol')}
                      error={fieldState.invalid}
                      options={Object.entries(protocolLabels).map(([value, label]) => ({ value, label: t(label) }))}
                    />
                  )}
                />
              </Stack>
              <Controller
                name="endpoint"
                control={form.control}
                render={({ field, fieldState }) => (
                  <AppTextField
                    {...field}
                    label={t('Endpoint')}
                    error={fieldState.invalid}
                    helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                  />
                )}
              />
              <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
                <Controller
                  name="region"
                  control={form.control}
                  render={({ field, fieldState }) => (
                    <AppTextField
                      {...field}
                      label={t('Region')}
                      error={fieldState.invalid}
                      helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                    />
                  )}
                />
                <Controller
                  name="credential"
                  control={form.control}
                  render={({ field, fieldState }) => (
                    <AppTextField
                      {...field}
                      label={t('Credential or managed reference')}
                      type="password"
                      error={fieldState.invalid}
                      helperText={
                        fieldState.error?.message
                          ? t(fieldState.error.message)
                          : 'Write-only. Leave blank to use an existing managed reference.'
                      }
                    />
                  )}
                />
              </Stack>
            </Stack>
          ) : null}
          <Divider />
          <Stack spacing={2.5}>
            <Typography variant="h3" component="h3">
              {t('Model mapping')}
            </Typography>
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
              <Controller
                name="modelName"
                control={form.control}
                render={({ field, fieldState }) => (
                  <AppTextField
                    {...field}
                    label={t('Logical model name')}
                    error={fieldState.invalid}
                    helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                  />
                )}
              />
              <Controller
                name="code"
                control={form.control}
                render={({ field, fieldState }) => (
                  <AppTextField
                    {...field}
                    label={t('Actual model ID')}
                    error={fieldState.invalid}
                    helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                  />
                )}
              />
            </Stack>
            <Controller
              name="protocol"
              control={form.control}
              render={({ field }) => (
                <AppSelect
                  {...field}
                  label={t('Protocol')}
                  options={Object.entries(protocolLabels).map(([value, label]) => ({ value, label: t(label) }))}
                />
              )}
            />
            <Controller
              name="contextLength"
              control={form.control}
              render={({ field, fieldState }) => (
                <AppTextField
                  {...field}
                  label={t('Context length')}
                  type="number"
                  error={fieldState.invalid}
                  onChange={(event) => field.onChange(Number(event.target.value))}
                />
              )}
            />
            <Controller
              name="capabilities"
              control={form.control}
              render={({ field, fieldState }) => (
                <AppCheckboxGroup
                  {...field}
                  label={t('Capabilities')}
                  value={field.value}
                  onChange={field.onChange}
                  error={fieldState.invalid}
                  options={Object.entries(capabilityLabels).map(([value, label]) => ({ value, label: t(label) }))}
                />
              )}
            />
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
              <Controller
                name="inputPrice"
                control={form.control}
                render={({ field }) => (
                  <AppTextField
                    {...field}
                    label={t('Input price / 1M')}
                    type="number"
                    onChange={(event) => field.onChange(Number(event.target.value))}
                  />
                )}
              />
              <Controller
                name="outputPrice"
                control={form.control}
                render={({ field }) => (
                  <AppTextField
                    {...field}
                    label={t('Output price / 1M')}
                    type="number"
                    onChange={(event) => field.onChange(Number(event.target.value))}
                  />
                )}
              />
              <Controller
                name="currency"
                control={form.control}
                render={({ field }) => (
                  <AppSelect
                    {...field}
                    label={t('Currency')}
                    options={['CNY', 'USD', 'EUR'].map((value) => ({
                      value,
                      label: value,
                    }))}
                  />
                )}
              />
            </Stack>
          </Stack>
        </Stack>
      </AppDialog>

      <AppDialog
        open={Boolean(preview)}
        onClose={() => setPreview(null)}
        title={t('models.dev import preview')}
        description={t(
          'Review the catalog changes before applying them. Custom endpoint, credential, mapping, price and status overrides will be preserved.',
        )}
        actions={
          <>
            <AppButton color="inherit" onClick={() => setPreview(null)}>
              {t('Cancel')}
            </AppButton>
            <AppButton
              variant="contained"
              loading={importMutation.isPending}
              onClick={async () => {
                if (!preview) return
                try {
                  await importMutation.mutateAsync({
                    previewId: preview.previewId,
                    preserveCustomOverrides: true,
                  })
                  setLastSyncedAt(new Date().toISOString())
                  setPreview(null)
                  showSnackbar(t('models.dev catalog synchronized.'))
                } catch (error) {
                  showSnackbar(error instanceof Error ? error.message : t('Please try again.'), 'error')
                }
              }}
            >
              {t('Apply updates')}
            </AppButton>
          </>
        }
      >
        {preview ? (
          <Stack spacing={2} sx={{ pt: 1 }}>
            <Stack direction="row" spacing={2} flexWrap="wrap">
              <StatusChip
                label={t('{count} new suppliers').replace('{count}', number(preview.newSupplierCount))}
                tone="info"
              />
              <StatusChip
                label={t('{count} new models').replace('{count}', number(preview.newModelCount))}
                tone="info"
              />
              <StatusChip
                label={t('{count} price updates').replace('{count}', number(preview.updatedPriceCount))}
                tone="warning"
              />
            </Stack>
            {preview.warnings.map((warning) => (
              <Typography key={warning} variant="body2" color="text.secondary">
                {warning}
              </Typography>
            ))}
          </Stack>
        ) : null}
      </AppDialog>

      <DetailDrawer
        open={Boolean(selectedSupplier)}
        onClose={() => setSelectedSupplier(null)}
        title={selectedSupplier?.name ?? t('Supplier')}
        subtitle={selectedSupplier?.endpoint}
        actions={
          selectedSupplier ? (
            <>
              <AppButton
                variant="outlined"
                loading={testMutation.isPending}
                onClick={async () => {
                  try {
                    await testMutation.mutateAsync({ id: selectedSupplier.id })
                    showSnackbar(t('Connection test completed successfully.'))
                  } catch (error) {
                    showSnackbar(error instanceof Error ? error.message : t('Please try again.'), 'error')
                  }
                }}
              >
                {t('Test connection')}
              </AppButton>
              <AppButton variant="contained" onClick={() => openModel(selectedSupplier)}>
                {t('Add model')}
              </AppButton>
            </>
          ) : null
        }
      >
        {selectedSupplier ? (
          <Stack spacing={2}>
            <Stack direction="row" spacing={1} flexWrap="wrap">
              <StatusChip label={t(protocolLabels[selectedSupplier.protocol])} tone="info" />
              <StatusChip label={healthLabel(selectedSupplier.health)} />
              <StatusChip
                label={
                  selectedSupplier.credentialStatus === 'configured'
                    ? t('Configured')
                    : selectedSupplier.credentialStatus === 'reference'
                      ? 'Managed reference'
                      : t('Missing')
                }
                tone={selectedSupplier.credentialStatus === 'missing' ? 'error' : 'success'}
                variant="outlined"
              />
            </Stack>
            <Typography variant="body2">
              {t('Region:')} {selectedSupplier.region}
            </Typography>
            <Typography variant="body2">
              {t('Credential custody:')}{' '}
              {selectedSupplier.credentialStatus === 'reference' ? 'Managed reference' : t('Encrypted by Anex')}
            </Typography>
            <Typography variant="body2">
              {t('Models:')} {number(selectedSupplier.models)}
            </Typography>
            <Typography variant="body2" color="text.secondary">
              {t('Supplier credentials are write-only and are never returned to the browser.')}
            </Typography>
          </Stack>
        ) : null}
      </DetailDrawer>
    </>
  )
}

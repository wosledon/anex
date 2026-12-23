// Copyright 2026 Anex contributors
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
// http://www.apache.org/licenses/LICENSE-2.0
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// Modified for the cross-surface Anex console redesign (2026-12-20).
// Modified for models.dev supplier and model selection (2026-12-22).
// Modified for the soot and lime console redesign (2026-12-23).

import { useState } from 'react'
import { useForm, Controller } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import SyncOutlinedIcon from '@mui/icons-material/SyncOutlined'
import MoreVertOutlinedIcon from '@mui/icons-material/MoreVertOutlined'
import Avatar from '@mui/material/Avatar'
import Box from '@mui/material/Box'
import Divider from '@mui/material/Divider'
import IconButton from '@mui/material/IconButton'
import Menu from '@mui/material/Menu'
import MenuItem from '@mui/material/MenuItem'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import Alert from '@mui/material/Alert'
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
import { useAuth } from '../../shared/auth'
import { can } from '../../shared/permissions'
import { DetailDrawer } from '../../shared/components/DetailDrawer'
import { FilterBar } from '../../shared/components/FilterBar'
import { Panel } from '../../shared/components/Panel'
import { useApiMutation, useApiQuery } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { modelRequest, modelStatusRequest, supplierRequest } from '../../shared/api/payloads'
import type { ModelView, QueryPage, SupplierView } from '../../shared/api/view-models'
import { compact, formatDate, money, number } from '../../shared/format'
import { supplierModelSchema, type SupplierModelFormValues } from '../../shared/forms/schemas'
import { useI18n } from '../../shared/i18n'
import type { components } from '../../shared/api-schema'

type Schema = components['schemas']
type CatalogRow =
  | { kind: 'supplier'; id: string; supplier: SupplierView; modelCount: number }
  | { kind: 'model'; id: string; model: ModelView }

type CatalogDialog =
  { mode: 'create' } | { mode: 'model'; supplier: SupplierView } | { mode: 'edit-model'; model: ModelView }

type ModelsDevPreview = Schema['ModelsDevImportPreview']
type ModelsDevSupplier = NonNullable<ModelsDevPreview['suppliers']>[number]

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

const catalogProtocol = (value: string): SupplierModelFormValues['protocol'] | null => {
  if (value === 'openAiChatCompletions') return 'openai'
  if (value === 'openAiResponses') return 'openai-responses'
  if (value === 'anthropicMessages') return 'anthropic'
  return null
}

export function SupplierModelCatalog() {
  const { t } = useI18n()
  const { showSnackbar } = useSnackbar()
  const { user } = useAuth()
  const canManageSuppliers = can(user, 'suppliers:manage')
  const canManageModels = can(user, 'models:manage')
  const [search, setSearch] = useState('')
  const [health, setHealth] = useState('')
  const [status, setStatus] = useState('')
  const [grouped, setGrouped] = useState(true)
  const [dialog, setDialog] = useState<CatalogDialog | null>(null)
  const [selectedSupplier, setSelectedSupplier] = useState<SupplierView | null>(null)
  const [preview, setPreview] = useState<ModelsDevPreview | null>(null)
  const [createSource, setCreateSource] = useState<'catalog' | 'custom'>('catalog')
  const [catalogSuppliers, setCatalogSuppliers] = useState<ModelsDevSupplier[]>([])
  const [catalogPreview, setCatalogPreview] = useState<ModelsDevPreview | null>(null)
  const [catalogSupplierId, setCatalogSupplierId] = useState('')
  const [catalogSupplierSearch, setCatalogSupplierSearch] = useState('')
  const [catalogModelId, setCatalogModelId] = useState('')
  const [catalogSearch, setCatalogSearch] = useState('')
  const [catalogError, setCatalogError] = useState<string | null>(null)
  const [lastSyncedAt, setLastSyncedAt] = useState<string | null>(null)
  const [rowMenu, setRowMenu] = useState<{ anchor: HTMLElement; supplier: SupplierView } | null>(null)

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
  const previewMutation = useApiMutation<Schema['ModelsDevImportPreviewRequest'], ModelsDevPreview>({
    path: '/api/v1/admin/models/models-dev/preview',
    method: 'POST',
  })
  const catalogMutation = useApiMutation<Schema['ModelsDevImportPreviewRequest'], ModelsDevPreview>({
    path: '/api/v1/admin/models/models-dev/preview',
    method: 'POST',
  })
  const credentialMutation = useApiMutation<Schema['CreateSupplierCredentialRequest']>({
    path: (body) => `/api/v1/admin/suppliers/${body.supplierId}/credentials`,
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
  const modelItems = models.data?.items ?? []
  const supplierItems = (suppliers.data?.items ?? []).map((supplier) => ({
    ...supplier,
    models: modelItems.filter((model) => model.supplierId === supplier.id).length,
  }))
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

  const catalogWarningLabel = (warning: string) => {
    if (warning.startsWith('Custom endpoint, credential, mapping, price, and status overrides are preserved.')) {
      return t('Custom endpoint, credential, mapping, price, and status overrides are preserved.')
    }
    const omitted = warning.match(/^(\d+) providers without a supported API endpoint/)
    if (omitted) {
      return t('{count} providers without a supported API endpoint were omitted. Add them as custom suppliers.')
        .replace('{count}', omitted[1])
    }
    return warning
  }

  const loadCatalogSuppliers = async () => {
    setCatalogError(null)
    try {
      const result = await catalogMutation.mutateAsync({ sourceUrl: null, supplierNames: null, page: 1, pageSize: 50 })
      setCatalogSuppliers(result.suppliers ?? [])
      setCatalogPreview(result)
    } catch (error: unknown) {
      setCatalogError(error instanceof Error ? error.message : t('The models.dev catalog could not be loaded.'))
    }
  }

  const loadCatalogModels = async (supplierId: string, search: string) => {
    if (!supplierId) return
    setCatalogError(null)
    try {
      const result = await catalogMutation.mutateAsync({
        sourceUrl: null,
        supplierNames: [supplierId],
        modelSearch: search,
        page: 1,
        pageSize: 50,
      })
      setCatalogPreview(result)
    } catch (error: unknown) {
      setCatalogError(error instanceof Error ? error.message : t('The models.dev models could not be loaded.'))
    }
  }

  const chooseCatalogSupplier = (supplierId: string) => {
    setCatalogSupplierId(supplierId)
    setCatalogModelId('')
    setCatalogSearch('')
    form.reset(emptyCatalog)
    void loadCatalogModels(supplierId, '')
  }

  const chooseCatalogModel = (modelId: string) => {
    setCatalogModelId(modelId)
    const supplier = catalogSuppliers.find((item) => item.id === catalogSupplierId)
    const model = catalogPreview?.models?.find((item) => item.id === modelId)
    const protocol = model ? catalogProtocol(model.protocol) : null
    if (!supplier || !model || !protocol) return
    form.reset({
      ...emptyCatalog,
      name: supplier.name,
      supplierProtocol: protocol,
      protocol,
      modelName: model.name,
      code: model.id,
      endpoint: supplier.apiEndpoint ?? '',
      region: 'global',
      contextLength: Number(model.contextLength),
      capabilities: [...(model.capabilities ?? [])],
      inputPrice: Number(model.inputPrice),
      outputPrice: Number(model.outputPrice),
      currency: model.currency === 'CNY' || model.currency === 'EUR' ? model.currency : 'USD',
      status: model.status === 'deprecated' ? 'disabled' : 'active',
    })
  }

  const openCreate = () => {
    form.reset(emptyCatalog)
    setCreateSource('catalog')
    setCatalogSupplierId('')
    setCatalogSupplierSearch('')
    setCatalogModelId('')
    setCatalogSearch('')
    setCatalogSuppliers([])
    setCatalogPreview(null)
    setDialog({ mode: 'create' })
    void loadCatalogSuppliers()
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
        let supplierId: string | undefined
        if (createSource === 'catalog') {
          const catalogSupplier = catalogSuppliers.find((item) => item.id === catalogSupplierId)
          const catalogModel = catalogPreview?.models?.find((item) => item.id === catalogModelId)
          const protocol = catalogModel ? catalogProtocol(catalogModel.protocol) : null
          if (!catalogSupplier || !catalogModel || !protocol) throw new Error(t('Select a supplier and a model from models.dev first.'))
          if (!catalogSupplier.existingSupplierId && !values.credential) throw new Error(t('Enter the supplier credential for the new supplier.'))
          supplierId = catalogSupplier.existingSupplierId ?? undefined
          if (!supplierId) {
            const supplier = await supplierMutation.mutateAsync(supplierRequest({
              ...values,
              name: catalogSupplier.name,
              endpoint: catalogSupplier.apiEndpoint ?? '',
              protocol,
            }))
            supplierId = supplier.id
          } else if (values.credential) {
            const existingSupplier = suppliers.data?.items.find((item) => item.id === supplierId)
            await credentialMutation.mutateAsync({
              supplierId,
              name: existingSupplier?.name ?? catalogSupplier.name,
              endpoint: existingSupplier?.endpoint ?? catalogSupplier.apiEndpoint ?? '',
              region: existingSupplier?.region ?? 'global',
              secret: values.credential,
            })
          }
          const request = modelRequest({
            ...values,
            supplierId,
            name: catalogModel.name,
            code: catalogModel.id,
            protocol,
            contextLength: Number(catalogModel.contextLength),
            capabilities: [...(catalogModel.capabilities ?? [])],
            inputPrice: Number(catalogModel.inputPrice),
            outputPrice: Number(catalogModel.outputPrice),
            currency: catalogModel.currency === 'CNY' || catalogModel.currency === 'EUR' ? catalogModel.currency : 'USD',
            status: catalogModel.status === 'deprecated' ? 'disabled' : 'active',
          })
          request.description = catalogModel.description
          request.capabilities.maxOutputTokens = Number(catalogModel.maxOutputTokens)
          await modelMutation.mutateAsync(request)
        } else {
          const supplier = await supplierMutation.mutateAsync(supplierRequest({ ...values, protocol: values.supplierProtocol }))
          await modelMutation.mutateAsync(modelRequest({ ...values, name: values.modelName, supplierId: supplier.id }))
        }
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
      flex: 1.4,
      minWidth: 220,
      renderCell: ({ row }) =>
        row.kind === 'supplier' ? (
          <Stack direction="row" spacing={1.5} alignItems="center" sx={{ minWidth: 0, width: '100%' }}>
            <Avatar
              sx={{
                width: 32,
                height: 32,
                bgcolor: 'background.default',
                color: 'text.secondary',
                border: 1,
                borderColor: 'divider',
                fontSize: 13,
                fontWeight: 500,
              }}
            >
              {row.supplier.name.slice(0, 1).toUpperCase()}
            </Avatar>
            <Box sx={{ minWidth: 0 }}>
              <Typography variant="body2" fontWeight={600} noWrap>
                {row.supplier.name}
              </Typography>
              <Typography variant="caption" color="text.secondary" noWrap sx={{ display: 'block' }}>
                {row.supplier.region}
              </Typography>
            </Box>
          </Stack>
        ) : (
          <Stack sx={{ pl: 5, minWidth: 0 }}>
            <Typography variant="body2">{row.model.name}</Typography>
            <Typography variant="caption" color="text.secondary">
              {row.model.code} · {row.model.status === 'active' ? t('Enabled') : t('Disabled')}
            </Typography>
          </Stack>
        ),
    },
    {
      field: 'protocol',
      headerName: t('Protocol'),
      flex: 1.1,
      minWidth: 170,
      renderCell: ({ row }) =>
        row.kind === 'supplier' ? (
          <Typography variant="body2" color="text.secondary">
            {t('{count} models').replace('{count}', number(row.modelCount))}
          </Typography>
        ) : (
          <Box sx={{ minWidth: 0 }}>
            <Typography variant="body2" noWrap>{t(protocolLabels[row.model.protocol])}</Typography>
            <Typography component="code" variant="caption" color="text.secondary" noWrap sx={{ display: 'block', fontFamily: 'monospace' }}>
              {row.model.code}
            </Typography>
          </Box>
        ),
    },
    {
      field: 'capabilities',
      headerName: t('Capabilities'),
      flex: 0.85,
      minWidth: 120,
      renderCell: ({ row }) =>
        row.kind === 'model' ? (
          <Stack direction="row" spacing={0.5} flexWrap="wrap" useFlexGap sx={{ rowGap: 0.5 }}>
            {row.model.capabilities.slice(0, 2).map((capability) => (
              <StatusChip
                key={capability}
                label={t(capabilityLabels[capability] ?? capability)}
                tone="info"
                variant="outlined"
              />
            ))}
            {row.model.capabilities.length > 2 ? (
              <Typography variant="caption" color="text.secondary" sx={{ alignSelf: 'center' }}>
                +{row.model.capabilities.length - 2}
              </Typography>
            ) : null}
          </Stack>
        ) : null,
    },
    {
      field: 'price',
      headerName: t('Input / output price'),
      flex: 0.8,
      minWidth: 145,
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
      flex: 0.9,
      minWidth: 136,
      renderCell: ({ row }) =>
        row.kind === 'supplier' ? (
          <Stack direction="row" spacing={1} alignItems="center">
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
          <Stack direction="row" spacing={1} alignItems="center">
            <StatusChip label={healthLabel(row.model.health)} />
            <Typography variant="caption" color="text.secondary">
              {number(row.model.latency)} ms
            </Typography>
          </Stack>
        ),
    },
    {
      field: 'actions',
      headerName: '',
      width: 112,
      sortable: false,
      filterable: false,
      disableColumnMenu: true,
      cellClassName: 'catalog-actions-cell',
      renderCell: ({ row }) =>
        row.kind === 'supplier' ? (
          <IconButton
            size="small"
            aria-label={t('Supplier actions for {supplier}', { supplier: row.supplier.name })}
            onClick={(event) => {
              if (canManageSuppliers) setRowMenu({ anchor: event.currentTarget, supplier: row.supplier })
              else setSelectedSupplier(row.supplier)
            }}
          >
            <MoreVertOutlinedIcon fontSize="small" />
          </IconButton>
        ) : canManageModels ? (
          <Stack direction="row" spacing={0.5} alignItems="center">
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
            <IconButton size="small" aria-label={t('Configure {model}', { model: row.model.name })} onClick={() => openModel(undefined, row.model)}>
              <MoreVertOutlinedIcon fontSize="small" />
            </IconButton>
          </Stack>
        ) : null,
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
          canManageSuppliers || canManageModels ? (
          <>
            {canManageModels ? (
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
                      page: 1,
                      pageSize: 50,
                    }),
                  )
                } catch (error) {
                  showSnackbar(error instanceof Error ? error.message : t('Please try again.'), 'error')
                }
              }}
            >
              {t('Sync models.dev')}
            </AppButton>
            ) : null}
            {canManageSuppliers && canManageModels ? (
            <AppButton variant="contained" onClick={openCreate}>
              {t('Add supplier & model')}
            </AppButton>
            ) : null}
          </>
          ) : null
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
          <Stack direction="row" spacing={0} sx={{ border: 1, borderColor: 'divider', borderRadius: 1, overflow: 'hidden', flexShrink: 0 }}>
            <AppButton size="small" variant={grouped ? 'contained' : 'text'} onClick={() => setGrouped(true)} sx={{ borderRadius: 0 }}>
              {t('Grouped by supplier')}
            </AppButton>
            <AppButton size="small" variant={!grouped ? 'contained' : 'text'} onClick={() => setGrouped(false)} sx={{ borderRadius: 0 }}>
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
            rowHeight={68}
            density="standard"
            disableColumnMenu
            sx={{
              minHeight: 300,
              '& .catalog-actions-cell': { position: 'sticky', right: 0, bgcolor: 'background.paper', zIndex: 1 },
              '& .supplier-group-row': {
                bgcolor: 'background.default',
                '& .catalog-actions-cell': { bgcolor: 'background.default' },
                '& .MuiDataGrid-cell': { borderTop: 1, borderColor: 'divider' },
              },
            }}
          />
        )}
      </Panel>

      <Menu
        anchorEl={rowMenu?.anchor}
        open={Boolean(rowMenu)}
        onClose={() => setRowMenu(null)}
      >
        <MenuItem
          onClick={() => {
            if (rowMenu) setSelectedSupplier(rowMenu.supplier)
            setRowMenu(null)
          }}
        >
          {t('Configure supplier')}
        </MenuItem>
        <MenuItem
          onClick={() => {
            if (rowMenu) openModel(rowMenu.supplier)
            setRowMenu(null)
          }}
        >
          {t('Add model')}
        </MenuItem>
      </Menu>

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
          dialog?.mode === 'create'
            ? t('Select a models.dev supplier and model to auto-fill the connection, or enter a custom supplier manually.')
            : undefined
        }
        maxWidth="md"
        actions={
          <>
            <AppButton color="inherit" onClick={() => setDialog(null)}>
              {t('Cancel')}
            </AppButton>
            <AppButton
              variant="contained"
              loading={
                supplierMutation.isPending || modelMutation.isPending || updateModelMutation.isPending || credentialMutation.isPending
              }
              disabled={dialog?.mode === 'create' && createSource === 'catalog' && !catalogModelId}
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
              <AppSelect
                label={t('Entry method')}
                value={createSource}
                onChange={(event) => {
                  setCreateSource(event.target.value as 'catalog' | 'custom')
                  setCatalogSupplierId('')
                  setCatalogSupplierSearch('')
                  setCatalogModelId('')
                  setCatalogSearch('')
                  setCatalogPreview(null)
                  setCatalogError(null)
                  form.reset(emptyCatalog)
                }}
                options={[
                  { value: 'catalog', label: t('Select from models.dev') },
                  { value: 'custom', label: t('Enter manually') },
                ]}
              />
              {createSource === 'catalog' ? (
                <Stack spacing={2.5}>
                  <Alert severity="info">
                    {t('Choose a supplier and model. Names, endpoints, protocols, capabilities and prices are filled from models.dev.')}
                  </Alert>
                  <AppTextField
                    label={t('Search suppliers')}
                    value={catalogSupplierSearch}
                    onChange={(event) => setCatalogSupplierSearch(event.target.value)}
                  />
                  <AppSelect
                    label={t('models.dev supplier')}
                    value={catalogSupplierId}
                    onChange={(event) => chooseCatalogSupplier(event.target.value)}
                    options={catalogSuppliers
                      .filter((supplier) => !catalogSupplierSearch.trim() ||
                        supplier.name.toLowerCase().includes(catalogSupplierSearch.trim().toLowerCase()) ||
                        supplier.id.toLowerCase().includes(catalogSupplierSearch.trim().toLowerCase()))
                      .map((supplier) => ({
                      value: supplier.id,
                      label: `${supplier.name} · ${supplier.modelCount} models${supplier.existingSupplierId ? ` · ${t('Already configured')}` : ''}`,
                    }))}
                  />
                  <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2} alignItems={{ sm: 'flex-start' }}>
                    <AppTextField
                      label={t('Search models')}
                      value={catalogSearch}
                      onChange={(event) => setCatalogSearch(event.target.value)}
                      onKeyDown={(event) => {
                        if (event.key === 'Enter') {
                          event.preventDefault()
                          void loadCatalogModels(catalogSupplierId, catalogSearch)
                        }
                      }}
                    />
                    <AppButton
                      variant="outlined"
                      loading={catalogMutation.isPending && Boolean(catalogSupplierId)}
                      disabled={!catalogSupplierId}
                      onClick={() => void loadCatalogModels(catalogSupplierId, catalogSearch)}
                    >
                      {t('Search')}
                    </AppButton>
                  </Stack>
                  <AppSelect
                    label={t('models.dev model')}
                    value={catalogModelId}
                    onChange={(event) => chooseCatalogModel(event.target.value)}
                    disabled={!catalogSupplierId || catalogMutation.isPending}
                    options={(catalogPreview?.models ?? []).map((model) => ({
                      value: model.id,
                      label: `${model.name} · ${model.id}${model.alreadyConfigured ? ` · ${t('Already configured')}` : ''}${model.status === 'deprecated' ? ` · ${t('Deprecated')}` : ''}`,
                      disabled: !model.supported || model.alreadyConfigured,
                    }))}
                  />
                  {catalogModelId && catalogSupplierId ? (() => {
                    const supplier = catalogSuppliers.find((item) => item.id === catalogSupplierId)
                    const model = catalogPreview?.models?.find((item) => item.id === catalogModelId)
                    if (!supplier || !model) return null
                    const protocol = catalogProtocol(model.protocol)
                    return (
                      <Stack spacing={0.5}>
                        <Typography variant="body2" fontWeight={600}>{supplier.name} → {model.name}</Typography>
                        <Typography variant="caption" color="text.secondary">
                          {protocol ? protocolLabels[protocol] : model.protocol} · {number(Number(model.contextLength))} context · {number(Number(model.maxOutputTokens))} max output
                        </Typography>
                        <Typography variant="caption" color="text.secondary" sx={{ overflowWrap: 'anywhere' }}>
                          {supplier.apiEndpoint}
                        </Typography>
                        <Typography variant="caption" color="text.secondary">
                          {model.currency} {number(Number(model.inputPrice))} / {number(Number(model.outputPrice))} per 1M input / output tokens
                        </Typography>
                      </Stack>
                    )
                  })() : null}
                  {catalogError ? <Alert severity="error">{catalogError}</Alert> : null}
                  {(catalogPreview?.warnings ?? []).map((warning) => (
                    <Alert key={warning} severity="warning">{catalogWarningLabel(warning)}</Alert>
                  ))}
                  {catalogModelId ? (
                    <Alert severity="success">
                      {t('Catalog metadata is ready. Enter the supplier credential below, then save.')}
                    </Alert>
                  ) : null}
                  <Controller
                    name="credential"
                    control={form.control}
                    render={({ field, fieldState }) => (
                      <AppTextField
                        {...field}
                        label={t('Supplier credential')}
                        type="password"
                        error={fieldState.invalid}
                        helperText={
                          fieldState.error?.message
                            ? t(fieldState.error.message)
                            : t('Write-only. Required for a new supplier; optional when updating an existing supplier.')
                        }
                      />
                    )}
                  />
                </Stack>
              ) : (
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
              )}
            </Stack>
          ) : null}
          {createSource === 'custom' || dialog?.mode !== 'create' ? (
            <>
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
            </>
          ) : null}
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
                label={t('{count} new suppliers').replace('{count}', number(Number(preview.newSupplierCount)))}
                tone="info"
              />
              <StatusChip
                label={t('{count} new models').replace('{count}', number(Number(preview.newModelCount)))}
                tone="info"
              />
              <StatusChip
                label={t('{count} price updates').replace('{count}', number(Number(preview.updatedPriceCount)))}
                tone="warning"
              />
            </Stack>
            {(preview.warnings ?? []).map((warning) => (
              <Typography key={warning} variant="body2" color="text.secondary">
                {catalogWarningLabel(warning)}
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
          selectedSupplier && (canManageSuppliers || canManageModels) ? (
            <>
              {canManageSuppliers ? (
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
              ) : null}
              {canManageModels ? (
                <AppButton variant="contained" onClick={() => openModel(selectedSupplier)}>
                  {t('Add model')}
                </AppButton>
              ) : null}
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

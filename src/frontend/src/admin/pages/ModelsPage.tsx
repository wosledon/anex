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

import { useState } from 'react'
import { useForm, Controller } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { AppDataGrid, type GridColDef } from '../../components/ui/AppDataGrid'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppButton } from '../../components/ui/AppButton'
import { AppTextField } from '../../components/ui/AppTextField'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppCheckboxGroup } from '../../components/ui/AppCheckboxGroup'
import { AppDialog } from '../../components/ui/AppDialog'
import { StatusChip } from '../../components/ui/StatusChip'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { FilterBar } from '../../shared/components/FilterBar'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import { number, percent } from '../../shared/format'
import { modelSchema, type ModelFormValues } from '../../shared/forms/schemas'
import { modelRequest, modelStatusRequest } from '../../shared/api/payloads'
import type { QueryPage, ModelView } from '../../shared/api/view-models'

const emptyModel: ModelFormValues = {
  name: '',
  code: '',
  supplierId: '',
  protocol: 'openai',
  contextLength: 128000,
  capabilities: ['text'],
  inputPrice: 0,
  outputPrice: 0,
  currency: 'CNY',
  status: 'active',
}

export function ModelsPage() {
  const { t } = useI18n()

  const [search, setSearch] = useState('')
  const [supplier, setSupplier] = useState('')
  const [status, setStatus] = useState('')
  const [open, setOpen] = useState(false)
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<QueryPage<ModelView>>(
    queryKeys.admin('models'),
    '/api/v1/admin/models',
  )
  const mutation = useApiMutation<Record<string, unknown>>({
    path: '/api/v1/admin/models',
    method: 'POST',
    invalidate: [queryKeys.admin('models')],
  })
  const update = useApiMutation<ReturnType<typeof modelStatusRequest> & { id: string }>({
    path: (body) => `/api/v1/admin/models/${body.id}/status`,
    method: 'POST',
    invalidate: [queryKeys.admin('models')],
  })
  const form = useForm<ModelFormValues>({ resolver: zodResolver(modelSchema), defaultValues: emptyModel })

  const rows =
    data?.items.filter(
      (model) =>
        (!supplier || model.supplierId === supplier) &&
        (!status || model.status === status) &&
        (!search ||
          `${model.name} ${model.code} ${model.capabilities.join(' ')}`.toLowerCase().includes(search.toLowerCase())),
    ) ?? []
  const columns: GridColDef<ModelView>[] = [
    {
      field: 'name',
      headerName: t('Logical model'),
      width: 200,
      renderCell: ({ row }) => (
        <Stack>
          <Typography variant="body2">{row.name}</Typography>
          <Typography variant="caption" color="text.secondary">
            {row.code}
          </Typography>
        </Stack>
      ),
    },
    { field: 'supplierName', headerName: t('Supplier'), width: 180 },
    { field: 'protocol', headerName: t('Protocol'), width: 170 },
    {
      field: 'capabilities',
      headerName: t('Capabilities'),
      width: 280,
      renderCell: ({ value }) => (
        <Stack direction="row" spacing={0.5} flexWrap="wrap">
          {(value as string[]).map((capability) => (
            <StatusChip key={capability} label={capability.replaceAll('-', ' ')} tone="info" variant="outlined" />
          ))}
        </Stack>
      ),
    },
    {
      field: 'contextLength',
      headerName: t('Context'),
      width: 120,
      type: 'number',
      valueFormatter: (value) => `${number(Number(value) / 1000)}k`,
    },
    {
      field: 'inputPrice',
      headerName: t('Input / 1M'),
      width: 120,
      type: 'number',
      valueFormatter: (value) => `¥${(Number(value) * 1_000_000).toFixed(2)}`,
    },
    {
      field: 'outputPrice',
      headerName: t('Output / 1M'),
      width: 120,
      type: 'number',
      valueFormatter: (value) => `¥${(Number(value) * 1_000_000).toFixed(2)}`,
    },
    {
      field: 'health',
      headerName: t('Health'),
      width: 120,
      renderCell: ({ value }) => <StatusChip label={t(String(value))} />,
    },
    {
      field: 'successRate',
      headerName: t('Success'),
      width: 100,
      type: 'number',
      valueFormatter: (value) => percent(Number(value)),
    },
    {
      field: 'status',
      headerName: t('Status'),
      width: 140,
      renderCell: ({ row }) => (
        <AppButton
          size="small"
          color={row.status === 'active' ? 'inherit' : 'primary'}
          onClick={(event) => {
            event.stopPropagation()
            void update
              .mutateAsync({ id: row.id, ...modelStatusRequest(row.status !== 'active') })
              .then(() => showSnackbar(t(row.status === 'active' ? 'Model disabled.' : 'Model enabled.')))
          }}
        >
          {row.status === 'active' ? t('Disable') : t('Enable')}
        </AppButton>
      ),
    },
  ]

  return (
    <>
      <PageHeader
        title={t('Model catalog')}
        description={t(
          'Logical model names, actual upstream mappings, capabilities, context windows and prices. Model experience tooling is intentionally out of scope.',
        )}
        actions={
          <>
            <AppButton
              variant="outlined"
              onClick={() =>
                showSnackbar(
                  t('models.dev preview is ready: 12 additions, 4 price changes, no overwrite of custom settings.'),
                )
              }
            >
              {t('Import preview')}
            </AppButton>
            <AppButton
              variant="contained"
              onClick={() => {
                form.reset(emptyModel)
                setOpen(true)
              }}
            >
              {t('Add model')}
            </AppButton>
          </>
        }
      />
      <Panel
        title={t('Models by supplier')}
        description={t('Enablement is scoped to your permissions. Price changes and capability updates are audited.')}
        bodySx={{ p: 2.5 }}
      >
        <FilterBar
          search={search}
          onSearchChange={setSearch}
          searchLabel={t('Model, code or capability')}
          filters={[
            {
              name: 'supplier',
              label: t('Supplier'),
              value: supplier,
              onChange: setSupplier,
              options: [...new Set(data?.items.map((model) => model.supplierId) ?? [])].map((id) => ({
                value: id,
                label: data?.items.find((model) => model.supplierId === id)?.supplierName ?? id,
              })),
            },
            {
              name: 'status',
              label: t('Status'),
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
        {isLoading ? (
          <LoadingState />
        ) : isError || !data ? (
          <ErrorState onRetry={() => void refetch()} />
        ) : (
          <AppDataGrid rows={rows} columns={columns} sx={{ mt: 2 }} />
        )}
      </Panel>
      <AppDialog
        open={open}
        onClose={() => setOpen(false)}
        title={t('Add logical model')}
        maxWidth="sm"
        actions={
          <>
            <AppButton color="inherit" onClick={() => setOpen(false)}>
              {t('Cancel')}
            </AppButton>
            <AppButton
              variant="contained"
              loading={mutation.isPending}
              onClick={form.handleSubmit(async (values) => {
                await mutation.mutateAsync(modelRequest(values))
                showSnackbar(t('Model created.'))
                setOpen(false)
              })}
            >
              {t('Save model')}
            </AppButton>
          </>
        }
      >
        <Stack component="form" spacing={2.5} sx={{ pt: 1 }}>
          <Controller
            name="name"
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
            render={({ field }) => <AppTextField {...field} label={t('Model code')} />}
          />
          <Controller
            name="supplierId"
            control={form.control}
            render={({ field }) => <AppTextField {...field} label={t('Supplier ID')} />}
          />
          <Controller
            name="protocol"
            control={form.control}
            render={({ field }) => (
              <AppSelect
                {...field}
                label={t('Protocol')}
                options={[
                  { value: 'openai', label: t('OpenAI compatible') },
                  { value: 'openai-responses', label: t('OpenAI Responses') },
                  { value: 'anthropic', label: t('Anthropic Messages') },
                ]}
              />
            )}
          />
          <Controller
            name="contextLength"
            control={form.control}
            render={({ field }) => (
              <AppTextField
                {...field}
                label={t('Context length')}
                type="number"
                onChange={(event) => field.onChange(Number(event.target.value))}
              />
            )}
          />
          <Controller
            name="capabilities"
            control={form.control}
            render={({ field }) => (
              <AppCheckboxGroup
                {...field}
                label={t('Capabilities')}
                value={field.value}
                onChange={field.onChange}
                options={['text', 'vision', 'tools', 'structured-output', 'embedding', 'rerank'].map((value) => ({
                  value,
                  label: value.replaceAll('-', ' '),
                }))}
              />
            )}
          />
          <Stack direction="row" spacing={2}>
            <Controller
              name="inputPrice"
              control={form.control}
              render={({ field }) => (
                <AppTextField
                  {...field}
                  label={t('Input price')}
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
                  label={t('Output price')}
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
                  options={['CNY', 'USD', 'EUR'].map((value) => ({ value, label: value }))}
                />
              )}
            />
          </Stack>
        </Stack>
      </AppDialog>
    </>
  )
}

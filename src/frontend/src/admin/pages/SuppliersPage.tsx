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
import { Link } from 'react-router-dom'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { AppDataGrid, type GridColDef } from '../../components/ui/AppDataGrid'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppButton } from '../../components/ui/AppButton'
import { AppTextField } from '../../components/ui/AppTextField'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppDialog } from '../../components/ui/AppDialog'
import { StatusChip } from '../../components/ui/StatusChip'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { FilterBar } from '../../shared/components/FilterBar'
import { DetailDrawer } from '../../shared/components/DetailDrawer'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { supplierSchema, type SupplierFormValues } from '../../shared/forms/schemas'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import { number, percent } from '../../shared/format'
import type { QueryPage, SupplierView } from '../../shared/api/view-models'
import { supplierRequest } from '../../shared/api/payloads'

const emptySupplier: SupplierFormValues = { name: '', protocol: 'openai', endpoint: '', region: '', credential: '' }

export function SuppliersPage() {
  const { t } = useI18n()

  const [search, setSearch] = useState('')
  const [health, setHealth] = useState('')
  const [open, setOpen] = useState(false)
  const [selected, setSelected] = useState<SupplierView | null>(null)
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<QueryPage<SupplierView>>(
    queryKeys.admin('suppliers'),
    '/api/v1/admin/suppliers',
  )
  const mutation = useApiMutation<ReturnType<typeof supplierRequest>>({
    path: '/api/v1/admin/suppliers',
    method: 'POST',
    invalidate: [queryKeys.admin('suppliers')],
  })
  const testMutation = useApiMutation<{ id: string }>({
    path: (body) => `/api/v1/admin/suppliers/${body.id}/test`,
    method: 'POST',
  })
  const form = useForm<SupplierFormValues>({ resolver: zodResolver(supplierSchema), defaultValues: emptySupplier })

  const rows =
    data?.items.filter(
      (supplier) =>
        (!health || supplier.health === health) &&
        (!search ||
          `${supplier.name} ${supplier.endpoint} ${supplier.region}`.toLowerCase().includes(search.toLowerCase())),
    ) ?? []
  const columns: GridColDef<SupplierView>[] = [
    { field: 'name', headerName: t('Supplier'), width: 220 },
    { field: 'protocol', headerName: t('Protocol'), width: 170 },
    { field: 'region', headerName: t('Region'), width: 130 },
    {
      field: 'credentialStatus',
      headerName: t('Credential'),
      width: 150,
      renderCell: ({ value }) => (
        <StatusChip
          label={value === 'configured' ? t('Configured') : value === 'reference' ? 'Managed reference' : t('Missing')}
          tone={value === 'missing' ? 'error' : 'success'}
          variant="outlined"
        />
      ),
    },
    {
      field: 'health',
      headerName: t('Health'),
      width: 120,
      renderCell: ({ value }) => <StatusChip label={t(String(value))} />,
    },
    {
      field: 'requests',
      headerName: t('Requests'),
      width: 120,
      type: 'number',
      valueFormatter: (value) => number(Number(value)),
    },
    {
      field: 'latency',
      headerName: t('Avg latency'),
      width: 130,
      type: 'number',
      valueFormatter: (value) => `${number(Number(value))} ms`,
    },
    {
      field: 'errorRate',
      headerName: t('Error rate'),
      width: 120,
      type: 'number',
      valueFormatter: (value) => percent(Number(value) * 100, 2),
    },
    { field: 'models', headerName: t('Models'), width: 100, type: 'number' },
    {
      field: 'actions',
      headerName: '',
      width: 150,
      sortable: false,
      filterable: false,
      renderCell: ({ row }) => (
        <AppButton
          size="small"
          onClick={(event) => {
            event.stopPropagation()
            setSelected(row)
          }}
        >
          {t('Inspect')}
        </AppButton>
      ),
    },
  ]

  return (
    <>
      <PageHeader
        title={t('Suppliers & models')}
        description={t(
          'Configure upstream connections, managed credentials, model capabilities and health. Custom configuration always takes precedence over models.dev templates.',
        )}
        actions={
          <>
            <AppButton
              variant="outlined"
              onClick={() => showSnackbar(t('models.dev preview opened with 12 new models and 4 price updates.'))}
            >
              {t('Sync models.dev')}
            </AppButton>
            <AppButton
              variant="contained"
              onClick={() => {
                form.reset(emptySupplier)
                setOpen(true)
              }}
            >
              {t('Add supplier')}
            </AppButton>
          </>
        }
      />
      <Panel
        title={t('Enterprise suppliers')}
        description={t('Credentials are encrypted and write-only. Health metrics cover the current data scope.')}
        bodySx={{ p: 2.5 }}
      >
        <FilterBar
          search={search}
          onSearchChange={setSearch}
          searchLabel={t('Supplier, endpoint or region')}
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
          ]}
        />
        {isLoading ? (
          <LoadingState />
        ) : isError || !data ? (
          <ErrorState onRetry={() => void refetch()} />
        ) : (
          <AppDataGrid rows={rows} columns={columns} onRowClick={({ row }) => setSelected(row)} sx={{ mt: 2 }} />
        )}
      </Panel>
      <AppDialog
        open={open}
        onClose={() => setOpen(false)}
        title={t('Add enterprise supplier')}
        description={t('Use a managed credential reference where available. Anex never returns stored credentials.')}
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
                await mutation.mutateAsync(supplierRequest(values))
                showSnackbar(t('Supplier created.'))
                setOpen(false)
              })}
            >
              {t('Save supplier')}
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
                label={t('Supplier name')}
                error={fieldState.invalid}
                helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
              />
            )}
          />
          <Controller
            name="protocol"
            control={form.control}
            render={({ field, fieldState }) => (
              <AppSelect
                {...field}
                label={t('Protocol')}
                error={fieldState.invalid}
                helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                options={[
                  { value: 'openai', label: t('OpenAI compatible') },
                  { value: 'openai-responses', label: t('OpenAI Responses') },
                  { value: 'anthropic', label: t('Anthropic Messages') },
                ]}
              />
            )}
          />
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
                  fieldState.error?.message ?? 'Write-only. Leave blank to use an existing managed reference.'
                }
              />
            )}
          />
        </Stack>
      </AppDialog>
      <DetailDrawer
        open={Boolean(selected)}
        onClose={() => setSelected(null)}
        title={selected?.name ?? t('Supplier')}
        subtitle={selected?.endpoint}
        actions={
          <>
            <AppButton
              variant="outlined"
              onClick={async () => {
                if (!selected) return
                await testMutation.mutateAsync({ id: selected.id })
                showSnackbar(t('Connection test completed successfully.'))
              }}
              loading={testMutation.isPending}
            >
              {t('Test connection')}
            </AppButton>
            <AppButton component={Link} to="/admin/models" onClick={() => setSelected(null)}>
              {t('View models')}
            </AppButton>
          </>
        }
      >
        {selected ? (
          <Stack spacing={2}>
            <Stack direction="row" spacing={1}>
              <StatusChip label={t(String(selected.health))} />
              <StatusChip label={t(String(selected.protocol))} tone="info" />
            </Stack>
            <Typography variant="body2">
              {t('Region:')}
              {selected.region}
            </Typography>
            <Typography variant="body2">
              {t('Credential custody:')}
              {selected.credentialStatus === 'reference' ? 'Managed reference' : 'Encrypted by Anex'}
            </Typography>
            <Typography variant="body2">
              {t('Requests:')}
              {number(selected.requests)}
              {t('· Error rate:')}
              {percent(selected.errorRate * 100, 2)}
            </Typography>
            <Typography variant="body2">
              {t('Models:')}
              {selected.models}
            </Typography>
          </Stack>
        ) : null}
      </DetailDrawer>
    </>
  )
}

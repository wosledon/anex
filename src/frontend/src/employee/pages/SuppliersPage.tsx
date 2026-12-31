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
// Modified to preserve native supplier protocol and authentication values (2026-12-31).
import { useI18n } from '../../shared/i18n'

import { useState } from 'react'
import { useFieldArray, useForm, Controller } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import Alert from '@mui/material/Alert'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppButton } from '../../components/ui/AppButton'
import { AppTextField } from '../../components/ui/AppTextField'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppSwitch } from '../../components/ui/AppSwitch'
import { AppCheckboxGroup } from '../../components/ui/AppCheckboxGroup'
import { AppDialog } from '../../components/ui/AppDialog'
import { StatusChip } from '../../components/ui/StatusChip'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { DetailField } from '../../shared/components/DetailField'
import { ConfirmDialog } from '../../shared/components/ConfirmDialog'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { personalSupplierSchema, type PersonalSupplierFormValues } from '../../shared/forms/schemas'
import { useDiscardChanges } from '../../shared/forms/useDiscardChanges'
import { personalSupplierRequest } from '../../shared/api/payloads'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type { PersonalSupplierView, QueryPage } from '../../shared/api/view-models'

type SupplierModelFormRow = PersonalSupplierFormValues['models'][number]

const emptyModel: SupplierModelFormRow = {
  modelId: '',
  inputPrice: null,
  outputPrice: null,
  cachedInputPrice: null,
  currency: 'CNY',
}

const emptySupplier: PersonalSupplierFormValues = {
  name: '',
  protocol: 'openai',
  endpoint: '',
  authenticationMethod: 'apiKeyHeader',
  region: 'personal',
  credential: '',
  models: [emptyModel],
  dataPolicyAccepted: false,
  enabled: true,
}

const modelRows = (supplier: PersonalSupplierView): SupplierModelFormRow[] => {
  const pricing = supplier.modelPricing ?? []
  return supplier.models.map((modelId) => {
    const price = pricing.find((item) => item.modelId === modelId)
    return {
      modelId,
      inputPrice: price?.inputPrice ?? null,
      outputPrice: price?.outputPrice ?? null,
      cachedInputPrice: price?.cachedInputPrice ?? null,
      currency: price?.currency === 'USD' || price?.currency === 'EUR' ? price.currency : 'CNY',
    }
  })
}

export function SuppliersPage() {
  const { t } = useI18n()

  const [open, setOpen] = useState(false)
  const [editing, setEditing] = useState<PersonalSupplierView | null>(null)
  const [testing, setTesting] = useState<PersonalSupplierView | null>(null)
  const [deleting, setDeleting] = useState<PersonalSupplierView | null>(null)
  const [statusChanging, setStatusChanging] = useState<PersonalSupplierView | null>(null)
  const [testError, setTestError] = useState<string | null>(null)
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<QueryPage<PersonalSupplierView>>(
    queryKeys.employee('suppliers'),
    '/api/v1/me/suppliers',
  )
  const save = useApiMutation<ReturnType<typeof personalSupplierRequest> & { id?: string }>({
    path: '/api/v1/me/suppliers',
    method: 'POST',
    invalidate: [queryKeys.employee('suppliers'), queryKeys.employee('routes')],
  })
  const update = useApiMutation<ReturnType<typeof personalSupplierRequest> & { id?: string }>({
    path: (body) => `/api/v1/me/suppliers/${(body as { id?: string }).id}`,
    method: 'PUT',
    invalidate: [queryKeys.employee('suppliers'), queryKeys.employee('routes')],
  })
  const remove = useApiMutation<{ id: string }>({
    path: (body) => `/api/v1/me/suppliers/${body.id}`,
    method: 'DELETE',
    invalidate: [queryKeys.employee('suppliers'), queryKeys.employee('routes')],
  })
  const test = useApiMutation<{ id: string }>({
    path: (body) => `/api/v1/me/suppliers/${body.id}/test`,
    method: 'POST',
  })
  const form = useForm<PersonalSupplierFormValues>({
    resolver: zodResolver(personalSupplierSchema),
    defaultValues: emptySupplier,
  })
  const modelFields = useFieldArray({ control: form.control, name: 'models' })
  const saving = save.isPending || update.isPending
  const closeGuard = useDiscardChanges(form.formState.isDirty, () => setOpen(false))
  const enterprise = data?.items.find((supplier) => supplier.kind === 'enterprise-default')
  const personal = data?.items.filter((supplier) => supplier.kind === 'personal') ?? []

  const changeStatus = async (supplier: PersonalSupplierView) => {
    const stopping = supplier.status === 'active'
    try {
      await update.mutateAsync({
        id: supplier.id,
        ...personalSupplierRequest(
          {
            name: supplier.name,
            protocol: supplier.protocol,
            endpoint: supplier.endpoint ?? '',
            authenticationMethod: supplier.authenticationMethod ?? 'apiKeyHeader',
            region: supplier.region || 'personal',
            credential: '',
            models: modelRows(supplier),
            dataPolicyAccepted: supplier.dataPolicyAccepted,
            enabled: !stopping,
          },
          true,
        ),
      })
      setStatusChanging(null)
      showSnackbar(t(stopping ? 'Supplier stopped.' : 'Supplier enabled.'))
    } catch (error: unknown) {
      showSnackbar(error instanceof Error ? error.message : t('Please try again.'), 'error')
    }
  }

  const openCreate = () => {
    setEditing(null)
    form.reset({ ...emptySupplier, models: [{ ...emptyModel }] })
    setOpen(true)
  }
  const openEdit = (supplier: PersonalSupplierView) => {
    setEditing(supplier)
    form.reset({
      name: supplier.name,
      protocol: supplier.protocol,
      endpoint: supplier.endpoint ?? '',
      authenticationMethod: supplier.authenticationMethod ?? 'apiKeyHeader',
      region: supplier.region || 'personal',
      credential: '',
      models: modelRows(supplier),
      dataPolicyAccepted: supplier.dataPolicyAccepted,
      enabled: supplier.status === 'active',
    })
    setOpen(true)
  }

  return (
    <>
      <PageHeader
        title={t('Supplier configuration')}
        description={t(
          'Maintain personal upstream dependencies for your own routes. Credentials are encrypted, write-only and never returned by Anex.',
        )}
        actions={
          <AppButton variant="contained" onClick={openCreate}>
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
              <Stack spacing={1.5}>
                <Typography variant="h3">{enterprise.name}</Typography>
                <DetailField label="Available models:" color="text.secondary">
                  {enterprise.models.join(', ')}
                </DetailField>
                <Typography variant="body2" color="text.secondary">
                  {t('Endpoint and credentials are not exposed. This supplier cannot be deleted.')}
                </Typography>
                <StatusChip label={enterprise.health} variant="outlined" />
              </Stack>
            </Panel>
          ) : null}
          <Panel
            title={t('Personal suppliers')}
            description={t(
              'Personal suppliers only affect your personal routes. They remain subject to organization egress, quota and security policy.',
            )}
          >
            {personal.length === 0 ? (
              <Typography color="text.secondary">
                {t('No personal suppliers yet. Add one to use your own upstream in a personal route.')}
              </Typography>
            ) : (
              <Stack divider={<Box sx={{ borderBottom: 1, borderColor: 'divider' }} />}>
                {personal.map((supplier) => (
                  <Stack
                    key={supplier.id}
                    direction={{ xs: 'column', md: 'row' }}
                    spacing={2}
                    justifyContent="space-between"
                    alignItems={{ md: 'center' }}
                    sx={{ py: 2.25 }}
                  >
                    <Box sx={{ minWidth: 0 }}>
                      <Stack direction="row" spacing={1} alignItems="center">
                        <Typography variant="h4" component="h3">{supplier.name}</Typography>
                        <StatusChip label={t(String(supplier.health))} variant="outlined" />
                        <StatusChip label={t(String(supplier.status))} />
                      </Stack>
                      <Typography variant="body2" color="text.secondary">
                        {supplier.protocol} · {supplier.endpoint}
                      </Typography>
                      <DetailField label="Models:" variant="caption" color="text.secondary">
                        {supplier.models.join(', ')}
                      </DetailField>
                    </Box>
                    <Stack direction="row" spacing={1} flexWrap="wrap" justifyContent="flex-end">
                      <StatusChip
                        label={
                          supplier.credentialStatus === 'configured'
                            ? t('Credential configured')
                            : t('Credential missing')
                        }
                        tone={supplier.credentialStatus === 'configured' ? 'success' : 'warning'}
                        variant="outlined"
                      />
                      <AppButton size="small" onClick={() => { setTestError(null); setTesting(supplier) }}>
                        {t('Test')}
                      </AppButton>
                      <AppButton size="small" onClick={() => openEdit(supplier)}>
                        {t('Edit')}
                      </AppButton>
                      <AppButton
                        size="small"
                        color={supplier.status === 'active' ? 'inherit' : 'primary'}
                        onClick={() => setStatusChanging(supplier)}
                      >
                        {supplier.status === 'active' ? t('Stop') : t('Enable')}
                      </AppButton>
                      <AppButton size="small" color="error" onClick={() => setDeleting(supplier)}>
                        {t('Delete')}
                      </AppButton>
                    </Stack>
                  </Stack>
                ))}
              </Stack>
            )}
          </Panel>
          <Panel title={t('Credential and privacy rules')} bodySx={{ p: 2.5 }}>
            <Stack spacing={1}>
              <Typography variant="body2">
                {t('• Credentials can be replaced, stopped or deleted, but never read.')}
              </Typography>
              <Typography variant="body2">
                {t('• A supplier referenced by an active personal route cannot be deleted.')}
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
      <AppDialog
        open={open && !closeGuard.discardOpen}
        onClose={closeGuard.requestClose}
        dismissDisabled={saving}
        title={editing ? t('Edit {name}', { name: editing.name }) : t('Add personal supplier')}
        description={t('Enable the supplier only after confirming its data-use, retention and compliance policy.')}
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
                if (!editing && !values.credential) {
                  form.setError('credential', { message: 'Enter a credential for a new supplier.' })
                  return
                }
                const body = { ...personalSupplierRequest(values, Boolean(editing)), id: editing?.id }
                await (editing ? update.mutateAsync(body) : save.mutateAsync(body))
                showSnackbar(editing ? t('Personal supplier updated.') : t('Personal supplier created.'))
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
            name="credential"
            control={form.control}
            render={({ field, fieldState }) => (
              <AppTextField
                {...field}
                label={editing ? 'Replace credential (optional)' : 'Supplier credential'}
                type="password"
                autoComplete="new-password"
                error={fieldState.invalid}
                helperText={
                  fieldState.error?.message ??
                  (editing
                    ? 'Leave blank to keep the existing encrypted credential.'
                    : 'Write-only. Anex never displays this value again.')
                }
              />
            )}
          />
          <Stack spacing={1.5}>
            <Typography variant="subtitle2">{t('Provided models')}</Typography>
            <Typography variant="caption" color="text.secondary">
              {t(
                'Optionally set input, output, and cached input prices per 1M tokens. Enter both input and output prices to enable lowest-cost personal routing for a model.',
              )}
            </Typography>
            {modelFields.fields.map((item, index) => (
              <Stack
                key={item.id}
                spacing={1.5}
                sx={{ p: 2, border: 1, borderColor: 'divider', borderRadius: 2 }}
              >
                <Controller
                  name={`models.${index}.modelId`}
                  control={form.control}
                  render={({ field, fieldState }) => (
                    <AppTextField
                      {...field}
                      label={t('Model ID')}
                      error={fieldState.invalid}
                      helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                    />
                  )}
                />
                <Stack direction={{ xs: 'column', md: 'row' }} spacing={1.5}>
                  <Controller
                    name={`models.${index}.inputPrice`}
                    control={form.control}
                    render={({ field, fieldState }) => (
                      <AppTextField
                        {...field}
                        value={field.value ?? ''}
                        onChange={(event) =>
                          field.onChange(event.target.value === '' ? null : Number(event.target.value))
                        }
                        label={t('Input price / 1M')}
                        type="number"
                        error={fieldState.invalid}
                        helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                      />
                    )}
                  />
                  <Controller
                    name={`models.${index}.outputPrice`}
                    control={form.control}
                    render={({ field, fieldState }) => (
                      <AppTextField
                        {...field}
                        value={field.value ?? ''}
                        onChange={(event) =>
                          field.onChange(event.target.value === '' ? null : Number(event.target.value))
                        }
                        label={t('Output price / 1M')}
                        type="number"
                        error={fieldState.invalid}
                        helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                      />
                    )}
                  />
                  <Controller
                    name={`models.${index}.cachedInputPrice`}
                    control={form.control}
                    render={({ field, fieldState }) => (
                      <AppTextField
                        {...field}
                        value={field.value ?? ''}
                        onChange={(event) =>
                          field.onChange(event.target.value === '' ? null : Number(event.target.value))
                        }
                        label={t('Cached input price / 1M')}
                        type="number"
                        error={fieldState.invalid}
                        helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                      />
                    )}
                  />
                  <Controller
                    name={`models.${index}.currency`}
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
                <Stack direction="row" justifyContent="flex-end">
                  <AppButton
                    type="button"
                    size="small"
                    color="inherit"
                    disabled={modelFields.fields.length <= 1}
                    onClick={() => modelFields.remove(index)}
                  >
                    {t('Remove model')}
                  </AppButton>
                </Stack>
              </Stack>
            ))}
            <Box>
              <AppButton
                type="button"
                variant="outlined"
                onClick={() => modelFields.append({ ...emptyModel })}
              >
                {t('Add model')}
              </AppButton>
            </Box>
          </Stack>
          <Controller
            name="dataPolicyAccepted"
            control={form.control}
            render={({ field, fieldState }) => (
              <AppCheckboxGroup
                label={t('Data policy')}
                value={field.value ? ['accepted'] : []}
                onChange={(values) => field.onChange(values.includes('accepted'))}
                options={[
                  { value: 'accepted', label: t('I confirm the supplier data-use, retention and compliance policy.') },
                ]}
                error={fieldState.invalid}
                helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
              />
            )}
          />
          <Controller
            name="enabled"
            control={form.control}
            render={({ field }) => (
              <AppSwitch checked={field.value} onChange={field.onChange} label={t('Enable supplier')} />
            )}
          />
        </Stack>
      </AppDialog>
      <ConfirmDialog
        open={closeGuard.discardOpen}
        onClose={closeGuard.keepEditing}
        title={t('Discard unsaved changes?')}
        description={t('Your supplier details and any entered credential will be lost. This cannot be undone.')}
        cancelLabel={t('Keep editing')}
        confirmLabel={t('Discard changes')}
        tone="error"
        onConfirm={closeGuard.discardChanges}
      />
      <AppDialog
        open={Boolean(testing)}
        onClose={() => setTesting(null)}
        title={t('Test {name}', { name: testing?.name ?? t('Supplier') })}
        description={t('A connection test uses the stored credential and does not reveal it.')}
        size="md"
        actions={
          <>
            <AppButton color="inherit" onClick={() => setTesting(null)}>
              {t('Close')}
            </AppButton>
            <AppButton
              variant="contained"
              loading={test.isPending}
              onClick={async () => {
                if (!testing) return
                setTestError(null)
                try {
                  await test.mutateAsync({ id: testing.id })
                  showSnackbar(t('Supplier connection test passed.'))
                  setTesting(null)
                } catch (error: unknown) {
                  setTestError(error instanceof Error ? error.message : t('Please try again.'))
                }
              }}
            >
              {t('Run test')}
            </AppButton>
          </>
        }
      >
        <Typography variant="body2" color="text.secondary">
          {t(
            'The test checks endpoint reachability, authentication and model discovery. It does not send workspace content.',
          )}
        </Typography>
        {testError ? <Alert severity="error">{testError}</Alert> : null}
      </AppDialog>
      <ConfirmDialog
        open={Boolean(statusChanging)}
        onClose={() => setStatusChanging(null)}
        title={t(statusChanging?.status === 'active' ? 'Stop personal supplier?' : 'Enable personal supplier?')}
        description={t(
          statusChanging?.status === 'active'
            ? 'Stopping {name} also stops personal routes that depend on it. You can enable the supplier again later.'
            : 'Enable {name} so its personal routes can be used again.',
          { name: statusChanging?.name ?? '' },
        )}
        confirmLabel={t(statusChanging?.status === 'active' ? 'Stop supplier' : 'Enable supplier')}
        loading={update.isPending}
        onConfirm={() => (statusChanging ? changeStatus(statusChanging) : Promise.resolve())}
      />
      <ConfirmDialog
        open={Boolean(deleting)}
        onClose={() => setDeleting(null)}
        title={t('Delete personal supplier?')}
        description={t(
          '{name} and its encrypted credential will be permanently removed. Anex will block deletion if an active route still references it.',
          { name: deleting?.name ?? '' },
        )}
        confirmLabel={t('Delete supplier')}
        tone="error"
        onConfirm={async () => {
          if (!deleting) return
          await remove.mutateAsync({ id: deleting.id })
          showSnackbar(t('Personal supplier deleted.'))
          setDeleting(null)
        }}
      />
    </>
  )
}

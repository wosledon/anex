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
// Modified to edit complete supplier configurations without losing route dependencies (2026-12-31).
// Modified to allow repair of legacy offer lists and preserve heading order (2026-12-31).

import { useId, useRef } from 'react'
import { Controller, useFieldArray, useForm, useWatch } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Divider from '@mui/material/Divider'
import Grid from '@mui/material/Grid2'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { AppButton } from '../components/ui/AppButton'
import { AppCheckboxGroup } from '../components/ui/AppCheckboxGroup'
import { AppDialog } from '../components/ui/AppDialog'
import { AppSelect, type AppSelectOption } from '../components/ui/AppSelect'
import { AppSwitch } from '../components/ui/AppSwitch'
import { AppTextField } from '../components/ui/AppTextField'
import { ConfirmDialog } from '../shared/components/ConfirmDialog'
import type { PersonalRouteView, PersonalSupplierView } from '../shared/api/view-models'
import {
  personalSupplierCreateSchema,
  personalSupplierSchema,
  type PersonalSupplierFormValues,
} from '../shared/forms/schemas'
import { useDiscardChanges } from '../shared/forms/useDiscardChanges'
import { useI18n } from '../shared/i18n'
import {
  affectedSupplierRoutes,
  authenticationLabels,
  emptySupplierModel,
  personalSupplierValues,
  supplierProtocolLabels,
} from './personal-supplier'

const priceFields = [
  ['inputPrice', 'Input price / 1M'],
  ['outputPrice', 'Output price / 1M'],
  ['cachedInputPrice', 'Cached input price / 1M'],
] as const

function currencyOptions(currency: string): AppSelectOption[] {
  const options: AppSelectOption[] = [
    { value: 'CNY', label: 'CNY · ¥' },
    { value: 'USD', label: 'USD · $' },
    { value: 'EUR', label: 'EUR · €' },
  ]
  if (!options.some((option) => option.value === currency)) options.push({ value: currency, label: currency, disabled: true })
  return options
}

export function PersonalSupplierEditor({ supplier, routes, saving, saveDisabled, saveError, onSaveErrorReset, onSave, onClose }: {
  supplier?: PersonalSupplierView
  routes: PersonalRouteView[]
  saving: boolean
  saveDisabled?: boolean
  saveError?: string
  onSaveErrorReset: () => void
  onSave: (values: PersonalSupplierFormValues) => Promise<void>
  onClose: () => void
}) {
  const { t } = useI18n()
  const formId = useId()
  const submitting = useRef(false)
  const form = useForm<PersonalSupplierFormValues>({
    resolver: zodResolver(supplier ? personalSupplierSchema : personalSupplierCreateSchema),
    defaultValues: personalSupplierValues(supplier),
  })
  const { fields, append, remove } = useFieldArray({ control: form.control, name: 'models' })
  const { errors, isSubmitting, isDirty } = form.formState
  const protocol = useWatch({ control: form.control, name: 'protocol' })
  const authentication = useWatch({ control: form.control, name: 'authenticationMethod' })
  const affected = useWatch({
    control: form.control,
    name: ['models', 'enabled'],
    compute: ([models, enabled]) => supplier
      ? affectedSupplierRoutes(routes, supplier.id, enabled ? (models ?? []).map((model) => model.modelId) : undefined)
          .map((route) => route.name).join(' · ')
      : '',
  })
  const busy = saving || isSubmitting
  const closeGuard = useDiscardChanges(isDirty, onClose)
  const authOptions: AppSelectOption[] = [
    { value: 'apiKeyHeader', label: authenticationLabels.apiKeyHeader },
    { value: 'bearerToken', label: authenticationLabels.bearerToken },
  ]
  if (!authOptions.some((option) => option.value === authentication)) {
    authOptions.push({ value: authentication, label: authenticationLabels[authentication] })
  }
  const save = async (values: PersonalSupplierFormValues) => {
    if (busy || saveDisabled || submitting.current) return
    if (supplier?.credentialStatus === 'not-configured' && values.enabled && !values.credential?.trim()) {
      form.setError('credential', { message: 'Enter a supplier credential.' }, { shouldFocus: true })
      return
    }
    submitting.current = true
    try {
      await onSave(values)
    } finally {
      submitting.current = false
    }
  }
  const focusInvalidField = () => {
    onSaveErrorReset()
    requestAnimationFrame(() => {
      document.getElementById(formId)?.querySelector<HTMLElement>(
        'input[aria-invalid="true"], [role="combobox"][aria-invalid="true"], [role="group"][aria-invalid="true"]',
      )?.focus()
    })
  }

  return (
    <>
      <AppDialog
        open={!closeGuard.discardOpen}
        onClose={closeGuard.requestClose}
        dismissDisabled={busy}
        title={supplier ? t('Edit personal supplier') : t('Add personal supplier')}
        description={t('Use this connection only in your personal routes. Credentials are write-only.')}
        size="md"
        actions={
          <>
            <AppButton color="inherit" onClick={closeGuard.requestClose} disabled={busy}>{t('Cancel')}</AppButton>
            <AppButton type="submit" form={formId} variant="contained" loading={busy} disabled={saveDisabled}>{t('Save supplier')}</AppButton>
          </>
        }
      >
        <Stack component="form" id={formId} noValidate onChange={onSaveErrorReset} spacing={2.5} aria-busy={busy}
          onSubmit={(event) => void form.handleSubmit(save, focusInvalidField)(event)}>
          {saveError ? <Alert severity="error">{saveError}</Alert> : null}
          {affected ? (
            <Alert severity="warning">
              {t('These routes will stop when you save: {routes}. Enable them again from Personal routes after fixing their dependencies.', { routes: affected })}
            </Alert>
          ) : null}
          <Grid container spacing={2}>
            <Grid size={{ xs: 12, sm: 6 }}>
              <Controller name="name" control={form.control} render={({ field, fieldState }) => (
                <AppTextField {...field} label={t('Supplier name')} autoFocus={!supplier} fullWidth required disabled={busy}
                  error={Boolean(fieldState.error)} helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined} />
              )} />
            </Grid>
            <Grid size={{ xs: 12, sm: 6 }}>
              <Controller name="protocol" control={form.control} render={({ field }) => (
                <AppSelect {...field} label={t('Protocol')} fullWidth disabled={busy || Boolean(supplier)}
                  onChange={(event) => {
                    field.onChange(event)
                    if (event.target.value === 'anthropic') form.setValue('authenticationMethod', 'apiKeyHeader', { shouldDirty: true })
                  }}
                  helperText={supplier ? t('To use a different protocol, add a new supplier.') : undefined}
                  options={Object.entries(supplierProtocolLabels).map(([value, label]) => ({ value, label }))} />
              )} />
            </Grid>
            <Grid size={{ xs: 12, sm: 7 }}>
              <Controller name="endpoint" control={form.control} render={({ field, fieldState }) => (
                <AppTextField {...field} label={t('Endpoint')} fullWidth required disabled={busy}
                  error={Boolean(fieldState.error)} helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined} />
              )} />
            </Grid>
            <Grid size={{ xs: 12, sm: 5 }}>
              <Controller name="authenticationMethod" control={form.control} render={({ field }) => (
                <AppSelect {...field} label={t('Authentication method')} fullWidth disabled={busy || protocol === 'anthropic'}
                  options={authOptions} helperText={protocol === 'anthropic' ? t('Anthropic Messages uses the x-api-key header.') : undefined} />
              )} />
            </Grid>
            <Grid size={12}>
              <Controller name="credential" control={form.control} render={({ field, fieldState }) => (
                <AppTextField {...field} value={field.value ?? ''} type="password" autoComplete="new-password" fullWidth
                  label={supplier ? t('Replace credential (optional)') : t('Supplier credential')} required={!supplier} disabled={busy}
                  error={Boolean(fieldState.error)} helperText={fieldState.error?.message ? t(fieldState.error.message) :
                    t(supplier ? 'Leave blank to keep the existing encrypted credential.' : 'Write-only. Anex never displays this value again.')} />
              )} />
            </Grid>
          </Grid>
          <Divider />
          <Stack spacing={1}>
            <Typography component="h3" variant="h4">{t('Provided models')}</Typography>
            <Typography variant="body2" color="text.secondary">{t('Enter prices per million tokens. Leave both prices blank if this model has no price.')}</Typography>
          </Stack>
          {errors.models?.root || errors.models?.message ? (
            <Alert severity="error">{t(errors.models.root?.message ?? errors.models.message ?? 'Add at least one model.')}</Alert>
          ) : null}
          {fields.map((row, index) => {
            return (
              <Stack key={row.id} component="section" aria-label={t('Model {index}', { index: index + 1 })}
                spacing={1.5} sx={{ pb: 2.5, borderBottom: index < fields.length - 1 ? 1 : 0, borderColor: 'divider' }}>
                <Stack direction="row" justifyContent="space-between" alignItems="center" spacing={1}>
                  <Typography variant="subtitle2" component="h4">{t('Model {index}', { index: index + 1 })}</Typography>
                  {fields.length > 1 ? (
                    <AppButton size="small" color="inherit" disabled={busy} onClick={() => remove(index)}
                      aria-label={t('Remove model {index}', { index: index + 1 })}>{t('Remove model')}</AppButton>
                  ) : null}
                </Stack>
                <Grid container spacing={1.5}>
                  <Grid size={12}>
                    <Controller name={`models.${index}.modelId`} control={form.control} render={({ field, fieldState }) => (
                      <AppTextField {...field} label={t('Model ID')} fullWidth required disabled={busy}
                        error={Boolean(fieldState.error)} helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined} />
                    )} />
                  </Grid>
                  {priceFields.map(([name, label]) => (
                    <Grid key={name} size={{ xs: 6, md: 3 }}>
                      <Controller name={`models.${index}.${name}`} control={form.control} render={({ field, fieldState }) => (
                        <AppTextField {...field} value={field.value ?? ''} label={t(label)} type="number" fullWidth disabled={busy}
                          slotProps={{ htmlInput: { min: 0, step: 'any', 'aria-label': t('{model}: {field}', { model: index + 1, field: t(label) }) } }}
                          onChange={(event) => {
                            const raw = event.target.value
                            field.onChange(raw === '' ? null : Number(raw))
                          }}
                          error={Boolean(fieldState.error)} helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined} />
                      )} />
                    </Grid>
                  ))}
                  <Grid size={{ xs: 12, md: 3 }}>
                    <Controller name={`models.${index}.currency`} control={form.control} render={({ field, fieldState }) => (
                      <AppSelect {...field} label={t('Currency')} fullWidth disabled={busy} options={currencyOptions(row.currency)}
                        error={Boolean(fieldState.error)} helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined} />
                    )} />
                  </Grid>
                </Grid>
              </Stack>
            )
          })}
          <Box>
            <AppButton variant="outlined" disabled={busy} onClick={() => append({ ...emptySupplierModel })}>{t('Add model')}</AppButton>
          </Box>
          <Divider />
          <Controller name="dataPolicyAccepted" control={form.control} render={({ field, fieldState }) => (
            <AppCheckboxGroup label={t('Data policy')} value={field.value ? ['accepted'] : []}
              onChange={(values) => field.onChange(values.includes('accepted'))} error={Boolean(fieldState.error)}
              helperText={fieldState.error?.message ? t(fieldState.error.message) : t('Confirm the data-use policy before saving.')}
              options={[{ value: 'accepted', label: t('I confirm the supplier data-use, retention and compliance policy.') }]} />
          )} />
          <Controller name="enabled" control={form.control} render={({ field }) => (
            <AppSwitch checked={field.value} onChange={field.onChange} label={t('Enable supplier')} disabled={busy} />
          )} />
        </Stack>
      </AppDialog>
      <ConfirmDialog open={closeGuard.discardOpen} onClose={closeGuard.keepEditing}
        title={t('Discard unsaved changes?')} description={t('Your supplier changes and any new credential will be discarded.')}
        cancelLabel={t('Keep editing')} confirmLabel={t('Discard changes')} tone="error" onConfirm={closeGuard.discardChanges} />
    </>
  )
}

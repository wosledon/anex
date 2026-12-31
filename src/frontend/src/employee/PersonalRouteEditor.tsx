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
// Modified to validate supplier dependencies and preserve personal route drafts on failure (2026-12-31).

import { useId } from 'react'
import { Controller, useForm, useWatch } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import Alert from '@mui/material/Alert'
import Stack from '@mui/material/Stack'
import { AppButton } from '../components/ui/AppButton'
import { AppDialog } from '../components/ui/AppDialog'
import { AppSelect, type AppSelectOption } from '../components/ui/AppSelect'
import { AppSwitch } from '../components/ui/AppSwitch'
import { AppTextField } from '../components/ui/AppTextField'
import { ConfirmDialog } from '../shared/components/ConfirmDialog'
import type { EmployeeModelView, PersonalRouteView, PersonalSupplierView } from '../shared/api/view-models'
import { personalRouteSchema, type PersonalRouteFormValues } from '../shared/forms/schemas'
import { useDiscardChanges } from '../shared/forms/useDiscardChanges'
import { useI18n } from '../shared/i18n'
import { availableRouteSuppliers, existingRouteValues, newRouteValues, strategyLabels } from './personal-route'

export function PersonalRouteEditor({
  route,
  initialModel,
  models,
  suppliers,
  saving,
  saveError,
  onSaveErrorReset,
  onSave,
  onClose,
}: {
  route?: PersonalRouteView
  initialModel?: EmployeeModelView
  models: EmployeeModelView[]
  suppliers: PersonalSupplierView[]
  saving: boolean
  saveError?: string
  onSaveErrorReset: () => void
  onSave: (values: PersonalRouteFormValues) => Promise<void>
  onClose: () => void
}) {
  const { t } = useI18n()
  const formId = useId()
  const form = useForm<PersonalRouteFormValues>({
    resolver: zodResolver(personalRouteSchema),
    defaultValues: route
      ? { ...existingRouteValues(route), modelId: initialModel?.id ?? route.modelId }
      : newRouteValues(initialModel, suppliers),
  })
  const closeGuard = useDiscardChanges(form.formState.isDirty, onClose)
  const modelId = useWatch({ control: form.control, name: 'modelId' })
  const primaryId = useWatch({ control: form.control, name: 'primarySupplierId' })
  const backupId = useWatch({ control: form.control, name: 'backupSupplierId' })
  const model = models.find((item) => item.id === modelId)
  const compatible = availableRouteSuppliers(suppliers, model)
  const primary = compatible.find((supplier) => supplier.id === primaryId)
  const backup = compatible.find((supplier) => supplier.id === backupId)
  const modelOptions: AppSelectOption[] = models.map((model) => ({
    value: model.id,
    label: <span>{model.name === model.code ? model.name : `${model.name} · ${model.code}`}</span>,
  }))
  if (route && !models.some((model) => model.id === modelId)) {
    modelOptions.push({ value: modelId, label: <span>{route.modelCode} · {t('Unavailable')}</span>, disabled: true })
  }
  const supplierOptions = (id?: string, name?: string): AppSelectOption[] => {
    const options: AppSelectOption[] = compatible.map((supplier) => ({
      value: supplier.id,
      label: <span>{supplier.name} · {t(supplier.models.length === 1 ? '{count} model' : '{count} models', { count: supplier.models.length })}</span>,
    }))
    if (id && !compatible.some((supplier) => supplier.id === id)) {
      options.push({ value: id, label: <span>{name || t('Supplier')} · {t('Unavailable')}</span>, disabled: true })
    }
    return options
  }
  const upstreamOptions = (supplier?: PersonalSupplierView, current?: string): AppSelectOption[] => {
    const options: AppSelectOption[] = supplier?.models.map((name) => ({ value: name, label: <span>{name}</span> })) ?? []
    if (current && !options.some((option) => option.value === current)) {
      options.push({ value: current, label: <span>{current} · {t('Unavailable')}</span>, disabled: true })
    }
    return options
  }
  const busy = saving || form.formState.isSubmitting
  const submit = form.handleSubmit(async (values) => {
    if (busy) return
    if ((!route || values.enabled) && !models.some((model) => model.id === values.modelId)) {
      form.setError('modelId', { message: 'Choose an available model.' })
      return
    }
    if (!primary?.models.includes(values.primaryModel)) {
      form.setError('primaryModel', { message: 'Choose an available primary supplier and model.' })
      return
    }
    if (values.backupSupplierId && !backup?.models.includes(values.backupModel ?? '')) {
      form.setError('backupModel', { message: 'Choose an available backup supplier and model.' })
      return
    }
    await onSave(values)
  })

  return (
    <>
      <AppDialog
        open={!closeGuard.discardOpen}
        onClose={closeGuard.requestClose}
        dismissDisabled={busy}
        title={route ? t('Edit personal route') : t('Create personal route')}
        description={t('Model → model routing strategy → primary supplier → optional backup supplier.')}
        size="md"
        actions={
          <>
            <AppButton color="inherit" onClick={closeGuard.requestClose} disabled={busy}>
              {t('Cancel')}
            </AppButton>
            <AppButton type="submit" form={formId} variant="contained" loading={busy} disabled={Boolean(modelId) && !compatible.length}>
              {t('Save route')}
            </AppButton>
          </>
        }
      >
        <Stack
          component="form"
          id={formId}
          noValidate
          onSubmit={submit}
          onChange={() => {
            if (saveError) onSaveErrorReset()
          }}
          spacing={2.5}
          aria-busy={busy}
        >
          {saveError ? <Alert severity="error">{saveError}</Alert> : null}
          {modelId && !compatible.length ? (
            <Alert severity="info">{t('No compatible supplier is available for this model.')}</Alert>
          ) : null}
          <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
            <Controller
              name="name"
              control={form.control}
              render={({ field, fieldState }) => (
                <AppTextField
                  {...field}
                  autoFocus
                  disabled={busy}
                  label={t('Route name')}
                  error={fieldState.invalid}
                  helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                />
              )}
            />
            <Controller
              name="modelId"
              control={form.control}
              render={({ field, fieldState }) => (
                <AppSelect
                  {...field}
                  disabled={busy || Boolean(route)}
                  onChange={(event) => {
                    field.onChange(event)
                    const defaults = newRouteValues(models.find((item) => item.id === event.target.value), suppliers)
                    form.setValue('primarySupplierId', defaults.primarySupplierId, { shouldDirty: true })
                    form.setValue('primaryModel', defaults.primaryModel, { shouldDirty: true })
                    form.setValue('backupSupplierId', '', { shouldDirty: true })
                    form.setValue('backupModel', '', { shouldDirty: true })
                  }}
                  label={t('Model')}
                  error={fieldState.invalid}
                  helperText={fieldState.error?.message ? t(fieldState.error.message) : route ? t('Create a new route to use a different model.') : undefined}
                  options={modelOptions}
                  placeholder={t('Choose a model.')}
                />
              )}
            />
          </Stack>
          <Controller
            name="strategy"
            control={form.control}
            render={({ field }) => (
              <AppSelect
                {...field}
                disabled={busy}
                label={t('Model routing strategy')}
                options={Object.entries(strategyLabels).map(([value, label]) => ({ value, label }))}
                helperText={t('Lowest cost applies only when prices are configured; otherwise priority routing is used.')}
              />
            )}
          />
          {(['primary', 'backup'] as const).map((kind) => {
            const isPrimary = kind === 'primary'
            const supplier = isPrimary ? primary : backup
            const supplierField = isPrimary ? 'primarySupplierId' : 'backupSupplierId'
            const modelField = isPrimary ? 'primaryModel' : 'backupModel'
            return (
              <Stack key={kind} direction={{ xs: 'column', sm: 'row' }} spacing={2}>
                <Controller
                  name={supplierField}
                  control={form.control}
                  render={({ field, fieldState }) => (
                    <AppSelect
                      {...field}
                      disabled={busy || !modelId || !compatible.length}
                      label={isPrimary ? t('Primary supplier') : t('Backup supplier (optional)')}
                      error={fieldState.invalid}
                      helperText={fieldState.error?.message ? t(fieldState.error.message) : !modelId ? t('Choose a company model to see compatible suppliers.') : undefined}
                      options={[
                        ...(!isPrimary ? [{ value: '', label: t('No backup') }] : []),
                        ...supplierOptions(field.value, isPrimary ? route?.primarySupplier : route?.backupSupplier),
                      ]}
                      placeholder={isPrimary ? t('Choose a primary supplier.') : undefined}
                      onChange={(event) => {
                        field.onChange(event)
                        if (form.getValues(modelField)) {
                          form.setValue(modelField, '', { shouldDirty: true, shouldValidate: true })
                        }
                      }}
                    />
                  )}
                />
                <Controller
                  name={modelField}
                  control={form.control}
                  render={({ field, fieldState }) => (
                    <AppSelect
                      {...field}
                      disabled={busy || !supplier}
                      label={isPrimary ? t('Primary upstream model') : t('Backup upstream model')}
                      error={fieldState.invalid}
                      helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                      options={upstreamOptions(supplier, field.value)}
                      placeholder={isPrimary ? t('Choose the primary upstream model.') : t('Choose a backup model.')}
                    />
                  )}
                />
              </Stack>
            )
          })}
          <Controller
            name="enabled"
            control={form.control}
            render={({ field }) => (
              <AppSwitch checked={field.value} onChange={field.onChange} disabled={busy} label={t('Enable this route')} />
            )}
          />
        </Stack>
      </AppDialog>
      <ConfirmDialog
        open={closeGuard.discardOpen}
        onClose={closeGuard.keepEditing}
        title={t('Discard unsaved changes?')}
        description={t('Your personal route changes will be lost. This cannot be undone.')}
        cancelLabel={t('Keep editing')}
        confirmLabel={t('Discard changes')}
        tone="error"
        onConfirm={closeGuard.discardChanges}
      />
    </>
  )
}

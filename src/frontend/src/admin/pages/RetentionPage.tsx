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
// Modified to space detail values (2026-12-30).
import { useI18n } from '../../shared/i18n'

import { useState } from 'react'
import { useForm, Controller } from 'react-hook-form'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { PageHeader } from '../../components/ui/PageHeader'
import { Panel } from '../../shared/components/Panel'
import { DetailField } from '../../shared/components/DetailField'
import { AppTextField } from '../../components/ui/AppTextField'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppSwitch } from '../../components/ui/AppSwitch'
import { AppButton } from '../../components/ui/AppButton'
import { ConfirmDialog } from '../../shared/components/ConfirmDialog'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import { dataDeletionRequest, settingsRequest } from '../../shared/api/payloads'
import type { SettingsView } from '../../shared/api/view-models'
import type { SettingsFormValues } from '../../shared/forms/schemas'

type RetentionResponse = {
  retention: { prompts: string; securityContextDays: number; auditDays: number; zeroRetention: boolean }
  legalHolds: { id: string }[]
}

type RetentionFormValues = {
  prompts: 'Not retained by default' | 'Security events only'
  securityContextDays: number
  auditDays: number
  zeroRetention: boolean
}

const emptyRetention: RetentionFormValues = {
  prompts: 'Not retained by default',
  securityContextDays: 30,
  auditDays: 365,
  zeroRetention: true,
}

export function RetentionPage() {
  const { t } = useI18n()

  const [open, setOpen] = useState(false)
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<RetentionResponse>(
    queryKeys.admin('retention'),
    '/api/v1/admin/security/retention',
  )
  const settings = useApiQuery<SettingsView>(queryKeys.admin('settings'), '/api/v1/admin/settings')
  const form = useForm<RetentionFormValues>({
    defaultValues: emptyRetention,
    values: data
      ? {
          prompts: data.retention.prompts as RetentionFormValues['prompts'],
          securityContextDays: data.retention.securityContextDays,
          auditDays: data.retention.auditDays,
          zeroRetention: data.retention.zeroRetention,
        }
      : undefined,
  })
  const save = useApiMutation<ReturnType<typeof settingsRequest>>({
    path: '/api/v1/admin/settings',
    method: 'PUT',
    invalidate: [queryKeys.admin('retention'), queryKeys.admin('settings')],
  })
  const remove = useApiMutation<ReturnType<typeof dataDeletionRequest>>({
    path: '/api/v1/admin/security/deletions',
    method: 'POST',
    invalidate: [queryKeys.admin('retention')],
  })

  return (
    <>
      <PageHeader
        title={t('Retention & deletion')}
        description={t(
          'Minimize stored content by default. Legal hold always takes precedence over scheduled deletion.',
        )}
        actions={
          <AppButton
            variant="contained"
            loading={save.isPending}
            disabled={!settings.data}
            onClick={() => {
              if (!settings.data) return
              const retention = form.getValues()
              void save
                .mutateAsync(
                  settingsRequest(
                    {
                      ...settings.data,
                      logLevel: settings.data.logLevel as SettingsFormValues['logLevel'],
                      promptRetention: retention.prompts === 'Not retained by default' ? 'none' : 'security-events',
                      securityRetentionDays: retention.securityContextDays,
                      auditRetentionDays: retention.auditDays,
                    },
                    { zeroDataRetentionPrecedence: retention.zeroRetention },
                  ),
                )
                .then(() => showSnackbar(t('Retention policy saved.')))
                .catch((error: unknown) => showSnackbar(error instanceof Error ? error.message : t('The retention policy could not be saved.'), 'error'))
            }}
          >
            {t('Save policy')}
          </AppButton>
        }
      />
      {isLoading ? (
        <Typography>{t('Loading retention policy…')}</Typography>
      ) : isError || !data ? (
        <ErrorStatePanel onRetry={() => void refetch()} />
      ) : (
        <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', lg: '1fr 1fr' }, gap: 2.5 }}>
          <Panel title={t('Content retention')} bodySx={{ p: 2.5 }}>
            <Stack spacing={2.5}>
              <Controller
                name="prompts"
                control={form.control}
                render={({ field }) => (
                  <AppSelect
                    {...field}
                    label={t('Prompt and response retention')}
                    options={[
                      { value: 'Not retained by default', label: t('Not retained by default') },
                      { value: 'Security events only', label: t('Security events only') },
                    ]}
                  />
                )}
              />
              <Controller
                name="securityContextDays"
                control={form.control}
                render={({ field }) => (
                  <AppTextField
                    {...field}
                    label={t('Security context retention (days)')}
                    type="number"
                    onChange={(event) => field.onChange(Number(event.target.value))}
                  />
                )}
              />
              <Controller
                name="auditDays"
                control={form.control}
                render={({ field }) => (
                  <AppTextField
                    {...field}
                    label={t('Audit retention (days)')}
                    type="number"
                    onChange={(event) => field.onChange(Number(event.target.value))}
                  />
                )}
              />
              <Controller
                name="zeroRetention"
                control={form.control}
                render={({ field }) => (
                  <AppSwitch
                    checked={field.value}
                    onChange={field.onChange}
                    label={t('Zero data retention takes precedence')}
                  />
                )}
              />
              <Typography variant="body2" color="text.secondary">
                {t(
                  'When zero retention conflicts with security-event retention, retain only redacted metadata or hashes.',
                )}
              </Typography>
            </Stack>
          </Panel>
          <Panel title={t('Deletion controls')} bodySx={{ p: 2.5 }}>
            <Stack spacing={2}>
              <Typography variant="body2">{t('Next scheduled cleanup: daily at 03:30')}</Typography>
              <DetailField label="Active legal holds:">{data.legalHolds.length}</DetailField>
              <Typography variant="body2">
                {t('Deletion results and policy changes are written to the audit log.')}
              </Typography>
              <AppButton color="error" variant="outlined" onClick={() => setOpen(true)}>
                {t('Run verified deletion')}
              </AppButton>
            </Stack>
          </Panel>
        </Box>
      )}
      <ConfirmDialog
        open={open}
        onClose={() => setOpen(false)}
        title={t('Run deletion now?')}
        description={t(
          'Eligible expired content will be permanently deleted. Records under legal hold are excluded. This action cannot be undone.',
        )}
        confirmLabel={t('Delete eligible content')}
        tone="error"
        onConfirm={async () => {
          await remove.mutateAsync(dataDeletionRequest())
          showSnackbar(t('Deletion completed; legal holds were preserved.'))
          setOpen(false)
        }}
      />
    </>
  )
}

function ErrorStatePanel({ onRetry }: { onRetry: () => void }) {
  const { t } = useI18n()

  return (
    <Panel title={t('Retention policy could not be loaded')}>
      <AppButton onClick={onRetry}>{t('Try again')}</AppButton>
    </Panel>
  )
}

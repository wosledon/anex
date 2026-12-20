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
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { PageHeader } from '../../components/ui/PageHeader'
import { Panel } from '../../shared/components/Panel'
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

export function RetentionPage() {
  const { t } = useI18n()

  const [open, setOpen] = useState(false)
  const [zeroRetention, setZeroRetention] = useState(true)
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<RetentionResponse>(
    queryKeys.admin('retention'),
    '/api/v1/admin/security/retention',
  )
  const settings = useApiQuery<SettingsView>(queryKeys.admin('settings'), '/api/v1/admin/settings')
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
              void save
                .mutateAsync(
                  settingsRequest({
                    ...settings.data,
                    logLevel: settings.data.logLevel as SettingsFormValues['logLevel'],
                    promptRetention: data?.retention.prompts === 'Not retained by default' ? 'none' : 'security-events',
                    securityRetentionDays: data?.retention.securityContextDays ?? 30,
                    auditRetentionDays: data?.retention.auditDays ?? 365,
                  }),
                )
                .then(() => showSnackbar(t('Retention policy saved.')))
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
              <AppSelect
                label={t('Prompt and response retention')}
                value={data.retention.prompts}
                onChange={() => undefined}
                options={[
                  { value: 'Not retained by default', label: t('Not retained by default') },
                  { value: 'Security events only', label: t('Security events only') },
                ]}
              />
              <AppTextField
                label={t('Security context retention (days)')}
                type="number"
                defaultValue={data.retention.securityContextDays}
              />
              <AppTextField label={t('Audit retention (days)')} type="number" defaultValue={data.retention.auditDays} />
              <AppSwitch
                checked={zeroRetention}
                onChange={setZeroRetention}
                label={t('Zero data retention for supported suppliers')}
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
              <Typography variant="body2">
                {t('Active legal holds:')}
                {data.legalHolds.length}
              </Typography>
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

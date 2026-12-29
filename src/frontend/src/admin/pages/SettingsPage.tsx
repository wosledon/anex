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
// Modified to expose admin-managed authentication providers (2026-12-25).
// Modified to keep settings tabs reachable on narrow screens (2026-12-29).
import { useI18n } from '../../shared/i18n'

import { useState } from 'react'
import { useForm, Controller, useWatch } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import Tabs from '@mui/material/Tabs'
import Tab from '@mui/material/Tab'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppTextField } from '../../components/ui/AppTextField'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppSwitch } from '../../components/ui/AppSwitch'
import { AppCheckboxGroup } from '../../components/ui/AppCheckboxGroup'
import { AppButton } from '../../components/ui/AppButton'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { IdentityProvidersPanel } from '../components/IdentityProvidersPanel'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { settingsSchema, type SettingsFormValues } from '../../shared/forms/schemas'
import { settingsRequest } from '../../shared/api/payloads'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type { SettingsView } from '../../shared/api/view-models'

type ExtraSettingsValues = {
  internalBaseUrl: string
  debugMode: boolean
  notificationChannels: string[]
  recipients: string
  vaultEnabled: boolean
  credentialReferencePrefix: string
}

const emptySettings: SettingsFormValues = {
  environment: 'Production',
  logLevel: 'Information',
  syncSource: 'HR Directory API',
  syncFrequency: 'Daily',
  promptRetention: 'none',
  securityRetentionDays: 30,
  auditRetentionDays: 365,
  accessTokenMinutes: 15,
  refreshTokenHours: 8,
}

const emptyExtraSettings: ExtraSettingsValues = {
  internalBaseUrl: import.meta.env.VITE_API_BASE_URL ?? '',
  debugMode: false,
  notificationChannels: ['Email', 'Webhook'],
  recipients: '',
  vaultEnabled: false,
  credentialReferencePrefix: '',
}

export function SettingsPage() {
  const { t } = useI18n()

  const [tab, setTab] = useState('general')
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<SettingsView>(
    queryKeys.admin('settings'),
    '/api/v1/admin/settings',
  )
  const save = useApiMutation<ReturnType<typeof settingsRequest>>({
    path: '/api/v1/admin/settings',
    method: 'PUT',
    invalidate: [queryKeys.admin('settings')],
  })
  const extras = useForm<ExtraSettingsValues>({
    defaultValues: emptyExtraSettings,
    values: data
      ? {
          internalBaseUrl: data.internalBaseUrl,
          debugMode: data.debugMode,
          notificationChannels: data.notificationChannels,
          recipients: data.defaultRecipientEmployeeIds.join(', '),
          vaultEnabled: data.vaultEnabled,
          credentialReferencePrefix: data.credentialReferencePrefix,
        }
      : undefined,
  })
  const vaultEnabled = useWatch({ control: extras.control, name: 'vaultEnabled' })
  const form = useForm<SettingsFormValues>({
    resolver: zodResolver(settingsSchema),
    defaultValues: emptySettings,
    values: data
      ? {
          environment: data.environment,
          logLevel: data.logLevel as SettingsFormValues['logLevel'],
          syncSource: data.syncSource,
          syncFrequency: data.syncFrequency,
          promptRetention: data.promptRetention,
          securityRetentionDays: data.securityRetentionDays,
          auditRetentionDays: data.auditRetentionDays,
          accessTokenMinutes: data.accessTokenMinutes,
          refreshTokenHours: data.refreshTokenHours,
        }
      : undefined,
  })

  if (isLoading) return <LoadingState label={t('Loading system settings…')} />
  if (isError || !data) return <ErrorState onRetry={() => void refetch()} />

  return (
    <>
      <PageHeader
        title={t('System settings')}
        description={t(
          'Platform administrators configure runtime, directory synchronization, retention, secret providers and notification defaults. Every change is audited.',
        )}
        actions={
          tab === 'auth' ? undefined : (
            <AppButton
              variant="contained"
              loading={save.isPending}
              onClick={form.handleSubmit(async (values) => {
                const extraValues = extras.getValues()
                await save.mutateAsync(
                  settingsRequest(values, {
                    internalBaseUrl: extraValues.internalBaseUrl,
                    debugMode: extraValues.debugMode,
                    notificationChannels: extraValues.notificationChannels,
                    defaultRecipientEmployeeIds: extraValues.recipients.split(',').map((value) => value.trim()).filter(Boolean),
                    vaultEnabled: extraValues.vaultEnabled,
                    credentialReference: extraValues.credentialReferencePrefix,
                  }),
                )
                showSnackbar(t('System settings saved.'))
              })}
            >
              {t('Save changes')}
            </AppButton>
          )
        }
      />
      <Tabs
        value={tab}
        onChange={(_event, value) => setTab(value)}
        variant="scrollable"
        allowScrollButtonsMobile
        aria-label={t('System settings sections')}
        sx={{ mb: 2.5 }}
      >
        <Tab label={t('General')} value="general" />
        <Tab label={t('Organization sync')} value="sync" />
        <Tab label={t('Security & retention')} value="security" />
        <Tab label={t('Notifications')} value="notifications" />
        <Tab label={t('Secret management')} value="secrets" />
        <Tab label={t('Authentication providers')} value="auth" />
      </Tabs>
      {tab === 'auth' ? <IdentityProvidersPanel /> : null}
      {tab === 'general' ? (
        <Panel title={t('Runtime environment')} bodySx={{ p: 2.5 }}>
          <Stack spacing={2.5} sx={{ maxWidth: 720 }}>
            <AppTextField
              label={t('Environment')}
              value={data.environment}
              disabled
              helperText={t('Environment is configured at deployment.')}
            />
            <Controller
              name="logLevel"
              control={form.control}
              render={({ field }) => (
                <AppSelect
                  {...field}
                  label={t('Log level')}
                  options={['Verbose', 'Debug', 'Information', 'Warning', 'Error'].map((value) => ({
                    value,
                    label: value,
                  }))}
                />
              )}
            />
            <Controller
              name="internalBaseUrl"
              control={extras.control}
              render={({ field }) => <AppTextField {...field} label={t('Internal gateway address')} />}
            />
            <Controller
              name="debugMode"
              control={extras.control}
              render={({ field }) => <AppSwitch checked={field.value} onChange={field.onChange} label={t('Debug mode')} />}
            />
            <Typography variant="body2" color="text.secondary">
              {t('External telemetry is optional and off by default. Basic Serilog logging remains enabled.')}
            </Typography>
          </Stack>
        </Panel>
      ) : null}
      {tab === 'sync' ? (
        <Panel title={t('Organization API synchronization')} bodySx={{ p: 2.5 }}>
          <Stack spacing={2.5} sx={{ maxWidth: 720 }}>
            <Controller
              name="syncSource"
              control={form.control}
              render={({ field }) => <AppTextField {...field} label={t('Synchronization source')} />}
            />
            <Controller
              name="syncFrequency"
              control={form.control}
              render={({ field }) => <AppTextField {...field} label={t('Frequency')} />}
            />
            <AppTextField label={t('Authentication')} defaultValue={data.syncAuth} InputProps={{ readOnly: true }} />
            <AppTextField
              label={t('Failure retry policy')}
              defaultValue="Exponential backoff · maximum 5 attempts"
              InputProps={{ readOnly: true }}
            />
            <Typography variant="body2" color="text.secondary">
              {t(
                'HR is authoritative. Conflicts are marked for confirmation or resolved by approved node override rules.',
              )}
            </Typography>
          </Stack>
        </Panel>
      ) : null}
      {tab === 'security' ? (
        <Panel title={t('Security and retention')} bodySx={{ p: 2.5 }}>
          <Stack spacing={2.5} sx={{ maxWidth: 720 }}>
            <Controller
              name="promptRetention"
              control={form.control}
              render={({ field }) => (
                <AppSelect
                  {...field}
                  label={t('Raw prompt and response retention')}
                  options={[
                    { value: 'none', label: t('Do not retain by default') },
                    { value: 'security-events', label: t('Retain only for security events') },
                  ]}
                />
              )}
            />
            <Controller
              name="securityRetentionDays"
              control={form.control}
              render={({ field, fieldState }) => (
                <AppTextField
                  {...field}
                  label={t('Security context days')}
                  type="number"
                  onChange={(event) => field.onChange(Number(event.target.value))}
                  error={fieldState.invalid}
                  helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                />
              )}
            />
            <Controller
              name="auditRetentionDays"
              control={form.control}
              render={({ field, fieldState }) => (
                <AppTextField
                  {...field}
                  label={t('Audit retention days')}
                  type="number"
                  onChange={(event) => field.onChange(Number(event.target.value))}
                  error={fieldState.invalid}
                  helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                />
              )}
            />
            <Stack direction="row" spacing={2}>
              <Controller
                name="accessTokenMinutes"
                control={form.control}
                render={({ field }) => (
                  <AppTextField
                    {...field}
                    label={t('Access token minutes')}
                    type="number"
                    onChange={(event) => field.onChange(Number(event.target.value))}
                  />
                )}
              />
              <Controller
                name="refreshTokenHours"
                control={form.control}
                render={({ field }) => (
                  <AppTextField
                    {...field}
                    label={t('Refresh token hours')}
                    type="number"
                    onChange={(event) => field.onChange(Number(event.target.value))}
                  />
                )}
              />
            </Stack>
          </Stack>
        </Panel>
      ) : null}
      {tab === 'notifications' ? (
        <Panel title={t('Default notification channels')} bodySx={{ p: 2.5 }}>
          <Stack spacing={2.5} sx={{ maxWidth: 720 }}>
            <Controller
              name="notificationChannels"
              control={extras.control}
              render={({ field }) => (
                <AppCheckboxGroup
                  label={t('Channels')}
                  value={field.value}
                  onChange={field.onChange}
                  options={['Email', 'Webhook', 'Slack', 'Teams', 'Feishu', 'WeCom'].map((value) => ({
                    value,
                    label: value,
                  }))}
                />
              )}
            />
            <Controller
              name="recipients"
              control={extras.control}
              render={({ field }) => (
                <AppTextField
                  {...field}
                  label={t('Default recipient employee IDs')}
                  helperText={t('Comma-separated employee IDs. Channel secrets are injected at deployment.')}
                />
              )}
            />
            <Typography variant="body2" color="text.secondary">
              {t('Connection secrets are injected at deployment and never returned to the browser.')}
            </Typography>
          </Stack>
        </Panel>
      ) : null}
      {tab === 'secrets' ? (
        <Panel title={t('Secret management')} bodySx={{ p: 2.5 }}>
          <Stack spacing={2.5} sx={{ maxWidth: 720 }}>
            <Controller
              name="vaultEnabled"
              control={extras.control}
              render={({ field }) => (
                <AppSwitch checked={field.value} onChange={field.onChange} label={t('Use external Vault / KMS adapter')} />
              )}
            />
            <Controller
              name="credentialReferencePrefix"
              control={extras.control}
              render={({ field }) => (
                <AppTextField {...field} label={t('Credential reference prefix')} disabled={!vaultEnabled} />
              )}
            />
            <Typography variant="body2" color="text.secondary">
              {t(
                'Vault and KMS are optional adapters. Minimal deployment uses ASP.NET Core Data Protection and system credential storage.',
              )}
            </Typography>
          </Stack>
        </Panel>
      ) : null}
    </>
  )
}

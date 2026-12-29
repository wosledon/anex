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
// Modified to prevent observability edits before settings have loaded (2026-12-29).
import { useI18n } from '../../shared/i18n'

import { useForm, Controller, useWatch } from 'react-hook-form'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppDataGrid, type GridColDef } from '../../components/ui/AppDataGrid'
import { AppButton } from '../../components/ui/AppButton'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppSwitch } from '../../components/ui/AppSwitch'
import { AppTextField } from '../../components/ui/AppTextField'
import { StatusChip } from '../../components/ui/StatusChip'
import { MetricRail } from '../../components/ui/MetricRail'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { formatDate, number } from '../../shared/format'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type { DiagnosticView, SettingsView } from '../../shared/api/view-models'
import { settingsRequest } from '../../shared/api/payloads'
import type { SettingsFormValues } from '../../shared/forms/schemas'
import type { components } from '../../shared/api-schema'

type DiagnosticsResponse = { items: DiagnosticView[]; mode: string; observability: boolean }
type DiagnosticsFormValues = { mode: string; telemetry: boolean; otlpEndpoint: string }

const emptyDiagnostics: DiagnosticsFormValues = { mode: 'normal', telemetry: false, otlpEndpoint: '' }

export function DiagnosticsPage() {
  const { t } = useI18n()

  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<DiagnosticsResponse>(
    queryKeys.admin('diagnostics'),
    '/api/v1/admin/config-releases/diagnostics',
  )
  const settings = useApiQuery<SettingsView>(queryKeys.admin('settings'), '/api/v1/admin/settings')
  const saveSettings = useApiMutation<ReturnType<typeof settingsRequest>>({
    path: '/api/v1/admin/settings',
    method: 'PUT',
    invalidate: [queryKeys.admin('diagnostics'), queryKeys.admin('settings')],
  })
  const runMode = useApiMutation<components['schemas']['RuntimeSettings']>({
    path: '/api/v1/admin/config-releases/run-mode',
    method: 'POST',
    invalidate: [queryKeys.admin('diagnostics')],
  })
  const form = useForm<DiagnosticsFormValues>({
    defaultValues: emptyDiagnostics,
    values: settings.data
      ? {
          mode: settings.data.operatingMode,
          telemetry: settings.data.observabilityEnabled,
          otlpEndpoint: settings.data.otlpEndpoint ?? '',
        }
      : undefined,
  })
  const mode = useWatch({ control: form.control, name: 'mode' })
  const telemetry = useWatch({ control: form.control, name: 'telemetry' })
  const otlpEndpoint = useWatch({ control: form.control, name: 'otlpEndpoint' })
  const columns: GridColDef<DiagnosticView>[] = [
    { field: 'service', headerName: t('Service'), width: 220 },
    {
      field: 'status',
      headerName: t('Health'),
      width: 140,
      renderCell: ({ value }) => <StatusChip label={t(String(value))} />,
    },
    {
      field: 'latency',
      headerName: t('Latency'),
      width: 140,
      type: 'number',
      valueFormatter: (value) => `${number(Number(value))} ms`,
    },
    { field: 'detail', headerName: t('Diagnostic detail'), width: 480 },
    { field: 'checkedAt', headerName: t('Checked'), width: 180, valueFormatter: (value) => formatDate(String(value)) },
  ]

  return (
    <>
      <PageHeader
        title={t('System diagnostics')}
        description={t(
          'Check service readiness, configuration loading, instance state and optional external telemetry without exposing secrets.',
        )}
        actions={
          <AppButton
            variant="outlined"
            onClick={() => {
              void refetch()
              showSnackbar(t('Diagnostics refreshed.'))
            }}
          >
            {t('Run diagnostics')}
          </AppButton>
        }
      />
      {data ? (
        <MetricRail
          metrics={[
            {
              label: t('Healthy services'),
              value: `${data.items.filter((item) => item.status === 'healthy').length}/${data.items.length}`,
              tone: 'positive',
            },
            {
              label: t('Degraded services'),
              value: data.items.filter((item) => item.status === 'degraded').length,
              tone: 'warning',
            },
            { label: t('Running mode'), value: mode },
            {
              label: t('External telemetry'),
              value: telemetry ? t('Enabled') : t('Disabled'),
              detail: t('Basic logging always on'),
            },
          ]}
        />
      ) : null}
      <Panel title={t('Service checks')} bodySx={{ p: 2.5 }} sx={{ mt: 2.5 }}>
        {isLoading ? (
          <LoadingState />
        ) : isError || !data ? (
          <ErrorState onRetry={() => void refetch()} />
        ) : (
          <AppDataGrid rows={data.items} columns={columns} getRowId={(row) => `${row.service}:${row.checkedAt}`} />
        )}
      </Panel>
      <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', md: '1fr 1fr' }, gap: 2.5, mt: 2.5 }}>
        <Panel title={t('Runtime controls')} bodySx={{ p: 2.5 }}>
          <Stack spacing={2.5}>
            <Controller
              name="mode"
              control={form.control}
              render={({ field }) => (
                <AppSelect
                  {...field}
                  label={t('Running mode')}
                  options={['normal', 'maintenance', 'read-only', 'degraded', 'emergency'].map((value) => ({
                    value,
                    label: t(value),
                  }))}
                />
              )}
            />
            <AppButton
              variant="outlined"
              loading={runMode.isPending}
              onClick={async () => {
                await runMode.mutateAsync({
                  internalBaseUrl: import.meta.env.VITE_API_BASE_URL ?? 'http://127.0.0.1:5022',
                  logLevel: 'Information',
                  featureFlags: {},
                  debugMode: false,
                  operatingMode: mode as unknown as components['schemas']['OperatingMode'],
                })
                showSnackbar(t('Runtime mode changed to {mode}.', { mode: t(mode) }))
              }}
            >
              {t('Apply mode')}
            </AppButton>
          </Stack>
        </Panel>
        <Panel title={t('Optional observability')} bodySx={{ p: 2.5 }}>
          <Stack spacing={2}>
            <Controller
              name="telemetry"
              control={form.control}
              render={({ field }) => (
                <AppSwitch
                  checked={field.value}
                  onChange={field.onChange}
                  disabled={!settings.data}
                  label={t('Enable external OpenTelemetry export')}
                />
              )}
            />
            <Controller
              name="otlpEndpoint"
              control={form.control}
              render={({ field }) => (
                <AppTextField
                  {...field}
                  label={t('OTLP endpoint')}
                  disabled={!settings.data || !telemetry}
                  placeholder="https://collector.example:4317"
                />
              )}
            />
            <AppButton
              variant="outlined"
              loading={saveSettings.isPending}
              disabled={!settings.data}
              onClick={() => {
                if (!settings.data) return
                void saveSettings
                  .mutateAsync(
                    settingsRequest(
                      {
                        ...settings.data,
                        logLevel: settings.data.logLevel as SettingsFormValues['logLevel'],
                        promptRetention: settings.data.promptRetention,
                        securityRetentionDays: settings.data.securityRetentionDays,
                        auditRetentionDays: settings.data.auditRetentionDays,
                        accessTokenMinutes: settings.data.accessTokenMinutes,
                        refreshTokenHours: settings.data.refreshTokenHours,
                      },
                      {
                        observabilityEnabled: telemetry,
                        otlpEndpoint: telemetry ? otlpEndpoint || null : null,
                        internalBaseUrl: settings.data.internalBaseUrl,
                        debugMode: settings.data.debugMode,
                        notificationChannels: settings.data.notificationChannels,
                        defaultRecipientEmployeeIds: settings.data.defaultRecipientEmployeeIds,
                        vaultEnabled: settings.data.vaultEnabled,
                        credentialReference: settings.data.credentialReferencePrefix,
                      },
                    ),
                  )
                  .then(() => showSnackbar(t('Observability settings saved.')))
                  .catch((error: unknown) => showSnackbar(error instanceof Error ? error.message : t('Observability settings could not be saved.'), 'error'))
              }}
            >
              {t('Save telemetry settings')}
            </AppButton>
            <Typography variant="body2" color="text.secondary">
              {t(
                'When disabled, no exporter is registered and no Collector connection is required. Metrics and logs never contain credentials or raw prompts.',
              )}
            </Typography>
          </Stack>
        </Panel>
      </Box>
    </>
  )
}

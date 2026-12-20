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
import { AppDataGrid, type GridColDef } from '../../components/ui/AppDataGrid'
import { AppButton } from '../../components/ui/AppButton'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppSwitch } from '../../components/ui/AppSwitch'
import { StatusChip } from '../../components/ui/StatusChip'
import { MetricRail } from '../../components/ui/MetricRail'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { formatDate, number } from '../../shared/format'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type { DiagnosticView } from '../../shared/api/view-models'
import type { components } from '../../shared/api-schema'

type DiagnosticsResponse = { items: DiagnosticView[]; mode: string; observability: boolean }

export function DiagnosticsPage() {
  const { t } = useI18n()

  const [mode, setMode] = useState('normal')
  const [telemetry, setTelemetry] = useState(false)
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<DiagnosticsResponse>(
    queryKeys.admin('diagnostics'),
    '/api/v1/admin/config-releases/diagnostics',
  )
  const runMode = useApiMutation<components['schemas']['RuntimeSettings']>({
    path: '/api/v1/admin/config-releases/run-mode',
    method: 'POST',
    invalidate: [queryKeys.admin('diagnostics')],
  })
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
            { label: t('Running mode'), value: data.mode },
            {
              label: t('External telemetry'),
              value: data.observability ? t('Enabled') : t('Disabled'),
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
          <AppDataGrid rows={data.items} columns={columns} />
        )}
      </Panel>
      <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', md: '1fr 1fr' }, gap: 2.5, mt: 2.5 }}>
        <Panel title={t('Runtime controls')} bodySx={{ p: 2.5 }}>
          <Stack spacing={2.5}>
            <AppSelect
              label={t('Running mode')}
              value={mode}
              onChange={(event) => setMode(event.target.value)}
              options={['normal', 'maintenance', 'read-only', 'degraded', 'emergency'].map((value) => ({
                value,
                label: t(value),
              }))}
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
            <AppSwitch checked={telemetry} onChange={setTelemetry} label={t('Enable external OpenTelemetry export')} />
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

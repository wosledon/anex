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
// Modified for the responsive dialog system (2026-12-23).
// Modified to space detail values (2026-12-30).
import { useI18n } from '../../shared/i18n'

import { useMemo, useState } from 'react'
import { useForm, Controller } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { Link } from 'react-router-dom'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppDataGrid, type GridColDef } from '../../components/ui/AppDataGrid'
import { AppButton } from '../../components/ui/AppButton'
import { AppTextField } from '../../components/ui/AppTextField'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppCheckboxGroup } from '../../components/ui/AppCheckboxGroup'
import { AppDialog } from '../../components/ui/AppDialog'
import { StatusChip } from '../../components/ui/StatusChip'
import { MetricRail } from '../../components/ui/MetricRail'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { FilterBar } from '../../shared/components/FilterBar'
import { DetailDrawer } from '../../shared/components/DetailDrawer'
import { DetailField } from '../../shared/components/DetailField'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { alertRuleSchema, type AlertRuleFormValues } from '../../shared/forms/schemas'
import { downloadCsv, formatDate } from '../../shared/format'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type { AlertView } from '../../shared/api/view-models'
import type { components } from '../../shared/api-schema'
import { alertRuleRequest } from '../../shared/api/payloads'

type AlertsResponse = {
  items: AlertView[]
  channels: string[]
  suppression: { id: string; name: string; scope: string; until: string; status: string }[]
}

export function AlertsPage() {
  const { t } = useI18n()

  const [search, setSearch] = useState('')
  const [category, setCategory] = useState('')
  const [status, setStatus] = useState('')
  const [selected, setSelected] = useState<AlertView | null>(null)
  const [open, setOpen] = useState(false)
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<AlertsResponse>(
    queryKeys.admin('alerts'),
    '/api/v1/admin/alerts',
  )
  const acknowledge = useApiMutation<{ id: string }>({
    path: (body) => `/api/v1/admin/alerts/${body.id}/acknowledge`,
    method: 'POST',
    invalidate: [queryKeys.admin('alerts')],
  })
  const resolve = useApiMutation<components['schemas']['ResolveAlertRequest']>({
    path: (body) => `/api/v1/admin/alerts/${body.alertId}/resolve`,
    method: 'POST',
    invalidate: [queryKeys.admin('alerts')],
  })
  const createRule = useApiMutation<ReturnType<typeof alertRuleRequest>>({
    path: '/api/v1/admin/alerts/rules',
    method: 'POST',
    invalidate: [queryKeys.admin('alerts')],
  })
  const form = useForm<AlertRuleFormValues>({
    resolver: zodResolver(alertRuleSchema),
    defaultValues: {
      name: '',
      category: 'runtime',
      metric: 'p95_latency',
      threshold: 1200,
      durationMinutes: 5,
      severity: 'warning',
      channels: ['Email'],
    },
  })
  const rows = useMemo(
    () =>
      data?.items.filter(
        (alert) =>
          (!search || `${alert.rule} ${alert.object} ${alert.owner}`.toLowerCase().includes(search.toLowerCase())) &&
          (!category || alert.category === category) &&
          (!status || alert.status === status),
      ) ?? [],
    [data, search, category, status],
  )
  const columns: GridColDef<AlertView>[] = [
    {
      field: 'category',
      headerName: t('Category'),
      width: 120,
      renderCell: ({ value }) => (
        <StatusChip
          label={t(String(value))}
          tone={value === 'security' ? 'error' : value === 'cost' ? 'warning' : 'info'}
          variant="outlined"
        />
      ),
    },
    { field: 'rule', headerName: t('Rule'), width: 230 },
    { field: 'object', headerName: t('Object'), width: 200 },
    {
      field: 'severity',
      headerName: t('Severity'),
      width: 120,
      renderCell: ({ value }) => (
        <StatusChip
          label={t(String(value))}
          tone={value === 'critical' ? 'error' : value === 'warning' ? 'warning' : 'info'}
          variant="outlined"
        />
      ),
    },
    {
      field: 'status',
      headerName: t('Status'),
      width: 140,
      renderCell: ({ value }) => <StatusChip label={t(String(value))} />,
    },
    { field: 'owner', headerName: t('Owner'), width: 190 },
    {
      field: 'triggeredAt',
      headerName: t('Triggered'),
      width: 170,
      valueFormatter: (value) => formatDate(String(value)),
    },
    {
      field: 'actions',
      headerName: '',
      width: 120,
      sortable: false,
      filterable: false,
      renderCell: ({ row }) => (
        <AppButton
          size="small"
          onClick={(event) => {
            event.stopPropagation()
            void (
              row.status === 'firing'
                ? acknowledge.mutateAsync({ id: row.id })
                : resolve.mutateAsync({ alertId: row.id, resolution: 'Resolved from Anex web console' })
            ).then(() => showSnackbar(t('Alert status updated.')))
          }}
        >
          {row.status === 'firing' ? t('Acknowledge') : t('Resolve')}
        </AppButton>
      ),
    },
  ]

  return (
    <>
      <PageHeader
        title={t('Unified alert center')}
        description={t(
          'Runtime, cost, security and model alerts share one queue. Security events remain owned by the security center.',
        )}
        actions={
          <>
            <AppButton
              variant="outlined"
              onClick={() => {
                if (data) downloadCsv('anex-alerts.csv', data.items)
                showSnackbar(t('Alert history exported.'))
              }}
            >
              {t('Export history')}
            </AppButton>
            <AppButton variant="contained" onClick={() => setOpen(true)}>
              {t('Create rule')}
            </AppButton>
          </>
        }
      />
      {data ? (
        <MetricRail
          metrics={[
            {
              label: t('Firing'),
              value: data.items.filter((alert) => alert.status === 'firing').length,
              tone: 'critical',
            },
            {
              label: t('Acknowledged'),
              value: data.items.filter((alert) => alert.status === 'acknowledged').length,
              tone: 'warning',
            },
            {
              label: t('Resolved'),
              value: data.items.filter((alert) => alert.status === 'resolved').length,
              tone: 'positive',
            },
            { label: t('Notification channels'), value: data.channels.length },
          ]}
        />
      ) : null}
      <Panel title={t('Alert events')} bodySx={{ p: 2.5 }} sx={{ mt: 2.5 }}>
        <FilterBar
          search={search}
          onSearchChange={setSearch}
          searchLabel={t('Rule, object or owner')}
          filters={[
            {
              name: 'category',
              label: t('Category'),
              value: category,
              onChange: setCategory,
              options: ['runtime', 'cost', 'security', 'model'].map((value) => ({ value, label: value })),
            },
            {
              name: 'status',
              label: t('Status'),
              value: status,
              onChange: setStatus,
              options: ['firing', 'acknowledged', 'resolved'].map((value) => ({ value, label: value })),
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
      <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', md: '1fr 1fr' }, gap: 2.5, mt: 2.5 }}>
        <Panel title={t('Notification channels')} bodySx={{ p: 2.5 }}>
          <Stack direction="row" spacing={1} flexWrap="wrap">
            {data?.channels.map((channel) => (
              <StatusChip key={channel} label={channel} tone="info" variant="outlined" />
            ))}
          </Stack>
        </Panel>
        <Panel title={t('Suppression windows')} bodySx={{ p: 2.5 }}>
          <Stack spacing={1.5}>
            {data?.suppression.map((item) => (
              <Stack key={item.id} direction="row" justifyContent="space-between">
                <Typography variant="body2">{item.name}</Typography>
                <StatusChip label={t(String(item.status))} />
              </Stack>
            ))}
          </Stack>
        </Panel>
      </Box>
      <DetailDrawer
        open={Boolean(selected)}
        onClose={() => setSelected(null)}
        title={selected?.rule ?? t('Alert')}
        subtitle={selected?.object}
        actions={
          <>
            <AppButton
              component={Link}
              to={selected?.category === 'security' ? '/admin/security' : '/admin/diagnostics'}
              onClick={() => setSelected(null)}
            >
              {t('Investigate')}
            </AppButton>
            <AppButton
              variant="contained"
              onClick={async () => {
                if (!selected) return
                await resolve.mutateAsync({ alertId: selected.id, resolution: 'Resolved from Anex web console' })
                showSnackbar(t('Alert resolved.'))
                setSelected(null)
              }}
            >
              {t('Resolve')}
            </AppButton>
          </>
        }
      >
        {selected ? (
          <Stack spacing={2}>
            <StatusChip
              label={t(String(selected.severity))}
              tone={selected.severity === 'critical' ? 'error' : 'warning'}
            />
            <StatusChip label={t(String(selected.status))} />
            <DetailField label="Owner:">{selected.owner}</DetailField>
            <DetailField label="Triggered:">{formatDate(selected.triggeredAt)}</DetailField>
            <Typography variant="body2" color="text.secondary">
              {t(
                'Acknowledge ownership, investigate the object, then resolve. Escalation continues until acknowledgment.',
              )}
            </Typography>
          </Stack>
        ) : null}
      </DetailDrawer>
      <AppDialog
        open={open}
        onClose={() => setOpen(false)}
        title={t('Create alert rule')}
        size="lg"
        actions={
          <>
            <AppButton color="inherit" onClick={() => setOpen(false)}>
              {t('Cancel')}
            </AppButton>
            <AppButton
              variant="contained"
              loading={createRule.isPending}
              onClick={form.handleSubmit(async (values) => {
                await createRule.mutateAsync(alertRuleRequest(values))
                showSnackbar(t('Alert rule created.'))
                setOpen(false)
              })}
            >
              {t('Save rule')}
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
                label={t('Rule name')}
                error={fieldState.invalid}
                helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
              />
            )}
          />
          <Stack direction="row" spacing={2}>
            <Controller
              name="category"
              control={form.control}
              render={({ field }) => (
                <AppSelect
                  {...field}
                  label={t('Category')}
                  options={['runtime', 'cost', 'security', 'model'].map((value) => ({ value, label: t(value) }))}
                />
              )}
            />
            <Controller
              name="severity"
              control={form.control}
              render={({ field }) => (
                <AppSelect
                  {...field}
                  label={t('Severity')}
                  options={['info', 'warning', 'critical'].map((value) => ({ value, label: t(value) }))}
                />
              )}
            />
          </Stack>
          <Controller
            name="metric"
            control={form.control}
            render={({ field }) => <AppTextField {...field} label={t('Metric')} />}
          />
          <Stack direction="row" spacing={2}>
            <Controller
              name="threshold"
              control={form.control}
              render={({ field, fieldState }) => (
                <AppTextField
                  {...field}
                  label={t('Threshold')}
                  type="number"
                  onChange={(event) => field.onChange(Number(event.target.value))}
                  error={fieldState.invalid}
                  helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                />
              )}
            />
            <Controller
              name="durationMinutes"
              control={form.control}
              render={({ field }) => (
                <AppTextField
                  {...field}
                  label={t('Duration (minutes)')}
                  type="number"
                  onChange={(event) => field.onChange(Number(event.target.value))}
                />
              )}
            />
          </Stack>
          <Controller
            name="channels"
            control={form.control}
            render={({ field, fieldState }) => (
              <AppCheckboxGroup
                {...field}
                label={t('Notification channels')}
                value={field.value}
                onChange={field.onChange}
                options={(data?.channels ?? []).map((value) => ({ value, label: value }))}
                error={fieldState.invalid}
                helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
              />
            )}
          />
        </Stack>
      </AppDialog>
    </>
  )
}

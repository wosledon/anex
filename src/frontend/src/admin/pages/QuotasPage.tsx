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
import { useI18n } from '../../shared/i18n'

import { useState } from 'react'
import { useForm, Controller } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import LinearProgress from '@mui/material/LinearProgress'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppDataGrid, type GridColDef } from '../../components/ui/AppDataGrid'
import { AppButton } from '../../components/ui/AppButton'
import { AppTextField } from '../../components/ui/AppTextField'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppSwitch } from '../../components/ui/AppSwitch'
import { AppDialog } from '../../components/ui/AppDialog'
import { StatusChip } from '../../components/ui/StatusChip'
import { MetricRail } from '../../components/ui/MetricRail'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { quotaSchema, type QuotaFormValues } from '../../shared/forms/schemas'
import { quotaRequest } from '../../shared/api/payloads'
import { compact, number, percent } from '../../shared/format'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type { QuotaView, QueryPage } from '../../shared/api/view-models'

type QuotaResponse = QueryPage<QuotaView> & {
  rateLimits: { id: string; scope: string; dimension: string; limit: number; window: string }[]
}

export function QuotasPage() {
  const { t } = useI18n()

  const [open, setOpen] = useState(false)
  const [notifyAllow, setNotifyAllow] = useState(false)
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<QuotaResponse>(
    queryKeys.admin('quotas'),
    '/api/v1/admin/quotas',
  )
  const mutation = useApiMutation<ReturnType<typeof quotaRequest>>({
    path: '/api/v1/admin/quotas',
    method: 'POST',
    invalidate: [queryKeys.admin('quotas')],
  })
  const form = useForm<QuotaFormValues>({
    resolver: zodResolver(quotaSchema),
    defaultValues: { scope: '', dimension: 'tokens', limit: 1000000, period: 'month', overagePolicy: 'reject' },
  })
  const columns: GridColDef<QuotaView>[] = [
    { field: 'scope', headerName: t('Scope'), width: 220 },
    {
      field: 'dimension',
      headerName: t('Dimension'),
      width: 130,
      renderCell: ({ value }) => <StatusChip label={t(String(value))} tone="info" variant="outlined" />,
    },
    {
      field: 'used',
      headerName: t('Used'),
      width: 130,
      type: 'number',
      valueFormatter: (value) => compact(Number(value)),
    },
    {
      field: 'total',
      headerName: t('Limit'),
      width: 130,
      type: 'number',
      valueFormatter: (value) => compact(Number(value)),
    },
    {
      field: 'usage',
      headerName: t('Utilization'),
      width: 240,
      renderCell: ({ row }) => (
        <Stack direction="row" spacing={1.5} alignItems="center">
          <LinearProgress
            variant="determinate"
            value={Math.min((row.used / row.total) * 100, 100)}
            color={row.status === 'exceeded' ? 'error' : row.status === 'near-limit' ? 'warning' : 'primary'}
            sx={{ width: 120, height: 6, borderRadius: 3 }}
          />
          <Typography variant="body2">{percent((row.used / row.total) * 100, 0)}</Typography>
        </Stack>
      ),
    },
    { field: 'period', headerName: t('Period'), width: 180 },
    {
      field: 'overagePolicy',
      headerName: t('Overage policy'),
      width: 180,
      renderCell: ({ value }) => (
        <StatusChip
          label={String(value).replaceAll('-', ' ')}
          tone={value === 'notify-and-allow' ? 'warning' : 'default'}
          variant="outlined"
        />
      ),
    },
    {
      field: 'status',
      headerName: t('Status'),
      width: 130,
      renderCell: ({ value }) => <StatusChip label={t(String(value))} />,
    },
  ]

  return (
    <>
      <PageHeader
        title={t('Quotas & limits')}
        description={t(
          'Request, token, concurrency and call-count quotas are enforced before upstream calls. Default behavior is rejection, not automatic allow.',
        )}
        actions={
          <AppButton variant="contained" onClick={() => setOpen(true)}>
            {t('Create quota')}
          </AppButton>
        }
      />
      {data ? (
        <MetricRail
          metrics={[
            { label: t('Quota policies'), value: data.items.length },
            {
              label: t('Near limit'),
              value: data.items.filter((quota) => quota.status === 'near-limit').length,
              tone: 'warning',
            },
            {
              label: t('Exceeded'),
              value: data.items.filter((quota) => quota.status === 'exceeded').length,
              tone: 'critical',
            },
            { label: t('Rate-limit rules'), value: data.rateLimits.length },
          ]}
        />
      ) : null}
      <Panel title={t('Quota policies')} bodySx={{ p: 2.5 }} sx={{ mt: 2.5 }}>
        {isLoading ? (
          <LoadingState />
        ) : isError || !data ? (
          <ErrorState onRetry={() => void refetch()} />
        ) : (
          <AppDataGrid rows={data.items} columns={columns} />
        )}
      </Panel>
      <Panel
        title={t('Rate limits')}
        description={t('Short-window controls complement billing-period quotas.')}
        bodySx={{ p: 2.5 }}
        sx={{ mt: 2.5 }}
      >
        {data ? (
          <AppDataGrid
            rows={data.rateLimits}
            columns={[
              { field: 'scope', headerName: t('Scope'), width: 240 },
              { field: 'dimension', headerName: t('Dimension'), width: 160 },
              {
                field: 'limit',
                headerName: t('Limit'),
                width: 160,
                type: 'number',
                valueFormatter: (value) => number(Number(value)),
              },
              { field: 'window', headerName: t('Window'), width: 160 },
            ]}
          />
        ) : null}
      </Panel>
      <AppDialog
        open={open}
        onClose={() => setOpen(false)}
        title={t('Create quota policy')}
        size="md"
        actions={
          <>
            <AppButton color="inherit" onClick={() => setOpen(false)}>
              {t('Cancel')}
            </AppButton>
            <AppButton
              variant="contained"
              loading={mutation.isPending}
              onClick={form.handleSubmit(async (values) => {
                await mutation.mutateAsync(
                  quotaRequest({ ...values, overagePolicy: notifyAllow ? 'notify-and-allow' : values.overagePolicy }),
                )
                showSnackbar(t('Quota policy created.'))
                setOpen(false)
              })}
            >
              {t('Save quota')}
            </AppButton>
          </>
        }
      >
        <Stack component="form" spacing={2.5} sx={{ pt: 1 }}>
          <Controller
            name="scope"
            control={form.control}
            render={({ field, fieldState }) => (
              <AppTextField
                {...field}
                label={t('Scope')}
                error={fieldState.invalid}
                helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
              />
            )}
          />
          <Controller
            name="dimension"
            control={form.control}
            render={({ field }) => (
              <AppSelect
                {...field}
                label={t('Dimension')}
                options={['requests', 'tokens', 'concurrency', 'calls'].map((value) => ({ value, label: t(value) }))}
              />
            )}
          />
          <Controller
            name="limit"
            control={form.control}
            render={({ field, fieldState }) => (
              <AppTextField
                {...field}
                label={t('Limit')}
                type="number"
                onChange={(event) => field.onChange(Number(event.target.value))}
                error={fieldState.invalid}
                helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
              />
            )}
          />
          <Controller
            name="period"
            control={form.control}
            render={({ field }) => (
              <AppSelect
                {...field}
                label={t('Period')}
                options={['hour', 'day', 'week', 'month'].map((value) => ({ value, label: t(value) }))}
              />
            )}
          />
          <Controller
            name="overagePolicy"
            control={form.control}
            render={({ field }) => (
              <AppSelect
                {...field}
                label={t('Overage policy')}
                disabled={notifyAllow}
                options={[
                  { value: 'reject', label: t('Reject (default)') },
                  { value: 'queue', label: t('Queue') },
                  { value: 'degrade', label: t('Degrade') },
                  { value: 'read-only', label: t('Read-only') },
                  { value: 'notify-and-allow', label: t('Notify then allow') },
                ]}
              />
            )}
          />
          <AppSwitch
            checked={notifyAllow}
            onChange={(value) => {
              setNotifyAllow(value)
              form.setValue('overagePolicy', value ? 'notify-and-allow' : 'reject')
            }}
            label={t('Explicitly allow notification-then-allow')}
          />
          {notifyAllow ? (
            <Typography variant="caption" color="warning.main">
              {t('This opt-in permits over-quota traffic and must be approved by the organization.')}
            </Typography>
          ) : null}
        </Stack>
      </AppDialog>
    </>
  )
}

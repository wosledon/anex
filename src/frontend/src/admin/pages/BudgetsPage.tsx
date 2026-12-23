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
import { AppDialog } from '../../components/ui/AppDialog'
import { StatusChip } from '../../components/ui/StatusChip'
import { MetricRail } from '../../components/ui/MetricRail'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { budgetSchema, type BudgetFormValues } from '../../shared/forms/schemas'
import { budgetRequest } from '../../shared/api/payloads'
import type { OrganizationView } from '../../shared/api/view-models'
import { currency, percent } from '../../shared/format'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type { BudgetView, QueryPage } from '../../shared/api/view-models'

export function BudgetsPage() {
  const { t } = useI18n()

  const [open, setOpen] = useState(false)
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<QueryPage<BudgetView>>(
    queryKeys.admin('budgets'),
    '/api/v1/admin/costs/budgets',
  )
  const organizations = useApiQuery<QueryPage<OrganizationView>>(
    queryKeys.admin('organizations'),
    '/api/v1/admin/organizations',
  )
  const mutation = useApiMutation<ReturnType<typeof budgetRequest>>({
    path: '/api/v1/admin/costs/budgets',
    method: 'POST',
    invalidate: [queryKeys.admin('budgets')],
  })
  const form = useForm<BudgetFormValues>({
    resolver: zodResolver(budgetSchema),
    defaultValues: { organization: '', amount: 50000, currency: 'CNY', warningThreshold: 80 },
  })
  const columns: GridColDef<BudgetView>[] = [
    { field: 'organization', headerName: t('Organization'), width: 230 },
    {
      field: 'used',
      headerName: t('Used'),
      width: 140,
      type: 'number',
      valueFormatter: (value) => currency.format(Number(value)),
    },
    {
      field: 'total',
      headerName: t('Budget'),
      width: 140,
      type: 'number',
      valueFormatter: (value) => currency.format(Number(value)),
    },
    {
      field: 'usage',
      headerName: t('Usage'),
      width: 230,
      renderCell: ({ row }) => (
        <Stack direction="row" spacing={1.5} alignItems="center">
          <LinearProgress
            variant="determinate"
            value={Math.min(row.usage, 100)}
            color={row.usage > 80 ? 'warning' : 'primary'}
            sx={{ width: 120, height: 6, borderRadius: 3 }}
          />
          <Typography variant="body2">{percent(row.usage, 0)}</Typography>
        </Stack>
      ),
    },
    {
      field: 'remaining',
      headerName: t('Remaining'),
      width: 140,
      renderCell: ({ row }) => currency.format(row.total - row.used),
    },
    {
      field: 'status',
      headerName: t('Status'),
      width: 150,
      renderCell: ({ value }) => <StatusChip label={t(String(value))} />,
    },
  ]

  return (
    <>
      <PageHeader
        title={t('Organization budgets')}
        description={t(
          'Soft thresholds trigger alerts. Hard limits reject traffic unless an organization explicitly configures notification-then-allow.',
        )}
        actions={
          <AppButton variant="contained" onClick={() => setOpen(true)}>
            {t('Configure budget')}
          </AppButton>
        }
      />
      {data ? (
        <MetricRail
          metrics={[
            { label: t('Organizations'), value: data.items.length },
            {
              label: t('Near limit'),
              value: data.items.filter((budget) => budget.status === 'near-limit').length,
              tone: 'warning',
            },
            {
              label: t('Over budget'),
              value: data.items.filter((budget) => budget.status === 'over-budget').length,
              tone: 'critical',
            },
            { label: t('Currency'), value: 'CNY', detail: t('Historical rates locked by billing period') },
          ]}
        />
      ) : null}
      <Panel title={t('Budget utilization')} bodySx={{ p: 2.5 }} sx={{ mt: 2.5 }}>
        {isLoading ? (
          <LoadingState />
        ) : isError || !data ? (
          <ErrorState onRetry={() => void refetch()} />
        ) : (
          <AppDataGrid rows={data.items} columns={columns} />
        )}
      </Panel>
      <AppDialog
        open={open}
        onClose={() => setOpen(false)}
        title={t('Configure organization budget')}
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
                await mutation.mutateAsync(budgetRequest(values))
                showSnackbar(t('Budget configured.'))
                setOpen(false)
              })}
            >
              {t('Save budget')}
            </AppButton>
          </>
        }
      >
        <Stack component="form" spacing={2.5} sx={{ pt: 1 }}>
          <Controller
            name="organization"
            control={form.control}
            render={({ field, fieldState }) => (
              <AppSelect
                {...field}
                label={t('Organization')}
                error={fieldState.invalid}
                helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                options={
                  organizations.data?.items.map((organization) => ({
                    value: organization.id,
                    label: organization.name,
                  })) ?? []
                }
              />
            )}
          />
          <Controller
            name="amount"
            control={form.control}
            render={({ field, fieldState }) => (
              <AppTextField
                {...field}
                label={t('Budget amount')}
                type="number"
                onChange={(event) => field.onChange(Number(event.target.value))}
                error={fieldState.invalid}
                helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
              />
            )}
          />
          <Controller
            name="currency"
            control={form.control}
            render={({ field }) => (
              <AppSelect
                {...field}
                label={t('Currency')}
                options={['CNY', 'USD', 'EUR'].map((value) => ({ value, label: value }))}
              />
            )}
          />
          <Controller
            name="warningThreshold"
            control={form.control}
            render={({ field, fieldState }) => (
              <AppTextField
                {...field}
                label={t('Warning threshold (%)')}
                type="number"
                onChange={(event) => field.onChange(Number(event.target.value))}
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

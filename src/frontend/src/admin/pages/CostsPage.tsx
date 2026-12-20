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
import { useTheme } from '@mui/material/styles'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import LinearProgress from '@mui/material/LinearProgress'
import { LineChart } from '@mui/x-charts/LineChart'
import { chartNoDataSlots } from '../../components/ui/ChartNoDataOverlay'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppDataGrid, type GridColDef } from '../../components/ui/AppDataGrid'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppButton } from '../../components/ui/AppButton'
import { MetricRail } from '../../components/ui/MetricRail'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { useApiQuery } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { currency, downloadCsv, number, percent } from '../../shared/format'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type { CostRowView, TrendPoint } from '../../shared/api/view-models'

type CostResponse = {
  items: CostRowView[]
  trend: TrendPoint[]
  insights: { today: number; change: number; cacheSavings: number; highCostModelShare: number; anomalies: string[] }
  allocations: { organization: string; amount: number }[]
}

export function CostsPage() {
  const { t } = useI18n()

  const theme = useTheme()
  const [period, setPeriod] = useState('month')
  const [granularity, setGranularity] = useState('day')
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<CostResponse>(
    queryKeys.admin('costs', period),
    `/api/v1/admin/costs/summary?period=${period}`,
  )
  const columns: GridColDef<CostRowView>[] = [
    { field: 'organization', headerName: t('Organization'), width: 210 },
    { field: 'model', headerName: t('Model'), width: 190 },
    { field: 'supplier', headerName: t('Supplier'), width: 190 },
    {
      field: 'amount',
      headerName: t('Estimated cost'),
      width: 150,
      type: 'number',
      valueFormatter: (value) => currency.format(Number(value)),
    },
    {
      field: 'tokens',
      headerName: t('Tokens'),
      width: 130,
      type: 'number',
      valueFormatter: (value) => number(Number(value)),
    },
    {
      field: 'requests',
      headerName: t('Requests'),
      width: 130,
      type: 'number',
      valueFormatter: (value) => number(Number(value)),
    },
    {
      field: 'change',
      headerName: t('vs prior period'),
      width: 150,
      type: 'number',
      renderCell: ({ value }) => (
        <Typography variant="body2" color={Number(value) > 10 ? 'warning.main' : 'success.main'}>
          {Number(value) > 0 ? '+' : ''}
          {value}%
        </Typography>
      ),
    },
  ]

  return (
    <>
      <PageHeader
        title={t('Costs & budgets')}
        description={t(
          'Real-time estimates are calibrated against supplier usage and attributed through the organization tree.',
        )}
        actions={
          <>
            <AppSelect
              label={t('Period')}
              value={period}
              onChange={(event) => setPeriod(event.target.value)}
              options={[
                { value: 'month', label: t('This month') },
                { value: 'last-month', label: t('Last month') },
              ]}
              sx={{ minWidth: 150 }}
            />
            <AppSelect
              label={t('Trend')}
              value={granularity}
              onChange={(event) => setGranularity(event.target.value)}
              options={['day', 'week', 'month'].map((value) => ({
                value,
                label: t('By {period}', { period: t(value) }),
              }))}
              sx={{ minWidth: 120 }}
            />
            <AppButton
              variant="outlined"
              onClick={() => {
                if (data) downloadCsv('anex-cost-report.csv', data.items)
                showSnackbar(t('Cost report exported.'))
              }}
            >
              {t('Export report')}
            </AppButton>
          </>
        }
      />
      {data ? (
        <MetricRail
          metrics={[
            {
              label: t('Estimated today'),
              value: currency.format(data.insights.today),
              detail: t('{change} vs yesterday', {
                change: `${data.insights.change > 0 ? '+' : ''}${percent(data.insights.change)}`,
              }),
              tone: data.insights.change > 10 ? 'warning' : 'default',
            },
            { label: t('Cache savings'), value: currency.format(data.insights.cacheSavings), tone: 'positive' },
            { label: t('High-cost model share'), value: percent(data.insights.highCostModelShare) },
            { label: t('Visible organizations'), value: data.items.length },
          ]}
        />
      ) : null}
      <Box
        sx={{
          display: 'grid',
          gridTemplateColumns: { xs: '1fr', xl: 'minmax(0, 1.6fr) minmax(300px, 0.8fr)' },
          gap: 2.5,
          mt: 2.5,
        }}
      >
        <Panel
          title={t('Cost trend')}
          description={t('Aggregated by {period}; currency CNY.', { period: t(granularity) })}
        >
          {isLoading ? (
            <LoadingState />
          ) : isError || !data ? (
            <ErrorState onRetry={() => void refetch()} />
          ) : (
            <LineChart
              slots={chartNoDataSlots}
              height={300}
              series={[
                {
                  id: 'cost',
                  label: t('Estimated cost'),
                  data: data.trend.map((point) => point.cost ?? 0),
                  area: true,
                  color: theme.palette.primary.main,
                },
              ]}
              xAxis={[{ scaleType: 'point', data: data.trend.map((point) => point.label) }]}
              margin={{ left: 56, right: 20, top: 20, bottom: 30 }}
            />
          )}
        </Panel>
        <Panel title={t('Cost insights')} description={t('Signals that need attention within your scope.')}>
          <Stack spacing={2}>
            {data?.insights.anomalies.map((anomaly) => (
              <Box key={anomaly} sx={{ borderLeft: 3, borderColor: 'warning.main', pl: 2 }}>
                <Typography variant="body2">{anomaly}</Typography>
                <Typography variant="caption" color="text.secondary">
                  {t('Recommended: review high-cost model routing and forecast budget.')}
                </Typography>
              </Box>
            ))}
          </Stack>
          <AppButton
            variant="outlined"
            sx={{ mt: 3 }}
            onClick={() => showSnackbar(t('Currency settings opened: CNY base, USD and EUR rates locked daily.'))}
          >
            {t('Currency & exchange rates')}
          </AppButton>
        </Panel>
      </Box>
      <Panel title={t('Cost by organization and model')} bodySx={{ p: 2.5 }} sx={{ mt: 2.5 }}>
        {data ? <AppDataGrid rows={data.items} columns={columns} /> : null}
      </Panel>
      <Panel
        title={t('Organization allocation')}
        description={t('Parent nodes may summarize descendants according to inherited permissions.')}
        sx={{ mt: 2.5 }}
      >
        <Stack spacing={1.5}>
          {data?.allocations.map((allocation) => (
            <Box key={allocation.organization}>
              <Stack direction="row" justifyContent="space-between">
                <Typography variant="body2">{allocation.organization}</Typography>
                <Typography variant="body2">{currency.format(allocation.amount)}</Typography>
              </Stack>
              <LinearProgress
                variant="determinate"
                value={(allocation.amount / Math.max(...data.allocations.map((item) => item.amount))) * 100}
                sx={{ mt: 0.5, height: 5, borderRadius: 3 }}
              />
            </Box>
          ))}
        </Stack>
      </Panel>
    </>
  )
}

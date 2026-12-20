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

import { Link } from 'react-router-dom'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import LinearProgress from '@mui/material/LinearProgress'
import { BarChart } from '@mui/x-charts/BarChart'
import { useTheme } from '@mui/material/styles'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppButton } from '../../components/ui/AppButton'
import { MetricRail } from '../../components/ui/MetricRail'
import { StatusChip } from '../../components/ui/StatusChip'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { useApiQuery } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { compact, currency, number, percent } from '../../shared/format'
import type { BudgetView, QuotaView } from '../../shared/api/view-models'

type QuotaResponse = { quotas: QuotaView[]; budget: BudgetView & { remaining: number }; period: { label: string; refreshAt: string; billing: string }; costs: { id: string; model: string; calls: number; amount: number; share: number }[] }

export function QuotasPage() {
  const theme = useTheme()
  const { data, isLoading, isError, refetch } = useApiQuery<QuotaResponse>(queryKeys.employee('quotas'), '/api/v1/me/quotas')
  if (isLoading) return <LoadingState label="Loading quotas and budget…" />
  if (isError || !data) return <ErrorState onRetry={() => void refetch()} />

  return (
    <>
      <PageHeader title="Quotas & costs" description="Your personal usage and organization budget remaining. Organization administrators configure these limits; Anex does not automatically allow over-quota traffic." actions={<AppButton component={Link} to="/employee/costs" variant="outlined">Cost details</AppButton>} />
      <MetricRail metrics={[
        { label: 'Personal tokens remaining', value: percent(100 - ((data.quotas[0]?.used ?? 0) / (data.quotas[0]?.total ?? 1)) * 100), detail: `${compact((data.quotas[0]?.total ?? 0) - (data.quotas[0]?.used ?? 0))} tokens` },
        { label: 'Organization budget remaining', value: percent(100 - data.budget.usage), detail: currency.format(data.budget.remaining), tone: 'positive' },
        { label: 'Current period', value: data.period.label },
        { label: 'Quota policy', value: 'Reject by default', detail: 'Notify-then-allow requires explicit organization opt-in' },
      ]} />
      <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', lg: 'minmax(0, 1fr) minmax(320px, 0.9fr)' }, gap: 2.5, mt: 2.5 }}>
        <Panel title="Personal quotas" description="Usage is scoped to your account.">
          <Stack spacing={2.5}>
            {data.quotas.map((quota) => <Box key={quota.id}><Stack direction="row" justifyContent="space-between" sx={{ mb: 1 }}><Typography variant="body2" fontWeight={600}>{quota.scope}</Typography><StatusChip label={quota.status} /></Stack><LinearProgress variant="determinate" value={Math.min((quota.used / quota.total) * 100, 100)} color={quota.status === 'exceeded' ? 'error' : 'primary'} sx={{ height: 8, borderRadius: 4 }} aria-label={`${quota.scope} usage`} /><Typography variant="caption" color="text.secondary">{number(quota.used)} / {number(quota.total)} {quota.dimension} · {quota.period}</Typography></Box>)}
          </Stack>
        </Panel>
        <Panel title="Billing period" bodySx={{ p: 2.5 }}><Stack spacing={1.5}><Typography variant="h3">{data.period.label}</Typography><Typography variant="body2">Next refresh: {new Date(data.period.refreshAt).toLocaleString()}</Typography><Typography variant="body2" color="text.secondary">{data.period.billing}</Typography><Typography variant="body2">Organization: {data.budget.organization}</Typography><Typography variant="body2">Used: {currency.format(data.budget.used)} of {currency.format(data.budget.total)}</Typography></Stack></Panel>
      </Box>
      <Panel title="Estimated cost by model" description="Personal calls only. Company-wide cost and upstream mappings are not shown." sx={{ mt: 2.5 }}>
        <BarChart height={300} series={[{ data: data.costs.map((item) => item.amount), label: 'Estimated cost (CNY)', color: theme.palette.primary.main }]} xAxis={[{ scaleType: 'band', data: data.costs.map((item) => item.model) }]} margin={{ left: 50, right: 18, top: 20, bottom: 70 }} />
        <Stack spacing={1} sx={{ mt: 1 }}>{data.costs.map((item) => <Stack key={item.id} direction="row" justifyContent="space-between"><Typography variant="body2">{item.model}</Typography><Typography variant="body2">{currency.format(item.amount)} · {item.calls} calls · {percent(item.share, 0)}</Typography></Stack>)}</Stack>
      </Panel>
    </>
  )
}

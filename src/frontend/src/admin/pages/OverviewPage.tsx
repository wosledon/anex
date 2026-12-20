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
// Modified for the cross-surface Anex console redesign (2026-12-20).
import { useI18n } from '../../shared/i18n'

import { useMemo, useState } from 'react'
import { useTheme } from '@mui/material/styles'
import { Link } from 'react-router-dom'
import Box from '@mui/material/Box'
import Grid from '@mui/material/Grid2'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import LinearProgress from '@mui/material/LinearProgress'
import ArrowOutwardIcon from '@mui/icons-material/ArrowOutward'
import WarningAmberOutlinedIcon from '@mui/icons-material/WarningAmberOutlined'
import { tokens } from '../../theme/tokens'
import { BarChart } from '@mui/x-charts/BarChart'
import { LineChart } from '@mui/x-charts/LineChart'
import { PieChart } from '@mui/x-charts/PieChart'
import { chartNoDataSlots } from '../../components/ui/ChartNoDataOverlay'
import { PageHeader } from '../../components/ui/PageHeader'
import { MetricRail } from '../../components/ui/MetricRail'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppButton } from '../../components/ui/AppButton'
import { StatusChip } from '../../components/ui/StatusChip'
import { LoadingState, ErrorState, EmptyState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { useApiQuery } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { compact, currency, formatDate, number, percent, downloadCsv } from '../../shared/format'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type { OverviewView } from '../../shared/api/view-models'

export function OverviewPage() {
  const { t } = useI18n()
  const theme = useTheme()
  const [range, setRange] = useState('7d')
  const { showSnackbar } = useSnackbar()
  const query = useMemo(() => {
    const to = new Date()
    const from = new Date(to)
    if (range === 'today') from.setHours(0, 0, 0, 0)
    else from.setDate(to.getDate() - (range === '30d' ? 30 : 7))
    return `range=${range}&from=${encodeURIComponent(from.toISOString())}&to=${encodeURIComponent(to.toISOString())}`
  }, [range])
  const { data, isLoading, isError, refetch } = useApiQuery<OverviewView>(
    queryKeys.admin('overview', range),
    `/api/v1/admin/overview?${query}`,
  )

  if (isLoading) return <LoadingState label={t('Loading operations overview…')} />
  if (isError || !data)
    return (
      <ErrorState
        detail={t('The overview could not be refreshed. Check the gateway connection and try again.')}
        onRetry={() => void refetch()}
      />
    )

  const metrics = data.metrics
  const labels = data.trend.map((point) => point.label)
  const hasTrend = data.trend.some((point) => point.requests > 0 || point.p95 > 0 || point.firstToken > 0)
  const unhealthyServices = data.serviceHealth.filter((service) => service.status !== 'healthy').length
  const activeSuppliers = data.suppliers.filter((supplier) => supplier.value > 0)
  const hasOrganizationActivity = data.organizations.some((organization) => organization.activeEmployees > 0)
  const chartColors = [theme.palette.primary.main, tokens.color.chartBlue, tokens.color.chartAmber, tokens.color.slate]

  return (
    <>
      <PageHeader
        title={t('Operations overview')}
        description={t('Monitor traffic, reliability and spend across your authorized organizations.')}
        actions={
          <>
            <AppSelect
              fullWidth={false}
              label={t('Time range')}
              value={range}
              onChange={(event) => setRange(event.target.value)}
              options={[
                { value: 'today', label: t('Today') },
                { value: '7d', label: t('Last 7 days') },
                { value: '30d', label: t('Last 30 days') },
              ]}
              sx={{ minWidth: 150 }}
            />
            <AppButton
              variant="outlined"
              onClick={() => {
                downloadCsv(
                  'anex-overview.csv',
                  data.trend.map((point) => ({
                    date: point.label,
                    requests: point.requests,
                    p95_ms: point.p95,
                    first_token_ms: point.firstToken,
                    estimated_cost: point.cost,
                  })),
                )
                showSnackbar(t('Overview report exported.'))
              }}
            >
              {t('Export report')}
            </AppButton>
          </>
        }
      />
      <MetricRail
        metrics={[
          { label: t('Requests'), value: number(metrics.requests), detail: t('{value} successful', { value: percent(metrics.successRate) }) },
          { label: t('Active employees'), value: number(metrics.activeEmployees), detail: t('Across visible organizations') },
          { label: t('Tokens consumed'), value: compact(metrics.tokens), detail: t('{value} cache hit rate', { value: percent(metrics.cacheHitRate) }) },
          { label: t('Estimated cost'), value: currency.format(metrics.cost), detail: t('{value} of monthly budget', { value: percent(metrics.budgetUsage, 0) }), tone: metrics.budgetUsage > 80 ? 'warning' : 'default' },
          { label: t('Success rate'), value: percent(metrics.successRate), detail: t('Successful requests'), tone: metrics.successRate >= 99 ? 'positive' : 'warning' },
          { label: t('P95 latency'), value: `${number(metrics.p95Latency)} ms`, detail: t('Response latency') },
        ]}
      />
      <Grid container spacing={2.5} sx={{ mt: 2.5 }}>
        <Grid size={{ xs: 12, lg: 8 }}>
          <Panel title={t('Gateway performance')} description={t('Requests and successful responses over the selected period.')} sx={{ height: '100%' }} bodySx={{ p: { xs: 1.5, sm: 2.5 } }}>
            {hasTrend ? (
              <LineChart
                slots={chartNoDataSlots}
                height={330}
                series={[{
                  id: 'requests',
                  label: t('Requests'),
                  data: data.trend.map((point) => point.requests),
                  color: theme.palette.primary.main,
                  area: true,
                  showMark: data.trend.length <= 8,
                  valueFormatter: (value) => number(value ?? 0),
                }]}
                xAxis={[{ scaleType: 'point', data: labels, tickLabelStyle: { fill: theme.palette.text.secondary } }]}
                yAxis={[{ valueFormatter: (value: number) => compact(value) }]}
                margin={{ left: 64, right: 20, top: 28, bottom: 38 }}
                grid={{ horizontal: true }}
              />
            ) : <EmptyState title={t('No traffic in this range')} detail={t('Traffic charts will appear after the first model request in this range.')} />}
          </Panel>
        </Grid>
        <Grid size={{ xs: 12, md: 6, lg: 4 }}>
          <Panel title={t('Upstream distribution')} description={t('Share of successful calls by final supplier.')} sx={{ height: '100%' }}>
            {activeSuppliers.length ? (
              <>
                <Box sx={{ maxWidth: 250, mx: 'auto', mt: -2 }}>
                  <PieChart
                    height={190}
                    series={[{
                      data: activeSuppliers.map((supplier, index) => ({ id: index, value: supplier.value, label: supplier.name, color: chartColors[index % chartColors.length] })),
                      innerRadius: 58,
                      outerRadius: 82,
                      paddingAngle: 2,
                      cornerRadius: 3,
                      valueFormatter: (item) => percent(item.value, 0),
                    }]}
                    slotProps={{ legend: { hidden: true } }}
                  />
                </Box>
                <Stack spacing={1.5} sx={{ mt: 1 }}>
                  {activeSuppliers.map((supplier, index) => (
                    <Stack key={supplier.name} direction="row" alignItems="center" spacing={1.25}>
                      <Box sx={{ width: 8, height: 8, borderRadius: '50%', bgcolor: chartColors[index % chartColors.length], flexShrink: 0 }} aria-hidden="true" />
                      <Typography variant="body2" noWrap sx={{ flex: 1 }}>{supplier.name}</Typography>
                      <Typography variant="body2" fontWeight={600}>{percent(supplier.value, 0)}</Typography>
                    </Stack>
                  ))}
                </Stack>
                <AppButton component={Link} to="/admin/suppliers" size="small" endIcon={<ArrowOutwardIcon />} sx={{ mt: 2.5 }}>{t('Manage suppliers')}</AppButton>
              </>
            ) : <EmptyState title={t('No traffic in this range')} />}
          </Panel>
        </Grid>
        <Grid size={{ xs: 12, lg: 8 }}>
          <Panel title={t('Response latency')} description={t('P95 total latency and time to first token, in milliseconds.')} bodySx={{ p: { xs: 1.5, sm: 2.5 } }}>
            {hasTrend ? (
            <LineChart
              slots={chartNoDataSlots}
              height={250}
              series={[
                { id: 'p95', label: t('P95 latency'), data: data.trend.map((point) => point.p95), color: tokens.color.chartBlue, showMark: false },
                { id: 'first-token', label: t('First token'), data: data.trend.map((point) => point.firstToken), color: tokens.color.chartAmber, showMark: false },
              ]}
              xAxis={[{ scaleType: 'point', data: labels }]}
              yAxis={[{ valueFormatter: (value: number) => `${number(value)} ms` }]}
              margin={{ left: 72, right: 20, top: 28, bottom: 38 }}
              grid={{ horizontal: true }}
            />
            ) : <EmptyState title={t('No traffic in this range')} detail={t('Traffic charts will appear after the first model request in this range.')} />}
          </Panel>
        </Grid>
        <Grid size={{ xs: 12, md: 6, lg: 4 }}>
          <Panel
            title={t('Service health')}
            description={unhealthyServices ? t('{count} services need attention', { count: unhealthyServices }) : t('All healthy')}
            sx={{ height: '100%' }}
          >
            <Stack divider={<Box sx={{ borderBottom: 1, borderColor: 'divider' }} />}>
              {data.serviceHealth.map((service) => (
                <Stack key={service.name} direction="row" justifyContent="space-between" alignItems="center" sx={{ py: 1.25, gap: 2 }}>
                  <Typography variant="body2">{t(String(service.name))}</Typography>
                  <StatusChip label={String(service.status)} variant="outlined" />
                </Stack>
              ))}
            </Stack>
            <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mt: 2 }}>{t('Checked {time}', { time: formatDate(data.serviceHealth[0]?.checkedAt ?? '') })}</Typography>
            <AppButton component={Link} to="/admin/diagnostics" size="small" endIcon={<ArrowOutwardIcon />} sx={{ mt: 1.5 }}>{t('Open diagnostics')}</AppButton>
          </Panel>
        </Grid>
        <Grid size={{ xs: 12, md: 6, lg: 4 }}>
          <Panel title={t('Recent alerts')} description={t('Signals that need attention within your scope.')} sx={{ height: '100%' }} actions={<AppButton component={Link} to="/admin/alerts" size="small">{t('Review alerts')}</AppButton>}>
            {data.alerts?.length ? (
              <Stack spacing={2}>
                {data.alerts.slice(0, 3).map((alert) => (
                  <Stack key={alert.id} direction="row" spacing={1.5} alignItems="flex-start">
                    <WarningAmberOutlinedIcon color={alert.severity === 'critical' ? 'error' : 'warning'} fontSize="small" sx={{ mt: 0.25 }} />
                    <Box sx={{ minWidth: 0 }}>
                      <Typography variant="body2" fontWeight={600}>{alert.rule}</Typography>
                      <Typography variant="caption" color="text.secondary">{alert.object} · {formatDate(alert.triggeredAt)}</Typography>
                    </Box>
                  </Stack>
                ))}
              </Stack>
            ) : <EmptyState title={t('No alerts need attention')} detail={t('New runtime, cost, security and model alerts will appear here.')} />}
          </Panel>
        </Grid>
        <Grid size={{ xs: 12, md: 6, lg: 4 }}>
          <Panel title={t('Approval outcomes')} description={t('Anex records source approval events; it does not decide or route approvals.')} sx={{ height: '100%' }}>
            <MetricRail dense variant="plain" metrics={[
              { label: t('Approved'), value: data.approvals.approved, tone: 'positive' },
              { label: t('Rejected'), value: data.approvals.rejected },
              { label: t('Timed out'), value: data.approvals.timedOut, tone: 'warning' },
              { label: t('Revoked'), value: data.approvals.revoked, tone: 'critical' },
            ]} />
            <Stack spacing={1.5} sx={{ mt: 3 }}>
              {data.approvals.sources.map((source) => (
                <Box key={source.name}>
                  <Stack direction="row" justifyContent="space-between" sx={{ mb: 0.5 }}>
                    <Typography variant="body2">{source.name}</Typography>
                    <Typography variant="body2">{percent(source.value, 0)}</Typography>
                  </Stack>
                  <LinearProgress variant="determinate" value={source.value} sx={{ height: 5, borderRadius: 3 }} aria-label={t('{supplier} traffic share', { supplier: source.name })} />
                </Box>
              ))}
            </Stack>
            <AppButton component={Link} to="/admin/audit-logs?type=approval" size="small" sx={{ mt: 2.5 }}>{t('View approval audit')}</AppButton>
          </Panel>
        </Grid>
        <Grid size={{ xs: 12, lg: 4 }}>
          <Panel title={t('Organization activity')} description={t('Active employees by visible organization node.')} sx={{ height: '100%' }} bodySx={{ p: { xs: 1.5, sm: 2.5 } }}>
            {hasOrganizationActivity ? (
            <BarChart
              slots={chartNoDataSlots}
              height={250}
              layout="horizontal"
              series={[{ data: data.organizations.map((organization) => organization.activeEmployees), label: t('Active employees'), color: theme.palette.primary.main }]}
              yAxis={[{ scaleType: 'band', data: data.organizations.map((organization) => organization.name) }]}
              xAxis={[{ valueFormatter: (value: number) => compact(value) }]}
              margin={{ left: 126, right: 24, top: 20, bottom: 36 }}
              slotProps={{ legend: { hidden: true } }}
            />
            ) : <EmptyState title={t('No organization activity in this range')} />}
            <AppButton component={Link} to="/admin/organizations" size="small" sx={{ ml: 1 }}>{t('Open organization tree')}</AppButton>
          </Panel>
        </Grid>
      </Grid>
    </>
  )
}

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
// Modified for the soot and lime console redesign (2026-12-23).
// Modified to center the upstream distribution chart and balance its panel layout (2026-12-23).
// Modified to use singular service-health copy for a single unhealthy service (2026-12-29).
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
import CheckCircleOutlineIcon from '@mui/icons-material/CheckCircleOutline'
import FileDownloadOutlinedIcon from '@mui/icons-material/FileDownloadOutlined'
import InsightsOutlinedIcon from '@mui/icons-material/InsightsOutlined'
import SettingsOutlinedIcon from '@mui/icons-material/SettingsOutlined'
import TerminalOutlinedIcon from '@mui/icons-material/TerminalOutlined'
import WarningAmberOutlinedIcon from '@mui/icons-material/WarningAmberOutlined'
import { tokens } from '../../theme/tokens'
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
import { compact, currency, formatDate, formatDateOnly, number, percent, downloadCsv } from '../../shared/format'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type { OverviewView } from '../../shared/api/view-models'

function TrafficEmptyState() {
  const { t } = useI18n()
  const steps = [
    {
      icon: <SettingsOutlinedIcon fontSize="small" />,
      title: t('Configure suppliers & models'),
      detail: t('Add a supplier and publish at least one model.'),
      to: '/admin/suppliers',
    },
    {
      icon: <TerminalOutlinedIcon fontSize="small" />,
      title: t('Connect a client'),
      detail: t('Use the developer portal to connect Copilot, ZCode or an IDE.'),
      to: '/admin/developer-portal',
    },
    {
      icon: <CheckCircleOutlineIcon fontSize="small" />,
      title: t('Verify service health'),
      detail: t('Check gateway, persistence and realtime diagnostics before sending traffic.'),
      to: '/admin/diagnostics',
    },
  ]
  return (
    <Stack spacing={3} sx={{ py: 1.5 }}>
      <Stack direction="row" spacing={2} alignItems="flex-start">
        <Box
          sx={{
            width: 44,
            height: 44,
            display: 'grid',
            placeItems: 'center',
            flexShrink: 0,
            borderRadius: `${tokens.radius.medium}px`,
            bgcolor: tokens.color.accentSoft,
            color: 'primary.main',
          }}
          aria-hidden="true"
        >
          <InsightsOutlinedIcon />
        </Box>
        <Box sx={{ minWidth: 0 }}>
          <Typography variant="h3">{t('Start with your first model request')}</Typography>
          <Typography color="text.secondary" sx={{ mt: 0.75, maxWidth: 680 }}>
            {t('No model requests were recorded in this range. Traffic, supplier share and latency charts will appear automatically after the first request.')}
          </Typography>
        </Box>
      </Stack>
      <Grid container spacing={1.5}>
        {steps.map((step) => (
          <Grid key={step.to} size={{ xs: 12, md: 4 }}>
            <Box
              component={Link}
              to={step.to}
              sx={{
                display: 'block',
                height: '100%',
                p: 2,
                color: 'inherit',
                textDecoration: 'none',
                border: 1,
                borderColor: 'divider',
                borderRadius: `${tokens.radius.medium}px`,
                bgcolor: 'background.default',
                transition: 'transform 150ms ease, border-color 150ms ease, background-color 150ms ease',
                '&:hover': {
                  borderColor: 'primary.main',
                  bgcolor: tokens.color.accentSoft,
                  transform: 'translateY(-2px)',
                },
                '&:focus-visible': { outlineOffset: 3 },
              }}
            >
              <Stack direction="row" spacing={1} alignItems="center">
                <Box sx={{ color: 'primary.main', display: 'grid', placeItems: 'center' }} aria-hidden="true">{step.icon}</Box>
                <Typography variant="body2" fontWeight={600}>{step.title}</Typography>
                <ArrowOutwardIcon sx={{ ml: 'auto', fontSize: 16, color: 'text.secondary' }} aria-hidden="true" />
              </Stack>
              <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mt: 1 }}>
                {step.detail}
              </Typography>
            </Box>
          </Grid>
        ))}
      </Grid>
    </Stack>
  )
}

function OrganizationActivity({ organizations }: { organizations: OverviewView['organizations'] }) {
  const { t } = useI18n()
  if (!organizations.length) {
    return (
      <EmptyState
        compact
        title={t('No active employees in this range')}
        detail={t('Organization activity is based on distinct employees who made a model request in this range.')}
      />
    )
  }
  const maximum = Math.max(1, ...organizations.map((organization) => organization.activeEmployees))
  return (
    <Stack spacing={2} sx={{ pt: 0.5 }}>
      {organizations.slice(0, 5).map((organization) => (
        <Box key={organization.name}>
          <Stack direction="row" spacing={1} alignItems="center" sx={{ mb: 0.75 }}>
            <Typography variant="body2" noWrap sx={{ flex: 1 }} title={organization.name}>{organization.name}</Typography>
            <Typography variant="body2" fontWeight={600} sx={{ fontVariantNumeric: 'tabular-nums' }}>
              {number(organization.activeEmployees)}
            </Typography>
          </Stack>
          <LinearProgress
            variant="determinate"
            value={(organization.activeEmployees / maximum) * 100}
            aria-label={`${organization.name} ${t('Active employees')}`}
            sx={{ height: 1, borderRadius: `${tokens.radius.small}px`, bgcolor: 'background.default' }}
          />
        </Box>
      ))}
    </Stack>
  )
}

export function OverviewPage() {
  const { t } = useI18n()
  const theme = useTheme()
  const [range, setRange] = useState('7d')
  const { showSnackbar } = useSnackbar()
  const period = useMemo(() => {
    const to = new Date()
    const from = new Date(to)
    if (range === 'today') from.setHours(0, 0, 0, 0)
    else {
      from.setDate(to.getDate() - (range === '30d' ? 29 : 6))
      from.setHours(0, 0, 0, 0)
    }
    return {
      from,
      to,
      query: `range=${range}&from=${encodeURIComponent(from.toISOString())}&to=${encodeURIComponent(to.toISOString())}`,
    }
  }, [range])
  const { data, isLoading, isError, refetch } = useApiQuery<OverviewView>(
    queryKeys.admin('overview', range),
    `/api/v1/admin/overview?${period.query}`,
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
  const hasTraffic = metrics.requests > 0 && data.trend.some((point) => point.requests > 0)
  const unhealthyServices = data.serviceHealth.filter((service) => service.status !== 'healthy').length
  const activeSuppliers = data.suppliers.filter((supplier) => supplier.value > 0)
  const activeOrganizations = data.organizations.filter((organization) => organization.activeEmployees > 0)
  const approvalCount = data.approvals.approved + data.approvals.rejected + data.approvals.timedOut + data.approvals.revoked
  const chartColors = [theme.palette.primary.main, tokens.color.chartBlue, tokens.color.chartAmber, tokens.color.chartSlate]
  const serviceHealthPanel = (
    <Panel
      title={t('Service health')}
      description={
        unhealthyServices === 1
          ? t('{count} service needs attention', { count: unhealthyServices })
          : unhealthyServices
            ? t('{count} services need attention', { count: unhealthyServices })
            : t('All healthy')
      }
      sx={{ height: '100%' }}
      actions={<AppButton component={Link} to="/admin/diagnostics" size="small" endIcon={<ArrowOutwardIcon />}>{t('Open diagnostics')}</AppButton>}
    >
      <Stack divider={<Box sx={{ borderBottom: 1, borderColor: 'divider' }} />}>
        {data.serviceHealth.map((service) => (
          <Stack key={service.name} direction="row" justifyContent="space-between" alignItems="center" sx={{ py: 1.25, gap: 2 }}>
            <Typography variant="body2">{t(String(service.name))}</Typography>
            <StatusChip label={String(service.status)} variant="outlined" />
          </Stack>
        ))}
      </Stack>
      <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mt: 2 }}>
        {t('Checked {time}', { time: formatDate(data.serviceHealth[0]?.checkedAt ?? '') })}
      </Typography>
    </Panel>
  )
  const recentAlertsPanel = (
    <Panel
      title={t('Recent alerts')}
      description={t('Signals that need attention within your scope.')}
      sx={{ height: '100%' }}
      actions={<AppButton component={Link} to="/admin/alerts" size="small">{t('Review alerts')}</AppButton>}
    >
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
      ) : (
        <EmptyState
          compact
          title={t('No alerts need attention')}
          detail={t('New runtime, cost, security and model alerts will appear here.')}
        />
      )}
    </Panel>
  )
  const approvalPanel = (
    <Panel
      title={t('Approval outcomes')}
      description={t('Anex records source approval events; it does not decide or route approvals.')}
      sx={{ height: '100%' }}
      actions={<AppButton component={Link} to="/admin/audit-logs?type=approval" size="small">{t('View approval audit')}</AppButton>}
    >
      {approvalCount ? (
        <>
          <MetricRail
            dense
            variant="plain"
            metrics={[
              { label: t('Approved'), value: data.approvals.approved, tone: 'positive' },
              { label: t('Rejected'), value: data.approvals.rejected },
              { label: t('Timed out'), value: data.approvals.timedOut, tone: 'warning' },
              { label: t('Revoked'), value: data.approvals.revoked, tone: 'critical' },
            ]}
          />
          {data.approvals.sources.length ? (
            <Stack spacing={1.5} sx={{ mt: 3 }}>
              {data.approvals.sources.map((source) => (
                <Box key={source.name}>
                  <Stack direction="row" justifyContent="space-between" sx={{ mb: 0.5 }}>
                    <Typography variant="body2">{source.name}</Typography>
                    <Typography variant="body2">{percent(source.value, 0)}</Typography>
                  </Stack>
                  <LinearProgress
                    variant="determinate"
                    value={source.value}
                    sx={{ height: 1, borderRadius: `${tokens.radius.small}px` }}
                    aria-label={t('{supplier} traffic share', { supplier: source.name })}
                  />
                </Box>
              ))}
            </Stack>
          ) : null}
        </>
      ) : (
        <EmptyState
          compact
          title={t('No approval events in this range')}
          detail={t('Approval events reported by tools will appear here.')}
        />
      )}
    </Panel>
  )
  const organizationActivityPanel = (
    <Panel
      title={t('Organization activity')}
      description={t('Active employees by visible organization node.')}
      sx={{ height: '100%' }}
      actions={<AppButton component={Link} to="/admin/organizations" size="small" endIcon={<ArrowOutwardIcon />}>{t('Open organization tree')}</AppButton>}
    >
      <OrganizationActivity organizations={activeOrganizations} />
    </Panel>
  )

  return (
    <>
      <PageHeader
        title={t('Operations overview')}
        description={t('Monitor traffic, reliability and spend across your authorized organizations.')}
        actions={
          <Stack spacing={1} alignItems="flex-end">
            <Stack direction="row" spacing={1} flexWrap="wrap" justifyContent="flex-end">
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
                startIcon={<FileDownloadOutlinedIcon />}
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
            </Stack>
            <Typography variant="caption" color="text.secondary">
              {t('Statistics period')}: {formatDateOnly(period.from.toISOString())} – {formatDateOnly(period.to.toISOString())}
            </Typography>
          </Stack>
        }
      />
      <MetricRail
        metrics={[
          { label: t('Requests'), value: number(metrics.requests), detail: hasTraffic ? t('{value} successful', { value: percent(metrics.successRate) }) : t('No requests in this range') },
          { label: t('Active employees'), value: number(metrics.activeEmployees), detail: hasTraffic ? t('Across visible organizations') : t('No employee requests in this range') },
          { label: t('Tokens consumed'), value: compact(metrics.tokens), detail: hasTraffic ? t('{value} cache hit rate', { value: percent(metrics.cacheHitRate) }) : t('No token usage in this range') },
          { label: t('Estimated cost'), value: currency.format(metrics.cost), detail: hasTraffic ? t('{value} of monthly budget', { value: percent(metrics.budgetUsage, 0) }) : t('No cost in this range'), tone: hasTraffic && metrics.budgetUsage > 80 ? 'warning' : 'default' },
          { label: t('Success rate'), value: hasTraffic ? percent(metrics.successRate) : '—', detail: hasTraffic ? t('Successful requests') : t('No requests to summarize'), tone: !hasTraffic ? 'default' : metrics.successRate >= 99 ? 'positive' : 'warning' },
          { label: t('P95 latency'), value: hasTraffic ? `${number(metrics.p95Latency)} ms` : '—', detail: hasTraffic ? t('Response latency') : t('No requests to summarize') },
        ]}
      />
      <Grid container spacing={2.5} sx={{ mt: 2.5 }}>
        {!hasTraffic ? (
          <>
            <Grid size={{ xs: 12, lg: 8 }}>
              <Panel
                title={t('Gateway performance')}
                description={t('Requests and successful responses over the selected period.')}
                sx={{ height: '100%' }}
              >
                <TrafficEmptyState />
              </Panel>
            </Grid>
            <Grid size={{ xs: 12, lg: 4 }}>{serviceHealthPanel}</Grid>
          </>
        ) : (
          <>
            <Grid size={{ xs: 12, lg: 8 }}>
              <Panel
                title={t('Gateway performance')}
                description={t('Requests and successful responses over the selected period.')}
                sx={{ height: '100%' }}
                bodySx={{ p: { xs: 1.5, sm: 2.5 } }}
              >
                <LineChart
                  slots={chartNoDataSlots}
                  height={300}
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
              </Panel>
            </Grid>
            <Grid size={{ xs: 12, lg: 4 }}>
              <Panel
                title={t('Upstream distribution')}
                description={t('Share of successful calls by final supplier.')}
                sx={{ height: '100%' }}
                bodySx={{ p: { xs: 2, sm: 2.5, md: 3 }, display: 'flex', flexDirection: 'column' }}
                actions={<AppButton component={Link} to="/admin/suppliers" size="small" endIcon={<ArrowOutwardIcon />}>{t('Manage suppliers')}</AppButton>}
              >
                {activeSuppliers.length ? (
                  <>
                    <Box
                      sx={{
                        flex: 1,
                        minHeight: 190,
                        display: 'flex',
                        alignItems: 'center',
                        justifyContent: 'center',
                      }}
                    >
                      <Box sx={{ position: 'relative', width: 240, maxWidth: '100%' }}>
                        <PieChart
                          height={200}
                          margin={{ top: 0, right: 0, bottom: 0, left: 0 }}
                          series={[{
                            data: activeSuppliers.map((supplier, index) => ({ id: index, value: supplier.value, label: supplier.name, color: chartColors[index % chartColors.length] })),
                            innerRadius: 62,
                            outerRadius: 92,
                            paddingAngle: activeSuppliers.length > 1 ? 2 : 0,
                            cornerRadius: activeSuppliers.length > 1 ? 3 : 0,
                            valueFormatter: (item) => percent(item.value, 0),
                          }]}
                          slotProps={{ legend: { hidden: true } }}
                        />
                        <Box
                          aria-hidden="true"
                          sx={{
                            position: 'absolute',
                            inset: 0,
                            display: 'flex',
                            flexDirection: 'column',
                            alignItems: 'center',
                            justifyContent: 'center',
                            pointerEvents: 'none',
                          }}
                        >
                          <Typography variant="h5" component="span" sx={{ fontWeight: 600, lineHeight: 1.1 }}>
                            {activeSuppliers.length}
                          </Typography>
                          <Typography variant="caption" color="text.secondary" component="span">
                            {t(activeSuppliers.length === 1 ? 'Supplier' : 'Suppliers')}
                          </Typography>
                        </Box>
                      </Box>
                    </Box>
                    <Stack spacing={1.25} sx={{ mt: 1.5, maxHeight: 160, overflowY: 'auto', pr: 0.5 }}>
                      {activeSuppliers.map((supplier, index) => (
                        <Stack key={supplier.name} direction="row" alignItems="center" spacing={1.25}>
                          <Box sx={{ width: 8, height: 8, borderRadius: '50%', bgcolor: chartColors[index % chartColors.length], flexShrink: 0 }} aria-hidden="true" />
                          <Typography variant="body2" noWrap sx={{ flex: 1 }}>{supplier.name}</Typography>
                          <Typography variant="body2" fontWeight={600}>{percent(supplier.value, 0)}</Typography>
                        </Stack>
                      ))}
                    </Stack>
                  </>
                ) : (
                  <EmptyState compact title={t('No successful calls in this range')} />
                )}
              </Panel>
            </Grid>
            <Grid size={{ xs: 12, lg: 8 }}>
              <Panel
                title={t('Response latency')}
                description={t('P95 total latency and time to first token, in milliseconds.')}
                bodySx={{ p: { xs: 1.5, sm: 2.5 } }}
              >
                <LineChart
                  slots={chartNoDataSlots}
                  height={240}
                  series={[
                    { id: 'p95', label: t('P95 latency'), data: data.trend.map((point) => point.p95), color: tokens.color.chartBlue, showMark: false },
                    { id: 'first-token', label: t('First token'), data: data.trend.map((point) => point.firstToken), color: tokens.color.chartAmber, showMark: false },
                  ]}
                  xAxis={[{ scaleType: 'point', data: labels }]}
                  yAxis={[{ valueFormatter: (value: number) => `${number(value)} ms` }]}
                  margin={{ left: 72, right: 20, top: 28, bottom: 38 }}
                  grid={{ horizontal: true }}
                />
              </Panel>
            </Grid>
            <Grid size={{ xs: 12, lg: 4 }}>{organizationActivityPanel}</Grid>
          </>
        )}
        {!hasTraffic ? (
          <>
            <Grid size={{ xs: 12, md: 4 }}>{recentAlertsPanel}</Grid>
            <Grid size={{ xs: 12, md: 4 }}>{approvalPanel}</Grid>
            <Grid size={{ xs: 12, md: 4 }}>{organizationActivityPanel}</Grid>
          </>
        ) : (
          <>
            <Grid size={{ xs: 12, md: 4 }}>{serviceHealthPanel}</Grid>
            <Grid size={{ xs: 12, md: 4 }}>{recentAlertsPanel}</Grid>
            <Grid size={{ xs: 12, md: 4 }}>{approvalPanel}</Grid>
          </>
        )}
      </Grid>
    </>
  )
}

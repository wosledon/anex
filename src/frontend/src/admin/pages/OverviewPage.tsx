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
import { Link } from 'react-router-dom'
import Box from '@mui/material/Box'
import Grid from '@mui/material/Grid2'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import LinearProgress from '@mui/material/LinearProgress'
import { LineChart } from '@mui/x-charts/LineChart'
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
  const { data, isLoading, isError, refetch } = useApiQuery<OverviewView>(
    queryKeys.admin('overview', range),
    `/api/v1/admin/overview?range=${range}`,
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
  const multiplier = range === 'today' ? 0.16 : range === '30d' ? 4.1 : 1
  const labels = data.trend.map((point) => point.label)
  const requests = data.trend.map((point) => Math.round(point.requests * multiplier))
  const p95 = data.trend.map((point) => point.p95)
  const firstToken = data.trend.map((point) => point.firstToken)
  const hasTrend =
    requests.some((value) => value > 0) || p95.some((value) => value > 0) || firstToken.some((value) => value > 0)

  return (
    <>
      <PageHeader
        title={t('Operations overview')}
        description={t(
          'A live view of gateway traffic, model health, approval telemetry and budget consumption within your data scope.',
        )}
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
          {
            label: t('Requests'),
            value: number(Math.round(metrics.requests * multiplier)),
            detail: t('{value} successful', { value: percent(metrics.successRate) }),
          },
          {
            label: t('Active employees'),
            value: number(metrics.activeEmployees),
            detail: t('Across visible organizations'),
          },
          {
            label: t('Tokens consumed'),
            value: compact(Math.round(metrics.tokens * multiplier)),
            detail: t('{value} cache hit rate', { value: percent(metrics.cacheHitRate) }),
          },
          {
            label: t('Estimated cost'),
            value: currency.format(metrics.cost * multiplier),
            detail: t('{value} of monthly budget', { value: percent(metrics.budgetUsage, 0) }),
            tone: metrics.budgetUsage > 80 ? 'warning' : 'default',
          },
        ]}
      />
      <Grid container spacing={2.5} sx={{ mt: 2.5 }}>
        <Grid size={{ xs: 12, lg: 8 }}>
          <Panel
            title={t('Request and latency trend')}
            description={t(
              'Traffic volume with first-token and P95 latency. Live data is scoped to your organization permissions.',
            )}
            variant="accent"
            sx={{ height: '100%' }}
            bodySx={{ p: 2 }}
          >
            {hasTrend ? (
              <Stack spacing={2}>
                <Box>
                  <Typography variant="body2" color="text.secondary" sx={{ mb: 1 }}>
                    {t('Requests')}
                  </Typography>
                  <LineChart
                    slots={chartNoDataSlots}
                    height={180}
                    series={[
                      {
                        id: 'requests',
                        label: t('Requests'),
                        data: requests,
                        color: theme.palette.primary.main,
                        area: true,
                      },
                    ]}
                    xAxis={[{ scaleType: 'point', data: labels }]}
                    margin={{ left: 46, right: 16, top: 12, bottom: 28 }}
                    grid={{ vertical: true }}
                  />
                </Box>
                <Box>
                  <Typography variant="body2" color="text.secondary" sx={{ mb: 1 }}>
                    {t('Latency in milliseconds')}
                  </Typography>
                  <LineChart
                    slots={chartNoDataSlots}
                    height={180}
                    series={[
                      { id: 'p95', label: t('P95 latency'), data: p95, color: theme.palette.secondary.main },
                      {
                        id: 'first-token',
                        label: t('First token'),
                        data: firstToken,
                        color: theme.palette.warning.main,
                      },
                    ]}
                    xAxis={[{ scaleType: 'point', data: labels }]}
                    margin={{ left: 46, right: 16, top: 12, bottom: 28 }}
                    grid={{ vertical: true }}
                  />
                </Box>
              </Stack>
            ) : (
              <EmptyState
                title={t('No traffic in this range')}
                detail={t('Traffic charts will appear after the first model request in this range.')}
              />
            )}
          </Panel>
        </Grid>
        <Grid size={{ xs: 12, lg: 4 }}>
          <Panel
            title={t('Service health')}
            description={t('Checked {time}', { time: formatDate(data.serviceHealth[0]?.checkedAt ?? '') })}
            sx={{ height: '100%' }}
            bodySx={{ px: 2.5, py: 1.5, display: 'flex', flexDirection: 'column' }}
          >
            <Stack divider={<Box sx={{ borderBottom: 1, borderColor: 'divider' }} />}>
              {data.serviceHealth.map((service) => (
                <Stack
                  key={service.name}
                  direction="row"
                  justifyContent="space-between"
                  alignItems="center"
                  sx={{ py: 1.5, gap: 2 }}
                >
                  <Typography variant="body2">{t(String(service.name))}</Typography>
                  <StatusChip label={String(service.status)} variant="outlined" />
                </Stack>
              ))}
            </Stack>
            <AppButton
              component={Link}
              to="/admin/diagnostics"
              size="small"
              sx={{ mt: 'auto', pt: 2, alignSelf: 'flex-start' }}
            >
              {t('Open diagnostics')}
            </AppButton>
          </Panel>
        </Grid>
        <Grid size={{ xs: 12, lg: 7 }}>
          <Panel
            title={t('Upstream distribution')}
            description={t(
              'Share of successful calls by final supplier. Employee surfaces never expose these mappings.',
            )}
            bodySx={{ p: 2.5 }}
          >
            <Stack spacing={2}>
              {data.suppliers.map((supplier) => (
                <Box key={supplier.name}>
                  <Stack direction="row" justifyContent="space-between" alignItems="center" sx={{ mb: 0.75 }}>
                    <Stack direction="row" spacing={1} alignItems="center">
                      <Typography variant="body2">{supplier.name}</Typography>
                      <StatusChip label={t(String(supplier.health))} variant="outlined" />
                    </Stack>
                    <Typography variant="body2">
                      {percent(supplier.value, 0)} · {number(supplier.latency)} ms
                    </Typography>
                  </Stack>
                  <LinearProgress
                    variant="determinate"
                    value={supplier.value}
                    color={supplier.health === 'healthy' ? 'primary' : 'warning'}
                    sx={{ height: 6, borderRadius: 3 }}
                    aria-label={t('{supplier} traffic share', { supplier: supplier.name })}
                  />
                </Box>
              ))}
            </Stack>
            <AppButton component={Link} to="/admin/suppliers" size="small" sx={{ mt: 3 }}>
              {t('Manage suppliers')}
            </AppButton>
          </Panel>
        </Grid>
        <Grid size={{ xs: 12, lg: 5 }}>
          <Panel
            title={t('Tool-reported approvals')}
            description={t('Anex records source approval events; it does not decide or route approvals.')}
            bodySx={{ p: 2.5 }}
          >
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
            <Stack spacing={1.25} sx={{ mt: 2.5 }}>
              {data.approvals.sources.map((source) => (
                <Stack key={source.name} direction="row" justifyContent="space-between">
                  <Typography variant="body2" color="text.secondary">
                    {source.name}
                  </Typography>
                  <Typography variant="body2">{percent(source.value, 0)}</Typography>
                </Stack>
              ))}
            </Stack>
            <AppButton component={Link} to="/admin/audit-logs?type=approval" size="small" sx={{ mt: 2 }}>
              {t('View approval audit')}
            </AppButton>
          </Panel>
        </Grid>
        <Grid size={{ xs: 12 }}>
          <Panel
            title={t('Organization activity')}
            description={t('Active employees by visible organization node.')}
            variant="muted"
            bodySx={{ p: 2.5 }}
          >
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={{ xs: 2, sm: 3 }}>
              {data.organizations.map((organization) => (
                <Stack key={organization.name} direction="row" spacing={1.5} alignItems="center" sx={{ minWidth: 0 }}>
                  <Typography variant="h3" sx={{ color: 'primary.main', fontVariantNumeric: 'tabular-nums' }}>
                    {number(organization.activeEmployees)}
                  </Typography>
                  <Typography variant="body2" color="text.secondary" noWrap>
                    {organization.name}
                  </Typography>
                </Stack>
              ))}
            </Stack>
            <AppButton component={Link} to="/admin/organizations" size="small" sx={{ mt: 2.5 }}>
              {t('Open organization tree')}
            </AppButton>
          </Panel>
        </Grid>
      </Grid>
    </>
  )
}

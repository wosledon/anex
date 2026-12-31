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
// Modified to space detail values and cost separators (2026-12-30).
// Modified to use personal quota dimensions and units consistently with usage records (2026-12-31).

import { useLayoutEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { personalQuotaSummary } from '../personal-quota'
import { useI18n } from '../../shared/i18n'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import LinearProgress from '@mui/material/LinearProgress'
import useMediaQuery from '@mui/material/useMediaQuery'
import { BarChart } from '@mui/x-charts/BarChart'
import { chartNoDataSlots } from '../../components/ui/ChartNoDataOverlay'
import { useTheme } from '@mui/material/styles'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppButton } from '../../components/ui/AppButton'
import { MetricRail } from '../../components/ui/MetricRail'
import { StatusChip } from '../../components/ui/StatusChip'
import { EmptyState, LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { DetailField } from '../../shared/components/DetailField'
import { useApiQuery } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { compact, currency, formatDate, number, percent } from '../../shared/format'
import type { BudgetView, QuotaView } from '../../shared/api/view-models'

type QuotaResponse = {
  quotas: QuotaView[]
  budget: BudgetView & { remaining: number }
  period: { label: string; refreshAt: string; billing: string }
  costs: { id: string; model: string; calls: number; amount: number; share: number }[]
}

function ModelCostChart({ costs }: { costs: QuotaResponse['costs'] }) {
  const { t } = useI18n()
  const theme = useTheme()
  const horizontal = useMediaQuery(theme.breakpoints.down('sm'))
  const [container, setContainer] = useState<HTMLDivElement | null>(null)
  const [width, setWidth] = useState(0)
  const canMeasure = typeof ResizeObserver !== 'undefined'
  const height = horizontal ? Math.max(240, costs.length * 48 + 126) : 300

  useLayoutEffect(() => {
    if (!container || !canMeasure) return
    const observer = new ResizeObserver(([entry]) => setWidth(Math.floor(entry.contentRect.width)))
    observer.observe(container)
    return () => observer.disconnect()
  }, [canMeasure, container])

  return (
    <Box ref={setContainer} sx={{ minHeight: height }}>
      {!canMeasure || width > 0 ? <BarChart
        slots={chartNoDataSlots}
        layout={horizontal ? 'horizontal' : 'vertical'}
        width={canMeasure ? width : undefined}
        height={height}
        series={[{ data: costs.map((item) => item.amount), label: t('Estimated cost (CNY)'), color: theme.palette.primary.main }]}
        yAxis={horizontal ? [{ scaleType: 'band', data: costs.map((item) => item.model) }] : undefined}
        xAxis={horizontal ? [{ tickNumber: 3 }] : [{ scaleType: 'band', data: costs.map((item) => item.model) }]}
        margin={horizontal ? { left: 136, right: 18, top: 52, bottom: 32 } : { left: 50, right: 18, top: 20, bottom: 70 }}
      /> : null}
    </Box>
  )
}

export function QuotasPage() {
  const { t } = useI18n()
  const { data, isLoading, isError, refetch } = useApiQuery<QuotaResponse>(
    queryKeys.employee('quotas'),
    '/api/v1/me/quotas',
  )
  if (isLoading) return <LoadingState label={t('Loading quotas and budget…')} />
  if (isError || !data) return <ErrorState onRetry={() => void refetch()} />
  const { personal, primary, remaining } = personalQuotaSummary(data.quotas)

  return (
    <>
      <PageHeader
        title={t('Quotas & costs')}
        description={t(
          'Your personal usage and organization budget remaining. Organization administrators configure these limits; Anex does not automatically allow over-quota traffic.',
        )}
        actions={
          <AppButton component={Link} to="/employee/costs" variant="outlined">
            {t('Cost details')}
          </AppButton>
        }
      />
      <MetricRail
        metrics={[
          {
            label: t(primary?.dimension === 'tokens' ? 'Personal tokens remaining' : 'Quota remaining'),
            value: primary && remaining !== undefined ? percent(remaining) : '—',
            detail: primary
              ? t(primary.dimension === 'tokens' ? '{count} tokens' : '{count} requests', { count: compact(Math.max(0, primary.total - primary.used)) })
              : t('No personal quota configured'),
            tone: remaining === 0 ? 'critical' : remaining !== undefined && remaining <= 20 ? 'warning' : 'default',
          },
          {
            label: t('Organization budget remaining'),
            value: percent(100 - data.budget.usage),
            detail: currency.format(data.budget.remaining),
            tone: 'positive',
          },
          { label: t('Current period'), value: t(data.period.label), valueKind: 'text' },
          {
            label: t('Quota policy'),
            value: t('Reject by default'),
            valueKind: 'text',
            detail: t('Notify-then-allow requires explicit organization opt-in'),
          },
        ]}
      />
      <Box
        sx={{
          display: 'grid',
          gridTemplateColumns: { xs: '1fr', lg: 'minmax(0, 1fr) minmax(320px, 0.9fr)' },
          gap: 2.5,
          mt: 2.5,
        }}
      >
        <Panel title={t('Personal quotas')} description={t('Usage is scoped to your account.')}>
          {!personal.length ? <EmptyState title="No personal quota configured" detail="Contact your organization administrator to request a personal quota." /> : null}
          <Stack spacing={2.5}>
            {personal.map((quota) => (
              <Box key={quota.id}>
                <Stack direction="row" justifyContent="space-between" sx={{ mb: 1 }}>
                  <Typography variant="body2" fontWeight={600}>
                    {t(String(quota.scope))}
                  </Typography>
                  <StatusChip label={t(String(quota.status))} />
                </Stack>
                <LinearProgress
                  variant="determinate"
                  value={quota.total > 0 ? Math.max(0, Math.min((quota.used / quota.total) * 100, 100)) : 0}
                  color={quota.status === 'exceeded' ? 'error' : 'primary'}
                  sx={{ height: 8, borderRadius: 4 }}
                  aria-label={t('{scope} usage', { scope: t(quota.scope) })}
                />
                <Typography variant="caption" color="text.secondary">
                  {number(quota.used)} / {number(quota.total)} {t(quota.dimension)} · {t(String(quota.period))}
                </Typography>
              </Box>
            ))}
          </Stack>
        </Panel>
        <Panel title={t('Billing period')} bodySx={{ p: 2.5 }}>
          <Stack spacing={1.5}>
            <Typography variant="h3">{t(data.period.label)}</Typography>
            <DetailField label="Next refresh:">{formatDate(data.period.refreshAt)}</DetailField>
            <Typography variant="body2" color="text.secondary">
              {t(data.period.billing)}
            </Typography>
            <DetailField label="Organization:">{data.budget.organization}</DetailField>
            <Typography variant="body2">
              {t('{used} of {total}', {
                used: currency.format(data.budget.used),
                total: currency.format(data.budget.total),
              })}
            </Typography>
          </Stack>
        </Panel>
      </Box>
      <Panel
        title={t('Estimated cost by model')}
        description={t('Personal calls only. Company-wide cost and upstream mappings are not shown.')}
        sx={{ mt: 2.5 }}
      >
        <ModelCostChart costs={data.costs} />
        <Stack spacing={1} sx={{ mt: 1 }}>
          {data.costs.map((item) => (
            <Stack key={item.id} direction="row" justifyContent="space-between">
              <Typography variant="body2">{item.model}</Typography>
              <Typography variant="body2">
                {currency.format(item.amount)} · {item.calls} {t('calls ·')} {percent(item.share, 0)}
              </Typography>
            </Stack>
          ))}
        </Stack>
      </Panel>
    </>
  )
}

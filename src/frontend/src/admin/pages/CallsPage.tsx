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
// Modified to keep analysis tabs reachable on narrow screens (2026-12-29).
// Modified to space detail values and align drawer headings (2026-12-30).
// Modified to align scoped analytics, filters, CSV and route evidence (2026-12-31).
// Modified to preserve all-time and slow filters across model choices and exports (2026-12-31).

import { useId, useState } from 'react'
import { keepPreviousData } from '@tanstack/react-query'
import { Link } from 'react-router-dom'
import Stack from '@mui/material/Stack'
import useMediaQuery from '@mui/material/useMediaQuery'
import Typography from '@mui/material/Typography'
import Tabs from '@mui/material/Tabs'
import Tab from '@mui/material/Tab'
import Box from '@mui/material/Box'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppButton } from '../../components/ui/AppButton'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import { StatusChip } from '../../components/ui/StatusChip'
import { Panel } from '../../shared/components/Panel'
import { FilterBar, type SelectFilter } from '../../shared/components/FilterBar'
import { DetailDrawer } from '../../shared/components/DetailDrawer'
import { DetailField } from '../../shared/components/DetailField'
import { useActivityPage, useActivityQuery, type ActivityQuery, type CallTab } from '../../shared/components/useActivityQuery'
import { exportActivity } from '../../shared/api/client'
import { useApiQuery } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { currency, formatDate, number } from '../../shared/format'
import { copyTextToClipboard } from '../../shared/clipboard'
import { useI18n } from '../../shared/i18n'
import { useAuth } from '../../shared/auth'
import { canAny } from '../../shared/permissions'
import type { CallAnalyticsView, CallView, ModelUsageView, OrganizationView, QueryPage, SupplierView } from '../../shared/api/view-models'
import { tokens } from '../../theme/tokens'
import { CallMetrics, CallRows, ModelRows } from '../components/CallResults'

function selectedOption(options: SelectFilter['options'], value: string) {
  return value && !options.some((option) => option.value === value) ? [{ value, label: value }, ...options] : options
}

function CallFilters({ activity, modelNames }: { activity: ActivityQuery; modelNames: string[] }) {
  const { t } = useI18n()
  const { user } = useAuth()
  const panelId = useId()
  const [expanded, setExpanded] = useState(Boolean(activity.organizationId || activity.supplierId))
  const organizations = useApiQuery<QueryPage<OrganizationView>>(queryKeys.admin('organizations', 'call-filters'),
    '/api/v1/admin/organizations?pageSize=500', { enabled: canAny(user, ['organizations:manage', 'users:manage']) })
  const suppliers = useApiQuery<QueryPage<SupplierView>>(queryKeys.admin('suppliers', 'call-filters'),
    '/api/v1/admin/suppliers?pageSize=500', { enabled: canAny(user, ['suppliers:read', 'suppliers:manage']) })
  const optionsQuery = new URLSearchParams(activity.query)
  optionsQuery.delete('model')
  optionsQuery.delete('outcome')
  if (activity.tab !== 'slow') optionsQuery.delete('status')
  const modelOptions = useApiQuery<QueryPage<ModelUsageView>>(queryKeys.admin('calls', `model-options:${optionsQuery}`),
    `/api/v1/admin/calls/models?${optionsQuery}&pageSize=100`, { enabled: activity.tab !== 'models' })
  const models = (modelOptions.data?.items.map((row) => row.model) ?? modelNames).map((name) => ({ value: name, label: name }))
  const filters: SelectFilter[] = [
    { name: 'range', label: t('Time range'), value: activity.range, width: 155,
      onChange: (value) => activity.setFilter('range', value), options: [
        { value: '24h', label: t('Last 24 hours') }, { value: '7d', label: t('Last 7 days') },
        { value: '30d', label: t('Last 30 days') }, { value: 'all', label: t('All time') },
      ] },
  ]
  if (activity.tab !== 'failures') filters.push({
    name: activity.statusKey, label: activity.statusKey === 'outcome' ? t('Outcome') : t('Status'), value: activity.status,
    emptyLabel: activity.statusKey === 'outcome' ? t('All outcomes') : t('All statuses'),
    onChange: (value) => activity.setFilter(activity.statusKey, value), options: [
      { value: 'success', label: t('Success') }, { value: 'failed', label: t('Failed') },
      ...(activity.tab === 'slow' ? [] : [{ value: 'slow', label: t('Slow (≥10 s)') }]),
    ],
  })
  filters.push({ name: 'model', label: t('Model'), value: activity.model, width: 175, emptyLabel: t('All models'),
    options: selectedOption(models, activity.model), onChange: (value) => activity.setFilter('model', value) })
  return (
    <Stack spacing={2}>
      <FilterBar compact search={activity.search} searchLabel="Actor, trace, model or supplier" onSearchChange={activity.setSearch}
        filters={filters} onReset={activity.reset} actions={
          <AppButton variant="text" color="inherit" aria-expanded={expanded} aria-controls={panelId} onClick={() => setExpanded(!expanded)}>
            {t('More filters')}
          </AppButton>
        } />
      <Box id={panelId} hidden={!expanded}>
        {expanded ? <FilterBar compact searchLabel="Exact Trace ID" search={new URLSearchParams(activity.query).get('traceId') ?? ''}
          onSearchChange={(value) => activity.setFilter('traceId', value)} filters={[
            { name: 'organizationId', label: t('Organization'), value: activity.organizationId, width: 190, emptyLabel: t('All organizations'),
              options: selectedOption((organizations.data?.items ?? []).map(({ id, name }) => ({ value: id, label: name })), activity.organizationId),
              onChange: (value) => activity.setFilter('organizationId', value) },
            { name: 'supplierId', label: t('Final supplier'), value: activity.supplierId, width: 190, emptyLabel: t('All suppliers'),
              options: selectedOption((suppliers.data?.items ?? []).map(({ id, name }) => ({ value: id, label: name })), activity.supplierId),
              onChange: (value) => activity.setFilter('supplierId', value) },
          ]} /> : null}
      </Box>
    </Stack>
  )
}

export function CallsPage() {
  const { t, locale } = useI18n()
  const narrow = useMediaQuery('(max-width: 480px)')
  const fitTabs = locale === 'zh-CN' && narrow
  const { showSnackbar } = useSnackbar()
  const activity = useActivityQuery('admin')
  const { tab, query } = activity
  const [selected, setSelected] = useState<CallView | null>(null)
  const summary = useApiQuery<CallAnalyticsView>(queryKeys.admin('calls', `summary:${query}`),
    `/api/v1/admin/calls/analytics?${query}`, { enabled: !activity.debouncing, placeholderData: keepPreviousData })
  const page = useActivityPage<QueryPage<CallView>>(activity, tab !== 'models')
  const models = useActivityPage<QueryPage<ModelUsageView>>(activity, tab === 'models')
  const current = tab === 'models' ? models : page
  const refresh = () => {
    if (activity.range !== 'all' && activity.refreshWindow()) return
    void summary.refetch()
    void current.refetch()
  }
  const tabs = { details: t('Request details'), failures: t('Failure analysis'), slow: t('Slow requests'), models: t('Model usage') }
  const description = tab === 'models' ? t('Call volume, reliability and latency by logical model.')
    : tab === 'slow' ? t('Calls taking at least 10 seconds, longest first. Open a row to inspect its outcome.')
    : tab === 'failures' ? t('Failed requests, including timeouts and rejected calls.')
    : t('Open a request to inspect its route, usage and Trace ID.')
  return (
    <>
      <PageHeader title={t('Call analysis')}
        description={t('Trace every model request from gateway policy to final supplier. Raw prompts and responses are not retained.')}
        actions={tab === 'models' ? undefined : <AppButton variant="outlined"
          disabled={activity.debouncing || page.isPlaceholderData || !page.data?.total}
          onClick={async () => {
            await exportActivity('/api/v1/admin/calls/export', new URLSearchParams(query))
            showSnackbar(t('Call records exported.'))
          }}>{t('Export results')}</AppButton>} />
      <Box aria-busy={activity.debouncing || summary.isPlaceholderData}>
        <CallMetrics activity={activity} summary={summary} />
      </Box>
      <Tabs value={tab} onChange={(_event, value: CallTab) => activity.setTab(value)} variant="scrollable"
        allowScrollButtonsMobile={!fitTabs} aria-label={t('Call analysis views')}
        sx={{ mt: 2, mb: 2, ...(fitTabs ? { '& .MuiTab-root': { flex: 1, minWidth: 0, px: 0.5, whiteSpace: 'nowrap' } } : {}) }}>
        {(Object.keys(tabs) as CallTab[]).map((key) => <Tab key={key} id={`call-tab-${key}`} aria-controls="call-results" value={key} label={tabs[key]} />)}
      </Tabs>
      <Panel inlineActions title={tabs[tab]} description={description} actions={<AppButton variant="text" size="small" onClick={refresh}
        loading={current.isFetching || summary.isFetching} disabled={activity.debouncing}>{t('Refresh')}</AppButton>}>
        <Stack role="tabpanel" id="call-results" aria-labelledby={`call-tab-${tab}`} spacing={2.5} sx={{ minWidth: 0 }}>
          <CallFilters activity={activity} modelNames={(tab === 'models' ? models : page).data?.items.map((row) => row.model) ?? []} />
          {tab === 'models' ? <ModelRows activity={activity} page={models} />
            : <CallRows activity={activity} page={page} onSelect={setSelected} />}
          {summary.data ? <Typography variant="caption" color="text.secondary">
            {t('Filtered total: {cost} · P50 {p50} ms · P99 {p99} ms', {
              cost: currency.format(summary.data.cost, summary.data.currency), p50: number(summary.data.p50), p99: number(summary.data.p99),
            })}
          </Typography> : null}
        </Stack>
      </Panel>
      <DetailDrawer
        open={Boolean(selected)}
        onClose={() => setSelected(null)}
        title={selected?.model ?? 'Call details'}
        subtitle={selected?.traceId}
      >
        {selected ? (
          <Stack spacing={2.5}>
            <Stack direction="row" spacing={1} useFlexGap flexWrap="wrap">
              <StatusChip label={selected.status === 'failed' ? t('Failed') : t('Success')} />
              {selected.latency >= 10_000 ? <StatusChip label={t('Slow (≥10 s)')} tone="warning" /> : null}
              <AppButton size="small" variant="text" onClick={async () => {
                const copied = await copyTextToClipboard(selected.traceId)
                showSnackbar(t(copied ? 'Trace ID copied.' : 'Copy failed. Select the Trace ID and copy it manually.'), copied ? 'success' : 'error')
              }}>{t('Copy Trace ID')}</AppButton>
            </Stack>
            <Box>
              <Typography variant="h4" component="h3">{t('Request metadata')}</Typography>
              <DetailField label="Actor:" color="text.secondary">{selected.actor}</DetailField>
              <DetailField label="Organization:" color="text.secondary">{selected.organization}</DetailField>
              <DetailField label="Time:" color="text.secondary">{formatDate(selected.occurredAt)}</DetailField>
              <DetailField label="Protocol:" color="text.secondary">{selected.protocol || '—'}</DetailField>
              <DetailField label="HTTP status:" color="text.secondary">{selected.httpStatus ?? '—'}</DetailField>
              <DetailField label="Final supplier:" color="text.secondary">{selected.supplier}</DetailField>
              {selected.upstreamModel && selected.upstreamModel !== selected.model ? (
                <DetailField label="Upstream model:" color="text.secondary">{selected.upstreamModel}</DetailField>
              ) : null}
              <DetailField label="Tokens:" color="text.secondary">
                {number(selected.tokens)} {t('· Cost:')} {currency.format(selected.cost, selected.currency)} {t('· Latency:')}{' '}
                {number(selected.latency)} ms
              </DetailField>
              <DetailField label="First token:" color="text.secondary">
                {selected.firstTokenLatency == null ? '—' : `${number(selected.firstTokenLatency)} ms`}
              </DetailField>
              <DetailField label="Retries:" color="text.secondary">{number(selected.retries)} · {t('Failovers:')} {number(selected.failovers ?? 0)}</DetailField>
            </Box>
            <Box>
              <Typography variant="h4" component="h3">{t('Route decision')}</Typography>
              {selected.route?.routeDefinitionId ? (
                <DetailField label="Route:" color="text.secondary">
                  {selected.route.routeDefinitionId}{selected.route.routeDefinitionVersion != null ? ` · v${selected.route.routeDefinitionVersion}` : ''}
                </DetailField>
              ) : null}
              <Typography variant="body2" color="text.secondary" sx={{ overflowWrap: 'anywhere' }}>
                {selected.route?.explanation || t('No route explanation was recorded.')}
              </Typography>
              {selected.route?.pathNodeIds?.length ? (
                <Box component="code" sx={{ display: 'block', mt: 1, fontFamily: tokens.font.mono, overflowWrap: 'anywhere' }}>
                  {selected.route.pathNodeIds.join(' → ')}
                </Box>
              ) : null}
            </Box>
            {selected.errorCode ? (
              <Box>
                <Typography variant="h4" component="h3">{t('Failure')}</Typography>
                <Typography variant="body2" color="error.main">
                  {selected.errorCode}
                </Typography>
              </Box>
            ) : null}
            <Stack direction="row" spacing={1} flexWrap="wrap">
              <AppButton component={Link} to="/admin/routing" onClick={() => setSelected(null)} size="small">
                {t('Inspect routing')}
              </AppButton>
              <AppButton component={Link} to="/admin/security" onClick={() => setSelected(null)} size="small">
                {t('Security context')}
              </AppButton>
              <AppButton
                component={Link}
                to={`/admin/audit-logs?trace=${encodeURIComponent(selected.traceId)}`}
                onClick={() => setSelected(null)}
                size="small"
              >
                {t('Audit records')}
              </AppButton>
            </Stack>
          </Stack>
        ) : null}
      </DetailDrawer>
    </>
  )
}

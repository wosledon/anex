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
// Modified for buyer acceptance and live journey hardening (2026-12-22).
// Modified for the responsive dialog system (2026-12-23).
// Modified for localized model counts and heading hierarchy (2026-12-30).
// Modified to link to personal routing by stable, URL-encoded model ID (2026-12-31).
// Modified to share the personal supplier summary query (2026-12-31).
// Modified to synchronize model discovery and show bounded native test results (2026-12-31).

import { startTransition, useId, useMemo, useOptimistic, useRef, useState } from 'react'
import { Link, useLocation, useSearchParams } from 'react-router-dom'
import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Grid from '@mui/material/Grid2'
import MuiLink from '@mui/material/Link'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppButton } from '../../components/ui/AppButton'
import { StatusChip } from '../../components/ui/StatusChip'
import { LoadingState, ErrorState, EmptyState } from '../../components/ui/StatePanels'
import { FilterBar } from '../../shared/components/FilterBar'
import { Panel } from '../../shared/components/Panel'
import { useApiQuery } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import type { EmployeeModelView, PersonalRouteView, QueryPage } from '../../shared/api/view-models'
import { number, percent } from '../../shared/format'
import { useI18n } from '../../shared/i18n'
import { safeReturnPath } from '../../shared/permissions'
import { tokens } from '../../theme/tokens'
import { ModelTestDialog } from '../ModelTestDialog'
import { capabilityLabel, categoryLabels, matchesModel, modelCategories, modelProtocolLabel, modelReadiness } from '../model-center'
import { availableRouteSuppliers } from '../personal-route'
import { usePersonalSuppliers } from '../use-personal-suppliers'

function ModelCard({ model, selected, routeBlockReason, returnTo, onTest }: {
  model: EmployeeModelView
  selected: boolean
  routeBlockReason?: string
  returnTo: string
  onTest: () => void
}) {
  const { t } = useI18n()
  const id = useId()
  const readiness = modelReadiness(model)
  const nativeProtocol = modelProtocolLabel(model)
  const protocol = nativeProtocol ? t(nativeProtocol) : ''
  const description = model.description?.trim() || (protocol && model.contextLength > 0
    ? t('Authorized {protocol} model with {context} token context.', { protocol, context: number(model.contextLength) })
    : protocol ? t('{protocol} model authorized by your company.', { protocol }) : t('Company-authorized model.'))
  const categories = modelCategories(model)
  return (
    <Panel sx={{ height: '100%', borderColor: selected ? 'primary.main' : 'divider' }}
      bodySx={{ p: { xs: 2, sm: 2.5 }, display: 'flex', flexDirection: 'column' }}>
      <Stack component="article" aria-labelledby={id} aria-current={selected || undefined} spacing={2} sx={{ flexGrow: 1, minWidth: 0 }}>
        <Box sx={{ overflowWrap: 'anywhere' }}>
          <Stack direction="row" alignItems="flex-start" justifyContent="space-between" spacing={1} useFlexGap flexWrap="wrap">
            <Typography id={id} variant="h3" component="h2">{model.name}</Typography>
            <StatusChip label={readiness.label} tone={readiness.tone} />
          </Stack>
          <Typography id={`${id}-code`} component="code" variant="caption" color="text.secondary" sx={{ fontFamily: tokens.font.mono }}>
            {model.code}
          </Typography>
          <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mt: 0.75 }}>
            {categories.map((value) => t(categoryLabels[value])).join(' · ')}{protocol ? ` · ${protocol}` : ''}
          </Typography>
        </Box>
        <Typography variant="body2" color="text.secondary" sx={{ overflowWrap: 'anywhere' }}>{description}</Typography>
        <Stack direction="row" spacing={0.75} useFlexGap flexWrap="wrap" sx={{ flexGrow: 1, alignContent: 'flex-start' }}>
          {model.capabilities.map((value) => (
            <StatusChip key={value} label={capabilityLabel(value)} tone="default" sx={{ maxWidth: '100%' }} />
          ))}
        </Stack>
        <Box component="dl" sx={{ display: 'grid', gridTemplateColumns: 'repeat(3, minmax(0, 1fr))', gap: 1, m: 0, mt: 'auto' }}>
          {[
            { label: 'Success rate', value: Number.isFinite(model.successRate) ? percent(model.successRate) : '—' },
            { label: 'Avg latency', value: model.latency > 0 ? t('{ms} ms', { ms: number(model.latency) }) : '—' },
            { label: 'Context', value: model.contextLength > 0 ? number(model.contextLength) : '—' },
          ].map(({ label, value }) => (
            <Box key={label} sx={{ minWidth: 0 }}>
              <Typography component="dt" variant="caption" color="text.secondary">{t(label)}</Typography>
              <Typography component="dd" variant="body2" sx={{ m: 0, fontVariantNumeric: 'tabular-nums' }}>{value}</Typography>
            </Box>
          ))}
        </Box>
        <Box>
          <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: 'repeat(2, minmax(0, 1fr))' }, gap: 1 }}>
            <AppButton variant="outlined" aria-haspopup="dialog" aria-describedby={`${id}-${readiness.detail ? 'test-reason' : 'code'}`}
              disabled={!readiness.canTest} onClick={onTest}>
              {t('Test model')}
            </AppButton>
            <AppButton component={Link} variant="contained" to={`/employee/routing?model=${encodeURIComponent(model.id)}`}
              state={{ from: returnTo }} disabled={!readiness.canTest || Boolean(routeBlockReason)}
              aria-describedby={`${id}-${routeBlockReason ? 'route-reason' : readiness.detail ? 'test-reason' : 'code'}`}>
              {t('Use in route')}
            </AppButton>
          </Box>
          {readiness.detail ? (
            <Typography id={`${id}-test-reason`} variant="caption" color="text.secondary" sx={{ display: 'block', mt: 1 }}>
              {t(readiness.detail)}
            </Typography>
          ) : null}
          {routeBlockReason ? (
            <Typography id={`${id}-route-reason`} variant="caption" color="text.secondary" sx={{ display: 'block', mt: 1 }}>
              {t(routeBlockReason)}
            </Typography>
          ) : null}
        </Box>
      </Stack>
    </Panel>
  )
}

export function ModelsPage() {
  const { t } = useI18n()
  const { state } = useLocation()
  const from = safeReturnPath((state as { from?: string } | null)?.from)
  const routeId = from?.startsWith('/employee/routing?')
    ? new URLSearchParams(from.slice(from.indexOf('?') + 1)).get('route')
    : null
  const manageRoutesTo = routeId ? `/employee/routing?route=${encodeURIComponent(routeId)}` : '/employee/routing'
  const [params, setParams] = useSearchParams()
  const [visibleParams, setVisibleParams] = useOptimistic(params)
  const search = visibleParams.get('q') ?? ''
  const requested = visibleParams.get('model')?.trim() ?? ''
  const requestedCategory = visibleParams.get('category') ?? ''
  const category = Object.hasOwn(categoryLabels, requestedCategory) ? requestedCategory : ''
  const filterBar = useRef<HTMLDivElement>(null)
  const [testTarget, setTestTarget] = useState<EmployeeModelView | null>(null)
  const models = useApiQuery<QueryPage<EmployeeModelView>>(queryKeys.employee('models'), '/api/v1/me/models')
  const testing = models.data?.items.find((model) => model.id === testTarget?.id) ?? testTarget
  const routes = useApiQuery<QueryPage<PersonalRouteView>>(queryKeys.employee('routes'), '/api/v1/me/routes?pageSize=500')
  const suppliers = usePersonalSuppliers()
  const availableSuppliers = useMemo(() => availableRouteSuppliers(suppliers.data?.items ?? []), [suppliers.data])
  const routeError = routes.isError || suppliers.isError
  const routesReady = routes.isSuccess && suppliers.isSuccess
  const routeMessage = routeError
    ? t('Route availability could not be checked.')
    : !routesReady ? t('Checking personal routes and suppliers…') : t('No compatible supplier is available for this model.')
  const returnTo = `/employee/models${params.size ? `?${params}` : ''}`
  const updateParams = (next: URLSearchParams, replace = false) => {
    startTransition(() => {
      setVisibleParams(next)
      setParams(next, { replace, state })
    })
  }
  const focusSearch = () => filterBar.current?.querySelector('input')?.focus()
  const changeFilter = (key: 'q' | 'category', value: string) => {
    const next = new URLSearchParams(visibleParams)
    if (value) {
      next.delete('model')
      next.set(key, value)
    } else {
      next.delete(key)
    }
    const typing = key === 'q' && value.length > 0 && (!requested || params.has('q'))
    updateParams(next, typing)
  }
  const clearSearch = () => {
    changeFilter('q', '')
    focusSearch()
  }
  const reset = () => {
    const next = new URLSearchParams(visibleParams)
    for (const key of ['q', 'category', 'model']) next.delete(key)
    updateParams(next)
    focusSearch()
  }
  const rows = useMemo(() => {
    const catalog = models.data?.items ?? []
    const selected = catalog.find((model) => model.id === requested)
    return catalog.filter((model) => {
      if (selected ? model.id !== selected.id : requested && model.code !== requested) return false
      return matchesModel(model, search, category, t)
    })
  }, [models.data, requested, search, category, t])
  const activeRoutes = routes.data?.items.filter((route) => route.status === 'active').length ?? 0
  const total = models.data?.total ?? 0

  return (
    <>
      <PageHeader
        title={t('Model center')}
        description={t(
          'Company-authorized models and their capabilities. Company route mappings, upstream suppliers, company call volume and company costs are intentionally hidden.',
        )}
        actions={
          <AppButton component={Link} to={manageRoutesTo} variant="outlined">
            {t('Manage personal routes')}
          </AppButton>
        }
      />
      <Stack direction="row" spacing={{ xs: 0.75, sm: 2.5 }} useFlexGap flexWrap="wrap" sx={{ mb: 2.5 }}>
        <Typography variant="body2">
          {models.isSuccess
            ? t(total === 1 ? '{count} company model' : '{count} company models', { count: number(total) })
            : t('Company models:')}
        </Typography>
        {routes.isSuccess ? (
          <MuiLink component={Link} to={manageRoutesTo} variant="body2" color="text.secondary" underline="hover">
            {t(activeRoutes === 1 ? '{count} active personal route' : '{count} active personal routes', { count: number(activeRoutes) })}
          </MuiLink>
        ) : null}
        {suppliers.isSuccess ? (
          <Typography variant="body2" color="text.secondary">
            {t(availableSuppliers.length === 1 ? '{count} available supplier' : '{count} available suppliers', {
              count: number(availableSuppliers.length),
            })}
          </Typography>
        ) : null}
      </Stack>
      <Box component="search" aria-label={t('Model center')} ref={filterBar}>
        <FilterBar
          search={search}
          onSearchChange={(value) => changeFilter('q', value)}
          searchLabel={t('Model, capability or use case')}
          onReset={reset}
          actions={search ? (
            <AppButton variant="text" color="inherit" onClick={clearSearch}>{t('Clear search')}</AppButton>
          ) : null}
          filters={[{
            name: 'category',
            label: t('Category'),
            value: category,
            onChange: (value) => changeFilter('category', value),
            emptyLabel: t('All categories'),
            options: Object.entries(categoryLabels).map(([value, label]) => ({ value, label: t(label) })),
          }]}
        />
      </Box>
      {routeError ? (
        <Alert severity="warning" sx={{ mt: 2 }} action={
          <AppButton color="inherit" onClick={() => {
            if (routes.isError) void routes.refetch()
            if (suppliers.isError) void suppliers.refetch()
          }}>{t('Try again')}</AppButton>
        }>{routeMessage}</Alert>
      ) : null}
      {models.isLoading ? (
        <LoadingState label={t('Loading authorized models…')} />
      ) : models.isError || !models.data ? (
        <ErrorState title={t('Authorized models could not be loaded.')} onRetry={() => void models.refetch()} />
      ) : (
        <Box sx={{ mt: 2.5 }}>
          {search || category || requested ? (
            <Stack direction="row" spacing={1} alignItems="center" useFlexGap flexWrap="wrap" sx={{ mb: 1.5 }}>
              <Typography role="status" variant="body2" color="text.secondary">
                {t('Showing {shown} of {total} models', { shown: number(rows.length), total: number(total) })}
              </Typography>
              {requested ? <AppButton size="small" variant="text" onClick={reset}>{t('Show all models')}</AppButton> : null}
            </Stack>
          ) : null}
          {rows.length === 0 ? (
            <EmptyState
              title={t(models.data.items.length ? 'No models match your search' : 'No authorized models yet')}
              detail={t(models.data.items.length ? 'Try a different capability or category.' : 'Models granted to you by your organization will appear here.')}
              action={models.data.items.length ? <AppButton variant="outlined" onClick={reset}>{t('Clear filters')}</AppButton> : undefined}
            />
          ) : (
            <Grid container spacing={2.5}>
              {rows.map((model) => (
                <Grid key={model.id} size={{ xs: 12, md: 6, xl: 4 }}>
                  <ModelCard
                    model={model}
                    selected={model.id === requested || (model.code === requested && rows.length === 1)}
                    routeBlockReason={!routesReady || (model.protocol && !availableRouteSuppliers(availableSuppliers, model).length)
                      ? routeMessage : undefined}
                    returnTo={returnTo}
                    onTest={() => setTestTarget(model)}
                  />
                </Grid>
              ))}
            </Grid>
          )}
        </Box>
      )}
      {testing ? <ModelTestDialog model={testing} onClose={() => setTestTarget(null)} /> : null}
    </>
  )
}

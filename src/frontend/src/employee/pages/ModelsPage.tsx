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
import { useI18n } from '../../shared/i18n'

import { useMemo, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import Box from '@mui/material/Box'
import Grid from '@mui/material/Grid2'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import Alert from '@mui/material/Alert'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppButton } from '../../components/ui/AppButton'
import { AppDialog } from '../../components/ui/AppDialog'
import { StatusChip } from '../../components/ui/StatusChip'
import { LoadingState, ErrorState, EmptyState } from '../../components/ui/StatePanels'
import { FilterBar } from '../../shared/components/FilterBar'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { number, percent } from '../../shared/format'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type { EmployeeModelView, PersonalRouteView, PersonalSupplierView, QueryPage } from '../../shared/api/view-models'
import { tokens } from '../../theme/tokens'
import { modelTestRequest } from '../../shared/api/payloads'

export function ModelsPage() {
  const { t } = useI18n()

  const [searchParams] = useSearchParams()
  const [search, setSearch] = useState(searchParams.get('model') ?? '')
  const [category, setCategory] = useState('')
  const [testing, setTesting] = useState<EmployeeModelView | null>(null)
  const [testError, setTestError] = useState<string | null>(null)
  const { showSnackbar } = useSnackbar()
  const models = useApiQuery<QueryPage<EmployeeModelView>>(queryKeys.employee('models'), '/api/v1/me/models')
  const routes = useApiQuery<QueryPage<PersonalRouteView>>(queryKeys.employee('routes'), '/api/v1/me/routes')
  const suppliers = useApiQuery<QueryPage<PersonalSupplierView>>(queryKeys.employee('suppliers'), '/api/v1/me/suppliers')
  const test = useApiMutation<ReturnType<typeof modelTestRequest>>({
    path: '/v1/chat/completions',
    method: 'POST',
    invalidate: [queryKeys.employee('usage'), queryKeys.employee('quotas')],
  })
  const rows = useMemo(
    () =>
      models.data?.items.filter((model) => {
        const matchesSearch =
          !search ||
          `${model.name} ${model.code} ${model.capabilities.join(' ')} ${t(String(model.description))}`
            .toLowerCase()
            .includes(search.toLowerCase())
        const inferred = model.capabilities.includes('embedding')
          ? 'general'
          : /code/.test(model.code)
            ? 'code'
            : /reason/.test(model.code)
              ? 'reasoning'
              : 'general'
        return matchesSearch && (!category || inferred === category)
      }) ?? [],
    [models.data, search, category, t],
  )

  return (
    <>
      <PageHeader
        title={t('Model center')}
        description={t(
          'Company-authorized models and their capabilities. Company route mappings, upstream suppliers, company call volume and company costs are intentionally hidden.',
        )}
        actions={
          <AppButton component={Link} to="/employee/routing" variant="outlined">
            {t('Manage personal routes')}
          </AppButton>
        }
      />
      <Stack direction="row" spacing={2} useFlexGap sx={{ mb: 2.5 }} flexWrap="wrap">
        <Typography variant="body2">
          {t('{count} company models', { count: models.data?.total ?? 0 })}
        </Typography>
        <Typography variant="body2" color="text.secondary">
          {t('{count} active personal routes', {
            count: routes.data?.items.filter((route) => route.status === 'active').length ?? 0,
          })}
        </Typography>
        <Typography variant="body2" color="text.secondary">
          {t('{count} available suppliers', {
            count: suppliers.data?.items.filter((supplier) => supplier.status === 'active').length ?? 0,
          })}
        </Typography>
      </Stack>
      <FilterBar
        search={search}
        onSearchChange={setSearch}
        searchLabel={t('Model, capability or use case')}
        filters={[
          {
            name: 'category',
            label: t('Category'),
            value: category,
            onChange: setCategory,
            options: [
              { value: 'general', label: t('General') },
              { value: 'code', label: t('Code') },
              { value: 'reasoning', label: t('Reasoning') },
            ],
          },
        ]}
      />
      {models.isLoading ? (
        <LoadingState />
      ) : models.isError || !models.data ? (
        <ErrorState onRetry={() => void models.refetch()} />
      ) : rows.length === 0 ? (
        <EmptyState title={t('No models match your search')} detail={t('Try a different capability or category.')} />
      ) : (
        <Grid container spacing={2.5} sx={{ mt: 0.5 }}>
          {rows.map((model) => (
            <Grid key={model.id} size={{ xs: 12, sm: 6, xl: 4 }}>
              <Box
                sx={{
                  height: '100%',
                  border: 1,
                  borderColor: 'divider',
                  borderRadius: 2,
                  bgcolor: 'background.paper',
                  p: 2.5,
                  display: 'flex',
                  flexDirection: 'column',
                }}
              >
                <Stack direction="row" justifyContent="space-between" alignItems="flex-start" spacing={1}>
                  <Box>
                    <Typography variant="h3" component="h2">{model.name}</Typography>
                    <Typography
                      component="code"
                      variant="caption"
                      color="text.secondary"
                      sx={{ fontFamily: tokens.font.mono }}
                    >
                      {model.code}
                    </Typography>
                  </Box>
                  <StatusChip label={model.health} variant="outlined" />
                </Stack>
                <Typography variant="body2" color="text.secondary" sx={{ mt: 1.5, flexGrow: 1 }}>
                  {t(String(model.description))}
                </Typography>
                <Stack direction="row" spacing={0.75} flexWrap="wrap" sx={{ my: 2 }}>
                  {model.capabilities.map((capability) => (
                    <StatusChip
                      key={capability}
                      label={capability.replaceAll('-', ' ')}
                      tone="info"
                      variant="outlined"
                    />
                  ))}
                </Stack>
                <Stack direction="row" spacing={3} sx={{ mb: 2 }}>
                  <Box>
                    <Typography variant="caption" color="text.secondary">
                      {t('Success')}
                    </Typography>
                    <Typography variant="body2">{percent(model.successRate)}</Typography>
                  </Box>
                  <Box>
                    <Typography variant="caption" color="text.secondary">
                      {t('Avg latency')}
                    </Typography>
                    <Typography variant="body2">{number(model.latency)} ms</Typography>
                  </Box>
                  <Box>
                    <Typography variant="caption" color="text.secondary">
                      {t('Context')}
                    </Typography>
                    <Typography variant="body2">{number(model.contextLength / 1000)}k</Typography>
                  </Box>
                </Stack>
                <Stack direction="row" spacing={1}>
                  <AppButton size="small" variant="outlined" onClick={() => { setTestError(null); setTesting(model) }}>
                    {t('Test model')}
                  </AppButton>
                  <AppButton size="small" component={Link} to={`/employee/routing?model=${model.code}`}>
                    {t('Use in route')}
                  </AppButton>
                </Stack>
              </Box>
            </Grid>
          ))}
        </Grid>
      )}
      <AppDialog
        open={Boolean(testing)}
        onClose={() => setTesting(null)}
        title={t('Test {name}', { name: testing?.name ?? t('Model') })}
        description={t(
          'The test request counts toward your personal token quota and estimated cost. It does not expose company routing.',
        )}
        size="lg"
        actions={
          <>
            <AppButton color="inherit" onClick={() => setTesting(null)}>
              {t('Close')}
            </AppButton>
            <AppButton
              variant="contained"
              loading={test.isPending}
              onClick={async () => {
                if (!testing) return
                setTestError(null)
                try {
                  await test.mutateAsync(
                    modelTestRequest(testing.code, 'Return a one-sentence readiness summary for the Anex gateway.'),
                  )
                  showSnackbar(t('Test request completed successfully.'))
                  setTesting(null)
                } catch (error: unknown) {
                  setTestError(error instanceof Error ? error.message : t('Please try again.'))
                }
              }}
            >
              {t('Run test')}
            </AppButton>
          </>
        }
      >
        <Stack spacing={2} sx={{ pt: 1 }}>
          <Typography variant="body2">
            {t('Prompt: “Return a one-sentence readiness summary for the Anex gateway.”')}
          </Typography>
          <Typography variant="body2" color="text.secondary">
            {t('Protocol: native company interface · response is not persisted.')}
          </Typography>
          {testError ? <Alert severity="error">{testError}</Alert> : null}
        </Stack>
      </AppDialog>
    </>
  )
}

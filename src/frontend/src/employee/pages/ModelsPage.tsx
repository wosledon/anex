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

import { useMemo, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import Box from '@mui/material/Box'
import Grid from '@mui/material/Grid2'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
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
import type { EmployeeModelView, PersonalRouteView, QueryPage } from '../../shared/api/view-models'
import { tokens } from '../../theme/tokens'
import { modelTestRequest } from '../../shared/api/payloads'

export function ModelsPage() {
  const [searchParams] = useSearchParams()
  const [search, setSearch] = useState(searchParams.get('model') ?? '')
  const [category, setCategory] = useState('')
  const [testing, setTesting] = useState<EmployeeModelView | null>(null)
  const { showSnackbar } = useSnackbar()
  const models = useApiQuery<QueryPage<EmployeeModelView>>(queryKeys.employee('models'), '/api/v1/me/models')
  const routes = useApiQuery<QueryPage<PersonalRouteView>>(queryKeys.employee('routes'), '/api/v1/me/routes')
  const test = useApiMutation<ReturnType<typeof modelTestRequest>>({ path: '/v1/chat/completions', method: 'POST', invalidate: [queryKeys.employee('usage'), queryKeys.employee('quotas')] })
  const rows = useMemo(() => models.data?.items.filter((model) => {
    const matchesSearch = !search || `${model.name} ${model.code} ${model.capabilities.join(' ')} ${model.description}`.toLowerCase().includes(search.toLowerCase())
    const inferred = model.capabilities.includes('embedding') ? 'general' : /code/.test(model.code) ? 'code' : /reason/.test(model.code) ? 'reasoning' : 'general'
    return matchesSearch && (!category || inferred === category)
  }) ?? [], [models.data, search, category])

  return (
    <>
      <PageHeader title="Model center" description="Company-authorized models and their capabilities. Company route mappings, upstream suppliers, company call volume and company costs are intentionally hidden." actions={<AppButton component={Link} to="/employee/routing" variant="outlined">Manage personal routes</AppButton>} />
      <Stack direction="row" spacing={2} sx={{ mb: 2.5 }} flexWrap="wrap">
        <Typography variant="body2">{models.data?.total ?? 0} company models</Typography>
        <Typography variant="body2" color="text.secondary">{routes.data?.items.filter((route) => route.status === 'active').length ?? 0} active personal routes</Typography>
        <Typography variant="body2" color="text.secondary">2 available suppliers</Typography>
      </Stack>
      <FilterBar search={search} onSearchChange={setSearch} searchLabel="Model, capability or use case" filters={[{ name: 'category', label: 'Category', value: category, onChange: setCategory, options: [{ value: 'general', label: 'General' }, { value: 'code', label: 'Code' }, { value: 'reasoning', label: 'Reasoning' }] }]} />
      {models.isLoading ? <LoadingState /> : models.isError || !models.data ? <ErrorState onRetry={() => void models.refetch()} /> : rows.length === 0 ? <EmptyState title="No models match your search" detail="Try a different capability or category." /> : <Grid container spacing={2.5} sx={{ mt: 0.5 }}>
        {rows.map((model) => <Grid key={model.id} size={{ xs: 12, sm: 6, xl: 4 }}>
          <Box sx={{ height: '100%', border: 1, borderColor: 'divider', borderRadius: 2, bgcolor: 'background.paper', p: 2.5, display: 'flex', flexDirection: 'column' }}>
            <Stack direction="row" justifyContent="space-between" alignItems="flex-start" spacing={1}><Box><Typography variant="h3">{model.name}</Typography><Typography component="code" variant="caption" color="text.secondary" sx={{ fontFamily: tokens.font.mono }}>{model.code}</Typography></Box><StatusChip label={model.health} variant="outlined" /></Stack>
            <Typography variant="body2" color="text.secondary" sx={{ mt: 1.5, flexGrow: 1 }}>{model.description}</Typography>
            <Stack direction="row" spacing={0.75} flexWrap="wrap" sx={{ my: 2 }}>{model.capabilities.map((capability) => <StatusChip key={capability} label={capability.replaceAll('-', ' ')} tone="info" variant="outlined" />)}</Stack>
            <Stack direction="row" spacing={3} sx={{ mb: 2 }}><Box><Typography variant="caption" color="text.secondary">Success</Typography><Typography variant="body2">{percent(model.successRate)}</Typography></Box><Box><Typography variant="caption" color="text.secondary">Avg latency</Typography><Typography variant="body2">{number(model.latency)} ms</Typography></Box><Box><Typography variant="caption" color="text.secondary">Context</Typography><Typography variant="body2">{number(model.contextLength / 1000)}k</Typography></Box></Stack>
            <Stack direction="row" spacing={1}><AppButton size="small" variant="outlined" onClick={() => setTesting(model)}>Test model</AppButton><AppButton size="small" component={Link} to={`/employee/routing?model=${model.code}`}>Use in route</AppButton></Stack>
          </Box>
        </Grid>)}
      </Grid>}
      <AppDialog open={Boolean(testing)} onClose={() => setTesting(null)} title={`Test ${testing?.name ?? 'model'}`} description="The test request counts toward your personal token quota and estimated cost. It does not expose company routing." maxWidth="sm" actions={<><AppButton color="inherit" onClick={() => setTesting(null)}>Close</AppButton><AppButton variant="contained" loading={test.isPending} onClick={async () => { if (!testing) return; await test.mutateAsync(modelTestRequest(testing.code, 'Return a one-sentence readiness summary for the Anex gateway.')); showSnackbar('Test request completed successfully.'); setTesting(null) }}>Run test</AppButton></>}>
        <Stack spacing={2} sx={{ pt: 1 }}><Typography variant="body2">Prompt: “Return a one-sentence readiness summary for the Anex gateway.”</Typography><Typography variant="body2" color="text.secondary">Protocol: native company interface · response is not persisted.</Typography></Stack>
      </AppDialog>
    </>
  )
}


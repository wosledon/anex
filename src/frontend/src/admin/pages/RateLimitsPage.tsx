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

import { useState } from 'react'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { BarChart } from '@mui/x-charts/BarChart'
import { useTheme } from '@mui/material/styles'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppDataGrid, type GridColDef } from '../../components/ui/AppDataGrid'
import { AppButton } from '../../components/ui/AppButton'
import { AppTextField } from '../../components/ui/AppTextField'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppDialog } from '../../components/ui/AppDialog'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import { number } from '../../shared/format'
import { rateLimitRequest } from '../../shared/api/payloads'

type RateLimit = { id: string; scope: string; dimension: string; limit: number; window: string }
type RateLimitResponse = { rateLimits: RateLimit[] }

export function RateLimitsPage() {
  const theme = useTheme()
  const [open, setOpen] = useState(false)
  const [name, setName] = useState('')
  const [scope, setScope] = useState('')
  const [dimension, setDimension] = useState('requests')
  const [limit, setLimit] = useState(100)
  const [window, setWindow] = useState('minute')
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<RateLimitResponse>(queryKeys.admin('rate-limits'), '/api/v1/admin/quotas/rate-limits')
  const create = useApiMutation<ReturnType<typeof rateLimitRequest>>({ path: '/api/v1/admin/quotas/rate-limits', method: 'POST', invalidate: [queryKeys.admin('rate-limits')] })
  const columns: GridColDef<RateLimit>[] = [
    { field: 'scope', headerName: 'Scope', width: 250 },
    { field: 'dimension', headerName: 'Dimension', width: 160 },
    { field: 'limit', headerName: 'Limit', width: 160, type: 'number', valueFormatter: (value) => number(Number(value)) },
    { field: 'window', headerName: 'Window', width: 180 },
  ]
  return (
    <>
      <PageHeader title="Rate limits" description="Control request rate, token throughput and concurrency by employee, organization, model, supplier or workload identity." actions={<AppButton variant="contained" onClick={() => setOpen(true)}>Add rate limit</AppButton>} />
      <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', lg: 'minmax(0, 1.4fr) minmax(300px, 0.8fr)' }, gap: 2.5 }}>
        <Panel title="Configured limits" bodySx={{ p: 2.5 }}>{isLoading ? <LoadingState /> : isError || !data ? <ErrorState onRetry={() => void refetch()} /> : <AppDataGrid rows={data.rateLimits} columns={columns} />}</Panel>
        <Panel title="Rejections by reason" description="Current rolling window.">
          <BarChart height={300} series={[{ data: [42, 18, 9, 5], label: 'Rejected requests', color: theme.palette.primary.main }]} xAxis={[{ scaleType: 'band', data: ['Request rate', 'Token rate', 'Concurrency', 'Quota'] }]} margin={{ left: 44, right: 12, top: 20, bottom: 60 }} />
        </Panel>
      </Box>
      <AppDialog open={open} onClose={() => setOpen(false)} title="Add rate limit" maxWidth="sm" actions={<><AppButton color="inherit" onClick={() => setOpen(false)}>Cancel</AppButton><AppButton variant="contained" loading={create.isPending} onClick={async () => { await create.mutateAsync(rateLimitRequest({ name, subjectId: scope, dimension, limit, window })); showSnackbar('Rate limit saved.'); setOpen(false) }}>Save rate limit</AppButton></>}>
        <Stack spacing={2.5} sx={{ pt: 1 }}><AppTextField label="Rule name" value={name} onChange={(event) => setName(event.target.value)} /><AppTextField label="Scope" value={scope} onChange={(event) => setScope(event.target.value)} /><AppSelect label="Dimension" value={dimension} onChange={(event) => setDimension(event.target.value)} options={['requests', 'tokens', 'concurrency'].map((value) => ({ value, label: value }))} /><AppTextField label="Limit" type="number" value={limit} onChange={(event) => setLimit(Number(event.target.value))} /><AppSelect label="Window" value={window} onChange={(event) => setWindow(event.target.value)} options={['second', 'minute', 'concurrent'].map((value) => ({ value, label: value }))} /></Stack>
      </AppDialog>
    </>
  )
}


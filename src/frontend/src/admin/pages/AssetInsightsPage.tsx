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
import { Link } from 'react-router-dom'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppDataGrid, type GridColDef } from '../../components/ui/AppDataGrid'
import { AppButton } from '../../components/ui/AppButton'
import { AppTextField } from '../../components/ui/AppTextField'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppDialog } from '../../components/ui/AppDialog'
import { MetricRail } from '../../components/ui/MetricRail'
import { StatusChip } from '../../components/ui/StatusChip'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { FilterBar } from '../../shared/components/FilterBar'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { number, percent } from '../../shared/format'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type { AssetView, ResourceView } from '../../shared/api/view-models'
import type { components } from '../../shared/api-schema'

type InsightsResponse = { metrics: { observed: number; active: number; candidates: number; enterpriseAssets: number }; items: ResourceView[]; candidates: AssetView[]; insights: string[] }

export function AssetInsightsPage() {
  const [kind, setKind] = useState('')
  const [selected, setSelected] = useState<AssetView | null>(null)
  const [owner, setOwner] = useState('Platform Engineering')
  const [scope, setScope] = useState('Engineering')
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<InsightsResponse>(queryKeys.admin('asset-insights'), '/api/v1/admin/assets/insights')
  const promote = useApiMutation<components['schemas']['PromoteAssetRequest']>({ path: '/api/v1/admin/assets/promote', method: 'POST', invalidate: [queryKeys.admin('asset-insights'), queryKeys.admin('asset-catalog')] })
  const rows = data?.items.filter((item) => !kind || item.kind === kind) ?? []
  const columns: GridColDef<ResourceView>[] = [
    { field: 'name', headerName: 'Observed resource', width: 230, renderCell: ({ row }) => <Stack><Typography variant="body2">{row.name}</Typography><Typography variant="caption" color="text.secondary">{row.id}</Typography></Stack> },
    { field: 'kind', headerName: 'Type', width: 120, renderCell: ({ value }) => <StatusChip label={String(value)} tone="info" variant="outlined" /> },
    { field: 'owner', headerName: 'Owner candidate', width: 190 },
    { field: 'organization', headerName: 'Organization', width: 190 },
    { field: 'version', headerName: 'Version', width: 100 },
    { field: 'callsToday', headerName: 'Calls today', width: 120, type: 'number', valueFormatter: (value) => number(Number(value)) },
    { field: 'successRate', headerName: 'Success', width: 100, type: 'number', valueFormatter: (value) => percent(Number(value)) },
    { field: 'status', headerName: 'State', width: 130, renderCell: ({ value }) => <StatusChip label={String(value)} /> },
  ]

  return (
    <>
      <PageHeader title="Agent usage insights" description="Usage events automatically discover and deduplicate prompts, SKILLs, tools and MCP servers. Asset candidates are recommendations, not automatic registrations." actions={<AppButton component={Link} to="/admin/assets/catalog" variant="outlined">Enterprise asset catalog</AppButton>} />
      {data ? <MetricRail metrics={[
        { label: 'Observed resources', value: number(data.metrics.observed) },
        { label: 'Active this week', value: number(data.metrics.active) },
        { label: 'Asset candidates', value: data.metrics.candidates, tone: 'warning' },
        { label: 'Enterprise assets', value: data.metrics.enterpriseAssets, tone: 'positive' },
      ]} /> : null}
      <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', xl: 'minmax(0, 1.6fr) minmax(300px, 0.8fr)' }, gap: 2.5, mt: 2.5 }}>
        <Panel title="Observed resource directory" bodySx={{ p: 2.5 }}>
          <FilterBar filters={[{ name: 'kind', label: 'Resource type', value: kind, onChange: setKind, options: ['prompt', 'skill', 'tool', 'mcp'].map((value) => ({ value, label: value === 'mcp' ? 'MCP' : value[0].toUpperCase() + value.slice(1) })) }]} />
          {isLoading ? <LoadingState /> : isError || !data ? <ErrorState onRetry={() => void refetch()} /> : <AppDataGrid rows={rows} columns={columns} sx={{ mt: 2 }} />}
        </Panel>
        <Stack spacing={2.5}>
          <Panel title="Asset candidates" description="Scored across reuse, stability, latency and cost.">
            <Stack spacing={2}>
              {data?.candidates.map((candidate) => <Box key={candidate.id} sx={{ borderLeft: 3, borderColor: 'primary.main', pl: 2 }}><Stack direction="row" justifyContent="space-between"><Typography variant="body2" fontWeight={600}>{candidate.name}</Typography><StatusChip label={`${candidate.score} score`} tone="success" variant="outlined" /></Stack><Typography variant="body2" color="text.secondary" sx={{ mt: 0.5 }}>{candidate.reason}</Typography><AppButton size="small" sx={{ mt: 1 }} onClick={() => setSelected(candidate)}>Review candidate</AppButton></Box>)}
            </Stack>
          </Panel>
          <Panel title="Governance signals">
            <Stack spacing={1.5}>{data?.insights.map((insight) => <Typography key={insight} variant="body2" color="text.secondary">• {insight}</Typography>)}</Stack>
          </Panel>
        </Stack>
      </Box>
      <AppDialog open={Boolean(selected)} onClose={() => setSelected(null)} title="Promote to enterprise asset" description={`${selected?.name} will reference resource ${selected?.resourceId} at version ${selected?.version}. Original usage records remain traceable.`} maxWidth="sm" actions={<><AppButton color="inherit" onClick={() => setSelected(null)}>Cancel</AppButton><AppButton variant="contained" loading={promote.isPending} onClick={async () => { if (!selected) return; await promote.mutateAsync({ observationId: selected.id, name: selected.name, ownerEmployeeId: null, orgNodeId: owner, resourceVersion: selected.version, sharingScope: (scope === 'All organizations' ? 'enterprise' : scope === 'Owner only' ? 'private' : 'organization') as unknown as components['schemas']['AssetSharingScope'], contentPermissions: [] }); showSnackbar('Candidate promoted to enterprise asset.'); setSelected(null) }}>Promote asset</AppButton></>}>
        <Stack spacing={2.5} sx={{ pt: 1 }}><AppTextField label="Resource version" value={selected?.version ?? ''} InputProps={{ readOnly: true }} /><AppSelect label="Owner organization" value={owner} onChange={(event) => setOwner(event.target.value)} options={['Platform Engineering', 'Data Intelligence', 'Customer Operations', 'Security'].map((value) => ({ value, label: value }))} /><AppSelect label="Sharing scope" value={scope} onChange={(event) => setScope(event.target.value)} options={['Engineering', 'All organizations', 'Authorized teams', 'Owner only'].map((value) => ({ value, label: value }))} /></Stack>
      </AppDialog>
    </>
  )
}


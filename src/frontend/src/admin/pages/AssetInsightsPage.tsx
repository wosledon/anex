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
// Modified for the responsive dialog system (2026-12-23).
import { useI18n } from '../../shared/i18n'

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

type InsightsResponse = {
  metrics: { observed: number; active: number; candidates: number; enterpriseAssets: number }
  items: ResourceView[]
  candidates: AssetView[]
  insights: string[]
}

export function AssetInsightsPage() {
  const { t } = useI18n()

  const [kind, setKind] = useState('')
  const [selected, setSelected] = useState<AssetView | null>(null)
  const [owner, setOwner] = useState('Platform Engineering')
  const [scope, setScope] = useState('Engineering')
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<InsightsResponse>(
    queryKeys.admin('asset-insights'),
    '/api/v1/admin/assets/insights',
  )
  const promote = useApiMutation<components['schemas']['PromoteAssetRequest']>({
    path: '/api/v1/admin/assets/promote',
    method: 'POST',
    invalidate: [queryKeys.admin('asset-insights'), queryKeys.admin('asset-catalog')],
  })
  const rows = data?.items.filter((item) => !kind || item.kind === kind) ?? []
  const columns: GridColDef<ResourceView>[] = [
    {
      field: 'name',
      headerName: t('Observed resource'),
      width: 230,
      renderCell: ({ row }) => (
        <Stack>
          <Typography variant="body2">{row.name}</Typography>
          <Typography variant="caption" color="text.secondary">
            {row.id}
          </Typography>
        </Stack>
      ),
    },
    {
      field: 'kind',
      headerName: t('Type'),
      width: 120,
      renderCell: ({ value }) => <StatusChip label={t(String(value))} tone="info" variant="outlined" />,
    },
    { field: 'owner', headerName: t('Owner candidate'), width: 190 },
    { field: 'organization', headerName: t('Organization'), width: 190 },
    { field: 'version', headerName: t('Version'), width: 100 },
    {
      field: 'callsToday',
      headerName: t('Calls today'),
      width: 120,
      type: 'number',
      valueFormatter: (value) => number(Number(value)),
    },
    {
      field: 'successRate',
      headerName: t('Success'),
      width: 100,
      type: 'number',
      valueFormatter: (value) => percent(Number(value)),
    },
    {
      field: 'status',
      headerName: t('State'),
      width: 130,
      renderCell: ({ value }) => <StatusChip label={t(String(value))} />,
    },
  ]

  return (
    <>
      <PageHeader
        title={t('Agent usage insights')}
        description={t(
          'Usage events automatically discover and deduplicate prompts, SKILLs, tools and MCP servers. Asset candidates are recommendations, not automatic registrations.',
        )}
        actions={
          <AppButton component={Link} to="/admin/assets/catalog" variant="outlined">
            {t('Enterprise asset catalog')}
          </AppButton>
        }
      />
      {data ? (
        <MetricRail
          metrics={[
            { label: t('Observed resources'), value: number(data.metrics.observed) },
            { label: t('Active this week'), value: number(data.metrics.active) },
            { label: t('Asset candidates'), value: data.metrics.candidates, tone: 'warning' },
            { label: t('Enterprise assets'), value: data.metrics.enterpriseAssets, tone: 'positive' },
          ]}
        />
      ) : null}
      <Box
        sx={{
          display: 'grid',
          gridTemplateColumns: { xs: '1fr', xl: 'minmax(0, 1.6fr) minmax(300px, 0.8fr)' },
          gap: 2.5,
          mt: 2.5,
        }}
      >
        <Panel title={t('Observed resource directory')} bodySx={{ p: 2.5 }}>
          <FilterBar
            filters={[
              {
                name: 'kind',
                label: t('Resource type'),
                value: kind,
                onChange: setKind,
                options: ['prompt', 'skill', 'tool', 'mcp'].map((value) => ({
                  value,
                  label: value === 'mcp' ? 'MCP' : value[0].toUpperCase() + value.slice(1),
                })),
              },
            ]}
          />
          {isLoading ? (
            <LoadingState />
          ) : isError || !data ? (
            <ErrorState onRetry={() => void refetch()} />
          ) : (
            <AppDataGrid rows={rows} columns={columns} sx={{ mt: 2 }} />
          )}
        </Panel>
        <Stack spacing={2.5}>
          <Panel title={t('Asset candidates')} description={t('Scored across reuse, stability, latency and cost.')}>
            <Stack spacing={2}>
              {data?.candidates.map((candidate) => (
                <Box key={candidate.id} sx={{ borderLeft: 3, borderColor: 'primary.main', pl: 2 }}>
                  <Stack direction="row" justifyContent="space-between">
                    <Typography variant="body2" fontWeight={600}>
                      {candidate.name}
                    </Typography>
                    <StatusChip
                      label={t('{score} score', { score: candidate.score })}
                      tone="success"
                      variant="outlined"
                    />
                  </Stack>
                  <Typography variant="body2" color="text.secondary" sx={{ mt: 0.5 }}>
                    {t(String(candidate.reason))}
                  </Typography>
                  <AppButton size="small" sx={{ mt: 1 }} onClick={() => setSelected(candidate)}>
                    {t('Review candidate')}
                  </AppButton>
                </Box>
              ))}
            </Stack>
          </Panel>
          <Panel title={t('Governance signals')}>
            <Stack spacing={1.5}>
              {data?.insights.map((insight) => (
                <Typography key={insight} variant="body2" color="text.secondary">
                  • {insight}
                </Typography>
              ))}
            </Stack>
          </Panel>
        </Stack>
      </Box>
      <AppDialog
        open={Boolean(selected)}
        onClose={() => setSelected(null)}
        title={t('Promote to enterprise asset')}
        description={t(
          '{name} will reference resource {resource} at version {version}. Original usage records remain traceable.',
          { name: selected?.name ?? '', resource: selected?.resourceId ?? '', version: selected?.version ?? '' },
        )}
        size="md"
        actions={
          <>
            <AppButton color="inherit" onClick={() => setSelected(null)}>
              {t('Cancel')}
            </AppButton>
            <AppButton
              variant="contained"
              loading={promote.isPending}
              onClick={async () => {
                if (!selected) return
                await promote.mutateAsync({
                  observationId: selected.id,
                  name: selected.name,
                  ownerEmployeeId: null,
                  orgNodeId: owner,
                  resourceVersion: selected.version,
                  sharingScope: (scope === 'All organizations'
                    ? 'enterprise'
                    : scope === 'Owner only'
                      ? 'private'
                      : 'organization') as unknown as components['schemas']['AssetSharingScope'],
                  contentPermissions: [],
                })
                showSnackbar(t('Candidate promoted to enterprise asset.'))
                setSelected(null)
              }}
            >
              {t('Promote asset')}
            </AppButton>
          </>
        }
      >
        <Stack spacing={2.5} sx={{ pt: 1 }}>
          <AppTextField label={t('Resource version')} value={selected?.version ?? ''} InputProps={{ readOnly: true }} />
          <AppSelect
            label={t('Owner organization')}
            value={owner}
            onChange={(event) => setOwner(event.target.value)}
            options={['Platform Engineering', 'Data Intelligence', 'Customer Operations', 'Security'].map((value) => ({
              value,
              label: value,
            }))}
          />
          <AppSelect
            label={t('Sharing scope')}
            value={scope}
            onChange={(event) => setScope(event.target.value)}
            options={['Engineering', 'All organizations', 'Authorized teams', 'Owner only'].map((value) => ({
              value,
              label: value,
            }))}
          />
        </Stack>
      </AppDialog>
    </>
  )
}

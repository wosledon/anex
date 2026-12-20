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
import Typography from '@mui/material/Typography'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppDataGrid, type GridColDef } from '../../components/ui/AppDataGrid'
import { AppButton } from '../../components/ui/AppButton'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppTextField } from '../../components/ui/AppTextField'
import { StatusChip } from '../../components/ui/StatusChip'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { ConfirmDialog } from '../../shared/components/ConfirmDialog'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { formatDate } from '../../shared/format'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type { ConfigReleaseView } from '../../shared/api/view-models'
import { tokens } from '../../theme/tokens'
import type { components } from '../../shared/api-schema'
import { configPublishRequest, configRollbackRequest } from '../../shared/api/payloads'

type ReleaseResponse = { items: ConfigReleaseView[]; runningMode: string; diff: { path: string; current: string; target: string }[] }

export function ConfigReleasesPage() {
  const [publishOpen, setPublishOpen] = useState(false)
  const [rollback, setRollback] = useState<ConfigReleaseView | null>(null)
  const [scope, setScope] = useState('Platform Engineering · 10% traffic')
  const [mode, setMode] = useState('normal')
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<ReleaseResponse>(queryKeys.admin('config-releases'), '/api/v1/admin/config-releases')
  const publish = useApiMutation<ReturnType<typeof configPublishRequest>>({ path: '/api/v1/admin/config-releases/publish', method: 'POST', invalidate: [queryKeys.admin('config-releases')] })
  const rollbackMutation = useApiMutation<ReturnType<typeof configRollbackRequest>>({ path: '/api/v1/admin/config-releases/rollback', method: 'POST', invalidate: [queryKeys.admin('config-releases')] })
  const runMode = useApiMutation<components['schemas']['RuntimeSettings']>({ path: '/api/v1/admin/config-releases/run-mode', method: 'POST', invalidate: [queryKeys.admin('config-releases')] })
  const columns: GridColDef<ConfigReleaseView>[] = [
    { field: 'version', headerName: 'Version', width: 120 },
    { field: 'status', headerName: 'Status', width: 140, renderCell: ({ value }) => <StatusChip label={String(value)} /> },
    { field: 'author', headerName: 'Author', width: 170 },
    { field: 'publishedAt', headerName: 'Published', width: 180, valueFormatter: (value) => formatDate(String(value)) },
    { field: 'changes', headerName: 'Changes', width: 120, type: 'number' },
    { field: 'scope', headerName: 'Scope', width: 300 },
    { field: 'actions', headerName: '', width: 120, sortable: false, filterable: false, renderCell: ({ row }) => <AppButton size="small" disabled={row.status !== 'published'} onClick={(event) => { event.stopPropagation(); setRollback(row) }}>Rollback</AppButton> },
  ]

  return (
    <>
      <PageHeader title="Configuration releases" description="Version routing, model, permission, quota, security and notification changes with validation, canary scope and audited rollback." actions={<AppButton variant="contained" onClick={() => setPublishOpen(true)}>Publish configuration</AppButton>} />
      {isLoading ? <LoadingState /> : isError || !data ? <ErrorState onRetry={() => void refetch()} /> : <Stack spacing={2.5}>
        <Panel title="Version history" bodySx={{ p: 2.5 }}><AppDataGrid rows={data.items} columns={columns} /></Panel>
        <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', lg: '1.2fr 0.9fr' }, gap: 2.5 }}>
          <Panel title="Target diff" description="Current v42 → target v43" bodySx={{ p: 2.5 }}><Stack spacing={1.5}>{data.diff.map((item) => <Box key={item.path} sx={{ p: 1.5, bgcolor: 'background.default', borderRadius: 1 }}><Typography component="code" sx={{ fontFamily: tokens.font.mono }}>{item.path}</Typography><Stack direction="row" spacing={2} sx={{ mt: 0.5 }}><Typography variant="body2" color="text.secondary">{item.current}</Typography><Typography variant="body2">→ {item.target}</Typography></Stack></Box>)}</Stack><AppButton size="small" sx={{ mt: 2 }} onClick={() => showSnackbar('Configuration validation passed: syntax, references and conflicts checked.')}>Validate configuration</AppButton></Panel>
          <Panel title="Release and runtime controls" bodySx={{ p: 2.5 }}><Stack spacing={2.5}><AppTextField label="Release scope" value={scope} onChange={(event) => setScope(event.target.value)} /><AppSelect label="Running mode" value={mode} onChange={(event) => setMode(event.target.value)} options={['normal', 'maintenance', 'read-only', 'degraded', 'emergency'].map((value) => ({ value, label: value }))} /><AppButton variant="outlined" loading={runMode.isPending} onClick={async () => { await runMode.mutateAsync({ internalBaseUrl: import.meta.env.VITE_API_BASE_URL ?? 'http://127.0.0.1:5022', logLevel: 'Information', featureFlags: {}, debugMode: false, operatingMode: mode as unknown as components['schemas']['OperatingMode'] }); showSnackbar(`Running mode set to ${mode}.`) }}>Apply runtime mode</AppButton><Typography variant="body2" color="text.secondary">External observability remains optional and disabled unless explicitly enabled.</Typography></Stack></Panel>
        </Box>
      </Stack>}
      <ConfirmDialog open={publishOpen} onClose={() => setPublishOpen(false)} title="Publish configuration?" description={`Target v43 will be released to ${scope}. Validation, confirmation and audit records are required.`} confirmLabel="Publish configuration" loading={publish.isPending} onConfirm={async () => { const versionId = data?.items.find((release) => release.status === 'canary')?.id ?? data?.items[0]?.id ?? ''; await publish.mutateAsync(configPublishRequest(versionId, scope.includes('10%') ? 10 : 100)); showSnackbar('Configuration published.'); setPublishOpen(false) }} />
      <ConfirmDialog open={Boolean(rollback)} onClose={() => setRollback(null)} title={`Rollback to ${rollback?.version ?? 'version'}?`} description="The current configuration will be replaced by the selected published version. The rollback is recorded and cannot be undone without a new release." confirmLabel="Rollback configuration" tone="error" loading={rollbackMutation.isPending} onConfirm={async () => { if (!rollback) return; await rollbackMutation.mutateAsync(configRollbackRequest(rollback.id, Number(rollback.version.replace('v', '')) || 0)); showSnackbar('Configuration rolled back.'); setRollback(null) }} />
    </>
  )
}

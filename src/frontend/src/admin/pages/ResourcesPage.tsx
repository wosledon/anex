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
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppDataGrid, type GridColDef } from '../../components/ui/AppDataGrid'
import { AppButton } from '../../components/ui/AppButton'
import { AppTextField } from '../../components/ui/AppTextField'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppSwitch } from '../../components/ui/AppSwitch'
import { AppDialog } from '../../components/ui/AppDialog'
import { StatusChip } from '../../components/ui/StatusChip'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { FilterBar } from '../../shared/components/FilterBar'
import { DetailDrawer } from '../../shared/components/DetailDrawer'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { downloadCsv, number, percent } from '../../shared/format'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type { QueryPage, ResourceView } from '../../shared/api/view-models'
import type { components } from '../../shared/api-schema'
import { resourceRequest } from '../../shared/api/payloads'

const titles = {
  prompt: 'Prompt library',
  skill: 'SKILL registry',
  tool: 'Tool registry',
  mcp: 'MCP registry',
  agent: 'Agent routing & budgets',
}
const descriptions = {
  prompt: 'Versioned prompt templates, system-prompt precedence, variable validation and publication state.',
  skill: 'Registered SKILL metadata, dependencies, versions, ownership and access policy.',
  tool: 'Registered functions, APIs and executable tools with parameter schemas and call quotas.',
  mcp: 'MCP server endpoints, tool inventories, authorization boundaries and audit scope.',
  agent: 'Bind agents to models, prompts, SKILLs, tools and MCP servers with token, cost and round budgets.',
}

export function ResourcesPage({ kind }: { kind: ResourceView['kind'] }) {
  const { t } = useI18n()

  const [search, setSearch] = useState('')
  const [status, setStatus] = useState('')
  const [selected, setSelected] = useState<ResourceView | null>(null)
  const [open, setOpen] = useState(false)
  const [compression, setCompression] = useState(true)
  const [resourceName, setResourceName] = useState('')
  const [resourceOwner, setResourceOwner] = useState('')
  const [resourceVersion, setResourceVersion] = useState('v1.0')
  const [resourceDescription, setResourceDescription] = useState('')
  const [resourceStatus, setResourceStatus] = useState('draft')
  const [defaultAgentModel, setDefaultAgentModel] = useState('aurora-4.1')
  const [maxAgentTokens, setMaxAgentTokens] = useState(120000)
  const [maxAgentMinutes, setMaxAgentMinutes] = useState(20)
  const { showSnackbar } = useSnackbar()
  const resourceType = kind === 'mcp' ? 'McpServer' : kind[0].toUpperCase() + kind.slice(1)
  const { data, isLoading, isError, refetch } = useApiQuery<QueryPage<ResourceView>>(
    queryKeys.admin(`resources-${kind}`),
    `/api/v1/admin/resources?type=${resourceType}`,
  )
  const publish = useApiMutation<components['schemas']['PublishResourceRequest']>({
    path: (body) => `/api/v1/admin/resources/${(body as { id?: string }).id}/publish`,
    method: 'POST',
    invalidate: [queryKeys.admin(`resources-${kind}`)],
  })
  const update = useApiMutation<components['schemas']['UpdateResourceRequest']>({
    path: (body) => `/api/v1/admin/resources/${(body as { id?: string }).id}`,
    method: 'PUT',
    invalidate: [queryKeys.admin(`resources-${kind}`)],
  })
  const create = useApiMutation<ReturnType<typeof resourceRequest>>({
    path: '/api/v1/admin/resources',
    method: 'POST',
    invalidate: [queryKeys.admin(`resources-${kind}`)],
  })
  const rows =
    data?.items.filter(
      (item) =>
        item.kind === kind &&
        (!status || item.status === status) &&
        (!search ||
          `${item.name} ${item.owner} ${t(String(item.description))}`.toLowerCase().includes(search.toLowerCase())),
    ) ?? []
  const columns: GridColDef<ResourceView>[] = [
    {
      field: 'name',
      headerName: t('Resource'),
      width: 240,
      renderCell: ({ row }) => (
        <Stack>
          <Typography variant="body2">{row.name}</Typography>
          <Typography variant="caption" color="text.secondary">
            {row.id}
          </Typography>
        </Stack>
      ),
    },
    { field: 'version', headerName: t('Version'), width: 100 },
    { field: 'owner', headerName: t('Owner'), width: 180 },
    { field: 'organization', headerName: t('Organization'), width: 190 },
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
      headerName: t('Publication'),
      width: 130,
      renderCell: ({ value }) => <StatusChip label={t(String(value))} />,
    },
    {
      field: 'actions',
      headerName: '',
      width: 150,
      sortable: false,
      filterable: false,
      renderCell: ({ row }) => (
        <AppButton
          size="small"
          onClick={(event) => {
            event.stopPropagation()
            void (
              row.status === 'published'
                ? update.mutateAsync({
                    id: row.id,
                    name: row.name,
                    status: 'archived' as unknown as components['schemas']['ResourcePublicationStatus'],
                    description: row.description,
                  } as components['schemas']['UpdateResourceRequest'] & { id: string })
                : publish.mutateAsync({
                    id: row.id,
                    version: row.version,
                    confirmationToken: 'console-confirmed',
                  } as components['schemas']['PublishResourceRequest'] & { id: string })
            ).then(() => showSnackbar(t(row.status === 'published' ? 'Resource disabled.' : 'Resource published.')))
          }}
        >
          {row.status === 'published' ? t('Disable') : t('Publish')}
        </AppButton>
      ),
    },
  ]

  return (
    <>
      <PageHeader
        title={titles[kind]}
        description={descriptions[kind]}
        actions={
          <>
            <AppButton
              variant="outlined"
              onClick={() => {
                downloadCsv(`anex-${kind}-registry.csv`, rows)
                showSnackbar(t('Resource registry exported.'))
              }}
            >
              {t('Export registry')}
            </AppButton>
            <AppButton variant="contained" onClick={() => setOpen(true)}>
              {t('Register resource')}
            </AppButton>
          </>
        }
      />
      {kind === 'agent' ? (
        <Panel
          title={t('Routing and context policy')}
          description={t(
            'Agent profiles resolve a model and tool chain; budgets and compression apply before execution.',
          )}
          sx={{ mb: 2.5 }}
        >
          <Stack direction={{ xs: 'column', md: 'row' }} spacing={3} alignItems={{ md: 'center' }}>
            <AppSelect
              label={t('Default model')}
              value={defaultAgentModel}
              onChange={(event) => setDefaultAgentModel(event.target.value)}
              options={[
                { value: 'aurora-4.1', label: t('Aurora 4.1') },
                { value: 'atlas-code-70b', label: t('Atlas Code 70B') },
              ]}
              sx={{ minWidth: 220 }}
            />
            <AppTextField
              label={t('Maximum total tokens')}
              type="number"
              value={maxAgentTokens}
              onChange={(event) => setMaxAgentTokens(Number(event.target.value))}
              sx={{ minWidth: 180 }}
            />
            <AppTextField
              label={t('Maximum execution minutes')}
              type="number"
              value={maxAgentMinutes}
              onChange={(event) => setMaxAgentMinutes(Number(event.target.value))}
              sx={{ minWidth: 180 }}
            />
            <AppSwitch checked={compression} onChange={setCompression} label={t('Context compression')} />
          </Stack>
          <Typography variant="caption" color="text.secondary">
            {t('These defaults are applied when a new agent resource is registered.')}
          </Typography>
        </Panel>
      ) : null}
      <Panel
        title={t('{kind} in scope', {
          kind: kind === 'mcp' ? t('MCP servers') : `${t(kind[0].toUpperCase() + kind.slice(1))}s`,
        })}
        bodySx={{ p: 2.5 }}
      >
        <FilterBar
          search={search}
          onSearchChange={setSearch}
          searchLabel={t('Resource, owner or description')}
          filters={[
            {
              name: 'status',
              label: t('Publication'),
              value: status,
              onChange: setStatus,
              options: [
                { value: 'published', label: t('Published') },
                { value: 'draft', label: t('Draft') },
                { value: 'disabled', label: t('Disabled') },
              ],
            },
          ]}
        />
        {isLoading ? (
          <LoadingState />
        ) : isError || !data ? (
          <ErrorState onRetry={() => void refetch()} />
        ) : (
          <AppDataGrid rows={rows} columns={columns} onRowClick={({ row }) => setSelected(row)} sx={{ mt: 2 }} />
        )}
      </Panel>
      <DetailDrawer
        open={Boolean(selected)}
        onClose={() => setSelected(null)}
        title={selected?.name ?? t('Resource')}
        subtitle={`${selected?.id} · ${selected?.version}`}
      >
        {selected ? (
          <Stack spacing={2}>
            <StatusChip label={t(String(selected.status))} />
            <Typography variant="body2">{t(String(selected.description))}</Typography>
            <Typography variant="body2">
              {t('Owner:')}
              {selected.owner}
            </Typography>
            <Typography variant="body2">
              {t('Organization:')}
              {selected.organization}
            </Typography>
            <Typography variant="body2">
              {t('Calls today:')}
              {number(selected.callsToday)}
              {t('· Success:')}
              {percent(selected.successRate)}
            </Typography>
            {selected.kind === 'tool' || selected.kind === 'mcp' ? (
              <Typography variant="body2" color="text.secondary">
                {t('Parameters are stored as schema summaries or hashes. Secrets are never returned.')}
              </Typography>
            ) : null}
          </Stack>
        ) : null}
      </DetailDrawer>
      <AppDialog
        open={open}
        onClose={() => setOpen(false)}
        title={t('Register {kind}', { kind: t(kind) })}
        size="lg"
        actions={
          <>
            <AppButton color="inherit" onClick={() => setOpen(false)}>
              {t('Cancel')}
            </AppButton>
            <AppButton
              variant="contained"
              loading={create.isPending}
              onClick={async () => {
                await create.mutateAsync(
                  resourceRequest({
                    name: resourceName,
                    id: '',
                    owner: resourceOwner,
                    version: resourceVersion,
                    description: resourceDescription,
                    kind,
                    status: resourceStatus,
                    configuration:
                      kind === 'agent'
                        ? {
                            defaultModel: defaultAgentModel,
                            maximumTotalTokens: String(maxAgentTokens),
                            maximumExecutionMinutes: String(maxAgentMinutes),
                            contextCompression: String(compression),
                          }
                        : undefined,
                  }),
                )
                showSnackbar(t('{kind} registered as {status}.', { kind: t(kind), status: t(resourceStatus) }))
                setOpen(false)
                setResourceName('')
                setResourceDescription('')
              }}
            >
              {t('Save resource')}
            </AppButton>
          </>
        }
      >
        <Stack spacing={2.5} sx={{ pt: 1 }}>
          <AppTextField
            label={t('Resource name')}
            value={resourceName}
            onChange={(event) => setResourceName(event.target.value)}
            autoFocus
          />
          <Typography variant="caption" color="text.secondary">
            {t('The resource ID is generated by Anex after registration.')}
          </Typography>
          <AppTextField
            label={t('Owner organization')}
            value={resourceOwner}
            onChange={(event) => setResourceOwner(event.target.value)}
          />
          <AppTextField
            label={t('Version')}
            value={resourceVersion}
            onChange={(event) => setResourceVersion(event.target.value)}
          />
          <AppSelect
            label={t('Publication state')}
            value={resourceStatus}
            onChange={(event) => setResourceStatus(event.target.value)}
            options={[
              { value: 'draft', label: t('Draft') },
              { value: 'published', label: t('Published') },
              { value: 'disabled', label: t('Disabled') },
            ]}
          />
          <AppTextField
            label={t('Description')}
            value={resourceDescription}
            onChange={(event) => setResourceDescription(event.target.value)}
            multiline
            minRows={3}
          />
        </Stack>
      </AppDialog>
    </>
  )
}

export function PromptsPage() {
  return <ResourcesPage kind="prompt" />
}
export function SkillsPage() {
  return <ResourcesPage kind="skill" />
}
export function ToolsPage() {
  return <ResourcesPage kind="tool" />
}
export function McpPage() {
  return <ResourcesPage kind="mcp" />
}
export function AgentsPage() {
  return <ResourcesPage kind="agent" />
}

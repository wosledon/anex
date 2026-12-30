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
// Modified to space detail values (2026-12-30).
import { useI18n } from '../../shared/i18n'

import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import Box from '@mui/material/Box'
import { PageHeader } from '../../components/ui/PageHeader'
import { Panel } from '../../shared/components/Panel'
import { DetailField } from '../../shared/components/DetailField'
import { AppButton } from '../../components/ui/AppButton'
import { StatusChip } from '../../components/ui/StatusChip'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { formatDate } from '../../shared/format'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type { EmployeeOverviewView } from '../../shared/api/view-models'
import type { components } from '../../shared/api-schema'
import { useAuth } from '../../shared/auth'

export function WorkspacePage() {
  const { t } = useI18n()

  const { data, isLoading, isError, refetch } = useApiQuery<EmployeeOverviewView['workspace']>(
    queryKeys.employee('workspace'),
    '/api/v1/me/workspace',
  )
  const { user } = useAuth()
  const heartbeat = useApiMutation<components['schemas']['ContextHeartbeatPayload']>({
    path: '/v1/context/heartbeat',
    method: 'POST',
    invalidate: [queryKeys.employee('workspace'), queryKeys.employee('overview')],
  })
  const { showSnackbar } = useSnackbar()

  if (isLoading) return <LoadingState label={t('Loading workspace context…')} />
  if (isError || !data) return <ErrorState onRetry={() => void refetch()} />

  return (
    <>
      <PageHeader
        title={t('Workspace context')}
        description={t(
          'Anex uses workspace context to understand current activity, not to assign permissions or costs. Organization membership remains authoritative.',
        )}
        actions={
          <AppButton
            variant="outlined"
            loading={heartbeat.isPending}
            onClick={async () => {
              await heartbeat.mutateAsync({
                workspace: {
                  workspace_id: 'ws_01K8XANEX142',
                  workspace_name: data.name,
                  project_code: data.projectCode,
                  project_name: data.name,
                  repo_remote_hash: null,
                  local_path_hash: null,
                  org_node_id: user?.organization ?? '',
                  client_type: 'web',
                  started_at: data.lastSeen || new Date().toISOString(),
                  last_seen_at: new Date().toISOString(),
                },
                active_agent: null,
                active_prompts: [],
                active_skills: [],
                active_tools: [],
                active_mcp_servers: [],
              })
              showSnackbar(t('Workspace heartbeat sent.'))
            }}
          >
            {t('Send heartbeat')}
          </AppButton>
        }
      />
      <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', lg: '1fr 1fr' }, gap: 2.5 }}>
        <Panel title={t('Current workspace')} bodySx={{ p: 2.5 }}>
          <Stack spacing={2}>
            <StatusChip label={data.status} />
            <Typography variant="h2">{data.name}</Typography>
            <DetailField label="Project code:">{data.projectCode}</DetailField>
            <DetailField label="Last seen:" color="text.secondary">
              {formatDate(data.lastSeen)}
            </DetailField>
            <Typography variant="body2" color="text.secondary">
              {t('Workspace paths are hashed locally and are not uploaded by default.')}
            </Typography>
          </Stack>
        </Panel>
        <Panel title={t('Reported context')} bodySx={{ p: 2.5 }}>
          <Stack spacing={2}>
            {[
              ['Workspace ID', 'ws_01K8XANEX142'],
              ['Project / repository', data.name],
              ['Organization', 'Platform Engineering'],
              ['Local path', data.reportedPath ? 'Reported after confirmation' : 'Not reported'],
              ['Repository remote', 'Stored as hash only'],
              ['Heartbeat interval', '30 seconds'],
              ['Active agent', 'Code CLI'],
              ['Registered resources', 'Code review assistant · v1.8'],
            ].map(([label, value]) => (
              <Stack key={label} direction="row" justifyContent="space-between" spacing={2}>
                <Typography variant="body2" color="text.secondary">
                  {label}
                </Typography>
                <Typography variant="body2" sx={{ textAlign: 'right' }}>
                  {value}
                </Typography>
              </Stack>
            ))}
          </Stack>
        </Panel>
      </Box>
      <Panel
        title={t('Privacy boundary')}
        description={t(
          'If a tool does not support workspace reporting, Anex records model calls but cannot infer prompts, SKILLs, tool approvals or MCP state.',
        )}
        sx={{ mt: 2.5 }}
        bodySx={{ p: 2.5 }}
      >
        <Typography variant="body2" color="text.secondary">
          {t(
            'Anex records metadata and hashes by default. Unregistered prompt and SKILL content is not uploaded. Tool and MCP parameters are stored only as schema summaries or hashes.',
          )}
        </Typography>
      </Panel>
    </>
  )
}

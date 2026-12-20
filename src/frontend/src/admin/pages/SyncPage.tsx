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
import { useI18n } from '../../shared/i18n'

import { useState } from 'react'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import Box from '@mui/material/Box'
import { PageHeader } from '../../components/ui/PageHeader'
import { Panel } from '../../shared/components/Panel'
import { AppButton } from '../../components/ui/AppButton'
import { AppSelect } from '../../components/ui/AppSelect'
import { StatusChip } from '../../components/ui/StatusChip'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { formatDate } from '../../shared/format'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type { OrganizationView, QueryPage } from '../../shared/api/view-models'
import type { components } from '../../shared/api-schema'

type SyncResponse = QueryPage<OrganizationView> & {
  syncHistory: {
    id: string
    startedAt: string
    trigger: string
    status: string
    added: number
    updated: number
    conflicts: number
  }[]
}

export function SyncPage() {
  const { t } = useI18n()

  const [conflictPolicy, setConflictPolicy] = useState('confirm')
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<SyncResponse>(
    queryKeys.admin('organizations', 'sync'),
    '/api/v1/admin/organizations/sync-jobs',
  )
  const sync = useApiMutation<components['schemas']['TriggerOrganizationSyncRequest']>({
    path: '/api/v1/admin/organizations/sync',
    method: 'POST',
    invalidate: [queryKeys.admin('organizations')],
  })

  return (
    <>
      <PageHeader
        title={t('Directory synchronization')}
        description={t(
          'HR and the organization API are authoritative. Manual conflicts are marked for confirmation unless a node override rule resolves them.',
        )}
        actions={
          <AppButton
            variant="contained"
            loading={sync.isPending}
            onClick={async () => {
              await sync.mutateAsync({ source: 'HrApi', fullSync: true })
              showSnackbar(t('Directory synchronization queued.'))
            }}
          >
            {t('Run synchronization')}
          </AppButton>
        }
      />
      <Box
        sx={{
          display: 'grid',
          gridTemplateColumns: { xs: '1fr', lg: 'minmax(280px, 0.8fr) minmax(0, 1.5fr)' },
          gap: 2.5,
        }}
      >
        <Panel title={t('Sync policy')} bodySx={{ p: 2.5 }}>
          <Stack spacing={2.5}>
            <AppSelect
              label={t('Conflict policy')}
              value={conflictPolicy}
              onChange={(event) => setConflictPolicy(event.target.value)}
              options={[
                { value: 'confirm', label: t('Mark conflicts for confirmation') },
                { value: 'node-override', label: t('Apply approved node override rules') },
                { value: 'hr-authoritative', label: t('HR always wins; audit manual changes') },
              ]}
            />
            <Box>
              <Typography variant="body2" fontWeight={600}>
                {t('Connection')}
              </Typography>
              <Typography variant="body2" color="text.secondary">
                {t('HR Directory API · workload identity + mTLS')}
              </Typography>
            </Box>
            <Box>
              <Typography variant="body2" fontWeight={600}>
                {t('Schedule')}
              </Typography>
              <Typography variant="body2" color="text.secondary">
                {t('Daily at 02:00 · automatic retry with exponential backoff')}
              </Typography>
            </Box>
            <Box>
              <Typography variant="body2" fontWeight={600}>
                {t('Scope')}
              </Typography>
              <Typography variant="body2" color="text.secondary">
                {t('All organization nodes, users, owners and inherited policy')}
              </Typography>
            </Box>
          </Stack>
        </Panel>
        <Panel
          title={t('Recent tasks')}
          description={t('Every run is idempotent and fully audited.')}
          bodySx={{ px: 0, py: 0 }}
        >
          {isLoading ? (
            <LoadingState />
          ) : isError || !data ? (
            <ErrorState onRetry={() => void refetch()} />
          ) : (
            <Stack divider={<Box sx={{ borderBottom: 1, borderColor: 'divider' }} />}>
              {data.syncHistory.map((task) => (
                <Stack
                  key={task.id}
                  direction={{ xs: 'column', sm: 'row' }}
                  spacing={1.5}
                  justifyContent="space-between"
                  alignItems={{ sm: 'center' }}
                  sx={{ px: 2.5, py: 2 }}
                >
                  <Box>
                    <Typography variant="body2" fontWeight={600}>
                      {t('{trigger} run', { trigger: t(String(task.trigger)) })}
                    </Typography>
                    <Typography variant="caption" color="text.secondary">
                      {formatDate(task.startedAt)}
                    </Typography>
                  </Box>
                  <Stack direction="row" spacing={2}>
                    <Typography variant="body2">
                      +{task.added}
                      {t('added ·')}
                      {task.updated}
                      {t('updated ·')}
                      {t('{count} conflicts', { count: task.conflicts })}
                    </Typography>
                    <StatusChip label={task.status} />
                  </Stack>
                </Stack>
              ))}
            </Stack>
          )}
        </Panel>
      </Box>
    </>
  )
}

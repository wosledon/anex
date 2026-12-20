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
import { AppSelect } from '../../components/ui/AppSelect'
import { AppButton } from '../../components/ui/AppButton'
import { StatusChip } from '../../components/ui/StatusChip'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { ConfirmDialog } from '../../shared/components/ConfirmDialog'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type { OrganizationView, UserView, QueryPage } from '../../shared/api/view-models'
import type { components } from '../../shared/api-schema'

export function MigrationPage() {
  const { t } = useI18n()

  const [user, setUser] = useState('u-1')
  const [target, setTarget] = useState('org-research')
  const [open, setOpen] = useState(false)
  const [previewId, setPreviewId] = useState('')
  const { showSnackbar } = useSnackbar()
  const users = useApiQuery<QueryPage<UserView>>(queryKeys.admin('users'), '/api/v1/admin/users')
  const organizations = useApiQuery<QueryPage<OrganizationView>>(
    queryKeys.admin('organizations'),
    '/api/v1/admin/organizations',
  )
  const preview = useApiMutation<components['schemas']['OrganizationMigrationPreviewRequest'], { previewId: string }>({
    path: '/api/v1/admin/organizations/migration/preview',
    method: 'POST',
  })
  const migration = useApiMutation<components['schemas']['ExecuteOrganizationMigrationRequest']>({
    path: '/api/v1/admin/organizations/migration/execute',
    method: 'POST',
    invalidate: [queryKeys.admin('users'), queryKeys.admin('organizations')],
  })
  const selectedUser = users.data?.items.find((item) => item.id === user)
  const targetOrganization = organizations.data?.items.find((item) => item.id === target)

  return (
    <>
      <PageHeader
        title={t('Organization migration')}
        description={t(
          'Preview the impact of moving a user or node before executing. Personal routes follow the employee; company resource ownership follows the organization.',
        )}
      />
      <Box
        sx={{
          display: 'grid',
          gridTemplateColumns: { xs: '1fr', lg: 'minmax(300px, 0.8fr) minmax(0, 1.4fr)' },
          gap: 2.5,
        }}
      >
        <Panel title={t('Migration target')} bodySx={{ p: 2.5 }}>
          <Stack spacing={2.5}>
            <AppSelect
              label={t('User')}
              value={user}
              onChange={(event) => setUser(event.target.value)}
              options={
                users.data?.items.map((item) => ({ value: item.id, label: `${item.name} · ${item.organization}` })) ??
                []
              }
            />
            <AppSelect
              label={t('Destination organization')}
              value={target}
              onChange={(event) => setTarget(event.target.value)}
              options={organizations.data?.items.map((item) => ({ value: item.id, label: item.name })) ?? []}
            />
            <AppButton
              variant="contained"
              loading={preview.isPending}
              onClick={async () => {
                const result = await preview.mutateAsync({
                  organizationNodeId: target,
                  targetParentId: null,
                  employeeIds: [user],
                })
                setPreviewId(result.previewId)
                setOpen(true)
              }}
            >
              {t('Review migration')}
            </AppButton>
          </Stack>
        </Panel>
        <Panel
          title={t('Impact preview')}
          description={`${selectedUser?.name ?? t('User')} → ${targetOrganization?.name ?? t('Destination')}`}
        >
          <Stack spacing={2}>
            {[
              [
                'Organization membership',
                `Move ${selectedUser?.name} from ${selectedUser?.organization} to ${targetOrganization?.name}.`,
                'Will change',
              ],
              [
                'Personal routes',
                '2 active personal routes remain owned by the employee and follow the move.',
                'Preserved',
              ],
              [
                'Personal supplier credentials',
                '1 configured credential remains encrypted and scoped to the employee.',
                'Preserved',
              ],
              [
                'Company resource access',
                'Model, tool and prompt access is recalculated from destination inheritance.',
                'Will recalculate',
              ],
              [
                'Quota and budget',
                'Usage and cost attribution move to the destination organization at execution time.',
                'Will change',
              ],
              ['Sessions', 'Existing short-lived sessions are revoked; the user signs in again.', 'Will revoke'],
            ].map(([label, detail, status]) => (
              <Stack
                key={label}
                direction="row"
                justifyContent="space-between"
                spacing={2}
                sx={{ pb: 1.5, borderBottom: 1, borderColor: 'divider' }}
              >
                <Box>
                  <Typography variant="body2" fontWeight={600}>
                    {label}
                  </Typography>
                  <Typography variant="body2" color="text.secondary">
                    {detail}
                  </Typography>
                </Box>
                <StatusChip label={status} tone={status === 'Preserved' ? 'success' : 'warning'} variant="outlined" />
              </Stack>
            ))}
          </Stack>
        </Panel>
      </Box>
      <ConfirmDialog
        open={open}
        onClose={() => setOpen(false)}
        title={t('Execute migration?')}
        description={t(
          'This changes organization membership, revokes active sessions and recalculates access and cost attribution for {name}.',
          { name: selectedUser?.name ?? '' },
        )}
        confirmLabel={t('Execute migration')}
        loading={migration.isPending}
        onConfirm={async () => {
          await migration.mutateAsync({ previewId, confirmationToken: 'console-confirmed' })
          showSnackbar(t('Migration completed and audited.'))
          setOpen(false)
        }}
      />
    </>
  )
}

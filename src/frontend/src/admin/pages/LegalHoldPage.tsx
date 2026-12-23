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
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { PageHeader } from '../../components/ui/PageHeader'
import { Panel } from '../../shared/components/Panel'
import { AppTextField } from '../../components/ui/AppTextField'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppButton } from '../../components/ui/AppButton'
import { AppDialog } from '../../components/ui/AppDialog'
import { StatusChip } from '../../components/ui/StatusChip'
import { EmptyState } from '../../components/ui/StatePanels'
import { useApiMutation } from '../../shared/api/hooks'
import { legalHoldRequest, releaseLegalHoldRequest } from '../../shared/api/payloads'
import { useSnackbar } from '../../components/ui/SnackbarProvider'

type Hold = { id: string; name: string; scope: string; status: string; placedAt: string; owner: string }
type LegalHoldResponse = {
  id: string
  resourceType: string
  resourceId: string
  reason: string
  createdBy: string
  createdAt: string
  active: boolean
}

export function LegalHoldPage() {
  const { t } = useI18n()

  const [open, setOpen] = useState(false)
  const [holds, setHolds] = useState<Hold[]>([])
  const [name, setName] = useState('')
  const [scope, setScope] = useState('audit')
  const [resourceId, setResourceId] = useState('')
  const { showSnackbar } = useSnackbar()
  const create = useApiMutation<ReturnType<typeof legalHoldRequest>, LegalHoldResponse>({
    path: '/api/v1/admin/security/legal-holds',
    method: 'POST',
  })
  const release = useApiMutation<ReturnType<typeof releaseLegalHoldRequest>>({
    path: '/api/v1/admin/security/legal-holds/release',
    method: 'POST',
  })

  return (
    <>
      <PageHeader
        title={t('Legal hold')}
        description={t(
          'Suspend automatic deletion for selected logs or audit records. Every hold and release is audited.',
        )}
        actions={
          <AppButton variant="contained" onClick={() => setOpen(true)}>
            {t('Create legal hold')}
          </AppButton>
        }
      />
      <Panel
        title={t('Active holds')}
        description={t(
          'Legal hold takes precedence over ordinary retention and zero-data-retention cleanup for preserved metadata.',
        )}
      >
        {holds.length === 0 ? (
          <EmptyState
            title={t('No active legal holds')}
            detail={t('Create a hold to preserve a specific audit or security record.')}
          />
        ) : (
          <Stack divider={<Box sx={{ borderBottom: 1, borderColor: 'divider' }} />}>
            {holds.map((hold) => (
              <Stack
                key={hold.id}
                direction={{ xs: 'column', md: 'row' }}
                spacing={1.5}
                justifyContent="space-between"
                alignItems={{ md: 'center' }}
                sx={{ py: 2 }}
              >
                <Box>
                  <Typography variant="body2" fontWeight={600}>
                    {hold.name}
                  </Typography>
                  <Typography variant="caption" color="text.secondary">
                    {t(String(hold.scope))}
                    {t('· placed')}
                    {hold.placedAt.slice(0, 10)}
                    {t('· owner')}
                    {hold.owner}
                  </Typography>
                </Box>
                <Stack direction="row" spacing={2}>
                  <StatusChip label={t(String(hold.status))} />
                  <AppButton
                    size="small"
                    color="error"
                    onClick={async () => {
                      await release.mutateAsync(releaseLegalHoldRequest(hold.id))
                      setHolds((current) => current.filter((item) => item.id !== hold.id))
                      showSnackbar(t('Legal hold released.'))
                    }}
                  >
                    {t('Release')}
                  </AppButton>
                </Stack>
              </Stack>
            ))}
          </Stack>
        )}
      </Panel>
      <AppDialog
        open={open}
        onClose={() => setOpen(false)}
        title={t('Create legal hold')}
        size="md"
        actions={
          <>
            <AppButton color="inherit" onClick={() => setOpen(false)}>
              {t('Cancel')}
            </AppButton>
            <AppButton
              variant="contained"
              loading={create.isPending}
              onClick={async () => {
                const response = await create.mutateAsync(legalHoldRequest(scope, resourceId, name))
                setHolds((current) => [
                  ...current,
                  {
                    id: response.id,
                    name: response.reason,
                    scope: response.resourceType,
                    status: response.active ? 'active' : 'released',
                    placedAt: response.createdAt,
                    owner: response.createdBy,
                  },
                ])
                showSnackbar(t('Legal hold created.'))
                setName('')
                setResourceId('')
                setOpen(false)
              }}
            >
              {t('Create hold')}
            </AppButton>
          </>
        }
      >
        <Stack spacing={2.5} sx={{ pt: 1 }}>
          <AppTextField
            label={t('Hold reason')}
            value={name}
            onChange={(event) => setName(event.target.value)}
            autoFocus
          />
          <AppSelect
            label={t('Record scope')}
            value={scope}
            onChange={(event) => setScope(event.target.value)}
            options={['audit', 'security', 'configuration', 'trace'].map((value) => ({ value, label: t(value) }))}
          />
          <AppTextField
            label={t('Resource ID')}
            value={resourceId}
            onChange={(event) => setResourceId(event.target.value)}
          />
        </Stack>
      </AppDialog>
    </>
  )
}

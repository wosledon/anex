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

import { useMemo, useState, type ReactNode } from 'react'
import { Link } from 'react-router-dom'
import { useForm, Controller } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import List from '@mui/material/List'
import ListItemButton from '@mui/material/ListItemButton'
import ListItemText from '@mui/material/ListItemText'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppButton } from '../../components/ui/AppButton'
import { AppTextField } from '../../components/ui/AppTextField'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppDialog } from '../../components/ui/AppDialog'
import { StatusChip } from '../../components/ui/StatusChip'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { organizationSchema, type OrganizationFormValues } from '../../shared/forms/schemas'
import { organizationRequest } from '../../shared/api/payloads'
import { currency, formatDate, number, percent } from '../../shared/format'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type { OrganizationView, QueryPage } from '../../shared/api/view-models'

type OrganizationResponse = QueryPage<OrganizationView> & {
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

export function OrganizationsPage() {
  const { t } = useI18n()

  const [selectedId, setSelectedId] = useState('org-root')
  const [open, setOpen] = useState(false)
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<OrganizationResponse>(
    queryKeys.admin('organizations'),
    '/api/v1/admin/organizations',
  )
  const mutation = useApiMutation<ReturnType<typeof organizationRequest>>({
    path: '/api/v1/admin/organizations',
    method: 'POST',
    invalidate: [queryKeys.admin('organizations')],
  })
  const form = useForm<OrganizationFormValues>({
    resolver: zodResolver(organizationSchema),
    defaultValues: { name: '', parentId: 'org-root', owner: '' },
  })
  const selected = data?.items.find((organization) => organization.id === selectedId)
  const children = useMemo(
    () => data?.items.filter((organization) => organization.parentId === selectedId) ?? [],
    [data, selectedId],
  )

  const renderNode = (organization: OrganizationView, depth = 0): ReactNode => (
    <Box key={organization.id}>
      <ListItemButton
        selected={selectedId === organization.id}
        onClick={() => setSelectedId(organization.id)}
        sx={{ pl: 2 + depth * 2, borderRadius: 1 }}
      >
        <ListItemText
          primary={
            <Stack direction="row" spacing={1} alignItems="center">
              <Typography variant="body2">{organization.name}</Typography>
              <Typography variant="caption" color="text.secondary">
                {number(organization.members)}
              </Typography>
            </Stack>
          }
        />
      </ListItemButton>
      {data?.items.filter((item) => item.parentId === organization.id).map((child) => renderNode(child, depth + 1))}
    </Box>
  )

  return (
    <>
      <PageHeader
        title={t('Organizations & users')}
        description={t(
          'Organization nodes are the source of truth for permission inheritance, quota, budget and cost attribution.',
        )}
        actions={
          <>
            <AppButton component={Link} to="/admin/migration" variant="outlined">
              {t('Migration preview')}
            </AppButton>
            <AppButton component={Link} to="/admin/sync" variant="outlined">
              {t('Directory sync')}
            </AppButton>
            <AppButton variant="contained" onClick={() => setOpen(true)}>
              {t('Add node')}
            </AppButton>
          </>
        }
      />
      {isLoading ? (
        <LoadingState />
      ) : isError || !data ? (
        <ErrorState onRetry={() => void refetch()} />
      ) : (
        <Box
          sx={{
            display: 'grid',
            gridTemplateColumns: { xs: '1fr', lg: 'minmax(300px, 0.9fr) minmax(0, 1.6fr)' },
            gap: 2.5,
          }}
        >
          <Panel title={t('Organization tree')} description={t('Select a node to inspect inherited scope and usage.')}>
            <List
              component="div"
              disablePadding
              aria-label={t('Organization tree')}
              sx={{ maxHeight: 650, overflow: 'auto' }}
            >
              {data.items
                .filter((organization) => !organization.parentId)
                .map((organization) => renderNode(organization))}
            </List>
          </Panel>
          <Stack spacing={2.5}>
            <Panel
              title={selected?.name ?? t('Organization details')}
              description={
                selected
                  ? t('{members} direct members · {children} child nodes', {
                      members: number(selected.members),
                      children: children.length,
                    })
                  : undefined
              }
              actions={<StatusChip label={selected?.status ?? 'active'} />}
            >
              {selected ? (
                <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: 'repeat(2, 1fr)' }, gap: 2.5 }}>
                  {[
                    [t('Tokens today'), number(selected.tokensToday)],
                    [t('Estimated cost today'), currency.format(selected.costToday)],
                    [t('Monthly budget usage'), percent(selected.budgetUsage)],
                    [t('Available models'), t('{count} authorized', { count: 14 })],
                    [t('Policy inheritance'), t('Parent defaults with node overrides')],
                    [t('Resource scope'), t('{count} descendant nodes', { count: children.length })],
                  ].map(([label, value]) => (
                    <Box key={label} sx={{ borderLeft: 2, borderColor: 'primary.main', pl: 2 }}>
                      <Typography variant="caption" color="text.secondary">
                        {label}
                      </Typography>
                      <Typography variant="h4">{value}</Typography>
                    </Box>
                  ))}
                </Box>
              ) : null}
            </Panel>
            <Panel
              title={t('Recent directory sync')}
              description={t(
                'HR is authoritative. Conflicts are held for confirmation unless a node override rule resolves them.',
              )}
              bodySx={{ px: 0, py: 0 }}
            >
              <Stack divider={<Box sx={{ borderBottom: 1, borderColor: 'divider' }} />}>
                {data.syncHistory.map((sync) => (
                  <Stack
                    key={sync.id}
                    direction={{ xs: 'column', sm: 'row' }}
                    spacing={1}
                    justifyContent="space-between"
                    sx={{ px: 2.5, py: 1.5 }}
                  >
                    <Box>
                      <Typography variant="body2">
                        {t(String(sync.trigger))} · {formatDate(sync.startedAt)}
                      </Typography>
                      <Typography variant="caption" color="text.secondary">
                        +{sync.added}
                        {t('added ·')}
                        {sync.updated}
                        {t('updated ·')}
                        {t('{count} conflicts', { count: sync.conflicts })}
                      </Typography>
                    </Box>
                    <StatusChip label={sync.status} />
                  </Stack>
                ))}
              </Stack>
              <Box sx={{ p: 2.5 }}>
                <AppButton component={Link} to="/admin/sync" size="small">
                  {t('Manage synchronization')}
                </AppButton>
              </Box>
            </Panel>
          </Stack>
        </Box>
      )}
      <AppDialog
        open={open}
        onClose={() => setOpen(false)}
        title={t('Add organization node')}
        maxWidth="sm"
        actions={
          <>
            <AppButton color="inherit" onClick={() => setOpen(false)}>
              {t('Cancel')}
            </AppButton>
            <AppButton
              variant="contained"
              loading={mutation.isPending}
              onClick={form.handleSubmit(async (values) => {
                await mutation.mutateAsync(organizationRequest(values))
                showSnackbar(t('Organization node created.'))
                setOpen(false)
              })}
            >
              {t('Create node')}
            </AppButton>
          </>
        }
      >
        <Stack component="form" spacing={2.5} sx={{ pt: 1 }}>
          <Controller
            name="name"
            control={form.control}
            render={({ field, fieldState }) => (
              <AppTextField
                {...field}
                label={t('Organization name')}
                error={fieldState.invalid}
                helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
              />
            )}
          />
          <Controller
            name="parentId"
            control={form.control}
            render={({ field }) => (
              <AppSelect
                {...field}
                label={t('Parent node')}
                options={
                  data?.items.map((organization) => ({ value: organization.id, label: organization.name })) ?? []
                }
              />
            )}
          />
          <Controller
            name="owner"
            control={form.control}
            render={({ field, fieldState }) => (
              <AppTextField
                {...field}
                label={t('Owner')}
                error={fieldState.invalid}
                helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
              />
            )}
          />
        </Stack>
      </AppDialog>
    </>
  )
}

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
// Modified for organization and user CRUD (2026-12-23).
// Modified to protect unsaved organization edits and pending moves (2026-12-29).
// Modified to hide editors beneath discard confirmations (2026-12-29).
// Modified to align metric and member headings (2026-12-30).
import { useI18n } from '../../shared/i18n'

import { useMemo, useState, type ReactNode } from 'react'
import { Link } from 'react-router-dom'
import { useForm, Controller } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import IconButton from '@mui/material/IconButton'
import ListItemButton from '@mui/material/ListItemButton'
import ExpandMoreIcon from '@mui/icons-material/ExpandMore'
import ChevronRightIcon from '@mui/icons-material/ChevronRight'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppButton } from '../../components/ui/AppButton'
import { AppTextField } from '../../components/ui/AppTextField'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppSwitch } from '../../components/ui/AppSwitch'
import { AppDialog } from '../../components/ui/AppDialog'
import { StatusChip } from '../../components/ui/StatusChip'
import { EmptyState, ErrorState, LoadingState } from '../../components/ui/StatePanels'
import { ConfirmDialog } from '../../shared/components/ConfirmDialog'
import { Panel } from '../../shared/components/Panel'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { organizationSchema, type OrganizationFormValues } from '../../shared/forms/schemas'
import { useDiscardChanges } from '../../shared/forms/useDiscardChanges'
import {
  organizationMoveRequest,
  organizationRequest,
  organizationUpdateRequest,
} from '../../shared/api/payloads'
import { currency, formatDate, number, percent } from '../../shared/format'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type { OrganizationDetailView, OrganizationView, QueryPage, UserView } from '../../shared/api/view-models'
import type { components } from '../../shared/api-schema'

type Schema = components['schemas']
type OrganizationResponse = QueryPage<OrganizationView> & {
  syncHistory?: {
    id: string
    startedAt: string
    trigger: string
    status: string
    added: number
    updated: number
    conflicts: number
  }[]
}
type OrganizationDialog = { kind: 'create'; parentId?: string } | { kind: 'edit'; organization: OrganizationView }
type FlatOrganization = { organization: OrganizationView; depth: number }

function sortOrganizations(items: OrganizationView[]) {
  return [...items].sort((left, right) => left.sortOrder - right.sortOrder || left.name.localeCompare(right.name))
}

function collectDescendants(items: OrganizationView[], rootId: string) {
  const ids = new Set([rootId])
  let changed = true
  while (changed) {
    changed = false
    for (const item of items) {
      if (item.parentId && ids.has(item.parentId) && !ids.has(item.id)) {
        ids.add(item.id)
        changed = true
      }
    }
  }
  return ids
}

function flattenTree(items: OrganizationView[], excluded = new Set<string>()): FlatOrganization[] {
  const ids = new Set(items.map((item) => item.id))
  const childrenByParent = new Map<string, OrganizationView[]>()
  for (const item of items) {
    if (!item.parentId) continue
    const siblings = childrenByParent.get(item.parentId) ?? []
    siblings.push(item)
    childrenByParent.set(item.parentId, siblings)
  }
  const roots = sortOrganizations(items.filter((item) => !item.parentId || !ids.has(item.parentId)))
  const result: FlatOrganization[] = []
  const visit = (organization: OrganizationView, depth: number) => {
    if (excluded.has(organization.id)) return
    result.push({ organization, depth })
    for (const child of sortOrganizations(childrenByParent.get(organization.id) ?? [])) {
      visit(child, depth + 1)
    }
  }
  roots.forEach((root) => visit(root, 0))
  return result
}

export function OrganizationsPage() {
  const { t } = useI18n()
  const { showSnackbar } = useSnackbar()

  const [selectedId, setSelectedId] = useState<string | null>(null)
  const [treeSearch, setTreeSearch] = useState('')
  const [collapsed, setCollapsed] = useState<Set<string>>(new Set())
  const [dialog, setDialog] = useState<OrganizationDialog | null>(null)
  const [moveTarget, setMoveTarget] = useState<OrganizationView | null>(null)
  const [moveParentId, setMoveParentId] = useState('')
  const [moveSortOrder, setMoveSortOrder] = useState(0)
  const [deleteTarget, setDeleteTarget] = useState<OrganizationView | null>(null)

  const { data, isLoading, isError, refetch } = useApiQuery<OrganizationResponse>(
    queryKeys.admin('organizations'),
    '/api/v1/admin/organizations',
  )
  const usersQuery = useApiQuery<QueryPage<UserView>>(queryKeys.admin('users'), '/api/v1/admin/users')

  const createMutation = useApiMutation<Schema['CreateOrganizationNodeRequest'], OrganizationView>({
    path: '/api/v1/admin/organizations',
    method: 'POST',
    invalidate: [queryKeys.admin('organizations'), queryKeys.admin('users')],
  })
  const updateMutation = useApiMutation<Schema['UpdateOrganizationNodeRequest'] & { id: string }>({
    path: ({ id }) => `/api/v1/admin/organizations/${id}`,
    method: 'PUT',
    invalidate: [queryKeys.admin('organizations')],
  })
  const moveMutation = useApiMutation<Schema['MoveOrganizationNodeRequest'] & { id: string }>({
    path: ({ id }) => `/api/v1/admin/organizations/${id}/move`,
    method: 'POST',
    invalidate: [queryKeys.admin('organizations')],
  })
  const deleteMutation = useApiMutation<{ id: string }>({
    path: ({ id }) => `/api/v1/admin/organizations/${id}`,
    method: 'DELETE',
    invalidate: [queryKeys.admin('organizations'), queryKeys.admin('users')],
  })

  const organizationForm = useForm<OrganizationFormValues>({
    resolver: zodResolver(organizationSchema),
    defaultValues: {
      name: '',
      code: '',
      parentId: '',
      managerEmployeeId: '',
      sortOrder: 0,
      active: true,
    },
  })
  const saving = createMutation.isPending || updateMutation.isPending
  const closeGuard = useDiscardChanges(organizationForm.formState.isDirty, () => setDialog(null))

  const organizations = useMemo(() => data?.items ?? [], [data])
  const users = usersQuery.data?.items ?? []
  const selected =
    organizations.find((organization) => organization.id === selectedId) ??
    organizations.find((organization) => !organization.parentId) ??
    organizations[0]
  const childrenByParent = useMemo(() => {
    const map = new Map<string, OrganizationView[]>()
    for (const organization of organizations) {
      if (!organization.parentId) continue
      const siblings = map.get(organization.parentId) ?? []
      siblings.push(organization)
      map.set(organization.parentId, siblings)
    }
    for (const [key, siblings] of map) map.set(key, sortOrganizations(siblings))
    return map
  }, [organizations])
  const treeRoots = useMemo(() => {
    const ids = new Set(organizations.map((organization) => organization.id))
    return sortOrganizations(organizations.filter((organization) => !organization.parentId || !ids.has(organization.parentId)))
  }, [organizations])
  const matchingIds = useMemo(() => {
    const query = treeSearch.trim().toLowerCase()
    if (!query) return null
    const ids = new Set<string>()
    const byId = new Map(organizations.map((organization) => [organization.id, organization]))
    for (const organization of organizations) {
      if (!`${organization.name} ${organization.code ?? ''}`.toLowerCase().includes(query)) continue
      let current: OrganizationView | undefined = organization
      while (current && !ids.has(current.id)) {
        ids.add(current.id)
        current = current.parentId ? byId.get(current.parentId) : undefined
      }
    }
    return ids
  }, [organizations, treeSearch])
  const parentOptions = useMemo(() => flattenTree(organizations), [organizations])
  const moveOptions = useMemo(() => {
    if (!moveTarget) return []
    return flattenTree(organizations, collectDescendants(organizations, moveTarget.id))
  }, [moveTarget, organizations])

  const detailQuery = useApiQuery<OrganizationDetailView>(
    [...queryKeys.admin('organizations'), 'detail', selected?.id ?? 'none'],
    selected ? `/api/v1/admin/organizations/${selected.id}` : '/api/v1/admin/organizations',
    { enabled: Boolean(selected) },
  )
  const selectedDetail = detailQuery.data
  const selectedChildren = selected ? childrenByParent.get(selected.id) ?? [] : []
  const selectedMembers = selected ? users.filter((user) => user.organizationId === selected.id) : []
  const parentOrganization = selected?.parentId
    ? organizations.find((organization) => organization.id === selected.parentId)
    : undefined
  const manager = selected?.managerEmployeeId
    ? users.find((user) => user.id === selected.managerEmployeeId)
    : undefined
  const deleteBlockReason = selected
    ? !selected.parentId
      ? t('The root organization cannot be deleted.')
      : selectedChildren.length > 0
        ? t('Move or delete child organization nodes first.')
        : selectedMembers.length > 0
          ? t('Move or delete organization members first.')
          : null
    : null

  const toggleCollapsed = (id: string) => {
    setCollapsed((current) => {
      const next = new Set(current)
      if (next.has(id)) next.delete(id)
      else next.add(id)
      return next
    })
  }

  const openCreate = (parentId?: string) => {
    const fallbackParent = selected?.id ?? treeRoots[0]?.id ?? ''
    const nextParentId = parentId ?? fallbackParent
    const siblings = childrenByParent.get(nextParentId) ?? []
    const nextSortOrder = siblings.length ? Math.max(...siblings.map((item) => item.sortOrder)) + 10 : 0
    organizationForm.reset({
      name: '',
      code: '',
      parentId: nextParentId,
      managerEmployeeId: '',
      sortOrder: nextSortOrder,
      active: true,
    })
    setDialog({ kind: 'create', parentId: nextParentId })
  }

  const openEdit = (organization: OrganizationView) => {
    organizationForm.reset({
      name: organization.name,
      code: organization.code ?? '',
      parentId: organization.parentId ?? '',
      managerEmployeeId: organization.managerEmployeeId ?? '',
      sortOrder: organization.sortOrder,
      active: organization.status === 'active',
    })
    setDialog({ kind: 'edit', organization })
  }

  const closeMove = () => {
    setMoveTarget(null)
    setMoveParentId('')
    setMoveSortOrder(0)
  }
  const moveCloseGuard = useDiscardChanges(
    moveTarget !== null &&
      (moveParentId !== (moveTarget.parentId ?? '') || moveSortOrder !== moveTarget.sortOrder),
    closeMove,
  )

  const openMove = (organization: OrganizationView) => {
    setMoveTarget(organization)
    setMoveParentId(organization.parentId ?? '')
    setMoveSortOrder(organization.sortOrder)
  }

  const submitOrganization = async (values: OrganizationFormValues) => {
    if (!dialog) return
    if (dialog.kind === 'create' && !values.parentId) {
      organizationForm.setError('parentId', { message: 'Choose a parent node.' })
      return
    }
    try {
      if (dialog.kind === 'edit') {
        await updateMutation.mutateAsync({ id: dialog.organization.id, ...organizationUpdateRequest(values) })
        showSnackbar(t('Organization updated.'))
      } else {
        await createMutation.mutateAsync(organizationRequest(values))
        showSnackbar(t('Organization created.'))
      }
      setDialog(null)
    } catch (error) {
      showSnackbar(
        error instanceof Error ? error.message : t('The organization could not be saved. Please try again.'),
        'error',
      )
    }
  }

  const submitMove = async () => {
    if (!moveTarget) return
    if (!moveParentId) {
      showSnackbar(t('Choose a parent node.'), 'error')
      return
    }
    try {
      await moveMutation.mutateAsync({
        id: moveTarget.id,
        ...organizationMoveRequest({ parentId: moveParentId, sortOrder: moveSortOrder }),
      })
      showSnackbar(t('Organization moved.'))
      closeMove()
    } catch (error) {
      showSnackbar(error instanceof Error ? error.message : t('The organization could not be moved.'), 'error')
    }
  }

  const renderNode = (organization: OrganizationView, depth = 0): ReactNode => {
    if (matchingIds && !matchingIds.has(organization.id)) return null
    const children = (childrenByParent.get(organization.id) ?? []).filter(
      (child) => !matchingIds || matchingIds.has(child.id),
    )
    const hasChildren = children.length > 0
    const isCollapsed = collapsed.has(organization.id) && !matchingIds
    const isSelected = selected?.id === organization.id
    return (
      <Box key={organization.id} role="none">
        <Box
          sx={{
            display: 'flex',
            alignItems: 'center',
            pr: 0.5,
            borderRadius: 1,
            bgcolor: isSelected ? 'action.selected' : 'transparent',
            borderLeft: 2,
            borderColor: isSelected ? 'primary.main' : 'transparent',
          }}
        >
          {hasChildren ? (
            <IconButton
              size="small"
              aria-label={
                isCollapsed
                  ? t('Expand {name}', { name: organization.name })
                  : t('Collapse {name}', { name: organization.name })
              }
              aria-expanded={!isCollapsed}
              onClick={() => toggleCollapsed(organization.id)}
              sx={{ ml: 0.5, flexShrink: 0 }}
            >
              {isCollapsed ? <ChevronRightIcon fontSize="small" /> : <ExpandMoreIcon fontSize="small" />}
            </IconButton>
          ) : (
            <Box sx={{ width: 34, flexShrink: 0 }} aria-hidden="true" />
          )}
          <ListItemButton
            role="treeitem"
            aria-level={depth + 1}
            aria-selected={isSelected}
            selected={isSelected}
            onClick={() => setSelectedId(organization.id)}
            sx={{
              flex: 1,
              minWidth: 0,
              pl: 0.75,
              pr: 1,
              py: 0.75,
              borderRadius: 1,
              '&.Mui-selected, &.Mui-selected:hover': { bgcolor: 'transparent' },
            }}
          >
            <Box sx={{ minWidth: 0, flex: 1 }}>
              <Stack direction="row" spacing={1} alignItems="center" justifyContent="space-between">
                <Typography variant="body2" noWrap sx={{ fontWeight: isSelected ? 600 : 500 }}>
                  {organization.name}
                </Typography>
                {organization.status === 'disabled' ? <StatusChip label={t('disabled')} /> : null}
              </Stack>
              <Typography variant="caption" color="text.secondary" noWrap>
                {[organization.code, t('{count} members', { count: number(organization.members) })]
                  .filter(Boolean)
                  .join(' · ')}
              </Typography>
            </Box>
          </ListItemButton>
        </Box>
        {!isCollapsed && children.length > 0 ? (
          <Box role="group" sx={{ ml: 2, pl: 1.5, borderLeft: 1, borderColor: 'divider' }}>
            {children.map((child) => renderNode(child, depth + 1))}
          </Box>
        ) : null}
      </Box>
    )
  }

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
            <AppButton variant="contained" onClick={() => openCreate()} disabled={isLoading || organizations.length === 0}>
              {t('Add organization')}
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
            gridTemplateColumns: { xs: '1fr', lg: 'minmax(300px, 0.82fr) minmax(0, 1.5fr)' },
            gap: 2.5,
            alignItems: 'start',
          }}
        >
          <Panel
            title={t('Organization tree')}
            description={t('Select a node to manage its structure, ownership and members.')}
            bodySx={{ p: { xs: 1.5, sm: 2 } }}
          >
            <Stack spacing={1.5}>
              <AppTextField
                label={t('Search organization tree')}
                value={treeSearch}
                onChange={(event) => setTreeSearch(event.target.value)}
              />
              <Stack direction="row" justifyContent="space-between" alignItems="center" spacing={1} flexWrap="wrap">
                <Typography variant="caption" color="text.secondary">
                  {t('{count} organization nodes', { count: organizations.length })}
                </Typography>
                <Stack direction="row" spacing={0.5}>
                  <AppButton size="small" variant="text" onClick={() => setCollapsed(new Set())}>
                    {t('Expand all')}
                  </AppButton>
                  <AppButton
                    size="small"
                    variant="text"
                    onClick={() =>
                      setCollapsed(
                        new Set(
                          organizations
                            .filter((organization) => (childrenByParent.get(organization.id)?.length ?? 0) > 0)
                            .map((organization) => organization.id),
                        ),
                      )
                    }
                  >
                    {t('Collapse all')}
                  </AppButton>
                </Stack>
              </Stack>
              {treeRoots.length === 0 || (matchingIds && matchingIds.size === 0) ? (
                <EmptyState
                  compact
                  title={treeSearch ? t('No matching organizations') : t('No organizations')}
                  detail={
                    treeSearch ? t('Try another name or code.') : t('Add the first organization node to get started.')
                  }
                />
              ) : (
                <Box
                  role="tree"
                  aria-label={t('Organization tree')}
                  sx={{ maxHeight: { lg: 640 }, overflowY: 'auto', pr: 0.5 }}
                >
                  {treeRoots.map((root) => renderNode(root))}
                </Box>
              )}
            </Stack>
          </Panel>
          <Stack spacing={2.5}>
            {selected ? (
              <Panel
                title={selected.name}
                description={[
                  selected.code,
                  parentOrganization
                    ? t('Child of {name}', { name: parentOrganization.name })
                    : t('Root organization'),
                ]
                  .filter(Boolean)
                  .join(' · ')}
                actions={
                  <>
                    <StatusChip label={t(selected.status)} />
                    <AppButton variant="outlined" onClick={() => openEdit(selected)}>
                      {t('Edit')}
                    </AppButton>
                    <AppButton
                      variant="outlined"
                      disabled={!selected.parentId}
                      onClick={() => openMove(selected)}
                    >
                      {t('Move')}
                    </AppButton>
                    <AppButton variant="outlined" onClick={() => openCreate(selected.id)}>
                      {t('Add child')}
                    </AppButton>
                    <AppButton
                      color="error"
                      variant="outlined"
                      disabled={Boolean(deleteBlockReason)}
                      onClick={() => setDeleteTarget(selected)}
                    >
                      {t('Delete')}
                    </AppButton>
                  </>
                }
              >
                <Box
                  sx={{
                    display: 'grid',
                    gridTemplateColumns: { xs: 'repeat(2, minmax(0, 1fr))', sm: 'repeat(4, minmax(0, 1fr))' },
                    gap: 2,
                  }}
                >
                  {[
                    [t('Direct members'), number(selected.members)],
                    [t('Descendant members'), number(selected.descendantMembers ?? 0)],
                    [t('Child nodes'), number(selectedChildren.length)],
                    [t('Sort order'), number(selected.sortOrder)],
                  ].map(([label, value]) => (
                    <Box key={label} sx={{ borderLeft: 2, borderColor: 'primary.main', pl: 1.5, minWidth: 0 }}>
                      <Typography variant="caption" color="text.secondary">
                        {label}
                      </Typography>
                      <Typography variant="h4" component="p">{value}</Typography>
                    </Box>
                  ))}
                </Box>
                <Box
                  sx={{
                    display: 'grid',
                    gridTemplateColumns: { xs: 'repeat(2, minmax(0, 1fr))', sm: 'repeat(4, minmax(0, 1fr))' },
                    gap: 2,
                    mt: 2.5,
                  }}
                >
                  {[
                    [t('Tokens today'), selectedDetail ? number(selectedDetail.todayTokens) : '—'],
                    [
                      t('Estimated cost today'),
                      selectedDetail ? currency.format(selectedDetail.todayCost, selectedDetail.currency) : '—',
                    ],
                    [
                      t('Monthly budget'),
                      selectedDetail ? currency.format(selectedDetail.monthlyBudget, selectedDetail.currency) : '—',
                    ],
                    [t('Monthly budget usage'), selectedDetail ? percent(selectedDetail.budgetUsage) : '—'],
                  ].map(([label, value]) => (
                    <Box key={label} sx={{ borderLeft: 2, borderColor: 'divider', pl: 1.5, minWidth: 0 }}>
                      <Typography variant="caption" color="text.secondary">
                        {label}
                      </Typography>
                      <Typography variant="h4" component="p">{value}</Typography>
                    </Box>
                  ))}
                </Box>
                <Box
                  sx={{
                    display: 'grid',
                    gridTemplateColumns: { xs: '1fr', sm: 'repeat(2, minmax(0, 1fr))' },
                    gap: 2,
                    mt: 3,
                    pt: 2.5,
                    borderTop: 1,
                    borderColor: 'divider',
                  }}
                >
                  {[
                    [t('Organization code'), selected.code || '—'],
                    [t('Manager'), manager?.name ?? t('No manager')],
                    [t('Parent node'), parentOrganization?.name ?? t('Root organization')],
                    [t('Status'), t(selected.status)],
                  ].map(([label, value]) => (
                    <Box key={label} sx={{ minWidth: 0 }}>
                      <Typography variant="caption" color="text.secondary">
                        {label}
                      </Typography>
                      <Typography variant="body2" noWrap>
                        {value}
                      </Typography>
                    </Box>
                  ))}
                </Box>
                <Box
                  sx={{
                    display: 'grid',
                    gridTemplateColumns: { xs: '1fr', sm: 'repeat(2, minmax(0, 1fr))' },
                    gap: 2,
                    mt: 2,
                  }}
                >
                  <Box sx={{ minWidth: 0 }}>
                    <Typography variant="caption" color="text.secondary">
                      {t('Available models')}
                    </Typography>
                    <Typography variant="body2" sx={{ overflowWrap: 'anywhere' }}>
                      {selectedDetail?.availableModels?.length ? selectedDetail.availableModels.join(', ') : '—'}
                    </Typography>
                  </Box>
                  <Box sx={{ minWidth: 0 }}>
                    <Typography variant="caption" color="text.secondary">
                      {t('Resource scope')}
                    </Typography>
                    <Typography variant="body2" sx={{ overflowWrap: 'anywhere' }}>
                      {selectedDetail?.resourceScopes?.length ? selectedDetail.resourceScopes.join(', ') : '—'}
                    </Typography>
                  </Box>
                </Box>
                {deleteBlockReason ? (
                  <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mt: 2 }}>
                    {deleteBlockReason}
                  </Typography>
                ) : null}
                <Stack
                  direction="row"
                  justifyContent="space-between"
                  alignItems="center"
                  spacing={1}
                  sx={{ mt: 3, mb: 1 }}
                >
                  <Typography variant="h4" component="h3">{t('Direct members')}</Typography>
                  <AppButton
                    component={Link}
                    to={`/admin/users?organization=${encodeURIComponent(selected.id)}`}
                    size="small"
                    variant="text"
                  >
                    {t('View users')}
                  </AppButton>
                </Stack>
                {selectedMembers.length === 0 ? (
                  <Typography variant="body2" color="text.secondary">
                    {t('No users are assigned directly to this node.')}
                  </Typography>
                ) : (
                  <Stack divider={<Box sx={{ borderBottom: 1, borderColor: 'divider' }} />}>
                    {selectedMembers.slice(0, 5).map((user) => (
                      <Stack
                        key={user.id}
                        direction={{ xs: 'column', sm: 'row' }}
                        justifyContent="space-between"
                        alignItems={{ sm: 'center' }}
                        spacing={1}
                        sx={{ py: 1.25 }}
                      >
                        <Box sx={{ minWidth: 0, lineHeight: 1.35 }}>
                          <Typography variant="body2" noWrap>
                            {user.name}
                          </Typography>
                          <Typography variant="caption" color="text.secondary" noWrap sx={{ display: 'block' }}>
                            {user.email}
                          </Typography>
                        </Box>
                        <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap">
                          <Typography variant="caption" color="text.secondary">
                            {user.roles.length ? user.roles.map((role) => t(role)).join(', ') : t(user.role)}
                          </Typography>
                          <StatusChip label={t(user.status)} />
                        </Stack>
                      </Stack>
                    ))}
                  </Stack>
                )}
              </Panel>
            ) : (
              <Panel title={t('Organization details')}>
                <EmptyState
                  compact
                  title={t('No organizations')}
                  detail={t('Add the first organization node to get started.')}
                />
              </Panel>
            )}
            <Panel
              title={t('Recent directory sync')}
              description={t(
                'HR is authoritative. Conflicts are held for confirmation unless a node override rule resolves them.',
              )}
              bodySx={{ px: 0, py: 0 }}
            >
              {(data.syncHistory ?? []).length === 0 ? (
                <Box sx={{ px: 2.5, py: 2 }}>
                  <Typography variant="body2" color="text.secondary">
                    {t('No directory sync runs yet.')}
                  </Typography>
                </Box>
              ) : (
                <Stack divider={<Box sx={{ borderBottom: 1, borderColor: 'divider' }} />}>
                  {(data.syncHistory ?? []).map((sync) => (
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
                          +{sync.added} {t('added')} · {sync.updated} {t('updated')} ·{' '}
                          {t('{count} conflicts', { count: sync.conflicts })}
                        </Typography>
                      </Box>
                      <StatusChip label={sync.status} />
                    </Stack>
                  ))}
                </Stack>
              )}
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
        open={dialog !== null && !closeGuard.discardOpen}
        onClose={closeGuard.requestClose}
        dismissDisabled={saving}
        title={dialog?.kind === 'edit' ? t('Edit organization') : t('Add organization')}
        description={
          dialog?.kind === 'edit'
            ? t('Update ownership, sort order or availability for this organization node.')
            : t('Create a child node under the selected parent.')
        }
        size="md"
        actions={
          <>
            <AppButton color="inherit" onClick={closeGuard.requestClose} disabled={saving}>
              {t('Cancel')}
            </AppButton>
            <AppButton
              variant="contained"
              loading={saving}
              onClick={organizationForm.handleSubmit(submitOrganization)}
            >
              {dialog?.kind === 'edit' ? t('Save changes') : t('Create organization')}
            </AppButton>
          </>
        }
      >
        <Stack spacing={2.5}>
          <Box
            sx={{
              display: 'grid',
              gridTemplateColumns: { xs: '1fr', sm: 'repeat(2, minmax(0, 1fr))' },
              gap: 2.5,
            }}
          >
            <Controller
              name="name"
              control={organizationForm.control}
              render={({ field, fieldState }) => (
                <AppTextField
                  {...field}
                  label={t('Organization name')}
                  autoFocus
                  error={fieldState.invalid}
                  helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                />
              )}
            />
            <Controller
              name="code"
              control={organizationForm.control}
              render={({ field, fieldState }) => (
                <AppTextField
                  {...field}
                  label={t('Organization code')}
                  error={fieldState.invalid}
                  helperText={
                    fieldState.error?.message
                      ? t(fieldState.error.message)
                      : t('Leave blank to generate a code automatically.')
                  }
                />
              )}
            />
            {dialog?.kind === 'create' ? (
              <Controller
                name="parentId"
                control={organizationForm.control}
                render={({ field, fieldState }) => (
                  <AppSelect
                    {...field}
                    label={t('Parent node')}
                    options={parentOptions.map(({ organization, depth }) => ({
                      value: organization.id,
                      label: `${'— '.repeat(depth)}${organization.name}`,
                    }))}
                    error={fieldState.invalid}
                    helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                  />
                )}
              />
            ) : null}
            <Controller
              name="managerEmployeeId"
              control={organizationForm.control}
              render={({ field }) => (
                <AppSelect
                  {...field}
                  label={t('Manager')}
                  options={[
                    { value: '', label: t('No manager') },
                    ...users.map((user) => ({
                      value: user.id,
                      label: user.email ? `${user.name} · ${user.email}` : user.name,
                    })),
                  ]}
                  helperText={t('Optional. The manager receives escalation notifications.')}
                />
              )}
            />
            <Controller
              name="sortOrder"
              control={organizationForm.control}
              render={({ field, fieldState }) => (
                <AppTextField
                  {...field}
                  value={field.value}
                  onChange={(event) => field.onChange(Math.max(0, Number(event.target.value) || 0))}
                  label={t('Sort order')}
                  type="number"
                  inputProps={{ min: 0, step: 1 }}
                  error={fieldState.invalid}
                  helperText={
                    fieldState.error?.message
                      ? t(fieldState.error.message)
                      : t('Lower values appear first among siblings.')
                  }
                />
              )}
            />
            {dialog?.kind === 'edit' ? (
              <Controller
                name="active"
                control={organizationForm.control}
                render={({ field }) => (
                  <Stack spacing={0.5} sx={{ alignSelf: 'start' }}>
                    <AppSwitch
                      checked={field.value}
                      onChange={field.onChange}
                      label={t('Organization enabled')}
                    />
                    <Typography variant="caption" color="text.secondary">
                      {t('Disabled nodes keep their history but stop inherited access.')}
                    </Typography>
                  </Stack>
                )}
              />
            ) : null}
            {dialog?.kind === 'edit' ? (
              <Box
                sx={{
                  gridColumn: { sm: '1 / -1' },
                  p: 1.5,
                  borderRadius: 1,
                  border: 1,
                  borderColor: 'divider',
                  bgcolor: 'background.default',
                }}
              >
                <Typography variant="caption" color="text.secondary">
                  {t('Parent node')}
                </Typography>
                <Typography variant="body2">
                  {parentOptions.find((item) => item.organization.id === dialog.organization.parentId)?.organization
                    .name ?? t('Root organization')}
                </Typography>
                <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mt: 0.5 }}>
                  {t('Use Move to change the parent node.')}
                </Typography>
              </Box>
            ) : null}
          </Box>
        </Stack>
      </AppDialog>
      <ConfirmDialog
        open={closeGuard.discardOpen}
        onClose={closeGuard.keepEditing}
        title={t('Discard unsaved changes?')}
        description={t('Your organization changes will be lost. This cannot be undone.')}
        cancelLabel={t('Keep editing')}
        confirmLabel={t('Discard changes')}
        tone="error"
        onConfirm={closeGuard.discardChanges}
      />
      <AppDialog
        open={moveTarget !== null && !moveCloseGuard.discardOpen}
        onClose={moveCloseGuard.requestClose}
        dismissDisabled={moveMutation.isPending}
        title={t('Move organization')}
        description={
          moveTarget
            ? t('Choose a new parent for {name}. The subtree moves with this node.', { name: moveTarget.name })
            : undefined
        }
        size="md"
        actions={
          <>
            <AppButton color="inherit" onClick={moveCloseGuard.requestClose} disabled={moveMutation.isPending}>
              {t('Cancel')}
            </AppButton>
            <AppButton variant="contained" loading={moveMutation.isPending} onClick={() => void submitMove()}>
              {t('Move organization')}
            </AppButton>
          </>
        }
      >
        <Stack spacing={2.5}>
          <AppSelect
            label={t('New parent node')}
            value={moveParentId}
            onChange={(event) => setMoveParentId(event.target.value)}
            options={moveOptions.map(({ organization, depth }) => ({
              value: organization.id,
              label: `${'— '.repeat(depth)}${organization.name}`,
            }))}
            error={!moveParentId}
            helperText={!moveParentId ? t('Choose a parent node.') : t('Descendants cannot become the new parent.')}
          />
          <AppTextField
            label={t('Sort order')}
            type="number"
            value={moveSortOrder}
            onChange={(event) => setMoveSortOrder(Math.max(0, Number(event.target.value) || 0))}
            inputProps={{ min: 0, step: 1 }}
            helperText={t('Lower values appear first among siblings.')}
          />
        </Stack>
      </AppDialog>
      <ConfirmDialog
        open={moveCloseGuard.discardOpen}
        onClose={moveCloseGuard.keepEditing}
        title={t('Discard unsaved changes?')}
        description={t('Your organization move changes will be lost. This cannot be undone.')}
        cancelLabel={t('Keep editing')}
        confirmLabel={t('Discard changes')}
        tone="error"
        onConfirm={moveCloseGuard.discardChanges}
      />
      <ConfirmDialog
        open={deleteTarget !== null}
        onClose={() => setDeleteTarget(null)}
        title={t('Delete organization?')}
        description={
          deleteTarget
            ? t(
                '{name} will be permanently deleted. Child nodes and members must be moved or removed first. This action is audited.',
                { name: deleteTarget.name },
              )
            : ''
        }
        confirmLabel={t('Delete organization')}
        tone="error"
        loading={deleteMutation.isPending}
        onConfirm={async () => {
          if (!deleteTarget) return
          try {
            await deleteMutation.mutateAsync({ id: deleteTarget.id })
            showSnackbar(t('Organization deleted.'))
            if (selectedId === deleteTarget.id) setSelectedId(null)
            setDeleteTarget(null)
          } catch (error) {
            showSnackbar(
              error instanceof Error ? error.message : t('The organization could not be deleted.'),
              'error',
            )
          }
        }}
      />
    </>
  )
}

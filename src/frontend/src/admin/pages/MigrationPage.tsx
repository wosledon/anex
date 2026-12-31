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
// Modified to review actual employee and subtree changes with one-time server confirmation (2026-12-31).
// Modified to keep unavailable destinations visible while directory results refresh (2026-12-31).

import { useEffect, useMemo, useRef, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { AppButton } from '../../components/ui/AppButton'
import { AppDialog } from '../../components/ui/AppDialog'
import { AppRadioGroup } from '../../components/ui/AppRadioGroup'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppTextField } from '../../components/ui/AppTextField'
import { PageHeader } from '../../components/ui/PageHeader'
import { ErrorState, LoadingState } from '../../components/ui/StatePanels'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import { useOrganizationDirectory } from '../use-organizations'
import { useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { useAuth } from '../../shared/auth'
import { formatDate } from '../../shared/format'
import { useI18n } from '../../shared/i18n'
import { collectDescendants, flattenTree } from '../../shared/organization-tree'
import { can } from '../../shared/permissions'
import { Panel } from '../../shared/components/Panel'
import type { components } from '../../shared/api-schema'

type Schema = components['schemas']
type MigrationRequest = Schema['OrganizationMigrationPreviewRequest']
type MigrationPreview = Schema['OrganizationMigrationPreview']
type MigrationResult = Schema['OrganizationMigrationResult']
type Review = {
  selection: string
  request: MigrationRequest
  preview: MigrationPreview
  subject: string
  employeeId?: string
}

function isCount(value: number | string) {
  return (typeof value === 'number' || (typeof value === 'string' && value.trim() !== ''))
    && Number.isSafeInteger(Number(value)) && Number(value) >= 0
}

function matchesSelection(preview: MigrationPreview, request: MigrationRequest, parentId?: string) {
  const target = request.targetOrganizationId ?? request.targetParentId
  return preview?.requiresConfirmation && Boolean(preview.previewId?.trim()) && Boolean(preview.confirmationToken?.trim())
    && Date.parse(preview.expiresAt) > Date.now()
    && Boolean(preview.sourceOrganizationName?.trim()) && Boolean(preview.targetOrganizationName?.trim())
    && isCount(preview.affectedOrganizationCount) && Number(preview.affectedOrganizationCount) >= (request.targetOrganizationId ? 2 : 1)
    && isCount(preview.affectedEmployeeCount) && (!request.targetOrganizationId || Number(preview.affectedEmployeeCount) > 0)
    && isCount(preview.affectedResourceCount) && isCount(preview.affectedSessionCount)
    && preview.changes?.length === 1 && preview.changes[0].entityId === (request.employeeIds?.[0] ?? request.organizationNodeId)
    && preview.changes[0].entityType === (request.targetOrganizationId ? 'User' : 'Organization')
    && preview.changes[0].toOrgNodeId === target
    && (request.targetOrganizationId
      ? preview.changes[0].fromOrgNodeId === request.organizationNodeId
      : preview.changes[0].fromOrgNodeId === parentId)
}

function MigrationImpact({ preview, moveEmployees }: { preview: MigrationPreview; moveEmployees: boolean }) {
  const { t } = useI18n()
  const facts = [
    [t('From'), preview.sourceOrganizationName],
    [moveEmployees ? t('To') : t('New parent organization'), preview.targetOrganizationName],
    [t('Organization nodes'), Number(preview.affectedOrganizationCount)],
    [t('Employees'), Number(preview.affectedEmployeeCount)],
    [t('Company resources'), Number(preview.affectedResourceCount)],
    [t('Active sessions to revoke'), Number(preview.affectedSessionCount)],
  ]
  return (
    <Box component="dl" sx={{ display: 'grid', gridTemplateColumns: { xs: 'minmax(0, 1fr)', sm: 'repeat(2, minmax(0, 1fr))' }, gap: 2, m: 0 }}>
      {facts.map(([label, value]) => (
        <Box key={label}>
          <Typography component="dt" variant="caption" color="text.secondary">{label}</Typography>
          <Typography component="dd" variant="body2" sx={{ m: 0, mt: 0.5, fontWeight: 600, overflowWrap: 'anywhere' }}>{value}</Typography>
        </Box>
      ))}
    </Box>
  )
}

export function MigrationPage() {
  const [params] = useSearchParams()
  return <MigrationWorkspace key={params.toString()} initialEmployee={params.get('user') ?? ''}
    initialOrganization={params.get('organization') ?? ''} />
}

function MigrationWorkspace({ initialEmployee, initialOrganization }: { initialEmployee: string; initialOrganization: string }) {
  const { t } = useI18n()
  const { user: actor } = useAuth()
  const { showSnackbar } = useSnackbar()
  const canMoveEmployee = can(actor, 'organizations:manage') && can(actor, 'users:manage')
  const [moveEmployees, setMoveEmployees] = useState(!initialOrganization)
  const [sourceId, setSourceId] = useState(initialEmployee || initialOrganization)
  const [targetId, setTargetId] = useState('')
  const [sortOrder, setSortOrder] = useState('')
  const [search, setSearch] = useState('')
  const [review, setReview] = useState<Review | null>(null)
  const [previewError, setPreviewError] = useState<string>()
  const [confirmError, setConfirmError] = useState<string>()
  const [expired, setExpired] = useState(false)
  const [completed, setCompleted] = useState<(Review & { result: MigrationResult }) | null>(null)
  const submitting = useRef(false)
  const { organizations, organizationNames, users, organizationsQuery, usersQuery } = useOrganizationDirectory(moveEmployees)
  const employee = moveEmployees ? users.find((item) => item.id === sourceId) : undefined
  const branch = moveEmployees ? undefined : organizations.find((item) => item.id === sourceId)
  const subject = employee ?? branch
  const originId = employee?.organizationId ?? branch?.id ?? ''
  const excluded = useMemo(() => {
    const ids = new Set(moveEmployees ? [originId] : [])
    if (branch?.parentId) {
      ids.add(branch.parentId)
      collectDescendants(organizations, branch.id).forEach((id) => ids.add(id))
    }
    return ids
  }, [branch, moveEmployees, organizations, originId])
  const sourceOptions = useMemo(() => {
    if (!moveEmployees) return flattenTree(organizations).map(({ organization, depth }) => ({
      value: organization.id, label: <>{'— '.repeat(depth)}{organization.name}</>, disabled: !organization.parentId,
    }))
    const query = search.trim().toLowerCase()
    return users.filter((item) => item.id === sourceId || !query || [item.name, item.email, item.organization]
      .some((value) => value.toLowerCase().includes(query)))
      .map((item) => ({ value: item.id, label: <>{item.name} · {item.email || item.organization}</> }))
  }, [moveEmployees, organizations, search, sourceId, users])
  const destinations = useMemo(() => flattenTree(organizations)
    .filter(({ organization }) => organization.status === 'active' && !excluded.has(organization.id)), [excluded, organizations])
  const missingTarget = Boolean(targetId && !destinations.some(({ organization }) => organization.id === targetId))
  const loading = organizationsQuery.isLoading || (moveEmployees && usersQuery.isLoading)
  const failed = organizationsQuery.isError || (moveEmployees && usersQuery.isError)
  const sortInvalid = sortOrder !== '' && (!/^\d+$/.test(sortOrder) || Number(sortOrder) > 100000)
  const request: MigrationRequest | null = !loading && !failed && subject && originId && destinations.some(({ organization }) => organization.id === targetId)
    && !sortInvalid && (!moveEmployees || canMoveEmployee)
    ? moveEmployees
      ? { organizationNodeId: originId, targetOrganizationId: targetId, employeeIds: [sourceId] }
      : { organizationNodeId: originId, targetParentId: targetId, sortOrder: sortOrder === '' ? undefined : Number(sortOrder) }
    : null
  const selection = JSON.stringify([moveEmployees, sourceId, request, sortOrder])
  const activeReview = review?.selection === selection ? review : null
  if (review && !activeReview) setReview(null)
  const preview = useApiMutation<MigrationRequest, MigrationPreview>({
    path: '/api/v1/admin/organizations/migration/preview', method: 'POST',
  })
  const execute = useApiMutation<Schema['ExecuteOrganizationMigrationRequest'], MigrationResult>({
    path: '/api/v1/admin/organizations/migration/execute', method: 'POST',
    invalidate: ['users', 'organizations', 'devices', 'budgets', 'quotas', 'resources'].map(queryKeys.adminResource),
  })
  const busy = preview.isPending || execute.isPending
  const expiresAt = activeReview ? Date.parse(activeReview.preview.expiresAt) : 0
  useEffect(() => {
    if (!expiresAt) return
    const timer = window.setTimeout(() => setExpired(true), Math.max(0, expiresAt - Date.now()))
    return () => window.clearTimeout(timer)
  }, [expiresAt])

  const resetFeedback = () => {
    setReview(null)
    setPreviewError(undefined)
    setConfirmError(undefined)
    setExpired(false)
    preview.reset()
    execute.reset()
  }
  const closeReview = () => {
    if (submitting.current) return
    resetFeedback()
    if (confirmError) {
      void organizationsQuery.refetch()
      if (moveEmployees) void usersQuery.refetch()
    }
  }
  const reviewMigration = async () => {
    if (!request || !subject || submitting.current) return
    submitting.current = true
    resetFeedback()
    try {
      const result = await preview.mutateAsync(request)
      if (!matchesSelection(result, request, branch?.parentId)) {
        setPreviewError(t('The migration preview is incomplete or no longer matches this selection. Review it again.'))
        return
      }
      setReview({ selection, request, preview: result, subject: subject.name, employeeId: employee?.id })
    } catch (error) {
      setPreviewError(error instanceof Error ? error.message : t('The migration could not be completed.'))
    } finally {
      submitting.current = false
    }
  }
  const confirmMigration = async () => {
    if (!activeReview || submitting.current || confirmError) return
    if (expired || Date.now() >= expiresAt) {
      setExpired(true)
      return
    }
    submitting.current = true
    try {
      const result = await execute.mutateAsync({
        previewId: activeReview.preview.previewId, confirmationToken: activeReview.preview.confirmationToken,
      })
      if (!result?.migrationId || !isCount(result.affectedOrganizationCount) || !isCount(result.affectedEmployeeCount)) {
        throw new Error('Invalid migration result.')
      }
      setCompleted({ ...activeReview, preview: { ...activeReview.preview, confirmationToken: '' }, result })
      resetFeedback()
      showSnackbar(t('Migration completed and audited.'))
    } catch (error) {
      setConfirmError(error instanceof Error ? error.message : t('The migration could not be completed.'))
      setReview({ ...activeReview, preview: { ...activeReview.preview, confirmationToken: '' } })
    } finally {
      submitting.current = false
    }
  }
  const startAnother = () => {
    setCompleted(null)
    setSourceId('')
    setTargetId('')
    setSearch('')
    setSortOrder('')
  }
  const missingSource = !loading && !failed && Boolean(sourceId) && !subject
  const invalidBranch = Boolean(branch && (!branch.parentId || !organizationNames.has(branch.parentId)))
  const backTo = moveEmployees ? '/admin/users' : '/admin/organizations'
  const completedDestination = completed?.request.targetOrganizationId ?? completed?.request.targetParentId
  return (
    <>
      <PageHeader title={t('Organization migration')}
        description={t('Move an employee or a whole branch. Review the server-calculated impact before confirming.')}
        actions={<AppButton component={Link} to={backTo} variant="outlined">{moveEmployees ? t('Users') : t('Organizations & users')}</AppButton>} />
      {completed ? (
        <Panel title={t('Migration complete')}>
          <Stack spacing={2.5}>
            <Alert severity="success">{t('Migration completed and audited.')}</Alert>
            <MigrationImpact preview={completed.preview} moveEmployees={Boolean(completed.employeeId)} />
            <Typography variant="body2" color="text.secondary">{t('{employees} employees and {organizations} organization nodes were affected.', {
              employees: Number(completed.result.affectedEmployeeCount), organizations: Number(completed.result.affectedOrganizationCount),
            })}</Typography>
            <Stack direction="row" spacing={1} flexWrap="wrap" useFlexGap>
              <AppButton variant="contained" onClick={startAnother}>{t('Start another migration')}</AppButton>
              {completedDestination ? <AppButton variant="outlined" component={Link} to={`/admin/users?organization=${encodeURIComponent(completedDestination)}`}>
                {t('View destination users')}
              </AppButton> : null}
              <AppButton variant="outlined" component={Link} to={`/admin/organizations?organization=${encodeURIComponent(completed.request.organizationNodeId)}`}>
                {t('View organization')}
              </AppButton>
            </Stack>
          </Stack>
        </Panel>
      ) : (
        <Box sx={{ display: 'grid', gridTemplateColumns: { xs: 'minmax(0, 1fr)', lg: 'minmax(0, 1.15fr) minmax(0, 1fr)' }, gap: 2.5, alignItems: 'start' }}>
          <Panel title={t('Migration target')}>
            {loading ? <LoadingState /> : failed ? (
              <ErrorState detail={t('The directory could not be loaded. Refresh it before continuing.')} onRetry={() => {
                if (organizationsQuery.isError) void organizationsQuery.refetch()
                if (moveEmployees && usersQuery.isError) void usersQuery.refetch()
              }} />
            ) : (
              <Stack spacing={2.5}>
                <AppRadioGroup row label={t('Migration type')} name="migration-type" value={moveEmployees ? 'user' : 'organization'}
                  onChange={(value) => {
                    setMoveEmployees(value === 'user')
                    setSourceId('')
                    setTargetId('')
                    setSearch('')
                    setSortOrder('')
                    resetFeedback()
                  }}
                  options={[{ value: 'user', label: t('Move an employee'), disabled: busy || !canMoveEmployee },
                    { value: 'organization', label: t('Move an organization'), disabled: busy }]} />
                {!canMoveEmployee ? <Alert severity="info">{t('Employee transfers require both user and organization management access.')}</Alert> : null}
                {moveEmployees ? (
                  <AppTextField label={t('Find an employee')} placeholder={t('Name, email or organization')} value={search}
                    disabled={busy} onChange={(event) => setSearch(event.target.value)} />
                ) : null}
                <AppSelect label={moveEmployees ? t('Employee') : t('Organization to move')} value={sourceId}
                  placeholder={moveEmployees ? t('Select an employee') : t('Select an organization')}
                  disabled={busy || (moveEmployees && !canMoveEmployee)} options={sourceOptions}
                  onChange={(event) => {
                    setSourceId(event.target.value)
                    setTargetId('')
                    setSortOrder('')
                    resetFeedback()
                  }}
                  error={missingSource || invalidBranch}
                  helperText={missingSource ? (moveEmployees ? t('The selected employee is no longer in this directory. Choose another employee.')
                    : t('The selected organization is no longer available. Choose another organization.'))
                    : invalidBranch ? t('The selected organization is no longer available. Choose another organization.')
                      : moveEmployees && !sourceOptions.length ? t('No matching employees.') : undefined} />
                <AppSelect label={moveEmployees ? t('Destination organization') : t('New parent organization')} value={targetId}
                  placeholder={t('Select a destination')} disabled={busy || !subject || !originId || !destinations.length}
                  options={[
                    ...(missingTarget ? [{ value: targetId, label: <>{organizationNames.get(targetId) ?? targetId}</>, disabled: true }] : []),
                    ...destinations.map(({ organization, depth }) => ({ value: organization.id, label: <>{'— '.repeat(depth)}{organization.name}</> })),
                  ]}
                  onChange={(event) => { setTargetId(event.target.value); resetFeedback() }}
                  error={missingTarget}
                  helperText={missingTarget ? t('The selected organization is no longer available. Choose another organization.')
                    : subject && !destinations.length ? t('No active destination organizations are available.') : undefined} />
                {!moveEmployees && branch ? (
                  <AppTextField label={t('Sort order')} type="number" value={sortOrder} disabled={busy}
                    placeholder={t('Keep current order')} inputProps={{ min: 0, step: 1, max: 100000 }}
                    onChange={(event) => { setSortOrder(event.target.value); resetFeedback() }} error={sortInvalid}
                    helperText={t('Lower values appear first among siblings.')} />
                ) : null}
                {previewError ? <ErrorState title={previewError} onRetry={() => void reviewMigration()} /> : null}
                <AppButton variant="contained" disabled={!request || busy} loading={preview.isPending} onClick={() => void reviewMigration()}>
                  {previewError ? t('Review migration again') : t('Review migration')}
                </AppButton>
              </Stack>
            )}
          </Panel>
          <Panel title={t('Impact preview')}>
            <Stack spacing={2}>
              {subject ? <Typography variant="subtitle1" sx={{ overflowWrap: 'anywhere' }}>{subject.name}</Typography> : null}
              {subject && originId ? (
                <Box sx={{ borderLeft: 2, borderColor: 'primary.main', pl: 1.5 }}>
                  <Typography variant="body2" sx={{ fontWeight: 600, overflowWrap: 'anywhere' }}>
                    {organizationNames.get(moveEmployees ? originId : branch?.parentId ?? '') ?? '—'}
                    {organizationNames.has(targetId) ? ` → ${organizationNames.get(targetId)}` : null}
                  </Typography>
                  {employee?.email ? <Typography variant="caption" color="text.secondary" sx={{ overflowWrap: 'anywhere' }}>{employee.email}</Typography> : null}
                </Box>
              ) : null}
              <Typography variant="body2">{moveEmployees
                ? t('Personal routes and encrypted supplier credentials stay with this employee.')
                : t('Members and company resources stay in their current organizations.')}</Typography>
              <Typography variant="body2" color="text.secondary">{moveEmployees
                ? t('Access is recalculated. New usage and costs belong to the employee’s current organization.')
                : t('The subtree inherits access from its new parent.')}</Typography>
              {!request ? <Typography variant="body2" color="text.secondary">{t('Choose an employee or branch and its destination to review the impact.')}</Typography> : null}
            </Stack>
          </Panel>
        </Box>
      )}
      <AppDialog open={Boolean(activeReview)} onClose={closeReview} dismissDisabled={execute.isPending} size="sm"
        title={moveEmployees ? t('Confirm employee transfer') : t('Confirm organization move')}
        description={activeReview ? t('Preview valid until {time}', { time: formatDate(activeReview.preview.expiresAt) }) : undefined}
        actions={<>
          <AppButton color="inherit" onClick={closeReview} disabled={execute.isPending}>{t('Back to review')}</AppButton>
          <AppButton variant="contained" color="error" loading={execute.isPending} disabled={expired || Boolean(confirmError)}
            onClick={() => void confirmMigration()}>{moveEmployees ? t('Confirm employee transfer') : t('Confirm organization move')}</AppButton>
        </>}>
        {activeReview ? <Stack spacing={2.5}>
          <Typography variant="subtitle1" sx={{ overflowWrap: 'anywhere' }}>{activeReview.subject}</Typography>
          <MigrationImpact preview={activeReview.preview} moveEmployees={moveEmployees} />
          {expired || confirmError ? <Alert severity="error">{expired ? t('This preview has expired. Go back and review the migration again.')
            : `${confirmError} ${t('The migration could not be confirmed. Go back, refresh the directory and review the migration again.')}`}</Alert>
            : <Alert severity="warning">{t('Affected employees must sign in again. Personal routes and personal supplier credentials are preserved.')}</Alert>}
        </Stack> : null}
      </AppDialog>
    </>
  )
}

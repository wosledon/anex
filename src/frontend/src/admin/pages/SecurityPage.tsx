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
import { AppSelect } from '../../components/ui/AppSelect'
import { AppTextField } from '../../components/ui/AppTextField'
import { AppSwitch } from '../../components/ui/AppSwitch'
import { AppDialog } from '../../components/ui/AppDialog'
import { StatusChip } from '../../components/ui/StatusChip'
import { MetricRail } from '../../components/ui/MetricRail'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { DetailDrawer } from '../../shared/components/DetailDrawer'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { formatDate } from '../../shared/format'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type { SecurityEventView } from '../../shared/api/view-models'
import type { components } from '../../shared/api-schema'
import { securityPolicyRequest } from '../../shared/api/payloads'

type SecurityResponse = {
  events: SecurityEventView[]
  policies: string[]
  classifications: { name: string; level: number; policy: string }[]
  retention: { prompts: string; securityContextDays: number; auditDays: number; zeroRetention: boolean }
  legalHolds: { id: string; name: string; scope: string; status: string; placedAt: string; owner: string }[]
  reports: { name: string; period: string; status: string }[]
}

export function SecurityPage() {
  const { t } = useI18n()

  const [selected, setSelected] = useState<SecurityEventView | null>(null)
  const [open, setOpen] = useState(false)
  const [zeroRetention, setZeroRetention] = useState(true)
  const [injectionGuard, setInjectionGuard] = useState(true)
  const [policyName, setPolicyName] = useState('')
  const [policyType, setPolicyType] = useState('content')
  const [classification, setClassification] = useState('internal')
  const [allowedSuppliers, setAllowedSuppliers] = useState('')
  const [blockedSuppliers, setBlockedSuppliers] = useState('')
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<SecurityResponse>(
    queryKeys.admin('security'),
    '/api/v1/admin/security/policies',
  )
  const update = useApiMutation<components['schemas']['UpdateSecurityEventRequest']>({
    path: (body) => `/api/v1/admin/security/events/${(body as { id?: string }).id}`,
    method: 'PUT',
    invalidate: [queryKeys.admin('security')],
  })
  const createPolicy = useApiMutation<ReturnType<typeof securityPolicyRequest>>({
    path: '/api/v1/admin/security/policies',
    method: 'POST',
    invalidate: [queryKeys.admin('security')],
  })
  const columns: GridColDef<SecurityEventView>[] = [
    { field: 'type', headerName: t('Event'), width: 280 },
    { field: 'actor', headerName: t('Actor'), width: 200 },
    { field: 'organization', headerName: t('Organization'), width: 190 },
    {
      field: 'risk',
      headerName: t('Risk'),
      width: 120,
      renderCell: ({ value }) => (
        <StatusChip
          label={t(String(value))}
          tone={value === 'critical' || value === 'high' ? 'error' : value === 'medium' ? 'warning' : 'info'}
          variant="outlined"
        />
      ),
    },
    {
      field: 'status',
      headerName: t('Handling'),
      width: 140,
      renderCell: ({ value }) => <StatusChip label={t(String(value))} />,
    },
    {
      field: 'occurredAt',
      headerName: t('Occurred'),
      width: 170,
      valueFormatter: (value) => formatDate(String(value)),
    },
    { field: 'traceId', headerName: t('Trace ID'), width: 180 },
  ]

  return (
    <>
      <PageHeader
        title={t('Security & compliance')}
        description={t(
          'Centralize content safety, data egress, credential health and security event handling. Alerts are delivered through the unified alert center.',
        )}
        actions={
          <>
            <AppButton component={Link} to="/admin/alerts" variant="outlined">
              {t('Alert center')}
            </AppButton>
            <AppButton variant="contained" onClick={() => setOpen(true)}>
              {t('New security policy')}
            </AppButton>
          </>
        }
      />
      {data ? (
        <MetricRail
          metrics={[
            { label: t('Egress controls'), value: 'Enabled', tone: 'positive' },
            {
              label: t('Pending events'),
              value: data.events.filter((event) => event.status === 'pending').length,
              tone: 'warning',
            },
            { label: t('Credential rotation'), value: 'Healthy', detail: t('98.6% MFA coverage'), tone: 'positive' },
            {
              label: t('Approval integrity'),
              value: '99.98%',
              detail: t('Source signatures verified'),
              tone: 'positive',
            },
          ]}
        />
      ) : null}
      <Box
        sx={{
          display: 'grid',
          gridTemplateColumns: { xs: '1fr', xl: 'minmax(0, 1.5fr) minmax(300px, 0.8fr)' },
          gap: 2.5,
          mt: 2.5,
        }}
      >
        <Panel
          title={t('Recent security events')}
          description={t(
            'Only authorized security roles can view context. Ordinary employees and organization admins cannot inspect raw context.',
          )}
          bodySx={{ p: 2.5 }}
        >
          {isLoading ? (
            <LoadingState />
          ) : isError || !data ? (
            <ErrorState onRetry={() => void refetch()} />
          ) : (
            <AppDataGrid rows={data.events} columns={columns} onRowClick={({ row }) => setSelected(row)} />
          )}
        </Panel>
        <Stack spacing={2.5}>
          <Panel title={t('Protection policies')} bodySx={{ p: 2.5 }}>
            <Stack spacing={1.5}>
              {data?.policies.map((policy) => (
                <Stack key={policy} direction="row" justifyContent="space-between" alignItems="center">
                  <Typography variant="body2">{policy}</Typography>
                  <StatusChip label={t('active')} variant="outlined" />
                </Stack>
              ))}
            </Stack>
          </Panel>
          <Panel title={t('Content safety switches')} bodySx={{ p: 2.5 }}>
            <Stack spacing={1.5}>
              <AppSwitch
                checked={injectionGuard}
                onChange={setInjectionGuard}
                label={t('Prompt injection protection')}
              />
              <AppSwitch
                checked={zeroRetention}
                onChange={setZeroRetention}
                label={t('Zero data retention where supported')}
              />
              <Typography variant="caption" color="text.secondary">
                {t('Zero retention overrides ordinary context retention. Keep only redacted metadata or hashes.')}
              </Typography>
            </Stack>
          </Panel>
        </Stack>
      </Box>
      <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', md: '1fr 1fr' }, gap: 2.5, mt: 2.5 }}>
        <Panel title={t('Data classification')} bodySx={{ p: 2.5 }}>
          <Stack spacing={1.5}>
            {data?.classifications.map((item) => (
              <Stack key={item.name} direction="row" spacing={2} alignItems="center">
                <StatusChip
                  label={t('Level {level}', { level: item.level })}
                  tone={item.level > 2 ? 'warning' : 'info'}
                  variant="outlined"
                />
                <Box>
                  <Typography variant="body2" fontWeight={600}>
                    {item.name}
                  </Typography>
                  <Typography variant="caption" color="text.secondary">
                    {item.policy}
                  </Typography>
                </Box>
              </Stack>
            ))}
          </Stack>
        </Panel>
        <Panel title={t('Retention and legal hold')} bodySx={{ p: 2.5 }}>
          <Typography variant="body2">
            {t('Prompts and responses:')}
            {data?.retention.prompts}
          </Typography>
          <Typography variant="body2">
            {t('Security context:')}
            {t('{count} days', { count: data?.retention.securityContextDays ?? 0 })}
          </Typography>
          <Typography variant="body2">
            {t('Audit logs:')}
            {t('{count} days', { count: data?.retention.auditDays ?? 0 })}
          </Typography>
          <Typography variant="body2">
            {t('Active legal holds:')}
            {data?.legalHolds.length}
          </Typography>
          <Stack direction="row" spacing={1} sx={{ mt: 2 }}>
            <AppButton component={Link} to="/admin/retention" size="small">
              {t('Retention')}
            </AppButton>
            <AppButton component={Link} to="/admin/legal-hold" size="small">
              {t('Legal hold')}
            </AppButton>
          </Stack>
        </Panel>
      </Box>
      <DetailDrawer
        open={Boolean(selected)}
        onClose={() => setSelected(null)}
        title={selected?.type ?? 'Security event'}
        subtitle={selected?.traceId}
        actions={
          <AppButton
            variant="contained"
            onClick={async () => {
              if (!selected) return
              await update.mutateAsync({
                id: selected.id,
                status: 'closed' as unknown as components['schemas']['SecurityEventStatus'],
                assigneeId: 'security-team',
                findings: [],
                resolution: 'Resolved from Anex web console',
              } as components['schemas']['UpdateSecurityEventRequest'] & { id: string })
              showSnackbar(t('Security event marked resolved.'))
              setSelected(null)
            }}
          >
            {t('Mark resolved')}
          </AppButton>
        }
      >
        {selected ? (
          <Stack spacing={2}>
            <StatusChip label={t(String(selected.risk))} tone={selected.risk === 'critical' ? 'error' : 'warning'} />
            <StatusChip label={t(String(selected.status))} />
            <Typography variant="body2">
              {t('Actor:')}
              {selected.actor}
            </Typography>
            <Typography variant="body2">
              {t('Organization:')}
              {selected.organization}
            </Typography>
            <Typography variant="body2">
              {t('Occurred:')}
              {formatDate(selected.occurredAt)}
            </Typography>
            <Typography variant="body2" color="text.secondary">
              {t(
                'Context is redacted. Full request and response content is not retained unless this event triggered an authorized security policy.',
              )}
            </Typography>
          </Stack>
        ) : null}
      </DetailDrawer>
      <AppDialog
        open={open}
        onClose={() => setOpen(false)}
        title={t('New security policy')}
        size="lg"
        actions={
          <>
            <AppButton color="inherit" onClick={() => setOpen(false)}>
              {t('Cancel')}
            </AppButton>
            <AppButton
              variant="contained"
              loading={createPolicy.isPending}
              onClick={async () => {
                await createPolicy.mutateAsync(
                  securityPolicyRequest({
                    name: policyName,
                    type: policyType,
                    classification,
                    zeroDataRetention: zeroRetention,
                    allowedSupplierIds: allowedSuppliers.split(',').map((value) => value.trim()).filter(Boolean),
                    blockedSupplierIds: blockedSuppliers.split(',').map((value) => value.trim()).filter(Boolean),
                  }),
                )
                showSnackbar(t('Security policy saved.'))
                setOpen(false)
                setPolicyName('')
              }}
            >
              {t('Save policy')}
            </AppButton>
          </>
        }
      >
        <Stack spacing={2.5} sx={{ pt: 1 }}>
          <AppTextField
            label={t('Policy name')}
            value={policyName}
            onChange={(event) => setPolicyName(event.target.value)}
            autoFocus
          />
          <AppSelect
            label={t('Policy type')}
            value={policyType}
            onChange={(event) => setPolicyType(event.target.value)}
            options={['egress', 'content', 'injection', 'tool-control', 'output-compliance'].map((value) => ({
              value,
              label: value.replaceAll('-', ' '),
            }))}
          />
          {policyType === 'egress' ? (
            <>
              <AppTextField
                label={t('Allowed supplier IDs')}
                value={allowedSuppliers}
                onChange={(event) => setAllowedSuppliers(event.target.value)}
                helperText={t('Comma-separated supplier IDs. Leave blank to allow all authorized suppliers.')}
              />
              <AppTextField
                label={t('Blocked supplier IDs')}
                value={blockedSuppliers}
                onChange={(event) => setBlockedSuppliers(event.target.value)}
                helperText={t('Comma-separated supplier IDs.')}
              />
            </>
          ) : null}
          <AppSelect
            label={t('Applies to')}
            value={classification}
            onChange={(event) => setClassification(event.target.value)}
            options={['Public', 'Internal', 'Confidential', 'Sensitive'].map((value) => ({
              value: value.toLowerCase(),
              label: value,
            }))}
          />
          <AppTextField label={t('Description')} multiline minRows={3} />
        </Stack>
      </AppDialog>
    </>
  )
}

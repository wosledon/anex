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

import { Link } from 'react-router-dom'
import Box from '@mui/material/Box'
import Grid from '@mui/material/Grid2'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { PageHeader } from '../../components/ui/PageHeader'
import { MetricRail } from '../../components/ui/MetricRail'
import { AppButton } from '../../components/ui/AppButton'
import { StatusChip } from '../../components/ui/StatusChip'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { useApiQuery } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { currency, formatDate, number } from '../../shared/format'
import type { EmployeeOverviewView } from '../../shared/api/view-models'
import { tokens } from '../../theme/tokens'
import { useI18n } from '../../shared/i18n'

export function EmployeeOverviewPage() {
  const { t } = useI18n()
  const { data, isLoading, isError, refetch } = useApiQuery<EmployeeOverviewView>(
    queryKeys.employee('overview'),
    '/api/v1/me',
  )
  if (isLoading) return <LoadingState label={t('Loading your workspace…')} />
  if (isError || !data) return <ErrorState onRetry={() => void refetch()} />

  return (
    <>
      <PageHeader
        title={t('Good afternoon, {name}', { name: data.name.split(' ')[0] })}
        description={t(
          '{organization} · Your personal AI workspace is ready. Company routing, upstream mappings and company costs stay private.',
          { organization: data.organization },
        )}
        actions={
          <AppButton component={Link} to="/employee/models" variant="contained">
            {t('Choose a model')}
          </AppButton>
        }
      />
      <MetricRail
        metrics={[
          { label: t('Tokens today'), value: number(data.metrics.tokensToday), detail: t('Personal usage only') },
          { label: t('Estimated cost today'), value: currency.format(data.metrics.costToday) },
          { label: t('Organization budget remaining'), value: `${data.metrics.budgetRemaining}%`, tone: 'positive' },
          { label: t('Available models'), value: data.metrics.availableModels, detail: t('Authorized company models') },
        ]}
      />
      <Grid container spacing={2.5} sx={{ mt: 2.5 }}>
        <Grid size={{ xs: 12, lg: 7 }}>
          <Panel
            title={t('Current session')}
            description={t('Short-lived credentials refresh automatically; no long-term Anex API key is required.')}
          >
            <Stack spacing={2}>
              <Stack direction="row" justifyContent="space-between">
                <Typography variant="body2" color="text.secondary">
                  {t('Client')}
                </Typography>
                <Typography variant="body2">{data.session.client}</Typography>
              </Stack>
              <Stack direction="row" justifyContent="space-between">
                <Typography variant="body2" color="text.secondary">
                  {t('Device')}
                </Typography>
                <Typography variant="body2">{data.session.device}</Typography>
              </Stack>
              <Stack direction="row" justifyContent="space-between">
                <Typography variant="body2" color="text.secondary">
                  {t('Status')}
                </Typography>
                <StatusChip label={t('active')} />
              </Stack>
              <Typography variant="caption" color="text.secondary">
                {data.session.status}
              </Typography>
              <AppButton component={Link} to="/employee/devices" size="small">
                {t('Manage devices')}
              </AppButton>
            </Stack>
          </Panel>
        </Grid>
        <Grid size={{ xs: 12, lg: 5 }}>
          <Panel
            title={t('Workspace context')}
            description={t('Only workspace ID, name and hashes are reported. Local paths are not uploaded.')}
            actions={<StatusChip label={data.workspace.status} />}
          >
            <Stack spacing={1.5}>
              <Typography variant="h3">{data.workspace.name}</Typography>
              <Typography variant="body2" color="text.secondary">
                {t('Project code:')}
                {data.workspace.projectCode}
              </Typography>
              <Typography variant="caption" color="text.secondary">
                {t('Last heartbeat:')}
                {formatDate(data.workspace.lastSeen)}
              </Typography>
              <AppButton component={Link} to="/employee/workspace" size="small">
                {t('Inspect workspace')}
              </AppButton>
            </Stack>
          </Panel>
        </Grid>
        <Grid size={{ xs: 12, lg: 7 }}>
          <Panel
            title={t('Frequently used models')}
            description={t('Company model capabilities and health are visible. Personal route details remain yours.')}
          >
            <Stack divider={<Box sx={{ borderBottom: 1, borderColor: 'divider' }} />}>
              {data.favoriteModels.map((model) => (
                <Stack
                  key={model.code}
                  direction="row"
                  justifyContent="space-between"
                  alignItems="center"
                  sx={{ py: 1.75 }}
                >
                  <Box>
                    <Typography variant="body2" fontWeight={600}>
                      {model.name}
                    </Typography>
                    <Typography
                      component="code"
                      variant="caption"
                      color="text.secondary"
                      sx={{ fontFamily: tokens.font.mono }}
                    >
                      {model.code}
                    </Typography>
                  </Box>
                  <AppButton component={Link} to={`/employee/models?model=${model.code}`} size="small">
                    {t('Open')}
                  </AppButton>
                </Stack>
              ))}
            </Stack>
          </Panel>
        </Grid>
        <Grid size={{ xs: 12, lg: 5 }}>
          <Panel
            title={t('Recent activity')}
            description={t('Model, prompt, SKILL and MCP metadata associated with your account.')}
          >
            <Stack spacing={2}>
              {data.recent.map((item) => (
                <Box key={item.traceId}>
                  <Stack direction="row" justifyContent="space-between" spacing={1}>
                    <Typography variant="body2">{item.resource}</Typography>
                    <StatusChip label={t(String(item.type))} tone="info" variant="outlined" />
                  </Stack>
                  <Typography variant="caption" color="text.secondary">
                    {formatDate(item.occurredAt)} · {item.traceId}
                  </Typography>
                </Box>
              ))}
            </Stack>
            <AppButton component={Link} to="/employee/usage" size="small" sx={{ mt: 3 }}>
              {t('View all usage')}
            </AppButton>
          </Panel>
        </Grid>
      </Grid>
    </>
  )
}

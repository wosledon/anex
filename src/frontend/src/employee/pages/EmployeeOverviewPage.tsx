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
// Modified for the cross-surface Anex console redesign (2026-12-20).
// Modified for the soot and lime console redesign (2026-12-23).
// Modified to localize fallback device labels without translating reported names (2026-12-31).

import { Link } from 'react-router-dom'
import { type ReactNode } from 'react'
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
import AutoAwesomeOutlinedIcon from '@mui/icons-material/AutoAwesomeOutlined'
import ArrowOutwardIcon from '@mui/icons-material/ArrowOutward'
import TerminalOutlinedIcon from '@mui/icons-material/TerminalOutlined'
import ShieldOutlinedIcon from '@mui/icons-material/ShieldOutlined'
import { useI18n } from '../../shared/i18n'
import { deviceLabel, sessionClientLabel } from '../../shared/device-labels'

function IconTile({ children }: { children: ReactNode }) {
  return (
    <Box
      sx={{
        width: 40,
        height: 40,
        display: 'grid',
        placeItems: 'center',
        flexShrink: 0,
        borderRadius: `${tokens.radius.medium}px`,
        bgcolor: tokens.color.accentSoft,
        color: 'primary.main',
      }}
      aria-hidden="true"
    >
      {children}
    </Box>
  )
}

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
        description={t('Your models, workspace and personal usage at a glance.')}
        meta={<Typography variant="body2" color="text.secondary">{data.organization}</Typography>}
        actions={<AppButton component={Link} to="/employee/help" variant="outlined" startIcon={<TerminalOutlinedIcon />}>{t('Connect your tools')}</AppButton>}
      />
      <Grid container spacing={2.5}>
        <Grid size={{ xs: 12, lg: 8 }}>
          <Panel
            sx={{ height: '100%', borderTop: 2, borderTopColor: 'primary.main' }}
            bodySx={{ p: { xs: 3, md: 4 }, color: 'text.primary' }}
          >
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={3} justifyContent="space-between" alignItems={{ sm: 'center' }} sx={{ height: '100%' }}>
              <Box sx={{ maxWidth: 520 }}>
                <Stack direction="row" spacing={1.5} alignItems="center" sx={{ mb: 2.5 }}>
                  <IconTile>
                    <AutoAwesomeOutlinedIcon sx={{ fontSize: 20 }} />
                  </IconTile>
                  <Typography
                    variant="caption"
                    sx={{ color: 'primary.main', fontFamily: tokens.font.mono, fontSize: 11, letterSpacing: '0.01em' }}
                  >
                    {t('Authorized company models')}
                  </Typography>
                </Stack>
                <Typography variant="h2" sx={{ color: 'text.primary' }}>{t('Start with a model')}</Typography>
                <Typography sx={{ color: 'text.secondary', mt: 1.5 }}>{t('Choose an authorized company model or continue with one you use often.')}</Typography>
                <AppButton component={Link} to="/employee/models" variant="contained" endIcon={<ArrowOutwardIcon />} sx={{ mt: 3 }}>{t('View model center')}</AppButton>
              </Box>
              <Stack spacing={1} sx={{ minWidth: { sm: 240 }, width: { xs: '100%', sm: 'auto' } }}>
                {data.favoriteModels.slice(0, 3).map((model) => (
                  <Box
                    key={model.code}
                    component={Link}
                    to={`/employee/models?model=${model.code}`}
                    sx={{
                      p: 1.5,
                      border: 1,
                      borderColor: 'divider',
                      borderRadius: `${tokens.radius.medium}px`,
                      color: 'inherit',
                      textDecoration: 'none',
                      display: 'block',
                      bgcolor: 'background.default',
                      transition: 'transform 150ms ease, border-color 150ms ease, background-color 150ms ease',
                      '&:hover': {
                        transform: 'translateY(-2px)',
                        borderColor: 'primary.main',
                        bgcolor: tokens.color.accentSoft,
                      },
                    }}
                  >
                    <Typography variant="body2" fontWeight={500}>{model.name}</Typography>
                    <Typography component="code" variant="caption" sx={{ fontFamily: tokens.font.mono, color: 'text.secondary' }}>{model.code}</Typography>
                  </Box>
                ))}
              </Stack>
            </Stack>
          </Panel>
        </Grid>
        <Grid size={{ xs: 12, lg: 4 }}>
          <Panel title={t('Workspace connected')} description={t('Only workspace ID, name and hashes are reported. Local paths are not uploaded.')} actions={<StatusChip label={data.workspace.status} />} sx={{ height: '100%' }}>
            <Typography variant="h2" sx={{ fontSize: 26 }}>{data.workspace.name}</Typography>
            <Typography variant="body2" color="text.secondary" sx={{ mt: 1 }}>{t('Project code:')} <Box component="code" sx={{ fontFamily: tokens.font.mono, color: 'text.primary' }}>{data.workspace.projectCode}</Box></Typography>
            <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mt: 3 }}>{t('Last heartbeat:')} {formatDate(data.workspace.lastSeen)}</Typography>
            <AppButton component={Link} to="/employee/workspace" size="small" variant="outlined" endIcon={<ArrowOutwardIcon />} sx={{ mt: 2 }}>{t('Inspect workspace')}</AppButton>
          </Panel>
        </Grid>
        <Grid size={{ xs: 12 }}>
          <Box sx={{ mt: 1 }}>
            <Typography variant="h3" component="h2" sx={{ mb: 1.5 }}>{t('Personal usage')}</Typography>
            <MetricRail metrics={[
              { label: t('Tokens today'), value: number(data.metrics.tokensToday), detail: t('Personal usage only') },
              { label: t('Estimated cost today'), value: currency.format(data.metrics.costToday) },
              { label: t('Organization budget remaining'), value: `${data.metrics.budgetRemaining}%`, tone: data.metrics.budgetRemaining < 20 ? 'warning' : 'positive' },
              { label: t('Available models'), value: data.metrics.availableModels, detail: t('Authorized company models') },
            ]} />
          </Box>
        </Grid>
        <Grid size={{ xs: 12, md: 6, lg: 4 }}>
          <Panel title={t('Connection & security')} description={t('Short-lived credentials are managed automatically on this device.')} sx={{ height: '100%' }}>
            <Stack direction="row" spacing={1.5} alignItems="center" sx={{ mb: 2.5 }}>
              <IconTile>
                <ShieldOutlinedIcon sx={{ fontSize: 20 }} />
              </IconTile>
              <Box sx={{ minWidth: 0 }}>
                <Typography variant="body2" fontWeight={500}>{data.session.client ? t(sessionClientLabel(data.session.client)) : t('Not reported')}</Typography>
                <Typography variant="caption" color="text.secondary">{data.session.client ? deviceLabel(data.session, t) : t('Not reported')}</Typography>
              </Box>
              <StatusChip label={data.session.client ? t('Active') : t('Not reported')} sx={{ ml: 'auto' }} />
            </Stack>
            <Typography variant="body2" color="text.secondary">{t(data.session.status)}</Typography>
            <AppButton component={Link} to="/employee/devices" size="small" variant="outlined" sx={{ mt: 2 }}>{t('Manage devices')}</AppButton>
          </Panel>
        </Grid>
        <Grid size={{ xs: 12, md: 6, lg: 4 }}>
          <Panel title={t('Continue in your tools')} description={t('Set up Anex Desktop, CLI or IDE integrations.')} sx={{ height: '100%' }}>
            <Stack direction="row" spacing={1.5} alignItems="center" sx={{ mb: 2.5 }}>
              <IconTile>
                <TerminalOutlinedIcon sx={{ fontSize: 20 }} />
              </IconTile>
              <Typography variant="body2" color="text.secondary">{t('Short-lived credentials refresh automatically; scoped API keys are optional for API clients.')}</Typography>
            </Stack>
            <AppButton component={Link} to="/employee/help" variant="outlined" endIcon={<ArrowOutwardIcon />}>{t('Open connection help')}</AppButton>
          </Panel>
        </Grid>
        <Grid size={{ xs: 12, lg: 4 }}>
          <Panel title={t('Recent activity')} description={t('Model, prompt, SKILL and MCP metadata associated with your account.')} sx={{ height: '100%' }}>
            <Stack spacing={2}>
              {data.recent.slice(0, 3).map((item) => (
                <Box key={item.traceId}>
                  <Stack direction="row" justifyContent="space-between" spacing={1}><Typography variant="body2">{item.resource}</Typography><StatusChip label={t(String(item.type))} tone="info" variant="outlined" /></Stack>
                  <Typography variant="caption" color="text.secondary">{formatDate(item.occurredAt)}</Typography>
                </Box>
              ))}
            </Stack>
            <AppButton component={Link} to="/employee/usage" size="small" variant="outlined" sx={{ mt: 2.5 }}>{t('View all usage')}</AppButton>
          </Panel>
        </Grid>
      </Grid>
    </>
  )
}

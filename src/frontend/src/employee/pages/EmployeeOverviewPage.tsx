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
import AutoAwesomeOutlinedIcon from '@mui/icons-material/AutoAwesomeOutlined'
import ArrowOutwardIcon from '@mui/icons-material/ArrowOutward'
import TerminalOutlinedIcon from '@mui/icons-material/TerminalOutlined'
import ShieldOutlinedIcon from '@mui/icons-material/ShieldOutlined'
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
        description={t('Your models, workspace and personal usage at a glance.')}
        meta={<Typography variant="body2" color="text.secondary">{data.organization}</Typography>}
        actions={<AppButton component={Link} to="/employee/help" variant="outlined" startIcon={<TerminalOutlinedIcon />}>{t('Connect your tools')}</AppButton>}
      />
      <Grid container spacing={2.5}>
        <Grid size={{ xs: 12, lg: 8 }}>
          <Panel sx={{ height: '100%', bgcolor: 'secondary.main', borderColor: 'secondary.main' }} bodySx={{ p: { xs: 3, md: 4 }, color: 'secondary.contrastText' }}>
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={3} justifyContent="space-between" alignItems={{ sm: 'center' }} sx={{ height: '100%' }}>
              <Box sx={{ maxWidth: 500 }}>
                <AutoAwesomeOutlinedIcon sx={{ color: 'primary.light', mb: 2, fontSize: 30 }} />
                <Typography variant="h2" sx={{ color: 'inherit' }}>{t('Start with a model')}</Typography>
                <Typography sx={{ color: 'secondary.contrastText', opacity: 0.7, mt: 1.5 }}>{t('Choose an authorized company model or continue with one you use often.')}</Typography>
                <AppButton component={Link} to="/employee/models" variant="contained" endIcon={<ArrowOutwardIcon />} sx={{ mt: 3 }}>{t('View model center')}</AppButton>
              </Box>
              <Stack spacing={1.25} sx={{ minWidth: { sm: 230 } }}>
                {data.favoriteModels.slice(0, 3).map((model) => (
                  <Box key={model.code} component={Link} to={`/employee/models?model=${model.code}`} sx={{ p: 1.5, border: 1, borderColor: 'secondary.light', borderRadius: `${tokens.radius.small}px`, color: 'inherit', textDecoration: 'none', display: 'block', '&:hover': { bgcolor: 'secondary.light' } }}>
                    <Typography variant="body2" fontWeight={600}>{model.name}</Typography>
                    <Typography component="code" variant="caption" sx={{ fontFamily: tokens.font.mono, opacity: 0.6 }}>{model.code}</Typography>
                  </Box>
                ))}
              </Stack>
            </Stack>
          </Panel>
        </Grid>
        <Grid size={{ xs: 12, lg: 4 }}>
          <Panel title={t('Workspace connected')} description={t('Only workspace ID, name and hashes are reported. Local paths are not uploaded.')} actions={<StatusChip label={data.workspace.status} />} sx={{ height: '100%' }}>
            <Typography variant="h2">{data.workspace.name}</Typography>
            <Typography variant="body2" color="text.secondary" sx={{ mt: 1 }}>{t('Project code:')} {data.workspace.projectCode}</Typography>
            <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mt: 3 }}>{t('Last heartbeat:')} {formatDate(data.workspace.lastSeen)}</Typography>
            <AppButton component={Link} to="/employee/workspace" size="small" endIcon={<ArrowOutwardIcon />} sx={{ mt: 2 }}>{t('Inspect workspace')}</AppButton>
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
              <ShieldOutlinedIcon color="primary" />
              <Box><Typography variant="body2" fontWeight={600}>{data.session.client}</Typography><Typography variant="caption" color="text.secondary">{data.session.device}</Typography></Box>
              <StatusChip label={t('active')} sx={{ ml: 'auto' }} />
            </Stack>
            <Typography variant="body2" color="text.secondary">{data.session.status}</Typography>
            <AppButton component={Link} to="/employee/devices" size="small" sx={{ mt: 2 }}>{t('Manage devices')}</AppButton>
          </Panel>
        </Grid>
        <Grid size={{ xs: 12, md: 6, lg: 4 }}>
          <Panel title={t('Continue in your tools')} description={t('Set up Anex Desktop, CLI or IDE integrations.')} sx={{ height: '100%' }}>
            <Stack direction="row" spacing={1.5} alignItems="center" sx={{ mb: 2.5 }}>
              <TerminalOutlinedIcon color="primary" />
              <Typography variant="body2">{t('Short-lived credentials refresh automatically; no long-term Anex API key is required.')}</Typography>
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
            <AppButton component={Link} to="/employee/usage" size="small" sx={{ mt: 2.5 }}>{t('View all usage')}</AppButton>
          </Panel>
        </Grid>
      </Grid>
    </>
  )
}

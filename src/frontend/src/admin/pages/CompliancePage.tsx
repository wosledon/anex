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
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { PageHeader } from '../../components/ui/PageHeader'
import { Panel } from '../../shared/components/Panel'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppButton } from '../../components/ui/AppButton'
import { StatusChip } from '../../components/ui/StatusChip'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import { complianceRequest } from '../../shared/api/payloads'

type Report = { name: string; period: string; status: string }
type ComplianceResponse = { reports: Report[] }

export function CompliancePage() {
  const { t } = useI18n()

  const [framework, setFramework] = useState('ISO 27001')
  const [period, setPeriod] = useState('Q4 2026')
  const { showSnackbar } = useSnackbar()
  const { data } = useApiQuery<ComplianceResponse>(
    queryKeys.admin('compliance'),
    '/api/v1/admin/security/compliance/report?standard=ISO27001',
  )
  const generate = useApiMutation<ReturnType<typeof complianceRequest>>({
    path: '/api/v1/admin/security/compliance/report',
    method: 'POST',
    invalidate: [queryKeys.admin('compliance')],
  })
  return (
    <>
      <PageHeader
        title={t('Compliance reports')}
        description={t('Generate access, change and policy evidence without exporting raw prompts or responses.')}
        actions={
          <AppButton
            variant="contained"
            loading={generate.isPending}
            onClick={async () => {
              await generate.mutateAsync(complianceRequest(framework, period))
              showSnackbar(t('{framework} report generated.', { framework }))
            }}
          >
            {t('Generate report')}
          </AppButton>
        }
      />
      <Panel title={t('Report scope')} bodySx={{ p: 2.5 }}>
        <Stack direction={{ xs: 'column', md: 'row' }} spacing={2}>
          <AppSelect
            label={t('Framework')}
            value={framework}
            onChange={(event) => setFramework(event.target.value)}
            options={['ISO 27001', 'SOC 2', 'MLPS'].map((value) => ({ value, label: value }))}
            sx={{ minWidth: 220 }}
          />
          <AppSelect
            label={t('Period')}
            value={period}
            onChange={(event) => setPeriod(event.target.value)}
            options={['Q4 2026', 'Q3 2026', '2026'].map((value) => ({ value, label: value }))}
            sx={{ minWidth: 180 }}
          />
        </Stack>
      </Panel>
      <Panel title={t('Available reports')} sx={{ mt: 2.5 }}>
        <Stack divider={<Typography component="div" sx={{ borderBottom: 1, borderColor: 'divider' }} />}>
          {data?.reports.map((report) => (
            <Stack key={report.name} direction="row" justifyContent="space-between" alignItems="center" sx={{ py: 2 }}>
              <Box>
                <Typography variant="body2" fontWeight={600}>
                  {report.name}
                </Typography>
                <Typography variant="caption" color="text.secondary">
                  {t(String(report.period))}
                </Typography>
              </Box>
              <Stack direction="row" spacing={2}>
                <StatusChip label={t(String(report.status))} />
                <AppButton size="small" onClick={() => showSnackbar(t('Report download prepared.'))}>
                  {t('Download')}
                </AppButton>
              </Stack>
            </Stack>
          ))}
        </Stack>
      </Panel>
    </>
  )
}

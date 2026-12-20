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

import Box from '@mui/material/Box'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppButton } from '../../components/ui/AppButton'
import { MetricRail } from '../../components/ui/MetricRail'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { useApiQuery } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { currency, downloadCsv, number, percent } from '../../shared/format'
import { useSnackbar } from '../../components/ui/SnackbarProvider'

type CostDetail = { id: string; model: string; calls: number; amount: number; share: number }
type CostResponse = { costs: CostDetail[]; period: { label: string } }

export function CostsPage() {
  const { t } = useI18n()

  const { data, isLoading, isError, refetch } = useApiQuery<CostResponse>(
    queryKeys.employee('costs'),
    '/api/v1/me/quotas',
  )
  const { showSnackbar } = useSnackbar()
  if (isLoading) return <LoadingState label={t('Loading personal cost details…')} />
  if (isError || !data) return <ErrorState onRetry={() => void refetch()} />
  const total = data.costs.reduce((sum, item) => sum + item.amount, 0)

  return (
    <>
      <PageHeader
        title={t('Personal cost details')}
        description={t(
          'Estimated model costs for {period}. Company cost, supplier pricing and organization-wide usage are not exposed.',
          { period: data.period.label },
        )}
        actions={
          <AppButton
            variant="outlined"
            onClick={() => {
              downloadCsv('my-anex-costs.csv', data.costs)
              showSnackbar(t('Personal costs exported.'))
            }}
          >
            {t('Export details')}
          </AppButton>
        }
      />
      <MetricRail
        metrics={[
          { label: t('Estimated total'), value: currency.format(total) },
          { label: t('Model calls'), value: data.costs.reduce((sum, item) => sum + item.calls, 0) },
          { label: t('Models used'), value: data.costs.length },
          { label: t('Calibration'), value: 'Real-time', detail: t('Supplier usage reconciliation') },
        ]}
      />
      <Panel title={t('Cost by model')} sx={{ mt: 2.5 }} bodySx={{ p: 0 }}>
        <Box component="table" sx={{ width: '100%', borderCollapse: 'collapse' }}>
          <Box component="thead" sx={{ bgcolor: 'background.default' }}>
            <Box component="tr">
              {['Model', 'Calls', 'Estimated cost', 'Share'].map((heading) => (
                <Box
                  component="th"
                  key={heading}
                  sx={{ p: 2, textAlign: 'left', borderBottom: 1, borderColor: 'divider' }}
                >
                  {heading}
                </Box>
              ))}
            </Box>
          </Box>
          <Box component="tbody">
            {data.costs.map((item) => (
              <Box component="tr" key={item.id} sx={{ borderBottom: 1, borderColor: 'divider' }}>
                <Box component="td" sx={{ p: 2 }}>
                  {item.model}
                </Box>
                <Box component="td" sx={{ p: 2 }}>
                  {number(item.calls)}
                </Box>
                <Box component="td" sx={{ p: 2 }}>
                  {currency.format(item.amount)}
                </Box>
                <Box component="td" sx={{ p: 2 }}>
                  {percent(item.share, 0)}
                </Box>
              </Box>
            ))}
          </Box>
        </Box>
      </Panel>
    </>
  )
}

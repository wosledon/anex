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
// Modified to space detail values (2026-12-30).
// Modified to open the exact source approval trace from personal activity (2026-12-31).
// Modified to share the source approval table and evidence drawer with scoped audits (2026-12-31).

import { Link, useSearchParams } from 'react-router-dom'
import { useI18n } from '../../shared/i18n'
import Stack from '@mui/material/Stack'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppButton } from '../../components/ui/AppButton'
import { ApprovalEventsTable } from '../../shared/components/ApprovalEventsTable'
import { useActivityPage, useActivityQuery } from '../../shared/components/useActivityQuery'
import { Panel } from '../../shared/components/Panel'
import type { ApprovalEventView, QueryPage } from '../../shared/api/view-models'

export function ApprovalEventsPage() {
  const { t } = useI18n()

  const [params] = useSearchParams()
  const traceId = params.get('traceId') ?? ''
  const activity = useActivityQuery('approvals')
  const page = useActivityPage<QueryPage<ApprovalEventView>>(activity)

  return (
    <>
      <PageHeader
        title={t('Tool approval events')}
        description={t(
          'These events are reported by your tools. Anex preserves the source approval chain but never creates, decides or notifies approvals.',
        )}
        actions={<Stack direction="row" spacing={1} useFlexGap flexWrap="wrap">
          {traceId ? <AppButton component={Link} to="/employee/approval-events" variant="outlined">{t('Show all approvals')}</AppButton> : null}
          <AppButton component={Link} to="/employee/usage" variant="outlined">{t('View usage records')}</AppButton>
        </Stack>}
      />
      <Panel title={t('Reported approval chain')} description={traceId ? `Trace ID: ${traceId}` : undefined}
        sx={{ '& .MuiTypography-root': { overflowWrap: 'anywhere' } }} bodySx={{ p: 2.5 }}>
        <ApprovalEventsTable activity={activity} page={page} />
      </Panel>
    </>
  )
}

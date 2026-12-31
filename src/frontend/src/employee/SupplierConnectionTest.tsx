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
// Modified to show personal supplier probe results and support a deliberate retry (2026-12-31).
// Modified to prevent duplicate probe submissions before the pending state renders (2026-12-31).

import { useRef } from 'react'
import Alert from '@mui/material/Alert'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { AppButton } from '../components/ui/AppButton'
import { AppDialog } from '../components/ui/AppDialog'
import type { components } from '../shared/api-schema'
import { useApiMutation } from '../shared/api/hooks'
import { queryKeys } from '../shared/api/queryKeys'
import { supplierProbeFailure } from '../shared/api/supplier-health'
import type { PersonalSupplierView } from '../shared/api/view-models'
import { useI18n } from '../shared/i18n'

export function SupplierConnectionTest({ supplier, onClose }: { supplier: PersonalSupplierView; onClose: () => void }) {
  const { t } = useI18n()
  const inFlight = useRef(false)
  const test = useApiMutation<{ id: string }, components['schemas']['SupplierHealthResponse']>({
    path: ({ id }) => `/api/v1/me/suppliers/${encodeURIComponent(id)}/test`,
    invalidate: [queryKeys.employee('suppliers'), queryKeys.employee('routes')],
  })
  const result = test.data
  const healthy = result?.healthy === true
  const latency = result?.latencyMilliseconds
  const run = () => {
    if (inFlight.current) return
    inFlight.current = true
    test.mutate({ id: supplier.id }, { onSettled: () => { inFlight.current = false } })
  }
  return (
    <AppDialog
      open
      onClose={onClose}
      dismissDisabled={test.isPending}
      title={t('Test {name}', { name: supplier.name })}
      description={t('A connection test uses the stored credential and does not reveal it.')}
      size="sm"
      actions={
        <>
          <AppButton color="inherit" onClick={onClose} disabled={test.isPending}>{t('Done')}</AppButton>
          <AppButton variant="contained" loading={test.isPending} loadingLabel={t('Testing…')} onClick={run}>
            {test.isError || test.data ? t('Test again') : t('Run test')}
          </AppButton>
        </>
      }
    >
      <Stack spacing={2} aria-live="polite" aria-busy={test.isPending}>
        <Typography variant="body2" color="text.secondary">
          {t('Anex requests the model list without sending prompts or workspace content. This does not run a model.')}
        </Typography>
        {test.isError ? <Alert severity="error">{t('Unable to run the connection test. Please try again.')}</Alert> : null}
        {result ? (
          <Alert severity={healthy ? 'success' : 'error'}>
            {healthy ? t('Supplier connection test passed.') : t(supplierProbeFailure(result))}
            {latency != null && Number.isFinite(Number(latency)) && Number(latency) >= 0
              ? ` · ${t('Response time: {ms} ms', { ms: Number(latency) })}` : null}
          </Alert>
        ) : null}
      </Stack>
    </AppDialog>
  )
}

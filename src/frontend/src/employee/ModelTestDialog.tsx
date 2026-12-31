// Copyright 2026 Anex contributors
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
// Modified to keep test results transient and link directly to the recorded trace (2026-12-31).

import { useRef } from 'react'
import { Link } from 'react-router-dom'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import Alert from '@mui/material/Alert'
import AlertTitle from '@mui/material/AlertTitle'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { AppButton } from '../components/ui/AppButton'
import { AppDialog } from '../components/ui/AppDialog'
import { StatusChip } from '../components/ui/StatusChip'
import { ApiError, apiRequest } from '../shared/api/client'
import { queryKeys } from '../shared/api/queryKeys'
import type { EmployeeModelView } from '../shared/api/view-models'
import { DetailField } from '../shared/components/DetailField'
import { number } from '../shared/format'
import { localeTag, useI18n } from '../shared/i18n'
import { tokens } from '../theme/tokens'
import { modelProtocolLabel, modelReadiness } from './model-center'
import {
  employeeModelTestRequest,
  modelTestFailure,
  modelTestOutputLimit,
  modelTestTimeoutMs,
  newModelTraceId,
  readinessPrompt,
  rerankSamples,
  retrievalSample,
  summarizeModelTest,
  UnexpectedTestResult,
} from './model-test'

export function ModelTestDialog({ model, onClose }: { model: EmployeeModelView; onClose: () => void }) {
  const { t, locale } = useI18n()
  const sampleNumber = new Intl.NumberFormat(localeTag(locale), { maximumSignificantDigits: 4 })
  const client = useQueryClient()
  const inFlight = useRef(false)
  const request = employeeModelTestRequest(model)
  const protocolLabel = modelProtocolLabel(model)
  const readiness = modelReadiness(model)
  const generative = model.protocol !== 'embeddings' && model.protocol !== 'rerank'
  const test = useMutation({
    retry: false,
    gcTime: 0,
    mutationFn: async (traceId: string) => {
      const start = performance.now()
      const payload = request ? await apiRequest<unknown>(request.path, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          'X-Trace-Id': traceId,
          ...(model.protocol === 'anthropic' ? { 'anthropic-version': '2023-06-01' } : {}),
        },
        body: JSON.stringify(request.body),
        signal: AbortSignal.timeout(modelTestTimeoutMs),
      }) : undefined
      const result = summarizeModelTest(model.protocol, payload)
      if (!result) throw new UnexpectedTestResult()
      return { ...result, duration: Math.round(performance.now() - start) }
    },
    onSettled: () => {
      inFlight.current = false
      for (const resource of ['usage', 'quotas', 'overview', 'models']) {
        void client.invalidateQueries({ queryKey: queryKeys.employee(resource) })
      }
    },
  })
  const run = () => {
    if (inFlight.current || !request || !readiness.canTest) return
    inFlight.current = true
    test.mutate(newModelTraceId())
  }
  const result = test.data
  const output = result?.output
  const usage = result?.usage
  const usageText = [
    usage?.input != null ? t('{count} input', { count: number(usage.input) }) : '',
    usage?.output != null ? t('{count} output', { count: number(usage.output) }) : '',
    usage?.total != null ? t('{count} total', { count: number(usage.total) }) : '',
  ].filter(Boolean).join(' · ')
  const reportedTrace = test.error instanceof ApiError ? test.error.traceId : undefined
  const traceId = reportedTrace && /^[0-9A-HJKMNP-TV-Z]{26}$/i.test(reportedTrace) ? reportedTrace : test.variables

  return (
    <AppDialog
      open
      size="sm"
      title={t('Test {name}', { name: model.name })}
      description={t(
        'The test request counts toward your personal token quota and estimated cost. It does not expose company routing.',
      )}
      onClose={() => { if (!inFlight.current) onClose() }}
      dismissDisabled={test.isPending}
      actions={
        <>
          <AppButton color="inherit" disabled={test.isPending} onClick={onClose}>
            {result || test.isError ? t('Done') : t('Cancel')}
          </AppButton>
          <AppButton
            variant="contained"
            disabled={!readiness.canTest}
            loading={test.isPending}
            loadingLabel={t('Testing…')}
            onClick={run}
          >
            {result || test.isError ? t('Test again') : t('Run test')}
          </AppButton>
        </>
      }
    >
      <Stack spacing={2} aria-live="polite" aria-busy={test.isPending} sx={{ overflowWrap: 'anywhere' }}>
        <Stack direction="row" spacing={1} alignItems="center" useFlexGap flexWrap="wrap">
          {protocolLabel ? <StatusChip label={protocolLabel} tone="info" /> : null}
          <Typography component="code" variant="caption" sx={{ fontFamily: tokens.font.mono }}>{model.code}</Typography>
        </Stack>
        <DetailField label={generative ? 'Prompt:' : model.protocol === 'rerank' ? 'Query:' : 'Text to embed:'}>
          {t(generative ? readinessPrompt : retrievalSample)}
        </DetailField>
        {model.protocol === 'rerank' ? (
          <DetailField label="Documents:">{rerankSamples.map((item) => t(item)).join(' · ')}</DetailField>
        ) : null}
        <Typography variant="body2" color="text.secondary">
          {generative
            ? t('One non-streaming request, up to {count} output tokens. The result disappears when you close this dialog.', { count: modelTestOutputLimit })
            : t('Only this fixed sample is sent. The result disappears when you close this dialog.')}
        </Typography>
        {readiness.detail ? <Alert severity={readiness.canTest ? 'warning' : 'error'}>{t(readiness.detail)}</Alert> : null}
        {test.isPending ? <Alert severity="info">{t('Waiting for the model. Keep this dialog open.')}</Alert> : null}
        {test.isError ? <Alert severity="error">{t(modelTestFailure(test.error))}</Alert> : null}
        {output ? (
          <Alert severity={result?.truncated ? 'warning' : 'success'}>
            <AlertTitle>{result?.truncated ? t('The model returned limited output.') : t('Test request completed successfully.')}</AlertTitle>
            {output.kind === 'text' ? output.text : null}
            {output.kind === 'embedding' ? t('{count} dimensions · first values: {values}', {
              count: number(output.dimensions), values: output.values.map((value) => sampleNumber.format(value)).join(', '),
            }) : null}
            {output.kind === 'rerank' ? t('Top document: #{index} · relevance score {score}', {
              index: number(output.index + 1), score: sampleNumber.format(output.score),
            }) : null}
          </Alert>
        ) : null}
        {result?.truncated ? (
          <Typography variant="caption" color="text.secondary">{t('Preview shortened. The output limit may have been reached.')}</Typography>
        ) : null}
        {result ? (
          <Typography variant="body2" color="text.secondary">
            {t('Response time: {ms} ms', { ms: number(result.duration) })}
            <br />
            {t('Token usage:')} {usageText || t('Not reported')}
          </Typography>
        ) : null}
        {traceId ? (
          <Stack spacing={1}>
            <DetailField label="Trace ID:">
              <Box component="code" sx={{ display: 'block', fontFamily: tokens.font.mono }}>{traceId}</Box>
            </DetailField>
            {!test.isPending ? (
              <AppButton component={Link} to={`/employee/usage?traceId=${encodeURIComponent(traceId)}`} onClick={onClose}
                variant="text" size="small" sx={{ alignSelf: 'flex-start' }}>
                {t('View usage records')}
              </AppButton>
            ) : null}
          </Stack>
        ) : null}
      </Stack>
    </AppDialog>
  )
}

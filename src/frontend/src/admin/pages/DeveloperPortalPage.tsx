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
// Modified for the mind-map routing hierarchy (2026-12-23).
// Modified to add scoped API key authentication (2026-12-23).
// Modified to keep developer tabs reachable on narrow screens (2026-12-29).
// Modified to space detail values (2026-12-30).
import { useI18n } from '../../shared/i18n'

import { useState } from 'react'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import Tabs from '@mui/material/Tabs'
import Tab from '@mui/material/Tab'
import Box from '@mui/material/Box'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppButton } from '../../components/ui/AppButton'
import { AppTextField } from '../../components/ui/AppTextField'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppDataGrid, type GridColDef } from '../../components/ui/AppDataGrid'
import { StatusChip } from '../../components/ui/StatusChip'
import { MetricRail } from '../../components/ui/MetricRail'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { DetailField } from '../../shared/components/DetailField'
import { CodeBlock } from '../../shared/components/CodeBlock'
import { ApiKeysPanel } from '../../shared/components/ApiKeysPanel'
import { useApiQuery } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { apiRequest } from '../../shared/api/client'
import { portalTestRequest } from '../../shared/api/payloads'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import { formatDate } from '../../shared/format'
import type { CallView, EmployeeModelView } from '../../shared/api/view-models'
import { tokens } from '../../theme/tokens'

type PortalResponse = {
  commands: string[]
  protocols: { name: string; path: string }[]
  models: EmployeeModelView[]
  workload: { name: string; owner: string; quota: string; auth: string }
  calls: CallView[]
}

export function DeveloperPortalPage() {
  const { t } = useI18n()

  const [tab, setTab] = useState('start')
  const [model, setModel] = useState('aurora-4.1')
  const [protocol, setProtocol] = useState('openai')
  const [prompt, setPrompt] = useState('Summarize the current incident and list the next three actions.')
  const [response, setResponse] = useState('')
  const [testing, setTesting] = useState(false)
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<PortalResponse>(
    queryKeys.admin('developer-portal'),
    '/api/v1/admin/developer-portal',
  )
  const columns: GridColDef<CallView>[] = [
    { field: 'occurredAt', headerName: t('Time'), width: 170, valueFormatter: (value) => formatDate(String(value)) },
    { field: 'actor', headerName: t('Workload'), width: 220 },
    { field: 'model', headerName: t('Model'), width: 180 },
    {
      field: 'status',
      headerName: t('Status'),
      width: 120,
      renderCell: ({ value }) => <StatusChip label={t(String(value))} />,
    },
    { field: 'tokens', headerName: t('Tokens'), width: 120, type: 'number' },
    {
      field: 'latency',
      headerName: t('Latency'),
      width: 120,
      type: 'number',
      valueFormatter: (value) => `${value} ms`,
    },
    { field: 'traceId', headerName: t('Trace ID'), width: 180 },
  ]

  if (isLoading) return <LoadingState label={t('Loading developer portal…')} />
  if (isError || !data) return <ErrorState onRetry={() => void refetch()} />

  return (
    <>
      <PageHeader
        title={t('Developer portal')}
        description={t(
          'Native OpenAI, OpenAI Responses and Anthropic Messages interfaces for authenticated developers and workload owners. Protocols are never converted into one another.',
        )}
        actions={
          <AppButton
            component="a"
            href={`${import.meta.env.VITE_API_BASE_URL ?? ''}/openapi/v1.json`}
            target="_blank"
            variant="outlined"
          >
            {t('Open OpenAPI document')}
          </AppButton>
        }
      />
      <Tabs
        value={tab}
        onChange={(_event, value) => setTab(value)}
        variant="scrollable"
        allowScrollButtonsMobile
        aria-label={t('Developer portal sections')}
        sx={{ mb: 2.5 }}
      >
        <Tab label={t('Get started')} value="start" />
        <Tab label={t('Models')} value="models" />
        <Tab label={t('Request tester')} value="test" />
        <Tab label={t('API keys')} value="keys" />
        <Tab label={t('My workload calls')} value="calls" />
      </Tabs>
      {tab === 'start' ? (
        <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', lg: '1.1fr 1fr' }, gap: 2.5 }}>
          <Panel
            title={t('Connect a client')}
            description={t(
              'Use company SSO for interactive clients and workload identity, mTLS or scoped API keys for services.',
            )}
          >
            <Stack spacing={2.5}>
              <CodeBlock
                language="bash"
                code={`anex login\nanex connect copilot\n# or\nanex connect zcode\n\nanex status\nanex doctor`}
              />
              <Typography variant="body2" color="text.secondary">
                {t(
                  'Do not write short-lived tokens to logs or configuration. The local connector listens only on 127.0.0.1 and injects credentials automatically.',
                )}
              </Typography>
            </Stack>
          </Panel>
          <Stack spacing={2.5}>
            <Panel title={t('Native protocol endpoints')}>
              {data.protocols.map((protocol) => (
                <Stack key={protocol.path} direction="row" justifyContent="space-between" sx={{ py: 1 }}>
                  <Typography variant="body2">{protocol.name}</Typography>
                  <Typography component="code" sx={{ fontFamily: tokens.font.mono }}>
                    {protocol.path}
                  </Typography>
                </Stack>
              ))}
            </Panel>
            <Panel title={t('Workload identity')}>
              <MetricRail
                dense
                variant="plain"
                metrics={[
                  { label: t('Identity'), value: data.workload.name, detail: data.workload.auth },
                  { label: t('Quota'), value: data.workload.quota },
                ]}
              />
              <DetailField label="Owner:" color="text.secondary" sx={{ mt: 2 }}>
                {data.workload.owner}
                {t('. Workload identity, mTLS, short-lived tokens and scoped API keys are supported.')}
              </DetailField>
            </Panel>
          </Stack>
        </Box>
      ) : null}
      {tab === 'models' ? (
        <Panel
          title={t('Authorized model catalog')}
          description={t(
            'Capabilities are returned for the authenticated identity. Company route mappings and upstream details are not exposed.',
          )}
          bodySx={{ p: 2.5 }}
        >
          <AppDataGrid
            rows={data.models}
            columns={[
              { field: 'name', headerName: t('Model'), width: 220 },
              { field: 'code', headerName: t('Code'), width: 200 },
              {
                field: 'capabilities',
                headerName: t('Capabilities'),
                width: 340,
                renderCell: ({ value }) => (value as string[]).join(', '),
              },
              { field: 'contextLength', headerName: t('Context'), width: 140, type: 'number' },
              {
                field: 'health',
                headerName: t('Health'),
                width: 130,
                renderCell: ({ value }) => <StatusChip label={t(String(value))} />,
              },
            ]}
          />
        </Panel>
      ) : null}
      {tab === 'test' ? (
        <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', lg: '1fr 1fr' }, gap: 2.5 }}>
          <Panel
            title={t('Request tester')}
            description={t('This test uses the authenticated developer identity and counts against workload quota.')}
            bodySx={{ p: 2.5 }}
          >
            <Stack spacing={2.5}>
              <AppSelect
                label={t('Model')}
                value={model}
                onChange={(event) => setModel(event.target.value)}
                options={data.models.map((item) => ({ value: item.code, label: item.name }))}
              />
              <AppSelect
                label={t('Protocol')}
                value={protocol}
                onChange={(event) => setProtocol(event.target.value)}
                options={[
                  { value: 'openai', label: t('OpenAI Chat Completions') },
                  { value: 'responses', label: t('OpenAI Responses') },
                  { value: 'anthropic', label: t('Anthropic Messages') },
                ]}
              />
              <AppTextField
                label={t('Prompt')}
                value={prompt}
                onChange={(event) => setPrompt(event.target.value)}
                multiline
                minRows={5}
              />
              <AppButton
                variant="contained"
                loading={testing}
                onClick={async () => {
                  setTesting(true)
                  try {
                    if (import.meta.env.VITE_API_MODE === 'live') {
                      const request = portalTestRequest(protocol, model, prompt)
                      const result = await apiRequest<unknown>(request.path, {
                        method: 'POST',
                        body: JSON.stringify(request.body),
                      })
                      setResponse(JSON.stringify(result, null, 2))
                      showSnackbar(t('Test request completed.'))
                    } else {
                      const demoResponse =
                        protocol === 'anthropic'
                          ? {
                              id: 'msg_demo_01',
                              type: 'message',
                              role: 'assistant',
                              model,
                              content: [{ type: 'text', text: 'Demo response: review the incident timeline, assign an owner, and verify recovery.' }],
                              stop_reason: 'end_turn',
                              usage: { input_tokens: 18, output_tokens: 24 },
                            }
                          : protocol === 'responses'
                            ? {
                                id: 'resp_demo_01',
                                object: 'response',
                                model,
                                status: 'completed',
                                output_text: 'Demo response: review the incident timeline, assign an owner, and verify recovery.',
                                usage: { input_tokens: 18, output_tokens: 24 },
                              }
                            : {
                                id: 'chatcmpl-demo-01',
                                object: 'chat.completion',
                                model,
                                choices: [{ index: 0, message: { role: 'assistant', content: 'Demo response: review the incident timeline, assign an owner, and verify recovery.' }, finish_reason: 'stop' }],
                                usage: { prompt_tokens: 18, completion_tokens: 24, total_tokens: 42 },
                              }
                      setResponse(JSON.stringify(demoResponse, null, 2))
                      showSnackbar(t('Demo test request completed.'))
                    }
                  } catch (error) {
                    showSnackbar(error instanceof Error ? error.message : t('Test request failed.'), 'error')
                  } finally {
                    setTesting(false)
                  }
                }}
              >
                {t('Send test request')}
              </AppButton>
            </Stack>
          </Panel>
          <Panel
            title={t('Response')}
            description={t('Response bodies follow the selected native protocol.')}
            bodySx={{ p: 2.5 }}
          >
            {response ? (
              <CodeBlock code={response} language="json" />
            ) : (
              <Typography color="text.secondary">
                {t('Send a request to inspect the native response shape and Trace ID.')}
              </Typography>
            )}
          </Panel>
        </Box>
      ) : null}
      {tab === 'keys' ? <ApiKeysPanel /> : null}
      {tab === 'calls' ? (
        <Panel
          title={t('My workload calls')}
          description={t('Service calls use workload identity and service logs, not the employee event envelope.')}
          bodySx={{ p: 2.5 }}
        >
          <AppDataGrid rows={data.calls} columns={columns} />
        </Panel>
      ) : null}
    </>
  )
}

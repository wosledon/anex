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
// Modified for the soot and lime console redesign (2026-12-23).
// Modified to localize setup guidance and handle clipboard failures (2026-12-29).
// Modified to connect help tabs to accessible tab panels and align FAQ headings (2026-12-30).
import { useI18n } from '../../shared/i18n'

import { useState } from 'react'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import Tabs from '@mui/material/Tabs'
import Tab from '@mui/material/Tab'
import Accordion from '@mui/material/Accordion'
import AccordionSummary from '@mui/material/AccordionSummary'
import AccordionDetails from '@mui/material/AccordionDetails'
import ExpandMoreIcon from '@mui/icons-material/ExpandMore'
import { PageHeader } from '../../components/ui/PageHeader'
import { Panel } from '../../shared/components/Panel'
import { CodeBlock } from '../../shared/components/CodeBlock'
import { AppButton } from '../../components/ui/AppButton'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import { copyTextToClipboard } from '../../shared/clipboard'

export function HelpPage() {
  const { t } = useI18n()
  const guides = [
    {
      id: 'desktop',
      title: t('Anex Desktop'),
      steps: [
        'Install and open Anex Desktop.',
        'Sign in with your company account and complete MFA.',
        'Review account, device and token status.',
        'Configure Copilot CLI, ZCode or your IDE plugin.',
        'Start the local connector or run diagnostics.',
      ],
      code: 'Open Anex Desktop → Company sign-in → Connect a client',
    },
    {
      id: 'cli',
      title: t('Code CLI'),
      steps: [
        'Install Anex CLI.',
        'Run anex login and complete company MFA.',
        'Run anex connect copilot.',
        'Keep the connector running for automatic token refresh.',
      ],
      code: 'anex login\nanex connect copilot\nanex status',
    },
    {
      id: 'agent',
      title: t('Desktop Agent'),
      steps: [
        'Open the desktop Agent.',
        'Choose company login.',
        'Complete MFA and return to the application.',
        'Confirm the device session.',
      ],
      code: 'Company login → MFA → Return to Agent',
    },
    {
      id: 'ide',
      title: t('IDE plugin'),
      steps: [
        'Install the Anex IDE plugin.',
        'Open the sign-in panel.',
        'Complete company authentication.',
        'Choose an authorized company model.',
      ],
      code: 'IDE → Anex → Sign in with company account',
    },
    {
      id: 'zcode',
      title: t('ZCode'),
      steps: [
        'Run anex login.',
        'Run anex workspace init in your project.',
        'Run anex connect zcode.',
        'Use http://127.0.0.1:8787/v1 with the random per-session connector credential.',
        'Send the credential in the X-Anex-Connector-Key header. It has no upstream Anex identity privileges.',
      ],
      code: 'anex login\nanex workspace init\nanex connect zcode',
    },
  ]

  const [tab, setTab] = useState('desktop')
  const { showSnackbar } = useSnackbar()
  const guide = guides.find((item) => item.id === tab) ?? guides[0]
  const faqs = [
    [
      'Do I need an API key?',
      'No for interactive tools and Anex CLI: they use short-lived company credentials. If you call Anex from an API client or script, you can create a scoped API key in API keys. It is shown once, stored as a hash and can be revoked at any time.',
    ],
    [
      'Will my token expire?',
      'Access tokens default to 15 minutes and refresh automatically. Refresh tokens rotate on every use. If a session is revoked, sign in again.',
    ],
    [
      'Do I need to sign in again on a new device?',
      'Yes. Each device has its own session. Review active devices and sign out any device you no longer use.',
    ],
    [
      'What if my device is lost?',
      'Open Login devices on a trusted device and sign out other sessions. Contact your administrator if you cannot access your account.',
    ],
    [
      'Does Anex decide tool approvals?',
      'No. Your tool owns the approval. Anex records the approval event and its integrity metadata.',
    ],
  ]

  return (
    <>
      <PageHeader
        title={t('Connect & help')}
        description={t(
          'Employee setup for Anex Desktop, Anex CLI, Code CLI, desktop Agent, IDE plugins and ZCode. Administrative API guidance lives in the developer portal.',
        )}
      />
      <Tabs
        value={tab}
        onChange={(_event, value) => setTab(value)}
        variant="scrollable"
        allowScrollButtonsMobile
        aria-label={t('Client setup guides')}
        sx={{ mb: 2.5 }}
      >
        {guides.map((item) => (
          <Tab
            key={item.id}
            id={`help-tab-${item.id}`}
            aria-controls={`help-panel-${item.id}`}
            label={item.title}
            value={item.id}
          />
        ))}
      </Tabs>
      <Box
        role="tabpanel"
        id={`help-panel-${guide.id}`}
        aria-labelledby={`help-tab-${guide.id}`}
        tabIndex={0}
        sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', lg: '1fr 1fr' }, gap: 2.5 }}
      >
        <Panel title={t('Connect {client}', { client: guide.title })} description={t('Follow these steps in order.')}>
          <Stack spacing={2}>
            {guide.steps.map((step, index) => (
              <Stack key={step} direction="row" spacing={1.5} alignItems="flex-start">
                <Box
                  sx={{
                    width: 24,
                    height: 24,
                    borderRadius: '50%',
                    bgcolor: 'background.default',
                    color: 'primary.main',
                    border: 1,
                    borderColor: 'divider',
                    display: 'grid',
                    placeItems: 'center',
                    flexShrink: 0,
                  }}
                >
                  <Typography variant="caption">{index + 1}</Typography>
                </Box>
                <Typography variant="body2">{t(step)}</Typography>
              </Stack>
            ))}
          </Stack>
        </Panel>
        <Panel title={t('Commands and configuration')} bodySx={{ p: 2.5 }}>
          <CodeBlock code={t(guide.code)} />
          <AppButton
            size="small"
            sx={{ mt: 2 }}
            onClick={() => {
              void copyTextToClipboard(t(guide.code)).then((copied) => {
                showSnackbar(
                  copied ? t('Setup instructions copied.') : t('Unable to copy. Select the text and copy it manually.'),
                  copied ? 'success' : 'error',
                )
              })
            }}
          >
            {t('Copy instructions')}
          </AppButton>
          <Typography variant="body2" color="text.secondary" sx={{ mt: 2 }}>
            {t(
              'The local connector listens only on 127.0.0.1. Never copy short-lived tokens into logs or configuration files.',
            )}
          </Typography>
        </Panel>
      </Box>
      <Panel title={t('Common questions')} sx={{ mt: 2.5 }} bodySx={{ p: { xs: 1.5, md: 2.5 } }}>
        {faqs.map(([question, answer]) => (
          <Accordion key={question} disableGutters elevation={0} sx={{ borderBottom: 1, borderColor: 'divider' }}>
            <AccordionSummary
              expandIcon={<ExpandMoreIcon />}
              aria-controls={`faq-${question.replaceAll(' ', '-')}`}
              id={`faq-${question.replaceAll(' ', '-')}`}
            >
              <Typography variant="h4" component="h3">{t(question)}</Typography>
            </AccordionSummary>
            <AccordionDetails>
              <Typography variant="body2" color="text.secondary">
                {t(answer)}
              </Typography>
            </AccordionDetails>
          </Accordion>
        ))}
      </Panel>
    </>
  )
}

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

import { type ReactNode } from 'react'
import Stack from '@mui/material/Stack'
import Box from '@mui/material/Box'
import Typography from '@mui/material/Typography'
import CircularProgress from '@mui/material/CircularProgress'
import Alert from '@mui/material/Alert'
import { AppButton } from './AppButton'
import { useI18n } from '../../shared/i18n'

export function LoadingState({ label = 'Loading current data…' }: { label?: string }) {
  const { t } = useI18n()
  return (
    <Stack direction="row" spacing={1.5} alignItems="center" role="status" sx={{ py: 6, justifyContent: 'center' }}>
      <CircularProgress size={20} />
      <Typography color="text.secondary">{t(label)}</Typography>
    </Stack>
  )
}

export function ErrorState({ title = 'This view could not be loaded', detail, onRetry }: { title?: string; detail?: string; onRetry?: () => void }) {
  const { t } = useI18n()
  return (
    <Alert
      severity="error"
      action={onRetry ? <AppButton color="inherit" size="small" onClick={onRetry}>Try again</AppButton> : null}
      sx={{ py: 2 }}
    >
      <strong>{t(title)}</strong>
      {detail ? <div>{t(detail)}</div> : null}
    </Alert>
  )
}

export function EmptyState({ title, detail, action }: { title: string; detail?: string; action?: ReactNode }) {
  const { t } = useI18n()
  return (
    <Stack spacing={1} alignItems="center" sx={{ py: 7, px: 3, textAlign: 'center' }} role="status">
      <Box sx={{ width: 36, height: 4, bgcolor: 'primary.main', borderRadius: 1 }} aria-hidden="true" />
      <Typography variant="h3">{t(title)}</Typography>
      {detail ? <Typography color="text.secondary" sx={{ maxWidth: 520 }}>{t(detail)}</Typography> : null}
      {action}
    </Stack>
  )
}

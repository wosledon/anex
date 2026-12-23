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

import { type ReactNode } from 'react'
import Stack from '@mui/material/Stack'
import Box from '@mui/material/Box'
import Typography from '@mui/material/Typography'
import CircularProgress from '@mui/material/CircularProgress'
import Alert from '@mui/material/Alert'
import { AppButton } from './AppButton'
import { useI18n } from '../../shared/i18n'
import { tokens } from '../../theme/tokens'

export function LoadingState({ label = 'Loading current data…' }: { label?: string }) {
  const { t } = useI18n()
  return (
    <Stack
      direction="row"
      spacing={1.5}
      alignItems="center"
      role="status"
      sx={{ py: 8, justifyContent: 'center', minHeight: 180 }}
    >
      <CircularProgress size={20} />
      <Typography color="text.secondary">{t(label)}</Typography>
    </Stack>
  )
}

export function ErrorState({
  title = 'This view could not be loaded',
  detail,
  onRetry,
}: {
  title?: string
  detail?: string
  onRetry?: () => void
}) {
  const { t } = useI18n()
  return (
    <Alert
      severity="error"
      variant="outlined"
      action={
        onRetry ? (
          <AppButton color="inherit" size="small" onClick={onRetry}>
            {t('Try again')}
          </AppButton>
        ) : null
      }
      sx={{
        py: 2,
        borderRadius: `${tokens.radius.large}px`,
        bgcolor: 'background.paper',
      }}
    >
      <strong>{t(title)}</strong>
      {detail ? <div>{t(detail)}</div> : null}
    </Alert>
  )
}

export function EmptyState({
  title,
  detail,
  action,
  compact = false,
}: {
  title: string
  detail?: string
  action?: ReactNode
  compact?: boolean
}) {
  const { t } = useI18n()
  return (
    <Stack
      spacing={compact ? 0.75 : 1.25}
      alignItems="center"
      sx={{
        py: compact ? 2.5 : 7,
        px: compact ? 1.5 : 3,
        textAlign: 'center',
        minHeight: compact ? 0 : 220,
        border: compact ? 0 : `1px solid ${tokens.color.line}`,
        borderRadius: compact ? 0 : `${tokens.radius.large}px`,
        bgcolor: compact ? 'transparent' : 'background.paper',
      }}
      role="status"
    >
      {compact ? null : (
        <Box
          sx={{
            width: 32,
            height: 4,
            bgcolor: 'primary.main',
            borderRadius: 999,
          }}
          aria-hidden="true"
        />
      )}
      <Typography variant="h3">{t(title)}</Typography>
      {detail ? (
        <Typography color="text.secondary" sx={{ maxWidth: 520 }}>
          {t(detail)}
        </Typography>
      ) : null}
      {action}
    </Stack>
  )
}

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
// Modified for the soot and lime console redesign (2026-12-23).
// Modified to center status chips and action buttons in panel headers (2026-12-23).
// Modified to keep panel header actions from shrinking and wrapping (2026-12-23).
// Modified to support compact activity headers without losing the mobile action (2026-12-31).

import { type ReactNode } from 'react'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { useI18n } from '../i18n'
import { tokens } from '../../theme/tokens'

export function Panel({
  title,
  description,
  actions,
  inlineActions = false,
  children,
  sx,
  bodySx,
  variant = 'default',
}: {
  title?: string
  description?: string
  actions?: ReactNode
  inlineActions?: boolean
  children: ReactNode
  sx?: object
  bodySx?: object
  variant?: 'default' | 'accent' | 'muted'
}) {
  const { t } = useI18n()
  return (
    <Box
      sx={{
        border: 1,
        borderColor: 'divider',
        borderRadius: `${tokens.radius.large}px`,
        bgcolor: variant === 'muted' ? 'background.default' : 'background.paper',
        boxShadow: tokens.shadow.card,
        overflow: 'hidden',
        minWidth: 0,
        display: 'flex',
        flexDirection: 'column',
        ...sx,
      }}
    >
      {title || actions ? (
        <Stack
          direction={inlineActions ? 'row' : { xs: 'column', sm: 'row' }}
          justifyContent="space-between"
          alignItems={inlineActions ? 'center' : { sm: 'center' }}
          spacing={1.5}
          sx={{
            px: { xs: 2, sm: 2.5, md: 3 },
            py: 2.25,
            borderBottom: 1,
            borderColor: 'divider',
          }}
        >
          <Box sx={{ minWidth: 0, flex: 1 }}>
            {title ? (
              <Typography variant="h3" component="h2">
                {t(title)}
              </Typography>
            ) : null}
            {description ? (
              <Typography variant="body2" color="text.secondary" sx={{ mt: 0.5, maxWidth: 760 }}>
                {t(description)}
              </Typography>
            ) : null}
          </Box>
          {actions ? (
            <Stack
              direction="row"
              spacing={1}
              useFlexGap
              flexWrap="wrap"
              alignItems="center"
              justifyContent={{ xs: 'flex-start', sm: 'flex-end' }}
              sx={{ flexShrink: 0 }}
            >
              {actions}
            </Stack>
          ) : null}
        </Stack>
      ) : null}
      <Box sx={{ p: bodySx ? undefined : { xs: 2, sm: 2.5, md: 3 }, flexGrow: 1, minWidth: 0, ...bodySx }}>{children}</Box>
    </Box>
  )
}

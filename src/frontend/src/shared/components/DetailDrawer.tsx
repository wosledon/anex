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
// Modified for organization and user CRUD (2026-12-23).
// Modified to name detail dialogs and keep long identifiers clear of the close control (2026-12-31).

import { useId, useLayoutEffect, useRef, type ReactNode } from 'react'
import Box from '@mui/material/Box'
import Drawer from '@mui/material/Drawer'
import IconButton from '@mui/material/IconButton'
import Typography from '@mui/material/Typography'
import Stack from '@mui/material/Stack'
import CloseIcon from '@mui/icons-material/Close'
import { useI18n } from '../i18n'

export function DetailDrawer({
  open,
  title,
  subtitle,
  onClose,
  children,
  actions,
}: {
  open: boolean
  title: string
  subtitle?: string
  onClose: () => void
  children: ReactNode
  actions?: ReactNode
}) {
  const { t } = useI18n()
  const titleId = useId()
  const subtitleId = useId()
  const opener = useRef<HTMLElement | null>(null)
  useLayoutEffect(() => {
    if (open) opener.current = document.activeElement instanceof HTMLElement ? document.activeElement : null
  }, [open])

  return (
    <Drawer
      anchor="right"
      open={open}
      onClose={onClose}
      disableRestoreFocus
      slotProps={{
        transition: {
          onExited: () => {
            if (opener.current?.isConnected) opener.current.focus({ preventScroll: true })
            opener.current = null
          },
        },
      }}
      PaperProps={{
        role: 'dialog',
        'aria-modal': true,
        'aria-labelledby': titleId,
        'aria-describedby': subtitle ? subtitleId : undefined,
        sx: { width: { xs: '100%', sm: 500 }, p: 3, overflowY: 'auto', overflowWrap: 'anywhere' },
      }}
    >
      <Stack direction="row" justifyContent="space-between" alignItems="flex-start" spacing={2} sx={{ mb: 3 }}>
        <Box sx={{ minWidth: 0 }}>
          <Typography id={titleId} variant="h2" component="h2">
            {t(title)}
          </Typography>
          {subtitle ? (
            <Typography id={subtitleId} color="text.secondary" variant="body2" sx={{ mt: 0.5 }}>
              {subtitle}
            </Typography>
          ) : null}
        </Box>
        <IconButton onClick={onClose} aria-label={t('Close')} sx={{ flexShrink: 0 }}>
          <CloseIcon />
        </IconButton>
      </Stack>
      {children}
      {actions ? (
        <Stack direction="row" spacing={1} flexWrap="wrap" useFlexGap justifyContent="flex-end" sx={{ mt: 4, rowGap: 1 }}>
          {actions}
        </Stack>
      ) : null}
    </Drawer>
  )
}

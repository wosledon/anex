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
// Modified for the responsive dialog system (2026-12-23).
// Modified to prevent accidental dismissal during critical dialog flows (2026-12-29).

import { useId, type ReactNode } from 'react'
import Dialog, { type DialogProps } from '@mui/material/Dialog'
import DialogTitle from '@mui/material/DialogTitle'
import DialogContent from '@mui/material/DialogContent'
import DialogActions from '@mui/material/DialogActions'
import Box from '@mui/material/Box'
import IconButton from '@mui/material/IconButton'
import Typography from '@mui/material/Typography'
import CloseIcon from '@mui/icons-material/Close'
import { useI18n } from '../../shared/i18n'
import { tokens } from '../../theme/tokens'

export type AppDialogSize = 'xs' | 'sm' | 'md' | 'lg' | 'xl'

const dialogWidths: Record<AppDialogSize, number> = {
  xs: 440,
  sm: 600,
  md: 800,
  lg: 960,
  xl: 1120,
}

export type AppDialogProps = Omit<DialogProps, 'title' | 'children' | 'maxWidth' | 'fullWidth'> & {
  title: string
  children?: ReactNode
  actions?: ReactNode
  description?: string
  size?: AppDialogSize
  dismissDisabled?: boolean
}

export function AppDialog({
  title,
  description,
  children,
  actions,
  onClose,
  size = 'md',
  dismissDisabled = false,
  disableEscapeKeyDown,
  PaperProps,
  ...props
}: AppDialogProps) {
  const { t } = useI18n()
  const titleId = useId()
  const descriptionId = useId()
  const handleClose: NonNullable<DialogProps['onClose']> = (event, reason) => {
    if (!dismissDisabled) onClose?.(event, reason)
  }
  return (
    <Dialog
      {...props}
      fullWidth
      maxWidth={false}
      disableEscapeKeyDown={dismissDisabled || disableEscapeKeyDown}
      onClose={handleClose}
      aria-labelledby={titleId}
      aria-describedby={description ? descriptionId : undefined}
      PaperProps={{
        ...PaperProps,
        sx: [
          {
            width: '100%',
            maxWidth: dialogWidths[size],
            maxHeight: { xs: 'calc(100dvh - 24px)', sm: 'calc(100dvh - 64px)' },
            m: { xs: 1.5, sm: 4 },
            display: 'flex',
            flexDirection: 'column',
            overflow: 'hidden',
            borderRadius: `${tokens.radius.xl}px`,
            border: 1,
            borderColor: 'divider',
            bgcolor: 'background.paper',
            boxShadow: tokens.shadow.menu,
          },
          ...(Array.isArray(PaperProps?.sx) ? PaperProps.sx : [PaperProps?.sx]),
        ],
      }}
    >
      <Box
        sx={{
          position: 'relative',
          flexShrink: 0,
          px: { xs: 2.25, sm: 3.25 },
          pt: { xs: 2.25, sm: 2.75 },
          pb: { xs: 1.75, sm: 2 },
          pr: { xs: 7, sm: 7.5 },
          borderBottom: 1,
          borderColor: 'divider',
        }}
      >
        <DialogTitle
          id={titleId}
          component="h2"
          sx={{
            m: 0,
            p: 0,
            fontSize: { xs: 19, sm: 21 },
            fontWeight: 600,
            lineHeight: 1.25,
            letterSpacing: '-0.02em',
            color: 'text.primary',
          }}
        >
          {t(title)}
        </DialogTitle>
        {description ? (
          <Typography
            id={descriptionId}
            variant="body2"
            color="text.secondary"
            sx={{ mt: 0.75, pr: 1, maxWidth: 680 }}
          >
            {t(description)}
          </Typography>
        ) : null}
        <IconButton
          aria-label={t('Close')}
          disabled={dismissDisabled}
          onClick={(event) => handleClose(event, 'escapeKeyDown')}
          sx={{ position: 'absolute', right: { xs: 10, sm: 16 }, top: { xs: 10, sm: 14 } }}
        >
          <CloseIcon fontSize="small" />
        </IconButton>
      </Box>
      <DialogContent
        sx={{
          flex: 1,
          minHeight: 0,
          overflowY: 'auto',
          px: { xs: 2.25, sm: 3.25 },
          py: { xs: 2.25, sm: 2.75 },
          '&.MuiDialogContent-root.MuiDialogContent-root': {
            pt: { xs: 2.25, sm: 2.75 },
          },
        }}
      >
        {children}
      </DialogContent>
      {actions ? (
        <DialogActions
          sx={{
            flexShrink: 0,
            flexDirection: { xs: 'column-reverse', sm: 'row' },
            alignItems: { xs: 'stretch', sm: 'center' },
            justifyContent: 'flex-end',
            gap: 1,
            m: 0,
            px: { xs: 2.25, sm: 3.25 },
            py: 2,
            borderTop: 1,
            borderColor: 'divider',
            '& > :not(style) ~ :not(style)': { ml: 0 },
            '& .MuiButton-root': { minWidth: { sm: 96 } },
          }}
        >
          {actions}
        </DialogActions>
      ) : null}
    </Dialog>
  )
}

export default AppDialog

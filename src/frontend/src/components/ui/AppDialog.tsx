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

import { useId, type ReactNode } from 'react'
import Dialog, { type DialogProps } from '@mui/material/Dialog'
import DialogTitle from '@mui/material/DialogTitle'
import DialogContent from '@mui/material/DialogContent'
import DialogActions from '@mui/material/DialogActions'
import IconButton from '@mui/material/IconButton'
import Typography from '@mui/material/Typography'
import CloseIcon from '@mui/icons-material/Close'
import { useI18n } from '../../shared/i18n'

export type AppDialogProps = Omit<DialogProps, 'title' | 'children'> & {
  title: string
  children?: ReactNode
  actions?: ReactNode
  description?: string
}

export function AppDialog({ title, description, children, actions, onClose, ...props }: AppDialogProps) {
  const { t } = useI18n()
  const titleId = useId()
  const descriptionId = useId()
  return (
    <Dialog
      {...props}
      onClose={onClose}
      aria-labelledby={titleId}
      aria-describedby={description ? descriptionId : undefined}
    >
      <DialogTitle id={titleId} sx={{ pr: 6 }}>
        {t(title)}
        <IconButton
          aria-label={t('Close')}
          onClick={() => onClose?.({}, 'escapeKeyDown')}
          sx={{ position: 'absolute', right: 12, top: 12 }}
        >
          <CloseIcon fontSize="small" />
        </IconButton>
      </DialogTitle>
      <DialogContent sx={{ px: 3, pb: description ? 1 : 3 }}>
        {description ? (
          <Typography id={descriptionId} variant="body2" color="text.secondary" sx={{ mb: 2 }}>
            {t(description)}
          </Typography>
        ) : null}
        {children}
      </DialogContent>
      {actions ? <DialogActions sx={{ px: 3, pb: 2.5 }}>{actions}</DialogActions> : null}
    </Dialog>
  )
}

export default AppDialog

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
// Modified for the responsive dialog system (2026-12-23).
// Modified to prevent dismissal while a confirmed action is pending (2026-12-29).
// Modified to support context-specific cancel labels for unsaved changes (2026-12-29).
// Modified to keep recoverable action failures inside the confirmation dialog (2026-12-31).

import Alert from '@mui/material/Alert'
import { AppDialog } from '../../components/ui/AppDialog'
import { AppButton } from '../../components/ui/AppButton'
import { useI18n } from '../i18n'

export function ConfirmDialog({
  open,
  title,
  description,
  confirmLabel = 'Confirm',
  cancelLabel = 'Cancel',
  tone = 'primary',
  loading,
  error,
  onConfirm,
  onClose,
}: {
  open: boolean
  title: string
  description: string
  error?: string
  confirmLabel?: string
  cancelLabel?: string
  tone?: 'primary' | 'error'
  loading?: boolean
  onConfirm: () => void
  onClose: () => void
}) {
  const { t } = useI18n()
  return (
    <AppDialog
      open={open}
      onClose={onClose}
      dismissDisabled={loading}
      title={t(title)}
      description={t(description)}
      size="xs"
      actions={
        <>
          <AppButton color="inherit" onClick={onClose} disabled={loading}>
            {t(cancelLabel)}
          </AppButton>
          <AppButton color={tone} variant="contained" loading={loading} onClick={onConfirm}>
            {t(confirmLabel)}
          </AppButton>
        </>
      }
    >
      {error ? <Alert severity="error">{t(error)}</Alert> : null}
    </AppDialog>
  )
}

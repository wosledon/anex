/* eslint-disable react-refresh/only-export-components */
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

import { createContext, useCallback, useContext, useMemo, useState, type ReactNode } from 'react'
import Snackbar from '@mui/material/Snackbar'
import Alert, { type AlertColor } from '@mui/material/Alert'
import { useI18n } from '../../shared/i18n'

type SnackbarMessage = { message: string; severity: AlertColor }
type SnackbarContextValue = { showSnackbar: (message: string, severity?: AlertColor) => void }

const SnackbarContext = createContext<SnackbarContextValue | null>(null)

export function SnackbarProvider({ children }: { children: ReactNode }) {
  const { t } = useI18n()
  const [message, setMessage] = useState<SnackbarMessage | null>(null)
  const showSnackbar = useCallback(
    (next: string, severity: AlertColor = 'success') => setMessage({ message: next, severity }),
    [],
  )

  const value = useMemo(() => ({ showSnackbar }), [showSnackbar])

  return (
    <SnackbarContext.Provider value={value}>
      {children}
      <Snackbar
        open={Boolean(message)}
        autoHideDuration={4500}
        onClose={() => setMessage(null)}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'right' }}
      >
        <Alert severity={message?.severity} onClose={() => setMessage(null)} variant="filled" sx={{ width: '100%' }}>
          {message ? t(message.message) : null}
        </Alert>
      </Snackbar>
    </SnackbarContext.Provider>
  )
}

export function useOptionalSnackbar() {
  return useContext(SnackbarContext)
}

export function useSnackbar() {
  const context = useOptionalSnackbar()
  if (!context) throw new Error('useSnackbar must be used within SnackbarProvider')
  return context
}

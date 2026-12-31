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
// Modified to forward router state when rendering a button as a link (2026-12-31).
// Modified to retain duplicate-click protection throughout async handlers (2026-12-31).

import { forwardRef, useState, type MouseEvent, type ReactNode } from 'react'
import Button, { type ButtonProps } from '@mui/material/Button'
import CircularProgress from '@mui/material/CircularProgress'
import { useI18n } from '../../shared/i18n'
import { useOptionalSnackbar } from './SnackbarProvider'

export type AppButtonProps = ButtonProps & {
  loading?: boolean
  loadingLabel?: ReactNode
  preserveFocusWhileLoading?: boolean
  to?: string
  state?: unknown
  href?: string
  target?: string
}

export const AppButton = forwardRef<HTMLButtonElement, AppButtonProps>(function AppButton(
  { loading = false, loadingLabel = 'Working…', preserveFocusWhileLoading, disabled, children, startIcon, onClick, ...props },
  ref,
) {
  const { t } = useI18n()
  const snackbar = useOptionalSnackbar()
  const [pending, setPending] = useState(false)
  const busy = loading || pending
  const keepFocus = preserveFocusWhileLoading && loading && !disabled
  const handleClick = async (event: MouseEvent<HTMLButtonElement>) => {
    if (!onClick || disabled || busy) return
    const result: unknown = onClick(event)
    if (!result || typeof (result as PromiseLike<unknown>).then !== 'function') return
    setPending(true)
    try {
      await result
    } catch (error) {
      if (!snackbar) throw error
      snackbar.showSnackbar(
        error instanceof Error ? error.message : t('The action could not be completed. Please try again.'),
        'error',
      )
    } finally {
      setPending(false)
    }
  }
  return (
    <Button
      {...(keepFocus && { 'aria-disabled': true })}
      {...props}
      onClick={handleClick}
      ref={ref}
      disabled={keepFocus ? false : disabled || busy}
      aria-busy={busy || undefined}
      startIcon={busy ? <CircularProgress color="inherit" size={16} /> : startIcon}
    >
      {loading
        ? typeof loadingLabel === 'string'
          ? t(loadingLabel)
          : loadingLabel
        : typeof children === 'string'
          ? t(children)
          : children}
    </Button>
  )
})

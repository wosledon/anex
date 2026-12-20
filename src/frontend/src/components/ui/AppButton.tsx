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

import { forwardRef, type ReactNode } from 'react'
import Button, { type ButtonProps } from '@mui/material/Button'
import CircularProgress from '@mui/material/CircularProgress'
import { useI18n } from '../../shared/i18n'

export type AppButtonProps = ButtonProps & {
  loading?: boolean
  loadingLabel?: ReactNode
  to?: string
  href?: string
  target?: string
}

export const AppButton = forwardRef<HTMLButtonElement, AppButtonProps>(function AppButton(
  { loading = false, loadingLabel = 'Working…', disabled, children, startIcon, ...props },
  ref,
) {
  const { t } = useI18n()
  return (
    <Button
      {...props}
      ref={ref}
      disabled={disabled || loading}
      aria-busy={loading || undefined}
      startIcon={loading ? <CircularProgress color="inherit" size={16} /> : startIcon}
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

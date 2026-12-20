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

import { forwardRef } from 'react'
import TextField, { type TextFieldProps } from '@mui/material/TextField'
import { useI18n } from '../../shared/i18n'

export type AppTextFieldProps = TextFieldProps

export const AppTextField = forwardRef<HTMLDivElement, AppTextFieldProps>(function AppTextField(
  { label, helperText, placeholder, ...props },
  ref,
) {
  const { t } = useI18n()
  return (
    <TextField
      {...props}
      ref={ref}
      label={typeof label === 'string' ? t(label) : label}
      helperText={typeof helperText === 'string' ? t(helperText) : helperText}
      placeholder={typeof placeholder === 'string' ? t(placeholder) : placeholder}
    />
  )
})

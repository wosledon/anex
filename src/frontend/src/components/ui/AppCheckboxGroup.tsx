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
// Modified to associate group labels, errors, and invalid-focus semantics (2026-12-29).

import { forwardRef, useId, type ReactNode } from 'react'
import FormControl, { type FormControlProps } from '@mui/material/FormControl'
import FormLabel from '@mui/material/FormLabel'
import FormGroup from '@mui/material/FormGroup'
import FormControlLabel from '@mui/material/FormControlLabel'
import Checkbox from '@mui/material/Checkbox'
import FormHelperText from '@mui/material/FormHelperText'
import { useI18n } from '../../shared/i18n'

export type AppCheckboxOption = { value: string; label: ReactNode; disabled?: boolean }

export type AppCheckboxGroupProps = Omit<FormControlProps, 'children' | 'onChange'> & {
  label?: ReactNode
  helperText?: ReactNode
  error?: boolean
  options: AppCheckboxOption[]
  value: string[]
  onChange: (values: string[]) => void
  name?: string
}

export const AppCheckboxGroup = forwardRef<HTMLDivElement, AppCheckboxGroupProps>(function AppCheckboxGroup(
  { label, helperText, error, options, value, onChange, name, ...props },
  ref,
) {
  const { t } = useI18n()
  const labelId = useId()
  const helperId = useId()
  return (
    <FormControl
      {...props}
      ref={ref}
      error={error}
      fullWidth
      role="group"
      tabIndex={-1}
      aria-labelledby={label ? labelId : undefined}
      aria-describedby={helperText ? helperId : undefined}
      aria-invalid={error || undefined}
    >
      {label ? <FormLabel id={labelId}>{typeof label === 'string' ? t(label) : label}</FormLabel> : null}
      <FormGroup row>
        {options.map((option) => (
          <FormControlLabel
            key={option.value}
            control={
              <Checkbox
                inputProps={{
                  'aria-describedby': helperText ? helperId : undefined,
                  'aria-invalid': error || undefined,
                }}
                checked={value.includes(option.value)}
                onChange={(_event, checked) =>
                  onChange(checked ? [...value, option.value] : value.filter((item) => item !== option.value))
                }
              />
            }
            label={typeof option.label === 'string' ? t(option.label) : option.label}
            disabled={option.disabled}
            name={name}
          />
        ))}
      </FormGroup>
      {helperText ? (
        <FormHelperText id={helperId}>{typeof helperText === 'string' ? t(helperText) : helperText}</FormHelperText>
      ) : null}
    </FormControl>
  )
})

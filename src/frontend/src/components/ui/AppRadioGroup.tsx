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
// Modified to forward row layout to the radio group instead of the form control (2026-12-31).

import { forwardRef, type ReactNode } from 'react'
import FormControl, { type FormControlProps } from '@mui/material/FormControl'
import FormLabel from '@mui/material/FormLabel'
import RadioGroup, { type RadioGroupProps } from '@mui/material/RadioGroup'
import FormControlLabel from '@mui/material/FormControlLabel'
import Radio from '@mui/material/Radio'
import FormHelperText from '@mui/material/FormHelperText'
import { useI18n } from '../../shared/i18n'

export type AppRadioOption = { value: string; label: ReactNode; disabled?: boolean }

export type AppRadioGroupProps = Omit<RadioGroupProps, 'onChange'> &
  Omit<FormControlProps, 'children' | 'onChange'> & {
    label?: ReactNode
    helperText?: ReactNode
    error?: boolean
    options: AppRadioOption[]
    onChange: (value: string) => void
  }

export const AppRadioGroup = forwardRef<HTMLDivElement, AppRadioGroupProps>(function AppRadioGroup(
  { label, helperText, error, options, onChange, value, row, ...props },
  ref,
) {
  const { t } = useI18n()
  return (
    <FormControl {...props} ref={ref} error={error} fullWidth>
      {label ? <FormLabel>{typeof label === 'string' ? t(label) : label}</FormLabel> : null}
      <RadioGroup row={row} value={value ?? ''} onChange={(_event, next) => onChange(next)} name={props.name}
        sx={row ? { flexWrap: 'wrap', columnGap: 2 } : undefined}>
        {options.map((option) => (
          <FormControlLabel
            key={option.value}
            value={option.value}
            label={typeof option.label === 'string' ? t(option.label) : option.label}
            control={<Radio />}
            disabled={option.disabled}
          />
        ))}
      </RadioGroup>
      {helperText ? (
        <FormHelperText>{typeof helperText === 'string' ? t(helperText) : helperText}</FormHelperText>
      ) : null}
    </FormControl>
  )
})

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
import Switch, { type SwitchProps } from '@mui/material/Switch'
import FormControlLabel from '@mui/material/FormControlLabel'
import { useI18n } from '../../shared/i18n'

export type AppSwitchProps = Omit<SwitchProps, 'checked' | 'onChange'> & {
  checked: boolean
  onChange: (checked: boolean) => void
  label?: ReactNode
  labelPlacement?: 'start' | 'end' | 'top' | 'bottom'
}

export const AppSwitch = forwardRef<HTMLButtonElement, AppSwitchProps>(function AppSwitch(
  { checked, onChange, label, labelPlacement = 'end', inputProps, ...props },
  ref,
) {
  const { t } = useI18n()
  const control = (
    <Switch
      {...props}
      ref={ref}
      checked={checked}
      onChange={(_event, value) => onChange(value)}
      slotProps={{ input: inputProps }}
    />
  )
  return label ? (
    <FormControlLabel
      control={control}
      label={typeof label === 'string' ? t(label) : label}
      labelPlacement={labelPlacement}
    />
  ) : (
    control
  )
})

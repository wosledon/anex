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
// Modified to provide touch-sized select options on narrow screens (2026-12-29).
// Modified to keep selected values separate from accessible field names (2026-12-31).

import { forwardRef, useId, type ReactNode } from 'react'
import TextField, { type TextFieldProps } from '@mui/material/TextField'
import MenuItem from '@mui/material/MenuItem'
import { useI18n } from '../../shared/i18n'
import { tokens } from '../../theme/tokens'

export type AppSelectOption = {
  value: string
  label: ReactNode
  disabled?: boolean
}

export type AppSelectProps = Omit<TextFieldProps, 'select' | 'children'> & {
  options: AppSelectOption[]
  placeholder?: string
}

export const AppSelect = forwardRef<HTMLDivElement, AppSelectProps>(function AppSelect(
  { options, placeholder, SelectProps, ...props },
  ref,
) {
  const { t } = useI18n()
  const generatedId = useId()
  const id = props.id ?? generatedId
  const labelId = SelectProps?.labelId ?? (props.label ? `${id}-label` : undefined)
  const menuListSx = SelectProps?.MenuProps?.MenuListProps?.sx
  const menuListStyles = Array.isArray(menuListSx) ? menuListSx : [menuListSx]
  return (
    <TextField
      {...props}
      id={id}
      ref={ref}
      select
      SelectProps={{
        ...SelectProps,
        labelId,
        SelectDisplayProps: labelId
          ? { ...SelectProps?.SelectDisplayProps, 'aria-labelledby': labelId }
          : SelectProps?.SelectDisplayProps,
        MenuProps: {
          ...SelectProps?.MenuProps,
          MenuListProps: {
            ...SelectProps?.MenuProps?.MenuListProps,
            dense: true,
            sx: [{ py: 0.5 }, ...menuListStyles],
          },
        },
      }}
      label={typeof props.label === 'string' ? t(props.label) : props.label}
      helperText={typeof props.helperText === 'string' ? t(props.helperText) : props.helperText}
    >
      {placeholder ? (
        <MenuItem value="" disabled dense sx={{ minHeight: { xs: tokens.buttonHeightLarge, md: tokens.controlHeightSmall } }}>
          {typeof placeholder === 'string' ? t(placeholder) : placeholder}
        </MenuItem>
      ) : null}
      {options.map((option) => (
        <MenuItem key={option.value} value={option.value} disabled={option.disabled} dense sx={{ minHeight: { xs: tokens.buttonHeightLarge, md: tokens.controlHeightSmall } }}>
          {typeof option.label === 'string' ? t(option.label) : option.label}
        </MenuItem>
      ))}
    </TextField>
  )
})

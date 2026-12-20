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

import { type ReactNode } from 'react'
import Stack from '@mui/material/Stack'
import { AppTextField } from '../../components/ui/AppTextField'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppButton } from '../../components/ui/AppButton'
import { useI18n } from '../i18n'

export type SelectFilter = {
  name: string
  label: string
  value: string
  options: { value: string; label: string }[]
  onChange: (value: string) => void
}

export function FilterBar({
  search,
  searchLabel,
  onSearchChange,
  filters,
  actions,
}: {
  search?: string
  searchLabel?: string
  onSearchChange?: (value: string) => void
  filters?: SelectFilter[]
  actions?: ReactNode
}) {
  const { t } = useI18n()
  return (
    <Stack direction={{ xs: 'column', md: 'row' }} spacing={1.5} sx={{ alignItems: { md: 'center' } }}>
      {onSearchChange ? (
        <AppTextField
          value={search ?? ''}
          onChange={(event) => onSearchChange(event.target.value)}
          label={t(searchLabel ?? t('Search'))}
          sx={{ minWidth: 240 }}
        />
      ) : null}
      {filters?.map((filter) => (
        <AppSelect
          key={filter.name}
          label={t(filter.label)}
          value={filter.value}
          onChange={(event) => filter.onChange(event.target.value)}
          options={filter.options.map((option) => ({ ...option, label: t(option.label) }))}
          sx={{ minWidth: 168 }}
        />
      ))}
      <Stack direction="row" spacing={1} sx={{ ml: { md: 'auto' } }} flexWrap="wrap">
        {actions}
        {onSearchChange || filters?.length ? (
          <AppButton
            variant="text"
            color="inherit"
            onClick={() => {
              onSearchChange?.('')
              filters?.forEach((filter) => filter.onChange(''))
            }}
          >
            {t('Reset')}
          </AppButton>
        ) : null}
      </Stack>
    </Stack>
  )
}

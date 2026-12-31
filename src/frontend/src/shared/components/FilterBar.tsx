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
// Modified for the cross-surface Anex console redesign (2026-12-20).
// Modified to prevent narrow-screen filter columns from overflowing (2026-12-29).
// Modified to prevent mobile filter fields from stretching over the results (2026-12-30).
// Modified to allow atomic reset of URL-backed filters (2026-12-31).
// Modified to preserve user-provided organization labels while translating system copy (2026-12-31).
// Modified to give empty filters explicit labels and flexible sizing (2026-12-31).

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
  options: { value: string; label: ReactNode }[]
  emptyLabel?: string
  width?: number
  onChange: (value: string) => void
}

export function FilterBar({
  search,
  searchLabel,
  onSearchChange,
  filters,
  actions,
  onReset,
  compact = false,
}: {
  compact?: boolean
  search?: string
  searchLabel?: string
  onSearchChange?: (value: string) => void
  filters?: SelectFilter[]
  actions?: ReactNode
  onReset?: () => void
}) {
  const { t } = useI18n()
  const hasActiveFilters = Boolean(search) || Boolean(filters?.some((filter) => Boolean(filter.value)))
  return (
    <Stack
      direction={{ xs: 'column', sm: 'row' }}
      flexWrap={{ xs: 'nowrap', sm: 'wrap' }}
      spacing={1.5}
      sx={{
        alignItems: { sm: 'center' },
        '& > .MuiFormControl-root': { flexShrink: 0 },
        '& > .MuiFormControl-root:first-of-type': {
          flexGrow: { xs: 0, sm: 1 },
          flexBasis: { xs: 'auto', sm: 280 },
        },
        ...(compact ? {
          '@media (max-width: 599.95px)': {
            display: 'grid', gridTemplateColumns: 'minmax(0, 1fr)', rowGap: 1.5,
            '& > .MuiStack-root': { gridColumn: '1 / -1' },
          },
          '@media (min-width: 380px) and (max-width: 599.95px)': {
            gridTemplateColumns: 'repeat(2, minmax(0, 1fr))', columnGap: 2,
            '& > .MuiFormControl-root:nth-of-type(4):last-of-type': { gridColumn: '1 / -1' },
          },
        } : {}),
      }}
    >
      {onSearchChange ? (
        <AppTextField
          value={search ?? ''}
          onChange={(event) => onSearchChange(event.target.value)}
          label={t(searchLabel ?? t('Search'))}
          fullWidth={false}
          sx={{ width: { xs: '100%', sm: 'auto' }, minWidth: { sm: 240 }, gridColumn: compact ? '1 / -1' : undefined }}
        />
      ) : null}
      {filters?.map((filter) => (
        <AppSelect
          key={filter.name}
          label={t(filter.label)}
          value={filter.value}
          onChange={(event) => filter.onChange(event.target.value)}
          options={filter.emptyLabel && !filter.options.some((option) => option.value === '')
            ? [{ value: '', label: filter.emptyLabel }, ...filter.options]
            : filter.options}
          fullWidth={false}
          sx={{ width: { xs: '100%', sm: filter.width ?? 148 }, minWidth: 0 }}
        />
      ))}
      <Stack direction="row" spacing={1} alignItems="center" sx={{ ml: { md: 0 }, flexShrink: 0, alignSelf: { sm: 'flex-end' } }} flexWrap="wrap">
        {actions}
        {onSearchChange || filters?.length ? (
          <AppButton
            variant="text"
            color="inherit"
            disabled={!hasActiveFilters}
            onClick={() => {
              if (onReset) return onReset()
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

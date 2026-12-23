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
// Modified for the soot and lime console redesign (2026-12-23).

import { type ReactNode } from 'react'
import Stack from '@mui/material/Stack'
import Box from '@mui/material/Box'
import Typography from '@mui/material/Typography'
import { useI18n } from '../../shared/i18n'

export type PageHeaderProps = {
  title: string
  description?: string
  actions?: ReactNode
  meta?: ReactNode
}

export function PageHeader({ title, description, actions, meta }: PageHeaderProps) {
  const { t } = useI18n()
  return (
    <Stack
      direction={{ xs: 'column', md: 'row' }}
      justifyContent="space-between"
      alignItems={{ md: 'flex-end' }}
      spacing={2}
      sx={{ mb: { xs: 3, md: 4 } }}
    >
      <Box sx={{ minWidth: 0, flex: 1 }}>
        <Box aria-hidden="true" sx={{ width: 28, height: 2, bgcolor: 'primary.main', mb: 1.5 }} />
        <Typography variant="h1" component="h1">
          {t(title)}
        </Typography>
        {description ? (
          <Typography variant="body1" color="text.secondary" sx={{ mt: 1.25, maxWidth: 700, lineHeight: 1.65 }}>
            {t(description)}
          </Typography>
        ) : null}
        {meta ? <Box sx={{ mt: 1.25 }}>{meta}</Box> : null}
      </Box>
      {actions ? (
        <Stack
          direction="row"
          spacing={1}
          flexWrap="wrap"
          alignItems="center"
          justifyContent={{ xs: 'flex-start', md: 'flex-end' }}
          sx={{ flexShrink: 0, maxWidth: '100%' }}
        >
          {actions}
        </Stack>
      ) : null}
    </Stack>
  )
}

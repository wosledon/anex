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
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { useI18n } from '../i18n'

export function Panel({ title, description, actions, children, sx, bodySx }: { title?: string; description?: string; actions?: ReactNode; children: ReactNode; sx?: object; bodySx?: object }) {
  const { t } = useI18n()
  return (
    <Box sx={{ border: 1, borderColor: 'divider', borderRadius: 2, bgcolor: 'background.paper', overflow: 'hidden', ...sx }}>
      {title || actions ? (
        <Stack direction={{ xs: 'column', sm: 'row' }} justifyContent="space-between" alignItems={{ sm: 'center' }} spacing={1.5} sx={{ px: 2.5, py: 2, borderBottom: 1, borderColor: 'divider' }}>
          <Box>
            {title ? <Typography variant="h3" component="h2">{t(title)}</Typography> : null}
            {description ? <Typography variant="body2" color="text.secondary" sx={{ mt: 0.5 }}>{t(description)}</Typography> : null}
          </Box>
          {actions ? <Stack direction="row" spacing={1} flexWrap="wrap">{actions}</Stack> : null}
        </Stack>
      ) : null}
      <Box sx={{ p: bodySx ? undefined : 2.5, ...bodySx }}>{children}</Box>
    </Box>
  )
}

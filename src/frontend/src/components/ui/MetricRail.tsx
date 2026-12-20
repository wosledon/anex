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

import { type ReactNode } from 'react'
import Stack from '@mui/material/Stack'
import Box from '@mui/material/Box'
import Typography from '@mui/material/Typography'
import { useI18n } from '../../shared/i18n'
import { tokens } from '../../theme/tokens'

export type Metric = {
  label: string
  value: ReactNode
  detail?: ReactNode
  tone?: 'default' | 'positive' | 'warning' | 'critical'
}

export function MetricRail({
  metrics,
  dense = false,
  variant = 'outlined',
}: {
  metrics: Metric[]
  dense?: boolean
  variant?: 'outlined' | 'plain'
}) {
  const { t } = useI18n()
  return (
    <Stack
      direction="row"
      sx={{
        display: 'grid',
        gridTemplateColumns: {
          xs: 'repeat(2, minmax(0, 1fr))',
          md: `repeat(${Math.min(metrics.length, metrics.length === 6 ? 3 : 2)}, minmax(0, 1fr))`,
          xl: `repeat(${Math.min(metrics.length, 6)}, minmax(0, 1fr))`,
        },
        ...(variant === 'outlined'
          ? {
              border: 1,
              borderColor: 'divider',
              borderRadius: `${tokens.radius.medium}px`,
              bgcolor: 'background.paper',
              boxShadow: tokens.shadow.card,
              overflow: 'hidden',
            }
          : { bgcolor: 'transparent' }),
      }}
      role="list"
    >
      {metrics.map((metric) => (
        <Box
          key={metric.label}
          role="listitem"
          sx={{
            p: dense ? 1.75 : { xs: 2, md: 2.5 },
            minWidth: 0,
            bgcolor: variant === 'outlined' ? 'background.paper' : 'transparent',
            ...(variant === 'outlined'
              ? {
              borderRight: { xs: 0, md: 1 },
                  borderBottom: 1,
                  borderColor: 'divider',
                }
              : {}),
            ...(variant === 'outlined'
              ? {
                  '&:nth-of-type(2n)': { borderRight: { xs: 0, md: 1 } },
                  '&:nth-of-type(3n)': { borderRight: { md: metrics.length === 6 ? 0 : 1, xl: 1 } },
                  '&:last-of-type': { borderRight: 0 },
                }
              : {}),
          }}
        >
          <Typography variant="body2" color="text.secondary" sx={{ fontWeight: 500 }}>
            {t(metric.label)}
          </Typography>
          <Typography variant={dense ? 'h4' : 'h2'}
            sx={{
              mt: dense ? 0.5 : 1.25,
              fontSize: dense ? undefined : { xs: 22, md: 28 },
              letterSpacing: '-0.035em',
              color:
                metric.tone === 'positive'
                  ? 'success.main'
                  : metric.tone === 'warning'
                    ? 'warning.main'
                    : metric.tone === 'critical'
                      ? 'error.main'
                      : 'text.primary',
              fontVariantNumeric: 'tabular-nums',
              overflowWrap: 'anywhere',
            }}
          >
            {metric.value}
          </Typography>
          {metric.detail ? (
            <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mt: 0.25 }}>
              {typeof metric.detail === 'string' ? t(metric.detail) : metric.detail}
            </Typography>
          ) : null}
        </Box>
      ))}
    </Stack>
  )
}

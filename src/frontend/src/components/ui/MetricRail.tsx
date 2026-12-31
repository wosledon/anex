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
// Modified for the soot and lime console redesign (2026-12-23).
// Modified to keep currency metrics legible on narrow screens (2026-12-29).
// Modified to allow compact placement of related metrics (2026-12-31).
// Modified to wrap text values such as localized dates on narrow screens (2026-12-31).

import { type ReactNode } from 'react'
import Box from '@mui/material/Box'
import Typography from '@mui/material/Typography'
import { useI18n } from '../../shared/i18n'
import { tokens } from '../../theme/tokens'

export type Metric = {
  label: string
  value: ReactNode
  valueKind?: 'metric' | 'text'
  detail?: ReactNode
  tone?: 'default' | 'positive' | 'warning' | 'critical'
}

export function MetricRail({
  metrics,
  dense = false,
  variant = 'outlined',
  sx,
}: {
  metrics: Metric[]
  dense?: boolean
  variant?: 'outlined' | 'plain'
  sx?: object
}) {
  const { t } = useI18n()
  const columns =
    metrics.length >= 6
      ? { xs: 'repeat(2, minmax(0, 1fr))', md: 'repeat(3, minmax(0, 1fr))', xl: 'repeat(6, minmax(0, 1fr))' }
      : { xs: 'repeat(2, minmax(0, 1fr))', md: `repeat(${Math.min(metrics.length, 4)}, minmax(0, 1fr))` }

  return (
    <Box
      role="list"
      sx={{
        display: 'grid',
        gridTemplateColumns: columns,
        columnGap: { xs: 2, md: 3 },
        rowGap: dense ? 1.5 : 2,
        m: 0,
        ...sx,
      }}
    >
      {metrics.map((metric) => {
        const toneColor =
          metric.tone === 'positive'
            ? 'success.main'
            : metric.tone === 'warning'
              ? 'warning.main'
              : metric.tone === 'critical'
                ? 'error.main'
                : undefined
        const textValue = metric.valueKind === 'text'
        return (
          <Box
            key={metric.label}
            role="listitem"
            sx={{
              minWidth: 0,
              position: 'relative',
              pt: dense ? 1.25 : 1.75,
              borderTop: variant === 'outlined' ? 1 : 0,
              borderColor: 'divider',
            }}
          >
            {variant === 'outlined' ? (
              <Box
                aria-hidden="true"
                sx={{
                  position: 'absolute',
                  top: -1,
                  left: 0,
                  width: 28,
                  height: 2,
                  bgcolor: toneColor ?? 'primary.main',
                }}
              />
            ) : null}
            <Typography
              component="dt"
              variant="caption"
              sx={{
                display: 'block',
                color: 'text.secondary',
                fontFamily: tokens.font.mono,
                fontSize: 11.5,
                letterSpacing: '0.01em',
              }}
            >
              {t(metric.label)}
            </Typography>
            <Typography
              component="dd"
              variant={textValue ? 'body1' : dense ? 'h4' : 'h2'}
              sx={{
                m: 0,
                mt: dense ? 0.5 : 1,
                fontSize: textValue ? undefined : dense ? 21 : { xs: 'clamp(20px, 6vw, 28px)', md: 34 },
                lineHeight: textValue ? 1.4 : 1.02,
                fontWeight: 500,
                letterSpacing: textValue ? 'normal' : '-0.04em',
                color: toneColor ?? 'text.primary',
                fontVariantNumeric: 'tabular-nums',
                whiteSpace: textValue ? 'normal' : 'nowrap',
                overflowWrap: textValue ? 'anywhere' : undefined,
              }}
            >
              {metric.value}
            </Typography>
            {metric.detail ? (
              <Typography
                component="dd"
                variant="caption"
                sx={{
                  m: 0,
                  mt: 0.75,
                  display: 'block',
                  color: 'text.secondary',
                  lineHeight: 1.4,
                }}
              >
                {typeof metric.detail === 'string' ? t(metric.detail) : metric.detail}
              </Typography>
            ) : null}
          </Box>
        )
      })}
    </Box>
  )
}

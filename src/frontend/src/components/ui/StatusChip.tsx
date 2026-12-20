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

import Chip, { type ChipProps } from '@mui/material/Chip'
import { type AlertColor } from '@mui/material/Alert'
import { alpha } from '@mui/material/styles'
import { useI18n } from '../../shared/i18n'
import { tokens } from '../../theme/tokens'

const colorByTone: Record<AlertColor, ChipProps['color']> = {
  success: 'success',
  info: 'info',
  warning: 'warning',
  error: 'error',
}

const positive = new Set([
  'active',
  'healthy',
  'success',
  'succeeded',
  'approved',
  'resolved',
  'published',
  'enabled',
  'normal',
  '正常',
  '活跃',
  '成功',
  '已批准',
  '已解决',
  '已发布',
  '已启用',
  '已成功',
  '可用',
])
const warning = new Set([
  'pending',
  'degraded',
  'warning',
  'queued',
  'maintenance',
  'expiring',
  'near-limit',
  '待处理',
  '已降级',
  '警告',
  '排队',
  '维护',
  '即将过期',
  '接近限制',
])
const negative = new Set([
  'failed',
  'error',
  'revoked',
  'disabled',
  'rejected',
  'critical',
  'over-budget',
  'unhealthy',
  '失败',
  '错误',
  '已撤销',
  '停用',
  '已拒绝',
  '严重',
  '超预算',
  '不健康',
  '已禁用',
  '已失败',
])

export function StatusChip({
  label,
  tone,
  variant = 'outlined',
  sx,
  ...props
}: ChipProps & { tone?: AlertColor | 'default' }) {
  const { t } = useI18n()
  const normalized = typeof label === 'string' ? label.toLowerCase().replaceAll('_', '-') : ''
  const resolvedTone =
    tone ??
    (positive.has(normalized)
      ? 'success'
      : negative.has(normalized)
        ? 'error'
        : warning.has(normalized)
          ? 'warning'
          : 'default')
  const softByTone: Record<AlertColor | 'default', string> = {
    success: tokens.color.tealSoft,
    info: tokens.color.mist,
    warning: tokens.color.amberSoft,
    error: tokens.color.redSoft,
    default: tokens.color.paper,
  }
  return (
    <Chip
      {...props}
      label={typeof label === 'string' ? t(label) : label}
      color={resolvedTone === 'default' ? 'default' : colorByTone[resolvedTone]}
      variant={variant}
      size="small"
      sx={[
        {
          borderRadius: 999,
          height: 24,
          fontSize: 11.5,
          fontWeight: 600,
          lineHeight: 1,
          textTransform: 'none',
          ...(variant === 'outlined'
            ? {
                bgcolor: softByTone[resolvedTone],
                borderColor: alpha(
                  tokens.color[
                    resolvedTone === 'default'
                      ? 'slate'
                      : resolvedTone === 'info'
                        ? 'info'
                        : resolvedTone === 'success'
                          ? 'success'
                          : resolvedTone === 'warning'
                            ? 'amber'
                            : 'red'
                  ],
                  0.24,
                ),
              }
            : {}),
        },
        ...(Array.isArray(sx) ? sx : [sx]),
      ]}
    />
  )
}

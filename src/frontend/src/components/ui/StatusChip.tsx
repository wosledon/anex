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

const colorByTone: Record<AlertColor, ChipProps['color']> = {
  success: 'success',
  info: 'info',
  warning: 'warning',
  error: 'error',
}

const positive = new Set(['active', 'healthy', 'success', 'succeeded', 'approved', 'resolved', 'published', 'enabled', 'normal'])
const warning = new Set(['pending', 'degraded', 'warning', 'queued', 'maintenance', 'expiring', 'near-limit'])
const negative = new Set(['failed', 'error', 'revoked', 'disabled', 'rejected', 'critical', 'over-budget', 'unhealthy'])

export function StatusChip({ label, tone, variant = 'filled', ...props }: ChipProps & { tone?: AlertColor | 'default' }) {
  const normalized = typeof label === 'string' ? label.toLowerCase().replaceAll('_', '-') : ''
  const resolvedTone = tone ?? (positive.has(normalized) ? 'success' : negative.has(normalized) ? 'error' : warning.has(normalized) ? 'warning' : 'default')
  return <Chip {...props} label={label} color={resolvedTone === 'default' ? 'default' : colorByTone[resolvedTone]} variant={variant} size="small" />
}

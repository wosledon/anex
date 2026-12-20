/* eslint-disable react-refresh/only-export-components */
// Copyright 2026 Anex contributors
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

import type { SVGAttributes } from 'react'
import type { SxProps, Theme } from '@mui/material/styles'
import { ChartsNoDataOverlay } from '@mui/x-charts/ChartsOverlay'
import { useI18n } from '../../shared/i18n'

export type ChartNoDataOverlayProps = SVGAttributes<SVGTextElement> & {
  message?: string
  sx?: SxProps<Theme>
}

export function ChartNoDataOverlay({ message, sx, ...props }: ChartNoDataOverlayProps) {
  const { t } = useI18n()
  return (
    <ChartsNoDataOverlay
      {...props}
      message={t(message ?? 'No data to display')}
      sx={[{ fill: 'text.secondary', fontSize: 12 }, ...(Array.isArray(sx) ? sx : [sx])]}
    />
  )
}

export const chartNoDataSlots = { noDataOverlay: ChartNoDataOverlay } as const

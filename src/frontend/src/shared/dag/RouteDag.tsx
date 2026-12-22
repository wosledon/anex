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
// Modified for buyer acceptance and live journey hardening (2026-12-22).

import { useId, useMemo, useState, type ReactNode } from 'react'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import IconButton from '@mui/material/IconButton'
import Tooltip from '@mui/material/Tooltip'
import AddIcon from '@mui/icons-material/Add'
import RemoveIcon from '@mui/icons-material/Remove'
import CenterFocusStrongIcon from '@mui/icons-material/CenterFocusStrong'
import { useTheme } from '@mui/material/styles'
import { layoutDag } from './layout'
import type { DagEdge, DagNode } from '../api/view-models'
import { tokens } from '../../theme/tokens'
import { useI18n } from '../i18n'

export type RouteDagProps = {
  nodes: DagNode[]
  edges: DagEdge[]
  selectedId?: string | null
  onSelect?: (node: DagNode) => void
  overlay?: ReactNode
  ariaLabel?: string
  minHeight?: number
  variant?: 'admin' | 'employee'
}

const kindLabels: Record<DagNode['kind'], string> = {
  gateway: 'Gateway',
  model: 'Model',
  strategy: 'Strategy',
  supplier: 'Supplier',
}

export function RouteDag({
  nodes,
  edges,
  selectedId,
  onSelect,
  overlay,
  ariaLabel = 'Route topology',
  minHeight = 520,
  variant = 'admin',
}: RouteDagProps) {
  const { t } = useI18n()
  const theme = useTheme()
  const patternId = useId().replaceAll(':', '')
  const markerId = useId().replaceAll(':', '')
  const [zoom, setZoom] = useState(1)
  const layout = useMemo(() => layoutDag(nodes, edges), [nodes, edges])
  const nodeById = useMemo(() => new Map(layout.nodes.map((node) => [node.id, node])), [layout.nodes])

  return (
    <Box
      sx={{
        position: 'relative',
        minHeight,
        border: 1,
        borderColor: 'divider',
        borderRadius: 2,
        bgcolor: 'background.paper',
        overflow: 'hidden',
      }}
    >
      <Box
        sx={{ position: 'absolute', inset: 0, overflow: 'auto', bgcolor: 'background.default', pt: overlay ? 20 : 0 }}
      >
        <Box
          component="svg"
          viewBox={`0 0 ${layout.width} ${layout.height}`}
          role="group"
          aria-label={ariaLabel}
          sx={{
            display: 'block',
            width: `${zoom * 100}%`,
            minWidth: zoom * 760,
            height: 'auto',
            minHeight: layout.height,
          }}
        >
          <defs>
            <pattern id={patternId} width="22" height="22" patternUnits="userSpaceOnUse">
              <circle cx="1" cy="1" r="1" fill={theme.palette.divider} />
            </pattern>
            <marker
              id={markerId}
              markerWidth="10"
              markerHeight="10"
              refX="8"
              refY="3"
              orient="auto"
              markerUnits="strokeWidth"
            >
              <path d="M0,0 L0,6 L9,3 z" fill={theme.palette.text.secondary} />
            </marker>
          </defs>
          <rect width="100%" height="100%" fill={`url(#${patternId})`} />
          {edges.map((edge) => {
            const source = nodeById.get(edge.source)
            const target = nodeById.get(edge.target)
            if (!source || !target) return null
            const sourceX = source.x + 218
            const sourceY = source.y + 39
            const targetX = target.x
            const targetY = target.y + 39
            const control = (targetX - sourceX) * 0.48
            const active = selectedId === edge.source || selectedId === edge.target
            return (
              <g key={edge.id}>
                <path
                  d={`M ${sourceX} ${sourceY} C ${sourceX + control} ${sourceY}, ${targetX - control} ${targetY}, ${targetX} ${targetY}`}
                  fill="none"
                  stroke={active ? theme.palette.primary.main : theme.palette.text.secondary}
                  strokeOpacity={active ? 0.9 : 0.34}
                  strokeWidth={active ? 2.4 : 1.4}
                  strokeDasharray={edge.failover ? '6 4' : undefined}
                  markerEnd={`url(#${markerId})`}
                />
                {edge.weight !== undefined ? (
                  <text
                    x={(sourceX + targetX) / 2}
                    y={(sourceY + targetY) / 2 - 7}
                    textAnchor="middle"
                    fill={theme.palette.text.secondary}
                    fontSize="11"
                    fontFamily={theme.typography.fontFamily}
                  >
                    {edge.weight}%
                  </text>
                ) : null}
                {edge.condition ? (
                  <text
                    x={(sourceX + targetX) / 2}
                    y={(sourceY + targetY) / 2 - 7}
                    textAnchor="middle"
                    fill={theme.palette.primary.main}
                    fontSize="10"
                    fontFamily={theme.typography.fontFamily}
                  >
                    {edge.condition}
                  </text>
                ) : null}
              </g>
            )
          })}
          {layout.nodes.map((node) => {
            const selected = selectedId === node.id
            const unhealthy = node.status === 'unhealthy' || node.status === 'degraded'
            return (
              <foreignObject key={node.id} x={node.x} y={node.y} width="218" height="78">
                <Box
                  component="button"
                  type="button"
                  onClick={() => onSelect?.(node)}
                  aria-label={`${t(kindLabels[node.kind])} ${node.label}${node.subtitle ? `, ${node.subtitle}` : ''}`}
                  aria-pressed={selected}
                  sx={{
                    width: '100%',
                    height: '100%',
                    display: 'flex',
                    flexDirection: 'column',
                    alignItems: 'flex-start',
                    justifyContent: 'center',
                    gap: 0.4,
                    px: 1.75,
                    textAlign: 'left',
                    cursor: onSelect ? 'pointer' : 'default',
                    bgcolor: selected ? 'primary.main' : 'background.paper',
                    color: selected ? 'primary.contrastText' : 'text.primary',
                    border: 1.5,
                    borderColor: selected ? 'primary.main' : unhealthy ? 'warning.main' : 'divider',
                    borderRadius: 1.5,
                    boxShadow: selected ? 2 : 1,
                    fontFamily: 'inherit',
                    '&:hover': { borderColor: 'primary.main' },
                    '&:focus-visible': { outline: `3px solid ${tokens.color.tealBright}`, outlineOffset: 2 },
                  }}
                >
                  <Stack direction="row" spacing={1} alignItems="center" sx={{ width: '100%' }}>
                    <Box
                      sx={{
                        width: 6,
                        height: 6,
                        borderRadius: '50%',
                        bgcolor: unhealthy ? 'warning.main' : selected ? 'primary.contrastText' : 'success.main',
                        flexShrink: 0,
                      }}
                    />
                    <Typography
                      sx={{
                        fontSize: 10,
                        color: selected ? 'primary.contrastText' : 'text.secondary',
                        lineHeight: 1.2,
                      }}
                    >
                      {t(kindLabels[node.kind])}
                    </Typography>
                    {node.metric ? (
                      <Typography
                        sx={{ ml: 'auto', fontSize: 10, color: selected ? 'primary.contrastText' : 'text.secondary' }}
                      >
                        {t(String(node.metric))}
                      </Typography>
                    ) : null}
                  </Stack>
                  <Typography
                    noWrap
                    sx={{
                      maxWidth: '100%',
                      fontFamily: node.kind === 'model' ? tokens.font.mono : 'inherit',
                      fontSize: 13,
                      fontWeight: 600,
                      lineHeight: 1.3,
                    }}
                  >
                    {node.label}
                  </Typography>
                  {node.subtitle ? (
                    <Typography
                      noWrap
                      sx={{
                        maxWidth: '100%',
                        fontSize: 10.5,
                        color: selected ? 'primary.contrastText' : 'text.secondary',
                        lineHeight: 1.25,
                      }}
                    >
                      {t(String(node.subtitle))}
                    </Typography>
                  ) : null}
                </Box>
              </foreignObject>
            )
          })}
        </Box>
      </Box>
      <Stack
        direction="row"
        spacing={0.5}
        sx={{
          position: 'absolute',
          right: 12,
          bottom: 12,
          bgcolor: 'background.paper',
          border: 1,
          borderColor: 'divider',
          borderRadius: 1.5,
          p: 0.25,
        }}
      >
        <Tooltip title={t('Zoom out')}>
          <IconButton
            size="small"
            aria-label={t('Zoom out')}
            onClick={() => setZoom((value) => Math.max(0.65, Number((value - 0.1).toFixed(2))))}
          >
            <RemoveIcon fontSize="small" />
          </IconButton>
        </Tooltip>
        <Typography variant="caption" sx={{ minWidth: 42, alignSelf: 'center', textAlign: 'center' }}>
          {Math.round(zoom * 100)}%
        </Typography>
        <Tooltip title={t('Zoom in')}>
          <IconButton
            size="small"
            aria-label={t('Zoom in')}
            onClick={() => setZoom((value) => Math.min(1.5, Number((value + 0.1).toFixed(2))))}
          >
            <AddIcon fontSize="small" />
          </IconButton>
        </Tooltip>
        <Tooltip title={t('Fit canvas')}>
          <IconButton size="small" aria-label={t('Fit canvas')} onClick={() => setZoom(1)}>
            <CenterFocusStrongIcon fontSize="small" />
          </IconButton>
        </Tooltip>
      </Stack>
      {overlay ? (
        <Box
          sx={{
            position: 'absolute',
            left: 12,
            top: 12,
            maxWidth: { xs: 'calc(100% - 24px)', md: 'calc(100% - 180px)' },
          }}
        >
          {overlay}
        </Box>
      ) : null}
      <Typography
        variant="caption"
        color="text.secondary"
        sx={{ position: 'absolute', left: 14, bottom: 12, bgcolor: 'background.paper', px: 1, borderRadius: 0.5 }}
      >
        {variant === 'admin'
          ? t('Solid edges show weighted decisions. Dashed edges show failover order.')
          : t('Personal model → strategy → supplier. Organization conditions are not used.')}
      </Typography>
    </Box>
  )
}

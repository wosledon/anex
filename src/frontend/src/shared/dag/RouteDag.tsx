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
// Modified for the soot and lime console redesign (2026-12-23).
// Modified for the full-canvas routing DAG (2026-12-23).
// Modified for the mind-map routing hierarchy (2026-12-23).
// Modified to keep scrollable route topology controls clear of the graph (2026-12-31).

import {
  useEffect,
  useId,
  useMemo,
  useRef,
  useState,
  type PointerEvent as ReactPointerEvent,
  type ReactNode,
} from 'react'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import IconButton from '@mui/material/IconButton'
import Tooltip from '@mui/material/Tooltip'
import AddIcon from '@mui/icons-material/Add'
import RemoveIcon from '@mui/icons-material/Remove'
import CenterFocusStrongIcon from '@mui/icons-material/CenterFocusStrong'
import { alpha, useTheme } from '@mui/material/styles'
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
  fill?: boolean
  hideLegend?: boolean
}

const kindLabels: Record<DagNode['kind'], string> = {
  gateway: 'Gateway',
  model: 'Public model',
  strategy: 'Routing',
  supplier: 'Supplier + model',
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
  fill = false,
  hideLegend = false,
}: RouteDagProps) {
  const { t } = useI18n()
  const theme = useTheme()
  const patternId = useId().replaceAll(':', '')
  const markerId = useId().replaceAll(':', '')
  const [zoom, setZoom] = useState(1)
  const [fitZoom, setFitZoom] = useState(1)
  const [fitOffsetX, setFitOffsetX] = useState(0)
  const [fitOffsetY, setFitOffsetY] = useState(0)
  const [manualZoom, setManualZoom] = useState(false)
  const [pan, setPan] = useState({ x: 0, y: 0 })
  const [dragging, setDragging] = useState(false)
  const containerRef = useRef<HTMLDivElement>(null)
  const dragRef = useRef<{ x: number; y: number; panX: number; panY: number } | null>(null)
  const layout = useMemo(() => layoutDag(nodes, edges), [nodes, edges])
  const nodeById = useMemo(() => new Map(layout.nodes.map((node) => [node.id, node])), [layout.nodes])
  const effectiveZoom = fill && !manualZoom ? fitZoom : zoom

  useEffect(() => {
    if (!fill || !containerRef.current) return
    const element = containerRef.current
    const update = () => {
      const rect = element.getBoundingClientRect()
      if (rect.width < 10 || rect.height < 10) return
      const compact = rect.width < 900
      const stackedHeader = rect.width >= 900 && rect.width < 1200
      const reservedTop = compact ? 24 : stackedHeader ? 205 : 150
      const reservedBottom = compact ? 24 : 245
      const reservedRight = compact ? 36 : selectedId ? 340 : 36
      const availableWidth = Math.max(120, rect.width - reservedRight - 36)
      const availableHeight = Math.max(120, rect.height - reservedTop - reservedBottom)
      const minimum = compact ? 0.3 : 0.35
      const next = Math.min(
        1.15,
        Math.max(minimum, Math.min(availableWidth / layout.width, availableHeight / layout.height)),
      )
      setFitZoom(next)
      setFitOffsetX(compact ? 0 : (36 - reservedRight) / 2)
      setFitOffsetY(compact ? 0 : (reservedTop - reservedBottom) / 2)
    }
    update()
    const observer = new ResizeObserver(update)
    observer.observe(element)
    return () => observer.disconnect()
  }, [fill, layout.width, layout.height, selectedId])

  const zoomOut = () => {
    const next = Math.max(fill ? 0.3 : 0.65, Number((effectiveZoom - 0.1).toFixed(2)))
    setManualZoom(true)
    setZoom(next)
  }

  const zoomIn = () => {
    const next = Math.min(1.8, Number((effectiveZoom + 0.1).toFixed(2)))
    setManualZoom(true)
    setZoom(next)
  }

  const fitCanvas = () => {
    setManualZoom(false)
    setPan({ x: 0, y: 0 })
    setZoom(1)
  }

  const handlePointerDown = (event: ReactPointerEvent<HTMLDivElement>) => {
    if (!fill) return
    const target = event.target as HTMLElement
    if (target.closest('button')) return
    event.currentTarget.setPointerCapture(event.pointerId)
    dragRef.current = { x: event.clientX, y: event.clientY, panX: pan.x, panY: pan.y }
    setDragging(true)
  }

  const handlePointerMove = (event: ReactPointerEvent<HTMLDivElement>) => {
    if (!dragRef.current) return
    setPan({
      x: dragRef.current.panX + event.clientX - dragRef.current.x,
      y: dragRef.current.panY + event.clientY - dragRef.current.y,
    })
  }

  const handlePointerUp = (event: ReactPointerEvent<HTMLDivElement>) => {
    if (!dragRef.current) return
    dragRef.current = null
    setDragging(false)
    if (event.currentTarget.hasPointerCapture(event.pointerId)) {
      event.currentTarget.releasePointerCapture(event.pointerId)
    }
  }

  const renderGraph = (sx: object) => (
    <Box
      component="svg"
      viewBox={`0 0 ${layout.width} ${layout.height}`}
      role="group"
      aria-label={t(ariaLabel)}
      sx={sx}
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
      {!fill ? <rect width="100%" height="100%" fill={`url(#${patternId})`} /> : null}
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
              strokeOpacity={active ? 0.95 : 0.34}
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
        const supplierParts =
          node.kind === 'supplier' && node.label.includes(' · ') ? node.label.split(' · ') : null
        const displayLabel = supplierParts ? supplierParts[0] : node.label
        const displaySubtitle = supplierParts ? supplierParts.slice(1).join(' · ') : node.subtitle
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
                transition: 'border-color 150ms ease, background-color 150ms ease',
                '&:hover': { borderColor: 'primary.main' },
                '&:focus-visible': { outline: `2px solid ${tokens.color.accent}`, outlineOffset: 2 },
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
                {displayLabel}
              </Typography>
              {displaySubtitle ? (
                <Typography
                  noWrap
                  sx={{
                    maxWidth: '100%',
                    fontSize: 10.5,
                    color: selected ? 'primary.contrastText' : 'text.secondary',
                    lineHeight: 1.25,
                  }}
                >
                  {variant === 'employee' ? displaySubtitle : t(String(displaySubtitle))}
                </Typography>
              ) : null}
            </Box>
          </foreignObject>
        )
      })}
    </Box>
  )

  const zoomControls = (
    <Stack
      direction="row"
      spacing={0.5}
      sx={{
        flexShrink: 0,
        ...(fill ? {
          position: 'absolute',
          left: { xs: 12, md: 20, lg: 20 },
          top: { xs: 12, md: 200, lg: 128 },
          boxShadow: tokens.shadow.menu,
        } : {}),
        zIndex: 2,
        bgcolor: 'background.paper',
        border: 1,
        borderColor: 'divider',
        borderRadius: 1.5,
        p: 0.25,
      }}
    >
      <Tooltip title={t('Zoom out')}>
        <IconButton size="small" aria-label={t('Zoom out')} onClick={zoomOut}>
          <RemoveIcon fontSize="small" />
        </IconButton>
      </Tooltip>
      <Typography variant="caption" sx={{ minWidth: 42, alignSelf: 'center', textAlign: 'center', fontFamily: tokens.font.mono, fontSize: 11 }}>
        {Math.round(effectiveZoom * 100)}%
      </Typography>
      <Tooltip title={t('Zoom in')}>
        <IconButton size="small" aria-label={t('Zoom in')} onClick={zoomIn}>
          <AddIcon fontSize="small" />
        </IconButton>
      </Tooltip>
      <Tooltip title={t('Fit canvas')}>
        <IconButton size="small" aria-label={t('Fit canvas')} onClick={fitCanvas}>
          <CenterFocusStrongIcon fontSize="small" />
        </IconButton>
      </Tooltip>
    </Stack>
  )

  if (fill) {
    return (
      <Box
        ref={containerRef}
        sx={{
          position: 'relative',
          width: '100%',
          height: '100%',
          minHeight: 0,
          border: 0,
          borderRadius: 0,
          bgcolor: 'background.default',
          overflow: 'hidden',
          backgroundImage: `radial-gradient(${alpha(theme.palette.divider, 0.55)} 1px, transparent 1px)`,
          backgroundSize: '24px 24px',
        }}
      >
        <Box
          onPointerDown={handlePointerDown}
          onPointerMove={handlePointerMove}
          onPointerUp={handlePointerUp}
          onPointerCancel={handlePointerUp}
          sx={{
            position: 'absolute',
            inset: 0,
            overflow: 'hidden',
            cursor: dragging ? 'grabbing' : 'grab',
            userSelect: 'none',
            touchAction: 'none',
          }}
        >
          <Box
            sx={{
              position: 'absolute',
              left: '50%',
              top: '50%',
              width: layout.width,
              height: layout.height,
              transform: `translate(calc(-50% + ${pan.x + fitOffsetX}px), calc(-50% + ${pan.y + fitOffsetY}px)) scale(${effectiveZoom})`,
              transformOrigin: 'center center',
              transition: dragging ? 'none' : 'transform 180ms cubic-bezier(0.2, 0.8, 0.2, 1)',
              willChange: 'transform',
            }}
          >
            {renderGraph({ display: 'block', width: '100%', height: '100%', overflow: 'visible' })}
          </Box>
        </Box>
        {zoomControls}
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
        {!hideLegend ? (
          <Typography
            variant="caption"
            color="text.secondary"
            sx={{
              position: 'absolute',
              left: '50%',
              bottom: 16,
              transform: 'translateX(-50%)',
              bgcolor: 'background.paper',
              border: 1,
              borderColor: 'divider',
              boxShadow: tokens.shadow.menu,
              px: 1.5,
              py: 0.75,
              borderRadius: 999,
              whiteSpace: 'nowrap',
            }}
          >
            {variant === 'admin'
              ? t('Solid edges show weighted decisions. Dashed edges show failover order.')
              : t('Personal model → strategy → supplier. Organization conditions are not used.')}
          </Typography>
        ) : null}
      </Box>
    )
  }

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
      {overlay}
      <Box
        role="region"
        aria-label={t(ariaLabel)}
        tabIndex={0}
        sx={{
          overflow: 'auto',
          maxWidth: '100%',
          bgcolor: 'background.default',
          '&:focus-visible': { outline: `2px solid ${tokens.color.accent}`, outlineOffset: -2 },
        }}
      >
        {renderGraph({
          display: 'block',
          width: `${effectiveZoom * 100}%`,
          minWidth: effectiveZoom * layout.width,
          height: 'auto',
          mx: 'auto',
        })}
      </Box>
      <Stack
        direction={{ xs: 'column', sm: 'row' }}
        alignItems={{ sm: 'center' }}
        justifyContent="space-between"
        spacing={1.5}
        sx={{ p: 1.5, borderTop: 1, borderColor: 'divider' }}
      >
        {!hideLegend ? (
          <Typography variant="caption" color="text.secondary">
            {variant === 'admin'
              ? t('Solid edges show weighted decisions. Dashed edges show failover order.')
              : t('Personal model → strategy → supplier. Organization conditions are not used.')}
          </Typography>
        ) : null}
        {zoomControls}
      </Stack>
    </Box>
  )
}

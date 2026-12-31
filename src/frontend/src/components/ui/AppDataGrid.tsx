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
// Modified to support keyboard activation of clickable detail rows (2026-12-31).
// Modified to honor pagination overrides and adapt columns to their container (2026-12-31).
// Modified to keep table pagination labels and controls localized (2026-12-31).

import { useLayoutEffect, useMemo, useState } from 'react'
import useMediaQuery from '@mui/material/useMediaQuery'
import Box from '@mui/material/Box'
import { DataGrid, type DataGridProps, type GridColDef, type GridValidRowModel } from '@mui/x-data-grid'
import { enUS, zhCN } from '@mui/x-data-grid/locales'
import { tokens } from '../../theme/tokens'
import { useI18n } from '../../shared/i18n'

export type { GridColDef } from '@mui/x-data-grid'

export type AppDataGridProps<T extends GridValidRowModel = GridValidRowModel> = Omit<
  DataGridProps<T>,
  'columns' | 'rows'
> & {
  columns: (GridColDef<T> & { compact?: 'primary' | 'secondary' | 'detail' })[]
  rows: T[]
}

export function AppDataGrid<T extends GridValidRowModel>(props: AppDataGridProps<T>) {
  const { t, locale } = useI18n()
  const mobile = useMediaQuery('(max-width:599.95px)')
  const [main, setMain] = useState<HTMLDivElement | null>(null)
  const [width, setWidth] = useState<number>()
  const responsive = props.columns.some((column) => column.compact)
  const compact = responsive && (width == null ? mobile : width < 800)
  const withDetails = width != null && width >= 450
  useLayoutEffect(() => {
    if (!main || typeof ResizeObserver === 'undefined') return
    const observer = new ResizeObserver(([entry]) => setWidth(entry.contentRect.width))
    observer.observe(main)
    return () => observer.disconnect()
  }, [main])
  const columns = useMemo(() => props.columns
    .filter(({ compact: role }) => !compact || (!!role && (role !== 'detail' || withDetails)))
    .map(({ compact: role, ...column }) => ({
      ...column,
      ...(compact ? { flex: role === 'primary' ? 1 : 0, width: role === 'primary' ? 160 : role === 'detail' ? 144 : 128, minWidth: 0, hideable: false, resizable: false } : {}),
      headerName: typeof column.headerName === 'string' ? t(column.headerName) : column.headerName,
    })), [props.columns, compact, withDetails, t])
  const grid = (
    <DataGrid
      {...props}
      columns={columns}
      rows={props.rows}
      aria-label={props['aria-label'] ?? (props.onRowClick ? t('Records') : undefined)}
      aria-description={props.onRowClick ? t('Press Enter or Space on a cell to open its details.') : undefined}
      onCellKeyDown={(params, event, details) => {
        props.onCellKeyDown?.(params, event, details)
        if (!props.onRowClick || event.defaultPrevented || event.defaultMuiPrevented) return
        if (event.target !== event.currentTarget || (event.key !== 'Enter' && event.key !== ' ')) return
        event.preventDefault()
        if (!event.repeat) event.currentTarget.click()
      }}
      density={props.density ?? 'compact'}
      rowHeight={props.rowHeight ?? 56}
      columnHeaderHeight={props.columnHeaderHeight ?? 44}
      localeText={{
        ...(locale === 'zh-CN' ? {
          ...zhCN,
          MuiTablePagination: {
            labelRowsPerPage: '每页条数',
            labelDisplayedRows: ({ from, to, count }) => count < 0 ? `已显示 ${to} 条以上` : `${from}–${to} / 共 ${count} 条`,
            getItemAriaLabel: (type) => ({ first: '首页', last: '末页', next: '下一页', previous: '上一页' })[type],
          },
        } : enUS),
        ...props.localeText,
      }}
      disableRowSelectionOnClick
      sx={[
        {
          border: 0,
          borderRadius: 0,
          width: '100%',
          minWidth: 0,
          maxWidth: '100%',
          backgroundColor: 'transparent',
          '& .MuiDataGrid-columnHeaders': {
            backgroundColor: tokens.color.surfaceMuted,
            borderColor: tokens.color.line,
            minHeight: '44px !important',
            '& .MuiDataGrid-columnHeaderTitle': {
              fontWeight: 500,
              color: tokens.color.inkMuted,
              fontFamily: tokens.font.mono,
              fontSize: 11.5,
              letterSpacing: '0.01em',
            },
          },
          '& .MuiDataGrid-cell': {
            borderColor: tokens.color.line,
            color: tokens.color.ink,
            fontVariantNumeric: 'tabular-nums',
            display: 'flex',
            alignItems: 'center',
          },
          '& .MuiDataGrid-cell > .MuiStack-root': { minWidth: 0 },
          '& .MuiDataGrid-cellContent, & .MuiDataGrid-cell .MuiTypography-root': {
            minWidth: 0,
          },
          '& .MuiDataGrid-cellContent': {
            overflow: 'hidden',
            textOverflow: 'ellipsis',
          },
          '& .MuiDataGrid-columnHeader--last .MuiDataGrid-columnSeparator--sideRight': { right: 0 },
          '& .MuiDataGrid-row:hover': {
            backgroundColor: tokens.color.accentSoft,
          },
          ...(props.onRowClick ? { '& .MuiDataGrid-row': { cursor: 'pointer' } } : {}),
          '& .MuiDataGrid-row.Mui-selected': {
            backgroundColor: tokens.color.accentSoft,
          },
          '& .MuiDataGrid-footerContainer': {
            borderColor: tokens.color.line,
            backgroundColor: tokens.color.surface,
            color: tokens.color.inkMuted,
          },
          '& .MuiDataGrid-columnHeader:focus-within, & .MuiDataGrid-cell:focus-within': {
            outline: `2px solid ${tokens.color.accent}`,
            outlineOffset: -2,
          },
          '& .MuiDataGrid-noRowsOverlay': {
            color: tokens.color.inkMuted,
            fontSize: 13,
          },
          '& .MuiTablePagination-root': {
            color: tokens.color.inkMuted,
          },
          ...(compact ? {
            '& .MuiTablePagination-toolbar': { pl: 1, flexWrap: 'wrap' },
            '& .MuiTablePagination-spacer': { display: 'none' },
            '& .MuiTablePagination-selectLabel': { ml: 'auto' },
            '& .MuiTablePagination-displayedRows': { fontSize: 12, m: 0 },
            '& .MuiTablePagination-actions': { ml: { xs: 0, sm: 'auto' } },
          } : {}),
        },
        ...(Array.isArray(props.sx) ? props.sx : [props.sx]),
      ]}
      pageSizeOptions={props.pageSizeOptions ?? [10, 25, 50, 100]}
      initialState={{
        pagination: { paginationModel: { pageSize: 10, page: 0 } },
        ...props.initialState,
      }}
      slotProps={{
        ...props.slotProps,
        noRowsOverlay: {
          sx: {
            color: 'text.secondary',
            fontFamily: 'inherit',
            justifyContent: 'center',
          },
          ...props.slotProps?.noRowsOverlay,
        },
      }}
    />
  )
  return responsive ? (
    <Box ref={setMain} sx={{ width: '100%', minWidth: 0 }}>
      {width != null && width > 0 || typeof ResizeObserver === 'undefined' ? grid : null}
    </Box>
  ) : grid
}

export default AppDataGrid

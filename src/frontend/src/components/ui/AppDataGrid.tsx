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

import { DataGrid, type DataGridProps, type GridColDef, type GridValidRowModel } from '@mui/x-data-grid'
import { enUS, zhCN } from '@mui/x-data-grid/locales'
import { tokens } from '../../theme/tokens'
import { useI18n } from '../../shared/i18n'

export type { GridColDef } from '@mui/x-data-grid'

export type AppDataGridProps<T extends GridValidRowModel = GridValidRowModel> = Omit<
  DataGridProps<T>,
  'columns' | 'rows'
> & {
  columns: GridColDef<T>[]
  rows: T[]
}

export function AppDataGrid<T extends GridValidRowModel>(props: AppDataGridProps<T>) {
  const { t, locale } = useI18n()
  const columns = props.columns.map((column) => ({
    ...column,
    headerName: typeof column.headerName === 'string' ? t(column.headerName) : column.headerName,
  }))
  return (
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
        ...(locale === 'zh-CN' ? zhCN : enUS),
        ...props.localeText,
      }}
      disableRowSelectionOnClick
      sx={[
        {
          border: 0,
          borderRadius: 0,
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
        },
        ...(Array.isArray(props.sx) ? props.sx : [props.sx]),
      ]}
      pageSizeOptions={[10, 25, 50, 100]}
      initialState={{
        pagination: { paginationModel: { pageSize: 10, page: 0 } },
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
}

export default AppDataGrid

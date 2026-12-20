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

import { DataGrid, type DataGridProps, type GridColDef } from '@mui/x-data-grid'
import { tokens } from '../../theme/tokens'
import { useI18n } from '../../shared/i18n'

export type { GridColDef } from '@mui/x-data-grid'

export type AppDataGridProps<T = unknown> = Omit<DataGridProps<T>, 'columns' | 'rows'> & {
  columns: GridColDef<T>[]
  rows: T[]
}

export function AppDataGrid<T>(props: AppDataGridProps<T>) {
  const { t } = useI18n()
  const columns = props.columns.map((column) => ({ ...column, headerName: typeof column.headerName === 'string' ? t(column.headerName) : column.headerName }))
  return (
    <DataGrid
      {...props}
      columns={columns}
      rows={props.rows}
      disableRowSelectionOnClick
      sx={[
        {
          border: `1px solid ${tokens.color.line}`,
          borderRadius: tokens.radius.medium,
          backgroundColor: tokens.color.white,
          '& .MuiDataGrid-columnHeaders': { backgroundColor: tokens.color.paper, borderColor: tokens.color.line },
          '& .MuiDataGrid-cell': { borderColor: tokens.color.line, py: 1 },
          '& .MuiDataGrid-row:hover': { backgroundColor: tokens.color.paper },
          '& .MuiDataGrid-footerContainer': { borderColor: tokens.color.line },
          '& .MuiDataGrid-columnHeader:focus-within, & .MuiDataGrid-cell:focus-within': { outline: `2px solid ${tokens.color.teal}`, outlineOffset: -2 },
        },
        ...(Array.isArray(props.sx) ? props.sx : [props.sx]),
      ]}
      pageSizeOptions={[10, 25, 50, 100]}
      initialState={{ pagination: { paginationModel: { pageSize: 10, page: 0 } } }}
      slotProps={{
        noRowsOverlay: {
          sx: { color: 'text.secondary', fontFamily: 'inherit', justifyContent: 'center' },
        },
      }}
    />
  )
}

export default AppDataGrid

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
// Modified to keep server-paged records responsive and keyboard accessible (2026-12-31).

import type { UseQueryResult } from '@tanstack/react-query'
import { AppButton } from '../../components/ui/AppButton'
import { AppDataGrid, type AppDataGridProps } from '../../components/ui/AppDataGrid'
import { EmptyState, ErrorState, LoadingState } from '../../components/ui/StatePanels'
import { useI18n } from '../i18n'
import type { QueryPage } from '../api/view-models'
import type { ActivityQuery } from './useActivityQuery'

type ActivityTableProps<T extends { id: string }> = {
  activity: ActivityQuery
  page: UseQueryResult<QueryPage<T>, Error>
  columns: AppDataGridProps<T>['columns']
  label: string
  emptyTitle: string
  emptyDetail: string
  onRowClick?: (row: T) => void
  getRowId?: (row: T) => string
}

export function ActivityTable<T extends { id: string }>({ activity, page, columns, label, emptyTitle, emptyDetail, onRowClick, getRowId }: ActivityTableProps<T>) {
  const { t } = useI18n()
  const { filtered, reset, debouncing, pageSize } = activity
  if (debouncing || page.isPending) return <LoadingState />
  if (page.isError || !page.data) return <ErrorState onRetry={() => void page.refetch()} />
  const { items } = page.data
  const total = page.data.total ?? items.length
  if (total === 0) return <EmptyState title={emptyTitle} detail={emptyDetail}
    action={filtered ? <AppButton variant="outlined" onClick={reset}>{t('Clear filters')}</AppButton> : undefined} />
  const pageSizes = [...new Set([10, 25, 50, 100, pageSize])]
  const stale = page.isPlaceholderData || page.isFetching
  return (
    <AppDataGrid
      aria-label={label}
      aria-busy={stale}
      columns={columns}
      rows={items}
      getRowId={getRowId ?? ((row) => row.id)}
      onRowClick={onRowClick && !stale ? ({ row }) => onRowClick(row) : undefined}
      paginationMode="server"
      rowCount={total}
      paginationModel={{ page: activity.page - 1, pageSize }}
      pageSizeOptions={pageSizes}
      onPaginationModelChange={({ page: nextPage, pageSize: nextSize }) => activity.setPage(nextPage, nextSize)}
      disableColumnSorting
      disableColumnMenu
      localeText={{ noRowsLabel: t('This page is empty. Choose a previous page.') }}
    />
  )
}

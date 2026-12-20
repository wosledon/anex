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
import { useI18n } from '../../shared/i18n'

import { useState } from 'react'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppDataGrid, type GridColDef } from '../../components/ui/AppDataGrid'
import { AppButton } from '../../components/ui/AppButton'
import { StatusChip } from '../../components/ui/StatusChip'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { DetailDrawer } from '../../shared/components/DetailDrawer'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { downloadCsv, number } from '../../shared/format'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type { AssetView, QueryPage } from '../../shared/api/view-models'
import type { components } from '../../shared/api-schema'

export function AssetCatalogPage() {
  const { t } = useI18n()

  const [selected, setSelected] = useState<AssetView | null>(null)
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<QueryPage<AssetView>>(
    queryKeys.admin('asset-catalog'),
    '/api/v1/admin/assets',
  )
  const update = useApiMutation<components['schemas']['UpdateAssetRequest']>({
    path: (body) => `/api/v1/admin/assets/${(body as { id?: string }).id}`,
    method: 'PUT',
    invalidate: [queryKeys.admin('asset-catalog')],
  })
  const columns: GridColDef<AssetView>[] = [
    { field: 'name', headerName: t('Asset'), width: 230 },
    {
      field: 'kind',
      headerName: t('Type'),
      width: 120,
      renderCell: ({ value }) => <StatusChip label={t(String(value))} tone="info" variant="outlined" />,
    },
    { field: 'owner', headerName: t('Owner'), width: 190 },
    { field: 'organization', headerName: t('Organization'), width: 190 },
    { field: 'resourceId', headerName: t('Resource'), width: 130 },
    { field: 'version', headerName: t('Version'), width: 100 },
    { field: 'scope', headerName: t('Sharing scope'), width: 170 },
    {
      field: 'callsToday',
      headerName: t('Calls today'),
      width: 120,
      type: 'number',
      valueFormatter: (value) => number(Number(value)),
    },
    {
      field: 'status',
      headerName: t('Lifecycle'),
      width: 130,
      renderCell: ({ value }) => <StatusChip label={t(String(value))} />,
    },
    {
      field: 'actions',
      headerName: '',
      width: 130,
      sortable: false,
      filterable: false,
      renderCell: ({ row }) => (
        <AppButton
          size="small"
          onClick={(event) => {
            event.stopPropagation()
            void update
              .mutateAsync({
                id: row.id,
                name: row.name,
                ownerEmployeeId: null,
                orgNodeId: row.organization,
                sharingScope: 'enterprise' as unknown as components['schemas']['AssetSharingScope'],
                status: (row.status === 'active'
                  ? 'archived'
                  : 'active') as unknown as components['schemas']['AssetLifecycleStatus'],
                contentPermissions: [],
              } as components['schemas']['UpdateAssetRequest'] & { id: string })
              .then(() => showSnackbar(t(row.status === 'active' ? 'Asset archived.' : 'Asset enabled.')))
          }}
        >
          {row.status === 'active' ? t('Archive') : t('Enable')}
        </AppButton>
      ),
    },
  ]

  return (
    <>
      <PageHeader
        title={t('Enterprise asset catalog')}
        description={t(
          'Governed capabilities reference the resource registry by ID and version. Asset lifecycle, sharing scope and content permissions are audited.',
        )}
        actions={
          <AppButton
            variant="outlined"
            onClick={() => {
              if (data) downloadCsv('anex-assets.csv', data.items)
              showSnackbar(t('Asset catalog exported.'))
            }}
          >
            {t('Export catalog')}
          </AppButton>
        }
      />
      <Panel title={t('Governed assets')} bodySx={{ p: 2.5 }}>
        {isLoading ? (
          <LoadingState />
        ) : isError || !data ? (
          <ErrorState onRetry={() => void refetch()} />
        ) : (
          <AppDataGrid rows={data.items} columns={columns} onRowClick={({ row }) => setSelected(row)} />
        )}
      </Panel>
      <DetailDrawer
        open={Boolean(selected)}
        onClose={() => setSelected(null)}
        title={selected?.name ?? t('Asset')}
        subtitle={`${selected?.resourceId} · ${selected?.version}`}
      >
        {selected ? (
          <Stack spacing={2}>
            <StatusChip label={t(String(selected.status))} />
            <Typography variant="body2">
              {t('Owner:')}
              {selected.owner}
            </Typography>
            <Typography variant="body2">
              {t('Organization:')}
              {selected.organization}
            </Typography>
            <Typography variant="body2">
              {t('Sharing:')}
              {t(String(selected.scope))}
            </Typography>
            <Typography variant="body2">
              {t('Calls today:')}
              {number(selected.callsToday)}
            </Typography>
            <Typography variant="body2" color="text.secondary">
              {t('Version authority: resource registry. Content permissions are separate from lifecycle state.')}
            </Typography>
          </Stack>
        ) : null}
      </DetailDrawer>
    </>
  )
}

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

import { useMemo, useState } from 'react'
import { useTheme } from '@mui/material/styles'
import { Link } from 'react-router-dom'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import Tabs from '@mui/material/Tabs'
import Tab from '@mui/material/Tab'
import Box from '@mui/material/Box'
import { BarChart } from '@mui/x-charts/BarChart'
import { AppDataGrid, type GridColDef } from '../../components/ui/AppDataGrid'
import { PageHeader } from '../../components/ui/PageHeader'
import { MetricRail } from '../../components/ui/MetricRail'
import { AppButton } from '../../components/ui/AppButton'
import { StatusChip } from '../../components/ui/StatusChip'
import { LoadingState, ErrorState, EmptyState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { FilterBar } from '../../shared/components/FilterBar'
import { DetailDrawer } from '../../shared/components/DetailDrawer'
import { useApiQuery } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { currency, downloadCsv, formatDate, number, percent } from '../../shared/format'
import type { CallView, QueryPage } from '../../shared/api/view-models'
import { tokens } from '../../theme/tokens'

export function CallsPage() {
  const theme = useTheme()
  const [tab, setTab] = useState('details')
  const [search, setSearch] = useState('')
  const [status, setStatus] = useState('')
  const [model, setModel] = useState('')
  const [selected, setSelected] = useState<CallView | null>(null)
  const { data, isLoading, isError, refetch } = useApiQuery<QueryPage<CallView>>(queryKeys.admin('calls'), '/api/v1/admin/calls')

  const rows = useMemo(() => {
    if (!data) return []
    return data.items.filter((call) => {
      const matchesSearch = !search || [call.actor, call.organization, call.traceId, call.model, call.supplier].some((value) => value.toLowerCase().includes(search.toLowerCase()))
      const matchesStatus = !status || call.status === status
      const matchesModel = !model || call.model === model
      return matchesSearch && matchesStatus && matchesModel && (tab !== 'failures' || call.status === 'failed') && (tab !== 'slow' || call.status === 'slow')
    })
  }, [data, search, status, model, tab])

  const columns: GridColDef<CallView>[] = [
    { field: 'occurredAt', headerName: 'Time', width: 150, valueFormatter: (value) => formatDate(String(value)) },
    { field: 'actor', headerName: 'Employee / workload', width: 210 },
    { field: 'organization', headerName: 'Organization / service', width: 190 },
    { field: 'model', headerName: 'Model', width: 170, renderCell: ({ value }) => <Box component="code" sx={{ fontFamily: tokens.font.mono }}>{value}</Box> },
    { field: 'supplier', headerName: 'Final supplier', width: 170 },
    { field: 'status', headerName: 'Status', width: 110, renderCell: ({ value }) => <StatusChip label={String(value)} /> },
    { field: 'tokens', headerName: 'Tokens', width: 100, type: 'number', valueFormatter: (value) => number(Number(value)) },
    { field: 'cost', headerName: 'Est. cost', width: 110, type: 'number', valueFormatter: (value) => currency.format(Number(value)) },
    { field: 'latency', headerName: 'Latency', width: 110, type: 'number', valueFormatter: (value) => `${number(Number(value))} ms` },
    { field: 'traceId', headerName: 'Trace ID', width: 175, renderCell: ({ value }) => <Box component="code" sx={{ fontFamily: tokens.font.mono }}>{value}</Box> },
  ]

  if (isLoading) return <LoadingState label="Loading call records…" />
  if (isError || !data) return <ErrorState onRetry={() => void refetch()} />

  const failed = data.items.filter((call) => call.status === 'failed')
  const slow = data.items.filter((call) => call.status === 'slow')
  const models = [...new Set(data.items.map((call) => call.model))]

  return (
    <>
      <PageHeader title="Call analysis" description="Trace every model request from gateway policy to final supplier. Raw prompts and responses are not retained." actions={<AppButton variant="outlined" onClick={() => { downloadCsv('anex-calls.csv', rows); }}>Export results</AppButton>} />
      <MetricRail metrics={[
        { label: 'Requests', value: number(data.items.length), detail: 'Current filtered window' },
        { label: 'Success rate', value: percent(100 - (failed.length / data.items.length) * 100), tone: 'positive' },
        { label: 'Failures', value: failed.length, detail: failed[0]?.errorCode ?? 'No failures', tone: failed.length ? 'warning' : 'default' },
        { label: 'P95 latency', value: `${number([...data.items].sort((a, b) => b.latency - a.latency)[2]?.latency ?? 0)} ms`, detail: `${slow.length} slow requests` },
      ]} />
      <Box sx={{ mt: 2.5, mb: 2 }}>
        <Tabs value={tab} onChange={(_event, value) => setTab(value)} aria-label="Call analysis views">
          <Tab label="Request details" value="details" />
          <Tab label="Failure analysis" value="failures" />
          <Tab label="Slow requests" value="slow" />
          <Tab label="Model usage" value="models" />
        </Tabs>
      </Box>
      {tab === 'models' ? (
        <Panel title="Model usage" description="Call volume, reliability and latency by logical model.">
          <BarChart height={340} series={[{ data: models.map((name) => data.items.filter((call) => call.model === name).length), label: 'Requests', color: theme.palette.primary.main }]} xAxis={[{ scaleType: 'band', data: models }]} margin={{ left: 50, right: 20, top: 20, bottom: 70 }} />
        </Panel>
      ) : (
        <Panel title="Requests" bodySx={{ p: 0 }} actions={
          <Box sx={{ width: '100%', px: 2.5, pt: 2 }}>
            <FilterBar search={search} onSearchChange={setSearch} searchLabel="Actor, trace, model or supplier" filters={[
              { name: 'status', label: 'Status', value: status, onChange: setStatus, options: [{ value: 'success', label: 'Success' }, { value: 'failed', label: 'Failed' }, { value: 'slow', label: 'Slow' }] },
              { name: 'model', label: 'Model', value: model, onChange: setModel, options: models.map((name) => ({ value: name, label: name })) },
            ]} />
          </Box>
        }>
          {rows.length === 0 ? <EmptyState title="No calls match these filters" detail="Reset the filters or widen the time range." /> : (
            <AppDataGrid rows={rows} columns={columns} onRowClick={(row) => setSelected(row.row)} getRowId={(row) => row.id} density="compact" sx={{ border: 0, borderRadius: 0 }} />
          )}
        </Panel>
      )}
      <DetailDrawer open={Boolean(selected)} onClose={() => setSelected(null)} title={selected?.model ?? 'Call details'} subtitle={selected?.traceId}>
        {selected ? (
          <Stack spacing={2.5}>
            <Stack direction="row" spacing={1}><StatusChip label={selected.status} /><StatusChip label={`${selected.retries} retries`} tone="info" /></Stack>
            <Box>
              <Typography variant="h4">Request metadata</Typography>
              <Typography variant="body2" color="text.secondary">Actor: {selected.actor}</Typography>
              <Typography variant="body2" color="text.secondary">Organization: {selected.organization}</Typography>
              <Typography variant="body2" color="text.secondary">Time: {formatDate(selected.occurredAt)}</Typography>
              <Typography variant="body2" color="text.secondary">Final supplier: {selected.supplier}</Typography>
              <Typography variant="body2" color="text.secondary">Tokens: {number(selected.tokens)} · Cost: {currency.format(selected.cost)} · Latency: {number(selected.latency)} ms</Typography>
            </Box>
            <Box>
              <Typography variant="h4">Route decision</Typography>
              <Typography variant="body2" color="text.secondary">Matched lowest-latency policy after health screening. {selected.retries > 0 ? `${selected.retries} retry attempt(s) were made before the final result.` : 'No retry was required.'}</Typography>
            </Box>
            {selected.errorCode ? <Box><Typography variant="h4">Failure</Typography><Typography variant="body2" color="error.main">{selected.errorCode}</Typography></Box> : null}
            <Stack direction="row" spacing={1} flexWrap="wrap">
              <AppButton component={Link} to="/admin/routing" onClick={() => setSelected(null)} size="small">Inspect routing</AppButton>
              <AppButton component={Link} to="/admin/security" onClick={() => setSelected(null)} size="small">Security context</AppButton>
              <AppButton component={Link} to={`/admin/audit-logs?trace=${selected.traceId}`} onClick={() => setSelected(null)} size="small">Audit records</AppButton>
            </Stack>
          </Stack>
        ) : null}
      </DetailDrawer>
    </>
  )
}

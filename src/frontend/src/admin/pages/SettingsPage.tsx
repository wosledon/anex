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

import { useState } from 'react'
import { useForm, Controller } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import Tabs from '@mui/material/Tabs'
import Tab from '@mui/material/Tab'
import { PageHeader } from '../../components/ui/PageHeader'
import { AppTextField } from '../../components/ui/AppTextField'
import { AppSelect } from '../../components/ui/AppSelect'
import { AppSwitch } from '../../components/ui/AppSwitch'
import { AppCheckboxGroup } from '../../components/ui/AppCheckboxGroup'
import { AppButton } from '../../components/ui/AppButton'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { Panel } from '../../shared/components/Panel'
import { useApiQuery, useApiMutation } from '../../shared/api/hooks'
import { queryKeys } from '../../shared/api/queryKeys'
import { settingsSchema, type SettingsFormValues } from '../../shared/forms/schemas'
import { settingsRequest } from '../../shared/api/payloads'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import type { SettingsView } from '../../shared/api/view-models'

export function SettingsPage() {
  const [tab, setTab] = useState('general')
  const [debug, setDebug] = useState(false)
  const [vault, setVault] = useState(false)
  const [channels, setChannels] = useState<string[]>(['Email', 'Webhook'])
  const { showSnackbar } = useSnackbar()
  const { data, isLoading, isError, refetch } = useApiQuery<SettingsView>(queryKeys.admin('settings'), '/api/v1/admin/settings')
  const save = useApiMutation<ReturnType<typeof settingsRequest>>({ path: '/api/v1/admin/settings', method: 'PUT', invalidate: [queryKeys.admin('settings')] })
  const form = useForm<SettingsFormValues>({ resolver: zodResolver(settingsSchema), values: data ? { environment: data.environment, logLevel: data.logLevel as SettingsFormValues['logLevel'], syncSource: data.syncSource, syncFrequency: data.syncFrequency, promptRetention: data.promptRetention, securityRetentionDays: data.securityRetentionDays, auditRetentionDays: data.auditRetentionDays, accessTokenMinutes: data.accessTokenMinutes, refreshTokenHours: data.refreshTokenHours } : undefined })

  if (isLoading) return <LoadingState label="Loading system settings…" />
  if (isError || !data) return <ErrorState onRetry={() => void refetch()} />

  return (
    <>
      <PageHeader title="System settings" description="Platform administrators configure runtime, directory synchronization, retention, secret providers and notification defaults. Every change is audited." actions={<AppButton variant="contained" loading={save.isPending} onClick={form.handleSubmit(async (values) => { await save.mutateAsync(settingsRequest(values)); showSnackbar('System settings saved.') })}>Save changes</AppButton>} />
      <Tabs value={tab} onChange={(_event, value) => setTab(value)} aria-label="System settings sections" sx={{ mb: 2.5 }}>
        <Tab label="General" value="general" /><Tab label="Organization sync" value="sync" /><Tab label="Security & retention" value="security" /><Tab label="Notifications" value="notifications" /><Tab label="Secret management" value="secrets" />
      </Tabs>
      {tab === 'general' ? <Panel title="Runtime environment" bodySx={{ p: 2.5 }}><Stack spacing={2.5} sx={{ maxWidth: 720 }}>
        <Controller name="environment" control={form.control} render={({ field }) => <AppSelect {...field} label="Environment" options={['Production', 'Staging', 'Development'].map((value) => ({ value, label: value }))} />} />
        <Controller name="logLevel" control={form.control} render={({ field }) => <AppSelect {...field} label="Log level" options={['Verbose', 'Debug', 'Information', 'Warning', 'Error'].map((value) => ({ value, label: value }))} />} />
        <AppTextField label="Internal gateway address" defaultValue="https://anex.corp.example" />
        <AppSwitch checked={debug} onChange={setDebug} label="Debug mode" />
        <Typography variant="body2" color="text.secondary">External telemetry is optional and off by default. Basic Serilog logging remains enabled.</Typography>
      </Stack></Panel> : null}
      {tab === 'sync' ? <Panel title="Organization API synchronization" bodySx={{ p: 2.5 }}><Stack spacing={2.5} sx={{ maxWidth: 720 }}><Controller name="syncSource" control={form.control} render={({ field }) => <AppTextField {...field} label="Synchronization source" />} /><Controller name="syncFrequency" control={form.control} render={({ field }) => <AppTextField {...field} label="Frequency" />} /><AppTextField label="Authentication" defaultValue={data.syncAuth} InputProps={{ readOnly: true }} /><AppTextField label="Failure retry policy" defaultValue="Exponential backoff · maximum 5 attempts" InputProps={{ readOnly: true }} /><Typography variant="body2" color="text.secondary">HR is authoritative. Conflicts are marked for confirmation or resolved by approved node override rules.</Typography></Stack></Panel> : null}
      {tab === 'security' ? <Panel title="Security and retention" bodySx={{ p: 2.5 }}><Stack spacing={2.5} sx={{ maxWidth: 720 }}><Controller name="promptRetention" control={form.control} render={({ field }) => <AppSelect {...field} label="Raw prompt and response retention" options={[{ value: 'none', label: 'Do not retain by default' }, { value: 'security-events', label: 'Retain only for security events' }]} />} /><Controller name="securityRetentionDays" control={form.control} render={({ field, fieldState }) => <AppTextField {...field} label="Security context days" type="number" onChange={(event) => field.onChange(Number(event.target.value))} error={fieldState.invalid} helperText={fieldState.error?.message} />} /><Controller name="auditRetentionDays" control={form.control} render={({ field, fieldState }) => <AppTextField {...field} label="Audit retention days" type="number" onChange={(event) => field.onChange(Number(event.target.value))} error={fieldState.invalid} helperText={fieldState.error?.message} />} /><Stack direction="row" spacing={2}><Controller name="accessTokenMinutes" control={form.control} render={({ field }) => <AppTextField {...field} label="Access token minutes" type="number" onChange={(event) => field.onChange(Number(event.target.value))} />} /><Controller name="refreshTokenHours" control={form.control} render={({ field }) => <AppTextField {...field} label="Refresh token hours" type="number" onChange={(event) => field.onChange(Number(event.target.value))} />} /></Stack></Stack></Panel> : null}
      {tab === 'notifications' ? <Panel title="Default notification channels" bodySx={{ p: 2.5 }}><Stack spacing={2.5} sx={{ maxWidth: 720 }}><AppCheckboxGroup label="Channels" value={channels} onChange={setChannels} options={['Email', 'Webhook', 'Slack', 'Teams', 'Feishu', 'WeCom'].map((value) => ({ value, label: value }))} /><AppTextField label="Default recipients" defaultValue="Platform operations, Security, Organization owners" /><Typography variant="body2" color="text.secondary">Connection secrets are injected at deployment and never returned to the browser.</Typography></Stack></Panel> : null}
      {tab === 'secrets' ? <Panel title="Secret management" bodySx={{ p: 2.5 }}><Stack spacing={2.5} sx={{ maxWidth: 720 }}><AppSwitch checked={vault} onChange={setVault} label="Use external Vault / KMS adapter" /><AppTextField label="Credential reference prefix" defaultValue="anex://production" disabled={!vault} /><Typography variant="body2" color="text.secondary">Vault and KMS are optional adapters. Minimal deployment uses ASP.NET Core Data Protection and system credential storage.</Typography></Stack></Panel> : null}
    </>
  )
}

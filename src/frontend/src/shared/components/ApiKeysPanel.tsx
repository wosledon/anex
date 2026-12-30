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

// Modified for the responsive dialog system (2026-12-23).
// Modified for validated keyboard-friendly key creation and protected one-time secrets (2026-12-29).
// Modified to align API key guidance headings (2026-12-30).
import { useId, useState } from 'react'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Controller, useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import Typography from '@mui/material/Typography'
import { AppButton } from '../../components/ui/AppButton'
import { AppCheckboxGroup } from '../../components/ui/AppCheckboxGroup'
import { AppDataGrid, type GridColDef } from '../../components/ui/AppDataGrid'
import { AppDatePicker } from '../../components/ui/AppDatePicker'
import { AppDialog } from '../../components/ui/AppDialog'
import { AppTextField } from '../../components/ui/AppTextField'
import { LoadingState, ErrorState } from '../../components/ui/StatePanels'
import { StatusChip } from '../../components/ui/StatusChip'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import { useApiMutation, useApiQuery } from '../api/hooks'
import { queryKeys } from '../api/queryKeys'
import { apiKeyCreateRequest } from '../api/payloads'
import { formatDate } from '../format'
import { useI18n } from '../i18n'
import { tokens } from '../../theme/tokens'
import type { components } from '../api-schema'
import type { ApiKeyView, QueryPage } from '../api/view-models'
import { CodeBlock } from './CodeBlock'
import { ConfirmDialog } from './ConfirmDialog'
import { Panel } from './Panel'

const scopeOptions = [
  { value: 'model:invoke', label: 'Invoke models · model:invoke' },
  { value: 'model:read', label: 'Read model catalog · model:read' },
  { value: 'quota:read', label: 'Read own quotas · quota:read' },
  { value: 'call:read', label: 'Read own calls · call:read' },
  { value: 'workspace:report', label: 'Report workspace context · workspace:report' },
  { value: 'telemetry:write', label: 'Write usage telemetry · telemetry:write' },
  { value: 'tool:report', label: 'Report tool events · tool:report' },
  { value: 'mcp:report', label: 'Report MCP events · mcp:report' },
]

const defaultExpiry = () => new Date(Date.now() + 90 * 86400000).toISOString().slice(0, 10)
const minimumExpiry = () => new Date().toISOString().slice(0, 10)
// Expiry is submitted at the end of the selected UTC day, so keep the exact backend limit within 365 days.
const maximumExpiry = () => new Date(Date.now() + 364 * 86400000).toISOString().slice(0, 10)

const createKeySchema = z.object({
  name: z
    .string()
    .refine((value) => value.trim().length > 0, 'Enter a name for the API key.')
    .max(120, 'API key names must be 120 characters or fewer.'),
  scopes: z.array(z.string()).min(1, 'Select at least one scope.'),
  expiresOn: z
    .string()
    .min(1, 'Choose an expiration date.')
    .refine((value) => value >= minimumExpiry() && value <= maximumExpiry(),
      'Choose an expiration date within the next 365 days.'),
})

type CreateKeyForm = z.infer<typeof createKeySchema>

const createKeyDefaults = (): CreateKeyForm => ({
  name: '',
  scopes: ['model:invoke', 'model:read'],
  expiresOn: defaultExpiry(),
})

export function ApiKeysPanel() {
  const { t } = useI18n()
  const { showSnackbar } = useSnackbar()
  const createFormId = useId()
  const createForm = useForm<CreateKeyForm>({
    resolver: zodResolver(createKeySchema),
    defaultValues: createKeyDefaults(),
  })
  const [createOpen, setCreateOpen] = useState(false)
  const [createdSecret, setCreatedSecret] = useState<string | null>(null)
  const [createdName, setCreatedName] = useState('')
  const [revokeTarget, setRevokeTarget] = useState<ApiKeyView | null>(null)

  const { data, isLoading, isError, refetch } = useApiQuery<QueryPage<ApiKeyView>>(
    queryKeys.employee('api-keys'),
    '/api/v1/me/api-keys',
  )
  const createMutation = useApiMutation<
    components['schemas']['CreateApiKeyRequest'],
    components['schemas']['CreateApiKeyResponse']
  >({
    path: '/api/v1/me/api-keys',
    method: 'POST',
    invalidate: [queryKeys.employee('api-keys')],
  })
  const revokeMutation = useApiMutation<components['schemas']['RevokeApiKeyRequest'] & { id: string }, ApiKeyView>({
    path: (body) => `/api/v1/me/api-keys/${body.id}/revoke`,
    method: 'POST',
    invalidate: [queryKeys.employee('api-keys')],
  })

  const createKey = async (values: CreateKeyForm) => {
    if (createMutation.isPending) return
    try {
      const response = await createMutation.mutateAsync(
        apiKeyCreateRequest({
          name: values.name.trim(),
          scopes: values.scopes,
          expiresAt: new Date(`${values.expiresOn}T23:59:59Z`).toISOString(),
        }),
      )
      setCreatedName(response.apiKey.name)
      setCreatedSecret(response.secret)
      createForm.reset(createKeyDefaults())
      setCreateOpen(false)
      showSnackbar(t('API key created. Copy the secret now.'))
    } catch (error) {
      showSnackbar(error instanceof Error ? error.message : t('Unable to create API key.'), 'error')
    }
  }

  const columns: GridColDef<ApiKeyView>[] = [
    { field: 'name', headerName: t('Name'), flex: 1, minWidth: 150 },
    {
      field: 'keyPrefix',
      headerName: t('Prefix'),
      width: 150,
      renderCell: ({ row }) => (
        <Typography component="code" sx={{ fontFamily: tokens.font.mono, fontSize: 12 }}>
          {row.keyPrefix}…
        </Typography>
      ),
    },
    {
      field: 'scopes',
      headerName: t('Scopes'),
      flex: 1.4,
      minWidth: 180,
      renderCell: ({ row }) => row.scopes.join(', '),
    },
    {
      field: 'status',
      headerName: t('Status'),
      width: 100,
      renderCell: ({ row }) => <StatusChip label={t(String(row.status))} />,
    },
    {
      field: 'expiresAt',
      headerName: t('Expires'),
      width: 130,
      valueFormatter: (value) => (value ? formatDate(String(value)) : t('Never')),
    },
    {
      field: 'lastUsedAt',
      headerName: t('Last used'),
      width: 130,
      valueFormatter: (value) => (value ? formatDate(String(value)) : t('Never')),
    },
    {
      field: 'actions',
      headerName: '',
      width: 90,
      sortable: false,
      filterable: false,
      renderCell: ({ row }) =>
        row.status === 'active' ? (
          <AppButton size="small" color="error" onClick={() => setRevokeTarget(row)}>
            {t('Revoke')}
          </AppButton>
        ) : null,
    },
  ]

  return (
    <>
      <Panel
        title={t('API keys')}
        description={t(
          'Use scoped API keys for API clients and service integrations. Keys are shown once, stored only as hashes and can be revoked at any time. Interactive sign-in and workload identity remain available.',
        )}
        actions={
          <AppButton variant="contained" onClick={() => setCreateOpen(true)}>
            {t('Create API key')}
          </AppButton>
        }
        bodySx={{ p: 2.5 }}
      >
        {isLoading ? (
          <LoadingState />
        ) : isError || !data ? (
          <ErrorState onRetry={() => void refetch()} />
        ) : (
          <AppDataGrid rows={data.items} columns={columns} />
        )}
        <Stack spacing={1.5} sx={{ mt: 2.5 }}>
          <Typography variant="subtitle2" component="h3">{t('Use an API key')}</Typography>
          <CodeBlock
            code={`curl "$ANEX_BASE_URL/v1/chat/completions" \\\n  -H "Authorization: Bearer $ANEX_API_KEY" \\\n  -H "Content-Type: application/json" \\\n  -d '{"model":"company-default","messages":[{"role":"user","content":"Hello"}]}'`}
          />
          <Typography variant="body2" color="text.secondary">
            {t(
              'Send the key as Authorization: Bearer <key> or X-API-Key: <key>. API keys are limited to the scopes you select and cannot access administrative APIs.',
            )}
          </Typography>
        </Stack>
      </Panel>

      <AppDialog
        open={createOpen}
        onClose={() => setCreateOpen(false)}
        dismissDisabled={createMutation.isPending}
        title={t('Create API key')}
        description={t('The secret is shown once after creation. Store it in a secret manager or environment variable.')}
        size="md"
        actions={
          <>
            <AppButton color="inherit" onClick={() => setCreateOpen(false)} disabled={createMutation.isPending}>
              {t('Cancel')}
            </AppButton>
            <AppButton
              type="submit"
              form={createFormId}
              variant="contained"
              loading={createMutation.isPending}
            >
              {t('Create API key')}
            </AppButton>
          </>
        }
      >
        <Box
          component="form"
          id={createFormId}
          onSubmit={createForm.handleSubmit(createKey)}
          noValidate
        >
          <Stack spacing={2.5} sx={{ pt: 1 }}>
            <Controller
              name="name"
              control={createForm.control}
              render={({ field, fieldState }) => (
                <AppTextField
                  {...field}
                  label={t('Key name')}
                  error={fieldState.invalid}
                  helperText={fieldState.error?.message ? t(fieldState.error.message) : undefined}
                  autoFocus
                />
              )}
            />
            <Controller
              name="scopes"
              control={createForm.control}
              render={({ field, fieldState }) => (
                <AppCheckboxGroup
                  {...field}
                  label={t('Scopes')}
                  options={scopeOptions.map((option) => ({ value: option.value, label: t(option.label) }))}
                  error={fieldState.invalid}
                  helperText={
                    fieldState.error?.message
                      ? t(fieldState.error.message)
                      : t('Choose only the scopes this client needs.')
                  }
                />
              )}
            />
            <Controller
              name="expiresOn"
              control={createForm.control}
              render={({ field, fieldState }) => (
                <AppDatePicker
                  {...field}
                  label={t('Expires on')}
                  required
                  inputProps={{ min: minimumExpiry(), max: maximumExpiry() }}
                  error={fieldState.invalid}
                  helperText={
                    fieldState.error?.message
                      ? t(fieldState.error.message)
                      : t('Maximum 365 days from creation.')
                  }
                />
              )}
            />
          </Stack>
        </Box>
      </AppDialog>

      <AppDialog
        open={createdSecret !== null}
        onClose={() => setCreatedSecret(null)}
        dismissDisabled
        title={t('API key created')}
        description={t('Copy this secret now. It will not be shown again.')}
        size="md"
        actions={
          <AppButton variant="contained" onClick={() => setCreatedSecret(null)}>
            {t('Done')}
          </AppButton>
        }
      >
        <Stack spacing={2} sx={{ pt: 1 }}>
          <Typography variant="body2">{t('{name} is ready to use.', { name: createdName })}</Typography>
          {createdSecret ? <CodeBlock code={createdSecret} language="text" /> : null}
          <Typography variant="body2" color="text.secondary">
            {t('Store it as ANEX_API_KEY and send it with Authorization: Bearer $ANEX_API_KEY or X-API-Key.')}
          </Typography>
        </Stack>
      </AppDialog>

      <ConfirmDialog
        open={revokeTarget !== null}
        onClose={() => setRevokeTarget(null)}
        title={t('Revoke API key?')}
        description={t('{name} will stop working immediately. This cannot be undone.', { name: revokeTarget?.name ?? '' })}
        confirmLabel={t('Revoke')}
        tone="error"
        loading={revokeMutation.isPending}
        onConfirm={async () => {
          if (!revokeTarget) return
          try {
            await revokeMutation.mutateAsync({ id: revokeTarget.id, reason: 'revoked-by-owner' })
            showSnackbar(t('API key revoked.'))
            setRevokeTarget(null)
          } catch (error) {
            showSnackbar(error instanceof Error ? error.message : t('Unable to revoke API key.'), 'error')
          }
        }}
      />
    </>
  )
}

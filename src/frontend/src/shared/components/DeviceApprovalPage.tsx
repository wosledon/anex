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
// Modified to focus the device code field and hint one-time-code input (2026-12-30).

import { useState, type FormEvent } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { AppButton } from '../../components/ui/AppButton'
import { AppTextField } from '../../components/ui/AppTextField'
import { apiRequest } from '../api/client'
import { useI18n } from '../i18n'
import type { components } from '../api-schema'

export function DeviceApprovalPage() {
  const [params] = useSearchParams()
  const [code, setCode] = useState(params.get('user_code') ?? '')
  const [loading, setLoading] = useState(false)
  const [approved, setApproved] = useState(false)
  const [error, setError] = useState('')
  const { t } = useI18n()

  const approve = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    setLoading(true)
    setError('')
    try {
      const request: components['schemas']['DeviceApprovalRequest'] = { userCode: code.trim() }
      await apiRequest('/api/v1/auth/device/approve', { method: 'POST', body: JSON.stringify(request) })
      setApproved(true)
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : t('Device authorization failed.'))
    } finally {
      setLoading(false)
    }
  }

  return (
    <Box component="main" sx={{ minHeight: '100vh', display: 'grid', placeItems: 'center', bgcolor: 'background.default', p: 3 }}>
      <Stack spacing={2} sx={{ width: '100%', maxWidth: 480 }}>
        <Typography component="h1" variant="h2">{t('Authorize a device')}</Typography>
        {approved ? (
          <Alert severity="success">{t('Device authorized. You can return to your application.')}</Alert>
        ) : (
          <>
            <Typography color="text.secondary">
              {t('Check that this code matches the one shown in your application before authorizing it.')}
            </Typography>
            <Stack component="form" spacing={2} onSubmit={approve}>
              <AppTextField
                label="Device code"
                value={code}
                onChange={(event) => setCode(event.target.value)}
                required
                fullWidth
                autoFocus
                autoComplete="one-time-code"
                inputProps={{ autoCapitalize: 'characters', spellCheck: false }}
              />
              {error ? <Alert severity="error">{error}</Alert> : null}
              <AppButton type="submit" variant="contained" loading={loading} disabled={!code.trim()}>
                {t('Authorize device')}
              </AppButton>
            </Stack>
          </>
        )}
        <AppButton component={Link} to="/">{t('Return to Anex')}</AppButton>
      </Stack>
    </Box>
  )
}

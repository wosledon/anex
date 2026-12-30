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
// Modified to return to a pending device authorization after sign-in (2026-12-25).
// Modified to restore safe return paths and use the shared workspace destination (2026-12-30).
// Modified to align error page heading hierarchy (2026-12-30).

import { useEffect, useRef, useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import CircularProgress from '@mui/material/CircularProgress'
import Alert from '@mui/material/Alert'
import { AppButton } from '../../components/ui/AppButton'
import { useAuth } from '../auth'
import { useI18n } from '../i18n'
import { canAccessRoute, defaultRouteForUser } from '../permissions'

export function AuthCallbackPage() {
  const { completeAuthorization, user, ready } = useAuth()
  const { t } = useI18n()
  const navigate = useNavigate()
  const started = useRef(false)
  const [completed, setCompleted] = useState(false)
  const [error, setError] = useState('')

  useEffect(() => {
    if (started.current) return
    started.current = true
    void completeAuthorization()
      .then(() => setCompleted(true))
      .catch((reason: unknown) =>
        setError(reason instanceof Error ? reason.message : t('Sign-in could not be completed.')),
      )
  }, [completeAuthorization, t])

  useEffect(() => {
    if (!ready || !user || !completed) return
    const returnTo = sessionStorage.getItem('anex.auth_return_to')
    sessionStorage.removeItem('anex.auth_return_to')
    navigate(returnTo && canAccessRoute(user, returnTo) ? returnTo : defaultRouteForUser(user), { replace: true })
  }, [completed, ready, user, navigate])

  return (
    <Box sx={{ minHeight: '100vh', display: 'grid', placeItems: 'center', bgcolor: 'background.default', p: 3 }}>
      <Stack spacing={2} alignItems="center" sx={{ maxWidth: 480, textAlign: 'center' }}>
        {error ? (
          <Alert severity="error" sx={{ width: '100%' }}>
            {error}
          </Alert>
        ) : (
          <>
            <CircularProgress />
            <Typography variant="h3" component="h1">{t('Completing company sign-in')}</Typography>
            <Typography color="text.secondary">
              {t('Verifying the authorization response and loading your permissions.')}
            </Typography>
          </>
        )}
        {error ? (
          <AppButton component={Link} to="/login">
            {t('Back to sign in')}
          </AppButton>
        ) : null}
      </Stack>
    </Box>
  )
}

export function ForbiddenPage() {
  const { t } = useI18n()
  return (
    <Box sx={{ minHeight: '100vh', display: 'grid', placeItems: 'center', bgcolor: 'background.default', p: 3 }}>
      <Stack spacing={2} alignItems="center" sx={{ maxWidth: 520, textAlign: 'center' }}>
        <Typography variant="h1">403</Typography>
        <Typography variant="h3" component="h2">{t('This area is outside your permissions')}</Typography>
        <Typography color="text.secondary">
          {t(
            'Your role or data scope does not include this page. Contact an administrator if you believe this is incorrect.',
          )}
        </Typography>
        <AppButton component={Link} to="/">
          {t('Return to my workspace')}
        </AppButton>
      </Stack>
    </Box>
  )
}

export function NotFoundPage() {
  const { t } = useI18n()
  return (
    <Box sx={{ minHeight: '100vh', display: 'grid', placeItems: 'center', bgcolor: 'background.default', p: 3 }}>
      <Stack spacing={2} alignItems="center" sx={{ maxWidth: 520, textAlign: 'center' }}>
        <Typography variant="h1">404</Typography>
        <Typography variant="h3" component="h2">{t('This page does not exist')}</Typography>
        <Typography color="text.secondary">{t('The link may be outdated or the page may have moved.')}</Typography>
        <AppButton component={Link} to="/">
          {t('Return to Anex')}
        </AppButton>
      </Stack>
    </Box>
  )
}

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
// Modified for buyer acceptance and live journey hardening (2026-12-22).
// Modified for the cross-surface Anex console redesign (2026-12-20).
// Modified for the soot and lime console redesign (2026-12-23).
// Modified to show configured identity providers and optional password sign-in (2026-12-24).
// Modified to preserve device authorization across sign-in (2026-12-25).
// Modified to keep single-argument provider authorization calls when no return path exists (2026-12-25).
// Modified to add sign-in discovery recovery, per-provider progress, and safe return paths (2026-12-30).
// Modified to compact the mobile layout and allow language switching before sign-in (2026-12-30).

import { useEffect, useState, type FormEvent } from 'react'
import { Navigate, useLocation, useNavigate } from 'react-router-dom'
import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import CircularProgress from '@mui/material/CircularProgress'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import Divider from '@mui/material/Divider'
import { alpha, useTheme } from '@mui/material/styles'
import { AppButton } from '../../components/ui/AppButton'
import { AppTextField } from '../../components/ui/AppTextField'
import { StatusChip } from '../../components/ui/StatusChip'
import { useAuth, beginAuthorization, SESSION_EXPIRED_KEY } from '../auth'
import { ApiError, apiRequest } from '../api/client'
import {
  canAccessRoute,
  defaultRouteForUser,
  demoAdmin,
  demoEmployee,
  safeReturnPath,
} from '../permissions'
import { tokens } from '../../theme/tokens'
import { useI18n } from '../i18n'
import type { components } from '../api-schema'

type AuthProviderDiscovery = components['schemas']['AuthProviderDiscoveryResponse']

function TraceNode({ kind, value }: { kind: string; value: string }) {
  const { t } = useI18n()
  return (
    <Box
      sx={{
        p: 1.5,
        border: 1,
        borderColor: 'divider',
        borderRadius: `${tokens.radius.medium}px`,
        bgcolor: 'background.default',
        minWidth: 0,
      }}
    >
      <Typography
        variant="caption"
        sx={{
          display: 'block',
          color: tokens.color.inkSubtle,
          fontFamily: tokens.font.mono,
          fontSize: 10.5,
          letterSpacing: '0.02em',
        }}
      >
        {t(kind)}
      </Typography>
      <Typography noWrap sx={{ mt: 0.5, fontSize: 13, fontWeight: 500, color: 'text.primary' }}>
        {value}
      </Typography>
    </Box>
  )
}

function TraceConnector() {
  return (
    <Box
      aria-hidden="true"
      sx={{
        position: 'relative',
        width: { xs: '1px', sm: '100%' },
        height: { xs: '20px', sm: '1px' },
        bgcolor: tokens.color.lineStrong,
        justifySelf: 'center',
        overflow: 'hidden',
      }}
    >
      <Box
        sx={{
          display: { xs: 'none', sm: 'block' },
          position: 'absolute',
          top: -2.5,
          left: 0,
          width: 6,
          height: 6,
          borderRadius: '50%',
          bgcolor: 'primary.main',
          animation: 'anex-trace-x 2.8s linear infinite',
        }}
      />
      <Box
        sx={{
          display: { xs: 'block', sm: 'none' },
          position: 'absolute',
          left: -2.5,
          top: 0,
          width: 6,
          height: 6,
          borderRadius: '50%',
          bgcolor: 'primary.main',
          animation: 'anex-trace-y 2.8s linear infinite',
        }}
      />
    </Box>
  )
}

function TracePreview() {
  const { t } = useI18n()
  return (
    <Box
      role="img"
      aria-label={t('Route evaluation preview: model, policy and supplier')}
      sx={{
        p: { xs: 2, sm: 2.5 },
        border: 1,
        borderColor: 'divider',
        borderRadius: `${tokens.radius.xl}px`,
        bgcolor: 'background.paper',
        backgroundImage: 'none',
      }}
    >
      <Stack direction="row" alignItems="center" justifyContent="space-between" spacing={2} sx={{ mb: 2 }}>
        <Stack direction="row" spacing={1} alignItems="center">
          <Box aria-hidden="true" sx={{ width: 6, height: 6, borderRadius: '50%', bgcolor: 'primary.main' }} />
          <Typography
            variant="caption"
            sx={{ color: 'text.secondary', fontFamily: tokens.font.mono, fontSize: 11, letterSpacing: '0.01em' }}
          >
            {t('Route evaluation')}
          </Typography>
        </Stack>
        <Typography
          variant="caption"
          sx={{ color: tokens.color.inkSubtle, fontFamily: tokens.font.mono, fontSize: 10.5, display: { xs: 'none', sm: 'block' } }}
        >
          OpenAI Chat Completions
        </Typography>
      </Stack>
      <Box
        sx={{
          display: 'grid',
          gridTemplateColumns: { xs: '1fr', sm: '1fr 28px 1fr 28px 1fr' },
          alignItems: 'center',
          columnGap: 0,
          rowGap: 0,
        }}
      >
        <TraceNode kind="Model" value="Atlas Code 70B" />
        <TraceConnector />
        <TraceNode kind="Policy" value={t('Priority failover')} />
        <TraceConnector />
        <TraceNode kind="Supplier" value="Northstar Inference" />
      </Box>
      <Stack
        direction="row"
        alignItems="center"
        justifyContent="space-between"
        spacing={2}
        sx={{ mt: 2, pt: 1.5, borderTop: 1, borderColor: 'divider' }}
      >
        <Typography
          variant="caption"
          sx={{ color: tokens.color.inkSubtle, fontFamily: tokens.font.mono, fontSize: 10.5 }}
          noWrap
        >
          trace 01K8X0000000001
        </Typography>
        <Stack direction="row" spacing={0.75} alignItems="center">
          <Box aria-hidden="true" sx={{ width: 5, height: 5, borderRadius: '50%', bgcolor: 'success.main' }} />
          <Typography variant="caption" sx={{ color: 'text.secondary', fontSize: 11.5 }}>
            {t('Audit event recorded')}
          </Typography>
        </Stack>
      </Stack>
    </Box>
  )
}

export function LoginPage() {
  const { user, ready, loginDemo, loginDevelopment, loginWithPassword } = useAuth()
  const { t, locale, setLocale } = useI18n()
  const navigate = useNavigate()
  const location = useLocation()
  const theme = useTheme()
  const [pendingProviderId, setPendingProviderId] = useState<string | null>(null)
  const [passwordLoading, setPasswordLoading] = useState(false)
  const [providersLoading, setProvidersLoading] = useState(import.meta.env.VITE_API_MODE === 'live')
  const [providersError, setProvidersError] = useState('')
  const [authError, setAuthError] = useState('')
  const [providersReload, setProvidersReload] = useState(0)
  const [authProviders, setAuthProviders] = useState<AuthProviderDiscovery | null>(null)
  const [sessionExpired, setSessionExpired] = useState(() => {
    if (typeof sessionStorage === 'undefined') return false
    return sessionStorage.getItem(SESSION_EXPIRED_KEY) === '1'
  })
  const [username, setUsername] = useState('')
  const [password, setPassword] = useState('')
  const [developmentLoading, setDevelopmentLoading] = useState<'admin' | 'employee' | null>(null)
  const from = safeReturnPath((location.state as { from?: string } | null)?.from)

  useEffect(() => {
    if (sessionExpired) sessionStorage.removeItem(SESSION_EXPIRED_KEY)
  }, [sessionExpired])

  useEffect(() => {
    if (import.meta.env.VITE_API_MODE !== 'live') return
    let active = true
    void apiRequest<AuthProviderDiscovery>('/api/v1/auth/providers')
      .then((providers) => {
        if (active) setAuthProviders(providers)
      })
      .catch((error: unknown) => {
        if (active) setProvidersError(error instanceof Error ? error.message : t('Sign-in options could not be loaded.'))
      })
      .finally(() => {
        if (active) setProvidersLoading(false)
      })
    return () => {
      active = false
    }
  }, [providersReload, t])

  const enterDemo = (destination: 'admin' | 'employee') => {
    setSessionExpired(false)
    loginDemo(destination)
    const demoUser = destination === 'admin' ? demoAdmin : demoEmployee
    navigate(from && canAccessRoute(demoUser, from) ? from : defaultRouteForUser(demoUser), { replace: true })
  }

  const signIn = async (providerId: string) => {
    setPendingProviderId(providerId)
    setAuthError('')
    setSessionExpired(false)
    try {
      if (from) {
        await beginAuthorization(providerId, from)
      } else {
        await beginAuthorization(providerId)
      }
    } catch (error) {
      setPendingProviderId(null)
      setAuthError(error instanceof Error ? error.message : t('Sign-in could not start.'))
    }
  }

  const signInWithPassword = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    if (passwordLoading || pendingProviderId) return
    setPasswordLoading(true)
    setAuthError('')
    setSessionExpired(false)
    try {
      const signedInUser = await loginWithPassword(username, password)
      navigate(from && canAccessRoute(signedInUser, from) ? from : defaultRouteForUser(signedInUser), { replace: true })
    } catch (error) {
      const message = error instanceof ApiError && error.status === 401
        ? t('The sign-in details are incorrect.')
        : error instanceof Error
          ? error.message
          : t('The sign-in details are incorrect.')
      setAuthError(message)
    } finally {
      setPasswordLoading(false)
    }
  }

  if (user && ready) {
    return <Navigate to={from && canAccessRoute(user, from) ? from : defaultRouteForUser(user)} replace />
  }

  if (user && !ready) {
    return (
      <Box sx={{ minHeight: '100svh', display: 'grid', placeItems: 'center', bgcolor: 'background.default' }}>
        <Stack direction="row" spacing={1.5} alignItems="center" role="status">
          <CircularProgress size={20} />
          <Typography color="text.secondary">{t('Restoring your session…')}</Typography>
        </Stack>
      </Box>
    )
  }

  return (
    <Box
      sx={{
        minHeight: '100svh',
        display: 'grid',
        gridTemplateColumns: { xs: '1fr', lg: 'minmax(0, 1.12fr) minmax(440px, 0.88fr)' },
        gridTemplateRows: { xs: 'auto minmax(0, 1fr)', lg: 'minmax(0, 1fr)' },
        bgcolor: 'background.default',
        color: 'text.primary',
      }}
    >
      <Box
        sx={{
          position: 'relative',
          overflow: 'hidden',
          display: 'flex',
          flexDirection: 'column',
          justifyContent: 'space-between',
          gap: { xs: 3, lg: 5 },
          p: { xs: 3, sm: 5, lg: 7 },
          minHeight: { xs: 'auto', lg: '100vh' },
          borderRight: { lg: 1 },
          borderColor: 'divider',
        }}
      >
        <Box
          aria-hidden="true"
          sx={{
            position: 'absolute',
            inset: 0,
            pointerEvents: 'none',
            backgroundImage: `radial-gradient(${alpha(theme.palette.divider, 0.55)} 1px, transparent 1px)`,
            backgroundSize: '28px 28px',
            maskImage: 'linear-gradient(to bottom, black, transparent 78%)',
            opacity: 0.7,
          }}
        />
        <Box
          aria-hidden="true"
          sx={{
            position: 'absolute',
            inset: 0,
            pointerEvents: 'none',
            backgroundImage: `radial-gradient(circle at 26% 62%, ${alpha(theme.palette.primary.main, 0.08)}, transparent 48%)`,
          }}
        />
        <Stack direction="row" spacing={1.5} alignItems="center" sx={{ position: 'relative', zIndex: 1 }}>
          <Box
            sx={{
              width: 32,
              height: 32,
              display: 'grid',
              placeItems: 'center',
              borderRadius: `${tokens.radius.small + 2}px`,
              bgcolor: 'primary.main',
              color: 'primary.contrastText',
            }}
          >
            <Box component="svg" viewBox="0 0 32 32" sx={{ width: 18, height: 18 }} aria-hidden="true">
              <path d="M5 26 16 5l11 21h-6l-5-10-5 10H5Z" fill="currentColor" />
              <path d="M12 23h8" stroke="currentColor" strokeWidth="2.5" />
            </Box>
          </Box>
          <Typography variant="h5" component="div" sx={{ letterSpacing: '-0.03em' }} translate="no">
            Anex
          </Typography>
        </Stack>
        <Box sx={{ position: 'relative', zIndex: 1, maxWidth: 780, display: { xs: 'none', lg: 'block' } }}>
          <Typography
            component="p"
            sx={{
              fontSize: { xs: 'clamp(42px, 11vw, 58px)', md: 'clamp(58px, 5.6vw, 86px)' },
              lineHeight: 0.98,
              fontWeight: 500,
              letterSpacing: '-0.055em',
              color: 'text.primary',
              animation: 'anex-rise 700ms cubic-bezier(0.22, 1, 0.36, 1) both',
            }}
          >
            {t('Enterprise AI gateway')}
            <Box component="span" sx={{ color: 'primary.main' }}>
              .
            </Box>
          </Typography>
          <Typography
            sx={{
              mt: 2.5,
              maxWidth: 640,
              fontSize: { xs: 16, md: 18 },
              lineHeight: 1.6,
              color: 'text.secondary',
              animation: 'anex-rise 700ms cubic-bezier(0.22, 1, 0.36, 1) 100ms both',
            }}
          >
            {t(
              'Route every model call through one policy checkpoint. OpenAI, OpenAI Responses and Anthropic Messages keep their native protocols.',
            )}
          </Typography>
          <Typography
            variant="caption"
            sx={{
              display: 'block',
              mt: 2,
              color: tokens.color.inkSubtle,
              fontFamily: tokens.font.mono,
              fontSize: 11,
              letterSpacing: '0.01em',
              animation: 'anex-rise 700ms cubic-bezier(0.22, 1, 0.36, 1) 160ms both',
            }}
          >
            {t('Native protocols')} · OpenAI · OpenAI Responses · Anthropic Messages
          </Typography>
          <Box
            sx={{
              mt: 4,
              maxWidth: 700,
              display: { xs: 'none', lg: 'block' },
              animation: 'anex-rise 700ms cubic-bezier(0.22, 1, 0.36, 1) 220ms both',
            }}
          >
            <TracePreview />
          </Box>
        </Box>
        <Typography
          variant="caption"
          sx={{
            position: 'relative',
            zIndex: 1,
            color: tokens.color.inkSubtle,
            fontFamily: tokens.font.mono,
            fontSize: 10.5,
            display: { xs: 'none', lg: 'block' },
          }}
          translate="no"
        >
          Anex v1.0 · Apache 2.0
        </Typography>
      </Box>
      <Box
        component="main"
        sx={{
          display: 'flex',
          alignItems: { xs: 'flex-start', lg: 'center' },
          justifyContent: 'center',
          p: { xs: 3, sm: 5, lg: 6 },
          bgcolor: 'background.default',
        }}
      >
        <Box
          sx={{
            width: '100%',
            maxWidth: 440,
            animation: 'anex-rise 700ms cubic-bezier(0.22, 1, 0.36, 1) 120ms both',
          }}
        >
          <Stack direction="row" justifyContent="space-between" alignItems="center" spacing={1}>
            <Typography
              variant="overline"
              sx={{ color: 'primary.main', fontFamily: tokens.font.mono, fontSize: 11 }}
            >
              {t('Secure access')}
            </Typography>
            <AppButton
              size="small"
              variant="text"
              onClick={() => setLocale(locale === 'en' ? 'zh-CN' : 'en')}
              aria-label={t(locale === 'en' ? 'Switch to 简体中文' : 'Switch to English')}
              sx={{ flexShrink: 0, whiteSpace: 'nowrap', px: 1 }}
            >
              {locale === 'en' ? '中文' : 'EN'}
            </AppButton>
          </Stack>
          <Typography
            variant="h2"
            component="h1"
            sx={{ mt: 1, fontSize: { xs: 30, md: 36 }, letterSpacing: '-0.04em' }}
          >
            {t('Sign in to Anex')}
          </Typography>
          <Typography color="text.secondary" sx={{ mt: 1.25 }}>
            {t('Choose an enabled sign-in method. MFA and conditional access stay with your identity provider.')}
          </Typography>
          {sessionExpired ? (
            <Alert severity="warning" sx={{ mt: 2 }}>
              {t('Your session has expired. Please sign in again.')}
            </Alert>
          ) : null}
          <Stack direction="row" spacing={0.75} useFlexGap flexWrap="wrap" sx={{ my: 3 }}>
            {['model:invoke', 'workspace:report', 'telemetry:write', 'tool:report', 'mcp:report'].map((scope) => (
              <StatusChip key={scope} label={scope} tone="info" variant="outlined" />
            ))}
          </Stack>
          {providersLoading ? (
            <Stack direction="row" spacing={1} alignItems="center" aria-live="polite" sx={{ my: 2 }}>
              <CircularProgress size={16} />
              <Typography color="text.secondary">{t('Loading sign-in options…')}</Typography>
            </Stack>
          ) : null}
          {providersError ? (
            <Alert
              severity="error"
              sx={{ my: 2 }}
              action={
                <AppButton
                  color="inherit"
                  size="small"
                  onClick={() => {
                    setProvidersLoading(true)
                    setProvidersError('')
                    setProvidersReload((value) => value + 1)
                  }}
                >
                  {t('Try again')}
                </AppButton>
              }
            >
              {providersError}
            </Alert>
          ) : null}
          {authError ? <Alert severity="error" sx={{ my: 2 }}>{authError}</Alert> : null}
          {authProviders?.providers.map((provider, index) => (
            <AppButton
              key={provider.id}
              fullWidth
              size="large"
              variant={index === 0 ? 'contained' : 'outlined'}
              loading={pendingProviderId === provider.id}
              loadingLabel="Connecting…"
              disabled={pendingProviderId !== null || passwordLoading || providersLoading}
              onClick={() => void signIn(provider.id)}
              sx={{ mb: 1 }}
            >
              {t('Continue with {provider}', { provider: provider.displayName })}
            </AppButton>
          ))}
          {authProviders?.localPasswordEnabled ? (
            <>
              {authProviders.providers.length ? (
                <Stack direction="row" spacing={1.5} alignItems="center" sx={{ my: 2.5 }}>
                  <Divider sx={{ flexGrow: 1 }} />
                  <Typography variant="caption" color="text.secondary">
                    {t('Or sign in with an account')}
                  </Typography>
                  <Divider sx={{ flexGrow: 1 }} />
                </Stack>
              ) : null}
              <Box component="form" onSubmit={(event) => void signInWithPassword(event)}>
                <Stack spacing={1.5}>
                  <AppTextField
                    label={t('Username or email')}
                    name="username"
                    autoComplete="username"
                    value={username}
                    onChange={(event) => {
                      setUsername(event.target.value)
                      if (authError) setAuthError('')
                    }}
                    required
                    fullWidth
                    disabled={passwordLoading || pendingProviderId !== null}
                  />
                  <AppTextField
                    label={t('Sign-in password')}
                    name="password"
                    type="password"
                    autoComplete="current-password"
                    value={password}
                    onChange={(event) => {
                      setPassword(event.target.value)
                      if (authError) setAuthError('')
                    }}
                    required
                    fullWidth
                    disabled={passwordLoading || pendingProviderId !== null}
                  />
                  <AppButton
                    type="submit"
                    fullWidth
                    size="large"
                    variant={authProviders.providers.length ? 'outlined' : 'contained'}
                    loading={passwordLoading}
                    loadingLabel="Signing in…"
                    disabled={pendingProviderId !== null}
                  >
                    {t('Sign in')}
                  </AppButton>
                </Stack>
              </Box>
            </>
          ) : null}
          {import.meta.env.VITE_ENABLE_DEVELOPMENT_LOGIN === 'true' ? (
            <Stack spacing={1.25} sx={{ mt: 1.5 }}>
              <AppButton
                fullWidth
                size="large"
                variant="outlined"
                loading={developmentLoading === 'admin'}
                disabled={pendingProviderId !== null || passwordLoading}
                onClick={async () => {
                  setDevelopmentLoading('admin')
                  setAuthError('')
                  setSessionExpired(false)
                  try {
                    const signedInUser = await loginDevelopment('dev-platform-admin')
                    navigate(from && canAccessRoute(signedInUser, from) ? from : defaultRouteForUser(signedInUser), {
                      replace: true,
                    })
                  } catch (error) {
                    setAuthError(error instanceof Error ? error.message : t('Development sign-in failed.'))
                  } finally {
                    setDevelopmentLoading(null)
                  }
                }}
              >
                {t('Development admin sign-in')}
              </AppButton>
              <AppButton
                fullWidth
                size="large"
                variant="outlined"
                loading={developmentLoading === 'employee'}
                disabled={pendingProviderId !== null || passwordLoading}
                onClick={async () => {
                  setDevelopmentLoading('employee')
                  setAuthError('')
                  setSessionExpired(false)
                  try {
                    const signedInUser = await loginDevelopment('dev-employee')
                    navigate(from && canAccessRoute(signedInUser, from) ? from : defaultRouteForUser(signedInUser), {
                      replace: true,
                    })
                  } catch (error) {
                    setAuthError(error instanceof Error ? error.message : t('Development sign-in failed.'))
                  } finally {
                    setDevelopmentLoading(null)
                  }
                }}
              >
                {t('Development employee sign-in')}
              </AppButton>
            </Stack>
          ) : null}
          {authProviders && authProviders.providers.length === 0 && !authProviders.localPasswordEnabled ? (
            <Typography role="status" color="text.secondary" sx={{ mt: 2 }}>
              {t('No sign-in method is configured. Ask your administrator to configure an identity provider.')}
            </Typography>
          ) : null}
          {import.meta.env.VITE_API_MODE !== 'live' ? (
            <>
              <Stack direction="row" spacing={1.5} alignItems="center" sx={{ my: 3 }}>
                <Divider sx={{ flexGrow: 1 }} />
                <Typography variant="caption" color="text.secondary" sx={{ fontFamily: tokens.font.mono, fontSize: 11 }}>
                  {t('Local preview')}
                </Typography>
                <Divider sx={{ flexGrow: 1 }} />
              </Stack>
              <Stack direction="column" spacing={1.25}>
                <AppButton fullWidth variant="outlined" onClick={() => enterDemo('employee')}>
                  {t('Explore employee workspace')}
                </AppButton>
                <AppButton fullWidth variant="outlined" onClick={() => enterDemo('admin')}>
                  {t('Explore admin console')}
                </AppButton>
              </Stack>
              <Typography variant="caption" color="text.secondary" sx={{ mt: 2.5, display: 'block', lineHeight: 1.55 }}>
                {t('Demo sessions use local mock data. Configure authentication providers and live API variables for deployment sign-in.')}
              </Typography>
            </>
          ) : null}
        </Box>
      </Box>
    </Box>
  )
}

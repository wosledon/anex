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

import { useState } from 'react'
import { Navigate, useLocation, useNavigate } from 'react-router-dom'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import Divider from '@mui/material/Divider'
import { AppButton } from '../../components/ui/AppButton'
import { StatusChip } from '../../components/ui/StatusChip'
import { useAuth, beginAuthorization } from '../auth'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import { tokens } from '../../theme/tokens'
import { useI18n } from '../i18n'

export function LoginPage() {
  const { user, loginDemo, loginDevelopment } = useAuth()
  const { t } = useI18n()
  const navigate = useNavigate()
  const location = useLocation()
  const [loading, setLoading] = useState(false)
  const [developmentLoading, setDevelopmentLoading] = useState<'admin' | 'employee' | null>(null)
  const { showSnackbar } = useSnackbar()
  const from = (location.state as { from?: string } | null)?.from

  const enterDemo = (destination: 'admin' | 'employee') => {
    loginDemo(destination)
    navigate(from ?? (destination === 'admin' ? '/admin' : '/employee'), { replace: true })
  }

  const signIn = async () => {
    setLoading(true)
    try {
      await beginAuthorization()
    } catch (error) {
      setLoading(false)
      showSnackbar(error instanceof Error ? error.message : t('Company sign-in could not start.'), 'error')
    }
  }

  if (user)
    return (
      <Navigate
        to={
          from ?? (user.roles.includes('employee') && !user.roles.includes('platform-admin') ? '/employee' : '/admin')
        }
        replace
      />
    )

  return (
    <Box
      sx={{
        minHeight: '100vh',
        display: 'grid',
        gridTemplateColumns: { xs: '1fr', lg: 'minmax(420px, 0.9fr) minmax(520px, 1.1fr)' },
        bgcolor: 'background.paper',
      }}
    >
      <Box
        sx={{
          bgcolor: 'secondary.main',
          color: 'white',
          p: { xs: 4, md: 7 },
          display: 'flex',
          flexDirection: 'column',
          justifyContent: 'space-between',
          minHeight: { xs: 300, lg: '100vh' },
        }}
      >
        <Stack direction="row" spacing={1.5} alignItems="center">
          <Box component="svg" viewBox="0 0 32 32" sx={{ width: 30, height: 30 }} aria-hidden="true">
            <path d="M5 26 16 5l11 21h-6l-5-10-5 10H5Z" fill="currentColor" />
            <path d="M12 23h8" stroke="currentColor" strokeWidth="2.5" />
          </Box>
          <Typography variant="h5">Anex</Typography>
        </Stack>
        <Box sx={{ my: 6 }}>
          <Typography variant="h1" sx={{ color: 'secondary.contrastText', maxWidth: 520 }}>
            {t('One signal desk for enterprise AI.')}
          </Typography>
          <Typography variant="body1" sx={{ color: 'secondary.contrastText', opacity: 0.66, mt: 2, maxWidth: 500 }}>
            {t('Trace every request, govern every route and keep personal workspaces private.')}
          </Typography>
          <Box
            component="svg"
            viewBox="0 0 520 190"
            sx={{ width: '100%', maxWidth: 540, mt: 5 }}
            role="img"
            aria-label={t('Illustration of a model route passing through a policy node to two suppliers')}
          >
            <path
              d="M80 95 C150 95 150 55 220 55 S310 135 380 135"
              fill="none"
              stroke={tokens.color.tealBright}
              strokeWidth="2"
            />
            <path
              d="M220 55 C300 55 310 45 380 45"
              fill="none"
              stroke={tokens.color.white}
              strokeOpacity="0.34"
              strokeWidth="1.5"
              strokeDasharray="5 5"
            />
            {[
              { x: 45, y: 70, label: t('Model') },
              { x: 190, y: 30, label: t('Policy') },
              { x: 345, y: 20, label: t('Primary') },
              { x: 345, y: 110, label: t('Failover') },
            ].map((node) => (
              <g key={node.label}>
                <rect
                  x={node.x}
                  y={node.y}
                  width="130"
                  height="50"
                  rx="8"
                  fill={tokens.color.white}
                  fillOpacity="0.06"
                  stroke={tokens.color.white}
                  strokeOpacity="0.24"
                />
                <circle cx={node.x + 18} cy={node.y + 25} r="4" fill={tokens.color.tealBright} />
                <text
                  x={node.x + 32}
                  y={node.y + 30}
                  fill={tokens.color.white}
                  fontSize="13"
                  fontFamily={tokens.font.sans}
                >
                  {node.label}
                </text>
              </g>
            ))}
          </Box>
        </Box>
        <Typography variant="caption" sx={{ color: 'secondary.contrastText', opacity: 0.42 }}>
          {t('Anex v1.0 · Enterprise AI operations console')}
        </Typography>
      </Box>
      <Box component="main" sx={{ display: 'grid', placeItems: 'center', p: { xs: 3, md: 7 } }}>
        <Box sx={{ width: '100%', maxWidth: 460 }}>
          <Typography variant="h2" component="h1">
            {t('Sign in to Anex')}
          </Typography>
          <Typography color="text.secondary" sx={{ mt: 1 }}>
            {t('Use your company identity. MFA and conditional access stay with your identity provider.')}
          </Typography>
          <Stack spacing={1.5} sx={{ my: 4 }}>
            {['model:invoke', 'workspace:report', 'telemetry:write', 'tool:report', 'mcp:report'].map((scope) => (
              <StatusChip key={scope} label={scope} tone="info" variant="outlined" sx={{ width: 'fit-content' }} />
            ))}
          </Stack>
          <AppButton fullWidth size="large" variant="contained" loading={loading} onClick={() => void signIn()}>
            {t('Continue with company SSO')}
          </AppButton>
          {import.meta.env.VITE_ENABLE_DEVELOPMENT_LOGIN === 'true' ? (
            <Stack spacing={1.5} sx={{ mt: 2 }}>
              <AppButton
                fullWidth
                variant="outlined"
                loading={developmentLoading === 'admin'}
                onClick={async () => {
                  setDevelopmentLoading('admin')
                  try {
                    await loginDevelopment('dev-platform-admin')
                    navigate('/admin', { replace: true })
                  } catch (error) {
                    showSnackbar(error instanceof Error ? error.message : t('Development sign-in failed.'), 'error')
                  } finally {
                    setDevelopmentLoading(null)
                  }
                }}
              >
                {t('Development admin sign-in')}
              </AppButton>
              <AppButton
                fullWidth
                variant="outlined"
                loading={developmentLoading === 'employee'}
                onClick={async () => {
                  setDevelopmentLoading('employee')
                  try {
                    await loginDevelopment('dev-employee')
                    navigate('/employee', { replace: true })
                  } catch (error) {
                    showSnackbar(error instanceof Error ? error.message : t('Development sign-in failed.'), 'error')
                  } finally {
                    setDevelopmentLoading(null)
                  }
                }}
              >
                {t('Development employee sign-in')}
              </AppButton>
            </Stack>
          ) : null}
          <Stack direction="row" spacing={2} alignItems="center" sx={{ my: 3 }}>
            <Divider sx={{ flexGrow: 1 }} />
            <Typography variant="caption" color="text.secondary">
              {t('Local preview')}
            </Typography>
            <Divider sx={{ flexGrow: 1 }} />
          </Stack>
          <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1.5}>
            <AppButton fullWidth variant="outlined" onClick={() => enterDemo('employee')}>
              {t('Explore employee workspace')}
            </AppButton>
            <AppButton fullWidth variant="outlined" onClick={() => enterDemo('admin')}>
              {t('Explore admin console')}
            </AppButton>
          </Stack>
          <Typography variant="caption" color="text.secondary" sx={{ mt: 3, display: 'block' }}>
            {t('Demo sessions use local mock data. Configure OIDC and live API variables to connect your deployment.')}
          </Typography>
        </Box>
      </Box>
    </Box>
  )
}

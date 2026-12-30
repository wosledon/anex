/* eslint-disable react-refresh/only-export-components */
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
// Modified to support provider selection and local-password sign-in (2026-12-24).
// Modified to preserve a pending device authorization across sign-in (2026-12-25).
// Modified to preserve safe return paths and handle expired sessions (2026-12-30).

import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react'
import { getLocale, translate } from './i18n'
import type { components } from './api-schema'
import { apiRequest, refreshAccessToken, setAccessToken, setSessionExpiredHandler } from './api/client'
import {
  demoAdmin,
  demoEmployee,
  permissionsFromBackend,
  rolesFromBackend,
  safeReturnPath,
  type SessionUser,
} from './permissions'

type AuthContextValue = {
  user: SessionUser | null
  ready: boolean
  loginDemo: (destination: 'admin' | 'employee') => void
  loginDevelopment: (subject: 'dev-platform-admin' | 'dev-employee') => Promise<SessionUser>
  loginWithPassword: (username: string, password: string) => Promise<SessionUser>
  completeAuthorization: () => Promise<void>
  logout: () => Promise<void>
}

// Auth responses are anonymous ActionResult payloads in the current OpenAPI.
// Prefer generated schemas automatically when the backend adds response metadata.
type GeneratedOrFallback<K extends string, Fallback> = K extends keyof components['schemas']
  ? components['schemas'][K]
  : Fallback
type AuthorizationStartResponse = GeneratedOrFallback<
  'AuthorizationStartResponse',
  { authorizationUrl: string; state: string; codeVerifier: string; expiresAt: string }
>
type TokenResponse = GeneratedOrFallback<
  'TokenResponse',
  { access_token: string; token_type: string; expires_in: number; refresh_token?: string | null; scope?: string | null }
>
type UserInfoResponse = GeneratedOrFallback<
  'UserInfoResponse',
  {
    sub: string
    employeeId: string
    orgNodeId: string
    sessionId: string
    roles: string[]
    scope: string
    name?: string | null
    email?: string | null
  }
>
type PermissionSetResponse = GeneratedOrFallback<
  'PermissionSetResponse',
  { employeeId: string; orgNodeId: string; roles: string[]; permissions: string[]; modelIds: string[] }
>
type DevelopmentLoginRequest = GeneratedOrFallback<
  'DevelopmentLoginRequest',
  { subject: string; clientId?: string; deviceId?: string }
>

const AuthContext = createContext<AuthContextValue | null>(null)
const SESSION_KEY = 'anex.session'
const DEVICE_ID_KEY = 'anex.browserDeviceId'
export const SESSION_EXPIRED_KEY = 'anex.session_expired'

function loadSession(): SessionUser | null {
  try {
    const raw = localStorage.getItem(SESSION_KEY)
    return raw ? (JSON.parse(raw) as SessionUser) : null
  } catch {
    return null
  }
}

function base64UrlEncode(bytes: Uint8Array) {
  return btoa(String.fromCharCode(...bytes))
    .replaceAll('+', '-')
    .replaceAll('/', '_')
    .replaceAll('=', '')
}

function browserDeviceId() {
  const existing = localStorage.getItem(DEVICE_ID_KEY)
  if (existing) return existing
  const created = crypto.randomUUID?.() ?? base64UrlEncode(crypto.getRandomValues(new Uint8Array(16)))
  localStorage.setItem(DEVICE_ID_KEY, created)
  return created
}

async function loadSessionUser(token: TokenResponse): Promise<SessionUser> {
  setAccessToken(token.access_token)
  try {
    const [profile, permissionSet] = await Promise.all([
      apiRequest<UserInfoResponse>('/oauth/userinfo'),
      apiRequest<PermissionSetResponse>('/api/v1/me/permissions'),
    ])
    return {
      id: profile.employeeId || profile.sub,
      name: profile.name || profile.email || 'Anex user',
      email: profile.email || '',
      organization: profile.orgNodeId || permissionSet.orgNodeId || 'Anex',
      roles: rolesFromBackend(permissionSet.roles.length ? permissionSet.roles : profile.roles),
      permissions: permissionsFromBackend(permissionSet.permissions),
      scopes: (profile.scope || token.scope || '').split(' ').filter(Boolean),
    }
  } catch (error) {
    setAccessToken(null)
    throw error
  }
}

function persistSession(user: SessionUser) {
  localStorage.setItem(SESSION_KEY, JSON.stringify(user))
}

export async function beginAuthorization(providerId?: string, returnTo?: string) {
  const verifier = base64UrlEncode(crypto.getRandomValues(new Uint8Array(48)))
  const state = base64UrlEncode(crypto.getRandomValues(new Uint8Array(24)))
  const nonce = base64UrlEncode(crypto.getRandomValues(new Uint8Array(24)))
  const challenge = base64UrlEncode(
    new Uint8Array(await crypto.subtle.digest('SHA-256', new TextEncoder().encode(verifier))),
  )
  const redirectUri = import.meta.env.VITE_OIDC_REDIRECT_URI ?? `${window.location.origin}/auth/callback`
  const body: components['schemas']['AuthorizationRequest'] = {
    clientId: import.meta.env.VITE_OIDC_CLIENT_ID ?? 'anex-web',
    redirectUri,
    scope: 'openid profile email offline_access model:invoke workspace:report telemetry:write tool:report mcp:report',
    state,
    nonce,
    codeChallenge: challenge,
    codeChallengeMethod: 'S256',
    clientType: 'web',
    responseType: 'code',
    ...(providerId ? { providerId } : {}),
  }
  const start = await apiRequest<AuthorizationStartResponse>('/api/v1/auth/authorize', {
    method: 'POST',
    body: JSON.stringify(body),
  })
  sessionStorage.setItem('anex.pkce_verifier', start.codeVerifier)
  sessionStorage.setItem('anex.oauth_state', start.state)
  sessionStorage.setItem('anex.redirect_uri', redirectUri)
  const safeReturnTo = safeReturnPath(returnTo)
  if (safeReturnTo) {
    sessionStorage.setItem('anex.auth_return_to', safeReturnTo)
  } else {
    sessionStorage.removeItem('anex.auth_return_to')
  }
  window.location.assign(start.authorizationUrl)
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<SessionUser | null>(loadSession)
  const [ready, setReady] = useState(false)

  useEffect(() => {
    setSessionExpiredHandler(() => {
      localStorage.removeItem(SESSION_KEY)
      setAccessToken(null)
      sessionStorage.setItem(SESSION_EXPIRED_KEY, '1')
      setUser(null)
    })
    return () => setSessionExpiredHandler(null)
  }, [])

  useEffect(() => {
    let active = true
    const stored = loadSession()
    void Promise.resolve().then(async () => {
      if (stored && import.meta.env.VITE_API_MODE === 'live') {
        const token = await refreshAccessToken()
        if (!active) return
        if (token) {
          setAccessToken(token)
        } else {
          localStorage.removeItem(SESSION_KEY)
          sessionStorage.setItem(SESSION_EXPIRED_KEY, '1')
          setUser(null)
        }
      }
      if (active) setReady(true)
    })
    return () => {
      active = false
    }
  }, [])

  const loginDemo = useCallback((destination: 'admin' | 'employee') => {
    const next = destination === 'admin' ? demoAdmin : demoEmployee
    sessionStorage.removeItem(SESSION_EXPIRED_KEY)
    persistSession(next)
    setAccessToken(null)
    setUser(next)
  }, [])

  const loginDevelopment = useCallback(async (subject: 'dev-platform-admin' | 'dev-employee') => {
    const body: DevelopmentLoginRequest = { subject, clientId: 'anex-web', deviceId: browserDeviceId() }
    const token = await apiRequest<TokenResponse>('/api/v1/auth/development/login', {
      method: 'POST',
      body: JSON.stringify(body),
    })
    const next = await loadSessionUser(token)
    sessionStorage.removeItem(SESSION_EXPIRED_KEY)
    persistSession(next)
    setUser(next)
    return next
  }, [])

  const loginWithPassword = useCallback(async (username: string, password: string) => {
    const body: components['schemas']['PasswordLoginRequest'] = { username, password, deviceId: browserDeviceId() }
    const token = await apiRequest<TokenResponse>('/api/v1/auth/password', {
      method: 'POST',
      body: JSON.stringify(body),
    })
    const next = await loadSessionUser(token)
    sessionStorage.removeItem(SESSION_EXPIRED_KEY)
    persistSession(next)
    setUser(next)
    return next
  }, [])

  const completeAuthorization = useCallback(async () => {
    const params = new URLSearchParams(window.location.search)
    const code = params.get('code')
    const returnedState = params.get('state')
    const expectedState = sessionStorage.getItem('anex.oauth_state')
    if (!code || !returnedState || !expectedState || returnedState !== expectedState)
      throw new Error(
        translate('The sign-in response could not be verified. Start again from the login page.', getLocale()),
      )
    const verifier = sessionStorage.getItem('anex.pkce_verifier')
    if (!verifier) throw new Error(translate('The sign-in session expired. Start again.', getLocale()))
    const body: components['schemas']['AuthorizationCallbackRequest'] = {
      code,
      state: returnedState,
      redirectUri: sessionStorage.getItem('anex.redirect_uri') ?? `${window.location.origin}/auth/callback`,
      codeVerifier: verifier,
      clientType: 'web',
    }
    const clientId = import.meta.env.VITE_OIDC_CLIENT_ID ?? 'anex-web'
    const token = await apiRequest<TokenResponse>(`/api/v1/auth/callback?clientId=${encodeURIComponent(clientId)}`, {
      method: 'POST',
      body: JSON.stringify(body),
    })
    const next = await loadSessionUser(token)
    sessionStorage.removeItem(SESSION_EXPIRED_KEY)
    persistSession(next)
    sessionStorage.removeItem('anex.pkce_verifier')
    sessionStorage.removeItem('anex.oauth_state')
    sessionStorage.removeItem('anex.redirect_uri')
    setUser(next)
  }, [])

  const logout = useCallback(async () => {
    try {
      const body: components['schemas']['LogoutRequest'] = { sessionId: null, revokeAllDevices: false }
      await apiRequest('/api/v1/auth/logout', { method: 'POST', body: JSON.stringify(body) })
    } catch {
      // Local sign-out still completes when the session is already revoked.
    } finally {
      localStorage.removeItem(SESSION_KEY)
      sessionStorage.removeItem(SESSION_EXPIRED_KEY)
      setAccessToken(null)
      setUser(null)
    }
  }, [])

  const value = useMemo(
    () => ({ user, ready, loginDemo, loginDevelopment, loginWithPassword, completeAuthorization, logout }),
    [user, ready, loginDemo, loginDevelopment, loginWithPassword, completeAuthorization, logout],
  )
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}

export function useAuth() {
  const context = useContext(AuthContext)
  if (!context) throw new Error('useAuth must be used within AuthProvider')
  return context
}

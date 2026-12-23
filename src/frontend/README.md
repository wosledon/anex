# Anex React frontend

The redesigned enterprise AI operations console uses one React application and a shared visual system for the admin console and employee workspace. The admin overview combines request and latency trends, supplier distribution, organization activity, service health and alerts. Time-range filters are applied by the backend overview query, and zero-traffic ranges use a compact setup state instead of empty chart frames. The employee overview prioritizes authorized models, personal workspace context, usage and client connections. Both preserve the existing role and data boundaries.

## Visual system

The console uses a dark soot ground (`#0F0F0F`), one pale-lime signal accent (`#DAFA9C`), IBM Plex Sans and IBM Plex Mono, and open technical surfaces instead of stacked cards. Theme tokens live in `src/theme`; pages consume the theme palette and the base components in `src/components/ui`. The login screen shows a route evaluation preview built from the gateway's real model → policy → supplier structure. The Routing & reliability page is a full-bleed, pannable DAG canvas with the route switcher, actions, health metrics, reliability controls, validation and node inspector floating over the graph. Motion is limited to the login entrance, route pulse, hover/press feedback and focus rings, and rests under `prefers-reduced-motion`.

## Run locally

```powershell
npm install
npm run dev
```

The default configuration uses local mock data so the complete UI can be explored without a backend. Choose either demo entry point on `/login`.

## Connect a deployment

1. Copy `.env.example` to `.env.local`.
2. Set `VITE_API_MODE=live` and `VITE_API_BASE_URL` to the gateway origin.
3. Configure `VITE_OIDC_CLIENT_ID` and `VITE_OIDC_REDIRECT_URI`. The Anex-mediated flow resolves the authority from `VITE_API_BASE_URL`.
4. Optionally set `VITE_SIGNALR_URL`; live mode otherwise derives `{VITE_API_BASE_URL}/api/v1/realtime/dashboard`.
5. Enable `VITE_ENABLE_DEVELOPMENT_LOGIN=true` only for local Development environments.
6. Regenerate the TypeScript contract after backend OpenAPI changes:

```powershell
npm run generate:api
```

`src/shared/api-schema.ts` is generated from the backend OpenAPI document. API access is isolated in `src/shared/api/client.ts`; `live-adapter.ts` maps backend wire responses into frontend view models, and `payloads.ts` builds generated request DTOs. Because current controllers return anonymous `ActionResult` responses, response-only wire shapes remain structural in the adapter until the backend adds `ProducesResponseType` metadata.

Web sign-in starts at `/api/v1/auth/authorize`, completes at `/api/v1/auth/callback`, and loads `/oauth/userinfo` plus `/api/v1/me/permissions`. Local Development can use `/api/v1/auth/development/login`. Refresh uses the HttpOnly `anex_refresh` cookie at `/api/v1/auth/token/refresh`; sign-out uses `/api/v1/auth/logout`. SignalR listeners use the backend's camelCase event names.

## Validate

```powershell
npm run lint
npm run typecheck
npm run test
npm run build
npm run e2e
```

Playwright starts Vite on `127.0.0.1:4173` in internal mock mode. It does not require an external IdP, database, model upstream, or running backend.

## Structure

- `src/components/ui`: the only base UI control source.
- `src/theme`: palette, typography, shape, and base control appearance.
- `src/shared/api`: API client, query keys, mock fixtures, and view models.
- `src/shared/dag`: reusable SVG DAG layout and renderer.
- `src/shared/forms`: Zod form schemas.
- `src/admin/pages`: all authoritative admin pages and subpages.
- `src/employee/pages`: all employee pages with self-scoped data boundaries.
- `tests/e2e`: login, admin overview/calls/routing, and employee model/route/supplier/usage flows inside this package.

## Localization

The shared layout includes a persistent English / 简体中文 switch. Navigation, page and panel content, actions, form labels and validation, DataGrid built-ins, chart labels and empty states, status enums, feedback messages, dynamic sentences, numbers, dates and currency are localized. API paths, protocol names, model codes, Trace IDs, code samples, user-entered content, and other deliberately technical tokens remain unchanged.

Anex is licensed under Apache License 2.0.

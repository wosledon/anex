# Copilot Instructions

This file mirrors the repository-level `AGENTS.md` instructions for GitHub Copilot sessions.


## Repository state

- This repository is currently documentation-driven and early-stage.
- `Anex.slnx` exists but does not yet contain projects.
- `src/` and `tests/` are empty placeholders.
- No build, test, lint, package manifest, or CI workflow is configured yet.
- `.mcp.json` configures the Playwright MCP server for browser E2E and UI validation once the frontend is running.
- The design documents are the source of truth. The old prototype under `docs/prototype/` is historical validation material only and must not be used as the current design baseline.

## Required reading order

Before changing code, read:

1. `docs/implementation-checklist.md` — phased tasks, priorities, and completion criteria.
2. `docs/technology-and-project-design.md` — target architecture, project structure, technology stack, API, database, CLI, and desktop design.
3. `docs/development-constraints.md` — mandatory frontend, backend, CLI, desktop, shared-layer, and review constraints.
4. `docs/prototype-menu-and-page-inventory.md` — authoritative admin/employee menus, pages, and feature points.
5. The relevant requirement document:
   - `docs/enterprise-ai-gateway-features.md` for gateway/admin features.
   - `docs/employee-auth-and-telemetry-design.md` for employee auth, tokens, workspace context, usage events, and tool approval events.

Do not invent features that are absent from these documents. If a requirement is unclear or missing, update the documents first or ask for a decision.

## Target architecture

Anex is a modular monolith with shared contracts and multiple client surfaces:

```text
src/
├─ shared/
│  ├─ Anex.Core/          # TraceId, ApiVersion, Result, Clock, platform-neutral primitives
│  ├─ Anex.Contracts/     # API DTOs, event envelope, Problem Details, auth/device/connector contracts
│  └─ Anex.Protocol/      # HTTP headers, JSON policies, SSE parsing, OpenAI/Anthropic adapters
├─ backend/
│  ├─ Anex.Domain/
│  ├─ Anex.Application/
│  ├─ Anex.Infrastructure/
│  └─ Anex.Gateway/
├─ client/
│  ├─ Anex.Client.Core/   # Shared auth, token rotation, credential storage, API client, local connector
│  ├─ Anex.Cli/
│  └─ Anex.Desktop/
└─ frontend/
   ├─ admin/
   ├─ employee/
   └─ shared/
```

Key boundaries:

- `Anex.Domain` depends only on `Anex.Core`.
- `Anex.Application` depends on `Anex.Domain` and `Anex.Contracts`.
- `Anex.Infrastructure` implements application/domain interfaces and may depend on `Anex.Protocol`.
- `Anex.Gateway` handles transport, authentication, model binding, streaming, SignalR, and workers.
- `Anex.Client.Core` depends on the shared layer and is used by both CLI and Desktop.
- CLI and Desktop must not reference backend `Domain`, `Application`, `Infrastructure`, or `Gateway` projects.
- Frontend TypeScript API types are generated from OpenAPI. Do not hand-write a second copy of `Anex.Contracts`.

Database strategy:

- SQLite is the first-phase development and minimal-deployment database.
- PostgreSQL is the production target through a Provider abstraction.
- Business code must not contain SQLite- or PostgreSQL-specific APIs.
- Provider-specific SQL must live behind an infrastructure abstraction.
- Model changes must include both SQLite and PostgreSQL migrations.

## Build, test, and lint commands

### Current status

No commands are configured yet because the code projects and frontend package manifest have not been created.

### Target .NET commands

```powershell
dotnet build Anex.slnx
dotnet test Anex.slnx
dotnet format Anex.slnx --verify-no-changes
```

Run a single test project:

```powershell
dotnet test tests/Anex.Application.Tests/Anex.Application.Tests.csproj
```

Run a single test by name:

```powershell
dotnet test tests/Anex.Application.Tests/Anex.Application.Tests.csproj --filter "FullyQualifiedName~CreatePersonalRoute"
```

Run a single test with more precise filters:

```powershell
dotnet test tests/Anex.Gateway.Tests/Anex.Gateway.Tests.csproj --filter "FullyQualifiedName~PersonalRoutes&FullyQualifiedName~RequiresAuthorization"
```

### Target frontend commands

```powershell
npm run build
npm run lint
npm run typecheck
npm run test
```

Run a single Playwright spec:

```powershell
npx playwright test tests/e2e/employee-routing.spec.ts
```

Run a single Playwright test by title:

```powershell
npx playwright test tests/e2e/employee-routing.spec.ts -g "creates a personal route"
```

Do not claim these commands exist until the corresponding project or package manifest has been created.

## Frontend conventions

Frontend stack:

- React
- TypeScript
- MUI
- Vite
- React Router
- TanStack Query
- React Hook Form + Zod
- MUI X DataGrid / Charts
- SignalR .NET Client

Before changing any frontend page:

1. Read `src/components/ui`.
2. Read `src/theme`.
3. Read the adjacent pages for existing usage examples.

Form control rules:

- Pages must not use native `input`, `textarea`, or `select`.
- Pages must not import MUI `TextField`, `Select`, `Checkbox`, `Radio`, or `Switch` directly.
- Single-line and multi-line input use `AppTextField`.
- Dropdown selection uses `AppSelect`.
- Date selection uses `AppDatePicker`.
- Other standard controls use the corresponding `App*` component, such as `AppSwitch`, `AppRadioGroup`, `AppCheckboxGroup`, `AppButton`, and `AppDataGrid`.
- Sizes, colors, radii, focus, hover, disabled, error, and helper-text styles are owned by the base UI components and theme.
- Pages must not use `sx`, `styled`, or inline styles to override the core appearance of `AppTextField`, `AppSelect`, `AppDatePicker`, or similar base components.
- If an existing component does not meet the need, extend it. Do not create a parallel input component.

Layout rules:

- MUI `Stack`, `Box`, and `Grid` may be used directly for layout.
- Semantic HTML such as `main`, `section`, `form`, `label`, `header`, `nav`, and `article` may be used directly.
- Do not hardcode theme colors, spacing, radii, or fonts in pages.
- Do not bypass the base UI component system for layout convenience.
- Prefer components already used by adjacent pages.

Admin and employee experiences:

- Use one React application with separate `/admin/*` and `/employee/*` route trees and layouts.
- Admin and employee screens share the theme and base UI components but have different permissions and data boundaries.
- Frontend permission checks are only for UX. Every backend API must enforce authorization independently.

## Backend conventions

- Use .NET 11, ASP.NET Core 11, and EF Core.
- Keep Controllers and workers thin. Do not write business logic or access `DbContext` directly from Controllers.
- Put use-case orchestration, transactions, validation, and permission context in `Anex.Application`.
- Keep entities, value objects, domain rules, and domain events in `Anex.Domain`.
- Keep EF Core, external HTTP, Data Protection, Hangfire, SignalR persistence, and external integrations in `Anex.Infrastructure`.
- Use Hangfire for scheduled jobs. Do not create a separate Worker service in phase one.
- Use the transaction Outbox pattern for cross-module events.
- Every API must validate identity, role, data scope, and field-level permission.
- Use Problem Details responses and return `TraceId`.
- OpenAI, OpenAI Responses, and Anthropic Messages compatibility endpoints must preserve their native protocols. Do not convert between them.

Secrets and credentials:

- Never commit tokens, IdP client secrets, database passwords, supplier credentials, Data Protection keys, or SQLite database files.
- Local development uses User Secrets and the system credential manager.
- Deployment secrets are injected through environment variables or the deployment platform.
- Data at rest uses ASP.NET Core Data Protection.
- Supplier credentials are write-only and must not be echoed in plaintext.
- Vault and KMS are optional adapters, not minimum-deployment dependencies.

Observability:

- Serilog basic logging is always enabled.
- OpenTelemetry external telemetry is optional and defaults to `Enabled=false`.
- Do not register exporters or connect to a Collector when `Observability:Enabled=false`.
- Logs and metrics must never contain tokens, credentials, raw prompts, or raw responses.

## CLI and desktop conventions

Anex CLI and Anex Desktop share `Anex.Client.Core`.

CLI:

- Use System.CommandLine.
- Stable commands include `anex login`, `anex logout`, `anex status`, `anex token --print`, `anex connect copilot`, `anex connect zcode`, `anex proxy`, and `anex doctor`.
- Refresh Tokens are stored in the OS credential manager.
- `anex token --print` writes only to stdout and must never be redirected into logs or configuration files.
- The local connector listens only on `127.0.0.1`.

Desktop:

- Use Avalonia 11 and Material.Avalonia.
- Do not use WinForms, WPF, Electron, Qt, or a second UI control system.
- Use CommunityToolkit.Mvvm and DryIoc.
- Reuse Material.Avalonia controls. Do not create parallel TextBox, ComboBox, DatePicker, CheckBox, RadioButton, Switch, or Button controls.
- Desktop and CLI must use the same `Anex.Client.Core` credential storage and local connector behavior.

## Code, API, and data conventions

### API and DTO conventions

- Management and employee API paths use lower-kebab-case segments, for example `/api/v1/admin/call-analysis` and `/api/v1/me/personal-routes`.
- JSON properties use camelCase.
- API DTOs live in `Anex.Contracts`. Never return EF Core entities directly from Controllers.
- Request/response mapping stays in `Anex.Application` or a dedicated mapping component, not in Controllers.
- Collection endpoints use a consistent pagination, filtering, and sorting contract.
- Errors use Problem Details and always include `traceId`.
- Include `X-Trace-Id` on model compatibility responses.
- Never return internal exception messages, stack traces, upstream endpoints, or credentials to clients.
- OpenAI, OpenAI Responses, and Anthropic Messages endpoints keep their native request and response shapes.

### Authentication and token conventions

- Access Token claims must include `sub`, `org_node_id`, `session_id`, `device_id`, `client_id`, `scope`, `aud`, `exp`, `iat`, and `jti`.
- Employee tokens additionally carry authentication context such as `auth_time` and `amr`.
- Store only Refresh Token hashes or irreversible identifiers in the database.
- Every device session records client type, device identifier, organization, authorization scope, expiry, and last activity.
- Workload identities record owner, bound organization, quota, and cost attribution node.
- Token rotation, revocation, and replay detection are server-side operations.
- Never log Authorization headers, Access Tokens, Refresh Tokens, or supplier credentials.

### EF Core and persistence conventions

- Domain entities live in `Anex.Domain`; EF Core mappings and configurations live in `Anex.Infrastructure`.
- Do not put provider-specific SQL in Application or Domain code.
- Raw SQL is allowed only behind an infrastructure abstraction when EF Core cannot express the query safely.
- Use migrations for every schema change and provide both SQLite and PostgreSQL migrations.
- SQLite development databases use WAL mode and foreign-key enforcement.
- Token counts and request counts use 64-bit integers.
- Monetary values use `decimal`, always paired with a currency code.
- Timestamps are stored in UTC and formatted in the API as ISO 8601.
- JSON columns, full-text search, and partitions are PostgreSQL-only and must be abstracted.
- `UsageEvents` and `AuditLogs` use batch writes and background archiving.

### Event and telemetry conventions

- Every event uses the shared envelope: `event_id`, `schema_version`, `event_type`, `occurred_at`, `employee_id`, `org_node_id`, `session_id`, `device_id`, `workspace_id`, `trace_id`, and `payload`.
- `event_id` is the idempotency key for uploads and outbox delivery.
- Event Schema changes are additive and versioned.
- Cross-module events are written through the transaction Outbox, not directly to a message broker.
- Registered prompts and SKILL resources record ID, version, and content hash.
- Unregistered prompts and SKILL files are not uploaded as raw content by default.
- Tool and MCP parameters are stored as schema summaries or hashes, never secrets.
- Tool approval events preserve `source_approval_id`, source policy, approver, result, reason, timestamps, and signature/hash. Anex never decides the approval.
- Workload service calls use workload identity and service logs rather than the employee event envelope.

### Configuration conventions

- Use the options pattern with validation at startup.
- Environment variables map to .NET options using `__` separators.
- Secrets never appear in committed `appsettings.json`.
- `Observability:Enabled=false` must not register OpenTelemetry exporters or require a Collector.
- `Database:Provider` is the only place that selects SQLite or PostgreSQL.
- Data Protection keys live under the configured keys directory or persistent volume and are never committed.

### Frontend code organization

- Keep admin pages under the admin route tree and employee pages under the employee route tree.
- Shared MUI components live in `src/components/ui`; shared theme tokens live in `src/theme`.
- Shared API client, generated OpenAPI types, permission mapping, and the DAG component live in `frontend/shared`.
- Pages use the shared API client. Do not scatter raw `fetch` or `axios` calls across pages.
- Do not hand-write API DTOs that duplicate generated OpenAPI types.
- TanStack Query keys include the relevant scope, such as employee, organization, model, or route ID.
- SignalR events invalidate the corresponding query keys instead of mutating cached data directly.
- The DAG renderer is a shared component. Admin and employee pages provide different data and permissions, not separate DAG implementations.
- Route definitions and permission checks are centralized, not duplicated in every page.

### Client Core conventions

- `Anex.Client.Core` contains transport, authentication, token rotation, credential storage, configuration, and local connector behavior.
- Do not place product rules, routing logic, or UI behavior in `Anex.Client.Core`.
- HTTP access uses typed clients and shared contracts.
- Credential storage is behind an interface so CLI and Desktop share the same implementation.
- The local connector is loopback-only and shared by CLI and Desktop.

### Testing conventions

- Domain and Application changes require unit tests.
- EF Core queries and migrations are integration-tested against PostgreSQL, not SQLite.
- SQLite tests cover local schema creation and basic behavior, not production concurrency.
- Gateway authorization, error, and streaming behavior require API tests.
- CLI commands, token rotation, credential storage, and connector forwarding require CLI tests.
- Desktop ViewModels and critical flows require Avalonia Headless tests.
- Playwright covers login, model center, personal routing, supplier configuration, call analysis, and admin publishing flows.
- Test data uses seed factories or dedicated test fixtures, never production data.

## Product invariants

These rules come from confirmed design decisions and must not be changed accidentally:

- Anex is an AI management gateway, not a tool approval engine. Anex only records approval events reported by tools.
- Employees do not receive long-term Anex identity API Keys by default. Scoped API Keys may be issued for API clients and service scenarios as an additional auth method: shown once, stored only as hashes, revocable, expiry-bounded, and limited to model invocation and related read scopes. CLI and Desktop continue to use short-lived OIDC tokens and do not store long-term Anex API Keys. Service-to-service calls can use workload identity, mTLS, or workload-bound API Keys.
- Personal supplier credentials are not Anex identity credentials. They may be long-lived upstream credentials, but must be encrypted, write-only, and scoped to the employee's personal routes.
- Employees do not see company route mappings, upstream supplier details, organization routing strategy, company call volume, or company cost.
- The enterprise default supplier shown to employees is a logical personal-route dependency. It must not expose the real Endpoint or credentials and does not represent the hidden upstream of company models.
- Personal route structure is exactly `模型 → 模型路由策略 → 供应商`. It contains no organization conditions.
- Personal routes and personal suppliers belong to the employee. Their usage cost is attributed to the employee's organization.
- Personal routes follow the employee during organization moves and are stopped when the employee is disabled or leaves.
- If a model or supplier referenced by a personal route is disabled, deleted, or revoked, the route must stop automatically and notify the employee.
- The lowest-cost personal route strategy only applies to models with configured prices. Models without prices fall back to priority routing.
- All running, cost, security, and model alerts enter one unified alert center. The security center owns security event details, investigation, and handling.
- Call analysis permissions:
  - Platform admins: all enterprises.
  - Organization admins: their organization and descendants.
  - Node admins: their node and descendants.
  - Security auditors: authorized security-related calls.
  - Employees: their own calls only.
  - Developers/workload owners: only calls made with their own workload identity.
- Workload calls use service logs and workload identity. Do not force them through the employee event envelope.
- The model experience field is explicitly out of scope.
- The developer portal is a separate developer/integrator surface and must not be merged into employee help.
- Zero data retention takes precedence over ordinary security-event content retention. When they conflict, keep only redacted metadata or hashes.
- Legal hold takes precedence over scheduled deletion.
- Over-quota behavior does not automatically allow traffic by default. Notification-then-allow must be explicitly configured by the organization.
- HR organization sync is authoritative. Conflicts with manual edits are marked for confirmation or resolved by node override rules.

## Database and data conventions

- SQLite is used for local development and minimal deployment.
- PostgreSQL is required for concurrent integration tests and production.
- Enable SQLite WAL and foreign-key constraints in development.
- Do not use SQLite for complex JSON queries, full-text search, or high-concurrency reporting validation.
- `UsageEvents` and `AuditLogs` should use batch inserts and background archiving.
- Raw prompts and model responses are not persisted by default.
- Registered prompts, SKILL files, and enterprise asset content follow resource-specific retention policies.
- Workspace paths are not uploaded by default. Repository remote addresses are stored as hashes.

## Documentation conventions

- Design and requirement documents are written in Chinese.
- Code identifiers, API paths, and code comments use English unless user-facing copy requires Chinese.
- A code change that changes behavior must update the corresponding design or feature document.
- `docs/prototype-menu-and-page-inventory.md` is the authoritative menu/page/feature inventory.
- Do not add prototype links to primary design documents.
- Do not use the old prototype as the implementation baseline.

## Git working rules

- `main` is the shared default branch. Never force-push to it or rewrite history that has already been published.
- Before starting work, run `git status` and update the current branch with `git pull --ff-only`.
- Work in small commits. Each commit must represent one logical change.
- Commit after completing one implementation-checklist item or one coherent slice of work, not after an entire large feature.
- Use Conventional Commit prefixes: `feat:`, `fix:`, `docs:`, `refactor:`, `test:`, `build:`, `ci:`, `chore:`.
- Commit messages use the imperative mood and state what changed. Explain why when the reason is not obvious from the diff.
- When a code change alters documented behavior, include the corresponding documentation update in the same commit. Pure design-document changes may be separate commits.
- Review `git status` and `git diff` before every commit. Do not stage unrelated files.
- Never commit secrets, tokens, credentials, SQLite databases, Data Protection keys, build output, `node_modules`, or local tool caches.
- For non-trivial feature work, create a feature branch, commit incrementally, push the branch, and open a pull request. Commit directly to `main` only when the user explicitly requests it or for a trivial documentation fix.
- Do not amend a commit that has already been pushed to a shared branch. Add a new commit or use `git revert`.
- Do not rebase or reset a shared branch without explicit coordination.
- After pushing, verify the remote branch and check CI or repository checks.

## License conventions

- Anex is licensed under Apache License 2.0.
- New source files must include the Apache 2.0 copyright and license header.
- Modified files must retain existing copyright, patent, trademark, and attribution notices and must carry a prominent notice that they were modified.
- Do not remove or alter the root `LICENSE` file.

## Completion checklist for code changes

Before considering a change complete, verify:

- [ ] The change matches the implementation checklist and feature inventory.
- [ ] Required documents were read and, where behavior changed, updated.
- [ ] No native form controls or direct MUI form controls were introduced in pages.
- [ ] No parallel UI component was created.
- [ ] No page hardcodes theme colors, spacing, radii, or fonts.
- [ ] Backend layering and shared-project dependency rules are respected.
- [ ] Every new or changed API enforces authentication and data scope.
- [ ] No secrets, tokens, credentials, database files, or Data Protection keys were committed.
- [ ] OpenTelemetry remains optional and off by default.
- [ ] Appropriate unit, integration, API, CLI, desktop, or E2E tests were added.
- [ ] The relevant target build/test/lint commands pass.
- [ ] Commits follow the small-commit and Conventional Commit rules.
- [ ] New source files include the Apache License 2.0 header, and modified files retain required notices.
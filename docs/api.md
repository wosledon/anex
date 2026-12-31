# Anex API 文档

> 2026-12-31 修改：补充个人路由的模型绑定、原生协议、供应商政策与旧客户端兼容行为。

> 本文按当前 Gateway Controller、OpenAPI 生成结果和前端/客户端调用方式整理。2026-12-20 的运行快照包含 178 个 OpenAPI 路径、214 个操作；请求参数、响应 Schema 和持续变化以部署环境的 `/openapi/v1.json` 为准。

## 1. 接口分组

| 分组 | 前缀 | 说明 |
| --- | --- | --- |
| 管理 API | `/api/v1/admin/*` | 平台/组织/节点管理员、安全审计人员 |
| 员工 API | `/api/v1/me/*` | 员工本人数据和公司只读信息 |
| 认证 API | `/api/v1/auth/*`、`/oauth/*` | OIDC、设备码、刷新、撤销 |
| 模型兼容 API | `/v1/*` | OpenAI、OpenAI Responses、Anthropic Messages |
| 实时 API | `/api/v1/realtime/*` | SignalR Hub |
| 上下文与事件 | `/v1/context/*`、`/v1/events/*` | 工作区心跳、事件批量上报 |
| 审计与资源查询 | `/v1/approval-events/*`、`/v1/tool-events`、`/v1/mcp-events` | 工具/MCP/审批事件审计 |
| 健康检查 | `/health/live`、`/health/ready`、`/health` | 编排系统和负载均衡 |
| 辅助网关 | `/v1/files/*`、`/v1/batches/*`、`/v1/token/count` | 文件、批处理和 Token 计数 |
| 开发模拟 | `/mock/v1/*` | 仅 Development 且显式开启时可用，不进入 OpenAPI |

管理路径使用 lower-kebab-case，例如 `/api/v1/admin/calls`、`/api/v1/me/routes`。JSON 属性使用 camelCase。

## 2. OpenAPI 与类型生成

Gateway 当前在所有环境映射：

- `GET /openapi/v1.json`：OpenAPI 3.2 文档。
- `/swagger`：Swagger UI。
- `/hangfire`：Hangfire Dashboard，仅平台管理员可访问。

OpenAPI 和 Swagger UI 当前没有环境级访问控制；生产环境必须在反向代理或企业网关限制来源，不能直接暴露到公网。

```powershell
dotnet run --project src/backend/Anex.Gateway
npm run generate:api --prefix src/frontend
```

`generate:api` 默认读取 `http://127.0.0.1:5022/openapi/v1.json`，生成 `src/frontend/shared/api-schema.ts`。前端 TypeScript API 类型由 OpenAPI 生成，不手写第二份 `Anex.Contracts` DTO。

契约测试使用 Development 登录获取短期 Token，并对 GET 操作运行 Schemathesis `examples,coverage`：

```powershell
python -m pip install -r tests/contract/requirements.txt
pwsh -NoLogo -NoProfile -File tests/contract/run-contract-tests.ps1 -BaseUrl http://127.0.0.1:5022
```

Gateway 必须以 Development、临时 SQLite 数据库和 `Auth:DevelopmentIdentitiesEnabled=true` 启动。CI 的 `api-contract` job 负责启动、等待 `/health/live`、执行脚本并始终停止进程。

## 3. 认证与授权

### 员工

1. 从 Anex 公布的已启用认证方式中选择通用 OIDC/企业 SSO、飞书、钉钉；若部署方启用本地认证，也可使用用户名/密码。
2. 外部身份源完成登录和 MFA（如适用）；本地认证仅在部署方显式启用后由 Anex 校验密码。
3. Anex 将认证身份绑定到既有 Anex 用户，并按本地 RBAC 和组织数据建立设备会话。
4. Anex 签发短期 Access Token，默认 15 分钟；Refresh Token 默认 8 小时，使用后轮转，重放会撤销会话。
5. 调用 API 时发送 `Authorization: Bearer <access-token>`。

外部身份源由部署配置启用；登录页只展示发现接口返回的身份源。OIDC 使用授权码与 PKCE，飞书/钉钉使用服务端适配器完成授权码兑换。多身份源登录接口如下：

| 方法与路径 | 用途 |
| --- | --- |
| `GET /api/v1/auth/providers` | 返回已启用身份源 ID、类型、名称及本地密码开关；不返回秘密或内部配置 |
| `POST /api/v1/auth/authorize` | 以 `providerId` 选择身份源并创建一次性授权事务；不传时使用默认身份源（只配置一个时自动选择） |
| `GET /oauth/authorize/callback` | 接收身份源回调并由服务端兑换授权码、验证身份及查找已绑定 Anex 用户 |
| `POST /api/v1/auth/password` | 本地密码启用时校验既有用户凭据并建立 Web Cookie 会话；无效账号、密码使用统一错误 |
| `GET /api/v1/admin/users/{userId}/auth/identities` | 查看用户已绑定的外部身份 |
| `POST /api/v1/admin/users/{userId}/auth/identities`、`DELETE /api/v1/admin/users/{userId}/auth/identities/{identityId}` | 平台管理员绑定或解除外部身份；绑定使用身份源稳定 Subject 与可选租户 ID，不按邮箱自动合并 |
| `GET /api/v1/admin/users/{userId}/auth/local-password`、`PUT /api/v1/admin/users/{userId}/auth/local-password` | 平台管理员查看本地密码状态或为既有用户设置/重置密码；密码值不会回显 |

本地密码默认关闭，只允许管理员为已有用户设置。当前没有自助找回/重置渠道，也没有本地 MFA；部署启用前应确认其密码策略和恢复流程满足组织要求。

外部身份绑定与本地密码管理接口只允许平台管理员调用，并使用统一 Problem Details、TraceId 和审计日志。身份源配置通过部署配置管理；Client Secret 等秘密不由 API 回显。

### 组织迁移

`POST /api/v1/admin/organizations/migration/preview` 的 `organizationNodeId` 始终是来源节点，目标和操作类型必须明确：

- 移动用户：提交 `targetOrganizationId` 和同一来源节点的 `employeeIds`，不提交 `targetParentId`。仅变更所选用户的直属组织，不移动任何组织节点。调用者需要用户及组织管理权限，并有权访问来源和目标。
- 移动子树：提交 `targetParentId`，可附带非负 `sortOrder`，不提交 `targetOrganizationId` 或 `employeeIds`。根节点不可移动，不能选择当前父节点、自身、下级或已停用节点。成员的直属组织、资源和历史费用归属不随父节点改变。
- 预览返回实际组织、员工、资源和活动会话数量，以及 `previewId`、`confirmationToken` 和 `expiresAt`。确认令牌只用于本次预览，不得写入日志。`POST /api/v1/admin/organizations/migration/execute` 原样提交预览 ID 和确认令牌；预览与执行人绑定，有效期 10 分钟且只能使用一次。归属、层级或会话变化后返回 409，必须重新预览。
- 执行时重新校验权限和影响范围，在同一事务中变更归属并撤销受影响员工的活动会话，保留个人路由和个人供应商。普通用户编辑不能直接变更 `orgNodeId`；原节点移动接口仅用于原父节点下排序。绕过预览的变更返回 409。

### 个人路由与供应商

- `/api/v1/me/models` 返回员工的 `logicalName`、`displayName` 和原生 `protocol`；协议用于筛选兼容的个人供应商，不返回公司上游映射。
- `POST /api/v1/me/routes` 的 `modelId` 使用 `/api/v1/me/models` 返回的已授权模型 ID；`modelName` 是员工设置的路由名称。`PUT /api/v1/me/routes/{id}` 可以改名、修改策略和启停，不改变绑定的公司模型。
- 列表、详情和保存响应中的 `modelId`、`modelCode` 标识公司模型，`primaryModelName`、`backupModelName` 显示员工自己的主备报价名称。详情中的 `primaryModelId`、`backupModelId` 仍是个人报价 ID；新建和更新也支持按供应商下的模型名称提交，形如 GUID 的报价名称同样有效。员工供应商列表的 `policyConfirmed` 表示是否已确认数据使用政策。企业默认供应商不返回真实 Endpoint 或凭据。
- 启用绑定路由时，主备供应商均须与模型使用相同的原生协议。调用时跳过未确认政策、未启用、不健康或协议不匹配的供应商，不转换协议；临时健康检查失败不等同于路由停用。
- 调用时按已授权模型 ID 匹配本人启用的路由；同一编码有多个候选时优先明确绑定的路由，再按创建时间和 ID 确定顺序。无绑定记录时兼容旧客户端按模型编码匹配，不把报价 ID 或任意路由别名解释成公司模型编码。
- 旧记录不根据可能重复的名称或编码自动回填绑定。SQLite 和 PostgreSQL 迁移均允许旧记录的模型 ID 为空；旧路由响应的 `modelId` 和 `modelCode` 仍为调用编码，不能用主报价 ID 代替。旧路由不能改为无法匹配公司模型的别名。绑定模型被停用或失去授权后，查询路由会停止该路由并返回原因，不能直接重新启用。
- `POST /api/v1/me/suppliers` 支持 `openAiChatCompletions`、`openAiResponses` 和 `anthropicMessages`。`PUT /api/v1/me/suppliers/{id}` 沿用原协议，完整提交连接、认证方式、区域、状态和报价；`secret` 为空时保留原凭据。编辑或启停前应读取最新详情，不能把缺失的报价或认证信息当作空配置提交。
- 新建和更新时至少提交一个模型，空列表返回 400 `personal-models-required`；供应商内模型 ID 去除首尾空白后按不区分大小写判重，重复时返回 400 `duplicate-personal-model`。写入使用 `PersonalSupplierOfferInput` 和 `PersonalSupplierPriceInput`，价格仅需提交输入、输出、缓存输入单价和币种；详情仍返回 `ModelPrice`。输入、输出价格必须同时提供或同时留空，显式的 `0` 是有效价格；缺少一侧返回 400 `incomplete-model-price`。校验失败不修改原连接和报价。
- `POST /api/v1/me/suppliers/{id}/test` 通过 `healthy`、`message` 和 `latencyMilliseconds` 返回探测结果；请求成功但 `healthy=false` 表示上游拒绝或不可达，健康状态会更新，不自动停用个人路由。

### Web Cookie 会话

当客户端 ID 为 `anex-web`，或刷新请求使用 Cookie 时，Gateway 将 Refresh Token 写入 `anex_refresh`：

- `HttpOnly=true`，前端 JavaScript 不可读取。
- `SameSite=Strict`，`Path=/`。
- `Secure` 随当前请求是否为 HTTPS 设置；生产必须使用 HTTPS。
- Web Token 响应中的 `refresh_token` 和 `refresh_token_expires_in` 被清空，只返回 Access Token。
- `POST /api/v1/auth/token/refresh` 接受空 Body 并使用 Cookie；CLI 可在 Body 中传 Refresh Token。
- 前端将 Access Token 保存在内存，会话用户/设备 ID 保存在 `localStorage`，PKCE verifier/state 保存在 `sessionStorage`；刷新失败会清除本地会话。

### Development 登录

`POST /api/v1/auth/development/login` 不在 OpenAPI 中展示。只有 `Auth:DevelopmentIdentitiesEnabled=true` 时可用，否则返回 404。Development 种子数据提供：

- `dev-platform-admin`
- `dev-employee`

前端仅在 `VITE_ENABLE_DEVELOPMENT_LOGIN=true` 时显示开发登录按钮；该模式必须配合 `VITE_API_MODE=live`。Development 登录不得用于生产。

### 工作负载

`POST /api/v1/auth/workload/token` 校验工作负载身份、证书指纹或 Development proof，只签发 `model:invoke` 范围。生产服务间调用优先使用工作负载身份或 mTLS；同时支持为 API 客户端和受限服务场景签发受限 API Key，作为现有 OIDC/JWT 认证之外的补充方式。

员工 Token 至少包含：

```text
sub, org_node_id, session_id, device_id, client_id, scope,
aud, exp, iat, jti, auth_time, amr
```

授权范围包括：

- `model:invoke`
- `workspace:report`
- `telemetry:write`
- `tool:report`
- `mcp:report`

### 服务间调用与 API Key

使用工作负载身份、短期令牌、签名请求或 mTLS。除现有 OIDC/JWT 认证外，Anex 同时支持受限 API Key：

- 通过 `X-API-Key: <key>` 或 `Authorization: Bearer <key>` 认证；密钥前缀为 `anx_sk_`。
- 服务端仅保存密钥哈希和展示前缀，明文只在创建时返回一次；默认 90 天到期，最长 365 天，可随时撤销。
- 默认授权范围为 `model:invoke`、`model:read`、`quota:read`、`call:read`（按账号实际权限取交集）；仅允许 `model:invoke`、`model:read`、`quota:read`、`call:read`、`workspace:report`、`telemetry:write`、`tool:report`、`mcp:report`，不能访问管理 API。
- API Key 可绑定到员工本人或已启用的工作负载身份；账号或工作负载被禁用时，相关 API Key 自动撤销。
- CLI 和 Desktop 继续使用短期 OIDC 凭据，不保存长期 Anex API Key。

### 数据范围

| 角色 | 范围 |
| --- | --- |
| 平台管理员 | 全企业 |
| 组织管理员 | 本组织及下级节点 |
| 节点管理员 | 本节点及下级节点 |
| 安全审计人员 | 授权的安全相关调用和事件 |
| 员工 | 本人记录与公司只读信息 |
| 开发者/工作负载所有者 | 自己的工作负载身份调用 |

前端权限检查只用于 UX。每个 API 必须在后端独立校验身份、角色、数据范围和字段权限。

## 4. 管理 API

所有管理 API 位于 `/api/v1/admin/*`，由后端角色、组织和字段权限独立校验。集合端点采用统一分页、筛选、排序和字段选择契约；具体参数以 OpenAPI 为准。

### 4.1 运行总览与调用分析

| 方法 | 路径 |
| --- | --- |
| GET | `/api/v1/admin/overview` |
| GET | `/api/v1/admin/calls` |
| GET | `/api/v1/admin/calls/analytics` |
| GET | `/api/v1/admin/calls/failures` |
| GET | `/api/v1/admin/calls/slow` |
| GET | `/api/v1/admin/calls/models` |
| GET | `/api/v1/admin/calls/export` |
| GET | `/api/v1/admin/calls/{traceId}` |
| GET | `/api/v1/admin/developer-portal` |

调用明细、统计分析、模型用量、慢请求列表和 CSV 导出共用查询字段：`from`（含）、`to`（不含）、`organizationId`、`model`、`supplierId`、`status`、`outcome`、`traceId`、`search`。`search` 不区分大小写，匹配调用人、组织、模型、供应商或 Trace ID 的一部分；供应商改名后，调用时的名称快照和当前名称均可命中；`traceId` 仍为精确匹配。`status=success`、`failed` 按调用结果筛选，`status=slow` 按总耗时至少 10 秒筛选，不改变成功或失败状态。慢请求列表始终保留至少 10 秒的条件，可用 `outcome=success` 或 `outcome=failed` 进一步区分结果。未传时间范围时，以上接口查询全部可见记录，管理端界面默认选择最近 7 天。列表支持 `page` 和 `pageSize`，`totalCount` 为应用筛选后的总数；CSV 包含全部匹配记录。`slowRequestRate` 使用与慢请求列表相同的 10 秒边界。汇总按报告币种使用已锁定金额；原记账币种不同的记录按调用时生效的汇率换算。明细的 `employeeName`、`organizationName` 和 `supplierName` 为当前可见记录的显示名，员工视图不返回供应商名称。

`/api/v1/admin/overview` 接受可选的 `from`、`to` ISO 8601 时间参数，概览 KPI 与模型排行使用同一时间范围。未提供时返回全部可用统计。

### 4.2 供应商与模型

| 方法 | 路径 |
| --- | --- |
| GET, POST | `/api/v1/admin/suppliers` |
| GET, PUT, DELETE | `/api/v1/admin/suppliers/{id}` |
| POST | `/api/v1/admin/suppliers/{id}/credentials` |
| PUT | `/api/v1/admin/supplier-credentials/{id}` |
| POST | `/api/v1/admin/suppliers/{id}/test` |
| GET, POST | `/api/v1/admin/models` |
| GET, PUT | `/api/v1/admin/models/{id}` |
| POST | `/api/v1/admin/models/{id}/status` |
| POST | `/api/v1/admin/models/models-dev/preview` |
| POST | `/api/v1/admin/models/models-dev/import` |

### 4.3 路由 DAG 与可靠性

| 方法 | 路径 |
| --- | --- |
| GET, POST | `/api/v1/admin/routing` |
| GET | `/api/v1/admin/routing/{id}` |
| POST | `/api/v1/admin/routing/{id}/validate` |
| POST | `/api/v1/admin/routing/{id}/publish` |
| POST | `/api/v1/admin/routing/{id}/rollback` |
| POST | `/api/v1/admin/routing/simulate` |

### 4.4 组织、用户、权限、设备与工作负载

| 方法 | 路径 |
| --- | --- |
| GET, POST | `/api/v1/admin/organizations` |
| GET, PUT, DELETE | `/api/v1/admin/organizations/{id}` |
| POST | `/api/v1/admin/organizations/{id}/move` |
| POST | `/api/v1/admin/organizations/migration/preview` |
| POST | `/api/v1/admin/organizations/migration/execute` |
| POST | `/api/v1/admin/organizations/sync` |
| GET | `/api/v1/admin/organizations/sync-jobs` |
| GET | `/api/v1/admin/organizations/sync-conflicts` |
| POST | `/api/v1/admin/organizations/sync-conflicts/resolve` |
| GET, POST | `/api/v1/admin/users` |
| GET | `/api/v1/admin/users/export` |
| GET, PUT, DELETE | `/api/v1/admin/users/{id}` |
| POST | `/api/v1/admin/users/{id}/status` |
| GET | `/api/v1/admin/permissions` |
| GET | `/api/v1/admin/permissions/export` |
| POST | `/api/v1/admin/permissions/roles` |
| PUT | `/api/v1/admin/permissions/roles/{id}` |
| POST | `/api/v1/admin/permissions/model-grants` |
| POST | `/api/v1/admin/permissions/network-rules` |
| GET | `/api/v1/admin/devices` |
| GET | `/api/v1/admin/devices/export` |
| GET | `/api/v1/admin/devices/metrics` |
| POST | `/api/v1/admin/devices/{id}/revoke` |
| GET, POST | `/api/v1/admin/workloads` |
| POST | `/api/v1/admin/workloads/{id}/certificate` |
| PUT | `/api/v1/admin/workloads/{id}` |

`GET /api/v1/admin/devices` 按 `session.id` 分页，按最近活动和会话 ID 倒序排列。同一设备的不同登录分别返回，行标识使用 `session.id`，设备级撤销使用 `device.id`。已到期但未撤销的会话返回 `expired`，不返回 `active`。`POST /api/v1/admin/devices/{id}/revoke` 是设备级操作，撤销该设备在管理员可见范围内的全部会话并禁用设备，不等于退出单次登录。

列表、导出和 `/metrics` 使用相同的本人或授权组织范围。`mfaCoverage` 为 `0..1` 的比例或 `null`：分母是当前范围内有认证方式记录的活跃会话数，分子是这些会话中明确上报 `amr=mfa` 的数量。没有可统计的活跃会话时返回 `null`，前端展示“未上报”，不推断为 0% 或 100%。

### 4.5 智能体资源与企业资产

| 方法 | 路径 |
| --- | --- |
| GET, POST | `/api/v1/admin/resources` |
| GET, PUT | `/api/v1/admin/resources/{id}` |
| POST | `/api/v1/admin/resources/{id}/publish` |
| POST | `/api/v1/admin/resources/authorizations` |
| GET | `/api/v1/admin/resources/export` |
| GET | `/api/v1/admin/assets/observations` |
| GET | `/api/v1/admin/assets/insights` |
| POST | `/api/v1/admin/assets/promote` |
| GET, POST | `/api/v1/admin/assets` |
| GET, PUT | `/api/v1/admin/assets/{id}` |

### 4.6 成本、预算、配额与限流

| 方法 | 路径 |
| --- | --- |
| GET | `/api/v1/admin/costs/summary` |
| GET | `/api/v1/admin/costs/trend` |
| GET | `/api/v1/admin/costs/models` |
| GET | `/api/v1/admin/costs/allocations` |
| GET | `/api/v1/admin/costs/export` |
| GET | `/api/v1/admin/costs/estimate` |
| GET, POST | `/api/v1/admin/costs/budgets` |
| PUT | `/api/v1/admin/costs/budgets/{id}` |
| GET, POST | `/api/v1/admin/quotas` |
| PUT | `/api/v1/admin/quotas/{id}` |
| GET | `/api/v1/admin/quotas/usage` |
| GET | `/api/v1/admin/quotas/rate-limits` |
| POST | `/api/v1/admin/quotas/rate-limits` |
| POST | `/api/v1/admin/costs/currency-rates` |

### 4.7 安全、保留、法律保全与审计

| 方法 | 路径 |
| --- | --- |
| GET, POST | `/api/v1/admin/security/policies` |
| PUT | `/api/v1/admin/security/policies/{id}` |
| GET | `/api/v1/admin/security/events` |
| GET, PUT | `/api/v1/admin/security/events/{id}` |
| GET | `/api/v1/admin/audit-logs` |
| GET | `/api/v1/admin/audit-logs/{id}` |
| GET | `/api/v1/admin/audit-logs/export` |
| POST | `/api/v1/admin/security/legal-holds` |
| POST | `/api/v1/admin/security/legal-holds/release` |
| POST | `/api/v1/admin/security/deletions` |
| GET | `/api/v1/admin/security/retention` |
| GET, POST | `/api/v1/admin/security/compliance/report` |

### 4.8 统一告警

| 方法 | 路径 |
| --- | --- |
| GET, POST | `/api/v1/admin/alerts/rules` |
| GET | `/api/v1/admin/alerts` |
| GET | `/api/v1/admin/alerts/export` |
| GET | `/api/v1/admin/alerts/{id}` |
| POST | `/api/v1/admin/alerts/{id}/acknowledge` |
| POST | `/api/v1/admin/alerts/{id}/assign` |
| POST | `/api/v1/admin/alerts/{id}/resolve` |
| POST | `/api/v1/admin/alerts/{id}/close` |
| POST | `/api/v1/admin/alerts/{id}/suppress` |
| POST | `/api/v1/admin/alerts/escalate` |
| POST | `/api/v1/admin/alerts/evaluate` |

### 4.9 系统设置与配置发布

| 方法 | 路径 |
| --- | --- |
| GET, POST | `/api/v1/admin/config-releases/versions` |
| GET | `/api/v1/admin/config-releases/versions/{id}` |
| POST | `/api/v1/admin/config-releases/versions/{id}/validate` |
| GET | `/api/v1/admin/config-releases/diff` |
| POST | `/api/v1/admin/config-releases/publish` |
| POST | `/api/v1/admin/config-releases/rollback` |
| GET | `/api/v1/admin/config-releases` |
| GET, PUT | `/api/v1/admin/settings` |
| POST | `/api/v1/admin/config-releases/run-mode` |
| GET | `/api/v1/admin/config-releases/diagnostics` |

## 5. 员工、上下文与事件 API

| 方法 | 路径 |
| --- | --- |
| GET | `/api/v1/me` |
| GET | `/api/v1/me/workspace` |
| POST | `/v1/context/heartbeat` |
| POST | `/v1/context/changed` |
| POST | `/v1/events/batch` |
| GET | `/v1/events` |
| GET | `/v1/resources/usage` |
| GET | `/api/v1/me/models` |
| GET, POST | `/api/v1/me/routes` |
| GET, PUT, DELETE | `/api/v1/me/routes/{id}` |
| GET, POST | `/api/v1/me/suppliers` |
| GET, PUT, DELETE | `/api/v1/me/suppliers/{id}` |
| POST | `/api/v1/me/suppliers/{id}/test` |
| GET | `/api/v1/me/usage` |
| GET | `/api/v1/me/usage/export` |
| GET | `/api/v1/me/activity` |
| GET | `/api/v1/me/activity/export` |
| GET | `/api/v1/me/quotas` |
| GET | `/api/v1/me/budgets` |
| GET | `/api/v1/me/devices` |
| POST | `/api/v1/me/devices/revoke` |
| POST | `/api/v1/me/devices/revoke-others` |
| GET | `/api/v1/me/approval-events` |
| GET | `/v1/approval-events` |
| GET | `/api/v1/me/help` |
| GET | `/api/v1/cli/connector/status` |

`/me/activity` 返回 `records` 分页对象以及 `todayCount`、`successRate`、`todayCost`。按 `eventType=model|tool|mcp|approval`、`search`、`traceId`、`model`、`from`、`to`、`status`、`outcome`、`page`、`pageSize` 查询；`/me/activity/export` 使用相同条件导出全部匹配记录。`/me/usage` 和 `/me/usage/export` 保留模型调用语义。个人活动只限当前身份，工作负载不能继承所有者的员工事件。`/me/approval-events` 仅返回本人的来源审批事件；`/v1/approval-events` 是独立的审计查询，需要 `audit:read`，非平台管理员只能读取授权组织范围内的事件，工作负载不能查询。两者均可按 Trace ID 精确查询，返回来源策略 ID 和版本（如有）；审计查询为可见记录附带 `employeeName`，无需加载用户目录；`requested` 显示为待处理，Anex 不推断审批结果。

UTC 当日调用量与预估成本包含本人模型、工具和 MCP 终态调用，成本只累计模型；不受列表条件、结果筛选或分页影响。成功率覆盖筛选后的全部已完成非审批调用，排除审批并忽略状态筛选，无样本时为 `null`。明细 `cost` 为 `null` 表示没有费用记录。

员工接口不得返回公司路由映射、真实上游供应商、组织路由策略、公司调用量或公司成本。个人供应商凭据只写不可读。

- `GET /api/v1/me/devices` 只返回本人会话。每行用 `session.id` 标识，`session.deviceId` 是设备标识，不能作为会话行 ID。
- `POST /api/v1/me/devices/revoke` 传入 `deviceId` 和 `sessionId` 时仅撤销本人匹配的这一次登录，不封禁设备。当前会话返回 409，需使用正常退出；目标已失效、已撤销、标识不匹配或不属于本人时返回 `revoked=false`，不回退到设备级操作。仅传 `deviceId` 保留原有设备级撤销及共享设备权限校验。
- `POST /api/v1/me/devices/revoke-others` 撤销本人除当前会话外的全部活跃会话，保留当前访问凭证和刷新 Cookie，返回实际撤销数量 `revokedSessionCount`；重复调用可为 0。它不会注销设备或影响其他员工，与 `POST /api/v1/auth/logout` 的全设备登出语义不同。

事件信封字段：

```text
event_id, schema_version, event_type, occurred_at,
employee_id, org_node_id, session_id, device_id,
workspace_id, trace_id, payload
```

`event_id` 是上传幂等键。默认每 5 秒或累计 50 条刷新一次；离线队列默认上限 100 MB。原始提示词、响应和敏感工具参数默认不上传。

## 6. 认证 API

| 方法 | 路径 |
| --- | --- |
| POST | `/api/v1/auth/authorize` |
| GET | `/oauth/authorize` |
| GET | `/oauth/authorize/callback` |
| POST | `/api/v1/auth/callback` |
| POST | `/api/v1/auth/token` |
| POST | `/oauth/token` |
| POST | `/oauth/device_authorization` |
| POST | `/api/v1/auth/device/challenge` |
| POST | `/api/v1/auth/device/token` |
| POST | `/api/v1/auth/device/approve` |
| GET | `/oauth/device` |
| POST | `/api/v1/auth/token/refresh` |
| POST | `/oauth/revoke` |
| POST | `/api/v1/auth/logout` |
| GET | `/oauth/userinfo` |
| GET | `/v1/sessions` |
| POST | `/v1/sessions/{id}/revoke` |
| POST | `/api/v1/auth/development/login`（OpenAPI 隐藏） |
| POST | `/api/v1/auth/workload/token` |
| GET | `/api/v1/me/api-keys` |
| POST | `/api/v1/me/api-keys` |
| POST | `/api/v1/me/api-keys/{id}/revoke` |
| GET | `/api/v1/me/permissions` |
| POST | `/api/v1/me/sessions/heartbeat` |
| GET | `/.well-known/openid-configuration` |
| GET | `/oauth/jwks` |

Anex 只记录工具自身上报的审批事件，包括 `source_approval_id`、来源策略、审批人、结果、原因、时间和签名/哈希。Anex 不提供审批提交、审批决定或审批通知接口，也不设置独立审批处理页面。工作负载调用使用工作负载身份和服务日志，不套用员工事件信封。

## 7. 模型兼容与辅助网关

### 7.1 原生模型协议

| 方法 | 路径 |
| --- | --- |
| GET | `/v1/models` |
| POST | `/v1/chat/completions` |
| POST | `/v1/responses` |
| POST | `/v1/messages` |
| POST | `/v1/embeddings` |
| POST | `/v1/rerank` |

- OpenAI Chat Completions、OpenAI Responses、Anthropic Messages 保持各自原生请求/响应协议。
- 不提供 OpenAI 与 Anthropic 协议互转。
- 支持 JSON 和 SSE；客户端取消时会取消上游请求。
- 每次模型响应返回 `X-Trace-Id`，错误响应同样返回。
- 兼容接口使用原生 OpenAI/Anthropic 错误结构；管理 API 使用 Problem Details。

### 7.2 文件

| 方法 | 路径 |
| --- | --- |
| POST | `/v1/files`、`/api/v1/me/files` |
| GET | `/v1/files` |
| GET | `/v1/files/{id}` |
| GET | `/v1/files/{id}/content` |
| DELETE | `/v1/files/{id}` |
| GET | `/api/v1/me/files` |
| GET | `/api/v1/me/files/{id}` |
| GET | `/api/v1/me/files/{id}/content` |
| DELETE | `/api/v1/me/files/{id}` |

`/v1/files` 使用 OpenAI File 对象；`/api/v1/me/files` 返回管理/员工契约。上传为 `multipart/form-data`，字段包括 `file` 和 `purpose`。

文件列表在数据库中完成筛选、游标过滤、排序和 `limit + 1` 探测后再映射当前页，默认顺序为 `createdAt DESC, id ASC`；`order=asc` 保持先按默认顺序处理 `after`/`before`、再反转结果的兼容语义。未知 `after` 返回空列表，未知 `before` 不改变结果。下载流的释放会级联释放对应的上游 HTTP 响应，避免连接和响应资源泄漏。

### 7.3 批处理

批处理列表使用 64 位中间值计算页码偏移；超出总记录数的页码返回空 `items`，不会因整数溢出回到第一页。批处理结果下载与文件下载使用相同的上游响应所有权和释放规则。

| 方法 | 路径 |
| --- | --- |
| POST | `/v1/batches` |
| GET | `/v1/batches` |
| GET | `/v1/batches/{id}` |
| POST | `/v1/batches/{id}/cancel` |
| POST | `/v1/batches/{id}/retry` |
| GET | `/v1/batches/{id}/results` |
| POST | `/api/v1/me/batches` |
| GET | `/api/v1/me/batches` |
| GET | `/api/v1/me/batches/{id}` |
| GET | `/api/v1/me/batches/{id}/results` |
| GET | `/api/v1/me/batches/{id}/results/content` |
| POST | `/api/v1/me/batches/retry` |
| POST | `/api/v1/me/batches/{id}/cancel` |

### 7.4 Token 计数

| 方法 | 路径 |
| --- | --- |
| POST | `/v1/token/count` |
| POST | `/api/v1/me/token/count` |

`/v1/token/count` 根据请求形状返回 OpenAI 或 Anthropic Token 计数响应；员工端点返回统一契约。

示例（占位模型名和 Token 必须替换）：

```powershell
curl.exe -X POST https://anex.corp.example/v1/chat/completions `
  -H "Authorization: Bearer <access-token>" `
  -H "Content-Type: application/json" `
  --data '{"model":"company-default","messages":[{"role":"user","content":"Hello"}]}'
```

不要把真实 Token 写入脚本历史或日志。流式调用应禁用代理缓冲并处理连接中断。

## 8. 实时、健康与运维接口

SignalR Hub：

```text
/api/v1/realtime/dashboard
/api/v1/realtime/alerts
/api/v1/realtime/routing
/api/v1/realtime/usage
```

四个路径都映射到 `RealtimeHub`，连接必须认证，并按角色和数据范围加入分组：

- `security`：授权安全人员。
- `org:{orgNodeId}`：组织节点及下级。
- `employee:{employeeId}`：员工本人。
- `workload:{workloadIdentityId}`：工作负载负责人。

前端监听 `dashboardMetricsUpdated`、`alertTriggered`、`alertUpdated`、`routeUpdated`、`usageEventReceived`、`configReleaseCompleted`、`sessionRevoked` 和 `personalRouteStatusChanged`，收到事件后 invalidate TanStack Query key。断线重连配合补偿查询。

同源部署时显式设置 `VITE_SIGNALR_URL=/api/v1/realtime/dashboard`；当前前端只有在 `VITE_API_BASE_URL` 非空或提供 `VITE_SIGNALR_URL` 时才建立实时连接。

| 方法 | 路径 | 说明 |
| --- | --- | --- |
| GET | `/health/live` | 进程存活，不执行依赖检查 |
| GET | `/health/ready` | 数据库就绪检查 |
| GET | `/health` | 全部已注册健康检查 |
| GET | `/openapi/v1.json` | OpenAPI 3.2 |
| GET | `/swagger` | Swagger UI |
| GET | `/hangfire` | Hangfire Dashboard，平台管理员 |

## 9. Development Mock

`/mock/v1/*` 不进入 OpenAPI，且只有在 `Auth:DevelopmentIdentitiesEnabled=true` 时可用：

```text
GET    /mock/v1/models
POST   /mock/v1/chat/completions
POST   /mock/v1/responses
POST   /mock/v1/messages
POST   /mock/v1/embeddings
POST   /mock/v1/rerank
POST   /mock/v1/files
GET    /mock/v1/files
GET    /mock/v1/files/{id}
GET    /mock/v1/files/{id}/content
DELETE /mock/v1/files/{id}
POST   /mock/v1/batches
GET    /mock/v1/batches
GET    /mock/v1/batches/{id}
POST   /mock/v1/batches/{id}/cancel
```

Mock 文件和批处理保存在进程内存，不用于生产，也不代表真实上游能力。

## 10. 错误、Trace 与幂等

管理/员工 API 使用 RFC 9457 Problem Details：

```json
{
  "type": "https://anex.example/problems/model-not-found",
  "title": "模型不存在",
  "status": 404,
  "detail": "当前身份无权访问模型 code-model",
  "instance": "/api/v1/me/models/code-model",
  "traceId": "01J...",
  "code": "model-not-found"
}
```

- 响应头提供 `X-Trace-Id`。
- 不返回内部异常消息、堆栈、上游 Endpoint 或凭据。
- 幂等请求按接口契约提供幂等键，避免重试导致重复执行或计费。
- 客户端收到 401 时可尝试刷新；收到 403 时应检查权限，不应反复重试。

## 11. 验证快照

2026-12-20 的 Windows 运行检查使用 Development 模式和临时 SQLite 数据库：

- `/health/live` 成功，OpenAPI 加载为 OpenAPI 3.2.0。
- Schemathesis 103/103 GET 操作、2,748 个用例通过。
- 仅有缺失 fixture 数据和限流相关警告，没有契约失败。

真实企业 IdP、真实上游、macOS 原生运行时和签名安装包/自动更新不属于本次本地验证。

## 12. 相关文档

- [企业网关功能清单](enterprise-ai-gateway-features.md)
- [员工统一授权与跨工具使用上下文设计](employee-auth-and-telemetry-design.md)
- [技术选型与项目设计](technology-and-project-design.md)
- [故障排查](troubleshooting.md)

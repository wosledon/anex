# Anex 配置参考

> 本文按当前代码读取的配置键整理，并区分 Compose 模板已映射的变量与需要直接注入的 Gateway 选项。默认值来自 `appsettings.json`、`appsettings.Development.json` 或代码中的回退值。

## 1. 配置来源与优先级

ASP.NET Core 默认按以下顺序加载配置，后加载的来源覆盖先加载的来源：

1. `appsettings.json`
2. `appsettings.{Environment}.json`
3. User Secrets（仅 Development）
4. 环境变量
5. 命令行参数

环境变量使用双下划线映射分层键，例如 `Database__Provider`、`Observability__Enabled`、`Logging__LogLevel__Default`。

- 本地开发秘密使用 User Secrets。
- 部署秘密使用环境变量、Docker/平台 Secret 或企业秘密管理服务。
- 不在 `appsettings.json`、前端、镜像、命令行参数或日志中保存真实秘密。
- 配置变更应记录审计，并遵循配置版本、校验、发布和回滚流程。

## 2. Compose 部署变量

模板位于 [`scripts/anex.env.example`](../scripts/anex.env.example)。复制为 `.env` 后修改；`.env` 禁止提交。

| 变量 | 默认值 | 用途 |
| --- | --- | --- |
| `ANEX_COMPOSE_PROJECT_NAME` | `anex` | Compose 项目和卷名称前缀 |
| `ANEX_IMAGE` | `anex-gateway:local` | Gateway 镜像标签 |
| `ANEX_BIND_ADDRESS` | `127.0.0.1` | 宿主机绑定地址 |
| `ANEX_HTTP_PORT` | `8080` | 宿主机 HTTP 端口 |
| `ANEX_ENVIRONMENT` | `Production` | `ASPNETCORE_ENVIRONMENT` |
| `ANEX_HEALTHCHECK_PATH` | `/health/live` | 容器健康检查路径 |
| `ANEX_PUBLIC_API_BASE_URL` | 空 | 前端 API 基地址；空值为同源 |
| `ANEX_FRONTEND_API_MODE` | `live` | 前端 `VITE_API_MODE` build arg |
| `ANEX_FRONTEND_OIDC_CLIENT_ID` | `anex-web` | 前端公开 OIDC Client ID |
| `ANEX_SIGNALR_URL` | `/api/v1/realtime/dashboard` | 前端 SignalR Hub build arg |
| `ANEX_AUTH_REDIRECT_URI` | `http://127.0.0.1:8080/auth/callback` | 前端回调与 Gateway 白名单 |
| `ANEX_ENABLE_DEVELOPMENT_LOGIN` | `false` | 前端开发登录按钮；生产保持 false |
| `ANEX_DATABASE_PROVIDER` | `Sqlite` | 映射 `Database__Provider` |
| `ANEX_DATABASE_CONNECTION_STRING` | `Data Source=/data/anex.db` | 映射 `Database__ConnectionString` |
| `ANEX_DATABASE_AUTO_MIGRATE` | `true` | 启动自动迁移 |
| `ANEX_SEED_DEVELOPMENT_DATA` | `false` | Production 种子数据开关 |
| `ANEX_AUTH_ISSUER` | `http://127.0.0.1:8080` | Token 签发方；必须与外部访问 Origin 一致 |
| `ANEX_AUTH_AUTHORITY` | 空 | 兼容旧版的单个企业 OIDC Authority |
| `ANEX_CORS_ORIGIN` | `http://127.0.0.1:8080` | Gateway CORS Origin |
| `ANEX_DEVELOPMENT_IDENTITIES_ENABLED` | `false` | Gateway Development 登录/Mock 总开关 |
| `ANEX_AUTH_CLIENT_ID` | `anex-web` | 旧版 OIDC Client ID；多身份源请在 JSON 中分别配置 |
| `ANEX_AUTH_CLIENT_SECRET` | 空 | 旧版 OIDC Client Secret；部署秘密 |
| `ANEX_AUTH_PROVIDERS_JSON` | 空 | 身份源 JSON 数组；支持 OIDC、飞书、钉钉，含 Client Secret 时必须用 Secret 注入 |
| `ANEX_AUTH_DEFAULT_PROVIDER_ID` | 空 | CLI/Desktop 未指定身份源时使用；仅配置一个身份源时自动选择 |
| `ANEX_AUTH_LOCAL_PASSWORD_ENABLED` | `false` | 显式启用本地账号密码认证 |
| `ANEX_OBSERVABILITY_ENABLED` | `false` | 外部 OTLP 导出总开关 |
| `ANEX_OBSERVABILITY_OTLP_ENDPOINT` | 空 | OTLP Collector 地址 |
| `ANEX_LOG_LEVEL` | `Information` | 默认日志级别 |
| `POSTGRES_DB` | `anex` | PostgreSQL 数据库名 |
| `POSTGRES_USER` | `anex` | PostgreSQL 用户名 |
| `POSTGRES_PASSWORD` | 空 | PostgreSQL 密码；仅 `postgres` profile 使用 |

`ANEX_BIND_ADDRESS=127.0.0.1` 只允许本机访问。需要受控网络访问时，由防火墙、反向代理或企业网关控制来源，不要直接把 Gateway 暴露到公网。

前端 build args 会进入静态包，不是运行时秘密。`ANEX_AUTH_CLIENT_SECRET` 和 `POSTGRES_PASSWORD` 不得传给前端构建阶段。修改前端 build args 后必须重建 Gateway 镜像，不能只重启容器。

## 3. 前端运行时/构建配置

| 变量 | 默认行为 | 说明 |
| --- | --- | --- |
| `VITE_API_BASE_URL` | 空字符串 | API 前缀；空值使用同源地址 |
| `VITE_API_MODE` | 非 `live` 时使用 mock API | `live` 请求 Gateway；其他值使用本地 mock 数据和演示会话 |
| `VITE_OIDC_CLIENT_ID` | `anex-web` | 授权码流程使用的公开 Client ID |
| `VITE_OIDC_REDIRECT_URI` | `${window.location.origin}/auth/callback` | OIDC 回调地址 |
| `VITE_SIGNALR_URL` | 空 | SignalR Hub 地址；同源部署应显式设为 `/api/v1/realtime/dashboard` |
| `VITE_ENABLE_DEVELOPMENT_LOGIN` | 未设置 | 字符串 `true` 时显示 Development 管理员/员工登录按钮 |
| `VITE_OIDC_AUTHORITY` | 未读取 | 类型声明中存在，当前前端代码未消费 |
| `VITE_AUTH_MODE` | 未读取 | 类型声明和 Playwright 测试环境存在，当前运行代码未消费 |

本地 live 模式：

```powershell
$env:VITE_API_MODE = "live"
$env:VITE_API_BASE_URL = "http://localhost:5022"
$env:VITE_OIDC_CLIENT_ID = "anex-web"
$env:VITE_SIGNALR_URL = "http://localhost:5022/api/v1/realtime/dashboard"
npm run dev --prefix src/frontend
```

Development 登录还需要 Gateway 开启 `Auth:DevelopmentIdentitiesEnabled`，并设置：

```powershell
$env:VITE_ENABLE_DEVELOPMENT_LOGIN = "true"
```

界面语言支持 `en` 和 `zh-CN`，选择保存在 `localStorage` 的 `anex.locale`，并同步 `document.documentElement.lang`。语言切换不依赖后端。

这些 Vite 变量在构建时编译。修改后必须重新执行 `npm run build` 或重建镜像。不得把 Client Secret、Access Token、Refresh Token 或供应商凭据放入任何 `VITE_*` 变量。

## 4. 后端已实现配置

环境变量通过双下划线覆盖分层键，例如 `Auth__Issuer`、`Database__AutoMigrate`。

### 4.1 数据库

| 键 | 示例/默认 | 说明 |
| --- | --- | --- |
| `Database:Provider` | `Sqlite` | `Sqlite`、`Postgres`/`PostgreSQL`；唯一 Provider 选择点 |
| `Database:ConnectionString` | `Data Source=data/anex-dev.db` | 仓库开发默认；容器使用 `/data/anex.db` |
| `Database:AutoMigrate` | `true` | 启动时应用当前 Provider 的 EF Core 迁移 |
| `Database:SeedDevelopmentData` | `false` | Production 默认；Development 环境仍会种子化 |

启动初始化会为 SQLite 创建目录、应用迁移、启用 WAL/外键/busy timeout；PostgreSQL 会应用 JSONB、全文索引和分区初始化。

生产 PostgreSQL 示例：

```text
Host=db;Port=5432;Database=anex;Username=anex;Password=<deployment-secret>
```

连接字符串中的密码属于部署秘密。不要提交到仓库或日志；优先由平台 Secret 注入。业务代码不得调用 SQLite/PostgreSQL 专属 API。

### 4.2 认证

| 键 | 默认/示例 | 说明 |
| --- | --- | --- |
| `Auth:Issuer` | `http://localhost:5022` | Anex Token 签发方；必须与部署 Origin 一致 |
| `Auth:Providers:{id}:Id` | 配置项 ID | 多身份源 ID；也可直接用 section 名作为 ID |
| `Auth:Providers:{id}:Enabled` | `true` | 可临时禁用该身份源 |
| `Auth:Providers:{id}:Kind` | 必填 | `Oidc`、`Feishu` 或 `DingTalk` |
| `Auth:Providers:{id}:DisplayName` | 必填 | 登录页展示名称 |
| `Auth:Providers:{id}:ClientId` | 必填 | 外部身份源应用 ID |
| `Auth:Providers:{id}:ClientSecret` | OIDC 可空 | 飞书/钉钉必填；部署秘密，不能放入前端 |
| `Auth:Providers:{id}:Authority` | OIDC 必填 | OIDC Discovery Authority；必须 HTTPS，开发回环地址可用 HTTP |
| `Auth:Providers:{id}:Scopes` | 默认 scope | 以空格分隔的身份源授权范围 |
| `Auth:Providers:{id}:TenantRestriction` | 空 | 可选；飞书租户/钉钉企业或 OIDC `tid`/`tenant` 限制 |
| `Auth:Providers:{id}:SubjectClaim` | `sub` | OIDC 用户唯一标识声明；飞书/钉钉使用官方稳定标识 |
| `Auth:Providers:{id}:EmailClaim` | `email` | OIDC 邮箱声明 |
| `Auth:Providers:{id}:DisplayNameClaim` | `name` | OIDC 展示名称声明 |
| `Auth:ProvidersJson` | 空 | Compose 使用的身份源 JSON 数组；与 `Auth:Providers` 不可同时配置 |
| `Auth:DefaultProviderId` | 空 | 多身份源下 CLI/Desktop 的默认项；必须匹配已启用 ID |
| `Auth:LocalPasswordEnabled` | `false` | 显式启用后才允许管理员为既有用户设置本地密码 |
| `Auth:Authority` | 空 | 兼容旧部署的单一 OIDC Authority；未配置新身份源时读取 |
| `Auth:ClientId` | `anex-employee` | 旧版 OIDC Client ID；Web 前端使用 `anex-web` |
| `Auth:ClientSecret` | 空 | 旧版 OIDC token exchange 秘密 |
| `Auth:AccessTokenMinutes` | `15` | Access Token 有效期，代码限制 1～60 分钟 |
| `Auth:RefreshTokenHours` | `8` | Refresh Token 有效期，代码限制 1～720 小时 |
| `Auth:DevelopmentIdentitiesEnabled` | `false` | 开启 Development 登录和 `/mock/v1/*`；生产必须关闭 |
| `Auth:DevelopmentSubject` | `dev-platform-admin` | Development 授权码流程使用的种子身份 |
| `Auth:AllowedRedirectUris` | 开发回调数组 | OIDC 回调白名单；回环地址按客户端规则放行 |
| `Auth:ClientCertificateMode` | `Optional` | Kestrel 客户端证书模式 |
| `Auth:SigningCertificatePath` | 空 | PFX 签名证书路径；为空时使用临时签名密钥 |
| `Auth:SigningCertificatePassword` | 空 | PFX 密码；部署秘密 |

身份源可通过常规 `Auth:Providers` 配置节或 Compose 的 `Auth:ProvidersJson` 配置。多身份源示例（将秘密放在部署 Secret，不要提交真实值）：

```json
[
  {
    "id": "company",
    "enabled": true,
    "displayName": "Company SSO",
    "kind": "Oidc",
    "clientId": "anex-web",
    "clientSecret": "",
    "authority": "https://idp.corp.example",
    "scopes": "openid profile email"
  },
  {
    "id": "feishu",
    "enabled": true,
    "displayName": "飞书",
    "kind": "Feishu",
    "clientId": "app-id",
    "clientSecret": "injected-from-deployment-secret",
    "authority": null,
    "scopes": "auth:user.id:read user_profile"
  }
]
```

OIDC Client Secret 可空（例如受 PKCE 保护的公开客户端）；飞书和钉钉 Client Secret 必填。本地密码登录默认关闭，管理员只能为已有用户设置密码；密码使用 PBKDF2-SHA256 和独立随机盐保存，至少 12 个字符，连续失败会临时锁定。当前尚无自助密码恢复或本地 MFA；不要在没有组织级密码恢复策略时启用本地密码。

数据库中的身份源表为空时，Gateway 首次启动会把上述部署配置导入并加密保存 Client Secret；之后由平台管理员在管理端“系统设置 → 身份认证源”中新增、编辑、测试、启停和排序。已导入后修改部署配置不会覆盖管理端数据；如需重新导入，应先备份并清空身份源表。

Web 客户端 ID 为 `anex-web` 时，Refresh Token 通过 `anex_refresh` HttpOnly Cookie 返回，JSON 中不回显 Refresh Token。Cookie 为 `SameSite=Strict`、`Path=/`，HTTPS 请求时标记 `Secure`。

员工 Token 至少绑定 `sub`、`org_node_id`、`session_id`、`device_id`、`client_id`、`scope`、`aud`、`exp`、`iat`、`jti`；员工 Token 还包含 `auth_time`、`amr`。Refresh Token 只保存哈希或不可逆标识。

### 4.3 安全与保留

| 键 | 设计默认/示例 | 说明 |
| --- | --- | --- |
| `Security:SecretProtection` | `DataProtection` | 最小部署加密适配 |
| `Security:DataProtectionKeysDirectory` | `./keys` | 密钥环目录；容器固定为 `/data/keys` |
| `Security:DefaultPromptRetention` | `None` | appsettings 建议值；实际保留策略由安全策略记录/API 管理 |
| `Security:SecurityContextRetentionDays` | `30` | appsettings 建议值；实际策略由安全策略记录/API 管理 |
| `Security:AuditRetentionDays` | `365` | appsettings 建议值；实际策略由安全策略记录/API 管理 |

零数据保留优先于普通安全事件内容保留；冲突时只保留脱敏元数据或哈希。法律保全优先于到期删除。Data Protection 密钥丢失会导致已加密供应商凭据无法解密，必须与数据库一起备份。

### 4.4 可观测性

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `Observability:Enabled` | `false` | 外部遥测总开关 |
| `Observability:OtlpEndpoint` | 空 | OTLP Collector/兼容端点 |

`Enabled=false` 时不得注册 Exporter、建立 Collector 连接或要求外部监控系统。Serilog 基础日志始终启用，日志和指标不得包含 Token、凭据、原始提示词或响应。

### 4.5 模型、成本、实时与日志

| 键 | 设计默认/示例 | 说明 |
| --- | --- | --- |
| `Models:DefaultTimeoutSeconds` | `120` | 默认模型调用总超时 |
| `Models:FirstTokenTimeoutSeconds` | `30` | SSE 首 Token 超时 |
| `Models:MaxRetries` | `2` | 仅对可安全重试请求生效 |
| `Models:MaxConcurrentRequests` | `10` | 进程内模型并发限制 |
| `Models:CircuitBreakerErrorRate` | `0.5` | 当前代码默认熔断错误率 |
| `Models:CircuitBreakerMinimumSamples` | `10` | 熔断最小样本数 |
| `Cost:DefaultCurrency` | `CNY` | 记账本位币；金额必须配对币种，非本位币价格按生效历史汇率折算 |
| `Cost:RealtimeCalibration` | `true` | 实时计费校准 |
| `Realtime:EnableSignalR` | `true` | 设计配置；当前 Hub 映射和前端连接以代码为准 |
| `Realtime:MetricPushIntervalSeconds` | `5` | 设计配置；当前代码未直接读取 |
| `Logging:LogLevel:Default` | `Information` | 标准 .NET 默认日志级别；Compose 使用此键 |
| `Logging:Level` | `Information` | 设计文档建议；当前代码未直接读取 |
| `Logging:RedactCredentials` | `true` | 设计配置；当前 Serilog 脱敏 Enricher 始终启用 |

### 4.6 运行与停机

| 键 | 容器值 | 说明 |
| --- | --- | --- |
| `ASPNETCORE_URLS` | `http://+:8080` | 容器监听地址；TLS 由反向代理终止 |
| `HostOptions:ShutdownTimeout` | `00:00:30` | 优雅关闭等待时间 |

Compose 的 `stop_grace_period=45s` 应大于 Gateway 关闭超时。修改前需确认长连接和后台任务能在超时内结束。

### 4.7 CORS、Development Mock 与运行地址

| 键 | 默认/示例 | 说明 |
| --- | --- | --- |
| `Cors:AllowedOrigins` | `http://127.0.0.1:5173`、`http://localhost:5173` | 启动时至少要求一个 Origin；Development 额外允许 4173 |
| `Seed:MockUpstreamBaseUrl` | `http://localhost:5022/mock/v1` | Development 种子供应商使用的本进程 Mock 上游 |
| `Runtime:InternalBaseUrl` | `http://127.0.0.1:5080` | 管理端运行设置返回的内网地址 |
| `ModelsDev:SourceUrl` | `https://models.dev/api.json` | models.dev 同步源 |
| `OrganizationSync:Source` | `HrApi` | 组织同步来源 |
| `OrganizationSync:Endpoint` | 空 | HR/组织 API 地址 |
| `OrganizationSync:Token` | 空 | 组织同步凭据；部署秘密 |

### 4.8 可选秘密Provider与通知

以下适配器已存在，但最小部署不依赖它们：

| 键 | 说明 |
| --- | --- |
| `ANEX_SECRET_<REFERENCE>` | 环境变量秘密引用，优先级最高 |
| `SecretProviders:Vault:Address` | Vault 地址；为空时不访问 |
| `SecretProviders:Vault:Token` | Vault Token；部署秘密 |
| `SecretProviders:Kms:Address` | KMS `/decrypt` 地址；为空时不访问 |
| `SecretProviders:Kms:Token` | KMS Bearer Token；部署秘密 |
| `Notifications:{channel}:WebhookUrl` | Webhook 通知渠道 |
| `Notifications:Email:SmtpHost` | SMTP 主机 |
| `Notifications:Email:SmtpPort` | SMTP 端口，默认 25 |
| `Notifications:Email:EnableSsl` | SMTP SSL，默认 false |
| `Notifications:Email:Username` / `Password` | SMTP 凭据；Password 是秘密 |
| `Notifications:Email:From` / `DefaultRecipient` | 发件人和默认接收人 |

## 5. Anex CLI / Desktop 配置

客户端从 `ANEX_CONFIG_FILE` 指定的 JSON 或默认 `%APPDATA%\Anex\anex.json`（Windows）读取配置，再以 `ANEX_` 前缀环境变量覆盖。macOS/Linux 使用平台对应的用户配置目录；可通过 `ANEX_CONFIG_DIR` 覆盖。

公开配置示例：

```json
{
  "GatewayBaseUri": "https://anex.corp.example",
  "Authority": "https://idp.corp.example",
  "ClientId": "anex-employee",
  "ProviderId": "",
  "Scope": "model:invoke workspace:report telemetry:write tool:report mcp:report",
  "RedirectUri": "http://127.0.0.1:8788/callback",
  "ClientType": "AnexCli",
  "ConnectorPort": 8787,
  "RequestTimeout": "00:01:40",
  "RefreshSkew": "00:01:00",
  "AllowInsecureLoopback": true
}
```

| 客户端变量 | 默认值 | 说明 |
| --- | --- | --- |
| `ANEX_GATEWAYBASEURI` | `https://anex.corp.example` | Gateway HTTPS 地址 |
| `ANEX_AUTHORITY` | 空 | 企业 OIDC Authority |
| `ANEX_CLIENTID` | `anex-employee` | 客户端 ID |
| `ANEX_PROVIDERID` | 空 | CLI/Desktop 授权码登录指定的身份源 ID；为空时使用 Gateway 默认身份源 |
| `ANEX_SCOPE` | 五类授权范围 | 以空格分隔 |
| `ANEX_REDIRECTURI` | `http://127.0.0.1:8788/callback` | 必须是回环地址 |
| `ANEX_CONNECTORPORT` | `8787` | 本地连接器端口 |
| `ANEX_CONFIG_DIR` | 用户配置目录 | 配置目录覆盖 |
| `ANEX_DATA_DIR` | 本地应用数据目录 | 离线数据目录覆盖 |
| `ANEX_ALLOWINSECURELOOPBACK` | `false` | 显式开启后才允许回环 HTTP Gateway/Authority |

Refresh Token 不放在上述 JSON 中，必须保存到操作系统凭据管理器。Windows 使用 Credential Manager/DPAPI，macOS 使用 Keychain，Linux 使用 `secret-tool`/Secret Service。`anex token --print` 只输出到 stdout，不得重定向到文件、日志或 Shell 历史。

### 5.1 CLI

当前命令：

```text
anex login [--device] [--no-browser]
anex logout
anex status
anex token --print
anex connect copilot [--launch] [--local-proxy] [--model <name>]
anex connect zcode [--model <name>]
anex proxy [--port <port>]
anex doctor
anex workspace init [--path <directory>]
anex events flush
```

CLI 共享 `Anex.Client.Core` 的 OIDC/PKCE、设备码、Token 轮转、系统凭据存储、工作区、加密离线事件队列和回环连接器。默认连接器端口为 8787，只监听 `127.0.0.1`。

### 5.2 Desktop

Avalonia + Material.Avalonia 桌面端提供：

- 授权码或设备码登录、退出、账号/组织/设备/会话状态。
- 复制短期 Access Token。
- Copilot CLI、ZCode、IDE 配置。
- 启动/停止本地连接器。
- 诊断、Token 轮转/会话撤销通知。
- 托盘图标、单实例和关闭到托盘。

个人路由与供应商配置仍在员工端 Web 页面完成；Desktop 不保存长期 Anex 身份 API Key。

### 5.3 ZCode 连接器凭据

ZCode 使用回环连接器，不使用静态 `anex-local` 占位值：

- 每次连接器启动都会生成新的随机 per-session credential。
- `anex connect zcode` 把该值写入本地 ZCode provider 配置的 `apiKey`，同时设置 `X-Anex-Connector-Key` 请求头。
- 连接器只接受当前会话凭据；重启连接器后旧值失效，必须重新运行 `anex connect zcode`。
- 该头在转发到 Gateway 前会被移除，不会作为上游凭据发送。
- 本地 provider 配置包含敏感连接器凭据，应按用户秘密文件保护；非 Windows 系统由客户端设置为仅用户读写。

连接器凭据只授权访问本机回环代理，不是长期 Anex 身份 API Key，也不能访问模型供应商。不要把它写入日志、工单或共享配置。

## 6. 秘密轮换

1. 在秘密管理平台生成新值，先验证新值可用。
2. 更新部署 Secret 或受控 `.env`，重新创建 Gateway 容器。
3. 验证 IdP 登录、数据库连接和供应商调用。
4. 撤销旧 Client Secret/密码/凭据。
5. 记录审计，不记录秘密值；清理旧 `.env`、镜像缓存和终端历史。

Data Protection 密钥轮换不是简单删除旧密钥。保留解密旧密文所需的密钥环，并按企业策略归档；怀疑密钥泄露时同时轮换受影响的上游凭据。

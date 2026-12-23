# Anex

Anex 是面向企业内网或专有云的开源 AI 管理网关。目标架构采用 **模块化单体 + 双数据库 Provider**：一个 ASP.NET Core 进程同时承载管理 API、员工 API、模型兼容接口、SignalR 和 Hangfire；前端是一个 React SPA，管理端与员工端共享主题和基础组件。

> 当前实现包含完整 Gateway API、原生模型协议、文件/批处理/Token 计数、Web Cookie 会话、Development 登录、SignalR、SQLite/PostgreSQL 迁移、前端双端界面以及 CLI/Desktop 客户端。真实 IdP、真实上游、macOS 运行时和生产高可用仍需外部验证；本章节不把 section 20 排除项列为当前交付。

## 架构

```text
浏览器 / Anex CLI / Anex Desktop / 其他 OpenAI 或 Anthropic 客户端
                              |
                       TLS 反向代理（可选）
                              |
                     Anex.Gateway（单进程）
        +---------------------+----------------------+
        |                     |                      |
   管理/员工/认证 API    模型协议/SSE/文件/批处理   SignalR/Hangfire
        |                     |                      |
   Application/Domain --> Infrastructure --> SQLite / PostgreSQL
                                              |
                                    企业 IdP、模型供应商、models.dev
```

- 共享层：`Anex.Core`、`Anex.Contracts`、`Anex.Protocol`。
- 后端：`Anex.Domain`、`Anex.Application`、`Anex.Infrastructure`、`Anex.Gateway`。
- 客户端：`Anex.Client.Core` 被 `Anex.Cli` 和 `Anex.Desktop` 复用；客户端不引用后端业务项目。
- 前端：React + TypeScript + MUI + Vite，`/admin/*` 与 `/employee/*` 使用不同布局和权限边界，支持 `en`/`zh-CN`。
- Web 登录使用 HttpOnly Refresh Cookie 和内存 Access Token；Development 提供本地管理员/员工登录。
- 最小部署不需要 Collector、Redis、消息队列或 KMS。外部遥测默认关闭。

项目结构和分层规则以 [技术选型与项目设计](docs/technology-and-project-design.md) 为准。

## 前置条件

| 工具 | 用途 |
| --- | --- |
| .NET SDK `11.0.100` 或符合 `global.json` 的更高 feature band | 后端、CLI、Desktop 构建 |
| Node.js 22+ 与 npm | 前端构建和测试 |
| Docker Engine 与 Docker Compose v2 | 可选容器部署 |
| PowerShell 7 | `scripts/*.ps1` 发布和迁移脚本 |
| Python 3 | CI 覆盖率、分发产物检查与 Schemathesis 契约测试 |
| PostgreSQL 17 | 可选生产/集成测试数据库；Compose 提供 `postgres` profile |

开发数据库使用 SQLite。生产并发、复杂查询和迁移验证使用 PostgreSQL，不用 SQLite 代替。

## 本地快速开始

```powershell
dotnet restore Anex.slnx
dotnet build Anex.slnx

npm ci --prefix src/frontend
npm run dev --prefix src/frontend
```

另开一个终端启动 Gateway：

```powershell
dotnet run --project src/backend/Anex.Gateway
```

当前开发 profile 使用 `http://localhost:5022`。Gateway 启动时会应用 SQLite/PostgreSQL 迁移；Development 环境默认种子化开发数据并启用开发身份。

前端默认使用 mock API 和演示会话。连接真实 Gateway：

```powershell
$env:VITE_API_MODE = "live"
$env:VITE_API_BASE_URL = "http://localhost:5022"
$env:VITE_SIGNALR_URL = "http://localhost:5022/api/v1/realtime/dashboard"
$env:VITE_ENABLE_DEVELOPMENT_LOGIN = "true"
npm run dev --prefix src/frontend
```

登录页可选择 Development admin 或 Development employee；生产环境必须关闭 `Auth:DevelopmentIdentitiesEnabled` 和 `VITE_ENABLE_DEVELOPMENT_LOGIN`。界面语言可在 English/简体中文之间切换，选择保存在浏览器本地；导航、页面、表格、图表、状态、动态文案和数字/日期/货币格式均随语言切换。

需要显式执行迁移时：

```powershell
pwsh -NoLogo -NoProfile -File scripts/migrate.ps1 -Provider Sqlite
```

脚本按 `Anex.Infrastructure.csproj` 中的 EF Core 版本安装匹配的 `dotnet-ef` 到 `artifacts/tools`。SQLite 与 PostgreSQL 使用各自迁移集。

## 容器快速开始

```powershell
Copy-Item scripts/anex.env.example .env
docker compose config --quiet
docker compose up --build -d
docker compose ps
```

默认只启动 Gateway，使用 SQLite，数据保存在 `anex-data` 卷中；端口默认只绑定宿主机 `127.0.0.1:8080`。`.env` 已被 Git 忽略，禁止提交真实密码、Token 或供应商凭据。

Gateway 提供 `/health/live`、`/health/ready` 和 `/health`，默认健康检查路径为 `/health/live`，可在 `.env` 中通过 `ANEX_HEALTHCHECK_PATH` 调整：

```powershell
curl.exe --fail http://127.0.0.1:8080/health/live
curl.exe --fail http://127.0.0.1:8080/health/ready
docker compose logs --tail 200 gateway
```

镜像提供静态文件和 SPA fallback；Compose 默认注入同源 SignalR 地址。生产环境需设置正确的 `ANEX_AUTH_ISSUER`、`ANEX_AUTH_REDIRECT_URI` 和 `ANEX_CORS_ORIGIN`，并在反向代理后使用 HTTPS。

生产环境在 Gateway 前配置 TLS 反向代理，并限制直接访问 8080 端口。详见 [部署手册](docs/deployment.md)。

## PostgreSQL

在 `.env` 中设置强密码，并让数据库密码与连接字符串一致：

```dotenv
ANEX_DATABASE_PROVIDER=Postgres
ANEX_DATABASE_CONNECTION_STRING="Host=postgres;Port=5432;Database=anex;Username=anex;Password=<same-password>"
POSTGRES_DB=anex
POSTGRES_USER=anex
POSTGRES_PASSWORD=<same-password>
```

然后启动数据库、执行 PostgreSQL 迁移并启动 Gateway：

```powershell
docker compose --profile postgres up -d postgres
docker compose --profile postgres ps
$env:Database__ConnectionString = "Host=postgres;Port=5432;Database=anex;Username=anex;Password=<same-password>"
pwsh -NoLogo -NoProfile -File scripts/migrate.ps1 -Provider Postgres -ConnectionString $env:Database__ConnectionString
Remove-Item Env:Database__ConnectionString
docker compose --profile postgres up -d gateway
```

脚本中的迁移命令必须使用 PostgreSQL 基线。Gateway 也会在 `Database:AutoMigrate=true` 时于启动阶段应用迁移。PostgreSQL 初始化包含 JSONB、全文索引和月度分区；Provider 切换不会自动把 SQLite 数据转换成 PostgreSQL 数据，数据迁移见 [备份与恢复手册](docs/backup-restore.md)。

## 开发与测试

```powershell
# .NET
dotnet restore Anex.slnx
dotnet format Anex.slnx --verify-no-changes --no-restore
dotnet build Anex.slnx --configuration Release --warnaserror --no-restore
dotnet test Anex.slnx --configuration Release --no-build --settings coverlet.runsettings --collect:"XPlat Code Coverage" --results-directory artifacts/coverage/dotnet
python scripts/check-coverage.py artifacts/coverage/dotnet --threshold 0.50

# Frontend
npm ci --prefix src/frontend
npm run lint --prefix src/frontend
npm run typecheck --prefix src/frontend
npm run build --prefix src/frontend
npm run test --prefix src/frontend -- --coverage

# Playwright
Push-Location src/frontend
npx playwright install chromium
npm run e2e
Pop-Location
```

### API 契约测试

终端 1 使用 Development 和临时 SQLite 启动 Gateway：

```powershell
New-Item -ItemType Directory -Force -Path artifacts/contract | Out-Null
$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:ASPNETCORE_URLS = "http://127.0.0.1:5022"
$env:Database__Provider = "Sqlite"
$env:Database__ConnectionString = "Data Source=./artifacts/contract/anex.db"
$env:Database__AutoMigrate = "true"
$env:Database__SeedDevelopmentData = "true"
$env:Auth__DevelopmentIdentitiesEnabled = "true"
$env:Auth__Issuer = "http://127.0.0.1:5022"
$env:Security__DataProtectionKeysDirectory = "./artifacts/contract/keys"
dotnet run --project src/backend/Anex.Gateway --no-launch-profile
```

终端 2 执行：

```powershell
python -m pip install -r tests/contract/requirements.txt
pwsh -NoLogo -NoProfile -File tests/contract/run-contract-tests.ps1 -BaseUrl http://127.0.0.1:5022
```

脚本通过 Development 登录获取短期 Token，运行 Schemathesis GET `examples,coverage`。CI 的 `api-contract` job 自动执行启动、健康等待、依赖安装、测试和进程清理。

### 当前验证快照

| 检查 | 2026-12-22 结果 |
| --- | --- |
| .NET Release `--warnaserror` build + format | Windows 通过 |
| Windows .NET 测试 | 171 个通过、1 个 PostgreSQL Testcontainers 跳过 |
| WSL Linux .NET 全量测试 | 172 个通过，包含真实 PostgreSQL Testcontainers |
| .NET 过滤聚合行覆盖率 | 54.87%，通过 50% 门禁；`coverlet.runsettings` 排除 DTO records 和生成的迁移 |
| 客户端测试 | 40/40 通过 |
| 前端 lint/typecheck/build | Windows 通过 |
| 前端 Vitest | 141 个测试通过；语句 83.33%、分支 68.18%、函数 77.56%、行 87.39% |
| Playwright E2E | 26 个通过 |
| Schemathesis | 103/103 GET 操作、2,749 个用例通过；仅有缺失 fixture 数据/限流警告 |
| 客户端发布 | 六个 RID 全部重新发布，2,236 个文件扫描干净 |
| NuGet/npm 审计 | 干净；安全发现已完成整改 |
| Docker | 最终加固镜像构建通过；Production plain `docker run` 的 `/health/live`、`/health/ready`（含数据库检查）、SPA、OpenAPI 和 SQLite 备份/恢复全部通过 |
| SQLite 备份/恢复 | 最终加固 Gateway 容器真实冒烟通过；恢复数据库报告 66 张表，恢复后的 Gateway 健康 |

真实企业 IdP、真实模型上游和 macOS 原生运行时仍属于外部环境验证。签名安装包和自动更新为 section 20 排除项，不作为当前验证声明。

## 发布

发布产物写入 `artifacts/publish`，不会提交到仓库。每个发布目录都会生成 `SHA256SUMS`。

```powershell
# 自包含 Gateway + 前端静态文件
pwsh -NoLogo -NoProfile -File scripts/publish-backend.ps1 -Rid linux-x64

# CLI 单文件、自包含
pwsh -NoLogo -NoProfile -File scripts/publish-cli.ps1 -Rid win-x64

# Desktop 自包含目录
pwsh -NoLogo -NoProfile -File scripts/publish-desktop.ps1 -Rid win-x64

# 分发前检查
python scripts/check-artifacts.py artifacts/publish/backend/linux-x64 artifacts/publish/cli/win-x64 artifacts/publish/desktop/win-x64
```

脚本支持 `win-x64`、`win-arm64`、`osx-x64`、`osx-arm64`、`linux-x64`、`linux-arm64`。跨平台发布成功后仍应在目标操作系统上做安装/启动冒烟测试；macOS 原生运行时本次未验证。签名安装包和自动更新为 section 20 排除项。

CLI 当前提供 `login`、`logout`、`status`、`token --print`、`connect copilot`、`connect zcode`、`proxy`、`doctor`、`workspace init` 和 `events flush`。Desktop 提供登录/退出、状态、Token 复制、Copilot/ZCode/IDE 配置、连接器启停、诊断、托盘和单实例；个人路由与供应商配置仍在员工端 Web 页面完成。

ZCode 通过本地连接器接入，使用每次连接器会话随机生成的凭据，并在请求中发送 `X-Anex-Connector-Key`；不再使用静态 `anex-local` 占位值。该凭据由 `anex connect zcode` 写入本地 provider 配置，连接器重启后必须重新运行 `anex connect zcode`。它不是 Anex 身份 API Key 或供应商凭据，不应记录或分享。

## 文档

| 文档 | 内容 |
| --- | --- |
| [实施 Checklist](docs/implementation-checklist.md) | 阶段任务与完成标准 |
| [技术选型与项目设计](docs/technology-and-project-design.md) | 架构、API、数据库和客户端设计 |
| [开发约束](docs/development-constraints.md) | 前后端强制规范 |
| [部署手册](docs/deployment.md) | Docker、SQLite、PostgreSQL、迁移和升级 |
| [配置参考](docs/configuration-reference.md) | 环境变量、秘密和前端构建变量 |
| [运维手册](docs/operations-runbook.md) | 日常巡检、启停、轮换和故障处置 |
| [备份与恢复](docs/backup-restore.md) | SQLite/PostgreSQL、Data Protection 密钥和恢复验证 |
| [API 文档](docs/api.md) | 完整接口清单、Cookie 认证、原生协议和辅助网关 |
| [故障排查](docs/troubleshooting.md) | 常见症状与处理步骤 |
| [已知限制与后续路线](docs/known-limitations.md) | 当前边界、验证缺口和后续方向 |

## 安全与许可

- 员工使用公司 OIDC/SSO 和短期凭证；API 客户端可按需创建受限 API Key（仅保存哈希、可撤销、限制授权范围和有效期）。
- 供应商凭据只写不可读；Token、凭据、原始提示词和响应不得进入日志或制品。
- Data Protection 密钥必须持久化并随数据库一起备份。
- 分发前运行秘密扫描和 `scripts/check-artifacts.py`。

Anex 使用 [Apache License 2.0](LICENSE)。

# Anex 部署手册

> 本文描述当前实现的部署方法。Gateway 已包含静态文件、SPA fallback、健康检查、启动迁移和完整 API；外部 IdP、上游和生产高可用仍需部署环境验证。

## 1. 部署形态

| 模式 | 组件 | 适用场景 |
| --- | --- | --- |
| SQLite 最小部署 | Gateway 容器 + React 静态文件 + SQLite 卷 | 演示、小团队内网试用、功能闭环验证 |
| PostgreSQL 部署 | Gateway 容器 + PostgreSQL 容器 + 持久卷 | 生产并发、集成测试和后续高可用方案 |
| 自包含进程 | `scripts/publish-backend.ps1` 产物 + 进程管理器 | 无法运行容器的内网主机 |

三种模式都只部署一个 Gateway 进程。SignalR、Hangfire、Outbox 和后台任务复用该进程，不需要额外 Worker、Collector、Redis、消息队列或 KMS。

## 2. 前置检查

- Docker Engine、Docker Compose v2 和可用的镜像仓库或本地构建缓存。
- .NET SDK 符合 `global.json`；Node.js 22+；执行迁移时使用 PowerShell 7。
- 宿主时钟同步，企业 IdP 回调地址、Token 签发方和受众配置一致。
- 8080 端口未被占用；生产入口由 TLS 反向代理管理。
- SQLite 数据卷和 Data Protection 密钥有足够磁盘空间。
- PostgreSQL 模式已准备强密码，且未将密码写入仓库、镜像或命令行历史。

检查工具：

```powershell
dotnet --version
node --version
docker version
docker compose version
```

## 3. 构建镜像

```powershell
docker build --tag anex-gateway:local .
```

`Dockerfile` 包含三个阶段：

1. `backend-build`：还原依赖并发布 `linux-${TARGETARCH}` 自包含 `Anex.Gateway`。
2. `frontend-build`：使用锁文件执行 `npm ci`，构建 React 静态文件。
3. `runtime`：使用 .NET runtime-deps，复制后端与 `wwwroot`，以非 root 用户运行。

镜像只编译 Gateway 及其依赖，不把 `node_modules`、测试输出、数据库、密钥或开发配置复制进运行层。前端变量通过 build args 注入：

| Build arg | 默认值 | 说明 |
| --- | --- | --- |
| `VITE_API_BASE_URL` | 空 | 空值表示同源 API |
| `VITE_API_MODE` | `live` | 部署镜像连接 Gateway，而不是 mock API |
| `VITE_OIDC_CLIENT_ID` | `anex-web` | 公开客户端 ID，不是秘密 |
| `VITE_OIDC_REDIRECT_URI` | 空 | 默认使用浏览器 Origin 的 `/auth/callback` |
| `VITE_SIGNALR_URL` | 空 | Compose 默认注入 `/api/v1/realtime/dashboard` |
| `VITE_ENABLE_DEVELOPMENT_LOGIN` | 空 | 仅开发环境设为 `true` |

这些值会编译进静态文件，不能包含 Client Secret、Token 或供应商凭据。修改后必须重新构建镜像。

## 4. 配置环境

```powershell
Copy-Item scripts/anex.env.example .env
docker compose --env-file .env config --quiet
```

按 [配置参考](configuration-reference.md) 填写环境变量。`.env` 已被根 `.gitignore` 忽略；生产环境优先使用部署平台 Secret 注入，限制 `.env` 文件权限，并在轮换后删除旧副本。

不要将秘密作为 `docker build --build-arg` 传入。镜像标签建议使用不可变版本或镜像 digest，避免升级时意外复用旧镜像。

## 5. SQLite 最小部署

默认配置：

```dotenv
ANEX_DATABASE_PROVIDER=Sqlite
ANEX_DATABASE_CONNECTION_STRING="Data Source=/data/anex.db"
ANEX_BIND_ADDRESS=127.0.0.1
ANEX_HTTP_PORT=8080
```

镜像自身也默认使用 `Database:Provider=Sqlite`、转义后的 `Data Source=/data/anex.db` 连接字符串和 `/data/keys` 密钥目录，因此 Production 下 plain `docker run` 无需 Compose 即可启动。

启动：

```powershell
docker compose up -d
docker compose ps
docker compose logs --tail 200 gateway
```

数据位于 `anex-data` 命名卷：

- `/data/anex.db`：SQLite 数据库。
- `/data/anex.db-wal`、`/data/anex.db-shm`：运行期 WAL/SHM 文件。
- `/data/keys`：Data Protection 密钥环。

SQLite 必须保持单实例写入。不要为同一个 SQLite 文件启动多个 Gateway 副本，也不要用它验证生产并发行为。Gateway 启动初始化会应用迁移，并执行 `PRAGMA journal_mode=WAL`、`PRAGMA foreign_keys=ON` 和 `PRAGMA busy_timeout=5000`。

Production 必须保持 `Auth:DevelopmentIdentitiesEnabled=false`。Development 的种子数据、开发登录和 `/mock/v1/*` 不得用于生产。

## 6. 数据库迁移

迁移必须使用与 `Database:Provider` 匹配的迁移集。设计基线要求同时维护 SQLite 和 PostgreSQL 迁移；不允许在业务代码中编写 Provider 专属 SQL。

### 6.1 使用脚本

```powershell
# SQLite，默认连接当前目录的 anex.db
pwsh -NoLogo -NoProfile -File scripts/migrate.ps1 -Provider Sqlite

# SQLite 自定义文件
pwsh -NoLogo -NoProfile -File scripts/migrate.ps1 -Provider Sqlite -ConnectionString "Data Source=./anex.db"

# PostgreSQL：通过当前进程环境提供连接字符串，避免把密码写进命令历史
$env:Database__ConnectionString = "Host=db;Port=5432;Database=anex;Username=anex;Password=<password>"
pwsh -NoLogo -NoProfile -File scripts/migrate.ps1 -Provider Postgres -ConnectionString $env:Database__ConnectionString
Remove-Item Env:Database__ConnectionString
```

脚本读取 `Microsoft.EntityFrameworkCore.Design` 的版本并安装匹配的 `dotnet-ef`，然后执行：

```powershell
dotnet ef database update `
  --project src/backend/Anex.Infrastructure `
  --startup-project src/backend/Anex.Gateway `
  --context AnexDbContext
```

### 6.2 容器数据库

Compose 的 SQLite 数据在命名卷中，宿主机的相对路径不等于容器内 `/data/anex.db`。当前 `Database:AutoMigrate=true` 时，Gateway 启动流程会应用对应 Provider 的 EF Core 迁移；生产也可在维护窗口用 `scripts/migrate.ps1` 显式执行。

不要将宿主目录误挂载到容器后直接运行 SQLite 迁移。验收时应检查迁移日志和 `__EFMigrationsHistory`，不能只以“容器已启动”代替“迁移已应用”。

## 7. PostgreSQL 切换

在 `.env` 中设置：

```dotenv
ANEX_DATABASE_PROVIDER=Postgres
ANEX_DATABASE_CONNECTION_STRING="Host=postgres;Port=5432;Database=anex;Username=anex;Password=<same-password>"
POSTGRES_DB=anex
POSTGRES_USER=anex
POSTGRES_PASSWORD=<same-password>
```

启动数据库并等待健康：

```powershell
docker compose --profile postgres up -d postgres
docker compose --profile postgres ps
```

应用 PostgreSQL 基线迁移后启动 Gateway：

```powershell
pwsh -NoLogo -NoProfile -File scripts/migrate.ps1 -Provider Postgres -ConnectionString $env:Database__ConnectionString
docker compose --profile postgres up -d gateway
```

切换检查：

- `Database:Provider=Postgres`，连接字符串指向 `postgres` 服务。
- Hangfire、Outbox、审计和用量表使用同一个 PostgreSQL 数据库。
- EF Core 迁移历史与当前应用版本匹配。
- PostgreSQL 初始化会配置 JSONB 列、`AuditLogs`/`UsageEvents` 的 GIN 全文索引，以及 `UsageEvents`、`AuditLogs`、`AuditArchivePartitions` 的月度分区。
- 连接池、只读副本和高可用配置由部署平台提供，不能通过单实例 Compose 自动获得。

SQLite 与 PostgreSQL 之间没有自动数据转换。按 [备份与恢复手册](backup-restore.md) 导出、转换、校验后导入，并在切换前完成回滚演练。

## 8. TLS 与反向代理

生产环境只暴露反向代理的 HTTPS 入口，Gateway 的 8080 端口绑定回环或受控网络。Nginx 示例：

```nginx
map $http_upgrade $connection_upgrade {
    default upgrade;
    ''     close;
}

server {
    listen 443 ssl;
    server_name anex.corp.example;

    ssl_certificate     /etc/nginx/certs/anex.crt;
    ssl_certificate_key /etc/nginx/certs/anex.key;

    location / {
        proxy_pass http://127.0.0.1:8080;
        proxy_http_version 1.1;
        proxy_set_header Host $host;
        proxy_set_header X-Forwarded-Proto $scheme;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header Upgrade $http_upgrade;
        proxy_set_header Connection $connection_upgrade;
        proxy_buffering off;
        proxy_read_timeout 300s;
    }
}
```

Gateway 必须只信任实际代理的 Forwarded Headers，不能直接信任任意客户端伪造的头。SSE 和 SignalR 需要关闭响应缓冲并配置足够长的读取超时。

## 9. 健康检查与优雅停机

当前健康端点：

- `/health/live`：进程存活，不依赖数据库。
- `/health/ready`：进程可接收流量，检查关键依赖就绪状态。

Compose 和镜像默认检查 `/health/live`。就绪检查应用于负载均衡摘除流量；存活检查应用于容器重启。检查路径可通过 `ANEX_HEALTHCHECK_PATH` 调整，但必须与 Gateway 实际端点一致。

优雅停机：

```powershell
docker compose stop gateway
docker compose start gateway
```

容器使用 `SIGTERM`，`stop_grace_period=45s`，Gateway 关闭超时为 30 秒。停止时应停止接收新请求、取消或等待在途流式请求、停止 Hangfire/后台任务并关闭数据库连接。升级前先确认没有关键长连接；优雅停机不会保存原始提示词或响应。

## 10. 自包含后端发布

```powershell
pwsh -NoLogo -NoProfile -File scripts/publish-backend.ps1 -Rid linux-x64
python scripts/check-artifacts.py artifacts/publish/backend/linux-x64
```

脚本默认执行 `npm ci` 和前端构建，并将 `VITE_API_MODE` 设为 `live`。若已单独构建前端，可使用 `-SkipFrontendBuild`，但必须确保构建产物使用部署配置。同源部署建议设置 `VITE_SIGNALR_URL=/api/v1/realtime/dashboard`；当前前端不会仅凭空 `VITE_API_BASE_URL` 推导 SignalR 地址。

产物包含 Gateway 可执行文件、自包含运行时和 `wwwroot`。在目标主机使用 systemd、Windows Service 或企业进程管理器托管；日志输出到标准输出/标准错误，秘密通过平台 Secret 注入。发布产物不得包含 `appsettings.Development.json`、数据库、Data Protection 密钥或 `.env`。

## 11. 升级与回滚

1. 记录当前镜像、应用版本、数据库迁移 ID 和配置版本。
2. 备份数据库和 Data Protection 密钥，并验证备份可读取。
3. 在预生产环境执行新版本迁移和冒烟测试。
4. 停止 Gateway，应用兼容迁移，启动新镜像并等待健康。
5. 验证登录、模型列表、路由、SSE、SignalR 和后台任务。
6. 若应用回滚，先确认新迁移向后兼容；不兼容时按备份恢复或执行经过验证的前向修复。

禁止将旧应用直接连接到已升级且不兼容的数据库，也禁止用未经验证的 SQLite 文件覆盖 PostgreSQL。

## 12. 部署验收记录

| 检查 | 命令/方法 | 通过标准 |
| --- | --- | --- |
| 镜像构建 | `docker build --tag anex-gateway:local .` | 成功，无测试/数据库/密钥进入镜像 |
| Compose 配置 | `docker compose config --quiet` | SQLite 与 PostgreSQL profile 均可解析 |
| 数据迁移 | `scripts/migrate.ps1` | 迁移历史与目标 Provider 匹配 |
| API 契约 | `tests/contract/run-contract-tests.ps1` | Schemathesis GET examples/coverage 通过 |
| 存活/就绪 | `curl /health/live`、`curl /health/ready` | 返回预期健康状态 |
| 前端 | 浏览器打开 `/admin` 或 `/employee` | 静态文件和 SPA fallback 正常 |
| 认证 | 企业 IdP 登录、MFA、刷新、撤销 | 短期 Token 和会话行为符合设计 |
| 模型调用 | 受控模型请求 | 状态、Trace ID、Token/费用记录正确 |
| 优雅停机 | `docker compose stop gateway` | 45 秒内退出，日志无未处理异常 |
| 备份恢复 | 按备份手册执行一次恢复演练 | 数据完整、凭据可解密、健康检查通过 |

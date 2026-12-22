# Anex 运维手册

> 本手册覆盖当前实现的启停、巡检、迁移、认证、实时连接和故障处置。Windows/WSL 本地验证与需要在企业环境执行的外部验证分开记录，不把未执行项写成已通过。

## 1. 日常操作

### 1.1 启动

```powershell
docker compose config --quiet
docker compose up -d
docker compose ps
docker compose logs --tail 200 gateway
```

检查：

- Gateway 容器状态为 `running`，健康状态为 `healthy`。
- `/health/live` 返回成功；负载均衡场景同时检查 `/health/ready`。
- 启动日志没有配置校验、数据库迁移或 Data Protection 密钥错误。
- `Database:AutoMigrate=true` 时当前 Provider 迁移已应用；Production 不得开启 Development 身份或 Mock。
- 前端静态资源可访问，SPA 深链接可回退到 `index.html`。
- Web 登录后 `anex_refresh` 为 HttpOnly Cookie，Access Token 只在内存中使用。
- 同源部署已设置 `VITE_SIGNALR_URL=/api/v1/realtime/dashboard`，Hub 连接成功。
- 企业 IdP、数据库和至少一个受控上游模型可连通。

### 1.2 停止

```powershell
docker compose stop gateway
```

Compose 发送 `SIGTERM`，等待最多 45 秒；Gateway 的关闭超时为 30 秒。不要用 `docker kill` 处理正常停机，除非进程已失去响应。停止后检查日志中的请求取消、Hangfire 关闭和数据库关闭信息。

### 1.3 重启与状态

```powershell
docker compose restart gateway
docker compose ps
$containerId = docker compose ps -q gateway
docker inspect --format '{{.State.Health.Status}}' $containerId
```

### 1.4 日志

```powershell
docker compose logs --since 30m gateway
docker compose logs --tail 500 gateway
docker compose logs -f gateway
```

日志只应包含元数据、Trace ID 和脱敏错误。发现 Token、Authorization 头、Client Secret、数据库密码、供应商凭据、原始提示词或响应时：

1. 停止扩散，限制日志访问。
2. 按秘密事件轮换受影响凭据。
3. 清理/隔离含秘密的日志和制品。
4. 修复脱敏规则并补充回归测试。
5. 记录安全审计，不把秘密值复制到工单。

## 2. 巡检

### 每日

- 检查容器健康、磁盘空间、SQLite WAL 大小或 PostgreSQL 连接数。
- 检查 5xx、401/403、超时、熔断、配额拒绝和上游错误率。
- 检查 Hangfire 失败任务、Outbox 积压和通知失败。
- 检查 OpenAPI/Swagger 是否被反向代理正确限制；当前代码在所有环境映射这两个入口。
- 检查 Data Protection 密钥目录是否可读、是否有异常变更。
- 检查最近备份是否成功，并保留校验和。

### 每周

- 在预生产环境验证一次备份恢复。
- 检查证书、IdP Client Secret、数据库密码和供应商凭据到期计划。
- 检查 PostgreSQL 慢查询、索引和迁移状态。
- 检查未确认安全告警、审计归档和法律保全记录。
- 核对客户端发布版本和目标操作系统兼容性。

### 每月或变更前

- 审核角色、数据范围、模型授权、IP 控制和设备会话撤销。
- 验证配置发布/回滚流程和审计记录。
- 检查 `.env`、镜像标签和发布制品权限。
- 更新故障排查手册和演练记录。

## 3. 配置与发布

管理端配置变更应按“预览差异 → 校验 → 确认 → 发布 → 验证 → 必要时回滚”执行。高风险操作包括 DAG 发布、删除供应商、禁用账号、保留策略变更和权限调整。

环境变量/镜像变更步骤：

1. 记录当前镜像 digest、迁移 ID 和配置版本。
2. 备份数据库与 Data Protection 密钥。
3. 在预生产环境验证新配置和迁移。
4. 停止 Gateway，应用迁移，启动新版本。
5. 验证健康、登录、模型调用、SSE、SignalR 和后台任务。
6. 记录操作者、时间、结果和审计引用。

数据库迁移不兼容时禁止仅回滚应用。使用经过验证的前向修复或按备份恢复手册处理。

## 4. 数据库运维

### SQLite

- 保持单实例写入，不扩容为多个 Gateway 副本。
- 确认 WAL 和外键约束已启用。
- 使用 SQLite 在线 backup API 或停机冷备份，不直接复制正在写入的 `anex.db`。
- 定期执行 `PRAGMA integrity_check` 和 `PRAGMA foreign_key_check`。
- 关注 WAL 增长、磁盘满和 `database is locked`。

### PostgreSQL

- 使用连接池并监控活跃/空闲连接。
- 备份使用 `pg_dump`，恢复使用 `pg_restore`。
- 集成测试通过 PostgreSQL/Testcontainers 执行，不用 SQLite 代替并发验证。
- PostgreSQL Provider 已配置 JSONB 列、`AuditLogs.MetadataJson`/`UsageEvents.PayloadJson` 的 GIN 全文索引，以及 `UsageEvents`、`AuditLogs`、`AuditArchivePartitions` 的月度分区初始化。
- 只读副本、连接池调优和高可用仍由部署平台提供，不是 Provider 开关的自动结果。
- 执行 DDL 前记录迁移 ID、锁影响和回滚方案；新增月份分区应按初始化范围继续扩展。

详细步骤见 [备份与恢复手册](backup-restore.md)。

## 5. 秘密与证书轮换

- 秘密通过部署平台或受控环境注入，不进入镜像和前端构建。
- 轮换顺序：生成新值 → 部署并验证 → 撤销旧值 → 清理旧副本 → 记录审计。
- 不在命令行参数中传密码；使用进程环境或平台 Secret。
- TLS 证书由企业 PKI 或反向代理管理，监控到期时间。
- 供应商凭据只写不可读；替换后验证连接，不尝试读取明文。
- Data Protection 密钥必须保留以解密历史密文；泄露时同时轮转受影响的上游凭据。

## 6. 后台任务与实时连接

Hangfire 和 SignalR 与 Gateway 同进程运行，不单独部署 Worker。巡检时关注：

- 组织同步、models.dev 同步、健康检查、成本校准、配额刷新。
- 内容保留清理、告警升级、Outbox 投递和审计归档。
- SignalR 重连、断线补偿查询和前端 Query 失效。
- 任务幂等、重试上限、失败日志和并发控制。

反向代理必须支持 WebSocket/SSE，关闭相关响应缓冲，并配置足够的读取超时。不要在请求线程中执行长时间同步、清理或通知任务。

## 7. 常见故障处置

### Gateway 不健康

1. `docker compose ps` 查看状态。
2. `docker compose logs --tail 200 gateway` 查看启动异常。
3. 检查 `/health/live` 路径是否与 Gateway 端点一致。
4. 检查 8080 端口、数据库配置、迁移和密钥目录。
5. 不要通过关闭健康检查掩盖故障；确认镜像包含当前已映射 `/health/live` 的版本。

### 大量 401/403

- 401：检查 Token 有效期、签发方、受众、时钟和会话状态。
- 403：检查角色、组织数据范围、模型授权和网络策略。
- 刷新重放：撤销受影响会话并要求重新登录。
- 不把 Token 写入日志或工单；使用 Trace ID、`jti` 元数据和会话 ID 排查。

### 模型调用失败或 SSE 中断

- 检查上游健康、超时、熔断、配额和路由状态。
- 检查反向代理是否缓冲 SSE、WebSocket Upgrade 头和中途超时。
- 使用 Trace ID 关联网关、路由决策和上游错误。
- 不将原始提示词/响应复制到日志；只记录脱敏元数据。

### 磁盘或数据库压力

- 停止非必要写入，保留现场并执行备份。
- SQLite 检查 WAL/磁盘锁；PostgreSQL 检查连接、慢查询和锁等待。
- 按保留策略清理数据；法律保全优先于删除，零数据保留优先于普通安全内容保留。
- 不要直接删除 WAL/SHM 文件或手工截断审计表。

## 8. 事故响应

1. 确认影响范围、起始时间、Trace ID 和受影响身份/组织。
2. 限制入口、撤销会话或摘除异常上游，优先保护核心链路。
3. 保留脱敏证据和审计记录；不扩散秘密或原始内容。
4. 恢复服务并验证健康、认证和受控模型调用。
5. 记录根因、处置时间线、数据影响和改进项。
6. 更新故障排查与备份恢复演练记录。

## 9. 验证状态（前端更新至 2026-12-22）

| 环境 | 已执行 | 结果/边界 |
| --- | --- | --- |
| Windows | .NET Release `--warnaserror` build + format | 通过 |
| Windows | .NET 测试 | 136 个通过、1 个 PostgreSQL Testcontainers 跳过 |
| Windows | .NET 全量测试 | 175 个通过、1 个 PostgreSQL Testcontainers 跳过 |
| WSL Linux | .NET 全量测试 | 137 个通过，包含真实 PostgreSQL Testcontainers |
| Windows/WSL | .NET 过滤聚合行覆盖率 | 51.83%，通过 50% 门禁；`coverlet.runsettings` 排除 DTO records 和生成迁移 |
| Windows | 前端 lint、typecheck、build | 通过 |
| Windows | Vitest | 141 个测试通过；语句 83.33%、分支 68.18%、函数 77.56%、行 87.39% |
| Windows | Playwright E2E | 26 个通过 |
| Windows | Schemathesis GET examples/coverage | 103/103 GET 操作、2,748 个用例通过；仅有缺失 fixture 数据/限流警告 |
| CI/发布 | 六个客户端 RID | cross-publish 与制品扫描通过 |
| CI/发布 | NuGet/npm 审计 | 干净 |
| WSL Ubuntu | Docker Compose 配置 | 通过 |
| WSL Ubuntu | Docker 镜像 | 最终加固构建通过；Production 下 plain `docker run` 的 `/health/live`、`/health/ready`（含数据库检查）、SPA、OpenAPI 和 SQLite 备份/恢复（66 张表）冒烟通过 |
| 外部环境 | 真实 IdP、真实上游、macOS 运行时 | 未验证，必须由部署组织执行 |
| 范围外 | 签名安装包、自动更新 | 按 section 20 排除，不作为当前交付验证项 |

Playwright 当前使用前端开发服务器和受控 mock/fixture 数据；真实 IdP、Gateway、数据库或上游的端到端路径仍由部署环境补充验证。

## 10. 验收与演练记录

| 项目 | 需要记录 |
| --- | --- |
| 部署验收 | 日期、镜像 digest、配置版本、迁移 ID、检查结果 |
| 备份演练 | 备份时间、校验和、恢复环境、完整性检查、恢复耗时 |
| 故障演练 | 场景、影响范围、处置步骤、恢复验证、改进项 |
| 轮换演练 | 凭据类型、轮换时间、验证结果、旧凭据撤销状态 |
| 发布/回滚 | 版本、迁移兼容性、操作者、审计引用、回滚触发条件 |

RPO/RTO 由部署组织根据业务要求确定。单实例 SQLite/Compose 不提供自动高可用承诺。

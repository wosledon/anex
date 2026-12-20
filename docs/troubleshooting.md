# Anex 故障排查手册

> 先记录时间、环境、镜像/应用版本、Trace ID 和脱敏错误，再执行下列步骤。不得把 Token、密码、供应商凭据、原始提示词或响应粘贴到日志、工单或命令行。

## 1. 容器无法启动或健康检查失败

检查：

```powershell
docker compose ps
docker compose logs --tail 300 gateway
docker compose config
```

常见原因：

- 8080 端口冲突或 `ASPNETCORE_URLS` 配置错误。
- 环境变量层级键错误，例如使用了 `Database:Provider` 而不是 `Database__Provider`。
- 数据库不存在、连接失败或迁移未应用。
- Data Protection 密钥目录不可写。
- `/health/live` 未映射或 `ANEX_HEALTHCHECK_PATH` 与实际端点不一致。
- 镜像架构与宿主不匹配。

处理：

1. 修正配置或端口后重新创建容器，不只是重启旧容器。
2. 核对 Provider、连接字符串和迁移历史。
3. 检查 `/data` 卷权限和磁盘空间。
4. 确认运行镜像包含当前 Gateway；直接运行 DLL 时检查 `ASPNETCORE_CONTENTROOT` 是否指向 `src/backend/Anex.Gateway`。

## 2. 健康检查 404

`/health/live` 返回 404 表示路径不存在，不等于数据库故障。

- 查看 Gateway 实际 endpoint 映射；当前代码提供 `/health/live`、`/health/ready` 和 `/health`。
- 确认镜像包含最新代码，不是旧版本镜像。
- 确认 `.env` 的 `ANEX_HEALTHCHECK_PATH` 没有拼写错误。
- 直接运行 publish DLL 时确认 content root 和 appsettings 已加载。
- 不要删除健康检查来让容器显示正常。

## 3. 前端显示 mock 数据或 API 请求失败

当前前端通过 `VITE_API_MODE` 决定是否使用 mock API：

```powershell
$env:VITE_API_MODE = "live"
$env:VITE_API_BASE_URL = "http://localhost:5022"
npm run dev --prefix src/frontend
```

容器镜像默认以 `live` 构建。若修改了 `ANEX_FRONTEND_API_MODE`、`ANEX_PUBLIC_API_BASE_URL`、`ANEX_SIGNALR_URL` 或 OIDC build args，必须重新构建镜像：

```powershell
docker compose build gateway
docker compose up -d gateway
```

检查浏览器 Network：

- 请求是否发往正确 Gateway。
- 是否同源，是否需要 CORS。
- 状态码是 401、403、404 还是 5xx。
- 响应是否包含 `X-Trace-Id`。
- 同源部署是否设置 `VITE_SIGNALR_URL=/api/v1/realtime/dashboard`；当前前端不会仅凭空 API 基地址建立 Hub 连接。
- Development 登录按钮是否由 `VITE_ENABLE_DEVELOPMENT_LOGIN=true` 开启，且 Gateway 已开启 `Auth:DevelopmentIdentitiesEnabled`。

Web 登录凭据通过 `anex_refresh` HttpOnly Cookie 刷新；不要在开发者工具中找不到 Cookie 就改用明文 localStorage 保存 Refresh Token。不要通过把真实 Token 写入前端环境变量来解决认证问题。

## 4. 登录回调或 Token 刷新失败

检查：

- IdP Authority、Client ID、Client Secret 和回调 URI 是否完全一致。
- 回调地址是否可通过员工浏览器访问，Deep Link/回环端口是否占用。
- 服务器和客户端时钟是否同步。
- Token 受众、签发方和 scope 是否正确。
- 员工、设备、会话是否被撤销或禁用。
- Refresh Token 是否已被使用；重放会撤销整个会话。

处理：

1. 使用 `anex doctor` 和脱敏日志定位失败阶段。
2. 修正 IdP 配置后重新登录。
3. 会话被撤销时要求重新完成 SSO/MFA，不要尝试恢复旧 Refresh Token。
4. 不在日志中输出 Token 或授权码。

## 5. 401 与 403 的处理区别

| 状态 | 含义 | 处理 |
| --- | --- | --- |
| 401 | 未认证、Token 无效/过期、会话失效 | 检查签发方、受众、时钟、会话并刷新或重新登录 |
| 403 | 已认证但角色、数据范围或字段权限不足 | 检查组织、角色、模型授权和网络策略，不反复重试 |

使用 `traceId`、`sessionId`、`jti` 和组织节点元数据排查，不复制 Token 明文。

## 6. SQLite `database is locked` 或 WAL 增长

SQLite 只支持单进程写入。

- 确认没有多个 Gateway 实例共享同一个 SQLite 文件。
- 检查长事务、后台批量写入和磁盘空间。
- 确认 WAL 和外键约束已启用。
- 不要删除正在使用的 `-wal`/`-shm` 文件。
- 高并发场景切换 PostgreSQL，并按迁移手册导入数据。

恢复前执行在线 backup 或冷备份，再处理锁和磁盘问题。

## 7. PostgreSQL 连接失败

检查：

```powershell
docker compose --profile postgres ps
docker compose --profile postgres logs postgres
```

- `POSTGRES_PASSWORD` 是否已设置，且与连接字符串一致。
- Gateway 是否连接 `Host=postgres`，而不是 `localhost`。
- PostgreSQL 是否已启动并健康。
- 数据库/用户是否存在，连接数是否耗尽。
- 是否应用了 PostgreSQL 基线迁移。
- JSONB、全文索引和月度分区初始化是否成功；检查 `pg_class`、`pg_indexes` 和 `pg_inherits`。

密码包含特殊字符时，按连接字符串规则转义，不要把密码贴到工单。

## 8. 迁移失败

- 使用 `scripts/migrate.ps1`，确保 EF 工具版本与 Infrastructure 包版本一致。
- 确认 `Database__Provider` 与迁移集匹配。
- 检查启动项目能否加载目标配置。
- 查看是否存在待应用迁移、迁移快照冲突或 Provider 专属 SQL。
- 失败后先备份现场，再修复迁移或前向迁移；不要手工修改 `__EFMigrationsHistory`。

仓库同时提供 SQLite/Postgres 迁移；脚本失败时应检查 Provider、设计时工厂、连接字符串和具体迁移错误，不应以创建空文件数据库代替迁移。

## 9. Data Protection 密钥丢失或凭据无法解密

症状：启动后供应商凭据全部失效、解密异常或密钥环不存在。

- 检查 `/data/keys` 是否持久化、是否随备份恢复。
- 不要把密钥目录提交到 Git 或镜像。
- 从同一备份恢复密钥环和数据库。
- 密钥疑似泄露时，同时轮换受影响的上游凭据。
- 无法恢复密钥时，按供应商流程重新配置凭据；不要尝试绕过加密。

## 10. SSE 中断、SignalR 反复重连

- 反向代理必须使用 HTTP/1.1 和 WebSocket Upgrade 头。
- SSE 关闭响应缓冲，设置足够的读取超时。
- 检查上游超时、熔断、客户端取消和代理空闲超时。
- 确认 Gateway 与前端使用正确协议和路径。
- 同源部署检查 `VITE_SIGNALR_URL`，跨域部署检查 Cookie、CORS 和 WebSocket Upgrade。
- 使用 Trace ID 关联请求；不要记录原始流内容。

Nginx 关键配置：

```nginx
proxy_http_version 1.1;
proxy_set_header Upgrade $http_upgrade;
proxy_set_header Connection $connection_upgrade;
proxy_buffering off;
proxy_read_timeout 300s;
```

`$connection_upgrade` 的 `map` 定义见 [部署手册](deployment.md#8-tls-与反向代理)。

### ZCode 连接器返回 401

ZCode 使用每次连接器会话随机生成的凭据，并通过 `X-Anex-Connector-Key` 发送；不再使用静态 `anex-local`。连接器重启后旧凭据失效，因此：

1. 重新运行 `anex connect zcode`，更新本地 provider 配置。
2. 确认 ZCode 请求包含 `X-Anex-Connector-Key`，且值与本次连接器会话匹配。
3. 确认连接器仍在运行，且 ZCode Base URL 指向回环地址。
4. 不要把旧凭据或新凭据粘贴到日志、工单或共享配置。

如果仍返回 401，检查本地 provider 配置是否被其他工具覆盖，并重新生成配置。该凭据不是 Anex 身份 API Key 或供应商凭据。

## 11. CLI 无法保存凭证

- Windows：检查 Credential Manager/DPAPI 可用性。
- macOS：检查 Keychain 访问和授权。
- Linux：检查 Secret Service/libsecret 与桌面会话是否可用。
- 确认 `ANEX_CONFIG_DIR`、`ANEX_DATA_DIR` 指向可写目录。
- Refresh Token 不得回退到普通 JSON 文件。

凭据存储不可用时停止登录并提示用户修复系统凭据库，不要降级为明文存储。

## 12. 发布产物检查失败

```powershell
python scripts/check-artifacts.py artifacts/publish/cli/win-x64
```

常见原因：

- 输出目录包含 `node_modules`、`bin`、`obj` 或密钥目录。
- 包含 `.db`、`.pfx`、`.key`、`.pem` 或 `secrets.json`。
- 文本制品中出现内联密码、Client Secret、API Key 或 JWT。
- 输出目录为空或包含符号链接。

处理：清理发布目录后重新发布，修复秘密来源并轮换泄露凭据。不能通过放宽检查规则跳过分发门禁。

## 13. .NET 覆盖率门禁失败

```powershell
python scripts/check-coverage.py artifacts/coverage/dotnet --threshold 0.50
```

- 确认使用 `--settings coverlet.runsettings --collect:"XPlat Code Coverage"`。
- 确认生成 `coverage.cobertura.xml`。
- 默认检查过滤聚合行覆盖率 50%；如需逐程序集门禁，可显式传 `--assembly-threshold`。
- `coverlet.runsettings` 排除 DTO records 和生成迁移；最终过滤聚合行覆盖率为 51.83%。
- 前端使用 `npm run test -- --coverage`，门槛由 `vitest.config.ts` 定义：行/函数/语句 70%，分支 65%。
- 补充行为测试，不编写只复述常量或访问器的测试。

## 14. Playwright E2E 失败或无法启动

当前 Playwright 10 个 E2E 已通过。若后续失败：

- 安装 Chromium：`npx playwright install --with-deps chromium`。
- 检查 `playwright.config.ts` 的 webServer 端口和启动命令。
- 当前配置启动前端开发服务器，并使用受控 mock/fixture 数据；真实后端流程需要额外的测试服务/配置。
- 检查 `playwright-report` 和 `test-results`，不要上传含 Token 的 trace。

## 15. API 契约门禁失败

CI 的 `api-contract` job 使用 Development 登录和临时 SQLite 数据库运行 Schemathesis GET `examples,coverage`。常见失败：

- `200` 未在 OpenAPI 声明：补齐响应类型和 `ProducesResponseType` 元数据。
- `application/problem+json` 未声明：为错误响应声明 Problem Details media type。
- Gateway 未就绪：检查 `ASPNETCORE_CONTENTROOT`、CORS、临时数据库和 Development 身份开关。
- 脚本找不到 `schemathesis`：确认已安装 `tests/contract/requirements.txt`。

本地复现：

```powershell
python -m pip install -r tests/contract/requirements.txt
pwsh -NoLogo -NoProfile -File tests/contract/run-contract-tests.ps1 -BaseUrl http://127.0.0.1:5022
```

2026-12-20 最终结果为 103/103 GET 操作、2,748 个用例通过；仅有缺失 fixture 数据和限流相关警告。

## 16. 发现秘密

1. 立即限制访问并停止传播。
2. 轮换所有受影响 Token、密码、Client Secret 或供应商凭据。
3. 清理日志、制品、镜像和历史；不要仅删除当前文件。
4. 修复注入和脱敏路径，添加回归测试。
5. 重新运行 Gitleaks 和制品检查，记录安全事件。

## 17. 升级后出现问题

- 对比镜像 digest、配置版本和迁移 ID。
- 检查新迁移是否与旧应用兼容。
- 使用备份恢复或前向修复，不盲目回滚 schema。
- 验证登录、模型调用、SSE、SignalR 和后台任务。
- 把根因和恢复步骤补充到本手册与运维记录。

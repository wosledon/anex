# Anex 备份、恢复与数据迁移手册

> 备份必须同时覆盖业务数据库和 Data Protection 密钥环。只恢复数据库而没有原密钥，通常无法解密已保存的供应商凭据。本文命令以 Compose 默认项目名 `anex` 为例；自定义项目名时请替换卷和网络名称。

## 1. 备份范围

| 数据 | 位置 | 说明 |
| --- | --- | --- |
| SQLite | `/data/anex.db` 及 WAL/SHM | 业务数据、Hangfire、Outbox、审计和配置 |
| PostgreSQL | Compose `postgres` 服务中的 `anex` 数据库 | 生产目标数据库 |
| Data Protection 密钥 | `/data/keys` | 解密供应商凭据所必需 |
| 部署秘密 | 平台 Secret/受控 `.env` | 不写入普通备份包；按企业秘密管理流程保管 |
| 配置版本 | 数据库/管理端配置发布记录 | 与镜像版本一起记录 |

原始提示词和模型响应默认不保留；已注册资源和安全事件按各自保留策略处理。法律保全优先于到期删除，零数据保留优先于普通安全事件内容保留。

## 2. 备份策略

- 每日至少一次数据库备份；高写入环境按业务 RPO 增加频率。
- 配置变更、迁移、升级和凭据轮换前执行额外备份。
- 备份包加密存储，限制访问，保留校验和。
- 定期在隔离环境执行恢复演练，验证数据、密钥、登录和模型调用。
- 不在备份目录、镜像或版本库中保存明文秘密。

## 3. SQLite 在线备份

运行镜像包含 `sqlite3`。在线备份使用 SQLite backup API，避免直接复制正在写入的数据库文件。

```powershell
New-Item -ItemType Directory -Force -Path backups | Out-Null
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'

docker compose exec gateway sqlite3 /data/anex.db ".backup '/data/anex-$stamp.db'"
docker compose exec gateway sqlite3 "/data/anex-$stamp.db" "PRAGMA integrity_check;"
docker compose cp "gateway:/data/anex-$stamp.db" "backups/anex-$stamp.db"

docker compose exec gateway tar -czf "/data/keys-$stamp.tar.gz" -C /data keys
docker compose cp "gateway:/data/keys-$stamp.tar.gz" "backups/keys-$stamp.tar.gz"

Get-FileHash -Algorithm SHA256 "backups/anex-$stamp.db", "backups/keys-$stamp.tar.gz"
```

`PRAGMA integrity_check` 应返回 `ok`。检查通过后再删除卷中的临时备份：

```powershell
docker compose exec gateway rm "/data/anex-$stamp.db" "/data/keys-$stamp.tar.gz"
```

在线密钥快照适合日常备份；需要严格时间一致性时使用下面的冷备份。

## 4. SQLite 与密钥冷备份

推荐在升级、迁移和恢复演练前执行。

```powershell
New-Item -ItemType Directory -Force -Path backups | Out-Null
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$archive = "anex-data-$stamp.tar.gz"

docker compose stop gateway
docker compose run --rm --no-deps --entrypoint sh gateway -c "tar -czf /data/$archive -C /data ."
docker compose cp "gateway:/data/$archive" "backups/$archive"
docker compose run --rm --no-deps --entrypoint sh gateway -c "rm /data/$archive"
docker compose start gateway

Get-FileHash -Algorithm SHA256 "backups/$archive"
```

冷备份包含 SQLite 数据库、WAL/SHM 和 Data Protection 密钥，并保持停止期间的一致性。恢复前仍需重新验证备份包可读取。

## 5. PostgreSQL 备份

Compose 默认网络为 `anex_default`。先创建宿主 `backups` 目录，并通过当前进程环境提供密码；不要把密码放进命令行参数。

```powershell
New-Item -ItemType Directory -Force -Path backups | Out-Null
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$dump = "anex-$stamp.dump"
$env:PGPASSWORD = '<postgres-password>'

docker run --rm `
  --network anex_default `
  --env PGPASSWORD `
  --volume "${PWD}/backups:/backup" `
  postgres:17-alpine `
  pg_dump --host postgres --username anex --dbname anex --format custom --file "/backup/$dump"

Remove-Item Env:PGPASSWORD
Get-FileHash -Algorithm SHA256 "backups/$dump"
```

`pg_dump` 返回码必须为 0，且 `backups` 中生成了非空的 custom-format dump。恢复前可列出内容：

```powershell
docker run --rm --volume "${PWD}/backups:/backup" postgres:17-alpine pg_restore --list "/backup/$dump"
```

Data Protection 密钥仍使用第 3 或第 4 节单独备份。

## 6. SQLite 恢复

### 6.1 仅恢复数据库

1. 记录当前数据库和密钥状态，先做一份现场备份。
2. 停止 Gateway。
3. 将备份复制到 `/data`，检查完整性，再替换数据库。
4. 启动 Gateway，验证健康、登录和供应商凭据解密。

不要把包含 WAL 的旧数据库与不匹配的新 WAL/SHM 混用。推荐使用完整冷备份恢复整个 `/data`。

### 6.2 恢复完整数据目录

```powershell
docker compose stop gateway
$archive = 'anex-data-yyyyMMdd-HHmmss.tar.gz'

docker compose cp "backups/$archive" "gateway:/data/restore.tar.gz"
docker compose run --rm --no-deps --entrypoint sh gateway -c 'rm -rf /data/* /data/.[!.]* /data/..?* 2>/dev/null || true'
docker compose run --rm --no-deps --entrypoint sh gateway -c 'tar -xzf /data/restore.tar.gz -C /data'
docker compose run --rm --no-deps --entrypoint sh gateway -c 'rm /data/restore.tar.gz'

docker compose start gateway
docker compose ps
docker compose exec gateway sqlite3 /data/anex.db "PRAGMA integrity_check;"
docker compose exec gateway sqlite3 /data/anex.db "PRAGMA foreign_key_check;"
```

上面的清空命令只用于已确认备份可用的恢复卷，不得在生产未备份时执行。`foreign_key_check` 应无输出；`integrity_check` 应返回 `ok`。

## 7. PostgreSQL 恢复

恢复是破坏性操作。先在隔离数据库验证 dump，再安排维护窗口。

```powershell
docker compose --profile postgres stop gateway
$dump = 'anex-YYYYMMDD-HHMMSS.dump'
$env:PGPASSWORD = '<postgres-password>'

docker run --rm `
  --network anex_default `
  --env PGPASSWORD `
  --volume "${PWD}/backups:/backup" `
  postgres:17-alpine `
  pg_restore --host postgres --username anex --dbname anex --clean --if-exists --no-owner --exit-on-error "/backup/$dump"

Remove-Item Env:PGPASSWORD
docker compose --profile postgres start gateway
docker compose --profile postgres ps
```

`--clean --if-exists` 会删除 dump 中已有的对象。恢复后核对：

- 表数量、关键业务记录数和迁移历史。
- 外键、索引、序列和约束。
- Hangfire、Outbox、AuditLogs 和 UsageEvents 的写入。
- 登录、Token 轮转、模型调用和供应商凭据解密。
- 应用版本与数据库 schema 兼容。

## 8. 从 SQLite 迁移到 PostgreSQL

当前仓库不提供自动跨 Provider 数据转换器。SQLite 文件不能直接作为 PostgreSQL 数据库打开。推荐流程：

1. 对 SQLite 执行完整冷备份并验证 `integrity_check`。
2. 在目标 PostgreSQL 创建数据库和角色，应用 PostgreSQL 基线迁移。
3. 通过受支持的导出 API、ETL 或经过评审的迁移工具导出逻辑数据。
4. 按依赖顺序导入，保留主键、UTC 时间、币种、组织归属和审计引用。
5. 不导入 SQLite 的 EF Core 迁移历史；以 PostgreSQL 已应用的迁移历史为准。
6. 按表核对记录数、金额汇总、关键 ID 和抽样内容哈希。
7. 使用原 Data Protection 密钥验证加密凭据可解密。
8. 在维护窗口切换 `Database:Provider` 和连接字符串。
9. 执行登录、路由、SSE、SignalR、后台任务和备份恢复验证。
10. 保留原 SQLite 备份和回滚窗口，确认稳定后再按保留策略处置。

PostgreSQL 目标实现已包含 JSONB 列、`AuditLogs`/`UsageEvents` 全文索引和月度分区；数据迁移后应核对索引、分区父表和子分区数量，不能只核对业务表行数。

## 9. 恢复验证记录

### 9.1 2026-12-20 SQLite 冒烟验证

使用最终 Gateway 容器完成了一次真实 SQLite 备份/恢复冒烟：

- 备份与恢复均在最终 Gateway 容器环境中执行。
- 恢复后的数据库报告 66 张表。
- 恢复后的 Gateway 启动并达到健康状态。

该结果验证了当前 SQLite 备份/恢复流程可用；PostgreSQL 恢复、生产规模数据和 RPO/RTO 仍需单独演练。

### 9.2 记录字段

| 字段 | 记录内容 |
| --- | --- |
| 备份时间/类型 | SQLite 在线、SQLite 冷备份或 PostgreSQL custom dump |
| 应用版本/镜像 digest | 与备份同时记录 |
| 数据库迁移 ID | Provider 和最后迁移 |
| 备份 SHA-256 | `Get-FileHash` 结果 |
| 恢复环境 | 隔离实例/预生产/生产 |
| 完整性检查 | SQLite `integrity_check`、`foreign_key_check` 或 PostgreSQL 核对结果 |
| 功能验证 | 健康、登录、Token 轮转、模型调用、SSE、后台任务 |
| 密钥验证 | Data Protection 密钥存在，供应商凭据可解密 |
| 恢复耗时/RPO/RTO | 实测值与目标值 |
| 操作者/审计引用 | 日期、人员和审计 ID |

只有完成一次实际恢复演练，才能将该备份方案标记为已验证。

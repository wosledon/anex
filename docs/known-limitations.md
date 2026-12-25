# Anex 已知限制与后续路线

> 本文记录当前实现的已实现能力、验证缺口和部署边界。源码、OpenAPI、测试和运行验收仍在收尾，不能把“代码存在”写成“所有环境验证通过”。

## 1. 当前实现状态

Gateway 已实现：

- 完整管理、员工、认证、上下文/事件、模型兼容和辅助网关 API。
- OpenAI Chat Completions、OpenAI Responses、Anthropic Messages、Embeddings、Rerank 原生协议。
- 文件上传/查询/下载/删除、批处理提交/查询/取消/重试/结果下载、Token 计数。
- Web HttpOnly Refresh Cookie + 内存 Access Token、Development 登录、OIDC/PKCE、设备码、工作负载 Token。
- 多身份源认证支持配置多个 OIDC、飞书、钉钉入口；保留旧版单个 `Auth:Authority` 兼容配置。外部身份必须由平台管理员通过 API 显式绑定，不会按邮箱自动合并。
- 外部授权只使用身份源配置的 Scope；未配置时 OIDC 默认使用 `openid profile email`，飞书和钉钉使用各自适配器默认值。Anex 内部权限 Scope 不发送给外部身份源。空的默认身份源配置视为未设置，单身份源时自动选用该身份源。
- 设备授权必须由已登录的员工会话确认；设备令牌继承该会话经验证的认证时间和方式，不凭空声明 MFA。
- 浏览器提供设备代码确认页；未登录时先完成登录，用户须核对代码并主动确认，不能仅凭链接自动授权。
- 可选本地用户名/密码登录默认关闭；启用后由管理员为既有用户设置密码，使用 PBKDF2-SHA256、独立随机盐、失败锁定、限速和审计。Web 登录页按配置展示外部身份源和密码表单。
- 平台管理员可在管理端设置页新增、编辑、测试、启停和排序 OIDC、飞书、钉钉身份源；客户端秘密使用 Data Protection 加密且只写不可读。部署配置中的身份源在首次启动时导入数据库，之后以管理端配置为准；外部身份源支持租户/企业限制和 OIDC 声明映射。
- 本地密码尚无自助恢复渠道或本地 MFA。外部身份源已做适配，但真实租户/IdP 联调尚未验证。
- `/health/live`、`/health/ready`、`/health`、OpenAPI、Swagger UI、Hangfire Dashboard。
- 静态文件、SPA fallback、启动迁移、Serilog、可选 OTLP、SignalR 和 Hangfire 后台任务。
- SQLite/PostgreSQL 迁移；PostgreSQL JSONB、全文索引和月度分区初始化。

前端已实现管理端/员工端页面、live/mock API 模式、`en`/`zh-CN` 语言切换、SignalR 查询失效和 Development 登录入口。登录页支持多身份源选择及可配置的本地账号密码表单；Demo 按钮仅在 mock 模式展示。CLI/Desktop 授权码登录通过 Gateway 启动授权，可使用单个已配置身份源、配置 `Auth:DefaultProviderId`，或由 CLI 使用 `--provider`、客户端配置使用 `ProviderId` 指定身份源；CLI/Desktop 尚无交互式身份源选择界面。

这些能力表示代码和部分本地运行检查已经存在，不代表真实 IdP、上游、macOS 或生产高可用已验证。

### 1.1 买家验收覆盖

- 已使用真实 Gateway、临时 SQLite 和 Development 身份验证管理员登录、供应商/模型创建、路由保存/校验/发布，以及员工登录、模型中心、个人供应商/路由、用量和设备页面。
- 验收修复包括：SignalR 内存令牌协商、models.dev 预览崩溃、单路由版本隔离、路由保存/校验/发布的后端查询与导航加载、供应商区域和只写凭据保存、员工适配器越权请求管理端引用、DAG 空指标、用量指标真实性和关键操作确认。
- 演示模式会实际应用 models.dev 导入数据；真实上游调用、真实企业 IdP、生产 PostgreSQL 并发和生产高可用仍不在本地验收结论内。

## 2. 架构与部署限制

### SQLite

- 单实例写入，不适合多副本、高并发写和高可用。
- 复杂 JSON 查询、全文检索、分区和高并发报告应使用 PostgreSQL。
- SQLite 测试只能验证本地 schema 和基础行为，不能替代 PostgreSQL 并发/迁移测试。
- 数据卷必须持久化；容器重建不等于数据备份。

### 单进程模块化单体

- Hangfire、SignalR、Outbox 和后台任务复用 Gateway 进程；进程故障会同时影响 API 和后台任务。
- 多实例运行需要共享数据库、SignalR scale-out、Hangfire 协调、一致的限流/会话状态和共享 Data Protection 密钥。
- 遥测批次、资源使用记录及其 Outbox 通知在同一数据库事务提交；个人供应商探测失败仅更新健康状态，不永久停用路由，恢复健康后重新参与选路。
- 实际模型调用使用估算的输入和输出 Token 进行最低成本选路；个人路由只使用明确配置的主、备用模型，所选模型不可用时才尝试另一配置模型。
- 并发名额按实际尝试的供应商持有；流式请求在完成、取消或失败清理时释放。该限制仍只在当前进程内生效。
- 配额与预算在调用前通过数据库事务预留，完成或失败时按实际用量结算或释放；数据库并发冲突使用乐观并发与有限重试，预留过期由配额刷新任务释放或按已落库调用结算恢复。并发名额限流本身仍只在当前进程内生效。
- HR 同步发现组织名称差异时保留本地值并标记待确认；管理员可选择来源值或保留本地值，同一来源值与本地值的手动决定会在后续同步中保留。
- 更新个人供应商时原地保留已有模型报价 ID，移除的模型改为停用并自动停止引用它的个人路由；停用个人供应商也会立即停止其个人路由。
- 模型价格与个人模型报价支持缓存输入单价；调用记录按调用开始时的生效汇率锁定折算金额与缓存节省，成本报表、预算和金额配额按各自币种折算。缺少生效汇率时拒绝已定价模型调用，历史报表和额度查询会明确报错而不是把不同币种直接相加。
- `Cost:DefaultCurrency` 作为记账本位币；切换本位币前应为历史调用补齐跨本位币的历史汇率，否则涉及旧本位币的历史报表和预算换算会报告缺少汇率。
- 当前并发限制、熔断和幂等存储为进程内实现，不能直接声称多实例状态一致。
- Compose 单实例不提供自动故障转移、只读副本或跨区域容灾。

### PostgreSQL

- Provider 开关不会自动迁移 SQLite 数据。
- JSONB、全文索引和月度分区初始化已实现；新增月份分区、连接池调优、只读副本和高可用仍需运行验证。
- WSL Linux 全量测试已通过真实 PostgreSQL Testcontainers；生产并发和高可用仍需部署环境验证。
- 生产并发和 EF Core 查询验证必须使用 PostgreSQL，不用 SQLite 代替。

### 最小部署

- 不依赖 Collector、Redis、消息队列或 KMS，但也没有内置的高可用和集中秘密管理。
- 外部遥测默认关闭；启用 OTLP 需要企业提供兼容 Collector/端点。
- 生产 TLS 由反向代理或企业入口终止，Gateway 默认只提供 HTTP 监听。
- OpenAPI 和 Swagger UI 当前在所有环境映射，生产必须由代理/网关限制访问。

## 3. 安全与数据限制

- 默认不向员工、CLI 或桌面端下发长期 Anex 身份 API Key；仅支持按需创建的受限 API Key（仅保存哈希、可撤销、限制授权范围和有效期），CLI 和桌面端继续使用短期 Token 和轮转 Refresh Token。
- 供应商凭据丢失或 Data Protection 密钥丢失时，不能保证历史密文可恢复。
- 原始提示词和模型响应默认不保留；需要安全上下文时按字段权限、脱敏和保留策略处理。
- 零数据保留优先于普通安全事件内容保留；法律保全优先于到期删除。
- 日志脱敏和秘密扫描降低风险，但不能替代访问控制、凭据轮换和审计。
- 备份包含敏感业务数据，必须加密、限制访问并验证恢复流程。

## 4. 客户端交付限制

- 发布脚本生成自包含产物：CLI 优先单文件，Desktop 为自包含目录。
- 签名安装包和自动更新属于 section 20 排除范围，不作为当前交付或验证声明。
- 跨平台 `dotnet publish` 成功不等于目标系统运行成功；macOS 原生运行时本次未验证，Linux/Windows 原生冒烟仍需在构建通过后执行。
- Linux 凭据存储依赖 Secret Service/libsecret；无桌面会话的环境可能无法保存 Refresh Token。
- 本地连接器只允许回环监听，不能作为远程代理使用。
- ZCode 使用随机 per-session 连接器凭据和 `X-Anex-Connector-Key`，不再使用静态 `anex-local`；连接器重启后必须重新运行 `anex connect zcode`，本地 provider 配置也需按敏感文件保护。
- 工具未暴露 hooks、插件或事件 API 时，Anex 无法自动获得其工作区、SKILL、MCP 和审批上下文。

## 5. 测试与质量门禁限制

2026-12-22 最终快照：

| 检查 | 状态 |
| --- | --- |
| .NET Release `--warnaserror` build + changed-file format | Windows 通过 |
| Windows .NET 测试 | 175 个通过、1 个 PostgreSQL Testcontainers 跳过 |
| WSL Linux .NET 全量测试 | 137 个通过，包含真实 PostgreSQL Testcontainers |
| .NET 过滤聚合行覆盖率 | 55.08%，通过 50% 门禁；排除 DTO records 和生成迁移 |
| 前端 lint/typecheck/build | Windows 通过 |
| 前端 Vitest | 141 个测试通过；语句 83.33%、分支 68.18%、函数 77.56%、行 87.39% |
| Playwright E2E | 26 个通过 |
| Schemathesis | 103/103 GET 操作、2,748 个用例通过；仅有缺失 fixture 数据/限流警告 |
| 客户端发布 | 六个 RID 全部 cross-publish 并通过制品扫描 |
| NuGet/npm 审计 | 干净 |
| Docker | 最终加固镜像构建通过；Production 下 plain `docker run` 的存活/就绪（含数据库检查）、SPA、OpenAPI 和 SQLite 备份/恢复（66 张表）冒烟通过 |

Playwright 当前配置启动前端开发服务器，并使用受控 mock/fixture 数据。真实 IdP、Gateway、数据库或上游模型的端到端路径仍应由部署环境补充验证。安全扫描不替代人工威胁建模、渗透测试或企业合规审计。

## 6. 外部验证与范围边界

| 项目 | 状态 |
| --- | --- |
| 真实企业 IdP、MFA、回调 | 外部环境验证；本次未执行 |
| 真实模型供应商、SSE、计费 | 外部环境验证；本次未执行 |
| PostgreSQL Testcontainers | WSL Linux 全量测试已通过，包含真实 PostgreSQL |
| PostgreSQL 生产并发/高可用 | 仍由生产环境验证 |
| 六个客户端 RID | cross-publish 与制品扫描已通过 |
| macOS CLI/Desktop 原生运行时 | 外部环境验证；本次未执行 |
| Linux/Windows 客户端原生运行时 | 仍需逐系统原生冒烟 |
| 签名安装包、自动更新 | section 20 排除范围，不作为当前交付验证项 |

## 7. 后续路线

本节只收敛当前交付，不把阶段性后续演进清单当作当前范围或完成承诺：

| 方向 | 完成条件 |
| --- | --- |
| Gateway 部署闭环 | 配置绑定、健康端点、静态文件、迁移和优雅停机通过验收 |
| 质量门禁闭环 | .NET/前端构建、单元/API/E2E、覆盖率、秘密和依赖扫描已通过；最终 Docker 镜像冒烟已确认 |
| 数据库闭环 | SQLite 与 PostgreSQL 迁移、备份、恢复和切换演练有记录 |
| 客户端交付闭环 | 各 RID 产物在目标操作系统完成启动、登录和连接器冒烟测试 |
| 生产运维闭环 | TLS、秘密轮换、监控、备份和故障演练由部署组织验证 |

路线图不承诺具体版本或日期。任何新增基础设施或架构演进必须先证明瓶颈、更新设计文档并单独评审；每项完成时同步更新部署手册、测试和本文件。

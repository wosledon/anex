# Anex 实施 Checklist

> 状态：v1.0（section 20 除外已实现；验证记录见 README）
>
> 修改说明：2026-12-20 根据最终实现与安全审查结果更新。
>
> 目标：按照已确认的技术方案和功能清单，从零完成 Anex 管理端、员工端、模型网关、Anex CLI 和 Avalonia 桌面端。
>
> 使用方式：每个任务完成后勾选；每个阶段必须满足“阶段完成标准”才能进入下一阶段。

## 0. 优先级说明

| 优先级 | 含义 | 处理原则 |
| --- | --- | --- |
| P0 | MVP 必须完成 | 缺少则无法跑通核心业务闭环 |
| P1 | 第一阶段应完成 | 生产可用性和管理能力所需 |
| P2 | 后续演进 | 有明确收益时再做，不阻塞 MVP |

## 1. 全局规则

### 1.1 文档基线

- [x] 开发前阅读 `docs/technology-and-project-design.md`。
- [x] 开发前阅读 `docs/development-constraints.md`。
- [x] 管理端和员工端页面以 `docs/prototype-menu-and-page-inventory.md` 为准。
- [x] 后端需求以 `docs/enterprise-ai-gateway-features.md` 为准。
- [x] 员工授权、凭证、事件和审批以 `docs/employee-auth-and-telemetry-design.md` 为准。

### 1.2 技术基线

- [x] 前端使用 React + TypeScript + MUI + Vite。
- [x] 后端使用 .NET 11 + ASP.NET Core 11 + EF Core。
- [x] 数据库先使用 SQLite，PostgreSQL 通过 Provider 抽象切换。
- [x] Anex CLI 使用 .NET 11 + System.CommandLine。
- [x] Anex Desktop 使用 Avalonia 11 + Material.Avalonia。
- [x] 可观测性外部导出默认关闭。
- [x] 密钥管理使用 Data Protection + 系统凭据管理器，KMS/Vault 为可选适配。

### 1.3 范围控制

- [x] 不引入微服务、Kubernetes、消息集群、Redis 等额外基础设施。
- [x] 不实现模型训练、微调、完整 RAG、完整聊天应用。
- [x] 不实现工具审批引擎，只采集工具自身上报的审批事件。
- [x] 默认不向员工、CLI 或桌面端下发长期 Anex 身份 API Key。
- [x] 支持受限 API Key 认证（仅保存哈希、创建时显示一次、限制授权范围和有效期、可撤销、不能访问管理 API）。
- [x] 不实现模型体验场。
- [x] 不建设独立应用注册中心。

---

## 2. Phase 0：项目脚手架

### 2.1 解决方案和目录（P0）

- [x] 确认根目录 `LICENSE` 为 Apache License 2.0。
- [x] 新建源文件时添加 Apache 2.0 版权和许可头。
- [x] 创建 `src/shared/Anex.Core`。
- [x] 创建 `src/shared/Anex.Contracts`。
- [x] 创建 `src/shared/Anex.Protocol`。
- [x] 创建 `src/backend/Anex.Domain`。
- [x] 创建 `src/backend/Anex.Application`。
- [x] 创建 `src/backend/Anex.Infrastructure`。
- [x] 创建 `src/backend/Anex.Gateway`。
- [x] 创建 `src/client/Anex.Client.Core`。
- [x] 创建 `src/client/Anex.Cli`。
- [x] 创建 `src/client/Anex.Desktop`。
- [x] 创建 `src/frontend` React + TypeScript 项目。
- [x] 创建对应测试项目并加入 `Anex.slnx`。
- [x] 配置 `.editorconfig`、C#  analyzers、TS strict mode 和 ESLint/Prettier。

### 2.2 依赖方向（P0）

- [x] `Anex.Domain` 只依赖 `Anex.Core`。
- [x] `Anex.Application` 依赖 `Anex.Domain` 和 `Anex.Contracts`。
- [x] `Anex.Infrastructure` 实现应用/领域接口并依赖 `Anex.Protocol`。
- [x] `Anex.Gateway` 依赖 `Anex.Application`、`Anex.Infrastructure` 和 `Anex.Protocol`。
- [x] `Anex.Client.Core` 依赖 `Anex.Core`、`Anex.Contracts` 和 `Anex.Protocol`。
- [x] CLI 和 Desktop 只依赖 `Anex.Client.Core`。
- [x] 客户端不引用任何后端业务项目。
- [x] 共享层不引用后端、CLI 或 Avalonia 项目。

### 2.3 基础配置（P0）

- [x] 配置 `appsettings.json` 和 `appsettings.Development.json`。
- [x] 配置 SQLite 连接字符串和 `Database:Provider=Sqlite`。
- [x] 配置 User Secrets 开发密钥。
- [x] 配置 CORS、API 版本和 OpenAPI。
- [x] 配置全局异常处理、Problem Details 和 Trace ID 中间件。
- [x] 配置 Serilog 结构化日志和脱敏。
- [x] 配置 OpenTelemetry 开关，默认 `Enabled=false`。
- [x] 配置 Data Protection 密钥目录 `./keys`。
- [x] 将 `keys/`、`*.db`、`*.db-shm`、`*.db-wal` 加入 `.gitignore`。

**阶段完成标准：**

- `dotnet build Anex.slnx` 成功。
- `npm run build` 成功。
- 后端可启动并返回 OpenAPI 文档和健康检查。
- 前端可打开登录页占位页面。

---

## 3. Phase 1：共享层

### 3.1 Anex.Core（P0）

- [x] `TraceId` 生成、解析和传递。
- [x] `ApiVersion` 常量和版本校验。
- [x] 统一 `Result<T>` / `Result` 类型。
- [x] 可注入 `IClock` 和测试时钟。
- [x] 空值、分页、排序和筛选基础类型。
- [x] 不包含任何框架特定类型。

### 3.2 Anex.Contracts（P0）

- [x] 统一 API 请求/响应 DTO。
- [x] Problem Details 错误模型。
- [x] OIDC、设备流、Token 轮转和撤销 DTO。
- [x] 工作负载身份 DTO。
- [x] 供应商、模型、路由、资源、资产、成本、配额 DTO。
- [x] 使用事件信封和调用明细 DTO。
- [x] 本地连接器请求/响应 DTO。
- [x] OpenAI、OpenAI Responses、Anthropic Messages 兼容接口的核心类型。
- [x] SignalR 消息契约。
- [x] DTO 命名和 JSON 契约测试。

### 3.3 Anex.Protocol（P0）

- [x] HTTP Trace ID 头常量和读写。
- [x] JSON 命名策略和序列化配置。
- [x] SSE 事件读取和取消。
- [x] OpenAI Chat Completions 协议适配。
- [x] OpenAI Responses 协议适配。
- [x] Anthropic Messages 协议适配。
- [x] Embeddings 和 Rerank 协议适配。
- [x] 模型错误到 Problem Details 的映射。
- [x] 协议适配测试：正常、流式、错误和取消。

**阶段完成标准：**

- 共享层测试通过。
- 后端和客户端可引用共享层编译。
- OpenAPI 与共享 DTO 一致。
- 前端可通过 OpenAPI 生成 TypeScript 类型。

---

## 4. Phase 2：后端基础能力

### 4.1 数据库（P0）

- [x] 创建 `AnexDbContext`。
- [x] 注册 SQLite Provider。
- [x] 启用 SQLite 外键约束和 WAL。
- [x] 实现 Entity Configuration 和索引。
- [x] 实现初始迁移和开发种子数据。
- [x] 抽象 `IDatabaseProvider`，为 PostgreSQL 切换预留接口。
- [x] 禁止业务代码出现 Provider 专属 API。
- [x] 数据库文件和密钥目录不提交到仓库。

### 4.2 API 基础（P0）

- [x] 所有管理 API 使用 `/api/v1/admin/*`。
- [x] 所有员工 API 使用 `/api/v1/me/*`。
- [x] 认证 API 使用 `/api/v1/auth/*`。
- [x] 模型兼容接口使用 `/v1/*`。
- [x] 统一分页、筛选、排序和字段选择规范。
- [x] 统一错误响应和 Trace ID。
- [x] 统一 API 版本和弃用策略。
- [x] OpenAPI 文档可访问并生成前端类型。

### 4.3 配置、日志和可观测性（P0/P2）

- [x] 配置绑定和选项校验。
- [x] Serilog 基础日志常开。
- [x] 日志脱敏：Token、凭据、原始提示词和响应。
- [x] OpenTelemetry 默认关闭。
- [x] `Observability:Enabled=true` 时注册 OTLP Exporter。
- [x] 指标覆盖请求量、错误率、延迟、Token、成本和配额拒绝。
- [x] 不启用外部遥测时后端仍可独立运行。

**阶段完成标准：**

- SQLite 数据库可自动创建和迁移。
- 一个 health endpoint 可用。
- OpenAPI 可生成前端类型。
- 关闭 OpenTelemetry 时启动无额外依赖。

---

## 5. Phase 3：认证、组织与权限

### 5.1 员工认证（P0）

- [x] 对接企业 OIDC/SSO。
- [x] 实现授权码 + PKCE。
- [x] 实现设备码流程。
- [x] 实现浏览器回环回调，供 Anex Desktop 使用。
- [x] 外部企业 IdP 执行 MFA，Anex 只校验其返回的认证上下文。
- [x] 签发短期 JWT Access Token，默认 15 分钟。
- [x] 签发 Refresh Token，默认 8 小时且使用后轮转。
- [x] 实现 Refresh Token 重放检测。
- [x] 实现登出、撤销和账号禁用。
- [x] 实现设备会话和最近活动记录。
- [x] 实现工作负载身份签发、轮换和停用。
- [x] 实现 mTLS / 签名请求认证适配接口。
- [x] 配置多个 OIDC/企业 SSO、飞书、钉钉身份源；提供公开发现接口和按 Provider 隔离的授权事务。支持单身份源默认选择，多个身份源可配置 CLI/Desktop 默认项。
- [x] 实现 OIDC、飞书、钉钉服务端授权码适配器及稳定外部身份标识校验；真实租户/IdP 联调仍待完成。
- [x] 可选本地用户名/密码登录默认关闭；既有用户由平台管理员设置密码，使用 PBKDF2 哈希、限速、失败锁定和审计。
- [ ] 本地密码自助找回/重置渠道和本地 MFA；启用本地认证前需部署方确认恢复策略。
- [x] 实现平台管理员显式绑定/解绑外部 Subject 的 API，邮箱不用于自动合并。
- [ ] 邀请/已有会话自助绑定流程及身份冲突处置工作流。
- [x] 管理员身份源配置、测试、启停和排序 API 及设置页面；部署配置首次启动导入持久化，Client Secret 加密且只写不可读，支持租户限制和 OIDC 声明映射。
- [x] 登录页按发现结果动态展示身份源和本地密码表单，无配置时提示管理员；API 集成测试已覆盖密码登录和管理员身份绑定。
- [ ] 浏览器端到端认证测试及真实 OIDC/飞书/钉钉 IdP 联调。

### 5.2 组织与用户（P0）

- [x] 组织树实体和 API。
- [x] 组织节点新增、编辑、移动、停用、删除；根节点及仍有子节点、成员或引用对象的节点受删除保护。
- [x] 组织层级汇总和资源归属。
- [x] 组织 API 同步任务。
- [x] 同步冲突策略。
- [x] 组织调整迁移预览和执行。
- [x] 组织变更审计。
- [x] 用户搜索、筛选、导出。
- [x] 用户新增、编辑、删除、启用、禁用；删除时清理 API Key、数据范围和模型授权并保留管理员与工作负载保护。
- [x] 组织树与用户管理完整增删改查交互（HR/组织 API 同步仍由独立同步流程管理）。
- [x] 全局编辑模态框使用共享响应式宽度等级、可滚动内容区和固定操作区。
- [x] HR 离职同步自动禁用账号并停用个人路由/凭据。

### 5.3 权限（P0）

- [x] RBAC 角色和权限矩阵。
- [x] 预置平台管理员、组织管理员、节点管理员、安全审计人员、员工、开发者/工作负载所有者。
- [x] 数据范围：全企业、组织节点、本人、工作负载身份、自定义范围。
- [x] 模型访问授权。
- [x] IP 与网络访问控制。
- [x] 管理操作二次确认。
- [x] 权限变更审计。
- [x] 所有 API 执行后端权限校验。

**阶段完成标准：**

- 员工可登录、续期、登出和撤销设备。
- 组织管理员只能访问授权范围。
- 平台管理员可管理全企业。
- 工作负载身份可独立调用网关。
- 越权 API 返回 403 并记录审计。

---

## 6. Phase 4：供应商与模型

### 6.1 企业供应商（P0）

- [x] 供应商 CRUD 和分组视图。
- [x] OpenAI 兼容、OpenAI Responses、Anthropic Messages 协议。
- [x] Endpoint、区域、认证方式配置。
- [x] 多凭据管理。
- [x] 凭据使用 Data Protection 加密或 Vault/KMS 引用。
- [x] 凭据访问和变更审计。
- [x] 供应商连接测试。
- [x] 模型能力校验。
- [x] 供应商健康检查。
- [x] 模型和价格变更通知。
- [x] 协议边界：不互转、不支持任意私有协议。

### 6.2 模型（P0）

- [x] 模型 CRUD、上下架和分组展示。
- [x] 逻辑模型名和实际模型 ID 映射。
- [x] 模型编码唯一约束按供应商隔离，允许跨供应商复用同一上游模型 ID。
- [x] 模型别名和版本。
- [x] 模型能力：文本、多模态、工具调用、结构化输出、Embedding、Rerank。
- [x] 上下文长度配置。
- [x] 输入、输出价格和币种。
- [x] 模型健康状态和错误率。
- [x] models.dev 手动和定时同步。
- [x] 添加供应商与模型默认使用 models.dev 选择器，自动填充连接和模型元数据。
- [x] models.dev 预览支持供应商/模型筛选、搜索、分页和按选择导入。
- [x] 自定义配置优先于 models.dev 模板。
- [x] 模型变更审计。

**阶段完成标准：**

- 可添加企业供应商和模型并测试连接。
- 模型可被路由 DAG 引用。
- 凭据不明文落库、不出现在日志。
- models.dev 同步可重复执行且幂等。

---

## 7. Phase 5：路由 DAG 与可靠性

### 7.1 企业路由（P0）

- [x] 路由定义、版本和发布状态。
- [x] DAG 节点：网关、对外模型、策略/条件、供应商/实际模型。
- [x] DAG 边：权重、优先级、组织条件、请求标签条件、故障转移链。
- [x] 添加、编辑、删除和选择节点。
- [x] 自动布局和缩放。
- [x] DAG 内部 KPI 和可靠性浮层。
- [x] DAG 校验：无环、权重合法、引用完整、上游健康。
- [x] 发布、回滚和审计。
- [x] 路由模拟器：模型、组织、请求标签、命中路径和最终上游。
- [x] 路由决策可解释记录。

### 7.2 可靠性（P0）

- [x] 自动重试，仅对可安全重试请求生效。
- [x] 连接、首 Token 和总超时。
- [x] 熔断和异常上游摘除。
- [x] 健康检查和自动摘除。
- [x] 背压、并发限制和快速失败。
- [x] 优雅降级：备用 → 缓存 → 错误。
- [x] 亲和性路由。
- [x] 调用方无感知。
- [x] 可靠性指标和告警接入。

**阶段完成标准：**

- 管理端可编辑并发布企业路由 DAG。
- 模型请求按 DAG 命中路径执行。
- 故障转移、重试、熔断和降级可验证。
- 路由模拟结果与真实执行结果一致。

---

## 8. Phase 6：模型网关与调用分析

### 8.1 兼容接口（P0）

- [x] `/v1/models`。
- [x] `/v1/chat/completions`。
- [x] `/v1/responses`。
- [x] `/v1/messages`。
- [x] `/v1/embeddings`。
- [x] `/v1/rerank`。
- [x] SSE 流式输出。
- [x] 非流式 JSON。
- [x] 请求取消。
- [x] 统一错误结构和 `X-Trace-Id`。
- [x] OpenAI、Anthropic 原生协议兼容测试。

### 8.2 调用分析（P0）

- [x] 请求明细：时间、员工/工作负载、组织/服务归属、模型、供应商、状态、Token、费用、延迟、Trace ID。
- [x] 失败分析。
- [x] 慢请求分析。
- [x] 模型使用分析。
- [x] 组合筛选：时间、组织、模型、供应商、状态、Trace ID。
- [x] 从请求下钻路由决策、安全事件和审计记录。
- [x] 权限：平台管理员全企业、组织管理员本组织、员工本人、开发者自己的工作负载。
- [x] 工作负载调用使用独立服务日志，不套用员工事件信封。

**阶段完成标准：**

- 三类模型协议可调用。
- 每次调用可关联 Trace ID、Token、费用和状态。
- 调用分析权限矩阵生效。
- 流式响应、取消和错误处理通过兼容性测试。

---

## 9. Phase 7：使用事件与智能体资源

### 9.1 使用事件（P0）

- [x] 事件信封和 Schema 版本。
- [x] 会话开始/结束、上下文心跳/变化。
- [x] `prompt.used`、`skill.invoked`、`tool.*`、`mcp.*`、`model.*`、`security.triggered`。
- [x] 已注册/未注册提示词和 SKILL 记录规则。
- [x] 工具和 MCP 参数摘要/哈希规则。
- [x] 批量上报、幂等、重试和离线补传。
- [x] 工具审批事件采集，Anex 不参与决策。
- [x] MCP Server 和工具目录。

### 9.2 智能体资源管理（P0）

- [x] 提示词库和系统提示词策略。
- [x] SKILL 注册中心。
- [x] 工具注册中心、访问策略和调用配额。
- [x] MCP 注册、授权和审计范围。
- [x] 智能体路由和预算。
- [x] 对话状态和上下文压缩策略。
- [x] 资源搜索、筛选、导出和变更审计。
- [x] 资源权限：平台管理员、组织管理员、资源负责人。

### 9.3 智能体资产（P0）

- [x] 使用洞察和自动观测目录。
- [x] 自动去重、分类和归属候选推断。
- [x] 资产候选评分：跨组织使用、频次、成功率、延迟、成本、复用潜力。
- [x] 重复建设、低成功率、高成本、复用机会分析。
- [x] 转为企业资产流程。
- [x] 企业资产目录、负责人、资源 ID + 版本、共享范围、生命周期。
- [x] 资产生命周期：启用、停用、迁移、归档、删除。
- [x] 资产内容权限和变更审计。

**阶段完成标准：**

- 员工使用事件可自动生成观测记录。
- 资源注册、授权、配额和发布可管理。
- 观测条目可资产化并保留追溯关系。
- 资产版本以资源管理为准。

---

## 10. Phase 8：成本、预算与配额

### 10.1 成本（P0）

- [x] 用量和 Token 统计。
- [x] 实时价格和币种。
- [x] 汇率配置和历史汇率锁定。
- [x] 实时成本估算。
- [x] 供应商实时计费校准。
- [x] 组织成本分布和趋势。
- [x] 费用分摊规则和导出。
- [x] 高成本模型和异常增长分析。
- [x] 成本报表导出。

### 10.2 预算与配额（P0）

- [x] 组织预算配置和使用率。
- [x] 个人 Token 配额。
- [x] 请求限流。
- [x] Token 限流。
- [x] 并发限制。
- [x] 调用次数配额和周期。
- [x] 超额策略：拒绝、排队、降级、只读、通知后放行。
- [x] 默认不自动放行。
- [x] 预算阈值、预测超支和告警接入。
- [x] 配额使用情况和剩余量查询。

**阶段完成标准：**

- 每次调用可估算成本并归集到组织。
- 配额和限流可在调用前阻断。
- 预算超限和异常增长可触发告警。
- 员工端可查看个人配额和组织预算剩余。

---

## 11. Phase 9：安全、审计与告警

### 11.1 安全（P0）

- [x] TLS 和服务间 mTLS 支持。
- [x] 敏感信息识别和脱敏。
- [x] 内容安全检测。
- [x] 提示词注入防护。
- [x] 工具调用控制和参数校验。
- [x] 输出合规校验。
- [x] 数据分类分级。
- [x] 数据出口控制。
- [x] 供应商数据政策。
- [x] 零数据保留模式。
- [x] 内容记录策略。
- [x] 内容保留、删除和法律保全。
- [x] 安全事件管理、风险等级和处置。
- [x] 安全事件上下文字段权限。

### 11.2 审计（P0）

- [x] 登录、凭证轮转、授权变更、会话撤销、配置变更和资产变更审计。
- [x] 工具审批事件审计。
- [x] 只写存储、签名、校验和、归档和保留期限。
- [x] 组合筛选：人员、时间、资源、操作类型、结果。
- [x] 权限：平台管理员全量、组织管理员本组织、安全人员授权范围。
- [x] 导出审计日志。

### 11.3 告警中心（P0）

- [x] 统一承载运行、成本、安全、模型四类告警。
- [x] 告警规则：指标、阈值、持续时间、影响范围、严重级别。
- [x] 通知渠道：邮件、Webhook、Slack、Teams、飞书、企业微信。
- [x] 告警接收人：员工、组织负责人、安全人员、工作负载负责人。
- [x] 告警确认、处理、关闭和转交。
- [x] 告警抑制：维护窗口、重复合并、静默策略。
- [x] 告警升级。
- [x] 安全告警可跳转安全中心处置。
- [x] 告警权限和组织数据范围。

**阶段完成标准：**

- 安全事件可发现、溯源、处置和审计。
- 审计日志不可篡改且可按权限查询。
- 所有四类告警可统一进入告警中心。
- 告警通知、确认、抑制和升级可验证。

---

## 12. Phase 10：管理端前端

### 12.1 基础（P0）

- [x] 建立 `src/components/ui` 基础组件体系。
- [x] 建立 `src/theme` MUI 主题和设计令牌。
- [x] 实现 `AppTextField`、`AppSelect`、`AppDatePicker`、`AppSwitch`、`AppRadioGroup`、`AppCheckboxGroup`、`AppButton`、`AppDataGrid`。
- [x] 所有输入控件尺寸、颜色、圆角、焦点、错误和禁用状态由基础组件管理。
- [x] 页面禁止直接使用原生表单控件或 MUI 表单控件。
- [x] 页面禁止硬编码主题颜色、间距、圆角和字体。
- [x] 接入 TanStack Query、React Router、SignalR、Zod 和 OpenAPI 生成类型。

### 12.2 页面（P0/P1）

- [x] 管理端布局、侧栏、顶栏和权限路由。
- [x] 运行总览：时间范围、KPI、趋势、上游分布、审批事件概览、组织活跃度。
- [x] 调用分析：明细、失败、慢请求、模型使用、筛选、下钻。
- [x] 供应商与模型：分组、配置、导入、测试、健康、通知、上下架。
- [x] 路由 DAG：节点、边、权重、组织条件、故障转移、校验、发布、模拟。
- [x] 组织与用户：组织树、节点详情、同步、迁移、审计、用户管理。
- [x] 权限与访问控制：RBAC、数据范围、模型授权、IP 控制、工作负载身份。
- [x] 登录与设备：客户端状态、会话、授权范围、到期时间、撤销、凭证指标。
- [x] 智能体资产：使用洞察、候选、企业资产、资产化、生命周期。
- [x] 智能体资源管理：提示词、SKILL、工具、MCP、智能体路由和预算。
- [x] 成本与预算：预算、趋势、币种、汇率、分摊、洞察、报表。
- [x] 配额与限流：请求、Token、并发、配额、超额策略。
- [x] 安全与合规：策略、事件、数据分类、出口、保留、删除、法律保全、合规报告。
- [x] 告警中心：规则、事件、通知、确认、抑制、升级。
- [x] 审计日志：筛选、详情、下钻、导出。
- [x] 开发者门户：客户端指南、Anex CLI 命令、API 文档、模型目录、在线测试、工作负载配额和调用明细。
- [x] 系统设置：组织同步、环境、通知、保留、密钥管理配置。
- [x] 配置与发布：版本、差异、校验、灰度、确认、回滚、运行模式、诊断。

**阶段完成标准：**

- 管理端所有 P0 页面可用。
- 所有页面复用基础 UI 组件，无平行输入组件。
- 所有 API 权限和后端一致。
- SignalR 实时刷新指标、告警和 DAG。
- Playwright 覆盖关键管理流程。

---

## 13. Phase 11：员工端前端

### 13.1 基础（P0）

- [x] 建立员工端独立布局和导航。
- [x] 复用管理端基础 UI 组件和主题。
- [x] 路由守卫限制为员工本人数据。
- [x] 接入员工 API、SignalR 和 OpenAPI 生成类型。

### 13.2 登录与页面（P0）

- [x] 当前 OIDC/公司 SSO 登录页。
- [x] SSO / MFA / 授权确认流程。
- [x] 概览：会话、工作区、Token、成本、模型、最近活动。
- [x] 模型中心：公司模型搜索、筛选、能力、状态、成功率、延迟、使用和测试。
- [x] 个人路由 DAG：模型、策略、供应商、主备用、新建、编辑、启停、删除。
- [x] 供应商配置：企业默认供应商、个人供应商、Endpoint、协议、凭据、模型、价格、健康、数据政策。
- [x] 使用记录：模型/工具/MCP/审批事件、筛选、Trace ID、资源详情、导出。
- [x] 配额与费用：个人 Token、组织预算、账期、模型费用分布。
- [x] 登录设备：会话、客户端、位置、最近活动、退出其他设备。
- [x] 接入与帮助：Anex Desktop、Anex CLI、Code CLI、桌面 Agent、IDE、ZCode 和 FAQ。

### 13.3 员工端边界（P0）

- [x] 不展示公司路由、上游供应商明细、组织路由策略、公司调用量和公司成本。
- [x] 企业默认供应商不展示真实 Endpoint 和凭据。
- [x] 个人供应商凭据只写不可读。
- [x] 个人路由不包含组织条件。
- [x] 员工离职后个人路由和供应商凭据停用。
- [x] 个人路由引用的模型或供应商不可用时自动停用并提示。

**阶段完成标准：**

- 员工可登录、选择模型、创建个人路由和供应商。
- 员工只能查看本人数据和公司只读信息。
- 员工端不泄露公司路由和凭据。
- Playwright 覆盖登录、模型中心、路由 DAG、供应商配置和使用记录。

---

## 14. Phase 12：Anex CLI

### 14.1 共享客户端核心（P0）

- [x] 类型化 API Client。
- [x] OIDC 授权码 + PKCE。
- [x] 设备码流程。
- [x] Access Token 内存保存。
- [x] Refresh Token 系统凭据管理器保存。
- [x] Token 轮转、重放检测和撤销。
- [x] 配置绑定和用户配置。
- [x] 本地连接器宿主。
- [x] 日志和错误脱敏。

### 14.2 命令（P0）

- [x] `anex login`。
- [x] `anex logout`。
- [x] `anex status`。
- [x] `anex token --print`。
- [x] `anex connect copilot`。
- [x] `anex connect zcode`。
- [x] `anex proxy`。
- [x] `anex doctor`。
- [x] 命令帮助、参数校验和稳定退出码。

### 14.3 本地连接器（P0）

- [x] 仅监听 `127.0.0.1`。
- [x] OpenAI 兼容和 Anthropic 兼容转发。
- [x] SSE 流式响应。
- [x] 请求取消和超时。
- [x] 短期 Token 注入。
- [x] 不记录 Authorization 头、Token 或原始请求体。

### 14.4 发布与测试（P0）

- [x] Windows、macOS、Linux 单文件自包含发布。
- [x] 命令解析测试。
- [x] Token 轮转和安全存储测试。
- [x] 代理转发和 SSE 测试。
- [x] 分发文件不包含秘密和开发数据库。

**阶段完成标准：**

- 员工可执行 `anex login` 登录并自动续期。
- Copilot CLI 和 ZCode 可通过 Anex CLI 接入。
- Token 不写入日志、配置文件或 Shell 历史。
- CLI 跨平台发布和测试通过。

---

## 15. Phase 13：Anex Desktop

### 15.1 基础（P0）

- [x] 创建 Avalonia 11 + Material.Avalonia 项目。
- [x] 使用 CommunityToolkit.Mvvm 和 DryIoc。
- [x] 复用 `Anex.Client.Core`。
- [x] 基础控件全部使用 Material.Avalonia。
- [x] 主题统一管理尺寸、颜色、圆角、焦点、错误和禁用状态。
- [x] 不创建平行基础控件。

### 15.2 功能（P0）

- [x] 公司 SSO / MFA 登录和退出。
- [x] 账号、组织、设备和 Token 状态。
- [x] 一键复制短期 Token。
- [x] 配置 Copilot CLI。
- [x] 配置 ZCode。
- [x] 配置 IDE 插件。
- [x] 启动、停止和诊断本地连接器。
- [x] 登录过期、设备撤销和连接异常通知。
- [x] 系统托盘和单实例运行。

### 15.3 边界与发布（P0）

- [x] 个人路由和供应商配置继续在员工端 Web 页面完成。
- [x] 桌面端不保存长期 Anex 身份 API Key。
- [x] 本地连接器只监听回环地址。
- [x] 与 CLI 共用系统凭据管理器，不另存 Refresh Token。
- [x] Windows、macOS、Linux 自包含发布。
- [x] Avalonia Headless ViewModel 和流程测试。

**阶段完成标准：**

- 不习惯命令行的员工可完成登录、状态查看、Token 复制和客户端配置。
- 桌面端与 CLI 使用同一套认证和 Token 行为。
- Material.Avalonia 基础组件和主题统一。
- 跨平台构建和 Headless 测试通过。

---

## 16. Phase 14：可选可观测性与外部集成

### 16.1 可观测性（P2）

- [x] `Observability:Enabled` 开关。
- [x] OTLP Exporter 注册。
- [x] Trace 覆盖 API、上游、数据库和后台任务。
- [x] Metric 覆盖请求、错误、延迟、Token、成本、路由和配额。
- [x] Log Export 和脱敏。
- [x] 接入 OpenTelemetry Collector、Prometheus、Grafana、ELK/OpenSearch、Splunk、SIEM。
- [x] 关闭开关时不建立遥测连接。

### 16.2 外部密钥（P2）

- [x] `ISecretProvider` 抽象。
- [x] Vault 适配器。
- [x] KMS 适配器。
- [x] 凭据引用切换不影响业务代码。
- [x] 密钥访问审计。

### 16.3 其他外部集成（P2）

- [x] DLP 内容安全集成。
- [x] 企业通知平台集成。
- [x] 财务预算系统集成。
- [x] 安装包、代码签名和自动更新。

**阶段完成标准：**

- 可选能力开启后无需改业务代码。
- 关闭所有可选能力后系统仍可独立运行。

---

## 17. Phase 15：测试与质量

### 17.1 后端测试（P0）

- [x] Domain 单元测试。
- [x] Application 单元测试。
- [x] Infrastructure PostgreSQL 集成测试。
- [x] Gateway API 测试。
- [x] 认证、权限、错误模型和流式接口测试。
- [x] EF Core 迁移和并发测试。
- [x] OpenAPI / Schemathesis 契约测试。

### 17.2 客户端测试（P0）

- [x] `Anex.Core.Tests`。
- [x] `Anex.Contracts.Tests`。
- [x] `Anex.Client.Core.Tests`。
- [x] `Anex.Cli.Tests`。
- [x] `Anex.Desktop.Tests` + Avalonia Headless。
- [x] 前端 Vitest 单元测试。
- [x] Playwright 端到端测试。

### 17.3 质量门禁（P0）

- [x] `dotnet format --verify-no-changes`。
- [x] `dotnet build Anex.slnx --warnaserror`。
- [x] `npm run lint`。
- [x] `npm run typecheck`。
- [x] `npm run build`。
- [x] 单元测试覆盖率门槛。
- [x] 关键流程 E2E 不失败。
- [x] 安全扫描无高危问题。
- [x] 日志和响应中无秘密。

**阶段完成标准：**

- CI 可一键执行格式、构建、测试、lint、typecheck 和 E2E。
- P0 功能全部有自动化测试覆盖。
- 无高危安全问题和秘密泄露。

---

## 18. Phase 16：部署与交付

### 18.1 最小部署（P0）

- [x] 后端自包含发布。
- [x] 前端静态文件构建。
- [x] SQLite 数据目录和迁移。
- [x] 环境变量配置模板。
- [x] 健康检查和优雅停机。
- [x] Docker Compose 可选启动脚本。
- [x] 不依赖 Collector、Redis、消息队列或 KMS。

### 18.2 PostgreSQL 切换（P1）

- [x] PostgreSQL Provider 注册。
- [x] PostgreSQL 初始迁移。
- [x] Hangfire、Outbox 和审计存储切换。
- [x] JSONB、全文检索和分区启用。
- [x] 连接池、只读副本和高可用方案。

### 18.3 客户端分发（P0/P1）

- [x] Anex CLI 单文件发布。
- [x] Anex Desktop 自包含可执行文件。
- [x] Windows、macOS、Linux 安装包。
- [x] 代码签名和自动更新。
- [x] 分发前秘密扫描。

### 18.4 文档与运维（P0）

- [x] 更新 README。
- [x] 更新部署文档。
- [x] 更新配置参考。
- [x] 更新 API 文档。
- [x] 更新故障排查和运维手册。
- [x] 更新备份、恢复和数据迁移手册。
- [x] 记录已知限制和后续路线。

**阶段完成标准：**

- 新环境可按文档完成部署。
- SQLite 最小部署和 PostgreSQL 生产部署均可复现。
- 客户端可分发到 Windows、macOS 和 Linux。
- 备份、恢复和故障排查有验证记录。

---

## 19. MVP 完成定义

MVP 必须满足以下全部条件：

- [x] 管理端 P0 页面全部可用。
- [x] 员工端 P0 页面全部可用。
- [x] 企业供应商和模型可配置。
- [x] 企业路由 DAG 可编辑、校验、发布和模拟。
- [x] 模型兼容接口可调用并正确路由。
- [x] 员工 OIDC 登录、MFA、短期 Token 和轮转可用。
- [x] 个人路由 DAG 可用。
- [x] 个人供应商配置和只写凭据可用。
- [x] 使用事件、调用分析、资源和企业资产可用。
- [x] 成本、预算、配额和限流可用。
- [x] 安全、审计和统一告警中心可用。
- [x] Anex CLI 可登录、输出 Token、连接 Copilot CLI 和 ZCode。
- [x] Anex Desktop 可登录、查看状态、复制 Token 和配置客户端。
- [x] SQLite 最小部署可跑通。
- [x] P0 自动化测试和关键 E2E 通过。
- [x] 文档、部署、备份和排障手册完成。

---

## 20. 后续演进清单（P2）

- [ ] PostgreSQL 生产部署和高可用。
- [ ] 桌面端安装包、签名和自动更新。
- [ ] 外部 KMS/Vault。
- [ ] 完整 OpenTelemetry 和 SIEM 集成。
- [ ] DLP 和内容安全平台集成。
- [ ] 财务预算系统集成。
- [ ] 多区域和跨区域数据驻留。
- [ ] 按瓶颈拆分微服务。
- [ ] 消息队列和跨服务最终一致性。
- [ ] 高频事件独立存储和流处理。
- [ ] 模型体验场（当前明确不做）。
- [ ] 商业授权和许可证管理（当前明确不做）。

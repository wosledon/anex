# Anex 员工统一授权与跨工具使用上下文设计

> 状态：设计草案  
> 更新日期：2026-12-20  
> 修改说明：2026-12-20 根据最终实现与安全审查结果更新。
> 关联文档：[企业内网 AI 管理网关功能清单](./enterprise-ai-gateway-features.md)

## 1. 背景与目标

Anex 作为企业内网 AI 管理网关，需要让员工使用任意 AI 工具时都通过公司统一身份登录授权，而不是由管理员默认下发长期 Anex 身份 API Key；同时为 API 客户端和受限服务场景提供可撤销的受限 API Key 作为补充认证方式。Anex 还需要持续获取员工当前的工作上下文，用于企业 AI 资源整合、使用分析、安全治理和痛点定位。

本设计覆盖：

- 员工在 Anex Desktop、Anex CLI、Code CLI、桌面 Agent、IDE 插件及其他 AI 工具中统一登录。
- 使用短期访问凭证，自动轮转和续期，默认不向员工下发长期 Anex 身份 API Key；API 客户端可按需创建受限 API Key。
- 上报员工当前正在工作的项目或工作区。
- 上报正在使用的智能体、提示词模板、SKILL、工具和 MCP。
- 记录工具调用审批、MCP 调用和执行结果。
- 将使用记录与员工、组织、设备、工作区和 Trace ID 关联。
- 为企业资源整合、重复建设治理和痛点分析提供数据基础。

## 2. 设计原则

- **统一身份**：以公司 OIDC/OAuth 2.0 身份平台为唯一身份来源。
- **默认无长期身份密钥**：员工侧（CLI、Desktop 等交互式工具）不保存、不复制、不下发长期 Anex API Key；API 客户端可按需创建受限 API Key，密钥仅保存哈希、创建时显示一次并支持撤销和到期；个人供应商凭据由 Anex 单独加密托管。
- **标准协议优先**：优先使用 OAuth 2.0、OIDC、PKCE、设备授权码等标准协议。
- **凭证自动轮转**：访问凭证到期前自动续期，刷新凭证轮转并检测重放。
- **元数据优先**：默认只记录资源 ID、版本、哈希、状态、耗时等元数据，不记录原始提示词和响应。
- **组织归属不变**：资源归属和费用归集仍以企业组织架构为准；项目和工作区仅作为使用上下文。
- **审计优先**：Anex 记录员工工具自身上报的审批事件，不替代工具审批，不提供审批决策或审批流程集成。
- **离线容忍**：本地事件支持离线缓存、补传、幂等和批量上报。
- **兼容边界透明**：工具未接入 Anex SDK、连接器或钩子时，Anex 只能记录模型 API 调用，无法自动获得工作区、SKILL 和审批上下文。

## 3. 范围与边界

### 3.1 本设计包含

- 员工登录授权和令牌管理。
- 设备、会话和凭证轮转。
- 工作区识别、项目上下文和当前状态心跳。
- 智能体、提示词、SKILL、工具和 MCP 使用事件上报。
- 工具调用审批事件记录和 MCP 调用审计。
- 事件存储、检索、统计和资源整合分析。
- 管理后台、审计和权限控制。

### 3.2 本设计不包含

- 默认向员工、CLI 或桌面端下发 Anex 网关长期身份 API Key；受限 API Key 仅作为 API 客户端和服务场景的补充认证方式，不含员工个人供应商凭据，后者由 Anex 加密托管且不回显明文。
- 默认持久化未注册的原始提示词、模型响应和工具参数。
- 将项目或工作区作为资源归属、权限归属或费用分摊的主维度。
- 创建、审批、通知或决策员工工具的审批流程。
- 替代企业统一身份、HR、组织架构、工单、审批或监控系统。

## 4. 总体架构

```mermaid
flowchart LR
    Employee[员工] --> Tool[Anex Desktop / Anex CLI / Code CLI / 桌面 Agent / IDE / 其他 AI 工具]
    Tool --> Connector[Anex SDK / 本地连接器 / 工具钩子]
    Connector --> Auth[Anex 授权服务]
    Auth --> IdP[企业 OIDC / SSO]
    Auth --> Token[令牌与轮转服务]
    Connector --> Gateway[Anex AI 网关]
    Gateway --> Models[OpenAI / Anthropic / 私有模型]
    Tool --> ToolAudit[工具审计适配器]
    Tool --> MCPAudit[MCP 审计适配器]
    ToolAudit --> ExternalTool[企业工具]
    MCPAudit --> MCPServer[MCP Server]
    Connector --> Telemetry[事件采集服务]
    Gateway --> Telemetry
    ToolAudit --> Telemetry
    MCPAudit --> Telemetry
    Telemetry --> Store[(事件与审计存储)]
    Store --> Analytics[资源整合与痛点分析]
    Analytics --> Console[Anex 管理后台]
```

### 4.1 核心组件

| 组件           | 职责                                                       |
| -------------- | ---------------------------------------------------------- |
| Anex 授权服务  | 对接企业 OIDC/SSO，处理登录、授权码、设备码、PKCE 和登出   |
| 令牌与轮转服务 | 签发短期访问令牌，管理刷新凭证、轮转、续期、撤销和重放检测 |
| 设备与会话服务 | 管理设备标识、会话、心跳、最近使用时间和强制下线           |
| 本地连接器     | 为不支持 OAuth 的工具提供本地代理、凭证存储和自动续期      |
| 工作区解析服务 | 识别当前项目、工作区、仓库和组织归属                       |
| 事件采集服务   | 接收 SDK、连接器、网关和审计适配器上报的事件               |
| 工具审计适配器 | 采集工具调用和工具自身上报的审批事件，不参与审批决策       |
| MCP 审计适配器 | 采集 MCP Server、工具调用和审批事件，不参与审批决策        |
| 事件与审计存储 | 保存元数据、审批事件、审计记录和安全事件上下文             |
| 资源分析服务   | 统计资源使用、识别重复资源、分析失败和成本痛点             |

## 5. 员工登录授权

### 5.1 登录方式

| 客户端类型            | 推荐方式                    | 说明                                                                      |
| --------------------- | --------------------------- | ------------------------------------------------------------------------- |
| Anex Desktop          | 授权码 + PKCE + 本地回调    | 自动打开浏览器，通过回环地址接收授权结果并建立设备会话                  |
| Code CLI、终端工具    | OAuth 2.0 设备授权码 + PKCE | 展示浏览器链接或设备码，员工在公司身份平台完成登录和 MFA                  |
| 桌面 Agent            | 授权码 + PKCE + 本地回拨    | 自动打开浏览器，通过回环地址或深度链接接收授权结果                        |
| IDE 插件              | 授权码 + PKCE + 本地回拨    | 使用 IDE 内置浏览器或系统浏览器完成登录                                   |
| Web 工具              | 授权码 + PKCE               | 浏览器内完成登录并建立会话                                                |
| 不支持 OAuth 的旧工具 | Anex 本地连接器             | 连接器完成登录并在本地代理中注入短期 Bearer Token，员工无需配置服务端密钥 |

### 5.2 登录流程

```mermaid
sequenceDiagram
    participant Tool as 员工工具
    participant Auth as Anex 授权服务
    participant IdP as 企业 OIDC / SSO
    participant Device as 设备与会话服务

    Tool->>Auth: 发起登录（client_id、PKCE、device_id）
    Auth-->>Tool: 授权码/设备码与验证信息
    Tool->>IdP: 打开公司登录页面
    IdP->>IdP: 员工认证 + MFA
    IdP-->>Auth: 授权结果
    Auth->>Device: 创建或更新设备会话
    Auth-->>Tool: 短期访问令牌 + 轮转刷新凭证
    Tool->>Tool: 保存到系统密钥链/凭据管理器
```

> 员工端页面范围以《Anex 管理端与员工端菜单、页面及功能点清单》为准：员工端展示公司登录、MFA、授权确认、模型中心、个人路由 DAG、供应商配置、个人使用记录、配额与费用、登录设备，以及 Anex Desktop、Anex CLI、Code CLI、桌面 Agent 和 IDE 插件的接入帮助；不展示组织树、用户管理、公司路由 DAG 或管理员接入命令。早期原型仅用于验证交互思路，不再作为设计依据。

### 5.3 模型中心

员工端模型中心只展示组织已授权的公司模型：

- 展示模型名称、能力标签、成功率和平均延迟。
- 支持关键词搜索与“通用 / 代码 / 推理”能力筛选。
- 支持选择模型和测试调用。
- 不展示公司模型的路由映射、上游供应商明细、路由权重、组织路由策略、公司调用量和公司成本。
- 通过“管理个人路由”入口进入个人路由 DAG。

### 5.4 个人路由 DAG

路由 DAG 与个人模型路由是同一个功能，只是面向对象不同：管理端面向企业路由，员工端面向个人路由。

- 员工端 DAG 只展示本人创建的个人路由，不展示公司路由或组织路由策略。
- 拓扑结构固定为“个人模型 → 模型路由策略 → 供应商”，不包含组织条件。
- 支持选择节点、新建、编辑、启停和删除个人路由。
- 个人路由可从企业默认供应商和个人供应商中选择模型。
- 企业默认供应商由公司提供；个人供应商由员工在“供应商配置”中维护。
- 供应商凭据由 Anex 加密托管，页面不回显明文。
- 个人路由同样受组织配额、安全策略和审计范围约束。

创建或编辑个人路由时，必须先呈现完整路由结构，再依次填写模型名称、路由策略、主供应商 / 模型、备用供应商 / 模型和状态。

### 5.5 供应商配置

员工端供应商配置与管理端属于同一类能力，但默认值和权限不同：

- 默认预置一个企业默认供应商，由公司统一提供，不可删除；它是个人路由的可选依赖，不代表公司模型背后的真实上游。企业默认供应商仅展示逻辑名称和可用模型，不展示真实 Endpoint 和凭据。
- 员工可以新增个人供应商，配置接口协议、Endpoint、认证方式、供应商凭据和提供的模型。
- 个人供应商支持测试连接、编辑、启用、停用和删除；平台定期检查健康状态，异常时提示员工并按组织策略停用相关路由。
- 启用前需确认供应商数据使用、留存和合规政策。
- 供应商凭据采用“只写不可读”策略：首次填写后由 KMS / Vault 加密保存，页面只显示“已配置”，不支持查看明文。
- 员工可以替换、启停或删除凭据，但不能读取原值。
- 凭据使用、替换和删除均记录审计日志，日志不包含明文。
- 正在被个人路由使用的供应商不能直接删除。
- 员工账号禁用或离职后，相关个人供应商凭据和个人路由立即停用。
- 个人供应商只用于员工自己的个人路由，不修改公司模型或公司路由。

### 5.6 授权范围

访问令牌至少包含以下范围：

- `model:invoke`：调用模型。
- `workspace:report`：上报当前项目或工作区。
- `telemetry:write`：上报智能体资源使用事件。
- `tool:report`：上报工具调用和工具审批事件。
- `mcp:report`：上报 MCP 调用和审批事件。

权限最终由组织节点、角色、模型授权、工具审计范围和 MCP 审计范围共同决定。

## 6. 短期凭证与自动轮转

### 6.1 凭证类型

| 凭证          | 默认有效期      | 保存位置              | 说明                               |
| ------------- | --------------- | --------------------- | ---------------------------------- |
| Access Token  | 15 分钟，可配置 | 内存或系统凭据库      | 用于调用 Anex 网关和上报接口       |
| Refresh Token | 8 小时，可配置  | 系统密钥链/凭据管理器 | 仅用于续期，每次使用后轮转         |
| Device Secret | 设备生命周期    | 系统安全存储          | 用于绑定设备和检测异常重放，可选   |
| Session ID    | 会话生命周期    | 服务端和本地元数据    | 用于关联登录、心跳、调用和审批事件 |

以上时间均为默认建议值，实际由企业安全策略配置。

### 6.2 令牌声明

访问令牌建议包含：

- `sub`：员工唯一标识。
- `org_node_id`：员工当前所属组织节点。
- `session_id`：登录会话。
- `device_id`：设备标识。
- `client_id`：客户端类型，如 `code-cli`、`desktop-agent`、`ide-plugin`。
- `scope`：授权范围。
- `aud`：Anex 网关或事件采集服务。
- `exp`、`iat`、`jti`：到期时间、签发时间和令牌唯一标识。
- `auth_time`、`amr`：认证时间和认证方式，用于条件访问和 MFA 校验。

### 6.3 轮转续期流程

```mermaid
sequenceDiagram
    participant Tool as Code CLI / Agent
    participant Token as 令牌轮转服务
    participant Store as 会话与凭证存储

    Tool->>Token: 使用刷新凭证请求续期
    Token->>Token: 校验会话、设备、员工状态和刷新凭证
    Token->>Store: 作废旧刷新凭证
    Token->>Store: 签发新的访问令牌和刷新凭证
    Token-->>Tool: 返回新凭证
    Tool->>Tool: 原子更新系统凭据库
```

轮转规则：

- 访问令牌到期前自动续期，不需要员工重新输入密码。
- 刷新凭证一次性使用，成功后立即轮转。
- 检测到旧刷新凭证重放时，撤销整个会话并要求重新登录。
- 员工离职、账号禁用、设备丢失或管理员撤销时，会话和凭证立即失效。
- 并发续期使用锁或原子替换，避免多进程同时使用同一刷新凭证。
- 本地凭证更新失败时保留旧凭证直到服务端确认失效，避免误判登录状态。

## 7. 项目与工作区上下文

### 7.1 工作区识别

Anex 通过以下方式识别当前项目或工作区：

1. 工作区配置文件 `.anex/workspace.json`。
2. Git 仓库远程地址的规范化哈希。
3. 当前工作目录的本地哈希。
4. 员工手动选择或绑定项目/工作区。
5. IDE、CLI 或 Agent 主动上报的 workspace ID。

默认不上报完整本地路径。需要路径信息时，仅上报哈希或经员工确认的脱敏名称。

### 7.2 工作区信息

| 字段               | 说明                         |
| ------------------ | ---------------------------- |
| `workspace_id`     | 工作区全局唯一标识           |
| `workspace_name`   | 工作区显示名称               |
| `project_code`     | 企业项目编码，可选           |
| `project_name`     | 项目名称，可选               |
| `repo_remote_hash` | Git 远程地址哈希             |
| `local_path_hash`  | 本地路径哈希                 |
| `org_node_id`      | 工作区归属或主要使用组织     |
| `client_type`      | Anex Desktop、Anex CLI、Code CLI、桌面 Agent、IDE 等 |
| `started_at`       | 当前工作开始时间             |
| `last_seen_at`     | 最近心跳时间                 |

项目和工作区只用于回答“员工正在做什么”，不改变组织架构对资源归属和费用归集的决定作用。

### 7.3 上下文心跳

连接器定期发送 `context.heartbeat`，默认间隔 30 秒，可配置。心跳中包含当前工作区、活跃智能体、提示词模板、SKILL、工具和 MCP Server 的摘要。

发生以下变化时立即发送 `context.changed`：

- 切换项目或工作区。
- 切换智能体。
- 切换提示词模板或版本。
- 启用或停用 SKILL。
- 连接或断开 MCP Server。
- 员工工具中的审批状态发生变化。

## 8. 跨工具使用事件上报

### 8.1 事件信封

所有事件使用统一信封：

| 字段             | 说明                             |
| ---------------- | -------------------------------- |
| `event_id`       | 事件唯一标识，用于幂等           |
| `schema_version` | 事件 Schema 版本                 |
| `event_type`     | 事件类型                         |
| `occurred_at`    | 事件发生时间                     |
| `employee_id`    | 员工唯一标识                     |
| `org_node_id`    | 员工当前组织节点                 |
| `session_id`     | 登录会话                         |
| `device_id`      | 设备标识                         |
| `workspace_id`   | 当前工作区                       |
| `agent_id`       | 当前智能体，可选                 |
| `trace_id`       | 关联模型调用、工具调用和审批事件 |
| `payload`        | 事件具体内容                     |

### 8.2 事件类型

| 事件类型                                                     | 记录内容                                           |
| ------------------------------------------------------------ | -------------------------------------------------- |
| `session.started` / `session.ended`                          | 登录、登出、会话开始和结束                         |
| `context.heartbeat` / `context.changed`                      | 当前工作区、智能体、提示词、SKILL、工具和 MCP 摘要 |
| `prompt.used`                                                | 提示词模板 ID、版本、哈希、变量名称、来源组织      |
| `skill.invoked` / `skill.completed`                          | SKILL ID、版本、来源、状态、耗时                   |
| `tool.requested` / `tool.completed` / `tool.failed`          | 工具名称、参数摘要或哈希、状态、耗时、错误码       |
| `tool.approval_requested`                                    | 工具调用、风险等级、审批策略、参数摘要             |
| `tool.approval_resolved`                                     | 审批人、审批结果、原因、时间                       |
| `mcp.server_connected` / `mcp.server_disconnected`           | MCP Server ID、版本、健康状态                      |
| `mcp.tool_called` / `mcp.tool_completed` / `mcp.tool_failed` | MCP Server、工具名、参数摘要、状态、延迟、错误     |
| `model.requested` / `model.completed`                        | 逻辑模型名、供应商、Token、费用、状态、延迟        |
| `security.triggered`                                         | 命中的安全策略和必要上下文引用                     |

### 8.3 提示词和 SKILL 记录规则

- 已注册提示词：记录模板 ID、版本、内容哈希和适用组织。
- 未注册提示词：默认只记录哈希、长度和来源，不上报原文。
- 已注册 SKILL：记录 SKILL ID、版本、来源、依赖和调用结果。
- 未注册 SKILL：记录哈希和元数据，不默认上传 SKILL 文件内容。
- 原始模型提示词和响应仍按安全策略默认不保留。

### 8.4 工具和 MCP 记录规则

- 记录工具/MCP Server 名称、版本、调用状态、耗时和错误码。
- 参数默认记录 Schema 摘要或哈希，不记录密码、Token、个人敏感信息等原文。
- 工具自身上报的审批事件应记录完整审批链，Anex 不参与审批决策。
- MCP 调用必须记录 Server、工具、会话、员工、组织和 Trace ID。
- 对敏感参数可在本地脱敏后再上报。

### 8.5 上报传输

- 使用 HTTPS，并携带短期 Access Token。
- 支持单条上报和批量上报。
- 默认每 5 秒或累计 50 条事件刷新一次，可配置。
- 离线时写入本地加密队列，恢复网络后补传。
- 批量接口按 `event_id` 幂等，支持部分失败和失败重试。
- 服务端限制批量大小、事件大小和上报频率，防止异常客户端打满接口。
- 事件时间以客户端发生时间为准，同时记录服务端接收时间，用于处理时钟偏差。

## 9. 工具审批事件与 MCP 审计

### 9.1 平台边界

- Anex 是审计平台，不创建、通知或决策员工工具的审批流程。
- 审批由员工所使用的 Code CLI、桌面 Agent、IDE 或业务工具自行完成。
- Anex 只记录工具上报的审批发起、批准、拒绝、超时、撤销和附加条件。
- 工具审计适配器和 MCP 审计适配器用于补充采集调用上下文，不是强制审批代理。
- 工具未上报审批事件时，Anex 无法推断审批是否发生，也不会伪造审批记录。

### 9.2 审批事件采集流程

```mermaid
sequenceDiagram
    participant Agent as 智能体 / CLI
    participant Tool as 员工工具 / MCP Client
    participant Connector as Anex SDK / 连接器
    participant Event as 事件采集服务
    participant Store as 事件与审计存储

    Agent->>Tool: 发起工具或 MCP 调用
    Tool->>Tool: 按工具自身策略执行审批
    Tool-->>Connector: 上报审批事件和调用结果
    Connector->>Event: 批量上报事件
    Event->>Store: 按 event_id 幂等存储
    Note over Agent,Store: Anex 不参与审批决定，只记录和关联审计事件
```

### 9.3 审批事件记录

| 字段                                         | 说明                                   |
| -------------------------------------------- | -------------------------------------- |
| `event_id`                                   | Anex 事件唯一标识                      |
| `source_approval_id`                         | 员工工具原始审批 ID                    |
| `trace_id`                                   | 关联原始工具或 MCP 调用                |
| `employee_id` / `org_node_id`                | 发起人和组织                           |
| `tool_name` / `mcp_server` / `mcp_tool`      | 被审批资源                             |
| `risk_level`                                 | 工具上报的风险等级                     |
| `parameter_summary`                          | 参数摘要或脱敏结果                     |
| `source_policy_id` / `source_policy_version` | 工具自身命中的审批策略                 |
| `status`                                     | 待审批、批准、拒绝、过期、撤销         |
| `approver_id`                                | 工具上报的审批人                       |
| `reason`                                     | 审批原因或附加条件                     |
| `requested_at` / `resolved_at`               | 提交和完成时间                         |
| `source_system`                              | 审批来源工具或系统                     |
| `signature_or_hash`                          | 来源签名或内容哈希，用于校验事件完整性 |

### 9.4 MCP 审计

- 建立 MCP Server 和工具目录，用于资源整合和使用分析。
- 记录 MCP Server 连接、工具发现、调用、失败和审批事件。
- MCP 调用必须关联员工、组织、工作区、智能体和 Trace ID。
- MCP 凭据由员工工具或企业凭据系统管理，Anex 只保存凭据引用，不向员工暴露。
- Anex 不替代 MCP Client 或 MCP Server 自身的审批与访问控制。

## 10. 对外接口

### 10.1 授权接口

| 接口                                | 说明                     |
| ----------------------------------- | ------------------------ |
| `/.well-known/openid-configuration` | OIDC 发现信息            |
| `/oauth/authorize`                  | 授权码流程               |
| `/oauth/token`                      | 获取和刷新令牌           |
| `/oauth/device_authorization`       | 设备授权码流程           |
| `/oauth/revoke`                     | 撤销令牌或会话           |
| `/oauth/userinfo`                   | 获取员工、组织和权限信息 |
| `/v1/sessions`                      | 查询当前会话和设备       |
| `/v1/sessions/{id}/revoke`          | 撤销指定会话             |

### 10.2 上下文与事件接口

| 接口                         | 说明                                           |
| ---------------------------- | ---------------------------------------------- |
| `POST /v1/context/heartbeat` | 上报当前工作区和活跃资源摘要                   |
| `POST /v1/context/changed`   | 上报上下文变化                                 |
| `POST /v1/events/batch`      | 批量上报事件                                   |
| `GET /v1/events`             | 按员工、组织、工作区、资源和 Trace ID 查询事件 |
| `GET /v1/resources/usage`    | 查询资源使用统计                               |

### 10.3 审批事件与审计查询接口

| 接口                           | 说明                                                  |
| ------------------------------ | ----------------------------------------------------- |
| `GET /v1/approval-events`      | 按员工、组织、工具、MCP、状态和 Trace ID 查询审批事件 |
| `GET /v1/approval-events/{id}` | 查询审批事件详情和来源信息                            |
| `GET /v1/tool-events`          | 查询工具调用审计事件                                  |
| `GET /v1/mcp-events`           | 查询 MCP 调用审计事件                                 |

Anex 不提供审批提交、审批决定或审批通知接口，也不设置独立审批处理页面。管理端在审计日志中查询工具上报的审批事件及其来源、审批人、结果、原因和 Trace ID。

## 11. 关键数据对象

| 对象           | 说明                                                           |
| -------------- | -------------------------------------------------------------- |
| 员工与组织     | 员工身份、所属组织节点、角色和状态                             |
| 设备           | 设备 ID、类型、系统、首次登录、最近使用和状态                  |
| 登录会话       | 员工、设备、客户端、授权范围、到期时间和撤销状态               |
| 访问凭证元数据 | 令牌类型、jti、签发/到期时间、会话和状态，不保存明文           |
| 工作区         | 工作区 ID、项目信息、仓库哈希、组织节点和最近活动时间          |
| 智能体         | 智能体定义、负责人组织、版本、权限和状态                       |
| 提示词资产     | 模板 ID、版本、内容哈希、负责人组织、权限和状态                |
| SKILL          | SKILL ID、版本、来源、依赖、负责人组织和状态                   |
| 工具           | 工具名称、版本、Endpoint、认证引用、权限和健康状态             |
| MCP Server     | Server ID、版本、工具列表、认证引用、网络边界和状态            |
| 资源使用记录   | 员工、组织、工作区、智能体、资源、Trace ID、状态、耗时和成本   |
| 审批事件       | 工具上报的审批来源、资源、审批人、结果、原因、时间和完整性校验 |
| 安全事件上下文 | 仅保存触发安全防线时的必要原始上下文                           |

## 12. 安全与权限

- 所有授权、令牌、上下文和事件接口必须鉴权。
- Access Token 与 Refresh Token 分离，刷新凭证只保存在系统安全存储中。
- 令牌和刷新凭证不得写入日志、配置文件、命令行参数或普通环境变量。
- 本地连接器与 Anex 之间使用 TLS，高安全场景可使用 mTLS。
- 工作区路径默认不上报，仓库远程地址只保存哈希。
- 工具参数、MCP 参数和提示词变量默认脱敏或仅保存哈希。
- 员工只能查看自己的设备和会话；组织管理员可查看授权范围内的使用记录。
- 跨组织资源整合分析需要单独授权，并保留完整审计。
- 安全事件上下文仅授权安全人员可见。
- 审批事件记录来源工具、原始审批 ID、审批人、时间、原因和完整性校验，Anex 不参与审批决定。

## 13. 非功能要求

- **可靠性**：事件上报支持至少一次投递、幂等、重试和离线补传。
- **性能**：单条事件处理应为轻量操作，不影响模型调用主链路。
- **扩展性**：事件采集服务可水平扩展，批量接口支持分区和背压。
- **一致性**：同一 `trace_id` 可串联登录、模型、工具、MCP 和审批事件。
- **可维护性**：事件 Schema 版本化，新增字段保持向后兼容。
- **隐私**：默认元数据优先，原始内容按安全策略和保留期限管理。
- **可审计**：登录、轮转、撤销、审批事件、资产授权和跨组织分析均可审计。
- **可配置**：令牌有效期、心跳频率、批量大小、保留期限和审计规则均可配置。

## 14. 工具兼容边界

| 工具能力                       | 可记录内容                                     | 接入方式                     |
| ------------------------------ | ---------------------------------------------- | ---------------------------- |
| 支持 OAuth/OIDC                | 登录、模型调用、令牌轮转、主动上报事件         | SDK 或标准 OAuth 客户端      |
| Anex Desktop                   | 登录、设备状态、令牌轮转、客户端配置和诊断     | Anex Desktop + Client Core  |
| 支持 OpenAI/Anthropic 兼容 API | 模型调用、Token、成本、延迟和错误              | 直接配置 Anex 网关地址       |
| 支持 hooks/plugins             | 工作区、智能体、提示词、SKILL、工具和 MCP 事件 | Anex SDK 或插件              |
| 支持本地代理                   | 登录、模型调用、自动续期和基础调用记录         | Anex 本地连接器              |
| 完全不接入 Anex                | 无法可靠记录本地工作区和审计事件               | 需工具自行对接 Anex 事件 API |

Anex 不可能在工具完全不配合的情况下自动读取其内部工作区、提示词、SKILL 或审批状态。因此“不限工具”的标准接入方式是：任何工具都可以通过 OAuth 登录、调用 Anex 网关，并通过 SDK、连接器、hooks 或事件 API 接入上下文上报。

## 15. 默认参数建议

| 参数                 | 默认值   | 说明                           |
| -------------------- | -------- | ------------------------------ |
| Access Token 有效期  | 15 分钟  | 可配置                         |
| Refresh Token 有效期 | 8 小时   | 可配置                         |
| 上下文心跳间隔       | 30 秒    | 可配置                         |
| 事件批量阈值         | 50 条    | 可配置                         |
| 事件批量刷新间隔     | 5 秒     | 可配置                         |
| 本地离线队列上限     | 100 MB   | 可配置                         |
| 原始提示词和响应保留 | 关闭     | 仅安全事件触发时保留必要上下文 |
| 工作区完整路径上报   | 关闭     | 默认只上报 ID、名称和哈希      |
| 审批事件来源         | 员工工具 | Anex 只记录，不参与审批决策    |

## 16. 验收标准

- 员工无需 Anex API Key，即可在 Code CLI 和桌面 Agent 完成登录并调用模型；API 客户端可按需创建受限 API Key；主动添加个人供应商时需填写该供应商凭据，由 Anex 加密托管。
- 访问令牌到期前自动续期，刷新凭证轮转，旧凭证重放会触发会话撤销。
- 员工登出、账号禁用或设备撤销后，相关会话和凭证立即失效。
- 切换项目或工作区后，Anex 能收到上下文变化并更新当前工作区。
- 每次智能体活动可关联员工、组织、工作区、智能体、提示词、SKILL、工具、MCP 和 Trace ID。
- 员工工具中发生的审批事件能够按员工、工具、MCP、审批人和 Trace ID 完整关联查询。
- Anex 不提供审批流程、审批决策或审批通知接口。
- 默认不上报原始提示词、模型响应和敏感参数原文。
- 资源分析能够输出使用排行、重复资源、失败/延迟/成本痛点和整合建议。
- 使用观测条目与企业资产分开管理：观测条目由事件自动发现和分类，企业资产需经过资产化治理并保留与原始观测记录的追溯关系。

## 17. 具体工具接入实现

### 17.1 Anex Connector

Anex 提供统一的本地连接器，负责登录、令牌续期、工作区识别、事件缓存和工具适配。建议提供以下命令：

| 命令                   | 作用                                                       |
| ---------------------- | ---------------------------------------------------------- |
| `anex login`           | 通过公司 OIDC/OAuth 2.0 登录，优先使用设备码或浏览器授权码 |
| `anex status`          | 查看当前员工、组织、设备、会话和凭证到期时间               |
| `anex token --print`   | 输出当前短期 Access Token，供工具的凭据命令调用            |
| `anex workspace init`  | 生成 `.anex/workspace.json`，绑定当前项目或工作区          |
| `anex connect copilot` | 配置并启动 Copilot CLI                                     |
| `anex connect zcode`   | 启动本地审计代理并配置 ZCode                               |
| `anex events flush`    | 手动刷新离线事件队列                                       |

本地连接器默认只在 `127.0.0.1` 监听，不向局域网暴露服务。Access Token 和 Refresh Token 保存在操作系统密钥链或凭据管理器中。

### 17.2 Code CLI（Copilot CLI）接入

Copilot CLI 官方支持自定义 OpenAI、Azure OpenAI 和 Anthropic 兼容供应商，并支持在每次供应商请求前通过 `COPILOT_PROVIDER_API_KEY_COMMAND` 执行凭据命令。虽然变量名包含 `API_KEY`，但这里可以输出 Anex 签发的短期 Bearer Token，不需要长期 API Key。

推荐 PowerShell 配置：

```powershell
$env:COPILOT_PROVIDER_TYPE = "openai"
$env:COPILOT_PROVIDER_BASE_URL = "https://anex.corp.example/v1"
$env:COPILOT_PROVIDER_WIRE_API = "completions"
$env:COPILOT_MODEL = "company-default"
$env:COPILOT_PROVIDER_API_KEY_COMMAND = "anex token --print"
copilot
```

如果 Anex 网关使用 Responses 协议，则将 `COPILOT_PROVIDER_WIRE_API` 设置为 `responses`。

执行流程：

1. 员工先执行 `anex login` 完成公司统一身份登录。
2. Copilot CLI 每次请求模型前调用 `anex token --print`。
3. 连接器检查 Access Token 有效期，必要时使用 Refresh Token 自动轮转。
4. Copilot CLI 将输出作为 Bearer Token 发送到 Anex 网关。
5. Anex 网关校验员工、组织、设备、会话和模型权限。
6. 网关记录模型调用、Token、成本、延迟和错误。
7. 连接器通过工作区配置和心跳上报当前项目、工作区及活跃资源。

注意事项：

- 不建议把静态 `bearerToken` 写入 Copilot CLI 的 `providers.json`，因为该文件可能以明文保存凭据。
- `anex token --print` 只应被 Copilot CLI 的凭据命令捕获，不应重定向到日志或配置文件。
- 不同 Copilot CLI 版本对凭据命令输出使用的认证头可能不同，实施时需以当前版本文档和实际请求为准；如果无法使用 Bearer Token，则改用本地连接器代理。
- Copilot CLI 的模型调用可以由 Anex 网关完整记录；提示词、SKILL、工具审批和 MCP 事件取决于 Copilot CLI 暴露的 hooks、插件或元数据，未暴露的内部事件无法自动采集。
- 如果企业需要完整的 Copilot CLI 工具调用审计，需要为 Copilot CLI 开发 Anex 插件或 hook 适配器。

### 17.3 ZCode 接入

ZCode 官方支持自定义 OpenAI 和 Anthropic 兼容供应商，但当前自定义供应商配置以静态 API Key 为主，未发现标准的 OAuth 登录或动态令牌命令接口。因此 ZCode 采用“本地连接器代理”方式接入。

接入步骤：

1. 员工执行 `anex login`。
2. 在项目目录执行 `anex workspace init`。
3. 执行 `anex connect zcode`，启动本地审计代理。
4. 在 ZCode 的模型设置中添加自定义供应商。
5. 使用本地代理地址和 Anex CLI 生成的随机会话连接器凭据。

OpenAI 协议配置：

| 配置项   | 值                                      |
| -------- | --------------------------------------- |
| API 格式 | Chat Completions 或 Responses           |
| Base URL | `http://127.0.0.1:8787/v1`              |
| API Key  | Anex CLI 生成的随机会话连接器凭据       |
| 请求头   | `X-Anex-Connector-Key: <连接器凭据>`    |
| 模型 ID  | Anex 中配置的逻辑模型名                 |

Anthropic 协议配置：

| 配置项   | 值                                      |
| -------- | --------------------------------------- |
| API 格式 | Anthropic Messages                      |
| Base URL | `http://127.0.0.1:8787`                 |
| API Key  | Anex CLI 生成的随机会话连接器凭据       |
| 请求头   | `X-Anex-Connector-Key: <连接器凭据>`    |
| 模型 ID  | Anex 中配置的逻辑模型名                 |

ZCode 桌面版通过“设置 → 模型设置 → 添加自定义供应商”配置。ZCode CLI 的供应商配置通常位于 `~/.zcode/v2/provider_config.json`，部分版本使用 `~/.zcode/v2/config.json`，具体以安装版本为准。

执行流程：

1. ZCode 将请求发送到本地连接器代理。
2. 代理校验随机会话连接器凭据，并拒绝非回环 Host/Origin 请求。
3. 代理使用操作系统凭据库中的 Refresh Token 自动续期。
4. 代理注入短期 `Authorization: Bearer` Token，将请求转发到 Anex 网关。
5. Anex 网关完成模型调用并记录审计数据。
6. 代理将模型响应原样返回给 ZCode。
7. ZCode 的 hooks、SKILL、MCP 和使用统计能力可通过 Anex SDK 或审计适配器补充上报。

连接器凭据由 Anex CLI 在每次代理启动时随机生成，仅用于验证本地调用方并防止 DNS 重绑定；它不是 Anex 身份 API Key，也不具备访问模型供应商的权限。代理不会将该凭据转发到上游。

### 17.4 其他工具接入方式

| 工具能力                                             | 接入方式                                       | 是否需要本地代理 |
| ---------------------------------------------------- | ---------------------------------------------- | ---------------- |
| 支持 OAuth/OIDC 和 Bearer Token                      | 直接登录 Anex 并调用网关                       | 否               |
| 支持自定义 OpenAI/Anthropic Endpoint 和 Bearer Token | 直接配置 Anex 网关地址                         | 否               |
| 支持自定义 Endpoint，但只支持静态 API Key            | 配置本地代理和占位值，由代理注入短期 Token     | 是               |
| 支持 hooks/plugins/SDK                               | 在工具侧安装 Anex 适配器，补充工作区和资源事件 | 可选             |
| 不支持自定义 Endpoint，也不支持 hooks/plugins        | 无法可靠接入 Anex 模型网关和审计采集           | 不适用           |

### 17.5 采集能力矩阵

| 工具                         | 模型调用     | 工作区上下文     | 提示词与 SKILL                   | 工具审批事件                | MCP 调用                   |
| ---------------------------- | ------------ | ---------------- | -------------------------------- | --------------------------- | -------------------------- |
| Anex Desktop                 | 网关完整记录 | 客户端基础上下文   | 通过员工端 Web 页面继续管理     | 不参与审批决策              | 通过网关或 MCP 适配器采集  |
| Copilot CLI                  | 网关完整记录 | 连接器上报       | 通过 hooks、插件或技能元数据补充 | 取决于工具是否暴露审批事件  | 通过 MCP 代理或 hooks 补充 |
| ZCode                        | 网关完整记录 | 连接器上报       | 通过 hooks、SKILL 和使用统计补充 | 通过 hooks 采集工具自身审批 | 通过 MCP 审计适配器采集    |
| 通用 OpenAI/Anthropic 客户端 | 网关完整记录 | SDK 或连接器上报 | SDK 上报                         | 工具自身上报                | SDK 或 MCP 审计适配器上报  |
| 完全不接入的工具             | 无法记录     | 无法记录         | 无法记录                         | 无法记录                    | 无法记录                   |

### 17.6 官方能力参考

- GitHub Copilot CLI 自定义模型：<https://docs.github.com/en/copilot/how-tos/copilot-cli/customize-copilot/add-llm-models>
- GitHub Copilot CLI 命令与环境变量：<https://docs.github.com/en/copilot/reference/copilot-cli-reference/cli-command-reference>
- ZCode 模型与自定义供应商配置：<https://zcode.z.ai/en/docs/configuration>
- ZCode Hooks：<https://zcode.z.ai/en/docs/hooks>
- ZCode Skill：<https://zcode.z.ai/en/docs/skill>
- ZCode MCP：<https://zcode.z.ai/en/docs/mcp-services>
- ZCode 使用统计：<https://zcode.z.ai/en/docs/usage-stats>


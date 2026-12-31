# Anex 技术选型与项目设计

> 状态：技术基线 v0.1
>
> 适用范围：Anex 企业内网 AI 管理网关管理端、员工端、模型网关和后台服务。
>
> 功能基线：以《Anex 管理端与员工端菜单、页面及功能点清单》《Anex 企业内网 AI 管理网关功能清单》《Anex 员工统一授权与跨工具使用上下文设计》为准。

## 1. 建设目标

Anex 第一阶段采用 **模块化单体 + 双数据库 Provider** 架构，先使用 SQLite 在单机环境跑通完整业务闭环，再切换到 PostgreSQL 支持生产部署。

第一阶段按 **最小部署** 设计：

- 一个后端进程、一个 SQLite 文件、一个前端静态构建即可运行；Anex CLI 分发到员工设备，不增加服务器部署。
- 不强制依赖 Kestrel 之外的代理、消息队列、缓存、可观测性 Collector 或密钥管理系统。
- 可观测性默认关闭，需要时通过配置启用。
- 密钥和秘密使用 ASP.NET Core 自带能力加密和注入，Vault/KMS 仅作为后续可选适配。
- SignalR、Hangfire 和后台任务复用同一进程，不额外部署服务。

第一阶段不拆微服务，不引入 Kubernetes、消息集群、多租户、模型训练、完整审批引擎或商业授权系统。

### 1.1 第一阶段交付范围

- 管理端：运行总览、调用分析、供应商与模型、路由 DAG、组织与用户、权限与访问控制、登录设备、智能体资产、智能体资源管理、成本与预算、配额与限流、安全与合规、告警中心、审计日志、开发者门户、系统设置和配置发布。
- 员工端：概览、模型中心、个人路由 DAG、供应商配置、使用记录、配额与费用、登录设备、接入与帮助。
- 模型网关：OpenAI 兼容、OpenAI Responses、Anthropic Messages、Embeddings、流式响应、路由、重试、熔断、降级和计量。
- 员工授权：可配置多个 OIDC/企业 SSO、飞书/钉钉等身份源；可选启用本地用户名/密码；统一签发短期 Access Token、Refresh Token 轮转和设备会话。
- Anex CLI：提供 `anex login`、`anex token --print`、`anex connect copilot`、`anex connect zcode`、`anex status` 等命令，并内置本地连接器代理。
- Anex Desktop：使用 Avalonia 11 + Material.Avalonia 提供跨平台桌面入口，覆盖登录、状态、Token 复制、客户端配置和本地连接器管理。
- 数据存储：SQLite 开发数据库，后续切换 PostgreSQL。

### 1.2 明确不做

- 模型训练、微调、推理引擎开发。
- 完整 RAG、知识库和文档管理。
- 面向最终用户的完整聊天应用。
- 多租户运营和计费系统。
- 独立应用注册中心、项目/应用资源归属体系。
- 工具审批引擎；Anex 只采集工具自身上报的审批事件。
- 默认向员工、CLI 或桌面端下发长期 Anex 身份 API Key；受限 API Key 仅作为按需创建的补充认证方式。
- 任意私有协议适配和 OpenAI/Anthropic 协议互转。

## 2. 技术选型

### 2.1 前端

| 方向 | 技术 | 说明 |
| --- | --- | --- |
| 框架 | React 19 | 管理端和员工端共用一个 React 应用，使用不同路由树和布局 |
| 语言 | TypeScript 5 | 严格模式，前后端共享 DTO 类型 |
| UI | MUI 6 | 基础组件、布局、表格、表单、弹窗和主题 |
| 数据表格 | MUI X DataGrid | 用户、调用记录、审计日志、资产和供应商列表 |
| 图表 | MUI X Charts | 趋势、分布、预算和成本图 |
| 路由 | React Router 7 | `/admin/*` 与 `/employee/*` 路由树 |
| 服务端状态 | TanStack Query | 请求、缓存、重试、失效和实时刷新 |
| 表单 | React Hook Form + Zod | 动态表单、校验和 DTO 生成 |
| DAG | 自研 SVG DAG 组件 | 基于 React state 渲染节点和边，统一 MUI 设计令牌，不引入独立图编辑框架 |
| 实时 | SignalR .NET Client | 指标、告警、使用事件和 DAG 状态实时更新 |
| 构建 | Vite | SPA 开发与生产构建 |
| 测试 | Vitest + Playwright | 单元测试和端到端测试 |

### 2.2 后端

| 方向 | 技术 | 说明 |
| --- | --- | --- |
| 运行时 | .NET 11 | C# 13 |
| Web | ASP.NET Core 11 | REST API、兼容模型接口、SSE 流式输出和 SignalR |
| 持久化 | EF Core | 当前稳定且兼容 .NET 11 的 EF Core 版本 |
| 开发数据库 | SQLite | `Microsoft.EntityFrameworkCore.Sqlite`，单文件、零配置 |
| 生产数据库 | PostgreSQL | `Npgsql`，切换时只改 Provider、连接字符串和迁移 |
| 授权 | OpenIddict | 作为令牌签发和 OIDC 适配层，对接企业 IdP |
| 令牌 | JWT Bearer + Refresh Token | Access Token 短期有效，Refresh Token 使用后轮转 |
| 服务间认证 | 工作负载身份 / mTLS / 受限 API Key | 默认使用工作负载身份或 mTLS；API Key 仅作为受限补充认证方式 |
| 校验 | FluentValidation | API 请求和命令校验 |
| 弹性调用 | Polly | 超时、重试、熔断和异常隔离 |
| 后台任务 | Hangfire | 组织同步、models.dev 同步、健康检查、通知、成本校准和保留清理 |
| 实时 | SignalR | 管理端和员工端实时数据推送 |
| 日志 | Serilog | 基础结构化日志始终启用，日志轮转和脱敏 |
| 可观测性 | OpenTelemetry（可选） | 默认关闭，按配置启用 Trace、Metric、Log Export |
| 密钥与秘密 | ASP.NET Core Data Protection + 环境变量 / User Secrets | 本地用 Data Protection 密钥环，部署时通过环境变量注入秘密；KMS/Vault 为可选适配 |
| API 文档 | Swagger / OpenAPI 3.1 | 管理 API 和开发者门户文档源 |
| 测试 | xUnit + Testcontainers | 单元测试、集成测试和 PostgreSQL 容器测试 |

### 2.3 Anex 客户端

Anex 客户端包含 CLI 和桌面端两种形态，共享认证、Token 存储、本地连接器和配置核心。

| 形态 | 技术 | 说明 |
| --- | --- | --- |
| CLI 运行时 | .NET 11 | 与后端同语言，跨平台发布 |
| CLI 命令 | System.CommandLine | 子命令、参数、选项和帮助信息 |
| CLI 终端交互 | Spectre.Console | 登录提示、状态展示、进度和错误格式化 |
| 桌面框架 | Avalonia 11 | 跨平台原生桌面应用 |
| 桌面 UI | Material.Avalonia | Material Design 组件和主题 |
| 桌面 MVVM | CommunityToolkit.Mvvm | ObservableObject、RelayCommand、异步命令 |
| 桌面依赖注入 | DryIoc | Avalonia 默认容器，支持构造函数注入和生命周期管理 |
| 共享配置 | Microsoft.Extensions.Configuration | 用户配置、环境变量和本地连接器配置 |
| 安全存储 | Data Protection + 系统凭据管理器 | Windows DPAPI、macOS Keychain、Linux Secret Service |
| 本地代理 | Kestrel 嵌入式宿主 | CLI 的 `anex proxy` 和桌面端本地连接器共用 |
| 发布 | `dotnet publish` | CLI 单文件；桌面端自包含可执行文件和后续安装包 |

### 2.4 基础设施

| 方向 | 技术 |
| --- | --- |
| 本地运行 | dotnet CLI + Node.js 22+ |
| 容器化（可选） | Docker + Docker Compose |
| 反向代理（可选） | Nginx / Caddy / 企业网关 |
| 开发数据库 | SQLite 文件 |
| 测试数据库 | PostgreSQL + Testcontainers |
| 生产数据库 | PostgreSQL |
| 秘密注入 | 环境变量 / User Secrets / 部署平台 Secret |
| 密钥持久化 | ASP.NET Core Data Protection 密钥环（本地目录或持久卷） |
| 监控（可选） | OpenTelemetry Collector + Prometheus / Grafana / SIEM |

## 3. 总体架构

```mermaid
flowchart TB
    subgraph Client[客户端]
        Admin[管理端 React]
        Employee[员工端 React]
        Tools[Code CLI / 桌面 Agent / IDE / ZCode]
        AnexCLI[Anex CLI]
        Desktop[Anex Desktop]
        ClientCore[Anex.Client.Core]
    end

    subgraph Edge[接入层（可选）]
        WAF[企业网关 / WAF / CORS（可选）]
        Proxy[反向代理（可选）]
    end

    subgraph API[ASP.NET Core 11]
        AdminAPI[管理 API]
        EmployeeAPI[员工 API]
        CompatAPI[模型兼容接口]
        Auth[认证与令牌服务]
        Realtime[SignalR Hub]
        Jobs[Hangfire 后台任务]
    end

    subgraph Domain[业务模块]
        IAM[组织 / 用户 / 权限]
        Models[供应商 / 模型]
        Routing[路由 DAG / 可靠性]
        Resources[智能体资源 / 资产]
        Cost[成本 / 预算 / 配额]
        Security[安全 / 审计 / 告警]
        Telemetry[使用事件 / 调用分析]
    end

    subgraph Data[数据层]
        DB[(SQLite / PostgreSQL)]
        Outbox[(Outbox / 事件表)]
        Blob[敏感内容临时存储]
    end

    subgraph External[企业外部系统]
        IdP[OIDC / SSO / MFA]
        HR[HR / 组织 API]
        KMS[(可选 KMS / Vault)]
        ModelsDev[models.dev]
        Upstream[模型供应商 / 私有推理]
        Observability[(可选 OpenTelemetry / SIEM)]
    end

    Admin --> WAF
    Employee --> WAF
    Employee --> AnexCLI
    Employee --> Desktop
    Tools --> AnexCLI
    AnexCLI --> ClientCore
    Desktop --> ClientCore
    ClientCore --> WAF
    WAF --> Proxy
    Proxy --> AdminAPI
    Proxy --> EmployeeAPI
    Proxy --> CompatAPI
    Proxy --> Realtime

    AdminAPI --> Domain
    EmployeeAPI --> Domain
    CompatAPI --> Auth
    CompatAPI --> Routing
    Routing --> Upstream

    Auth --> IdP
    IAM --> HR
    Models --> ModelsDev
    Models -.-> KMS
    Security -.-> KMS

    Domain --> DB
    Domain --> Outbox
    Domain --> Blob
    Jobs --> Domain
    Jobs --> External
    Domain -.-> Observability
```

## 4. 代码结构

建议采用模块化单体和多项目 Clean Architecture：

```text
Anex/
├─ Anex.slnx
├─ src/
│  ├─ shared/                        # 后端与 .NET 客户端共享
│  │  ├─ Anex.Core/                  # TraceId、ApiVersion、Result、Clock 等基础原语
│  │  ├─ Anex.Contracts/             # API DTO、事件信封、错误模型、认证/设备/连接器契约
│  │  └─ Anex.Protocol/              # HTTP 头、JSON 策略、SSE 解析、模型协议适配
│  ├─ backend/
│  │  ├─ Anex.Domain/                # 实体、值对象、领域事件、接口
│  │  ├─ Anex.Application/           # 应用服务、命令、查询、DTO、校验
│  │  ├─ Anex.Infrastructure/        # EF Core、密钥、HTTP、队列、外部集成
│  │  └─ Anex.Gateway/               # ASP.NET Core Web API
│  │     ├─ Controllers/
│  │     ├─ Compatibility/           # OpenAI / Anthropic 兼容接口
│  │     ├─ Hubs/                    # SignalR
│  │     ├─ Middleware/              # 错误、指标、请求上下文、限流
│  │     └─ Worker/                  # BackgroundService
│  ├─ client/
│  │  ├─ Anex.Client.Core/           # 认证、Token、配置、API Client、本地连接器
│  │  ├─ Anex.Cli/                   # anex 命令入口
│  │  └─ Anex.Desktop/               # Avalonia + Material.Avalonia 桌面端
│  └─ frontend/
│     ├─ admin/                      # /admin 路由树和布局
│     ├─ employee/                   # /employee 路由树和布局
│     ├─ shared/                     # API Client、主题、表单、DAG、权限、生成的 TS 类型
│     └─ vite.config.ts
├─ tests/
│  ├─ Anex.Core.Tests/
│  ├─ Anex.Contracts.Tests/
│  ├─ Anex.Domain.Tests/
│  ├─ Anex.Application.Tests/
│  ├─ Anex.Infrastructure.Tests/
│  ├─ Anex.Gateway.Tests/
│  ├─ Anex.Client.Core.Tests/
│  ├─ Anex.Cli.Tests/
│  ├─ Anex.Desktop.Tests/
│  └─ Anex.EndToEnd/                 # Playwright
├─ compose.yaml
└─ docs/
```

### 4.1 共享层与客户端核心

| 项目 | 职责 | 依赖者 |
| --- | --- | --- |
| `Anex.Core` | `TraceId`、`ApiVersion`、统一结果、时钟、空值处理等平台无关基础原语 | 所有 .NET 项目 |
| `Anex.Contracts` | API DTO、事件信封、Problem Details、OIDC/设备/Token/连接器/模型调用契约 | 后端、CLI、桌面端 |
| `Anex.Protocol` | HTTP 头常量、JSON 命名策略、SSE 事件解析、OpenAI/Anthropic 协议适配 | 后端兼容接口、Client Core |
| `Anex.Client.Core` | 类型化 API Client、认证流程、Token 轮转、系统凭据存储、本地连接器 | CLI、桌面端 |

共享层规则：

- `Anex.Core`、`Anex.Contracts` 不依赖 ASP.NET Core、EF Core、Avalonia 或 CLI 框架。
- `Anex.Protocol` 可以依赖 ASP.NET Core 的 HTTP/SSE 类型，但不能依赖后端业务模块。
- 后端、CLI 和桌面端不得相互引用。
- 前端 TypeScript 类型由 OpenAPI 生成，存放在 `frontend/shared/api-schema.ts`，不手写第二份 DTO。
- 共享契约变更必须保持向后兼容或升级 API 版本。

### 4.2 后端模块划分

| 模块 | 主要职责 |
| --- | --- |
| Authentication | OIDC/第三方身份提供方适配、可选本地密码认证、身份绑定、令牌签发/轮转/撤销、设备会话、工作负载身份 |
| Identity | 组织树、用户、角色、权限、数据范围、组织同步和迁移 |
| Suppliers | 企业供应商、多凭据、Endpoint、区域、健康检查和变更通知 |
| Models | 模型映射、别名、版本、能力、价格、上下架和 models.dev 同步 |
| Routing | 路由 DAG、策略、权重、组织条件、故障转移、模拟和发布 |
| PersonalRouting | 员工个人路由、个人供应商、凭据托管和路由状态 |
| Resources | 提示词、SKILL、工具、MCP 注册、授权、配额和发布 |
| Assets | 使用洞察、候选评分、资产化、共享范围、生命周期和审计 |
| Cost | 用量、价格、汇率、预算、分摊、异常和估算校准 |
| Quota | 请求、Token、并发、配额和超额策略 |
| Security | 内容安全、数据分类、出口控制、保留、删除、零数据保留和法律保全 |
| Audit | 管理审计、工具审批事件、防篡改、检索和导出 |
| Alerts | 告警规则、通知、确认、抑制、升级和分派 |
| Telemetry | 使用事件、调用明细、Trace、失败分析、慢请求和统计 |
| DeveloperPortal | API 文档、模型目录、在线测试、工作负载配额和调用明细 |
| Configuration | 配置版本、差异、校验、灰度、回滚、运行模式和诊断 |

### 4.3 依赖方向

```mermaid
flowchart LR
  subgraph Shared[共享层]
    Core[Anex.Core]
    Contracts[Anex.Contracts]
    Protocol[Anex.Protocol]
    Core --> Contracts
    Contracts --> Protocol
  end

  Domain[Anex.Domain] --> Core
  Application[Anex.Application] --> Domain
  Application --> Contracts
  Infrastructure[Anex.Infrastructure] --> Application
  Gateway[Anex.Gateway] --> Application
  Gateway --> Infrastructure
  Gateway --> Protocol

  ClientCore[Anex.Client.Core] --> Core
  ClientCore --> Contracts
  ClientCore --> Protocol
  Cli[Anex.Cli] --> ClientCore
  Desktop[Anex.Desktop] --> ClientCore
```

> 箭头 `A --> B` 表示 A 依赖 B。

- `Anex.Domain` 只依赖 `Anex.Core`，不依赖 Contracts、Protocol、EF Core、HTTP 或 ASP.NET Core。
- `Anex.Application` 依赖 `Anex.Domain` 和 `Anex.Contracts`，通过接口引用基础设施能力。
- `Anex.Infrastructure` 实现应用和领域接口，依赖 `Anex.Protocol`，不包含 HTTP Controller。
- `Anex.Gateway` 只负责传输、认证、模型绑定、流式输出和实时通信。
- `Anex.Client.Core` 依赖共享层，不被后端引用。
- CLI 和桌面端只引用 `Anex.Client.Core` 与共享契约，不引用后端项目。
- 跨模块调用优先通过领域事件或应用服务接口，不直接修改其他模块的表。

### 4.4 Anex 客户端、CLI 与本地连接器

Anex 客户端包含 CLI 和 Avalonia 桌面端。两者共享 `Anex.Client.Core`，包括认证、Token 轮转、系统凭据存储、配置和本地连接器能力。

CLI 面向熟练用户；桌面端面向不习惯命令行的员工。

#### 命令设计

| 命令 | 作用 |
| --- | --- |
| `anex login` | 使用授权码 + PKCE 或设备码，通过部署启用的身份源完成登录 |
| `anex logout` | 撤销当前设备会话和刷新凭证 |
| `anex status` | 显示当前账号、组织、设备、Token 到期时间和连接状态 |
| `anex token --print` | 输出短期 Bearer Token，供 Copilot CLI 凭据命令捕获 |
| `anex connect copilot` | 配置并启动 Copilot CLI 的 Anex 接入 |
| `anex connect zcode` | 配置 ZCode 本地代理和占位凭据 |
| `anex proxy` | 启动本地连接器代理，监听回环地址并注入短期 Token |
| `anex doctor` | 检查网络、IdP、网关、凭证和客户端兼容性 |

`anex connect copilot --launch` 等待子进程期间收到取消时，必须终止整个 Copilot 子进程树并等待退出，再停止本次启动的本地连接器；中断返回操作失败，不得遗留子进程或误报成功。Windows 在恢复主线程前把挂起的进程绑定到 Job Object，Linux 通过 `setsid`、macOS 通过系统 Perl 创建独立会话和进程组，避免父进程先退出后失去对后代的清理能力；隔离启动失败时直接返回操作失败，不回退到不受控进程。

#### 凭证存储

- 使用系统凭据管理器保存 Refresh Token：
  - Windows：DPAPI / Credential Manager。
  - macOS：Keychain。
  - Linux：Secret Service / libsecret。
- Access Token 默认只保存在内存中。
- `anex token --print` 只输出到 stdout，不写入日志、配置文件或 Shell 历史。
- CLI 不保存长期 Anex 身份 API Key。
- 凭据使用后轮转，检测重放并支持远程撤销。

#### 本地连接器

- `anex proxy` 使用嵌入式 Kestrel 仅监听 `127.0.0.1`。
- 上游请求携带 Anex 短期 Bearer Token。
- 支持 OpenAI 兼容和 Anthropic 兼容请求转发。
- 支持 SSE 流式响应、请求取消和超时；转发未声明 `Content-Length` 的 chunked 请求体时不得将其误判为空请求。
- 不提供公网监听，不允许远程设备连接本地代理。
- 代理日志默认脱敏，不记录 Token、Authorization 头和原始请求体。

#### CLI 发布

- 开发：`dotnet run --project src/client/Anex.Cli`。
- 发布：`dotnet publish src/client/Anex.Cli -c Release -r <rid> --self-contained true -p:PublishSingleFile=true`。
- 支持 `win-x64`、`win-arm64`、`osx-x64`、`osx-arm64`、`linux-x64`、`linux-arm64`。
- 分发文件不包含源码、appsettings 中的秘密或开发数据库。

#### Avalonia 桌面端

桌面端使用 Avalonia 11 + Material.Avalonia，与 CLI 共享客户端核心能力。

**第一阶段功能：**

- 通过部署启用的身份源登录和退出；外部 MFA 由身份提供方完成。
- 当前账号、组织、设备和 Token 状态。
- 一键复制当前短期 Token。
- 配置 Copilot CLI、ZCode 和 IDE 插件接入。
- 启动、停止和诊断本地连接器。
- 登录、轮转、撤销和网络诊断。
- 接收登录过期、设备撤销和连接异常通知。

**桌面端边界：**

- 个人路由和供应商配置继续在员工端 Web 页面完成，桌面端第一阶段不重复建设完整管理界面。
- 桌面端不保存长期 Anex 身份 API Key。
- 桌面端不绑定公网端口，本地连接器只监听回环地址。
- ZCode 配置失败时，桌面端只回滚本次操作新启动的连接器；操作前已运行的连接器保持运行，避免配置失败后遗留监听或中断既有会话。
- 桌面端与 CLI 使用同一套系统凭据管理器，不另存一份 Refresh Token。

**MVVM 结构：**

```text
Anex.Desktop/
├─ Views/          # MainWindow、登录页、状态页、客户端配置页、诊断页
├─ ViewModels/     # LoginViewModel、StatusViewModel、ClientConfigViewModel
├─ Services/       # 客户端服务、系统托盘、通知、凭据存储接口
├─ Controls/       # 仅复用 Material.Avalonia，不创建平行基础控件
└─ Resources/      # 主题、图标、多语言
```

**UI 约束：**

- 基础控件使用 Material.Avalonia，不另造 TextBox、ComboBox、DatePicker、CheckBox、RadioButton、Switch 或 Button。
- 尺寸、颜色、圆角、焦点、错误和禁用状态由 Material.Avalonia 主题统一管理。
- 页面只使用 Layout、Panel 和语义化控件组织页面，不硬编码主题令牌。
- 新增控件需求时优先扩展项目级样式或主题，不新建平行控件。

**桌面端发布：**

- 开发：`dotnet run --project src/client/Anex.Desktop`。
- Windows：`dotnet publish src/client/Anex.Desktop -c Release -r win-x64 --self-contained true`。
- macOS：`dotnet publish src/client/Anex.Desktop -c Release -r osx-arm64 --self-contained true`。
- Linux：`dotnet publish src/client/Anex.Desktop -c Release -r linux-x64 --self-contained true`。
- 第一阶段发布自包含可执行文件；安装包、自动更新和签名在第二阶段补充。

## 5. 前端设计

### 5.1 单应用、双布局

前端使用一个 Vite React 应用，但管理端和员工端拥有独立布局、导航、权限和路由树：

- `/admin/*`：侧栏管理布局，面向平台管理员、组织管理员、节点管理员和安全人员。
- `/employee/*`：员工工作台布局，只展示本人数据和公司只读信息。
- `/login`：统一登录入口，根据部署配置展示可用身份源和（可选）本地账号认证。
- `/auth/callback/:provider`：外部身份源回调；OIDC 可使用统一回调别名。
- 登录页只展示已启用的身份源；本地账号密码认证仅在部署方显式启用时显示。认证方式加载时显示进度，失败时显示内联错误和重试入口；只对被选中的身份源显示进行中状态，登录失败保留输入并显示可访问的错误提示。窄屏优先展示登录入口并保持顶部品牌区紧凑，登录前即可切换语言。
- 登录成功后只返回当前用户有权限访问的安全站内路径；服务端返回 401 且刷新失败时清理本地会话并返回登录页，保留原路径并提示重新登录。
- 管理端和员工端页面使用路由级懒加载，首屏只加载当前布局和登录所需代码，图表与表格随页面按需加载。
- 桌面侧栏可收起为图标栏，分组通过菜单打开，当前分组保持高亮；窄屏导航提供明确的关闭按钮、展开状态和关联区域。路由变化会同步展开当前分组、将当前项滚入可见区域并关闭移动抽屉。筛选栏在小屏使用纵向布局且不拉伸覆盖结果，顶栏保留当前页面名称，语言切换按钮不换行。
- 侧栏和窄屏顶栏均提供“查找页面”，也可用 `Ctrl+K` / `⌘K` 打开。只搜索当前工作区有权访问的页面，支持中英文名称、分组、路径、方向键和 Enter；从个人路由打开模型中心时保留原路由。快捷键不干扰弹窗或正在输入的文本。
- 详情抽屉和面板的标签与值通过共享字段组件按语言保留间隔，避免英文出现 `Label:value` 拼接；页面标题层级按 `h1 → h2 → h3` 递进，不把指标数值当作标题。
- 可点击的表格行同时支持在单元格上按 Enter 或空格打开详情，不拦截行内按钮和链接。详情抽屉以标题命名、以 Trace ID 等标识为说明；关闭后焦点回到原单元格。
- 总览的审批审计入口与调用详情的审计入口分别携带类型和 Trace ID 筛选条件；审计页以 URL 为筛选状态来源，刷新后保留条件，重置清除条件且不重复写入浏览历史。审批审计使用独立的组织范围查询，展示工具上报的状态、策略、审批人、原因和时间；未上报的字段显示为缺失，签名或哈希仅标记为已上报。全部类型同时展示管理操作和审批记录，按 Trace ID 检索时同时展示两类关联记录。总数按查询结果汇总，完整性信息按当前页实际记录展示，不把上报等同于已验证。
- 浏览器文档标题随当前路由和语言更新；路由路径变化后回到顶部并聚焦主内容，首次渲染不抢占焦点。调用分析、开发者门户、系统设置、接入与帮助等多标签组在窄屏使用可滚动标签和移动滚动按钮，标签与内容区域通过 `tabpanel` 语义关联。
- 个人路由由 URL 中的路由 ID 确定当前项；选择器、拓扑、详情和操作共享选中状态，保存后选中返回的 ID，删除后优先选择相邻项。“重新布局”重置缩放和平移并选中首条路由。
- 模型中心按模型 ID 跳转到已有路由或预填创建弹窗；返回管理入口时保留原选中项。员工模型摘要包含原生协议，前端仅展示已启用、已确认政策、有报价且协议兼容的个人供应商。模型绑定只读，修改供应商会清空原报价，保存失败保留草稿，启停或删除失败不误报成功。
- 模型中心、个人路由和供应商配置共享供应商摘要查询，不为每条记录额外请求详情。编辑和启停前加载当前个人供应商的完整配置，失败时保留原数据并允许重试。编辑弹窗支持 Enter 保存、未保存修改确认和受影响路由提示；模型价格按行分组，窄屏下换行展示。
- 管理端和员工端均依据探测响应的 `healthy` 判断连接测试结果，并刷新列表和已打开的供应商详情；员工可查看探测反馈和延迟，直接重试。从读取配置到提交完成的整个操作期间禁止重复操作和误关闭。
- 修改供应商前必须完成个人路由分页读取；依赖检查失败时允许重试，不允许在未知影响范围下修改配置。历史重复或空模型列表可进入编辑页修复，但不能原样保存或用于启停。模型 ID 按不区分大小写匹配，未配置区域保持为空。
- 复制操作统一处理 Clipboard API、权限拒绝和非安全上下文回退，只有实际复制成功才提示成功，失败时保留手动复制路径。
- 用户、组织及移动、供应商模型和身份提供方等管理端编辑弹窗同样保护未保存修改：关闭前确认，确认期间隐藏底层编辑弹窗，继续编辑保留字段和只写凭据，保存期间禁止误关闭。

优点：

- 共用 MUI 主题、API Client、表单、表格、DAG 和实时通道。
- 通过路由守卫和权限判断隔离数据能力。
- 后续可以拆成两个独立构建产物，而不需要重写业务组件。

前后端共享契约：

- 后端 OpenAPI 是唯一接口来源。
- 使用 `openapi-typescript` 生成 `frontend/shared/api-schema.ts`。
- 前端禁止手写与 `Anex.Contracts` 重复的 DTO；业务校验使用 Zod，并在接口边界转换。

生产构建将 React 框架依赖拆为独立 vendor chunk，页面级 MUI、图表和 DataGrid 仍按路由自动拆分；不得为了消除告警把全部 MUI 模块重新合并进首屏。

### 5.2 状态分层

| 状态 | 方案 | 示例 |
| --- | --- | --- |
| 服务端数据 | TanStack Query | 模型列表、调用记录、审计日志、告警 |
| 表单 | React Hook Form | 供应商、组织节点、个人路由、权限策略 |
| 全局 UI | MUI Theme + Context | 主题、通知、当前租户、当前用户 |
| 实时数据 | SignalR + Query Cache Invalidation | DAG 更新、指标、告警、使用事件 |
| 路由权限 | React Router + 权限映射 | `/admin/routing`、`/employee/routing` |
| 本地临时状态 | React state / URL 参数 | DAG 选中节点、弹窗、筛选条件 |

前端交互以 44px 作为窄屏触控目标基准，主题统一处理按钮、图标按钮、菜单项、导航项、表单输入根节点和带标签选择控件的触控尺寸；指标值使用自适应字号并避免金额被拆成多行。返回异步操作的按钮在执行期间显示进度并防止重复提交，结束后恢复可操作状态；失败时保留当前输入并提供可访问的错误提示。抽屉内切换账号状态时，执行中的按钮通过 `aria-disabled` 阻止重复操作并保留键盘焦点；成功后在同一按钮显示反向操作，用户可按 Escape 关闭抽屉。

### 5.3 DAG 实现

路由 DAG 使用自研 SVG 组件：

- 节点和边都由 React 数据模型生成。
- 节点位置按画布宽度计算，边使用三次贝塞尔曲线。
- 支持节点选择、添加模型/策略/供应商、边权重、组织条件、故障转移、自动布局和缩放。
- 管理端 DAG 编辑企业路由；员工端 DAG 只编辑个人路由。
- 两个 DAG 复用布局和渲染组件，但使用不同的数据源和权限。
- 员工端拓扑使用可聚焦的独立滚动区域，缩放工具和图例在图外显示，不覆盖节点和操作入口；管理端保留全画布编辑布局。

### 5.4 权限控制

前端权限不是安全边界，只用于界面控制：

- 后端必须对每个 API 独立校验身份、角色、数据范围和字段权限。
- 前端根据 `/api/v1/me/permissions` 或 JWT claims 生成菜单和按钮权限。
- 无权限页面直接返回 403，前端跳转无权限页。
- 隐藏按钮不能替代后端鉴权。

## 6. 后端设计

### 6.1 分层职责

| 层 | 职责 |
| --- | --- |
| Domain | 实体、值对象、领域规则、领域事件 |
| Application | 用例编排、事务、校验、DTO、查询和权限上下文 |
| Infrastructure | EF Core、外部 HTTP、Data Protection、可选 KMS/Vault、Hangfire、SignalR 持久化、事件存储 |
| Gateway | 路由、认证、模型绑定、流式响应、错误映射、SignalR、健康检查 |

### 6.2 请求处理流程

```mermaid
sequenceDiagram
    participant Client as React / CLI / Agent
    participant MW as API Middleware
    participant Auth as Authentication
    participant App as Application Service
    participant Domain as Domain
    participant DB as EF Core
    participant Upstream as 模型供应商

    Client->>MW: HTTP / SSE / SignalR
    MW->>Auth: 校验 Token / mTLS / 设备会话
    Auth-->>MW: 身份、组织、角色、范围
    MW->>App: 携带权限上下文
    App->>App: FluentValidation
    App->>Domain: 执行业务规则
    Domain->>DB: 读写和事务
    Domain-->>App: 结果 / 领域事件
    opt 模型调用
        App->>Upstream: 转发请求
        Upstream-->>App: 流式或普通响应
    end
    App-->>Client: 统一响应 / SSE
    Domain-->>Client: SignalR 实时事件
```

会话有效性仍在每个受保护请求上检查，但最近活动时间按五分钟间隔批量写入，避免只读请求产生重复 UPDATE。调用记录列表在数据库查询上完成计数、排序和分页，再映射当前页 DTO，禁止先加载全部历史记录。调用分析按相同的组织、时间与检索条件统计全部匹配记录，不以当前页估算全量成功率或 P95；P50、P95、P99 采用最近秩。总耗时至少 10 秒即为慢请求，与成功或失败独立；慢请求按耗时降序排列，零条记录不显示虚假的百分比。

管理端调用分析与员工使用记录把筛选、视图和分页保存在 URL，刷新或返回后恢复。搜索短暂防抖，旧版 `q` 在翻页时保留并转换为 `search`，变更筛选回到第一页。管理端默认最近 7 天，“全部时间”以 `range=all` 保存；服务端未指定时间时不额外限制日期。指标、模型用量、列表和导出共用相同的查询条件，慢请求视图始终限制总耗时至少 10 秒，模型用量可按模型下钻到请求。服务端翻页期间保留表格高度，错误可原地重试，无结果时可清除筛选。表格按容器宽度保留资源、结果及关键时间或延迟列，其余字段通过详情查看；详情按 Enter 或空格打开，Escape 关闭后恢复原单元格焦点。中文窄屏直接显示四个分析标签，表格分页和按钮同步本地化。手机端费用图改为横向条形图，完整保留模型名称。路由解释只使用实际记录；调用页面无需为显示名称额外加载用户和供应商目录。

### 6.3 事务与一致性

- 单模块写操作使用 EF Core 事务。
- 跨模块操作使用 **Outbox 模式**：业务数据和领域事件在同一事务写入，后台任务投递事件。
- 第一阶段不引入分布式事务和消息集群。
- 使用事件表实现至少一次投递、幂等和失败重试。
- 审计记录和关键配置变更必须与业务写入保持原子性。

#- 模型调用记录、Outbox 事件和对应的用量预占结算在同一事务提交；遥测持久化失败不得释放已成功调用的预占。上游尝试前保存不含原始提示词或响应的估算恢复意图，正常完成后用实际结算值覆盖；异常退出时恢复任务可幂等补写带有 `invocation_incomplete` 标记的估算调用记录并结算。过期预占通过调用记录上的 `ReservationId` 恢复结算，不依赖客户端可重复提供的 TraceId。存在活动预占时，预算只能调整限额，不能切换币种。

### 6.4 错误模型

统一错误结构：

```json
{
  "type": "https://anex.example/problems/model-not-found",
  "title": "模型不存在",
  "status": 404,
  "detail": "当前身份无权访问模型 code-model",
  "instance": "/api/v1/employee/models/code-model",
  "traceId": "01J..."
}
```

- 管理 API 和员工 API 使用 RFC 9457 Problem Details。
- 模型兼容接口保持 OpenAI / Anthropic 原生错误结构，同时返回 `X-Trace-Id`。
- 不在错误响应中泄露上游供应商、凭据或内部异常堆栈。

## 7. 数据库设计

### 7.1 SQLite 优先

开发配置：

```json
{
  "Database": {
    "Provider": "Sqlite",
    "ConnectionString": "Data Source=./anex-dev.db"
  }
}
```

生产切换：

```json
{
  "Database": {
    "Provider": "Postgres",
    "ConnectionString": "Host=db;Port=5432;Database=anex;Username=anex;Password=..."
  }
}
```

### 7.2 Provider 抽象

- `Anex.Infrastructure` 根据 `Database:Provider` 注册对应 DbContextOptions。
- 领域模型和业务代码不出现 SQLite 或 PostgreSQL 特有 API。
- 迁移分为 `Sqlite` 和 `Postgres` 两套基线迁移。
- 禁止在应用层手写 Provider 专属 SQL；必须使用 EF Core 查询或存储过程抽象。
- PostgreSQL 特有能力，如数组、JSONB、全文检索和分区，通过基础设施接口封装。

### 7.3 SQLite 注意事项

- 开发库使用 WAL 模式，开启外键约束。
- 单实例写入，不支持多进程高并发写。
- 对高频写入表，如 `UsageEvents` 和 `AuditLogs`，使用批量插入和后台归档。
- 大量 JSON 查询、全文检索和复杂报表不放在 SQLite，切换 PostgreSQL 后启用。
- CI 集成测试使用 PostgreSQL，不用 SQLite 验证生产并发行为。

### 7.4 核心表

| 表 | 说明 |
| --- | --- |
| `Organizations` | 组织树、节点负责人、继承策略、状态 |
| `Users` | 员工身份、所属组织、角色、状态 |
| `Roles` / `Permissions` / `RolePermissions` | RBAC 权限模型 |
| `UserDataScopes` | 用户、组织节点、工作负载数据范围 |
| `Sessions` | 设备会话、客户端、授权范围、本次登录的认证时间和认证方式、到期时间、最近活动 |
| `RefreshTokens` | 轮转凭证哈希、设备、过期、撤销状态 |
| `WorkloadIdentities` | 服务身份、mTLS 证书引用、配额和成本归集组织 |
| `Suppliers` | 企业供应商、协议、Endpoint、区域、状态 |
| `SupplierCredentials` | 多凭据、Data Protection 密文或可选 Vault/KMS 引用、状态和审计 |
| `PersonalSuppliers` | 员工个人供应商、Endpoint、模型、价格、状态 |
| `Models` | 逻辑模型、实际模型 ID、协议、能力、上下文、别名、版本 |
| `ModelPrices` | 模型价格、币种、生效时间、汇率 |
| `RouteDefinitions` | 企业路由 DAG 定义、版本、状态 |
| `RouteNodes` / `RouteEdges` | 模型、策略、供应商节点及边权重、条件、故障转移 |
| `PersonalRoutes` | 员工、路由名称、可选的逻辑模型 ID、策略、主/备用供应商与报价、状态 |
| `ResourceDefinitions` | 提示词、SKILL、工具、MCP 注册信息 |
| `ResourceAuthorizations` | 资源授权、配额、发布状态 |
| `AssetRecords` | 企业资产、负责人、资源版本、共享范围、生命周期 |
| `UsageEvents` | 模型、工具、MCP、审批事件和上下文心跳 |
| `CallDetails` | 请求明细、状态、Token、费用、延迟、Trace ID |
| `Budgets` / `Quotas` / `QuotaUsages` | 预算、配额和使用量 |
| `SecurityEvents` | 安全事件、风险、处置和必要上下文引用 |
| `AuditLogs` | 管理操作、凭证、授权、资产和配置变更 |
| `AlertRules` / `AlertEvents` | 告警规则、触发、确认、分派、抑制和升级 |
| `ConfigVersions` / `ConfigReleases` | 配置版本、差异、灰度、确认和回滚 |
| `OutboxEvents` | 事务内领域事件和投递状态 |

`Models` 的唯一约束为 `(SupplierId, Code)`，允许不同供应商使用相同的实际上游模型 ID；同一供应商内仍禁止重复模型编码。

### 7.5 敏感数据

- 凭据不存明文，使用 ASP.NET Core Data Protection 加密后保存；后续可替换为 Vault/KMS 引用。
- Access Token、Refresh Token 只保存哈希或不可逆标识。
- 原始提示词和模型响应默认不落库。
- 已注册提示词、SKILL 和企业资产按资源策略保存。
- 安全事件只保存触发时的必要上下文，并受字段权限控制。
- 工作区路径默认不上报，仓库远程地址只保存哈希。

## 8. 鉴权设计

### 8.1 员工登录

1. 登录页从 Anex 获取已启用的认证方式，可选择通用 OIDC/企业 SSO、飞书、钉钉；本地用户名/密码仅在显式开启后展示。
2. 外部身份源通过 OIDC/OAuth 适配器完成认证；本地认证在服务端校验已邀请用户的密码哈希和登录策略。
3. Anex 验证外部身份唯一标识并绑定现有 Anex 用户；拒绝未经确认的邮箱自动合并和歧义匹配。
4. Anex 根据本地用户、HR 组织同步和 RBAC 建立设备会话；外部 IdP Token 不透传给 Anex 客户端。
5. Anex 签发绑定 `employee_id`、`org_node_id`、`session_id`、`device_id`、`client_id`、`scope` 的短期 JWT。
6. Access Token 默认 15 分钟，Refresh Token 默认 8 小时且每次使用后轮转；客户端将凭证保存到系统密钥链或凭据管理器。
7. CLI 的 `anex status` 通过现有 `/api/v1/me/devices` 分页列表定位 `isCurrent` 会话，不依赖不存在的 `current` 路由；会话最近活动写入采用五分钟节流。
8. 浏览器回环登录监听器会忽略 favicon 等无关路径并继续等待授权回调；目标路径和 state 校验失败仍立即终止本次登录。
9. 浏览器登录只保存通过校验的站内返回路径；外部身份源回调、本地密码登录和会话过期恢复完成后，按用户权限返回原页面或默认工作区。刷新会话遇到 401/403 时清理本地会话并回到登录页；临时网络错误不误判为会话过期。

### 8.2 管理端登录

- 管理端复用已启用的身份源和同一设备会话体系；高权限角色可按组织策略要求企业 IdP MFA 或本地 MFA。
- 登录后根据角色、组织和数据范围加载菜单与 API 权限。
- 本地用户名/密码不是管理端专属账号体系；它是可选部署级认证方式，仅能认证已创建/邀请的 Anex 用户，授权仍由 Anex RBAC 决定。

### 8.3 服务间调用

- 使用工作负载身份、签名请求或 mTLS；也可使用绑定工作负载或员工的受限 API Key。
- API Key 仅保存哈希、创建时显示一次、限制授权范围和有效期，并支持撤销；不能访问管理 API。
- 工作负载身份绑定负责人、组织和费用归集节点。
- 工作负载调用使用独立服务日志和指标，不套用员工事件信封。

### 8.4 个人供应商凭据

- 员工首次填写后使用 Data Protection 加密保存，页面只显示“已配置”。
- 员工可替换、启停、删除，但不能查看明文。
- 使用、替换、删除均审计，日志不含明文。
- 只用于员工个人路由，不影响公司模型和公司路由。
- 员工离职或账号禁用后，个人供应商凭据和个人路由立即停用。

## 9. API 设计

### 9.1 管理 API

```text
/api/v1/admin/overview
/api/v1/admin/calls
/api/v1/admin/suppliers
/api/v1/admin/models
/api/v1/admin/models/models-dev/preview
/api/v1/admin/models/models-dev/import
/api/v1/admin/routing
/api/v1/admin/organizations
/api/v1/admin/users
/api/v1/admin/permissions
/api/v1/admin/devices
/api/v1/admin/resources
/api/v1/admin/assets
/api/v1/admin/costs
/api/v1/admin/quotas
/api/v1/admin/security
/api/v1/admin/alerts
/api/v1/admin/audit-logs
/api/v1/admin/developer-portal
/api/v1/admin/settings
/api/v1/admin/config-releases
```

- `POST /api/v1/admin/suppliers` 的 `credentialSecret` 是只写字段，服务端使用 Data Protection 加密后保存；`credentialReference` 只用于外部 Vault/KMS 引用，不能传明文密钥。供应商区域与凭据在同一事务中保存。
- `POST /api/v1/admin/models/models-dev/preview` 返回可供前端选择的供应商和分页模型列表，支持 `supplierNames`、`modelSearch`、`page` 和 `pageSize`。模型预览包含协议、上下文、最大输出、能力、每百万 Token 价格、币种、弃用状态和是否已配置。models.dev 的 `cost.input` 与 `cost.output` 已按每百万 Token 计价，直接映射，不重复放大。
- `POST /api/v1/admin/models/models-dev/import` 可按 `supplierNames` 与 `modelIds` 限定导入范围；模型选择 ID 使用 `供应商 ID/模型 ID`。已有供应商按显示名称复用，已有模型按供应商和模型 ID 判断，不跨供应商误判，也不覆盖自定义配置。
- 管理端路由编辑器按模型路由及版本单独加载，保存、校验和发布只作用于当前选中的路由，不把多个模型路由合并为一个 DAG。

### 9.2 员工 API

```text
/api/v1/me
/api/v1/me/workspace
/api/v1/me/models
/api/v1/me/routes
/api/v1/me/suppliers
/api/v1/me/usage
/api/v1/me/quotas
/api/v1/me/devices
/api/v1/me/approval-events
/api/v1/auth/device/challenge
/api/v1/auth/device/token
/api/v1/auth/token/refresh
/api/v1/auth/device/revoke
/api/v1/cli/connector/status
```

### 9.3 模型兼容接口

```text
/v1/models
/v1/chat/completions
/v1/responses
/v1/messages
/v1/embeddings
/v1/rerank
```

- OpenAI Chat Completions、OpenAI Responses、Anthropic Messages 保持原生协议。
- 支持 SSE 流式响应和非流式 JSON。
- 不提供 OpenAI 与 Anthropic 协议互转。
- 所有模型调用返回 `X-Trace-Id`，并写入调用明细和用量事件。

### 9.4 实时接口

```text
/api/v1/realtime/dashboard
/api/v1/realtime/alerts
/api/v1/realtime/routing
/api/v1/realtime/usage
```

Web 客户端通过 `accessTokenFactory` 携带内存中的 Access Token；页面刷新后若令牌尚未恢复，先调用刷新接口再协商连接。Token 不写入日志、配置文件或本地存储。

使用 SignalR，按角色和数据范围加入分组：

- `security`：授权安全人员。
- `org:{orgNodeId}`：组织节点及下级节点。
- `employee:{employeeId}`：员工本人。
- `workload:{workloadIdentityId}`：工作负载负责人。

## 10. 模型调用链路

```mermaid
sequenceDiagram
    participant Client as React / CLI / Agent
    participant Gateway as Anex Gateway
    participant Auth as Auth Service
    participant Policy as 安全 / 配额 / 出口策略
    participant Router as 路由 DAG
    participant Upstream as 模型供应商
    participant Telemetry as 事件与计量

    Client->>Gateway: 模型请求 + Token
    Gateway->>Auth: 校验身份、组织、设备、范围
    Auth-->>Gateway: 权限上下文
    Gateway->>Policy: 内容安全、限流、配额、预算、出口校验
    Policy-->>Gateway: 允许 / 阻断 / 降级
    Gateway->>Router: 解析模型、策略、条件和候选上游
    Router-->>Gateway: 命中路径和最终上游
    Gateway->>Upstream: 转发请求
    Upstream-->>Gateway: 流式或普通响应
    Gateway-->>Client: 统一响应 + Trace ID
    Gateway->>Telemetry: Token、费用、延迟、状态、资源关系
```

### 10.1 可靠性策略

- 自动重试：仅对幂等或可安全重试的请求生效，默认最多 2 次。
- 超时：按模型和接口配置，连接、首 Token、总超时分离。
- 熔断：错误率超过阈值时暂时摘除上游。
- 健康检查：定期探测，异常上游自动摘除并告警。
- 故障转移：按 DAG 故障转移链执行。
- 优雅降级：备用上游 → 缓存 → 明确错误。
- 背压：并发限制、排队、快速失败和过载保护。
- 调用方无感知：除非安全策略明确阻断，不改变客户端调用方式。
- 模型编码可能在不同供应商间重复；调用入口先按原生协议筛选，再按授权和明确的模型 ID 解析路由与配额，同协议候选按模型 ID 稳定排序，禁止依赖数据库返回顺序。
- Responses 流式结算读取 `response.completed.response.usage`，Anthropic 流式结算合并 `message_start.message.usage` 与后续根级 `usage`，缓存和推理 Token 也进入结算。
- 上游 Endpoint 拼接保留已配置的查询参数，并移除 Fragment，避免 Azure OpenAI 等兼容供应商丢失必要版本参数。

## 11. 后台任务

使用 Hangfire，RecurringJob：

| 任务 | 建议频率 | 说明 |
| --- | --- | --- |
| 组织 API 同步 | 每天 | 同步组织树、用户归属和负责人 |
| models.dev 同步 | 每天 | 同步供应商、模型、Endpoint、能力和价格 |
| 模型健康检查 | 每 1～5 分钟 | 探测可用性、延迟和错误率 |
| 供应商健康检查 | 每 1～5 分钟 | 企业供应商和个人供应商 |
| 成本估算校准 | 每小时 | 使用供应商实时计费信息校准 |
| 配额刷新 | 每日 / 每账期 | 重置周期配额，更新预算 |
| 内容保留清理 | 每日 | 到期删除，法律保全优先 |
| 告警升级 | 每分钟 | 未确认、未处理告警按层级升级 |
| Outbox 投递 | 持续 | 至少一次投递、幂等和重试 |
| 审计归档 | 每日 | 冷数据归档和校验和校验 |

HR 同步的超时和调用方取消都必须结束运行记录并保存失败状态，不能让任务永久停留在 `Running`。

## 12. 实时更新

- SignalR 推送指标、告警、使用事件、DAG 状态和配置发布结果。
- 前端收到实时事件后，使用 TanStack Query 的 `invalidateQueries` 刷新对应列表；路由事件按路由查询前缀失效，确保当前选中的模型路由版本也会更新。
- 指标事件只失效管理端和员工端总览；使用事件只失效总览、用量、审批、成本、配额和工作区，不能失效整个员工端查询树。告警、路由和配置发布保留各自资源前缀。
- 员工端 API 适配器不得调用管理端引用接口；个人配额和设备视图只使用 `/api/v1/me/*` 数据。
- 管理端和员工端复用会话面板，查询按端和当前用户隔离。完整分页以 `session.id` 去重，保留 `device.id` 供设备级撤销；筛选条件保存在 URL，快速连续修改时合并最新条件。单次退出同时提交设备和会话 ID，退出其他设备不调用全量登出。管理端只读权限不显示撤销操作，当前设备不可从列表撤销；影响范围变化时阻止继续确认。
- `notification` 中的人员和组织变更按目录资源刷新，不直接渲染服务端事件文本。会话撤销、实时 `sessionRevoked` 事件和迁移成功均刷新对应设备列表及当前会话概览。列表默认展示活跃会话，支持过期和撤销记录；详情展示原始认证方式、时间和权限。没有 MFA 样本时显示“未上报”，有样本时将 `0..1` 比例转换为百分比，不能将缺失指标显示为 0%。
- 组织、用户目录和同步历史独立查询，目录跨页读取完整结果；重复页或缺失数据阻止依赖完整目录的操作，不将请求失败显示成空目录。组织选择和用户列表组织筛选使用 URL 参数。目录写入按资源前缀失效，不能用带 `all` 的具体查询键代替前缀。树节点选中状态即时更新，避免路由过渡期间操作旧节点。
- `/admin/migration` 支持 `?user=<id>` 和 `?organization=<id>` 预选。员工调动从用户当前直属组织发起，子树移动指定新父节点和可选排序值。页面校验返回的变更对象和方向，确认使用服务端签发的一次性令牌，不在浏览器持久化。目录刷新导致来源或目标失效时，原预览立即作废，不因选项恢复而重新打开。成功后失效组织、用户、设备、预算、配额和资源查询，提供目标组织用户和原组织详情入口。
- 员工用量指标明确区分总记录数与当前加载记录，成功率、费用和配额余额均来自真实接口，不展示固定演示百分比。
- 高频指标使用节流和批量推送，避免每个事件都刷新页面。
- 断线重连使用重连索引和事件补偿查询，不依赖实时通道保证数据最终一致。

## 13. 可观测性

可观测性分为 **基础日志** 和 **外部遥测导出** 两层：

### 13.1 基础日志（始终启用）

- Serilog 输出到控制台或本地日志文件。
- 统一字段：`traceId`、`employeeId`、`orgNodeId`、`model`、`supplierId`、`routeId`。
- 默认只记录元数据、错误和慢请求，不记录原始提示词、响应或凭据。
- 基础日志不依赖 Collector、Prometheus 或 SIEM。

### 13.2 外部遥测（可选，默认关闭）

通过配置开关启用：

```json
{
  "Observability": {
    "Enabled": false,
    "OtlpEndpoint": ""
  }
}
```

- `Enabled=false`：不注册 OpenTelemetry Exporter，不建立遥测连接，Trace 和 Metric 只在进程内生成或直接丢弃。
- `Enabled=true`：将 Trace、Metric、Log 通过 OTLP 导出到 Collector 或其他兼容系统。
- 启用后可选接入 Prometheus、Grafana、ELK/OpenSearch、Splunk、SIEM。
- 指标包括请求量、错误率、P95/P99 延迟、Token、成本、路由命中、重试、熔断和配额拒绝。
- 即使开启遥测，日志和指标中禁止出现 Token、供应商凭据、原始提示词和响应内容。

### 13.3 最小部署模式

```text
React 静态文件 / Anex Desktop / Anex CLI / 企业客户端
    ↓
ASP.NET Core 11
    ↓
SQLite
    ↓
企业 IdP / models.dev / 模型供应商
```

此模式只需要后端进程和 SQLite 文件，SignalR、Hangfire 和后台任务复用同一进程，不额外部署 Collector、Redis、消息队列或密钥服务。

## 14. 安全设计

- 全站 TLS，服务间高安全场景使用 mTLS。
- IdP Client Secret、Token 和供应商凭据不写入日志、命令行参数或前端代码；部署秘密只通过环境变量或平台 Secret 注入。
- 本地开发使用 User Secrets 和系统凭据管理器；部署秘密通过环境变量或平台 Secret 注入，不写入代码和前端。
- 需要落盘加密的凭据使用 ASP.NET Core Data Protection，密钥环保存在本地目录或持久卷；KMS/Vault 为后续可选适配。
- 每个 API 校验身份、角色、数据范围和字段权限。
- 管理操作二次确认：发布 DAG、删除供应商、禁用账号、变更保留策略等。
- 敏感数据按公开、内部、机密、敏感分级。
- 数据出口控制：敏感数据只能发往授权供应商或私有模型。
- 零数据保留模式优先于普通安全事件内容保留。
- 法律保全优先于到期删除。
- 审计日志只写、签名、校验和、归档和保留期限管理。
- 出站地址在创建校验、DNS 解析和实际连接阶段复用同一策略，拒绝未指定、广播、多播、私网、链路本地及其他非公网地址；回环例外仅用于显式开发配置。
- 认证限流按客户端 IP 与端点分区，模型限流按员工/工作负载身份分区，避免单个调用方耗尽全进程额度。
- 资产读取和迁移同时校验当前与目标组织；同步冲突列表按可见组织过滤。自定义角色更新必须加载并替换持久化权限，配置版本的持久化校验要求 `ConfigManage`。

## 15. 本地开发

### 15.1 前置条件

- .NET 11 SDK。
- Node.js 22+ 和 npm/pnpm。
- SQLite 支持（.NET 内置）。
- Docker Desktop（可选，用于 PostgreSQL 集成测试）。

### 15.2 初始化后端

仓库已存在 `Anex.slnx`，直接向该解决方案添加项目：

```powershell
# 共享层
dotnet new classlib -n Anex.Core -o src/shared/Anex.Core --framework net11.0
dotnet new classlib -n Anex.Contracts -o src/shared/Anex.Contracts --framework net11.0
dotnet new classlib -n Anex.Protocol -o src/shared/Anex.Protocol --framework net11.0

# 后端
dotnet new webapi -n Anex.Gateway -o src/backend/Anex.Gateway --framework net11.0
dotnet new classlib -n Anex.Domain -o src/backend/Anex.Domain --framework net11.0
dotnet new classlib -n Anex.Application -o src/backend/Anex.Application --framework net11.0
dotnet new classlib -n Anex.Infrastructure -o src/backend/Anex.Infrastructure --framework net11.0

# .NET 客户端
dotnet new classlib -n Anex.Client.Core -o src/client/Anex.Client.Core --framework net11.0
dotnet new console -n Anex.Cli -o src/client/Anex.Cli --framework net11.0
dotnet new install Avalonia.Templates
dotnet new avalonia.standalone -n Anex.Desktop -o src/client/Anex.Desktop --framework net11.0

dotnet sln Anex.slnx add src/shared/*/*.csproj src/backend/*/*.csproj src/client/*/*.csproj

# 后端依赖
dotnet add src/backend/Anex.Domain/Anex.Domain.csproj reference src/shared/Anex.Core/Anex.Core.csproj
dotnet add src/backend/Anex.Application/Anex.Application.csproj reference src/backend/Anex.Domain/Anex.Domain.csproj
dotnet add src/backend/Anex.Application/Anex.Application.csproj reference src/shared/Anex.Contracts/Anex.Contracts.csproj
dotnet add src/backend/Anex.Infrastructure/Anex.Infrastructure.csproj reference src/backend/Anex.Application/Anex.Application.csproj
dotnet add src/backend/Anex.Infrastructure/Anex.Infrastructure.csproj reference src/shared/Anex.Protocol/Anex.Protocol.csproj
dotnet add src/backend/Anex.Gateway/Anex.Gateway.csproj reference src/backend/Anex.Application/Anex.Application.csproj
dotnet add src/backend/Anex.Gateway/Anex.Gateway.csproj reference src/backend/Anex.Infrastructure/Anex.Infrastructure.csproj
dotnet add src/backend/Anex.Gateway/Anex.Gateway.csproj reference src/shared/Anex.Protocol/Anex.Protocol.csproj

# 客户端依赖
dotnet add src/client/Anex.Client.Core/Anex.Client.Core.csproj reference src/shared/Anex.Core/Anex.Core.csproj
dotnet add src/client/Anex.Client.Core/Anex.Client.Core.csproj reference src/shared/Anex.Contracts/Anex.Contracts.csproj
dotnet add src/client/Anex.Client.Core/Anex.Client.Core.csproj reference src/shared/Anex.Protocol/Anex.Protocol.csproj
dotnet add src/client/Anex.Cli/Anex.Cli.csproj reference src/client/Anex.Client.Core/Anex.Client.Core.csproj
dotnet add src/client/Anex.Desktop/Anex.Desktop.csproj reference src/client/Anex.Client.Core/Anex.Client.Core.csproj
```

安装主要 NuGet 包：

```powershell
dotnet add src/backend/Anex.Infrastructure package Microsoft.EntityFrameworkCore.Sqlite
dotnet add src/backend/Anex.Infrastructure package Microsoft.EntityFrameworkCore.Design
dotnet add src/backend/Anex.Gateway package OpenIddict.Server.AspNetCore
dotnet add src/backend/Anex.Gateway package Microsoft.AspNetCore.Authentication.JwtBearer
dotnet add src/backend/Anex.Gateway package Microsoft.EntityFrameworkCore.Sqlite
dotnet add src/backend/Anex.Gateway package Hangfire.AspNetCore
dotnet add src/backend/Anex.Gateway package Serilog.AspNetCore
dotnet add src/backend/Anex.Gateway package FluentValidation
# 可选：仅在启用外部可观测性时安装
dotnet add src/backend/Anex.Gateway package OpenTelemetry.Exporter.OpenTelemetryProtocol

# Anex CLI
dotnet add src/client/Anex.Cli framework-reference Microsoft.AspNetCore.App
dotnet add src/client/Anex.Cli package System.CommandLine
dotnet add src/client/Anex.Cli package Spectre.Console
dotnet add src/client/Anex.Cli package Microsoft.Extensions.Configuration
dotnet add src/client/Anex.Cli package Microsoft.Extensions.Configuration.UserSecrets
dotnet add src/client/Anex.Cli package Microsoft.AspNetCore.DataProtection

# Anex.Client.Core
dotnet add src/client/Anex.Client.Core framework-reference Microsoft.AspNetCore.App
dotnet add src/client/Anex.Client.Core package Microsoft.Extensions.Configuration
dotnet add src/client/Anex.Client.Core package Microsoft.AspNetCore.DataProtection

# Anex.Desktop
dotnet add src/client/Anex.Desktop package Material.Avalonia
dotnet add src/client/Anex.Desktop package CommunityToolkit.Mvvm
dotnet add src/client/Anex.Desktop package Microsoft.Extensions.Configuration
```

> EF Core、OpenIddict、Hangfire 和 MUI 的实际版本以 .NET 11 / Node 22 生态当前稳定版本为准。

### 15.3 初始化前端

```powershell
npm create vite@latest src/frontend -- --template react-ts
cd src/frontend
npm install
npm install @mui/material @mui/icons-material @emotion/react @emotion/styled
npm install @mui/x-data-grid @mui/x-charts
npm install react-router-dom @tanstack/react-query
npm install react-hook-form @hookform/resolvers zod
npm install @microsoft/signalr
npm run dev
```

### 15.4 运行

```powershell
dotnet run --project src/backend/Anex.Gateway
```

另开终端启动前端：

```powershell
npm run dev --prefix src/frontend
```

开发 CLI：

```powershell
dotnet run --project src/client/Anex.Cli -- login
```

开发桌面端：

```powershell
dotnet run --project src/client/Anex.Desktop
```

发布单文件 CLI：

```powershell
dotnet publish src/client/Anex.Cli -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

首次启动后端自动创建 SQLite 数据库并执行迁移和开发种子数据。

### 15.5 数据库迁移

```powershell
dotnet ef migrations add InitialSqlite \
  --project src/backend/Anex.Infrastructure \
  --startup-project src/backend/Anex.Gateway \
  --context AnexDbContext

dotnet ef database update \
  --project src/backend/Anex.Infrastructure \
  --startup-project src/backend/Anex.Gateway \
  --context AnexDbContext
```

切换 PostgreSQL 后使用独立迁移：

```powershell
dotnet ef migrations add InitialPostgres \
  --project src/backend/Anex.Infrastructure \
  --startup-project src/backend/Anex.Gateway \
  --context AnexDbContext
```

## 16. 测试策略

| 层级 | 工具 | 范围 |
| --- | --- | --- |
| 单元测试 | xUnit | 领域规则、路由计算、配额、成本、权限判断 |
| 应用测试 | xUnit + InMemory/Fake Repository | 用例编排、事务、事件 |
| 基础设施测试 | Testcontainers + PostgreSQL | EF Core 映射、查询、迁移、并发 |
| API 测试 | WebApplicationFactory | 认证、权限、错误模型、流式接口 |
| CLI 测试 | xUnit + 临时目录 | 命令解析、Token 轮转、安全存储、代理转发 |
| 桌面端测试 | xUnit + Avalonia Headless | ViewModel、登录流程、Token 状态、客户端配置和诊断 |
| 前端单元测试 | Vitest | 工具函数、权限映射、DAG 布局、表单校验 |
| 端到端测试 | Playwright | 登录、模型中心、路由 DAG、供应商配置、调用分析 |
| 契约测试 | OpenAPI + Schemathesis | 管理 API 和模型兼容接口 |

## 17. 部署演进

### 17.1 第一阶段：SQLite 单机

```text
React (Vite 静态文件)
      ↓
ASP.NET Core 11 (Kestrel)
      ↓
SQLite (单文件)
      ↓
企业 IdP / models.dev / 模型供应商
```

适用场景：

- 演示。
- 小团队内网试用。
- 功能闭环验证。

限制：

- 单进程写入。
- 不适合高并发、多实例和高可用。
- 复杂查询和全文检索能力有限。

### 17.2 第二阶段：PostgreSQL

切换内容：

- `Database:Provider` 改为 `Postgres`。
- 安装 `Npgsql` 和 PostgreSQL 迁移。
- 将 Hangfire、Outbox 和审计存储迁移到 PostgreSQL。
- 启用 JSONB、全文检索、分区和只读副本。
- 使用连接池、健康检查和优雅停机。

### 17.3 后续演进

- 将高频写入的 UsageEvents、AuditLogs 拆成独立存储或流处理。
- 按模块拆分服务，仅在瓶颈明确时执行。
- 引入消息队列实现跨服务最终一致性。
- 为 Anex Desktop 补充安装包、代码签名和自动更新。
- 接入企业 SIEM、DLP、KMS 和监控平台。

## 18. 配置建议

```json
{
  "Database": {
    "Provider": "Sqlite",
    "ConnectionString": "Data Source=./anex-dev.db"
  },
  "Auth": {
    "Authority": "https://idp.corp.example",
    "ClientId": "anex-employee",
    "AccessTokenMinutes": 15,
    "RefreshTokenHours": 8
  },
  "Security": {
    "SecretProtection": "DataProtection",
    "DataProtectionKeysDirectory": "./keys",
    "DefaultPromptRetention": "None",
    "SecurityContextRetentionDays": 30,
    "AuditRetentionDays": 365
  },
  "Observability": {
    "Enabled": false,
    "OtlpEndpoint": ""
  },
  "Models": {
    "DefaultTimeoutSeconds": 120,
    "MaxRetries": 2,
    "CircuitBreakerErrorRate": 0.05
  },
  "Cost": {
    "DefaultCurrency": "CNY",
    "RealtimeCalibration": true
  },
  "Realtime": {
    "EnableSignalR": true,
    "MetricPushIntervalSeconds": 5
  },
  "Logging": {
    "Level": "Information",
    "RedactCredentials": true
  }
}
```

## 19. 关键设计决策

| 决策 | 选择 | 原因 |
| --- | --- | --- |
| 部署形态 | 单进程 + SQLite + 前端静态文件 | 满足最小部署，不依赖额外中间件 |
| 服务拆分 | 模块化单体 | 第一阶段快速交付，避免分布式运维成本 |
| 前端应用 | 单 React 应用、双布局 | 共用组件和权限体系，同时隔离管理端与员工端 |
| DAG | 自研 SVG 组件 | 可控、可测试、与 MUI 风格一致 |
| 数据库 | SQLite 优先，PostgreSQL 为目标 | 降低本地开发成本，保持 Provider 抽象便于切换 |
| 认证 | OpenIddict + JWT + Refresh Token 轮转 + 可插拔身份源适配 | 通用 OIDC/企业 SSO 优先；飞书/钉钉可选；本地密码默认关闭并可配置启用 |
| CLI | .NET 11 + System.CommandLine + 本地连接器 | 面向熟练用户，提供自动化接入和 Token 输出 |
| 桌面端 | Avalonia 11 + Material.Avalonia | 面向不习惯命令行的员工，跨平台提供登录、状态和客户端配置 |
| 共享层 | Core + Contracts + Protocol | 后端、CLI、桌面端复用基础原语、API 契约和协议适配，避免重复实现 |
| 客户端共享核心 | Anex.Client.Core | CLI 与桌面端复用认证、Token、配置和本地连接器，避免行为分叉 |
| 服务认证 | 工作负载身份 / mTLS / 受限 API Key | 默认避免长期静态密钥，API Key 作为受限补充认证方式 |
| 后台任务 | Hangfire | 同步、健康检查、通知、清理和校准 |
| 实时 | SignalR | 指标、告警、DAG 和使用事件推送 |
| 事件一致性 | 事务 Outbox | 单库条件下保证业务与事件最终一致 |
| 个人供应商凭据 | 只写不可读 + Data Protection | 员工可维护，但 Key 不泄露，且不依赖外部密钥服务 |
| 可观测性 | 基础日志常开，OpenTelemetry 可选 | 最小部署不依赖 Collector，需要时按开关启用 |
| 秘密管理 | User Secrets / 环境变量 + Data Protection | 降低部署依赖，后续可替换 KMS/Vault |
| 路由模型 | 企业路由与个人路由同源、不同权限 | 同一套 DAG 领域模型，管理对象不同 |
| 模型协议 | 原生兼容，不互转 | 保持 OpenAI、Anthropic 客户端低迁移成本 |

## 20. 开发约束

所有前后端开发必须遵守 `docs/development-constraints.md`，包括：

- 前端统一复用 `src/components/ui` 和 `src/theme`，禁止平行 UI 组件。
- 表单控件只能使用 `AppTextField`、`AppSelect`、`AppDatePicker` 等基础组件。
- 页面禁止直接使用原生表单控件或 MUI 表单控件。
- 页面禁止硬编码主题颜色、间距、圆角和字体。
- 后端必须遵守分层、EF Core Provider 抽象、统一鉴权、秘密管理和可观测性开关约束。

## 21. 相关文档

- `docs/implementation-checklist.md`：分阶段实施任务、优先级和完成标准。
- `docs/development-constraints.md`：前后端强制开发规范和评审拒绝条款。
- `docs/prototype-menu-and-page-inventory.md`：菜单、页面和功能点主清单。
- `docs/enterprise-ai-gateway-features.md`：企业 AI 网关功能需求。
- `docs/employee-auth-and-telemetry-design.md`：员工授权、凭证轮转和使用事件设计。

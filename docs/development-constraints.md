# Anex 前后端开发约束

> 状态：强制开发规范
>
> 修改说明：2026-12-20 根据最终实现与安全审查结果更新；2026-12-23 补充组织与用户完整增删改查及共享响应式模态框约束；2026-12-31 补充跨页下钻、个人路由与异步操作约束。
>
> 适用对象：所有参与 Anex 管理端、员工端、模型网关和后台服务开发的成员。
>
> 本文是代码评审和合并检查的一部分。违反本文约束的代码不应合并。

## 1. 开发前必读

### 1.1 前端必读

开始任何前端开发前，必须先阅读：

- `src/components/ui` 下的现有组件。
- `src/theme` 下的主题配置。
- 相邻页面中已有组件的使用示例。
- `docs/technology-and-project-design.md`。
- `docs/prototype-menu-and-page-inventory.md` 中对应页面的功能说明。

如果 `src/components/ui` 或 `src/theme` 尚未创建，必须先按技术设计文档建立基础体系和主题，再开始业务页面开发。

### 1.2 后端必读

开始任何后端开发前，必须先阅读：

- `docs/technology-and-project-design.md`。
- `docs/enterprise-ai-gateway-features.md` 中对应需求。
- `docs/employee-auth-and-telemetry-design.md` 中涉及员工授权、凭证、事件和审批的约束。
- 相邻业务模块的 Controller、Application Service、Domain 实体和 EF Core 配置示例。

## 2. 技术栈约束

### 2.1 前端固定技术栈

本项目前端使用：

- React。
- TypeScript。
- MUI。
- Vite。
- React Router。
- TanStack Query。
- React Hook Form + Zod。
- MUI X DataGrid / Charts。
- SignalR .NET Client。

未经技术方案评审，不允许替换为 Vue、Angular、Tailwind、Ant Design、Next.js 或其他平行 UI 体系。

### 2.2 后端固定技术栈

本项目后端使用：

- .NET 11。
- ASP.NET Core 11。
- EF Core。
- SQLite 优先，PostgreSQL 通过 Provider 抽象切换。
- OpenIddict + JWT Bearer + Refresh Token 轮转。
- SignalR。
- Hangfire。
- Serilog。
- OpenTelemetry（可选，默认关闭）。

未经技术方案评审，不允许替换为其他运行时、ORM、认证方案或后台任务框架。

### 2.3 桌面端固定技术栈

Anex Desktop 使用：

- .NET 11。
- Avalonia 11。
- Material.Avalonia。
- CommunityToolkit.Mvvm。
- DryIoc。
- ASP.NET Core Data Protection + 系统凭据管理器。
- 共享 `Anex.Client.Core`。

未经技术方案评审，不允许替换为 WinForms、WPF、Electron、Qt 或其他桌面 UI 体系。

## 3. 前端 UI 组件约束

### 3.1 唯一 UI 来源

- `src/components/ui` 是基础 UI 组件的唯一来源。
- 页面和业务组件必须复用现有基础组件。
- 禁止创建与现有组件功能重复的平行组件。
- 禁止在页面目录中私自封装新的 TextField、Select、DatePicker、Checkbox、Radio、Switch 或 Button。

### 3.2 表单控件强制映射

| 需求 | 必须使用 |
| --- | --- |
| 单行文本输入 | `AppTextField` |
| 多行文本输入 | `AppTextField` 的多行模式 |
| 下拉选择 | `AppSelect` |
| 日期选择 | `AppDatePicker` |
| 开关 | `AppSwitch` |
| 单选 | `AppRadioGroup` |
| 多选 | `AppCheckboxGroup` |
| 按钮 | `AppButton` |
| 表格 | `AppDataGrid` 或项目已有表格组件 |

如果现有组件不满足需求：

1. 先阅读现有组件的 Props、样式和状态管理方式。
2. 优先扩展现有组件。
3. 不允许新建另一个输入框组件。
4. 扩展时必须保持所有页面原有外观和行为一致。

### 3.3 禁止直接使用的控件

页面代码禁止直接使用：

- 原生 `<input>`。
- 原生 `<textarea>`。
- 原生 `<select>`。
- MUI `TextField`。
- MUI `Select`。
- MUI `Checkbox`。
- MUI `Radio`。
- MUI `Switch`。

上述控件只能出现在 `src/components/ui` 的基础组件实现内部。

### 3.4 外观所有权

以下属性只能由 UI 组件和主题统一管理：

- 尺寸。
- 颜色。
- 圆角。
- 间距。
- 字体。
- 焦点状态。
- hover 状态。
- disabled 状态。
- error 状态。
- 错误提示。
- 辅助文本。

页面禁止使用 `sx`、`styled` 或内联样式覆盖 `AppTextField`、`AppSelect`、`AppDatePicker` 等基础组件的核心外观。

页面可以使用 `sx` 控制布局位置、宽度比例、显隐和间距排列，但不能改变基础组件的设计语言。

### 3.5 禁止浏览器默认样式

- 不允许使用浏览器默认样式的原生表单控件。
- 不允许通过 CSS 单独“修复”原生控件外观。
- 不允许使用 `outline: none` 等方式移除统一焦点样式。

### 3.6 复用优先级

修改页面时，按以下顺序选择组件：

1. 相邻页面已经使用过的组件。
2. `src/components/ui` 中功能匹配的现有组件。
3. 扩展现有组件。
4. 仅在确实不存在同类组件时，申请新增基础组件。

## 4. 前端布局约束

### 4.1 允许直接使用的布局工具

可以直接使用：

- MUI `Stack`。
- MUI `Box`。
- MUI `Grid`。
- HTML 语义化标签，例如 `main`、`section`、`form`、`label`、`header`、`nav`、`article`。

### 4.2 禁止绕过 UI 规范

- 不允许因为布局方便而绕过基础 UI 组件规范。
- 不允许用 `Box` 手工拼出一个新的输入框、下拉框或按钮。
- 不允许在页面中硬编码主题颜色、间距、圆角和字体。
- 颜色、间距、圆角、字体必须来自 `src/theme` 或设计令牌。
- 布局间距应通过 MUI spacing token、Grid gap 或 Stack gap 表达。

### 4.3 页面一致性

- 管理端和员工端共用主题和基础 UI 组件。
- 相同业务含义的组件必须使用相同实现。
- 页面级差异只能通过 Props、variant 或主题扩展表达，不能复制一套组件。
- 嵌套内容优先使用 `Panel`、`MetricRail` 的扁平 variant，避免重复卡片边框和阴影。

### 4.4 国际化与可访问性

- 所有系统生成的可见文案必须经过 `src/shared/i18n`，包括标题、说明、按钮、表格、图表、状态、错误、空态、通知和 ARIA 标签。
- 动态句子必须使用带参数的翻译模板，不得先拼接英文再翻译最终字符串。
- 状态、协议、能力等枚举由共享组件或统一映射本地化；用户名称、ID、模型编码、提示词和端点内容不得擅自翻译。
- 数字、百分比、日期和货币使用 `Intl` 并按当前语言格式化；DataGrid、图表和原生日期控件的内置文案也必须本地化。
- 管理端和员工端布局必须提供跳到主内容的链接、可见键盘焦点、语义化地标和可读的移动端导航。
- 抽屉、弹窗和长页面必须处理焦点、滚动和响应式溢出，不得遮挡当前聚焦元素。
- 管理端和员工端业务页面使用路由级懒加载，加载状态保留应用壳层；图表和表格等重依赖不得无条件进入首屏包。
- 900px 以下的主要交互控件、表单输入根节点和带标签的选择控件使用 44px 触控目标；移动导航必须同步当前分组、在路由变化时关闭，并提供可访问的关闭按钮和展开状态。
- 窄屏筛选栏和指标卡必须在 320px 宽度下保持可用，金额等指标值不得被拆成多行；纵向筛选栏不得使用百分比 `flex-basis` 导致输入框高度拉伸或覆盖结果，无筛选条件时禁用重置按钮。
- 异步设置加载完成前必须禁用依赖该设置的编辑控件，避免用户输入被随后返回的初始值覆盖。
- 多标签组在窄屏必须使用可滚动 Tabs 和移动滚动按钮，不能裁切后续标签；标签必须关联带 `role="tabpanel"`、`aria-labelledby` 和可聚焦区域的内容面板；浏览器文档标题随当前路由和语言更新。
- 移动端顶栏必须保留当前页面名称，隐藏根级面包屑不得把当前标题挤成省略号；语言切换控件必须单行显示并保持触控尺寸。
- 详情标签与值必须通过共享 `DetailField` 或等效本地化间隔输出，不得出现英文 `Label:value` 拼接；页面标题层级不得跳级，指标数值不得渲染为标题。
- 可点击的 `AppDataGrid` 行须支持键盘打开详情，不抢占行内控件的按键；详情抽屉要有可访问名称，关闭后恢复触发位置的焦点。跨页下钻携带的筛选条件必须在目标页面实际生效并可重置。
- 路由路径变化后必须回到页面顶部并把键盘焦点移到主内容区域，首次渲染不得抢占焦点；查询参数或同页状态变化不触发该重置。
- 复制操作只有在浏览器确认成功后才能显示成功反馈；Clipboard API 不可用或权限被拒绝时必须尝试兼容复制，仍失败时提示用户手动复制，不得产生未处理异常或误报成功。
- 实时事件只刷新受影响的查询族，禁止用 `['anex']` 或整个员工端前缀刷新设备、供应商、API Key 等无关数据。
- 登录页的认证方式加载、失败和重试必须有可见状态；每个身份源独立展示进行中状态，登录失败保留输入并显示内联错误。窄屏登录入口不得被宣传内容推到首屏之外，顶部品牌区保持紧凑并允许登录前切换语言。
- 登录成功后的跳转目标必须来自白名单内部路径并按权限校验；会话过期时清理本地会话并返回登录页，保留原路径和过期提示。
- 页面中的“重新布局”等画布重置操作必须实际重置缩放和平移，不能只显示提示而不改变视图。
- 选择控件的可访问名称只包含字段标签，不拼接当前选项。跨页传递模型或路由时使用稳定 ID；路由选择、详情、拓扑和操作目标必须一致，刷新后恢复选中项。
- 个人路由只允许选择已启用、已确认政策、有报价且协议兼容的供应商；更换上游依赖后必须清空失效的下游值，不得把路由名称当作已绑定模型编码。

### 3.7 模态框与编辑交互

- 所有弹窗必须使用共享的 `AppDialog`，确认类弹窗使用 `ConfirmDialog`，不得在页面中直接使用 MUI `Dialog`。
- 编辑类模态框必须使用足够宽的响应式尺寸：默认 `size="md"`，字段较多或包含多列的编辑表单使用 `size="lg"` 或 `size="xl"`；`size="xs"` / `size="sm"` 仅用于二次确认或极短提示。
- 页面不得通过 `maxWidth`、固定像素宽度或局部 `sx` 覆盖把编辑模态框重新压窄。
- `AppDialog` 负责全宽响应式布局、固定标题区、可滚动内容区和固定操作区；移动端操作按钮纵向排列并保持可点击尺寸。
- 编辑表单优先使用两列网格或清晰分组，避免在宽弹窗中堆叠大量全宽短字段；标题、说明和操作按钮保持清晰层级。
- 弹窗标题必须通过 `aria-labelledby` 只关联标题文本，说明通过 `aria-describedby` 关联，避免把整段说明或关闭按钮读进可访问名称。
- 确认或创建操作进行中必须禁用遮罩、Escape、关闭按钮和取消操作，避免请求结果与已关闭界面状态不一致。个人路由支持 Enter 提交，提交中防止重复请求；保存失败保留草稿并允许重试，启停和删除失败保留原状态，不得提前显示成功。只显示一次的密钥弹窗必须通过明确的“完成”操作关闭，不得因遮罩或 Escape 意外丢失。
- 包含未保存修改的编辑弹窗在通过遮罩、Escape、关闭或取消退出前必须显示放弃更改确认；确认期间隐藏底层编辑弹窗，选择继续编辑必须保留所有字段和凭据输入，保存期间同样禁止误关闭。管理端用户、组织/移动、供应商模型和身份提供方编辑流程必须遵循同一规则。

## 5. 前端完成前自查

提交代码前必须逐项确认：

- [ ] 是否出现原生 `input`、`textarea`、`select`？
- [ ] 是否出现页面直接导入 MUI `TextField`、`Select`、`Checkbox`、`Radio`、`Switch`？
- [ ] 是否新增了与现有组件功能重复的组件？
- [ ] 是否用 `sx` 或内联样式破坏了统一外观？
- [ ] 是否复用了项目中已有的组件？
- [ ] 是否硬编码了主题颜色、间距、圆角或字体？
- [ ] 是否阅读了 `src/components/ui`、`src/theme` 和相邻页面示例？
- [ ] 表单校验、错误提示、禁用和加载状态是否由基础组件统一管理？
- [ ] 所有系统文案、状态、图表、表格和错误是否已完成 English/简体中文本地化？
- [ ] 数字、日期、货币和百分比是否按当前语言格式化？
- [ ] 布局是否提供跳过导航、键盘焦点、语义化地标和移动端导航？
- [ ] 编辑模态框是否使用共享 `AppDialog` 的合适宽度等级，并在移动端无横向溢出？进行中操作、一次性密钥和未保存修改是否防止误关闭或丢失？
- [ ] 路由是否按需加载，移动导航和筛选栏是否在 320px 下无溢出且支持键盘操作？
- [ ] 窄屏标签组是否可达，表单触控目标、路由标题与焦点重置、复制反馈和实时查询失效范围是否符合约束？
- [ ] 窄屏筛选栏是否与结果无重叠，移动端顶栏当前页面名称是否可见，语言切换是否单行显示？登录页是否在首屏展示入口并支持登录前切换语言？
- [ ] 详情标签与值是否有可读间隔，页面标题层级是否连续，帮助等标签页是否正确关联 `tabpanel`？
- [ ] 登录页认证方式加载失败是否有可见错误和重试，登录进行中是否只标识当前身份源，错误是否内联保留输入？登录返回路径和会话过期恢复是否安全并按权限？

## 6. 后端架构约束

### 6.1 分层约束

- `Anex.Domain` 不依赖 ASP.NET Core、EF Core、HTTP、Vault/KMS 或具体基础设施。
- `Anex.Application` 负责用例编排、事务、校验和权限上下文，不直接访问数据库。
- `Anex.Infrastructure` 实现 EF Core、Data Protection、外部 HTTP、Hangfire、SignalR 持久化和事件存储。
- `Anex.Gateway` 只负责传输、认证、模型绑定、流式输出、实时通信和后台任务入口。
- 禁止在 Controller 中直接写业务逻辑或直接操作 `DbContext`。
- 禁止跨模块直接操作其他模块的数据表，优先使用领域事件或应用服务接口。

### 6.2 数据库约束

- 所有持久化必须通过 EF Core。
- 业务代码不得出现 SQLite 或 PostgreSQL 专属 API。
- Provider 专属 SQL 必须封装在基础设施层，并提供抽象接口。
- 模型变更必须同时提供 SQLite 和 PostgreSQL 迁移。
- 禁止在仓库中提交开发数据库文件、Data Protection 密钥或本机连接字符串。
- SQLite 用于本地开发和最小部署；并发和复杂查询验证必须使用 PostgreSQL。
- 调用记录、文件和批处理等大列表必须在数据库查询上完成计数、筛选、排序和分页后再映射 DTO，禁止先加载全量实体；游标过滤与排序必须使用一致的比较规则，页码偏移计算不得溢出。
- 代理上游的下载流必须明确所有权；调用方释放下载流时同步释放上游 `HttpResponseMessage`，失败路径也必须清理响应。

### 6.3 认证与权限约束

- 所有 API 必须经过统一认证中间件。
- 每个接口必须校验身份、角色、数据范围和字段权限。
- 前端隐藏按钮不能替代后端鉴权。
- 员工接口只能访问本人数据或公司只读模型、默认供应商和组织配额信息。
- 管理接口按平台管理员、组织管理员、节点管理员和安全审计人员的数据范围授权。
- 工作负载调用使用工作负载身份或 mTLS；同时支持受限 API Key 作为补充认证方式，API Key 仅保存哈希、限制授权范围和有效期、可撤销且不能访问管理 API。
- 资产详情、资产迁移、同步冲突和配额主体必须校验组织范围；迁移同时校验源组织与目标组织，非平台管理员不得管理全局配额。
- 自定义角色更新必须加载并替换已有权限集合，名称先 Trim 再校验空值和 `PlatformAdmin` 保留名；配置版本状态校验要求 `ConfigManage`。

### 6.4 秘密与凭据约束

- 禁止把 Token、IdP Client Secret、数据库密码或供应商凭据写入代码、前端、日志和命令行参数。
- 本地开发使用 User Secrets 和系统凭据管理器。
- 部署秘密通过环境变量或部署平台 Secret 注入。
- 需要落盘加密的凭据使用 ASP.NET Core Data Protection。
- Data Protection 密钥环放在 `keys` 目录或持久卷，不得提交到仓库。
- 供应商凭据只写不可读，页面不得回显明文。个人供应商编辑与启停须先取得当前详情，不得以请求失败后的空值覆盖认证、区域或模型价格；协议保持原生值。
- 供应商连接测试仅在 `healthy=true` 时提示成功。失败结果也刷新健康状态，提交期间禁止重复操作和误关闭。
- KMS/Vault 只能作为可选适配，不能成为最小部署的强制依赖。
- 个人供应商 Endpoint 必须经过 SSRF 校验；生产环境禁止回环、私网、链路本地和云元数据地址，Development 的回环 mock 例外必须显式启用。
- 上游 HTTP 客户端必须禁用自动重定向，并在连接回调中重新解析、校验并固定目标 IP，同时保留原始 Host/SNI，防止重定向和 DNS 重绑定绕过。
- 出站地址校验必须拒绝未指定、广播、多播、私网、链路本地及其他非公网目标，并适用于供应商、目录同步、健康检查和 HR 同步。
- 认证限流按客户端 IP 与端点分区，模型限流按员工或工作负载身份分区，禁止所有调用方共享一个固定窗口计数器。

### 6.5 可观测性约束

- Serilog 基础日志始终启用。
- OpenTelemetry 外部遥测默认关闭。
- 只有 `Observability:Enabled=true` 时才注册 Exporter 和连接外部系统。
- 日志和指标禁止包含 Token、供应商凭据、原始提示词和响应内容。
- 不允许因为开启可观测性而引入额外的部署依赖。

### 6.6 API 与兼容接口约束

- 管理 API 和员工 API 使用 `/api/v1` 版本前缀。
- 错误响应使用 Problem Details，并返回 `traceId`。
- OpenAI、OpenAI Responses、Anthropic Messages 兼容接口必须保持原生协议。
- 不提供 OpenAI 与 Anthropic 协议互转。
- 模型调用必须写入 Trace、Token、费用、状态和资源使用关系。
- Responses 和 Anthropic 流式计量必须解析原生嵌套 usage，并保留缓存与推理 Token；同名模型按协议、授权和明确模型 ID 解析路由与配额。
- 上游 Endpoint 拼接必须保留配置的查询参数并移除 Fragment。
- Web API Client 必须保留显式 Content-Type 和 `URLSearchParams` 请求体，授权码交换使用 `application/x-www-form-urlencoded`，不得被默认 JSON 头覆盖。

### 6.7 后台任务约束

- 定时任务统一使用 Hangfire。
- 不允许在请求处理中执行长时间同步、健康检查、清理或通知任务。
- 后台任务必须支持幂等、重试、并发控制和失败日志。
- 第一阶段后台任务与 API 同进程运行，不单独部署 Worker 服务。
- HR 同步超时和调用方取消必须结束运行记录并保存失败状态，不得永久停留在 `Running`。

### 6.8 测试约束

- Domain 和 Application 变更必须包含单元测试。
- EF Core 查询和迁移必须包含 PostgreSQL 集成测试。
- 认证、权限、错误模型和流式接口必须包含 API 测试。
- 前端组件和表单校验必须包含 Vitest 测试。
- 关键用户流程必须包含 Playwright 端到端测试。

### 6.9 Anex CLI 约束

- CLI 必须使用 .NET 11 + System.CommandLine，与后端保持同一语言和发布生态。
- 命令名称和参数必须保持稳定：`anex login`、`anex logout`、`anex status`、`anex token --print`、`anex connect copilot`、`anex connect zcode`、`anex proxy`、`anex doctor`。
- CLI 不得保存长期 Anex 身份 API Key。
- Refresh Token 必须保存到系统凭据管理器，不得写入普通配置文件、日志或 Shell 历史。
- `anex token --print` 只能输出到 stdout，禁止重定向到文件或日志。
- 本地连接器默认只能监听 `127.0.0.1`，禁止绑定公网地址。
- 本地代理日志必须脱敏，不得记录 Authorization 头、Token、连接器凭据或原始请求体。
- 本地代理必须验证每次启动生成的随机会话连接器凭据，并校验 Host/Origin，防止本地非授权进程和 DNS 重绑定调用。
- 本地代理必须保留 chunked 请求体，不能把缺少 `Content-Length` 的模型请求误判为空请求；回环登录监听器应忽略无关浏览器路径并继续等待有效回调。
- CLI 发布必须支持 Windows、macOS 和 Linux，并优先提供单文件、自包含产物。
- CLI 命令、Token 轮转、安全存储和代理转发必须包含自动化测试。
- `anex status` 使用现有 `/api/v1/me/devices` 列表定位当前会话，不调用不存在的 `/current` 路由。

### 6.10 Anex Desktop 约束

- 桌面端必须使用 Avalonia 11 + Material.Avalonia，不引入 WinForms、WPF 或第二套 UI 控件体系。
- 桌面端与 Anex CLI 必须共享 `Anex.Client.Core`，不允许各自实现一套认证、Token 轮转或本地连接器。
- MVVM 使用 CommunityToolkit.Mvvm，依赖注入使用 Avalonia 默认 DryIoc。
- 基础控件必须使用 Material.Avalonia 的 TextBox、ComboBox、DatePicker、CheckBox、RadioButton、Switch 和 Button。
- 禁止创建与 Material.Avalonia 基础控件功能重复的桌面控件。
- 尺寸、颜色、圆角、焦点、错误和禁用状态由 Material.Avalonia 主题统一管理。
- 页面禁止硬编码主题颜色、间距、圆角和字体。
- Refresh Token 必须保存到系统凭据管理器，不得写入普通配置文件、日志或缓存文件。
- 本地连接器默认只能监听 `127.0.0.1`，禁止绑定公网地址。
- 桌面端不保存长期 Anex 身份 API Key。
- 必须支持 Windows、macOS 和 Linux，并提供自包含发布产物。
- ViewModel、登录流程、Token 状态、客户端配置和诊断必须包含 Avalonia Headless 测试。

### 6.11 共享代码约束

- `Anex.Core`、`Anex.Contracts`、`Anex.Protocol` 必须位于 `src/shared`，不得放在某个后端或客户端项目内。
- `Anex.Core` 和 `Anex.Contracts` 不得依赖 ASP.NET Core、EF Core、Avalonia、System.CommandLine 或 Spectre.Console。
- `Anex.Protocol` 可以包含 HTTP/SSE 和模型协议适配，但不得依赖后端业务模块。
- CLI 和桌面端只能引用 `Anex.Client.Core` 与共享层，禁止引用 `Anex.Domain`、`Anex.Application`、`Anex.Infrastructure` 或 `Anex.Gateway`。
- 后端可以引用共享层，但共享层不得反向引用后端。
- 前端 TypeScript 类型必须由 OpenAPI 生成，禁止手写第二份 DTO。
- 共享契约变更必须保持向后兼容，或通过 API 版本升级处理。
- 禁止在共享层中存放数据库实体、EF Core 配置或具体基础设施实现。

## 7. 后端完成前自查

- [ ] 是否遵守 Domain、Application、Infrastructure、Gateway 分层？
- [ ] 是否在 Controller 中直接操作数据库或写业务逻辑？
- [ ] 是否引入了 Provider 专属 SQL 或未提供 PostgreSQL 迁移？
- [ ] 是否在所有 API 中执行了身份、角色和数据范围校验？
- [ ] 是否把秘密、Token 或凭据写入代码、日志或前端？
- [ ] 供应商凭据是否只写不可读？
- [ ] OpenTelemetry 是否按开关启用，默认是否关闭？
- [ ] 后台任务是否使用 Hangfire，并具备重试和幂等？
- [ ] 模型兼容接口是否保持原生协议？
- [ ] Anex CLI 是否使用系统凭据管理器，并避免记录 Token？
- [ ] Anex Desktop 是否复用 Material.Avalonia 和 `Anex.Client.Core`？
- [ ] 共享层是否位于 `src/shared`，且没有引用后端或客户端项目？
- [ ] CLI 和桌面端是否只引用共享层与 `Anex.Client.Core`？
- [ ] 本地连接器是否只监听回环地址？
- [ ] 是否补充了 Domain、Application、API、CLI、Desktop 或集成测试？

## 8. 评审拒绝条款

以下情况直接拒绝合并：

- 页面直接使用原生表单控件。
- 页面直接使用 MUI 表单控件。
- 新增与 `src/components/ui` 现有组件重复的组件。
- 用 `sx` 或内联样式覆盖基础组件的核心外观。
- 在页面中硬编码主题颜色、间距、圆角或字体。
- Controller 直接访问数据库或绕过 Application 层。
- 提交数据库文件、密钥、Token 或明文凭据。
- 将 OpenTelemetry 或 KMS/Vault 设为最小部署的强制依赖。
- 新增后台任务服务而没有明确性能和部署收益。
- CLI 将 Token 写入日志、配置文件或 Shell 历史。
- 本地连接器绑定公网地址或远程设备可访问。
- 桌面端使用 WinForms、WPF 或自造平行基础控件。
- 桌面端与 CLI 分别实现一套认证、Token 存储或本地连接器。
- 共享契约放在后端或某个客户端项目内。
- CLI 或桌面端引用后端 Domain、Application、Infrastructure 或 Gateway 项目。
- 前端手写与 OpenAPI 重复的 DTO。

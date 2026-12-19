# Anex 原型前端

> 状态：已停止维护。本目录仅保留历史交互验证材料，不再是设计依据。当前菜单、页面和功能设计请以 `docs/prototype-menu-and-page-inventory.md` 为准。

本目录包含 Anex 的管理端与员工端两套静态原型，保留原有中文文案、视觉风格和演示数据，不依赖构建工具或后端服务。管理端入口为 `index.html`，员工端入口为 `user/index.html`，两者独立导航、独立页面结构。

## 目录结构

```text
docs/
├── anex-prototype.html              # 旧入口，自动跳转到 prototype/index.html
└── prototype/
    ├── index.html                   # 管理端入口：公共 head、SVG sprite、侧栏、顶栏、页面容器与 toast
    ├── user/                        # 员工端独立原型
    │   ├── index.html               # 员工登录、授权、概览、模型中心与登录设备
    │   ├── README.md
    │   └── assets/                  # 员工端独立样式与交互
    ├── README.md
    └── assets/
        ├── styles.css               # 全部公共样式与响应式规则
        ├── app.js                   # 页面注册/加载、hash 路由、全局交互与 overlay 管理
        └── pages/
            ├── overview.js          # 运行总览、趋势图、聚合卡与统计范围切换
            ├── models.js            # 供应商分组、模型列表、统一配置 modal、models.dev 同步
            ├── routing.js           # 当前有效 DAG、节点抽屉、模拟器与节点编辑
            ├── organization.js      # 组织树、组织详情、用户管理、账号状态与 API 同步
            ├── auth.js              # 登录设备、会话状态与撤销会话
            ├── resources.js         # 使用洞察、资产候选、企业资产与资产化治理
            ├── cost.js              # 成本与预算静态页面
            ├── security.js          # 安全与合规静态页面
            ├── audit.js             # 管理操作与工具审批事件审计日志
            └── settings.js          # 系统设置静态页面
```

## 启动本地静态服务

在仓库根目录 `e:\repos\anex` 执行：

```powershell
python -m http.server 8080 --bind 127.0.0.1 --directory docs/prototype
```

然后访问：

```text
http://127.0.0.1:8080/         # 管理端
http://127.0.0.1:8080/user/   # 员工端
```

如果系统使用 Python 启动器，可将 `python` 替换为 `py`。所有脚本均为经典脚本且按顺序加载，也可以直接用浏览器打开 `docs/prototype/index.html`；推荐使用本地 HTTP 服务，以避免浏览器对本地文件施加的不同限制。

旧地址 `docs/anex-prototype.html` 会通过 meta refresh 和脚本跳转到 `./prototype/index.html`。

## 页面模块约定

- 每个 `assets/pages/*.js` 文件向 `window.ANEX_PAGES` 注册一个对象，格式为 `{ id, title, html, init }`。
- `html` 是完整的 `<section class="page" id="page-...">` 模板，首次加载时由 `app.js` 挂载到 `#page-root`。
- `init` 在页面挂载后执行一次，接收 `ctx = { toast, escapeHtml, showPage }`。切换页面不会重复初始化已挂载页面。
- 页面业务 modal/drawer 放在对应页面的 `html` 中，不进入公共 shell。
- 动态节点和列表交互优先在页面根节点使用事件委托，避免重新渲染后重复绑定。
- `data-toast`、`data-page-link`、侧栏 `data-page`、通用 `.segmented`（排除 `data-range`）由 `app.js` 全局委托处理。
- 带 `data-overlay-close` 的关闭按钮参与统一 Escape 处理；Escape 只关闭当前 z-index 最高的已打开 overlay。
- 全局搜索只过滤当前页面表格行；切换页面前会恢复本次搜索隐藏的行。

## 路由

页面使用 hash 路由，例如：

```text
http://127.0.0.1:8080/#overview
http://127.0.0.1:8080/#models
http://127.0.0.1:8080/#routing
```

未知 hash 会回退到 `overview`。浏览器前进/后退与手动修改 hash 均可切换页面。

## 数据与功能边界

当前页面全部使用静态演示数据。同步、保存、导出、发布和测试连接等操作保留原型交互与提示，不连接真实企业服务。`docs/*.md` 功能设计文档不在本目录重构范围内。

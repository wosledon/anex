/* eslint-disable react-refresh/only-export-components */
// Copyright 2026 Anex contributors
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
// http://www.apache.org/licenses/LICENSE-2.0
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
// Modified for models.dev supplier and model selection (2026-12-22).
// Modified for the soot and lime console redesign (2026-12-23).
// Modified to translate authentication provider and password sign-in copy (2026-12-24).
// Modified to translate device authorization copy (2026-12-25).

import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react'
import { zhExtra } from './zh-extra'

export type Locale = 'en' | 'zh-CN'

type I18nContextValue = {
  locale: Locale
  setLocale: (locale: Locale) => void
  t: (source: string, variables?: Record<string, string | number>) => string
}

const I18nContext = createContext<I18nContextValue>({ locale: 'en', setLocale: () => undefined, t: (source) => source })
const LOCALE_KEY = 'anex.locale'
let activeLocale: Locale =
  typeof localStorage !== 'undefined' && localStorage.getItem('anex.locale') === 'zh-CN' ? 'zh-CN' : 'en'

export function getLocale(): Locale {
  return activeLocale
}

export function localeTag(locale: Locale = activeLocale) {
  return locale === 'zh-CN' ? 'zh-CN' : 'en-US'
}

const zh: Record<string, string> = {
  'Authorize a device': '授权设备',
  'Device authorized. You can return to your application.': '设备已授权，可以返回应用。',
  'Check that this code matches the one shown in your application before authorizing it.': '授权前请确认此代码与应用中显示的代码一致。',
  'Device code': '设备代码',
  'Authorize device': '授权设备',
  'Device authorization failed.': '设备授权失败。',
  Workbench: '工作台',
  'Governance & operations': '治理与运营',
  'Developer center': '开发者中心',
  System: '系统',
  Workspace: '工作区',
  Administration: '管理端',
  'My workspace': '我的工作区',
  'AI operations console': 'AI 运营控制台',
  Overview: '概览',
  'Personal AI workspace': '个人 AI 工作区',
  'Call analysis': '调用分析',
  'Suppliers & models': '供应商与模型',
  Models: '模型',
  'Routing & reliability': '路由与可靠性',
  'Organizations & users': '组织与用户',
  Users: '用户',
  Migration: '迁移',
  'Directory sync': '目录同步',
  'Permissions & access': '权限与访问',
  'Workload identities': '工作负载身份',
  'Login & devices': '登录与设备',
  'Agent assets': '智能体资产',
  'Enterprise assets': '企业资产',
  'Agent resources': '智能体资源',
  Prompts: '提示词',
  'SKILL registry': 'SKILL 注册中心',
  'Tool registry': '工具注册中心',
  'MCP registry': 'MCP 注册中心',
  'Agent routing': '智能体路由',
  'Costs & budgets': '成本与预算',
  Budgets: '预算',
  'Quotas & rate limits': '配额与限流',
  'Rate limits': '速率限制',
  'Security & compliance': '安全与合规',
  'Retention & deletion': '保留与删除',
  'Legal hold': '法律保全',
  'Compliance reports': '合规报告',
  'Alert center': '告警中心',
  'Audit logs': '审计日志',
  'Developer portal': '开发者门户',
  Settings: '系统设置',
  'Config releases': '配置发布',
  Diagnostics: '诊断',
  'Workspace context': '工作区上下文',
  'Model center': '模型中心',
  'Personal routes': '个人路由',
  Suppliers: '供应商',
  'Usage records': '使用记录',
  'Approval events': '审批事件',
  'Quotas & costs': '配额与费用',
  'Cost details': '费用明细',
  'Login devices': '登录设备',
  'Connect & help': '接入与帮助',

  'Operations overview': '运营总览',
  'Model catalog': '模型目录',
  'Supplier / model': '供应商 / 模型',
  'Supplier & model catalog': '供应商与模型目录',
  'Supplier connection': '供应商连接',
  'Model mapping': '模型映射',
  'Actual model ID': '实际模型 ID',
  'Input / output price': '输入 / 输出价格',
  'Input price / 1M': '输入价格 / 百万 Token',
  'Output price / 1M': '输出价格 / 百万 Token',
  'Health & performance': '健康与性能',
  'Status / actions': '状态 / 操作',
  'Grouped by supplier': '按供应商分组',
  'Unified list': '统一列表',
  'Add supplier & model': '添加供应商与模型',
  'Save supplier & model': '保存供应商与模型',
  'Supplier and model created.': '供应商与模型已创建。',
  'Model created.': '模型已创建。',
  'Model updated.': '模型已更新。',
  'Supplier, model, ID or capability': '供应商、模型、ID 或能力',
  'Model status': '模型状态',
  'Configure': '配置',
  'models.dev import preview': 'models.dev 导入预览',
  'Apply updates': '应用更新',
  'models.dev catalog synchronized.': 'models.dev 模型目录已同步。',
  'Last synced: not yet in this session': '上次同步：本次会话尚未同步',
  'OpenAI Chat Completions': 'OpenAI Chat Completions',
  'Structured output': '结构化输出',
  'Multimodal': '多模态',
  'Text': '文本',
  'Tools': '工具',
  'Embedding': '向量化',
  'Rerank': '重排序',
  'Audio': '音频',
  'Configure supplier connections and their models in one place. models.dev provides the initial catalog template; custom settings always take precedence.':
    '在同一页面配置供应商连接及其下属模型。models.dev 作为初始模型目录模板，自定义配置始终优先。',
  'Models are grouped under their supplier. Configure the connection once, then maintain each upstream model below it.':
    '模型按供应商分组展示。供应商连接只需配置一次，随后在其下维护各上游模型。',
  'Create the supplier connection and its first model in one step.': '在同一流程中创建供应商连接及其首个模型。',
  'Select a models.dev supplier and model to auto-fill the connection, or enter a custom supplier manually.':
    '从 models.dev 选择供应商和模型即可自动填写连接信息，也可以手动输入自定义供应商。',
  'Entry method': '录入方式',
  'Select from models.dev': '从 models.dev 选择',
  'Enter manually': '手动输入',
  'Choose a supplier and model. Names, endpoints, protocols, capabilities and prices are filled from models.dev.':
    '选择供应商和模型后，名称、Endpoint、协议、能力和价格将自动从 models.dev 填入。',
  'Search suppliers': '搜索供应商',
  'models.dev supplier': 'models.dev 供应商',
  'Search models': '搜索模型',
  'models.dev model': 'models.dev 模型',
  'Already configured': '已配置',
  'Deprecated': '已弃用',
  'Catalog metadata is ready. Enter the supplier credential below, then save.':
    '目录信息已就绪。请在下方填写供应商凭据，然后保存。',
  'Write-only. Required for a new supplier; optional when updating an existing supplier.':
    '凭据只写不可读。新供应商必须填写；更新已有供应商时可选。',
  'Select a supplier and a model from models.dev first.': '请先从 models.dev 选择供应商和模型。',
  'Enter the supplier credential for the new supplier.': '请为新供应商填写凭据。',
  'The models.dev catalog could not be loaded.': '无法加载 models.dev 目录。',
  'The models.dev models could not be loaded.': '无法加载 models.dev 模型。',
  'Custom endpoint, credential, mapping, price, and status overrides are preserved.':
    '自定义 Endpoint、凭据、映射、价格和状态覆盖将保留。',
  '{count} providers without a supported API endpoint were omitted. Add them as custom suppliers.':
    '已省略 {count} 个不支持当前 API Endpoint 的供应商，请作为自定义供应商添加。',
  'Review the catalog changes before applying them. Custom endpoint, credential, mapping, price and status overrides will be preserved.':
    '应用前请核对模型目录差异。自定义 Endpoint、凭据、映射、价格和状态覆盖将保留。',
  'Supplier credentials are write-only and are never returned to the browser.': '供应商凭据只写不可读，绝不会返回到浏览器。',
  'User management': '用户管理',
  'Organization migration': '组织迁移',
  'Directory synchronization': '目录同步',
  'Permissions & access control': '权限与访问控制',
  'Agent usage insights': '智能体使用洞察',
  'Enterprise asset catalog': '企业资产目录',
  'Prompt library': '提示词库',
  'Agent routing & budgets': '智能体路由与预算',
  'Organization budgets': '组织预算',
  'Quotas & limits': '配额与限制',
  'Unified alert center': '统一告警中心',
  'System settings': '系统设置',
  'Configuration releases': '配置发布',
  'System diagnostics': '系统诊断',
  'Supplier configuration': '供应商配置',
  'Tool approval events': '工具审批事件',
  'Personal cost details': '个人费用明细',
  'Good afternoon': '下午好',
  'Sign in to Anex': '登录 Anex',
  'One signal desk for enterprise AI.': '一个统一的企业 AI 信号台。',
  'Trace every request, govern every route and keep personal workspaces private.':
    '追踪每次请求，治理每条路由，并保护个人工作区隐私。',
  'Choose an enabled sign-in method. MFA and conditional access stay with your identity provider.':
    '选择已启用的登录方式。MFA 和条件访问由身份提供商负责。',
  'Demo sessions use local mock data. Configure authentication providers and live API variables for deployment sign-in.':
    '演示会话使用本地模拟数据。部署登录前请配置认证身份源和实时 API。',
  'Continue with {provider}': '使用 {provider} 登录',
  'Continue with company SSO': '使用公司单点登录',
  'Or sign in with an account': '或使用账号登录',
  Email: '邮箱',
  'Sign-in password': '密码',
  'Sign in': '登录',
  'The sign-in details are incorrect.': '账号或密码错误。',
  'Sign-in options could not be loaded.': '无法加载登录方式。',
  'Sign-in could not start.': '无法开始登录。',
  'No sign-in method is configured. Ask your administrator to configure an identity provider.':
    '尚未配置登录方式，请联系管理员配置身份提供商。',
  'Development admin sign-in': '开发管理员登录',
  'Development employee sign-in': '开发员工登录',
  'Explore employee workspace': '预览员工工作区',
  'Explore admin console': '预览管理控制台',
  'Local preview': '本地预览',
  'Enterprise AI gateway': '企业 AI 网关',
  'Route every model call through one policy checkpoint. OpenAI, OpenAI Responses and Anthropic Messages keep their native protocols.':
    '让每次模型调用经过同一个策略检查点。OpenAI、OpenAI Responses 与 Anthropic Messages 保持各自的原生协议。',
  'Native protocols': '原生协议',
  'Route evaluation preview: model, policy and supplier': '路由评估预览：模型、策略与供应商',
  'Route evaluation': '路由评估',
  'Priority failover': '优先级故障转移',
  'Audit event recorded': '审计事件已记录',
  'Secure access': '安全访问',
  'Development sign-in failed.': '开发登录失败。',
  'Back to sign in': '返回登录',
  'Return to my workspace': '返回我的工作区',
  'Return to Anex': '返回 Anex',

  'Working…': '处理中…',
  Save: '保存',
  'Save changes': '保存更改',
  'Save supplier': '保存供应商',
  'Save model': '保存模型',
  'Save route': '保存路由',
  'Save budget': '保存预算',
  'Save quota': '保存配额',
  'Save policy': '保存策略',
  'Save rule': '保存规则',
  'Save draft': '保存草稿',
  Cancel: '取消',
  Close: '关闭',
  Confirm: '确认',
  Reset: '重置',
  Edit: '编辑',
  Delete: '删除',
  Enable: '启用',
  Disable: '停用',
  Publish: '发布',
  Validate: '校验',
  'Add supplier': '添加供应商',
  'Add model': '添加模型',
  'Add node': '添加节点',
  'Add personal supplier': '添加个人供应商',
  'Add rate limit': '添加速率限制',
  'Create node': '创建节点',
  'Create identity': '创建身份',
  'Create quota': '创建配额',
  'Create rule': '创建规则',
  'Create legal hold': '创建法律保全',
  'Create hold': '创建保全',
  'New personal route': '新建个人路由',
  'New security policy': '新建安全策略',
  'Configure budget': '配置预算',
  'Generate report': '生成报告',
  'Run diagnostics': '运行诊断',
  'Run synchronization': '运行同步',
  'Run test': '运行测试',
  'Run verified deletion': '执行验证删除',
  'Delete eligible content': '删除符合条件的内容',
  'Execute migration': '执行迁移',
  'Review migration': '预览迁移',
  'Export report': '导出报表',
  'Export results': '导出结果',
  'Export users': '导出用户',
  'Export sessions': '导出会话',
  'Export catalog': '导出目录',
  'Export registry': '导出注册表',
  'Export history': '导出历史',
  'Export audit': '导出审计',
  'Export usage': '导出使用记录',
  'Export details': '导出明细',
  'Import preview': '导入预览',
  'Sync models.dev': '同步 models.dev',
  'Test connection': '测试连接',
  'Test model': '测试模型',
  'Use in route': '用于路由',
  'View models': '查看模型',
  'View approval audit': '查看审批审计',
  'Open diagnostics': '打开诊断',
  'Open organization tree': '打开组织树',
  'Open OpenAPI document': '打开 OpenAPI 文档',
  'Manage suppliers': '管理供应商',
  'Manage synchronization': '管理同步',
  'Manage personal routes': '管理个人路由',
  'Re-layout': '重新布局',
  Stop: '停止',
  Archive: '归档',
  Release: '释放',
  Download: '下载',
  Acknowledge: '确认',
  Resolve: '解决',
  Investigate: '调查',
  'Mark resolved': '标记为已解决',
  'Sign out other devices': '退出其他设备',
  'Sign out': '退出登录',
  'Send heartbeat': '发送心跳',
  'Send test request': '发送测试请求',
  'Apply runtime mode': '应用运行模式',
  'Apply mode': '应用模式',
  'Switch to 简体中文': '切换到简体中文',
  'Switch to English': '切换到 English',
  Copy: '复制',
  'Copy instructions': '复制说明',
  'Try again': '重试',

  'Time range': '时间范围',
  'Last 7 days': '最近 7 天',
  'Last 30 days': '最近 30 天',
  Today: '今天',
  'This month': '本月',
  'Last month': '上月',
  Category: '类别',
  Status: '状态',
  Model: '模型',
  Protocol: '协议',
  Supplier: '供应商',
  'Supplier name': '供应商名称',
  'Supplier credential': '供应商凭据',
  'Replace credential (optional)': '替换凭据（可选）',
  Endpoint: '端点',
  Region: '区域',
  'Credential or managed reference': '凭据或托管引用',
  'Provided models': '提供的模型',
  'Data policy': '数据政策',
  'Enable supplier': '启用供应商',
  'Route name': '路由名称',
  'Model routing strategy': '模型路由策略',
  'Primary supplier': '主供应商',
  'Primary upstream model': '主上游模型',
  'Backup supplier (optional)': '备用供应商（可选）',
  'Backup upstream model': '备用上游模型',
  'Enable this route': '启用此路由',
  'Organization name': '组织名称',
  'Parent node': '父节点',
  Owner: '负责人',
  'Owner organization': '负责人组织',
  'Sharing scope': '共享范围',
  'Resource version': '资源版本',
  'Budget amount': '预算金额',
  'Warning threshold (%)': '警告阈值（%）',
  Currency: '币种',
  Scope: '范围',
  Dimension: '维度',
  Limit: '限制',
  Period: '周期',
  'Overage policy': '超额策略',
  'Rule name': '规则名称',
  Metric: '指标',
  Threshold: '阈值',
  'Duration (minutes)': '持续时间（分钟）',
  'Notification channels': '通知渠道',
  'Policy name': '策略名称',
  'Policy type': '策略类型',
  Description: '描述',
  'Resource ID': '资源 ID',
  'Hold reason': '保全原因',
  'Record scope': '记录范围',
  Version: '版本',
  'Publication state': '发布状态',
  'Logical model name': '逻辑模型名称',
  'Model code': '模型编码',
  'Supplier ID': '供应商 ID',
  'Context length': '上下文长度',
  Capabilities: '能力',
  'Input price': '输入价格',
  'Output price': '输出价格',
  Search: '搜索',
  'Actor, trace, model or supplier': '调用方、Trace、模型或供应商',
  'Resource or Trace ID': '资源或 Trace ID',
  'Model, capability or use case': '模型、能力或用途',
  'Name or email': '姓名或邮箱',
  'Supplier, endpoint or region': '供应商、端点或区域',
  'Model, code or capability': '模型、编码或能力',
  'Resource, owner or description': '资源、负责人或描述',
  'Rule, object or owner': '规则、对象或负责人',
  'Employee, device or organization': '员工、设备或组织',
  'Actor, event, object or trace': '调用方、事件、对象或 Trace',

  Requests: '请求',
  'Active employees': '活跃员工',
  'Tokens consumed': 'Token 消耗',
  'Estimated cost': '预估成本',
  'Service health': '服务健康',
  'Upstream distribution': '上游分布',
  'Tool-reported approvals': '工具上报审批',
  'Organization activity': '组织活跃度',
  'Request and latency trend': '请求与延迟趋势',
  'Current session': '当前会话',
  'Recent activity': '最近活动',
  'Frequently used models': '常用模型',
  'Personal quotas': '个人配额',
  'Billing period': '账期',
  'Estimated cost by model': '按模型预估费用',
  'Cost by model': '按模型费用',
  'Common questions': '常见问题',
  'Reported context': '上报上下文',
  'Privacy boundary': '隐私边界',
  'Active sessions': '活跃会话',
  'Your sessions': '我的会话',
  'Quota policies': '配额策略',
  'Configured limits': '已配置限制',
  'Available reports': '可用报告',
  'Recent security events': '最近安全事件',
  'Protection policies': '保护策略',
  'Content safety switches': '内容安全开关',
  'Data classification': '数据分类',
  'Retention and legal hold': '保留与法律保全',
  'Alert events': '告警事件',
  'Suppression windows': '抑制窗口',
  'Audit trail': '审计记录',
  'Get started': '开始使用',
  'Request tester': '请求测试器',
  'My workload calls': '我的工作负载调用',
  'Runtime environment': '运行环境',
  'Organization API synchronization': '组织 API 同步',
  'Security and retention': '安全与保留',
  'Default notification channels': '默认通知渠道',
  'Secret management': '密钥管理',
  'Version history': '版本历史',
  'Target diff': '目标差异',
  'Release and runtime controls': '发布与运行控制',
  'Service checks': '服务检查',
  'Runtime controls': '运行控制',
  'Optional observability': '可选可观测性',

  'Enter a supplier name.': '请输入供应商名称。',
  'Enter a valid HTTPS endpoint.': '请输入有效的 HTTPS 端点。',
  'Enter a region.': '请输入区域。',
  'Enter a credential or managed reference.': '请输入凭据或托管引用。',
  'Add at least one model.': '请至少添加一个模型。',
  'Confirm the data-use policy before enabling.': '启用前请确认数据使用政策。',
  'Enter a route name.': '请输入路由名称。',
  'Choose a model.': '请选择模型。',
  'Choose a primary supplier.': '请选择主供应商。',
  'Choose the primary upstream model.': '请选择主上游模型。',
  'Choose a backup model.': '请选择备用模型。',
  'Choose a backup supplier.': '请选择备用供应商。',
  'Enter an organization name.': '请输入组织名称。',
  'Choose an owner.': '请选择负责人。',
  'Budget must be greater than zero.': '预算金额必须大于零。',
  'Enter a quota scope.': '请输入配额范围。',
  'Limit must be a positive integer.': '限制必须是正整数。',
  'Enter a rule name.': '请输入规则名称。',
  'Choose a metric.': '请选择指标。',
  'Choose at least one channel.': '请至少选择一个通知渠道。',
  'Enter a model name.': '请输入模型名称。',
  'Enter a model code.': '请输入模型编码。',
  'Choose a supplier.': '请选择供应商。',
  'Enter a credential for a new supplier.': '请为新供应商输入凭据。',
  'This view could not be loaded': '无法加载此视图',
  'Loading current data…': '正在加载当前数据…',
}

function interpolate(template: string, variables?: Record<string, string | number>) {
  if (!variables) return template
  return Object.entries(variables).reduce(
    (result, [key, value]) => result.replaceAll(`{${key}}`, String(value)),
    template,
  )
}

export function translate(source: string, locale: Locale = activeLocale, variables?: Record<string, string | number>) {
  return interpolate(locale === 'zh-CN' ? (zh[source] ?? zhExtra[source] ?? source) : source, variables)
}

export function LocaleProvider({ children }: { children: ReactNode }) {
  const [locale, setLocaleState] = useState<Locale>(() => {
    const stored = localStorage.getItem(LOCALE_KEY)
    return stored === 'zh-CN' ? 'zh-CN' : 'en'
  })

  useEffect(() => {
    activeLocale = locale
    localStorage.setItem(LOCALE_KEY, locale)
    document.documentElement.lang = locale
    document.title = translate('Enterprise AI operations console', locale)
    document
      .querySelector('meta[name="description"]')
      ?.setAttribute('content', translate('One signal desk for enterprise AI.', locale))
  }, [locale])

  const setLocale = useCallback((next: Locale) => {
    activeLocale = next
    setLocaleState(next)
  }, [])
  const t = useCallback(
    (source: string, variables?: Record<string, string | number>) => translate(source, locale, variables),
    [locale],
  )
  const value = useMemo(() => ({ locale, setLocale, t }), [locale, setLocale, t])
  return <I18nContext.Provider value={value}>{children}</I18nContext.Provider>
}

export function useI18n() {
  return useContext(I18nContext)
}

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
// Modified for buyer acceptance and live journey hardening (2026-12-22).
// Modified for the cross-surface Anex console redesign (2026-12-20).
// Modified for models.dev supplier and model selection (2026-12-22).
// Modified for the mind-map routing hierarchy (2026-12-23).
// Modified to add scoped API key authentication (2026-12-23).
// Modified for organization and user CRUD (2026-12-23).
// Modified to support admin-managed identity providers in mock mode (2026-12-25).
// Modified to give personal routes stable catalog and supplier references (2026-12-31).
// Modified to exercise personal supplier configuration, route dependencies and probes (2026-12-31).
// Modified to match case-insensitive offer IDs and prevent rapid mock organization collisions (2026-12-31).
// Modified to preview and apply distinct employee transfers and organization subtree moves (2026-12-31).
// Modified to model individual sign-outs, other sessions and device-wide revocation (2026-12-31).
// Modified to return native employee model test responses (2026-12-31).
// Modified to honor scoped call filters, server pagination and filtered exports (2026-12-31).
// Modified to exercise all-time requests and fast results near the slow threshold (2026-12-31).
// Modified to provide scoped approval audit fixtures and reported source evidence (2026-12-31).

import type { components } from '../api-schema'
import { collectDescendants } from '../organization-tree'
import type {
  ActivityPageView,
  AlertView,
  ApiKeyView,
  ApprovalEventView,
  AssetView,
  AuditView,
  BudgetView,
  CallAnalyticsView,
  CallView,
  ConfigReleaseView,
  CostRowView,
  DeviceView,
  DiagnosticView,
  DistributionRow,
  EmployeeModelView,
  EmployeeOverviewView,
  IdentityProviderView,
  ModelUsageView,
  ModelView,
  OrganizationView,
  OverviewView,
  PersonalRouteView,
  PersonalSupplierView,
  QuotaView,
  ResourceView,
  RouteGraphView,
  SecurityEventView,
  SettingsView,
  SupplierView,
  TrendPoint,
  UsageView,
  UserView,
} from './view-models'

type Schema = components['schemas']
type MigrationPreview = Schema['OrganizationMigrationPreview']
type PendingMigration = {
  request: Schema['OrganizationMigrationPreviewRequest']
  preview: MigrationPreview
  snapshot: string
}

const pendingMigrations = new Map<string, PendingMigration>()

const iso = (day: number, hour: number, minute = 0) =>
  `2026-12-${String(day).padStart(2, '0')}T${String(hour).padStart(2, '0')}:${String(minute).padStart(2, '0')}:00Z`

const suppliers: SupplierView[] = [
  {
    id: 'sup-1',
    name: 'Northstar Inference',
    protocol: 'openai-responses',
    endpoint: 'https://models.northstar.internal/v1',
    region: 'cn-east-1',
    credentialStatus: 'reference',
    health: 'healthy',
    requests: 18420,
    latency: 820,
    errorRate: 0.004,
    models: 5,
  },
  {
    id: 'sup-2',
    name: 'Atlas Compute',
    protocol: 'openai',
    endpoint: 'https://atlas.internal/v1',
    region: 'cn-north-1',
    credentialStatus: 'configured',
    health: 'healthy',
    requests: 12980,
    latency: 1040,
    errorRate: 0.008,
    models: 4,
  },
  {
    id: 'sup-3',
    name: 'Meridian Research',
    protocol: 'anthropic',
    endpoint: 'https://meridian.internal/anthropic',
    region: 'eu-central-1',
    credentialStatus: 'reference',
    health: 'degraded',
    requests: 6210,
    latency: 1460,
    errorRate: 0.026,
    models: 3,
  },
  {
    id: 'sup-4',
    name: 'Private GPU Pool',
    protocol: 'openai',
    endpoint: 'http://gpu-pool.internal:8000/v1',
    region: 'on-prem',
    credentialStatus: 'configured',
    health: 'healthy',
    requests: 4450,
    latency: 690,
    errorRate: 0.002,
    models: 2,
  },
]

const models: ModelView[] = [
  {
    id: 'model-1',
    name: 'Aurora 4.1',
    code: 'aurora-4.1',
    supplierId: 'sup-1',
    supplierName: 'Northstar Inference',
    protocol: 'openai-responses' as const,
    capabilities: ['text', 'vision', 'tools', 'structured-output'],
    contextLength: 200000,
    inputPrice: 18,
    outputPrice: 72,
    currency: 'CNY',
    health: 'healthy' as const,
    successRate: 99.4,
    latency: 840,
    status: 'active' as const,
  },
  {
    id: 'model-2',
    name: 'Aurora 4.1 Mini',
    code: 'aurora-4.1-mini',
    supplierId: 'sup-1',
    supplierName: 'Northstar Inference',
    protocol: 'openai-responses' as const,
    capabilities: ['text', 'tools', 'structured-output'],
    contextLength: 128000,
    inputPrice: 6,
    outputPrice: 24,
    currency: 'CNY',
    health: 'healthy' as const,
    successRate: 99.7,
    latency: 520,
    status: 'active' as const,
  },
  {
    id: 'model-3',
    name: 'Atlas Code 70B',
    code: 'atlas-code-70b',
    supplierId: 'sup-2',
    supplierName: 'Atlas Compute',
    protocol: 'openai' as const,
    capabilities: ['text', 'tools'],
    contextLength: 64000,
    inputPrice: 12,
    outputPrice: 48,
    currency: 'CNY',
    health: 'healthy' as const,
    successRate: 99.1,
    latency: 980,
    status: 'active' as const,
  },
  {
    id: 'model-4',
    name: 'Meridian Reason',
    code: 'meridian-reason',
    supplierId: 'sup-3',
    supplierName: 'Meridian Research',
    protocol: 'anthropic' as const,
    capabilities: ['text', 'vision', 'tools'],
    contextLength: 200000,
    inputPrice: 28,
    outputPrice: 84,
    currency: 'CNY',
    health: 'degraded' as const,
    successRate: 97.4,
    latency: 1480,
    status: 'active' as const,
  },
  {
    id: 'model-5',
    name: 'Private Embed v3',
    code: 'private-embed-v3',
    supplierId: 'sup-4',
    supplierName: 'Private GPU Pool',
    protocol: 'openai' as const,
    capabilities: ['embedding'],
    contextLength: 32000,
    inputPrice: 2,
    outputPrice: 0,
    currency: 'CNY',
    health: 'healthy' as const,
    successRate: 99.9,
    latency: 180,
    status: 'active' as const,
  },
  {
    id: 'model-6',
    name: 'Private Rerank v2',
    code: 'private-rerank-v2',
    supplierId: 'sup-4',
    supplierName: 'Private GPU Pool',
    protocol: 'openai' as const,
    capabilities: ['rerank'],
    contextLength: 16000,
    inputPrice: 1,
    outputPrice: 0,
    currency: 'CNY',
    health: 'healthy' as const,
    successRate: 99.8,
    latency: 140,
    status: 'active' as const,
  },
]

const employeeModels: EmployeeModelView[] = [
  {
    id: 'em-1',
    name: 'Aurora 4.1',
    code: 'aurora-4.1',
    protocol: 'openai-responses',
    capabilities: ['text', 'vision', 'tools', 'structured-output'],
    contextLength: 200000,
    health: 'healthy',
    successRate: 99.4,
    latency: 840,
    status: 'active',
    description: 'General-purpose model for analysis, writing and tool-assisted work.',
  },
  {
    id: 'em-2',
    name: 'Aurora 4.1 Mini',
    code: 'aurora-4.1-mini',
    protocol: 'openai-responses',
    capabilities: ['text', 'tools', 'structured-output'],
    contextLength: 128000,
    health: 'healthy',
    successRate: 99.7,
    latency: 520,
    status: 'active',
    description: 'Fast, low-cost option for everyday coding and operational tasks.',
  },
  {
    id: 'em-3',
    name: 'Atlas Code 70B',
    code: 'atlas-code-70b',
    protocol: 'openai-responses',
    capabilities: ['text', 'tools'],
    contextLength: 64000,
    health: 'healthy',
    successRate: 99.1,
    latency: 980,
    status: 'active',
    description: 'Code-focused model for repository maintenance and review.',
  },
  {
    id: 'em-4',
    name: 'Meridian Reason',
    code: 'meridian-reason',
    protocol: 'openai-responses',
    capabilities: ['text', 'vision', 'tools'],
    contextLength: 200000,
    health: 'degraded',
    successRate: 97.4,
    latency: 1480,
    status: 'active',
    description: 'Careful reasoning for complex planning and structured analysis.',
  },
  {
    id: 'em-5',
    name: 'Private Embed v3',
    code: 'private-embed-v3',
    protocol: 'embeddings',
    capabilities: ['embedding'],
    contextLength: 32000,
    health: 'healthy',
    successRate: 99.9,
    latency: 180,
    status: 'active',
    description: 'Private embedding model for internal retrieval workflows.',
  },
]

const trend: TrendPoint[] = Array.from({ length: 14 }, (_, index) => ({
  label: `${index + 7} Dec`,
  requests: 680 + ((index * 173) % 520),
  p95: 1100 + ((index * 97) % 700),
  firstToken: 260 + ((index * 43) % 210),
  cost: 410 + ((index * 29) % 180),
}))

const calls: CallView[] = Array.from({ length: 24 }, (_, index) => ({
  id: `call-${index + 1}`,
  occurredAt: new Date(Date.UTC(2026, 11, 20, 13, 54 - index * 2)).toISOString(),
  actor:
    index % 5 === 0 ? `workload:revenue-ops-${index % 3}` : ['Lin Wei', 'Chen Yu', 'Sofia Martins', '王岚'][index % 4],
  organization: ['Platform Engineering', 'Data Intelligence', 'Customer Operations', 'Security'][index % 4],
  organizationId: ['org-platform', 'org-data', 'org-ops', 'org-security'][index % 4],
  model: models[index % models.length].code,
  supplier: suppliers[index % suppliers.length].name,
  supplierId: suppliers[index % suppliers.length].id,
  protocol: models[index % models.length].protocol,
  currency: 'CNY',
  route: {
    routeDefinitionId: `route-${index % 2 ? 'atlas' : 'aurora'}`, routeDefinitionVersion: 42,
    pathNodeIds: ['request', `route-${index % 2 ? 'atlas' : 'aurora'}`, `model-${index % models.length + 1}`, suppliers[index % suppliers.length].id],
    explanation: index % 2 ? 'Highest priority supplier available' : 'Primary route selected',
  },
  status: index % 11 === 0 ? 'failed' : index % 7 === 0 || index === 8 ? 'slow' : 'success',
  tokens: 1400 + ((index * 811) % 14000),
  cost: 0.18 + ((index * 37) % 260) / 100,
  latency: index % 11 === 0 ? 12_400 : index === 14 ? 9_999 : index % 7 === 0 || index === 8 ? 10_000 : 420 + ((index * 173) % 2600),
  traceId: `01K8X${String(index + 1).padStart(10, '0')}`,
  errorCode: index % 11 === 0 ? 'upstream_rate_limited' : undefined,
  retries: index % 11 === 0 ? 2 : index % 7 === 0 ? 1 : 0,
}))
calls.push({ ...calls[0], id: 'call-archive', occurredAt: iso(12, 13, 54), traceId: '01K8XARCHIVE01' })

let routeGraph: RouteGraphView = {
  routeId: 'route-aurora',
  name: 'Enterprise route graph',
  version: 'v42',
  published: true,
  nodes: [
    {
      id: 'gateway',
      kind: 'gateway',
      label: 'Anex Gateway',
      subtitle: 'Production edge',
      status: 'healthy',
      metric: '4.2k req/min',
    },
    {
      id: 'aurora',
      kind: 'model',
      label: 'aurora-4.1',
      subtitle: 'Public model',
      status: 'healthy',
      metric: '61% traffic',
      modelId: 'model-1',
      routeId: 'route-aurora',
      routeName: 'enterprise-aurora',
      routeVersion: 42,
      routePublished: true,
    },
    {
      id: 'atlas',
      kind: 'model',
      label: 'atlas-code-70b',
      subtitle: 'Public model',
      status: 'healthy',
      metric: '27% traffic',
      modelId: 'model-3',
      routeId: 'route-atlas',
      routeName: 'enterprise-atlas',
      routeVersion: 42,
      routePublished: true,
    },
    {
      id: 'reason',
      kind: 'model',
      label: 'meridian-reason',
      subtitle: 'Public model',
      status: 'degraded',
      metric: '12% traffic',
      modelId: 'model-4',
      routeId: 'route-reason',
      routeName: 'enterprise-reason',
      routeVersion: 42,
      routePublished: true,
    },
    {
      id: 'aurora-priority',
      kind: 'strategy',
      label: 'Priority + failover',
      subtitle: 'priority',
      status: 'active',
      metric: 'p95 1.18s',
      strategy: 'priority',
      routeId: 'route-aurora',
      routeName: 'enterprise-aurora',
      routeVersion: 42,
      routePublished: true,
    },
    {
      id: 'aurora-cost',
      kind: 'strategy',
      label: 'Lowest cost',
      subtitle: 'lowest-cost',
      status: 'active',
      metric: '¥0.42 saved',
      strategy: 'lowest-cost',
      routeId: 'route-aurora',
      routeName: 'enterprise-aurora',
      routeVersion: 42,
      routePublished: true,
    },
    {
      id: 'atlas-latency',
      kind: 'strategy',
      label: 'Lowest latency',
      subtitle: 'lowest-latency',
      status: 'active',
      metric: 'p95 820ms',
      strategy: 'lowest-latency',
      routeId: 'route-atlas',
      routeName: 'enterprise-atlas',
      routeVersion: 42,
      routePublished: true,
    },
    {
      id: 'reason-priority',
      kind: 'strategy',
      label: 'Priority + failover',
      subtitle: 'priority',
      status: 'active',
      metric: 'p95 1.46s',
      strategy: 'priority',
      routeId: 'route-reason',
      routeName: 'enterprise-reason',
      routeVersion: 42,
      routePublished: true,
    },
    {
      id: 'northstar-aurora',
      kind: 'supplier',
      label: 'Northstar Inference · aurora-4.1',
      subtitle: 'Aurora 4.1',
      status: 'healthy',
      metric: '99.6% success',
      supplierId: 'sup-1',
      modelId: 'model-1',
      routeId: 'route-aurora',
      routeName: 'enterprise-aurora',
      routeVersion: 42,
      routePublished: true,
    },
    {
      id: 'atlas-aurora-failover',
      kind: 'supplier',
      label: 'Atlas Compute · atlas-code-70b',
      subtitle: 'Atlas Code 70B',
      status: 'healthy',
      metric: '99.1% success',
      supplierId: 'sup-2',
      modelId: 'model-3',
      routeId: 'route-aurora',
      routeName: 'enterprise-aurora',
      routeVersion: 42,
      routePublished: true,
    },
    {
      id: 'northstar-aurora-mini',
      kind: 'supplier',
      label: 'Northstar Inference · aurora-4.1-mini',
      subtitle: 'Aurora 4.1 Mini',
      status: 'healthy',
      metric: '99.7% success',
      supplierId: 'sup-1',
      modelId: 'model-2',
      routeId: 'route-aurora',
      routeName: 'enterprise-aurora',
      routeVersion: 42,
      routePublished: true,
    },
    {
      id: 'atlas-atlas',
      kind: 'supplier',
      label: 'Atlas Compute · atlas-code-70b',
      subtitle: 'Atlas Code 70B',
      status: 'healthy',
      metric: '99.1% success',
      supplierId: 'sup-2',
      modelId: 'model-3',
      routeId: 'route-atlas',
      routeName: 'enterprise-atlas',
      routeVersion: 42,
      routePublished: true,
    },
    {
      id: 'meridian-reason',
      kind: 'supplier',
      label: 'Meridian Research · meridian-reason',
      subtitle: 'Meridian Reason',
      status: 'degraded',
      metric: '97.4% success',
      supplierId: 'sup-3',
      modelId: 'model-4',
      routeId: 'route-reason',
      routeName: 'enterprise-reason',
      routeVersion: 42,
      routePublished: true,
    },
  ],
  edges: [
    { id: 'e1', source: 'gateway', target: 'aurora', weight: 61 },
    { id: 'e2', source: 'gateway', target: 'atlas', weight: 27 },
    { id: 'e3', source: 'gateway', target: 'reason', weight: 12 },
    {
      id: 'e4',
      source: 'aurora',
      target: 'aurora-priority',
      condition: 'core workload',
      conditions: [{ kind: 'requestTag', operator: 'equals', field: 'workload', value: 'core', description: 'core workload' }],
    },
    { id: 'e5', source: 'aurora', target: 'aurora-cost', weight: 58 },
    { id: 'e6', source: 'atlas', target: 'atlas-latency', weight: 44 },
    { id: 'e7', source: 'reason', target: 'reason-priority', weight: 56 },
    { id: 'e8', source: 'aurora-priority', target: 'northstar-aurora', priority: 1, failover: true },
    { id: 'e9', source: 'aurora-priority', target: 'atlas-aurora-failover', priority: 2, failover: true },
    { id: 'e10', source: 'aurora-cost', target: 'northstar-aurora-mini', weight: 72 },
    { id: 'e11', source: 'atlas-latency', target: 'atlas-atlas', weight: 81 },
    { id: 'e12', source: 'reason-priority', target: 'meridian-reason', priority: 1, failover: true },
  ],
  metrics: { models: 3, strategies: 4, healthyUpstreams: 4, successRate: 99.2, failovers: 18 },
  reliability: {
    retries: 2,
    connectionTimeout: 8,
    firstTokenTimeout: 20,
    circuitBreaker: 5,
    circuitBreakerMinimumSamples: 20,
    idleTimeout: 30,
    totalTimeout: 120,
    healthCheckInterval: 30,
    removeUnhealthyUpstreams: true,
    maxConcurrentRequests: 100,
    queueCapacity: 100,
    degradation: 'backup → cache → explicit error',
    degradationOrder: ['backup', 'cache', 'explicit error'],
  },
}

const personalRoutes: PersonalRouteView[] = [
  {
    id: 'pr-1',
    name: 'Daily coding',
    modelId: 'em-3',
    model: 'Atlas Code 70B',
    modelCode: 'atlas-code-70b',
    strategy: 'priority',
    primarySupplierId: 'ps-default',
    primarySupplier: 'Enterprise default',
    primaryModel: 'atlas-code-70b',
    backupSupplierId: 'ps-1',
    backupSupplier: 'My private pool',
    backupModel: 'qwen-coder-32b',
    status: 'active',
  },
  {
    id: 'pr-2',
    name: 'Deep research',
    modelId: 'em-4',
    model: 'Meridian Reason',
    modelCode: 'meridian-reason',
    strategy: 'lowest-cost',
    primarySupplierId: 'ps-1',
    primarySupplier: 'My private pool',
    primaryModel: 'deepseek-r1',
    backupSupplierId: 'ps-default',
    backupSupplier: 'Enterprise default',
    backupModel: 'meridian-reason',
    status: 'active',
  },
  {
    id: 'pr-3',
    name: 'Fast summaries',
    modelId: 'em-2',
    model: 'Aurora 4.1 Mini',
    modelCode: 'aurora-4.1-mini',
    strategy: 'lowest-latency',
    primarySupplierId: 'ps-default',
    primarySupplier: 'Enterprise default',
    primaryModel: 'aurora-4.1-mini',
    backupSupplier: '',
    backupModel: '',
    status: 'stopped',
    reason: 'Referenced supplier is temporarily unavailable.',
  },
]

const personalSuppliers: PersonalSupplierView[] = [
  {
    id: 'ps-default',
    name: 'Enterprise default',
    kind: 'enterprise-default',
    protocol: 'openai-responses',
    credentialStatus: 'configured',
    health: 'healthy',
    models: ['aurora-4.1', 'aurora-4.1-mini', 'atlas-code-70b', 'meridian-reason'],
    status: 'active',
    dataPolicyAccepted: true,
  },
  {
    id: 'ps-1',
    name: 'My private pool',
    kind: 'personal',
    protocol: 'openai-responses',
    endpoint: 'https://llm.home.internal/v1',
    authenticationMethod: 'bearerToken',
    region: 'home',
    credentialStatus: 'configured',
    health: 'healthy',
    models: ['qwen-coder-32b', 'deepseek-r1'],
    modelPricing: [
      { modelId: 'qwen-coder-32b', inputPrice: 0.3, outputPrice: 1.1, cachedInputPrice: 0.15, currency: 'USD' },
      { modelId: 'deepseek-r1', inputPrice: 0.5, outputPrice: 2.1, cachedInputPrice: null, currency: 'USD' },
    ],
    status: 'active',
    dataPolicyAccepted: true,
  },
  {
    id: 'ps-2',
    name: 'Research sandbox',
    kind: 'personal',
    protocol: 'anthropic',
    endpoint: 'https://research.internal/anthropic',
    authenticationMethod: 'apiKeyHeader',
    region: 'personal',
    credentialStatus: 'not-configured',
    health: 'degraded',
    models: ['reasoner-mini'],
    modelPricing: [],
    status: 'stopped',
    dataPolicyAccepted: false,
  },
]

let organizations: OrganizationView[] = [
  {
    id: 'org-root',
    name: 'Anex Industries',
    code: 'ANEX',
    managerEmployeeId: 'u-2',
    sortOrder: 0,
    members: 1284,
    descendantMembers: 1032,
    tokensToday: 8420000,
    costToday: 6240,
    budgetUsage: 62,
    status: 'active',
  },
  {
    id: 'org-platform',
    name: 'Platform Engineering',
    parentId: 'org-root',
    code: 'PLATFORM',
    managerEmployeeId: 'u-1',
    sortOrder: 10,
    members: 186,
    descendantMembers: 72,
    tokensToday: 2140000,
    costToday: 1820,
    budgetUsage: 71,
    status: 'active',
  },
  {
    id: 'org-data',
    name: 'Data Intelligence',
    parentId: 'org-root',
    code: 'DATA',
    managerEmployeeId: 'u-2',
    sortOrder: 20,
    members: 94,
    descendantMembers: 0,
    tokensToday: 1680000,
    costToday: 1440,
    budgetUsage: 48,
    status: 'active',
  },
  {
    id: 'org-ops',
    name: 'Customer Operations',
    parentId: 'org-root',
    code: 'OPS',
    managerEmployeeId: 'u-3',
    sortOrder: 30,
    members: 642,
    descendantMembers: 0,
    tokensToday: 3260000,
    costToday: 2010,
    budgetUsage: 83,
    status: 'active',
  },
  {
    id: 'org-security',
    name: 'Security',
    parentId: 'org-root',
    code: 'SECURITY',
    managerEmployeeId: 'u-4',
    sortOrder: 40,
    members: 38,
    descendantMembers: 0,
    tokensToday: 420000,
    costToday: 360,
    budgetUsage: 29,
    status: 'active',
  },
  {
    id: 'org-research',
    name: 'Applied Research',
    parentId: 'org-platform',
    code: 'RESEARCH',
    managerEmployeeId: 'u-5',
    sortOrder: 10,
    members: 72,
    descendantMembers: 0,
    tokensToday: 920000,
    costToday: 610,
    budgetUsage: 54,
    status: 'active',
  },
]

const roleOptions = [
  { id: 'role-platform-admin', name: 'Platform admin', description: 'Full platform administration.' },
  { id: 'role-organization-admin', name: 'Organization admin', description: 'Manage an organization and its descendants.' },
  { id: 'role-node-admin', name: 'Node admin', description: 'Manage a node and its descendants.' },
  { id: 'role-security-auditor', name: 'Security auditor', description: 'Investigate authorized security events.' },
  { id: 'role-employee', name: 'Employee', description: 'Use authorized models and personal routes.' },
  { id: 'role-developer', name: 'Developer', description: 'Own workloads and developer integrations.' },
  { id: 'role-readonly-auditor', name: 'Read-only auditor', description: 'Read-only access to assigned scopes.' },
]

let users: UserView[] = [
  {
    id: 'u-1',
    name: 'Lin Wei',
    email: 'lin.wei@anex.example',
    organizationId: 'org-platform',
    organization: 'Platform Engineering',
    roles: ['Developer'],
    roleIds: ['role-developer'],
    role: 'Developer',
    status: 'active',
    lastLogin: iso(20, 13, 42),
  },
  {
    id: 'u-2',
    name: 'Chen Yu',
    email: 'chen.yu@anex.example',
    organizationId: 'org-data',
    organization: 'Data Intelligence',
    roles: ['Organization admin'],
    roleIds: ['role-organization-admin'],
    role: 'Organization admin',
    status: 'active',
    lastLogin: iso(20, 12, 18),
  },
  {
    id: 'u-3',
    name: 'Sofia Martins',
    email: 'sofia.martins@anex.example',
    organizationId: 'org-ops',
    organization: 'Customer Operations',
    roles: ['Employee'],
    roleIds: ['role-employee'],
    role: 'Employee',
    status: 'active',
    lastLogin: iso(20, 11, 56),
  },
  {
    id: 'u-4',
    name: '王岚',
    email: 'lan.wang@anex.example',
    organizationId: 'org-security',
    organization: 'Security',
    roles: ['Security auditor'],
    roleIds: ['role-security-auditor'],
    role: 'Security auditor',
    status: 'active',
    lastLogin: iso(20, 10, 33),
  },
  {
    id: 'u-5',
    name: 'Morgan Lee',
    email: 'morgan.lee@anex.example',
    organizationId: 'org-research',
    organization: 'Applied Research',
    roles: ['Developer'],
    roleIds: ['role-developer'],
    role: 'Developer',
    status: 'invited',
    lastLogin: '—',
  },
  {
    id: 'u-6',
    name: 'Arjun Patel',
    email: 'arjun.patel@anex.example',
    organizationId: 'org-ops',
    organization: 'Customer Operations',
    roles: ['Employee'],
    roleIds: ['role-employee'],
    role: 'Employee',
    status: 'disabled',
    lastLogin: iso(18, 16, 22),
  },
]

const devices: DeviceView[] = [
  {
    id: 'dev-1', deviceId: 'device-1', employeeId: 'u-1', employee: 'Lin Wei',
    organization: 'Platform Engineering', client: 'Code CLI', device: 'WORK-24 · Windows 11',
    location: 'Shanghai, CN', scopes: ['model:invoke', 'workspace:report', 'telemetry:write'],
    authenticationMethods: ['pwd', 'mfa'], issuedAt: iso(20, 13, 42), expiresAt: iso(20, 21, 42),
    lastActivity: iso(20, 13, 42), status: 'active', current: true,
  },
  {
    id: 'dev-5', deviceId: 'device-5', employeeId: 'u-1', employee: 'Lin Wei',
    organization: 'Platform Engineering', client: 'Anex Desktop', device: 'MBP-CY · macOS 15',
    location: 'Shanghai, CN', scopes: ['model:invoke', 'workspace:report', 'telemetry:write'],
    authenticationMethods: ['pwd', 'mfa'], issuedAt: iso(20, 12, 18), expiresAt: iso(20, 20, 18),
    lastActivity: iso(20, 12, 18), status: 'active',
  },
  {
    id: 'dev-6', deviceId: 'device-1', employeeId: 'u-1', employee: 'Lin Wei',
    organization: 'Platform Engineering', client: 'Web', device: 'WORK-24 · Windows 11',
    location: 'Shanghai, CN', scopes: ['model:invoke', 'workspace:report', 'telemetry:write'],
    issuedAt: iso(19, 18, 12), expiresAt: iso(20, 2, 12), lastActivity: iso(20, 1, 12), status: 'expired',
  },
  {
    id: 'dev-7', deviceId: 'device-5', employeeId: 'u-1', employee: 'Lin Wei',
    organization: 'Platform Engineering', client: 'Code CLI', device: 'MBP-CY · macOS 15',
    location: 'Shanghai, CN', scopes: ['model:invoke', 'workspace:report', 'telemetry:write'],
    authenticationMethods: ['pwd'], issuedAt: iso(20, 9, 15), expiresAt: iso(20, 17, 15),
    lastActivity: iso(20, 11, 15), status: 'active',
  },
  {
    id: 'dev-2', deviceId: 'device-2', employeeId: 'u-2', employee: 'Chen Yu',
    organization: 'Data Intelligence', client: 'Anex Desktop', device: 'MBP-CY · macOS 15',
    location: 'Beijing, CN', scopes: ['model:invoke', 'workspace:report', 'telemetry:write', 'tool:report'],
    authenticationMethods: ['pwd', 'mfa'], issuedAt: iso(20, 12, 18), expiresAt: iso(20, 20, 18),
    lastActivity: iso(20, 12, 18), status: 'active',
  },
  {
    id: 'dev-3', deviceId: 'device-3', employeeId: 'u-3', employee: 'Sofia Martins',
    organization: 'Customer Operations', client: 'IDE plugin', device: 'OPS-17 · Ubuntu 24.04',
    location: 'Singapore', scopes: ['model:invoke', 'telemetry:write'],
    authenticationMethods: ['pwd', 'mfa'], issuedAt: iso(20, 11, 56), expiresAt: iso(20, 19, 56),
    lastActivity: iso(20, 11, 56), status: 'active',
  },
  {
    id: 'dev-4', deviceId: 'device-4', employeeId: 'u-6', employee: 'Arjun Patel',
    organization: 'Customer Operations', client: 'ZCode', device: 'OPS-09 · Windows 10',
    location: 'Bengaluru, IN', scopes: ['model:invoke'], issuedAt: iso(18, 16, 22),
    expiresAt: iso(18, 23, 22), lastActivity: iso(18, 16, 22), status: 'revoked',
  },
]

function mockDeviceMetrics() {
  const reporting = devices.filter((device) => device.status === 'active' && device.authenticationMethods?.length)
  return {
    renewals: 1842,
    replays: 2,
    revoked: 18 + devices.filter((device) => device.status === 'revoked').length,
    failedLogins: 34,
    mfaCoverage: reporting.length ? reporting.filter((device) => device.authenticationMethods?.includes('mfa')).length / reporting.length : null,
  }
}

let apiKeys: ApiKeyView[] = [
  {
    id: 'key-1',
    name: 'CI smoke tests',
    keyPrefix: 'anx_sk_8f2c1a4d',
    scopes: ['model:invoke', 'model:read'],
    ownerEmployeeId: 'emp-001',
    workloadIdentityId: null,
    orgNodeId: 'org-platform',
    status: 'active',
    createdAt: iso(10, 9, 15),
    expiresAt: '2027-03-23T09:15:00Z',
    lastUsedAt: iso(20, 8, 42),
    revokedAt: null,
    revokedReason: null,
  },
  {
    id: 'key-2',
    name: 'Batch evaluation service',
    keyPrefix: 'anx_sk_2d7b9c10',
    scopes: ['model:invoke', 'model:read', 'quota:read', 'call:read'],
    ownerEmployeeId: 'emp-001',
    workloadIdentityId: 'wl-2',
    orgNodeId: 'org-platform',
    status: 'disabled',
    createdAt: iso(2, 14, 5),
    expiresAt: '2027-06-23T14:05:00Z',
    lastUsedAt: iso(8, 16, 20),
    revokedAt: iso(9, 10, 0),
    revokedReason: 'rotated',
  },
]

let resources: ResourceView[] = [
  {
    id: 'res-1',
    name: 'Incident review prompt',
    kind: 'prompt',
    version: 'v3.2',
    owner: 'Platform Engineering',
    organization: 'Platform Engineering',
    status: 'published',
    callsToday: 428,
    successRate: 98.7,
    description: 'Structured incident review with evidence and action ownership.',
  },
  {
    id: 'res-2',
    name: 'Code review assistant',
    kind: 'skill',
    version: 'v1.8',
    owner: 'Applied Research',
    organization: 'Platform Engineering',
    status: 'published',
    callsToday: 316,
    successRate: 99.2,
    description: 'Repository-aware review checklist with risk classification.',
  },
  {
    id: 'res-3',
    name: 'Incident timeline',
    kind: 'tool',
    version: 'v2.1',
    owner: 'Customer Operations',
    organization: 'Customer Operations',
    status: 'published',
    callsToday: 204,
    successRate: 97.8,
    description: 'Builds a normalized timeline from operational events.',
  },
  {
    id: 'res-4',
    name: 'Internal knowledge MCP',
    kind: 'mcp',
    version: 'v1.4',
    owner: 'Data Intelligence',
    organization: 'Data Intelligence',
    status: 'published',
    callsToday: 186,
    successRate: 99.5,
    description: 'Read-only internal knowledge retrieval tools.',
  },
  {
    id: 'res-5',
    name: 'Support triage agent',
    kind: 'agent',
    version: 'v0.9',
    owner: 'Customer Operations',
    organization: 'Customer Operations',
    status: 'draft',
    callsToday: 42,
    successRate: 94.1,
    description: 'Draft routing profile for customer support triage.',
  },
  {
    id: 'res-6',
    name: 'Threat summary prompt',
    kind: 'prompt',
    version: 'v2.0',
    owner: 'Security',
    organization: 'Security',
    status: 'published',
    callsToday: 88,
    successRate: 99.1,
    description: 'Produces a bounded security event summary from metadata.',
  },
]

const assets: AssetView[] = [
  {
    id: 'asset-1',
    name: 'Incident review prompt',
    kind: 'prompt',
    owner: 'Platform Engineering',
    organization: 'Platform Engineering',
    resourceId: 'res-1',
    version: 'v3.2',
    scope: 'All organizations',
    callsToday: 428,
    status: 'active',
  },
  {
    id: 'asset-2',
    name: 'Code review assistant',
    kind: 'skill',
    owner: 'Applied Research',
    organization: 'Platform Engineering',
    resourceId: 'res-2',
    version: 'v1.8',
    scope: 'Engineering',
    callsToday: 316,
    status: 'active',
  },
  {
    id: 'asset-3',
    name: 'Internal knowledge MCP',
    kind: 'mcp',
    owner: 'Data Intelligence',
    organization: 'Data Intelligence',
    resourceId: 'res-4',
    version: 'v1.4',
    scope: 'Authorized teams',
    callsToday: 186,
    status: 'active',
  },
  {
    id: 'candidate-1',
    name: 'Customer summary skill',
    kind: 'skill',
    owner: 'Customer Operations',
    organization: 'Customer Operations',
    resourceId: 'obs-91',
    version: 'v0.7',
    scope: 'Candidate',
    callsToday: 154,
    status: 'draft',
    score: 87,
    reason: 'Used by 6 teams with 96.8% success and low latency.',
  },
  {
    id: 'candidate-2',
    name: 'Log triage tool',
    kind: 'tool',
    owner: 'Platform Engineering',
    organization: 'Platform Engineering',
    resourceId: 'obs-44',
    version: 'v1.1',
    scope: 'Candidate',
    callsToday: 121,
    status: 'draft',
    score: 79,
    reason: 'Repeated implementations detected in 4 organizations.',
  },
]

const costRows: CostRowView[] = organizations.slice(1).map((organization, index) => ({
  id: `cost-${index + 1}`,
  organization: organization.name,
  model: employeeModels[index % employeeModels.length].name,
  supplier: suppliers[index % suppliers.length].name,
  amount: 620 + index * 245,
  currency: 'CNY',
  tokens: 480000 + index * 260000,
  requests: 3200 + index * 1780,
  change: [12.4, -3.8, 18.2, 2.1][index],
}))

const budgets: BudgetView[] = organizations.slice(1).map((organization) => ({
  id: `budget-${organization.id}`,
  organization: organization.name,
  used: Math.round(organization.costToday * 26),
  total: 52000 + organization.members * 55,
  currency: 'CNY',
  usage: organization.budgetUsage,
  status: organization.budgetUsage > 80 ? 'near-limit' : 'normal',
}))

const quotas: QuotaView[] = [
  {
    id: 'q-1',
    scope: 'Lin Wei',
    dimension: 'tokens',
    used: 1420000,
    total: 2000000,
    period: 'December 2026',
    status: 'normal',
    overagePolicy: 'reject',
  },
  {
    id: 'q-2',
    scope: 'Customer Operations',
    dimension: 'requests',
    used: 184000,
    total: 200000,
    period: 'December 2026',
    status: 'near-limit',
    overagePolicy: 'notify-and-allow',
  },
  {
    id: 'q-3',
    scope: 'revenue-ops workload',
    dimension: 'concurrency',
    used: 18,
    total: 24,
    period: 'Current window',
    status: 'normal',
    overagePolicy: 'queue',
  },
  {
    id: 'q-4',
    scope: 'Applied Research',
    dimension: 'calls',
    used: 5200,
    total: 5000,
    period: 'December 2026',
    status: 'exceeded',
    overagePolicy: 'degrade',
  },
]

const securityEvents: SecurityEventView[] = [
  {
    id: 'sec-1',
    type: 'Sensitive data egress blocked',
    actor: 'workload:support-export',
    organization: 'Customer Operations',
    risk: 'high',
    status: 'investigating',
    occurredAt: iso(20, 13, 12),
    traceId: '01K8XSEC00001',
  },
  {
    id: 'sec-2',
    type: 'Prompt injection pattern',
    actor: 'Lin Wei',
    organization: 'Platform Engineering',
    risk: 'medium',
    status: 'resolved',
    occurredAt: iso(20, 11, 48),
    traceId: '01K8XSEC00002',
  },
  {
    id: 'sec-3',
    type: 'Unusual token velocity',
    actor: 'workload:revenue-ops-2',
    organization: 'Customer Operations',
    risk: 'critical',
    status: 'pending',
    occurredAt: iso(20, 10, 36),
    traceId: '01K8XSEC00003',
  },
  {
    id: 'sec-4',
    type: 'Unregistered tool observed',
    actor: 'Chen Yu',
    organization: 'Data Intelligence',
    risk: 'low',
    status: 'resolved',
    occurredAt: iso(19, 17, 24),
    traceId: '01K8XSEC00004',
  },
]

const alerts: AlertView[] = [
  {
    id: 'alert-1',
    category: 'model',
    rule: 'Upstream error rate',
    object: 'Meridian Research',
    severity: 'warning',
    status: 'firing',
    owner: 'Model operations',
    triggeredAt: iso(20, 13, 18),
  },
  {
    id: 'alert-2',
    category: 'cost',
    rule: 'Budget forecast',
    object: 'Customer Operations',
    severity: 'warning',
    status: 'acknowledged',
    owner: 'Finance operations',
    triggeredAt: iso(20, 12, 4),
  },
  {
    id: 'alert-3',
    category: 'security',
    rule: 'Sensitive egress policy',
    object: 'support-export',
    severity: 'critical',
    status: 'firing',
    owner: 'Security',
    triggeredAt: iso(20, 13, 12),
  },
  {
    id: 'alert-4',
    category: 'runtime',
    rule: 'P95 latency',
    object: 'Anex Gateway',
    severity: 'info',
    status: 'resolved',
    owner: 'Platform Engineering',
    triggeredAt: iso(20, 9, 42),
  },
]

const audit: AuditView[] = [
  {
    id: 'audit-1',
    occurredAt: iso(20, 13, 36),
    actor: 'Lin Wei',
    event: 'Personal supplier credential rotated',
    object: 'My private pool',
    result: 'success',
    traceId: '01K8XAUD00001',
    integrity: 'verified',
    type: 'management',
  },
  {
    id: 'audit-2',
    occurredAt: iso(20, 13, 12),
    actor: 'security-service',
    event: 'Data egress request blocked',
    object: 'support-export',
    result: 'success',
    traceId: '01K8XSEC00001',
    integrity: 'verified',
    type: 'management',
  },
  {
    id: 'audit-4',
    occurredAt: iso(20, 11, 24),
    actor: 'Chen Yu',
    event: 'Organization budget updated',
    object: 'Data Intelligence',
    result: 'success',
    traceId: '01K8XAUD00002',
    integrity: 'verified',
    type: 'management',
  },
  {
    id: 'audit-5',
    occurredAt: iso(20, 10, 8),
    actor: 'unknown',
    event: 'Sign-in failed',
    object: 'employee:s.martins',
    result: 'failed',
    traceId: '01K8XAUD00003',
    integrity: 'verified',
    type: 'management',
  },
]

const employeeOverview: EmployeeOverviewView = {
  name: 'Lin Wei',
  organization: 'Platform Engineering',
  session: { client: 'Code CLI', device: 'WORK-24 · Windows 11', status: 'Active · refreshes automatically' },
  workspace: {
    name: 'anex-gateway',
    projectCode: 'PLAT-142',
    lastSeen: iso(20, 13, 45),
    status: 'healthy',
    reportedPath: false,
  },
  metrics: { tokensToday: 184200, costToday: 12.84, budgetRemaining: 71, availableModels: employeeModels.length },
  recent: [
    { resource: 'Code review assistant', type: 'SKILL', occurredAt: iso(20, 13, 41), traceId: '01K8XEMP00001' },
    { resource: 'Incident review prompt', type: 'Prompt', occurredAt: iso(20, 13, 22), traceId: '01K8XEMP00002' },
    { resource: 'atlas-code-70b', type: 'Model', occurredAt: iso(20, 12, 58), traceId: '01K8XEMP00003' },
  ],
  favoriteModels: employeeModels.slice(0, 3).map((model) => ({ code: model.code, name: model.name })),
}

const usage: UsageView[] = Array.from({ length: 18 }, (_, index) => ({
  id: `usage-${index + 1}`,
  occurredAt: new Date(Date.UTC(2026, 11, 20, 13, 58 - index)).toISOString(),
  resource:
    index % 4 === 1
      ? 'Code review assistant'
      : index % 4 === 2
        ? 'Internal knowledge MCP'
        : index % 4 === 3
          ? 'repository.write approval'
          : employeeModels[index % employeeModels.length].code,
  type: (['model', 'tool', 'mcp', 'approval'] as const)[index % 4],
  status: index % 4 === 3 ? (index % 9 === 0 ? 'rejected' : 'approved') : index % 9 === 0 ? 'failed' : 'success',
  tokens: index % 4 === 0 ? 240 + ((index * 389) % 6200) : 0,
  cost: index % 4 === 0 ? 0.01 + ((index * 7) % 90) / 100 : null,
  currency: 'CNY',
  latency: index % 9 === 0 ? 10_500 : 180 + ((index * 97) % 1700),
  traceId: `01K8XUSE${String(index + 1).padStart(5, '0')}`,
  resourceId: index % 4 === 0 ? undefined : `res-${(index % 6) + 1}`,
  version: index % 4 === 0 ? undefined : `v${(index % 3) + 1}.${index % 5}`,
  error: index % 9 === 0 ? 'Upstream rate limit reached.' : undefined,
}))

const approvals: ApprovalEventView[] = [
  {
    id: 'approval-1',
    sourceApprovalId: 'tool-apr-8421',
    tool: 'repository.write',
    result: 'approved',
    approver: 'Lin Wei',
    employee: 'Lin Wei',
    sourceSystem: 'code-cli',
    sourcePolicyId: 'repository-write',
    sourcePolicyVersion: 'v2',
    reason: 'Reviewed change',
    requestedAt: iso(20, 13, 18),
    resolvedAt: iso(20, 13, 19),
    traceId: usage[3].traceId,
    integrity: 'reported',
  },
  {
    id: 'approval-2',
    sourceApprovalId: 'tool-apr-8420',
    tool: 'mcp.filesystem.write',
    result: 'rejected',
    approver: 'Lin Wei',
    employee: 'Lin Wei',
    sourceSystem: 'code-cli',
    sourcePolicyId: 'filesystem-write',
    sourcePolicyVersion: 'v3',
    reason: 'Outside the workspace',
    requestedAt: iso(20, 12, 42),
    resolvedAt: iso(20, 12, 43),
    traceId: '01K8XAPR00002',
    integrity: 'reported',
  },
  {
    id: 'approval-3',
    sourceApprovalId: 'tool-apr-8419',
    tool: 'shell.execute',
    result: 'expired',
    approver: '—',
    employee: 'Lin Wei',
    sourceSystem: 'code-cli',
    sourcePolicyId: 'shell-execute',
    sourcePolicyVersion: 'v1',
    requestedAt: iso(20, 11, 30),
    resolvedAt: iso(20, 11, 35),
    traceId: '01K8XAPR00003',
    integrity: 'reported',
  },
]

const overview: OverviewView = {
  metrics: {
    requests: 42060,
    activeEmployees: 842,
    tokens: 18420000,
    cacheHitRate: 34.8,
    cost: 6240,
    budgetUsage: 62,
    successRate: 99.2,
    p95Latency: 1180,
    approvals: 328,
  },
  trend,
  suppliers: suppliers.map((supplier, index) => ({
    name: supplier.name,
    value: [46, 29, 14, 11][index],
    latency: supplier.latency,
    health: supplier.health,
  })),
  approvals: {
    approved: 246,
    rejected: 41,
    timedOut: 29,
    revoked: 12,
    sources: [
      { name: 'Code CLI', value: 54, latency: 0, health: 'healthy' },
      { name: 'Desktop Agent', value: 28, latency: 0, health: 'healthy' },
      { name: 'IDE plugin', value: 18, latency: 0, health: 'healthy' },
    ],
  },
  organizations: organizations
    .slice(1)
    .map((organization, index) => ({ name: organization.name, activeEmployees: [142, 76, 498, 31, 56][index] })),
  serviceHealth: [
    { name: 'Authentication', status: 'healthy', checkedAt: iso(20, 13, 45) },
    { name: 'Model gateway', status: 'healthy', checkedAt: iso(20, 13, 45) },
    { name: 'Event ingestion', status: 'degraded', checkedAt: iso(20, 13, 45) },
    { name: 'Cost calibration', status: 'healthy', checkedAt: iso(20, 13, 45) },
  ],
}

let identityProviders: IdentityProviderView[] = [
  {
    id: 'company-sso',
    displayName: 'Company SSO',
    kind: 'Oidc',
    clientId: 'anex-web',
    secretConfigured: true,
    authority: 'https://idp.corp.example',
    scopes: 'openid profile email',
    enabled: true,
    sortOrder: 0,
    tenantRestriction: 'corp-tenant',
    subjectClaim: 'sub',
    emailClaim: 'email',
    displayNameClaim: 'name',
    createdAt: iso(1, 9),
    updatedAt: iso(20, 9),
  },
]

const settings: SettingsView = {
  environment: 'Production',
  operatingMode: 'normal',
  internalBaseUrl: 'https://anex.corp.example',
  logLevel: 'Information',
  debugMode: false,
  syncSource: 'HR Directory API',
  syncFrequency: 'Daily at 02:00',
  syncAuth: 'Workload identity + mTLS',
  promptRetention: 'none',
  securityRetentionDays: 30,
  auditRetentionDays: 365,
  accessTokenMinutes: 15,
  refreshTokenHours: 8,
  vaultEnabled: false,
  credentialReferencePrefix: 'anex://production',
  notificationChannels: ['Email', 'Webhook', 'Feishu'],
  defaultRecipientEmployeeIds: ['emp-001'],
  observabilityEnabled: false,
  otlpEndpoint: null,
}

const releases: ConfigReleaseView[] = [
  {
    id: 'release-1',
    version: 'v42',
    status: 'published',
    author: 'Lin Wei',
    publishedAt: iso(20, 9, 12),
    changes: 18,
    scope: 'All organizations',
  },
  {
    id: 'release-2',
    version: 'v43',
    status: 'canary',
    author: 'Chen Yu',
    publishedAt: iso(20, 12, 30),
    changes: 6,
    scope: 'Platform Engineering · 10% traffic',
  },
  {
    id: 'release-3',
    version: 'v41',
    status: 'rolled-back',
    author: 'Sofia Martins',
    publishedAt: iso(19, 18, 4),
    changes: 11,
    scope: 'Customer Operations',
  },
]

const diagnostics: DiagnosticView[] = [
  {
    service: 'Gateway API',
    status: 'healthy',
    latency: 24,
    detail: 'All instances ready; configuration v42 loaded.',
    checkedAt: iso(20, 13, 46),
  },
  {
    service: 'SQLite / persistence',
    status: 'healthy',
    latency: 3,
    detail: 'WAL enabled; foreign keys enforced.',
    checkedAt: iso(20, 13, 46),
  },
  {
    service: 'SignalR',
    status: 'healthy',
    latency: 12,
    detail: '2,481 connections across scoped groups.',
    checkedAt: iso(20, 13, 46),
  },
  {
    service: 'Event ingestion',
    status: 'degraded',
    latency: 184,
    detail: 'Queue lag above threshold; workers remain available.',
    checkedAt: iso(20, 13, 46),
  },
  {
    service: 'Cost calibration',
    status: 'healthy',
    latency: 41,
    detail: 'Last supplier reconciliation completed successfully.',
    checkedAt: iso(20, 13, 46),
  },
]

type MockModelsDevSupplier = NonNullable<components['schemas']['ModelsDevImportPreview']['suppliers']>[number]
type MockModelsDevModel = NonNullable<components['schemas']['ModelsDevImportPreview']['models']>[number]

const modelsDevSuppliers: MockModelsDevSupplier[] = [
  {
    id: 'openai', name: 'OpenAI', apiEndpoint: 'https://api.openai.com/v1', documentationUrl: 'https://platform.openai.com/docs',
    modelCount: 2, alreadyConfigured: false, existingSupplierId: null,
  },
  {
    id: 'anthropic', name: 'Anthropic', apiEndpoint: 'https://api.anthropic.com', documentationUrl: 'https://docs.anthropic.com',
    modelCount: 2, alreadyConfigured: false, existingSupplierId: null,
  },
  {
    id: 'google', name: 'Google Generative AI', apiEndpoint: 'https://generativelanguage.googleapis.com/v1beta/openai',
    documentationUrl: 'https://ai.google.dev', modelCount: 1, alreadyConfigured: false, existingSupplierId: null,
  },
]

const modelsDevModels: Array<MockModelsDevModel & { supplierId: string }> = [
  {
    supplierId: 'openai', id: 'gpt-4.1', name: 'GPT-4.1', description: 'General-purpose model for text and tool use.',
    protocol: 'openAiChatCompletions', contextLength: 1047576, maxOutputTokens: 32768,
    inputPrice: 2, outputPrice: 8, currency: 'USD', capabilities: ['text', 'vision', 'tools', 'structured-output'],
    status: 'active', alreadyConfigured: false, supported: true,
  },
  {
    supplierId: 'openai', id: 'gpt-4.1-mini', name: 'GPT-4.1 mini', description: 'Low-latency general-purpose model.',
    protocol: 'openAiChatCompletions', contextLength: 1047576, maxOutputTokens: 32768,
    inputPrice: 0.4, outputPrice: 1.6, currency: 'USD', capabilities: ['text', 'vision', 'tools', 'structured-output'],
    status: 'active', alreadyConfigured: false, supported: true,
  },
  {
    supplierId: 'anthropic', id: 'claude-sonnet-4', name: 'Claude Sonnet 4', description: 'Balanced reasoning and coding model.',
    protocol: 'anthropicMessages', contextLength: 200000, maxOutputTokens: 64000,
    inputPrice: 3, outputPrice: 15, currency: 'USD', capabilities: ['text', 'vision', 'tools', 'structured-output'],
    status: 'active', alreadyConfigured: false, supported: true,
  },
  {
    supplierId: 'anthropic', id: 'claude-3-5-haiku-latest', name: 'Claude 3.5 Haiku', description: 'Fast model for everyday tasks.',
    protocol: 'anthropicMessages', contextLength: 200000, maxOutputTokens: 8192,
    inputPrice: 0.8, outputPrice: 4, currency: 'USD', capabilities: ['text', 'vision', 'tools'],
    status: 'active', alreadyConfigured: false, supported: true,
  },
  {
    supplierId: 'google', id: 'gemini-2.5-flash', name: 'Gemini 2.5 Flash', description: 'Multimodal model with a large context window.',
    protocol: 'openAiChatCompletions', contextLength: 1048576, maxOutputTokens: 65536,
    inputPrice: 0.3, outputPrice: 2.5, currency: 'USD', capabilities: ['text', 'vision', 'tools', 'structured-output'],
    status: 'active', alreadyConfigured: false, supported: true,
  },
]

const mockRouteStrategy = (value?: string | null) => {
  const normalized = String(value ?? '').toLowerCase().replaceAll(/[^a-z]/g, '')
  if (normalized === 'lowestcost') return 'lowest-cost'
  if (normalized === 'lowestlatency') return 'lowest-latency'
  if (normalized === 'weighted') return 'weighted'
  if (normalized === 'affinity') return 'affinity'
  return 'priority'
}

const mockSupplierProtocols = {
  openAiChatCompletions: 'openai', openAiResponses: 'openai-responses', anthropicMessages: 'anthropic',
} as const

function migrationPlan(request: Schema['OrganizationMigrationPreviewRequest']) {
  const moveEmployees = Boolean(request.targetOrganizationId)
  const targetId = moveEmployees ? request.targetOrganizationId : request.targetParentId
  if (!request.organizationNodeId || !targetId || moveEmployees === Boolean(request.targetParentId)
    || (moveEmployees ? !request.employeeIds?.length || request.sortOrder != null : request.employeeIds != null)
    || Number(request.sortOrder) < 0) {
    throw new Error('Choose either an organization subtree or employees and one destination.')
  }
  const source = organizations.find((item) => item.id === request.organizationNodeId)
  const target = organizations.find((item) => item.id === targetId)
  if (!source || !target) throw new Error('The organization was not found.')
  if (target.status !== 'active') throw new Error('The destination organization is disabled.')
  const selectedIds = new Set(request.employeeIds)
  if (moveEmployees && selectedIds.size !== request.employeeIds?.length) {
    throw new Error('Each employee can only be selected once.')
  }
  const subtree = collectDescendants(organizations, source.id)
  if (moveEmployees ? source.id === target.id : !source.parentId || source.parentId === target.id || subtree.has(target.id)) {
    throw new Error('Choose a different parent outside this organization subtree.')
  }
  const employees = users.filter((item) => moveEmployees ? selectedIds.has(item.id) : subtree.has(item.organizationId ?? ''))
  if (moveEmployees && (employees.length !== selectedIds.size || employees.some((item) => item.organizationId !== source.id))) {
    throw new Error('The selected employees no longer belong to the source organization.')
  }
  const employeeIds = new Set(employees.map((item) => item.id))
  const sessions = devices.filter((device) => employeeIds.has(device.employeeId ?? '') && device.status === 'active')
  const organizationNames = new Set(organizations.filter((item) => subtree.has(item.id)).map((item) => item.name))
  const resourceCount = moveEmployees ? 0 : resources.filter((resource) => organizationNames.has(resource.organization)).length
  const snapshot = JSON.stringify({
    source: [source.name, source.parentId, source.status], target: [target.name, target.parentId, target.status],
    employees: employees.map((item) => [item.id, item.organizationId, item.status]),
    sessions: sessions.map((item) => item.id), resourceCount,
    subtree: organizations.filter((item) => subtree.has(item.id))
      .map((item) => [item.id, item.parentId, item.name, item.status, item.sortOrder]),
  })
  return { source, target, moveEmployees, employees, sessions, snapshot, resourceCount, affectedOrganizations: moveEmployees ? 2 : subtree.size }
}

function previewMigration(request: Schema['OrganizationMigrationPreviewRequest']) {
  const plan = migrationPlan(request)
  const { source, target, moveEmployees, employees, sessions, snapshot, resourceCount, affectedOrganizations } = plan
  const previewId = crypto.randomUUID()
  const expiresAt = new Date(Date.now() + 10 * 60_000).toISOString()
  const preview: MigrationPreview = {
    previewId, confirmationToken: crypto.randomUUID(), expiresAt, requiresConfirmation: true,
    sourceOrganizationName: source.name, targetOrganizationName: target.name,
    affectedOrganizationCount: affectedOrganizations, affectedEmployeeCount: employees.length,
    affectedResourceCount: resourceCount, affectedSessionCount: sessions.length,
    changes: moveEmployees ? employees.map((user) => ({
      entityType: 'User', entityId: user.id, fromOrgNodeId: source.id, toOrgNodeId: target.id, description: 'Change direct organization',
    })) : [{
      entityType: 'Organization', entityId: source.id, fromOrgNodeId: source.parentId ?? null,
      toOrgNodeId: target.id, description: 'Change parent organization',
    }],
  }
  pendingMigrations.set(previewId, { request: structuredClone(request), preview, snapshot })
  return preview
}

function adjustMembershipTotals(from: string | undefined, to: string | undefined, count = 1) {
  const byId = new Map(organizations.map((item) => [item.id, item]))
  for (const [id, delta] of [[from, -count], [to, count]] as const) {
    let current = id ? byId.get(id) : undefined
    while (current) {
      byId.set(current.id, {
        ...current,
        members: current.members + (current.id === id ? delta : 0),
        descendantMembers: current.descendantMembers + delta,
      })
      current = current.parentId ? byId.get(current.parentId) : undefined
    }
  }
  organizations = organizations.map((item) => byId.get(item.id) ?? item)
}

function executeMigration({ previewId, confirmationToken }: Schema['ExecuteOrganizationMigrationRequest']) {
  const pending = pendingMigrations.get(previewId)
  if (!pending || pending.preview.confirmationToken !== confirmationToken || Date.parse(pending.preview.expiresAt) <= Date.now()) {
    throw new Error('The migration preview is invalid or expired. Review the migration again.')
  }
  pendingMigrations.delete(previewId)
  const { source, target, moveEmployees, employees, sessions, snapshot, affectedOrganizations } = migrationPlan(pending.request)
  if (snapshot !== pending.snapshot) throw new Error('The migration impact has changed. Review the migration again.')
  if (moveEmployees) {
    users = users.map((user) => user.organizationId === source.id && pending.request.employeeIds?.includes(user.id)
      ? { ...user, organizationId: target.id, organization: target.name } : user)
    adjustMembershipTotals(source.id, target.id, employees.length)
  } else {
    organizations = organizations.map((item) => item.id === source.id ? {
      ...item, parentId: target.id, sortOrder: Number(pending.request.sortOrder ?? item.sortOrder),
    } : item)
    adjustMembershipTotals(source.parentId, target.id, employees.length)
  }
  for (const session of sessions) session.status = 'revoked'
  return {
    migrationId: crypto.randomUUID(), executedAt: new Date().toISOString(),
    affectedOrganizationCount: affectedOrganizations, affectedEmployeeCount: employees.length,
  }
}

function pageRows<T>(rows: T[], params: URLSearchParams) {
  const page = Math.max(1, Number(params.get('page') ?? 1))
  const pageSize = Math.min(500, Math.max(1, Number(params.get('pageSize') ?? 50)))
  return { items: rows.slice((page - 1) * pageSize, page * pageSize), page, pageSize, total: rows.length }
}

function matchingCalls(params: URLSearchParams) {
  const search = params.get('search')?.trim().toLowerCase()
  const status = params.get('status')
  const outcome = params.get('outcome')
  const model = params.get('model')
  const supplier = params.get('supplierId')
  const organization = params.get('organizationId')
  const from = Date.parse(params.get('from') ?? '')
  const to = Date.parse(params.get('to') ?? '')
  const trace = params.get('traceId')
  const rows = calls.filter((call) => {
    const timestamp = Date.parse(call.occurredAt)
    const result = call.status === 'failed' ? 'failed' : 'success'
    const slow = call.latency >= 10_000
    return (!search || [call.actor, call.traceId, call.model, call.supplier, call.organization].some((text) => text.toLowerCase().includes(search))) &&
      (!model || call.model === model) && (!supplier || call.supplierId === supplier) && (!trace || call.traceId === trace) &&
      (!organization || call.organizationId === organization) && !(timestamp < from) && !(timestamp >= to) &&
      (!outcome || outcome === result) && (!status || status === result || (status === 'slow' && slow))
  })
  return status === 'slow' ? rows.sort((a, b) => b.latency - a.latency) : rows
}

function callSummary(rows: CallView[]): CallAnalyticsView {
  const count = rows.length
  const durations = rows.map((call) => call.latency).sort((a, b) => a - b)
  const percentile = (rank: number) => durations[Math.ceil(rank * count) - 1] ?? 0
  const successes = rows.filter((call) => call.status !== 'failed').length
  const slow = rows.filter((call) => call.latency >= 10_000).length
  return {
    requests: count, successes, failures: count - successes, successRate: count ? successes / count * 100 : 0,
    slow, slowRate: count ? slow / count * 100 : 0, p50: percentile(0.5), p95: percentile(0.95), p99: percentile(0.99),
    tokens: rows.reduce((sum, call) => sum + call.tokens, 0), cost: rows.reduce((sum, call) => sum + call.cost, 0), currency: 'CNY',
  }
}

function modelUsage(rows: CallView[], params: URLSearchParams) {
  const groups = new Map<string, CallView[]>()
  for (const row of rows) {
    const group = groups.get(row.model) ?? []
    group.push(row)
    groups.set(row.model, group)
  }
  const summaries = [...groups.values()].sort((a, b) => b.length - a.length).map((group): ModelUsageView => {
    const successes = group.filter((call) => call.status !== 'failed').length
    return {
      id: models.find((model) => model.code === group[0].model)?.id ?? group[0].model, model: group[0].model,
      calls: group.length, callers: new Set(group.map((row) => row.actor)).size, successRate: successes / group.length * 100,
      averageLatency: group.reduce((sum, call) => sum + call.latency, 0) / group.length,
      cost: group.reduce((sum, call) => sum + call.cost, 0), currency: 'CNY',
    }
  })
  return pageRows(summaries, params)
}

function usageRows(params: URLSearchParams, applyOutcome = true) {
  const search = params.get('search')?.trim().toLowerCase()
  const status = params.get('status')
  const type = params.get('eventType')
  const model = params.get('model')
  const trace = params.get('traceId')
  const from = Date.parse(params.get('from') ?? '')
  const to = Date.parse(params.get('to') ?? '')
  return usage.filter((row) => {
    const timestamp = Date.parse(row.occurredAt)
    const success = row.status === 'approved' ? 'success' : ['rejected', 'expired', 'revoked', 'cancelled'].includes(row.status) ? 'failed' : row.status
    return (!search || [row.resource, row.resourceId, row.traceId].some((text) => text?.toLowerCase().includes(search))) &&
      (!trace || trace === row.traceId) && (!type || type === row.type) && (!model || (row.type === 'model' && row.resource === model)) &&
      !(timestamp < from) && !(timestamp >= to) && (!applyOutcome || !status || status === success || (status === 'slow' && row.latency >= 10_000))
  })
}

function activitySummary(params: URLSearchParams): ActivityPageView {
  const completed = usageRows(params, false).filter((row) => row.type !== 'approval')
  const today = usage.filter((row) => row.type !== 'approval' && row.occurredAt.startsWith('2026-12-20'))
  const successes = completed.filter((row) => row.status === 'success').length
  return {
    ...pageRows(usageRows(params), params), todayCount: today.length,
    successRate: completed.length ? successes / completed.length * 100 : null,
    todayCost: today.reduce((sum, row) => sum + (row.cost ?? 0), 0), currency: 'CNY',
  }
}

function activityCsv(rows: (CallView | UsageView)[], personal: boolean) {
  const escape = (value: string | number | null) => {
    const text = String(value ?? '')
    const safe = /^[=+\-@\t\r]/.test(text) ? `'${text}` : text
    return `"${safe.replaceAll('"', '""')}"`
  }
  const headers = personal ? 'traceId,occurredAt,type,resource,resourceId,version,result,durationMs,tokens,cost,currency'
    : 'traceId,occurredAt,model,protocol,status,durationMs,inputTokens,outputTokens,cost,currency'
  const lines = rows.map((row) => {
    const values = 'model' in row ? [
      row.traceId, row.occurredAt, row.model, row.protocol ?? '', row.status === 'failed' ? 'failure' : 'success', row.latency, '', '', row.cost, row.currency ?? 'CNY',
    ] : [
      row.traceId, row.occurredAt, row.type, row.resource, row.resourceId ?? '', row.version ?? '', row.status, row.latency, row.tokens || null, row.cost, row.cost == null ? '' : row.currency ?? 'CNY',
    ]
    return values.map(escape).join(',')
  })
  return [headers, ...lines].join('\n') + '\n'
}

export function getMockResponse<T>(path: string, init: RequestInit = {}): T {
  const url = new URL(path, 'https://anex.internal')
  const method = (init.method ?? 'GET').toUpperCase()
  if (method === 'POST' && url.pathname === '/api/v1/me/devices/revoke-others') {
    const others = devices.filter((row) => row.employeeId === 'u-1' && !row.current && row.status === 'active')
    others.forEach((row) => { row.status = 'revoked' })
    return { loggedOut: true, revokedSessionCount: others.length } as T
  }
  if (method === 'POST' && url.pathname === '/api/v1/me/devices/revoke') {
    const request = JSON.parse(String(init.body ?? '{}')) as components['schemas']['RevokeDeviceRequest']
    const owned = devices.filter((row) => row.employeeId === 'u-1' && row.deviceId === request.deviceId)
    if (owned.some((row) => row.id === request.sessionId && row.current)) {
      throw new Error('Use sign out to end the current session.')
    }
    if (!request.sessionId) {
      const affected = owned.filter((row) => row.status === 'active')
      if (!affected.length || owned.some((row) => row.current)) return { revoked: false, sessionId: null } as T
      affected.forEach((row) => { row.status = 'revoked' })
      return { revoked: true, sessionId: null } as T
    }
    const selected = owned.find((row) => row.id === request.sessionId && row.status === 'active')
    if (selected) selected.status = 'revoked'
    return { revoked: Boolean(selected), sessionId: request.sessionId } as T
  }
  const deviceRevoke = /^\/api\/v1\/admin\/devices\/([^/]+)\/revoke$/.exec(url.pathname)
  if (method === 'POST' && deviceRevoke) {
    const affected = devices.filter((row) => row.deviceId === deviceRevoke[1])
    affected.forEach((row) => { if (row.status !== 'revoked') row.status = 'revoked' })
    return { revoked: affected.length > 0, sessionId: affected.length === 1 ? affected[0].id : null } as T
  }
  const supplierMatch = /^\/api\/v1\/me\/suppliers(?:\/([^/]+)(\/test)?)?$/.exec(url.pathname)
  if (supplierMatch && (method !== 'GET' || supplierMatch[1])) {
    const id = supplierMatch[1]
    const index = personalSuppliers.findIndex((supplier) => supplier.id === id)
    const current = personalSuppliers[index]
    if (id && !current) throw new Error('This personal supplier no longer exists.')
    if (current?.kind === 'enterprise-default') throw new Error('The enterprise default supplier is managed by your company.')
    if (supplierMatch[2] && method === 'POST' && current) {
      const healthy = current.credentialStatus === 'configured' && !new URL(current.endpoint ?? 'https://unreachable.invalid').hostname.endsWith('.invalid')
      current.health = healthy ? 'healthy' : 'unhealthy'
      return {
        supplierId: current.id, healthy, checkedAt: new Date().toISOString(), latencyMilliseconds: healthy ? 42 : null,
        errorRate: healthy ? 0 : 1, message: healthy ? 'Connection succeeded.' : 'The supplier is unreachable.',
      } as T
    }
    if (method === 'GET' && current) return structuredClone(current) as T
    const affectedRoutes = current ? personalRoutes.filter((route) =>
      route.primarySupplierId === current.id || route.backupSupplierId === current.id,
    ) : []
    if (method === 'DELETE' && current) {
      if (affectedRoutes.length) throw new Error('Remove this supplier from personal routes before deleting it.')
      personalSuppliers.splice(index, 1)
      return { id: current.id, deleted: true } as T
    }
    if ((method === 'POST' || method === 'PUT') && !supplierMatch[2]) {
      const request = JSON.parse(String(init.body ?? '{}')) as components['schemas']['CreatePersonalSupplierRequest'] |
        components['schemas']['UpdatePersonalSupplierRequest']
      const modelIds = request.models.map((model) => model.modelId.trim())
      if (!request.dataPolicyAccepted || !modelIds.length || modelIds.includes('') || new Set(modelIds.map((id) => id.toLowerCase())).size !== modelIds.length ||
          request.models.some(({ price }) => price && ((price.inputPerMillionTokens == null) !== (price.outputPerMillionTokens == null)))) {
        throw new Error('Confirm the data policy and provide distinct model IDs.')
      }
      const protocol = 'protocol' in request ? mockSupplierProtocols[request.protocol as keyof typeof mockSupplierProtocols] : current?.protocol
      if (!protocol || (!current && !request.secret?.trim())) throw new Error('A protocol and a credential are required.')
      const supplier: PersonalSupplierView = {
        id: current?.id ?? crypto.randomUUID(), name: request.name.trim(), kind: 'personal', protocol,
        endpoint: request.endpoint, authenticationMethod: request.authenticationMethod, region: request.region ?? undefined,
        credentialStatus: current?.credentialStatus === 'configured' || request.secret?.trim() ? 'configured' : 'not-configured',
        health: current?.health ?? 'healthy', models: modelIds,
        modelPricing: request.models.flatMap(({ modelId, price }) => price ? [{
          modelId: modelId.trim(), inputPrice: Number(price.inputPerMillionTokens), outputPrice: Number(price.outputPerMillionTokens),
          cachedInputPrice: price.cachedInputPerMillionTokens == null ? null : Number(price.cachedInputPerMillionTokens),
          currency: price.currency,
        }] : []),
        status: 'status' in request && request.status === 'inactive' ? 'stopped' : 'active',
        dataPolicyAccepted: request.dataPolicyAccepted,
      }
      const retainedIds = new Set(modelIds.map((id) => id.toLowerCase()))
      for (const route of affectedRoutes) {
        const primaryRemoved = route.primarySupplierId === supplier.id && !retainedIds.has(route.primaryModel.toLowerCase())
        const backupRemoved = route.backupSupplierId === supplier.id && !retainedIds.has(route.backupModel.toLowerCase())
        if (supplier.status === 'stopped' || primaryRemoved || backupRemoved) {
          route.status = 'stopped'
          route.reason = 'Referenced model or supplier is unavailable.'
        }
        if (route.primarySupplierId === supplier.id) route.primarySupplier = supplier.name
        if (route.backupSupplierId === supplier.id) route.backupSupplier = supplier.name
      }
      if (current) personalSuppliers.splice(index, 1, supplier)
      else personalSuppliers.push(supplier)
      return structuredClone(supplier) as T
    }
  }
  const probeMatch = /^\/api\/v1\/admin\/suppliers\/([^/]+)\/test$/.exec(url.pathname)
  if (probeMatch && method === 'POST') {
    const supplier = suppliers.find((item) => item.id === probeMatch[1])
    if (!supplier) throw new Error('This supplier no longer exists.')
    const healthy = supplier.credentialStatus !== 'missing'
    supplier.health = healthy ? 'healthy' : 'unhealthy'
    return {
      supplierId: supplier.id, healthy, checkedAt: new Date().toISOString(), latencyMilliseconds: healthy ? 42 : null,
      errorRate: healthy ? 0 : 1, message: healthy ? 'Connection succeeded.' : 'The supplier is unreachable.',
    } as T
  }
  const routeMatch = /^\/api\/v1\/me\/routes(?:\/([^/]+))?$/.exec(url.pathname)
  if (routeMatch && method !== 'GET') {
    const routeId = routeMatch[1]
    const index = personalRoutes.findIndex((route) => route.id === routeId)
    const current = personalRoutes[index]
    if (routeId && !current) throw new Error('This personal route no longer exists.')
    if (method === 'DELETE' && current) {
      personalRoutes.splice(index, 1)
      return { id: current.id, deleted: true } as T
    }
    if (method === 'POST' || method === 'PUT') {
      const request = JSON.parse(String(init.body ?? '{}')) as components['schemas']['CreatePersonalRouteRequest']
      const model = employeeModels.find((item) => item.id === (current?.modelId ?? request.modelId) && item.status === 'active')
      const primary = personalSuppliers.find((item) => item.id === request.primarySupplierId)
      const backup = personalSuppliers.find((item) => item.id === request.backupSupplierId)
      if (!model || !primary || primary.status !== 'active' || !primary.dataPolicyAccepted || primary.protocol !== model.protocol || !primary.models.includes(request.primaryModelId)) {
        throw new Error('Choose an available model and primary supplier.')
      }
      if (request.backupSupplierId && (!backup || backup.status !== 'active' || !backup.dataPolicyAccepted || backup.protocol !== model.protocol || !backup.models.includes(request.backupModelId ?? ''))) {
        throw new Error('Choose an available backup supplier and model.')
      }
      const route: PersonalRouteView = {
        id: current?.id ?? crypto.randomUUID(),
        name: request.modelName.trim(),
        modelId: model.id,
        model: model.name,
        modelCode: model.code,
        strategy: mockRouteStrategy(request.strategy) as PersonalRouteView['strategy'],
        primarySupplierId: primary.id,
        primarySupplier: primary.name,
        primaryModel: request.primaryModelId,
        backupSupplierId: backup?.id,
        backupSupplier: backup?.name ?? '',
        backupModel: request.backupModelId ?? '',
        status: request.status === 'active' ? 'active' : 'stopped',
      }
      if (current) personalRoutes.splice(index, 1, route)
      else personalRoutes.push(route)
      return route as T
    }
  }
  if (url.pathname === '/api/v1/admin/identity-providers' && method === 'GET') {
    return { items: identityProviders, total: identityProviders.length } as T
  }
  if (method === 'POST' && url.pathname === '/api/v1/admin/identity-providers') {
    const request = JSON.parse(String(init.body ?? '{}')) as Record<string, unknown>
    const id = String(request.id ?? '').toLowerCase()
    if (!id) throw new Error('A provider ID is required.')
    if (identityProviders.some((provider) => provider.id === id)) throw new Error('An identity provider with this ID already exists.')
    const now = new Date().toISOString()
    const provider: IdentityProviderView = {
      id,
      displayName: String(request.displayName ?? id),
      kind: String(request.kind ?? 'Oidc'),
      clientId: String(request.clientId ?? ''),
      secretConfigured: Boolean(request.clientSecret),
      authority: request.authority ? String(request.authority) : null,
      scopes: request.scopes ? String(request.scopes) : null,
      enabled: request.enabled !== false,
      sortOrder: Number(request.sortOrder ?? identityProviders.length),
      tenantRestriction: request.tenantRestriction ? String(request.tenantRestriction) : null,
      subjectClaim: request.subjectClaim ? String(request.subjectClaim) : null,
      emailClaim: request.emailClaim ? String(request.emailClaim) : null,
      displayNameClaim: request.displayNameClaim ? String(request.displayNameClaim) : null,
      createdAt: now,
      updatedAt: now,
    }
    identityProviders = [...identityProviders, provider]
    return provider as T
  }
  if (method === 'PUT' && url.pathname === '/api/v1/admin/identity-providers/order') {
    const request = JSON.parse(String(init.body ?? '{}')) as { providerIds?: string[] }
    const order = request.providerIds ?? []
    identityProviders = [...identityProviders]
      .sort((left, right) => order.indexOf(left.id) - order.indexOf(right.id))
      .map((provider, index) => ({ ...provider, sortOrder: index }))
    return identityProviders as T
  }
  if (method === 'POST' && /^\/api\/v1\/admin\/identity-providers\/[^/]+\/test$/.test(url.pathname)) {
    const id = decodeURIComponent(url.pathname.split('/').slice(-2)[0] ?? '')
    return { id, reachable: true, message: 'The identity provider configuration is reachable.', checkedAt: new Date().toISOString() } as T
  }
  if (method === 'PUT' && /^\/api\/v1\/admin\/identity-providers\/[^/]+$/.test(url.pathname)) {
    const id = decodeURIComponent(url.pathname.split('/').pop() ?? '')
    const request = JSON.parse(String(init.body ?? '{}')) as Record<string, unknown>
    const current = identityProviders.find((provider) => provider.id === id)
    if (!current) throw new Error('The identity provider was not found.')
    const updated: IdentityProviderView = {
      ...current,
      displayName: String(request.displayName ?? current.displayName),
      kind: String(request.kind ?? current.kind),
      clientId: String(request.clientId ?? current.clientId),
      secretConfigured: current.secretConfigured || Boolean(request.clientSecret),
      authority: request.authority ? String(request.authority) : null,
      scopes: request.scopes ? String(request.scopes) : null,
      enabled: request.enabled !== false,
      sortOrder: Number(request.sortOrder ?? current.sortOrder),
      tenantRestriction: request.tenantRestriction ? String(request.tenantRestriction) : null,
      subjectClaim: request.subjectClaim ? String(request.subjectClaim) : null,
      emailClaim: request.emailClaim ? String(request.emailClaim) : null,
      displayNameClaim: request.displayNameClaim ? String(request.displayNameClaim) : null,
      updatedAt: new Date().toISOString(),
    }
    identityProviders = identityProviders.map((provider) => (provider.id === id ? updated : provider))
    return updated as T
  }
  if (method === 'POST' && url.pathname === '/api/v1/me/api-keys') {
    const request = JSON.parse(String(init.body ?? '{}')) as components['schemas']['CreateApiKeyRequest']
    const id = `key-${Date.now()}`
    const keyPrefix = `anx_sk_${id.replace(/[^a-z0-9]/gi, '').slice(-9).padEnd(9, '0')}`
    const apiKey: ApiKeyView = {
      id,
      name: request.name,
      keyPrefix,
      scopes: request.scopes?.length ? request.scopes : ['model:invoke', 'model:read'],
      ownerEmployeeId: 'emp-001',
      workloadIdentityId: request.workloadIdentityId ?? null,
      orgNodeId: 'org-platform',
      status: 'active',
      createdAt: new Date().toISOString(),
      expiresAt: request.expiresAt ?? new Date(Date.now() + 90 * 86400000).toISOString(),
      lastUsedAt: null,
      revokedAt: null,
      revokedReason: null,
    }
    apiKeys = [apiKey, ...apiKeys]
    return { apiKey, secret: `${keyPrefix}_${id.replace(/-/g, '')}` } as T
  }
  if (method === 'POST' && /^\/api\/v1\/me\/api-keys\/[^/]+\/revoke$/.test(url.pathname)) {
    const id = decodeURIComponent(url.pathname.split('/').slice(-2)[0] ?? '')
    const request = JSON.parse(String(init.body ?? '{}')) as components['schemas']['RevokeApiKeyRequest']
    const index = apiKeys.findIndex((item) => item.id === id)
    if (index < 0) return { ok: false } as T
    const updated: ApiKeyView = {
      ...apiKeys[index],
      status: 'disabled',
      revokedAt: new Date().toISOString(),
      revokedReason: request.reason ?? 'revoked-by-owner',
    }
    apiKeys = apiKeys.map((item, itemIndex) => (itemIndex === index ? updated : item))
    return updated as T
  }
  if (method === 'POST' && url.pathname === '/api/v1/admin/models/models-dev/preview') {
    const request = JSON.parse(String(init.body ?? '{}')) as components['schemas']['ModelsDevImportPreviewRequest']
    const selectedNames = request.supplierNames?.length ? new Set(request.supplierNames.map((name) => name.toLowerCase())) : null
    const supplierPreviews = modelsDevSuppliers
      .filter((supplier) => !selectedNames || selectedNames.has(supplier.id.toLowerCase()))
      .map((supplier) => {
        const existing = suppliers.find((item) => item.name.toLowerCase() === supplier.name.toLowerCase())
        return { ...supplier, alreadyConfigured: Boolean(existing), existingSupplierId: existing?.id ?? null }
      })
    const selectedSupplierIds = new Set(supplierPreviews.map((supplier) => supplier.id))
    const search = request.modelSearch?.trim().toLowerCase() ?? ''
    const entries = modelsDevModels
      .filter((model) => selectedSupplierIds.has(model.supplierId))
      .filter((model) => !search || model.name.toLowerCase().includes(search) || model.id.toLowerCase().includes(search) || model.description?.toLowerCase().includes(search))
      .map((model) => {
        const supplier = supplierPreviews.find((item) => item.id === model.supplierId)
        const alreadyConfigured = Boolean(supplier?.existingSupplierId && models.some((item) => item.supplierId === supplier.existingSupplierId && item.code === model.id))
        const preview = { ...model, alreadyConfigured }
        delete (preview as MockModelsDevModel & { supplierId?: string }).supplierId
        return preview
      })
    const page = Math.max(1, Number(request.page ?? 1))
    const pageSize = Math.max(1, Number(request.pageSize ?? 50))
    return {
      previewId: 'models-dev-preview-1',
      newSupplierCount: supplierPreviews.filter((supplier) => !supplier.alreadyConfigured).length,
      newModelCount: entries.filter((model) => !model.alreadyConfigured).length,
      updatedPriceCount: 0,
      warnings: [],
      suppliers: supplierPreviews,
      models: entries.slice((page - 1) * pageSize, page * pageSize),
      totalModelCount: entries.length,
    } as T
  }
  if (method === 'POST' && url.pathname === '/api/v1/admin/models/models-dev/import') {
    const request = JSON.parse(String(init.body ?? '{}')) as components['schemas']['ModelsDevImportRequest']
    const selectedNames = request.supplierNames?.length ? new Set(request.supplierNames.map((name) => name.toLowerCase())) : null
    const selectedModels = request.modelIds?.length ? new Set(request.modelIds.map((id) => id.toLowerCase())) : null
    const entries = modelsDevModels.filter((model) =>
      (!selectedNames || selectedNames.has(model.supplierId.toLowerCase())) &&
      (!selectedModels || selectedModels.has(`${model.supplierId}/${model.id}`.toLowerCase())))
    let importedSupplierCount = 0
    let importedModelCount = 0
    for (const supplierPreview of modelsDevSuppliers) {
      const supplierEntries = entries.filter((model) => model.supplierId === supplierPreview.id)
      if (!supplierEntries.length) continue
      let supplier = suppliers.find((item) => item.name.toLowerCase() === supplierPreview.name.toLowerCase())
      if (!supplier) {
        const protocol = supplierEntries[0].protocol === 'anthropicMessages' ? 'anthropic' : 'openai'
        supplier = {
          id: `models-dev-${supplierPreview.id}`,
          name: supplierPreview.name,
          protocol,
          endpoint: supplierPreview.apiEndpoint ?? 'https://supplier.invalid',
          region: 'global', credentialStatus: 'missing', health: 'degraded', requests: 0, latency: 0, errorRate: 0, models: 0,
        }
        suppliers.push(supplier)
        importedSupplierCount += 1
      }
      for (const entry of supplierEntries) {
        if (models.some((item) => item.supplierId === supplier.id && item.code === entry.id)) continue
        models.push({
          id: `models-dev-${supplier.id}-${entry.id}`,
          name: entry.name,
          code: entry.id,
          supplierId: supplier.id,
          supplierName: supplier.name,
          protocol: entry.protocol === 'anthropicMessages' ? 'anthropic' : entry.protocol === 'openAiResponses' ? 'openai-responses' : 'openai',
          capabilities: entry.capabilities,
          contextLength: Number(entry.contextLength),
          inputPrice: Number(entry.inputPrice),
          outputPrice: Number(entry.outputPrice),
          currency: entry.currency,
          health: 'degraded', successRate: 0, latency: 0, status: 'active',
        })
        importedModelCount += 1
      }
      supplier.models = models.filter((model) => model.supplierId === supplier.id).length
    }
    return {
      operationId: request.previewId,
      status: 'Completed',
      message: `Imported ${importedSupplierCount} suppliers and ${importedModelCount} models.`,
    } as T
  }
  if (method === 'POST' && url.pathname === '/api/v1/admin/suppliers') {
    const request = JSON.parse(String(init.body ?? '{}')) as components['schemas']['CreateSupplierRequest']
    const supplier: SupplierView = {
      id: `supplier-${Date.now()}`,
      name: request.name,
      protocol: request.protocol === 'anthropicMessages' ? 'anthropic' : request.protocol === 'openAiResponses' ? 'openai-responses' : 'openai',
      endpoint: request.endpoint,
      region: request.region ?? 'global',
      credentialStatus: request.credentialSecret ? 'configured' : 'missing',
      health: 'degraded', requests: 0, latency: 0, errorRate: 0, models: 0,
    }
    suppliers.push(supplier)
    return supplier as T
  }
  if (method === 'POST' && /\/admin\/suppliers\/[^/]+\/credentials$/.test(url.pathname)) {
    const request = JSON.parse(String(init.body ?? '{}')) as components['schemas']['CreateSupplierCredentialRequest']
    const supplier = suppliers.find((item) => item.id === request.supplierId)
    if (supplier) supplier.credentialStatus = 'configured'
    return { operationId: `credential-${Date.now()}`, status: 'Completed', message: null } as T
  }
  if (method === 'POST' && url.pathname === '/api/v1/admin/models') {
    const request = JSON.parse(String(init.body ?? '{}')) as components['schemas']['CreateModelRequest']
    const supplier = suppliers.find((item) => item.id === request.supplierId)
    const capabilities = request.capabilities
    const model: ModelView = {
      id: `model-${Date.now()}`,
      name: request.logicalName,
      code: request.upstreamModelId,
      supplierId: request.supplierId,
      supplierName: supplier?.name ?? '',
      protocol: request.protocol === 'anthropicMessages' ? 'anthropic' : request.protocol === 'openAiResponses' ? 'openai-responses' : 'openai',
      capabilities: [
        ...(capabilities.text ? ['text' as const] : []),
        ...(capabilities.multimodal ? ['vision' as const] : []),
        ...(capabilities.toolCalling ? ['tools' as const] : []),
        ...(capabilities.structuredOutput ? ['structured-output' as const] : []),
        ...(capabilities.embeddings ? ['embedding' as const] : []),
        ...(capabilities.rerank ? ['rerank' as const] : []),
      ],
      contextLength: Number(capabilities.contextWindow),
      inputPrice: Number(request.price.inputPerMillionTokens),
      outputPrice: Number(request.price.outputPerMillionTokens),
      currency: request.price.currency,
      health: 'degraded', successRate: 0, latency: 0, status: 'active',
    }
    models.push(model)
    if (supplier) supplier.models += 1
    return model as T
  }
  if (path.startsWith('/api/v1/admin/routing/simulate')) {
    const body = JSON.parse(String(init.body ?? '{}')) as { modelId?: string | null }
    const model = routeGraph.nodes.find((node) => node.kind === 'model' && node.modelId === body.modelId)
      ?? routeGraph.nodes.find((node) => node.kind === 'model')
    const strategyEdge = routeGraph.edges.find(
      (edge) => edge.source === model?.id && routeGraph.nodes.find((node) => node.id === edge.target)?.kind === 'strategy',
    )
    const strategy = routeGraph.nodes.find((node) => node.id === strategyEdge?.target)
    const targetEdge = routeGraph.edges.find(
      (edge) => edge.source === strategy?.id && routeGraph.nodes.find((node) => node.id === edge.target)?.kind === 'supplier',
    )
    const target = routeGraph.nodes.find((node) => node.id === targetEdge?.target)
    return {
      pathNodeIds: ['gateway', model?.id, strategy?.id, target?.id].filter(Boolean),
      finalModelId: target?.modelId ?? model?.modelId ?? 'model-1',
      finalSupplierId: target?.supplierId ?? 'sup-1',
      explanation: `Matched ${strategy?.strategy ?? 'priority'} for the selected organization and tags.`,
    } as T
  }
  if (method === 'POST' && url.pathname === '/api/v1/admin/routing') {
    const request = JSON.parse(String(init.body ?? '{}')) as {
      name: string
      expectedVersion?: number
      nodes: Array<{
        id: string
        kind: string
        name: string
        modelId?: string | null
        supplierId?: string | null
        strategy?: string | null
        priority?: number | null
      }>
      edges: Array<{
        id: string
        fromNodeId: string
        toNodeId: string
        weight?: number | null
        priority?: number | null
        failoverOrder?: number | null
        conditions?: Array<{ kind: string; operator: string; field: string; value: string; description?: string | null }>
      }>
      reliability: {
        maxRetries: number
        connectTimeoutMilliseconds: number
        firstTokenTimeoutMilliseconds: number
        idleTimeoutMilliseconds: number
        totalTimeoutMilliseconds: number
        circuitBreakerErrorRate: number
        circuitBreakerMinimumSamples: number
        healthCheckIntervalSeconds: number
        removeUnhealthyUpstreams: boolean
        maxConcurrentRequests: number
        queueCapacity: number
        degradationOrder: string[]
      }
    }
    const entry = request.nodes.find((node) => node.kind === 'modelEntry')
    const entryName = entry?.name ?? request.name
    const existingModel = routeGraph.nodes.find(
      (node) =>
        node.kind === 'model' &&
        (node.routeName === request.name || node.label.toLowerCase() === entryName.toLowerCase()),
    )
    const removed = new Set<string>()
    if (existingModel) {
      const queue = [existingModel.id]
      while (queue.length) {
        const id = queue.shift()
        if (!id || removed.has(id)) continue
        removed.add(id)
        for (const edge of routeGraph.edges) {
          if (edge.source === id && !removed.has(edge.target)) queue.push(edge.target)
        }
      }
    }
    const remainingNodes = routeGraph.nodes.filter((node) => !removed.has(node.id))
    const remainingEdges = routeGraph.edges.filter((edge) => !removed.has(edge.source) && !removed.has(edge.target))
    const version = (Number(request.expectedVersion) || existingModel?.routeVersion || 0) + 1
    const routeId =
      existingModel?.routeId ??
      `route-${String(request.name).toLowerCase().replaceAll(/[^a-z0-9]+/g, '-').replaceAll(/^-|-$/g, '') || Date.now()}`
    const newNodes: RouteGraphView['nodes'] = request.nodes.map((node) => {
      const kind =
        node.kind === 'modelEntry' ? ('model' as const) : node.kind === 'strategy' ? ('strategy' as const) : ('supplier' as const)
      const model = node.modelId ? models.find((item) => item.id === node.modelId) : undefined
      const supplier = node.supplierId ? suppliers.find((item) => item.id === node.supplierId) : undefined
      const strategy = mockRouteStrategy(node.strategy)
      if (kind === 'model') {
        return {
          id: node.id,
          kind,
          label: node.name,
          subtitle: 'Public model',
          status: 'healthy' as const,
          metric: 'new',
          modelId: node.modelId ?? undefined,
          routeId,
          routeName: request.name,
          routeVersion: version,
          routePublished: false,
          modelSource: node.modelId ? ('configured' as const) : ('custom' as const),
        }
      }
      if (kind === 'strategy') {
        return {
          id: node.id,
          kind,
          label: node.name,
          subtitle: strategy,
          status: 'active' as const,
          metric: 'new',
          strategy,
          routeId,
          routeName: request.name,
          routeVersion: version,
          routePublished: false,
        }
      }
      return {
        id: node.id,
        kind,
        label: node.name || `${supplier?.name ?? 'Supplier'} · ${model?.code ?? model?.name ?? ''}`,
        subtitle: model?.name ?? 'Supplier + model',
        status: supplier?.health ?? ('healthy' as const),
        metric: 'new',
        supplierId: node.supplierId ?? undefined,
        modelId: node.modelId ?? undefined,
        routeId,
        routeName: request.name,
        routeVersion: version,
        routePublished: false,
      }
    })
    const newEdges: RouteGraphView['edges'] = request.edges.map((edge) => ({
      id: edge.id,
      source: edge.fromNodeId,
      target: edge.toNodeId,
      weight: edge.weight == null ? undefined : edge.weight <= 1 ? edge.weight * 100 : edge.weight,
      storedWeight: edge.weight ?? undefined,
      priority: edge.priority ?? undefined,
      failover: Boolean(edge.failoverOrder),
      failoverOrder: edge.failoverOrder ?? undefined,
      condition: edge.conditions?.[0]?.description ?? undefined,
      conditions: edge.conditions?.map((condition) => ({
        kind: condition.kind as NonNullable<RouteGraphView['edges'][number]['conditions']>[number]['kind'],
        operator: condition.operator,
        field: condition.field,
        value: condition.value,
        description: condition.description ?? undefined,
      })),
    }))
    if (entry) newEdges.push({ id: `gateway-${routeId}`, source: 'gateway', target: entry.id, weight: 100 })
    const gateway = remainingNodes.find((node) => node.kind === 'gateway') ?? routeGraph.nodes.find((node) => node.kind === 'gateway')
    const otherRemaining = remainingNodes.filter((node) => node.kind !== 'gateway')
    const nodes = gateway ? [gateway, ...otherRemaining, ...newNodes] : [...otherRemaining, ...newNodes]
    const edges = [...remainingEdges, ...newEdges]
    const currentVersion = Number(routeGraph.version.replace('v', '')) || 0
    routeGraph = {
      ...routeGraph,
      routeId,
      name: 'Enterprise route graph',
      version: `v${Math.max(version, currentVersion)}`,
      published: false,
      nodes,
      edges,
      metrics: {
        ...routeGraph.metrics,
        models: nodes.filter((node) => node.kind === 'model').length,
        strategies: nodes.filter((node) => node.kind === 'strategy').length,
        healthyUpstreams: nodes.filter((node) => node.kind === 'supplier' && node.status === 'healthy').length,
      },
      reliability: {
        retries: request.reliability.maxRetries,
        connectionTimeout: request.reliability.connectTimeoutMilliseconds / 1000,
        firstTokenTimeout: request.reliability.firstTokenTimeoutMilliseconds / 1000,
        circuitBreaker: request.reliability.circuitBreakerErrorRate * 100,
        circuitBreakerMinimumSamples: request.reliability.circuitBreakerMinimumSamples,
        idleTimeout: request.reliability.idleTimeoutMilliseconds / 1000,
        totalTimeout: request.reliability.totalTimeoutMilliseconds / 1000,
        healthCheckInterval: request.reliability.healthCheckIntervalSeconds,
        removeUnhealthyUpstreams: request.reliability.removeUnhealthyUpstreams,
        maxConcurrentRequests: request.reliability.maxConcurrentRequests,
        queueCapacity: request.reliability.queueCapacity,
        degradation: request.reliability.degradationOrder.join(' → '),
        degradationOrder: request.reliability.degradationOrder,
      },
    }
    return {
      id: routeId,
      name: request.name,
      version,
      status: 'draft',
      nodes: request.nodes,
      edges: request.edges,
      reliability: request.reliability,
    } as T
  }
  if (method === 'POST' && /\/admin\/routing\/[^/]+\/validate$/.test(url.pathname)) {
    return { valid: true, issues: [] } as T
  }
  if (method === 'POST' && /\/admin\/routing\/[^/]+\/publish$/.test(url.pathname)) {
    const id = decodeURIComponent(url.pathname.split('/').slice(-2)[0] ?? '')
    let version = Number(routeGraph.version.replace('v', '')) || 0
    const nodes = routeGraph.nodes.map((node) => {
      if (node.kind !== 'gateway' && node.routeId === id) {
        if (node.kind === 'model' && node.routeVersion) version = node.routeVersion
        return { ...node, routePublished: true }
      }
      return node
    })
    const models = nodes.filter((node) => node.kind === 'model')
    routeGraph = {
      ...routeGraph,
      nodes,
      published: models.length > 0 && models.every((node) => node.routePublished),
    }
    return { id, version, status: 'published' } as T
  }
  if (method === 'POST' && url.pathname === '/api/v1/admin/organizations/migration/preview') {
    return previewMigration(JSON.parse(String(init.body ?? '{}'))) as T
  }
  if (method === 'POST' && url.pathname === '/api/v1/admin/organizations/migration/execute') {
    return executeMigration(JSON.parse(String(init.body ?? '{}'))) as T
  }
  if (method === 'POST' && url.pathname === '/api/v1/admin/organizations') {
    const request = JSON.parse(String(init.body ?? '{}')) as components['schemas']['CreateOrganizationNodeRequest']
    const name = request.name?.trim() ?? ''
    if (name.length < 2) throw new Error('An organization name is required.')
    const parent = request.parentId ? organizations.find((item) => item.id === request.parentId) : undefined
    if (request.parentId && !parent) throw new Error('The parent organization was not found.')
    const code = request.code?.trim() || `ORG-${Date.now().toString(36).toUpperCase()}`
    if (organizations.some((item) => item.code?.toLowerCase() === code.toLowerCase())) {
      throw new Error('An organization with this code already exists.')
    }
    const organization: OrganizationView = {
      id: `org-${crypto.randomUUID()}`,
      name,
      parentId: request.parentId ?? undefined,
      code,
      managerEmployeeId: request.managerEmployeeId ?? undefined,
      sortOrder: Math.max(0, Number(request.sortOrder ?? 0)),
      members: 0,
      descendantMembers: 0,
      tokensToday: 0,
      costToday: 0,
      budgetUsage: 0,
      status: 'active',
    }
    organizations = [...organizations, organization]
    return organization as T
  }
  if (method === 'PUT' && /^\/api\/v1\/admin\/organizations\/[^/]+$/.test(url.pathname)) {
    const id = decodeURIComponent(url.pathname.split('/').pop() ?? '')
    const request = JSON.parse(String(init.body ?? '{}')) as components['schemas']['UpdateOrganizationNodeRequest']
    const current = organizations.find((item) => item.id === id)
    if (!current) throw new Error('The organization was not found.')
    const name = request.name?.trim() ?? ''
    if (name.length < 2) throw new Error('An organization name is required.')
    const code = request.code?.trim() || current.code
    if (organizations.some((item) => item.id !== id && item.code?.toLowerCase() === code?.toLowerCase())) {
      throw new Error('An organization with this code already exists.')
    }
    const updated: OrganizationView = {
      ...current,
      name,
      code,
      managerEmployeeId: request.managerEmployeeId ?? undefined,
      sortOrder: Math.max(0, Number(request.sortOrder ?? 0)),
      status: String(request.status).toLowerCase() === 'disabled' ? 'disabled' : 'active',
    }
    organizations = organizations.map((item) => (item.id === id ? updated : item))
    if (current.name !== updated.name) {
      users = users.map((user) => user.organizationId === id ? { ...user, organization: updated.name } : user)
      resources = resources.map((resource) => resource.organization === current.name
        ? { ...resource, organization: updated.name } : resource)
    }
    return updated as T
  }
  if (method === 'POST' && /^\/api\/v1\/admin\/organizations\/[^/]+\/move$/.test(url.pathname)) {
    const id = decodeURIComponent(url.pathname.split('/').slice(-2)[0] ?? '')
    const request = JSON.parse(String(init.body ?? '{}')) as components['schemas']['MoveOrganizationNodeRequest']
    const current = organizations.find((item) => item.id === id)
    if (!current) throw new Error('The organization was not found.')
    if ((request.parentId ?? undefined) !== current.parentId) {
      throw new Error('Use a migration preview to change the parent organization.')
    }
    const updated: OrganizationView = {
      ...current,
      sortOrder: Math.max(0, Number(request.sortOrder ?? 0)),
    }
    organizations = organizations.map((item) => (item.id === id ? updated : item))
    return updated as T
  }
  if (method === 'DELETE' && /^\/api\/v1\/admin\/organizations\/[^/]+$/.test(url.pathname)) {
    const id = decodeURIComponent(url.pathname.split('/').pop() ?? '')
    const current = organizations.find((item) => item.id === id)
    if (!current) throw new Error('The organization was not found.')
    if (!current.parentId) throw new Error('The root organization cannot be deleted.')
    if (organizations.some((item) => item.parentId === id)) {
      throw new Error('Move or delete child organization nodes first.')
    }
    if (users.some((user) => user.organizationId === id)) {
      throw new Error('Move or delete organization members first.')
    }
    organizations = organizations.filter((item) => item.id !== id)
    return { id, deleted: true } as T
  }
  if (method === 'POST' && url.pathname === '/api/v1/admin/users') {
    const request = JSON.parse(String(init.body ?? '{}')) as components['schemas']['CreateUserRequest']
    const displayName = request.displayName?.trim() ?? ''
    if (displayName.length < 2) throw new Error('A display name is required.')
    const organization = organizations.find((item) => item.id === request.orgNodeId)
    if (!organization) throw new Error('The organization was not found.')
    const roleIds = (request.roleIds ?? []).filter((roleId) => roleOptions.some((role) => role.id === roleId))
    if (roleIds.length === 0) throw new Error('Choose at least one role.')
    const roles = roleIds.map((roleId) => roleOptions.find((role) => role.id === roleId)?.name ?? roleId)
    const status = String(request.status).toLowerCase()
    const user: UserView = {
      id: `u-${Date.now()}`,
      name: displayName,
      email: request.email?.trim() ?? '',
      organizationId: organization.id,
      organization: organization.name,
      roles,
      roleIds,
      role: roles.join(', '),
      status: status === 'pending' ? 'invited' : status === 'active' ? 'active' : 'disabled',
      lastLogin: '—',
    }
    users = [...users, user]
    adjustMembershipTotals(undefined, organization.id)
    return user as T
  }
  if (method === 'PUT' && /^\/api\/v1\/admin\/users\/[^/]+$/.test(url.pathname)) {
    const id = decodeURIComponent(url.pathname.split('/').pop() ?? '')
    const request = JSON.parse(String(init.body ?? '{}')) as components['schemas']['UpdateUserRequest']
    const current = users.find((item) => item.id === id)
    if (!current) throw new Error('The user was not found.')
    if (current.organizationId !== request.orgNodeId) {
      throw new Error('Use a migration preview to transfer the user.')
    }
    const displayName = request.displayName?.trim() ?? ''
    if (displayName.length < 2) throw new Error('A display name is required.')
    const organization = organizations.find((item) => item.id === request.orgNodeId)
    if (!organization) throw new Error('The organization was not found.')
    const roleIds = (request.roleIds ?? []).filter((roleId) => roleOptions.some((role) => role.id === roleId))
    if (roleIds.length === 0) throw new Error('Choose at least one role.')
    const roles = roleIds.map((roleId) => roleOptions.find((role) => role.id === roleId)?.name ?? roleId)
    const status = String(request.status).toLowerCase()
    const updated: UserView = {
      ...current,
      name: displayName,
      email: request.email?.trim() ?? '',
      organizationId: organization.id,
      organization: organization.name,
      roles,
      roleIds,
      role: roles.join(', '),
      status: status === 'pending' ? 'invited' : status === 'active' ? 'active' : 'disabled',
    }
    users = users.map((item) => (item.id === id ? updated : item))
    return updated as T
  }
  if (method === 'POST' && /^\/api\/v1\/admin\/users\/[^/]+\/status$/.test(url.pathname)) {
    const id = decodeURIComponent(url.pathname.split('/').slice(-2)[0] ?? '')
    const request = JSON.parse(String(init.body ?? '{}')) as components['schemas']['SetUserStatusRequest']
    const current = users.find((item) => item.id === id)
    if (!current) throw new Error('The user was not found.')
    const active = String(request.status).toLowerCase() === 'active'
    const updated: UserView = { ...current, status: active ? 'active' : 'disabled' }
    users = users.map((item) => (item.id === id ? updated : item))
    return updated as T
  }
  if (method === 'DELETE' && /^\/api\/v1\/admin\/users\/[^/]+$/.test(url.pathname)) {
    const id = decodeURIComponent(url.pathname.split('/').pop() ?? '')
    const current = users.find((item) => item.id === id)
    if (!current) throw new Error('The user was not found.')
    users = users.filter((item) => item.id !== id)
    adjustMembershipTotals(current.organizationId, undefined)
    return { id, deleted: true } as T
  }
  if (method === 'POST' && ['/v1/chat/completions', '/v1/responses', '/v1/messages', '/v1/embeddings', '/v1/rerank'].includes(url.pathname)) {
    const { model } = JSON.parse(String(init.body ?? '{}')) as { model: string }
    const traceId = new Headers(init.headers).get('X-Trace-Id')
    if (traceId && /^[0-9A-HJKMNP-TV-Z]{26}$/i.test(traceId) && !usage.some((row) => row.traceId === traceId)) {
      const retrieval = url.pathname === '/v1/embeddings' || url.pathname === '/v1/rerank'
      usage.unshift({
        id: `usage-${traceId}`, occurredAt: new Date().toISOString(), resource: model, resourceId: model,
        type: 'model', status: 'success', tokens: retrieval ? 12 : 16, cost: 0.001, currency: 'CNY', latency: 84, traceId,
      })
    }
    if (url.pathname === '/v1/embeddings') {
      return {
        object: 'list', model, data: [{ object: 'embedding', index: 0, embedding: [0.1, 0.2, 0.3] }],
        usage: { prompt_tokens: 12, total_tokens: 12 },
      } as T
    }
    if (url.pathname === '/v1/rerank') {
      return {
        id: 'rerank-mock', object: 'list', model, results: [{ index: 0, relevance_score: 0.9 }, { index: 1, relevance_score: 0.4 }],
        usage: { input_tokens: 12, total_tokens: 12 },
      } as T
    }
    if (url.pathname === '/v1/messages') {
      return {
        id: 'msg-mock', type: 'message', role: 'assistant', model, content: [{ type: 'text', text: 'Mock response.' }],
        stop_reason: 'end_turn', usage: { input_tokens: 12, output_tokens: 4 },
      } as T
    }
    if (url.pathname === '/v1/responses') {
      return {
        id: 'resp-mock', object: 'response', status: 'completed', model,
        output: [{ type: 'message', role: 'assistant', content: [{ type: 'output_text', text: 'Mock response.' }] }],
        usage: { input_tokens: 12, output_tokens: 4, total_tokens: 16 },
      } as T
    }
    return {
      id: 'chatcmpl-mock', object: 'chat.completion', model,
      choices: [{ index: 0, message: { role: 'assistant', content: 'Mock response.' }, finish_reason: 'stop' }],
      usage: { prompt_tokens: 12, completion_tokens: 4, total_tokens: 16 },
    } as T
  }
  if (method !== 'GET' && method !== 'HEAD') {
    return { ok: true, id: `created-${Date.now()}` } as T
  }

  const range = url.searchParams.get('range') ?? '7d'
  const trendEnd = url.searchParams.has('from') ? new Date(url.searchParams.get('to') ?? Date.now()) : new Date(2026, 11, 20)
  const days = range === 'today' ? 1 : range === '30d' ? 30 : 7
  const rangeTrend = Array.from({ length: days }, (_, index) => {
    const date = new Date(trendEnd)
    date.setDate(trendEnd.getDate() - (days - index - 1))
    const source = trend[(index * 3 + days) % trend.length]
    return {
      ...source,
      label: date.toLocaleDateString('en-GB', { month: 'short', day: '2-digit' }),
      requests: range === 'today' ? Math.round(source.requests / 12) : source.requests,
    }
  })
  const rangeOverview: OverviewView = {
    ...overview,
    alerts: alerts.slice(0, 3),
    trend: rangeTrend,
    metrics: {
      ...overview.metrics,
      requests: rangeTrend.reduce((sum, point) => sum + point.requests, 0),
      tokens: Math.round(overview.metrics.tokens * (range === 'today' ? 0.08 : range === '30d' ? 3.6 : 1)),
      cost: Number((overview.metrics.cost * (range === 'today' ? 0.08 : range === '30d' ? 3.6 : 1)).toFixed(2)),
    },
  }

  let payload: unknown
  const organizationDetailMatch = /^\/api\/v1\/admin\/organizations\/([^/]+)$/.exec(url.pathname)
  if (method === 'GET' && organizationDetailMatch && !['sync-jobs', 'sync-conflicts'].includes(organizationDetailMatch[1])) {
    const organization = organizations.find((item) => item.id === organizationDetailMatch[1])
    if (organization) {
      payload = {
        todayTokens: organization.tokensToday,
        todayCost: organization.costToday,
        currency: 'CNY',
        monthlyBudget:
          organization.budgetUsage > 0 ? Math.round(organization.costToday / (organization.budgetUsage / 100)) : 0,
        budgetUsage: organization.budgetUsage,
        availableModels: models.filter((model) => model.status === 'active').map((model) => model.code),
        resourceScopes: [organization.id],
      }
      return payload as T
    }
  }
  switch (url.pathname) {
    case '/api/v1/admin/overview':
      payload = rangeOverview
      break
    case '/api/v1/admin/calls':
    case '/api/v1/admin/calls/slow': {
      const filters = new URLSearchParams(url.searchParams)
      if (url.pathname.endsWith('/slow')) filters.set('status', 'slow')
      payload = pageRows(matchingCalls(filters), filters)
      break
    }
    case '/api/v1/admin/calls/analytics':
      payload = callSummary(matchingCalls(url.searchParams))
      break
    case '/api/v1/admin/calls/models':
      payload = modelUsage(matchingCalls(url.searchParams), url.searchParams)
      break
    case '/api/v1/admin/calls/export':
      return activityCsv(matchingCalls(url.searchParams), false) as T
    case '/api/v1/me/activity':
      payload = activitySummary(url.searchParams)
      break
    case '/api/v1/me/activity/export':
      return activityCsv(usageRows(url.searchParams), true) as T
    case '/api/v1/me/usage/export':
      return activityCsv(usageRows(url.searchParams).filter((row) => row.type === 'model'), true) as T
    case '/api/v1/admin/suppliers':
      payload = { items: suppliers, total: suppliers.length }
      break
    case '/api/v1/admin/models':
      payload = { items: models, total: models.length }
      break
    case '/api/v1/admin/routing':
      payload = routeGraph
      break
    case '/api/v1/admin/organizations':
      payload = {
        items: organizations,
        syncHistory: [
          {
            id: 'sync-1',
            startedAt: iso(20, 2),
            trigger: 'Scheduled',
            status: 'success',
            added: 3,
            updated: 18,
            conflicts: 1,
          },
          {
            id: 'sync-2',
            startedAt: iso(19, 2),
            trigger: 'Scheduled',
            status: 'success',
            added: 0,
            updated: 4,
            conflicts: 0,
          },
          {
            id: 'sync-3',
            startedAt: iso(18, 14),
            trigger: 'Manual',
            status: 'failed',
            added: 0,
            updated: 0,
            conflicts: 0,
          },
        ],
      }
      break
    case '/api/v1/admin/users':
      payload = { items: users, total: users.length }
      break
    case '/api/v1/admin/permissions':
      payload = {
        roles: [
          'Platform admin',
          'Organization admin',
          'Node admin',
          'Security auditor',
          'Employee',
          'Developer / workload owner',
          'Read-only auditor',
        ],
        roleOptions,
        matrix: [
          { role: 'Platform admin', scope: 'All organizations', models: 'All', network: 'Manage', workloads: 'Manage' },
          {
            role: 'Organization admin',
            scope: 'Own organization + descendants',
            models: 'Authorized',
            network: 'View',
            workloads: 'View',
          },
          {
            role: 'Node admin',
            scope: 'Own node + descendants',
            models: 'Authorized',
            network: 'View',
            workloads: 'View',
          },
          {
            role: 'Security auditor',
            scope: 'Authorized security scope',
            models: 'View',
            network: 'View',
            workloads: 'View',
          },
          { role: 'Employee', scope: 'Self', models: 'Use authorized', network: '—', workloads: '—' },
          {
            role: 'Developer / workload owner',
            scope: 'Own workload',
            models: 'Use authorized',
            network: '—',
            workloads: 'Own',
          },
          { role: 'Read-only auditor', scope: 'Assigned scope', models: 'View', network: 'View', workloads: 'View' },
        ],
        modelAccess: employeeModels.map((model) => ({
          id: model.id,
          model: model.code,
          scope: 'Platform Engineering',
          mode: 'invoke',
        })),
        networkRules: [
          { id: 'net-1', name: 'Trusted internal egress', type: 'allow', cidr: '10.20.0.0/16', status: 'active' },
          { id: 'net-2', name: 'Legacy lab access', type: 'deny', cidr: '10.99.0.0/16', status: 'active' },
        ],
        workloads: [
          {
            id: 'wl-1',
            name: 'revenue-ops',
            owner: 'Finance operations',
            organization: 'Customer Operations',
            auth: 'mTLS',
            quota: '200k tokens/day',
            status: 'active',
          },
          {
            id: 'wl-2',
            name: 'support-export',
            owner: 'Customer Operations',
            organization: 'Customer Operations',
            auth: 'Signed request',
            quota: '50k tokens/day',
            status: 'active',
          },
        ],
      }
      break
    case '/api/v1/admin/devices':
      payload = { items: devices.map((row) => ({ ...row })), total: devices.length, metrics: mockDeviceMetrics() }
      break
    case '/api/v1/admin/assets/insights':
      payload = {
        metrics: { observed: 1284, active: 346, candidates: 24, enterpriseAssets: 86 },
        items: resources,
        candidates: assets.filter((asset) => asset.status === 'draft'),
        insights: [
          '4 duplicate prompt families detected across organizations.',
          'Customer summary skill has strong reuse potential.',
          'Log triage tool success rate fell below 95% this week.',
        ],
      }
      break
    case '/api/v1/admin/assets':
      payload = {
        items: assets.filter((asset) => asset.status !== 'draft'),
        total: assets.filter((asset) => asset.status !== 'draft').length,
      }
      break
    case '/api/v1/admin/resources': {
      const requestedType = url.searchParams.get('type')?.toLowerCase()
      const normalizedType = requestedType === 'mcpserver' ? 'mcp' : requestedType
      payload = {
        items: resources.filter((resource) => !normalizedType || resource.kind === normalizedType),
        total: resources.length,
      }
      break
    }
    case '/api/v1/admin/costs/summary':
      payload = {
        items: costRows,
        trend,
        insights: {
          today: 6240,
          change: 12.4,
          cacheSavings: 1820,
          highCostModelShare: 38,
          anomalies: ['Customer Operations forecast is 8% above budget.'],
        },
        allocations: costRows.map((row) => ({ organization: row.organization, amount: row.amount })),
      }
      break
    case '/api/v1/admin/costs/budgets':
      payload = { items: budgets }
      break
    case '/api/v1/admin/quotas':
      payload = {
        items: quotas,
        rateLimits: [
          { id: 'rl-1', scope: 'Platform Engineering', dimension: 'requests', limit: 600, window: 'minute' },
          { id: 'rl-2', scope: 'All employees', dimension: 'tokens', limit: 90000, window: 'minute' },
          { id: 'rl-3', scope: 'revenue-ops', dimension: 'concurrency', limit: 24, window: 'concurrent' },
        ],
      }
      break
    case '/api/v1/admin/quotas/rate-limits':
      payload = {
        rateLimits: [
          { id: 'rl-1', scope: 'Platform Engineering', dimension: 'requests', limit: 600, window: 'minute' },
          { id: 'rl-2', scope: 'All employees', dimension: 'tokens', limit: 90000, window: 'minute' },
          { id: 'rl-3', scope: 'revenue-ops', dimension: 'concurrency', limit: 24, window: 'concurrent' },
        ],
      }
      break
    case '/api/v1/admin/security/policies':
      payload = {
        events: securityEvents,
        policies: [
          'Content safety detection',
          'Prompt injection protection',
          'Tool parameter validation',
          'Output compliance',
          'Sensitive data egress control',
        ],
        classifications: [
          { name: 'Public', level: 1, policy: 'Standard logging' },
          { name: 'Internal', level: 2, policy: 'Authorized suppliers only' },
          { name: 'Confidential', level: 3, policy: 'Private models only' },
          { name: 'Sensitive', level: 4, policy: 'Redaction + private models' },
        ],
        retention: { prompts: 'Not retained by default', securityContextDays: 30, auditDays: 365, zeroRetention: true },
        legalHolds: [
          {
            id: 'hold-1',
            name: 'Audit preservation 2026-Q4',
            scope: 'Security audit logs',
            status: 'active',
            placedAt: iso(1, 9),
            owner: 'Legal',
          },
        ],
        reports: [
          { name: 'ISO 27001 access review', period: 'Q4 2026', status: 'ready' },
          { name: 'SOC 2 change evidence', period: '2026', status: 'ready' },
          { name: 'MLPS policy snapshot', period: '2026', status: 'draft' },
        ],
      }
      break
    case '/api/v1/admin/alerts':
      payload = {
        items: alerts,
        channels: ['Email', 'Webhook', 'Slack', 'Teams', 'Feishu', 'WeCom'],
        suppression: [
          {
            id: 'sup-1',
            name: 'Weekend maintenance',
            scope: 'Gateway latency',
            until: '2026-12-21T02:00:00Z',
            status: 'active',
          },
        ],
      }
      break
    case '/api/v1/admin/audit-logs':
      payload = { items: audit, total: audit.length }
      break
    case '/api/v1/admin/workloads':
      payload = {
        items: [
          {
            id: 'wl-1',
            name: 'revenue-ops',
            owner: 'Finance operations',
            organization: 'Customer Operations',
            auth: 'mTLS',
            quota: '200k tokens/day',
            status: 'active',
          },
          {
            id: 'wl-2',
            name: 'support-export',
            owner: 'Customer Operations',
            organization: 'Customer Operations',
            auth: 'Signed request',
            quota: '50k tokens/day',
            status: 'active',
          },
        ],
      }
      break
    case '/api/v1/admin/organizations/sync-jobs':
      payload = {
        syncHistory: [
          {
            id: 'sync-1',
            startedAt: iso(20, 2),
            trigger: 'Scheduled',
            status: 'success',
            added: 3,
            updated: 18,
            conflicts: 1,
          },
          {
            id: 'sync-2',
            startedAt: iso(19, 2),
            trigger: 'Scheduled',
            status: 'success',
            added: 0,
            updated: 4,
            conflicts: 0,
          },
          {
            id: 'sync-3',
            startedAt: iso(18, 14),
            trigger: 'Manual',
            status: 'failed',
            added: 0,
            updated: 0,
            conflicts: 0,
          },
        ],
      }
      break
    case '/api/v1/admin/security/retention':
      payload = {
        retention: { prompts: 'Not retained by default', securityContextDays: 30, auditDays: 365, zeroRetention: true },
        legalHolds: [{ id: 'hold-1' }],
      }
      break
    case '/api/v1/admin/security/compliance/report':
      payload = {
        reports: [
          { name: 'ISO 27001 access review', period: 'Q4 2026', status: 'ready' },
          { name: 'SOC 2 change evidence', period: '2026', status: 'ready' },
          { name: 'MLPS policy snapshot', period: '2026', status: 'draft' },
        ],
      }
      break
    case '/api/v1/admin/developer-portal':
      payload = {
        commands: [
          'anex login',
          'anex status',
          'anex token --print',
          'anex connect copilot',
          'anex connect zcode',
          'anex doctor',
        ],
        protocols: [
          { name: 'OpenAI Chat Completions', path: '/v1/chat/completions' },
          { name: 'OpenAI Responses', path: '/v1/responses' },
          { name: 'Anthropic Messages', path: '/v1/messages' },
        ],
        models: employeeModels,
        workload: { name: 'revenue-ops', owner: 'Finance operations', quota: '200k tokens/day', auth: 'mTLS' },
        calls: calls.filter((call) => call.actor.startsWith('workload:')),
      }
      break
    case '/api/v1/admin/settings':
      payload = settings
      break
    case '/api/v1/admin/config-releases/diagnostics':
      payload = { items: diagnostics, mode: 'normal', observability: false }
      break
    case '/api/v1/admin/config-releases':
      payload = {
        items: releases,
        runningMode: 'normal',
        diff: [
          { path: 'routing.aurora-4.1.weights', current: '58 / 42', target: '66 / 34' },
          { path: 'quotas.platform.tokens', current: '90k/min', target: '120k/min' },
        ],
      }
      break
    case '/api/v1/me':
      payload = employeeOverview
      break
    case '/api/v1/me/workspace':
      payload = employeeOverview.workspace
      break
    case '/api/v1/me/models':
      payload = { items: employeeModels, total: employeeModels.length }
      break
    case '/api/v1/me/routes':
      payload = { items: [...personalRoutes], total: personalRoutes.length }
      break
    case '/api/v1/me/suppliers':
      payload = { items: personalSuppliers.map((supplier) => ({
        id: supplier.id, name: supplier.name, kind: supplier.kind, protocol: supplier.protocol,
        credentialStatus: supplier.credentialStatus, health: supplier.health, models: supplier.models,
        status: supplier.status, dataPolicyAccepted: supplier.dataPolicyAccepted,
      })), total: personalSuppliers.length }
      break
    case '/api/v1/me/usage':
      payload = pageRows(usageRows(url.searchParams).filter((row) => row.type === 'model'), url.searchParams)
      break
    case '/api/v1/me/approval-events':
    case '/v1/approval-events': {
      const trace = url.searchParams.get('traceId')
      const status = url.searchParams.get('status')
      const rows = approvals.filter((event) => (!trace || event.traceId === trace) &&
        (!status || (event.result === 'pending' ? 'requested' : event.result) === status))
      payload = pageRows(rows, url.searchParams)
      break
    }
    case '/api/v1/me/quotas':
      payload = {
        quotas: [
          {
            id: 'eq-1',
            subjectType: 'employee',
            scope: 'Personal tokens',
            dimension: 'tokens' as const,
            used: 1420000,
            total: 2000000,
            period: 'December 2026',
            status: 'normal' as const,
            overagePolicy: 'reject' as const,
          },
          {
            id: 'eq-2',
            subjectType: 'employee',
            scope: 'Personal requests',
            dimension: 'requests' as const,
            used: 1840,
            total: 2500,
            period: 'December 2026',
            status: 'normal' as const,
            overagePolicy: 'reject' as const,
          },
        ],
        budget: {
          organization: 'Platform Engineering',
          used: 18260,
          total: 68000,
          currency: 'CNY',
          usage: 26.8,
          status: 'normal' as const,
          remaining: 49740,
        },
        period: {
          label: 'December 2026',
          refreshAt: '2027-01-01T00:00:00Z',
          billing: 'Real-time estimate calibrated against supplier usage',
        },
        costs: costRows
          .slice(0, 4)
          .map((_row, index) => ({
            id: `ec-${index}`,
            model: employeeModels[index].name,
            calls: 42 + index * 18,
            amount: 3.2 + index * 1.7,
            share: [42, 28, 19, 11][index],
          })),
      }
      break
    case '/api/v1/me/devices': {
      const own = devices.filter((device) => device.employeeId === 'u-1')
      payload = { items: own.map((row) => ({ ...row })), total: own.length }
      break
    }
    case '/api/v1/me/api-keys':
      payload = { items: apiKeys, page: 1, pageSize: 50, totalCount: apiKeys.length }
      break
    case '/api/v1/me/permissions':
      payload = {
        permissions: [
          'employee:access',
          'models:read',
          'personal-routes:write',
          'personal-suppliers:write',
          'usage:read-self',
          'devices:manage-self',
        ],
      }
      break
    default:
      payload = { items: [], total: 0 }
  }
  return payload as T
}

export async function mockRequest<T>(path: string, init: RequestInit = {}): Promise<T> {
  await new Promise((resolve) => window.setTimeout(resolve, 120))
  return getMockResponse<T>(path, init)
}

export const supplierDistribution: DistributionRow[] = overview.suppliers

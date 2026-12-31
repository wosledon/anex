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
// Modified for the mind-map routing hierarchy (2026-12-23).
// Modified to add scoped API key authentication (2026-12-23).
// Modified for organization and user CRUD (2026-12-23).
// Modified to include personal supplier model pricing in views (2026-12-25).
// Modified to retain stable personal route model and supplier references (2026-12-31).
// Modified to retain personal supplier connection settings for safe edits (2026-12-31).
// Modified to correlate migration impact with the employee who owns each session (2026-12-31).
// Modified to distinguish session rows from revocable devices (2026-12-31).
// Modified to separate call outcomes from latency and preserve currencies and route evidence (2026-12-31).
// Modified to expose source evidence in scoped approval audit views (2026-12-31).

import type { components } from '../api-schema'

export type Protocol = 'openai' | 'openai-responses' | 'anthropic'
export type Health = 'healthy' | 'degraded' | 'unhealthy'

export type SupplierView = {
  id: string
  name: string
  protocol: Protocol
  endpoint: string
  region: string
  credentialStatus: 'configured' | 'reference' | 'missing'
  health: Health
  requests: number
  latency: number
  errorRate: number
  models: number
}

export type ModelView = {
  id: string
  name: string
  code: string
  supplierId: string
  supplierName: string
  protocol: Protocol
  capabilities: string[]
  contextLength: number
  inputPrice: number
  outputPrice: number
  currency: string
  health: Health
  successRate: number
  latency: number
  status: 'active' | 'maintenance' | 'disabled'
}

export type EmployeeModelView = {
  id: string
  name: string
  code: string
  protocol?: Protocol | 'embeddings' | 'rerank'
  capabilities: string[]
  contextLength: number
  health: Health
  successRate: number
  latency: number
  status: 'active' | 'maintenance' | 'disabled'
  description: string
}

export type CallAnalyticsView = {
  requests: number
  successes: number
  failures: number
  successRate: number
  slow: number
  slowRate: number
  p50: number
  p95: number
  p99: number
  tokens: number
  cost: number
  currency: string
}

export type ModelUsageView = {
  id: string
  model: string
  calls: number
  callers: number
  successRate: number
  averageLatency: number
  cost: number
  currency: string
}

export type CallView = {
  id: string
  occurredAt: string
  protocol?: string
  actor: string
  organization: string
  organizationId?: string
  model: string
  supplier: string
  supplierId?: string
  status: 'success' | 'failed' | 'slow'
  tokens: number
  cost: number
  currency?: string
  latency: number
  traceId: string
  errorCode?: string
  retries: number
  failovers?: number
  firstTokenLatency?: number | null
  httpStatus?: number
  upstreamModel?: string
  route?: Partial<components['schemas']['RouteDecisionTrace']>
}

export type DagNodeKind = 'gateway' | 'model' | 'strategy' | 'supplier'
export type DagNode = {
  id: string
  kind: DagNodeKind
  label: string
  subtitle?: string
  status?: Health | 'active'
  metric?: string
  modelId?: string
  supplierId?: string
  strategy?: string
  priority?: number
  configuration?: Record<string, string>
  routeId?: string
  routeName?: string
  routeVersion?: number
  routePublished?: boolean
  modelSource?: 'configured' | 'custom'
}

export type RouteConditionView = {
  kind: 'organization' | 'requestTag' | 'modelVersion' | 'sessionAffinity'
  operator: string
  field: string
  value: string
  description?: string
}

export type DagEdge = {
  id: string
  source: string
  target: string
  weight?: number
  storedWeight?: number
  priority?: number
  condition?: string
  conditions?: RouteConditionView[]
  failover?: boolean
  failoverOrder?: number
}

export type RouteGraphView = {
  routeId?: string
  name?: string
  routes?: Array<{ id: string; name: string; status: string; version: number }>
  nodes: DagNode[]
  edges: DagEdge[]
  version: string
  published: boolean
  metrics: { models: number; strategies: number; healthyUpstreams: number; successRate: number; failovers: number }
  reliability: {
    retries: number
    connectionTimeout: number
    firstTokenTimeout: number
    circuitBreaker: number
    circuitBreakerMinimumSamples: number
    idleTimeout: number
    totalTimeout: number
    healthCheckInterval: number
    removeUnhealthyUpstreams: boolean
    maxConcurrentRequests: number
    queueCapacity: number
    degradation: string
    degradationOrder: string[]
  }
}

export type PersonalRouteView = {
  id: string
  name: string
  modelId: string
  model: string
  modelCode: string
  strategy: 'priority' | 'lowest-cost' | 'lowest-latency'
  primarySupplierId: string
  primarySupplier: string
  primaryModel: string
  primaryOfferId?: string
  backupSupplierId?: string
  backupSupplier: string
  backupModel: string
  backupOfferId?: string
  status: 'active' | 'stopped'
  reason?: string
}

export type PersonalSupplierModelPricing = {
  modelId: string
  inputPrice: number
  outputPrice: number
  cachedInputPrice: number | null
  currency: string
}

export type PersonalSupplierView = {
  id: string
  name: string
  kind: 'enterprise-default' | 'personal'
  protocol: Protocol
  endpoint?: string
  authenticationMethod?: components['schemas']['SupplierAuthenticationMethod']
  region?: string
  credentialStatus: 'configured' | 'not-configured'
  health: Health
  models: string[]
  modelPricing?: PersonalSupplierModelPricing[]
  status: 'active' | 'stopped'
  dataPolicyAccepted: boolean
}

export type OrganizationView = {
  id: string
  name: string
  parentId?: string
  code?: string
  managerEmployeeId?: string
  sortOrder: number
  members: number
  descendantMembers: number
  tokensToday: number
  costToday: number
  budgetUsage: number
  status: 'active' | 'disabled'
}

export type OrganizationDetailView = {
  todayTokens: number
  todayCost: number
  currency: string
  monthlyBudget: number
  budgetUsage: number
  availableModels: string[]
  resourceScopes: string[]
}

export type UserView = {
  id: string
  name: string
  email: string
  organizationId?: string
  organization: string
  roles: string[]
  roleIds: string[]
  role: string
  status: 'active' | 'disabled' | 'invited'
  lastLogin: string
}

export type RoleOptionView = {
  id: string
  name: string
  description?: string
}

export type DeviceView = {
  id: string
  deviceId: string
  employeeId?: string
  employee: string
  organization: string
  client: string
  device: string
  location: string
  scopes: string[]
  authenticationMethods?: string[]
  issuedAt?: string
  expiresAt: string
  lastActivity: string
  status: 'active' | 'expired' | 'revoked'
  current?: boolean
}

export type DeviceMetricsView = {
  renewals: number
  replays: number
  revoked: number
  failedLogins: number
  mfaCoverage: number | null
}

export type ApiKeyView = {
  id: string
  name: string
  keyPrefix: string
  scopes: string[]
  ownerEmployeeId: string
  workloadIdentityId?: string | null
  orgNodeId: string
  status: 'active' | 'disabled' | 'inactive' | 'deleted' | 'maintenance' | 'deprecated'
  createdAt: string
  expiresAt?: string | null
  lastUsedAt?: string | null
  revokedAt?: string | null
  revokedReason?: string | null
}

export type ResourceView = {
  id: string
  name: string
  kind: 'prompt' | 'skill' | 'tool' | 'mcp' | 'agent'
  version: string
  owner: string
  organization: string
  status: 'published' | 'draft' | 'disabled'
  callsToday: number
  successRate: number
  description: string
}

export type AssetView = {
  id: string
  name: string
  kind: 'prompt' | 'skill' | 'tool' | 'mcp' | 'agent'
  owner: string
  organization: string
  resourceId: string
  version: string
  scope: string
  callsToday: number
  status: 'active' | 'archived' | 'draft'
  score?: number
  reason?: string
}

export type CostRowView = {
  id: string
  organization: string
  model: string
  supplier: string
  amount: number
  currency: string
  tokens: number
  requests: number
  change: number
}

export type BudgetView = {
  id: string
  organization: string
  used: number
  total: number
  currency: string
  usage: number
  status: 'normal' | 'near-limit' | 'over-budget'
}

export type QuotaView = {
  id: string
  subjectType?: string
  scope: string
  dimension: 'requests' | 'tokens' | 'concurrency' | 'calls'
  used: number
  total: number
  period: string
  status: 'normal' | 'near-limit' | 'exceeded'
  overagePolicy: 'reject' | 'queue' | 'degrade' | 'read-only' | 'notify-and-allow'
}

export type SecurityEventView = {
  id: string
  type: string
  actor: string
  organization: string
  risk: 'low' | 'medium' | 'high' | 'critical'
  status: 'pending' | 'investigating' | 'resolved'
  occurredAt: string
  traceId: string
}

export type AlertView = {
  id: string
  category: 'runtime' | 'cost' | 'security' | 'model'
  rule: string
  object: string
  severity: 'info' | 'warning' | 'critical'
  status: 'firing' | 'acknowledged' | 'resolved'
  owner: string
  triggeredAt: string
}

export type AuditView = {
  id: string
  occurredAt: string
  actor: string
  event: string
  object: string
  result: 'success' | 'failed'
  traceId: string
  integrity: 'verified' | 'pending'
  type: 'management' | 'approval'
}

export type UsageView = {
  id: string
  occurredAt: string
  resource: string
  type: 'model' | 'tool' | 'mcp' | 'approval'
  status: 'success' | 'failed' | 'pending' | 'approved' | 'rejected' | 'expired' | 'cancelled' | 'revoked'
  tokens: number
  cost: number | null
  currency?: string
  latency: number
  traceId: string
  resourceId?: string
  version?: string
  error?: string
}

export type ActivityPageView = QueryPage<UsageView> & {
  todayCount: number
  successRate: number | null
  todayCost: number
  currency: string
}

export type ApprovalEventView = {
  id: string
  sourceApprovalId: string
  tool: string
  result: 'approved' | 'rejected' | 'expired' | 'revoked' | 'cancelled' | 'pending'
  approver: string
  requestedAt: string
  resolvedAt?: string
  traceId: string
  integrity: 'reported' | 'missing'
  employee?: string
} & Partial<Pick<components['schemas']['ApprovalEventSummary'], 'sourceSystem' | 'sourcePolicyId' | 'sourcePolicyVersion' | 'reason'>>

export type OverviewMetrics = {
  requests: number
  activeEmployees: number
  tokens: number
  cacheHitRate: number
  cost: number
  budgetUsage: number
  successRate: number
  p95Latency: number
  approvals: number
}

export type TrendPoint = { label: string; requests: number; p95: number; firstToken: number; cost?: number }

export type DistributionRow = { name: string; value: number; latency: number; health: Health }

export type OverviewView = {
  metrics: OverviewMetrics
  trend: TrendPoint[]
  suppliers: DistributionRow[]
  approvals: { approved: number; rejected: number; timedOut: number; revoked: number; sources: DistributionRow[] }
  organizations: { name: string; activeEmployees: number }[]
  serviceHealth: { name: string; status: Health; checkedAt: string }[]
  alerts?: Pick<AlertView, 'id' | 'rule' | 'object' | 'severity' | 'status' | 'triggeredAt'>[]
}

export type EmployeeOverviewView = {
  name: string
  organization: string
  session: { client: string; device: string; status: string }
  workspace: {
    name: string
    projectCode: string
    lastSeen: string
    status: 'healthy' | 'missing' | 'stale'
    reportedPath: boolean
  }
  metrics: { tokensToday: number; costToday: number; budgetRemaining: number; availableModels: number }
  recent: { resource: string; type: string; occurredAt: string; traceId: string }[]
  favoriteModels: { code: string; name: string }[]
}

export type IdentityProviderView = {
  id: string
  displayName: string
  kind: string
  clientId: string
  secretConfigured: boolean
  authority: string | null
  scopes: string | null
  enabled: boolean
  sortOrder: number
  tenantRestriction: string | null
  subjectClaim: string | null
  emailClaim: string | null
  displayNameClaim: string | null
  createdAt: string
  updatedAt: string
}

export type SettingsView = {
  environment: string
  operatingMode: string
  internalBaseUrl: string
  logLevel: string
  debugMode: boolean
  syncSource: string
  syncFrequency: string
  syncAuth: string
  promptRetention: 'none' | 'security-events'
  securityRetentionDays: number
  auditRetentionDays: number
  accessTokenMinutes: number
  refreshTokenHours: number
  vaultEnabled: boolean
  credentialReferencePrefix: string
  notificationChannels: string[]
  defaultRecipientEmployeeIds: string[]
  observabilityEnabled: boolean
  otlpEndpoint: string | null
}

export type ConfigReleaseView = {
  id: string
  version: string
  status: 'published' | 'draft' | 'canary' | 'rolled-back'
  author: string
  publishedAt: string
  changes: number
  scope: string
}

export type DiagnosticView = {
  service: string
  status: Health
  latency: number
  detail: string
  checkedAt: string
}

export type QueryPage<T> = { items: T[]; total?: number; hasNext?: boolean }

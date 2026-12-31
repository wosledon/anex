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
// Modified for organization and user CRUD (2026-12-23).
// Modified to map personal supplier model pricing and cached input prices (2026-12-25).
// Modified to map admin-managed identity providers (2026-12-25).
// Modified to separate personal route labels, catalog IDs, and supplier offers (2026-12-31).
// Modified to load complete personal supplier configurations only on demand (2026-12-31).
// Modified to allow legacy offer repair and check all pages of route dependencies (2026-12-31).
// Modified to load complete organization and user directories independently of sync history (2026-12-31).
// Modified to page sessions by login ID and avoid claiming unreported MFA coverage (2026-12-31).
// Modified to preserve call outcomes, currency and route evidence independently of latency (2026-12-31).
// Modified to map generated approval responses and source evidence for scoped audits (2026-12-31).

import type { components } from '../api-schema'
import { getLocale, translate } from '../i18n'
import type {
  ActivityPageView,
  AlertView,
  ApprovalEventView,
  AssetView,
  AuditView,
  BudgetView,
  CallAnalyticsView,
  CallView,
  ConfigReleaseView,
  CostRowView,
  DeviceMetricsView,
  DeviceView,
  DiagnosticView,
  EmployeeModelView,
  EmployeeOverviewView,
  IdentityProviderView,
  ModelUsageView,
  ModelView,
  OrganizationDetailView,
  OrganizationView,
  OverviewView,
  PersonalRouteView,
  PersonalSupplierView,
  QuotaView,
  ResourceView,
  RouteConditionView,
  RouteGraphView,
  SecurityEventView,
  SettingsView,
  SupplierView,
  TrendPoint,
  UsageView,
  UserView,
} from './view-models'

const l = (source: string) => translate(source, getLocale())

type Schema = components['schemas']
type Json = Record<string, unknown>
type RawRequest = <T>(path: string, init?: RequestInit) => Promise<T>
type Page<T> = { items: T[]; totalCount?: number }

/**
 * Controllers currently expose anonymous responses through ActionResult, so the
 * generated schema only contains request DTOs. Shared fields below are derived
 * from those schemas; response-only fields remain structural until the backend
 * adds ProducesResponseType metadata.
 */
type SupplierWire = Omit<Pick<Schema['CreateSupplierRequest'], 'name' | 'region'>, never> & {
  id: string
  protocol: string
  status: string
  credentialCount: number
  modelCount: number
  lastHealthCheckAt?: string | null
  healthy?: boolean | null
}
type ModelWire = Omit<
  Pick<
    Schema['CreateModelRequest'],
    'logicalName' | 'upstreamModelId' | 'supplierId' | 'version' | 'aliases' | 'capabilities'
  >,
  never
> & {
  id: string
  protocol: string
  status: string
  successRate?: number | null
  averageLatencyMilliseconds?: number | null
}
type ModelDetailWire = {
  model: ModelWire
  prices: Schema['ModelPrice'][]
}
type CallWire = components['schemas']['CallDetail']
type OrganizationWire = Pick<Schema['CreateOrganizationNodeRequest'], 'parentId' | 'name'> & {
  id: string
  code?: string | null
  managerEmployeeId?: string | null
  sortOrder?: number | null
  status: string
  memberCount: number
  descendantMemberCount: number
}
type UserWire = Omit<Pick<Schema['CreateUserRequest'], 'displayName' | 'email' | 'orgNodeId'>, never> & {
  id: string
  roles: string[]
  roleIds?: string[] | null
  status: string
  lastLoginAt?: string | null
}
type DeviceWire = Schema['DeviceSessionResponse']
type ResourceWire = Omit<
  Pick<Schema['CreateResourceRequest'], 'name' | 'version' | 'ownerEmployeeId' | 'orgNodeId' | 'description'>,
  never
> & {
  id: string
  type: string
  status: string
  todayInvocationCount: number
  successRate?: number | null
}
type AssetWire = Omit<
  Pick<Schema['CreateAssetRequest'], 'name' | 'resourceId' | 'resourceVersion' | 'ownerEmployeeId' | 'orgNodeId'>,
  never
> & {
  id: string
  type: string
  sharingScope: string
  status: string
  todayInvocationCount: number
}
type RouteWire = {
  id: string
  name: string
  version: number
  status: string
  nodes: Schema['RouteNode'][]
  edges: Schema['RouteEdge'][]
  reliability: Schema['ReliabilityPolicy']
}
type PersonalRouteWire = Schema['PersonalRouteSummary']
type PersonalRouteDetailWire = Schema['PersonalRouteDetail']
type PersonalSupplierWire = Schema['PersonalSupplierSummary']
type PersonalSupplierDetailWire = Schema['PersonalSupplierDetail']
type QuotaWire = Omit<Pick<Schema['CreateQuotaRequest'], 'name' | 'subjectType' | 'subjectId'>, never> & {
  id: string
  dimension: string
  limit: number
  period: string
  overQuotaPolicy: string
  status: string
}
type QuotaUsageWire = {
  quotaId: string
  subjectType: string
  dimension: string
  limit: number
  used: number
  usagePercent: number
  periodStart: string
  periodEnd: string
  status: string
}
type BudgetWire = {
  id: string
  orgNodeId: string
  totalBudget: Schema['Money']
  usedAmount: Schema['Money']
  remainingAmount: Schema['Money']
  usagePercent: number
  status: string
}
type SecurityEventWire = {
  id: string
  eventType: string
  employeeId?: string | null
  workloadIdentityId?: string | null
  orgNodeId?: string | null
  riskLevel: string
  status: string
  occurredAt: string
  traceId: string
}
type AlertWire = {
  id: string
  ruleName: string
  category: string
  severity: string
  status: string
  objectType: string
  objectId: string
  assigneeEmployeeId?: string | null
  triggeredAt: string
}
type AuditWire = {
  id: string
  eventType: string
  occurredAt: string
  actorEmployeeId?: string | null
  actorWorkloadIdentityId?: string | null
  actorDisplayName?: string | null
  resourceType: string
  resourceId: string
  result: string
  traceId: string
  signatureOrHash: string
  category: string
  sourceSystem?: string | null
}
type ConfigReleaseWire = {
  id: string
  configVersionId: string
  status: string
  createdBy: string
  createdAt: string
  rollbackTargetVersion?: string | null
}
type WorkspaceWire = Schema['WorkspaceContext']

const references = {
  suppliers: new Map<string, string>(),
  supplierHealth: new Map<string, boolean | null>(),
  models: new Map<string, string>(),
  modelCodes: new Map<string, string>(),
  organizations: new Map<string, string>(),
  users: new Map<string, string>(),
  loaded: false as boolean,
}
let referencePromise: Promise<void> | null = null

function record(value: unknown): Json {
  return value && typeof value === 'object' && !Array.isArray(value) ? (value as Json) : {}
}
function text(value: unknown, fallback = '') {
  return typeof value === 'string' ? value : typeof value === 'number' ? String(value) : fallback
}
function numeric(value: unknown, fallback = 0) {
  const converted = typeof value === 'number' ? value : Number(value)
  return Number.isFinite(converted) ? converted : fallback
}
function boolean(value: unknown, fallback = false) {
  return typeof value === 'boolean' ? value : fallback
}
function list<T>(value: unknown): T[] {
  return Array.isArray(value) ? (value as T[]) : []
}
function items<T>(payload: unknown): T[] {
  return list<T>(record(payload).items)
}
function percentValue(value: unknown, fallback = 0) {
  const converted = numeric(value, fallback)
  return converted <= 1 ? converted * 100 : converted
}
function protocol(value: string): SupplierView['protocol'] {
  if (value.toLowerCase().includes('anthropic')) return 'anthropic'
  if (value.toLowerCase().includes('responses')) return 'openai-responses'
  return 'openai'
}
function entityStatus(value: string): 'active' | 'disabled' {
  return value.toLowerCase() === 'active' || value.toLowerCase() === 'enabled' ? 'active' : 'disabled'
}
function health(value: unknown): SupplierView['health'] {
  if (value === true) return 'healthy'
  if (value === false) return 'unhealthy'
  return 'degraded'
}
function resourceKind(value: string): ResourceView['kind'] {
  const normalized = value.toLowerCase()
  if (normalized.includes('skill')) return 'skill'
  if (normalized.includes('tool')) return 'tool'
  if (normalized.includes('mcp')) return 'mcp'
  if (normalized.includes('agent')) return 'agent'
  return 'prompt'
}
function quotaDimension(value: string): QuotaView['dimension'] {
  if (value.toLowerCase().includes('concurrent')) return 'concurrency'
  if (value.toLowerCase().includes('request')) return 'requests'
  if (value.toLowerCase().includes('token')) return 'tokens'
  return 'calls'
}
function overagePolicy(value: string): QuotaView['overagePolicy'] {
  const normalized = value.toLowerCase()
  if (normalized.includes('notify')) return 'notify-and-allow'
  if (normalized.includes('queue')) return 'queue'
  if (normalized.includes('degrade')) return 'degrade'
  if (normalized.includes('read')) return 'read-only'
  return 'reject'
}
function money(value: unknown) {
  return numeric(record(value).amount)
}
function name(map: Map<string, string>, id: string) {
  return map.get(id) ?? id
}

function capabilities(value: Schema['ModelCapabilities']) {
  const result: string[] = []
  if (value.text) result.push('text')
  if (value.multimodal || value.imageInput) result.push('vision')
  if (value.toolCalling) result.push('tools')
  if (value.structuredOutput) result.push('structured-output')
  if (value.embeddings) result.push('embedding')
  if (value.rerank) result.push('rerank')
  if (value.audioInput || value.audioOutput) result.push('audio')
  return result
}

function mapSupplier(value: SupplierWire): SupplierView {
  references.suppliers.set(value.id, value.name)
  references.supplierHealth.set(value.id, value.healthy)
  return {
    id: value.id,
    name: value.name,
    protocol: protocol(value.protocol),
    endpoint: l('Configured in supplier detail'),
    region: value.region ?? l('Not specified'),
    credentialStatus: value.credentialCount > 0 ? 'configured' : 'missing',
    health: health(value.healthy),
    requests: 0,
    latency: 0,
    errorRate: 0,
    models: value.modelCount,
  }
}

function mapModel(value: ModelWire, detail?: ModelDetailWire | null): ModelView {
  references.models.set(value.id, value.logicalName)
  if (value.upstreamModelId) references.modelCodes.set(value.id, value.upstreamModelId)
  const price = detail?.prices[0]
  return {
    id: value.id,
    name: value.logicalName,
    code: value.upstreamModelId,
    supplierId: value.supplierId,
    supplierName: name(references.suppliers, value.supplierId),
    protocol: protocol(value.protocol),
    capabilities: capabilities(value.capabilities),
    contextLength: numeric(value.capabilities.contextWindow),
    inputPrice: numeric(price?.inputPerMillionTokens),
    outputPrice: numeric(price?.outputPerMillionTokens),
    currency: text(price?.currency, 'CNY'),
    health: health(references.supplierHealth.get(value.supplierId)),
    successRate: percentValue(value.successRate, 100),
    latency: numeric(value.averageLatencyMilliseconds),
    status:
      value.status.toLowerCase() === 'active'
        ? 'active'
        : value.status.toLowerCase() === 'maintenance'
          ? 'maintenance'
          : 'disabled',
  }
}

function mapEmployeeModel(value: Schema['EmployeeModelSummary']): EmployeeModelView {
  references.models.set(value.id, value.logicalName)
  const name = value.displayName?.trim() || value.logicalName
  const nativeProtocols = {
    openAiChatCompletions: 'openai',
    openAiResponses: 'openai-responses',
    anthropicMessages: 'anthropic',
    embeddings: 'embeddings',
    rerank: 'rerank',
  } as const
  const protocol = value.protocol ? nativeProtocols[value.protocol] : undefined
  return {
    id: value.id,
    name,
    code: value.logicalName,
    protocol,
    capabilities: capabilities(value.capabilities),
    contextLength: numeric(value.capabilities.contextWindow),
    health: 'healthy',
    successRate: percentValue(value.successRate, 100),
    latency: numeric(value.averageLatencyMilliseconds),
    status:
      value.status.toLowerCase() === 'active'
        ? 'active'
        : value.status.toLowerCase() === 'maintenance'
          ? 'maintenance'
          : 'disabled',
    description: value.description && value.description !== name && value.description !== value.logicalName
      ? value.description
      : '',
  }
}

function mapAnalytics(value: Schema['CallAnalyticsSummary']): CallAnalyticsView {
  return {
    requests: numeric(value.requestCount),
    successes: numeric(value.successCount),
    failures: numeric(value.failureCount),
    successRate: percentValue(value.successRate),
    slow: numeric(value.slowRequestCount),
    slowRate: percentValue(value.slowRequestRate),
    p50: numeric(value.p50DurationMilliseconds),
    p95: numeric(value.p95DurationMilliseconds),
    p99: numeric(value.p99DurationMilliseconds),
    tokens: numeric(value.inputTokens) + numeric(value.outputTokens),
    cost: money(value.estimatedCost),
    currency: value.estimatedCost.currency,
  }
}

function mapModelUsage(value: Schema['ModelUsageSummary']): ModelUsageView {
  return {
    id: value.modelId,
    model: value.logicalName,
    calls: numeric(value.callCount),
    callers: numeric(value.activeCallerCount),
    successRate: percentValue(value.successRate),
    averageLatency: numeric(value.averageLatencyMilliseconds),
    cost: money(value.cost),
    currency: value.cost.currency,
  }
}

function mapCall(value: CallWire): CallView {
  const latency = numeric(value.durationMilliseconds)
  const succeeded = value.status.toLowerCase() === 'succeeded'
  return {
    id: value.id,
    occurredAt: value.occurredAt,
    protocol: value.protocol,
    httpStatus: numeric(value.httpStatus) || undefined,
    upstreamModel: value.upstreamModelId,
    actor: value.employeeId
      ? value.employeeName || name(references.users, value.employeeId)
      : value.workloadIdentityId
        ? `workload:${value.workloadIdentityId}`
        : l('Unknown caller'),
    organization: value.organizationName || name(references.organizations, value.orgNodeId),
    organizationId: value.orgNodeId,
    model: value.logicalModel,
    supplier: value.supplierName || (value.supplierId ? name(references.suppliers, value.supplierId) : l('Not reported')),
    supplierId: value.supplierId || undefined,
    status: succeeded ? (latency >= 10_000 ? 'slow' : 'success') : 'failed',
    tokens: numeric(value.usage?.totalTokens),
    cost: money(value.cost),
    currency: value.cost.currency,
    latency,
    traceId: value.traceId,
    errorCode: value.error?.code,
    retries: numeric(value.retryCount),
    failovers: numeric(value.failoverCount),
    firstTokenLatency: value.timeToFirstTokenMilliseconds == null ? null : numeric(value.timeToFirstTokenMilliseconds),
    route: value.routeDecision ?? undefined,
  }
}

function mapOrganization(value: OrganizationWire): OrganizationView {
  references.organizations.set(value.id, value.name)
  return {
    id: value.id,
    name: value.name,
    parentId: value.parentId ?? undefined,
    code: value.code ?? undefined,
    managerEmployeeId: value.managerEmployeeId ?? undefined,
    sortOrder: numeric(value.sortOrder),
    members: numeric(value.memberCount),
    descendantMembers: numeric(value.descendantMemberCount),
    tokensToday: 0,
    costToday: 0,
    budgetUsage: 0,
    status: entityStatus(value.status),
  }
}

function mapUser(value: UserWire): UserView {
  references.users.set(value.id, value.displayName)
  const roles = value.roles.filter(Boolean)
  const roleIds = (value.roleIds ?? []).filter(Boolean)
  return {
    id: value.id,
    name: value.displayName,
    email: value.email ?? '',
    organizationId: value.orgNodeId,
    organization: references.organizations.get(value.orgNodeId) ?? value.orgNodeId,
    roles,
    roleIds,
    role: roles.join(', ') || l('Employee'),
    status:
      value.status.toLowerCase() === 'active'
        ? 'active'
        : value.status.toLowerCase() === 'pending'
          ? 'invited'
          : 'disabled',
    lastLogin: value.lastLoginAt ?? '—',
  }
}

function deviceName(device: DeviceWire['device']) {
  const label = device.name?.trim()
  if (label && !/^[a-f\d]{8}-(?:[a-f\d]{4}-){3}[a-f\d]{12}$/i.test(label)) {
    return device.operatingSystem ? `${label} · ${device.operatingSystem}` : label
  }
  return ''
}

function mapDevice(value: DeviceWire): DeviceView {
  const status = value.session.status.toLowerCase()
  const deviceRevoked = ['revoked', 'blocked'].includes(value.device.status.toLowerCase())
  return {
    id: value.session.id,
    deviceId: value.device.id,
    employeeId: value.device.employeeId,
    employee: name(references.users, value.device.employeeId),
    organization: name(references.organizations, value.session.orgNodeId),
    client: value.session.clientType ?? value.device.clientType,
    device: deviceName(value.device),
    location: '',
    scopes: value.session.scope.split(' ').filter(Boolean),
    authenticationMethods: value.session.authenticationMethods ?? [],
    issuedAt: value.session.issuedAt,
    expiresAt: value.session.expiresAt,
    lastActivity: value.session.lastActivityAt,
    status: status === 'expired' && !deviceRevoked ? 'expired' : status === 'active' && !deviceRevoked ? 'active' : 'revoked',
    current: value.session.isCurrent,
  }
}

function mapDeviceMetrics(value: Schema['DeviceSecurityMetrics']): DeviceMetricsView {
  const coverage = numeric(value.mfaCoverage, Number.NaN)
  return {
    renewals: numeric(value.automaticRefreshCount),
    replays: numeric(value.replayDetectionCount),
    revoked: numeric(value.forcedRevocationCount),
    failedLogins: numeric(value.failedLoginCount),
    mfaCoverage: coverage >= 0 && coverage <= 1 ? coverage : null,
  }
}

function mapResource(value: ResourceWire): ResourceView {
  return {
    id: value.id,
    name: value.name,
    kind: resourceKind(value.type),
    version: value.version,
    owner: value.ownerEmployeeId ? name(references.users, value.ownerEmployeeId) : l('Unassigned'),
    organization: name(references.organizations, value.orgNodeId),
    status:
      value.status.toLowerCase() === 'published'
        ? 'published'
        : value.status.toLowerCase() === 'draft'
          ? 'draft'
          : 'disabled',
    callsToday: numeric(value.todayInvocationCount),
    successRate: percentValue(value.successRate, 100),
    description: value.description ?? '',
  }
}

function mapAsset(value: AssetWire): AssetView {
  return {
    id: value.id,
    name: value.name,
    kind: resourceKind(value.type),
    owner: value.ownerEmployeeId ? name(references.users, value.ownerEmployeeId) : l('Unassigned'),
    organization: name(references.organizations, value.orgNodeId),
    resourceId: value.resourceId,
    version: value.resourceVersion,
    scope: value.sharingScope,
    callsToday: numeric(value.todayInvocationCount),
    status:
      value.status.toLowerCase() === 'active' || value.status.toLowerCase() === 'enabled'
        ? 'active'
        : value.status.toLowerCase() === 'archived'
          ? 'archived'
          : 'draft',
  }
}

function routeConditionKind(value: string): RouteConditionView['kind'] {
  const normalized = value.toLowerCase()
  if (normalized === 'requesttag') return 'requestTag'
  if (normalized === 'modelversion') return 'modelVersion'
  if (normalized === 'sessionaffinity') return 'sessionAffinity'
  return 'organization'
}

function routeStrategy(value?: string | null) {
  const normalized = String(value ?? '').toLowerCase().replaceAll(/[^a-z]/g, '')
  if (normalized === 'lowestcost') return 'lowest-cost'
  if (normalized === 'lowestlatency') return 'lowest-latency'
  if (normalized === 'weighted') return 'weighted'
  if (normalized === 'affinity') return 'affinity'
  return 'priority'
}

function mapRouteGraph(payload: unknown, calls: CallWire[], _selectedRouteId?: string | null): RouteGraphView {
  const allRoutes = items<RouteWire>(payload)
  const latestByName = new Map<string, RouteWire>()
  for (const route of allRoutes) {
    const key = route.name || route.id
    const existing = latestByName.get(key)
    if (!existing || numeric(route.version) > numeric(existing.version)) latestByName.set(key, route)
  }
  const routes = [...latestByName.values()].sort((left, right) => left.name.localeCompare(right.name))
  const routeModels = routes
    .map((route) => ({ route, entry: route.nodes.find((node) => String(node.kind) === 'modelEntry') }))
    .filter((item): item is { route: RouteWire; entry: Schema['RouteNode'] } => Boolean(item.entry))
  const modelLabels = new Set(routeModels.map((item) => item.entry.name))
  const routeCalls = calls.filter((call) => modelLabels.has(call.logicalModel))
  const routeMeta = (route: RouteWire) => ({
    routeId: route.id,
    routeName: route.name,
    routeVersion: numeric(route.version),
    routePublished: route.status.toLowerCase() === 'published',
  })
  const nodes: RouteGraphView['nodes'] = [
    {
      id: 'gateway',
      kind: 'gateway',
      label: 'Anex Gateway',
      subtitle: l('Live enterprise routes'),
      status: 'healthy',
      metric: l('{count} calls').replace('{count}', String(routeCalls.length)),
    },
  ]
  const edges: RouteGraphView['edges'] = []
  const seenModels = new Set<string>()
  for (const { route, entry } of routeModels) {
    const modelKey = (entry.name ?? '').trim().toLowerCase()
    if (seenModels.has(modelKey)) continue
    seenModels.add(modelKey)
    const entryConfiguration = record(entry.configuration)
    const modelId = text(entry.modelId, text(entryConfiguration.modelId, '')) || undefined
    const modelCalls = calls.filter((call) => call.logicalModel === entry.name)
    nodes.push({
      id: entry.id,
      kind: 'model',
      label: entry.name,
      subtitle: l('Public model'),
      status: 'healthy',
      metric: l('{count} calls').replace('{count}', String(modelCalls.length)),
      modelId,
      configuration: entry.configuration ?? undefined,
      ...routeMeta(route),
    })
    edges.push({ id: `gateway-${route.id}`, source: 'gateway', target: entry.id })
    const routeNodeIds = new Set(route.nodes.map((node) => node.id))
    for (const node of route.nodes) {
      if (node.id === entry.id) continue
      const kind = String(node.kind) === 'strategy' ? 'strategy' : 'supplier'
      const configuration = record(node.configuration)
      const supplierId = text(configuration.supplierId, node.supplierId ?? '') || undefined
      const targetModelId = text(configuration.modelId, node.modelId ?? '') || undefined
      if (kind === 'strategy') {
        nodes.push({
          id: node.id,
          kind,
          label: node.name,
          subtitle: routeStrategy(node.strategy),
          status: 'active',
          strategy: node.strategy == null ? undefined : routeStrategy(node.strategy),
          priority: node.priority == null ? undefined : numeric(node.priority),
          configuration: node.configuration ?? undefined,
          ...routeMeta(route),
        })
      } else {
        const supplierName =
          references.suppliers.get(supplierId ?? '') ||
          (node.name.includes(' · ') ? node.name.split(' · ')[0] : node.name)
        const savedTarget = node.name.includes(' · ') ? node.name.split(' · ').slice(1).join(' · ') : ''
        const modelFromReferences =
          references.modelCodes.get(targetModelId ?? '') || references.models.get(targetModelId ?? '')
        const modelCode =
          modelFromReferences || (targetModelId && targetModelId === modelId ? entry.name : '') || savedTarget
        const supplierHealth = health(references.supplierHealth.get(supplierId ?? ''))
        nodes.push({
          id: node.id,
          kind,
          label: modelCode ? `${supplierName} · ${modelCode}` : supplierName,
          subtitle: modelCode || l('Supplier + model'),
          status: supplierHealth,
          metric: supplierHealth,
          supplierId,
          modelId: targetModelId,
          configuration: node.configuration ?? undefined,
          ...routeMeta(route),
        })
      }
    }
    for (const edge of route.edges) {
      if (!routeNodeIds.has(edge.fromNodeId) || !routeNodeIds.has(edge.toNodeId)) continue
      const rawWeight = edge.weight == null ? undefined : numeric(edge.weight)
      const sourceNode = route.nodes.find((node) => node.id === edge.fromNodeId)
      const weighted = routeStrategy(sourceNode?.strategy) === 'weighted'
      const branchWeight = route.edges
        .filter((candidate) => candidate.fromNodeId === edge.fromNodeId)
        .reduce((sum, candidate) => sum + numeric(candidate.weight), 0)
      edges.push({
        id: edge.id,
        source: edge.fromNodeId,
        target: edge.toNodeId,
        weight:
          rawWeight == null || !weighted
            ? undefined
            : branchWeight > 0
              ? Number(((rawWeight / branchWeight) * 100).toFixed(1))
              : rawWeight,
        storedWeight: rawWeight == null ? undefined : rawWeight,
        priority: edge.priority == null ? undefined : numeric(edge.priority),
        failover: numeric(edge.failoverOrder) > 0,
        failoverOrder: edge.failoverOrder == null ? undefined : numeric(edge.failoverOrder),
        condition: edge.conditions?.[0]?.description ?? undefined,
        conditions: edge.conditions?.map((condition) => ({
          kind: routeConditionKind(String(condition.kind)),
          operator: condition.operator,
          field: condition.field,
          value: condition.value,
          description: condition.description ?? undefined,
        })),
      })
    }
    const hasEdge = (source: string, target: string) =>
      edges.some((edge) => edge.source === source && edge.target === target)
    const strategies = route.nodes.filter((node) => String(node.kind) === 'strategy')
    for (const strategy of strategies) {
      if (!hasEdge(entry.id, strategy.id)) {
        edges.push({ id: `fallback-${entry.id}-${strategy.id}`, source: entry.id, target: strategy.id })
      }
    }
    const suppliers = route.nodes.filter((node) => String(node.kind) === 'supplier')
    for (const supplier of suppliers) {
      const attached = strategies.some((strategy) => hasEdge(strategy.id, supplier.id))
      if (!attached && strategies[0]) {
        edges.push({
          id: `fallback-${strategies[0].id}-${supplier.id}`,
          source: strategies[0].id,
          target: supplier.id,
          priority: 1,
          failover: true,
          failoverOrder: 1,
        })
      }
    }
  }
  const reliability = routes[0]?.reliability
  const failed = routeCalls.filter((call) => call.status.toLowerCase() !== 'succeeded').length
  const latestVersion = Math.max(0, ...routes.map((route) => numeric(route.version)))
  return {
    routeId: routes[0]?.id,
    name: l('Enterprise route graph'),
    routes: routes.map((item) => ({
      id: item.id,
      name: item.name,
      status: item.status,
      version: numeric(item.version),
    })),
    nodes,
    edges,
    version: `v${latestVersion}`,
    published: routes.length > 0 && routes.every((route) => route.status.toLowerCase() === 'published'),
    metrics: {
      models: nodes.filter((node) => node.kind === 'model').length,
      strategies: nodes.filter((node) => node.kind === 'strategy').length,
      healthyUpstreams: nodes.filter((node) => node.kind === 'supplier' && node.status === 'healthy').length,
      successRate: routeCalls.length ? Number((100 - (failed / routeCalls.length) * 100).toFixed(1)) : 100,
      failovers: routeCalls.reduce((sum, call) => sum + numeric(call.failoverCount), 0),
    },
    reliability: {
      retries: numeric(reliability?.maxRetries),
      connectionTimeout: numeric(reliability?.connectTimeoutMilliseconds) / 1000,
      firstTokenTimeout: numeric(reliability?.firstTokenTimeoutMilliseconds) / 1000,
      circuitBreaker: numeric(reliability?.circuitBreakerErrorRate) * 100,
      circuitBreakerMinimumSamples: numeric(reliability?.circuitBreakerMinimumSamples, 20),
      idleTimeout: numeric(reliability?.idleTimeoutMilliseconds) / 1000,
      totalTimeout: numeric(reliability?.totalTimeoutMilliseconds) / 1000,
      healthCheckInterval: numeric(reliability?.healthCheckIntervalSeconds),
      removeUnhealthyUpstreams: boolean(reliability?.removeUnhealthyUpstreams, true),
      maxConcurrentRequests: numeric(reliability?.maxConcurrentRequests, 100),
      queueCapacity: numeric(reliability?.queueCapacity, 100),
      degradation: list<string>(reliability?.degradationOrder).join(' → ') || 'explicit error',
      degradationOrder: list<string>(reliability?.degradationOrder).length
        ? list<string>(reliability?.degradationOrder)
        : ['explicit error'],
    },
  }
}

async function ensureReferences(request: RawRequest) {
  if (references.loaded) return
  if (!referencePromise) {
    referencePromise = Promise.all([
      catalogItems<SupplierWire>('/api/v1/admin/suppliers', request),
      request<Page<ModelWire>>('/api/v1/admin/models?page=1&pageSize=500'),
      catalogItems<OrganizationWire>('/api/v1/admin/organizations', request),
      catalogItems<UserWire>('/api/v1/admin/users', request),
    ])
      .then(([suppliers, models, organizations, users]) => {
        suppliers.rows.forEach((value) => {
          references.suppliers.set(value.id, value.name)
          references.supplierHealth.set(value.id, value.healthy)
        })
        items<ModelWire>(models).forEach((value) => {
          references.models.set(value.id, value.logicalName)
          references.models.set(value.id.toLowerCase(), value.logicalName)
          if (value.upstreamModelId) {
            references.modelCodes.set(value.id, value.upstreamModelId)
            references.modelCodes.set(value.id.toLowerCase(), value.upstreamModelId)
          }
        })
        organizations.rows.forEach((value) => {
          references.organizations.set(value.id, value.name)
          references.organizations.set(value.id.toLowerCase(), value.name)
        })
        users.rows.forEach((value) => references.users.set(value.id, value.displayName))
        references.loaded = true
      })
      .catch(() => undefined)
      .finally(() => { referencePromise = null })
  }
  await referencePromise
}

function trendFromCalls(calls: CallWire[], from: Date, to: Date, range: string | null): TrendPoint[] {
  const hourly = range === 'today'
  const start = new Date(from)
  if (hourly) start.setMinutes(0, 0, 0)
  else start.setHours(0, 0, 0, 0)
  const keyFor = (date: Date) => hourly
    ? `${date.getFullYear()}-${date.getMonth()}-${date.getDate()}-${date.getHours()}`
    : date.toDateString()
  const labelFor = (date: Date) => hourly
    ? `${String(date.getHours()).padStart(2, '0')}:00`
    : date.toLocaleDateString('en-GB', { month: 'short', day: '2-digit' })
  const buckets = new Map<string, { label: string; requests: number; durations: number[]; firstTokenTotal: number; firstTokenCount: number; cost: number }>()
  const cursor = new Date(start)
  const bucketLimit = hourly ? 31 : range === '30d' ? 30 : 7
  while (cursor <= to && buckets.size < bucketLimit) {
    buckets.set(keyFor(cursor), { label: labelFor(cursor), requests: 0, durations: [], firstTokenTotal: 0, firstTokenCount: 0, cost: 0 })
    if (hourly) cursor.setHours(cursor.getHours() + 1)
    else cursor.setDate(cursor.getDate() + 1)
  }
  for (const call of calls) {
    const occurredAt = new Date(call.occurredAt)
    if (Number.isNaN(occurredAt.getTime())) continue
    const bucket = buckets.get(keyFor(occurredAt))
    if (!bucket) continue
    bucket.requests += 1
    bucket.durations.push(numeric(call.durationMilliseconds))
    const firstToken = numeric(record(call).timeToFirstTokenMilliseconds, Number.NaN)
    if (Number.isFinite(firstToken)) {
      bucket.firstTokenTotal += firstToken
      bucket.firstTokenCount += 1
    }
    bucket.cost += money(call.cost)
  }
  return [...buckets.values()].map((bucket) => {
    const durations = bucket.durations.sort((left, right) => left - right)
    const p95 = durations.length ? durations[Math.max(0, Math.ceil(durations.length * 0.95) - 1)] : 0
    return {
      label: bucket.label,
      requests: bucket.requests,
      p95: Math.round(p95),
      firstToken: bucket.firstTokenCount ? Math.round(bucket.firstTokenTotal / bucket.firstTokenCount) : 0,
      cost: Number(bucket.cost.toFixed(2)),
    }
  })
}

async function adaptOverview(payload: unknown, request: RawRequest, path: string): Promise<OverviewView> {
  await ensureReferences(request)
  const url = new URL(path, 'https://anex.internal')
  const range = url.searchParams.get('range')
  const requestedTo = url.searchParams.get('to')
  const parsedTo = requestedTo ? new Date(requestedTo) : new Date()
  const to = Number.isNaN(parsedTo.getTime()) ? new Date() : parsedTo
  const from = new Date(to)
  if (url.searchParams.has('from')) from.setTime(Date.parse(url.searchParams.get('from') ?? ''))
  else if (range === 'today') from.setHours(0, 0, 0, 0)
  else {
    from.setDate(to.getDate() - (range === '30d' ? 29 : 6))
    from.setHours(0, 0, 0, 0)
  }
  const windowQuery = url.searchParams.has('from')
    ? `from=${encodeURIComponent(from.toISOString())}&to=${encodeURIComponent(to.toISOString())}`
    : ''
  const [callsPage, budgetPage, auditPage] = await Promise.all([
    request<Page<CallWire>>(`/api/v1/admin/calls${windowQuery ? `?${windowQuery}&pageSize=500` : ''}`),
    request<Page<BudgetWire>>('/api/v1/admin/costs/budgets'),
    request<Page<AuditWire>>('/api/v1/admin/audit-logs'),
  ])
  const root = record(payload)
  const analytics = record(root.analytics)
  const calls = items<CallWire>(callsPage)
  const successfulCalls = calls.filter((call) => call.status.toLowerCase() === 'succeeded')
  const activeEmployeeIds = new Set(calls.map((call) => call.employeeId).filter((id): id is string => Boolean(id)))
  const supplierRows = list<SupplierWire>(root.suppliers).map((supplier) => {
    const supplierCalls = successfulCalls.filter((call) => call.supplierId === supplier.id)
    return {
      name: supplier.name,
      value: successfulCalls.length ? (supplierCalls.length / successfulCalls.length) * 100 : 0,
      latency: supplierCalls.length
        ? Math.round(supplierCalls.reduce((sum, call) => sum + numeric(call.durationMilliseconds), 0) / supplierCalls.length)
        : 0,
      health: health(supplier.healthy),
    }
  })
  const audits = items<AuditWire>(auditPage)
  const approvals = audits.filter((audit) => audit.category.toLowerCase().includes('approval'))
  const approved = approvals.filter((audit) => audit.result.toLowerCase() === 'succeeded').length
  const rejected = approvals.filter(
    (audit) => audit.result.toLowerCase() === 'failed' || audit.result.toLowerCase() === 'denied',
  ).length
  const totalBudget = items<BudgetWire>(budgetPage).reduce((sum, budget) => sum + money(budget.totalBudget), 0)
  const usedBudget = items<BudgetWire>(budgetPage).reduce((sum, budget) => sum + money(budget.usedAmount), 0)
  const organizations = items<OrganizationWire>(await request<Page<OrganizationWire>>('/api/v1/admin/organizations'))
  const activeByOrganization = new Map<string, Set<string>>()
  for (const call of calls) {
    if (!call.employeeId) continue
    const employees = activeByOrganization.get(call.orgNodeId) ?? new Set<string>()
    employees.add(call.employeeId)
    activeByOrganization.set(call.orgNodeId, employees)
  }
  const organizationActivity = organizations
    .map((organization) => ({
      name: organization.name,
      activeEmployees: activeByOrganization.get(organization.id)?.size ?? 0,
    }))
    .filter((organization) => organization.activeEmployees > 0)
    .sort((left, right) => right.activeEmployees - left.activeEmployees)
  return {
    metrics: {
      requests: numeric(analytics.requestCount),
      activeEmployees: activeEmployeeIds.size,
      tokens: numeric(analytics.inputTokens) + numeric(analytics.outputTokens),
      cacheHitRate: (numeric(analytics.cachedInputTokens) / Math.max(1, numeric(analytics.inputTokens))) * 100,
      cost: money(analytics.estimatedCost),
      budgetUsage: totalBudget ? (usedBudget / totalBudget) * 100 : 0,
      successRate: percentValue(analytics.successRate),
      p95Latency: numeric(analytics.p95DurationMilliseconds),
      approvals: approvals.length,
    },
    trend: trendFromCalls(calls, from, to, range),
    suppliers: supplierRows,
    approvals: { approved, rejected, timedOut: 0, revoked: 0, sources: [] },
    organizations: organizationActivity,
    serviceHealth: [
      { name: l('Authentication'), status: 'healthy', checkedAt: text(root.checkedAt) },
      { name: l('Model gateway'), status: 'healthy', checkedAt: text(root.checkedAt) },
      { name: l('Event ingestion'), status: 'healthy', checkedAt: text(root.checkedAt) },
      { name: l('Cost calibration'), status: 'healthy', checkedAt: text(root.checkedAt) },
    ],
    alerts: list<Record<string, unknown>>(root.alerts).map((alert) => ({
      id: text(alert.id),
      rule: text(alert.ruleName),
      object: text(alert.objectId),
      severity: text(alert.severity) as 'info' | 'warning' | 'critical',
      status: text(alert.status) as 'firing' | 'acknowledged' | 'resolved',
      triggeredAt: text(alert.triggeredAt),
    })),
  }
}

async function adaptCosts(
  payload: unknown,
  request: RawRequest,
): Promise<{
  items: CostRowView[]
  trend: TrendPoint[]
  insights: { today: number; change: number; cacheSavings: number; highCostModelShare: number; anomalies: string[] }
  allocations: { organization: string; amount: number }[]
}> {
  await ensureReferences(request)
  const [trendPage, modelPage, allocationPage] = await Promise.all([
    request<Page<{ timestamp: string; amount: number; callCount: number }>>('/api/v1/admin/costs/trend'),
    request<Page<{ modelId: string; amount: number; costSharePercent: number; callCount: number }>>(
      '/api/v1/admin/costs/models',
    ),
    request<Page<{ orgNodeId: string; allocatedAmount: number; callCount: number }>>('/api/v1/admin/costs/allocations'),
  ])
  const summary = record(payload)
  const rows = items<{ modelId: string; amount: number; costSharePercent: number; callCount: number }>(modelPage).map(
    (value, index) => ({
      id: `cost-${value.modelId}-${index}`,
      organization: l('Visible organizations'),
      model: name(references.models, value.modelId),
      supplier: l('Resolved by route'),
      amount: numeric(value.amount),
      currency: text(summary.currency, 'CNY'),
      tokens: 0,
      requests: numeric(value.callCount),
      change: numeric(summary.changePercent),
    }),
  )
  return {
    items: rows,
    trend: items<{ timestamp: string; amount: number; callCount: number }>(trendPage).map((point) => ({
      label: new Date(point.timestamp).toLocaleDateString('en-GB', { month: 'short', day: '2-digit' }),
      requests: numeric(point.callCount),
      p95: 0,
      firstToken: 0,
      cost: numeric(point.amount),
    })),
    insights: {
      today: numeric(summary.estimatedCost),
      change: numeric(summary.changePercent),
      cacheSavings: money(summary.cachedTokenSavings),
      highCostModelShare: Math.max(
        0,
        ...items<{ costSharePercent: number }>(modelPage).map((item) => numeric(item.costSharePercent)),
      ),
      anomalies: [],
    },
    allocations: items<{ orgNodeId: string; allocatedAmount: number }>(allocationPage).map((item) => ({
      organization: name(references.organizations, item.orgNodeId),
      amount: numeric(item.allocatedAmount),
    })),
  }
}

function mapBudget(value: BudgetWire): BudgetView {
  return {
    id: value.id,
    organization: references.organizations.get(value.orgNodeId) ?? l('My organization'),
    used: money(value.usedAmount),
    total: money(value.totalBudget),
    currency: value.totalBudget.currency,
    usage: numeric(value.usagePercent),
    status: value.status.toLowerCase().includes('exceed')
      ? 'over-budget'
      : numeric(value.usagePercent) >= 80
        ? 'near-limit'
        : 'normal',
  }
}

async function adaptQuotas(payload: unknown, request: RawRequest) {
  await ensureReferences(request)
  const [usagePage, ratePage] = await Promise.all([
    request<Page<QuotaUsageWire>>('/api/v1/admin/quotas/usage'),
    request<
      Page<{
        id: string
        name: string
        subjectId: string
        requestsPerSecond?: number | null
        maxConcurrentRequests?: number | null
      }>
    >('/api/v1/admin/quotas/rate-limits'),
  ])
  const usage = new Map(items<QuotaUsageWire>(usagePage).map((item) => [item.quotaId, item]))
  const quotas = items<QuotaWire>(payload).map((item) => {
    const current = usage.get(item.id)
    const used = numeric(current?.used)
    const total = numeric(current?.limit, numeric(item.limit))
    return {
      id: item.id,
      scope:
        item.subjectType === 'organization'
          ? name(references.organizations, item.subjectId)
          : name(references.users, item.subjectId),
      dimension: quotaDimension(item.dimension),
      used,
      total,
      period: item.period,
      status:
        numeric(current?.usagePercent) >= 100
          ? ('exceeded' as const)
          : numeric(current?.usagePercent) >= 80
            ? ('near-limit' as const)
            : ('normal' as const),
      overagePolicy: overagePolicy(item.overQuotaPolicy),
    }
  })
  const rateLimits = items<{
    id: string
    name: string
    subjectId: string
    requestsPerSecond?: number | null
    maxConcurrentRequests?: number | null
  }>(ratePage).map((item) => ({
    id: item.id,
    scope: item.name || item.subjectId,
    dimension: item.requestsPerSecond != null ? 'requests' : 'concurrency',
    limit: numeric(item.requestsPerSecond ?? item.maxConcurrentRequests),
    window: item.requestsPerSecond != null ? 'second' : 'concurrent',
  }))
  return { items: quotas, total: quotas.length, rateLimits }
}

async function adaptSecurity(payload: unknown, request: RawRequest) {
  await ensureReferences(request)
  const [eventsPage, retention, compliance] = await Promise.all([
    request<Page<SecurityEventWire>>('/api/v1/admin/security/events'),
    request<Schema['RetentionPolicy']>('/api/v1/admin/security/retention'),
    request<{ standard: string; periodStart: string; periodEnd: string }>('/api/v1/admin/security/compliance/report'),
  ])
  const policies = items<{ name: string; zeroDataRetention: boolean }>(payload)
  return {
    events: items<SecurityEventWire>(eventsPage).map((event): SecurityEventView => ({
      id: event.id,
      type: event.eventType,
      actor: event.employeeId
        ? name(references.users, event.employeeId)
        : event.workloadIdentityId
          ? `workload:${event.workloadIdentityId}`
          : l('System'),
      organization: event.orgNodeId ? name(references.organizations, event.orgNodeId) : l('Enterprise'),
      risk: event.riskLevel.toLowerCase() as SecurityEventView['risk'],
      status:
        event.status.toLowerCase() === 'closed'
          ? 'resolved'
          : event.status.toLowerCase() === 'investigating'
            ? 'investigating'
            : 'pending',
      occurredAt: event.occurredAt,
      traceId: event.traceId,
    })),
    policies: policies.map((policy) => policy.name),
    classifications: [
      { name: l('Public'), level: 1, policy: l('Standard logging') },
      { name: l('Internal'), level: 2, policy: l('Authorized suppliers only') },
      { name: l('Confidential'), level: 3, policy: l('Private models only') },
      { name: l('Sensitive'), level: 4, policy: l('Redaction + private models') },
    ],
    retention: {
      prompts: text(retention.rawPromptRetention, l('None')),
      securityContextDays: numeric(retention.securityContextRetentionDays, 30),
      auditDays: numeric(retention.auditRetentionDays, 365),
      zeroRetention: policies.some((policy) => policy.zeroDataRetention),
    },
    legalHolds: [],
    reports: [
      {
        name: `${text(compliance.standard, l('Compliance'))} report`,
        period: `${text(compliance.periodStart).slice(0, 10)} – ${text(compliance.periodEnd).slice(0, 10)}`,
        status: 'ready',
      },
    ],
  }
}

function mapAlert(value: AlertWire): AlertView {
  return {
    id: value.id,
    category:
      value.category.toLowerCase() === 'operational'
        ? 'runtime'
        : (value.category.toLowerCase() as AlertView['category']),
    rule: value.ruleName,
    object: value.objectId || value.objectType,
    severity:
      value.severity.toLowerCase() === 'error' ? 'critical' : (value.severity.toLowerCase() as AlertView['severity']),
    status: value.status.toLowerCase() === 'open' ? 'firing' : (value.status.toLowerCase() as AlertView['status']),
    owner: value.assigneeEmployeeId ? name(references.users, value.assigneeEmployeeId) : l('Unassigned'),
    triggeredAt: value.triggeredAt,
  }
}

function mapApproval(event: Schema['ApprovalEventSummary'], audit: boolean): ApprovalEventView {
  const status = event.status.toLowerCase()
  return {
    id: event.eventId,
    sourceApprovalId: event.sourceApprovalId,
    tool: event.toolName || [event.mcpServer, event.mcpTool].filter(Boolean).join('/') || '—',
    result: (status === 'requested' ? 'pending' : status) as ApprovalEventView['result'],
    approver: event.approverId ?? '—',
    requestedAt: event.requestedAt,
    resolvedAt: event.resolvedAt ?? undefined,
    traceId: event.traceId,
    integrity: event.signatureOrHash ? 'reported' : 'missing',
    ...(audit && {
      employee: event.employeeName ?? event.employeeId,
      sourceSystem: event.sourceSystem,
      sourcePolicyId: event.sourcePolicyId ?? undefined,
      sourcePolicyVersion: event.sourcePolicyVersion ?? undefined,
      reason: event.reason ?? undefined,
    }),
  }
}

function mapAudit(value: AuditWire): AuditView {
  return {
    id: value.id,
    occurredAt: value.occurredAt,
    actor:
      value.actorDisplayName ||
      (value.actorEmployeeId
        ? name(references.users, value.actorEmployeeId)
        : value.actorWorkloadIdentityId
          ? `workload:${value.actorWorkloadIdentityId}`
          : value.sourceSystem || l('System')),
    event: value.eventType,
    object: `${value.resourceType}:${value.resourceId}`,
    result: value.result.toLowerCase() === 'succeeded' ? 'success' : 'failed',
    traceId: value.traceId,
    integrity: value.signatureOrHash ? 'verified' : 'pending',
    type: value.category.toLowerCase().includes('approval') ? 'approval' : 'management',
  }
}

const offerIdPattern = /^[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}$/i

function legacyPersonalOffer(value?: string | null) {
  if (!value) return { name: '', id: undefined }
  return offerIdPattern.test(value) ? { name: '', id: value } : { name: value, id: undefined }
}

function mapPersonalRoute(value: PersonalRouteWire, detail?: PersonalRouteDetailWire | null): PersonalRouteView {
  const modelCode = value.modelCode ?? value.modelName
  const primary = legacyPersonalOffer(detail?.primaryModelId)
  const backup = legacyPersonalOffer(detail?.backupModelId)
  return {
    id: value.id,
    name: value.modelName,
    modelId: value.modelId,
    model: modelCode,
    modelCode,
    strategy:
      value.strategy.toLowerCase() === 'lowestcost'
        ? 'lowest-cost'
        : value.strategy.toLowerCase() === 'lowestlatency'
          ? 'lowest-latency'
          : 'priority',
    primarySupplierId: value.primarySupplierId,
    primarySupplier: value.primarySupplierName,
    primaryModel: value.primaryModelName ?? primary.name,
    primaryOfferId: primary.id,
    backupSupplierId: value.backupSupplierId ?? undefined,
    backupSupplier: value.backupSupplierName ?? '',
    backupModel: value.backupModelName ?? backup.name,
    backupOfferId: backup.id,
    status: entityStatus(value.status) === 'active' ? 'active' : 'stopped',
    reason: value.stopReason ?? undefined,
  }
}

async function catalogItems<T extends object>(path: string, request: RawRequest, initial?: unknown,
  identify: (row: T) => unknown = (row) => record(row).id) {
  const url = new URL(path, 'https://anex.internal')
  const page = Number(url.searchParams.get('page') ?? 1)
  const paged = url.searchParams.has('pageSize')
  url.searchParams.set('page', String(page))
  url.searchParams.set('pageSize', url.searchParams.get('pageSize') ?? '500')
  const payload = initial === undefined ? await request<Page<T>>(`${url.pathname}${url.search}`) : initial
  const legacyCount = paged ? undefined : items<T>(payload).length
  const total = Number(record(payload).totalCount ?? legacyCount)
  if (!Array.isArray(record(payload).items) || !Number.isSafeInteger(total) || total < 0) {
    throw new Error('Incomplete catalog response.')
  }
  const byId = new Map<string, T>()
  const append = (response: unknown) => {
    if (!Array.isArray(record(response).items)) throw new Error('Incomplete catalog response.')
    const previousSize = byId.size
    for (const row of items<T>(response)) {
      const id = identify(row)
      if (typeof id !== 'string' || !id.trim() || byId.has(id)) throw new Error('Incomplete catalog response.')
      byId.set(id, row)
    }
    if (byId.size > total || (byId.size === previousSize && byId.size < total)) throw new Error('Incomplete catalog response.')
  }
  append(payload)
  if (total === byId.size) return { rows: [...byId.values()], total }
  url.searchParams.set('pageSize', String(byId.size))
  for (let nextPage = page + 1; byId.size < total; nextPage++) {
    url.searchParams.set('page', String(nextPage))
    append(await request<Page<T>>(`${url.pathname}${url.search}`))
  }
  return { rows: [...byId.values()], total }
}

async function adaptPersonalRoutes(path: string, payload: unknown, request: RawRequest) {
  const { rows: routes, total } = await catalogItems<PersonalRouteWire>(path, request, payload)
  const details = await Promise.all(
    routes.map((route) =>
      route.primaryModelName != null && (!route.backupSupplierId || route.backupModelName != null)
        ? null
        : request<PersonalRouteDetailWire>(`/api/v1/me/routes/${route.id}`).catch(() => null),
    ),
  )
  const mapped = routes.map((route, index) => mapPersonalRoute(route, details[index]))
  return { items: mapped, total }
}

function hasCompleteSupplierConfiguration(detail: PersonalSupplierDetailWire, summary: PersonalSupplierWire) {
  if (!detail.endpoint || !detail.authenticationMethod || !Array.isArray(detail.models)) return false
  if (summary.modelIds?.length && !detail.models.length) return false
  for (const { modelId, price } of detail.models) {
    if (typeof modelId !== 'string') return false
    if (!price) continue
    if (!price.currency?.trim() || price.inputPerMillionTokens == null || price.outputPerMillionTokens == null) return false
    const amounts = [price.inputPerMillionTokens, price.outputPerMillionTokens, price.cachedInputPerMillionTokens]
    if (amounts.some((amount) => amount != null && (!Number.isFinite(Number(amount)) || Number(amount) < 0))) return false
  }
  return true
}

function mapPersonalSupplier(supplier: PersonalSupplierWire, detail?: PersonalSupplierDetailWire): PersonalSupplierView {
  const personal = !supplier.isEnterpriseDefault
  if (personal && detail && !hasCompleteSupplierConfiguration(detail, supplier)) {
    throw new Error('Incomplete personal supplier configuration.')
  }
  return {
    id: supplier.id,
    name: supplier.name,
    kind: personal ? 'personal' : 'enterprise-default',
    protocol: protocol(supplier.protocol),
    endpoint: personal ? detail?.endpoint ?? undefined : undefined,
    authenticationMethod: personal ? detail?.authenticationMethod : undefined,
    region: personal ? detail && (detail.region ?? null) : undefined,
    credentialStatus: supplier.credentialConfigured ? 'configured' : 'not-configured',
    health: health(supplier.healthy),
    models: detail?.models.map((model) => model.modelId) ?? supplier.modelIds,
    modelPricing: detail?.models.flatMap(({ modelId, price }) => price ? [{
      modelId,
      inputPrice: numeric(price.inputPerMillionTokens),
      outputPrice: numeric(price.outputPerMillionTokens),
      cachedInputPrice: price.cachedInputPerMillionTokens == null ? null : numeric(price.cachedInputPerMillionTokens),
      currency: text(price.currency, 'CNY'),
    }] : []),
    status: entityStatus(supplier.status) === 'active' ? 'active' : 'stopped',
    dataPolicyAccepted: supplier.policyConfirmed ?? !personal,
  }
}

function mapUsage(value: CallWire): UsageView {
  return {
    id: value.id,
    occurredAt: value.occurredAt,
    resource: value.logicalModel,
    type: 'model',
    status: value.status.toLowerCase() === 'succeeded' ? 'success' : 'failed',
    tokens: numeric(value.usage?.totalTokens),
    cost: money(value.cost),
    currency: value.cost.currency,
    latency: numeric(value.durationMilliseconds),
    traceId: value.traceId,
    resourceId: value.resources?.[0]?.resourceId || value.logicalModel,
    version: value.resources?.[0]?.resourceVersion,
    error: value.error?.code ?? value.error?.message,
  }
}

async function adaptEmployeeQuotas(payload: unknown, request: RawRequest) {
  const [budgetPage, usagePage] = await Promise.all([
    request<Page<BudgetWire>>('/api/v1/me/budgets'),
    request<Page<CallWire>>('/api/v1/me/usage'),
  ])
  const quotas = items<QuotaUsageWire>(payload).map((item): QuotaView => ({
    id: item.quotaId,
    subjectType: item.subjectType,
    scope: item.subjectType === 'employee' ? l('Personal quota') : l('Organization quota'),
    dimension: quotaDimension(item.dimension),
    used: numeric(item.used),
    total: numeric(item.limit),
    period: `${item.periodStart.slice(0, 10)} – ${item.periodEnd.slice(0, 10)}`,
    status: numeric(item.usagePercent) >= 100 ? 'exceeded' : numeric(item.usagePercent) >= 80 ? 'near-limit' : 'normal',
    overagePolicy: 'reject',
  }))
  const budget = mapBudget(
    items<BudgetWire>(budgetPage)[0] ?? {
      id: 'budget',
      orgNodeId: '',
      totalBudget: { amount: 0, currency: 'CNY' },
      usedAmount: { amount: 0, currency: 'CNY' },
      remainingAmount: { amount: 0, currency: 'CNY' },
      usagePercent: 0,
      status: 'normal',
    },
  )
  const calls = items<CallWire>(usagePage)
  const byModel = new Map<string, { calls: number; amount: number }>()
  for (const call of calls) {
    const current = byModel.get(call.logicalModel) ?? { calls: 0, amount: 0 }
    current.calls += 1
    current.amount += money(call.cost)
    byModel.set(call.logicalModel, current)
  }
  const total = [...byModel.values()].reduce((sum, item) => sum + item.amount, 0)
  const costs = [...byModel.entries()].map(([model, value], index) => ({
    id: `cost-${index}`,
    model,
    calls: value.calls,
    amount: Number(value.amount.toFixed(2)),
    share: total ? (value.amount / total) * 100 : 0,
  }))
  return {
    quotas,
    budget: { ...budget, remaining: budget.total - budget.used },
    period: {
      label: quotas[0]?.period ?? l('Current period'),
      refreshAt: quotas[0]?.period.split('–')[1]?.trim() ?? '',
      billing: l('Real-time estimate calibrated against supplier usage'),
    },
    costs,
  }
}

async function adaptEmployeeOverview(payload: unknown, request: RawRequest): Promise<EmployeeOverviewView> {
  const root = record(payload)
  const user = record(root.user)
  const workspace = record(root.workspace) as unknown as WorkspaceWire
  const [modelsPage, devicesPage, budgetPage, callsPage] = await Promise.all([
    request<Page<Schema['EmployeeModelSummary']>>('/api/v1/me/models'),
    request<Page<DeviceWire>>('/api/v1/me/devices'),
    request<Page<BudgetWire>>('/api/v1/me/budgets'),
    request<Page<CallWire>>('/api/v1/me/usage'),
  ])
  const quotaItems = list<QuotaUsageWire>(root.quotaUsage)
  const calls = items<CallWire>(callsPage)
  const current = items<DeviceWire>(devicesPage).find((item) => item.session.isCurrent)
  const budget = items<BudgetWire>(budgetPage)[0]
  return {
    name: text(user.displayName, text(user.name, l('Employee'))),
    organization: text(user.orgNodeId, l('Anex')),
    session: {
      client: current?.session.clientType ?? '',
      device: current ? deviceName(current.device) : '',
      status: current ? 'Active · refreshes automatically' : 'Not reported',
    },
    workspace: {
      name: workspace.workspace_name ?? l('No workspace reported'),
      projectCode: workspace.project_code ?? '—',
      lastSeen: workspace.last_seen_at ?? '',
      status: workspace.workspace_id ? 'healthy' : 'missing',
      reportedPath: Boolean(workspace.local_path_hash),
    },
    metrics: {
      tokensToday: quotaItems.reduce((sum, item) => sum + numeric(item.used), 0),
      costToday: Number(calls.reduce((sum, call) => sum + money(call.cost), 0).toFixed(2)),
      budgetRemaining: budget ? 100 - numeric(budget.usagePercent) : 0,
      availableModels: numeric(root.availableModelCount, items(modelsPage).length),
    },
    recent: calls
      .slice(0, 5)
      .map((call) => ({
        resource: call.logicalModel,
        type: l('Model'),
        occurredAt: call.occurredAt,
        traceId: call.traceId,
      })),
    favoriteModels: items<ModelWire>(modelsPage)
      .slice(0, 3)
      .map((model) => ({ code: model.logicalName, name: model.logicalName })),
  }
}

function mapSettings(payload: unknown): SettingsView {
  const root = record(payload)
  const runtime = record(root.runtime)
  const sync = record(root.organizationSync)
  const security = record(root.security)
  const retention = record(security.retention)
  const notifications = record(root.notifications)
  const keyManagement = record(root.keyManagement)
  const observability = record(root.observability)
  const channelLabels: Record<string, string> = {
    email: 'Email',
    webhook: 'Webhook',
    slack: 'Slack',
    teams: 'Teams',
    feishu: 'Feishu',
    weCom: 'WeCom',
  }
  return {
    environment: runtime.operatingMode === 'normal' ? l('Production') : text(runtime.operatingMode, l('Production')),
    operatingMode: text(runtime.operatingMode, 'normal'),
    internalBaseUrl: text(runtime.internalBaseUrl, ''),
    logLevel: text(runtime.logLevel, l('Information')),
    debugMode: boolean(runtime.debugMode),
    syncSource: text(sync.source, l('HR Directory API')),
    syncFrequency: text(sync.frequency, l('Daily')),
    syncAuth: text(sync.authenticationMethod, l('Workload identity')),
    promptRetention:
      text(retention.rawPromptRetention, l('None')).toLowerCase() === 'none' ? 'none' : 'security-events',
    securityRetentionDays: numeric(retention.securityContextRetentionDays, 30),
    auditRetentionDays: numeric(retention.auditRetentionDays, 365),
    accessTokenMinutes: numeric(security.accessTokenMinutes, 15),
    refreshTokenHours: numeric(security.refreshTokenHours, 8),
    vaultEnabled: boolean(keyManagement.enabled),
    credentialReferencePrefix: text(keyManagement.credentialReference, ''),
    notificationChannels: list<{ type: string }>(notifications.channels).map(
      (channel) => channelLabels[channel.type] ?? channel.type,
    ),
    defaultRecipientEmployeeIds: list<string>(notifications.defaultRecipientEmployeeIds).map(String),
    observabilityEnabled: boolean(observability.enabled),
    otlpEndpoint: text(observability.otlpEndpoint, '') || null,
  }
}

function mapReleases(payload: unknown) {
  const releases = items<ConfigReleaseWire>(payload).map((release): ConfigReleaseView => ({
    id: release.id,
    version: `v${release.configVersionId}`,
    status: release.status.toLowerCase() as ConfigReleaseView['status'],
    author: release.createdBy,
    publishedAt: release.createdAt,
    changes: 0,
    scope: l('Configured release target'),
  }))
  return { items: releases, runningMode: 'normal', diff: [] }
}

function mapDiagnostics(payload: unknown) {
  const root = record(payload)
  const instances = list<{ instanceId: string; healthy: boolean; activeVersion: number; lastHeartbeatAt: string }>(
    root.instances,
  )
  const rows: DiagnosticView[] = [
    {
      service: l('Gateway API'),
      status: boolean(root.serviceHealthy, true) ? 'healthy' : 'unhealthy',
      latency: 0,
      detail: l('{count} instance(s) reporting').replace('{count}', String(instances.length)),
      checkedAt: text(root.checkedAt),
    },
    {
      service: l('Configuration'),
      status: boolean(root.configurationLoaded, true) ? 'healthy' : 'degraded',
      latency: 0,
      detail: l('Active version {version}').replace('{version}', String(numeric(root.activeVersion))),
      checkedAt: text(root.checkedAt),
    },
    ...instances.map((instance) => ({
      service: instance.instanceId,
      status: instance.healthy ? ('healthy' as const) : ('unhealthy' as const),
      latency: 0,
      detail: l('Active version {version}').replace('{version}', String(instance.activeVersion)),
      checkedAt: instance.lastHeartbeatAt,
    })),
  ]
  return { items: rows, mode: 'normal', observability: false }
}

export async function adaptLiveResponse<T>(path: string, payload: unknown, request: RawRequest): Promise<T> {
  const url = new URL(path, 'https://anex.internal')
  let adapted: unknown = payload
  if (/^\/api\/v1\/me\/suppliers\/[^/]+$/.test(url.pathname)) {
    const detail = payload as PersonalSupplierDetailWire
    return mapPersonalSupplier(detail.supplier, detail) as T
  }
  const organizationDetailMatch = /^\/api\/v1\/admin\/organizations\/([^/]+)$/.exec(url.pathname)
  if (organizationDetailMatch && !['sync-jobs', 'sync-conflicts'].includes(organizationDetailMatch[1])) {
    await ensureReferences(request)
    const detail = record(payload)
    const organizationDetail: OrganizationDetailView = {
      todayTokens: numeric(detail.todayTokenUsage),
      todayCost: numeric(detail.todayEstimatedCost),
      currency: text(detail.currency, 'CNY'),
      monthlyBudget: numeric(detail.monthlyBudget),
      budgetUsage: numeric(detail.monthlyBudgetUsagePercent),
      availableModels: list<string>(detail.availableModels).map(
        (id) => references.modelCodes.get(id) ?? references.modelCodes.get(id.toLowerCase()) ?? references.models.get(id) ?? references.models.get(id.toLowerCase()) ?? id,
      ),
      resourceScopes: list<string>(detail.resourceOwnershipScopes).map(
        (id) => references.organizations.get(id) ?? references.organizations.get(id.toLowerCase()) ?? id,
      ),
    }
    return organizationDetail as T
  }
  switch (url.pathname) {
    case '/api/v1/admin/overview':
      adapted = await adaptOverview(payload, request, path)
      break
    case '/api/v1/admin/suppliers':
      adapted = { items: items<SupplierWire>(payload).map(mapSupplier), total: numeric(record(payload).totalCount) }
      break
    case '/api/v1/admin/models': {
      await ensureReferences(request)
      const modelItems = items<ModelWire>(payload)
      const details = await Promise.all(
        modelItems.map((model) =>
          request<ModelDetailWire>(`/api/v1/admin/models/${model.id}`).catch(() => null),
        ),
      )
      adapted = {
        items: modelItems.map((model, index) => mapModel(model, details[index])),
        total: numeric(record(payload).totalCount),
      }
      break
    }
    case '/api/v1/admin/calls/analytics':
      adapted = mapAnalytics(payload as Schema['CallAnalyticsSummary'])
      break
    case '/api/v1/admin/calls/models':
      adapted = { items: items<Schema['ModelUsageSummary']>(payload).map(mapModelUsage), total: numeric(record(payload).totalCount) }
      break
    case '/api/v1/admin/calls':
    case '/api/v1/admin/calls/slow':
      adapted = { items: items<CallWire>(payload).map(mapCall), total: numeric(record(payload).totalCount) }
      break
    case '/api/v1/admin/routing':
      await ensureReferences(request)
      adapted = mapRouteGraph(
        payload,
        items<CallWire>(await request<Page<CallWire>>('/api/v1/admin/calls')),
        url.searchParams.get('routeId'),
      )
      break
    case '/api/v1/admin/organizations': {
      const { rows, total } = await catalogItems<OrganizationWire>(path, request, payload)
      adapted = { items: rows.map(mapOrganization), total }
      break
    }
    case '/api/v1/admin/organizations/sync-jobs':
      adapted = {
        syncHistory: items<{
          id: string
          startedAt: string
          triggerType: string
          status: string
          addedCount: number
          updatedCount: number
          conflictCount: number
        }>(payload).map((job) => ({
          id: job.id,
          startedAt: job.startedAt,
          trigger: job.triggerType,
          status: job.status,
          added: job.addedCount,
          updated: job.updatedCount,
          conflicts: job.conflictCount,
        })),
      }
      break
    case '/api/v1/admin/users': {
      const { rows, total } = await catalogItems<UserWire>(path, request, payload)
      adapted = { items: rows.map(mapUser), total }
      break
    }
    case '/api/v1/admin/permissions': {
      await ensureReferences(request)
      const [modelsPage, workloadsPage] = await Promise.all([
        request<Page<ModelWire>>('/api/v1/admin/models'),
        request<
          Page<{
            id: string
            name: string
            ownerEmployeeId: string
            organizationId: string
            authenticationMethods: string[]
            quotaId?: string | null
            status: string
          }>
        >('/api/v1/admin/workloads'),
      ])
      adapted = {
        roles: list<{ name: string }>(record(payload).roles).map((role) => role.name),
        roleOptions: list<{ id?: string; name: string; description?: string | null }>(record(payload).roles).map(
          (role) => ({
            id: role.id ?? role.name,
            name: role.name,
            description: role.description ?? '',
          }),
        ),
        matrix: list<{ name: string; permissions: string[] }>(record(payload).roles).map((role) => ({
          role: role.name,
          scope: role.name === 'PlatformAdmin' ? l('All organizations') : l('Assigned scope'),
          models: role.permissions.some((permission) => permission.includes('model')) ? l('Authorized') : l('None'),
          network: role.permissions.includes('permission:manage') ? l('Manage') : l('View'),
          workloads: role.permissions.includes('permission:manage') ? l('Manage') : l('View'),
        })),
        modelAccess: items<ModelWire>(modelsPage).map((model) => ({
          id: model.id,
          model: model.logicalName,
          scope: l('Authorized organization'),
          mode: 'invoke',
        })),
        networkRules: [],
        workloads: items<{
          id: string
          name: string
          ownerEmployeeId: string
          organizationId: string
          authenticationMethods: string[]
          quotaId?: string | null
          status: string
        }>(workloadsPage).map((workload) => ({
          id: workload.id,
          name: workload.name,
          owner: name(references.users, workload.ownerEmployeeId),
          organization: name(references.organizations, workload.organizationId),
          auth: workload.authenticationMethods.join(', '),
          quota: workload.quotaId ?? l('Organization default'),
          status: entityStatus(workload.status),
        })),
      }
      break
    }
    case '/api/v1/admin/devices': {
      const [, devices, metrics] = await Promise.all([
        ensureReferences(request),
        catalogItems(path, request, payload, (row: DeviceWire) => row.session?.id),
        request<Schema['DeviceSecurityMetrics']>('/api/v1/admin/devices/metrics').then(mapDeviceMetrics).catch(() => null),
      ])
      adapted = { items: devices.rows.map(mapDevice), total: devices.total, metrics }
      break
    }
    case '/api/v1/admin/workloads':
      await ensureReferences(request)
      adapted = {
        items: items<{
          id: string
          name: string
          ownerEmployeeId: string
          organizationId: string
          authenticationMethods: string[]
          quotaId?: string | null
          status: string
        }>(payload).map((workload) => ({
          id: workload.id,
          name: workload.name,
          owner: name(references.users, workload.ownerEmployeeId),
          organization: name(references.organizations, workload.organizationId),
          auth: workload.authenticationMethods.join(', '),
          quota: workload.quotaId ?? l('Organization default'),
          status: entityStatus(workload.status),
        })),
      }
      break
    case '/api/v1/admin/assets/insights': {
      await ensureReferences(request)
      const observations = items<
        ResourceWire & {
          assetCandidate: boolean
          candidateOwnerEmployeeId?: string | null
          candidateOrgNodeId?: string | null
          averageLatencyMilliseconds?: number
        }
      >(
        await request<
          Page<
            ResourceWire & {
              assetCandidate: boolean
              candidateOwnerEmployeeId?: string | null
              candidateOrgNodeId?: string | null
              averageLatencyMilliseconds?: number
            }
          >
        >('/api/v1/admin/assets/observations'),
      )
      adapted = {
        metrics: {
          observed: numeric(record(payload).observedResourceCount),
          active: numeric(record(payload).activeResourceCountLast7Days),
          candidates: numeric(record(payload).assetCandidateCount),
          enterpriseAssets: numeric(record(payload).enterpriseAssetCount),
        },
        items: observations.map(mapResource),
        candidates: observations
          .filter((item) => item.assetCandidate)
          .map((item) => ({
            id: item.id,
            name: item.name,
            kind: resourceKind(item.type),
            owner: item.candidateOwnerEmployeeId
              ? name(references.users, item.candidateOwnerEmployeeId)
              : l('Unassigned'),
            organization: item.candidateOrgNodeId ? name(references.organizations, item.candidateOrgNodeId) : l('Anex'),
            resourceId: item.id,
            version: item.version,
            scope: l('Candidate'),
            callsToday: numeric(item.todayInvocationCount),
            status: 'draft',
            score: Math.round(percentValue(item.successRate, 100)),
            reason: l('Observed success rate {rate}%.').replace('{rate}', String(percentValue(item.successRate, 100))),
          })),
        insights: [
          ...list<{ recommendation: string }>(record(payload).duplicateGroups).map((item) => item.recommendation),
          ...list<{ description: string }>(record(payload).painPoints).map((item) => item.description),
        ],
      }
      break
    }
    case '/api/v1/admin/assets':
      await ensureReferences(request)
      adapted = { items: items<AssetWire>(payload).map(mapAsset), total: numeric(record(payload).totalCount) }
      break
    case '/api/v1/admin/resources':
      await ensureReferences(request)
      adapted = { items: items<ResourceWire>(payload).map(mapResource), total: numeric(record(payload).totalCount) }
      break
    case '/api/v1/admin/costs/summary':
      adapted = await adaptCosts(payload, request)
      break
    case '/api/v1/admin/costs/budgets':
      await ensureReferences(request)
      adapted = { items: items<BudgetWire>(payload).map(mapBudget) }
      break
    case '/api/v1/admin/quotas':
      adapted = await adaptQuotas(payload, request)
      break
    case '/api/v1/admin/quotas/rate-limits':
      adapted = {
        rateLimits: items<{
          id: string
          name: string
          subjectId: string
          requestsPerSecond?: number | null
          inputTokensPerMinute?: number | null
          outputTokensPerMinute?: number | null
          maxConcurrentRequests?: number | null
        }>(payload).map((item) => ({
          id: item.id,
          scope: item.name || item.subjectId,
          dimension:
            item.requestsPerSecond != null
              ? 'requests'
              : item.inputTokensPerMinute != null || item.outputTokensPerMinute != null
                ? 'tokens'
                : 'concurrency',
          limit: numeric(
            item.requestsPerSecond ??
              item.inputTokensPerMinute ??
              item.outputTokensPerMinute ??
              item.maxConcurrentRequests,
          ),
          window: item.maxConcurrentRequests != null ? 'concurrent' : 'minute',
        })),
      }
      break
    case '/api/v1/admin/security/policies':
      adapted = await adaptSecurity(payload, request)
      break
    case '/api/v1/admin/security/retention': {
      const retention = payload as Schema['RetentionPolicy']
      adapted = {
        retention: {
          prompts: retention.rawPromptRetention,
          securityContextDays: numeric(retention.securityContextRetentionDays),
          auditDays: numeric(retention.auditRetentionDays),
          zeroRetention: retention.zeroDataRetentionPrecedence,
        },
        legalHolds: [],
      }
      break
    }
    case '/api/v1/admin/security/compliance/report':
      adapted = {
        reports: [
          {
            name: `${text(record(payload).standard, l('Compliance'))} report`,
            period: `${text(record(payload).periodStart).slice(0, 10)} – ${text(record(payload).periodEnd).slice(0, 10)}`,
            status: 'ready',
          },
        ],
      }
      break
    case '/api/v1/admin/alerts':
      await ensureReferences(request)
      adapted = {
        items: items<AlertWire>(payload).map(mapAlert),
        channels: ['Email', 'Webhook', 'Slack', 'Teams', 'Feishu', 'WeCom'],
        suppression: [],
      }
      break
    case '/api/v1/admin/audit-logs':
      await ensureReferences(request)
      adapted = {
        items: items<AuditWire>(payload).map(mapAudit),
        total: numeric(record(payload).totalCount),
      }
      break
    case '/api/v1/admin/developer-portal': {
      const root = record(payload)
      const calls = items<CallWire>(root.calls).map(mapCall)
      const workload = list<{
        name: string
        ownerEmployeeId: string
        authenticationMethods: string[]
        quotaId?: string | null
      }>(root.workloads)[0]
      adapted = {
        commands: list<string>(root.commands),
        protocols: list<string>(root.protocols).map((item) => ({
          name: item,
          path: item.includes('Responses')
            ? '/v1/responses'
            : item.includes('Anthropic')
              ? '/v1/messages'
              : item.includes('Embeddings')
                ? '/v1/embeddings'
                : item.includes('Rerank')
                  ? '/v1/rerank'
                  : '/v1/chat/completions',
        })),
        models: items<Schema['EmployeeModelSummary']>(root.models).map(mapEmployeeModel),
        workload: {
          name: workload?.name ?? l('No workload assigned'),
          owner: workload?.ownerEmployeeId ?? '—',
          quota: workload?.quotaId ?? l('Organization default'),
          auth: workload?.authenticationMethods.join(', ') ?? 'mTLS',
        },
        calls,
      }
      break
    }
    case '/api/v1/admin/settings':
      adapted = mapSettings(payload)
      break
    case '/api/v1/admin/identity-providers':
      adapted = {
        items: items<Record<string, unknown>>(payload).map(
          (provider): IdentityProviderView => ({
            id: text(provider.id),
            displayName: text(provider.displayName),
            kind: text(provider.kind),
            clientId: text(provider.clientId),
            secretConfigured: boolean(provider.secretConfigured),
            authority: text(provider.authority) || null,
            scopes: text(provider.scopes) || null,
            enabled: boolean(provider.enabled),
            sortOrder: numeric(provider.sortOrder),
            tenantRestriction: text(provider.tenantRestriction) || null,
            subjectClaim: text(provider.subjectClaim) || null,
            emailClaim: text(provider.emailClaim) || null,
            displayNameClaim: text(provider.displayNameClaim) || null,
            createdAt: text(provider.createdAt),
            updatedAt: text(provider.updatedAt),
          }),
        ),
        total: numeric(record(payload).totalCount),
      }
      break
    case '/api/v1/admin/config-releases':
      adapted = mapReleases(payload)
      break
    case '/api/v1/admin/config-releases/diagnostics':
      adapted = mapDiagnostics(payload)
      break
    case '/api/v1/me':
      adapted = await adaptEmployeeOverview(payload, request)
      break
    case '/api/v1/me/workspace':
      adapted =
        payload && typeof payload === 'object'
          ? {
              name: text(record(payload).workspace_name, l('No workspace reported')),
              projectCode: text(record(payload).project_code, '—'),
              lastSeen: text(record(payload).last_seen_at),
              status: text(record(payload).workspace_id) ? 'healthy' : 'missing',
              reportedPath: Boolean(record(payload).local_path_hash),
            }
          : { name: l('No workspace reported'), projectCode: '—', lastSeen: '', status: 'missing', reportedPath: false }
      break
    case '/api/v1/me/models':
      adapted = { items: items<Schema['EmployeeModelSummary']>(payload).map(mapEmployeeModel), total: numeric(record(payload).totalCount) }
      break
    case '/api/v1/me/routes':
      adapted = await adaptPersonalRoutes(path, payload, request)
      break
    case '/api/v1/me/suppliers': {
      const { rows, total } = await catalogItems<PersonalSupplierWire>(path, request, payload)
      adapted = { items: rows.map((supplier) => mapPersonalSupplier(supplier)), total }
      break
    }
    case '/api/v1/me/activity': {
      const activity = payload as Schema['PersonalActivityPage']
      const records = activity.records
      adapted = {
        items: items<Schema['PersonalActivityRecord']>(records).map((row): UsageView => ({
          id: row.id, occurredAt: row.occurredAt, traceId: row.traceId, resource: row.resource,
          type: row.type as UsageView['type'], status: row.result as UsageView['status'],
          tokens: numeric(row.tokens), cost: row.cost ? money(row.cost) : null, currency: row.cost?.currency,
          latency: numeric(row.durationMilliseconds), resourceId: row.resourceId, version: row.version ?? undefined,
          error: row.errorCode ?? undefined,
        })),
        total: numeric(record(records).totalCount), hasNext: boolean(record(records).hasNext),
        todayCount: numeric(activity.todayCount), successRate: activity.successRate == null ? null : percentValue(activity.successRate),
        todayCost: money(activity.todayCost), currency: activity.todayCost.currency,
      } satisfies ActivityPageView
      break
    }
    case '/api/v1/me/usage':
      adapted = { items: items<CallWire>(payload).map(mapUsage), total: numeric(record(payload).totalCount) }
      break
    case '/api/v1/me/approval-events':
    case '/v1/approval-events': {
      const audit = url.pathname === '/v1/approval-events'
      adapted = {
        items: items<Schema['ApprovalEventSummary']>(payload).map((event) => mapApproval(event, audit)),
        total: numeric(record(payload).totalCount),
      }
      break
    }
    case '/api/v1/me/quotas':
      adapted = await adaptEmployeeQuotas(payload, request)
      break
    case '/api/v1/me/devices': {
      const devices = await catalogItems(path, request, payload, (row: DeviceWire) => row.session?.id)
      adapted = { items: devices.rows.map(mapDevice), total: devices.total }
      break
    }
    default:
      adapted = payload
  }
  return adapted as T
}

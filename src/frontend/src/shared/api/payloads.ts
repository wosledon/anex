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
// Modified to add scoped API key authentication (2026-12-23).
// Modified for organization and user CRUD (2026-12-23).
// Modified to send personal supplier model pricing including cached input prices (2026-12-25).
// Modified to scope employee sign-out requests to one session (2026-12-31).
// Modified to preserve the catalog model ID on personal route creation (2026-12-31).
// Modified to submit native supplier protocols and explicit personal offer prices (2026-12-31).
// Modified to distinguish an unset region from the default for new connections (2026-12-31).

import type { components } from '../api-schema'
import type { DagEdge, DagNode, RouteGraphView } from './view-models'
import type {
  AlertRuleFormValues,
  BudgetFormValues,
  ModelFormValues,
  OrganizationFormValues,
  PersonalRouteFormValues,
  PersonalSupplierFormValues,
  QuotaFormValues,
  SettingsFormValues,
  SimulateRouteFormValues,
  SupplierFormValues,
  UserFormValues,
} from '../forms/schemas'

type Schema = components['schemas']

const enumString = <T>(value: string) => value as unknown as T

function supplierProtocol(protocol: SupplierFormValues['protocol']): Schema['ModelProtocol'] {
  return protocol === 'openai' ? 'openAiChatCompletions' : protocol === 'openai-responses' ? 'openAiResponses' : 'anthropicMessages'
}

export function supplierRequest(values: SupplierFormValues): Schema['CreateSupplierRequest'] {
  return {
    name: values.name,
    protocol: supplierProtocol(values.protocol),
    endpoint: values.endpoint,
    region: values.region,
    authenticationMethod: enumString(values.credential ? 'apiKeyHeader' : 'bearerToken'),
    credentialReference: null,
    credentialSecret: values.credential || null,
    dataPolicy: null,
  }
}

export function modelRequest(values: ModelFormValues): Schema['CreateModelRequest'] {
  const capability = (name: string) => values.capabilities.includes(name)
  return {
    supplierId: values.supplierId,
    logicalName: values.name,
    upstreamModelId: values.code,
    protocol: enumString(
      values.protocol === 'openai'
        ? 'openAiChatCompletions'
        : values.protocol === 'openai-responses'
          ? 'openAiResponses'
          : 'anthropicMessages',
    ),
    version: null,
    aliases: [],
    capabilities: {
      text: capability('text'),
      multimodal: capability('vision'),
      toolCalling: capability('tools'),
      structuredOutput: capability('structured-output'),
      embeddings: capability('embedding'),
      rerank: capability('rerank'),
      audioInput: false,
      audioOutput: false,
      imageInput: capability('vision'),
      imageOutput: false,
      promptCaching: false,
      contextWindow: values.contextLength,
      maxOutputTokens: Math.max(1, Math.round(values.contextLength / 4)),
    },
    status: enumString(values.status),
    description: null,
    price: {
      id: '',
      modelId: '',
      inputPerMillionTokens: values.inputPrice,
      outputPerMillionTokens: values.outputPrice,
      cachedInputPerMillionTokens: null,
      currency: values.currency,
      effectiveFrom: new Date().toISOString(),
      effectiveTo: null,
      exchangeRateToDefaultCurrency: null,
    },
  }
}

export function organizationRequest(values: OrganizationFormValues): Schema['CreateOrganizationNodeRequest'] {
  return {
    parentId: values.parentId || null,
    name: values.name,
    code: values.code?.trim() ? values.code.trim() : null,
    managerEmployeeId: values.managerEmployeeId || null,
    sortOrder: values.sortOrder,
    inheritancePolicy: null,
  }
}

export function organizationUpdateRequest(
  values: OrganizationFormValues,
): Schema['UpdateOrganizationNodeRequest'] {
  return {
    name: values.name,
    code: values.code?.trim() ? values.code.trim() : null,
    managerEmployeeId: values.managerEmployeeId || null,
    sortOrder: values.sortOrder,
    status: enumString<Schema['EntityStatus']>(values.active ? 'active' : 'disabled'),
    inheritancePolicy: null,
  }
}

export function organizationMoveRequest(values: {
  parentId: string
  sortOrder: number
}): Schema['MoveOrganizationNodeRequest'] {
  return {
    parentId: values.parentId || null,
    sortOrder: values.sortOrder,
    expectedVersion: 0,
  }
}

export function userCreateRequest(values: UserFormValues): Schema['CreateUserRequest'] {
  return {
    employeeNumber: null,
    displayName: values.displayName,
    email: values.email,
    orgNodeId: values.orgNodeId,
    roleIds: values.roleIds,
    status: enumString<Schema['UserStatus']>(values.active ? 'active' : 'disabled'),
  }
}

export function userUpdateRequest(values: UserFormValues): Schema['UpdateUserRequest'] {
  return {
    displayName: values.displayName,
    email: values.email,
    orgNodeId: values.orgNodeId,
    roleIds: values.roleIds,
    status: enumString<Schema['UserStatus']>(values.active ? 'active' : 'disabled'),
  }
}

export function budgetRequest(values: BudgetFormValues): Schema['CreateBudgetRequest'] {
  return {
    orgNodeId: values.organization,
    period: enumString('monthly'),
    totalBudget: { amount: values.amount, currency: values.currency },
    softLimitPercent: values.warningThreshold,
    hardLimitPercent: 100,
    overQuotaPolicy: enumString('deny'),
  }
}

export function quotaRequest(values: QuotaFormValues): Schema['CreateQuotaRequest'] {
  return {
    name: values.scope,
    subjectType: 'employee',
    subjectId: values.scope,
    orgNodeId: null,
    dimension: enumString(
      values.dimension === 'tokens'
        ? 'totalTokens'
        : values.dimension === 'concurrency'
          ? 'concurrentRequests'
          : values.dimension,
    ),
    limit: values.limit,
    currency: null,
    period: enumString(values.period),
    customPeriodStart: null,
    customPeriodEnd: null,
    overQuotaPolicy: enumString(
      values.overagePolicy === 'reject'
        ? 'deny'
        : values.overagePolicy === 'read-only'
          ? 'readOnly'
          : values.overagePolicy === 'notify-and-allow'
            ? 'notifyThenAllow'
            : values.overagePolicy,
    ),
  }
}

export function alertRuleRequest(values: AlertRuleFormValues): Schema['CreateAlertRuleRequest'] {
  return {
    name: values.name,
    category: enumString(values.category === 'runtime' ? 'operational' : values.category),
    severity: enumString(values.severity),
    metric: values.metric,
    threshold: values.threshold,
    durationSeconds: values.durationMinutes * 60,
    impactScope: [],
    notificationChannels: values.channels.map((channel) => enumString(channel)),
    recipientEmployeeIds: [],
  }
}

export function personalRouteRequest(
  values: PersonalRouteFormValues,
  editing = false,
): Schema['CreatePersonalRouteRequest'] | Schema['UpdatePersonalRouteRequest'] {
  const common = {
    modelName: values.name,
    strategy: enumString<Schema['PersonalRouteStrategy']>(
      values.strategy === 'lowest-cost'
        ? 'lowestCost'
        : values.strategy === 'lowest-latency'
          ? 'lowestLatency'
          : 'priority',
    ),
    primarySupplierId: values.primarySupplierId,
    primaryModelId: values.primaryModel,
    backupSupplierId: values.backupSupplierId || null,
    backupModelId: values.backupModel || null,
    status: enumString<Schema['EntityStatus']>(values.enabled ? 'active' : 'inactive'),
  }
  return editing ? common : { ...common, modelId: values.modelId }
}

export function personalSupplierRequest(
  values: PersonalSupplierFormValues,
  editing = false,
): Schema['CreatePersonalSupplierRequest'] | Schema['UpdatePersonalSupplierRequest'] {
  const common = {
    name: values.name,
    endpoint: values.endpoint,
    authenticationMethod: values.authenticationMethod,
    region: editing ? values.region : values.region || 'personal',
    secret: values.credential || null,
    models: values.models.map((model) => ({
      modelId: model.modelId,
      displayName: model.modelId,
      price:
        model.inputPrice === null || model.outputPrice === null
          ? null
          : {
              inputPerMillionTokens: model.inputPrice,
              outputPerMillionTokens: model.outputPrice,
              cachedInputPerMillionTokens: model.cachedInputPrice,
              currency: model.currency,
            },
    })),
    dataPolicyAccepted: values.dataPolicyAccepted,
  }
  return editing
    ? { ...common, status: enumString<Schema['EntityStatus']>(values.enabled ? 'active' : 'inactive') }
    : { ...common, protocol: supplierProtocol(values.protocol) }
}

export function userStatusRequest(active: boolean): Schema['SetUserStatusRequest'] {
  return {
    status: enumString(active ? 'active' : 'disabled'),
    reason: active ? null : 'Disabled from administration console',
    confirmationToken: 'console-confirmed',
  }
}

export function modelStatusRequest(active: boolean): Schema['SetModelStatusRequest'] {
  return { status: enumString(active ? 'active' : 'inactive') }
}

export function deviceRevokeRequest(deviceId: string, sessionId: string): Schema['RevokeDeviceRequest'] {
  return { deviceId, sessionId, reason: 'Revoked from Anex web console' }
}

export function routePublishRequest(expectedVersion: number): Schema['PublishRouteRequest'] {
  return { expectedVersion, confirmationToken: 'console-confirmed', releaseNotes: 'Published from Anex route editor' }
}

export function routeDefinitionRequest(input: {
  name: string
  version: number
  nodes: DagNode[]
  edges: DagEdge[]
  reliability: RouteGraphView['reliability']
}): Schema['SaveRouteDefinitionRequest'] {
  const strategy = (value?: string) =>
    enumString<Schema['RouteStrategy']>(
      value === 'lowest-cost'
        ? 'lowestCost'
        : value === 'lowest-latency'
          ? 'lowestLatency'
          : value === 'weighted'
            ? 'weighted'
            : value === 'affinity'
              ? 'affinity'
              : 'priority',
    )
  return {
    name: input.name,
    expectedVersion: input.version,
    nodes: input.nodes
      .filter((node) => node.kind !== 'gateway')
      .map((node) => ({
        id: node.id,
        kind: enumString<Schema['RouteNodeKind']>(node.kind === 'model' ? 'modelEntry' : node.kind),
        name: node.label,
        modelId: node.modelId ?? null,
        supplierId: node.supplierId ?? null,
        strategy: node.kind === 'strategy' ? strategy(node.strategy) : null,
        priority: node.priority ?? null,
        position: null,
        configuration: node.configuration ?? null,
      })),
    edges: input.edges
      .filter((edge) => edge.source !== 'gateway' && edge.target !== 'gateway')
      .map((edge) => ({
        id: edge.id,
        fromNodeId: edge.source,
        toNodeId: edge.target,
        weight: edge.storedWeight ?? edge.weight ?? 1,
        priority: edge.priority ?? 0,
        failoverOrder: edge.failoverOrder ?? (edge.failover ? edge.priority ?? 1 : 0),
        conditions: edge.conditions?.map((condition) => ({
          kind: enumString<Schema['RouteConditionKind']>(condition.kind),
          operator: condition.operator,
          field: condition.field,
          value: condition.value,
          description: condition.description ?? null,
        })) ?? null,
      })),
    reliability: {
      maxRetries: input.reliability.retries,
      connectTimeoutMilliseconds: Math.round(input.reliability.connectionTimeout * 1000),
      firstTokenTimeoutMilliseconds: Math.round(input.reliability.firstTokenTimeout * 1000),
      idleTimeoutMilliseconds: Math.round(input.reliability.idleTimeout * 1000),
      totalTimeoutMilliseconds: Math.round(input.reliability.totalTimeout * 1000),
      circuitBreakerErrorRate: input.reliability.circuitBreaker / 100,
      circuitBreakerMinimumSamples: input.reliability.circuitBreakerMinimumSamples,
      healthCheckIntervalSeconds: input.reliability.healthCheckInterval,
      removeUnhealthyUpstreams: input.reliability.removeUnhealthyUpstreams,
      maxConcurrentRequests: input.reliability.maxConcurrentRequests,
      queueCapacity: input.reliability.queueCapacity,
      degradationOrder: input.reliability.degradationOrder,
    },
  }
}

export function routeSimulationRequest(
  values: SimulateRouteFormValues,
  routeDefinitionId: string,
  modelId: string,
  organizationId: string,
): Schema['RouteSimulationRequest'] {
  const requestTags: Record<string, string> = {}
  for (const tag of (values.tags ?? '')
    .split(',')
    .map((item) => item.trim())
    .filter(Boolean)) {
    const [key, value = 'true'] = tag.split(':')
    requestTags[key] = value
  }
  return { routeDefinitionId, modelId, orgNodeId: organizationId, requestTags, sessionId: null, modelVersion: null }
}

export function settingsRequest(
  values: SettingsFormValues,
  overrides?: {
    zeroDataRetentionPrecedence?: boolean
    internalBaseUrl?: string
    debugMode?: boolean
    notificationChannels?: string[]
    defaultRecipientEmployeeIds?: string[]
    vaultEnabled?: boolean
    credentialReference?: string
    observabilityEnabled?: boolean
    otlpEndpoint?: string | null
  },
): Schema['UpdateSystemSettingsRequest'] {
  return {
    runtime: {
      internalBaseUrl: overrides?.internalBaseUrl ?? import.meta.env.VITE_API_BASE_URL ?? 'http://127.0.0.1:5022',
      logLevel: values.logLevel,
      featureFlags: {},
      debugMode: overrides?.debugMode ?? false,
      operatingMode: enumString('normal'),
    },
    organizationSync: {
      source: values.syncSource,
      frequency: values.syncFrequency,
      scope: 'enterprise',
      authenticationMethod: 'bearer',
      credentialReference: null,
      retryPolicy: 'exponentialBackoff',
      conflictResolution: enumString('authoritativeSourceWins'),
      enabled: true,
    },
    security: {
      secretProtection: 'dataProtection',
      retention: {
        rawPromptRetention: values.promptRetention === 'none' ? 'none' : 'securityEvents',
        rawResponseRetention: values.promptRetention === 'none' ? 'none' : 'securityEvents',
        securityContextRetentionDays: values.securityRetentionDays,
        auditRetentionDays: values.auditRetentionDays,
        resourceContentRetentionDays: null,
        zeroDataRetentionPrecedence: overrides?.zeroDataRetentionPrecedence ?? true,
        legalHoldPrecedence: true,
      },
      accessTokenMinutes: values.accessTokenMinutes,
      refreshTokenHours: values.refreshTokenHours,
      defaultClassification: enumString('internal'),
    },
    notifications: {
      channels: (overrides?.notificationChannels ?? []).map((channel) => ({
        type: enumString<Schema['NotificationChannelType']>(
          channel === 'WeCom' ? 'weCom' : channel.toLowerCase(),
        ),
        enabled: true,
        configurationReference: 'deployment-secret',
        recipientEmployeeIds: overrides?.defaultRecipientEmployeeIds ?? [],
      })),
      defaultRecipientEmployeeIds: overrides?.defaultRecipientEmployeeIds ?? [],
    },
    observability: {
      enabled: overrides?.observabilityEnabled ?? false,
      otlpEndpoint: overrides?.otlpEndpoint ?? null,
      metricPushIntervalSeconds: 5,
    },
    keyManagement: {
      provider: overrides?.vaultEnabled ? 'external' : 'none',
      enabled: overrides?.vaultEnabled ?? false,
      credentialReference: overrides?.vaultEnabled ? overrides?.credentialReference ?? null : null,
      accessPolicy: null,
    },
    defaultCurrency: 'CNY',
    expectedVersion: 0,
  }
}

export function configPublishRequest(configVersionId: string, trafficPercent = 100): Schema['PublishConfigRequest'] {
  return {
    configVersionId,
    target: { organizationNodeIds: [], employeeIds: [], modelIds: [], trafficPercent },
    confirmationToken: 'console-confirmed',
    canaryDurationMinutes: 0,
  }
}

export function configRollbackRequest(releaseId: string, targetVersion: number): Schema['RollbackConfigRequest'] {
  return {
    releaseId,
    targetVersion,
    reason: 'Rolled back from Anex web console',
    confirmationToken: 'console-confirmed',
  }
}

export function securityPolicyRequest(input: {
  name: string
  type?: string
  classification?: string
  zeroDataRetention?: boolean
  allowedSupplierIds?: string[]
  blockedSupplierIds?: string[]
}): Schema['CreateSecurityPolicyRequest'] {
  const type = input.type ?? 'content'
  return {
    name: input.name,
    orgNodeIds: [],
    classification: enumString(input.classification ?? 'internal'),
    allowedSupplierIds: input.allowedSupplierIds ?? [],
    blockedSupplierIds: input.blockedSupplierIds ?? [],
    contentInspectionEnabled: type === 'content',
    promptInjectionProtectionEnabled: type === 'injection',
    sensitiveDataDetectionEnabled: type === 'content',
    toolCallControlEnabled: type === 'tool-control',
    outputComplianceEnabled: type === 'output-compliance',
    zeroDataRetention: input.zeroDataRetention ?? false,
    rules: [],
  }
}

export function legalHoldRequest(
  resourceType: string,
  resourceId: string,
  reason: string,
): Schema['CreateLegalHoldRequest'] {
  return { resourceType, resourceId, reason, confirmationToken: 'console-confirmed', expiresAt: null }
}

export function releaseLegalHoldRequest(holdId: string): Schema['ReleaseLegalHoldRequest'] {
  return { holdId, reason: 'Released from Anex web console', confirmationToken: 'console-confirmed' }
}

export function dataDeletionRequest(resourceIds: string[] = []): Schema['DataDeletionRequest'] {
  return {
    resourceType: 'security-context',
    resourceIds,
    reason: 'Verified deletion from Anex web console',
    confirmationToken: 'console-confirmed',
  }
}

export function complianceRequest(standard: string, period: string): Schema['ComplianceReportRequest'] {
  const year = period.slice(0, 4)
  const quarter = Number(period.slice(1, 2)) || 1
  const startMonth = (quarter - 1) * 3
  return {
    standard,
    periodStart: new Date(Date.UTC(Number(year), startMonth, 1)).toISOString(),
    periodEnd: new Date(Date.UTC(Number(year), startMonth + 3, 0)).toISOString(),
    orgNodeIds: [],
  }
}

export function apiKeyCreateRequest(input: {
  name: string
  scopes: string[]
  expiresAt?: string | null
  workloadIdentityId?: string | null
}): Schema['CreateApiKeyRequest'] {
  return {
    name: input.name,
    scopes: input.scopes,
    expiresAt: input.expiresAt ?? null,
    workloadIdentityId: input.workloadIdentityId ?? null,
  }
}

export function workloadRequest(input: {
  name: string
  owner: string
  organization: string
  quota: number
  auth?: string
}): Schema['CreateWorkloadIdentityRequest'] {
  return {
    name: input.name,
    ownerEmployeeId: input.owner,
    orgNodeId: input.organization,
    costAttributionNodeId: input.organization,
    authenticationMethods: [
      enumString<Schema['WorkloadAuthenticationMethod']>(
        input.auth === 'signed' ? 'signedRequest' : input.auth === 'token' ? 'shortLivedToken' : 'mutualTls',
      ),
    ],
    certificateThumbprints: [],
    quotaId: null,
  }
}

export function resourceRequest(input: {
  name: string
  id: string
  owner: string
  version: string
  description: string
  kind: string
  status?: string
  configuration?: Record<string, string>
}): Schema['CreateResourceRequest'] {
  const type = input.kind === 'mcp' ? 'mcpServer' : input.kind
  return {
    type: enumString(type),
    name: input.name,
    version: input.version,
    ownerEmployeeId: null,
    orgNodeId: input.owner,
    description: input.description,
    content: null,
    contentHash: null,
    configuration: input.configuration ?? null,
    status: enumString(input.status ?? 'draft'),
  }
}

export function rateLimitRequest(input: {
  name: string
  subjectId: string
  dimension: string
  limit: number
  window: string
}): Schema['CreateRateLimitRuleRequest'] {
  return {
    name: input.name,
    subjectType: 'employee',
    subjectId: input.subjectId,
    modelId: null,
    supplierId: null,
    requestsPerSecond: input.dimension === 'requests' ? input.limit : null,
    inputTokensPerMinute: input.dimension === 'tokens' ? input.limit : null,
    outputTokensPerMinute: null,
    maxConcurrentRequests: input.dimension === 'concurrency' ? input.limit : null,
    queuePolicy: input.window === 'concurrent' ? 'queue' : 'reject',
  }
}

export function modelTestRequest(model: string, prompt: string) {
  return { model, messages: [{ role: 'user', content: prompt }], stream: false }
}

export function portalTestRequest(protocol: string, model: string, prompt: string) {
  if (protocol === 'responses') {
    return { path: '/v1/responses', body: { model, input: prompt, stream: false } }
  }
  if (protocol === 'anthropic') {
    return {
      path: '/v1/messages',
      body: { model, max_tokens: 1024, messages: [{ role: 'user', content: prompt }], stream: false },
    }
  }
  return { path: '/v1/chat/completions', body: modelTestRequest(model, prompt) }
}

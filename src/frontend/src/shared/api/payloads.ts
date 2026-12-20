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

import type { components } from '../api-schema'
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
} from '../forms/schemas'

type Schema = components['schemas']

const enumString = <T>(value: string) => value as unknown as T

export function supplierRequest(values: SupplierFormValues): Schema['CreateSupplierRequest'] {
  return {
    name: values.name,
    protocol: enumString(
      values.protocol === 'openai'
        ? 'openAiChatCompletions'
        : values.protocol === 'openai-responses'
          ? 'openAiResponses'
          : 'anthropicMessages',
    ),
    endpoint: values.endpoint,
    region: values.region,
    authenticationMethod: enumString(values.credential ? 'apiKeyHeader' : 'bearerToken'),
    credentialReference: values.credential || null,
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
    code: null,
    managerEmployeeId: values.owner || null,
    sortOrder: 0,
    inheritancePolicy: null,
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
  modelId: string,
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
  return editing ? common : { ...common, modelId }
}

export function personalSupplierRequest(
  values: PersonalSupplierFormValues,
  editing = false,
): Schema['CreatePersonalSupplierRequest'] | Schema['UpdatePersonalSupplierRequest'] {
  const common = {
    name: values.name,
    protocol: enumString<Schema['ModelProtocol']>(
      values.protocol === 'anthropic' ? 'anthropicMessages' : 'openAiChatCompletions',
    ),
    endpoint: values.endpoint,
    authenticationMethod: enumString<Schema['SupplierAuthenticationMethod']>('apiKeyHeader'),
    region: values.region || null,
    secret: values.credential || null,
    models: values.models.map((modelId) => ({
      modelId,
      displayName: modelId,
      price: null as Schema['PersonalSupplierModel']['price'],
    })),
    dataPolicyAccepted: values.dataPolicyAccepted,
  }
  return editing
    ? { ...common, status: enumString<Schema['EntityStatus']>(values.enabled ? 'active' : 'inactive') }
    : common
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

export function deviceRevokeRequest(deviceId: string): Schema['RevokeDeviceRequest'] {
  return { deviceId, sessionId: null, reason: 'Revoked from Anex web console' }
}

export function routePublishRequest(expectedVersion: number): Schema['PublishRouteRequest'] {
  return { expectedVersion, confirmationToken: 'console-confirmed', releaseNotes: 'Published from Anex route editor' }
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

export function settingsRequest(values: SettingsFormValues): Schema['UpdateSystemSettingsRequest'] {
  return {
    runtime: {
      internalBaseUrl: import.meta.env.VITE_API_BASE_URL ?? 'http://127.0.0.1:5022',
      logLevel: values.logLevel,
      featureFlags: {},
      debugMode: false,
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
        zeroDataRetentionPrecedence: true,
        legalHoldPrecedence: true,
      },
      accessTokenMinutes: values.accessTokenMinutes,
      refreshTokenHours: values.refreshTokenHours,
      defaultClassification: enumString('internal'),
    },
    notifications: { channels: [], defaultRecipientEmployeeIds: [] },
    observability: { enabled: false, otlpEndpoint: null, metricPushIntervalSeconds: 5 },
    keyManagement: { provider: 'none', enabled: false, credentialReference: null, accessPolicy: null },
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
  classification?: string
  zeroDataRetention?: boolean
}): Schema['CreateSecurityPolicyRequest'] {
  return {
    name: input.name,
    orgNodeIds: [],
    classification: enumString(input.classification ?? 'internal'),
    allowedSupplierIds: [],
    blockedSupplierIds: [],
    contentInspectionEnabled: true,
    promptInjectionProtectionEnabled: true,
    sensitiveDataDetectionEnabled: true,
    toolCallControlEnabled: true,
    outputComplianceEnabled: true,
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

export function workloadRequest(input: {
  name: string
  owner: string
  organization: string
  quota: number
}): Schema['CreateWorkloadIdentityRequest'] {
  return {
    name: input.name,
    ownerEmployeeId: input.owner,
    orgNodeId: input.organization,
    costAttributionNodeId: input.organization,
    authenticationMethods: [enumString('mutualTls')],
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
    configuration: null,
    status: enumString('draft'),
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

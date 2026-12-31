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
// Modified for organization and user CRUD (2026-12-23).
// Modified to configure personal supplier model pricing including cached input prices (2026-12-25).
// Modified to distinguish catalog model IDs from personal offer names (2026-12-31).
// Modified to validate personal supplier authentication and distinct priced offers (2026-12-31).
// Modified to preserve the absence of a configured supplier region (2026-12-31).

import { z } from 'zod'

export const loginChoiceSchema = z.object({
  destination: z.enum(['admin', 'employee']),
})

export const supplierSchema = z.object({
  name: z.string().trim().min(2, 'Enter a supplier name.').max(80),
  protocol: z.enum(['openai', 'openai-responses', 'anthropic']),
  endpoint: z.string().url('Enter a valid HTTPS endpoint.'),
  region: z.string().trim().min(1, 'Enter a region.'),
  credential: z.union([z.string().min(8, 'Enter at least 8 characters.'), z.literal('')]).optional(),
})

export const personalSupplierModelSchema = z
  .object({
    modelId: z.string().trim().min(1, 'Enter a model ID.'),
    inputPrice: z.number().nonnegative().nullable(),
    outputPrice: z.number().nonnegative().nullable(),
    cachedInputPrice: z.number().nonnegative().nullable(),
    currency: z.string().trim().toUpperCase().regex(/^[A-Z]{3}$/, 'Use a three-letter currency code.'),
  })
  .superRefine((model, context) => {
    if ((model.inputPrice === null) !== (model.outputPrice === null)) {
      context.addIssue({ code: 'custom', path: ['outputPrice'], message: 'Enter both input and output prices.' })
    }
    if (model.cachedInputPrice !== null && model.inputPrice === null) {
      context.addIssue({
        code: 'custom',
        path: ['cachedInputPrice'],
        message: 'Enter input and output prices before a cached price.',
      })
    }
  })

export const personalSupplierSchema = supplierSchema
  .extend({
    endpoint: z.string().trim().url('Enter a valid endpoint.').regex(/^https?:\/\//i, 'Use an HTTP or HTTPS endpoint.'),
    authenticationMethod: z.enum(['apiKeyHeader', 'bearerToken', 'mtls', 'signedRequest', 'none']),
    region: z.string().trim().nullable(),
    models: z.array(personalSupplierModelSchema).min(1, 'Add at least one model.'),
    dataPolicyAccepted: z.boolean().refine((value) => value, 'Confirm the data-use policy before saving.'),
    enabled: z.boolean(),
  })
  .superRefine(({ models }, context) => {
    const ids = new Set<string>()
    models.forEach(({ modelId }, index) => {
      const normalized = modelId.toLowerCase()
      if (ids.has(normalized)) {
        context.addIssue({ code: 'custom', path: ['models', index, 'modelId'], message: 'Model IDs must be unique.' })
      }
      ids.add(normalized)
    })
  })

export const personalSupplierCreateSchema = personalSupplierSchema.refine(
  ({ credential }) => Boolean(credential?.trim()),
  { path: ['credential'], message: 'Enter a supplier credential.' },
)

export const personalRouteSchema = z
  .object({
    name: z.string().trim().min(2, 'Enter a route name.').max(80),
    modelId: z.string().min(1, 'Choose a model.'),
    strategy: z.enum(['priority', 'lowest-cost', 'lowest-latency']),
    primarySupplierId: z.string().min(1, 'Choose a primary supplier.'),
    primaryModel: z.string().min(1, 'Choose the primary upstream model.'),
    backupSupplierId: z.string().optional(),
    backupModel: z.string().optional(),
    enabled: z.boolean(),
  })
  .superRefine((route, context) => {
    if (route.backupSupplierId && !route.backupModel) {
      context.addIssue({ code: 'custom', path: ['backupModel'], message: 'Choose a backup model.' })
    }
    if (!route.backupSupplierId && route.backupModel) {
      context.addIssue({ code: 'custom', path: ['backupSupplierId'], message: 'Choose a backup supplier.' })
    }
  })

export const organizationSchema = z.object({
  name: z.string().trim().min(2, 'Enter an organization name.').max(100),
  code: z
    .string()
    .trim()
    .max(64, 'Use 64 characters or fewer.')
    .regex(/^[A-Za-z0-9_-]*$/, 'Use letters, numbers, hyphens or underscores.')
    .optional(),
  parentId: z.string().optional(),
  managerEmployeeId: z.string().optional(),
  sortOrder: z.number().int().min(0, 'Sort order must be zero or greater.').max(100000),
  active: z.boolean(),
})

export const userSchema = z.object({
  displayName: z.string().trim().min(2, 'Enter a display name.').max(100),
  email: z.string().trim().min(1, 'Enter an email address.').email('Enter a valid email address.'),
  orgNodeId: z.string().min(1, 'Choose an organization.'),
  roleIds: z.array(z.string()).min(1, 'Choose at least one role.'),
  active: z.boolean(),
})

export const budgetSchema = z.object({
  organization: z.string().min(1, 'Choose an organization.'),
  amount: z.number().positive('Budget must be greater than zero.'),
  currency: z.enum(['CNY', 'USD', 'EUR']),
  warningThreshold: z.number().min(1).max(100),
})

export const quotaSchema = z.object({
  scope: z.string().trim().min(1, 'Enter a quota scope.'),
  dimension: z.enum(['requests', 'tokens', 'concurrency', 'calls']),
  limit: z.number().int().positive('Limit must be a positive integer.'),
  period: z.enum(['hour', 'day', 'week', 'month']),
  overagePolicy: z.enum(['reject', 'queue', 'degrade', 'read-only', 'notify-and-allow']),
})

export const alertRuleSchema = z.object({
  name: z.string().trim().min(2, 'Enter a rule name.'),
  category: z.enum(['runtime', 'cost', 'security', 'model']),
  metric: z.string().min(1, 'Choose a metric.'),
  threshold: z.number().nonnegative(),
  durationMinutes: z.number().int().nonnegative(),
  severity: z.enum(['info', 'warning', 'critical']),
  channels: z.array(z.string()).min(1, 'Choose at least one channel.'),
})

export const settingsSchema = z.object({
  environment: z.string().min(1),
  logLevel: z.enum(['Verbose', 'Debug', 'Information', 'Warning', 'Error']),
  syncSource: z.string().min(1),
  syncFrequency: z.string().min(1),
  promptRetention: z.enum(['none', 'security-events']),
  securityRetentionDays: z.number().int().min(1).max(3650),
  auditRetentionDays: z.number().int().min(30).max(3650),
  accessTokenMinutes: z.number().int().min(5).max(60),
  refreshTokenHours: z.number().int().min(1).max(168),
})

export const simulateRouteSchema = z.object({
  model: z.string().min(1, 'Choose a model.'),
  organization: z.string().min(1, 'Choose an organization.'),
  tags: z.string().optional(),
})

export const modelSchema = z.object({
  name: z.string().trim().min(2, 'Enter a model name.').max(80),
  code: z.string().trim().min(2, 'Enter a model code.').max(100),
  supplierId: z.string().min(1, 'Choose a supplier.'),
  protocol: z.enum(['openai', 'openai-responses', 'anthropic']),
  contextLength: z.number().int().positive(),
  capabilities: z.array(z.string()).min(1),
  inputPrice: z.number().nonnegative(),
  outputPrice: z.number().nonnegative(),
  currency: z.enum(['CNY', 'USD', 'EUR']),
  status: z.enum(['active', 'maintenance', 'disabled']),
})

export const supplierModelSchema = supplierSchema
  .omit({ protocol: true })
  .extend({
    supplierProtocol: supplierSchema.shape.protocol,
    modelName: modelSchema.shape.name,
  })
  .extend(modelSchema.omit({ supplierId: true, name: true }).shape)

export type SupplierFormValues = z.infer<typeof supplierSchema>
export type SupplierModelFormValues = z.infer<typeof supplierModelSchema>
export type ModelFormValues = z.infer<typeof modelSchema>
export type PersonalSupplierFormValues = z.infer<typeof personalSupplierSchema>
export type PersonalRouteFormValues = z.infer<typeof personalRouteSchema>
export type OrganizationFormValues = z.infer<typeof organizationSchema>
export type UserFormValues = z.infer<typeof userSchema>
export type BudgetFormValues = z.infer<typeof budgetSchema>
export type QuotaFormValues = z.infer<typeof quotaSchema>
export type AlertRuleFormValues = z.infer<typeof alertRuleSchema>
export type SettingsFormValues = z.infer<typeof settingsSchema>
export type SimulateRouteFormValues = z.infer<typeof simulateRouteSchema>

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
// Modified to preserve personal supplier configuration and identify affected routes (2026-12-31).
// Modified to keep unset regions and match model IDs case-insensitively (2026-12-31).

import type { PersonalRouteView, PersonalSupplierView } from '../shared/api/view-models'
import type { PersonalSupplierFormValues } from '../shared/forms/schemas'

export const supplierProtocolLabels: Record<PersonalSupplierView['protocol'], string> = {
  openai: 'OpenAI compatible',
  'openai-responses': 'OpenAI Responses',
  anthropic: 'Anthropic Messages',
}

export const authenticationLabels: Record<NonNullable<PersonalSupplierView['authenticationMethod']>, string> = {
  apiKeyHeader: 'API key header',
  bearerToken: 'Bearer token',
  mtls: 'mTLS',
  signedRequest: 'Signed request',
  none: 'None',
}

export const emptySupplierModel: PersonalSupplierFormValues['models'][number] = {
  modelId: '', inputPrice: null, outputPrice: null, cachedInputPrice: null, currency: 'CNY',
}

export function personalSupplierValues(supplier?: PersonalSupplierView): PersonalSupplierFormValues {
  if (!supplier) {
    return {
      name: '', protocol: 'openai', endpoint: '', authenticationMethod: 'apiKeyHeader', region: 'personal', credential: '',
      models: [{ ...emptySupplierModel }], dataPolicyAccepted: false, enabled: true,
    }
  }
  if (supplier.kind !== 'personal' || !supplier.endpoint || !supplier.authenticationMethod || !supplier.modelPricing) {
    throw new Error('Incomplete personal supplier configuration.')
  }
  const prices = new Map(supplier.modelPricing.map((price) => [price.modelId, price]))
  return {
    name: supplier.name,
    protocol: supplier.protocol,
    endpoint: supplier.endpoint,
    authenticationMethod: supplier.authenticationMethod,
    region: supplier.region ?? null,
    credential: '',
    models: supplier.models.map((modelId) => {
      const price = prices.get(modelId)
      return {
        modelId,
        inputPrice: price?.inputPrice ?? null,
        outputPrice: price?.outputPrice ?? null,
        cachedInputPrice: price?.cachedInputPrice ?? null,
        currency: price?.currency ?? 'CNY',
      }
    }),
    dataPolicyAccepted: supplier.dataPolicyAccepted,
    enabled: supplier.status === 'active',
  }
}

export function affectedSupplierRoutes(routes: PersonalRouteView[], supplierId: string, retainedModels?: string[]) {
  const retained = retainedModels && new Set(retainedModels.map((model) => model.trim().toLowerCase()))
  const removed = (model: string) => !retained?.has(model.trim().toLowerCase())
  return routes.filter((route) => route.status === 'active' && (
    (route.primarySupplierId === supplierId && removed(route.primaryModel)) ||
    (route.backupSupplierId === supplierId && removed(route.backupModel))
  ))
}

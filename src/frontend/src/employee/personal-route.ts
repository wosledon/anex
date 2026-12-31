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
// Modified to resolve legacy personal routes by authorized code and compatible protocol (2026-12-31).

import type { PersonalRouteFormValues } from '../shared/forms/schemas'
import type { EmployeeModelView, PersonalRouteView, PersonalSupplierView } from '../shared/api/view-models'

export const strategyLabels: Record<PersonalRouteView['strategy'], string> = {
  priority: 'Priority failover',
  'lowest-cost': 'Lowest cost',
  'lowest-latency': 'Lowest latency',
}

export function availableRouteSuppliers(suppliers: PersonalSupplierView[], model?: EmployeeModelView) {
  return suppliers.filter((supplier) =>
    supplier.status === 'active' && supplier.dataPolicyAccepted && supplier.models.length > 0 &&
    (!model?.protocol || supplier.protocol === model.protocol),
  )
}

export function routeModel(route: PersonalRouteView | undefined, models: EmployeeModelView[], suppliers: PersonalSupplierView[]) {
  if (!route) return undefined
  const bound = models.find((model) => model.id === route.modelId)
  if (bound) return bound
  if (route.modelId !== route.modelCode) return undefined
  const primary = suppliers.find((supplier) => supplier.id === route.primarySupplierId)
  return models.find((model) => model.code === route.modelCode && (!model.protocol || model.protocol === primary?.protocol))
}

export function newRouteValues(model?: EmployeeModelView, suppliers: PersonalSupplierView[] = []): PersonalRouteFormValues {
  const available = availableRouteSuppliers(suppliers, model)
  const primary = available.find((supplier) => supplier.kind === 'enterprise-default') ?? available[0]
  return {
    name: model?.name ?? '',
    modelId: model?.id ?? '',
    strategy: 'priority',
    primarySupplierId: primary?.id ?? '',
    primaryModel: primary?.models.length === 1 ? primary.models[0] : '',
    backupSupplierId: '',
    backupModel: '',
    enabled: true,
  }
}

export function existingRouteValues(route: PersonalRouteView, enabled = route.status === 'active'): PersonalRouteFormValues {
  return {
    name: route.name,
    modelId: route.modelId,
    strategy: route.strategy,
    primarySupplierId: route.primarySupplierId,
    primaryModel: route.primaryModel,
    backupSupplierId: route.backupSupplierId ?? '',
    backupModel: route.backupModel,
    enabled,
  }
}

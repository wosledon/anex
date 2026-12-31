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

import { describe, expect, it } from 'vitest'
import { getMockResponse } from '../shared/api/mock-data'
import type { EmployeeModelView, PersonalRouteView, PersonalSupplierView, QueryPage } from '../shared/api/view-models'
import { existingRouteValues, newRouteValues, routeModel } from './personal-route'

const models = getMockResponse<QueryPage<EmployeeModelView>>('/api/v1/me/models').items
const suppliers = getMockResponse<QueryPage<PersonalSupplierView>>('/api/v1/me/suppliers').items
const routes = getMockResponse<QueryPage<PersonalRouteView>>('/api/v1/me/routes').items

describe('personal route defaults', () => {
  it('skips disabled, unconfirmed, empty and incompatible default suppliers', () => {
    const model = { ...models[0], protocol: 'openai' as const }
    const candidates: PersonalSupplierView[] = [
      { ...suppliers[0], id: 'stopped', status: 'stopped' },
      { ...suppliers[0], id: 'unconfirmed', dataPolicyAccepted: false },
      { ...suppliers[0], id: 'empty', models: [] },
      suppliers[0],
      { ...suppliers[1], protocol: 'openai', models: ['only-offer'] },
    ]
    expect(newRouteValues(model, candidates)).toMatchObject({
      modelId: model.id,
      primarySupplierId: candidates[4].id,
      primaryModel: 'only-offer',
    })
    expect(newRouteValues(model, candidates.slice(0, -1))).toMatchObject({ primarySupplierId: '', primaryModel: '' })
  })

  it('resolves legacy codes by protocol without substituting a different model for a missing binding', () => {
    const model = models[1]
    const legacy = { ...routes[0], modelId: model.code, modelCode: model.code }
    const candidates = [{ ...model, id: 'other', protocol: 'openai' as const }, model]
    expect(routeModel(legacy, candidates, suppliers)?.id).toBe(model.id)
    expect(routeModel({ ...legacy, modelId: 'revoked-binding' }, candidates, suppliers)).toBeUndefined()
    expect(routeModel(legacy, candidates.slice(0, 1), suppliers)).toBeUndefined()
  })

  it('preserves supplier identity when display names collide during status changes', () => {
    const route = { ...routes[1], backupSupplier: routes[1].primarySupplier }
    expect(existingRouteValues(route, false)).toMatchObject({
      primarySupplierId: 'ps-1', backupSupplierId: 'ps-default', enabled: false,
      primaryModel: 'deepseek-r1', backupModel: 'meridian-reason',
    })
  })
})

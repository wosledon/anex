// Copyright 2026 Anex contributors
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
// Modified to cover localized and missing employee quotas (2026-12-31).

import { describe, expect, it } from 'vitest'
import type { QuotaView } from '../shared/api/view-models'
import { personalQuotaSummary } from './personal-quota'

const requests: QuotaView = {
  id: 'requests', subjectType: 'employee', scope: '个人配额', dimension: 'requests', used: 40, total: 50,
  period: 'Monthly', status: 'near-limit', overagePolicy: 'reject',
}
const organization = { ...requests, id: 'organization', subjectType: 'organization', dimension: 'tokens' as const, used: 5 }

describe('employee quota summary', () => {
  it('prefers personal tokens regardless of ordering or locale', () => {
    const tokens = { ...requests, id: 'tokens', dimension: 'tokens' as const, used: 10 }
    expect(personalQuotaSummary([organization, requests, tokens])).toMatchObject({
      primary: { id: 'tokens' }, unit: 'tokens', remaining: 80,
    })
  })

  it('uses requests with the correct unit and never reports negative remaining quota', () => {
    expect(personalQuotaSummary([organization, requests])).toMatchObject({ unit: 'requests', remaining: 20 })
    expect(personalQuotaSummary([{ ...requests, used: 60 }]).remaining).toBe(0)
  })

  it('does not invent an allowance when only organization or unconfigured quotas exist', () => {
    expect(personalQuotaSummary([organization, { ...requests, total: 0 }])).toMatchObject({ primary: undefined, remaining: undefined })
  })
})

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
// Modified to distinguish personal quota units independently of interface locale (2026-12-31).

import type { QuotaView } from '../shared/api/view-models'

export function personalQuotaSummary(quotas: QuotaView[]) {
  const personal = quotas.filter((quota) => quota.subjectType === 'employee' ||
    (!quota.subjectType && ['Personal tokens', 'Personal requests'].includes(quota.scope)))
  const available = personal.filter((quota) => quota.total > 0 && (quota.dimension === 'tokens' || quota.dimension === 'requests'))
  const primary = available.find((quota) => quota.dimension === 'tokens') ?? available.find((quota) => quota.dimension === 'requests')
  const remaining = primary ? Math.max(0, 100 - primary.used / primary.total * 100) : undefined
  return { personal, primary, remaining, unit: primary?.dimension }
}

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
import { adminNavigation, employeeNavigation, findNavigationItem, flattenNavigation } from './navigation'

describe('navigation structure', () => {
  it.each([
    { name: 'admin', sections: adminNavigation },
    { name: 'employee', sections: employeeNavigation },
  ])('exposes $name grouped pages only as leaf entries', ({ sections }) => {
    for (const section of sections) {
      for (const item of section.items) {
        if (!item.children?.length) continue
        expect(item.path).toBe(item.children[0].path)
        expect(flattenNavigation([{ label: section.label, items: [item] }])).toEqual(item.children)
        expect(findNavigationItem([{ label: section.label, items: [item] }], item.path)).toEqual(item.children[0])
      }
    }
  })
})

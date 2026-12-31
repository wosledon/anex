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
// Modified to test permission filtering and model center return context (2026-12-31).

import { describe, expect, it } from 'vitest'
import { adminNavigation, employeeNavigation, findNavigationItem, flattenNavigation, navigationState, visibleNavigation } from './navigation'
import { demoEmployee, permissionsFromBackend } from './permissions'

describe('navigation structure', () => {
  it('only offers pages permitted by both the parent and the leaf', () => {
    const user = { ...demoEmployee, permissions: permissionsFromBackend(['call:read', 'supplier:read']) }
    const sections = visibleNavigation(adminNavigation, user)
    expect(flattenNavigation(sections).map((item) => item.path)).toEqual(['/admin', '/admin/calls', '/admin/suppliers'])
    expect(flattenNavigation(visibleNavigation(adminNavigation, demoEmployee))).toEqual([])
  })

  it('keeps the selected personal route when searching for the model center', () => {
    const location = { pathname: '/employee/routing', search: '?route=route%2F1' }
    expect(navigationState('/employee/models', location)).toEqual({ from: '/employee/routing?route=route%2F1' })
    expect(navigationState('/employee/models?model=1', location)).toBeUndefined()
    expect(navigationState('/employee/models', { pathname: '/employee', search: '' })).toBeUndefined()
  })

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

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
// Modified to share hierarchy and destination rules between organization views and mock data (2026-12-31).

import type { OrganizationView } from './api/view-models'

export function displayOrganizationCode(code?: string) {
  return code && !/^[a-f\d]{32}$/i.test(code) ? code : undefined
}

export function sortOrganizations(items: OrganizationView[]) {
  return [...items].sort((left, right) => left.sortOrder - right.sortOrder || left.name.localeCompare(right.name))
}

export function collectDescendants(items: OrganizationView[], rootId: string) {
  const children = new Map<string, string[]>()
  for (const item of items) {
    if (!item.parentId) continue
    const siblings = children.get(item.parentId) ?? []
    siblings.push(item.id)
    children.set(item.parentId, siblings)
  }
  const ids = new Set([rootId])
  for (const id of ids) {
    for (const child of children.get(id) ?? []) ids.add(child)
  }
  return ids
}

export function flattenTree(items: OrganizationView[]) {
  const ids = new Set(items.map((item) => item.id))
  const children = new Map<string, OrganizationView[]>()
  for (const item of items) {
    if (!item.parentId) continue
    const siblings = children.get(item.parentId) ?? []
    siblings.push(item)
    children.set(item.parentId, siblings)
  }
  const roots = sortOrganizations(items.filter((item) => !item.parentId || !ids.has(item.parentId)))
  const result: { organization: OrganizationView; depth: number }[] = []
  const visit = (organization: OrganizationView, depth: number) => {
    result.push({ organization, depth })
    for (const child of sortOrganizations(children.get(organization.id) ?? [])) visit(child, depth + 1)
  }
  roots.forEach((root) => visit(root, 0))
  return result
}

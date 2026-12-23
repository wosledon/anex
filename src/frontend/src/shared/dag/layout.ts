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
// Modified for the mind-map routing hierarchy (2026-12-23).

import type { DagEdge, DagNode } from '../api/view-models'

export type PositionedNode = DagNode & { x: number; y: number; rank: number }
export type DagLayout = { nodes: PositionedNode[]; width: number; height: number }
export type DagValidationIssue = {
  type: 'cycle' | 'reference' | 'weight' | 'empty' | 'hierarchy' | 'duplicate' | 'structure'
  message: string
}

const nodeWidth = 218
const nodeHeight = 78
const columnGap = 92
const rowGap = 30
const padding = 34

export function layoutDag(nodes: DagNode[], edges: DagEdge[]): DagLayout {
  const nodeIds = new Set(nodes.map((node) => node.id))
  const incoming = new Map(nodes.map((node) => [node.id, 0]))
  const outgoing = new Map<string, string[]>()
  const hasIncoming = new Set<string>()
  for (const edge of edges) {
    if (!nodeIds.has(edge.source) || !nodeIds.has(edge.target)) continue
    incoming.set(edge.target, (incoming.get(edge.target) ?? 0) + 1)
    hasIncoming.add(edge.target)
    const children = outgoing.get(edge.source) ?? []
    if (!children.includes(edge.target)) children.push(edge.target)
    outgoing.set(edge.source, children)
  }
  const queue = nodes.filter((node) => (incoming.get(node.id) ?? 0) === 0).map((node) => node.id)
  const ranks = new Map<string, number>(queue.map((id) => [id, 0]))
  for (let index = 0; index < queue.length; index += 1) {
    const source = queue[index]
    for (const target of outgoing.get(source) ?? []) {
      ranks.set(target, Math.max(ranks.get(target) ?? 0, (ranks.get(source) ?? 0) + 1))
      const remaining = (incoming.get(target) ?? 1) - 1
      incoming.set(target, remaining)
      if (remaining === 0) queue.push(target)
    }
  }
  const maxRank = Math.max(0, ...nodes.map((node) => ranks.get(node.id) ?? 0))
  const positioned = new Map<string, PositionedNode>()
  const visited = new Set<string>()
  let cursorY = padding
  const rowStep = nodeHeight + rowGap
  const place = (id: string): { top: number; bottom: number } => {
    const existing = positioned.get(id)
    if (existing) return { top: existing.y, bottom: existing.y + nodeHeight }
    const node = nodes.find((item) => item.id === id)
    if (!node) return { top: cursorY, bottom: cursorY + nodeHeight }
    visited.add(id)
    const rank = ranks.get(id) ?? 0
    const children = (outgoing.get(id) ?? []).filter((child) => !visited.has(child) && !positioned.has(child))
    if (children.length === 0) {
      const y = cursorY
      cursorY += rowStep
      positioned.set(id, { ...node, rank, x: padding + rank * (nodeWidth + columnGap), y })
      return { top: y, bottom: y + nodeHeight }
    }
    const ranges = children.map((child) => place(child))
    const top = ranges[0].top
    const bottom = ranges[ranges.length - 1].bottom
    const y = (top + bottom) / 2 - nodeHeight / 2
    positioned.set(id, { ...node, rank, x: padding + rank * (nodeWidth + columnGap), y })
    return { top: Math.min(top, y), bottom: Math.max(bottom, y + nodeHeight) }
  }
  const roots = nodes.filter((node) => !hasIncoming.has(node.id))
  for (const root of roots) place(root.id)
  for (const node of nodes) {
    if (!positioned.has(node.id)) place(node.id)
  }
  const maxRows = Math.max(1, Math.round((cursorY - padding + rowGap) / rowStep))
  return {
    nodes: nodes.map((node) => positioned.get(node.id) ?? { ...node, rank: 0, x: padding, y: padding }),
    width: padding * 2 + (maxRank + 1) * nodeWidth + maxRank * columnGap,
    height: padding * 2 + maxRows * nodeHeight + (maxRows - 1) * rowGap,
  }
}

export function validateDag(nodes: DagNode[], edges: DagEdge[]): DagValidationIssue[] {
  const issues: DagValidationIssue[] = []
  if (nodes.length === 0) issues.push({ type: 'empty', message: 'Add at least one node before publishing.' })
  const ids = new Set(nodes.map((node) => node.id))
  for (const edge of edges) {
    if (!ids.has(edge.source) || !ids.has(edge.target))
      issues.push({ type: 'reference', message: `Edge ${edge.id} references a missing node.` })
    if (edge.weight !== undefined && (edge.weight < 0 || edge.weight > 100))
      issues.push({ type: 'weight', message: `Edge ${edge.id} has an invalid weight.` })
  }
  const visiting = new Set<string>()
  const visited = new Set<string>()
  const visit = (id: string): boolean => {
    if (visiting.has(id)) return true
    if (visited.has(id)) return false
    visiting.add(id)
    for (const edge of edges.filter((item) => item.source === id)) {
      if (ids.has(edge.target) && visit(edge.target)) return true
    }
    visiting.delete(id)
    visited.add(id)
    return false
  }
  for (const node of nodes) {
    if (visit(node.id)) {
      issues.push({ type: 'cycle', message: `Cycle detected at node ${node.id}.` })
      break
    }
  }
  return issues
}

export function validateRoutingDag(nodes: DagNode[], edges: DagEdge[]): DagValidationIssue[] {
  const issues = validateDag(nodes, edges)
  if (nodes.length === 0) return issues
  const ids = new Set(nodes.map((node) => node.id))
  const byId = new Map(nodes.map((node) => [node.id, node]))
  const incoming = new Map<string, string[]>()
  const outgoing = new Map<string, string[]>()
  for (const edge of edges) {
    if (!ids.has(edge.source) || !ids.has(edge.target)) continue
    incoming.set(edge.target, [...(incoming.get(edge.target) ?? []), edge.source])
    outgoing.set(edge.source, [...(outgoing.get(edge.source) ?? []), edge.target])
  }
  const gateway = nodes.find((node) => node.kind === 'gateway')
  if (!gateway) {
    issues.push({ type: 'structure', message: 'The graph needs an Anex Gateway root node.' })
  } else if ((incoming.get(gateway.id) ?? []).length > 0) {
    issues.push({ type: 'hierarchy', message: 'Anex Gateway must be the root node.' })
  }
  const models = nodes.filter((node) => node.kind === 'model')
  if (models.length === 0) {
    issues.push({ type: 'structure', message: 'Add at least one public model under Anex Gateway.' })
  }
  const seenNames = new Set<string>()
  for (const model of models) {
    const key = model.label.trim().toLowerCase()
    if (!key) {
      issues.push({ type: 'hierarchy', message: 'Every public model needs a name.' })
    } else if (seenNames.has(key)) {
      issues.push({ type: 'duplicate', message: `Duplicate public model name: ${model.label}.` })
    } else {
      seenNames.add(key)
    }
    if (gateway && !(incoming.get(model.id) ?? []).includes(gateway.id)) {
      issues.push({
        type: 'hierarchy',
        message: `Public model ${model.label} must be connected to Anex Gateway.`,
      })
    }
    const hasStrategy = (outgoing.get(model.id) ?? []).some((id) => byId.get(id)?.kind === 'strategy')
    if (!hasStrategy) {
      issues.push({
        type: 'hierarchy',
        message: `Public model ${model.label} needs at least one routing node.`,
      })
    }
  }
  for (const node of nodes) {
    if (node.kind === 'gateway' || node.kind === 'model') continue
    const parents = (incoming.get(node.id) ?? []).map((id) => byId.get(id)).filter(Boolean) as DagNode[]
    const children = (outgoing.get(node.id) ?? []).map((id) => byId.get(id)).filter(Boolean) as DagNode[]
    if (node.kind === 'strategy') {
      if (!parents.some((parent) => parent.kind === 'model')) {
        issues.push({
          type: 'hierarchy',
          message: `Routing node ${node.label} must be attached to a public model.`,
        })
      }
      if (!children.some((child) => child.kind === 'supplier')) {
        issues.push({
          type: 'hierarchy',
          message: `Routing node ${node.label} needs at least one supplier + model target.`,
        })
      }
    }
    if (node.kind === 'supplier') {
      if (!parents.some((parent) => parent.kind === 'strategy')) {
        issues.push({
          type: 'hierarchy',
          message: `Supplier + model ${node.label} must be attached to a routing node.`,
        })
      }
      if (!node.supplierId || !node.modelId) {
        issues.push({
          type: 'hierarchy',
          message: `Supplier + model ${node.label} needs a configured supplier and model.`,
        })
      }
      if (children.length > 0) {
        issues.push({
          type: 'hierarchy',
          message: `Supplier + model ${node.label} cannot have child nodes.`,
        })
      }
    }
  }
  return issues
}

export function personalRouteGraph(nodes: DagNode[], edges: DagEdge[], model: DagNode): DagLayout {
  const withoutRanks = nodes.filter((node) => node.id !== model.id)
  return layoutDag([model, ...withoutRanks], edges)
}

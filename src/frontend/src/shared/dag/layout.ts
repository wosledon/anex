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

import type { DagEdge, DagNode } from '../api/view-models'

export type PositionedNode = DagNode & { x: number; y: number; rank: number }
export type DagLayout = { nodes: PositionedNode[]; width: number; height: number }
export type DagValidationIssue = { type: 'cycle' | 'reference' | 'weight' | 'empty'; message: string }

const nodeWidth = 218
const nodeHeight = 78
const columnGap = 92
const rowGap = 30
const padding = 34

export function layoutDag(nodes: DagNode[], edges: DagEdge[]): DagLayout {
  const nodeIds = new Set(nodes.map((node) => node.id))
  const incoming = new Map(nodes.map((node) => [node.id, 0]))
  const outgoing = new Map<string, string[]>()
  for (const edge of edges) {
    if (!nodeIds.has(edge.source) || !nodeIds.has(edge.target)) continue
    incoming.set(edge.target, (incoming.get(edge.target) ?? 0) + 1)
    outgoing.set(edge.source, [...(outgoing.get(edge.source) ?? []), edge.target])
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
  const rankBuckets = new Map<number, DagNode[]>()
  for (const node of nodes) {
    const rank = ranks.get(node.id) ?? 0
    rankBuckets.set(rank, [...(rankBuckets.get(rank) ?? []), node])
  }
  const maxRank = Math.max(0, ...rankBuckets.keys())
  const maxRows = Math.max(1, ...[...rankBuckets.values()].map((bucket) => bucket.length))
  const positioned: PositionedNode[] = []
  for (const [rank, bucket] of [...rankBuckets.entries()].sort(([left], [right]) => left - right)) {
    const offsetY = ((maxRows - bucket.length) * (nodeHeight + rowGap)) / 2
    bucket.forEach((node, index) => {
      positioned.push({
        ...node,
        rank,
        x: padding + rank * (nodeWidth + columnGap),
        y: padding + offsetY + index * (nodeHeight + rowGap),
      })
    })
  }
  return {
    nodes: positioned,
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

export function personalRouteGraph(nodes: DagNode[], edges: DagEdge[], model: DagNode): DagLayout {
  const withoutRanks = nodes.filter((node) => node.id !== model.id)
  return layoutDag([model, ...withoutRanks], edges)
}

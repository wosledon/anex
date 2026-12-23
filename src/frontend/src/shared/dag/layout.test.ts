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

import { describe, expect, it } from 'vitest'
import { layoutDag, validateDag, validateRoutingDag } from './layout'
import type { DagEdge, DagNode } from '../api/view-models'

const nodes: DagNode[] = [
  { id: 'model', kind: 'model', label: 'aurora' },
  { id: 'strategy', kind: 'strategy', label: 'priority' },
  { id: 'primary', kind: 'supplier', label: 'primary' },
  { id: 'backup', kind: 'supplier', label: 'backup' },
]
const edges: DagEdge[] = [
  { id: 'e1', source: 'model', target: 'strategy' },
  { id: 'e2', source: 'strategy', target: 'primary', priority: 1 },
  { id: 'e3', source: 'strategy', target: 'backup', priority: 2, failover: true },
]

describe('layoutDag', () => {
  it('places personal route nodes in model, strategy and supplier layers', () => {
    const layout = layoutDag(nodes, edges)
    expect(layout.nodes.find((node) => node.id === 'model')?.rank).toBe(0)
    expect(layout.nodes.find((node) => node.id === 'strategy')?.rank).toBe(1)
    expect(layout.nodes.find((node) => node.id === 'primary')?.rank).toBe(2)
    expect(layout.nodes.find((node) => node.id === 'backup')?.rank).toBe(2)
    expect(layout.width).toBeGreaterThan(layout.height)
  })

  it('centers supplier rows within their layer', () => {
    const layout = layoutDag(nodes, edges)
    const primary = layout.nodes.find((node) => node.id === 'primary')
    const backup = layout.nodes.find((node) => node.id === 'backup')
    expect(primary?.y).toBeLessThan(backup?.y ?? 0)
    expect(layout.height).toBeGreaterThan(200)
  })
})

describe('validateDag', () => {
  it('accepts a valid weighted failover graph', () => {
    expect(validateDag(nodes, edges)).toEqual([])
  })

  it('reports missing references and invalid weights', () => {
    const issues = validateDag(nodes, [...edges, { id: 'bad', source: 'missing', target: 'primary', weight: 140 }])
    expect(issues.some((issue) => issue.type === 'reference')).toBe(true)
    expect(issues.some((issue) => issue.type === 'weight')).toBe(true)
  })

  it('detects cycles', () => {
    const issues = validateDag(nodes, [...edges, { id: 'cycle', source: 'backup', target: 'model' }])
    expect(issues.some((issue) => issue.type === 'cycle')).toBe(true)
  })
})

describe('validateRoutingDag', () => {
  const enterpriseNodes: DagNode[] = [
    { id: 'gateway', kind: 'gateway', label: 'Anex Gateway' },
    { id: 'model-a', kind: 'model', label: 'aurora-4.1' },
    { id: 'strategy-a', kind: 'strategy', label: 'Priority', strategy: 'priority' },
    { id: 'target-a', kind: 'supplier', label: 'Northstar · aurora-4.1', supplierId: 'sup-1', modelId: 'model-1' },
  ]
  const enterpriseEdges: DagEdge[] = [
    { id: 'e1', source: 'gateway', target: 'model-a' },
    { id: 'e2', source: 'model-a', target: 'strategy-a' },
    { id: 'e3', source: 'strategy-a', target: 'target-a' },
  ]

  it('accepts the gateway → public model → routing → supplier + model hierarchy', () => {
    expect(validateRoutingDag(enterpriseNodes, enterpriseEdges)).toEqual([])
  })

  it('rejects duplicate public model names and wrong-level attachments', () => {
    const duplicate = validateRoutingDag(
      [
        ...enterpriseNodes,
        { id: 'model-b', kind: 'model', label: 'Aurora-4.1' },
        { id: 'strategy-b', kind: 'strategy', label: 'Lowest cost', strategy: 'lowest-cost' },
        { id: 'target-b', kind: 'supplier', label: 'Atlas · aurora', supplierId: 'sup-2', modelId: 'model-2' },
      ],
      [
        ...enterpriseEdges,
        { id: 'e4', source: 'gateway', target: 'model-b' },
        { id: 'e5', source: 'gateway', target: 'strategy-b' },
        { id: 'e6', source: 'model-a', target: 'target-b' },
      ],
    )
    expect(duplicate.some((issue) => issue.type === 'duplicate')).toBe(true)
    expect(duplicate.some((issue) => issue.message.includes('must be attached to a public model'))).toBe(true)
    expect(duplicate.some((issue) => issue.message.includes('must be attached to a routing node'))).toBe(true)
  })
})

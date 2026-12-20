// Copyright (c) 2026 Anex contributors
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

using System.Text.Json;

namespace Anex.Domain.Routing;

public static class RouteGraphValidator
{
    public static IReadOnlyList<string> Validate(RouteDefinition definition,
        IReadOnlySet<Guid> validModelIds, IReadOnlySet<Guid> validSupplierIds,
        IReadOnlySet<Guid> healthyUpstreamIds)
    {
        var issues = new List<string>();
        var nodeIds = definition.Nodes.Select(n => n.Id).ToHashSet();
        if (nodeIds.Count == 0)
        {
            return ["The route graph is empty."];
        }

        if (nodeIds.Count != definition.Nodes.Count)
        {
            issues.Add("Route node identifiers must be unique.");
        }

        if (definition.Nodes.Count(n => n.Kind == RouteNodeKind.ExposedModel) != 1)
        {
            issues.Add("A route graph must contain exactly one exposed-model entry.");
        }

        foreach (var edge in definition.Edges)
        {
            if (!nodeIds.Contains(edge.SourceNodeId) || !nodeIds.Contains(edge.TargetNodeId))
            {
                issues.Add("Every route edge must reference an existing node.");
            }

            if (edge.SourceNodeId == edge.TargetNodeId)
            {
                issues.Add("Self-referencing route edges are not allowed.");
            }

            if (edge.Weight < 0)
            {
                issues.Add("Route edge weights cannot be negative.");
            }

            if (!string.IsNullOrWhiteSpace(edge.ConditionJson))
            {
                try
                {
                    using var document = JsonDocument.Parse(edge.ConditionJson);
                }
                catch (JsonException)
                {
                    issues.Add("Route edge conditions must be valid JSON.");
                }
            }
        }

        var weightedGroups = definition.Edges.GroupBy(e => e.SourceNodeId);
        foreach (var group in weightedGroups.Where(g => g.Any(e => e.Weight > 0)))
        {
            if (group.Sum(e => e.Weight) <= 0)
            {
                issues.Add("A weighted route branch must have a positive total weight.");
            }
        }

        if (HasCycle(definition))
        {
            issues.Add("The route graph contains a cycle.");
        }

        foreach (var supplierNode in definition.Nodes.Where(n => n.Kind == RouteNodeKind.Supplier))
        {
            if (!TryReadGuid(supplierNode.ConfigurationJson, "supplierId", out var supplierId) ||
                !validSupplierIds.Contains(supplierId))
            {
                issues.Add($"Supplier node '{supplierNode.Name}' references an unknown supplier.");
                continue;
            }

            if (!TryReadGuid(supplierNode.ConfigurationJson, "modelId", out var modelId) ||
                !validModelIds.Contains(modelId))
            {
                issues.Add($"Supplier node '{supplierNode.Name}' references an unknown model.");
            }

            if (TryReadGuid(supplierNode.ConfigurationJson, "upstreamId", out var upstreamId) &&
                !healthyUpstreamIds.Contains(upstreamId))
            {
                issues.Add($"Supplier node '{supplierNode.Name}' references an unhealthy upstream.");
            }
        }

        var entry = definition.Nodes.SingleOrDefault(n => n.Kind == RouteNodeKind.ExposedModel);
        if (entry is not null)
        {
            var reachable = GetReachable(entry.Id, definition);
            var unreachable = definition.Nodes.Where(n => n.Kind != RouteNodeKind.Gateway && !reachable.Contains(n.Id)).ToList();
            if (unreachable.Count > 0)
            {
                issues.Add("Every route node must be reachable from the exposed-model entry.");
            }
        }

        return issues.Distinct().ToArray();
    }

    public static bool HasCycle(RouteDefinition definition)
    {
        var adjacency = definition.Edges.GroupBy(e => e.SourceNodeId)
            .ToDictionary(g => g.Key, g => g.Select(e => e.TargetNodeId).ToArray());
        var visiting = new HashSet<Guid>();
        var visited = new HashSet<Guid>();

        foreach (var node in definition.Nodes)
        {
            if (Visit(node.Id))
            {
                return true;
            }
        }

        return false;

        bool Visit(Guid nodeId)
        {
            if (visiting.Contains(nodeId))
            {
                return true;
            }

            if (!visited.Add(nodeId))
            {
                return false;
            }

            visiting.Add(nodeId);
            if (adjacency.TryGetValue(nodeId, out var targets))
            {
                foreach (var target in targets)
                {
                    if (Visit(target))
                    {
                        return true;
                    }
                }
            }

            visiting.Remove(nodeId);
            return false;
        }
    }

    private static HashSet<Guid> GetReachable(Guid start, RouteDefinition definition)
    {
        var adjacency = definition.Edges.GroupBy(e => e.SourceNodeId)
            .ToDictionary(g => g.Key, g => g.Select(e => e.TargetNodeId).ToArray());
        var reachable = new HashSet<Guid>();
        var queue = new Queue<Guid>();
        queue.Enqueue(start);
        while (queue.TryDequeue(out var current))
        {
            if (!reachable.Add(current) || !adjacency.TryGetValue(current, out var targets))
            {
                continue;
            }

            foreach (var target in targets)
            {
                queue.Enqueue(target);
            }
        }

        return reachable;
    }

    private static bool TryReadGuid(string json, string property, out Guid value)
    {
        value = Guid.Empty;
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.TryGetProperty(property, out var element) &&
                   element.ValueKind == JsonValueKind.String &&
                   Guid.TryParse(element.GetString(), out value) && value != Guid.Empty;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}

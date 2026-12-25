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
// Modified to compare lowest-cost candidates in a converted target currency (2026-12-25).

using System.Text.Json;

namespace Anex.Domain.Routing;

public sealed record RouteCandidate(
    Guid UpstreamId,
    Guid SupplierId,
    Guid ModelId,
    string UpstreamModelId,
    string SupplierName,
    ModelProtocol Protocol,
    int Priority,
    int Weight,
    double AverageLatencyMs,
    decimal? InputPricePerMillion,
    decimal? OutputPricePerMillion,
    string Currency,
    bool Healthy,
    bool ZeroDataRetention,
    decimal? CachedInputPerMillion = null)
{
    public decimal? EstimatedCost(long inputTokens, long outputTokens, string targetCurrency = "CNY",
        Func<string, string, decimal?>? exchangeRate = null, long cachedInputTokens = 0)
    {
        if (InputPricePerMillion is null || OutputPricePerMillion is null)
        {
            return null;
        }

        var rate = string.Equals(Currency, targetCurrency, StringComparison.OrdinalIgnoreCase)
            ? 1m
            : exchangeRate?.Invoke(Currency, targetCurrency);
        if (rate is null)
        {
            return null;
        }

        var cached = Math.Min(Math.Max(0, inputTokens), Math.Max(0, cachedInputTokens));
        var cachedPrice = CachedInputPerMillion ?? InputPricePerMillion.Value;
        return ((inputTokens - cached) * InputPricePerMillion.Value + cached * cachedPrice +
                outputTokens * OutputPricePerMillion.Value) / 1_000_000m * rate.Value;
    }
}

public sealed record RouteEvaluationInput(
    string ModelCode,
    Guid OrganizationId,
    IReadOnlySet<Guid> OrganizationAncestors,
    IReadOnlyDictionary<string, string> RequestTags,
    long InputTokens,
    long OutputTokens,
    string TraceId,
    string? PreferredUpstreamId = null,
    string CostCurrency = "CNY",
    Func<string, string, decimal?>? ExchangeRate = null);

public sealed record RouteDecision(
    string ModelCode,
    RouteCandidate Selected,
    IReadOnlyList<RouteCandidate> Candidates,
    IReadOnlyList<string> Path,
    string Strategy,
    string Explanation,
    decimal EstimatedCost)
{
    public string DecisionJson => JsonSerializer.Serialize(new
    {
        model = ModelCode,
        strategy = Strategy,
        selectedUpstreamId = Selected.UpstreamId,
        candidates = Candidates.Select(c => new { c.UpstreamId, c.SupplierId, c.ModelId, c.Priority, c.Weight }),
        path = Path,
        explanation = Explanation
    });
}

public sealed class RouteEvaluator
{
    public RouteDecision Evaluate(RouteDefinition definition, RouteEvaluationInput input,
        IReadOnlyDictionary<Guid, RouteCandidate> candidatesByNode)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(input);
        var entry = definition.Nodes.SingleOrDefault(n => n.Kind == RouteNodeKind.ExposedModel)
                    ?? throw new InvalidOperationException("The route has no exposed-model entry.");
        var strategyNode = definition.Nodes.FirstOrDefault(n => n.Kind == RouteNodeKind.Strategy)
                          ?? entry;
        var edges = definition.Edges
            .Where(e => e.SourceNodeId == strategyNode.Id && Matches(e.ConditionJson, input))
            .OrderBy(e => e.Priority)
            .ToArray();
        if (edges.Length == 0)
        {
            throw new InvalidOperationException("No route branch matches the request.");
        }

        var candidates = edges
            .Select(e => definition.Nodes.FirstOrDefault(n => n.Id == e.TargetNodeId))
            .Where(n => n is not null && candidatesByNode.ContainsKey(n!.Id))
            .Select(n => candidatesByNode[n!.Id])
            .DistinctBy(c => c.UpstreamId)
            .ToArray();
        if (candidates.Length == 0)
        {
            throw new InvalidOperationException("The selected route branch has no upstream candidates.");
        }

        var strategy = ReadStrategy(strategyNode);
        var healthy = candidates.Where(c => c.Healthy).ToArray();
        if (healthy.Length == 0)
        {
            throw new InvalidOperationException("All upstream candidates are unhealthy.");
        }

        var affordable = healthy
            .Select(c => (Candidate: c, Cost: c.EstimatedCost(input.InputTokens, input.OutputTokens,
                input.CostCurrency, input.ExchangeRate)))
            .Where(item => item.Cost is not null)
            .ToArray();
        RouteCandidate selected;
        string explanation;
        switch (strategy)
        {
            case RouteStrategy.LowestCost when affordable.Length > 0:
                selected = affordable.OrderBy(item => item.Cost)
                    .ThenBy(item => item.Candidate.Priority).ThenBy(item => item.Candidate.UpstreamId)
                    .First().Candidate;
                explanation = "Selected the lowest estimated cost among priced, healthy candidates.";
                break;
            case RouteStrategy.LowestLatency:
                selected = healthy.OrderBy(c => c.AverageLatencyMs).ThenBy(c => c.Priority).First();
                explanation = "Selected the healthy candidate with the lowest observed latency.";
                break;
            case RouteStrategy.Weighted:
                var totalWeight = healthy.Sum(c => c.Weight);
                if (totalWeight <= 0)
                {
                    selected = healthy.OrderBy(c => c.Priority).First();
                    explanation = "Weights were unavailable; used priority routing.";
                }
                else
                {
                    var ticket = WeightedTicket(input.TraceId, totalWeight);
                    var cursor = 0;
                    selected = healthy.First(c => (cursor += Math.Max(0, c.Weight)) > ticket);
                    explanation = "Selected a healthy candidate using deterministic weighted allocation.";
                }

                break;
            case RouteStrategy.Affinity when !string.IsNullOrWhiteSpace(input.PreferredUpstreamId):
                selected = healthy.FirstOrDefault(c => c.UpstreamId.ToString() == input.PreferredUpstreamId)
                           ?? healthy.OrderBy(c => c.Priority).First();
                explanation = "Used the preferred upstream when healthy, otherwise priority routing.";
                break;
            default:
                selected = healthy.OrderBy(c => c.Priority).ThenBy(c => c.AverageLatencyMs).First();
                explanation = strategy == RouteStrategy.LowestCost
                    ? "No priced candidate was available; used priority routing as required."
                    : "Selected the highest-priority healthy candidate.";
                break;
        }

        var target = definition.Nodes.First(n => candidatesByNode.TryGetValue(n.Id, out var c) && c.UpstreamId == selected.UpstreamId);
        return new RouteDecision(input.ModelCode, selected, healthy,
            [entry.Name, strategyNode.Name, target.Name], strategy.ToString(), explanation,
            selected.EstimatedCost(input.InputTokens, input.OutputTokens, input.CostCurrency, input.ExchangeRate) ?? 0);
    }

    public static bool Matches(string? conditionJson, RouteEvaluationInput input)
    {
        if (string.IsNullOrWhiteSpace(conditionJson))
        {
            return true;
        }

        using var document = JsonDocument.Parse(conditionJson);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        foreach (var property in root.EnumerateObject())
        {
            switch (property.Name)
            {
                case "orgNodeIds":
                    if (property.Value.ValueKind == JsonValueKind.Array &&
                        !property.Value.EnumerateArray().Any(v => Guid.TryParse(v.GetString(), out var id) &&
                            (id == input.OrganizationId || input.OrganizationAncestors.Contains(id))))
                    {
                        return false;
                    }

                    break;
                case "requestTags":
                    if (property.Value.ValueKind == JsonValueKind.Object)
                    {
                        foreach (var tag in property.Value.EnumerateObject())
                        {
                            if (!input.RequestTags.TryGetValue(tag.Name, out var actual) ||
                                !string.Equals(actual, tag.Value.GetString(), StringComparison.OrdinalIgnoreCase))
                            {
                                return false;
                            }
                        }
                    }

                    break;
            }
        }

        return true;
    }

    private static RouteStrategy ReadStrategy(RouteNode node)
    {
        try
        {
            using var document = JsonDocument.Parse(node.ConfigurationJson);
            if (document.RootElement.TryGetProperty("strategy", out var strategy) &&
                Enum.TryParse<RouteStrategy>(strategy.GetString(), true, out var value))
            {
                return value;
            }
        }
        catch (JsonException)
        {
            // Invalid configuration is rejected during publication.
        }

        return RouteStrategy.Priority;
    }

    private static int WeightedTicket(string traceId, int totalWeight)
    {
        var hash = 2166136261;
        foreach (var character in traceId)
        {
            hash = unchecked((hash ^ character) * 16777619);
        }

        return (int)((uint)hash % (uint)totalWeight);
    }
}

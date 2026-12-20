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

namespace Anex.Domain.Routing;

public enum RouteNodeKind
{
    Gateway = 0,
    ExposedModel = 1,
    Strategy = 2,
    Supplier = 3
}

public sealed class RouteDefinition : AggregateRoot
{
    public RouteDefinition(Guid id, string name, int version, DateTimeOffset now) : base(id)
    {
        Name = name.Trim();
        Version = RequirePositive(version, nameof(version));
        CreatedAt = now;
        Status = ConfigStatus.Draft;
    }

    private RouteDefinition() : base(Guid.NewGuid()) { }

    public string Name { get; private set; } = string.Empty;
    public int Version { get; private set; }
    public ConfigStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? PublishedAt { get; private set; }
    public string? PublishedBy { get; private set; }
    public string? RolledBackFromVersion { get; private set; }
    public bool Active { get; private set; }
    public string? DefinitionJson { get; private set; }
    public string ReliabilityJson { get; private set; } = "{}";
    public ICollection<RouteNode> Nodes { get; private set; } = [];
    public ICollection<RouteEdge> Edges { get; private set; } = [];

    public void SetDefinition(string definitionJson)
    {
        DefinitionJson = definitionJson;
    }

    public void SetReliability(string reliabilityJson)
    {
        ReliabilityJson = reliabilityJson;
    }

    public RouteNode AddNode(RouteNodeKind kind, string name, string configurationJson = "{}", double x = 0, double y = 0)
    {
        var node = new RouteNode
        {
            Id = Guid.NewGuid(),
            RouteDefinitionId = Id,
            Kind = kind,
            Name = name.Trim(),
            ConfigurationJson = configurationJson,
            X = x,
            Y = y
        };
        Nodes.Add(node);
        return node;
    }

    public RouteEdge AddEdge(Guid sourceNodeId, Guid targetNodeId, int weight = 1, int priority = 0,
        string? conditionJson = null, int failoverOrder = 0)
    {
        if (!Nodes.Any(n => n.Id == sourceNodeId) || !Nodes.Any(n => n.Id == targetNodeId))
        {
            throw new ArgumentException("Route edges must reference nodes in the same definition.");
        }

        var edge = new RouteEdge
        {
            Id = Guid.NewGuid(),
            RouteDefinitionId = Id,
            SourceNodeId = sourceNodeId,
            TargetNodeId = targetNodeId,
            Weight = weight,
            Priority = priority,
            ConditionJson = conditionJson,
            FailoverOrder = failoverOrder
        };
        Edges.Add(edge);
        return edge;
    }

    public void ValidateAndPublish(Guid actorId, DateTimeOffset now, IReadOnlySet<Guid> validModelIds,
        IReadOnlySet<Guid> validSupplierIds, IReadOnlySet<Guid> healthyUpstreamIds)
    {
        var issues = RouteGraphValidator.Validate(this, validModelIds, validSupplierIds, healthyUpstreamIds);
        if (issues.Count > 0)
        {
            throw new InvalidOperationException(string.Join(" ", issues));
        }

        Status = ConfigStatus.Published;
        PublishedAt = now;
        PublishedBy = actorId.ToString();
        Active = true;
        Raise(new RoutePublishedEvent(Id, Version, DateTimeOffset.UtcNow));
    }

    public void Rollback(int version, Guid actorId, DateTimeOffset now)
    {
        RolledBackFromVersion = Version.ToString();
        Version = RequirePositive(version, nameof(version));
        Status = ConfigStatus.RolledBack;
        PublishedBy = actorId.ToString();
        PublishedAt = now;
    }

    public void Activate()
    {
        Active = true;
        Status = ConfigStatus.Published;
    }

    public void Deactivate() => Active = false;

    private static int RequirePositive(int value, string parameter) =>
        value <= 0 ? throw new ArgumentOutOfRangeException(parameter) : value;
}

public sealed record RoutePublishedEvent(Guid RouteDefinitionId, int Version, DateTimeOffset OccurredAt)
    : DomainEventBase(Guid.NewGuid(), OccurredAt);

public sealed class RouteNode
{
    public Guid Id { get; set; }
    public Guid RouteDefinitionId { get; set; }
    public RouteNodeKind Kind { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ConfigurationJson { get; set; } = "{}";
    public double X { get; set; }
    public double Y { get; set; }
    public RouteDefinition? RouteDefinition { get; set; }
    public ICollection<RouteEdge> OutgoingEdges { get; set; } = [];
    public ICollection<RouteEdge> IncomingEdges { get; set; } = [];
}

public sealed class RouteEdge
{
    public Guid Id { get; set; }
    public Guid RouteDefinitionId { get; set; }
    public Guid SourceNodeId { get; set; }
    public Guid TargetNodeId { get; set; }
    public int Weight { get; set; } = 1;
    public int Priority { get; set; }
    public string? ConditionJson { get; set; }
    public int FailoverOrder { get; set; }
    public RouteNode? SourceNode { get; set; }
    public RouteNode? TargetNode { get; set; }
}

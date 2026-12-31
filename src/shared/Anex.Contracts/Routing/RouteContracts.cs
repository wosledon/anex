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
// Modified to distinguish catalog model codes and personal offers in route summaries (2026-12-31).

using System.Text.Json.Serialization;
using Anex.Contracts.Common;

namespace Anex.Contracts.Routing;

public enum RouteNodeKind
{
    ModelEntry,
    Strategy,
    Supplier
}

public enum RouteStrategy
{
    Priority,
    Weighted,
    LowestCost,
    LowestLatency,
    Affinity
}

public enum PersonalRouteStrategy
{
    Priority,
    LowestCost,
    LowestLatency
}

public enum RouteConditionKind
{
    Organization,
    RequestTag,
    ModelVersion,
    SessionAffinity
}

public enum RouteDefinitionStatus
{
    Draft,
    Published,
    Archived
}

public sealed record RouteNode(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("kind")] RouteNodeKind Kind,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("modelId")] string? ModelId = null,
    [property: JsonPropertyName("supplierId")] string? SupplierId = null,
    [property: JsonPropertyName("strategy")] RouteStrategy? Strategy = null,
    [property: JsonPropertyName("priority")] int? Priority = null,
    [property: JsonPropertyName("position")] RouteNodePosition? Position = null,
    [property: JsonPropertyName("configuration")] IReadOnlyDictionary<string, string>? Configuration = null);

public sealed record RouteNodePosition(
    [property: JsonPropertyName("x")] decimal X,
    [property: JsonPropertyName("y")] decimal Y);

public sealed record RouteEdge(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("fromNodeId")] string FromNodeId,
    [property: JsonPropertyName("toNodeId")] string ToNodeId,
    [property: JsonPropertyName("weight")] decimal? Weight = null,
    [property: JsonPropertyName("priority")] int? Priority = null,
    [property: JsonPropertyName("failoverOrder")] int? FailoverOrder = null,
    [property: JsonPropertyName("conditions")] IReadOnlyList<RouteCondition>? Conditions = null);

public sealed record RouteCondition(
    [property: JsonPropertyName("kind")] RouteConditionKind Kind,
    [property: JsonPropertyName("operator")] string Operator,
    [property: JsonPropertyName("field")] string Field,
    [property: JsonPropertyName("value")] string Value,
    [property: JsonPropertyName("description")] string? Description = null);

public sealed record ReliabilityPolicy(
    [property: JsonPropertyName("maxRetries")] int MaxRetries,
    [property: JsonPropertyName("connectTimeoutMilliseconds")] int ConnectTimeoutMilliseconds,
    [property: JsonPropertyName("firstTokenTimeoutMilliseconds")] int FirstTokenTimeoutMilliseconds,
    [property: JsonPropertyName("idleTimeoutMilliseconds")] int IdleTimeoutMilliseconds,
    [property: JsonPropertyName("totalTimeoutMilliseconds")] int TotalTimeoutMilliseconds,
    [property: JsonPropertyName("circuitBreakerErrorRate")] decimal CircuitBreakerErrorRate,
    [property: JsonPropertyName("circuitBreakerMinimumSamples")] int CircuitBreakerMinimumSamples,
    [property: JsonPropertyName("healthCheckIntervalSeconds")] int HealthCheckIntervalSeconds,
    [property: JsonPropertyName("removeUnhealthyUpstreams")] bool RemoveUnhealthyUpstreams,
    [property: JsonPropertyName("maxConcurrentRequests")] int MaxConcurrentRequests,
    [property: JsonPropertyName("queueCapacity")] int QueueCapacity,
    [property: JsonPropertyName("degradationOrder")] IReadOnlyList<string> DegradationOrder);

public sealed record RouteDefinition(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("version")] long Version,
    [property: JsonPropertyName("status")] RouteDefinitionStatus Status,
    [property: JsonPropertyName("nodes")] IReadOnlyList<RouteNode> Nodes,
    [property: JsonPropertyName("edges")] IReadOnlyList<RouteEdge> Edges,
    [property: JsonPropertyName("reliability")] ReliabilityPolicy Reliability,
    [property: JsonPropertyName("publishedAt")] DateTimeOffset? PublishedAt = null,
    [property: JsonPropertyName("publishedBy")] string? PublishedBy = null);

public sealed record SaveRouteDefinitionRequest(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("nodes")] IReadOnlyList<RouteNode> Nodes,
    [property: JsonPropertyName("edges")] IReadOnlyList<RouteEdge> Edges,
    [property: JsonPropertyName("reliability")] ReliabilityPolicy Reliability,
    [property: JsonPropertyName("expectedVersion")] long ExpectedVersion);

public sealed record RouteValidationIssue(
    [property: JsonPropertyName("severity")] string Severity,
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("message")] string Message,
    [property: JsonPropertyName("nodeId")] string? NodeId = null,
    [property: JsonPropertyName("edgeId")] string? EdgeId = null);

public sealed record RouteValidationResult(
    [property: JsonPropertyName("valid")] bool Valid,
    [property: JsonPropertyName("issues")] IReadOnlyList<RouteValidationIssue> Issues);

public sealed record PublishRouteRequest(
    [property: JsonPropertyName("expectedVersion")] long ExpectedVersion,
    [property: JsonPropertyName("confirmationToken")] string ConfirmationToken,
    [property: JsonPropertyName("releaseNotes")] string? ReleaseNotes = null);

public sealed record RouteSimulationRequest(
    [property: JsonPropertyName("routeDefinitionId")] string RouteDefinitionId,
    [property: JsonPropertyName("modelId")] string ModelId,
    [property: JsonPropertyName("orgNodeId")] string OrgNodeId,
    [property: JsonPropertyName("requestTags")] IReadOnlyDictionary<string, string> RequestTags,
    [property: JsonPropertyName("sessionId")] string? SessionId = null,
    [property: JsonPropertyName("modelVersion")] string? ModelVersion = null);

public sealed record RouteSimulationResult(
    [property: JsonPropertyName("matched")] bool Matched,
    [property: JsonPropertyName("routeDefinitionId")] string RouteDefinitionId,
    [property: JsonPropertyName("routeDefinitionVersion")] long RouteDefinitionVersion,
    [property: JsonPropertyName("pathNodeIds")] IReadOnlyList<string> PathNodeIds,
    [property: JsonPropertyName("pathEdgeIds")] IReadOnlyList<string> PathEdgeIds,
    [property: JsonPropertyName("finalModelId")] string? FinalModelId,
    [property: JsonPropertyName("finalSupplierId")] string? FinalSupplierId,
    [property: JsonPropertyName("explanation")] string Explanation,
    [property: JsonPropertyName("candidateUpstreams")] IReadOnlyList<RouteCandidateUpstream> CandidateUpstreams);

public sealed record RouteCandidateUpstream(
    [property: JsonPropertyName("modelId")] string ModelId,
    [property: JsonPropertyName("supplierId")] string SupplierId,
    [property: JsonPropertyName("weight")] decimal? Weight,
    [property: JsonPropertyName("priority")] int? Priority,
    [property: JsonPropertyName("healthy")] bool Healthy,
    [property: JsonPropertyName("selected")] bool Selected);

public sealed record RouteDecisionTrace(
    [property: JsonPropertyName("traceId")] string TraceId,
    [property: JsonPropertyName("routeDefinitionId")] string RouteDefinitionId,
    [property: JsonPropertyName("routeDefinitionVersion")] long RouteDefinitionVersion,
    [property: JsonPropertyName("pathNodeIds")] IReadOnlyList<string> PathNodeIds,
    [property: JsonPropertyName("pathEdgeIds")] IReadOnlyList<string> PathEdgeIds,
    [property: JsonPropertyName("selectedModelId")] string SelectedModelId,
    [property: JsonPropertyName("selectedSupplierId")] string SelectedSupplierId,
    [property: JsonPropertyName("retryCount")] int RetryCount,
    [property: JsonPropertyName("failoverCount")] int FailoverCount,
    [property: JsonPropertyName("explanation")] string Explanation);

public sealed record PersonalRouteSummary(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("employeeId")] string EmployeeId,
    [property: JsonPropertyName("modelId")] string ModelId,
    [property: JsonPropertyName("modelName")] string ModelName,
    [property: JsonPropertyName("strategy")] PersonalRouteStrategy Strategy,
    [property: JsonPropertyName("primarySupplierId")] string PrimarySupplierId,
    [property: JsonPropertyName("primarySupplierName")] string PrimarySupplierName,
    [property: JsonPropertyName("backupSupplierId")] string? BackupSupplierId,
    [property: JsonPropertyName("backupSupplierName")] string? BackupSupplierName,
    [property: JsonPropertyName("status")] EntityStatus Status,
    [property: JsonPropertyName("stopReason")] string? StopReason = null,
    [property: JsonPropertyName("modelCode")] string? ModelCode = null,
    [property: JsonPropertyName("primaryModelName")] string? PrimaryModelName = null,
    [property: JsonPropertyName("backupModelName")] string? BackupModelName = null);

public sealed record PersonalRouteDetail(
    [property: JsonPropertyName("route")] PersonalRouteSummary Route,
    [property: JsonPropertyName("primaryModelId")] string PrimaryModelId,
    [property: JsonPropertyName("backupModelId")] string? BackupModelId,
    [property: JsonPropertyName("nodes")] IReadOnlyList<PersonalRouteNode> Nodes,
    [property: JsonPropertyName("edges")] IReadOnlyList<PersonalRouteEdge> Edges);

public sealed record PersonalRouteNode(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("kind")] RouteNodeKind Kind,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("modelId")] string? ModelId = null,
    [property: JsonPropertyName("supplierId")] string? SupplierId = null,
    [property: JsonPropertyName("strategy")] PersonalRouteStrategy? Strategy = null,
    [property: JsonPropertyName("position")] RouteNodePosition? Position = null);

public sealed record PersonalRouteEdge(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("fromNodeId")] string FromNodeId,
    [property: JsonPropertyName("toNodeId")] string ToNodeId,
    [property: JsonPropertyName("failoverOrder")] int? FailoverOrder = null);

public sealed record CreatePersonalRouteRequest(
    [property: JsonPropertyName("modelId")] string ModelId,
    [property: JsonPropertyName("modelName")] string ModelName,
    [property: JsonPropertyName("strategy")] PersonalRouteStrategy Strategy,
    [property: JsonPropertyName("primarySupplierId")] string PrimarySupplierId,
    [property: JsonPropertyName("primaryModelId")] string PrimaryModelId,
    [property: JsonPropertyName("backupSupplierId")] string? BackupSupplierId = null,
    [property: JsonPropertyName("backupModelId")] string? BackupModelId = null,
    [property: JsonPropertyName("status")] EntityStatus Status = EntityStatus.Active);

public sealed record UpdatePersonalRouteRequest(
    [property: JsonPropertyName("modelName")] string ModelName,
    [property: JsonPropertyName("strategy")] PersonalRouteStrategy Strategy,
    [property: JsonPropertyName("primarySupplierId")] string PrimarySupplierId,
    [property: JsonPropertyName("primaryModelId")] string PrimaryModelId,
    [property: JsonPropertyName("status")] EntityStatus Status,
    [property: JsonPropertyName("backupSupplierId")] string? BackupSupplierId = null,
    [property: JsonPropertyName("backupModelId")] string? BackupModelId = null);

public sealed record PersonalRouteStatusNotification(
    [property: JsonPropertyName("routeId")] string RouteId,
    [property: JsonPropertyName("status")] EntityStatus Status,
    [property: JsonPropertyName("reason")] string Reason,
    [property: JsonPropertyName("occurredAt")] DateTimeOffset OccurredAt);

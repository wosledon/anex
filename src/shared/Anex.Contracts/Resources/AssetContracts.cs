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

using System.Text.Json.Serialization;
using Anex.Contracts.Common;

namespace Anex.Contracts.Resources;

public enum AssetLifecycleStatus
{
    Active,
    Inactive,
    Migrated,
    Archived,
    Deleted
}

public enum AssetSharingScope
{
    Private,
    Organization,
    OrganizationAndDescendants,
    Enterprise
}

public sealed record ResourceObservation(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("resourceType")] ResourceType ResourceType,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("version")] string? Version,
    [property: JsonPropertyName("contentHash")] string? ContentHash,
    [property: JsonPropertyName("candidateOwnerEmployeeId")] string? CandidateOwnerEmployeeId,
    [property: JsonPropertyName("candidateOrgNodeId")] string? CandidateOrgNodeId,
    [property: JsonPropertyName("todayInvocationCount")] long TodayInvocationCount,
    [property: JsonPropertyName("activeEmployeeCount")] int ActiveEmployeeCount,
    [property: JsonPropertyName("successRate")] decimal SuccessRate,
    [property: JsonPropertyName("averageLatencyMilliseconds")] decimal AverageLatencyMilliseconds,
    [property: JsonPropertyName("estimatedCost")] Money EstimatedCost,
    [property: JsonPropertyName("assetCandidate")] bool AssetCandidate);

public sealed record AssetCandidateRecommendation(
    [property: JsonPropertyName("observationId")] string ObservationId,
    [property: JsonPropertyName("score")] decimal Score,
    [property: JsonPropertyName("crossOrganizationUsageCount")] int CrossOrganizationUsageCount,
    [property: JsonPropertyName("invocationFrequency")] decimal InvocationFrequency,
    [property: JsonPropertyName("successRate")] decimal SuccessRate,
    [property: JsonPropertyName("reusePotential")] decimal ReusePotential,
    [property: JsonPropertyName("reasons")] IReadOnlyList<string> Reasons,
    [property: JsonPropertyName("recommendedDepartmentIds")] IReadOnlyList<string> RecommendedDepartmentIds);

public sealed record AssetSummary(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("type")] ResourceType Type,
    [property: JsonPropertyName("resourceId")] string ResourceId,
    [property: JsonPropertyName("resourceVersion")] string ResourceVersion,
    [property: JsonPropertyName("ownerEmployeeId")] string? OwnerEmployeeId,
    [property: JsonPropertyName("orgNodeId")] string OrgNodeId,
    [property: JsonPropertyName("sharingScope")] AssetSharingScope SharingScope,
    [property: JsonPropertyName("status")] AssetLifecycleStatus Status,
    [property: JsonPropertyName("todayInvocationCount")] long TodayInvocationCount);

public sealed record AssetDetail(
    [property: JsonPropertyName("asset")] AssetSummary Asset,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("contentHash")] string ContentHash,
    [property: JsonPropertyName("sourceObservationIds")] IReadOnlyList<string> SourceObservationIds,
    [property: JsonPropertyName("contentPermissions")] IReadOnlyList<ResourceAuthorization> ContentPermissions,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CreatedAt,
    [property: JsonPropertyName("updatedAt")] DateTimeOffset UpdatedAt);

public sealed record CreateAssetRequest(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("type")] ResourceType Type,
    [property: JsonPropertyName("resourceId")] string ResourceId,
    [property: JsonPropertyName("resourceVersion")] string ResourceVersion,
    [property: JsonPropertyName("ownerEmployeeId")] string? OwnerEmployeeId,
    [property: JsonPropertyName("orgNodeId")] string OrgNodeId,
    [property: JsonPropertyName("sharingScope")] AssetSharingScope SharingScope,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("contentPermissions")] IReadOnlyList<ResourceAuthorization> ContentPermissions);

public sealed record PromoteAssetRequest(
    [property: JsonPropertyName("observationId")] string ObservationId,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("ownerEmployeeId")] string? OwnerEmployeeId,
    [property: JsonPropertyName("orgNodeId")] string OrgNodeId,
    [property: JsonPropertyName("resourceVersion")] string ResourceVersion,
    [property: JsonPropertyName("sharingScope")] AssetSharingScope SharingScope,
    [property: JsonPropertyName("contentPermissions")] IReadOnlyList<ResourceAuthorization> ContentPermissions);

public sealed record UpdateAssetRequest(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("ownerEmployeeId")] string? OwnerEmployeeId,
    [property: JsonPropertyName("orgNodeId")] string OrgNodeId,
    [property: JsonPropertyName("sharingScope")] AssetSharingScope SharingScope,
    [property: JsonPropertyName("status")] AssetLifecycleStatus Status,
    [property: JsonPropertyName("contentPermissions")] IReadOnlyList<ResourceAuthorization> ContentPermissions);

public sealed record ResourceUsageInsights(
    [property: JsonPropertyName("observedResourceCount")] int ObservedResourceCount,
    [property: JsonPropertyName("activeResourceCountLast7Days")] int ActiveResourceCountLast7Days,
    [property: JsonPropertyName("assetCandidateCount")] int AssetCandidateCount,
    [property: JsonPropertyName("enterpriseAssetCount")] int EnterpriseAssetCount,
    [property: JsonPropertyName("duplicateGroups")] IReadOnlyList<DuplicateResourceGroup> DuplicateGroups,
    [property: JsonPropertyName("painPoints")] IReadOnlyList<ResourcePainPoint> PainPoints);

public sealed record DuplicateResourceGroup(
    [property: JsonPropertyName("resourceType")] ResourceType ResourceType,
    [property: JsonPropertyName("observationIds")] IReadOnlyList<string> ObservationIds,
    [property: JsonPropertyName("similarity")] decimal Similarity,
    [property: JsonPropertyName("recommendation")] string Recommendation);

public sealed record ResourcePainPoint(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("resourceId")] string ResourceId,
    [property: JsonPropertyName("severity")] string Severity,
    [property: JsonPropertyName("description")] string Description);

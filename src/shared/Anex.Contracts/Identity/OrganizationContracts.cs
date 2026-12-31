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
// Modified to distinguish employee transfers from subtree moves and confirm their actual impact (2026-12-31).

using System.Text.Json.Serialization;
using Anex.Contracts.Common;

namespace Anex.Contracts.Identity;

public enum OrganizationSyncStatus
{
    Pending,
    Running,
    Succeeded,
    PartiallySucceeded,
    Failed
}

public enum OrganizationConflictResolution
{
    MarkForConfirmation,
    ManualOverride,
    AuthoritativeSourceWins
}

public sealed record OrganizationNodeResponse(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("parentId")] string? ParentId,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("code")] string? Code,
    [property: JsonPropertyName("managerEmployeeId")] string? ManagerEmployeeId,
    [property: JsonPropertyName("sortOrder")] int SortOrder,
    [property: JsonPropertyName("status")] EntityStatus Status,
    [property: JsonPropertyName("memberCount")] int MemberCount,
    [property: JsonPropertyName("descendantMemberCount")] int DescendantMemberCount,
    [property: JsonPropertyName("inheritancePolicy")] OrganizationInheritancePolicyResponse? InheritancePolicy = null);

public sealed record OrganizationInheritancePolicyResponse(
    [property: JsonPropertyName("inheritsModels")] bool InheritsModels,
    [property: JsonPropertyName("inheritsBudgets")] bool InheritsBudgets,
    [property: JsonPropertyName("inheritsQuotas")] bool InheritsQuotas,
    [property: JsonPropertyName("inheritsSecurityPolicy")] bool InheritsSecurityPolicy,
    [property: JsonPropertyName("overrides")] IReadOnlyList<string> Overrides);

public sealed record OrganizationNodeDetail(
    [property: JsonPropertyName("node")] OrganizationNodeResponse Node,
    [property: JsonPropertyName("children")] IReadOnlyList<OrganizationNodeResponse> Children,
    [property: JsonPropertyName("availableModels")] IReadOnlyList<string> AvailableModels,
    [property: JsonPropertyName("resourceOwnershipScopes")] IReadOnlyList<string> ResourceOwnershipScopes,
    [property: JsonPropertyName("todayTokenUsage")] long TodayTokenUsage,
    [property: JsonPropertyName("todayEstimatedCost")] decimal TodayEstimatedCost,
    [property: JsonPropertyName("currency")] string Currency,
    [property: JsonPropertyName("monthlyBudget")] decimal MonthlyBudget,
    [property: JsonPropertyName("monthlyBudgetUsagePercent")] decimal MonthlyBudgetUsagePercent);

public sealed record CreateOrganizationNodeRequest(
    [property: JsonPropertyName("parentId")] string? ParentId,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("code")] string? Code,
    [property: JsonPropertyName("managerEmployeeId")] string? ManagerEmployeeId,
    [property: JsonPropertyName("sortOrder")] int SortOrder = 0,
    [property: JsonPropertyName("inheritancePolicy")] OrganizationInheritancePolicyResponse? InheritancePolicy = null);

public sealed record UpdateOrganizationNodeRequest(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("code")] string? Code,
    [property: JsonPropertyName("managerEmployeeId")] string? ManagerEmployeeId,
    [property: JsonPropertyName("sortOrder")] int SortOrder,
    [property: JsonPropertyName("status")] EntityStatus Status,
    [property: JsonPropertyName("inheritancePolicy")] OrganizationInheritancePolicyResponse? InheritancePolicy = null);

public sealed record MoveOrganizationNodeRequest(
    [property: JsonPropertyName("parentId")] string? ParentId,
    [property: JsonPropertyName("sortOrder")] int SortOrder,
    [property: JsonPropertyName("expectedVersion")] long ExpectedVersion);

public sealed record OrganizationMigrationPreviewRequest(
    [property: JsonPropertyName("organizationNodeId")] string OrganizationNodeId,
    [property: JsonPropertyName("targetParentId")] string? TargetParentId = null,
    [property: JsonPropertyName("employeeIds")] IReadOnlyList<string>? EmployeeIds = null,
    [property: JsonPropertyName("targetOrganizationId")] string? TargetOrganizationId = null,
    [property: JsonPropertyName("sortOrder")] int? SortOrder = null);

public sealed record OrganizationMigrationPreview(
    [property: JsonPropertyName("previewId")] string PreviewId,
    [property: JsonPropertyName("affectedOrganizationCount")] int AffectedOrganizationCount,
    [property: JsonPropertyName("affectedEmployeeCount")] int AffectedEmployeeCount,
    [property: JsonPropertyName("affectedResourceCount")] int AffectedResourceCount,
    [property: JsonPropertyName("changes")] IReadOnlyList<OrganizationMigrationChange> Changes,
    [property: JsonPropertyName("requiresConfirmation")] bool RequiresConfirmation,
    [property: JsonPropertyName("confirmationToken")] string ConfirmationToken,
    [property: JsonPropertyName("expiresAt")] DateTimeOffset ExpiresAt,
    [property: JsonPropertyName("affectedSessionCount")] int AffectedSessionCount,
    [property: JsonPropertyName("sourceOrganizationName")] string SourceOrganizationName,
    [property: JsonPropertyName("targetOrganizationName")] string TargetOrganizationName);

public sealed record OrganizationMigrationChange(
    [property: JsonPropertyName("entityType")] string EntityType,
    [property: JsonPropertyName("entityId")] string EntityId,
    [property: JsonPropertyName("fromOrgNodeId")] string? FromOrgNodeId,
    [property: JsonPropertyName("toOrgNodeId")] string? ToOrgNodeId,
    [property: JsonPropertyName("description")] string Description);

public sealed record ExecuteOrganizationMigrationRequest(
    [property: JsonPropertyName("previewId")] string PreviewId,
    [property: JsonPropertyName("confirmationToken")] string ConfirmationToken);

public sealed record OrganizationMigrationResult(
    [property: JsonPropertyName("migrationId")] string MigrationId,
    [property: JsonPropertyName("executedAt")] DateTimeOffset ExecutedAt,
    [property: JsonPropertyName("affectedOrganizationCount")] int AffectedOrganizationCount,
    [property: JsonPropertyName("affectedEmployeeCount")] int AffectedEmployeeCount);

public sealed record OrganizationSyncJob(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("source")] string Source,
    [property: JsonPropertyName("triggerType")] string TriggerType,
    [property: JsonPropertyName("status")] OrganizationSyncStatus Status,
    [property: JsonPropertyName("startedAt")] DateTimeOffset StartedAt,
    [property: JsonPropertyName("completedAt")] DateTimeOffset? CompletedAt,
    [property: JsonPropertyName("addedCount")] int AddedCount,
    [property: JsonPropertyName("updatedCount")] int UpdatedCount,
    [property: JsonPropertyName("disabledCount")] int DisabledCount,
    [property: JsonPropertyName("conflictCount")] int ConflictCount,
    [property: JsonPropertyName("errorSummary")] string? ErrorSummary = null);

public sealed record TriggerOrganizationSyncRequest(
    [property: JsonPropertyName("source")] string? Source = null,
    [property: JsonPropertyName("fullSync")] bool FullSync = true);

public sealed record OrganizationSyncConflict(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("entityType")] string EntityType,
    [property: JsonPropertyName("entityId")] string EntityId,
    [property: JsonPropertyName("sourceValue")] string? SourceValue,
    [property: JsonPropertyName("localValue")] string? LocalValue,
    [property: JsonPropertyName("resolution")] OrganizationConflictResolution Resolution,
    [property: JsonPropertyName("resolvedAt")] DateTimeOffset? ResolvedAt = null);

public sealed record ResolveOrganizationConflictRequest(
    [property: JsonPropertyName("conflictId")] string ConflictId,
    [property: JsonPropertyName("resolution")] OrganizationConflictResolution Resolution,
    [property: JsonPropertyName("confirmedValue")] string? ConfirmedValue = null);

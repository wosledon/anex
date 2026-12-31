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
// Modified to expose the native protocol needed for personal route selection (2026-12-31).

using System.Text.Json.Serialization;
using Anex.Contracts.Auth;
using Anex.Contracts.Catalog;
using Anex.Contracts.Common;
using Anex.Contracts.Cost;
using Anex.Contracts.Telemetry;

namespace Anex.Contracts.Employee;

public sealed record EmployeeModelSummary(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("logicalName")] string LogicalName,
    [property: JsonPropertyName("displayName")] string? DisplayName,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("capabilities")] ModelCapabilities Capabilities,
    [property: JsonPropertyName("status")] ModelStatus Status,
    [property: JsonPropertyName("successRate")] decimal? SuccessRate,
    [property: JsonPropertyName("averageLatencyMilliseconds")] decimal? AverageLatencyMilliseconds,
    [property: JsonPropertyName("usageScenarios")] IReadOnlyList<string> UsageScenarios,
    [property: JsonPropertyName("protocol")] ModelProtocol? Protocol = null);

public sealed record EmployeeCallSummary(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("traceId")] string TraceId,
    [property: JsonPropertyName("occurredAt")] DateTimeOffset OccurredAt,
    [property: JsonPropertyName("logicalModel")] string LogicalModel,
    [property: JsonPropertyName("resourceName")] string? ResourceName,
    [property: JsonPropertyName("callType")] string CallType,
    [property: JsonPropertyName("status")] CallStatus Status,
    [property: JsonPropertyName("durationMilliseconds")] long DurationMilliseconds,
    [property: JsonPropertyName("usage")] TokenUsage Usage,
    [property: JsonPropertyName("cost")] Money Cost,
    [property: JsonPropertyName("errorCode")] string? ErrorCode = null);

public sealed record EmployeeRecentActivity(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("resourceId")] string? ResourceId,
    [property: JsonPropertyName("resourceName")] string ResourceName,
    [property: JsonPropertyName("orgNodeId")] string OrgNodeId,
    [property: JsonPropertyName("occurredAt")] DateTimeOffset OccurredAt,
    [property: JsonPropertyName("status")] string? Status = null);

public sealed record EmployeeOverviewResponse(
    [property: JsonPropertyName("user")] UserInfoResponse User,
    [property: JsonPropertyName("availableModelCount")] int AvailableModelCount,
    [property: JsonPropertyName("models")] IReadOnlyList<EmployeeModelSummary> Models,
    [property: JsonPropertyName("personalRouteCount")] int PersonalRouteCount,
    [property: JsonPropertyName("quotaUsage")] IReadOnlyList<QuotaUsage> QuotaUsage,
    [property: JsonPropertyName("recentCalls")] IReadOnlyList<EmployeeCallSummary> RecentCalls,
    [property: JsonPropertyName("organizationName")] string? OrganizationName = null,
    [property: JsonPropertyName("greeting")] string? Greeting = null,
    [property: JsonPropertyName("session")] SessionSummary? Session = null,
    [property: JsonPropertyName("device")] DeviceSummary? Device = null,
    [property: JsonPropertyName("workspace")] WorkspaceContext? Workspace = null,
    [property: JsonPropertyName("contextStatus")] string? ContextStatus = null,
    [property: JsonPropertyName("lastContextHeartbeatAt")] DateTimeOffset? LastContextHeartbeatAt = null,
    [property: JsonPropertyName("contextWarning")] string? ContextWarning = null,
    [property: JsonPropertyName("todayTokenCount")] long? TodayTokenCount = null,
    [property: JsonPropertyName("todayEstimatedCost")] Money? TodayEstimatedCost = null,
    [property: JsonPropertyName("monthlyBudgetRemainingPercent")] decimal? MonthlyBudgetRemainingPercent = null,
    [property: JsonPropertyName("availableSupplierCount")] int? AvailableSupplierCount = null,
    [property: JsonPropertyName("quickStartModels")] IReadOnlyList<EmployeeModelSummary>? QuickStartModels = null,
    [property: JsonPropertyName("recentActivities")] IReadOnlyList<EmployeeRecentActivity>? RecentActivities = null);

public sealed record EmployeeHelpClient(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("steps")] IReadOnlyList<string> Steps,
    [property: JsonPropertyName("description")] string? Description = null,
    [property: JsonPropertyName("command")] string? Command = null,
    [property: JsonPropertyName("copyText")] string? CopyText = null);

public sealed record EmployeeHelpFaq(
    [property: JsonPropertyName("question")] string Question,
    [property: JsonPropertyName("answer")] string Answer);

public sealed record EmployeeCredentialPolicy(
    [property: JsonPropertyName("requiresLongTermApiKey")] bool RequiresLongTermApiKey,
    [property: JsonPropertyName("accessTokenMinutes")] int AccessTokenMinutes,
    [property: JsonPropertyName("refreshTokenHours")] int RefreshTokenHours,
    [property: JsonPropertyName("refreshTokensRotate")] bool RefreshTokensRotate,
    [property: JsonPropertyName("personalSupplierCredentialRequired")] bool PersonalSupplierCredentialRequired);

public sealed record EmployeeHelpResponse(
    [property: JsonPropertyName("clients")] IReadOnlyList<EmployeeHelpClient> Clients,
    [property: JsonPropertyName("faq")] IReadOnlyList<EmployeeHelpFaq> Faq,
    [property: JsonPropertyName("credentialPolicy")] EmployeeCredentialPolicy CredentialPolicy);

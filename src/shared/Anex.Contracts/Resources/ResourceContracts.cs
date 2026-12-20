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

public enum ResourceType
{
    Prompt,
    Skill,
    Tool,
    McpServer,
    Agent
}

public enum ResourcePublicationStatus
{
    Draft,
    Published,
    Deprecated,
    Archived
}

public enum ResourceAccessLevel
{
    View,
    Invoke,
    Export,
    Administer
}

public sealed record ResourceSummary(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("type")] ResourceType Type,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("version")] string Version,
    [property: JsonPropertyName("ownerEmployeeId")] string? OwnerEmployeeId,
    [property: JsonPropertyName("orgNodeId")] string OrgNodeId,
    [property: JsonPropertyName("status")] ResourcePublicationStatus Status,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("todayInvocationCount")] long TodayInvocationCount,
    [property: JsonPropertyName("successRate")] decimal? SuccessRate);

public sealed record ResourceDetail(
    [property: JsonPropertyName("resource")] ResourceSummary Resource,
    [property: JsonPropertyName("contentHash")] string ContentHash,
    [property: JsonPropertyName("schemaHash")] string? SchemaHash,
    [property: JsonPropertyName("versions")] IReadOnlyList<ResourceVersionSummary> Versions,
    [property: JsonPropertyName("authorizations")] IReadOnlyList<ResourceAuthorization> Authorizations,
    [property: JsonPropertyName("quotaIds")] IReadOnlyList<string> QuotaIds,
    [property: JsonPropertyName("configuration")] IReadOnlyDictionary<string, string> Configuration);

public sealed record ResourceVersionSummary(
    [property: JsonPropertyName("resourceId")] string ResourceId,
    [property: JsonPropertyName("version")] string Version,
    [property: JsonPropertyName("contentHash")] string ContentHash,
    [property: JsonPropertyName("status")] ResourcePublicationStatus Status,
    [property: JsonPropertyName("publishedAt")] DateTimeOffset? PublishedAt,
    [property: JsonPropertyName("publishedBy")] string? PublishedBy);

public sealed record CreateResourceRequest(
    [property: JsonPropertyName("type")] ResourceType Type,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("version")] string Version,
    [property: JsonPropertyName("ownerEmployeeId")] string? OwnerEmployeeId,
    [property: JsonPropertyName("orgNodeId")] string OrgNodeId,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("content")] string? Content = null,
    [property: JsonPropertyName("contentHash")] string? ContentHash = null,
    [property: JsonPropertyName("configuration")] IReadOnlyDictionary<string, string>? Configuration = null,
    [property: JsonPropertyName("status")] ResourcePublicationStatus Status = ResourcePublicationStatus.Draft);

public sealed record UpdateResourceRequest(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("status")] ResourcePublicationStatus Status,
    [property: JsonPropertyName("description")] string? Description = null,
    [property: JsonPropertyName("content")] string? Content = null,
    [property: JsonPropertyName("contentHash")] string? ContentHash = null,
    [property: JsonPropertyName("configuration")] IReadOnlyDictionary<string, string>? Configuration = null);

public sealed record PublishResourceRequest(
    [property: JsonPropertyName("version")] string Version,
    [property: JsonPropertyName("confirmationToken")] string? ConfirmationToken = null,
    [property: JsonPropertyName("releaseNotes")] string? ReleaseNotes = null);

public sealed record ResourceAuthorization(
    [property: JsonPropertyName("subjectType")] string SubjectType,
    [property: JsonPropertyName("subjectId")] string SubjectId,
    [property: JsonPropertyName("orgNodeId")] string? OrgNodeId,
    [property: JsonPropertyName("accessLevels")] IReadOnlyList<ResourceAccessLevel> AccessLevels,
    [property: JsonPropertyName("expiresAt")] DateTimeOffset? ExpiresAt);

public sealed record CreateResourceAuthorizationRequest(
    [property: JsonPropertyName("resourceId")] string ResourceId,
    [property: JsonPropertyName("subjectType")] string SubjectType,
    [property: JsonPropertyName("subjectId")] string SubjectId,
    [property: JsonPropertyName("orgNodeId")] string? OrgNodeId,
    [property: JsonPropertyName("accessLevels")] IReadOnlyList<ResourceAccessLevel> AccessLevels,
    [property: JsonPropertyName("expiresAt")] DateTimeOffset? ExpiresAt);

public sealed record PromptTemplateResource(
    [property: JsonPropertyName("template")] string Template,
    [property: JsonPropertyName("variables")] IReadOnlyList<PromptVariableDefinition> Variables,
    [property: JsonPropertyName("scenarios")] IReadOnlyList<string> Scenarios,
    [property: JsonPropertyName("contentHash")] string ContentHash);

public sealed record PromptVariableDefinition(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("required")] bool Required,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("schema")] string? Schema);

public sealed record SystemPromptPolicy(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("resourceId")] string ResourceId,
    [property: JsonPropertyName("priority")] int Priority,
    [property: JsonPropertyName("overrideMode")] string OverrideMode,
    [property: JsonPropertyName("orgNodeIds")] IReadOnlyList<string> OrgNodeIds,
    [property: JsonPropertyName("status")] EntityStatus Status);

public sealed record SkillResourceDefinition(
    [property: JsonPropertyName("skillId")] string SkillId,
    [property: JsonPropertyName("version")] string Version,
    [property: JsonPropertyName("source")] string Source,
    [property: JsonPropertyName("dependencies")] IReadOnlyList<ResourceDependency> Dependencies,
    [property: JsonPropertyName("contentHash")] string ContentHash);

public sealed record ResourceDependency(
    [property: JsonPropertyName("resourceId")] string ResourceId,
    [property: JsonPropertyName("versionConstraint")] string VersionConstraint,
    [property: JsonPropertyName("required")] bool Required);

public sealed record ToolResourceDefinition(
    [property: JsonPropertyName("toolName")] string ToolName,
    [property: JsonPropertyName("protocol")] string Protocol,
    [property: JsonPropertyName("parameterSchema")] string ParameterSchema,
    [property: JsonPropertyName("schemaHash")] string SchemaHash,
    [property: JsonPropertyName("endpoint")] string? Endpoint,
    [property: JsonPropertyName("authenticationReference")] string? AuthenticationReference,
    [property: JsonPropertyName("accessPolicy")] string? AccessPolicy);

public sealed record McpServerResourceDefinition(
    [property: JsonPropertyName("serverId")] string ServerId,
    [property: JsonPropertyName("version")] string Version,
    [property: JsonPropertyName("endpoint")] string Endpoint,
    [property: JsonPropertyName("authenticationReference")] string? AuthenticationReference,
    [property: JsonPropertyName("networkBoundary")] string NetworkBoundary,
    [property: JsonPropertyName("tools")] IReadOnlyList<McpToolDefinition> Tools,
    [property: JsonPropertyName("healthStatus")] EntityStatus HealthStatus);

public sealed record McpToolDefinition(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("parameterSchema")] string? ParameterSchema,
    [property: JsonPropertyName("schemaHash")] string? SchemaHash,
    [property: JsonPropertyName("accessPolicy")] string? AccessPolicy);

public sealed record AgentDefinition(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("orgNodeId")] string OrgNodeId,
    [property: JsonPropertyName("modelIds")] IReadOnlyList<string> ModelIds,
    [property: JsonPropertyName("promptResourceIds")] IReadOnlyList<string> PromptResourceIds,
    [property: JsonPropertyName("skillResourceIds")] IReadOnlyList<string> SkillResourceIds,
    [property: JsonPropertyName("toolResourceIds")] IReadOnlyList<string> ToolResourceIds,
    [property: JsonPropertyName("mcpServerIds")] IReadOnlyList<string> McpServerIds,
    [property: JsonPropertyName("status")] EntityStatus Status);

public sealed record ContextCompressionPolicy(
    [property: JsonPropertyName("sessionId")] string SessionId,
    [property: JsonPropertyName("contextTtlSeconds")] int ContextTtlSeconds,
    [property: JsonPropertyName("maxHistoryMessages")] int MaxHistoryMessages,
    [property: JsonPropertyName("strategy")] string Strategy,
    [property: JsonPropertyName("status")] EntityStatus Status);

public sealed record AgentBudget(
    [property: JsonPropertyName("agentId")] string AgentId,
    [property: JsonPropertyName("orgNodeId")] string OrgNodeId,
    [property: JsonPropertyName("maxTokens")] long MaxTokens,
    [property: JsonPropertyName("maxCost")] Money MaxCost,
    [property: JsonPropertyName("maxRounds")] int MaxRounds,
    [property: JsonPropertyName("maxExecutionSeconds")] int MaxExecutionSeconds,
    [property: JsonPropertyName("overQuotaPolicy")] string OverQuotaPolicy);

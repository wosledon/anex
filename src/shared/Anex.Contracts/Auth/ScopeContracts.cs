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

namespace Anex.Contracts.Auth;

public static class AnexScopes
{
    public const string ModelInvoke = "model:invoke";
    public const string WorkspaceReport = "workspace:report";
    public const string TelemetryWrite = "telemetry:write";
    public const string ToolReport = "tool:report";
    public const string McpReport = "mcp:report";
    public const string ProfileRead = "profile:read";
    public const string DevicesManage = "devices:manage";
    public const string WorkloadInvoke = "workload:invoke";

    public static readonly IReadOnlyList<string> EmployeeDefaults =
    [
        ModelInvoke,
        WorkspaceReport,
        TelemetryWrite,
        ToolReport,
        McpReport,
        ProfileRead
    ];
}

public static class AnexRoles
{
    public const string PlatformAdministrator = "platform-administrator";
    public const string OrganizationAdministrator = "organization-administrator";
    public const string NodeAdministrator = "node-administrator";
    public const string SecurityAuditor = "security-auditor";
    public const string Employee = "employee";
    public const string Developer = "developer";
    public const string WorkloadOwner = "workload-owner";
}

public sealed record OAuthErrorResponse(
    [property: JsonPropertyName("error")] string Error,
    [property: JsonPropertyName("error_description")] string? ErrorDescription = null,
    [property: JsonPropertyName("error_uri")] string? ErrorUri = null,
    [property: JsonPropertyName("state")] string? State = null);

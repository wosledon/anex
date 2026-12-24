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

using System.Text.Json.Serialization;

namespace Anex.Contracts.Auth;

public sealed record AuthProviderSummary(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("displayName")] string DisplayName,
    [property: JsonPropertyName("kind")] string Kind);

public sealed record AuthProviderDiscoveryResponse(
    [property: JsonPropertyName("providers")] IReadOnlyList<AuthProviderSummary> Providers,
    [property: JsonPropertyName("localPasswordEnabled")] bool LocalPasswordEnabled);

public sealed record PasswordLoginRequest(
    [property: JsonPropertyName("username")] string Username,
    [property: JsonPropertyName("password")] string Password,
    [property: JsonPropertyName("clientId")] string? ClientId = null,
    [property: JsonPropertyName("deviceId")] string? DeviceId = null);

public sealed record SetLocalPasswordRequest(
    [property: JsonPropertyName("password")] string Password);

public sealed record LinkExternalIdentityRequest(
    [property: JsonPropertyName("providerId")] string ProviderId,
    [property: JsonPropertyName("subject")] string Subject,
    [property: JsonPropertyName("tenantId")] string? TenantId = null);

public sealed record ExternalIdentitySummary(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("userId")] string UserId,
    [property: JsonPropertyName("providerId")] string ProviderId,
    [property: JsonPropertyName("subject")] string Subject,
    [property: JsonPropertyName("tenantId")] string? TenantId,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CreatedAt);

public sealed record LocalPasswordStatus(
    [property: JsonPropertyName("enabled")] bool Enabled,
    [property: JsonPropertyName("username")] string? Username,
    [property: JsonPropertyName("updatedAt")] DateTimeOffset? UpdatedAt);

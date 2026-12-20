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

namespace Anex.Contracts.Auth;

public enum WorkloadAuthenticationMethod
{
    MutualTls,
    SignedRequest,
    ShortLivedToken
}

public sealed record WorkloadIdentitySummary(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("ownerEmployeeId")] string OwnerEmployeeId,
    [property: JsonPropertyName("orgNodeId")] string OrgNodeId,
    [property: JsonPropertyName("costAttributionNodeId")] string CostAttributionNodeId,
    [property: JsonPropertyName("authenticationMethods")] IReadOnlyList<WorkloadAuthenticationMethod> AuthenticationMethods,
    [property: JsonPropertyName("certificateThumbprints")] IReadOnlyList<string> CertificateThumbprints,
    [property: JsonPropertyName("status")] EntityStatus Status,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CreatedAt,
    [property: JsonPropertyName("lastUsedAt")] DateTimeOffset? LastUsedAt = null);

public sealed record CreateWorkloadIdentityRequest(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("ownerEmployeeId")] string OwnerEmployeeId,
    [property: JsonPropertyName("orgNodeId")] string OrgNodeId,
    [property: JsonPropertyName("costAttributionNodeId")] string CostAttributionNodeId,
    [property: JsonPropertyName("authenticationMethods")] IReadOnlyList<WorkloadAuthenticationMethod> AuthenticationMethods,
    [property: JsonPropertyName("certificateThumbprints")] IReadOnlyList<string>? CertificateThumbprints = null,
    [property: JsonPropertyName("quotaId")] string? QuotaId = null);

public sealed record UpdateWorkloadIdentityRequest(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("orgNodeId")] string OrgNodeId,
    [property: JsonPropertyName("costAttributionNodeId")] string CostAttributionNodeId,
    [property: JsonPropertyName("status")] EntityStatus Status,
    [property: JsonPropertyName("quotaId")] string? QuotaId = null);

public sealed record RotateWorkloadCertificateRequest(
    [property: JsonPropertyName("certificateThumbprint")] string CertificateThumbprint,
    [property: JsonPropertyName("revokePrevious")] bool RevokePrevious = true);

public sealed record WorkloadTokenRequest(
    [property: JsonPropertyName("workloadIdentityId")] string WorkloadIdentityId,
    [property: JsonPropertyName("scope")] string Scope,
    [property: JsonPropertyName("certificateThumbprint")] string? CertificateThumbprint = null,
    [property: JsonPropertyName("signedRequest")] string? SignedRequest = null);

public sealed record WorkloadTokenResponse(
    [property: JsonPropertyName("accessToken")] string AccessToken,
    [property: JsonPropertyName("expiresIn")] int ExpiresIn,
    [property: JsonPropertyName("workloadIdentityId")] string WorkloadIdentityId,
    [property: JsonPropertyName("scope")] string Scope,
    [property: JsonPropertyName("tokenType")] string TokenType = "Bearer");

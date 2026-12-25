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
// Modified to add configurable external identity provider contracts (2026-12-24).
// Modified to carry tenant restrictions and claim mappings and support connectivity tests (2026-12-25).

using Anex.Contracts.Auth;
using Anex.Domain.Iam;
using ApplicationException = Anex.Application.Common.ApplicationException;
using EntityStatus = Anex.Domain.EntityStatus;
using ModelCapabilities = Anex.Domain.Catalog.ModelCapabilities;
using ModelProtocol = Anex.Domain.ModelProtocol;

namespace Anex.Application.Iam;

public interface ITokenPolicy
{
    TimeSpan AccessTokenLifetime { get; }
    TimeSpan RefreshTokenLifetime { get; }
}

public interface IAuthConfiguration
{
    bool DevelopmentIdentitiesEnabled { get; }
    string DevelopmentSubject { get; }
    string Issuer { get; }
    string? DefaultProviderId { get; }
    bool LegacyOidcCompatibilityEnabled { get; }
    IReadOnlyCollection<string> AllowedRedirectUris { get; }
    IReadOnlyCollection<ExternalIdentityProvider> ExternalIdentityProviders { get; }
    bool LocalPasswordEnabled { get; }
}

public sealed record ExternalIdentityProvider(
    string Id,
    string DisplayName,
    string Kind,
    string ClientId,
    string ClientSecret,
    string? Authority,
    string? Scopes,
    string? TenantRestriction = null,
    string? SubjectClaim = null,
    string? EmailClaim = null,
    string? DisplayNameClaim = null);

public interface IExternalIdentityClient
{
    string BuildAuthorizationUrl(ExternalIdentityProvider provider, Uri callbackUri, string codeChallenge,
        string state, string nonce, string scopes, string? loginHint);

    Task<ExternalIdentityResult> ExchangeCodeAsync(ExternalIdentityProvider provider, string code,
        Uri callbackUri, string codeVerifier, string nonce, CancellationToken cancellationToken = default);

    Task<string> TestAsync(ExternalIdentityProvider provider, CancellationToken cancellationToken = default);
}

public sealed record ExternalIdentityResult(string Subject, string? TenantId, string? DisplayName, string? Email,
    IReadOnlyCollection<string> AuthenticationMethods, DateTimeOffset AuthenticationTime);

public interface IEmployeeTokenIssuer
{
    Task<TokenResponse> IssueAsync(User user, Device device, Session session, string scopes,
        DateTimeOffset authenticationTime, IReadOnlyCollection<string> authenticationMethods,
        CancellationToken cancellationToken = default);
}

public interface IWorkloadTokenIssuer
{
    Task<WorkloadTokenResponse> IssueAsync(WorkloadIdentity workload, string scope, CancellationToken cancellationToken = default);
}

public interface IWorkloadAuthenticator
{
    Task<bool> AuthenticateAsync(string certificateThumbprint, string? signedRequest, CancellationToken cancellationToken = default);
}

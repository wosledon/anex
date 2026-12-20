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
    IReadOnlyCollection<string> AllowedRedirectUris { get; }
}

public interface IOidcClient
{
    string BuildAuthorizationUrl(string requestId, Uri callbackUri, string codeChallenge, string state, string nonce, string scopes, string? loginHint);

    Task<OidcIdentity> ExchangeCodeAsync(string code, Uri callbackUri, string codeVerifier, string nonce, CancellationToken cancellationToken = default);
}

public sealed record OidcIdentity(string Subject, string? DisplayName, string? Email,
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

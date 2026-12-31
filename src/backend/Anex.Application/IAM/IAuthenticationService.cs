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
// Modified to expose multi-provider and optional local-password authentication operations (2026-12-24).
// Modified to distinguish other-session revocation from signing out (2026-12-31).

using Anex.Contracts.Auth;
using Anex.Contracts.Common;
using Anex.Contracts.Identity;
using Anex.Core.Primitives;
using ApplicationException = Anex.Application.Common.ApplicationException;
using EntityStatus = Anex.Domain.EntityStatus;
using ModelCapabilities = Anex.Domain.Catalog.ModelCapabilities;
using ModelProtocol = Anex.Domain.ModelProtocol;

namespace Anex.Application.Iam;

public interface IAuthenticationService
{
    Task<Result<AuthProviderDiscoveryResponse>> GetAuthProvidersAsync();
    Task<Result<TokenResponse>> LoginWithPasswordAsync(PasswordLoginRequest request);
    Task<Result<LocalPasswordStatus>> GetLocalPasswordStatusAsync(string userId);
    Task<Result<LocalPasswordStatus>> SetLocalPasswordAsync(string userId, SetLocalPasswordRequest request);
    Task<Result<IReadOnlyList<ExternalIdentitySummary>>> GetExternalIdentitiesAsync(string userId);
    Task<Result<ExternalIdentitySummary>> LinkExternalIdentityAsync(string userId, LinkExternalIdentityRequest request);
    Task<Result> RemoveExternalIdentityAsync(string userId, string identityId);
    Task<Result<AuthorizationStartResponse>> StartAuthorizationAsync(Anex.Contracts.Auth.AuthorizationRequest request);
    Task<Result<ExternalAuthorizationRedirect>> CompleteExternalAuthorizationAsync(string state, string code, string callbackUri);
    Task<Result<ExternalAuthorizationRedirect>> ApproveDevelopmentAuthorizationAsync(Guid requestId);
    Task<Result<TokenResponse>> ExchangeAuthorizationCodeAsync(AuthorizationCodeTokenRequest request);
    Task<Result<DeviceAuthorizationResponse>> StartDeviceAuthorizationAsync(DeviceAuthorizationRequest request);
    Task<Result<DeviceAuthorizationResponse>> ApproveDeviceAuthorizationAsync(Guid deviceRequestId);
    Task<Result<DeviceAuthorizationResponse>> ApproveDeviceAuthorizationByUserCodeAsync(string userCode);
    Task<Result<TokenResponse>> ExchangeDeviceCodeAsync(DeviceTokenRequest request);
    Task<Result<TokenResponse>> RefreshTokenAsync(RefreshTokenRequest request);
    Task<Result<TokenResponse>> ExchangeTokenAsync(TokenRequest request);
    Task<Result<RevokeResponse>> RevokeAsync(RevokeTokenRequest request);
    Task<Result<LogoutResponse>> LogoutAsync(LogoutRequest request);
    Task<Result<LogoutResponse>> RevokeOtherSessionsAsync();
    Task<Result<UserInfoResponse>> GetUserInfoAsync();
    Task<Result<PagedResponse<DeviceSessionResponse>>> GetMyDevicesAsync(int page, int pageSize);
    Task<Result<PagedResponse<DeviceSessionResponse>>> GetDevicesAsync(int page, int pageSize);
    Task<Result<string>> ExportDevicesAsync();
    Task<Result<RevokeResponse>> RevokeDeviceAsync(RevokeDeviceRequest request);
    Task<Result<DeviceSecurityMetrics>> GetDeviceSecurityMetricsAsync();
    Task<Result<SessionHeartbeatResponse>> HeartbeatAsync(SessionHeartbeatRequest request);
    Task<Result<TokenResponse>> DevelopmentLoginAsync(DevelopmentLoginRequest request);
    Task<Result<WorkloadTokenResponse>> IssueWorkloadTokenAsync(WorkloadTokenRequest request);
    Task<Result<PagedResponse<WorkloadIdentitySummary>>> GetWorkloadsAsync(int page, int pageSize);
    Task<Result<WorkloadIdentitySummary>> CreateWorkloadAsync(CreateWorkloadIdentityRequest request);
    Task<Result<WorkloadIdentitySummary>> RotateWorkloadCertificateAsync(string id, RotateWorkloadCertificateRequest request);
    Task<Result<WorkloadIdentitySummary>> SetWorkloadStatusAsync(string id, UpdateWorkloadIdentityRequest request);
    Task<Result<PermissionSetResponse>> ValidateCurrentSessionAsync();
}

public sealed record ExternalAuthorizationRedirect(string RedirectUri, string? AuthorizationCode = null, string? State = null);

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

using System.Security.Cryptography;
using System.Text;
using Anex.Application.Common;
using Anex.Contracts.Auth;
using Anex.Contracts.Common;
using Anex.Core.Primitives;
using Anex.Domain;
using Anex.Domain.Iam;
using ApplicationException = Anex.Application.Common.ApplicationException;
using EntityStatus = Anex.Domain.EntityStatus;

namespace Anex.Application.Iam;

public sealed record ApiKeyAuthentication(
    Guid ApiKeyId,
    Guid SubjectId,
    Guid OrganizationId,
    Guid? WorkloadIdentityId,
    string Scopes,
    string Name);

public interface IApiKeyService
{
    Task<Result<PagedResponse<ApiKeySummary>>> GetApiKeysAsync(int page, int pageSize);
    Task<Result<CreateApiKeyResponse>> CreateApiKeyAsync(CreateApiKeyRequest request);
    Task<Result<ApiKeySummary>> RevokeApiKeyAsync(string id, RevokeApiKeyRequest? request);
    Task<ApiKeyAuthentication?> AuthenticateAsync(string secret, CancellationToken cancellationToken = default);
}

public sealed class ApiKeyService(IUnitOfWork unitOfWork, IPermissionContextAccessor permissions,
    IAuditWriter auditWriter, IApplicationClock clock, ITraceContextAccessor traceContext)
    : ApplicationServiceBase(unitOfWork, permissions, auditWriter, clock, traceContext), IApiKeyService
{
    private static readonly TimeSpan DefaultLifetime = TimeSpan.FromDays(90);
    private static readonly TimeSpan MaximumLifetime = TimeSpan.FromDays(365);
    private const string SecretPrefix = "anx_sk_";

    public Task<Result<PagedResponse<ApiKeySummary>>> GetApiKeysAsync(int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            var context = EnsureManagementAllowed();
            var query = UnitOfWork.Repository<ApiKey>().Query();
            if (!context.IsPlatformAdmin)
            {
                query = query.Where(key => key.OwnerUserId == context.SubjectId);
            }

            return PageAsync(query.OrderByDescending(key => key.CreatedAt).ToArray()
                .Select(ToSummary).AsQueryable(), page, pageSize);
        });

    public Task<Result<CreateApiKeyResponse>> CreateApiKeyAsync(CreateApiKeyRequest request) =>
        ExecuteAsync(async () =>
        {
            var context = EnsureManagementAllowed();
            var name = request.Name?.Trim() ?? string.Empty;
            if (name.Length is 0 or > 120)
            {
                throw new ApplicationException(400, "invalid-name", "An API key name between 1 and 120 characters is required.");
            }

            var now = Clock.UtcNow;
            Guid ownerUserId;
            Guid organizationId;
            Guid? workloadIdentityId = null;
            IReadOnlyCollection<string> allowedScopes;

            if (!string.IsNullOrWhiteSpace(request.WorkloadIdentityId))
            {
                var workload = await UnitOfWork.Repository<WorkloadIdentity>().FindAsync(ParseId(request.WorkloadIdentityId))
                    ?? throw new ApplicationException(404, "not-found", "The workload identity was not found.");
                if (workload.Status != EntityStatus.Enabled)
                {
                    throw new ApplicationException(409, "workload-disabled", "The workload identity is disabled.");
                }

                if (!context.IsPlatformAdmin && workload.OwnerUserId != context.SubjectId &&
                    !context.CanAccessOrganization(workload.OrganizationId))
                {
                    throw new UnauthorizedAccessException();
                }

                ownerUserId = workload.OwnerUserId;
                organizationId = workload.OrganizationId;
                workloadIdentityId = workload.Id;
                allowedScopes = Anex.Domain.Permissions.WorkloadOwner;
            }
            else
            {
                var user = await UnitOfWork.Repository<User>().FindAsync(context.SubjectId)
                    ?? throw new ApplicationException(404, "not-found", "The account was not found.");
                if (user.Status != EntityStatus.Enabled)
                {
                    throw new ApplicationException(403, "account-disabled", "The account is disabled.");
                }

                ownerUserId = user.Id;
                organizationId = user.OrganizationId;
                var roleIds = UnitOfWork.Repository<UserRole>().Query().Where(role => role.UserId == user.Id)
                    .Select(role => role.RoleId).ToArray();
                var rolePermissions = roleIds.Length == 0
                    ? []
                    : UnitOfWork.Repository<RolePermission>().Query().Where(permission => roleIds.Contains(permission.RoleId))
                        .Select(permission => permission.Permission).ToArray();
                var effectivePermissions = rolePermissions.Concat(context.Permissions)
                    .ToHashSet(StringComparer.Ordinal);
                allowedScopes = Anex.Domain.Permissions.ApiKeyAllowed
                    .Where(effectivePermissions.Contains).ToArray();
            }

            var requestedScopes = (request.Scopes ?? [])
                .Select(scope => scope.Trim())
                .Where(scope => scope.Length > 0)
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            if (requestedScopes.Length == 0)
            {
                requestedScopes = new[] { Anex.Domain.Permissions.ModelInvoke, Anex.Domain.Permissions.ModelRead,
                        Anex.Domain.Permissions.QuotaRead, Anex.Domain.Permissions.CallRead }
                    .Where(allowedScopes.Contains).ToArray();
            }

            if (requestedScopes.Length == 0)
            {
                throw new ApplicationException(403, "no-api-key-scopes", "The account has no API key scopes available.");
            }

            if (requestedScopes.Any(scope => !allowedScopes.Contains(scope)))
            {
                throw new ApplicationException(400, "invalid-api-key-scope", "One or more requested scopes are not allowed for this API key.");
            }

            var expiresAt = request.ExpiresAt ?? now.Add(DefaultLifetime);
            if (expiresAt <= now)
            {
                throw new ApplicationException(400, "invalid-expiry", "The API key expiry must be in the future.");
            }

            if (expiresAt > now.Add(MaximumLifetime))
            {
                throw new ApplicationException(400, "expiry-too-long", "The API key expiry may not exceed 365 days.");
            }

            var id = Guid.NewGuid();
            var secret = $"{SecretPrefix}{id:N}_{RandomToken(32)}";
            var apiKey = new ApiKey(id, name, ownerUserId, workloadIdentityId, organizationId,
                secret[..16], Hash(secret), string.Join(' ', requestedScopes), now, expiresAt);
            await UnitOfWork.Repository<ApiKey>().AddAsync(apiKey);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("apikey.create", "ApiKey", apiKey.Id.ToString(),
                Serialize(new { apiKey.Name, Scopes = requestedScopes, apiKey.WorkloadIdentityId, apiKey.ExpiresAt }),
                category: "Credential", organizationId: organizationId);
            return new CreateApiKeyResponse(ToSummary(apiKey), secret);
        });

    public Task<Result<ApiKeySummary>> RevokeApiKeyAsync(string id, RevokeApiKeyRequest? request) =>
        ExecuteAsync(async () =>
        {
            var context = EnsureManagementAllowed();
            var apiKey = await UnitOfWork.Repository<ApiKey>().FindAsync(ParseId(id))
                ?? throw new ApplicationException(404, "not-found", "The API key was not found.");
            if (!context.IsPlatformAdmin && apiKey.OwnerUserId != context.SubjectId)
            {
                throw new UnauthorizedAccessException();
            }

            if (apiKey.Status == EntityStatus.Enabled)
            {
                apiKey.Revoke(Clock.UtcNow, request?.Reason ?? "revoked-by-owner");
                await UnitOfWork.SaveChangesAsync();
                await AuditAsync("apikey.revoke", "ApiKey", apiKey.Id.ToString(),
                    Serialize(new { apiKey.Name, apiKey.RevokedReason }), category: "Credential",
                    organizationId: apiKey.OrganizationId);
            }

            return ToSummary(apiKey);
        });

    public async Task<ApiKeyAuthentication?> AuthenticateAsync(string secret, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(secret) || !secret.StartsWith(SecretPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var parts = secret.Split('_');
        if (parts.Length < 4 || parts[0] != "anx" || parts[1] != "sk" || !Guid.TryParse(parts[2], out var id))
        {
            return null;
        }

        var apiKey = UnitOfWork.Repository<ApiKey>().Query().SingleOrDefault(key => key.Id == id);
        if (apiKey is null || !apiKey.IsActive(Clock.UtcNow))
        {
            return null;
        }

        var expected = Convert.FromHexString(apiKey.KeyHash);
        var actual = SHA256.HashData(Encoding.UTF8.GetBytes(secret));
        if (expected.Length != actual.Length || !CryptographicOperations.FixedTimeEquals(expected, actual))
        {
            return null;
        }

        Guid subjectId;
        Guid organizationId;
        if (apiKey.WorkloadIdentityId is { } workloadIdentityId)
        {
            var workload = UnitOfWork.Repository<WorkloadIdentity>().Query()
                .SingleOrDefault(item => item.Id == workloadIdentityId);
            if (workload is null || workload.Status != EntityStatus.Enabled)
            {
                return null;
            }

            subjectId = workload.Id;
            organizationId = workload.OrganizationId;
        }
        else
        {
            var user = UnitOfWork.Repository<User>().Query().SingleOrDefault(item => item.Id == apiKey.OwnerUserId);
            if (user is null || user.Status != EntityStatus.Enabled)
            {
                return null;
            }

            subjectId = user.Id;
            organizationId = user.OrganizationId;
        }

        var now = Clock.UtcNow;
        if (apiKey.LastUsedAt is null || now - apiKey.LastUsedAt.Value > TimeSpan.FromMinutes(1))
        {
            apiKey.Touch(now);
            await UnitOfWork.SaveChangesAsync(cancellationToken);
        }

        return new ApiKeyAuthentication(apiKey.Id, subjectId, organizationId, apiKey.WorkloadIdentityId,
            apiKey.Scopes, apiKey.Name);
    }

    private PermissionContext EnsureManagementAllowed()
    {
        var context = Permissions.Current;
        if (context.SubjectId == Guid.Empty)
        {
            throw new UnauthorizedAccessException();
        }

        if (context.ApiKeyId is not null)
        {
            throw new ApplicationException(403, "api-key-management-forbidden", "API keys cannot manage API keys.");
        }

        return context;
    }

    private static ApiKeySummary ToSummary(ApiKey apiKey) =>
        new(apiKey.Id.ToString(), apiKey.Name, apiKey.KeyPrefix,
            apiKey.Scopes.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            apiKey.OwnerUserId.ToString(), apiKey.WorkloadIdentityId?.ToString(), apiKey.OrganizationId.ToString(),
            DtoMapping.ToContract(apiKey.Status), apiKey.CreatedAt, apiKey.ExpiresAt, apiKey.LastUsedAt,
            apiKey.RevokedAt, apiKey.RevokedReason);

    private static string RandomToken(int bytes) =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(bytes)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}

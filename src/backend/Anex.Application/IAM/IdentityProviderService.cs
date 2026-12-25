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

using Anex.Application.Common;
using Anex.Contracts.Auth;
using Anex.Contracts.Common;
using Anex.Core.Primitives;
using Anex.Domain.Iam;
using ApplicationException = Anex.Application.Common.ApplicationException;

namespace Anex.Application.Iam;

public sealed class IdentityProviderService(IUnitOfWork unitOfWork, IPermissionContextAccessor permissions,
    IAuditWriter auditWriter, IApplicationClock clock, ITraceContextAccessor traceContext,
    ISecretProtector secrets, IExternalIdentityClient externalIdentityClient)
    : ApplicationServiceBase(unitOfWork, permissions, auditWriter, clock, traceContext), IIdentityProviderService
{
    public Task<Result<PagedResponse<IdentityProviderResponse>>> GetIdentityProvidersAsync(int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            RequirePlatformAdmin();
            var responses = UnitOfWork.Repository<IdentityProvider>().Query()
                .OrderBy(provider => provider.SortOrder).ThenBy(provider => provider.ProviderId)
                .ToArray().Select(ToResponse).AsQueryable();
            return PageAsync(responses, page, pageSize);
        }, Anex.Domain.Permissions.PlatformAdmin);

    public Task<Result<IdentityProviderResponse>> CreateIdentityProviderAsync(CreateIdentityProviderRequest request) =>
        ExecuteAsync(async () =>
        {
            RequirePlatformAdmin();
            var providerId = IdentityProvider.NormalizeProviderId(request.Id);
            if (UnitOfWork.Repository<IdentityProvider>().Query().ToArray()
                .Any(provider => provider.ProviderId.Equals(providerId, StringComparison.OrdinalIgnoreCase)))
            {
                throw new ApplicationException(409, "auth-provider-exists", "An identity provider with this ID already exists.");
            }

            var protectedSecret = string.IsNullOrWhiteSpace(request.ClientSecret)
                ? null
                : await secrets.ProtectAsync(request.ClientSecret);
            var provider = new IdentityProvider(Guid.NewGuid(), providerId, request.DisplayName, request.Kind,
                request.ClientId, protectedSecret, request.Authority, request.Scopes, request.Enabled,
                request.SortOrder, request.TenantRestriction, request.SubjectClaim, request.EmailClaim,
                request.DisplayNameClaim, Clock.UtcNow);
            await UnitOfWork.Repository<IdentityProvider>().AddAsync(provider);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("auth.provider.create", "IdentityProvider", provider.ProviderId,
                Serialize(new { provider.ProviderId, provider.DisplayName, provider.Kind, provider.Enabled }), "Authentication");
            return ToResponse(provider);
        }, Anex.Domain.Permissions.PlatformAdmin);

    public Task<Result<IdentityProviderResponse>> UpdateIdentityProviderAsync(string providerId,
        UpdateIdentityProviderRequest request) =>
        ExecuteAsync(async () =>
        {
            RequirePlatformAdmin();
            var provider = FindProvider(providerId);
            var protectedSecret = string.IsNullOrWhiteSpace(request.ClientSecret)
                ? null
                : await secrets.ProtectAsync(request.ClientSecret);
            provider.Update(request.DisplayName, request.Kind, request.ClientId, protectedSecret, request.Authority,
                request.Scopes, request.Enabled, request.SortOrder, request.TenantRestriction, request.SubjectClaim,
                request.EmailClaim, request.DisplayNameClaim, Clock.UtcNow);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("auth.provider.update", "IdentityProvider", provider.ProviderId,
                Serialize(new { provider.ProviderId, provider.DisplayName, provider.Kind, provider.Enabled }), "Authentication");
            return ToResponse(provider);
        }, Anex.Domain.Permissions.PlatformAdmin);

    public Task<Result<IdentityProviderTestResponse>> TestIdentityProviderAsync(string providerId) =>
        ExecuteAsync(async () =>
        {
            RequirePlatformAdmin();
            var provider = FindProvider(providerId);
            var external = await ToExternalProviderAsync(provider);
            var checkedAt = Clock.UtcNow;
            try
            {
                var message = await externalIdentityClient.TestAsync(external);
                await AuditAsync("auth.provider.test", "IdentityProvider", provider.ProviderId,
                    Serialize(new { provider.ProviderId, reachable = true }), "Authentication");
                return new IdentityProviderTestResponse(provider.ProviderId, true, message, checkedAt);
            }
            catch (ApplicationException exception)
            {
                await AuditAsync("auth.provider.test", "IdentityProvider", provider.ProviderId,
                    Serialize(new { provider.ProviderId, reachable = false, exception.Code }), "Authentication");
                return new IdentityProviderTestResponse(provider.ProviderId, false, exception.Message, checkedAt);
            }
            catch (Exception)
            {
                await AuditAsync("auth.provider.test", "IdentityProvider", provider.ProviderId,
                    Serialize(new { provider.ProviderId, reachable = false, code = "connection-failed" }), "Authentication");
                return new IdentityProviderTestResponse(provider.ProviderId, false,
                    "The identity provider could not be reached.", checkedAt);
            }
        }, Anex.Domain.Permissions.PlatformAdmin);

    public Task<Result<IReadOnlyList<IdentityProviderResponse>>> ReorderIdentityProvidersAsync(
        ReorderIdentityProvidersRequest request) =>
        ExecuteAsync<IReadOnlyList<IdentityProviderResponse>>(async () =>
        {
            RequirePlatformAdmin();
            if (request.ProviderIds.Count == 0 ||
                request.ProviderIds.Distinct(StringComparer.OrdinalIgnoreCase).Count() != request.ProviderIds.Count)
            {
                throw new ApplicationException(400, "invalid-provider-order", "Provider IDs must be unique and non-empty.");
            }

            var providers = UnitOfWork.Repository<IdentityProvider>().Query().ToArray();
            if (request.ProviderIds.Count != providers.Length ||
                request.ProviderIds.Any(id => providers.All(provider =>
                    !provider.ProviderId.Equals(id, StringComparison.OrdinalIgnoreCase))))
            {
                throw new ApplicationException(400, "invalid-provider-order", "The provider order must include every configured provider.");
            }

            var now = Clock.UtcNow;
            for (var index = 0; index < request.ProviderIds.Count; index++)
            {
                var provider = providers.Single(item =>
                    item.ProviderId.Equals(request.ProviderIds[index], StringComparison.OrdinalIgnoreCase));
                provider.SetSortOrder(index, now);
            }

            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("auth.provider.reorder", "IdentityProvider", "all",
                Serialize(new { providerIds = request.ProviderIds }), "Authentication");
            return providers.OrderBy(provider => provider.SortOrder).ThenBy(provider => provider.ProviderId)
                .Select(ToResponse).ToArray();
        }, Anex.Domain.Permissions.PlatformAdmin);

    private IdentityProvider FindProvider(string providerId) =>
        UnitOfWork.Repository<IdentityProvider>().Query().ToArray()
            .SingleOrDefault(provider => provider.ProviderId.Equals(providerId, StringComparison.OrdinalIgnoreCase))
        ?? throw new ApplicationException(404, "auth-provider-not-found", "The requested authentication provider is not configured.");

    private async Task<ExternalIdentityProvider> ToExternalProviderAsync(IdentityProvider provider)
    {
        var secret = string.IsNullOrWhiteSpace(provider.ProtectedClientSecret)
            ? string.Empty
            : await secrets.UnprotectAsync(provider.ProtectedClientSecret);
        return new ExternalIdentityProvider(provider.ProviderId, provider.DisplayName, provider.Kind, provider.ClientId,
            secret, provider.Authority, provider.Scopes, provider.TenantRestriction, provider.SubjectClaim,
            provider.EmailClaim, provider.DisplayNameClaim);
    }

    private static IdentityProviderResponse ToResponse(IdentityProvider provider) =>
        new(provider.ProviderId, provider.DisplayName, provider.Kind, provider.ClientId, provider.SecretConfigured,
            provider.Authority, provider.Scopes, provider.Enabled, provider.SortOrder, provider.TenantRestriction,
            provider.SubjectClaim, provider.EmailClaim, provider.DisplayNameClaim, provider.CreatedAt, provider.UpdatedAt);

    private void RequirePlatformAdmin() => Permissions.Current.Require(Anex.Domain.Permissions.PlatformAdmin);
}

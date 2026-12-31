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
// Modified for buyer acceptance and live journey hardening (2026-12-22).
// Modified for models.dev supplier and model selection (2026-12-22).
// Modified to list only configured catalog entries (2026-12-23).
// Modified to retain cached input pricing on personal supplier offers (2026-12-25).
// Modified to keep personal routes enabled when a supplier connection test fails (2026-12-25).
// Modified to explicitly track newly added personal model offers (2026-12-25).
// Modified to share employee catalog grants with personal routing (2026-12-31).
// Modified to validate personal supplier offers before applying connection changes (2026-12-31).

using Anex.Application.Common;
using Anex.Contracts.Catalog;
using Anex.Contracts.Common;
using Anex.Contracts.Employee;
using Anex.Core.Primitives;
using Anex.Domain;
using Anex.Domain.Iam;
using ApplicationException = Anex.Application.Common.ApplicationException;
using CatalogDomain = Anex.Domain.Catalog;
using EntityStatus = Anex.Domain.EntityStatus;
using ModelAlias = Anex.Domain.Catalog.ModelAlias;
using ModelCapabilities = Anex.Domain.Catalog.ModelCapabilities;
using ModelDefinition = Anex.Domain.Catalog.ModelDefinition;
using ModelPrice = Anex.Domain.Catalog.ModelPrice;
using ModelProtocol = Anex.Domain.ModelProtocol;
using PersonalModelOffer = Anex.Domain.Catalog.PersonalModelOffer;
using PersonalRoute = Anex.Domain.Routing.PersonalRoute;
using PersonalSupplier = Anex.Domain.Catalog.PersonalSupplier;
using Supplier = Anex.Domain.Catalog.Supplier;
using SupplierCredential = Anex.Domain.Catalog.SupplierCredential;

namespace Anex.Application.Catalog;

public sealed class CatalogService(IUnitOfWork unitOfWork, IPermissionContextAccessor permissions,
    IAuditWriter auditWriter, IApplicationClock clock, ITraceContextAccessor traceContext,
    ISecretProtector secrets, ISupplierProbe probe, IModelsDevCatalog modelsDev, IOutboundEndpointPolicy endpointPolicy)
    : ApplicationServiceBase(unitOfWork, permissions, auditWriter, clock, traceContext), ICatalogService
{
    public Task<Result<PagedResponse<SupplierSummary>>> GetSuppliersAsync(int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.SupplierRead);
            return PageAsync(UnitOfWork.Repository<Supplier>().Query(s => s.Credentials, s => s.Models)
                .OrderBy(s => s.Name).ToArray()
                .Where(s => s.Credentials.Count > 0 || s.Models.Any(m => m.ConfigurationSource != "ModelsDev"))
                .Select(s => ToSupplierSummary(s)).AsQueryable(), page, pageSize);
        }, Anex.Domain.Permissions.SupplierRead);

    public Task<Result<SupplierDetail>> GetSupplierAsync(string id) =>
        ExecuteAsync(async () =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.SupplierRead);
            var supplier = await UnitOfWork.Repository<Supplier>().FindAsync(ParseId(id)) ?? throw new KeyNotFoundException();
            var full = UnitOfWork.Repository<Supplier>().Query(s => s.Credentials, s => s.Models, s => s.Models).Single(s => s.Id == supplier.Id);
            return new SupplierDetail(ToSupplierSummary(full), full.Endpoint.ToString(), ParseAuthentication(full.AuthenticationMode),
                full.Credentials.Select(c => c.Id.ToString()).ToArray(),
                UnitOfWork.Repository<ModelDefinition>().Query(m => m.Prices, m => m.Aliases)
                    .Where(m => m.SupplierId == full.Id && (m.ConfigurationSource != "ModelsDev" || m.IsCustomOverride))
                    .ToArray().Select(m => ToModelSummary(m, true)).ToArray(),
                new SupplierDataPolicy(false, false, false, full.ZeroDataRetention, 0, full.DataPolicySummary),
                "Custom", full.Models.Select(m => m.Code).ToArray());
        }, Anex.Domain.Permissions.SupplierRead);

    public Task<Result<SupplierSummary>> CreateSupplierAsync(CreateSupplierRequest request) =>
        ExecuteAsync(async () =>
        {
            var supplier = new Supplier(Guid.NewGuid(), request.Name, DtoMapping.ToDomain(request.Protocol),
                OutboundEndpointValidator.Validate(request.Endpoint, endpointPolicy.AllowLoopback), request.AuthenticationMethod.ToString());
            supplier.UpdateConnection(request.Name, supplier.Endpoint, request.Region, supplier.AuthenticationMode,
                EntityStatus.Enabled, null, false, Clock.UtcNow);
            await UnitOfWork.Repository<Supplier>().AddAsync(supplier);
            if (!string.IsNullOrWhiteSpace(request.CredentialSecret))
            {
                supplier.AddCredential(Guid.NewGuid(), await secrets.ProtectAsync(request.CredentialSecret), null,
                    supplier.Endpoint, request.Region);
            }
            if (!string.IsNullOrWhiteSpace(request.CredentialReference))
            {
                await UnitOfWork.Repository<SupplierCredential>().AddAsync(new SupplierCredential(Guid.NewGuid(), supplier.Id,
                    string.Empty, request.CredentialReference, supplier.Endpoint, request.Region)
                {
                    Name = request.Name,
                    AuthenticationMode = supplier.AuthenticationMode
                });
            }

            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("supplier.create", "Supplier", supplier.Id.ToString(), Serialize(new { request.Name, request.Protocol, request.Region }));
            return ToSupplierSummary(supplier);
        }, Anex.Domain.Permissions.SupplierManage);

    public Task<Result<SupplierSummary>> UpdateSupplierAsync(string id, UpdateSupplierRequest request) =>
        ExecuteAsync(async () =>
        {
            var supplier = await UnitOfWork.Repository<Supplier>().FindAsync(ParseId(id)) ?? throw new KeyNotFoundException();
            supplier.UpdateConnection(request.Name, OutboundEndpointValidator.Validate(request.Endpoint, endpointPolicy.AllowLoopback), request.Region,
                request.AuthenticationMethod.ToString(), DtoMapping.ToDomain(request.Status),
                request.DataPolicy?.ComplianceStatement, request.DataPolicy?.ZeroDataRetentionSupported ?? false, Clock.UtcNow);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("supplier.update", "Supplier", id, Serialize(new { request.Name, request.Status }));
            return ToSupplierSummary(supplier);
        }, Anex.Domain.Permissions.SupplierManage);

    public Task<Result<DeleteResponse>> DeleteSupplierAsync(string id) =>
        ExecuteAsync(async () =>
        {
            var supplierId = ParseId(id);
            var supplier = await UnitOfWork.Repository<Supplier>().FindAsync(supplierId) ?? throw new KeyNotFoundException();
            if (UnitOfWork.Repository<ModelDefinition>().Query().Any(m => m.SupplierId == supplierId))
            {
                throw new ApplicationException(409, "supplier-in-use", "Disable or move the supplier's models before deleting it.");
            }

            UnitOfWork.Repository<Supplier>().Remove(supplier);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("supplier.delete", "Supplier", id);
            return new DeleteResponse(id, true);
        }, Anex.Domain.Permissions.SupplierManage);

    public Task<Result<SupplierCredentialSummary>> AddCredentialAsync(CreateSupplierCredentialRequest request) =>
        ExecuteAsync(async () =>
        {
            var supplier = await UnitOfWork.Repository<Supplier>().FindAsync(ParseId(request.SupplierId)) ?? throw new KeyNotFoundException();
            var encrypted = string.IsNullOrWhiteSpace(request.Secret) ? string.Empty : await secrets.ProtectAsync(request.Secret);
            var credential = new SupplierCredential(Guid.NewGuid(), supplier.Id, encrypted, request.VaultReference,
                OutboundEndpointValidator.Validate(request.Endpoint, endpointPolicy.AllowLoopback), request.Region)
            { Name = request.Name, AuthenticationMode = supplier.AuthenticationMode };
            await UnitOfWork.Repository<SupplierCredential>().AddAsync(credential);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("supplier.credential.create", "SupplierCredential", credential.Id.ToString(),
                Serialize(new { request.SupplierId, request.Name }), category: "Credential");
            return new SupplierCredentialSummary(credential.Id.ToString(), credential.Name, credential.Endpoint.ToString(),
                credential.Region, DtoMapping.ToContract(credential.Status), true, Clock.UtcNow, credential.LastUsedAt);
        }, Anex.Domain.Permissions.SupplierManage);

    public Task<Result<SupplierCredentialSummary>> ReplaceCredentialAsync(string id, ReplaceSupplierCredentialRequest request) =>
        ExecuteAsync(async () =>
        {
            var credential = await UnitOfWork.Repository<SupplierCredential>().FindAsync(ParseId(id)) ?? throw new KeyNotFoundException();
            if (string.IsNullOrWhiteSpace(request.Secret) && string.IsNullOrWhiteSpace(request.VaultReference))
            {
                throw new ApplicationException(400, "credential-required", "A secret or vault reference is required.");
            }

            credential.Replace(string.IsNullOrWhiteSpace(request.Secret) ? credential.EncryptedSecret : await secrets.ProtectAsync(request.Secret),
                request.VaultReference ?? credential.SecretReference);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("supplier.credential.rotate", "SupplierCredential", id, category: "Credential", organizationId: null);
            return new SupplierCredentialSummary(credential.Id.ToString(), credential.Name, credential.Endpoint.ToString(),
                credential.Region, DtoMapping.ToContract(credential.Status), true, Clock.UtcNow, credential.LastUsedAt);
        }, Anex.Domain.Permissions.SupplierManage);

    public Task<Result<SupplierHealthResponse>> TestSupplierAsync(string id) =>
        ExecuteAsync(async () =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.SupplierManage);
            var supplier = UnitOfWork.Repository<Supplier>().Query(s => s.Credentials).Single(s => s.Id == ParseId(id));
            var credential = supplier.Credentials.FirstOrDefault(c => c.Status == EntityStatus.Enabled)
                             ?? throw new ApplicationException(409, "credential-missing", "No enabled supplier credential is configured.");
            var result = await probe.ProbeAsync(supplier, credential);
            supplier.SetHealth(result.Healthy, (double)(result.ErrorRate ?? 0), result.LatencyMilliseconds ?? 0, Clock.UtcNow);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("supplier.test", "Supplier", id, Serialize(new { result.Healthy }), category: "Credential");
            return result;
        }, Anex.Domain.Permissions.SupplierManage);

    public Task<Result<PagedResponse<ModelSummary>>> GetModelsAsync(string? search, string? supplierId, int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.ModelRead);
            var id = ParseNullableId(supplierId);
            IQueryable<ModelDefinition> query = UnitOfWork.Repository<ModelDefinition>().Query(m => m.Prices, m => m.Aliases);
            if (id is not null)
            {
                query = query.Where(m => m.SupplierId == id);
            }

            var models = query.OrderBy(m => m.Code).ToArray()
                .Where(m => m.ConfigurationSource != "ModelsDev" || m.IsCustomOverride).ToArray();
            if (!string.IsNullOrWhiteSpace(search))
            {
                models = models.Where(m => m.Code.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    m.DisplayName.Contains(search, StringComparison.OrdinalIgnoreCase)).ToArray();
            }

            return PageAsync(models.Select(m => ToModelSummary(m, true)).AsQueryable(), page, pageSize);
        }, Anex.Domain.Permissions.ModelRead);

    public Task<Result<PagedResponse<Anex.Contracts.Employee.EmployeeModelSummary>>> GetEmployeeModelsAsync(string? search, string? capability) =>
        ExecuteAsync(() =>
        {
            var context = Permissions.Current;
            var models = ModelAccess.ForSubject(UnitOfWork, context, context.OrganizationId)
                .Where(m => m.Status == EntityStatus.Enabled && (m.ConfigurationSource != "ModelsDev" || m.IsCustomOverride))
                .OrderBy(m => m.Code).ThenBy(m => m.Id).ToArray()
                .Where(m => string.IsNullOrWhiteSpace(search) || m.DisplayName.Contains(search, StringComparison.OrdinalIgnoreCase))
                .Where(m => capability is null || capability.ToLowerInvariant() switch
                {
                    "code" => m.Description?.Contains("code", StringComparison.OrdinalIgnoreCase) ?? false,
                    "reasoning" => m.Description?.Contains("reason", StringComparison.OrdinalIgnoreCase) ?? false,
                    _ => true
                }).Select(ToEmployeeModelSummary).ToArray();
            return Task.FromResult(new PagedResponse<Anex.Contracts.Employee.EmployeeModelSummary>(models, 1, Math.Max(1, models.Length), models.Length));
        }, Anex.Domain.Permissions.ModelRead);

    public Task<Result<ModelDetail>> GetModelAsync(string id) =>
        ExecuteAsync(async () =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.ModelRead);
            var model = await UnitOfWork.Repository<ModelDefinition>().FindAsync(ParseId(id)) ?? throw new KeyNotFoundException();
            return new ModelDetail(ToModelSummary(model, true),
                UnitOfWork.Repository<ModelPrice>().Query().Where(p => p.ModelId == model.Id)
                    .OrderByDescending(p => p.EffectiveFrom).ToArray().Select(ToPrice).ToArray(),
                UnitOfWork.Repository<ModelAlias>().Query().Where(a => a.ModelId == model.Id)
                    .Select(a => new Anex.Contracts.Catalog.ModelAlias(a.Alias, null, ModelStatus.Active)).ToArray(),
                model.Description, model.ConfigurationSource, model.IsCustomOverride ? ["Custom"] : []);
        }, Anex.Domain.Permissions.ModelRead);

    public Task<Result<ModelSummary>> CreateModelAsync(CreateModelRequest request) =>
        ExecuteAsync(async () =>
        {
            var supplier = await UnitOfWork.Repository<Supplier>().FindAsync(ParseId(request.SupplierId)) ?? throw new KeyNotFoundException();
            var model = new ModelDefinition(Guid.NewGuid(), request.LogicalName, request.LogicalName, supplier.Id,
                DtoMapping.ToDomain(request.Protocol), request.UpstreamModelId, DtoMapping.ToDomain(request.Capabilities),
                request.Capabilities.ContextWindow, request.Capabilities.MaxOutputTokens);
            model.Update(model.Code, request.Description, model.Protocol, model.UpstreamModelId, model.Capabilities,
                model.ContextLength, model.MaxOutputTokens, Clock.UtcNow);
            model.Rename(request.LogicalName, request.LogicalName, request.Version ?? "1", Clock.UtcNow);
            model.ReplaceAliases(request.Aliases);
            model.SetStatus(ToDomainStatus(request.Status), Clock.UtcNow);
            if (request.Price is { } price)
            {
                model.AddPrice(price.InputPerMillionTokens, price.OutputPerMillionTokens, price.Currency,
                    price.EffectiveFrom, price.CachedInputPerMillionTokens);
            }

            await UnitOfWork.Repository<ModelDefinition>().AddAsync(model);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("model.create", "Model", model.Id.ToString(), Serialize(new { request.LogicalName, request.SupplierId }));
            return ToModelSummary(model, true);
        }, Anex.Domain.Permissions.ModelManage);

    public Task<Result<ModelSummary>> UpdateModelAsync(string id, UpdateModelRequest request) =>
        ExecuteAsync(async () =>
        {
            var model = await UnitOfWork.Repository<ModelDefinition>().FindAsync(ParseId(id)) ?? throw new KeyNotFoundException();
            var capabilities = DtoMapping.ToDomain(request.Capabilities);
            model.Update(request.LogicalName, request.Description, model.Protocol, request.UpstreamModelId, capabilities,
                request.Capabilities.ContextWindow, request.Capabilities.MaxOutputTokens, Clock.UtcNow);
            model.Rename(request.LogicalName, request.LogicalName, request.Version ?? model.Version, Clock.UtcNow);
            model.ReplaceAliases(request.Aliases);
            model.SetStatus(ToDomainStatus(request.Status), Clock.UtcNow);
            if (request.Price is { } price)
            {
                model.AddPrice(price.InputPerMillionTokens, price.OutputPerMillionTokens, price.Currency,
                    price.EffectiveFrom, price.CachedInputPerMillionTokens);
            }

            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("model.update", "Model", id, Serialize(new { request.LogicalName, request.Status }));
            return ToModelSummary(model, true);
        }, Anex.Domain.Permissions.ModelManage);

    public Task<Result<ModelsDevImportPreview>> PreviewModelsDevImportAsync(ModelsDevImportPreviewRequest request) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.ModelManage);
            return modelsDev.PreviewAsync(request);
        }, Anex.Domain.Permissions.ModelManage);

    public Task<Result<OperationResponse>> ImportModelsDevAsync(ModelsDevImportRequest request) =>
        ExecuteAsync(async () =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.ModelManage);
            var result = await modelsDev.ImportAsync(request);
            await AuditAsync("models-dev.import", "ModelCatalog", request.PreviewId, Serialize(new { request.PreserveCustomOverrides }));
            return result;
        }, Anex.Domain.Permissions.ModelManage);

    public Task<Result<PagedResponse<PersonalSupplierSummary>>> GetPersonalSuppliersAsync(int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            var suppliers = UnitOfWork.Repository<PersonalSupplier>().Query(s => s.Models)
                .Where(s => s.EmployeeId == Permissions.Current.SubjectId).OrderBy(s => s.Name).ToArray();
            var supplierIds = suppliers.Select(s => s.Id).ToArray();
            var modelsBySupplier = UnitOfWork.Repository<PersonalModelOffer>().Query()
                .Where(m => supplierIds.Contains(m.SupplierId)).ToArray().ToLookup(m => m.SupplierId);
            return PageAsync(suppliers.Select(s =>
            {
                var offers = (s.Models.Count > 0 ? s.Models.AsEnumerable() : modelsBySupplier[s.Id].AsEnumerable())
                    .Where(m => m.Status == EntityStatus.Enabled);
                return new PersonalSupplierSummary(s.Id.ToString(), s.EmployeeId.ToString(),
                    s.Name, DtoMapping.ToContract(s.Protocol), DtoMapping.ToContract(s.Status), s.IsEnterpriseDefault,
                    !string.IsNullOrWhiteSpace(s.EncryptedSecret), offers.Select(m => m.ModelName).ToArray(), s.Healthy, s.PolicyConfirmed);
            }).AsQueryable(), page, pageSize);
        });

    public Task<Result<PersonalSupplierDetail>> GetPersonalSupplierAsync(string id) =>
        ExecuteAsync(async () =>
        {
            var supplier = await UnitOfWork.Repository<PersonalSupplier>().FindAsync(ParseId(id)) ?? throw new KeyNotFoundException();
            EnsurePersonalOwner(supplier);
            return new PersonalSupplierDetail(ToPersonalSummary(supplier),
                supplier.IsEnterpriseDefault ? null : supplier.Endpoint.ToString(),
                ParseAuthentication(supplier.AuthenticationMode), supplier.Region,
                UnitOfWork.Repository<PersonalModelOffer>().Query()
                    .Where(m => m.SupplierId == supplier.Id && m.Status == EntityStatus.Enabled).ToArray()
                    .Select(m => new PersonalSupplierModel(m.ModelName, m.ModelName,
                        m.InputPricePerMillion is null || m.OutputPricePerMillion is null ? null :
                            new Anex.Contracts.Catalog.ModelPrice(m.Id.ToString(), m.ModelName, m.InputPricePerMillion.Value,
                                m.OutputPricePerMillion.Value, m.CachedInputPerMillion, m.Currency, DateTimeOffset.UtcNow))).ToArray(),
                new SupplierDataPolicy(false, false, false, supplier.ZeroDataRetention, 0, null));
        });

    public Task<Result<PersonalSupplierSummary>> CreatePersonalSupplierAsync(CreatePersonalSupplierRequest request) =>
        ExecuteAsync(async () =>
        {
            ValidatePersonalProtocol(DtoMapping.ToDomain(request.Protocol));
            if (!request.DataPolicyAccepted)
            {
                throw new ApplicationException(400, "policy-required", "The supplier data policy must be accepted.");
            }

            if (string.IsNullOrWhiteSpace(request.Secret))
            {
                throw new ApplicationException(400, "credential-required", "A supplier credential is required.");
            }

            var models = ValidatePersonalModels(request.Models);
            var supplier = new PersonalSupplier(Guid.NewGuid(), Permissions.Current.SubjectId, request.Name,
                DtoMapping.ToDomain(request.Protocol), OutboundEndpointValidator.Validate(request.Endpoint, endpointPolicy.AllowLoopback), request.AuthenticationMethod.ToString(),
                await secrets.ProtectAsync(request.Secret));
            supplier.UpdateConnection(request.Name, supplier.Endpoint, supplier.AuthenticationMode, request.Region,
                EntityStatus.Enabled, true, Clock.UtcNow);
            AddPersonalModels(supplier, models);
            await UnitOfWork.Repository<PersonalSupplier>().AddAsync(supplier);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("personal-supplier.create", "PersonalSupplier", supplier.Id.ToString(),
                Serialize(new { request.Name, request.Protocol }), category: "Credential", organizationId: Permissions.Current.OrganizationId);
            return ToPersonalSummary(supplier);
        });

    public Task<Result<PersonalSupplierSummary>> UpdatePersonalSupplierAsync(string id, UpdatePersonalSupplierRequest request) =>
        ExecuteAsync(async () =>
        {
            var supplier = UnitOfWork.Repository<PersonalSupplier>().Query(s => s.Models)
                .SingleOrDefault(s => s.Id == ParseId(id)) ?? throw new KeyNotFoundException();
            EnsurePersonalOwner(supplier);
            if (supplier.IsEnterpriseDefault)
            {
                throw new ApplicationException(403, "enterprise-default", "The enterprise default supplier cannot be modified.");
            }

            if (!request.DataPolicyAccepted)
            {
                throw new ApplicationException(400, "policy-required", "The supplier data policy must be accepted.");
            }

            var models = ValidatePersonalModels(request.Models);
            supplier.UpdateConnection(request.Name, OutboundEndpointValidator.Validate(request.Endpoint, endpointPolicy.AllowLoopback), request.AuthenticationMethod.ToString(), request.Region,
                DtoMapping.ToDomain(request.Status), true, Clock.UtcNow);
            if (!string.IsNullOrWhiteSpace(request.Secret))
            {
                supplier.ReplaceCredential(await secrets.ProtectAsync(request.Secret), Clock.UtcNow);
            }

            var requestedModels = models;
            var requestedNames = requestedModels.Select(model => model.ModelId).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var disabledOfferIds = new HashSet<Guid>();
            foreach (var offer in supplier.Models.Where(model => !requestedNames.Contains(model.ModelName)))
            {
                offer.Disable();
                disabledOfferIds.Add(offer.Id);
            }

            foreach (var model in requestedModels)
            {
                var inputPrice = model.Price?.InputPerMillionTokens;
                var outputPrice = model.Price?.OutputPerMillionTokens;
                var cachedPrice = model.Price?.CachedInputPerMillionTokens;
                var currency = model.Price?.Currency ?? "CNY";
                var existing = supplier.Models.FirstOrDefault(offer =>
                    string.Equals(offer.ModelName, model.ModelId, StringComparison.OrdinalIgnoreCase));
                if (existing is null)
                {
                    var created = supplier.AddModel(model.ModelId, model.ModelId, inputPrice, outputPrice, currency, 8192, cachedPrice);
                    await UnitOfWork.Repository<PersonalModelOffer>().AddAsync(created);
                }
                else
                {
                    existing.Update(model.ModelId, model.ModelId, inputPrice, outputPrice, currency, 8192, cachedPrice);
                }
            }

            if (supplier.Status != EntityStatus.Enabled || disabledOfferIds.Count > 0)
            {
                foreach (var route in UnitOfWork.Repository<Anex.Domain.Routing.PersonalRoute>().Query()
                             .Where(route => route.EmployeeId == supplier.EmployeeId &&
                                 route.Status == EntityStatus.Enabled && route.StopReason == null).ToArray())
                {
                    var referencesSupplier = route.PrimarySupplierId == supplier.Id || route.FallbackSupplierId == supplier.Id;
                    var referencesRemovedModel = disabledOfferIds.Contains(route.PrimaryModelOfferId) ||
                                                 (route.FallbackModelOfferId is { } fallback && disabledOfferIds.Contains(fallback));
                    if (referencesSupplier || referencesRemovedModel)
                    {
                        route.Stop("referenced-model-or-supplier-unavailable", Clock.UtcNow);
                    }
                }
            }

            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("personal-supplier.update", "PersonalSupplier", id, category: "Credential", organizationId: Permissions.Current.OrganizationId);
            return ToPersonalSummary(supplier);
        });

    public Task<Result<DeleteResponse>> DeletePersonalSupplierAsync(string id) =>
        ExecuteAsync(async () =>
        {
            var supplierId = ParseId(id);
            var supplier = await UnitOfWork.Repository<PersonalSupplier>().FindAsync(supplierId) ?? throw new KeyNotFoundException();
            EnsurePersonalOwner(supplier);
            var activeRoutes = UnitOfWork.Repository<PersonalRoute>().Query().Count(r => r.EmployeeId == supplier.EmployeeId &&
                r.Status == EntityStatus.Enabled && r.StopReason == null &&
                (r.PrimarySupplierId == supplierId || r.FallbackSupplierId == supplierId));
            if (!supplier.CanDelete(Clock.UtcNow, activeRoutes))
            {
                throw new ApplicationException(409, "supplier-in-use", "Disable the supplier's routes before deleting it.");
            }

            UnitOfWork.Repository<PersonalSupplier>().Remove(supplier);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("personal-supplier.delete", "PersonalSupplier", id, category: "Credential", organizationId: Permissions.Current.OrganizationId);
            return new DeleteResponse(id, true);
        });

    public Task<Result<SupplierHealthResponse>> TestPersonalSupplierAsync(string id) =>
        ExecuteAsync(async () =>
        {
            var supplier = await UnitOfWork.Repository<PersonalSupplier>().FindAsync(ParseId(id)) ?? throw new KeyNotFoundException();
            EnsurePersonalOwner(supplier);
            var result = await probe.ProbeAsync(supplier);
            supplier.SetHealth(result.Healthy, result.LatencyMilliseconds ?? 0, Clock.UtcNow);
            await UnitOfWork.SaveChangesAsync();
            return result;
        });

    private void EnsurePersonalOwner(PersonalSupplier supplier)
    {
        if (supplier.EmployeeId != Permissions.Current.SubjectId && !Permissions.Current.IsPlatformAdmin)
        {
            throw new UnauthorizedAccessException("Personal suppliers are visible only to their owner.");
        }
    }

    private static PersonalSupplierSummary ToPersonalSummary(PersonalSupplier supplier) =>
        new(supplier.Id.ToString(), supplier.EmployeeId.ToString(), supplier.Name, DtoMapping.ToContract(supplier.Protocol),
            DtoMapping.ToContract(supplier.Status), supplier.IsEnterpriseDefault, !string.IsNullOrWhiteSpace(supplier.EncryptedSecret),
            supplier.Models.Where(model => model.Status == EntityStatus.Enabled).Select(m => m.ModelName).ToArray(),
            supplier.Healthy, supplier.PolicyConfirmed);

    private static SupplierSummary ToSupplierSummary(Supplier supplier) =>
        new(supplier.Id.ToString(), supplier.Name, DtoMapping.ToContract(supplier.Protocol), supplier.Region,
            DtoMapping.ToContract(supplier.Status), supplier.Credentials.Count, supplier.Models.Count,
            supplier.LastCheckedAt, supplier.LastCheckedAt is null ? null : supplier.Healthy);

    private static EmployeeModelSummary ToEmployeeModelSummary(ModelDefinition model)
    {
        var capabilities = DtoMapping.ToContract(model.Capabilities);
        var status = model.Status == EntityStatus.Enabled ? ModelStatus.Active : model.Status == EntityStatus.Maintenance
            ? ModelStatus.Maintenance : model.Status == EntityStatus.Deprecated ? ModelStatus.Deprecated : ModelStatus.Inactive;
        var successRate = (decimal)model.SuccessRate;
        return new Anex.Contracts.Employee.EmployeeModelSummary(model.Id.ToString(), model.Code, model.DisplayName,
            model.Description ?? model.DisplayName, capabilities with { ContextWindow = model.ContextLength, MaxOutputTokens = model.MaxOutputTokens },
            status, successRate, (decimal)model.AverageLatencyMs, [], DtoMapping.ToContract(model.Protocol));
    }

    private static ModelSummary ToModelSummary(ModelDefinition model, bool includeUpstream)
    {
        var capabilities = DtoMapping.ToContract(model.Capabilities);
        return new ModelSummary(model.Id.ToString(), model.Code, includeUpstream ? model.UpstreamModelId : model.Code,
            includeUpstream ? model.SupplierId.ToString() : Guid.Empty.ToString(), DtoMapping.ToContract(model.Protocol),
            model.Version, model.Aliases.Select(a => a.Alias).ToArray(),
            capabilities with { ContextWindow = model.ContextLength, MaxOutputTokens = model.MaxOutputTokens },
            model.Status == EntityStatus.Enabled ? ModelStatus.Active : model.Status == EntityStatus.Maintenance
                ? ModelStatus.Maintenance : model.Status == EntityStatus.Deprecated ? ModelStatus.Deprecated : ModelStatus.Inactive,
            (decimal)model.SuccessRate, (decimal)model.AverageLatencyMs);
    }

    private static Anex.Contracts.Catalog.ModelPrice ToPrice(ModelPrice price) =>
        new(price.Id.ToString(), price.ModelId.ToString(), price.InputPerMillion, price.OutputPerMillion,
            price.CachedInputPerMillion, price.Currency, price.EffectiveFrom);

    private static PersonalSupplierOfferInput[] ValidatePersonalModels(IReadOnlyCollection<PersonalSupplierOfferInput> models)
    {
        if (models is not { Count: > 0 })
        {
            throw new ApplicationException(400, "personal-models-required", "A personal supplier requires at least one model.");
        }

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var normalized = new PersonalSupplierOfferInput[models.Count];
        var index = 0;
        foreach (var model in models)
        {
            var id = model.ModelId?.Trim();
            if (string.IsNullOrEmpty(id) || !ids.Add(id))
            {
                throw new ApplicationException(400, "duplicate-personal-model", "Personal model IDs must be non-empty and unique.");
            }

            if ((model.Price?.InputPerMillionTokens is null) != (model.Price?.OutputPerMillionTokens is null))
            {
                throw new ApplicationException(400, "incomplete-model-price", "Input and output prices must be provided together.");
            }

            normalized[index++] = model with { ModelId = id, DisplayName = id };
        }

        return normalized;
    }

    private static void AddPersonalModels(PersonalSupplier supplier, IReadOnlyCollection<PersonalSupplierOfferInput> models)
    {
        foreach (var model in models)
        {
            supplier.AddModel(model.ModelId, model.ModelId, model.Price?.InputPerMillionTokens,
                model.Price?.OutputPerMillionTokens, model.Price?.Currency ?? "CNY", 8192,
                model.Price?.CachedInputPerMillionTokens);
        }
    }

    private static void ValidatePersonalProtocol(Anex.Domain.ModelProtocol protocol)
    {
        if (protocol is not (Anex.Domain.ModelProtocol.OpenAiCompletions or Anex.Domain.ModelProtocol.OpenAiResponses or Anex.Domain.ModelProtocol.AnthropicMessages))
        {
            throw new ApplicationException(400, "unsupported-personal-protocol", "Personal routes support only OpenAI and Anthropic native protocols.");
        }
    }

    private static EntityStatus ToDomainStatus(ModelStatus status) => status switch
    {
        ModelStatus.Active => EntityStatus.Enabled,
        ModelStatus.Maintenance => EntityStatus.Maintenance,
        ModelStatus.Deprecated => EntityStatus.Deprecated,
        _ => EntityStatus.Disabled
    };

    private static SupplierAuthenticationMethod ParseAuthentication(string value) =>
        Enum.TryParse<SupplierAuthenticationMethod>(value, true, out var parsed) ? parsed : SupplierAuthenticationMethod.BearerToken;

    private static Guid? ParseNullableId(string? value) => string.IsNullOrWhiteSpace(value) ? null : ParseId(value);
}

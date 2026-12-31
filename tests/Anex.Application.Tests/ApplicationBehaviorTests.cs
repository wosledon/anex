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
// Modified to add scoped API key authentication (2026-12-23).
// Modified for models.dev supplier and model selection (2026-12-22).
// Modified to stop automatic models.dev catalog sync (2026-12-23).
// Modified to register currency conversion for cost tests (2026-12-25).
// Modified to cover usage reservation settlement, release, and expiry recovery (2026-12-25).
// Modified to cover personal supplier updates preserving offer identity and stopping routes (2026-12-25).
// Modified to cover admin identity provider management (2026-12-25).
// Modified to cover fractional monetary quota limits (2026-12-29).
// Modified to cover reservation-scoped settlement and budget currency safety (2026-12-29).
// Modified to cover organization boundaries, quota subjects, and outbound address safety (2026-12-29).
// Modified to cover auxiliary pagination, bounded cursor queries, and download disposal (2026-12-30).
// Modified to verify model grant revocation stops bound personal routes (2026-12-31).
// Modified to cover legacy route identity and compatible supplier protocols (2026-12-31).
// Modified to exercise explicit personal supplier price inputs (2026-12-31).
// Modified to verify migration impact, stale confirmations and member-only transfers (2026-12-31).
// Modified to cover slow outcomes, scoped call filtering and full-period percentiles (2026-12-31).
// Modified to cover renamed suppliers and unbounded call analysis (2026-12-31).
// Modified to verify distinct personal and audit approval scopes (2026-12-31).
// Modified to verify private activity, call summaries, filtering and export (2026-12-31).

using System.Linq.Expressions;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Anex.Application.Catalog;
using Anex.Application.Common;
using Anex.Application.Configuration;
using Anex.Application.Cost;
using Anex.Application.Gateway;
using Anex.Application.Iam;
using Anex.Application.Resources;
using Anex.Application.Routing;
using Anex.Application.Security;
using Anex.Application.Telemetry;
using Anex.Contracts.Auth;
using Anex.Contracts.Catalog;
using Anex.Contracts.Common;
using Anex.Contracts.Identity;
using Anex.Contracts.Protocols;
using Anex.Contracts.Routing;
using Anex.Contracts.Telemetry;
using Anex.Core.Primitives;
using Anex.Domain;
using Anex.Domain.Cost;
using Anex.Domain.Gateway;
using Anex.Domain.Iam;
using Anex.Domain.Security;
using Anex.Domain.Telemetry;
using Microsoft.Extensions.DependencyInjection;
using ApplicationException = Anex.Application.Common.ApplicationException;
using Supplier = Anex.Domain.Catalog.Supplier;

namespace Anex.Application.Tests;

public sealed class ApplicationBehaviorTests
{
    [Fact]
    public async Task ApiKeysAreStoredHashedScopedAndRevocable()
    {
        var fixture = new Fixture();
        var userId = Guid.NewGuid();
        var organizationId = Guid.NewGuid();
        await fixture.UnitOfWork.Repository<User>().AddAsync(new User(userId, "api-key-user", "API Key User",
            "api-key@anex.invalid", organizationId));
        fixture.Permissions.Current = new PermissionContext(userId, organizationId, DataScopeKind.Self,
            [Permissions.ModelInvoke, Permissions.ModelRead, Permissions.QuotaRead, Permissions.CallRead],
            [], null, Guid.NewGuid(), "device");
        var service = fixture.GetService<ApiKeyService>(services => services.AddScoped<IApiKeyService, ApiKeyService>());

        var created = await service.CreateApiKeyAsync(new CreateApiKeyRequest("ci-key", ["model:invoke", "model:read"]));
        Assert.True(created.IsSuccess, created.Error?.ToString());
        var stored = fixture.UnitOfWork.Repository<ApiKey>().Query().Single();
        Assert.NotEqual(created.Value.Secret, stored.KeyHash);
        Assert.DoesNotContain(created.Value.Secret, stored.KeyHash);
        Assert.Equal(created.Value.ApiKey.KeyPrefix, stored.KeyPrefix);
        Assert.Equal("model:invoke model:read", stored.Scopes);

        var authenticated = await service.AuthenticateAsync(created.Value.Secret);
        Assert.NotNull(authenticated);
        Assert.Equal(userId, authenticated.SubjectId);
        Assert.Equal(organizationId, authenticated.OrganizationId);
        Assert.Equal("model:invoke model:read", authenticated.Scopes);

        var escalated = await service.CreateApiKeyAsync(new CreateApiKeyRequest("bad", ["platform:admin"]));
        Assert.True(escalated.IsFailure);
        Assert.Equal(ResultErrorKind.Validation, escalated.Error!.Kind);

        var revoked = await service.RevokeApiKeyAsync(created.Value.ApiKey.Id, new RevokeApiKeyRequest("done"));
        Assert.True(revoked.IsSuccess, revoked.Error?.ToString());
        Assert.Equal(Anex.Contracts.Common.EntityStatus.Disabled, revoked.Value.Status);
        Assert.Null(await service.AuthenticateAsync(created.Value.Secret));
    }

    [Fact]
    public async Task OrganizationAdminCanManageOnlyAuthorizedSubtree()
    {
        var fixture = new Fixture();
        var root = new Organization(Guid.NewGuid(), "Root", "ROOT", null, 0);
        var other = new Organization(Guid.NewGuid(), "Other", "OTHER", null, 1);
        await fixture.UnitOfWork.Repository<Organization>().AddAsync(root);
        await fixture.UnitOfWork.Repository<Organization>().AddAsync(other);
        fixture.Permissions.Current = new PermissionContext(Guid.NewGuid(), root.Id, DataScopeKind.Organization,
            [Permissions.OrganizationRead, Permissions.OrganizationManage], [root.Id]);
        var service = fixture.GetService<IdentityService>(s => s.AddScoped<IIdentityService, IdentityService>());

        var created = await service.CreateOrganizationAsync(new CreateOrganizationNodeRequest(root.Id.ToString(), "Child", "CHILD", null, 0, null));
        Assert.True(created.IsSuccess);
        var denied = await service.GetOrganizationAsync(other.Id.ToString());
        Assert.True(denied.IsFailure);
        Assert.Equal(ResultErrorKind.Forbidden, denied.Error!.Kind);
    }

    [Fact]
    public async Task PersonalSupplierSecretIsWriteOnlyAndOwnedByEmployee()
    {
        var fixture = new Fixture();
        fixture.Permissions.Current = fixture.EmployeeContext();
        var service = fixture.GetService<CatalogService>(s => s.AddScoped<ICatalogService, CatalogService>());
        var request = new CreatePersonalSupplierRequest("Personal", Anex.Contracts.Catalog.ModelProtocol.OpenAiChatCompletions,
            "http://127.0.0.1:8787/v1", SupplierAuthenticationMethod.BearerToken, "super-secret", null,
            [new PersonalSupplierOfferInput("offer", "model", null)], true);

        var created = await service.CreatePersonalSupplierAsync(request);
        Assert.True(created.IsSuccess);
        Assert.True(created.Value.CredentialConfigured);
        Assert.DoesNotContain("super-secret", created.Value.Name);
        var storedSupplier = fixture.UnitOfWork.Repository<Anex.Domain.Catalog.PersonalSupplier>().Query()
            .Single(item => item.Id.ToString() == created.Value.Id);
        foreach (var offer in storedSupplier.Models)
        {
            await fixture.UnitOfWork.Repository<Anex.Domain.Catalog.PersonalModelOffer>().AddAsync(offer);
        }

        var list = await service.GetPersonalSuppliersAsync(1, 50);
        Assert.Contains("offer", list.Value.Items.Single().ModelIds);
        Assert.True(list.Value.Items.Single().PolicyConfirmed);
        var detail = await service.GetPersonalSupplierAsync(created.Value.Id);
        Assert.Equal("offer", detail.Value.Models.Single().ModelId);
        var routing = fixture.GetService<RoutingService>(s => s.AddScoped<IRoutingService, RoutingService>());
        var route = await routing.CreatePersonalRouteAsync(new CreatePersonalRouteRequest("model", "model",
            PersonalRouteStrategy.Priority, created.Value.Id, "offer"));
        Assert.True(route.IsSuccess, route.Error?.ToString());

        fixture.Permissions.Current = fixture.EmployeeContext(Guid.NewGuid());
        var denied = await service.GetPersonalSupplierAsync(created.Value.Id);
        Assert.True(denied.IsFailure);
        Assert.Equal(ResultErrorKind.Forbidden, denied.Error!.Kind);
    }

    [Fact]
    public async Task PersonalRouteMustReferenceAnOwnedSupplierAndOffer()
    {
        var fixture = new Fixture();
        var context = fixture.EmployeeContext();
        fixture.Permissions.Current = context;
        var supplier = new Anex.Domain.Catalog.PersonalSupplier(Guid.NewGuid(), context.SubjectId, "Personal",
            Anex.Domain.ModelProtocol.OpenAiCompletions, new Uri("https://personal.invalid/v1"), "BearerToken", "encrypted");
        supplier.ConfirmPolicy(false, fixture.Clock.UtcNow);
        supplier.AddModel("model", "upstream", 1, 2, "CNY", 8192);
        await fixture.UnitOfWork.Repository<Anex.Domain.Catalog.PersonalSupplier>().AddAsync(supplier);
        var offer = supplier.Models.Single();
        await fixture.UnitOfWork.Repository<Anex.Domain.Catalog.PersonalModelOffer>().AddAsync(offer);
        var service = fixture.GetService<RoutingService>(s => s.AddScoped<IRoutingService, RoutingService>());
        var request = new CreatePersonalRouteRequest("model", "model", PersonalRouteStrategy.LowestCost,
            supplier.Id.ToString(), offer.Id.ToString(), null, null, Anex.Contracts.Common.EntityStatus.Active);

        var created = await service.CreatePersonalRouteAsync(request);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.Equal(PersonalRouteStrategy.LowestCost, created.Value.Strategy);

        var invalid = await service.CreatePersonalRouteAsync(request with { PrimaryModelId = Guid.NewGuid().ToString() });
        Assert.True(invalid.IsFailure);
        Assert.Equal("invalid-model", invalid.Error!.Code);

        var model = new Anex.Domain.Catalog.ModelDefinition(Guid.NewGuid(), "model", "Model", Guid.NewGuid(),
            Anex.Domain.ModelProtocol.OpenAiCompletions, "upstream", Anex.Domain.Catalog.ModelCapabilities.Text, 4096, 512);
        await fixture.UnitOfWork.Repository<Anex.Domain.Catalog.ModelDefinition>().AddAsync(model);
        var named = await service.CreatePersonalRouteAsync(request with { ModelId = model.Id.ToString(), ModelName = "Daily coding" });
        Assert.True(named.IsSuccess, named.Error?.ToString());
        var routes = fixture.UnitOfWork.Repository<Anex.Domain.Routing.PersonalRoute>().Query().ToDictionary(r => r.Id);
        Assert.Null(routes[Guid.Parse(created.Value.Id)].ModelDefinitionId);
        Assert.Equal(model.Id, routes[Guid.Parse(named.Value.Id)].ModelDefinitionId);
    }

    [Fact]
    public async Task BoundPersonalRoutesRequireAccessAndStopWhenTheModelIsRevoked()
    {
        var fixture = new Fixture();
        var context = fixture.EmployeeContext();
        fixture.Permissions.Current = context;
        await fixture.UnitOfWork.Repository<User>().AddAsync(new User(context.SubjectId, "route-owner", "Route owner",
            "owner@example.invalid", context.OrganizationId!.Value));
        var model = new Anex.Domain.Catalog.ModelDefinition(Guid.NewGuid(), "company-code", "Company model", Guid.NewGuid(),
            Anex.Domain.ModelProtocol.OpenAiCompletions, "upstream", Anex.Domain.Catalog.ModelCapabilities.Text, 4096, 512);
        var otherGrant = new ModelGrant { ModelId = Guid.NewGuid(), UserId = context.SubjectId };
        await fixture.UnitOfWork.Repository<Anex.Domain.Catalog.ModelDefinition>().AddAsync(model);
        await fixture.UnitOfWork.Repository<ModelGrant>().AddAsync(otherGrant);
        var supplier = new Anex.Domain.Catalog.PersonalSupplier(Guid.NewGuid(), context.SubjectId, "Owned",
            Anex.Domain.ModelProtocol.OpenAiCompletions, new Uri("https://personal.invalid/v1"), "BearerToken", "encrypted");
        supplier.ConfirmPolicy(false, fixture.Clock.UtcNow);
        var offerName = Guid.NewGuid().ToString();
        var offer = supplier.AddModel(offerName, "Upstream", null, null, "CNY", 4096);
        await fixture.UnitOfWork.Repository<Anex.Domain.Catalog.PersonalSupplier>().AddAsync(supplier);
        await fixture.UnitOfWork.Repository<Anex.Domain.Catalog.PersonalModelOffer>().AddAsync(offer);
        var service = fixture.GetService<RoutingService>(s => s.AddScoped<IRoutingService, RoutingService>());
        var request = new CreatePersonalRouteRequest(model.Id.ToString(), "Daily coding", PersonalRouteStrategy.Priority,
            supplier.Id.ToString(), offer.ModelName);

        var incompatible = new Anex.Domain.Catalog.PersonalSupplier(Guid.NewGuid(), context.SubjectId, "Other protocol",
            Anex.Domain.ModelProtocol.AnthropicMessages, new Uri("https://personal.invalid"), "ApiKey", "encrypted");
        incompatible.ConfirmPolicy(false, fixture.Clock.UtcNow);
        var incompatibleOffer = incompatible.AddModel("offer", "upstream", null, null, "CNY", 4096);
        await fixture.UnitOfWork.Repository<Anex.Domain.Catalog.PersonalSupplier>().AddAsync(incompatible);
        await fixture.UnitOfWork.Repository<Anex.Domain.Catalog.PersonalModelOffer>().AddAsync(incompatibleOffer);
        var denied = await service.CreatePersonalRouteAsync(request);
        Assert.Equal(ResultErrorKind.NotFound, denied.Error!.Kind);
        otherGrant.ModelId = model.Id;
        var invalid = await service.CreatePersonalRouteAsync(request with { BackupSupplierId = incompatible.Id.ToString(), BackupModelId = "offer" });
        Assert.Equal("protocol-mismatch", invalid.Error!.Code);
        var created = await service.CreatePersonalRouteAsync(request);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        var bound = fixture.UnitOfWork.Repository<Anex.Domain.Routing.PersonalRoute>().Query().Single();
        Assert.Equal(model.Id, bound.ModelDefinitionId);
        Assert.Equal(offer.Id, bound.PrimaryModelOfferId);
        await fixture.UnitOfWork.Repository<ModelGrant>().AddAsync(new ModelGrant { ModelId = Guid.NewGuid(), UserId = context.SubjectId });
        otherGrant.Enabled = false;
        var update = new UpdatePersonalRouteRequest("Renamed", PersonalRouteStrategy.Priority,
            supplier.Id.ToString(), offer.ModelName, Anex.Contracts.Common.EntityStatus.Active);
        var deniedUpdate = await service.UpdatePersonalRouteAsync(created.Value.Id, update);
        Assert.Equal(ResultErrorKind.Conflict, deniedUpdate.Error!.Kind);
        Assert.Equal("Daily coding", fixture.UnitOfWork.Repository<Anex.Domain.Routing.PersonalRoute>().Query().Single().ModelName);

        var stopped = await service.GetPersonalRoutesAsync(1, 50);
        var route = Assert.Single(stopped.Value.Items);
        Assert.Equal(Anex.Contracts.Common.EntityStatus.Disabled, route.Status);
        Assert.Equal("referenced-model-or-supplier-unavailable", route.StopReason);
    }

    [Fact]
    public async Task LegacyPersonalRoutesUseTheAuthorizedCodeUntilTheirSupplierPolicyIsRevoked()
    {
        var fixture = new Fixture();
        var context = fixture.EmployeeContext();
        fixture.Permissions.Current = context;
        await fixture.UnitOfWork.Repository<User>().AddAsync(new User(context.SubjectId, "legacy-owner", "Route owner",
            "owner@example.invalid", context.OrganizationId!.Value));
        var model = new Anex.Domain.Catalog.ModelDefinition(Guid.NewGuid(), "legacy-code", "Company model", Guid.NewGuid(),
            Anex.Domain.ModelProtocol.OpenAiCompletions, "upstream", Anex.Domain.Catalog.ModelCapabilities.Text, 4096, 512);
        await fixture.UnitOfWork.Repository<Anex.Domain.Catalog.ModelDefinition>().AddAsync(model);
        var supplier = new Anex.Domain.Catalog.PersonalSupplier(Guid.NewGuid(), context.SubjectId, "Owned",
            Anex.Domain.ModelProtocol.OpenAiCompletions, new Uri("https://personal.invalid/v1"), "BearerToken", "encrypted");
        supplier.ConfirmPolicy(false, fixture.Clock.UtcNow);
        var offer = supplier.AddModel("offer", "upstream", null, null, "CNY", 4096);
        await fixture.UnitOfWork.Repository<Anex.Domain.Catalog.PersonalSupplier>().AddAsync(supplier);
        await fixture.UnitOfWork.Repository<Anex.Domain.Catalog.PersonalModelOffer>().AddAsync(offer);
        var route = new Anex.Domain.Routing.PersonalRoute(Guid.NewGuid(), context.SubjectId, model.Code,
            Anex.Domain.RouteStrategy.Priority, supplier.Id, offer.Id, null, null);
        await fixture.UnitOfWork.Repository<Anex.Domain.Routing.PersonalRoute>().AddAsync(route);
        var service = fixture.GetService<RoutingService>(s => s.AddScoped<IRoutingService, RoutingService>());

        var summary = Assert.Single((await service.GetPersonalRoutesAsync(1, 50)).Value.Items);
        Assert.Equal(model.Code, summary.ModelId);
        Assert.Null(route.ModelDefinitionId);
        var renamed = await service.UpdatePersonalRouteAsync(route.Id.ToString(), new UpdatePersonalRouteRequest("Alias",
            PersonalRouteStrategy.Priority, supplier.Id.ToString(), offer.Id.ToString(), Anex.Contracts.Common.EntityStatus.Active));
        Assert.Equal("model-unavailable", renamed.Error!.Code);

        supplier.UpdateConnection(supplier.Name, supplier.Endpoint, supplier.AuthenticationMode, null,
            Anex.Domain.EntityStatus.Enabled, false, fixture.Clock.UtcNow);
        var stopped = Assert.Single((await service.GetPersonalRoutesAsync(1, 50)).Value.Items);
        Assert.Equal(Anex.Contracts.Common.EntityStatus.Disabled, stopped.Status);
    }

    [Fact]
    public async Task EventUploadIsIdempotentAndRejectsRawContent()
    {
        var fixture = new Fixture();
        fixture.Permissions.Current = fixture.EmployeeContext();
        var service = fixture.GetService<TelemetryService>(s => s.AddScoped<ITelemetryService, TelemetryService>());
        var envelope = new EventEnvelope("event-1", 1, EventTypes.PromptUsed, fixture.Clock.UtcNow,
            fixture.Permissions.Current.SubjectId.ToString(), fixture.Permissions.Current.OrganizationId!.Value.ToString(),
            fixture.Permissions.Current.SessionId!.Value.ToString(), "device", null, null, TraceId.New(),
            Json("{\"resource_id\":\"prompt-1\",\"content_hash\":\"hash\",\"registered\":true}"));

        var first = await service.UploadEventsAsync(new EventBatchUploadRequest([envelope]));
        var second = await service.UploadEventsAsync(new EventBatchUploadRequest([envelope]));
        Assert.Equal(1, first.Value.AcceptedCount);
        Assert.Equal(1, second.Value.DuplicateCount);

        var raw = envelope with { EventId = "event-2", Payload = Json("{\"rawPrompt\":\"secret\"}") };
        var rejected = await service.UploadEventsAsync(new EventBatchUploadRequest([raw]));
        Assert.Equal(1, rejected.Value.RejectedCount);
    }

    [Fact]
    public async Task EmployeeTransferChangesOnlySelectedMembershipsAndRevokesTheirSessions()
    {
        var fixture = new Fixture();
        var (service, source, target, employee) = await fixture.CreateMigrationScenarioAsync();
        var other = new User(Guid.NewGuid(), "unmoved", "Unmoved", string.Empty, source.Id);
        await fixture.UnitOfWork.Repository<User>().AddAsync(other);
        var request = new OrganizationMigrationPreviewRequest(source.Id.ToString(), EmployeeIds: [employee.Id.ToString()],
            TargetOrganizationId: target.Id.ToString());
        var preview = await service.PreviewMigrationAsync(request);
        Assert.True(preview.IsSuccess, preview.Error?.ToString());
        Assert.Equal(1, preview.Value.AffectedEmployeeCount);
        Assert.Equal(1, preview.Value.AffectedSessionCount);
        Assert.Equal("User", Assert.Single(preview.Value.Changes).EntityType);
        var confirmation = new ExecuteOrganizationMigrationRequest(preview.Value.PreviewId, preview.Value.ConfirmationToken);
        var wrongToken = await service.ExecuteMigrationAsync(confirmation with { ConfirmationToken = "wrong" });
        Assert.Equal("invalid-confirmation", wrongToken.Error!.Code);
        var result = await service.ExecuteMigrationAsync(confirmation);
        Assert.True(result.IsSuccess, result.Error?.ToString());
        Assert.Equal(target.Id, employee.OrganizationId);
        Assert.Equal(source.Id, other.OrganizationId);
        Assert.Equal(source.ParentId, target.ParentId);
        Assert.Equal(Anex.Domain.EntityStatus.Disabled, Assert.Single(employee.Sessions).Status);
        Assert.Equal(Anex.Domain.EntityStatus.Enabled, Assert.Single(employee.PersonalRoutes).Status);
        Assert.True((await service.ExecuteMigrationAsync(confirmation)).IsFailure);
    }

    [Fact]
    public async Task SubtreeMigrationRejectsInvalidParentsAndRechecksThePreview()
    {
        var fixture = new Fixture();
        var (service, source, target, employee) = await fixture.CreateMigrationScenarioAsync();
        var child = new Organization(Guid.NewGuid(), "Child", "CHILD", source.Id, 0);
        await fixture.UnitOfWork.Repository<Organization>().AddAsync(child);
        Assert.True((await service.PreviewMigrationAsync(new(source.Id.ToString(), child.Id.ToString()))).IsFailure);
        Assert.True((await service.PreviewMigrationAsync(new(source.ParentId!.Value.ToString(), target.Id.ToString()))).IsFailure);
        Assert.True((await service.PreviewMigrationAsync(new(source.Id.ToString(), target.Id.ToString(),
            EmployeeIds: [employee.Id.ToString()], TargetOrganizationId: target.Id.ToString()))).IsFailure);
        var request = new OrganizationMigrationPreviewRequest(source.Id.ToString(), target.Id.ToString(), SortOrder: 42);
        var preview = await service.PreviewMigrationAsync(request);
        Assert.Equal(2, preview.Value.AffectedOrganizationCount);
        Assert.Equal(1, preview.Value.AffectedEmployeeCount);
        var confirmation = new ExecuteOrganizationMigrationRequest(preview.Value.PreviewId, preview.Value.ConfirmationToken);
        var originalParent = source.ParentId;
        var administrator = fixture.Permissions.Current;
        employee.ChangeOrganization(child.Id);
        var stale = await service.ExecuteMigrationAsync(confirmation);
        Assert.Equal("stale-preview", stale.Error!.Code);
        Assert.Equal(originalParent, source.ParentId);
        Assert.Equal(Anex.Domain.EntityStatus.Enabled, Assert.Single(employee.Sessions).Status);
        Assert.True((await service.MoveOrganizationAsync(source.Id.ToString(), new(target.Id.ToString(), 1, 0))).IsFailure);

        var fresh = (await service.PreviewMigrationAsync(request)).Value;
        fixture.Permissions.Current = fixture.Permissions.Current with { SubjectId = Guid.NewGuid() };
        Assert.True((await service.ExecuteMigrationAsync(new(fresh.PreviewId, fresh.ConfirmationToken))).IsFailure);
        fixture.Permissions.Current = administrator;
        var confirmed = await service.ExecuteMigrationAsync(new(fresh.PreviewId, fresh.ConfirmationToken));
        Assert.True(confirmed.IsSuccess, confirmed.Error?.ToString());
        Assert.Equal(2, confirmed.Value.AffectedOrganizationCount);
        Assert.Equal(target.Id, source.ParentId);
        Assert.Equal(42, source.SortOrder);
        Assert.Equal(child.Id, employee.OrganizationId);
        Assert.Equal(Anex.Domain.EntityStatus.Disabled, Assert.Single(employee.Sessions).Status);
    }

    [Fact]
    public async Task MigrationRequiresCurrentDestinationAccessAndAnUnexpiredPreview()
    {
        var fixture = new Fixture();
        var (service, source, target, employee) = await fixture.CreateMigrationScenarioAsync();
        var request = new OrganizationMigrationPreviewRequest(source.Id.ToString(), EmployeeIds: [employee.Id.ToString()],
            TargetOrganizationId: target.Id.ToString());
        var preview = (await service.PreviewMigrationAsync(request)).Value;
        var administrator = fixture.Permissions.Current;
        fixture.Permissions.Current = new PermissionContext(administrator.SubjectId, source.Id, DataScopeKind.Organization,
            [Permissions.OrganizationManage, Permissions.UserManage], [source.Id]);
        var forbidden = await service.ExecuteMigrationAsync(new(preview.PreviewId, preview.ConfirmationToken));
        Assert.Equal(ResultErrorKind.Forbidden, forbidden.Error!.Kind);
        Assert.Equal(source.Id, employee.OrganizationId);
        fixture.Permissions.Current = administrator;
        fixture.Clock.Advance(TimeSpan.FromMinutes(11));
        var expired = await service.ExecuteMigrationAsync(new(preview.PreviewId, preview.ConfirmationToken));
        Assert.Equal("invalid-confirmation", expired.Error!.Code);
        target.Disable(fixture.Clock.UtcNow);
        Assert.True((await service.PreviewMigrationAsync(request)).IsFailure);
        Assert.Equal(source.Id, employee.OrganizationId);
    }

    [Fact]
    public async Task RoleDelegationCannotGrantPlatformAdminOrUndelegablePermissions()
    {
        var fixture = new Fixture();
        var organization = new Organization(Guid.NewGuid(), "Root", "ROOT", null, 0);
        await fixture.UnitOfWork.Repository<Organization>().AddAsync(organization);
        var managerId = Guid.NewGuid();
        fixture.Permissions.Current = new PermissionContext(managerId, organization.Id, DataScopeKind.Organization,
            Anex.Domain.Permissions.NodeAdmin, [organization.Id]);
        var platformRole = new Role(Guid.NewGuid(), "PlatformAdmin", "Platform");
        platformRole.Permissions.Add(new RolePermission { RoleId = platformRole.Id, Permission = Anex.Domain.Permissions.PlatformAdmin });
        await fixture.UnitOfWork.Repository<Role>().AddAsync(platformRole);
        var service = fixture.GetService<IdentityService>(s => s.AddScoped<IIdentityService, IdentityService>());

        var reserved = await service.CreateUserAsync(new CreateUserRequest(null, "User", null, organization.Id.ToString(),
            [platformRole.Id.ToString()]));
        Assert.True(reserved.IsFailure);
        Assert.Equal("platform-admin-reserved", reserved.Error!.Code);

        var escalation = await service.CreateRoleAsync(new CreateRoleRequest("Escalated", null,
            [Anex.Domain.Permissions.SupplierManage]));
        Assert.True(escalation.IsFailure);
        Assert.Equal("permission-delegation", escalation.Error!.Code);

        var whitespaceReserved = await service.CreateRoleAsync(new CreateRoleRequest(" PlatformAdmin ", null,
            [Anex.Domain.Permissions.UserRead]));
        Assert.True(whitespaceReserved.IsFailure);
        Assert.Equal("platform-admin-reserved", whitespaceReserved.Error!.Code);
        var customRole = new Role(Guid.NewGuid(), "Custom", "Custom", false);
        await fixture.UnitOfWork.Repository<Role>().AddAsync(customRole);
        var reservedUpdate = await service.UpdateRoleAsync(customRole.Id.ToString(),
            new UpdateRoleRequest(" PlatformAdmin ", null, [Anex.Domain.Permissions.UserRead]));
        Assert.True(reservedUpdate.IsFailure);
        Assert.Equal("platform-admin-reserved", reservedUpdate.Error!.Code);

        var self = new User(Guid.NewGuid(), "self", "Self", "self@example.invalid", organization.Id);
        await fixture.UnitOfWork.Repository<User>().AddAsync(self);
        fixture.Permissions.Current = fixture.Permissions.Current with { SubjectId = self.Id };
        var selfEscalation = await service.UpdateUserAsync(self.Id.ToString(), new UpdateUserRequest("Self", null,
            organization.Id.ToString(), [platformRole.Id.ToString()], UserStatus.Active));
        Assert.True(selfEscalation.IsFailure);
        Assert.Equal("platform-admin-reserved", selfEscalation.Error!.Code);

        var elevatedRole = new Role(Guid.NewGuid(), "Elevated", "Elevated");
        elevatedRole.Permissions.Add(new RolePermission { RoleId = elevatedRole.Id, Permission = Anex.Domain.Permissions.SupplierManage });
        await fixture.UnitOfWork.Repository<Role>().AddAsync(elevatedRole);
        var selfPermissionEscalation = await service.UpdateUserAsync(self.Id.ToString(), new UpdateUserRequest("Self", null,
            organization.Id.ToString(), [elevatedRole.Id.ToString()], UserStatus.Active));
        Assert.True(selfPermissionEscalation.IsFailure);
        Assert.Equal("self-escalation", selfPermissionEscalation.Error!.Code);
    }

    [Fact]
    public async Task GlobalNetworkPoliciesRequirePlatformAdminAndScopesArePersisted()
    {
        var fixture = new Fixture();
        var organization = new Organization(Guid.NewGuid(), "Root", "ROOT", null, 0);
        await fixture.UnitOfWork.Repository<Organization>().AddAsync(organization);
        fixture.Permissions.Current = new PermissionContext(Guid.NewGuid(), organization.Id, DataScopeKind.Organization,
            [Anex.Domain.Permissions.PermissionManage], [organization.Id]);
        var role = new Role(Guid.NewGuid(), "Scoped", "Scoped");
        await fixture.UnitOfWork.Repository<Role>().AddAsync(role);
        var service = fixture.GetService<IdentityService>(s => s.AddScoped<IIdentityService, IdentityService>());
        var global = await service.CreateNetworkRuleAsync(new CreateNetworkAccessRuleRequest("global", "allow", ["127.0.0.1/32"], [], []));
        Assert.True(global.IsFailure);
        Assert.Equal("global-network-policy", global.Error!.Code);
        var roleOnly = await service.CreateNetworkRuleAsync(new CreateNetworkAccessRuleRequest("role-only", "deny", ["0.0.0.0/0"],
            [], [role.Id.ToString()]));
        Assert.True(roleOnly.IsFailure);
        Assert.Equal("global-network-policy", roleOnly.Error!.Code);

        var platformRole = new Role(Guid.NewGuid(), "PlatformAdmin", "Platform");
        platformRole.Permissions.Add(new RolePermission { RoleId = platformRole.Id, Permission = Anex.Domain.Permissions.PlatformAdmin });
        var elevatedRole = new Role(Guid.NewGuid(), "Elevated", "Elevated");
        elevatedRole.Permissions.Add(new RolePermission { RoleId = elevatedRole.Id, Permission = Anex.Domain.Permissions.SupplierManage });
        await fixture.UnitOfWork.Repository<Role>().AddAsync(platformRole);
        await fixture.UnitOfWork.Repository<Role>().AddAsync(elevatedRole);
        var reserved = await service.CreateNetworkRuleAsync(new CreateNetworkAccessRuleRequest("reserved", "allow", ["127.0.0.1/32"],
            [organization.Id.ToString()], [platformRole.Id.ToString()]));
        Assert.Equal("platform-admin-reserved", reserved.Error!.Code);
        var undelegable = await service.CreateNetworkRuleAsync(new CreateNetworkAccessRuleRequest("undelegable", "allow", ["127.0.0.1/32"],
            [organization.Id.ToString()], [elevatedRole.Id.ToString()]));
        Assert.Equal("permission-delegation", undelegable.Error!.Code);
        var missing = await service.CreateNetworkRuleAsync(new CreateNetworkAccessRuleRequest("missing", "allow", ["127.0.0.1/32"],
            [organization.Id.ToString()], [Guid.NewGuid().ToString()]));
        Assert.Equal("role-not-found", missing.Error!.Code);

        var scoped = await service.CreateNetworkRuleAsync(new CreateNetworkAccessRuleRequest("scoped", "allow", ["127.0.0.1/32"],
            [organization.Id.ToString()], [role.Id.ToString()]));
        Assert.True(scoped.IsSuccess);
        var policy = fixture.UnitOfWork.Repository<NetworkPolicy>().Query().Single();
        Assert.Contains(organization.Id.ToString(), System.Text.Json.JsonSerializer.Deserialize<System.Collections.Generic.List<string>>(policy.OrgNodeIdsJson!)!);
        Assert.Contains(role.Id.ToString(), System.Text.Json.JsonSerializer.Deserialize<System.Collections.Generic.List<string>>(policy.RoleIdsJson!)!);
    }

    [Fact]
    public async Task CallAnalysisKeepsSlowOutcomesAndFiltersBeforePagingAndPercentiles()
    {
        var fixture = new Fixture();
        var employee = Guid.NewGuid();
        var organization = Guid.NewGuid();
        var supplier = Guid.NewGuid();
        fixture.Permissions.Current = new PermissionContext(employee, organization, DataScopeKind.Organization,
            [Anex.Domain.Permissions.CallRead], [organization]);
        await fixture.UnitOfWork.Repository<User>().AddAsync(new User(employee, "user", "Lin Wei", "", organization));
        await fixture.UnitOfWork.Repository<Anex.Domain.Catalog.Supplier>().AddAsync(new Anex.Domain.Catalog.Supplier(
            supplier, "Northstar", Anex.Domain.ModelProtocol.OpenAiCompletions, new Uri("https://supplier.example"), "None"));
        var telemetry = fixture.GetService<TelemetryService>(_ => { });
        foreach (var (index, duration) in new[] { 200, 800, 10_000, 11_000 }.Select((duration, index) => (index, duration)))
        {
            var now = fixture.Clock.UtcNow.AddMinutes(-1);
            var call = new CallRecord(Guid.NewGuid(), $"trace-{index}", Anex.Domain.ModelProtocol.OpenAiCompletions,
                "review", index == 3 ? 500 : 200, now, now.AddMilliseconds(duration));
            call.SetIdentity(employee, null, null, organization);
            call.SetRoute(supplier, "Northstar", "review", "{}");
            call.RecordUsage(10, 20, 0, 0, 0.25m, "CNY");
            call.SetLatency(50, duration);
            if (index == 3) call.SetFailure("upstream_error", "upstream", 2, 1, false, false);
            await fixture.UnitOfWork.Repository<CallRecord>().AddAsync(call);
        }
        var other = new CallRecord(Guid.NewGuid(), "excluded", Anex.Domain.ModelProtocol.OpenAiCompletions, "other",
            200, fixture.Clock.UtcNow.AddHours(-1), fixture.Clock.UtcNow);
        other.SetIdentity(Guid.NewGuid(), null, null, Guid.NewGuid());
        await fixture.UnitOfWork.Repository<CallRecord>().AddAsync(other);

        var summary = (await telemetry.GetAnalyticsAsync(new CallQuery(Search: "lin wei", PageSize: 1))).Value;
        Assert.Equal(4, summary.RequestCount);
        Assert.Equal(800m, summary.P50DurationMilliseconds);
        Assert.Equal(11000m, summary.P95DurationMilliseconds);
        Assert.Equal(11000m, summary.P99DurationMilliseconds);
        Assert.Equal(0.5m, summary.SlowRequestRate);
        Assert.Equal(1m, summary.EstimatedCost.Amount);
        var model = Assert.Single((await telemetry.GetModelUsageAsync(new CallQuery(SupplierId: supplier.ToString()))).Value.Items);
        Assert.Equal(4, model.CallCount);
        Assert.Equal(1, model.ActiveCallerCount);
        Assert.Equal(0.75m, model.SuccessRate);
        Assert.Equal(1m, model.Cost.Amount);
        var slow = await telemetry.GetSlowCallsAsync(new CallQuery(Page: 2, PageSize: 1));
        Assert.Equal(2, slow.Value.TotalCount);
        Assert.Equal("trace-2", Assert.Single(slow.Value.Items).TraceId);
        var failed = await telemetry.GetCallsAsync(new CallQuery(Status: "failed", Search: "Northstar"));
        Assert.Equal("trace-3", Assert.Single(failed.Value.Items).TraceId);
        var renamed = fixture.UnitOfWork.Repository<Supplier>().Query().Single(item => item.Id == supplier);
        renamed.UpdateConnection("Zenith", renamed.Endpoint, null, "None", renamed.Status, null, false, fixture.Clock.UtcNow);
        var snapshot = await telemetry.GetCallsAsync(new CallQuery(Status: "slow", Outcome: "failed", Search: "NORTHSTAR"));
        Assert.Equal("trace-3", Assert.Single(snapshot.Value.Items).TraceId);
        Assert.Equal(4, (await telemetry.GetCallsAsync(new CallQuery(Search: "zenith"))).Value.TotalCount);
        var own = await telemetry.GetMyCallsAsync(new CallQuery(Page: 1, PageSize: 1, Search: "TRACE-3"));
        Assert.Equal("trace-3", Assert.Single(own.Value.Items).TraceId);
        Assert.Empty((await telemetry.GetCallsAsync(new CallQuery(Search: "excluded"))).Value.Items);
        Assert.Equal(0, (await telemetry.GetAnalyticsAsync(new CallQuery(Model: "none"))).Value.RequestCount);
        var historical = new CallQuery(Search: "historic");
        var started = fixture.Clock.UtcNow.AddDays(-8);
        var older = new CallRecord(Guid.NewGuid(), "historic", Anex.Domain.ModelProtocol.OpenAiCompletions,
            "archive", 200, started, started.AddMinutes(1));
        older.SetIdentity(employee, null, null, organization);
        await fixture.UnitOfWork.Repository<CallRecord>().AddAsync(older);
        Assert.Equal("historic", Assert.Single((await telemetry.GetCallsAsync(historical)).Value.Items).TraceId);
        Assert.Equal(1, (await telemetry.GetAnalyticsAsync(historical)).Value.RequestCount);
        Assert.Equal(1, Assert.Single((await telemetry.GetModelUsageAsync(historical)).Value.Items).CallCount);
        Assert.Contains("historic", (await telemetry.ExportCallsAsync(historical)).Value);
        Assert.Equal(0, (await telemetry.GetAnalyticsAsync(historical with { From = started.AddDays(1) })).Value.RequestCount);
    }

    [Fact]
    public async Task PersonalActivityCombinesOwnedTerminalCallsAndApprovalsWithoutCountingRawEvents()
    {
        var fixture = new Fixture();
        var context = fixture.EmployeeContext();
        fixture.Permissions.Current = context;
        var employee = context.SubjectId;
        var organization = context.OrganizationId!.Value;
        var now = fixture.Clock.UtcNow;
        var telemetry = fixture.GetService<TelemetryService>(_ => { });
        var calls = fixture.UnitOfWork.Repository<CallRecord>();
        foreach (var (trace, age, status, cost, currency) in new[]
        {
            ("current", 0, 200, 2m, "USD"), ("upstream", 0, 502, 0.25m, "CNY"), ("previous", -1, 200, 9m, "CNY")
        })
        {
            var at = now.AddDays(age);
            var call = new CallRecord(Guid.NewGuid(), trace, Anex.Domain.ModelProtocol.OpenAiCompletions,
                "logical-chat", status, at, at);
            call.SetIdentity(employee, null, null, organization);
            call.SetRoute(Guid.NewGuid(), "private-supplier", "private-upstream", "{}");
            call.RecordUsage(10, 5, 0, 0, cost, currency, exchangeRate: currency == "USD" ? 7m : 1m, baseCurrency: "CNY");
            call.SetLatency(0, status == 502 ? 10_000 : 25);
            if (status == 502) call.SetFailure("upstream_error", "private-detail", 0, 0, false, false);
            await calls.AddAsync(call);
        }
        var other = new CallRecord(Guid.NewGuid(), "other-call", Anex.Domain.ModelProtocol.OpenAiCompletions,
            "other-model", 200, now, now);
        other.SetIdentity(Guid.NewGuid(), null, null, organization);
        await calls.AddAsync(other);
        await fixture.UnitOfWork.Repository<ExchangeRate>().AddAsync(new ExchangeRate
        {
            BaseCurrency = "USD",
            QuoteCurrency = "CNY",
            Rate = 7m,
            EffectiveAt = now.AddDays(-1)
        });

        async Task AddEvent(string type, string trace, string payload, int minutes, Guid? owner = null)
        {
            await fixture.UnitOfWork.Repository<UsageEvent>().AddAsync(new UsageEvent(Guid.NewGuid(), trace, 1, type,
                now.AddMinutes(minutes), owner ?? employee, organization, context.SessionId!.Value, "device", trace, payload, "hash"));
        }
        await AddEvent(EventTypes.ToolCompleted, "compile", """{"tool_name":"Build","resource_id":"compiler","tool_version":"2","duration_milliseconds":10000}""", 1);
        await AddEvent(EventTypes.McpToolFailed, "write", """{"server_id":"catalog","tool_name":"write","duration_milliseconds":50,"error_code":"denied","parameters":"private-payload"}""", 2);
        await AddEvent(EventTypes.ToolFailed, "lint", """{"tool_name":"lint","duration_milliseconds":45,"error_code":"private-detail"}""", -1);
        await AddEvent(EventTypes.McpToolCompleted, "read", """{"server_id":"catalog","tool_name":"read","duration_milliseconds":12}""", -2);
        await AddEvent(EventTypes.ToolRequested, "request", "{}", 3);
        await AddEvent(EventTypes.McpToolCalled, "start", "{}", 4);
        await AddEvent(EventTypes.ToolCompleted, "other-tool", "{}", 5, Guid.NewGuid());
        await fixture.UnitOfWork.Repository<ApprovalEvent>().AddAsync(new ApprovalEvent(Guid.NewGuid(), "other-approval", "other-source",
            Guid.NewGuid(), organization, context.SessionId!.Value, "other-trace", "publish", "approved", now, "source", "hash"));
        foreach (var status in new[] { "approved", "requested", "revoked" })
        {
            await AddEvent(EventTypes.ToolApprovalResolved, status, JsonSerializer.Serialize(new { status }), 6);
            var approval = new ApprovalEvent(Guid.NewGuid(), status, $"source-{status}", employee, organization,
                context.SessionId!.Value, status, "publish", status, now.AddMinutes(6), "source", "private-signature");
            approval.Resolve(status, "private-approver", "private-reason", now.AddMinutes(7));
            approval.AttachMetadata("docs", "fetch", "low", null, null, null);
            await fixture.UnitOfWork.Repository<ApprovalEvent>().AddAsync(approval);
        }

        var page = (await telemetry.GetMyActivityAsync(new CallQuery(Page: 2, PageSize: 4))).Value;
        Assert.Equal(10, page.Records.TotalCount);
        Assert.Equal(4, page.Records.Items.Count);
        Assert.Equal(4, page.TodayCount);
        Assert.Equal(4m / 7, page.SuccessRate);
        Assert.Equal(new Money(14.25m, "CNY"), page.TodayCost);
        var json = JsonSerializer.Serialize(page);
        Assert.DoesNotContain("private-", json);
        Assert.DoesNotContain("other-", json);
        Assert.DoesNotContain("parameters", json);

        var approved = Assert.Single((await telemetry.GetMyActivityAsync(new(Status: "success"), "approval")).Value.Records.Items);
        Assert.Equal(("approved", "docs/fetch", "source-approved"), (approved.Result, approved.Resource, approved.ResourceId));
        var pending = Assert.Single((await telemetry.GetMyActivityAsync(new(Search: "SOURCE-REQUESTED"), "approval")).Value.Records.Items);
        Assert.Equal(("pending", now.AddMinutes(6)), (pending.Result, pending.OccurredAt));
        var approvals = (await telemetry.GetMyActivityAsync(new(), "approval")).Value;
        Assert.Null(approvals.SuccessRate);
        Assert.Equal(4, approvals.TodayCount);
        var sourceChain = (await telemetry.GetMyApprovalEventsAsync(null, null, 1, 10)).Value;
        Assert.Equal(3, sourceChain.TotalCount);
        Assert.Null(Assert.Single(sourceChain.Items, item => item.Status == "requested").ResolvedAt);
        Assert.Empty((await telemetry.GetMyApprovalEventsAsync(null, "other-trace", 1, 10)).Value.Items);
        Assert.True((await telemetry.GetApprovalEventsAsync(null, null, 1, 10)).IsFailure);
        var revoked = Assert.Single((await telemetry.GetMyActivityAsync(new(Outcome: "failed"), "approval")).Value.Records.Items);
        Assert.Equal("revoked", revoked.Result);
        var lint = Assert.Single((await telemetry.GetMyActivityAsync(new(TraceId: "lint"), "tool")).Value.Records.Items);
        Assert.Equal("invocation_failed", lint.ErrorCode);
        var mcp = Assert.Single((await telemetry.GetMyActivityAsync(new(From: now, To: now.AddDays(1), Search: "CATALOG"), "mcp")).Value.Records.Items);
        Assert.Equal(("failed", "catalog/write", "catalog", "denied", 50), (mcp.Result, mcp.Resource, mcp.ResourceId, mcp.ErrorCode, mcp.DurationMilliseconds));
        Assert.Null(mcp.Cost);
        var firstSlow = (await telemetry.GetMyActivityAsync(new(Status: "slow", PageSize: 1))).Value.Records;
        var slow = (await telemetry.GetMyActivityAsync(new(Status: "slow", PageSize: 1, Page: 2))).Value.Records;
        Assert.Equal(2, slow.TotalCount);
        Assert.Equal((1, "compile"), (firstSlow.Page, Assert.Single(firstSlow.Items).TraceId));
        Assert.Equal((2, "upstream"), (slow.Page, Assert.Single(slow.Items).TraceId));
        var model = Assert.Single((await telemetry.GetMyActivityAsync(new(Model: "logical-chat", Status: "success", TraceId: "current"))).Value.Records.Items);
        Assert.Equal((15, new Money(2, "USD"), "logical-chat"), (model.Tokens, model.Cost, model.ResourceId));
        Assert.Equal("invalid-event-type", (await telemetry.GetMyActivityAsync(new(), "unknown")).Error?.Code);
        Assert.Equal("invalid-call-status", (await telemetry.ExportMyActivityAsync(new(Status: "pending"))).Error?.Code);
    }

    [Fact]
    public async Task ApprovalAuditUsesTheAuditGrantAndOrganizationScopeWithoutChangingPersonalVisibility()
    {
        var fixture = new Fixture();
        var employee = fixture.EmployeeContext();
        var organization = employee.OrganizationId!.Value;
        var telemetry = fixture.GetService<TelemetryService>(_ => { });
        await fixture.UnitOfWork.Repository<User>().AddAsync(new User(employee.SubjectId, "reporter", "Lin Wei", "", organization));
        foreach (var org in new[] { organization, Guid.NewGuid() })
        {
            await fixture.UnitOfWork.Repository<ApprovalEvent>().AddAsync(new ApprovalEvent(Guid.NewGuid(), org.ToString(),
                "approval", org == organization ? employee.SubjectId : Guid.NewGuid(), org, employee.SessionId!.Value,
                "shared-trace", "publish", "approved",
                fixture.Clock.UtcNow, "source", "hash"));
        }

        var auditor = employee with { Permissions = [Anex.Domain.Permissions.AuditRead], OrganizationScope = [organization] };
        fixture.Permissions.Current = auditor;
        var visible = await telemetry.GetApprovalEventsAsync("approved", "shared-trace", 1, 10);
        var audited = Assert.Single(visible.Value.Items);
        Assert.Equal((organization.ToString(), "Lin Wei"), (audited.OrgNodeId, audited.EmployeeName));
        Assert.Single((await telemetry.GetMyApprovalEventsAsync(null, null, 1, 10)).Value.Items);
        fixture.Permissions.Current = auditor with { WorkloadIdentityId = Guid.NewGuid(), Scope = DataScopeKind.Workload };
        Assert.True((await telemetry.GetApprovalEventsAsync(null, null, 1, 10)).IsFailure);
        fixture.Permissions.Current = auditor with { Permissions = [Anex.Domain.Permissions.PlatformAdmin], OrganizationScope = [] };
        Assert.Equal(2, (await telemetry.GetApprovalEventsAsync(null, null, 1, 10)).Value.TotalCount);
        Assert.Empty((await telemetry.GetApprovalEventsAsync("requested", null, 1, 10)).Value.Items);
    }

    [Fact]
    public async Task PersonalActivityFiltersBeforePagingAndExportsEveryMatchingBatch()
    {
        var fixture = new Fixture();
        var context = fixture.EmployeeContext();
        fixture.Permissions.Current = context;
        var telemetry = fixture.GetService<TelemetryService>(_ => { });
        for (var index = 0; index <= 501; index++)
        {
            var trace = $"trace-{index:D3}";
            var duration = index == 501 ? 9999 : 10000;
            var usage = new UsageEvent(new Guid(index, 0, 0, new byte[8]), trace, 1, EventTypes.ToolFailed,
                fixture.Clock.UtcNow, context.SubjectId, context.OrganizationId!.Value, context.SessionId!.Value,
                "device", trace, JsonSerializer.Serialize(new { tool_name = "=build", duration_milliseconds = duration }), "hash");
            await fixture.UnitOfWork.Repository<UsageEvent>().AddAsync(usage);
        }
        var filter = new CallQuery(Status: "slow", Search: "build", Page: 2, PageSize: 500);
        var page = (await telemetry.GetMyActivityAsync(filter, "tool")).Value;
        Assert.Equal(501, page.Records.TotalCount);
        Assert.Equal("trace-000", Assert.Single(page.Records.Items).TraceId);
        Assert.Equal(502, page.TodayCount);
        Assert.Equal(0m, page.SuccessRate);
        var export = await telemetry.ExportMyActivityAsync(filter with { Page = int.MaxValue }, "tool");
        Assert.True(export.IsSuccess, export.Error?.ToString());
        var lines = export.Value.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(502, lines.Length);
        Assert.Contains("\"'=build\"", lines[1]);
        Assert.Contains("trace-500", lines[1]);
        Assert.Contains("trace-000", lines[^1]);
        Assert.DoesNotContain("trace-501", export.Value);
        Assert.Empty((await telemetry.GetMyActivityAsync(filter with { Page = int.MaxValue, PageSize = int.MaxValue }, "tool")).Value.Records.Items);
    }

    [Fact]
    public async Task PersonalActivityWorkloadsNeverInheritTheOwnersEmployeeEvents()
    {
        var fixture = new Fixture();
        var owner = fixture.EmployeeContext();
        var workload = Guid.NewGuid();
        fixture.Permissions.Current = owner with { Scope = DataScopeKind.Workload, WorkloadIdentityId = workload };
        var now = fixture.Clock.UtcNow;
        var telemetry = fixture.GetService<TelemetryService>(_ => { });
        foreach (var (employeeId, workloadId, trace) in new (Guid?, Guid?, string)[]
        {
            (null, workload, "mine"), (null, Guid.NewGuid(), "other-workload"), (owner.SubjectId, null, "owner")
        })
        {
            var call = new CallRecord(Guid.NewGuid(), trace, Anex.Domain.ModelProtocol.OpenAiCompletions, "model", 200, now, now);
            call.SetIdentity(employeeId, workloadId, null, owner.OrganizationId!.Value);
            await fixture.UnitOfWork.Repository<CallRecord>().AddAsync(call);
        }
        await fixture.UnitOfWork.Repository<UsageEvent>().AddAsync(new UsageEvent(Guid.NewGuid(), "event", 1,
            EventTypes.ToolCompleted, now, owner.SubjectId, owner.OrganizationId!.Value, owner.SessionId!.Value,
            "device", "tool", "{}", "hash"));
        await fixture.UnitOfWork.Repository<ApprovalEvent>().AddAsync(new ApprovalEvent(Guid.NewGuid(), "event", "source",
            owner.SubjectId, owner.OrganizationId!.Value, owner.SessionId!.Value, "approval", "tool", "approved", now, "source", "hash"));

        var page = (await telemetry.GetMyActivityAsync(new())).Value;
        Assert.Equal("mine", Assert.Single(page.Records.Items).TraceId);
        Assert.Equal(1, page.TodayCount);
        Assert.Equal(1m, page.SuccessRate);
        var csv = (await telemetry.ExportMyActivityAsync(new(Search: "mine"))).Value;
        Assert.Contains("mine", csv);
        Assert.DoesNotContain("owner", csv);
        Assert.DoesNotContain("other-workload", csv);
        Assert.Empty((await telemetry.GetMyApprovalEventsAsync(null, null, 1, 50)).Value.Items);
    }

    [Fact]
    public async Task EmployeeAndWorkloadUsageQueriesDoNotCompareNullableWorkloadIds()
    {
        var fixture = new Fixture();
        var organizationId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        var workloadId = Guid.NewGuid();
        fixture.Permissions.Current = new PermissionContext(employeeId, organizationId, DataScopeKind.Self,
            [Anex.Domain.Permissions.CallRead, Anex.Domain.Permissions.QuotaRead], []);
        var now = fixture.Clock.UtcNow;
        var employeeCall = new CallRecord(Guid.NewGuid(), "employee", Anex.Domain.ModelProtocol.OpenAiCompletions, "model", 200, now, now);
        employeeCall.SetIdentity(employeeId, null, null, organizationId);
        var workloadCall = new CallRecord(Guid.NewGuid(), "workload", Anex.Domain.ModelProtocol.OpenAiCompletions, "model", 200, now, now);
        workloadCall.SetIdentity(null, workloadId, null, organizationId);
        await fixture.UnitOfWork.Repository<CallRecord>().AddAsync(employeeCall);
        await fixture.UnitOfWork.Repository<CallRecord>().AddAsync(workloadCall);
        await fixture.UnitOfWork.Repository<Quota>().AddAsync(new Quota(Guid.NewGuid(), "employee", QuotaDimension.Requests,
            QuotaPeriod.Day, 10, organizationId, employeeId, null, null));
        await fixture.UnitOfWork.Repository<Quota>().AddAsync(new Quota(Guid.NewGuid(), "workload", QuotaDimension.Requests,
            QuotaPeriod.Day, 10, null, null, workloadId, null));
        await fixture.UnitOfWork.Repository<Budget>().AddAsync(new Budget(Guid.NewGuid(), organizationId, null, "Budget",
            100m, "CNY", now.AddDays(-1), now.AddDays(1)));
        var telemetry = fixture.GetService<TelemetryService>(s => s.AddScoped<ITelemetryService, TelemetryService>());
        var costs = fixture.GetService<CostService>(s => s.AddScoped<ICostService, CostService>());

        var calls = await telemetry.GetMyCallsAsync(new CallQuery());
        Assert.Equal("employee", Assert.Single(calls.Value.Items).TraceId);
        Assert.Empty((await telemetry.GetMyCallsAsync(new CallQuery(), "tool")).Value.Items);
        var export = await telemetry.ExportMyCallsAsync(new CallQuery());
        Assert.Contains("employee", export.Value);
        Assert.DoesNotContain("workload", export.Value);
        var quotas = await costs.GetMyQuotaUsageAsync();
        Assert.Equal(employeeId.ToString(), Assert.Single(quotas.Value.Items).SubjectId);
        Assert.Single((await costs.GetMyBudgetsAsync()).Value.Items);

        fixture.Permissions.Current = new PermissionContext(Guid.NewGuid(), organizationId, DataScopeKind.Workload,
            [Anex.Domain.Permissions.CallRead, Anex.Domain.Permissions.QuotaRead], [], workloadId);
        var workloadCalls = await telemetry.GetMyCallsAsync(new CallQuery());
        Assert.Equal("workload", Assert.Single(workloadCalls.Value.Items).TraceId);
        Assert.Empty((await costs.GetMyBudgetsAsync()).Value.Items);
    }

    [Fact]
    public async Task QuotaUsageUsesCalendarDayWeekMonthAndCustomWindows()
    {
        var fixture = new Fixture();
        var employeeId = Guid.NewGuid();
        fixture.Permissions.Current = new PermissionContext(employeeId, Guid.NewGuid(), DataScopeKind.Self,
            [Anex.Domain.Permissions.QuotaRead], []);
        var quotas = new[]
        {
            new Quota(Guid.NewGuid(), "day", QuotaDimension.Requests, QuotaPeriod.Day, 1, null, employeeId, null, null),
            new Quota(Guid.NewGuid(), "week", QuotaDimension.Requests, QuotaPeriod.Week, 1, null, employeeId, null, null),
            new Quota(Guid.NewGuid(), "month", QuotaDimension.Requests, QuotaPeriod.Month, 1, null, employeeId, null, null),
            new Quota(Guid.NewGuid(), "custom", QuotaDimension.Requests, QuotaPeriod.Custom, 1, null, employeeId, null, null)
        };
        quotas[3].SetCustomPeriod(new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 1, 3, 0, 0, 0, TimeSpan.Zero));
        foreach (var quota in quotas) await fixture.UnitOfWork.Repository<Quota>().AddAsync(quota);
        var service = fixture.GetService<CostService>(s => s.AddScoped<ICostService, CostService>());
        var result = await service.GetMyQuotaUsageAsync();
        var byId = result.Value.Items.ToDictionary(item => item.QuotaId);
        Assert.Equal(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), byId[quotas[0].Id.ToString()].PeriodStart);
        Assert.Equal(new DateTimeOffset(2025, 12, 29, 0, 0, 0, TimeSpan.Zero), byId[quotas[1].Id.ToString()].PeriodStart);
        Assert.Equal(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), byId[quotas[2].Id.ToString()].PeriodStart);
        Assert.Equal(new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero), byId[quotas[2].Id.ToString()].PeriodEnd);
        Assert.Equal(quotas[3].CustomPeriodStart, byId[quotas[3].Id.ToString()].PeriodStart);
        Assert.Equal(quotas[3].CustomPeriodEnd, byId[quotas[3].Id.ToString()].PeriodEnd);
    }

    [Fact]
    public async Task QuotaAmountsUseMajorCurrencyUnitsAndCustomPeriodWindows()
    {
        var fixture = new Fixture();
        var organizationId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        fixture.Permissions.Current = new PermissionContext(employeeId, organizationId, DataScopeKind.Self,
            [Anex.Domain.Permissions.ModelInvoke], []);
        var now = fixture.Clock.UtcNow;
        var model = new Anex.Domain.Catalog.ModelDefinition(Guid.NewGuid(), "model", "Model", Guid.NewGuid(),
            Anex.Domain.ModelProtocol.OpenAiCompletions, "upstream", Anex.Domain.Catalog.ModelCapabilities.Text, 8192, 1024);
        await fixture.UnitOfWork.Repository<Anex.Domain.Catalog.ModelDefinition>().AddAsync(model);
        var call = new CallRecord(Guid.NewGuid(), "cost", Anex.Domain.ModelProtocol.OpenAiCompletions, "model", 200, now, now);
        call.SetIdentity(employeeId, null, null, organizationId);
        call.RecordUsage(1, 1, 0, 0, 999.5m, "CNY");
        await fixture.UnitOfWork.Repository<CallRecord>().AddAsync(call);
        var amountQuota = new Quota(Guid.NewGuid(), "amount", QuotaDimension.Amount, QuotaPeriod.Day, 1000,
            organizationId, employeeId, null, null);
        await fixture.UnitOfWork.Repository<Quota>().AddAsync(amountQuota);
        var customQuota = new Quota(Guid.NewGuid(), "custom", QuotaDimension.Requests, QuotaPeriod.Custom, 1,
            organizationId, employeeId, null, null);
        customQuota.SetCustomPeriod(now.AddHours(-2), now.AddHours(1));
        await fixture.UnitOfWork.Repository<Quota>().AddAsync(customQuota);
        var costs = fixture.GetService<CostService>(s => s.AddScoped<ICostService, CostService>());

        var amount = await costs.CheckUsageAsync("model", 1, 1, 0.6m);
        Assert.False(amount.Value.Allowed);
        Assert.Equal("quota-exceeded", amount.Value.Reason);
        var custom = await costs.CheckUsageAsync("model", 1, 1, 0m);
        Assert.False(custom.Value.Allowed);
    }

    [Fact]
    public async Task AmountQuotaPreservesFractionalLimits()
    {
        var fixture = new Fixture();
        var organizationId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        fixture.Permissions.Current = new PermissionContext(employeeId, organizationId, DataScopeKind.Organization,
            [Anex.Domain.Permissions.QuotaManage, Anex.Domain.Permissions.ModelInvoke], [organizationId]);
        var model = new Anex.Domain.Catalog.ModelDefinition(Guid.NewGuid(), "model", "Model", Guid.NewGuid(),
            Anex.Domain.ModelProtocol.OpenAiCompletions, "upstream", Anex.Domain.Catalog.ModelCapabilities.Text, 8192, 1024);
        await fixture.UnitOfWork.Repository<Anex.Domain.Catalog.ModelDefinition>().AddAsync(model);
        await fixture.UnitOfWork.Repository<User>().AddAsync(new User(employeeId, "fractional", "Fractional", "fractional@anex.invalid", organizationId));
        var service = fixture.GetService<CostService>(s => s.AddScoped<ICostService, CostService>());

        var created = await service.CreateQuotaAsync(new Anex.Contracts.Cost.CreateQuotaRequest("fractional", "employee", employeeId.ToString(),
            organizationId.ToString(), Anex.Contracts.Cost.QuotaDimension.Money, 0.75m, "CNY",
            Anex.Contracts.Cost.QuotaPeriod.Daily, null, null, Anex.Contracts.Cost.OverQuotaPolicy.Deny));

        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.Equal(0.75m, created.Value.Limit);
        var storedQuota = fixture.UnitOfWork.Repository<Quota>().Query().Single();
        Assert.Equal(0.75m, storedQuota.Limit);
        var withinLimit = await service.CheckUsageAsync("model", 1, 1, 0.5m);
        Assert.True(withinLimit.Value.Allowed);
        var exceeded = await service.CheckUsageAsync("model", 1, 1, 0.8m);
        Assert.Equal("quota-exceeded", exceeded.Value.Reason);
        Assert.False(exceeded.Value.Allowed);
    }

    [Fact]
    public async Task CostReportsUseLockedHistoricalRatesAndAmountQuotasUseTheirCurrency()
    {
        var fixture = new Fixture();
        var organizationId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        var now = fixture.Clock.UtcNow;
        fixture.Permissions.Current = new PermissionContext(employeeId, organizationId, DataScopeKind.Organization,
            [Anex.Domain.Permissions.PlatformAdmin, Anex.Domain.Permissions.CostRead,
                Anex.Domain.Permissions.CostManage, Anex.Domain.Permissions.QuotaRead], []);
        var model = new Anex.Domain.Catalog.ModelDefinition(Guid.NewGuid(), "model", "Model", Guid.NewGuid(),
            Anex.Domain.ModelProtocol.OpenAiCompletions, "upstream", Anex.Domain.Catalog.ModelCapabilities.Text, 8192, 1024);
        await fixture.UnitOfWork.Repository<Anex.Domain.Catalog.ModelDefinition>().AddAsync(model);
        await fixture.UnitOfWork.Repository<ExchangeRate>().AddAsync(new ExchangeRate
        {
            BaseCurrency = "USD",
            QuoteCurrency = "CNY",
            Rate = 7m,
            EffectiveAt = now.AddDays(-3)
        });
        await fixture.UnitOfWork.Repository<ExchangeRate>().AddAsync(new ExchangeRate
        {
            BaseCurrency = "USD",
            QuoteCurrency = "CNY",
            Rate = 8m,
            EffectiveAt = now.AddDays(-1)
        });
        var earlier = new CallRecord(Guid.NewGuid(), "usd-call", Anex.Domain.ModelProtocol.OpenAiCompletions,
            "model", 200, now.AddDays(-2), now.AddDays(-2));
        earlier.SetIdentity(employeeId, null, null, organizationId);
        earlier.RecordUsage(1000, 500, 200, 0, 10m, "USD", null, 1m, "USD", 2m);
        await fixture.UnitOfWork.Repository<CallRecord>().AddAsync(earlier);
        var current = new CallRecord(Guid.NewGuid(), "cny-call", Anex.Domain.ModelProtocol.OpenAiCompletions,
            "model", 200, now, now);
        current.SetIdentity(employeeId, null, null, organizationId);
        current.RecordUsage(1000, 500, 200, 0, 100m, "CNY", null, 1m, "CNY", 5m);
        await fixture.UnitOfWork.Repository<CallRecord>().AddAsync(current);
        var quota = new Quota(Guid.NewGuid(), "amount quota", QuotaDimension.Amount, QuotaPeriod.Day, 80,
            organizationId, employeeId, null, null, "USD");
        await fixture.UnitOfWork.Repository<Quota>().AddAsync(quota);
        var service = fixture.GetService<CostService>(s => s.AddScoped<ICostService, CostService>());

        var summary = await service.GetCostSummaryAsync(now.AddDays(-3), now.AddHours(1), organizationId.ToString());
        Assert.True(summary.IsSuccess, summary.Error?.ToString());
        Assert.Equal("CNY", summary.Value.Currency);
        Assert.Equal(170m, summary.Value.EstimatedCost);
        Assert.Equal(19m, summary.Value.CachedTokenSavings.Amount);
        var trend = await service.GetCostTrendAsync(now.AddDays(-3), now.AddHours(1), "day", 1, 10);
        Assert.Equal(170m, trend.Value.Items.Sum(item => item.Amount));
        var allocations = await service.GetAllocationsAsync(now.AddDays(-3), now.AddHours(1), 1, 10);
        Assert.Equal(170m, Assert.Single(allocations.Value.Items).AllocatedAmount);

        var budget = await service.CreateBudgetAsync(new Anex.Contracts.Cost.CreateBudgetRequest(organizationId.ToString(),
            Anex.Contracts.Cost.QuotaPeriod.Monthly, new Anex.Contracts.Common.Money(1000m, "USD"), 80, 100,
            Anex.Contracts.Cost.OverQuotaPolicy.Deny));
        Assert.True(budget.IsSuccess, budget.Error?.ToString());
        Assert.Equal("USD", budget.Value.TotalBudget.Currency);
        Assert.Equal(12.5m, budget.Value.UsedAmount.Amount);
        var usage = await service.CheckUsageAsync("model", 1, 1, 650m, "CNY");
        Assert.True(usage.IsSuccess, usage.Error?.ToString());
        Assert.False(usage.Value.Allowed);
        Assert.Equal("quota-exceeded", usage.Value.Reason);

        var missing = await service.CheckUsageAsync("model", 1, 1, 10m, "EUR");
        Assert.False(missing.IsSuccess);
        Assert.Equal("exchange-rate-missing", missing.Error!.Code);
    }

    [Fact]
    public async Task UsageReservationsHoldLimitsUntilSettledReleasedOrExpired()
    {
        var fixture = new Fixture();
        var organizationId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        var now = fixture.Clock.UtcNow;
        fixture.Permissions.Current = new PermissionContext(employeeId, organizationId, DataScopeKind.Organization,
            [Anex.Domain.Permissions.PlatformAdmin, Anex.Domain.Permissions.CostRead,
                Anex.Domain.Permissions.CostManage, Anex.Domain.Permissions.QuotaRead], []);
        var model = new Anex.Domain.Catalog.ModelDefinition(Guid.NewGuid(), "model", "Model", Guid.NewGuid(),
            Anex.Domain.ModelProtocol.OpenAiCompletions, "upstream", Anex.Domain.Catalog.ModelCapabilities.Text, 8192, 1024);
        await fixture.UnitOfWork.Repository<Anex.Domain.Catalog.ModelDefinition>().AddAsync(model);
        var quota = new Quota(Guid.NewGuid(), "amount quota", QuotaDimension.Amount, QuotaPeriod.Day, 10,
            organizationId, employeeId, null, null, "CNY");
        await fixture.UnitOfWork.Repository<Quota>().AddAsync(quota);
        var budget = new Budget(Guid.NewGuid(), organizationId, null, "Budget", 100m, "CNY", now.AddDays(-1), now.AddDays(1));
        await fixture.UnitOfWork.Repository<Budget>().AddAsync(budget);
        var service = fixture.GetService<CostService>(s => s.AddScoped<ICostService, CostService>());

        var first = await service.ReserveUsageAsync("model", 100, 50, 6m, "CNY", now.AddMinutes(5));
        Assert.True(first.IsSuccess, first.Error?.ToString());
        Assert.True(first.Value.Reserved);
        Assert.Equal(6m, budget.ReservedAmount);
        var blocked = await service.CheckUsageAsync("model", 100, 50, 5m, "CNY");
        Assert.False(blocked.Value.Allowed);
        Assert.Equal("quota-exceeded", blocked.Value.Reason);
        var second = await service.ReserveUsageAsync("model", 100, 50, 5m, "CNY", now.AddMinutes(5));
        Assert.False(second.IsSuccess);
        Assert.Equal("quota-exceeded", second.Error!.Code);

        var settled = await service.SettleUsageAsync(first.Value.Id, new UsageSettlement(1, 100, 50, 3m, "CNY"));
        Assert.True(settled.IsSuccess, settled.Error?.ToString());
        Assert.Equal(0m, budget.ReservedAmount);
        Assert.Equal(3m, budget.UsedAmount);
        var settledReservation = await fixture.UnitOfWork.Repository<UsageReservation>().FindAsync(first.Value.Id);
        Assert.Equal(UsageReservation.SettledStatus, settledReservation!.Status);

        var third = await service.ReserveUsageAsync("model", 100, 50, 6m, "CNY", now.AddMinutes(5));
        Assert.True(third.IsSuccess, third.Error?.ToString());
        Assert.Equal(6m, budget.ReservedAmount);
        var released = await service.ReleaseUsageAsync(third.Value.Id);
        Assert.True(released.IsSuccess, released.Error?.ToString());
        Assert.Equal(0m, budget.ReservedAmount);
        Assert.Equal(3m, budget.UsedAmount);

        var expiring = await service.ReserveUsageAsync("model", 100, 50, 6m, "CNY", now.AddMinutes(1));
        Assert.True(expiring.IsSuccess, expiring.Error?.ToString());
        var call = new CallRecord(Guid.NewGuid(), "test-trace", Anex.Domain.ModelProtocol.OpenAiCompletions,
            "model", 200, now, now);
        call.SetIdentity(employeeId, null, null, organizationId);
        call.SetReservation(expiring.Value.Id);
        call.RecordUsage(100, 50, 0, 0, 2m, "CNY");
        await fixture.UnitOfWork.Repository<CallRecord>().AddAsync(call);
        var later = new DateTimeOffset(2026, 1, 1, 0, 2, 0, TimeSpan.Zero);
        var laterService = fixture.GetService<CostService>(s =>
        {
            s.AddScoped<ICostService, CostService>();
            s.AddSingleton<IApplicationClock>(new SystemApplicationClock(new TestClock(later)));
        });
        var expired = await laterService.ReleaseExpiredReservationsAsync();
        Assert.True(expired.IsSuccess, expired.Error?.ToString());
        Assert.Equal(1, expired.Value);
        Assert.Equal(0m, budget.ReservedAmount);
        Assert.Equal(5m, budget.UsedAmount);
        var expiredReservation = await fixture.UnitOfWork.Repository<UsageReservation>().FindAsync(expiring.Value.Id);
        Assert.Equal(UsageReservation.SettledStatus, expiredReservation!.Status);
    }

    [Fact]
    public async Task ExpiredReservationDoesNotSettleFromAnotherCallWithTheSameTraceId()
    {
        var fixture = new Fixture();
        var organizationId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        var now = fixture.Clock.UtcNow;
        fixture.Permissions.Current = new PermissionContext(employeeId, organizationId, DataScopeKind.Organization,
            [Anex.Domain.Permissions.ModelInvoke], [organizationId]);
        var model = new Anex.Domain.Catalog.ModelDefinition(Guid.NewGuid(), "model", "Model", Guid.NewGuid(),
            Anex.Domain.ModelProtocol.OpenAiCompletions, "upstream", Anex.Domain.Catalog.ModelCapabilities.Text, 8192, 1024);
        await fixture.UnitOfWork.Repository<Anex.Domain.Catalog.ModelDefinition>().AddAsync(model);
        var budget = new Budget(Guid.NewGuid(), organizationId, null, "Budget", 100m, "CNY", now.AddDays(-1), now.AddDays(1));
        await fixture.UnitOfWork.Repository<Budget>().AddAsync(budget);
        var service = fixture.GetService<CostService>(s => s.AddScoped<ICostService, CostService>());
        var reservation = await service.ReserveUsageAsync("model", 100, 50, 6m, "CNY", now.AddMinutes(1));
        Assert.True(reservation.IsSuccess, reservation.Error?.ToString());

        var unrelated = new CallRecord(Guid.NewGuid(), "test-trace", Anex.Domain.ModelProtocol.OpenAiCompletions,
            "model", 200, now, now);
        unrelated.SetIdentity(employeeId, null, null, organizationId);
        unrelated.RecordUsage(100, 50, 0, 0, 2m, "CNY");
        await fixture.UnitOfWork.Repository<CallRecord>().AddAsync(unrelated);
        var laterService = fixture.GetService<CostService>(s =>
        {
            s.AddScoped<ICostService, CostService>();
            s.AddSingleton<IApplicationClock>(new SystemApplicationClock(new TestClock(now.AddMinutes(2))));
        });

        var expired = await laterService.ReleaseExpiredReservationsAsync();
        Assert.True(expired.IsSuccess, expired.Error?.ToString());
        Assert.Equal(1, expired.Value);
        var stored = await fixture.UnitOfWork.Repository<UsageReservation>().FindAsync(reservation.Value.Id);
        Assert.Equal(UsageReservation.ReleasedStatus, stored!.Status);
        Assert.Equal(0m, budget.ReservedAmount);
        Assert.Equal(0m, budget.UsedAmount);
    }

    [Fact]
    public async Task ExpiredReservationRecoversPendingCallAndSettlement()
    {
        var fixture = new Fixture();
        var organizationId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        var now = fixture.Clock.UtcNow;
        fixture.Permissions.Current = new PermissionContext(employeeId, organizationId, DataScopeKind.Organization,
            [Anex.Domain.Permissions.ModelInvoke], [organizationId]);
        var model = new Anex.Domain.Catalog.ModelDefinition(Guid.NewGuid(), "model", "Model", Guid.NewGuid(),
            Anex.Domain.ModelProtocol.OpenAiCompletions, "upstream", Anex.Domain.Catalog.ModelCapabilities.Text, 8192, 1024);
        await fixture.UnitOfWork.Repository<Anex.Domain.Catalog.ModelDefinition>().AddAsync(model);
        var budget = new Budget(Guid.NewGuid(), organizationId, null, "Budget", 100m, "CNY", now.AddDays(-1), now.AddDays(1));
        await fixture.UnitOfWork.Repository<Budget>().AddAsync(budget);
        var service = fixture.GetService<CostService>(s => s.AddScoped<ICostService, CostService>());
        var reservation = await service.ReserveUsageAsync("model", 100, 50, 6m, "CNY", now.AddMinutes(1));
        Assert.True(reservation.IsSuccess, reservation.Error?.ToString());
        var call = new CallRecordInput(TraceId: "pending-trace", Protocol: Anex.Domain.ModelProtocol.OpenAiCompletions,
            ModelCode: "model", UpstreamModelId: "upstream", EmployeeId: employeeId, WorkloadIdentityId: null,
            SessionId: null, OrganizationId: organizationId, SupplierId: Guid.NewGuid(), SupplierName: "Supplier",
            RouteDecisionJson: "{}", StatusCode: 502, Success: false, InputTokens: 100, OutputTokens: 50,
            CachedInputTokens: 0, ReasoningTokens: 0, EstimatedCost: 3m, Currency: "CNY", SupplierReportedCost: null,
            FirstTokenLatencyMs: 1, DurationMs: 10, RetryCount: 0, FailoverCount: 0, TimedOut: false,
            Cancelled: false, ErrorCode: "invocation_incomplete", ErrorCategory: "recovery", WorkspaceId: null, AgentId: null,
            ResourceId: null, ResourceVersion: null, IdempotencyKeyHash: null, ReservationId: reservation.Value.Id,
            StartedAt: now);
        var settlement = new UsageSettlement(1, 100, 50, 3m, "CNY");
        var pending = await service.MarkUsageSettlementPendingAsync(reservation.Value.Id, call, settlement);
        Assert.True(pending.IsSuccess, pending.Error?.ToString());
        var laterService = fixture.GetService<CostService>(s =>
        {
            s.AddScoped<ICostService, CostService>();
            s.AddSingleton<IApplicationClock>(new SystemApplicationClock(new TestClock(now.AddMinutes(2))));
        });

        var recovered = await laterService.ReleaseExpiredReservationsAsync();

        Assert.True(recovered.IsSuccess, recovered.Error?.ToString());
        Assert.Equal(1, recovered.Value);
        var stored = await fixture.UnitOfWork.Repository<UsageReservation>().FindAsync(reservation.Value.Id);
        Assert.Equal(UsageReservation.SettledStatus, stored!.Status);
        Assert.False(stored.HasPendingSettlement);
        Assert.Equal(3m, budget.UsedAmount);
        Assert.Equal(0m, budget.ReservedAmount);
        var recoveredCall = fixture.UnitOfWork.Repository<CallRecord>().Query()
            .Single(item => item.ReservationId == reservation.Value.Id);
        Assert.Equal("pending-trace", recoveredCall.TraceId);
        Assert.Equal("invocation_incomplete", recoveredCall.ErrorCode);
        Assert.Equal(now, recoveredCall.StartedAt);
    }

    [Fact]
    public async Task BudgetCurrencyCannotChangeWhileUsageIsReserved()
    {
        var fixture = new Fixture();
        var organizationId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        var now = fixture.Clock.UtcNow;
        fixture.Permissions.Current = new PermissionContext(employeeId, organizationId, DataScopeKind.Organization,
            [Anex.Domain.Permissions.ModelInvoke, Anex.Domain.Permissions.CostManage], [organizationId]);
        var model = new Anex.Domain.Catalog.ModelDefinition(Guid.NewGuid(), "model", "Model", Guid.NewGuid(),
            Anex.Domain.ModelProtocol.OpenAiCompletions, "upstream", Anex.Domain.Catalog.ModelCapabilities.Text, 8192, 1024);
        await fixture.UnitOfWork.Repository<Anex.Domain.Catalog.ModelDefinition>().AddAsync(model);
        var budget = new Budget(Guid.NewGuid(), organizationId, null, "Budget", 100m, "CNY", now.AddDays(-1), now.AddDays(1));
        await fixture.UnitOfWork.Repository<Budget>().AddAsync(budget);
        var service = fixture.GetService<CostService>(s => s.AddScoped<ICostService, CostService>());
        var reservation = await service.ReserveUsageAsync("model", 1, 1, 6m, "CNY", now.AddMinutes(5));
        Assert.True(reservation.IsSuccess, reservation.Error?.ToString());

        var updated = await service.UpdateBudgetAsync(budget.Id.ToString(), new Anex.Contracts.Cost.UpdateBudgetRequest(
            new Money(100m, "USD"), 80, 100, Anex.Contracts.Cost.OverQuotaPolicy.Deny));

        Assert.True(updated.IsFailure);
        Assert.Equal("budget-currency-reserved", updated.Error!.Code);
        Assert.Equal("CNY", budget.Currency);
        Assert.Equal(6m, budget.ReservedAmount);
    }

    [Fact]
    public async Task CheckUsageClearsExpiredReservationsBeforeEvaluatingLimits()
    {
        var fixture = new Fixture();
        var organizationId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        var now = fixture.Clock.UtcNow;
        fixture.Permissions.Current = new PermissionContext(employeeId, organizationId, DataScopeKind.Organization,
            [Anex.Domain.Permissions.PlatformAdmin, Anex.Domain.Permissions.CostRead,
                Anex.Domain.Permissions.CostManage, Anex.Domain.Permissions.QuotaRead], []);
        var model = new Anex.Domain.Catalog.ModelDefinition(Guid.NewGuid(), "model", "Model", Guid.NewGuid(),
            Anex.Domain.ModelProtocol.OpenAiCompletions, "upstream", Anex.Domain.Catalog.ModelCapabilities.Text, 8192, 1024);
        await fixture.UnitOfWork.Repository<Anex.Domain.Catalog.ModelDefinition>().AddAsync(model);
        var budget = new Budget(Guid.NewGuid(), organizationId, null, "Budget", 10m, "CNY", now.AddDays(-1), now.AddDays(1));
        await fixture.UnitOfWork.Repository<Budget>().AddAsync(budget);
        var service = fixture.GetService<CostService>(s => s.AddScoped<ICostService, CostService>());
        var reservation = await service.ReserveUsageAsync("model", 1, 1, 8m, "CNY", now.AddMinutes(1));
        Assert.True(reservation.IsSuccess, reservation.Error?.ToString());
        Assert.Equal(8m, budget.ReservedAmount);

        var laterService = fixture.GetService<CostService>(s =>
        {
            s.AddScoped<ICostService, CostService>();
            s.AddSingleton<IApplicationClock>(new SystemApplicationClock(new TestClock(now.AddMinutes(2))));
        });
        var check = await laterService.CheckUsageAsync("model", 1, 1, 5m, "CNY");
        Assert.True(check.IsSuccess, check.Error?.ToString());
        Assert.True(check.Value.Allowed);
        Assert.Equal(0m, budget.ReservedAmount);
        var released = await fixture.UnitOfWork.Repository<UsageReservation>().FindAsync(reservation.Value.Id);
        Assert.Equal(UsageReservation.ReleasedStatus, released!.Status);
    }

    [Fact]
    public async Task AdminManagedIdentityProvidersKeepSecretsWriteOnly()
    {
        var fixture = new Fixture();
        fixture.Permissions.Current = new PermissionContext(Guid.NewGuid(), Guid.NewGuid(), DataScopeKind.Organization,
            [Permissions.PlatformAdmin], []);
        var service = fixture.GetService<IdentityProviderService>(s => s.AddScoped<IIdentityProviderService, IdentityProviderService>());
        var created = await service.CreateIdentityProviderAsync(new CreateIdentityProviderRequest("Corp-SSO", "Corporate SSO",
            "Oidc", "client-id", "client-secret", "https://idp.example", "openid profile email", true, 0,
            "tenant-1", "sub", "email", "name"));
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.Equal("corp-sso", created.Value.Id);
        Assert.True(created.Value.SecretConfigured);
        var stored = fixture.UnitOfWork.Repository<IdentityProvider>().Query().Single();
        Assert.NotEqual("client-secret", stored.ProtectedClientSecret);
        Assert.Contains("client-secret", stored.ProtectedClientSecret);

        var listed = await service.GetIdentityProvidersAsync(1, 50);
        Assert.True(listed.IsSuccess, listed.Error?.ToString());
        var summary = Assert.Single(listed.Value.Items);
        Assert.Equal("tenant-1", summary.TenantRestriction);
        Assert.DoesNotContain("client-secret", System.Text.Json.JsonSerializer.Serialize(summary));

        var updated = await service.UpdateIdentityProviderAsync("corp-sso", new UpdateIdentityProviderRequest("Corporate SSO 2",
            "Oidc", "client-id", null, "https://idp.example", "openid", false, 0, null, null, null, null));
        Assert.True(updated.IsSuccess, updated.Error?.ToString());
        Assert.False(updated.Value.Enabled);
        Assert.True(updated.Value.SecretConfigured);
        Assert.Equal(stored.ProtectedClientSecret, fixture.UnitOfWork.Repository<IdentityProvider>().Query().Single().ProtectedClientSecret);

        var tested = await service.TestIdentityProviderAsync("corp-sso");
        Assert.True(tested.IsSuccess, tested.Error?.ToString());
        Assert.True(tested.Value.Reachable);

        fixture.Permissions.Current = fixture.EmployeeContext();
        var forbidden = await service.GetIdentityProvidersAsync(1, 50);
        Assert.True(forbidden.IsFailure);
        Assert.Equal(ResultErrorKind.Forbidden, forbidden.Error!.Kind);
    }

    [Fact]
    public async Task PersonalSupplierUpdatePreservesOfferIdentityAndStopsAffectedRoutes()
    {
        var fixture = new Fixture();
        var employeeId = Guid.NewGuid();
        var organizationId = Guid.NewGuid();
        var now = fixture.Clock.UtcNow;
        fixture.Permissions.Current = new PermissionContext(employeeId, organizationId, DataScopeKind.Self,
            [Anex.Domain.Permissions.ModelRead], []);
        var supplier = new Anex.Domain.Catalog.PersonalSupplier(Guid.NewGuid(), employeeId, "Personal",
            Anex.Domain.ModelProtocol.OpenAiCompletions, new Uri("http://127.0.0.1:8787/v1"), "BearerToken", "protected");
        supplier.ConfirmPolicy(false, now);
        var modelA = supplier.AddModel("model-a", "model-a", 1m, 2m, "CNY", 4096);
        var modelB = supplier.AddModel("model-b", "model-b", 1m, 2m, "CNY", 4096);
        var routeA = new Anex.Domain.Routing.PersonalRoute(Guid.NewGuid(), employeeId, "model-a",
            Anex.Domain.RouteStrategy.Priority, supplier.Id, modelA.Id, null, null);
        var routeB = new Anex.Domain.Routing.PersonalRoute(Guid.NewGuid(), employeeId, "model-b",
            Anex.Domain.RouteStrategy.Priority, supplier.Id, modelB.Id, null, null);
        await fixture.UnitOfWork.Repository<Anex.Domain.Catalog.PersonalSupplier>().AddAsync(supplier);
        await fixture.UnitOfWork.Repository<Anex.Domain.Routing.PersonalRoute>().AddAsync(routeA);
        await fixture.UnitOfWork.Repository<Anex.Domain.Routing.PersonalRoute>().AddAsync(routeB);
        var catalog = fixture.GetService<CatalogService>(s => s.AddScoped<ICatalogService, CatalogService>());
        var request = new UpdatePersonalSupplierRequest("Personal", "http://127.0.0.1:8787/v1",
            SupplierAuthenticationMethod.BearerToken, "personal", null,
            [new PersonalSupplierOfferInput("model-a", "model-a", new PersonalSupplierPriceInput(3m, 4m, 1m, "USD"))],
            Anex.Contracts.Common.EntityStatus.Disabled, true);

        var updated = await catalog.UpdatePersonalSupplierAsync(supplier.Id.ToString(), request);
        Assert.True(updated.IsSuccess, updated.Error?.ToString());
        Assert.Equal([modelA.Id], supplier.Models.Where(model => model.Status == Anex.Domain.EntityStatus.Enabled).Select(model => model.Id));
        Assert.Equal(modelA.Id, supplier.Models.Single(model => model.ModelName == "model-a").Id);
        Assert.Equal(3m, supplier.Models.Single(model => model.ModelName == "model-a").InputPricePerMillion);
        Assert.Equal("USD", supplier.Models.Single(model => model.ModelName == "model-a").Currency);
        Assert.Equal(Anex.Domain.EntityStatus.Disabled, supplier.Models.Single(model => model.ModelName == "model-b").Status);
        Assert.False(routeA.IsUsable);
        Assert.False(routeB.IsUsable);
    }

    [Fact]
    public async Task EmployeeModelListingUsesRoleAndAncestorGrantPolicy()
    {
        var fixture = new Fixture();
        var root = new Organization(Guid.NewGuid(), "Root", "ROOT", null, 0);
        var child = new Organization(Guid.NewGuid(), "Child", "CHILD", root.Id, 0);
        await fixture.UnitOfWork.Repository<Organization>().AddAsync(root);
        await fixture.UnitOfWork.Repository<Organization>().AddAsync(child);
        var userId = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        var supplierId = Guid.NewGuid();
        var granted = new Anex.Domain.Catalog.ModelDefinition(Guid.NewGuid(), "granted", "Granted", supplierId,
            Anex.Domain.ModelProtocol.OpenAiCompletions, "upstream", Anex.Domain.Catalog.ModelCapabilities.Text, 8192, 1024);
        var ungranted = new Anex.Domain.Catalog.ModelDefinition(Guid.NewGuid(), "ungranted", "Ungranted", supplierId,
            Anex.Domain.ModelProtocol.OpenAiCompletions, "upstream", Anex.Domain.Catalog.ModelCapabilities.Text, 8192, 1024);
        await fixture.UnitOfWork.Repository<Anex.Domain.Catalog.ModelDefinition>().AddAsync(granted);
        await fixture.UnitOfWork.Repository<Anex.Domain.Catalog.ModelDefinition>().AddAsync(ungranted);
        await fixture.UnitOfWork.Repository<UserRole>().AddAsync(new UserRole { UserId = userId, RoleId = roleId });
        await fixture.UnitOfWork.Repository<ModelGrant>().AddAsync(new ModelGrant { ModelId = granted.Id, RoleId = roleId });
        fixture.Permissions.Current = new PermissionContext(userId, child.Id, DataScopeKind.Self,
            [Anex.Domain.Permissions.ModelRead], []);
        var service = fixture.GetService<CatalogService>(s => s.AddScoped<ICatalogService, CatalogService>());
        var result = await service.GetEmployeeModelsAsync(null, null);
        Assert.Equal("granted", Assert.Single(result.Value.Items).LogicalName);
    }

    [Fact]
    public async Task SecurityMutationsEnforceGlobalAndObjectOrganizationScope()
    {
        var fixture = new Fixture();
        var root = new Organization(Guid.NewGuid(), "Root", "ROOT", null, 0);
        var other = new Organization(Guid.NewGuid(), "Other", "OTHER", null, 0);
        await fixture.UnitOfWork.Repository<Organization>().AddAsync(root);
        await fixture.UnitOfWork.Repository<Organization>().AddAsync(other);
        fixture.Permissions.Current = new PermissionContext(Guid.NewGuid(), root.Id, DataScopeKind.Organization,
            [Anex.Domain.Permissions.SecurityManage, Anex.Domain.Permissions.SecurityRead], [root.Id]);
        var service = fixture.GetService<SecurityService>(s => s.AddScoped<ISecurityService, SecurityService>());
        var global = await service.CreatePolicyAsync(new SaveSecurityPolicyRequest("global", null, false, false, 30, 365,
            DataClassification.Internal, null));
        Assert.True(global.IsFailure);
        Assert.Equal(ResultErrorKind.Forbidden, global.Error!.Kind);

        var securityEvent = new SecurityEvent(Guid.NewGuid(), "test", SecurityRisk.Low, null, null, other.Id,
            "trace", fixture.Clock.UtcNow);
        await fixture.UnitOfWork.Repository<SecurityEvent>().AddAsync(securityEvent);
        var resolved = await service.ResolveEventAsync(securityEvent.Id.ToString(), new ResolveSecurityEventRequest("fixed", "admin"));
        Assert.True(resolved.IsFailure);
        Assert.Equal(ResultErrorKind.Forbidden, resolved.Error!.Kind);

        var globalAudit = new AuditLog(Guid.NewGuid(), "action", "resource", "id", "actor", "Success", "trace",
            fixture.Clock.UtcNow, null);
        await fixture.UnitOfWork.Repository<AuditLog>().AddAsync(globalAudit);
        var hold = await service.SetLegalHoldAsync(new LegalHoldRequest("audit", globalAudit.Id.ToString(), true));
        Assert.True(hold.IsFailure);
        Assert.Equal(ResultErrorKind.Forbidden, hold.Error!.Kind);
    }

    [Fact]
    public async Task AssetDetailsAndMovesEnforceOrganizationScope()
    {
        var fixture = new Fixture();
        var organizationA = Guid.NewGuid();
        var organizationB = Guid.NewGuid();
        var managerId = Guid.NewGuid();
        var otherOwnerId = Guid.NewGuid();
        var foreignAsset = new Anex.Domain.Resources.AssetRecord(Guid.NewGuid(), "Foreign", ResourceKind.Prompt,
            Guid.NewGuid(), "foreign-resource", "1", otherOwnerId, organizationB, "Private");
        var movableAsset = new Anex.Domain.Resources.AssetRecord(Guid.NewGuid(), "Movable", ResourceKind.Prompt,
            Guid.NewGuid(), "movable-resource", "1", managerId, organizationA, "Private");
        await fixture.UnitOfWork.Repository<Anex.Domain.Resources.AssetRecord>().AddAsync(foreignAsset);
        await fixture.UnitOfWork.Repository<Anex.Domain.Resources.AssetRecord>().AddAsync(movableAsset);
        fixture.Permissions.Current = new PermissionContext(managerId, organizationA, DataScopeKind.Organization,
            [Anex.Domain.Permissions.ResourceRead, Anex.Domain.Permissions.AssetManage], [organizationA]);
        var service = fixture.GetService<ResourceService>(s => s.AddScoped<IResourceService, ResourceService>());

        var read = await service.GetAssetAsync(foreignAsset.Id.ToString());
        Assert.True(read.IsFailure);
        Assert.Equal(ResultErrorKind.Forbidden, read.Error!.Kind);
        var move = await service.UpdateAssetAsync(movableAsset.Id.ToString(), new Anex.Contracts.Resources.UpdateAssetRequest(
            "Movable", managerId.ToString(), organizationB.ToString(), Anex.Contracts.Resources.AssetSharingScope.Private,
            Anex.Contracts.Resources.AssetLifecycleStatus.Active, []));
        Assert.True(move.IsFailure);
        Assert.Equal(ResultErrorKind.Forbidden, move.Error!.Kind);
        Assert.Equal(organizationA, movableAsset.OrganizationId);
    }

    [Fact]
    public async Task OrganizationSyncConflictListsAreScopedToVisibleOrganizations()
    {
        var fixture = new Fixture();
        var visible = new Organization(Guid.NewGuid(), "Visible", "VISIBLE", null, 0);
        var hidden = new Organization(Guid.NewGuid(), "Hidden", "HIDDEN", null, 1);
        await fixture.UnitOfWork.Repository<Organization>().AddAsync(visible);
        await fixture.UnitOfWork.Repository<Organization>().AddAsync(hidden);
        await fixture.UnitOfWork.Repository<Anex.Domain.Iam.OrganizationSyncConflict>().AddAsync(
            new Anex.Domain.Iam.OrganizationSyncConflict(Guid.NewGuid(), "Organization", visible.Id.ToString(), "HR visible", "Local visible"));
        await fixture.UnitOfWork.Repository<Anex.Domain.Iam.OrganizationSyncConflict>().AddAsync(
            new Anex.Domain.Iam.OrganizationSyncConflict(Guid.NewGuid(), "Organization", hidden.Id.ToString(), "HR hidden", "Local hidden"));
        fixture.Permissions.Current = new PermissionContext(Guid.NewGuid(), visible.Id, DataScopeKind.Organization,
            [Anex.Domain.Permissions.OrganizationRead], [visible.Id]);
        var service = fixture.GetService<IdentityService>(s => s.AddScoped<IIdentityService, IdentityService>());

        var result = await service.GetSyncConflictsAsync(1, 50);

        Assert.True(result.IsSuccess, result.Error?.ToString());
        var conflict = Assert.Single(result.Value.Items);
        Assert.Equal(visible.Id.ToString(), conflict.EntityId);
        Assert.DoesNotContain("HR hidden", result.Value.Items.Select(item => item.SourceValue));
    }

    [Fact]
    public async Task ReadOnlyConfigurationUsersCannotPersistValidation()
    {
        var fixture = new Fixture();
        var config = new Anex.Domain.Configuration.ConfigVersion(Guid.NewGuid(), 1, "{}", "reader", RunMode.Normal, fixture.Clock.UtcNow);
        await fixture.UnitOfWork.Repository<Anex.Domain.Configuration.ConfigVersion>().AddAsync(config);
        fixture.Permissions.Current = new PermissionContext(Guid.NewGuid(), Guid.NewGuid(), DataScopeKind.Self,
            [Anex.Domain.Permissions.ConfigRead], []);
        var service = fixture.GetService<ConfigurationService>(s => s.AddScoped<IConfigurationService, ConfigurationService>());

        var result = await service.ValidateVersionAsync(config.Id.ToString());

        Assert.True(result.IsFailure);
        Assert.Equal(ResultErrorKind.Forbidden, result.Error!.Kind);
        Assert.Equal(ConfigStatus.Draft, config.Status);
    }

    [Fact]
    public async Task QuotaCreationAndEvaluationRespectOrganizationAndSubjectBoundaries()
    {
        var fixture = new Fixture();
        var organizationA = Guid.NewGuid();
        var organizationB = Guid.NewGuid();
        var employeeA = Guid.NewGuid();
        var employeeB = Guid.NewGuid();
        await fixture.UnitOfWork.Repository<User>().AddAsync(new User(employeeA, "employee-a", "Employee A", "a@anex.invalid", organizationA));
        await fixture.UnitOfWork.Repository<User>().AddAsync(new User(employeeB, "employee-b", "Employee B", "b@anex.invalid", organizationB));
        var model = new Anex.Domain.Catalog.ModelDefinition(Guid.NewGuid(), "model", "Model", Guid.NewGuid(),
            Anex.Domain.ModelProtocol.OpenAiCompletions, "upstream", Anex.Domain.Catalog.ModelCapabilities.Text, 8192, 1024);
        await fixture.UnitOfWork.Repository<Anex.Domain.Catalog.ModelDefinition>().AddAsync(model);
        var quota = new Quota(Guid.NewGuid(), "organization-a-model", QuotaDimension.Requests, QuotaPeriod.Day, 1,
            organizationA, null, null, model.Id);
        await fixture.UnitOfWork.Repository<Quota>().AddAsync(quota);
        var call = new CallRecord(Guid.NewGuid(), "organization-a-call", Anex.Domain.ModelProtocol.OpenAiCompletions,
            "model", 200, fixture.Clock.UtcNow, fixture.Clock.UtcNow);
        call.SetIdentity(employeeA, null, null, organizationA);
        await fixture.UnitOfWork.Repository<CallRecord>().AddAsync(call);
        fixture.Permissions.Current = new PermissionContext(employeeB, organizationB, DataScopeKind.Self,
            [Anex.Domain.Permissions.ModelInvoke], []);
        var service = fixture.GetService<CostService>(s => s.AddScoped<ICostService, CostService>());

        var allowed = await service.CheckUsageAsync("model", 1, 1, 0m);
        Assert.True(allowed.Value.Allowed);
        fixture.Permissions.Current = new PermissionContext(employeeA, organizationA, DataScopeKind.Organization,
            [Anex.Domain.Permissions.QuotaManage], [organizationA]);
        var global = await service.CreateQuotaAsync(new Anex.Contracts.Cost.CreateQuotaRequest("global", "employee",
            employeeB.ToString(), null, Anex.Contracts.Cost.QuotaDimension.Requests, 1, null,
            Anex.Contracts.Cost.QuotaPeriod.Daily, null, null, Anex.Contracts.Cost.OverQuotaPolicy.Deny));
        var crossOrganization = await service.CreateQuotaAsync(new Anex.Contracts.Cost.CreateQuotaRequest("cross", "employee",
            employeeB.ToString(), organizationA.ToString(), Anex.Contracts.Cost.QuotaDimension.Requests, 1, null,
            Anex.Contracts.Cost.QuotaPeriod.Daily, null, null, Anex.Contracts.Cost.OverQuotaPolicy.Deny));
        Assert.True(global.IsFailure);
        Assert.True(crossOrganization.IsFailure);
    }

    [Fact]
    public async Task AuxiliaryBatchPaginationDoesNotOverflowForLargePageNumbers()
    {
        var fixture = new Fixture();
        var context = fixture.EmployeeContext();
        fixture.Permissions.Current = context;
        var supplier = CreateAuxiliarySupplier();
        var batch = new BatchRecord(Guid.NewGuid(), context.SubjectId, context.SubjectId, null,
            context.OrganizationId!.Value, supplier.Id, "batch-1", Guid.NewGuid(), "/v1/files", "24h", "Validating", 1, "{}", fixture.Clock.UtcNow);
        await fixture.UnitOfWork.Repository<Supplier>().AddAsync(supplier);
        await fixture.UnitOfWork.Repository<BatchRecord>().AddAsync(batch);
        var service = fixture.GetService<AuxiliaryGatewayService>(services =>
            services.AddSingleton<IAuxiliaryUpstreamTransport>(new FakeAuxiliaryUpstreamTransport()));

        var descriptors = await service.ListBatchDescriptorsAsync(int.MaxValue, 500);
        var batches = await service.ListBatchesAsync(int.MaxValue, 500);

        Assert.True(descriptors.IsSuccess);
        Assert.Empty(descriptors.Value!.Items);
        Assert.Equal(1, descriptors.Value.TotalCount);
        Assert.True(batches.IsSuccess);
        Assert.Empty(batches.Value!.Items);
        Assert.Equal(1, batches.Value.TotalCount);
    }

    [Fact]
    public async Task AuxiliaryFileListPreservesCursorOrdering()
    {
        var fixture = new Fixture();
        var context = fixture.EmployeeContext();
        fixture.Permissions.Current = context;
        var supplier = CreateAuxiliarySupplier();
        var repository = fixture.UnitOfWork.Repository<FileRecord>();
        var createdAt = fixture.Clock.UtcNow;
        var files = Enumerable.Range(0, 100)
            .Select(index => FileRecord.ReferenceSupplierFile(Guid.NewGuid(), context.SubjectId, context.SubjectId, null,
                context.OrganizationId!.Value, supplier.Id, $"file-{index}", "batch", createdAt.AddMinutes(index)))
            .ToArray();
        foreach (var file in files) await repository.AddAsync(file);
        await fixture.UnitOfWork.Repository<Supplier>().AddAsync(supplier);
        var service = fixture.GetService<AuxiliaryGatewayService>(services =>
            services.AddSingleton<IAuxiliaryUpstreamTransport>(new FakeAuxiliaryUpstreamTransport()));

        var first = await service.ListFilesAsync(new FileQueryRequest(Limit: 2));

        Assert.True(first.IsSuccess);
        Assert.Equal([files[99].Id.ToString(), files[98].Id.ToString()], first.Value!.Data.Select(file => file.Id).ToArray());
        Assert.True(first.Value.HasMore);

        var second = await service.ListFilesAsync(new FileQueryRequest(Limit: 2, After: first.Value.LastId));
        Assert.True(second.IsSuccess);
        Assert.Equal([files[97].Id.ToString(), files[96].Id.ToString()], second.Value!.Data.Select(file => file.Id).ToArray());
        Assert.True(second.Value.HasMore);

        var ascending = await service.ListFilesAsync(new FileQueryRequest(Limit: 2, Order: "asc"));
        Assert.True(ascending.IsSuccess);
        Assert.Equal([files[0].Id.ToString(), files[1].Id.ToString()], ascending.Value!.Data.Select(file => file.Id).ToArray());
        Assert.True(ascending.Value.HasMore);
    }

    [Fact]
    public async Task AuxiliaryFileListPreservesAscendingTieBreakerAndUnknownCursorBehavior()
    {
        var fixture = new Fixture();
        var context = fixture.EmployeeContext();
        fixture.Permissions.Current = context;
        var supplier = CreateAuxiliarySupplier();
        var createdAt = fixture.Clock.UtcNow;
        var files = Enumerable.Range(1, 4).Select(value => FileRecord.ReferenceSupplierFile(
            new Guid(value, 0, 0, new byte[8]), context.SubjectId, context.SubjectId, null,
            context.OrganizationId!.Value, supplier.Id, $"file-{value}", "batch", createdAt)).ToArray();
        foreach (var file in files) await fixture.UnitOfWork.Repository<FileRecord>().AddAsync(file);
        await fixture.UnitOfWork.Repository<Supplier>().AddAsync(supplier);
        var service = fixture.GetService<AuxiliaryGatewayService>(services =>
            services.AddSingleton<IAuxiliaryUpstreamTransport>(new FakeAuxiliaryUpstreamTransport()));

        var ascending = await service.ListFilesAsync(new FileQueryRequest(Limit: 2, Order: "asc"));
        Assert.True(ascending.IsSuccess);
        Assert.Equal([files[3].Id.ToString(), files[2].Id.ToString()], ascending.Value!.Data.Select(file => file.Id).ToArray());

        var after = await service.ListFilesAsync(new FileQueryRequest(Limit: 2, After: files[1].Id.ToString(), Order: "asc"));
        Assert.True(after.IsSuccess);
        Assert.Equal([files[3].Id.ToString(), files[2].Id.ToString()], after.Value!.Data.Select(file => file.Id).ToArray());

        var unknownBefore = await service.ListFilesAsync(new FileQueryRequest(Limit: 2, Before: Guid.NewGuid().ToString(), Order: "asc"));
        Assert.True(unknownBefore.IsSuccess);
        Assert.Equal(2, unknownBefore.Value!.Data.Count);
        Assert.True(unknownBefore.Value.HasMore);

        var unknownAfter = await service.ListFilesAsync(new FileQueryRequest(After: Guid.NewGuid().ToString()));
        Assert.True(unknownAfter.IsSuccess);
        Assert.Empty(unknownAfter.Value!.Data);
        Assert.False(unknownAfter.Value.HasMore);
    }

    [Fact]
    public async Task AuxiliaryDownloadsReleaseUpstreamResponsesWhenContentIsDisposed()
    {
        var fixture = new Fixture();
        var context = fixture.EmployeeContext();
        fixture.Permissions.Current = context;
        var supplier = CreateAuxiliarySupplier();
        var file = FileRecord.ReferenceSupplierFile(Guid.NewGuid(), context.SubjectId, context.SubjectId, null,
            context.OrganizationId!.Value, supplier.Id, "file-1", "batch", fixture.Clock.UtcNow);
        var batch = new BatchRecord(Guid.NewGuid(), context.SubjectId, context.SubjectId, null,
            context.OrganizationId!.Value, supplier.Id, "batch-1", file.Id, "/v1/files", "24h", "Validating", 1, "{}", fixture.Clock.UtcNow);
        batch.UpdateStatus("Completed", 1, 0, 1, "batch-output-1", null, fixture.Clock.UtcNow, null, null, null, fixture.Clock.UtcNow);
        await fixture.UnitOfWork.Repository<Supplier>().AddAsync(supplier);
        await fixture.UnitOfWork.Repository<FileRecord>().AddAsync(file);
        await fixture.UnitOfWork.Repository<BatchRecord>().AddAsync(batch);
        var fileContent = new TrackingHttpContent("file-content");
        var batchContent = new TrackingHttpContent("batch-content");
        var responses = new Queue<HttpResponseMessage>([
            new(HttpStatusCode.OK) { Content = fileContent },
            new(HttpStatusCode.OK) { Content = batchContent }
        ]);
        var service = fixture.GetService<AuxiliaryGatewayService>(services => services.AddSingleton<IAuxiliaryUpstreamTransport>(
            new FakeAuxiliaryUpstreamTransport(_ => Task.FromResult(responses.Dequeue()))));

        var downloadedFile = await service.DownloadFileAsync(file.Id.ToString());
        Assert.True(downloadedFile.IsSuccess);
        Assert.False(fileContent.Disposed);
        using (var reader = new StreamReader(downloadedFile.Value!.Content, leaveOpen: true))
        {
            Assert.Equal("file-content", await reader.ReadToEndAsync());
        }

        await downloadedFile.Value.Content.DisposeAsync();
        Assert.True(fileContent.Disposed);

        var downloadedBatch = await service.DownloadBatchResultsAsync(batch.Id.ToString());
        Assert.True(downloadedBatch.IsSuccess);
        Assert.False(batchContent.Disposed);
        using (var reader = new StreamReader(downloadedBatch.Value!.Content, leaveOpen: true))
        {
            Assert.Equal("batch-content", await reader.ReadToEndAsync());
        }

        await downloadedBatch.Value.Content.DisposeAsync();
        Assert.True(batchContent.Disposed);
    }

    private static Supplier CreateAuxiliarySupplier()
    {
        var endpoint = new Uri("https://supplier.example/v1");
        var supplier = new Supplier(Guid.NewGuid(), "Auxiliary supplier", Anex.Domain.ModelProtocol.OpenAiCompletions, endpoint, "BearerToken");
        supplier.AddCredential(Guid.NewGuid(), "encrypted:secret", null, endpoint, null);
        return supplier;
    }

    [Fact]
    public void OutboundEndpointsBlockUnsafeAddressesAndCsvNeutralizesFormulas()
    {
        Assert.Throws<ApplicationException>(() => OutboundEndpointValidator.Validate("http://127.0.0.1/v1", false));
        Assert.Throws<ApplicationException>(() => OutboundEndpointValidator.Validate("http://10.0.0.1/v1", true));
        Assert.Throws<ApplicationException>(() => OutboundEndpointValidator.Validate("http://169.254.169.254/v1", true));
        Assert.Throws<ApplicationException>(() => OutboundEndpointValidator.Validate("http://0.0.0.0/v1", true));
        Assert.Throws<ApplicationException>(() => OutboundEndpointValidator.Validate("http://[::]/v1", true));
        Assert.Throws<ApplicationException>(() => OutboundEndpointValidator.Validate("http://[2001:db8::1]/v1", true));
        Assert.Throws<ApplicationException>(() => OutboundEndpointValidator.Validate("http://224.0.0.1/v1", true));
        Assert.Throws<ApplicationException>(() => OutboundEndpointValidator.Validate("http://255.255.255.255/v1", true));
        Assert.Throws<ApplicationException>(() => OutboundEndpointValidator.Validate("http://100.64.0.1/v1", true));
        Assert.Equal("http://127.0.0.1/v1", OutboundEndpointValidator.Validate("http://127.0.0.1/v1", true).ToString());
        Assert.Equal("http://[2606:4700:4700::1111]/v1", OutboundEndpointValidator.Validate("http://[2606:4700:4700::1111]/v1", true).ToString());
        Assert.Equal("\"'=1+1\"", CsvEncoder.Encode("=1+1"));
        Assert.Equal("\"'+safe\"", CsvEncoder.Encode("+safe"));
        Assert.Equal("\"'-safe\"", CsvEncoder.Encode("-safe"));
        Assert.Equal("\"'@safe\"", CsvEncoder.Encode("@safe"));
        Assert.Equal("\"plain\"", CsvEncoder.Encode("plain"));
    }

    [Fact]
    public void PermissionContextDefaultDeniesAndScopesOrganizations()
    {
        var context = new PermissionContext(Guid.NewGuid(), Guid.NewGuid(), DataScopeKind.Organization,
            [Permissions.OrganizationRead], [Guid.NewGuid()]);
        Assert.Throws<UnauthorizedAccessException>(() => context.Require(Permissions.UserManage));
        Assert.True(context.CanAccessOrganization(context.OrganizationId!.Value));
        Assert.False(context.CanAccessOrganization(Guid.NewGuid()));
    }

    private static JsonElement Json(string value)
    {
        using var document = JsonDocument.Parse(value);
        return document.RootElement.Clone();
    }

    private sealed class Fixture
    {
        public FakeUnitOfWork UnitOfWork { get; } = new();
        public MutablePermissions Permissions { get; } = new();
        public TestClock Clock { get; } = new(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

        public PermissionContext EmployeeContext(Guid? subject = null) => new(subject ?? Guid.NewGuid(), Guid.NewGuid(),
            DataScopeKind.Self, [Anex.Domain.Permissions.ModelInvoke, Anex.Domain.Permissions.WorkspaceReport, Anex.Domain.Permissions.TelemetryWrite,
                Anex.Domain.Permissions.ToolReport, Anex.Domain.Permissions.McpReport, Anex.Domain.Permissions.ModelRead, Anex.Domain.Permissions.QuotaRead, Anex.Domain.Permissions.SessionRead],
            [], null, Guid.NewGuid(), "device");

        public async Task<(IdentityService Service, Organization Source, Organization Target, User Employee)> CreateMigrationScenarioAsync()
        {
            var root = new Organization(Guid.NewGuid(), "Root", "ROOT", null, 0);
            var source = new Organization(Guid.NewGuid(), "Engineering", "ENG", root.Id, 1);
            var target = new Organization(Guid.NewGuid(), "Research", "RND", root.Id, 2);
            var employee = new User(Guid.NewGuid(), "employee", "Employee", string.Empty, source.Id);
            employee.Sessions.Add(new Session(Guid.NewGuid(), employee.Id, Guid.NewGuid(), source.Id, "anex-cli",
                "model:invoke", Clock.UtcNow.AddMinutes(15), Clock.UtcNow.AddHours(8)));
            employee.PersonalRoutes.Add(new Anex.Domain.Routing.PersonalRoute(Guid.NewGuid(), employee.Id, "review",
                Anex.Domain.RouteStrategy.Priority, Guid.NewGuid(), Guid.NewGuid(), null, null));
            foreach (var organization in new[] { root, source, target })
            {
                await UnitOfWork.Repository<Organization>().AddAsync(organization);
            }

            await UnitOfWork.Repository<User>().AddAsync(employee);
            Permissions.Current = new PermissionContext(Guid.NewGuid(), root.Id, DataScopeKind.Organization,
                [Anex.Domain.Permissions.PlatformAdmin], [root.Id, source.Id, target.Id]);
            return (GetService<IdentityService>(_ => { }), source, target, employee);
        }

        public T GetService<T>(Action<IServiceCollection> register) where T : notnull
        {
            var services = new ServiceCollection();
            services.AddSingleton<IUnitOfWork>(UnitOfWork);
            services.AddSingleton<IPermissionContextAccessor>(Permissions);
            services.AddSingleton<ICostPolicy>(new FixedCostPolicy());
            services.AddScoped<ICurrencyConverter, CurrencyConverter>();
            services.AddSingleton<IAuditWriter, FakeAuditWriter>();
            services.AddSingleton<IApplicationClock>(new SystemApplicationClock(Clock));
            services.AddSingleton<ITraceContextAccessor, FixedTraceContext>();
            services.AddSingleton<PreviewStore>();
            services.AddSingleton<IJobEnqueuer, FakeJobEnqueuer>();
            services.AddSingleton<ISecretProtector, FakeSecrets>();
            services.AddSingleton<ISupplierProbe, FakeProbe>();
            services.AddSingleton<IOutboundEndpointPolicy, DevelopmentEndpointPolicy>();
            services.AddSingleton<IModelsDevCatalog, FakeModelsDev>();
            services.AddSingleton<IOutboxWriter, FakeOutbox>();
            services.AddSingleton<IDatabaseStatus, FixedDatabaseStatus>();
            services.AddSingleton<IResourceUsageCollector, FakeResourceUsageCollector>();
            services.AddScoped<ITelemetryService, TelemetryService>();
            services.AddSingleton<IExternalIdentityClient, FakeExternalIdentityClient>();
            register(services);
            services.AddScoped(typeof(T));
            return services.BuildServiceProvider().GetRequiredService<T>()!;
        }
    }

    private sealed class MutablePermissions : IPermissionContextAccessor
    {
        public PermissionContext Current { get; set; } = new(Guid.Empty, null, DataScopeKind.Self, [], []);
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        private readonly Dictionary<Type, object> _sets = [];
        public IRepository<T> Repository<T>() where T : class => new FakeRepository<T>(GetSet<T>());
        private List<T> GetSet<T>() where T : class
        {
            if (!_sets.TryGetValue(typeof(T), out var value))
            {
                value = new List<T>();
                _sets[typeof(T)] = value;
            }

            return (List<T>)value;
        }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
        public Task<Result> InTransactionAsync(Func<Task<Result>> operation, CancellationToken cancellationToken = default) => operation();
        public Task<Result<T>> InTransactionAsync<T>(Func<Task<Result<T>>> operation, CancellationToken cancellationToken = default) => operation();
    }

    private sealed class FakeRepository<T>(List<T> set) : IRepository<T> where T : class
    {
        public IQueryable<T> Query(params Expression<Func<T, object?>>[] includes) => set.AsQueryable();
        public Task<T?> FindAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(set.Cast<Entity>().FirstOrDefault(entity => entity.Id == id) as T);
        public Task AddAsync(T entity, CancellationToken cancellationToken = default) { set.Add(entity); return Task.CompletedTask; }
        public void Remove(T entity) => set.Remove(entity);
    }

    private sealed class FakeAuxiliaryUpstreamTransport : IAuxiliaryUpstreamTransport
    {
        private readonly Func<AuxiliaryUpstreamRequest, Task<HttpResponseMessage>> _handler;

        public FakeAuxiliaryUpstreamTransport(Func<AuxiliaryUpstreamRequest, Task<HttpResponseMessage>>? handler = null)
        {
            _handler = handler ?? (_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        }

        public Task<HttpResponseMessage> SendAsync(AuxiliaryUpstreamRequest request, CancellationToken cancellationToken = default) =>
            _handler(request);
    }

    private sealed class TrackingHttpContent(string content) : HttpContent
    {
        private readonly byte[] _content = System.Text.Encoding.UTF8.GetBytes(content);
        public bool Disposed { get; private set; }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            stream.WriteAsync(_content, 0, _content.Length);

        protected override bool TryComputeLength(out long length)
        {
            length = _content.Length;
            return true;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) Disposed = true;
            base.Dispose(disposing);
        }
    }

    private sealed class FakeAuditWriter : IAuditWriter
    {
        public Task WriteAsync(string action, string resourceType, string resourceId, string result, string traceId,
            string metadataJson = "{}", string category = "Management", Guid? organizationId = null,
            CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeSecrets : ISecretProtector
    {
        public Task<string> ProtectAsync(string secret, CancellationToken cancellationToken = default) => Task.FromResult("encrypted:" + secret);
        public Task<string> UnprotectAsync(string protectedSecret, CancellationToken cancellationToken = default) => Task.FromResult(protectedSecret.Replace("encrypted:", ""));
    }

    private sealed class FakeProbe : ISupplierProbe
    {
        public Task<SupplierHealthResponse> ProbeAsync(Anex.Domain.Catalog.Supplier supplier, Anex.Domain.Catalog.SupplierCredential credential, CancellationToken cancellationToken = default) =>
            Task.FromResult(new SupplierHealthResponse(supplier.Id.ToString(), true, DateTimeOffset.UtcNow, 1, 0));
        public Task<SupplierHealthResponse> ProbeAsync(Anex.Domain.Catalog.PersonalSupplier supplier, CancellationToken cancellationToken = default) =>
            Task.FromResult(new SupplierHealthResponse(supplier.Id.ToString(), true, DateTimeOffset.UtcNow, 1, 0));
    }

    private sealed class FakeModelsDev : IModelsDevCatalog
    {
        public Task<ModelsDevImportPreview> PreviewAsync(ModelsDevImportPreviewRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ModelsDevImportPreview("preview", 0, 0, 0, []));
        public Task<OperationResponse> ImportAsync(ModelsDevImportRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new OperationResponse(request.PreviewId, "Completed"));
    }

    private sealed class FakeOutbox : IOutboxWriter
    {
        public Task PublishAsync(string eventType, object payload, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeJobEnqueuer : IJobEnqueuer
    {
        public Task EnqueueOrganizationSyncAsync(Guid runId) => Task.CompletedTask;
        public Task EnqueueHealthChecksAsync() => Task.CompletedTask;
        public Task EnqueueRetentionCleanupAsync() => Task.CompletedTask;
        public Task EnqueueAlertEscalationAsync() => Task.CompletedTask;
    }

    private sealed class FakeResourceUsageCollector : IResourceUsageCollector
    {
        public Task CollectAsync(Anex.Domain.Telemetry.UsageEvent usageEvent, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class DevelopmentEndpointPolicy : IOutboundEndpointPolicy
    {
        public bool AllowLoopback => true;
    }

    private sealed class FixedDatabaseStatus : IDatabaseStatus
    {
        public string ProviderName => "Test";
    }

    private sealed class FixedCostPolicy : ICostPolicy
    {
        public string DefaultCurrency => "CNY";
    }

    private sealed class FixedTraceContext : ITraceContextAccessor
    {
        public string TraceId => "test-trace";
    }

    private sealed class FakeExternalIdentityClient : IExternalIdentityClient
    {
        public string BuildAuthorizationUrl(ExternalIdentityProvider provider, Uri callbackUri, string codeChallenge,
            string state, string nonce, string scopes, string? loginHint) => "https://idp.example/authorize";

        public Task<ExternalIdentityResult> ExchangeCodeAsync(ExternalIdentityProvider provider, string code,
            Uri callbackUri, string codeVerifier, string nonce, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<string> TestAsync(ExternalIdentityProvider provider, CancellationToken cancellationToken = default) =>
            Task.FromResult("Provider configuration is reachable.");
    }
}

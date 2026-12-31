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
// Modified to compare route candidates in the configured base currency with locked rates (2026-12-25).
// Modified to resolve enterprise routes for an explicitly selected model identity (2026-12-29).
// Modified to bind personal routes to authorized models and return readable offer names (2026-12-31).
// Modified to preserve legacy model codes and reject incompatible personal routes (2026-12-31).

using Anex.Application.Catalog;
using Anex.Application.Common;
using Anex.Application.Cost;
using Anex.Contracts.Common;
using Anex.Contracts.Routing;
using Anex.Core.Primitives;
using Anex.Domain;
using Anex.Domain.Iam;
using ApplicationException = Anex.Application.Common.ApplicationException;
using CatalogDomain = Anex.Domain.Catalog;
using EntityStatus = Anex.Domain.EntityStatus;
using ModelCapabilities = Anex.Domain.Catalog.ModelCapabilities;
using ModelDefinition = Anex.Domain.Catalog.ModelDefinition;
using ModelProtocol = Anex.Domain.ModelProtocol;
using PersonalModelOffer = Anex.Domain.Catalog.PersonalModelOffer;
using PersonalRoute = Anex.Domain.Routing.PersonalRoute;
using PersonalSupplier = Anex.Domain.Catalog.PersonalSupplier;
using RouteCandidate = Anex.Domain.Routing.RouteCandidate;
using RouteEvaluationInput = Anex.Domain.Routing.RouteEvaluationInput;
using RouteStrategy = Anex.Contracts.Routing.RouteStrategy;
using RoutingDomain = Anex.Domain.Routing;
using Supplier = Anex.Domain.Catalog.Supplier;

namespace Anex.Application.Routing;

public sealed class RoutingService(IUnitOfWork unitOfWork, IPermissionContextAccessor permissions,
    IAuditWriter auditWriter, IApplicationClock clock, ITraceContextAccessor traceContext,
    ICurrencyConverter converter)
    : ApplicationServiceBase(unitOfWork, permissions, auditWriter, clock, traceContext), IRoutingService
{
    public Task<Result<PagedResponse<RouteDefinition>>> GetRoutesAsync(int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.RouteRead);
            var routes = UnitOfWork.Repository<RoutingDomain.RouteDefinition>().Query(r => r.Nodes, r => r.Edges)
                .OrderByDescending(r => r.Version).ToArray().Select(ToContract).AsQueryable();
            return PageAsync(routes, page, pageSize);
        }, Anex.Domain.Permissions.RouteRead);

    public Task<Result<RouteDefinition>> GetRouteAsync(string id) =>
        ExecuteAsync(async () =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.RouteRead);
            var route = UnitOfWork.Repository<RoutingDomain.RouteDefinition>().Query(r => r.Nodes, r => r.Edges)
                .SingleOrDefault(r => r.Id == ParseId(id)) ?? throw new KeyNotFoundException();
            return ToContract(route);
        }, Anex.Domain.Permissions.RouteRead);

    public Task<Result<RouteDefinition>> SaveRouteAsync(SaveRouteDefinitionRequest request) =>
        ExecuteAsync(async () =>
        {
            if (request.ExpectedVersion > 0)
            {
                var current = UnitOfWork.Repository<RoutingDomain.RouteDefinition>().Query()
                    .Where(r => r.Name == request.Name).OrderByDescending(r => r.Version).FirstOrDefault();
                if (current is null || current.Version != request.ExpectedVersion)
                {
                    throw new ApplicationException(409, "version-conflict", "The route changed since it was loaded.");
                }
            }

            var existingVersions = UnitOfWork.Repository<RoutingDomain.RouteDefinition>().Query()
                .Where(r => r.Name == request.Name).Select(r => r.Version).ToList();
            var version = (existingVersions.Count > 0 ? existingVersions.Max() : 0) + 1;
            var route = new RoutingDomain.RouteDefinition(Guid.NewGuid(), request.Name, version, Clock.UtcNow);
            route.SetReliability(Serialize(request.Reliability));
            route.SetDefinition(Serialize(request));
            var idMap = new Dictionary<string, Guid>();
            foreach (var node in request.Nodes)
            {
                var kind = node.Kind switch
                {
                    RouteNodeKind.ModelEntry => RoutingDomain.RouteNodeKind.ExposedModel,
                    RouteNodeKind.Strategy => RoutingDomain.RouteNodeKind.Strategy,
                    RouteNodeKind.Supplier => RoutingDomain.RouteNodeKind.Supplier,
                    _ => throw new ApplicationException(400, "invalid-node", "Unknown route node kind.")
                };
                var configuration = new Dictionary<string, string?>
                {
                    ["modelId"] = node.ModelId,
                    ["supplierId"] = node.SupplierId,
                    ["strategy"] = node.Strategy?.ToString(),
                    ["priority"] = node.Priority?.ToString()
                };
                var added = route.AddNode(kind, node.Name, Serialize(configuration.Where(p => p.Value is not null)
                    .ToDictionary(p => p.Key, p => p.Value!)), (double)(node.Position?.X ?? 0), (double)(node.Position?.Y ?? 0));
                idMap[node.Id] = added.Id;
            }

            foreach (var edge in request.Edges)
            {
                if (!idMap.TryGetValue(edge.FromNodeId, out var source) || !idMap.TryGetValue(edge.ToNodeId, out var target))
                {
                    throw new ApplicationException(400, "invalid-edge", "An edge references an unknown node.");
                }

                var conditions = edge.Conditions is null ? null : Serialize(edge.Conditions.Select(c => new
                {
                    kind = c.Kind.ToString(),
                    field = c.Field,
                    value = c.Value
                }));
                route.AddEdge(source, target, (int)(edge.Weight ?? 1), edge.Priority ?? 0,
                    TranslateConditions(edge.Conditions), edge.FailoverOrder ?? 0);
            }

            await UnitOfWork.Repository<RoutingDomain.RouteDefinition>().AddAsync(route);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("route.save", "RouteDefinition", route.Id.ToString(), Serialize(new { request.Name, version }), category: "Configuration");
            return ToContract(route);
        }, Anex.Domain.Permissions.RouteManage);

    public Task<Result<RouteValidationResult>> ValidateRouteAsync(Guid draftId) =>
        ExecuteAsync(async () =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.RouteRead);
            var route = UnitOfWork.Repository<RoutingDomain.RouteDefinition>().Query(r => r.Nodes, r => r.Edges)
                .SingleOrDefault(r => r.Id == draftId) ?? throw new KeyNotFoundException();
            return Validate(route);
        }, Anex.Domain.Permissions.RouteRead);

    public Task<Result<RouteDefinition>> PublishRouteAsync(string id, PublishRouteRequest request) =>
        ExecuteAsync(async () =>
        {
            var route = UnitOfWork.Repository<RoutingDomain.RouteDefinition>().Query(r => r.Nodes, r => r.Edges)
                .SingleOrDefault(r => r.Id == ParseId(id)) ?? throw new KeyNotFoundException();
            if (route.Version != request.ExpectedVersion)
            {
                throw new ApplicationException(409, "version-conflict", "The route version does not match.");
            }

            if (string.IsNullOrWhiteSpace(request.ConfirmationToken))
            {
                throw new ApplicationException(400, "confirmation-required", "Publishing a route requires confirmation.");
            }

            var validation = Validate(route);
            if (!validation.Valid)
            {
                throw new ApplicationException(400, "route-invalid", string.Join(" ", validation.Issues.Select(i => i.Message)));
            }

            foreach (var existing in UnitOfWork.Repository<RoutingDomain.RouteDefinition>().Query().Where(r => r.Active && r.Name == route.Name))
            {
                existing.Deactivate();
            }

            route.ValidateAndPublish(Permissions.Current.SubjectId, Clock.UtcNow,
                UnitOfWork.Repository<ModelDefinition>().Query().Select(m => m.Id).ToHashSet(),
                UnitOfWork.Repository<Supplier>().Query().Where(s => s.Status == EntityStatus.Enabled).Select(s => s.Id).ToHashSet(),
                UnitOfWork.Repository<Supplier>().Query().Where(s => s.Status == EntityStatus.Enabled).Select(s => s.Id).ToHashSet());
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("route.publish", "RouteDefinition", id, Serialize(new { request.ReleaseNotes }), category: "Configuration");
            return ToContract(route);
        }, Anex.Domain.Permissions.RouteManage);

    public Task<Result<RouteDefinition>> RollbackRouteAsync(string id, int targetVersion) =>
        ExecuteAsync(async () =>
        {
            var target = UnitOfWork.Repository<RoutingDomain.RouteDefinition>().Query(r => r.Nodes, r => r.Edges)
                .SingleOrDefault(r => r.Name == UnitOfWork.Repository<RoutingDomain.RouteDefinition>().Query()
                    .Where(x => x.Id == ParseId(id)).Select(x => x.Name).FirstOrDefault() && r.Version == targetVersion)
                ?? throw new ApplicationException(404, "version-not-found", "The rollback target does not exist.");
            foreach (var existing in UnitOfWork.Repository<RoutingDomain.RouteDefinition>().Query().Where(r => r.Active && r.Name == target.Name))
            {
                existing.Deactivate();
            }

            target.Activate();
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("route.rollback", "RouteDefinition", id, Serialize(new { targetVersion }), category: "Configuration");
            return ToContract(target);
        }, Anex.Domain.Permissions.RouteManage);

    public Task<Result<RouteSimulationResult>> SimulateRouteAsync(RouteSimulationRequest request) =>
        ExecuteAsync(async () =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.RouteRead);
            var route = await UnitOfWork.Repository<RoutingDomain.RouteDefinition>().FindAsync(ParseId(request.RouteDefinitionId))
                        ?? throw new KeyNotFoundException();
            var model = await UnitOfWork.Repository<ModelDefinition>().FindAsync(ParseId(request.ModelId)) ?? throw new KeyNotFoundException();
            var orgId = ParseId(request.OrgNodeId);
            Permissions.Current.RequireOrganization(orgId);
            var decision = await EvaluateAsync(route, model, orgId, request.RequestTags, Clock.UtcNow, 0, 0, request.SessionId ?? string.Empty);
            return new RouteSimulationResult(true, route.Id.ToString(), route.Version, decision.Path,
                [], decision.Selected.ModelId.ToString(), decision.Selected.SupplierId.ToString(), decision.Explanation,
                decision.Candidates.Select(c => new RouteCandidateUpstream(c.ModelId.ToString(), c.SupplierId.ToString(),
                    c.Weight, c.Priority, c.Healthy, c.UpstreamId == decision.Selected.UpstreamId)).ToArray());
        }, Anex.Domain.Permissions.RouteRead);

    public Task<Result<PagedResponse<PersonalRouteSummary>>> GetPersonalRoutesAsync(int page, int pageSize) =>
        ExecuteAsync(async () =>
        {
            await StopInvalidPersonalRoutesAsync();
            var routes = PersonalRoutesWithDetails().Where(r => r.EmployeeId == Permissions.Current.SubjectId)
                .OrderBy(r => r.ModelName).ThenBy(r => r.Id);
            return await PageAsync(routes, page, pageSize, ToPersonalSummary);
        });

    public Task<Result<PersonalRouteDetail>> GetPersonalRouteAsync(string id) =>
        ExecuteAsync(async () =>
        {
            var route = PersonalRoutesWithDetails().SingleOrDefault(r => r.Id == ParseId(id)) ?? throw new KeyNotFoundException();
            EnsurePersonalOwner(route);
            var modelNodeId = $"model:{route.Id}";
            var strategyNodeId = $"strategy:{route.Id}";
            var primaryNodeId = $"supplier:{route.PrimarySupplierId}";
            var backupNodeId = $"supplier:{route.FallbackSupplierId}";
            var nodes = new List<PersonalRouteNode>
            {
                new(modelNodeId, RouteNodeKind.ModelEntry, route.ModelName, route.ModelDefinitionId?.ToString() ?? route.ModelName),
                new(strategyNodeId, RouteNodeKind.Strategy, route.Strategy.ToString(), null, null, ToPersonalStrategy(route.Strategy)),
                new(primaryNodeId, RouteNodeKind.Supplier, route.PrimarySupplier?.Name ?? "Primary supplier",
                    null, route.PrimarySupplierId.ToString(), ToPersonalStrategy(route.Strategy))
            };
            var edges = new List<PersonalRouteEdge>
            {
                new($"{route.Id}:1", modelNodeId, strategyNodeId),
                new($"{route.Id}:2", strategyNodeId, primaryNodeId, 0)
            };
            if (route.FallbackSupplierId is { } backup)
            {
                nodes.Add(new PersonalRouteNode(backupNodeId, RouteNodeKind.Supplier, route.FallbackSupplier?.Name ?? "Backup supplier",
                    null, backup.ToString(), ToPersonalStrategy(route.Strategy)));
                edges.Add(new PersonalRouteEdge($"{route.Id}:3", strategyNodeId, backupNodeId, 1));
            }

            return new PersonalRouteDetail(ToPersonalSummary(route), route.PrimaryModelOfferId.ToString(),
                route.FallbackModelOfferId?.ToString(), nodes, edges);
        });

    public Task<Result<PersonalRouteSummary>> CreatePersonalRouteAsync(CreatePersonalRouteRequest request) =>
        ExecuteAsync(async () =>
        {
            var model = ResolvePersonalModel(request.ModelId);
            var enabled = DtoMapping.ToDomain(request.Status) == EntityStatus.Enabled;
            var (primaryOffer, backupOffer) = ValidatePersonalRoute(model, request.PrimarySupplierId,
                request.PrimaryModelId, request.BackupSupplierId, request.BackupModelId, enabled);
            var route = new PersonalRoute(Guid.NewGuid(), Permissions.Current.SubjectId, request.ModelName,
                ToDomainStrategy(request.Strategy), ParseId(request.PrimarySupplierId), primaryOffer,
                ParseNullableId(request.BackupSupplierId), backupOffer, model);
            route.SetEnabled(enabled, Clock.UtcNow);
            await UnitOfWork.Repository<PersonalRoute>().AddAsync(route);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("personal-route.create", "PersonalRoute", route.Id.ToString(), Serialize(new { request.ModelName, request.Strategy }), organizationId: Permissions.Current.OrganizationId);
            return ToPersonalSummary(route);
        });

    public Task<Result<PersonalRouteSummary>> UpdatePersonalRouteAsync(string id, UpdatePersonalRouteRequest request) =>
        ExecuteAsync(async () =>
        {
            var route = PersonalRoutesWithDetails().SingleOrDefault(r => r.Id == ParseId(id)) ?? throw new KeyNotFoundException();
            EnsurePersonalOwner(route);
            var enabled = DtoMapping.ToDomain(request.Status) == EntityStatus.Enabled;
            if (enabled && route.ModelDefinitionId.HasValue && !AvailablePersonalModels().Any(m => m.Id == route.ModelDefinitionId))
            {
                throw new ApplicationException(409, "model-unavailable", "The selected company model is no longer available.");
            }
            var (primaryOffer, backupOffer) = ValidatePersonalRoute(route.ModelDefinition, request.PrimarySupplierId,
                request.PrimaryModelId, request.BackupSupplierId, request.BackupModelId, enabled,
                route.ModelDefinitionId is null ? request.ModelName : null);
            route.Update(request.ModelName, ToDomainStrategy(request.Strategy), ParseId(request.PrimarySupplierId),
                primaryOffer, ParseNullableId(request.BackupSupplierId), backupOffer, Clock.UtcNow);
            route.SetEnabled(enabled, Clock.UtcNow);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("personal-route.update", "PersonalRoute", id, Serialize(new { request.ModelName, request.Status }), organizationId: Permissions.Current.OrganizationId);
            return ToPersonalSummary(route);
        });

    public Task<Result<DeleteResponse>> DeletePersonalRouteAsync(string id) =>
        ExecuteAsync(async () =>
        {
            var route = await UnitOfWork.Repository<PersonalRoute>().FindAsync(ParseId(id)) ?? throw new KeyNotFoundException();
            EnsurePersonalOwner(route);
            UnitOfWork.Repository<PersonalRoute>().Remove(route);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("personal-route.delete", "PersonalRoute", id, organizationId: Permissions.Current.OrganizationId);
            return new DeleteResponse(id, true);
        });

    public Task<Result<RoutingDomain.RouteDecision>> ResolveEnterpriseRouteAsync(string modelCode, Guid organizationId,
        IReadOnlyDictionary<string, string> tags, long inputTokens, long outputTokens, string traceId, string? sessionId,
        Guid? modelId = null) =>
        ExecuteAsync(async () =>
        {
            var modelQuery = UnitOfWork.Repository<ModelDefinition>().Query(m => m.Prices, m => m.Aliases)
                .Where(m => m.Code == modelCode && m.Status == EntityStatus.Enabled);
            if (modelId is { } requestedModelId)
            {
                modelQuery = modelQuery.Where(m => m.Id == requestedModelId);
            }
            var model = modelQuery.FirstOrDefault()
                ?? throw new ApplicationException(404, "model-not-found", "The requested model is unavailable.");
            var route = UnitOfWork.Repository<RoutingDomain.RouteDefinition>().Query(r => r.Nodes, r => r.Edges)
                .Where(r => r.Active && r.Nodes.Any(n => n.Kind == RoutingDomain.RouteNodeKind.ExposedModel &&
                    n.ConfigurationJson.Contains(model.Id.ToString()))).OrderByDescending(r => r.Version).FirstOrDefault()
                ?? throw new ApplicationException(404, "route-not-found", "No published route exists for this model.");
            return await EvaluateAsync(route, model, organizationId, tags, Clock.UtcNow, inputTokens, outputTokens, sessionId ?? string.Empty);
        });

    public async Task<RoutingDomain.RouteDecision> EvaluateAsync(RoutingDomain.RouteDefinition route, ModelDefinition model, Guid organizationId,
        IReadOnlyDictionary<string, string> tags, DateTimeOffset now, long inputTokens, long outputTokens, string sessionId)
    {
        var organizations = UnitOfWork.Repository<Organization>().Query().ToArray();
        var ancestors = Ancestors(organizationId, organizations);
        var price = model.PriceAt(now);
        var candidates = new Dictionary<Guid, RouteCandidate>();
        foreach (var node in route.Nodes.Where(n => n.Kind == RoutingDomain.RouteNodeKind.Supplier))
        {
            using var document = System.Text.Json.JsonDocument.Parse(node.ConfigurationJson);
            if (!document.RootElement.TryGetProperty("supplierId", out var supplierElement) ||
                !document.RootElement.TryGetProperty("modelId", out var modelElement))
            {
                continue;
            }

            var supplier = UnitOfWork.Repository<Supplier>().Query(s => s.Credentials).SingleOrDefault(s => s.Id == Guid.Parse(supplierElement.GetString()!));
            var upstreamModel = UnitOfWork.Repository<ModelDefinition>().Query(m => m.Prices).SingleOrDefault(m => m.Id == Guid.Parse(modelElement.GetString()!));
            if (supplier is null || upstreamModel is null)
            {
                continue;
            }

            var upstreamPrice = upstreamModel.PriceAt(now);
            var edge = route.Edges.FirstOrDefault(e => e.TargetNodeId == node.Id);
            candidates[node.Id] = new RouteCandidate(supplier.Id, supplier.Id, upstreamModel.Id, upstreamModel.UpstreamModelId,
                supplier.Name, upstreamModel.Protocol, edge?.Priority ?? 0,
                edge?.Weight ?? 1, supplier.AverageLatencyMs,
                upstreamPrice?.InputPerMillion, upstreamPrice?.OutputPerMillion,
                upstreamPrice?.Currency ?? price?.Currency ?? converter.DefaultCurrency,
                supplier.Status == EntityStatus.Enabled && supplier.Healthy,
                supplier.ZeroDataRetention || upstreamModel.Supplier?.ZeroDataRetention == true,
                upstreamPrice?.CachedInputPerMillion);
        }

        var evaluator = new RoutingDomain.RouteEvaluator();
        var input = new RouteEvaluationInput(model.Code, organizationId, ancestors, tags, inputTokens, outputTokens,
            TraceContext.TraceId, sessionId, converter.DefaultCurrency, (from, to) => converter.Rate(from, to, now));
        return evaluator.Evaluate(route, input, candidates);
    }

    private async Task StopInvalidPersonalRoutesAsync()
    {
        var user = UnitOfWork.Repository<User>().Query().SingleOrDefault(u => u.Id == Permissions.Current.SubjectId);
        if (user is null || user.Status != EntityStatus.Enabled)
        {
            return;
        }

        var routes = PersonalRoutesWithDetails()
            .Where(r => r.EmployeeId == user.Id && r.Status == EntityStatus.Enabled && r.StopReason == null).ToArray();
        var boundIds = routes.Where(r => r.ModelDefinitionId.HasValue).Select(r => r.ModelDefinitionId!.Value).ToArray();
        var legacyCodes = routes.Where(r => !r.ModelDefinitionId.HasValue).Select(r => r.ModelName).ToArray();
        var availableModels = routes.Length == 0 ? [] : AvailablePersonalModels()
            .Where(m => boundIds.Contains(m.Id) || legacyCodes.Contains(m.Code))
            .Select(m => new { m.Id, m.Code, m.Protocol }).ToArray();
        var stopped = false;
        foreach (var route in routes)
        {
            var modelInvalid = !availableModels.Any(m =>
                (route.ModelDefinitionId is { } id ? m.Id == id : m.Code == route.ModelName) &&
                m.Protocol == route.PrimarySupplier?.Protocol &&
                (route.FallbackSupplierId is null || m.Protocol == route.FallbackSupplier?.Protocol));
            var primaryInvalid = modelInvalid || route.PrimarySupplier is null || route.PrimarySupplier.Status != EntityStatus.Enabled ||
                                 !route.PrimarySupplier.PolicyConfirmed || route.PrimarySupplier.EmployeeId != user.Id || route.PrimaryModelOffer is null ||
                                 route.PrimaryModelOffer.Status != EntityStatus.Enabled || route.PrimaryModelOffer.SupplierId != route.PrimarySupplierId;
            var backupInvalid = route.FallbackSupplierId is not null &&
                                 (route.FallbackSupplier is null || route.FallbackSupplier.Status != EntityStatus.Enabled ||
                                  !route.FallbackSupplier.PolicyConfirmed || route.FallbackSupplier.EmployeeId != user.Id || route.FallbackModelOffer is null ||
                                  route.FallbackModelOffer.Status != EntityStatus.Enabled || route.FallbackModelOffer.SupplierId != route.FallbackSupplierId);
            if (primaryInvalid || backupInvalid)
            {
                route.Stop("referenced-model-or-supplier-unavailable", Clock.UtcNow);
                stopped = true;
            }
        }

        if (stopped)
        {
            await UnitOfWork.SaveChangesAsync();
        }
    }

    private IQueryable<PersonalRoute> PersonalRoutesWithDetails() =>
        UnitOfWork.Repository<PersonalRoute>().Query(r => r.ModelDefinition, r => r.PrimarySupplier, r => r.FallbackSupplier,
            r => r.PrimaryModelOffer, r => r.FallbackModelOffer);

    private IQueryable<ModelDefinition> AvailablePersonalModels() =>
        ModelAccess.ForSubject(UnitOfWork, Permissions.Current, Permissions.Current.OrganizationId)
            .Where(m => m.Status == EntityStatus.Enabled && (m.ConfigurationSource != "ModelsDev" || m.IsCustomOverride));

    private ModelDefinition? ResolvePersonalModel(string id)
    {
        // Legacy clients passed a model name rather than a catalog ID.
        if (!Guid.TryParse(id, out var modelId))
        {
            return null;
        }

        return AvailablePersonalModels().SingleOrDefault(m => m.Id == modelId) ??
            throw new ApplicationException(404, "model-not-found", "The requested model is unavailable.");
    }

    private Guid? ResolvePersonalModelOfferId(string? supplierId, string? modelId)
    {
        if (string.IsNullOrWhiteSpace(modelId))
        {
            return null;
        }

        if (supplierId is not null)
        {
            var supplier = ParseId(supplierId);
            var offer = UnitOfWork.Repository<PersonalModelOffer>().Query()
                .SingleOrDefault(m => m.SupplierId == supplier && m.ModelName == modelId);
            if (offer is not null)
            {
                return offer.Id;
            }
        }

        return Guid.TryParse(modelId, out var offerId) ? offerId : throw new ApplicationException(400, "invalid-model",
            "The selected personal model does not belong to the supplier.");
    }

    private (Guid Primary, Guid? Backup) ValidatePersonalRoute(ModelDefinition? model, string primarySupplierId,
        string primaryModelId, string? backupSupplierId, string? backupModelId, bool enabled, string? legacyCode = null)
    {
        var primary = ParseId(primarySupplierId);
        var backup = ParseNullableId(backupSupplierId);
        var suppliers = UnitOfWork.Repository<PersonalSupplier>().Query(s => s.Models)
            .Where(s => s.Id == primary || s.Id == backup).ToArray();
        foreach (var supplier in suppliers)
        {
            if (supplier.EmployeeId != Permissions.Current.SubjectId || supplier.Status != EntityStatus.Enabled || !supplier.PolicyConfirmed)
            {
                throw new ApplicationException(409, "supplier-unavailable", "Personal routes require an enabled, owned supplier with accepted policy.");
            }
        }

        if (enabled && legacyCode is not null && !AvailablePersonalModels().Any(m => m.Code == legacyCode &&
                suppliers.Any(s => s.Id == primary && s.Protocol == m.Protocol)))
        {
            throw new ApplicationException(409, "model-unavailable", "The legacy model code is no longer available.");
        }
        if (enabled && model is not null && suppliers.Where(s => s.Id == primary || s.Id == backup).Any(s => s.Protocol != model.Protocol))
        {
            throw new ApplicationException(409, "protocol-mismatch", "Personal suppliers must use the model's native protocol.");
        }

        var primaryOffer = ResolvePersonalModelOfferId(primarySupplierId, primaryModelId) ?? Guid.Empty;
        var offer = UnitOfWork.Repository<PersonalModelOffer>().Query().SingleOrDefault(m => m.Id == primaryOffer);
        if (offer is null || offer.SupplierId != primary || offer.Status != EntityStatus.Enabled)
        {
            throw new ApplicationException(400, "invalid-model", "The primary model does not belong to the selected supplier.");
        }

        var backupOffer = ResolvePersonalModelOfferId(backupSupplierId, backupModelId);
        if (backupOffer is { } fallback)
        {
            var fallbackOffer = UnitOfWork.Repository<PersonalModelOffer>().Query().SingleOrDefault(m => m.Id == fallback);
            if (fallbackOffer is null || fallbackOffer.SupplierId != backup || fallbackOffer.Status != EntityStatus.Enabled)
            {
                throw new ApplicationException(400, "invalid-backup-model", "The backup model does not belong to the selected supplier.");
            }
        }

        return (primaryOffer, backupOffer);
    }

    private RouteValidationResult Validate(RoutingDomain.RouteDefinition route)
    {
        var issues = RoutingDomain.RouteGraphValidator.Validate(route,
            UnitOfWork.Repository<ModelDefinition>().Query().Select(m => m.Id).ToHashSet(),
            UnitOfWork.Repository<Supplier>().Query().Select(s => s.Id).ToHashSet(),
            UnitOfWork.Repository<Supplier>().Query().Where(s => s.Healthy && s.Status == EntityStatus.Enabled).Select(s => s.Id).ToHashSet());
        return new RouteValidationResult(issues.Count == 0, issues.Select((message, index) =>
            new RouteValidationIssue("Error", $"route-{index}", message)).ToArray());
    }

    private RouteDefinition ToContract(RoutingDomain.RouteDefinition route)
    {
        var reliability = System.Text.Json.JsonSerializer.Deserialize<ReliabilityPolicy>(route.ReliabilityJson) ?? DefaultReliability();
        if (reliability.DegradationOrder is null || reliability.DegradationOrder.Count == 0)
        {
            reliability = reliability with { DegradationOrder = ["explicit error"] };
        }
        return new RouteDefinition(route.Id.ToString(), route.Name, route.Version,
            route.Status == ConfigStatus.Published ? RouteDefinitionStatus.Published : RouteDefinitionStatus.Draft,
            route.Nodes.Select(n => new RouteNode(n.Id.ToString(), n.Kind switch
            {
                RoutingDomain.RouteNodeKind.ExposedModel => RouteNodeKind.ModelEntry,
                RoutingDomain.RouteNodeKind.Strategy => RouteNodeKind.Strategy,
                _ => RouteNodeKind.Supplier
            }, n.Name, ReadConfiguration(n.ConfigurationJson, "modelId"), ReadConfiguration(n.ConfigurationJson, "supplierId"),
                n.Kind == RoutingDomain.RouteNodeKind.Strategy ? Enum.TryParse<RouteStrategy>(ReadConfiguration(n.ConfigurationJson, "strategy"), out var strategy) ? strategy : null : null,
                null, new RouteNodePosition((decimal)n.X, (decimal)n.Y), null)).ToArray(),
            route.Edges.Select(e => new RouteEdge(e.Id.ToString(), e.SourceNodeId.ToString(), e.TargetNodeId.ToString(),
                e.Weight, e.Priority, e.FailoverOrder, [])).ToArray(), reliability, route.PublishedAt, route.PublishedBy);
    }

    private static PersonalRouteSummary ToPersonalSummary(PersonalRoute route) =>
        new(route.Id.ToString(), route.EmployeeId.ToString(), route.ModelDefinitionId?.ToString() ?? route.ModelName, route.ModelName,
            ToPersonalStrategy(route.Strategy), route.PrimarySupplierId.ToString(), route.PrimarySupplier?.Name ?? "Supplier",
            route.FallbackSupplierId?.ToString(), route.FallbackSupplier?.Name, DtoMapping.ToContract(route.Status), route.StopReason,
            route.ModelDefinition?.Code ?? route.ModelName, route.PrimaryModelOffer?.ModelName, route.FallbackModelOffer?.ModelName);

    private void EnsurePersonalOwner(PersonalRoute route)
    {
        if (route.EmployeeId != Permissions.Current.SubjectId && !Permissions.Current.IsPlatformAdmin)
        {
            throw new UnauthorizedAccessException("Personal routes are visible only to their owner.");
        }
    }

    private static string? TranslateConditions(IReadOnlyCollection<RouteCondition>? conditions)
    {
        if (conditions is null || conditions.Count == 0)
        {
            return null;
        }

        var orgs = conditions.Where(c => c.Kind == RouteConditionKind.Organization).Select(c => c.Value).ToArray();
        var tags = conditions.Where(c => c.Kind == RouteConditionKind.RequestTag).ToDictionary(c => c.Field, c => c.Value);
        return Serialize(new { orgNodeIds = orgs, requestTags = tags });
    }

    private static string? ReadConfiguration(string json, string key)
    {
        try
        {
            using var document = System.Text.Json.JsonDocument.Parse(json);
            return document.RootElement.TryGetProperty(key, out var value) && value.ValueKind == System.Text.Json.JsonValueKind.String
                ? value.GetString() : null;
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }

    private static HashSet<Guid> Ancestors(Guid organizationId, Organization[] organizations)
    {
        var result = new HashSet<Guid>();
        var current = organizationId;
        while (current != Guid.Empty && result.Add(current))
        {
            current = organizations.FirstOrDefault(o => o.Id == current)?.ParentId ?? Guid.Empty;
        }

        return result;
    }

    private static Guid? ParseNullableId(string? value) => string.IsNullOrWhiteSpace(value) ? null : ParseId(value);

    private static PersonalRouteStrategy ToPersonalStrategy(Anex.Domain.RouteStrategy strategy) => strategy switch
    {
        Anex.Domain.RouteStrategy.LowestCost => PersonalRouteStrategy.LowestCost,
        Anex.Domain.RouteStrategy.LowestLatency => PersonalRouteStrategy.LowestLatency,
        _ => PersonalRouteStrategy.Priority
    };

    private static Anex.Domain.RouteStrategy ToDomainStrategy(PersonalRouteStrategy strategy) => strategy switch
    {
        PersonalRouteStrategy.LowestCost => Anex.Domain.RouteStrategy.LowestCost,
        PersonalRouteStrategy.LowestLatency => Anex.Domain.RouteStrategy.LowestLatency,
        _ => Anex.Domain.RouteStrategy.Priority
    };

    private static ReliabilityPolicy DefaultReliability() => new(2, 5000, 30000, 30000, 120000, 0.5m, 10, 60, true, 10, 20,
        ["backup", "cache", "error"]);
}

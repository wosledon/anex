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
// Modified to allow an explicit model identity during enterprise route resolution (2026-12-29).

using Anex.Contracts.Common;
using Anex.Contracts.Routing;
using Anex.Core.Primitives;
using ApplicationException = Anex.Application.Common.ApplicationException;
using EntityStatus = Anex.Domain.EntityStatus;
using ModelCapabilities = Anex.Domain.Catalog.ModelCapabilities;
using ModelProtocol = Anex.Domain.ModelProtocol;

namespace Anex.Application.Routing;

public interface IRoutingService
{
    Task<Result<PagedResponse<RouteDefinition>>> GetRoutesAsync(int page, int pageSize);
    Task<Result<RouteDefinition>> GetRouteAsync(string id);
    Task<Result<RouteDefinition>> SaveRouteAsync(SaveRouteDefinitionRequest request);
    Task<Result<RouteValidationResult>> ValidateRouteAsync(Guid draftId);
    Task<Result<RouteDefinition>> PublishRouteAsync(string id, PublishRouteRequest request);
    Task<Result<RouteDefinition>> RollbackRouteAsync(string id, int targetVersion);
    Task<Result<RouteSimulationResult>> SimulateRouteAsync(RouteSimulationRequest request);
    Task<Result<PagedResponse<PersonalRouteSummary>>> GetPersonalRoutesAsync(int page, int pageSize);
    Task<Result<PersonalRouteDetail>> GetPersonalRouteAsync(string id);
    Task<Result<PersonalRouteSummary>> CreatePersonalRouteAsync(CreatePersonalRouteRequest request);
    Task<Result<PersonalRouteSummary>> UpdatePersonalRouteAsync(string id, UpdatePersonalRouteRequest request);
    Task<Result<DeleteResponse>> DeletePersonalRouteAsync(string id);
    Task<Result<Anex.Domain.Routing.RouteDecision>> ResolveEnterpriseRouteAsync(string modelCode, Guid organizationId,
        IReadOnlyDictionary<string, string> tags, long inputTokens, long outputTokens, string traceId, string? sessionId,
        Guid? modelId = null);
}

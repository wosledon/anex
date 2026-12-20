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

using Anex.Application.Routing;
using Anex.Contracts.Routing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ApplicationException = Anex.Application.Common.ApplicationException;

namespace Anex.Gateway.Controllers;

[Route("api/v1")]
[Authorize]
public sealed class AdminRoutingController(IRoutingService routing) : ApiControllerBase
{
    [HttpGet("admin/routing")]
    public Task<ActionResult> RoutesAsync([FromQuery] int page = 1, [FromQuery] int pageSize = 50) => Handle(routing.GetRoutesAsync(page, pageSize));

    [HttpGet("admin/routing/{id}")]
    public Task<ActionResult> RouteAsync(string id) => Handle(routing.GetRouteAsync(id));

    [HttpPost("admin/routing")]
    public Task<ActionResult> SaveAsync(SaveRouteDefinitionRequest request) => Handle(routing.SaveRouteAsync(request), 201);

    [HttpPost("admin/routing/{id}/validate")]
    public Task<ActionResult> ValidateAsync(string id) => Handle(routing.ValidateRouteAsync(Guid.Parse(id)));

    [HttpPost("admin/routing/{id}/publish")]
    public Task<ActionResult> PublishAsync(string id, PublishRouteRequest request) => Handle(routing.PublishRouteAsync(id, request));

    [HttpPost("admin/routing/{id}/rollback")]
    public Task<ActionResult> RollbackAsync(string id, RollbackRouteRequest request) => Handle(routing.RollbackRouteAsync(id, request.TargetVersion));

    [HttpPost("admin/routing/simulate")]
    public Task<ActionResult> SimulateAsync(RouteSimulationRequest request) => Handle(routing.SimulateRouteAsync(request));
}

public sealed record RollbackRouteRequest([property: System.Text.Json.Serialization.JsonPropertyName("targetVersion")] int TargetVersion);

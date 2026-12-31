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
// Modified to publish personal routing and supplier response schemas (2026-12-31).
// Modified to describe supplier writes and health probe results in OpenAPI (2026-12-31).
// Modified to scope sign-out-others to the current employee session (2026-12-31).
// Modified to search the current user's paged call history (2026-12-31).
// Modified to publish personal activity and filtered CSV endpoints (2026-12-31).
// Modified to separate personal approval history from organization audit access (2026-12-31).

using Anex.Application.Catalog;
using Anex.Application.Cost;
using Anex.Application.Iam;
using Anex.Application.Routing;
using Anex.Application.Telemetry;
using Anex.Contracts.Auth;
using Anex.Contracts.Catalog;
using Anex.Contracts.Common;
using Anex.Contracts.Connector;
using Anex.Contracts.Employee;
using Anex.Contracts.Routing;
using Anex.Contracts.Telemetry;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ApplicationException = Anex.Application.Common.ApplicationException;

namespace Anex.Gateway.Controllers;

[Route("api/v1")]
[Authorize]
public sealed class EmployeeController(IAuthenticationService authentication, ICatalogService catalog,
    IRoutingService routing, ITelemetryService telemetry, ICostService costs)
    : ApiControllerBase
{
    [HttpGet("me")]
    [ProducesResponseType(typeof(EmployeeOverviewResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult> OverviewAsync()
    {
        var user = await authentication.GetUserInfoAsync();
        if (user.IsFailure) return Handle(user);
        var workspace = await telemetry.GetWorkspaceAsync();
        if (workspace.IsFailure) return Handle(workspace);
        var models = await catalog.GetEmployeeModelsAsync(null, null);
        if (models.IsFailure) return Handle(models);
        var routes = await routing.GetPersonalRoutesAsync(1, 100);
        if (routes.IsFailure) return Handle(routes);
        var calls = await telemetry.GetMyCallsAsync(new CallQuery(PageSize: 5));
        if (calls.IsFailure) return Handle(calls);
        var quotas = await costs.GetMyQuotaUsageAsync();
        if (quotas.IsFailure) return Handle(quotas);
        return Ok(new EmployeeOverviewResponse(user.Value, models.Value.Items.Count, models.Value.Items,
            routes.Value.Items.Count, quotas.Value.Items,
            calls.Value.Items.Select(call => new EmployeeCallSummary(call.Id.ToString(), call.TraceId, call.OccurredAt,
                call.LogicalModel, null, "model", call.Status, call.DurationMilliseconds, call.Usage, call.Cost, call.Error?.Code)).ToArray(),
            Workspace: workspace.Value));
    }

    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [HttpGet("me/workspace")]
    public Task<ActionResult> WorkspaceAsync() => Handle(telemetry.GetWorkspaceAsync());

    [HttpPost("/v1/context/heartbeat")]
    public Task<ActionResult> HeartbeatAsync(ContextHeartbeatPayload payload) => Handle(telemetry.HeartbeatAsync(payload));

    [HttpPost("/v1/context/changed")]
    public Task<ActionResult> ContextChangedAsync(ContextChangedPayload payload) => Handle(telemetry.ContextChangedAsync(payload));

    [HttpPost("/v1/events/batch")]
    public Task<ActionResult> EventsAsync(EventBatchUploadRequest request) => Handle(telemetry.UploadEventsAsync(request));

    [HttpGet("/v1/events")]
    public Task<ActionResult> ResourceUsageAsync([FromQuery] string? resourceId, [FromQuery] int page = 1, [FromQuery] int pageSize = 50) =>
        Handle(telemetry.GetResourceUsageAsync(resourceId, page, pageSize));

    [HttpGet("/v1/resources/usage")]
    public Task<ActionResult> ResourceUsageV1Async([FromQuery] string? resourceId, [FromQuery] int page = 1, [FromQuery] int pageSize = 50) =>
        Handle(telemetry.GetResourceUsageAsync(resourceId, page, pageSize));

    [HttpGet("me/models")]
    [ProducesResponseType(typeof(PagedResponse<EmployeeModelSummary>), StatusCodes.Status200OK)]
    public Task<ActionResult> ModelsAsync([FromQuery] string? search, [FromQuery] string? capability) =>
        Handle(catalog.GetEmployeeModelsAsync(search, capability));

    [HttpGet("me/routes")]
    [ProducesResponseType(typeof(PagedResponse<PersonalRouteSummary>), StatusCodes.Status200OK)]
    public Task<ActionResult> RoutesAsync([FromQuery] int page = 1, [FromQuery] int pageSize = 50) => Handle(routing.GetPersonalRoutesAsync(page, pageSize));

    [HttpGet("me/routes/{id}")]
    [ProducesResponseType(typeof(PersonalRouteDetail), StatusCodes.Status200OK)]
    public Task<ActionResult> RouteAsync(string id) => Handle(routing.GetPersonalRouteAsync(id));

    [HttpPost("me/routes")]
    [ProducesResponseType(typeof(PersonalRouteSummary), StatusCodes.Status201Created)]
    public Task<ActionResult> CreateRouteAsync(CreatePersonalRouteRequest request) => Handle(routing.CreatePersonalRouteAsync(request), 201);

    [HttpPut("me/routes/{id}")]
    [ProducesResponseType(typeof(PersonalRouteSummary), StatusCodes.Status200OK)]
    public Task<ActionResult> UpdateRouteAsync(string id, UpdatePersonalRouteRequest request) => Handle(routing.UpdatePersonalRouteAsync(id, request));

    [HttpDelete("me/routes/{id}")]
    public Task<ActionResult> DeleteRouteAsync(string id) => Handle(routing.DeletePersonalRouteAsync(id));

    [HttpGet("me/suppliers")]
    [ProducesResponseType(typeof(PagedResponse<PersonalSupplierSummary>), StatusCodes.Status200OK)]
    public Task<ActionResult> SuppliersAsync([FromQuery] int page = 1, [FromQuery] int pageSize = 50) => Handle(catalog.GetPersonalSuppliersAsync(page, pageSize));

    [HttpGet("me/suppliers/{id}")]
    [ProducesResponseType(typeof(PersonalSupplierDetail), StatusCodes.Status200OK)]
    public Task<ActionResult> SupplierAsync(string id) => Handle(catalog.GetPersonalSupplierAsync(id));

    [HttpPost("me/suppliers")]
    [ProducesResponseType(typeof(PersonalSupplierSummary), StatusCodes.Status201Created)]
    public Task<ActionResult> CreateSupplierAsync(CreatePersonalSupplierRequest request) => Handle(catalog.CreatePersonalSupplierAsync(request), 201);

    [HttpPut("me/suppliers/{id}")]
    [ProducesResponseType(typeof(PersonalSupplierSummary), StatusCodes.Status200OK)]
    public Task<ActionResult> UpdateSupplierAsync(string id, UpdatePersonalSupplierRequest request) => Handle(catalog.UpdatePersonalSupplierAsync(id, request));

    [HttpDelete("me/suppliers/{id}")]
    public Task<ActionResult> DeleteSupplierAsync(string id) => Handle(catalog.DeletePersonalSupplierAsync(id));

    [HttpPost("me/suppliers/{id}/test")]
    [ProducesResponseType(typeof(SupplierHealthResponse), StatusCodes.Status200OK)]
    public Task<ActionResult> TestSupplierAsync(string id) => Handle(catalog.TestPersonalSupplierAsync(id));

    [HttpGet("me/usage")]
    [ProducesResponseType(typeof(PagedResponse<CallDetail>), StatusCodes.Status200OK)]
    public Task<ActionResult> UsageAsync([FromQuery] CallQuery filter, [FromQuery(Name = "eventType")] string? eventType = null) =>
        Handle(telemetry.GetMyCallsAsync(filter, eventType));

    [ProducesResponseType(typeof(string), StatusCodes.Status200OK, "text/csv")]
    [HttpGet("me/usage/export")]
    public Task<ActionResult> ExportUsageAsync([FromQuery] CallQuery filter) =>
        FileCsv(telemetry.ExportMyCallsAsync(filter), "anex-usage.csv");

    [HttpGet("me/activity")]
    [ProducesResponseType(typeof(PersonalActivityPage), StatusCodes.Status200OK)]
    public Task<ActionResult> ActivityAsync([FromQuery] CallQuery filter, [FromQuery(Name = "eventType")] string? eventType = null) =>
        Handle(telemetry.GetMyActivityAsync(filter, eventType));

    [HttpGet("me/activity/export")]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK, "text/csv")]
    public Task<ActionResult> ExportActivityAsync([FromQuery] CallQuery filter, [FromQuery(Name = "eventType")] string? eventType = null) =>
        FileCsv(telemetry.ExportMyActivityAsync(filter, eventType), "anex-activity.csv");

    [HttpGet("me/quotas")]
    public Task<ActionResult> QuotasAsync() => Handle(costs.GetMyQuotaUsageAsync());

    [HttpGet("me/budgets")]
    public Task<ActionResult> BudgetsAsync() => Handle(costs.GetMyBudgetsAsync());

    [HttpGet("me/devices")]
    [ProducesResponseType(typeof(PagedResponse<DeviceSessionResponse>), StatusCodes.Status200OK)]
    public Task<ActionResult> DevicesAsync([FromQuery] int page = 1, [FromQuery] int pageSize = 50) => Handle(authentication.GetMyDevicesAsync(page, pageSize));

    [HttpPost("me/devices/revoke")]
    [ProducesResponseType(typeof(RevokeResponse), StatusCodes.Status200OK)]
    public Task<ActionResult> RevokeDeviceAsync(RevokeDeviceRequest request) => Handle(authentication.RevokeDeviceAsync(request));

    [HttpPost("me/devices/revoke-others")]
    [ProducesResponseType(typeof(LogoutResponse), StatusCodes.Status200OK)]
    public Task<ActionResult> RevokeOthersAsync() => Handle(authentication.RevokeOtherSessionsAsync());

    [HttpGet("me/approval-events")]
    [ProducesResponseType(typeof(PagedResponse<ApprovalEventSummary>), StatusCodes.Status200OK)]
    public Task<ActionResult> ApprovalsAsync([FromQuery] string? status, [FromQuery] string? traceId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50) => Handle(telemetry.GetMyApprovalEventsAsync(status, traceId, page, pageSize));

    [HttpGet("/v1/approval-events")]
    [ProducesResponseType(typeof(PagedResponse<ApprovalEventSummary>), StatusCodes.Status200OK)]
    public Task<ActionResult> ApprovalsV1Async([FromQuery] string? status, [FromQuery] string? traceId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50) => Handle(telemetry.GetApprovalEventsAsync(status, traceId, page, pageSize));

    [HttpGet("me/help")]
    [ProducesResponseType(typeof(EmployeeHelpResponse), StatusCodes.Status200OK)]
    public IActionResult Help() => Ok(new EmployeeHelpResponse(
    [
        new EmployeeHelpClient("desktop", "Anex Desktop", ["Install and open Anex Desktop", "Sign in with company SSO and MFA", "Configure Copilot CLI, ZCode, or IDE", "Start the loopback connector or run doctor"]),
        new EmployeeHelpClient("copilot", "Code CLI", ["Install Anex CLI", "Run anex login", "Run anex connect copilot", "Complete company MFA"]),
        new EmployeeHelpClient("desktop-agent", "Desktop Agent", ["Open the agent", "Choose company login", "Complete MFA and return to the agent"]),
        new EmployeeHelpClient("ide", "IDE plugin", ["Install the plugin", "Open the login panel", "Complete company authentication"]),
        new EmployeeHelpClient("zcode", "ZCode", ["Run anex login", "Run anex connect zcode", "Use http://127.0.0.1:8787/v1 with the random per-session connector credential in the X-Anex-Connector-Key header"])
    ],
    [
        new EmployeeHelpFaq("Do I need an API key?", "No. Anex uses short-lived company-issued tokens. Only personal upstream suppliers require a supplier credential."),
        new EmployeeHelpFaq("How are tokens renewed?", "Access tokens last 15 minutes and refresh tokens rotate every 8 hours by default."),
        new EmployeeHelpFaq("What if my device is lost?", "Revoke the device from Login Devices; all related credentials become invalid immediately.")
    ],
    new EmployeeCredentialPolicy(false, 15, 8, true, true)));

    [HttpGet("cli/connector/status")]
    [ProducesResponseType(typeof(ConnectorStatusResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult> ConnectorStatusAsync()
    {
        var user = await authentication.GetUserInfoAsync();
        if (user.IsFailure)
        {
            return Handle(user);
        }

        return Ok(new ConnectorStatusResponse(ConnectorState.Stopped, "127.0.0.1", 8787, ConnectorTarget.Copilot,
            null, null, user.Value.EmployeeId, user.Value.OrgNodeId, user.Value.DeviceId, null, null));
    }
}

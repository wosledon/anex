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

using Anex.Application.Catalog;
using Anex.Application.Iam;
using Anex.Application.Resources;
using Anex.Application.Security;
using Anex.Application.Telemetry;
using Anex.Contracts.Admin;
using Anex.Contracts.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ApplicationException = Anex.Application.Common.ApplicationException;

namespace Anex.Gateway.Controllers;

[Route("api/v1")]
[Authorize]
public sealed class AdminTelemetryController(ITelemetryService telemetry, ICatalogService catalog,
    IResourceService resources, IAlertService alerts, IAuthenticationService authentication) : ApiControllerBase
{
    [HttpGet("admin/overview")]
    [ProducesResponseType(typeof(AdminOverviewResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult> OverviewAsync([FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to)
    {
        var analytics = await telemetry.GetAnalyticsAsync(from, to, null);
        if (analytics.IsFailure) return Handle(analytics);
        var models = await telemetry.GetModelUsageAsync(from, to, 1, 10);
        if (models.IsFailure) return Handle(models);
        var suppliers = await catalog.GetSuppliersAsync(1, 100);
        if (suppliers.IsFailure) return Handle(suppliers);
        var insights = await resources.GetInsightsAsync();
        if (insights.IsFailure) return Handle(insights);
        var alertEvents = await alerts.GetEventsAsync(null, null, 1, 10);
        if (alertEvents.IsFailure) return Handle(alertEvents);
        return Ok(new AdminOverviewResponse(analytics.Value, models.Value.Items, suppliers.Value.Items,
            insights.Value, alertEvents.Value.Items.Select(ToAlertEvent).ToArray(), DateTimeOffset.UtcNow));
    }

    [HttpGet("admin/calls")]
    public Task<ActionResult> CallsAsync([FromQuery] string? organizationId, [FromQuery] string? model,
        [FromQuery] string? supplierId, [FromQuery] string? status, [FromQuery] string? traceId,
        [FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to, [FromQuery] int page = 1, [FromQuery] int pageSize = 50) =>
        Handle(telemetry.GetCallsAsync(organizationId, model, supplierId, status, traceId, from, to, page, pageSize));

    [HttpGet("admin/calls/analytics")]
    public Task<ActionResult> AnalyticsAsync([FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to,
        [FromQuery] string? organizationId) => Handle(telemetry.GetAnalyticsAsync(from, to, organizationId));

    [HttpGet("admin/calls/failures")]
    public Task<ActionResult> FailuresAsync([FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50) => Handle(telemetry.GetFailuresAsync(from, to, page, pageSize));

    [HttpGet("admin/calls/slow")]
    public Task<ActionResult> SlowAsync([FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50) => Handle(telemetry.GetSlowCallsAsync(from, to, page, pageSize));

    [HttpGet("admin/calls/models")]
    public Task<ActionResult> ModelUsageAsync([FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50) => Handle(telemetry.GetModelUsageAsync(from, to, page, pageSize));

    [ProducesResponseType(typeof(string), StatusCodes.Status200OK, "text/csv")]
    [HttpGet("admin/calls/export")]
    public Task<ActionResult> ExportAsync([FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to) =>
        FileCsv(telemetry.ExportCallsAsync(from, to), "anex-calls.csv");

    [HttpGet("admin/calls/{traceId}")]
    public Task<ActionResult> CallAsync(string traceId) => Handle(telemetry.GetCallAsync(traceId));

    [HttpGet("admin/developer-portal")]
    [ProducesResponseType(typeof(DeveloperPortalResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult> DeveloperPortalAsync()
    {
        var models = await catalog.GetEmployeeModelsAsync(null, null);
        if (models.IsFailure) return Handle(models);
        var workloads = await authentication.GetWorkloadsAsync(1, 100);
        if (workloads.IsFailure) return Handle(workloads);
        var calls = await telemetry.GetCallsAsync(null, null, null, null, null, null, null, 1, 20);
        if (calls.IsFailure) return Handle(calls);
        var commands = new[] { "anex login", "anex token --print", "anex connect copilot", "anex connect zcode", "anex status", "anex doctor" };
        var protocols = new[] { "OpenAI Chat Completions", "OpenAI Responses", "Anthropic Messages", "Embeddings", "Rerank" };
        return Ok(new DeveloperPortalResponse("/openapi/v1.json", models.Value.Items, workloads.Value.Items,
            calls.Value.Items, commands, protocols,
            "Native protocols are preserved; OpenAI and Anthropic are never converted."));
    }

    private static AlertEvent ToAlertEvent(AlertEventView alert) => new(alert.Id, alert.RuleId, "Alert rule",
        Enum.Parse<AlertCategory>(alert.Category.ToString()), Enum.Parse<AlertSeverity>(alert.Severity.ToString()),
        Enum.Parse<AlertStatus>(alert.Status.ToString()), "alert", alert.Id, alert.OrganizationId,
        alert.SecurityEventId, alert.TriggeredAt, null, null, alert.AssignedTo, alert.Title, null, 0);
}

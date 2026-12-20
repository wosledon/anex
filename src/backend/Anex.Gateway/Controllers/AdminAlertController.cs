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

using Anex.Application.Security;
using Anex.Contracts.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ApplicationException = Anex.Application.Common.ApplicationException;

namespace Anex.Gateway.Controllers;

[Route("api/v1")]
[Authorize]
public sealed class AdminAlertController(IAlertService alerts) : ApiControllerBase
{
    [HttpGet("admin/alerts/rules")]
    public Task<ActionResult> RulesAsync([FromQuery] int page = 1, [FromQuery] int pageSize = 50) =>
        MappedPage(alerts.GetRulesAsync(page, pageSize), AdminContractMapper.ToAlertRule);

    [HttpPost("admin/alerts/rules")]
    public Task<ActionResult> CreateRuleAsync(CreateAlertRuleRequest request) => Mapped(
        alerts.CreateRuleAsync(new SaveAlertRuleRequest(request.Name, (Anex.Domain.AlertCategory)request.Category,
            request.Metric, request.Threshold, request.DurationSeconds, (Anex.Domain.AlertSeverity)request.Severity,
            request.ImpactScope.FirstOrDefault(), request.NotificationChannels.Select(c => c.ToString()).ToArray(),
            request.RecipientEmployeeIds, 300, 15)), AdminContractMapper.ToAlertRule);

    [HttpGet("admin/alerts")]
    public Task<ActionResult> EventsAsync([FromQuery] string? category, [FromQuery] string? status,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50) =>
        MappedPage(alerts.GetEventsAsync(category, status, page, pageSize), AdminContractMapper.ToAlertEvent);

    [ProducesResponseType(typeof(string), StatusCodes.Status200OK, "text/csv")]
    [HttpGet("admin/alerts/export")]
    public Task<ActionResult> ExportAsync() => FileCsv(alerts.ExportEventsAsync(), "anex-alerts.csv");

    [HttpGet("admin/alerts/{id}")]
    public Task<ActionResult> EventAsync(string id) => Mapped(alerts.GetEventAsync(id), AdminContractMapper.ToAlertEvent);

    [HttpPost("admin/alerts/{id}/acknowledge")]
    public Task<ActionResult> AcknowledgeAsync(string id) => Mapped(alerts.AcknowledgeAsync(id), AdminContractMapper.ToAlertEvent);

    [HttpPost("admin/alerts/{id}/assign")]
    public Task<ActionResult> AssignAsync(string id, AssignAlertRequest request) =>
        Mapped(alerts.AssignAsync(id, request.AssigneeEmployeeId), AdminContractMapper.ToAlertEvent);

    [HttpPost("admin/alerts/{id}/resolve")]
    public Task<ActionResult> ResolveAsync(string id, ResolveAlertRequest request) =>
        Mapped(alerts.ResolveAsync(id, request.Resolution), AdminContractMapper.ToAlertEvent);

    [HttpPost("admin/alerts/{id}/close")]
    public Task<ActionResult> CloseAsync(string id) => Mapped(alerts.CloseAsync(id), AdminContractMapper.ToAlertEvent);

    [HttpPost("admin/alerts/{id}/suppress")]
    public Task<ActionResult> SuppressAsync(string id, SuppressAlertRequest request) =>
        Mapped(alerts.SuppressAsync(id, request.Minutes), AdminContractMapper.ToAlertEvent);

    [HttpPost("admin/alerts/escalate")]
    public Task<ActionResult> EscalateAsync() => Handle(alerts.EscalateDueAsync());

    [HttpPost("admin/alerts/evaluate")]
    public Task<ActionResult> EvaluateAsync(EvaluateAlertRequest request) => Handle(alerts.EvaluateAsync(request.Metric, request.Value, request.OrganizationId));
}

public sealed record SuppressAlertRequest([property: System.Text.Json.Serialization.JsonPropertyName("minutes")] int Minutes);
public sealed record EvaluateAlertRequest(
    [property: System.Text.Json.Serialization.JsonPropertyName("metric")] string Metric,
    [property: System.Text.Json.Serialization.JsonPropertyName("value")] decimal Value,
    [property: System.Text.Json.Serialization.JsonPropertyName("organizationId")] string? OrganizationId);

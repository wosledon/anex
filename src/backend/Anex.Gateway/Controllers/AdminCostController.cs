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

using Anex.Application.Cost;
using Anex.Contracts.Cost;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ApplicationException = Anex.Application.Common.ApplicationException;

namespace Anex.Gateway.Controllers;

[Route("api/v1")]
[Authorize]
public sealed class AdminCostController(ICostService costs) : ApiControllerBase
{
    [HttpGet("admin/costs/summary")]
    public Task<ActionResult> SummaryAsync([FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to,
        [FromQuery] string? organizationId) => Handle(costs.GetCostSummaryAsync(from, to, organizationId));

    [HttpGet("admin/costs/trend")]
    public Task<ActionResult> TrendAsync([FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to,
        [FromQuery] string granularity = "day", [FromQuery] int page = 1, [FromQuery] int pageSize = 50) =>
        Handle(costs.GetCostTrendAsync(from, to, granularity, page, pageSize));

    [HttpGet("admin/costs/models")]
    public Task<ActionResult> ModelCostsAsync([FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50) => Handle(costs.GetModelCostsAsync(from, to, page, pageSize));

    [HttpGet("admin/costs/allocations")]
    public Task<ActionResult> AllocationsAsync([FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50) => Handle(costs.GetAllocationsAsync(from, to, page, pageSize));

    [ProducesResponseType(typeof(string), StatusCodes.Status200OK, "text/csv")]
    [HttpGet("admin/costs/export")]
    public Task<ActionResult> ExportAsync([FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to) =>
        FileCsv(costs.ExportCostsAsync(from, to), "anex-costs.csv");

    [HttpGet("admin/costs/estimate")]
    public Task<ActionResult> EstimateAsync([FromQuery] string modelId, [FromQuery] long inputTokens = 0,
        [FromQuery] long outputTokens = 0, [FromQuery] long cachedInputTokens = 0) =>
        Handle(costs.EstimateAsync(modelId, inputTokens, outputTokens, cachedInputTokens));

    [HttpGet("admin/costs/budgets")]
    public Task<ActionResult> BudgetsAsync([FromQuery] int page = 1, [FromQuery] int pageSize = 50) => Handle(costs.GetBudgetsAsync(page, pageSize));

    [HttpPost("admin/costs/budgets")]
    public Task<ActionResult> CreateBudgetAsync(CreateBudgetRequest request) => Handle(costs.CreateBudgetAsync(request), 201);

    [HttpPut("admin/costs/budgets/{id}")]
    public Task<ActionResult> UpdateBudgetAsync(string id, UpdateBudgetRequest request) => Handle(costs.UpdateBudgetAsync(id, request));

    [HttpGet("admin/quotas")]
    public Task<ActionResult> QuotasAsync([FromQuery] int page = 1, [FromQuery] int pageSize = 50) => Handle(costs.GetQuotasAsync(page, pageSize));

    [HttpPost("admin/quotas")]
    public Task<ActionResult> CreateQuotaAsync(CreateQuotaRequest request) => Handle(costs.CreateQuotaAsync(request), 201);

    [HttpPut("admin/quotas/{id}")]
    public Task<ActionResult> UpdateQuotaAsync(string id, UpdateQuotaRequest request) => Handle(costs.UpdateQuotaAsync(id, request));

    [HttpGet("admin/quotas/usage")]
    public Task<ActionResult> QuotaUsageAsync([FromQuery] int page = 1, [FromQuery] int pageSize = 50) => Handle(costs.GetQuotaUsageAsync(page, pageSize));

    [HttpGet("admin/quotas/rate-limits")]
    public Task<ActionResult> RateLimitsAsync([FromQuery] int page = 1, [FromQuery] int pageSize = 50) => Handle(costs.GetRateLimitsAsync(page, pageSize));

    [HttpPost("admin/quotas/rate-limits")]
    public Task<ActionResult> CreateRateLimitAsync(CreateRateLimitRuleRequest request) => Handle(costs.CreateRateLimitAsync(request), 201);

    [HttpPost("admin/costs/currency-rates")]
    public Task<ActionResult> CreateCurrencyRateAsync(CurrencyRate request) => Handle(costs.CreateCurrencyRateAsync(request), 201);
}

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

using Anex.Application.Resources;
using Anex.Contracts.Resources;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ApplicationException = Anex.Application.Common.ApplicationException;

namespace Anex.Gateway.Controllers;

[Route("api/v1")]
[Authorize]
public sealed class AdminResourceController(IResourceService resources) : ApiControllerBase
{
    [HttpGet("admin/resources")]
    public Task<ActionResult> ResourcesAsync([FromQuery] string? type, [FromQuery] string? search,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50) => Handle(resources.GetResourcesAsync(type, search, page, pageSize));

    [HttpGet("admin/resources/{id}")]
    public Task<ActionResult> ResourceAsync(string id) => Handle(resources.GetResourceAsync(id));

    [HttpPost("admin/resources")]
    public Task<ActionResult> CreateResourceAsync(CreateResourceRequest request) => Handle(resources.CreateResourceAsync(request), 201);

    [HttpPut("admin/resources/{id}")]
    public Task<ActionResult> UpdateResourceAsync(string id, UpdateResourceRequest request) => Handle(resources.UpdateResourceAsync(id, request));

    [HttpPost("admin/resources/{id}/publish")]
    public Task<ActionResult> PublishResourceAsync(string id, PublishResourceRequest request) => Handle(resources.PublishResourceAsync(id, request));

    [HttpPost("admin/resources/authorizations")]
    public Task<ActionResult> AuthorizeResourceAsync(CreateResourceAuthorizationRequest request) => Handle(resources.AuthorizeResourceAsync(request), 201);

    [ProducesResponseType(typeof(string), StatusCodes.Status200OK, "text/csv")]
    [HttpGet("admin/resources/export")]
    public Task<ActionResult> ExportResourcesAsync() => FileCsv(resources.ExportResourcesAsync(), "anex-resources.csv");

    [HttpGet("admin/assets/observations")]
    public Task<ActionResult> ObservationsAsync([FromQuery] string? type, [FromQuery] int page = 1, [FromQuery] int pageSize = 50) =>
        Handle(resources.GetObservationsAsync(type, page, pageSize));

    [HttpGet("admin/assets/insights")]
    public Task<ActionResult> InsightsAsync() => Handle(resources.GetInsightsAsync());

    [HttpPost("admin/assets/promote")]
    public Task<ActionResult> PromoteAssetAsync(PromoteAssetRequest request) => Handle(resources.PromoteAssetAsync(request), 201);

    [HttpGet("admin/assets")]
    public Task<ActionResult> AssetsAsync([FromQuery] int page = 1, [FromQuery] int pageSize = 50) => Handle(resources.GetAssetsAsync(page, pageSize));

    [HttpGet("admin/assets/{id}")]
    public Task<ActionResult> AssetAsync(string id) => Handle(resources.GetAssetAsync(id));

    [HttpPost("admin/assets")]
    public Task<ActionResult> CreateAssetAsync(CreateAssetRequest request) => Handle(resources.CreateAssetAsync(request), 201);

    [HttpPut("admin/assets/{id}")]
    public Task<ActionResult> UpdateAssetAsync(string id, UpdateAssetRequest request) => Handle(resources.UpdateAssetAsync(id, request));
}

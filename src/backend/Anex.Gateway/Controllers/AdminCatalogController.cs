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
// Modified to expose selectable models.dev catalog metadata (2026-12-22).
// Modified to describe the supplier probe response in OpenAPI (2026-12-31).

using Anex.Application.Catalog;
using Anex.Contracts.Catalog;
using Anex.Contracts.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ApplicationException = Anex.Application.Common.ApplicationException;

namespace Anex.Gateway.Controllers;

[Route("api/v1")]
[Authorize]
public sealed class AdminCatalogController(ICatalogService catalog) : ApiControllerBase
{
    [HttpGet("admin/suppliers")]
    public Task<ActionResult> SuppliersAsync([FromQuery] int page = 1, [FromQuery] int pageSize = 50) => Handle(catalog.GetSuppliersAsync(page, pageSize));

    [HttpGet("admin/suppliers/{id}")]
    public Task<ActionResult> SupplierAsync(string id) => Handle(catalog.GetSupplierAsync(id));

    [HttpPost("admin/suppliers")]
    public Task<ActionResult> CreateSupplierAsync(CreateSupplierRequest request) => Handle(catalog.CreateSupplierAsync(request), 201);

    [HttpPut("admin/suppliers/{id}")]
    public Task<ActionResult> UpdateSupplierAsync(string id, UpdateSupplierRequest request) => Handle(catalog.UpdateSupplierAsync(id, request));

    [HttpDelete("admin/suppliers/{id}")]
    public async Task<ActionResult> DeleteSupplierAsync(string id)
    {
        if (string.IsNullOrWhiteSpace(Request.Headers["X-Confirmation-Token"]))
        {
            return Problem(new Anex.Core.Primitives.ResultError(Anex.Core.Primitives.ResultErrorKind.Validation,
                "confirmation-required", "Deleting a supplier requires X-Confirmation-Token."));
        }

        return await Handle(catalog.DeleteSupplierAsync(id));
    }

    [HttpPost("admin/suppliers/{id}/credentials")]
    public Task<ActionResult> AddCredentialAsync(string id, CreateSupplierCredentialRequest request) =>
        Handle(catalog.AddCredentialAsync(request with { SupplierId = id }), 201);

    [HttpPut("admin/supplier-credentials/{id}")]
    public Task<ActionResult> ReplaceCredentialAsync(string id, ReplaceSupplierCredentialRequest request) => Handle(catalog.ReplaceCredentialAsync(id, request));

    [HttpPost("admin/suppliers/{id}/test")]
    [ProducesResponseType(typeof(SupplierHealthResponse), StatusCodes.Status200OK)]
    public Task<ActionResult> TestSupplierAsync(string id) => Handle(catalog.TestSupplierAsync(id));

    [HttpGet("admin/models")]
    public Task<ActionResult> ModelsAsync([FromQuery] string? search, [FromQuery] string? supplierId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50) => Handle(catalog.GetModelsAsync(search, supplierId, page, pageSize));

    [HttpGet("admin/models/{id}")]
    public Task<ActionResult> ModelAsync(string id) => Handle(catalog.GetModelAsync(id));

    [HttpPost("admin/models")]
    public Task<ActionResult> CreateModelAsync(CreateModelRequest request) => Handle(catalog.CreateModelAsync(request), 201);

    [HttpPut("admin/models/{id}")]
    public Task<ActionResult> UpdateModelAsync(string id, UpdateModelRequest request) => Handle(catalog.UpdateModelAsync(id, request));

    [HttpPost("admin/models/{id}/status")]
    public async Task<ActionResult> SetModelStatusAsync(string id, SetModelStatusRequest request)
    {
        var current = await catalog.GetModelAsync(id);
        if (current.IsFailure)
        {
            return Handle(current);
        }

        var model = current.Value.Model;
        return await Handle(catalog.UpdateModelAsync(id, new UpdateModelRequest(model.LogicalName, model.UpstreamModelId,
            model.Version, model.Aliases, model.Capabilities, request.Status, null, null)));
    }

    [HttpPost("admin/models/models-dev/preview")]
    [ProducesResponseType(typeof(ModelsDevImportPreview), StatusCodes.Status200OK)]
    public Task<ActionResult> PreviewImportAsync(ModelsDevImportPreviewRequest request) => Handle(catalog.PreviewModelsDevImportAsync(request));

    [HttpPost("admin/models/models-dev/import")]
    [ProducesResponseType(typeof(OperationResponse), StatusCodes.Status200OK)]
    public Task<ActionResult> ImportAsync(ModelsDevImportRequest request) => Handle(catalog.ImportModelsDevAsync(request));
}

public sealed record SetModelStatusRequest([property: System.Text.Json.Serialization.JsonPropertyName("status")] ModelStatus Status);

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

using Anex.Application.Iam;
using Anex.Contracts.Auth;
using Anex.Contracts.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Anex.Gateway.Controllers;

[Route("api/v1")]
[Authorize]
public sealed class ApiKeyController(IApiKeyService apiKeys) : ApiControllerBase
{
    [HttpGet("me/api-keys")]
    [ProducesResponseType(typeof(PagedResponse<ApiKeySummary>), StatusCodes.Status200OK)]
    public Task<ActionResult> ListAsync([FromQuery] int page = 1, [FromQuery] int pageSize = 50) =>
        Handle(apiKeys.GetApiKeysAsync(page, pageSize));

    [HttpPost("me/api-keys")]
    [EnableRateLimiting("auth")]
    [ProducesResponseType(typeof(CreateApiKeyResponse), StatusCodes.Status201Created)]
    public Task<ActionResult> CreateAsync(CreateApiKeyRequest request) =>
        Handle(apiKeys.CreateApiKeyAsync(request), 201);

    [HttpPost("me/api-keys/{id}/revoke")]
    [ProducesResponseType(typeof(ApiKeySummary), StatusCodes.Status200OK)]
    public Task<ActionResult> RevokeAsync(string id, [FromBody] RevokeApiKeyRequest? request) =>
        Handle(apiKeys.RevokeApiKeyAsync(id, request));
}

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
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Anex.Gateway.Controllers;

[Route("api/v1/admin/identity-providers")]
[Authorize]
public sealed class AdminIdentityProviderController(IIdentityProviderService providers) : ApiControllerBase
{
    [HttpGet]
    public Task<ActionResult> ListAsync([FromQuery] int page = 1, [FromQuery] int pageSize = 50) =>
        Handle(providers.GetIdentityProvidersAsync(page, pageSize));

    [HttpPost]
    public Task<ActionResult> CreateAsync(CreateIdentityProviderRequest request) =>
        Handle(providers.CreateIdentityProviderAsync(request), 201);

    [HttpPut("{providerId}")]
    public Task<ActionResult> UpdateAsync(string providerId, UpdateIdentityProviderRequest request) =>
        Handle(providers.UpdateIdentityProviderAsync(providerId, request));

    [HttpPost("{providerId}/test")]
    public Task<ActionResult> TestAsync(string providerId) =>
        Handle(providers.TestIdentityProviderAsync(providerId));

    [HttpPut("order")]
    public Task<ActionResult> ReorderAsync(ReorderIdentityProvidersRequest request) =>
        Handle(providers.ReorderIdentityProvidersAsync(request));
}

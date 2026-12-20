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

using Anex.Application.Common;
using Anex.Contracts.Common;
using Anex.Protocol.Http;
using SharedProblemDetails = Anex.Contracts.Common.ProblemDetails;

namespace Anex.Gateway.Middleware;

public sealed class AdminAccessMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IPermissionContextAccessor permissions)
    {
        var path = context.Request.Path.Value ?? string.Empty;
        var isAdminPath = path.Equals("/api/v1/admin", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/api/v1/admin/", StringComparison.OrdinalIgnoreCase);
        if (isAdminPath && context.User.Identity?.IsAuthenticated == true)
        {
            var current = permissions.Current;
            var administrator = current.IsPlatformAdmin || current.Roles is not null &&
                current.Roles.Any(role => role is "PlatformAdmin" or "OrganizationAdmin" or "NodeAdmin" or
                    "SecurityAuditor" or "Finance" or "ReadOnlyAuditor");
            var developerPortal = current.WorkloadIdentityId is not null &&
                path.Equals("/api/v1/admin/developer-portal", StringComparison.OrdinalIgnoreCase);
            if (!administrator && !developerPortal)
            {
                var traceId = HttpTraceHeaders.ReadOrCreate(context);
                HttpTraceHeaders.Write(context, traceId);
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.ContentType = "application/problem+json";
                await context.Response.WriteAsJsonAsync(SharedProblemDetails.Create(403, "Administrator access required",
                    "https://anex.example/problems/administrator-required", traceId,
                    "Employee credentials cannot access administrative APIs.", path, "forbidden"),
                    ContractJson.DefaultOptions);
                return;
            }
        }

        await next(context);
    }
}

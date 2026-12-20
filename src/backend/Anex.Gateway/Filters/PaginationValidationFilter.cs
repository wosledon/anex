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

using Anex.Gateway.Middleware;
using Anex.Protocol.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SharedProblemDetails = Anex.Contracts.Common.ProblemDetails;

namespace Anex.Gateway.Filters;

public sealed class PaginationValidationFilter : IAsyncActionFilter
{
    public Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        foreach (var (name, maximum) in new[] { ("page", int.MaxValue), ("pageSize", 500), ("limit", 500) })
        {
            var raw = context.HttpContext.Request.Query[name];
            if (raw.Count == 0)
            {
                continue;
            }

            if (!int.TryParse(raw.ToString(), out var parsed) || parsed < 1 || parsed > maximum)
            {
                var traceId = HttpTraceHeaders.ReadOrCreate(context.HttpContext);
                HttpTraceHeaders.Write(context.HttpContext, traceId);
                var problem = SharedProblemDetails.Create(400, "Invalid pagination",
                    "https://anex.example/problems/invalid-pagination", traceId,
                    $"{name} must be between 1 and {maximum}.", context.HttpContext.Request.Path, "invalid_pagination");
                var result = new ObjectResult(problem) { StatusCode = StatusCodes.Status400BadRequest };
                result.ContentTypes.Add("application/problem+json");
                context.Result = result;
                return Task.CompletedTask;
            }
        }

        return next();
    }
}

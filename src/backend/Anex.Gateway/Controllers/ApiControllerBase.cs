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

using Anex.Contracts.Common;
using Anex.Core.Primitives;
using Anex.Gateway.Middleware;
using Microsoft.AspNetCore.Mvc;
using ApplicationException = Anex.Application.Common.ApplicationException;
using SharedProblemDetails = Anex.Contracts.Common.ProblemDetails;

namespace Anex.Gateway.Controllers;

[ApiController]
[ProducesResponseType(StatusCodes.Status200OK)]
[ProducesResponseType(typeof(Anex.Gateway.OpenApi.OpenApiProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
[ProducesResponseType(typeof(Anex.Gateway.OpenApi.OpenApiProblemDetails), StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType(typeof(Anex.Gateway.OpenApi.OpenApiProblemDetails), StatusCodes.Status403Forbidden, "application/problem+json")]
[ProducesResponseType(typeof(Anex.Gateway.OpenApi.OpenApiProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
[ProducesResponseType(typeof(Anex.Gateway.OpenApi.OpenApiProblemDetails), StatusCodes.Status409Conflict, "application/problem+json")]
[ProducesResponseType(typeof(Anex.Gateway.OpenApi.OpenApiProblemDetails), StatusCodes.Status429TooManyRequests, "application/problem+json")]
[ProducesResponseType(typeof(Anex.Gateway.OpenApi.OpenApiProblemDetails), StatusCodes.Status500InternalServerError, "application/problem+json")]
public abstract class ApiControllerBase : ControllerBase
{
    protected ActionResult Handle<T>(Result<T> result, int successStatus = 200)
    {
        if (result.IsSuccess)
        {
            return StatusCode(successStatus, result.Value);
        }

        return Problem(result.Error!);
    }

    protected async Task<ActionResult> Handle<T>(Task<Result<T>> result, int successStatus = 200) =>
        Handle(await result, successStatus);

    protected async Task<ActionResult> Handle(Task<Result> result) => Handle(await result);

    protected ActionResult Handle(Result result)
    {
        if (result.IsSuccess)
        {
            return Ok(new OperationResponse(Guid.NewGuid().ToString(), "Completed"));
        }

        return Problem(result.Error!);
    }

    protected ActionResult MappedPage<T, U>(Result<PagedResponse<T>> result, Func<T, U> map)
    {
        if (result.IsFailure)
        {
            return Problem(result.Error!);
        }

        var page = result.Value;
        return Ok(new PagedResponse<U>(page.Items.Select(map).ToArray(), page.Page, page.PageSize, page.TotalCount));
    }

    protected async Task<ActionResult> MappedPage<T, U>(Task<Result<PagedResponse<T>>> result, Func<T, U> map) =>
        MappedPage(await result, map);

    protected async Task<ActionResult> Mapped<T, U>(Task<Result<T>> result, Func<T, U> map) =>
        Mapped(await result, map);

    protected ActionResult Mapped<T, U>(Result<T> result, Func<T, U> map) =>
        result.IsSuccess ? Ok(map(result.Value)) : Problem(result.Error!);

    protected async Task<ActionResult> FileCsv(Task<Result<string>> result, string fileName) => FileCsv(await result, fileName);

    protected ActionResult FileCsv(Result<string> result, string fileName)
    {
        if (result.IsFailure)
        {
            return Problem(result.Error!);
        }

        return File(System.Text.Encoding.UTF8.GetBytes(result.Value), "text/csv; charset=utf-8", fileName);
    }

    protected ObjectResult Problem(ResultError error)
    {
        var status = error.Kind switch
        {
            ResultErrorKind.Validation => 400,
            ResultErrorKind.Unauthorized => 401,
            ResultErrorKind.Forbidden => 403,
            ResultErrorKind.NotFound => 404,
            ResultErrorKind.Conflict => 409,
            ResultErrorKind.Unavailable => 503,
            _ => 500
        };
        var problem = SharedProblemDetails.Create(status, error.Code, "https://anex.example/problems/" + error.Code.Replace('_', '-'),
            Anex.Protocol.Http.HttpTraceHeaders.ReadOrCreate(HttpContext), error.Message, HttpContext.Request.Path,
            error.Code, error.Errors);
        var result = new ObjectResult(problem) { StatusCode = status };
        result.ContentTypes.Add("application/problem+json");
        return result;
    }
}

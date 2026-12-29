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
// Modified to support database pagination before DTO projection (2026-12-29).

using Anex.Core.Primitives;
using ApplicationException = Anex.Application.Common.ApplicationException;
using EntityStatus = Anex.Domain.EntityStatus;
using ModelCapabilities = Anex.Domain.Catalog.ModelCapabilities;
using ModelProtocol = Anex.Domain.ModelProtocol;

namespace Anex.Application.Common;

public interface ITraceContextAccessor
{
    string TraceId { get; }
}

public abstract class ApplicationServiceBase(IUnitOfWork unitOfWork, IPermissionContextAccessor permissions,
    IAuditWriter auditWriter, IApplicationClock clock, ITraceContextAccessor traceContext)
{
    protected IUnitOfWork UnitOfWork { get; } = unitOfWork;
    protected IPermissionContextAccessor Permissions { get; } = permissions;
    protected IAuditWriter AuditWriter { get; } = auditWriter;
    protected IApplicationClock Clock { get; } = clock;
    protected ITraceContextAccessor TraceContext { get; } = traceContext;

    protected async Task<Result<T>> ExecuteAsync<T>(Func<Task<T>> operation, string? permission = null)
    {
        try
        {
            if (permission is not null)
            {
                Permissions.Current.Require(permission);
            }

            return Result.Success(await operation());
        }
        catch (Exception exception)
        {
            return ResultFactory.FromException<T>(exception);
        }
    }

    protected async Task<Result> ExecuteAsync(Func<Task> operation, string? permission = null)
    {
        try
        {
            if (permission is not null)
            {
                Permissions.Current.Require(permission);
            }

            await operation();
            return Result.Success();
        }
        catch (Exception exception)
        {
            return ResultFactory.FromException(exception);
        }
    }

    protected Task AuditAsync(string action, string resourceType, string resourceId,
        string metadataJson = "{}", string category = "Management", Guid? organizationId = null) =>
        AuditWriter.WriteAsync(action, resourceType, resourceId, "Success", TraceContext.TraceId,
            metadataJson, category, organizationId);

    protected static Guid ParseId(string id) =>
        Guid.TryParse(id, out var parsed) ? parsed : throw new ApplicationException(400, "invalid-id", "The identifier is invalid.");

    protected static string Serialize(object value) => System.Text.Json.JsonSerializer.Serialize(value);

    protected static Task<Anex.Contracts.Common.PagedResponse<T>> PageAsync<T>(IQueryable<T> query,
        int page, int pageSize, System.Linq.Expressions.Expression<Func<T, bool>>? filter = null)
    {
        if (filter is not null)
        {
            query = query.Where(filter);
        }

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 500);
        var count = query.Count();
        var items = query.Skip((page - 1) * pageSize).Take(pageSize).ToArray();
        return Task.FromResult(new Anex.Contracts.Common.PagedResponse<T>(items, page, pageSize, count));
    }

    protected static Task<Anex.Contracts.Common.PagedResponse<TResult>> PageAsync<TSource, TResult>(
        IQueryable<TSource> query, int page, int pageSize, Func<TSource, TResult> mapper)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 500);
        var count = query.Count();
        var items = query.Skip((page - 1) * pageSize).Take(pageSize).ToArray().Select(mapper).ToArray();
        return Task.FromResult(new Anex.Contracts.Common.PagedResponse<TResult>(items, page, pageSize, count));
    }
}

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

using System.Linq.Expressions;
using Anex.Core.Primitives;
using Anex.Domain;
using ApplicationException = Anex.Application.Common.ApplicationException;
using EntityStatus = Anex.Domain.EntityStatus;
using ModelCapabilities = Anex.Domain.Catalog.ModelCapabilities;
using ModelProtocol = Anex.Domain.ModelProtocol;

namespace Anex.Application.Common;

public interface IRepository<TEntity> where TEntity : class
{
    IQueryable<TEntity> Query(params Expression<Func<TEntity, object?>>[] includes);

    Task<TEntity?> FindAsync(Guid id, CancellationToken cancellationToken = default);

    Task AddAsync(TEntity entity, CancellationToken cancellationToken = default);

    void Remove(TEntity entity);
}

public interface IUnitOfWork
{
    IRepository<TEntity> Repository<TEntity>() where TEntity : class;

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    Task<Result> InTransactionAsync(Func<Task<Result>> operation, CancellationToken cancellationToken = default);

    Task<Result<T>> InTransactionAsync<T>(Func<Task<Result<T>>> operation, CancellationToken cancellationToken = default);
}

public interface IAuditWriter
{
    Task WriteAsync(string action, string resourceType, string resourceId, string result,
        string traceId, string metadataJson = "{}", string category = "Management",
        Guid? organizationId = null, CancellationToken cancellationToken = default);
}

public interface IOutboxWriter
{
    Task PublishAsync(string eventType, object payload, CancellationToken cancellationToken = default);
}

public interface IPermissionContextAccessor
{
    PermissionContext Current { get; }
}

public interface IApplicationClock
{
    DateTimeOffset UtcNow { get; }
}

public interface IDatabaseStatus
{
    string ProviderName { get; }
}

public interface IRealtimePublisher
{
    Task PublishAsync(string method, Anex.Contracts.Realtime.SignalRMessageScope scope, object payload,
        CancellationToken cancellationToken = default);
}

public sealed class SystemApplicationClock(IClock clock) : IApplicationClock
{
    public DateTimeOffset UtcNow => clock.UtcNow;
}

public sealed class ApplicationException(int statusCode, string code, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public string Code { get; } = code;
}

public static class ResultFactory
{
    public static Result<T> FromException<T>(Exception exception) => exception switch
    {
        ApplicationException application => Result<T>.Failure(new ResultError(
            application.StatusCode switch
            {
                400 => ResultErrorKind.Validation,
                401 => ResultErrorKind.Unauthorized,
                403 => ResultErrorKind.Forbidden,
                404 => ResultErrorKind.NotFound,
                409 => ResultErrorKind.Conflict,
                503 => ResultErrorKind.Unavailable,
                _ => ResultErrorKind.Failure
            }, application.Code, application.Message)),
        UnauthorizedAccessException => Result<T>.Failure(new ResultError(ResultErrorKind.Forbidden, "forbidden", "Access is denied.")),
        KeyNotFoundException => Result<T>.Failure(new ResultError(ResultErrorKind.NotFound, "not-found", "The requested resource was not found.")),
        ArgumentException => Result<T>.Failure(new ResultError(ResultErrorKind.Validation, "validation-error", exception.Message)),
        InvalidOperationException => Result<T>.Failure(new ResultError(ResultErrorKind.Conflict, "conflict", exception.Message)),
        _ => Result<T>.Failure(new ResultError(ResultErrorKind.Failure, "internal-error", "An unexpected error occurred."))
    };

    public static Result FromException(Exception exception) => FromException<object>(exception).ToResult();
}

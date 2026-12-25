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
// Modified to increment reservation row versions on save (2026-12-25).
// Modified to retry database conflicts and detach reservation aggregates (2026-12-25).

using System.Linq.Expressions;
using Anex.Application.Common;
using Anex.Core.Primitives;
using Anex.Domain.Cost;
using Anex.Domain.Iam;
using Microsoft.EntityFrameworkCore;

namespace Anex.Infrastructure.Persistence;

public sealed class EfRepository<TEntity>(AnexDbContext context) : IRepository<TEntity> where TEntity : class
{
    public IQueryable<TEntity> Query(params Expression<Func<TEntity, object?>>[] includes)
    {
        IQueryable<TEntity> query = context.Set<TEntity>();
        foreach (var include in includes)
        {
            query = query.Include(include);
        }

        return query;
    }

    public Task<TEntity?> FindAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Set<TEntity>().FindAsync([id], cancellationToken).AsTask();

    public Task AddAsync(TEntity entity, CancellationToken cancellationToken = default) =>
        context.Set<TEntity>().AddAsync(entity, cancellationToken).AsTask();

    public void Remove(TEntity entity) => context.Set<TEntity>().Remove(entity);
}

public sealed class UnitOfWork(AnexDbContext context) : IUnitOfWork
{
    public IRepository<TEntity> Repository<TEntity>() where TEntity : class => new EfRepository<TEntity>(context);

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        foreach (var entry in context.ChangeTracker.Entries<QuotaUsage>().Where(entry => entry.State is EntityState.Added or EntityState.Modified))
        {
            entry.Property(usage => usage.RowVersion).CurrentValue++;
        }

        foreach (var entry in context.ChangeTracker.Entries<Budget>().Where(entry => entry.State is EntityState.Added or EntityState.Modified))
        {
            entry.Property(budget => budget.RowVersion).CurrentValue++;
        }

        foreach (var entry in context.ChangeTracker.Entries<UsageReservation>().Where(entry => entry.State is EntityState.Modified))
        {
            entry.Property(reservation => reservation.RowVersion).CurrentValue++;
        }

        if (context.Database.IsSqlite())
        {
            foreach (var entry in context.ChangeTracker.Entries<RefreshToken>().Where(entry => entry.State is EntityState.Added or EntityState.Modified))
            {
                entry.Property(token => token.RowVersion).CurrentValue++;
            }

            foreach (var entry in context.ChangeTracker.Entries<AuthorizationRequest>().Where(entry => entry.State is EntityState.Added or EntityState.Modified))
            {
                entry.Property(request => request.RowVersion).CurrentValue++;
            }
        }

        return context.SaveChangesAsync(cancellationToken);
    }

    public async Task<Result> InTransactionAsync(Func<Task<Result>> operation, CancellationToken cancellationToken = default)
    {
        if (context.Database.CurrentTransaction is not null)
        {
            return await operation();
        }

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var result = await operation();
            if (result.IsFailure)
            {
                await transaction.RollbackAsync(cancellationToken);
                return result;
            }

            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            DetachConflictEntries();
            return Result.Failure(new ResultError(ResultErrorKind.Conflict, "concurrency", "The operation conflicted with a concurrent update."));
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            DetachConflictEntries();
            return Result.Failure(new ResultError(ResultErrorKind.Conflict, "db-conflict", "The operation conflicted with a concurrent database write."));
        }
    }

    public async Task<Result<T>> InTransactionAsync<T>(Func<Task<Result<T>>> operation, CancellationToken cancellationToken = default)
    {
        if (context.Database.CurrentTransaction is not null)
        {
            return await operation();
        }

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var result = await operation();
            if (result.IsFailure)
            {
                await transaction.RollbackAsync(cancellationToken);
                return result;
            }

            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            DetachConflictEntries();
            return Result<T>.Failure(new ResultError(ResultErrorKind.Conflict, "concurrency", "The operation conflicted with a concurrent update."));
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            DetachConflictEntries();
            return Result<T>.Failure(new ResultError(ResultErrorKind.Conflict, "db-conflict", "The operation conflicted with a concurrent database write."));
        }
    }

    private void DetachConflictEntries()
    {
        foreach (var entry in context.ChangeTracker.Entries()
                     .Where(entry => entry.Entity is RefreshToken or AuthorizationRequest or QuotaUsage or Budget or UsageReservation &&
                         entry.State is EntityState.Added or EntityState.Modified))
        {
            entry.State = EntityState.Detached;
        }
    }
}

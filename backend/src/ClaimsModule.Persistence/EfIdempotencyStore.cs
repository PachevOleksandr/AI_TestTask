using System.Text.Json;
using ClaimsModule.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace ClaimsModule.Persistence;

public sealed class EfIdempotencyStore(ClaimsDbContext dbContext) : IIdempotencyStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public Task<TResponse> ExecuteAsync<TResponse>(
        IdempotencyRequest request,
        Func<CancellationToken, Task<TResponse>> operation,
        CancellationToken cancellationToken)
    {
        if (dbContext.Database.CurrentTransaction is { } currentTransaction)
        {
            return ExecuteInTransactionAsync(request, operation, currentTransaction, false, cancellationToken);
        }

        var executionStrategy = dbContext.Database.CreateExecutionStrategy();
        return executionStrategy.ExecuteAsync(async () =>
        {
            dbContext.ChangeTracker.Clear();
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            return await ExecuteInTransactionAsync(request, operation, transaction, true, cancellationToken);
        });
    }

    private async Task<TResponse> ExecuteInTransactionAsync<TResponse>(
        IdempotencyRequest request,
        Func<CancellationToken, Task<TResponse>> operation,
        IDbContextTransaction transaction,
        bool ownsTransaction,
        CancellationToken cancellationToken)
    {
        try
        {
            var existing = await FindRecordAsync(request, cancellationToken);
            if (existing is not null)
            {
                EnsureSameRequest(existing, request, typeof(TResponse));
                var previousResponse = Deserialize<TResponse>(existing);
                if (ownsTransaction)
                {
                    await transaction.CommitAsync(cancellationToken);
                }

                return previousResponse;
            }

            var response = await operation(cancellationToken);
            dbContext.IdempotencyRecords.Add(new IdempotencyRecord
            {
                Id = Guid.NewGuid(),
                ScopeHash = request.ScopeHash,
                IdempotencyKey = request.Key,
                RequestHash = request.RequestHash,
                ResponseType = GetResponseTypeName(typeof(TResponse)),
                ResponseBody = JsonSerializer.Serialize(response, SerializerOptions)
            });
            await dbContext.SaveChangesAsync(cancellationToken);
            if (ownsTransaction)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            return response;
        }
        catch (DbUpdateException)
        {
            if (!ownsTransaction)
            {
                throw;
            }

            await transaction.RollbackAsync(cancellationToken);
            await transaction.DisposeAsync();
            dbContext.ChangeTracker.Clear();
            var raced = await FindRecordAsync(request, cancellationToken);
            if (raced is null)
            {
                throw;
            }

            EnsureSameRequest(raced, request, typeof(TResponse));
            return Deserialize<TResponse>(raced);
        }
        catch
        {
            if (ownsTransaction)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            dbContext.ChangeTracker.Clear();
            throw;
        }
    }

    private Task<IdempotencyRecord?> FindRecordAsync(
        IdempotencyRequest request,
        CancellationToken cancellationToken) => dbContext.IdempotencyRecords
            .AsNoTracking()
            .SingleOrDefaultAsync(record =>
                record.ScopeHash == request.ScopeHash && record.IdempotencyKey == request.Key,
                cancellationToken);

    private static void EnsureSameRequest(
        IdempotencyRecord record,
        IdempotencyRequest request,
        Type responseType)
    {
        if (!string.Equals(record.RequestHash, request.RequestHash, StringComparison.Ordinal) ||
            !string.Equals(record.ResponseType, GetResponseTypeName(responseType), StringComparison.Ordinal))
        {
            throw new IdempotencyConflictException();
        }
    }

    private static TResponse Deserialize<TResponse>(IdempotencyRecord record)
    {
        var response = JsonSerializer.Deserialize<TResponse>(record.ResponseBody, SerializerOptions);
        if (response is null && default(TResponse) is not null)
        {
            throw new InvalidOperationException("The stored idempotency response could not be deserialized.");
        }

        return response!;
    }

    private static string GetResponseTypeName(Type type) => type.AssemblyQualifiedName
        ?? throw new InvalidOperationException("The response type has no stable name.");
}

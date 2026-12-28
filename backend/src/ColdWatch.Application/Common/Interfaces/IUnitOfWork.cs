using System.Data;

namespace ColdWatch.Application.Common.Interfaces;

public interface IUnitOfWork : IAsyncDisposable, IDisposable
{
    IDbConnection Connection { get; }
    IDbTransaction? Transaction { get; }

    Task BeginTransactionAsync(CancellationToken ct = default);
    Task CommitAsync(CancellationToken ct = default);
    Task RollbackAsync(CancellationToken ct = default);
}

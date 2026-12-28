using System.Data;
using ColdWatch.Application.Common.Interfaces;
using Npgsql;

namespace ColdWatch.Infrastructure.Persistence;

public sealed class DapperUnitOfWork : IUnitOfWork
{
    private readonly IDbConnectionFactory _connectionFactory;
    private IDbConnection? _connection;
    private IDbTransaction? _transaction;

    public DapperUnitOfWork(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public IDbConnection Connection =>
        _connection ?? throw new InvalidOperationException("No active database connection. Call BeginTransactionAsync first.");

    public IDbTransaction? Transaction => _transaction;

    public async Task BeginTransactionAsync(CancellationToken ct = default)
    {
        if (_transaction is not null)
            throw new InvalidOperationException("A transaction is already active.");

        _connection ??= await _connectionFactory.CreateOpenConnectionAsync(ct);
        _transaction = _connection is NpgsqlConnection npgsql
            ? await npgsql.BeginTransactionAsync(ct)
            : _connection.BeginTransaction();
    }

    public async Task CommitAsync(CancellationToken ct = default)
    {
        if (_transaction is null)
            throw new InvalidOperationException("No active transaction to commit.");

        try
        {
            if (_transaction is NpgsqlTransaction npgsqlTx)
                await npgsqlTx.CommitAsync(ct);
            else
                _transaction.Commit();
        }
        finally
        {
            await DisposeTransactionAsync();
        }
    }

    public async Task RollbackAsync(CancellationToken ct = default)
    {
        if (_transaction is null)
            return;

        try
        {
            if (_transaction is NpgsqlTransaction npgsqlTx)
                await npgsqlTx.RollbackAsync(ct);
            else
                _transaction.Rollback();
        }
        finally
        {
            await DisposeTransactionAsync();
        }
    }

    private async Task DisposeTransactionAsync()
    {
        if (_transaction is IAsyncDisposable asyncTx)
            await asyncTx.DisposeAsync();
        else
            _transaction?.Dispose();

        _transaction = null;
    }

    public void Dispose()
    {
        _transaction?.Dispose();
        _transaction = null;
        _connection?.Dispose();
        _connection = null;
    }

    public async ValueTask DisposeAsync()
    {
        await DisposeTransactionAsync();

        if (_connection is IAsyncDisposable asyncConn)
            await asyncConn.DisposeAsync();
        else
            _connection?.Dispose();

        _connection = null;
    }
}

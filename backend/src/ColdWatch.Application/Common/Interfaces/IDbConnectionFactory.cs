using System.Data;

namespace ColdWatch.Application.Common.Interfaces;

public interface IDbConnectionFactory
{
    Task<IDbConnection> CreateOpenConnectionAsync(CancellationToken ct = default);
}

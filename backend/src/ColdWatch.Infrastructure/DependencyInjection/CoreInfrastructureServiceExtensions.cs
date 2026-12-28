using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Infrastructure.Persistence;
using ColdWatch.Infrastructure.Time;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ColdWatch.Infrastructure.DependencyInjection;

public static class CoreInfrastructureServiceExtensions
{
    public static IServiceCollection AddCoreInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        DapperConfiguration.Configure();

        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured.");

        services.AddSingleton<IDbConnectionFactory>(_ => new NpgsqlConnectionFactory(connectionString));
        services.AddScoped<IUnitOfWork, DapperUnitOfWork>();
        services.AddSingleton<IClock, SystemClock>();

        return services;
    }
}

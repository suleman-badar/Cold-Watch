using Microsoft.Extensions.DependencyInjection;

namespace ColdWatch.Infrastructure.DependencyInjection;

public static class MasterDataAndStockServiceExtensions
{
    public static IServiceCollection AddMasterDataAndStock(this IServiceCollection services)
    {
        // Aleezay registers Master Data & Stock services/repos here.
        return services;
    }
}

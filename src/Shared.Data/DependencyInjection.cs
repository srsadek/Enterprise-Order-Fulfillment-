using Microsoft.Extensions.DependencyInjection;
using Shared.Data.Spanner;

namespace Shared.Data;

public static class DependencyInjection
{
    public static IServiceCollection AddSpannerExecutor(this IServiceCollection services,string connectionString)
    {
        services.AddSingleton<ISpannerDbExecutor>(_ => new SpannerDbExecutor(connectionString));
        return services;
    }
}

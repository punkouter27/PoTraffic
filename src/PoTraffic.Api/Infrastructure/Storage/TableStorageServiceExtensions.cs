using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace PoTraffic.Api.Infrastructure.Storage;

/// <summary>
/// Registers <see cref="TableStorageContext"/> (singleton working set) backed by
/// <see cref="AzureTableStore"/> for durable writes (or <see cref="InMemoryTableStore"/> in
/// the <c>Test</c> environment when no Azure Table Storage connection string is configured).
/// </summary>
public static class TableStorageServiceExtensions
{
    public static IServiceCollection AddTableStoragePersistence(
        this IServiceCollection services,
        IConfiguration configuration,
        IWebHostEnvironment environment)
    {
        bool useTestMemoryStore = environment.IsEnvironment("Test")
            && string.IsNullOrWhiteSpace(configuration["ConnectionStrings:TableStorage"]);

        if (useTestMemoryStore)
            services.AddSingleton<ITableStore, InMemoryTableStore>();
        else
            services.AddSingleton<ITableStore, AzureTableStore>();

        services.AddSingleton<TableStorageContext>(sp =>
        {
            TableStorageContext ctx = new(sp.GetRequiredService<ITableStore>());
            // Hand the logger factory to the context so the source-generated
            // HydrationLog can produce zero-allocation events without exposing a
            // public DI dependency on the context's constructor.
            ctx.LoggerFactory = sp.GetService<ILoggerFactory>() ?? NullLoggerFactory.Instance;
            return ctx;
        });
        return services;
    }
}

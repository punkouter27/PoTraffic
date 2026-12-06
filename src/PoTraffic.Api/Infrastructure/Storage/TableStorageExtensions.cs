using System.Diagnostics.CodeAnalysis;
using Azure.Core;
using Azure.Data.Tables;
using Azure.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace PoTraffic.Api.Infrastructure.Storage;

/// <summary>
/// Azure Table Storage configuration for PoTraffic.
/// Always connects to real Azure Table Storage (DefaultAzureCredential locally, Managed Identity
/// in Azure). Local storage emulators (Azurite) are explicitly refused.
/// </summary>
public static class TableStorageExtensions
{
    private static readonly string[] EmulatorMarkers =
    [
        "UseDevelopmentStorage",
        "devstoreaccount1",
        "azurite",
        "127.0.0.1:10000",
        "127.0.0.1:10001",
        "127.0.0.1:10002",
        "127.0.0.1:10012",
        "localhost:10000",
        "localhost:10001",
        "localhost:10002",
        "localhost:10012",
    ];

    /// <summary>
    /// Refuses Azurite / local storage emulator connection strings. PoTraffic uses real Azure
    /// Table Storage locally and in Azure — never Azurite.
    /// </summary>
    public static void EnsureNotEmulator(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            return;

        foreach (string marker in EmulatorMarkers)
        {
            if (connectionString.Contains(marker, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"Local Azure Storage emulator / Azurite connection strings are forbidden ('{marker}'). " +
                    "Configure real Azure Table Storage via AzureTable:AccountName (DefaultAzureCredential / Managed Identity) " +
                    "or a real Azure Storage connection string.");
            }
        }
    }

    public static IServiceCollection AddTableStorageServices(
        this IServiceCollection services,
        IConfiguration configuration,
        IWebHostEnvironment environment)
    {
        string? connectionString = configuration["ConnectionStrings:TableStorage"];
        EnsureNotEmulator(connectionString);

        TableClientOptions tableOptions = new()
        {
            Retry = { Mode = global::Azure.Core.RetryMode.Exponential, MaxRetries = 3, Delay = TimeSpan.FromSeconds(1) }
        };

        if (!string.IsNullOrWhiteSpace(connectionString)
            && !configuration.GetValue<bool>("AzureTable:UseManagedIdentity"))
        {
            services.AddSingleton<TableServiceClient>(_ =>
                new TableServiceClient(connectionString, tableOptions));
        }
        else
        {
            // Real Azure Table Storage via Azure Identity:
            //   • Production / Staging → deterministic ManagedIdentityCredential (honoring AZURE_CLIENT_ID).
            //   • Development / local  → DefaultAzureCredential (az login / developer CLI credential).
            string accountName = configuration["AzureTable:AccountName"]
                ?? throw new InvalidOperationException(
                    "AzureTable:AccountName must be configured when connecting to Azure Table Storage without a connection string.");

            TokenCredential credential = environment.IsDevelopment()
                ? new DefaultAzureCredential(new DefaultAzureCredentialOptions
                {
                    ExcludeManagedIdentityCredential =
                        configuration.GetValue("AzureCredential:ExcludeManagedIdentityCredential", true),
                })
                : ResolveManagedIdentityCredential(configuration);

            services.AddSingleton<TableServiceClient>(_ => new TableServiceClient(
                new Uri($"https://{accountName}.table.core.windows.net"),
                credential,
                tableOptions));
        }

        // Every table client is derived from the TableServiceClient on demand: AzureTableStore
        // per entity table, TableStorageJobScheduler for "ScheduledJobs".
        return services;
    }

    /// <summary>
    /// Returns a <see cref="ManagedIdentityCredential"/> targeting either the
    /// user-assigned MI named by <c>AZURE_CLIENT_ID</c> or, when that env var
    /// is unset, the system-assigned MI. Centralized so any future caller
    /// (cache, scheduler, custom HttpClient) uses the same path.
    /// </summary>
    internal static TokenCredential ResolveManagedIdentityCredential(IConfiguration configuration)
    {
        string? clientId = configuration["AZURE_CLIENT_ID"];
        return string.IsNullOrWhiteSpace(clientId)
            ? new ManagedIdentityCredential(ManagedIdentityId.SystemAssigned)
            : new ManagedIdentityCredential(ManagedIdentityId.FromUserAssignedClientId(clientId));
    }
}

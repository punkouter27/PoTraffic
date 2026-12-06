using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PoTraffic.Api.Features.Auth;
using PoTraffic.Api.Infrastructure.Providers;
using PoTraffic.Api.Infrastructure.Scheduling;
using PoTraffic.Api.Infrastructure.Storage;
using PoTraffic.Integration.Helpers;

namespace PoTraffic.Integration;

/// <summary>
/// Base class for all integration tests.
/// Spins up a <see cref="WebApplicationFactory{Program}"/> in the <c>Test</c> environment
/// with an isolated <see cref="InMemoryTableStore"/> per test instance (no storage emulator).
/// </summary>
public abstract class BaseIntegrationTest : IAsyncLifetime
{
    private WebApplicationFactory<Program>? _factory;

    // ── IAsyncLifetime ────────────────────────────────────────────────────────

    public Task InitializeAsync()
    {
        // Suppress Azure Key Vault loading regardless of ASPNETCORE_ENVIRONMENT.
        Environment.SetEnvironmentVariable("KeyVault__Uri", string.Empty);
        Environment.SetEnvironmentVariable("ConnectionStrings__TableStorage", string.Empty);
        Environment.SetEnvironmentVariable("AzureTable__UseManagedIdentity", "false");

        var store = new InMemoryTableStore();

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Test");
                builder.ConfigureAppConfiguration((_, config) =>
                {
                    config.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:TableStorage"] = string.Empty,
                        ["AzureTable:UseManagedIdentity"] = "false"
                    });
                });

                builder.ConfigureServices(services =>
                {
                    // Isolated in-memory Table Store and no-op scheduler per test class instance,
                    // even when a subclass switches the host environment to Development/Production.
                    services.RemoveAll<ITableStore>();
                    services.AddSingleton<ITableStore>(store);
                    services.RemoveAll<IJobScheduler>();
                    services.AddSingleton<IJobScheduler>(new NoOpJobScheduler());

                    services.AddScoped<ITrafficProvider, FakeTrafficProvider>();

                    // Strip real Microsoft OAuth network traffic with an in-process fake.
                    services.RemoveAll<MicrosoftExternalIdentityProvider>();
                    services.AddScoped<IExternalIdentityProvider>(_ => new FakeExternalIdentityProvider("microsoft"));
                });

                ConfigureHost(builder);
            });

        // Warm up the host so the DI container is built before tests run
        _ = _factory.CreateClient();
        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        _factory?.Dispose();

        Environment.SetEnvironmentVariable("KeyVault__Uri", null);

        return Task.CompletedTask;
    }

    // ── Protected helpers ─────────────────────────────────────────────────────

    protected virtual void ConfigureHost(IWebHostBuilder builder) { }

    protected HttpClient CreateClient()
    {
        if (_factory is null)
            throw new InvalidOperationException("Factory not yet initialised. Call InitializeAsync first.");

        return _factory.CreateClient();
    }

    protected HttpClient CreateClientNoRedirect()
    {
        if (_factory is null)
            throw new InvalidOperationException("Factory not yet initialised. Call InitializeAsync first.");

        return _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    protected IServiceProvider GetServices()
    {
        if (_factory is null)
            throw new InvalidOperationException("Factory not yet initialised. Call InitializeAsync first.");

        return _factory.Services;
    }

    /// <summary>
    /// Seeds default configuration rows in the in-memory <see cref="TableStorageContext"/>.
    /// Call this from a test that requires cost/quota configuration to be present.
    /// </summary>
    protected void SeedDefaultConfigurations()
    {
        if (_factory is null)
            throw new InvalidOperationException("Factory not yet initialised.");

        using IServiceScope scope = _factory.Services.CreateScope();
        TableStorageContext ctx = scope.ServiceProvider.GetRequiredService<TableStorageContext>();
        ctx.SeedDefaultConfigurationsIfMissing();
    }

    /// <summary>
    /// Returns the singleton <see cref="TableStorageContext"/> from the test host.
    /// Use this to seed test data directly.
    /// </summary>
    protected TableStorageContext GetDbContext()
    {
        if (_factory is null)
            throw new InvalidOperationException("Factory not yet initialised.");

        return _factory.Services.GetRequiredService<TableStorageContext>();
    }
}

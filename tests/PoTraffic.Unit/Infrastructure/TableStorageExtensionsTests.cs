using Azure.Data.Tables;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using PoTraffic.Api.Infrastructure.Storage;

namespace PoTraffic.Unit.Infrastructure;

/// <summary>
/// Guard tests enforcing that PoTraffic always uses real Azure Table Storage and explicitly
/// refuses local storage emulator (Azurite) connection strings.
/// </summary>
public sealed class TableStorageExtensionsTests
{
    [Fact]
    public void Emulator_connection_strings_are_refused()
    {
        string[] forbidden =
        [
            "UseDevelopmentStorage=true",
            "DefaultEndpointsProtocol=http;AccountName=devstoreaccount1;AccountKey=abc;TableEndpoint=http://127.0.0.1:10002/devstoreaccount1;",
            "DefaultEndpointsProtocol=http;AccountName=local;AccountKey=abc;TableEndpoint=http://127.0.0.1:10012/local;",
            "DefaultEndpointsProtocol=http;AccountName=local;AccountKey=abc;TableEndpoint=http://localhost:10002/local;",
            "DefaultEndpointsProtocol=http;AccountName=azurite;AccountKey=abc;TableEndpoint=http://azurite:10002/azurite;",
        ];

        IWebHostEnvironment devEnv = Substitute.For<IWebHostEnvironment>();
        devEnv.EnvironmentName.Returns("Development");

        foreach (string cs in forbidden)
        {
            Action direct = () => TableStorageExtensions.EnsureNotEmulator(cs);
            direct.Should().Throw<InvalidOperationException>($"emulator string '{cs}' must be refused");

            IConfiguration config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:TableStorage"] = cs })
                .Build();
            var services = new ServiceCollection();
            Action register = () => services.AddTableStorageServices(config, devEnv);
            register.Should().Throw<InvalidOperationException>($"AddTableStorageServices must refuse '{cs}'");
        }
    }

    [Fact]
    public void Real_azure_table_storage_configuration_is_accepted()
    {
        foreach (string envName in new[] { "Development", "Production" })
        {
            IWebHostEnvironment env = Substitute.For<IWebHostEnvironment>();
            env.EnvironmentName.Returns(envName);

            IConfiguration config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:TableStorage"] = "",
                    ["AzureTable:AccountName"] = "potrafficstorage2",
                })
                .Build();

            var services = new ServiceCollection();
            services.AddTableStorageServices(config, env);

            using ServiceProvider provider = services.BuildServiceProvider();
            TableServiceClient client = provider.GetRequiredService<TableServiceClient>();
            client.Uri.Should().Be(new Uri("https://potrafficstorage2.table.core.windows.net"));
        }
    }
}

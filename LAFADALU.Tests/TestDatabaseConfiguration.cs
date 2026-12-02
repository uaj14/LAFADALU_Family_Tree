using LafadaluFamilyTree.Controllers;
using Microsoft.Extensions.Configuration;
using Npgsql;
using System.Collections.Generic;

namespace LAFADALU.Tests;

internal static class TestDatabaseConfiguration
{
    private const string IntegrationTestDatabase = "lafadalu_dev";

    public static IConfiguration Build(string applicationDirectory)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(applicationDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .AddUserSecrets<TreeDataController>(optional: true)
            .AddEnvironmentVariables()
            .Build();

        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Integration tests require ConnectionStrings:DefaultConnection to target the isolated lafadalu_dev database.");
        }

        var testConnection = new NpgsqlConnectionStringBuilder(connectionString)
        {
            Database = IntegrationTestDatabase
        };

        return new ConfigurationBuilder()
            .AddConfiguration(configuration)
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = testConnection.ConnectionString
            })
            .Build();
    }
}

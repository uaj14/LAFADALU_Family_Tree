using LafadaluFamilyTree.Controllers;
using Microsoft.Extensions.Configuration;

namespace LAFADALU.Tests;

internal static class TestDatabaseConfiguration
{
    public static IConfiguration Build(string applicationDirectory) =>
        new ConfigurationBuilder()
            .SetBasePath(applicationDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .AddUserSecrets<TreeDataController>(optional: true)
            .AddEnvironmentVariables()
            .Build();
}

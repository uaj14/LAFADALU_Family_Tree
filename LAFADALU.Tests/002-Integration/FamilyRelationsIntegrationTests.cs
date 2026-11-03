
using LafadaluFamilyTree.Data;
using LafadaluFamilyTree.Models;
using LAFADALU.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace LAFADALU.Tests.Integration;

public class FamilyRelationsIntegrationTests {
    [Fact]
    public async Task FamilyRelationsAlgorithm_WorksWithPostgreSql() {
        // Arrange: load the application's existing configuration.
        var applicationDirectory = FindApplicationDirectory();

        var configuration = new ConfigurationBuilder()
            .SetBasePath(applicationDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .AddEnvironmentVariables()
            .Build();

        var connectionString =
            configuration.GetConnectionString("DefaultConnection");

        Assert.False(string.IsNullOrWhiteSpace(connectionString));

        // Configure the EF Core database context.
        var options = new DbContextOptionsBuilder<FamilyTreeDbContext>()
            .UseNpgsql(
                connectionString!,
                npgsqlOptions => {
                    npgsqlOptions.MapEnum<GenderEnum>("gender");
                    npgsqlOptions.MapEnum<ParentChildType>("parent_child_type");
                })
            .Options;

        await using var context = new FamilyTreeDbContext(options);

        // Arrange: find the starting person in PostgreSQL.
        var startingPerson = await context.FamilyMembers
            .SingleOrDefaultAsync(m =>
                m.FirstName == "John Fitzgerald" &&
                m.LastName == "Kennedy");

        Assert.NotNull(startingPerson);

        var familyTreeId = startingPerson.FamilyTreeId;

        // Act: load the family graph.
        var loader = new FamilyRelationsDataLoader(context);

        var familyGraph = await loader.LoadFamilyGraphAsync(
            familyTreeId,
            startingPerson.Id);

        Assert.NotNull(familyGraph);

        // Act: calculate the family relationships.
        var identifier = new FamilyRelationsIdentifier();

        var relationships = identifier.Tree(familyGraph);

        // Assert: verify the results.
        Assert.Equal(
            relationships.Count,
            relationships.Select(r => r.Person.Id).Distinct().Count());

        AssertRelationship(
            relationships,
            startingPerson.Id,
            "Starting point");

        AssertRelationship(
            relationships,
            "Joseph Patrick",
            "Kennedy",
            "Father");

        AssertRelationship(
            relationships,
            "Rose Elizabeth Fitzgerald",
            "Kennedy",
            "Mother");

        AssertRelationship(
            relationships,
            "Jacqueline Lee Bouvier",
            "Kennedy",
            "Wife");

        AssertRelationship(
            relationships,
            "Caroline Bouvier",
            "Kennedy",
            "Daughter");

        AssertRelationship(
            relationships,
            "Robert Francis",
            "Kennedy",
            "Brother");

        // Verify that the algorithm reset the Visited flags.
        Assert.All(
            relationships,
            relationship =>
                Assert.False(relationship.Person.Visited));
    }

    [Fact]
    public async Task FamilyRelationsAlgorithm_CanRunRepeatedlyOnSameGraph() {
        // Arrange
        var applicationDirectory = FindApplicationDirectory();

        var configuration = new ConfigurationBuilder()
            .SetBasePath(applicationDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .AddEnvironmentVariables()
            .Build();

        var connectionString =
            configuration.GetConnectionString("DefaultConnection");

        Assert.False(string.IsNullOrWhiteSpace(connectionString));

        var options = new DbContextOptionsBuilder<FamilyTreeDbContext>()
            .UseNpgsql(
                connectionString!,
                npgsqlOptions => {
                    npgsqlOptions.MapEnum<GenderEnum>("gender");
                    npgsqlOptions.MapEnum<ParentChildType>("parent_child_type");
                })
            .Options;

        await using var context = new FamilyTreeDbContext(options);

        var startingPerson = await context.FamilyMembers
            .SingleAsync(m =>
                m.FirstName == "John Fitzgerald" &&
                m.LastName == "Kennedy");

        var loader = new FamilyRelationsDataLoader(context);

        var familyGraph = await loader.LoadFamilyGraphAsync(
            startingPerson.FamilyTreeId,
            startingPerson.Id);

        Assert.NotNull(familyGraph);

        var identifier = new FamilyRelationsIdentifier();

        // Act
        var firstResults = identifier.Tree(familyGraph);
        var secondResults = identifier.Tree(familyGraph);

        // Assert
        Assert.Equal(firstResults.Count, secondResults.Count);

        Assert.Equal(
            firstResults.Select(r => (r.Person.Id, r.Lineage, r.Relationship)),
            secondResults.Select(r => (r.Person.Id, r.Lineage, r.Relationship)));

        Assert.All(
            secondResults,
            result => Assert.False(result.Person.Visited));
    }
    private static void AssertRelationship(
        IReadOnlyList<FamilyRelationshipResult> relationships,
        long personId,
        string expectedRelationship) {
        var result = Assert.Single(
            relationships,
            r => r.Person.Id == personId);

        Assert.Equal(expectedRelationship, result.Relationship);
    }

    private static void AssertRelationship(
        IReadOnlyList<FamilyRelationshipResult> relationships,
        string firstName,
        string lastName,
        string expectedRelationship) {
        var result = Assert.Single(
            relationships,
            r => r.Person.FirstName == firstName &&
                r.Person.LastName == lastName);

        Assert.Equal(expectedRelationship, result.Relationship);
    }

    private static string FindApplicationDirectory() {
        var startingDirectories = new[]
        {
            AppContext.BaseDirectory,
            Directory.GetCurrentDirectory()
        };

        foreach (var startingDirectory in startingDirectories) {
            var directory = new DirectoryInfo(startingDirectory);

            while (directory != null) {
                if (File.Exists(
                    Path.Combine(
                        directory.FullName,
                        "LafadaluFamilyTree.csproj"))) {
                    return directory.FullName;
                }

                directory = directory.Parent;
            }
        }

        throw new DirectoryNotFoundException(
            "Could not locate LafadaluFamilyTree.csproj.");
    }
}

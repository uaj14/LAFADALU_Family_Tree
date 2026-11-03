
using LafadaluFamilyTree.Data;
using LafadaluFamilyTree.Models;
using LAFADALU.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace LAFADALU.Tests.Integration;

public class FamilyRelationsIdentifierTests {
    [Fact]
    public async Task Tree_WhenTraversalThrows_ResetsVisitedFlags() {
        // Arrange
        await using var context = await CreateDbContextAsync();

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

        // Remove existing relationships to make exception
        // generation deterministic.
        familyGraph.Parents.Clear();
        familyGraph.Children.Clear();

        // Introduce an invalid child relationship.
        familyGraph.Children.Add(null!);

        // Act
        Assert.Throws<NullReferenceException>(
            () => identifier.Tree(familyGraph));

        // Assert
        Assert.False(familyGraph.Visited);
    }

    [Fact]
    public async Task Tree_IdentifiesPaternalGrandparents() {
        // Arrange
        await using var context = await CreateDbContextAsync();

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
        var results = identifier.Tree(familyGraph);

        // Assert
        AssertRelationship(
            results,
            "Patrick Joseph",
            "Kennedy",
            "Paternal Grandfather",
            120);

        AssertRelationship(
            results,
            "Mary Augusta",
            "Hickey",
            "Paternal Grandmother",
            120);
    }

    [Fact]
    public async Task Tree_IdentifiesMaternalGrandparents() {
        // Arrange
        await using var context = await CreateDbContextAsync();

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
        var relationships = identifier.Tree(familyGraph);

        // Assert
        AssertRelationship(
            relationships,
            "Thomas",
            "Fitzgerald",
            "Maternal Grandfather",
            220);

        AssertRelationship(
            relationships,
            "Mary Josephine",
            "Hannon",
            "Maternal Grandmother",
            220);
    }

    private static void AssertRelationship(
        IReadOnlyList<FamilyRelationshipResult> relationships,
        string firstName,
        string lastName,
        string expectedRelationship,
        int expectedLineage) {
        var result = Assert.Single(
            relationships,
            r => r.Person.FirstName == firstName &&
                r.Person.LastName == lastName);

        Assert.Equal(expectedRelationship, result.Relationship);
        Assert.Equal(expectedLineage, result.Lineage);
    }
    private static async Task<FamilyTreeDbContext> CreateDbContextAsync() {
        var directory = FindApplicationDirectory();

        var configuration = new ConfigurationBuilder()
            .SetBasePath(directory)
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

        return new FamilyTreeDbContext(options);
    }

    private static string FindApplicationDirectory() {
        var directories = new[]
        {
            AppContext.BaseDirectory,
            Directory.GetCurrentDirectory()
        };

        foreach (var startingDirectory in directories) {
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

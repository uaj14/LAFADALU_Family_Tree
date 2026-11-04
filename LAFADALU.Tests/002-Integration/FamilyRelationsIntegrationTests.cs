using LafadaluFamilyTree.Data;
using LafadaluFamilyTree.Models;
using LAFADALU.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace LAFADALU.Tests.Integration;

public class FamilyRelationsIntegrationTests {
    private const long FamilyTreeId = 2; private const string StartingPersonFirstName = "G3-1-M"; private const string StartingPersonLastName = "Synthetic Test";
    private static async Task<FamilyTreeDbContext> CreateDbContextAsync() {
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

        return new FamilyTreeDbContext(options);
    }

    private static async Task<FamilyMember> GetStartingPersonAsync(
        FamilyTreeDbContext context) {
        return await context.FamilyMembers.SingleAsync(m =>
            m.FamilyTreeId == FamilyTreeId &&
            m.FirstName == StartingPersonFirstName &&
            m.LastName == StartingPersonLastName);
    }

    [Fact]
    public async Task FamilyRelationsAlgorithm_WorksWithPostgreSql() {
        await using var context = await CreateDbContextAsync();

        var startingPerson = await GetStartingPersonAsync(context);

        Assert.Equal(GenderEnum.Male, startingPerson.Gender);

        var loader = new FamilyRelationsDataLoader(context);

        var familyGraph = await loader.LoadFamilyGraphAsync(
            startingPerson.FamilyTreeId,
            startingPerson.Id);

        Assert.NotNull(familyGraph);

        var identifier = new FamilyRelationsIdentifier();

        var relationships = identifier.Tree(familyGraph);

        Assert.Equal(
            relationships.Count,
            relationships.Select(r => r.Person.Id).Distinct().Count());

        AssertRelationship(
            relationships,
            startingPerson.Id,
            "Starting point");

        AssertRelationship(
            relationships,
            "G3-2-F-Spouse",
            "Synthetic Test",
            "Wife");

        AssertRelationship(
            relationships,
            "G2-1-M",
            "Synthetic Test",
            "Father");

        AssertRelationship(
            relationships,
            "G2-2-F-Spouse",
            "Synthetic Test",
            "Mother");

        AssertRelationship(
            relationships,
            "G4-1-M",
            "Synthetic Test",
            "Son");

        AssertRelationship(
            relationships,
            "G4-3-F",
            "Synthetic Test",
            "Daughter");

        AssertRelationship(
            relationships,
            "G3-3-F",
            "Synthetic Test",
            "Sister");

        Assert.All(
            relationships,
            relationship =>
                Assert.False(relationship.Person.Visited));
    }

    [Fact]
    public async Task FamilyRelationsAlgorithm_CanRunRepeatedlyOnSameGraph() {
        await using var context = await CreateDbContextAsync();

        var startingPerson = await GetStartingPersonAsync(context);

        var loader = new FamilyRelationsDataLoader(context);

        var familyGraph = await loader.LoadFamilyGraphAsync(
            startingPerson.FamilyTreeId,
            startingPerson.Id);

        Assert.NotNull(familyGraph);

        var identifier = new FamilyRelationsIdentifier();

        var firstResults = identifier.Tree(familyGraph);
        var secondResults = identifier.Tree(familyGraph);

        Assert.Equal(firstResults.Count, secondResults.Count);

        Assert.Equal(
            firstResults.Select(r => (
                r.Person.Id,
                r.Lineage,
                r.Relationship)),
            secondResults.Select(r => (
                r.Person.Id,
                r.Lineage,
                r.Relationship)));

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
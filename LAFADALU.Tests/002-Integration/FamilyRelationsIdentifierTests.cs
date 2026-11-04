
using LafadaluFamilyTree.Data;
using LafadaluFamilyTree.Models;
using LAFADALU.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace LAFADALU.Tests.Integration;

public class FamilyRelationsIdentifierTests {

    private const long TestFamilyTreeId = 2;

    private const string StartingPersonFirstName = "G3-1-M";
    private const string StartingPersonLastName = "Synthetic Test";

    [Fact]
    public async Task Tree_WhenTraversalThrows_ResetsVisitedFlags() {
        await using var context = await CreateDbContextAsync();

        var startingPerson = await context.FamilyMembers
            .SingleAsync(m =>
                m.FamilyTreeId == TestFamilyTreeId &&
                m.FirstName == StartingPersonFirstName &&
                m.LastName == StartingPersonLastName);

        var loader = new FamilyRelationsDataLoader(context);

        var startingMember = await loader.LoadFamilyGraphAsync(
            startingPerson.FamilyTreeId,
            startingPerson.Id);

        Assert.NotNull(startingMember);

        var identifier = new FamilyRelationsIdentifier();

        var originalChildren = startingMember.Children.ToList();

        startingMember.Children.Clear();
        startingMember.Children.Add(null!);

        Assert.Throws<NullReferenceException>(
            () => identifier.Tree(startingMember));

        Assert.False(startingMember.Visited);

        startingMember.Children.Clear();

        foreach (var child in originalChildren) {
            startingMember.Children.Add(child);
        }
    }

    [Fact]
    public async Task Tree_IdentifiesParents() {
        var results = await GetRelationshipsAsync();

        AssertRelationship(results,
            "G2-1-M", "Father", 110);

        AssertRelationship(results,
            "G2-2-F-Spouse", "Mother", 210);
    }

    [Fact]
    public async Task Tree_IdentifiesPaternalGrandparents() {
        var results = await GetRelationshipsAsync();

        AssertRelationship(results,
            "G1-1-M",
            "Paternal Grandfather", 120);

        AssertRelationship(results,
            "G1-2-F-Spouse",
            "Paternal Grandmother", 120);
    }

    [Fact]
    public async Task Tree_IdentifiesBrothersAndSisters() {
        var results = await GetRelationshipsAsync();

        AssertRelationship(results,
            "G3-3-F", "Sister", 111);
    }

    [Fact]
    public async Task Tree_IdentifiesSonsAndDaughters() {
        var results = await GetRelationshipsAsync();

        AssertRelationship(results,
            "G4-1-M", "Son", 1);

        AssertRelationship(results,
            "G4-3-F", "Daughter", 1);
    }

    [Fact]
    public async Task Tree_IdentifiesGrandsonsAndGranddaughters() {
        var results = await GetRelationshipsAsync();

        AssertRelationship(results,
            "G5-1-M", "Grandson", 2);

        AssertRelationship(results,
            "G5-3-F", "Granddaughter", 2);
    }

    [Fact]
    public async Task Tree_IdentifiesPaternalAuntsAndUncles() {
        var results = await GetRelationshipsAsync();

        AssertRelationship(results,
            "G2-3-F", "Paternal Aunt", 121);

        AssertRelationship(results,
            "G2-4-M-Spouse", "Paternal Uncle-in-law", 1121);
    }

    [Fact]
    public async Task Tree_IdentifiesPaternalCousins() {
        var results = await GetRelationshipsAsync();

        AssertRelationship(results,
            "G3-5-M", "Paternal Cousin", 122);

        AssertRelationship(results,
            "G3-7-F", "Paternal Cousin", 122);
    }

    [Fact]
    public async Task Tree_IdentifiesMaternalCousins() {
        var results = await GetRelationshipsAsync(
            "G3-5-M",
            "Synthetic Test");

        AssertRelationship(results,
            "G3-1-M", "Synthetic Test",
            "Maternal Cousin", 222);

        AssertRelationship(results,
            "G3-3-F", "Synthetic Test",
            "Maternal Cousin", 222);
    }

    [Fact]
    public async Task Tree_IdentifiesNiecesAndNephews() {
        var results = await GetRelationshipsAsync();

        AssertRelationship(results,
            "G4-5-M", "Nephew", 112);

        AssertRelationship(results,
            "G4-7-F", "Niece", 112);
    }

    [Fact]
    public async Task Tree_IdentifiesGrandniecesAndGrandnephews() {
        var results = await GetRelationshipsAsync();

        AssertRelationship(results,
            "G5-9-M", "Grandnephew", 113);

        AssertRelationship(results,
            "G5-11-F", "Grandniece", 113);

        AssertRelationship(results,
            "G5-13-M", "Grandnephew", 113);

        AssertRelationship(results,
            "G5-15-F", "Grandniece", 113);
    }

    [Fact]
    public async Task Tree_IdentifiesHusband() {
        var results = await GetRelationshipsAsync(
            "G3-2-F-Spouse",
            "Synthetic Test");

        AssertRelationship(results,
            "G3-1-M", "Synthetic Test",
            "Husband", 1000);
    }

    [Fact]
    public async Task Tree_IdentifiesWife() {
        var results = await GetRelationshipsAsync(
            "G3-1-M",
            "Synthetic Test");

        AssertRelationship(results,
            "G3-2-F-Spouse", "Synthetic Test",
            "Wife", 1000);
    }

    private static async Task<IReadOnlyList<FamilyRelationshipResult>> GetRelationshipsAsync() {
        await using var context = await CreateDbContextAsync();

        var startingPerson = await context.FamilyMembers
            .SingleAsync(m =>
                m.FamilyTreeId == TestFamilyTreeId &&
                m.FirstName == StartingPersonFirstName &&
                m.LastName == StartingPersonLastName);

        var loader = new FamilyRelationsDataLoader(context);

        var startingMember = await loader.LoadFamilyGraphAsync(
            startingPerson.FamilyTreeId,
            startingPerson.Id);

        Assert.NotNull(startingMember);

        var identifier = new FamilyRelationsIdentifier();

        return identifier.Tree(startingMember);
    }

    private static async Task<IReadOnlyList<FamilyRelationshipResult>> GetRelationshipsAsync(
            string firstName,
            string lastName) {
        await using var context = await CreateDbContextAsync();

        var startingPerson = await context.FamilyMembers
            .SingleAsync(m =>
                m.FirstName == firstName &&
                m.LastName == lastName);

        var loader = new FamilyRelationsDataLoader(context);

        var startingMember = await loader.LoadFamilyGraphAsync(
            startingPerson.FamilyTreeId,
            startingPerson.Id);

        Assert.NotNull(startingMember);

        var identifier = new FamilyRelationsIdentifier();

        return identifier.Tree(startingMember);
    }

    private static void AssertRelationship(IReadOnlyList<FamilyRelationshipResult> relationships,
        string firstName,
        string expectedRelationship,
        int expectedLineage) {

        var result = Assert.Single(
            relationships,
            r => r.Person.FirstName == firstName &&
                 r.Person.LastName == StartingPersonLastName);

        Assert.Equal(expectedRelationship, result.Relationship);

        Assert.Equal(expectedLineage, result.Lineage);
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

    private static async Task<FamilyTreeDbContext>
        CreateDbContextAsync() {

        var directory = FindApplicationDirectory();

        var configuration = new ConfigurationBuilder()
            .SetBasePath(directory)
            .AddJsonFile("appsettings.json", optional: false)
            .AddEnvironmentVariables()
            .Build();

        var connectionString =
            configuration.GetConnectionString("DefaultConnection");

        Assert.False(
            string.IsNullOrWhiteSpace(connectionString));

        var options =
            new DbContextOptionsBuilder<FamilyTreeDbContext>()
                .UseNpgsql(
                    connectionString!,
                    npgsqlOptions => {
                        npgsqlOptions.MapEnum<GenderEnum>("gender");

                        npgsqlOptions.MapEnum<ParentChildType>(
                            "parent_child_type");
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

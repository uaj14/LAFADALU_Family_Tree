
using LafadaluFamilyTree.Data;
using LafadaluFamilyTree.Models;
using LAFADALU.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace LAFADALU.Tests.Integration;

public class FamilyRelationsDataLoaderTests {
    private const string StartingPersonFirstName = "John Fitzgerald";
    private const string StartingPersonLastName = "Kennedy";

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

    [Fact]
    public async Task LoadFamilyGraph_ExistingStartingPerson_ReturnsStartingPerson() {
        // Arrange
        await using var context = await CreateDbContextAsync();

        var startingPerson = await context.FamilyMembers
            .SingleAsync(m =>
                m.FirstName == StartingPersonFirstName &&
                m.LastName == StartingPersonLastName);

        var loader = new FamilyRelationsDataLoader(context);

        // Act
        var result = await loader.LoadFamilyGraphAsync(
            startingPerson.FamilyTreeId,
            startingPerson.Id);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(startingPerson.Id, result.Id);
        Assert.Equal(startingPerson.FamilyTreeId, result.FamilyTreeId);
    }

    [Fact]
    public async Task LoadFamilyGraph_NonexistentStartingPerson_ReturnsNull() {
        // Arrange
        await using var context = await CreateDbContextAsync();

        var loader = new FamilyRelationsDataLoader(context);

        // Act
        var result = await loader.LoadFamilyGraphAsync(
            familyTreeId: 1,
            startingPersonId: -1);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task LoadFamilyGraph_StartingPersonFromAnotherTree_ReturnsNull() {
        // Arrange
        await using var context = await CreateDbContextAsync();

        var startingPerson = await context.FamilyMembers
            .SingleAsync(m =>
                m.FirstName == StartingPersonFirstName &&
                m.LastName == StartingPersonLastName);

        var loader = new FamilyRelationsDataLoader(context);

        // Act
        var result = await loader.LoadFamilyGraphAsync(
            familyTreeId: startingPerson.FamilyTreeId + 1,
            startingPersonId: startingPerson.Id);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task LoadFamilyGraph_ConnectsParentChildNavigationProperties() {
        // Arrange
        await using var context = await CreateDbContextAsync();

        var startingPerson = await context.FamilyMembers
            .SingleAsync(m =>
                m.FirstName == StartingPersonFirstName &&
                m.LastName == StartingPersonLastName);

        var loader = new FamilyRelationsDataLoader(context);

        // Act
        var result = await loader.LoadFamilyGraphAsync(
            startingPerson.FamilyTreeId,
            startingPerson.Id);

        // Assert
        Assert.NotNull(result);

        // The starting person's parents should reference the starting person
        // as their child.
        Assert.NotEmpty(result.Parents);

        foreach (var parentRelation in result.Parents) {
            Assert.Same(result, parentRelation.Child);
            Assert.NotNull(parentRelation.Parent);

            Assert.Contains(
                parentRelation,
                parentRelation.Parent.Children);
        }

        // The starting person's children should reference the starting person
        // as their parent.
        foreach (var childRelation in result.Children) {
            Assert.Same(result, childRelation.Parent);
            Assert.NotNull(childRelation.Child);

            Assert.Contains(
                childRelation,
                childRelation.Child.Parents);
        }
    }

    [Fact]
    public async Task LoadFamilyGraph_ConnectsMarriageNavigationProperties() {
        // Arrange
        await using var context = await CreateDbContextAsync();

        var startingPerson = await context.FamilyMembers
            .SingleAsync(m =>
                m.FirstName == StartingPersonFirstName &&
                m.LastName == StartingPersonLastName);

        var loader = new FamilyRelationsDataLoader(context);

        // Act
        var result = await loader.LoadFamilyGraphAsync(
            startingPerson.FamilyTreeId,
            startingPerson.Id);

        // Assert
        Assert.NotNull(result);

        // Verify marriages where the starting person is spouse 1.
        foreach (var marriage in result.MarriageSpouse1s) {
            Assert.Same(result, marriage.Spouse1);
            Assert.NotNull(marriage.Spouse2);

            Assert.Contains(
                marriage,
                marriage.Spouse2.MarriageSpouse2s);
        }

        // Verify marriages where the starting person is spouse 2.
        foreach (var marriage in result.MarriageSpouse2s) {
            Assert.Same(result, marriage.Spouse2);
            Assert.NotNull(marriage.Spouse1);

            Assert.Contains(
                marriage,
                marriage.Spouse1.MarriageSpouse1s);
        }

        // Verify that at least one current marriage was loaded.
        Assert.NotEmpty(
            result.MarriageSpouse1s.Concat(result.MarriageSpouse2s));
    }

    [Fact]
    public async Task LoadFamilyGraph_ExcludesDivorcedMarriages() {
        // Arrange
        await using var context = await CreateDbContextAsync();

        var startingPerson = await context.FamilyMembers
            .SingleAsync(m =>
                m.FirstName == StartingPersonFirstName &&
                m.LastName == StartingPersonLastName);

        var loader = new FamilyRelationsDataLoader(context);

        // Act
        var result = await loader.LoadFamilyGraphAsync(
            startingPerson.FamilyTreeId,
            startingPerson.Id);

        // Assert
        Assert.NotNull(result);

        var marriages = result.MarriageSpouse1s
            .Concat(result.MarriageSpouse2s);

        Assert.All(
            marriages,
            marriage => Assert.Null(marriage.DateDivorced));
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

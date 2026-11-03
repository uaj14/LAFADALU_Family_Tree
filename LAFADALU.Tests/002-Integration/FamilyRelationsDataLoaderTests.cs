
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

    [Fact]
    public async Task LoadFamilyGraph_AllParentChildRelationshipsBelongToRequestedTree() {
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

        var allMembers = result.Parents
            .Select(r => r.Parent)
            .Concat(result.Children.Select(r => r.Child))
            .ToList();

        foreach (var member in allMembers) {
            Assert.Equal(startingPerson.FamilyTreeId, member.FamilyTreeId);
        }

        foreach (var relationship in result.Parents.Concat(result.Children)) {
            Assert.Equal(
                startingPerson.FamilyTreeId,
                relationship.FamilyTreeId);
        }
    }


    [Fact]
    public async Task LoadFamilyGraph_AllMarriagesBelongToRequestedTree() {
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
            .Concat(result.MarriageSpouse2s)
            .ToList();

        Assert.NotEmpty(marriages);

        foreach (var marriage in marriages) {
            Assert.Equal(
                startingPerson.FamilyTreeId,
                marriage.FamilyTreeId);

            Assert.Equal(
                startingPerson.FamilyTreeId,
                marriage.Spouse1.FamilyTreeId);

            Assert.Equal(
                startingPerson.FamilyTreeId,
                marriage.Spouse2.FamilyTreeId);
        }
    }

    [Fact]
    public async Task LoadFamilyGraph_RepeatedCalls_ReturnIndependentGraphs() {
        // Arrange
        await using var context = await CreateDbContextAsync();

        var startingPerson = await context.FamilyMembers
            .SingleAsync(m =>
                m.FirstName == StartingPersonFirstName &&
                m.LastName == StartingPersonLastName);

        var loader = new FamilyRelationsDataLoader(context);

        // Act
        var firstResult = await loader.LoadFamilyGraphAsync(
            startingPerson.FamilyTreeId,
            startingPerson.Id);

        var secondResult = await loader.LoadFamilyGraphAsync(
            startingPerson.FamilyTreeId,
            startingPerson.Id);

        // Assert
        Assert.NotNull(firstResult);
        Assert.NotNull(secondResult);

        Assert.Equal(firstResult.Id, secondResult.Id);

        // AsNoTracking should produce separate entity instances.
        Assert.NotSame(firstResult, secondResult);

        // Navigation collections should also be independent.
        Assert.NotSame(firstResult.Parents, secondResult.Parents);
        Assert.NotSame(firstResult.Children, secondResult.Children);

        Assert.NotSame(
            firstResult.MarriageSpouse1s,
            secondResult.MarriageSpouse1s);

        Assert.NotSame(
            firstResult.MarriageSpouse2s,
            secondResult.MarriageSpouse2s);
    }

    [Fact]
    public async Task LoadFamilyGraph_EmptyFamilyTree_ReturnsNull() {
        // Arrange
        await using var context = await CreateDbContextAsync();

        var loader = new FamilyRelationsDataLoader(context);

        // Act
        var result = await loader.LoadFamilyGraphAsync(
            familyTreeId: long.MaxValue,
            startingPersonId: long.MaxValue);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task LoadFamilyGraph_EntireConnectedGraph_HasConsistentRelationships() {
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

        var visited = new HashSet<long>();
        var queue = new Queue<FamilyMember>();

        queue.Enqueue(result);
        visited.Add(result.Id);

        while (queue.Count > 0) {
            var member = queue.Dequeue();

            // Every connected member must belong to the requested tree.
            Assert.Equal(
                startingPerson.FamilyTreeId,
                member.FamilyTreeId);

            // Verify parent relationships.
            foreach (var relationship in member.Parents) {
                Assert.Equal(
                    startingPerson.FamilyTreeId,
                    relationship.FamilyTreeId);

                Assert.Same(member, relationship.Child);
                Assert.NotNull(relationship.Parent);

                Assert.Contains(
                    relationship,
                    relationship.Parent.Children);

                if (visited.Add(relationship.Parent.Id)) {
                    queue.Enqueue(relationship.Parent);
                }
            }

            // Verify child relationships.
            foreach (var relationship in member.Children) {
                Assert.Equal(
                    startingPerson.FamilyTreeId,
                    relationship.FamilyTreeId);

                Assert.Same(member, relationship.Parent);
                Assert.NotNull(relationship.Child);

                Assert.Contains(
                    relationship,
                    relationship.Child.Parents);

                if (visited.Add(relationship.Child.Id)) {
                    queue.Enqueue(relationship.Child);
                }
            }

            // Verify marriages where this member is spouse 1.
            foreach (var marriage in member.MarriageSpouse1s) {
                Assert.Equal(
                    startingPerson.FamilyTreeId,
                    marriage.FamilyTreeId);

                Assert.Same(member, marriage.Spouse1);
                Assert.NotNull(marriage.Spouse2);

                Assert.Contains(
                    marriage,
                    marriage.Spouse2.MarriageSpouse2s);

                if (visited.Add(marriage.Spouse2.Id)) {
                    queue.Enqueue(marriage.Spouse2);
                }
            }

            // Verify marriages where this member is spouse 2.
            foreach (var marriage in member.MarriageSpouse2s) {
                Assert.Equal(
                    startingPerson.FamilyTreeId,
                    marriage.FamilyTreeId);

                Assert.Same(member, marriage.Spouse2);
                Assert.NotNull(marriage.Spouse1);

                Assert.Contains(
                    marriage,
                    marriage.Spouse1.MarriageSpouse1s);

                if (visited.Add(marriage.Spouse1.Id)) {
                    queue.Enqueue(marriage.Spouse1);
                }
            }
        }

        // Ensure that the test actually traversed beyond the starting person.
        Assert.True(
            visited.Count > 1,
            "The family graph should contain more than the starting person.");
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

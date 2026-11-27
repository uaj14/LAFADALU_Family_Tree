using LafadaluFamilyTree.Data;
using LafadaluFamilyTree.Models;
using LAFADALU.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace LAFADALU.Tests.Integration;

/// <summary>
/// Contains integration tests for the FamilyRelationsDataLoader service.
///
/// These tests verify that family graphs are correctly loaded from the
/// PostgreSQL database, including starting-person retrieval, parent-child
/// relationships, marriage relationships, and family-tree isolation.
///
/// The tests use the synthetic family dataset stored in family tree 2,
/// with G3-1-M serving as the designated starting person.
/// </summary>
public class FamilyRelationsDataLoaderTests {
    private const string StartingPersonFirstName = "G3-1-M";
    private const string StartingPersonLastName = "Synthetic Test";
    private const long FamilyTreeId = 2;

    /// <summary>
    /// Creates and configures an Entity Framework Core database context
    /// for integration testing using the application's PostgreSQL database.
    /// </summary>
    /// <returns>
    /// A configured FamilyTreeDbContext instance.
    /// </returns>
    /// <remarks>
    /// The application directory is located dynamically so that the test
    /// project can access the application's appsettings.json file.
    ///
    /// Database configuration is loaded from appsettings.json and
    /// environment variables.
    ///
    /// PostgreSQL enum mappings are registered for the gender and
    /// parent-child relationship types.
    /// </remarks>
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
                    npgsqlOptions.MapEnum<MemberVisibility>("member_visibility");
                })
            .Options;

        return new FamilyTreeDbContext(options);
    }

    /// <summary>
    /// Retrieves the designated starting person from the synthetic
    /// family tree used by the integration tests.
    /// </summary>
    /// <param name="context">
    /// The database context used to query family members.
    /// </param>
    /// <returns>
    /// The FamilyMember entity representing G3-1-M from family tree 2.
    /// </returns>
    /// <remarks>
    /// The starting person is identified using the configured first name,
    /// last name, and family tree ID.
    /// </remarks>
    private static async Task<FamilyMember> GetStartingPersonAsync(
        FamilyTreeDbContext context) {
        return await context.FamilyMembers.SingleAsync(m =>
            m.FamilyTreeId == FamilyTreeId &&
            m.FirstName == StartingPersonFirstName &&
            m.LastName == StartingPersonLastName);
    }

    /// <summary>
    /// Verifies that an existing starting person can be successfully
    /// loaded from the requested family tree.
    /// </summary>
    /// <remarks>
    /// The test confirms that the returned family member is not null
    /// and that its database ID and family tree ID match the original
    /// starting person retrieved from the database.
    /// </remarks>
    [Fact]
    public async Task LoadFamilyGraph_ExistingStartingPerson_ReturnsStartingPerson() {
        await using var context = await CreateDbContextAsync();

        var startingPerson = await GetStartingPersonAsync(context);
        var loader = new FamilyRelationsDataLoader(context);

        var result = await loader.LoadFamilyGraphAsync(
            startingPerson.FamilyTreeId,
            startingPerson.Id);

        Assert.NotNull(result);
        Assert.Equal(startingPerson.Id, result.Id);
        Assert.Equal(startingPerson.FamilyTreeId, result.FamilyTreeId);
    }

    /// <summary>
    /// Verifies that the graph loader returns null when the requested
    /// starting person does not exist in the database.
    /// </summary>
    /// <remarks>
    /// The test supplies a nonexistent member ID while using the valid
    /// synthetic family tree ID.
    ///
    /// The expected result is null because no matching starting person
    /// can be found in the requested family tree.
    /// </remarks>
    [Fact]
    public async Task LoadFamilyGraph_NonexistentStartingPerson_ReturnsNull() {
        await using var context = await CreateDbContextAsync();

        var loader = new FamilyRelationsDataLoader(context);

        var result = await loader.LoadFamilyGraphAsync(
            familyTreeId: FamilyTreeId,
            startingPersonId: -1);

        Assert.Null(result);
    }

    /// <summary>
    /// Verifies that a starting person cannot be loaded using an
    /// incorrect family tree ID.
    /// </summary>
    /// <remarks>
    /// The test retrieves a valid member from family tree 2 but attempts
    /// to load that member using a different family tree ID.
    ///
    /// The loader should return null because the requested member does
    /// not belong to the specified family tree.
    /// </remarks>
    [Fact]
    public async Task LoadFamilyGraph_StartingPersonFromAnotherTree_ReturnsNull() {
        await using var context = await CreateDbContextAsync();

        var startingPerson = await GetStartingPersonAsync(context);
        var loader = new FamilyRelationsDataLoader(context);

        var result = await loader.LoadFamilyGraphAsync(
            familyTreeId: FamilyTreeId + 1,
            startingPersonId: startingPerson.Id);

        Assert.Null(result);
    }

    /// <summary>
    /// Verifies that parent-child relationships are correctly connected
    /// in both directions within the loaded family graph.
    /// </summary>
    /// <remarks>
    /// The test checks that:
    ///
    /// - The starting person has two parent relationships.
    /// - The starting person has two child relationships.
    /// - Each parent relationship references the starting person
    ///   as its child.
    /// - Each child relationship references the starting person
    ///   as its parent.
    /// - The corresponding inverse navigation collections contain
    ///   the same relationship instances.
    ///
    /// These assertions verify that the in-memory navigation properties
    /// are connected consistently after loading the family graph.
    /// </remarks>
    [Fact]
    public async Task LoadFamilyGraph_ConnectsParentChildNavigationProperties() {
        await using var context = await CreateDbContextAsync();

        var startingPerson = await GetStartingPersonAsync(context);
        var loader = new FamilyRelationsDataLoader(context);

        var result = await loader.LoadFamilyGraphAsync(
            startingPerson.FamilyTreeId,
            startingPerson.Id);

        Assert.NotNull(result);
        Assert.Equal(2, result.Parents.Count);
        Assert.Equal(2, result.Children.Count);

        foreach (var parentRelation in result.Parents) {
            Assert.Same(result, parentRelation.Child);
            Assert.NotNull(parentRelation.Parent);

            Assert.Contains(
                parentRelation,
                parentRelation.Parent.Children);
        }

        foreach (var childRelation in result.Children) {
            Assert.Same(result, childRelation.Parent);
            Assert.NotNull(childRelation.Child);

            Assert.Contains(
                childRelation,
                childRelation.Child.Parents);
        }
    }

    /// <summary>
    /// Verifies that marriage relationships are correctly connected
    /// in both directions through the spouse navigation properties.
    /// </summary>
    /// <remarks>
    /// The test checks both marriage navigation collections:
    ///
    /// - MarriageSpouse1s references the starting person as Spouse1.
    /// - MarriageSpouse2s references the starting person as Spouse2.
    /// - Each marriage has a corresponding inverse navigation entry
    ///   on the other spouse.
    /// - At least one marriage relationship exists.
    ///
    /// These checks help ensure that marriage relationships can be
    /// traversed from either spouse in the loaded family graph.
    /// </remarks>
    [Fact]
    public async Task LoadFamilyGraph_ConnectsMarriageNavigationProperties() {
        await using var context = await CreateDbContextAsync();

        var startingPerson = await GetStartingPersonAsync(context);
        var loader = new FamilyRelationsDataLoader(context);

        var result = await loader.LoadFamilyGraphAsync(
            startingPerson.FamilyTreeId,
            startingPerson.Id);

        Assert.NotNull(result);

        foreach (var marriage in result.MarriageSpouse1s) {
            Assert.Same(result, marriage.Spouse1);
            Assert.NotNull(marriage.Spouse2);

            Assert.Contains(
                marriage,
                marriage.Spouse2.MarriageSpouse2s);
        }

        foreach (var marriage in result.MarriageSpouse2s) {
            Assert.Same(result, marriage.Spouse2);
            Assert.NotNull(marriage.Spouse1);

            Assert.Contains(
                marriage,
                marriage.Spouse1.MarriageSpouse1s);
        }

        Assert.NotEmpty(
            result.MarriageSpouse1s.Concat(result.MarriageSpouse2s));
    }

    /// <summary>
    /// Verifies that divorced marriages are excluded from the loaded
    /// family graph.
    /// </summary>
    /// <remarks>
    /// The test examines all marriage relationships connected to the
    /// starting person and confirms that their DateDivorced property
    /// is null.
    ///
    /// This verifies that the loader returns only marriages considered
    /// current under the application's filtering rules.
    /// </remarks>
    [Fact]
    public async Task LoadFamilyGraph_ExcludesDivorcedMarriages() {
        await using var context = await CreateDbContextAsync();

        var startingPerson = await GetStartingPersonAsync(context);
        var loader = new FamilyRelationsDataLoader(context);

        var result = await loader.LoadFamilyGraphAsync(
            startingPerson.FamilyTreeId,
            startingPerson.Id);

        Assert.NotNull(result);

        var marriages = result.MarriageSpouse1s
            .Concat(result.MarriageSpouse2s);

        Assert.All(
            marriages,
            marriage => Assert.Null(marriage.DateDivorced));
    }

    /// <summary>
    /// Verifies that all loaded parent-child relationships and their
    /// connected family members belong to the requested family tree.
    /// </summary>
    /// <remarks>
    /// The test checks both the family tree ID of the connected members
    /// and the family tree ID stored on each parent-child relationship.
    ///
    /// This helps verify that relationships from other family trees
    /// are not included in the loaded graph.
    /// </remarks>
    [Fact]
    public async Task LoadFamilyGraph_AllParentChildRelationshipsBelongToRequestedTree() {
        await using var context = await CreateDbContextAsync();

        var startingPerson = await GetStartingPersonAsync(context);
        var loader = new FamilyRelationsDataLoader(context);

        var result = await loader.LoadFamilyGraphAsync(
            startingPerson.FamilyTreeId,
            startingPerson.Id);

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

    /// <summary>
    /// Verifies that all loaded marriage relationships and their
    /// associated spouses belong to the requested family tree.
    /// </summary>
    /// <remarks>
    /// The test retrieves the starting person from the synthetic family
    /// dataset and loads the associated family graph.
    ///
    /// It combines the marriage relationships from both spouse
    /// navigation collections into a single list.
    ///
    /// The test verifies that:
    ///
    /// - At least one marriage relationship exists.
    /// - Every marriage belongs to the requested family tree.
    /// - The first spouse belongs to the requested family tree.
    /// - The second spouse belongs to the requested family tree.
    ///
    /// These checks help ensure that marriage relationships do not
    /// connect members belonging to different family trees.
    /// </remarks>
    [Fact]
    public async Task LoadFamilyGraph_AllMarriagesBelongToRequestedTree() {
        await using var context = await CreateDbContextAsync();

        var startingPerson = await GetStartingPersonAsync(context);
        var loader = new FamilyRelationsDataLoader(context);

        var result = await loader.LoadFamilyGraphAsync(
            startingPerson.FamilyTreeId,
            startingPerson.Id);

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

    /// <summary>
    /// Verifies that repeated calls to the family graph loader
    /// produce independent in-memory graph instances.
    /// </summary>
    /// <remarks>
    /// The test loads the same family graph twice using the same
    /// database context and loader instance.
    ///
    /// It verifies that:
    ///
    /// - Both loading operations successfully return a graph.
    /// - Both graphs represent the same starting person.
    /// - The returned FamilyMember objects are different instances.
    /// - The parent navigation collections are independent.
    /// - The child navigation collections are independent.
    /// - Both marriage navigation collections are independent.
    ///
    /// This helps ensure that repeated graph-loading operations do
    /// not unintentionally share mutable in-memory objects or
    /// navigation collections.
    ///
    /// Independent graph instances are particularly important
    /// because other services, such as the relationship identifier,
    /// may maintain traversal state on FamilyMember objects.
    /// </remarks>
    [Fact]
    public async Task LoadFamilyGraph_RepeatedCalls_ReturnIndependentGraphs() {
        await using var context = await CreateDbContextAsync();

        var startingPerson = await GetStartingPersonAsync(context);
        var loader = new FamilyRelationsDataLoader(context);

        var firstResult = await loader.LoadFamilyGraphAsync(
            startingPerson.FamilyTreeId,
            startingPerson.Id);

        var secondResult = await loader.LoadFamilyGraphAsync(
            startingPerson.FamilyTreeId,
            startingPerson.Id);

        Assert.NotNull(firstResult);
        Assert.NotNull(secondResult);

        Assert.Equal(firstResult.Id, secondResult.Id);
        Assert.NotSame(firstResult, secondResult);

        Assert.NotSame(firstResult.Parents, secondResult.Parents);
        Assert.NotSame(firstResult.Children, secondResult.Children);

        Assert.NotSame(
            firstResult.MarriageSpouse1s,
            secondResult.MarriageSpouse1s);

        Assert.NotSame(
            firstResult.MarriageSpouse2s,
            secondResult.MarriageSpouse2s);
    }

    /// <summary>
    /// Verifies that the graph loader returns null when the requested
    /// family tree and starting person do not exist.
    /// </summary>
    /// <remarks>
    /// The test supplies long.MaxValue for both the family tree ID
    /// and starting person ID.
    ///
    /// These identifiers are not expected to exist in the synthetic
    /// test database.
    ///
    /// The expected result is null because no matching starting
    /// person can be found in the requested family tree.
    /// </remarks>
    [Fact]
    public async Task LoadFamilyGraph_EmptyFamilyTree_ReturnsNull() {
        await using var context = await CreateDbContextAsync();

        var loader = new FamilyRelationsDataLoader(context);

        var result = await loader.LoadFamilyGraphAsync(
            familyTreeId: long.MaxValue,
            startingPersonId: long.MaxValue);

        Assert.Null(result);
    }

    /// <summary>
    /// Verifies that the entire connected family graph contains
    /// consistent parent-child and marriage relationships.
    /// </summary>
    /// <remarks>
    /// The test performs a breadth-first traversal starting from
    /// G3-1-M in the synthetic family tree.
    ///
    /// A Queue is used to process connected family members,
    /// while a HashSet of member IDs prevents duplicate visits.
    ///
    /// During traversal, the test verifies:
    ///
    /// - Every visited member belongs to the requested family tree.
    /// - Every parent-child relationship belongs to the requested tree.
    /// - Parent navigation properties reference the correct child.
    /// - Child navigation properties reference the correct parent.
    /// - Inverse parent-child navigation collections contain the
    ///   corresponding relationship instances.
    /// - Every marriage belongs to the requested family tree.
    /// - Both spouses are correctly connected through their
    ///   respective marriage navigation properties.
    /// - Inverse marriage navigation collections contain the
    ///   corresponding marriage instances.
    ///
    /// The HashSet prevents members from being processed repeatedly
    /// when they are connected through multiple relationships.
    ///
    /// The final assertion verifies that all 62 members of the
    /// synthetic family dataset are reachable from the starting person.
    ///
    /// This provides an overall consistency check of the loaded
    /// family graph rather than testing only the immediate
    /// relationships of the starting person.
    /// </remarks>
    [Fact]
    public async Task LoadFamilyGraph_EntireConnectedGraph_HasConsistentRelationships() {
        await using var context = await CreateDbContextAsync();

        var startingPerson = await GetStartingPersonAsync(context);
        var loader = new FamilyRelationsDataLoader(context);

        var result = await loader.LoadFamilyGraphAsync(
            startingPerson.FamilyTreeId,
            startingPerson.Id);

        Assert.NotNull(result);

        var visited = new HashSet<long>();
        var queue = new Queue<FamilyMember>();

        queue.Enqueue(result);
        visited.Add(result.Id);

        while (queue.Count > 0) {
            var member = queue.Dequeue();

            Assert.Equal(
                startingPerson.FamilyTreeId,
                member.FamilyTreeId);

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

        Assert.Equal(62, visited.Count);
    }

    /// <summary>
    /// Locates the root application directory by searching upward
    /// from the test execution directory and current working directory.
    /// </summary>
    /// <returns>
    /// The full directory path containing LafadaluFamilyTree.csproj.
    /// </returns>
    /// <exception cref="DirectoryNotFoundException">
    /// Thrown when the application project file cannot be located.
    /// </exception>
    /// <remarks>
    /// This helper allows integration tests to locate the application's
    /// configuration files regardless of the directory from which
    /// the test runner executes.
    ///
    /// The search begins from two possible locations:
    ///
    /// - AppContext.BaseDirectory, which identifies the test execution
    ///   directory.
    /// - Directory.GetCurrentDirectory(), which identifies the
    ///   current working directory.
    ///
    /// From each starting location, the method searches upward
    /// through the parent directories until it finds the main
    /// application project file.
    ///
    /// If the project file cannot be found, a
    /// DirectoryNotFoundException is thrown.
    /// </remarks>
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
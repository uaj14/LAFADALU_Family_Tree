using LafadaluFamilyTree.Data;
using LafadaluFamilyTree.Models;
using LAFADALU.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace LAFADALU.Tests.Integration;

/// <summary>
/// Contains integration tests for the FamilyRelationsIdentifier service.
///
/// These tests verify that the family relationship identification
/// algorithm works correctly when operating on family graph data
/// loaded from the PostgreSQL database.
///
/// The tests use the synthetic family dataset stored in family tree 2,
/// with G3-1-M serving as the designated starting person.
///
/// The integration tests validate relationship identification,
/// relationship result uniqueness, repeated execution, and cleanup
/// of the Visited property used during graph traversal.
/// </summary>
public class FamilyRelationsIntegrationTests {
    private const long FamilyTreeId = 2;
    private const string StartingPersonFirstName = "G3-1-M";
    private const string StartingPersonLastName = "Synthetic Test";

    /// <summary>
    /// Creates and configures an Entity Framework Core database context
    /// for integration testing using the application's PostgreSQL database.
    /// </summary>
    /// <returns>
    /// A configured FamilyTreeDbContext instance.
    /// </returns>
    /// <remarks>
    /// The application directory is located dynamically so that the
    /// test project can access the application's appsettings.json file.
    ///
    /// Configuration is loaded from appsettings.json and environment
    /// variables.
    ///
    /// The PostgreSQL provider is configured with the application's
    /// DefaultConnection connection string.
    ///
    /// PostgreSQL enum mappings are registered for:
    ///
    /// - gender
    /// - parent_child_type
    ///
    /// This ensures that Entity Framework Core can correctly
    /// communicate with the PostgreSQL database using the
    /// application's existing enum definitions.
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
    /// family dataset stored in the database.
    /// </summary>
    /// <param name="context">
    /// The database context used to query family members.
    /// </param>
    /// <returns>
    /// The FamilyMember entity representing G3-1-M from family tree 2.
    /// </returns>
    /// <remarks>
    /// The starting person is identified using three conditions:
    ///
    /// - The family tree ID must match FamilyTreeId.
    /// - The first name must match StartingPersonFirstName.
    /// - The last name must match StartingPersonLastName.
    ///
    /// SingleAsync ensures that exactly one matching family member
    /// is retrieved. An exception is thrown if no matching member
    /// exists or if multiple matching members are found.
    /// </remarks>
    private static async Task<FamilyMember> GetStartingPersonAsync(
        FamilyTreeDbContext context) {
        return await context.FamilyMembers.SingleAsync(m =>
            m.FamilyTreeId == FamilyTreeId &&
            m.FirstName == StartingPersonFirstName &&
            m.LastName == StartingPersonLastName);
    }

    /// <summary>
    /// Verifies that the family relationship identification algorithm
    /// operates correctly using family graph data loaded from PostgreSQL.
    /// </summary>
    /// <remarks>
    /// This test performs an end-to-end integration of the following
    /// components:
    ///
    /// 1. PostgreSQL database.
    /// 2. FamilyRelationsDataLoader.
    /// 3. FamilyRelationsIdentifier.
    ///
    /// The test retrieves G3-1-M from family tree 2 and verifies
    /// that the starting person is male.
    ///
    /// The FamilyRelationsDataLoader then loads the complete connected
    /// family graph for the starting person.
    ///
    /// FamilyRelationsIdentifier processes the graph and generates
    /// a collection of FamilyRelationshipResult objects.
    ///
    /// The test verifies that:
    ///
    /// - Each person appears only once in the relationship results.
    /// - The starting person is correctly identified.
    /// - The starting person's wife is correctly identified.
    /// - The starting person's father is correctly identified.
    /// - The starting person's mother is correctly identified.
    /// - The starting person's son is correctly identified.
    /// - The starting person's daughter is correctly identified.
    /// - The starting person's sister is correctly identified.
    /// - The Visited property is reset to false for every processed person.
    ///
    /// This test provides an integration-level verification of the
    /// relationship identification algorithm using real database data.
    /// </remarks>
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

        // Verify that every person appears only once in the results.
        Assert.Equal(
            relationships.Count,
            relationships.Select(r => r.Person.Id).Distinct().Count());

        // Verify the starting person's identified relationships.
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

        // Verify that traversal state has been cleaned up.
        Assert.All(
            relationships,
            relationship =>
                Assert.False(relationship.Person.Visited));
    }

    /// <summary>
    /// Verifies that the family relationship identification algorithm
    /// can be executed repeatedly on the same in-memory family graph.
    /// </summary>
    /// <remarks>
    /// This test loads the family graph once and passes the same graph
    /// instance to the relationship identifier twice.
    ///
    /// The test verifies that:
    ///
    /// - Both executions return the same number of relationship results.
    /// - Both executions produce identical person IDs.
    /// - Both executions produce identical lineage values.
    /// - Both executions produce identical relationship descriptions.
    /// - The Visited property is reset to false after the second execution.
    ///
    /// Repeated execution is important because the relationship
    /// identification algorithm uses traversal state while navigating
    /// the family graph.
    ///
    /// The test helps detect problems where state from an earlier
    /// traversal affects subsequent executions.
    /// </remarks>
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

        // Compare the relationship results from both executions.
        Assert.Equal(
            firstResults.Select(r => (
                r.Person.Id,
                r.Lineage,
                r.Relationship)),
            secondResults.Select(r => (
                r.Person.Id,
                r.Lineage,
                r.Relationship)));

        // Verify that traversal state has been reset after execution.
        Assert.All(
            secondResults,
            result => Assert.False(result.Person.Visited));
    }

    /// <summary>
    /// Verifies that a specific family member has the expected
    /// relationship description in the generated relationship results.
    /// </summary>
    /// <param name="relationships">
    /// The collection of calculated family relationship results.
    /// </param>
    /// <param name="personId">
    /// The database ID of the person whose relationship is being checked.
    /// </param>
    /// <param name="expectedRelationship">
    /// The expected relationship description.
    /// </param>
    /// <remarks>
    /// This helper identifies the expected person using their unique
    /// database ID.
    ///
    /// Assert.Single verifies that exactly one result exists for
    /// the specified person.
    ///
    /// The relationship description is then compared against the
    /// expected value.
    ///
    /// This overload is particularly useful when the starting person's
    /// database ID is already available.
    /// </remarks>
    private static void AssertRelationship(
        IReadOnlyList<FamilyRelationshipResult> relationships,
        long personId,
        string expectedRelationship) {
        var result = Assert.Single(
            relationships,
            r => r.Person.Id == personId);

        Assert.Equal(expectedRelationship, result.Relationship);
    }

    /// <summary>
    /// Verifies that a family member identified by first and last name
    /// has the expected relationship description.
    /// </summary>
    /// <param name="relationships">
    /// The collection of calculated family relationship results.
    /// </param>
    /// <param name="firstName">
    /// The expected first name of the person being checked.
    /// </param>
    /// <param name="lastName">
    /// The expected last name of the person being checked.
    /// </param>
    /// <param name="expectedRelationship">
    /// The expected relationship description.
    /// </param>
    /// <remarks>
    /// This helper locates the expected person by matching both
    /// their first name and last name.
    ///
    /// Assert.Single verifies that exactly one matching person
    /// exists in the relationship results.
    ///
    /// The helper then verifies that the calculated relationship
    /// description matches the expected value.
    ///
    /// This overload is useful when tests refer to synthetic family
    /// members using their predefined names rather than database IDs.
    /// </remarks>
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
    /// This helper allows the integration tests to locate the
    /// application's configuration files independently of the
    /// directory from which the test runner executes.
    ///
    /// The search begins from two locations:
    ///
    /// - AppContext.BaseDirectory, representing the test execution directory.
    /// - Directory.GetCurrentDirectory(), representing the current
    ///   working directory.
    ///
    /// Starting from each location, the method traverses parent
    /// directories until it finds the main application project file.
    ///
    /// Once the project file is located, its containing directory
    /// is returned.
    ///
    /// If neither search finds the project file, a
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
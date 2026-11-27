using LafadaluFamilyTree.Data;
using LafadaluFamilyTree.Models;
using LAFADALU.Services;
using LAFADALU.Services.FamilyGraph;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Xunit.Abstractions;

namespace LAFADALU.Tests.Integration;

/// <summary>
/// Integration tests for FamilyGraphDataGenerator.
/// 
/// These tests verify that a family graph loaded from the PostgreSQL
/// database can be converted into a graph structure suitable for
/// frontend visualization using D3.js.
/// 
/// The tests use the synthetic 62-member family tree (ID = 2).
/// </summary>
public class FamilyGraphDataGeneratorTests {
    private const string StartingPersonFirstName = "G3-1-M";
    private const string StartingPersonLastName = "Synthetic Test";
    private const long FamilyTreeId = 2;
    private readonly ITestOutputHelper _output;
    public FamilyGraphDataGeneratorTests(
        ITestOutputHelper output) {
        _output = output;
    }

    /// <summary>
    /// Creates and configures an Entity Framework Core database context.
    ///
    /// Loads the application's database connection string from
    /// appsettings.json and environment variables, then configures
    /// PostgreSQL enum mappings required by the application.
    ///
    /// Expected outcome:
    /// Returns a configured FamilyTreeDbContext connected to the
    /// application's PostgreSQL database.
    /// </summary>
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
    /// family tree.
    ///
    /// Searches for G3-1-M using the known family tree ID and synthetic
    /// surname.
    ///
    /// Expected outcome:
    /// Returns the matching FamilyMember record.
    /// Throws an exception if the expected member does not exist
    /// or if multiple matching records are found.
    /// </summary>
    private static async Task<FamilyMember> GetStartingPersonAsync(
        FamilyTreeDbContext context) {
        return await context.FamilyMembers.SingleAsync(m =>
            m.FamilyTreeId == FamilyTreeId &&
            m.FirstName == StartingPersonFirstName &&
            m.LastName == StartingPersonLastName);
    }

    /// <summary>
    /// Test: Generate a complete family graph from a starting person.
    ///
    /// Scenario:
    /// Loads the synthetic family tree from PostgreSQL, starting with
    /// G3-1-M, and passes the loaded family graph to
    /// FamilyGraphDataGenerator.
    ///
    /// Expected outcome:
    /// - Graph generation succeeds.
    /// - The generated graph contains all 62 family members.
    /// - The generated graph contains at least one relationship link.
    ///
    /// This verifies that the generator can transform the loaded
    /// family graph into a usable graph-data structure.
    /// </summary>
    [Fact]
    public async Task Generate_StartingPerson_ReturnsCompleteGraph() {
        await using var context = await CreateDbContextAsync();

        var startingPerson = await GetStartingPersonAsync(context);

        var loader = new FamilyRelationsDataLoader(context);

        var loadedGraph = await loader.LoadFamilyGraphAsync(
            FamilyTreeId,
            startingPerson.Id);

        Assert.NotNull(loadedGraph);

        var generator = new FamilyGraphDataGenerator();

        var graph = generator.Generate(loadedGraph);

        Assert.NotNull(graph);
        Assert.Equal(62, graph.Nodes.Count);
        Assert.NotEmpty(graph.Links);
    }

    /// <summary>
    /// Test: Verify that every generated graph node has a unique ID.
    ///
    /// Scenario:
    /// Generates a graph from the synthetic family tree and extracts
    /// the IDs assigned to all generated nodes.
    ///
    /// Expected outcome:
    /// The number of distinct node IDs must equal the total number
    /// of generated nodes.
    ///
    /// This ensures that individual family members can be uniquely
    /// identified by the frontend and that D3.js can reliably
    /// reference nodes when rendering relationships.
    /// </summary>
    [Fact]
    public async Task Generate_StartingPerson_ContainsUniqueNodeIds() {
        await using var context = await CreateDbContextAsync();

        var startingPerson = await GetStartingPersonAsync(context);

        var loader = new FamilyRelationsDataLoader(context);

        var loadedGraph = await loader.LoadFamilyGraphAsync(
            FamilyTreeId,
            startingPerson.Id);

        Assert.NotNull(loadedGraph);

        var generator = new FamilyGraphDataGenerator();

        var graph = generator.Generate(loadedGraph);

        var nodeIds = graph.Nodes.Select(n => n.Id).ToList();

        Assert.Equal(nodeIds.Count, nodeIds.Distinct().Count());
    }

    /// <summary>
    /// Test: Verify that all generated relationship links reference
    /// existing graph nodes.
    ///
    /// Scenario:
    /// Generates a family graph and collects the IDs of all generated
    /// nodes. It then examines every relationship link.
    ///
    /// Expected outcome:
    /// Both the source and target of every link must correspond to
    /// an existing node ID in the generated graph.
    ///
    /// This prevents invalid graph references and ensures that
    /// D3.js can resolve the endpoints of every relationship.
    /// </summary>
    [Fact]
    public async Task Generate_AllLinks_ReferenceExistingNodes() {
        await using var context = await CreateDbContextAsync();

        var startingPerson = await GetStartingPersonAsync(context);

        var loader = new FamilyRelationsDataLoader(context);

        var loadedGraph = await loader.LoadFamilyGraphAsync(
            FamilyTreeId,
            startingPerson.Id);

        Assert.NotNull(loadedGraph);

        var generator = new FamilyGraphDataGenerator();

        var graph = generator.Generate(loadedGraph);

        var nodeIds = graph.Nodes
            .Select(n => n.Id)
            .ToHashSet();

        foreach (var link in graph.Links) {
            Assert.Contains(link.Source, nodeIds);
            Assert.Contains(link.Target, nodeIds);
        }
    }

    /// <summary>
    /// Test: Verify that generated graph nodes retain their family tree ID.
    ///
    /// Scenario:
    /// Generates a graph from the synthetic family tree and examines
    /// every generated node.
    ///
    /// Expected outcome:
    /// Every node must have FamilyTreeId equal to 2.
    ///
    /// This helps ensure that graph generation preserves family-tree
    /// ownership and does not accidentally mix members from different
    /// family trees.
    /// </summary>
    [Fact]
    public async Task Generate_StartingPerson_IncludesCorrectFamilyTree() {
        await using var context = await CreateDbContextAsync();

        var startingPerson = await GetStartingPersonAsync(context);

        var loader = new FamilyRelationsDataLoader(context);

        var loadedGraph = await loader.LoadFamilyGraphAsync(
            FamilyTreeId,
            startingPerson.Id);

        Assert.NotNull(loadedGraph);

        var generator = new FamilyGraphDataGenerator();

        var graph = generator.Generate(loadedGraph);

        Assert.All(
            graph.Nodes,
            node => Assert.Equal(FamilyTreeId, node.FamilyTreeId));
    }

    /// <summary>
    /// Test: Verify that generated graph data includes parent-child
    /// relationships and marriage relationships.
    ///
    /// Scenario:
    /// Generates a graph from the synthetic family tree and examines
    /// its relationship links.
    ///
    /// Expected outcome:
    /// - At least one parent-child link must have the relationship
    ///   type "Biological" or "Adoptive".
    /// - At least one marriage link must have the relationship
    ///   type "spouse".
    ///
    /// This verifies that the generator preserves both ancestry
    /// relationships and current-spouse relationships when converting
    /// the database graph into visualization data.
    /// </summary>
    [Fact]
    public async Task Generate_StartingPerson_IncludesParentChildAndMarriageLinks() {
        await using var context = await CreateDbContextAsync();

        var startingPerson = await GetStartingPersonAsync(context);

        var loader = new FamilyRelationsDataLoader(context);

        var loadedGraph = await loader.LoadFamilyGraphAsync(
            FamilyTreeId,
            startingPerson.Id);

        Assert.NotNull(loadedGraph);

        var generator = new FamilyGraphDataGenerator();

        var graph = generator.Generate(loadedGraph);

        Assert.Contains(
            graph.Links,
            link => link.Relationship == "Biological" ||
                    link.Relationship == "Adoptive");

        Assert.Contains(
            graph.Links,
            link => link.Relationship == "spouse");
    }

    /// <summary>
    /// Locates the root application directory by searching upward
    /// from the current execution directory and application base
    /// directory.
    ///
    /// Expected outcome:
    /// Returns the directory containing LafadaluFamilyTree.csproj.
    /// Throws DirectoryNotFoundException if the project directory
    /// cannot be located.
    /// </summary>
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

    [Fact]
    public async Task Generate_StartingPerson_PreservesParentChildDirection() {
        await using var context = await CreateDbContextAsync();

        var startingPerson = await GetStartingPersonAsync(context);

        var loader = new FamilyRelationsDataLoader(context);

        var loadedGraph = await loader.LoadFamilyGraphAsync(
            FamilyTreeId,
            startingPerson.Id);

        Assert.NotNull(loadedGraph);

        var generator = new FamilyGraphDataGenerator();

        var graph = generator.Generate(loadedGraph);

        // G2-1-M (98) is the father of G3-1-M (102).
        Assert.Contains(graph.Links, link =>
            link.Source == 98 &&
            link.Target == 102 &&
            link.Relationship == "Biological");

        // G3-1-M (102) is the father of G4-1-M (110).
        Assert.Contains(graph.Links, link =>
            link.Source == 102 &&
            link.Target == 110 &&
            link.Relationship == "Biological");
    }
    [Fact]
    public async Task Generate_StartingPerson_DoesNotDuplicateMarriageLinks() {
        await using var context = await CreateDbContextAsync();

        var startingPerson = await GetStartingPersonAsync(context);

        var loader = new FamilyRelationsDataLoader(context);

        var loadedGraph = await loader.LoadFamilyGraphAsync(
            FamilyTreeId,
            startingPerson.Id);

        Assert.NotNull(loadedGraph);

        var generator = new FamilyGraphDataGenerator();

        var graph = generator.Generate(loadedGraph);

        var marriageLinks = graph.Links
            .Where(link => link.Relationship == "spouse")
            .Select(link => (
                Source: Math.Min(link.Source, link.Target),
                Target: Math.Max(link.Source, link.Target)));

        Assert.Equal(
            marriageLinks.Count(),
            marriageLinks.Distinct().Count());
    }

    [Fact]
    public async Task Generate_StartingPerson_SerializesGraphToJson() {
        await using var context = await CreateDbContextAsync();

        var startingPerson = await GetStartingPersonAsync(context);

        var loader = new FamilyRelationsDataLoader(context);

        var loadedGraph = await loader.LoadFamilyGraphAsync(
            FamilyTreeId,
            startingPerson.Id);

        Assert.NotNull(loadedGraph);

        var generator = new FamilyGraphDataGenerator();

        var graph = generator.Generate(loadedGraph);

        // Serialize the generated graph into JSON.
        var json = System.Text.Json.JsonSerializer.Serialize(
            graph,
            new System.Text.Json.JsonSerializerOptions {
                PropertyNamingPolicy =
                    System.Text.Json.JsonNamingPolicy.CamelCase,
                WriteIndented = true
            });

        // Verify that JSON was generated.
        Assert.False(string.IsNullOrWhiteSpace(json));

        // Deserialize the JSON to verify its structure.
        var deserializedGraph =
            System.Text.Json.JsonSerializer.Deserialize<FamilyGraphData>(
                json,
                new System.Text.Json.JsonSerializerOptions {
                    PropertyNameCaseInsensitive = true
                });

        Assert.NotNull(deserializedGraph);

        // Verify that nodes and links survived serialization.
        Assert.Equal(graph.Nodes.Count, deserializedGraph.Nodes.Count);
        Assert.Equal(graph.Links.Count, deserializedGraph.Links.Count);


        Console.WriteLine(
            $"JSON TEST EXECUTION: {Guid.NewGuid()}"
        );
        _output.WriteLine("========== NODES ==========");
        _output.WriteLine(
            System.Text.Json.JsonSerializer.Serialize(
                deserializedGraph.Nodes,
                new System.Text.Json.JsonSerializerOptions {
                    WriteIndented = true
                }
            )
        );

        // Console.WriteLine("========== LINKS ==========");
        // Console.WriteLine(
        //     System.Text.Json.JsonSerializer.Serialize(
        //         deserializedGraph.Links,
        //         new System.Text.Json.JsonSerializerOptions { WriteIndented = true }
        //     )
        // );
    }
}
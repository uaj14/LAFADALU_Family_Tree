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
/// algorithm correctly identifies different family relationships
/// and calculates their corresponding lineage codes.
///
/// The tests use the synthetic family dataset stored in family tree 1,
/// with G3-1-M serving as the default starting person.
///
/// The tests validate identification of immediate and extended family
/// relationships, including parents, grandparents, siblings, children,
/// aunts, uncles, cousins, nieces, nephews and spouses.
///
/// Additional tests verify traversal-state cleanup when exceptions
/// occur during relationship identification.
/// </summary>
public class FamilyRelationsIdentifierTests {

    private const long TestFamilyTreeId = 1;

    private const string StartingPersonFirstName = "G3-1-M";
    private const string StartingPersonLastName = "Synthetic Test";

    [Fact]
    public void Tree_TracksAdoptiveRelationshipsInBothDirections() {
        var parent = new FamilyMember {
            Id = 900001,
            Gender = GenderEnum.Male
        };
        var child = new FamilyMember {
            Id = 900002,
            Gender = GenderEnum.Female
        };
        var link = new ParentChild {
            Parent = parent,
            Child = child,
            Type = ParentChildType.Adoptive
        };
        parent.Children.Add(link);
        child.Parents.Add(link);

        var fromChild = new FamilyRelationsIdentifier()
            .Tree(child)
            .Single(result => result.Person.Id == parent.Id);
        var fromParent = new FamilyRelationsIdentifier()
            .Tree(parent)
            .Single(result => result.Person.Id == child.Id);

        Assert.Equal("Father", fromChild.Relationship);
        Assert.Equal("Daughter", fromParent.Relationship);
        Assert.True(fromChild.IsAdoptive);
        Assert.True(fromParent.IsAdoptive);
    }

    [Fact]
    public void Tree_IdentifiesCommonRelationshipsFromBothPerspectives() {
        var father = NewMember(900101, GenderEnum.Male);
        var mother = NewMember(900102, GenderEnum.Female);
        var origin = NewMember(900103, GenderEnum.Male);
        var sibling = NewMember(900104, GenderEnum.Female);
        var spouse = NewMember(900105, GenderEnum.Female);
        var child = NewMember(900106, GenderEnum.Male);
        var grandchild = NewMember(900107, GenderEnum.Female);

        AddParentChild(father, origin);
        AddParentChild(mother, origin);
        AddParentChild(father, sibling);
        AddParentChild(mother, sibling);
        AddParentChild(origin, child);
        AddParentChild(child, grandchild);
        AddMarriage(origin, spouse);

        var originResults = new FamilyRelationsIdentifier().Tree(origin);
        AssertRelationship(originResults, father.Id, "Father", 110);
        AssertRelationship(originResults, mother.Id, "Mother", 210);
        AssertRelationship(originResults, sibling.Id, "Sister", 111);
        AssertRelationship(originResults, child.Id, "Son", 1);
        AssertRelationship(originResults, grandchild.Id, "Granddaughter", 2);
        AssertRelationship(originResults, spouse.Id, "Wife", 1000);

        var reverseResults = new FamilyRelationsIdentifier().Tree(child);
        AssertRelationship(reverseResults, origin.Id, "Father", 110);
        AssertRelationship(reverseResults, grandchild.Id, "Daughter", 1);

        var siblingResults = new FamilyRelationsIdentifier().Tree(sibling);
        AssertRelationship(siblingResults, origin.Id, "Brother", 111);

        var spouseResults = new FamilyRelationsIdentifier().Tree(spouse);
        AssertRelationship(spouseResults, origin.Id, "Husband", 1000);
    }

    [Fact]
    public void Tree_IdentifiesParentSiblingAndChildInLawsFromMarriagePaths() {
        var parent = NewMember(900201, GenderEnum.Male);
        var parentInLaw = NewMember(900202, GenderEnum.Male);
        var otherParent = NewMember(900203, GenderEnum.Female);
        var origin = NewMember(900204, GenderEnum.Male);
        var sibling = NewMember(900205, GenderEnum.Female);
        var siblingInLaw = NewMember(900206, GenderEnum.Male);
        var child = NewMember(900207, GenderEnum.Female);
        var childInLaw = NewMember(900208, GenderEnum.Male);

        AddParentChild(parent, origin);
        AddParentChild(otherParent, origin);
        AddParentChild(parent, sibling);
        AddParentChild(otherParent, sibling);
        AddParentChild(origin, child);
        AddMarriage(parent, parentInLaw);
        AddMarriage(sibling, siblingInLaw);
        AddMarriage(child, childInLaw);

        var results = new FamilyRelationsIdentifier().Tree(origin);

        AssertRelationship(results, parentInLaw.Id, "Father (by marriage)", 10110);
        AssertRelationship(results, siblingInLaw.Id, "Brother-in-law", 10111);
        AssertRelationship(results, childInLaw.Id, "Son-in-law", 10001);
    }

    [Fact]
    public void Tree_TerminatesOnPreExistingCycleAndResetsVisitedFlags() {
        var first = NewMember(900301, GenderEnum.Male);
        var second = NewMember(900302, GenderEnum.Female);
        AddParentChild(first, second);
        AddParentChild(second, first);

        var results = new FamilyRelationsIdentifier().Tree(first);

        Assert.Equal(2, results.Count);
        Assert.Contains(results, result => result.Person.Id == first.Id);
        Assert.Contains(results, result => result.Person.Id == second.Id);
        Assert.False(first.Visited);
        Assert.False(second.Visited);
    }

    [Theory]
    [InlineData(145, GenderEnum.Male, "Paternal Third Cousin Once Removed")]
    [InlineData(154, GenderEnum.Female, "Paternal Third Cousin Once Removed")]
    [InlineData(246, GenderEnum.Male, "Maternal Third Cousin Twice Removed")]
    [InlineData(264, GenderEnum.Female, "Maternal Third Cousin Twice Removed")]
    [InlineData(148, GenderEnum.Male, "Paternal Third Cousin 4 Times Removed")]
    [InlineData(184, GenderEnum.Female, "Paternal Third Cousin 4 Times Removed")]
    public void PrintRelationship_IdentifiesExtendedCousinRemovalLabels(
        int lineage,
        GenderEnum gender,
        string expectedRelationship) {
        Assert.Equal(
            expectedRelationship,
            FamilyRelationsIdentifier.PrintRelationship(gender, lineage));
    }

    [Theory]
    [InlineData(10110, GenderEnum.Male, "Father (by marriage)")]
    [InlineData(10011, GenderEnum.Female, "Sister-in-law")]
    [InlineData(10111, GenderEnum.Female, "Sister-in-law")]
    [InlineData(10001, GenderEnum.Male, "Son-in-law")]
    [InlineData(10122, GenderEnum.Female, "Paternal Cousin-in-law")]
    public void PrintRelationship_IdentifiesDirectAndCollateralInLawSuffixes(
        int lineage,
        GenderEnum gender,
        string expectedRelationship) {
        Assert.Equal(
            expectedRelationship,
            FamilyRelationsIdentifier.PrintRelationship(gender, lineage));
    }

    [Fact]
    public void Tree_IdentifiesGreatGreatGrandparentAuntUncleAndThirdCousin() {
        var origin = NewMember(910001, GenderEnum.Male);
        var parent1 = NewMember(910002, GenderEnum.Male);
        var parent2 = NewMember(910003, GenderEnum.Male);
        var parent3 = NewMember(910004, GenderEnum.Male);
        var commonAncestor = NewMember(910005, GenderEnum.Male);
        var collateralBranch = NewMember(910006, GenderEnum.Male);
        var cousin1 = NewMember(910007, GenderEnum.Male);
        var cousin2 = NewMember(910008, GenderEnum.Male);
        var thirdCousin = NewMember(910009, GenderEnum.Female);

        AddParentChild(parent1, origin);
        AddParentChild(parent2, parent1);
        AddParentChild(parent3, parent2);
        AddParentChild(commonAncestor, parent3);
        AddParentChild(commonAncestor, collateralBranch);
        AddParentChild(collateralBranch, cousin1);
        AddParentChild(cousin1, cousin2);
        AddParentChild(cousin2, thirdCousin);

        var results = new FamilyRelationsIdentifier().Tree(origin);

        AssertRelationship(results, commonAncestor.Id, "Paternal Great-Great-Grandfather", 140);
        AssertRelationship(results, collateralBranch.Id, "Paternal Great-Great-Uncle", 141);
        AssertRelationship(results, thirdCousin.Id, "Paternal Third Cousin", 144);
    }

    [Theory]
    [InlineData(GenderEnum.Male, "Great-Grandson", 3)]
    [InlineData(GenderEnum.Female, "Great-Great-Granddaughter", 4)]
    public void Tree_IdentifiesExtendedDescendants(
        GenderEnum descendantGender,
        string expectedRelationship,
        int expectedLineage) {
        var origin = NewMember(920001, GenderEnum.Male);
        var child = NewMember(920002, GenderEnum.Male);
        var grandchild = NewMember(920003, GenderEnum.Male);
        var greatGrandchild = NewMember(920004, GenderEnum.Male);
        var greatGreatGrandchild = NewMember(920005, descendantGender);

        AddParentChild(origin, child);
        AddParentChild(child, grandchild);
        AddParentChild(grandchild, greatGrandchild);
        AddParentChild(greatGrandchild, greatGreatGrandchild);

        var results = new FamilyRelationsIdentifier().Tree(origin);

        var descendant = expectedLineage == 3 ? greatGrandchild : greatGreatGrandchild;
        AssertRelationship(results, descendant.Id, expectedRelationship, expectedLineage);
    }

    [Fact]
    public void Tree_IdentifiesGreatGrandnephewAndGreatGrandniece() {
        var father = NewMember(930001, GenderEnum.Male);
        var mother = NewMember(930002, GenderEnum.Female);
        var origin = NewMember(930003, GenderEnum.Female);
        var sibling = NewMember(930004, GenderEnum.Male);
        var nephew = NewMember(930005, GenderEnum.Male);
        var grandnephew = NewMember(930006, GenderEnum.Male);
        var greatGrandnephew = NewMember(930007, GenderEnum.Male);
        var greatGrandniece = NewMember(930008, GenderEnum.Female);

        AddParentChild(father, origin);
        AddParentChild(mother, origin);
        AddParentChild(father, sibling);
        AddParentChild(mother, sibling);
        AddParentChild(sibling, nephew);
        AddParentChild(nephew, grandnephew);
        AddParentChild(grandnephew, greatGrandnephew);
        AddParentChild(grandnephew, greatGrandniece);

        var results = new FamilyRelationsIdentifier().Tree(origin);

        AssertRelationship(results, greatGrandnephew.Id, "Great-Grandnephew", 114);
        AssertRelationship(results, greatGrandniece.Id, "Great-Grandniece", 114);
    }

    [Theory]
    [InlineData(40, GenderEnum.Male, "Great-Great-Grandfather")]
    [InlineData(240, GenderEnum.Female, "Maternal Great-Great-Grandmother")]
    [InlineData(141, GenderEnum.Male, "Paternal Great-Great-Uncle")]
    [InlineData(241, GenderEnum.Female, "Maternal Great-Great-Aunt")]
    [InlineData(144, GenderEnum.Male, "Paternal Third Cousin")]
    [InlineData(244, GenderEnum.Female, "Maternal Third Cousin")]
    public void PrintRelationship_IdentifiesNewExtendedRelationshipTypes(
        int lineage,
        GenderEnum gender,
        string expectedRelationship) {
        var result = FamilyRelationsIdentifier.PrintRelationship(gender, lineage);

        Assert.Equal(expectedRelationship, result);
    }

    private static FamilyMember NewMember(long id, GenderEnum gender) =>
        new() {
            Id = id,
            Gender = gender,
            FirstName = $"Test-{id}",
            LastName = "Relationship"
        };

    private static void AddParentChild(FamilyMember parent, FamilyMember child) {
        var relation = new ParentChild {
            Parent = parent,
            Child = child,
            Type = ParentChildType.Biological
        };
        parent.Children.Add(relation);
        child.Parents.Add(relation);
    }

    private static void AddMarriage(FamilyMember spouse1, FamilyMember spouse2) {
        var marriage = new Marriage {
            Spouse1 = spouse1,
            Spouse2 = spouse2
        };
        spouse1.MarriageSpouse1s.Add(marriage);
        spouse2.MarriageSpouse2s.Add(marriage);
    }

    private static void AssertRelationship(
        IReadOnlyList<FamilyRelationshipResult> relationships,
        long memberId,
        string expectedRelationship,
        int expectedLineage) {
        var relationship = Assert.Single(
            relationships,
            result => result.Person.Id == memberId);

        Assert.Equal(expectedRelationship, relationship.Relationship);
        Assert.Equal(expectedLineage, relationship.Lineage);
    }

    /// <summary>
    /// Tests that Visited flags are reset when relationship traversal
    /// throws an exception.
    /// </summary>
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

    /// <summary>
    /// Tests identification of the starting person's father and mother.
    /// </summary>
    [Fact]
    public async Task Tree_IdentifiesParents() {
        var results = await GetRelationshipsAsync();

        AssertRelationship(results,
            "G2-1-M", "Father", 110);

        AssertRelationship(results,
            "G2-2-F-Spouse", "Mother", 210);
    }

    /// <summary>
    /// Tests identification of paternal grandparents.
    /// </summary>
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

    /// <summary>
    /// Tests identification of brothers and sisters.
    /// </summary>
    [Fact]
    public async Task Tree_IdentifiesBrothersAndSisters() {
        var results = await GetRelationshipsAsync();

        AssertRelationship(results,
            "G3-3-F", "Sister", 111);
    }

    /// <summary>
    /// Tests identification of sons and daughters.
    /// </summary>
    [Fact]
    public async Task Tree_IdentifiesSonsAndDaughters() {
        var results = await GetRelationshipsAsync();

        AssertRelationship(results,
            "G4-1-M", "Son", 1);

        AssertRelationship(results,
            "G4-3-F", "Daughter", 1);
    }

    /// <summary>
    /// Tests identification of grandsons and granddaughters.
    /// </summary>
    [Fact]
    public async Task Tree_IdentifiesGrandsonsAndGranddaughters() {
        var results = await GetRelationshipsAsync();

        AssertRelationship(results,
            "G5-1-M", "Grandson", 2);

        AssertRelationship(results,
            "G5-3-F", "Granddaughter", 2);
    }

    /// <summary>
    /// Tests identification of paternal aunts and uncles,
    /// including an uncle related through marriage.
    /// </summary>
    [Fact]
    public async Task Tree_IdentifiesPaternalAuntsAndUncles() {
        var results = await GetRelationshipsAsync();

        AssertRelationship(results,
            "G2-3-F", "Paternal Aunt", 121);

        AssertRelationship(results,
            "G2-4-M-Spouse", "Paternal Uncle (by marriage)", 10121);
    }

    /// <summary>
    /// Tests identification of cousins on the paternal side
    /// of the family.
    /// </summary>
    [Fact]
    public async Task Tree_IdentifiesPaternalCousins() {
        var results = await GetRelationshipsAsync();

        AssertRelationship(results,
            "G3-5-M", "Paternal Cousin", 122);

        AssertRelationship(results,
            "G3-7-F", "Paternal Cousin", 122);
    }

    /// <summary>
    /// Tests identification of cousins on the maternal side
    /// using a different starting person.
    /// </summary>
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


    /// <summary>
    /// Tests identification of nieces and nephews through the
    /// starting person's siblings.
    /// </summary>
    [Fact]
    public async Task Tree_IdentifiesNiecesAndNephews() {
        var results = await GetRelationshipsAsync();

        AssertRelationship(results,
            "G4-5-M", "Nephew", 112);

        AssertRelationship(results,
            "G4-7-F", "Niece", 112);
    }

    /// <summary>
    /// Tests identification of grandnieces and grandnephews
    /// through the starting person's siblings and their descendants.
    /// </summary>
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

    /// <summary>
    /// Tests identification of a husband when the starting person
    /// is the wife.
    /// </summary>
    [Fact]
    public async Task Tree_IdentifiesHusband() {
        var results = await GetRelationshipsAsync(
            "G3-2-F-Spouse",
            "Synthetic Test");

        AssertRelationship(results,
            "G3-1-M", "Synthetic Test",
            "Husband", 1000);
    }

    /// <summary>
    /// Tests identification of a wife when the starting person
    /// is the husband.
    /// </summary>
    [Fact]
    public async Task Tree_IdentifiesWife() {
        var results = await GetRelationshipsAsync(
            "G3-1-M",
            "Synthetic Test");

        AssertRelationship(results,
            "G3-2-F-Spouse", "Synthetic Test",
            "Wife", 1000);
    }

    /// <summary>
    /// Loads the default starting person's family graph and
    /// returns the relationships identified by the algorithm.
    /// </summary>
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

    /// <summary>
    /// Loads a specified person's family graph and returns
    /// the relationships identified from that person.
    /// </summary>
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

    /// <summary>
    /// Verifies a person's relationship description and lineage
    /// using their first name and the default synthetic last name.
    /// </summary>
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

    /// <summary>
    /// Verifies a person's relationship description and lineage
    /// using their first and last names.
    /// </summary>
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

    /// <summary>
    /// Creates and configures an EF Core database context using
    /// the PostgreSQL connection string and database enum mappings.
    /// </summary>
    private static async Task<FamilyTreeDbContext> CreateDbContextAsync() {

        var directory = FindApplicationDirectory();

        var configuration = TestDatabaseConfiguration.Build(directory);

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
                        npgsqlOptions.MapEnum<MemberVisibility>(
                            "member_visibility");
                    })
                .Options;

        return new FamilyTreeDbContext(options);
    }

    /// <summary>
    /// Locates the application directory by searching upward
    /// from the test output directory and current working directory.
    /// </summary>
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
    
    /// <summary>
    /// Tests identification of first, second and third cousins
    /// once or more times removed.
    /// </summary>
    [Theory]
    [InlineData(123, GenderEnum.Male,
        "Paternal First Cousin Once Removed")]
    [InlineData(124, GenderEnum.Female,
        "Paternal First Cousin Twice Removed")]
    [InlineData(232, GenderEnum.Male,
        "Maternal First Cousin Once Removed")]
    [InlineData(234, GenderEnum.Female,
        "Maternal Second Cousin Once Removed")]
    [InlineData(243, GenderEnum.Male,
        "Maternal Second Cousin Once Removed")]
    public void PrintRelationship_IdentifiesCousinRemovedRelationships(
        int lineage,
        GenderEnum gender,
        string expectedRelationship)
    {
        var result = FamilyRelationsIdentifier.PrintRelationship(
            gender,
            lineage);

        Assert.Equal(expectedRelationship, result);
    }

    /// <summary>
    /// Tests identification of cousin relationships involving
    /// a marriage relationship.
    /// </summary>
    [Theory]
    [InlineData(1123, GenderEnum.Male,
        "Paternal First Cousin Once Removed-in-law")]
    [InlineData(1124, GenderEnum.Female,
        "Paternal First Cousin Twice Removed-in-law")]
    [InlineData(1232, GenderEnum.Male,
        "Maternal First Cousin Once Removed-in-law")]
    public void PrintRelationship_IdentifiesCousinRemovedInLaws(
        int lineage,
        GenderEnum gender,
        string expectedRelationship)
    {
        var result = FamilyRelationsIdentifier.PrintRelationship(
            gender,
            lineage);

        Assert.Equal(expectedRelationship, result);
    }

    /// <summary>
    /// Ensures existing first-cousin relationships continue
    /// to work after introducing cousin-removal identification.
    /// </summary>
    [Theory]
    [InlineData(122, GenderEnum.Male, "Paternal Cousin")]
    [InlineData(222, GenderEnum.Female, "Maternal Cousin")]
    public void PrintRelationship_ExistingCousinsRemainUnchanged(
        int lineage,
        GenderEnum gender,
        string expectedRelationship)
    {
        var result = FamilyRelationsIdentifier.PrintRelationship(
            gender,
            lineage);

        Assert.Equal(expectedRelationship, result);
    }
 
    /// <summary>
    /// Tests identification of first cousins once removed
    /// using the PostgreSQL synthetic family dataset.
    /// </summary>
    /// <summary>
    /// Tests identification of second cousins once removed.
    /// </summary>

    [Fact]
    public async Task Tree_IdentifiesPaternalFirstCousinsOnceRemoved()
    {
        var results = await GetRelationshipsAsync(
            "G5-1-M",
            "Synthetic Test");

        AssertRelationship(
            results,
            "G4-5-M",
            "Paternal First Cousin Once Removed",
            132);
    }
    [Fact]
    public async Task Tree_IdentifiesPaternalFirstCousinsOnceRemovedFromOppositePerspective()
    {
        var results = await GetRelationshipsAsync(
            "G4-1-M",
            "Synthetic Test");

        AssertRelationship(
            results,
            "G5-11-F",
            "Paternal First Cousin Once Removed",
            123);
    }

    [Fact]
    public async Task Tree_IdentifiesMaternalFirstCousinsOnceRemoved()
    {
        var results = await GetRelationshipsAsync(
            "G5-7-F",
            "Synthetic Test");

        AssertRelationship(
            results,
            "G4-5-M",
            "Maternal First Cousin Once Removed",
            232);
    }
    [Fact]
    public async Task Tree_IdentifiesMaternalFirstCousinsOnceRemovedFromOppositePerspective()
    {
        var results = await GetRelationshipsAsync(
            "G4-5-M",
            "Synthetic Test");

        AssertRelationship(
            results,
            "G5-7-F",
            "Maternal First Cousin Once Removed",
            223);
    }

    /// <summary>
    /// Tests identification of second cousins using the
    /// PostgreSQL synthetic family dataset.
    /// </summary>
    [Fact]
    public async Task Tree_IdentifiesPaternalSecondCousins()
    {
        var results = await GetRelationshipsAsync(
            "G4-1-M",
            "Synthetic Test");

        AssertRelationship(
            results,
            "G4-11-F",
            "Paternal Second Cousin",
            133);
    }

    [Fact]
    public async Task Tree_IdentifiesMaternalSecondCousins()
    {
        var results = await GetRelationshipsAsync(
            "G4-7-F",
            "Synthetic Test");

        AssertRelationship(
            results,
            "G4-9-M",
            "Maternal Second Cousin",
            233);
    }

    /// <summary>
    /// Tests identification of second cousins once removed.
    /// </summary>

    [Fact]
    public async Task Tree_IdentifiesPaternalSecondCousinsOnceRemoved()
    {
        var results = await GetRelationshipsAsync(
            "G5-1-M",
            "Synthetic Test");

        AssertRelationship(
            results,
            "G4-9-M",
            "Paternal Second Cousin Once Removed",
            143);
    }
    [Fact]
    public async Task Tree_IdentifiesPaternalSecondCousinsOnceRemovedFromOppositePerspective()
    {
        var results = await GetRelationshipsAsync(
            "G4-9-M",
            "Synthetic Test");

        AssertRelationship(
            results,
            "G5-1-M",
            "Paternal Second Cousin Once Removed",
            134);
    }

    [Fact]
    public async Task Tree_IdentifiesMaternalSecondCousinsOnceRemoved()
    {
        var results = await GetRelationshipsAsync(
            "G5-5-M",
            "Synthetic Test");

        AssertRelationship(
            results,
            "G4-15-F",
            "Maternal Second Cousin Once Removed",
            243);
    }
    [Fact]
    public async Task Tree_IdentifiesMaternalSecondCousinsOnceRemovedFromOppositePerspective()
    {
        var results = await GetRelationshipsAsync(
            "G4-15-F",
            "Synthetic Test");

        AssertRelationship(
            results,
            "G5-5-M",
            "Maternal Second Cousin Once Removed",
            234);
    }

}

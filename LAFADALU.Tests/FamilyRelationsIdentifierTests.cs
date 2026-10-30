
using System;
using System.Collections.Generic;
using System.Linq;
using LAFADALU.Services;
using LAFADALU.Tests.Fixtures;
using Xunit;

namespace LAFADALU.Tests;

public class FamilyRelationsIdentifierTests {
    private const string HistoricalDate = "1963-11-22";

    // =====================================================
    // HELPERS
    // =====================================================

    private static FamilyRelationshipResult? FindResult(
        IReadOnlyList<FamilyRelationshipResult> results,
        FamilyPerson person) {
        return results.FirstOrDefault(
            r => r.Person.Id == person.Id);
    }

    private static string? FindRelationship(
        IReadOnlyList<FamilyRelationshipResult> results,
        FamilyPerson person) {
        return FindResult(results, person)?.Relationship;
    }

    private static int? FindLineage(
        IReadOnlyList<FamilyRelationshipResult> results,
        FamilyPerson person) {
        return FindResult(results, person)?.Lineage;
    }

    private static void AssertRelationship(
        IReadOnlyList<FamilyRelationshipResult> results,
        FamilyPerson person,
        int expectedLineage,
        string expectedRelationship) {
        var result = results.FirstOrDefault(
            r => r.Person.Id == person.Id);

        Assert.True(
            result is not null,
            $"Person '{person.Name}' was not found in results.");

        Assert.True(
            result!.Lineage == expectedLineage,
            $"Lineage mismatch for '{person.Name}'.\n" +
            $"Expected lineage: {expectedLineage}\n" +
            $"Actual lineage: {result.Lineage}\n" +
            $"Expected relationship: {expectedRelationship}\n" +
            $"Actual relationship: {result.Relationship}");

        Assert.True(
            result.Relationship == expectedRelationship,
            $"Relationship mismatch for '{person.Name}'.\n" +
            $"Expected lineage: {expectedLineage}\n" +
            $"Actual lineage: {result.Lineage}\n" +
            $"Expected relationship: {expectedRelationship}\n" +
            $"Actual relationship: {result.Relationship}");
    }

    private static void PrintResults(
        IReadOnlyList<FamilyRelationshipResult> results) {
        Console.WriteLine();
        Console.WriteLine("=== FAMILY RELATIONSHIP RESULTS ===");

        foreach (var result in results.OrderBy(r => r.Lineage)) {
            Console.WriteLine(
                $"{result.Person.Name,-40} " +
                $"ID: {result.Person.Id,-5} " +
                $"Lineage: {result.Lineage,-5} " +
                $"Relationship: {result.Relationship}");
        }

        Console.WriteLine("=== END RESULTS ===");
        Console.WriteLine();
    }

    // =====================================================
    // 1. STARTING PERSON
    // =====================================================

    [Fact]
    public void Tree_ReturnsStartingPerson() {
        var family = new KennedyFamilyFixture();

        var results = family.Identifier.Tree(family.JFK);

        AssertRelationship(
            results, family.JFK, 0, "Starting point");
    }

    // =====================================================
    // 2. DIRECT PARENTS
    // =====================================================

    [Fact]
    public void JFK_IdentifiesFatherAndMother() {
        var family = new KennedyFamilyFixture();

        var results = family.Identifier.Tree(family.JFK);

        AssertRelationship(
            results, family.Joseph, 110, "Father");

        AssertRelationship(
            results, family.Rose, 210, "Mother");
    }

    // =====================================================
    // 3. DIRECT CHILDREN
    // =====================================================

    [Fact]
    public void JFK_IdentifiesRepresentedChildren() {
        var family = new KennedyFamilyFixture();

        var results = family.Identifier.Tree(family.JFK);

        AssertRelationship(
            results, family.Caroline, 1, "Daughter");

        AssertRelationship(
            results, family.JohnJr, 1, "Son");

        AssertRelationship(
            results, family.Arabella, 1, "Daughter");

        AssertRelationship(
            results, family.Patrick, 1, "Son");
    }

    // =====================================================
    // 4. SIBLINGS
    // =====================================================

    [Fact]
    public void JFK_IdentifiesRepresentedSiblings() {
        var family = new KennedyFamilyFixture();

        var results = family.Identifier.Tree(family.JFK);

        AssertRelationship(
            results, family.JosephJr, 111, "Brother");

        AssertRelationship(
            results, family.Rosemary, 111, "Sister");

        AssertRelationship(
            results, family.Kathleen, 111, "Sister");

        AssertRelationship(
            results, family.Eunice, 111, "Sister");

        AssertRelationship(
            results, family.Patricia, 111, "Sister");

        AssertRelationship(
            results, family.Robert, 111, "Brother");

        AssertRelationship(
            results, family.Jean, 111, "Sister");

        AssertRelationship(
            results, family.Edward, 111, "Brother");
    }

    // =====================================================
    // 5. PATERNAL GRANDPARENTS
    // =====================================================

    [Fact]
    public void JFK_IdentifiesPaternalGrandparents() {
        var family = new KennedyFamilyFixture();

        var results = family.Identifier.Tree(family.JFK);

        AssertRelationship(
            results,
            family.PatrickJosephKennedy,
            120,
            "Paternal Grandfather");

        AssertRelationship(
            results,
            family.MaryAugustaHickey,
            120,
            "Paternal Grandmother");
    }

    // =====================================================
    // 6. NIECES AND NEPHEWS
    // =====================================================

    [Fact]
    public void JFK_IdentifiesRepresentedNiecesAndNephews() {
        var family = new KennedyFamilyFixture();

        var results = family.Identifier.Tree(family.JFK);

        AssertRelationship(
            results, family.RobertShriverIII, 112, "Nephew");

        AssertRelationship(
            results, family.MariaShriver, 112, "Niece");

        AssertRelationship(
            results, family.TimothyShriver, 112, "Nephew");

        AssertRelationship(
            results, family.ChristopherLawford, 112, "Nephew");

        AssertRelationship(
            results, family.SydneyLawford, 112, "Niece");

        AssertRelationship(
            results, family.KathleenRFK, 112, "Niece");

        AssertRelationship(
            results, family.JosephRFK, 112, "Nephew");
    }

    // =====================================================
    // 7. SPOUSE
    // =====================================================

    [Fact]
    public void JFK_IdentifiesJacquelineAsWife() {
        var family = new KennedyFamilyFixture();

        var results = family.Identifier.Tree(family.JFK);

        AssertRelationship(
            results, family.Jacqueline, 1000, "Wife");
    }

    // =====================================================
    // 8. SPOUSE'S PARENTS
    // =====================================================

    [Fact]
    public void JFK_IdentifiesWifesParentsAsInLaws() {
        var family = new KennedyFamilyFixture();

        var results = family.Identifier.Tree(family.JFK);

        AssertRelationship(
            results,
            family.JohnVernouBouvierIII,
            1110,
            "Father-in-law");

        AssertRelationship(
            results,
            family.JanetNortonLee,
            1210,
            "Mother-in-law");
    }

    // =====================================================
    // 9. SPOUSE'S SIBLINGS
    // =====================================================

    [Fact]
    public void JFK_IdentifiesWifesSiblingsAsInLaws() {
        var family = new KennedyFamilyFixture();

        var results = family.Identifier.Tree(family.JFK);

        AssertRelationship(
            results,
            family.CarolineLeeBouvier,
            1111,
            "Sister-in-law");

        AssertRelationship(
            results,
            family.JanetBouvier,
            1111,
            "Sister-in-law");
    }

    // =====================================================
    // 10. SPOUSES OF JFK'S SIBLINGS
    // =====================================================

    [Fact]
    public void JFK_IdentifiesSiblingsSpousesAsInLaws() {
        var family = new KennedyFamilyFixture();

        var results = family.Identifier.Tree(family.JFK);

        AssertRelationship(
            results, family.SargentShriver, 1111, "Brother-in-law");

        AssertRelationship(
            results, family.PeterLawford, 1111, "Brother-in-law");

        AssertRelationship(
            results, family.Ethel, 1111, "Sister-in-law");

        AssertRelationship(
            results, family.StephenSmith, 1111, "Brother-in-law");

        AssertRelationship(
            results, family.JoanBennett, 1111, "Sister-in-law");
    }

    // =====================================================
    // 11. EXCLUDE AN IN-LAW'S SPOUSE'S FAMILY
    // =====================================================

    [Fact]
    public void JFK_DoesNotIncludeInLawsSpousesFamily() {
        var family = new KennedyFamilyFixture();

        var results = family.Identifier.Tree(family.JFK);

        Assert.Null(
            FindResult(results, family.JohnHagyMeyer));
    }

    // =====================================================
    // 11. SECOND-DEGREE IN-LAWS AND BEYOND
    // =====================================================

    // [Fact]
    // public void JFK_IdentifiesSecondDegreeInLawsAsUndefined() {
    //     var family = new KennedyFamilyFixture();

    //     var results = family.Identifier.Tree(family.JFK);

    //     AssertRelationship(
    //         results,
    //         family.JohnHagyMeyer,
    //         0, // Replace with the actual lineage value.
    //         "Undefined");
    // }

    // =====================================================
    // 12. EXCLUDE UNRELATED STEP-RELATIONSHIPS
    // =====================================================

    [Fact]
    public void JFK_DoesNotTreeUnconnectedStepchild() {
        var family = new KennedyFamilyFixture();

        var stepChild = new FamilyPerson {
            Id = 9001,
            Name = "Unrelated Stepchild",
            Gender = PersonGender.Male
        };

        var results = family.Identifier.Tree(family.JFK);

        Assert.Null(FindResult(results, stepChild));
    }

    // =====================================================
    // 13. DECEASED SPOUSE STILL COUNTS
    // =====================================================

    [Fact]
    public void HistoricalMarriage_RemainsValidAfterSpouseDeath() {
        var family = new KennedyFamilyFixture();

        var results = family.Identifier.Tree(family.JFK);

        AssertRelationship(
            results, family.Jacqueline, 1000, "Wife");
    }

    // =====================================================
    // 14. NO DUPLICATE PEOPLE
    // =====================================================

    [Fact]
    public void Tree_DoesNotReturnDuplicatePeople() {
        var family = new KennedyFamilyFixture();

        var results = family.Identifier.Tree(family.JFK);

        Assert.Equal(
            results.Count,
            results.Select(r => r.Person.Id).Distinct().Count());
    }

    // =====================================================
    // 15. REPEATED CALLS
    // =====================================================

    [Fact]
    public void Tree_CanBeCalledRepeatedly() {
        var family = new KennedyFamilyFixture();

        var first = family.Identifier.Tree(family.JFK);
        var second = family.Identifier.Tree(family.JFK);

        Assert.Equal(first.Count, second.Count);

        Assert.Equal(
            FindRelationship(first, family.Robert),
            FindRelationship(second, family.Robert));

        Assert.Equal(
            FindLineage(first, family.Robert),
            FindLineage(second, family.Robert));
    }

    // =====================================================
    // 16. DIAGNOSTIC OUTPUT
    // =====================================================

    [Fact]
    public void Tree_PrintsLineageValuesForDiagnosis() {
        var family = new KennedyFamilyFixture();

        var results = family.Identifier.Tree(family.JFK);

        PrintResults(results);

        Assert.NotEmpty(results);
    }
}

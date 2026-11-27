
// using Xunit;
// using LafadaluFamilyTree.Data;
// using LafadaluFamilyTree.Models;
// using LAFADALU.Services;
// using Microsoft.EntityFrameworkCore;
// using Microsoft.Extensions.Configuration;

// namespace FamilyTree.Tests.Integration;

// public class CousinRelationshipTests {
//     // Existing synthetic database tree.
//     private const long FamilyTreeId = 2;

//     // These tests must use the seeded PostgreSQL database.
//     // No mocked members or mocked parent-child relationships.

//     public static TheoryData<long, long, string> CousinCases => new()
//     {
//         // First cousins
//         { 102, 104, "First Cousin" },
//         { 102, 106, "First Cousin" },
//         { 102, 108, "First Cousin" },
//         { 110, 112, "First Cousin" },
//         { 114, 116, "First Cousin" },
//         { 118, 120, "First Cousin" },

//         // First cousins once removed
//         { 110, 126, "First Cousin Once Removed" },
//         { 110, 128, "First Cousin Once Removed" },
//         { 112, 130, "First Cousin Once Removed" },
//         { 114, 134, "First Cousin Once Removed" },
//         { 118, 142, "First Cousin Once Removed" },

//         // Second cousins
//         { 126, 130, "Second Cousin" },
//         { 126, 132, "Second Cousin" },
//         { 134, 138, "Second Cousin" },
//         { 142, 144, "Second Cousin" },
//         { 150, 152, "Second Cousin" },

//         // Second cousins once removed
//         { 126, 134, "Second Cousin Once Removed" },
//         { 126, 136, "Second Cousin Once Removed" },
//         { 130, 138, "Second Cousin Once Removed" },
//         { 142, 150, "Second Cousin Once Removed" },

//         // Second cousins twice removed
//         { 126, 142, "Second Cousin Twice Removed" },
//         { 126, 144, "Second Cousin Twice Removed" },
//         { 130, 150, "Second Cousin Twice Removed" }
//     };

//     private readonly IRelationshipService _relationshipService;

//     public CousinRelationshipTests(
//         IRelationshipService relationshipService) {
//         _relationshipService = relationshipService;
//     }

//     [Theory]
//     [MemberData(nameof(CousinCases))]
//     public async Task Should_Return_Expected_Cousin_Relationship(
//         long personAId,
//         long personBId,
//         string expectedRelationship) {
//         var relationship = await _relationshipService
//             .GetRelationshipAsync(
//                 FamilyTreeId,
//                 personAId,
//                 personBId);

//         Assert.Equal(
//             expectedRelationship,
//             relationship);
//     }

//     [Theory]
//     [MemberData(nameof(CousinCases))]
//     public async Task Cousin_Relationship_Should_Be_Symmetrical(
//         long personAId,
//         long personBId,
//         string expectedRelationship) {
//         var forward = await _relationshipService
//             .GetRelationshipAsync(
//                 FamilyTreeId,
//                 personAId,
//                 personBId);

//         var reverse = await _relationshipService
//             .GetRelationshipAsync(
//                 FamilyTreeId,
//                 personBId,
//                 personAId);

//         Assert.Equal(expectedRelationship, forward);
//         Assert.Equal(expectedRelationship, reverse);
//     }

//     [Theory]
//     [InlineData(102)]
//     [InlineData(110)]
//     [InlineData(126)]
//     [InlineData(142)]
//     public async Task Person_Should_Not_Be_Their_Own_Cousin(
//         long memberId) {
//         var relationship = await _relationshipService
//             .GetRelationshipAsync(
//                 FamilyTreeId,
//                 memberId,
//                 memberId);

//         Assert.NotEqual("First Cousin", relationship);
//         Assert.NotEqual("Second Cousin", relationship);
//         Assert.DoesNotContain("Removed", relationship);
//     }

//     [Theory]
//     [InlineData(96, 98)]
//     [InlineData(98, 102)]
//     [InlineData(102, 110)]
//     [InlineData(110, 126)]
//     public async Task Direct_Ancestors_Should_Not_Be_Classified_As_Cousins(
//         long ancestorId,
//         long descendantId) {
//         var relationship = await _relationshipService
//             .GetRelationshipAsync(
//                 FamilyTreeId,
//                 ancestorId,
//                 descendantId);

//         Assert.DoesNotContain("Cousin", relationship);
//     }

//     [Theory]
//     [InlineData(96, 97)]
//     [InlineData(98, 99)]
//     [InlineData(100, 101)]
//     [InlineData(110, 111)]
//     public async Task Spouses_Should_Not_Be_Classified_As_Cousins(
//         long spouseAId,
//         long spouseBId) {
//         var relationship = await _relationshipService
//             .GetRelationshipAsync(
//                 FamilyTreeId,
//                 spouseAId,
//                 spouseBId);

//         Assert.DoesNotContain("Cousin", relationship);
//     }

//     [Theory]
//     [InlineData(126, 142)]
//     [InlineData(126, 144)]
//     [InlineData(130, 150)]
//     public async Task Second_Cousin_Twice_Removed_Should_Be_Recognized(
//         long personAId,
//         long personBId) {
//         var relationship = await _relationshipService
//             .GetRelationshipAsync(
//                 FamilyTreeId,
//                 personAId,
//                 personBId);

//         Assert.Equal(
//             "Second Cousin Twice Removed",
//             relationship);
//     }
// }

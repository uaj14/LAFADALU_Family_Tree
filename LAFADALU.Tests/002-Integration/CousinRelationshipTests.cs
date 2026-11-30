using LafadaluFamilyTree.Models;
using LAFADALU.Services;

namespace LAFADALU.Tests.Integration;

public class CousinRelationshipTests
{
    [Theory]
    [InlineData(144, GenderEnum.Male, "Paternal Third Cousin")]
    [InlineData(244, GenderEnum.Female, "Maternal Third Cousin")]
    [InlineData(145, GenderEnum.Female, "Paternal Third Cousin Once Removed")]
    [InlineData(154, GenderEnum.Male, "Paternal Third Cousin Once Removed")]
    [InlineData(246, GenderEnum.Male, "Maternal Third Cousin Twice Removed")]
    [InlineData(264, GenderEnum.Female, "Maternal Third Cousin Twice Removed")]
    [InlineData(148, GenderEnum.Male, "Paternal Third Cousin 4 Times Removed")]
    public void PrintRelationship_IdentifiesThirdCousinsAndRemovals(
        int lineage,
        GenderEnum gender,
        string expectedRelationship)
    {
        var result = FamilyRelationsIdentifier.PrintRelationship(gender, lineage);

        Assert.Equal(expectedRelationship, result);
    }

    [Theory]
    [InlineData(1144, GenderEnum.Male, "Paternal Third Cousin-in-law")]
    [InlineData(1245, GenderEnum.Female, "Maternal Third Cousin Once Removed-in-law")]
    [InlineData(1246, GenderEnum.Male, "Maternal Third Cousin Twice Removed-in-law")]
    public void PrintRelationship_IdentifiesThirdCousinInLaws(
        int lineage,
        GenderEnum gender,
        string expectedRelationship)
    {
        var result = FamilyRelationsIdentifier.PrintRelationship(gender, lineage);

        Assert.Equal(expectedRelationship, result);
    }
}

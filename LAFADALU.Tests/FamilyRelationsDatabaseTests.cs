[Fact]
public async Task LoadFamilyGraph_ReturnsStartingPerson()
{
    // Arrange
    var familyTreeId = /* actual tree ID */;
    var jfkId = /* actual JFK member ID */;

    // Act
    var startingPerson = await loader.LoadFamilyGraphAsync(
        familyTreeId,
        jfkId);

    // Assert
    Assert.NotNull(startingPerson);
    Assert.Equal(jfkId, startingPerson.Id);
}
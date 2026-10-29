using LAFADALU.Services;
using Xunit;

namespace LAFADALU.Tests;

public class FamilyRelationsIdentifierTests
{
    [Fact]
    public void Identify_ReturnsFatherAndMother()
    {
        var father = new FamilyPerson
        {
            Id = 1,
            Name = "Father",
            Gender = PersonGender.Male
        };

        var mother = new FamilyPerson
        {
            Id = 2,
            Name = "Mother",
            Gender = PersonGender.Female
        };

        var child = new FamilyPerson
        {
            Id = 3,
            Name = "Child",
            Gender = PersonGender.Male,
            Father = father,
            Mother = mother
        };

        father.Children.Add(child);
        mother.Children.Add(child);

        var identifier = new FamilyRelationsIdentifier();

        var results = identifier.Identify(child);

        Assert.Contains(results, r =>
            r.Person.Id == 1 &&
            r.Relationship == "Father");

        Assert.Contains(results, r =>
            r.Person.Id == 2 &&
            r.Relationship == "Mother");

        Assert.Contains(results, r =>
            r.Person.Id == 3 &&
            r.Relationship == "Starting point");
    }
}
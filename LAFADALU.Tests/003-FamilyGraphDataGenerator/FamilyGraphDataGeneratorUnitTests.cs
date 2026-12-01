using LafadaluFamilyTree.Models;
using LAFADALU.Services.FamilyGraph;
using LafadaluFamilyTree.Controllers;

namespace LAFADALU.Tests.FamilyGraph;

public sealed class FamilyGraphDataGeneratorUnitTests
{
    [Fact]
    public void Generate_AllTreeMembers_IncludesDisconnectedMembersAndDates()
    {
        var firstMember = new FamilyMember
        {
            Id = 1,
            FamilyTreeId = 4,
            FirstName = "Ada",
            LastName = "Lovelace",
            Gender = GenderEnum.Female,
            BirthDate = new DateOnly(1815, 12, 10),
            DeathDate = new DateOnly(1852, 11, 27)
        };
        var disconnectedMember = new FamilyMember
        {
            Id = 2,
            FamilyTreeId = 4,
            FirstName = "Alan",
            LastName = "Turing",
            Gender = GenderEnum.Male,
            BirthDate = new DateOnly(1912, 6, 23)
        };

        var graph = new FamilyGraphDataGenerator()
            .Generate([firstMember, disconnectedMember]);

        Assert.Equal(2, graph.Nodes.Count);
        Assert.Empty(graph.Links);
        Assert.Equal(firstMember.BirthDate, graph.Nodes[0].BirthDate);
        Assert.Equal(firstMember.DeathDate, graph.Nodes[0].DeathDate);
        Assert.Equal(disconnectedMember.BirthDate, graph.Nodes[1].BirthDate);
    }

    [Fact]
    public void Generate_AllTreeMembers_IncludesRelationshipBetweenMembers()
    {
        var parent = new FamilyMember
        {
            Id = 1,
            FamilyTreeId = 4,
            FirstName = "Parent",
            LastName = "Member",
            Gender = GenderEnum.Male
        };
        var child = new FamilyMember
        {
            Id = 2,
            FamilyTreeId = 4,
            FirstName = "Child",
            LastName = "Member",
            Gender = GenderEnum.Female
        };
        parent.Children.Add(new ParentChild
        {
            FamilyTreeId = 4,
            ParentId = parent.Id,
            ChildId = child.Id,
            Parent = parent,
            Child = child,
            Type = ParentChildType.Adoptive
        });

        var graph = new FamilyGraphDataGenerator()
            .Generate([parent, child]);

        var link = Assert.Single(graph.Links);
        Assert.Equal(parent.Id, link.Source);
        Assert.Equal(child.Id, link.Target);
        Assert.Equal("Adoptive", link.Relationship);
    }

    [Fact]
    public void TreeMemberResponse_HidesFieldsWithRestrictedVisibility()
    {
        var member = new FamilyMember
        {
            Id = 1,
            FamilyTreeId = 4,
            FirstName = "Private",
            LastName = "Member",
            Gender = GenderEnum.Female,
            BirthDate = new DateOnly(2000, 1, 1),
            BirthVisibility = MemberVisibility.MemberOnly,
            PhotoUrl = "photo.png",
            PhotoVisibility = MemberVisibility.AdminsEditors,
            Biography = "Private biography",
            BiographyVisibility = MemberVisibility.MemberOnly
        };

        var response = TreeMemberResponse.From(member);

        Assert.Null(response.BirthDate);
        Assert.Null(response.PhotoUrl);
        Assert.Null(response.Biography);
    }
}

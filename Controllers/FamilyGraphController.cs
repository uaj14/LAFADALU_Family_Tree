using LAFADALU.Services;
using LAFADALU.Services.FamilyGraph;
using LafadaluFamilyTree.Data;
using LafadaluFamilyTree.Models;
using LafadaluFamilyTree.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;

namespace LafadaluFamilyTree.Controllers;

/// <summary>A calculated relationship from one family-tree member to another.</summary>
public sealed record FamilyRelationshipResponse(
    long MemberId,
    int Lineage,
    string Label,
    string Category,
    string? Side,
    bool IsInLaw,
    bool IsAdoptive);

[ApiController]
[Authorize]
[ServiceFilter(typeof(TreeMembershipAuthorizationFilter))]
[Route("api/familytrees")]
[Route("api/trees")]
public sealed class FamilyGraphController : ControllerBase {
    private readonly FamilyRelationsDataLoader _dataLoader;
    private readonly FamilyGraphDataGenerator _graphGenerator;
    private readonly FamilyRelationsIdentifier _relationsIdentifier;
    private readonly FamilyTreeDbContext _context;

    public FamilyGraphController(
        FamilyRelationsDataLoader dataLoader,
        FamilyGraphDataGenerator graphGenerator,
        FamilyRelationsIdentifier relationsIdentifier,
        FamilyTreeDbContext context) {
        _dataLoader = dataLoader;
        _graphGenerator = graphGenerator;
        _relationsIdentifier = relationsIdentifier;
        _context = context;
    }

    [HttpGet("{treeId:long}/graph")]
    [ProducesResponseType(typeof(FamilyGraphData), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetFamilyGraph(
        long treeId,
        [FromQuery] long? startingPersonId = null,
        CancellationToken cancellationToken = default) {
        if (!await _context.FamilyTrees.AnyAsync(
                tree => tree.Id == treeId,
                cancellationToken)) {
            return NotFound();
        }

        var members = await _dataLoader.LoadFamilyTreeMembersAsync(
            treeId,
            cancellationToken);

        if (startingPersonId is not null &&
            members.All(m => m.Id != startingPersonId.Value)) {
            return NotFound(
                "The starting person does not belong to this family tree or is archived.");
        }

        return Ok(_graphGenerator.Generate(members));
    }

    [HttpGet("{treeId:long}/members/{startingPersonId:long}/relationships")]
    [ProducesResponseType(typeof(IReadOnlyList<FamilyRelationshipResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<FamilyRelationshipResponse>>> GetRelationships(
        long treeId,
        long startingPersonId,
        CancellationToken cancellationToken) {
        var startingPerson = await LoadStartingPersonAsync(
            treeId,
            startingPersonId,
            cancellationToken);

        if (startingPerson is null)
            return NotFound();

        var relationships = _relationsIdentifier.Tree(startingPerson)
            .Where(result => result.Person.Id != startingPersonId)
            .Select(ToResponse)
            .ToList();

        return Ok(relationships);
    }

    [HttpGet("{treeId:long}/relationship")]
    [ProducesResponseType(typeof(FamilyRelationshipResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FamilyRelationshipResponse?>> GetRelationship(
        long treeId,
        [FromQuery] long from,
        [FromQuery] long to,
        CancellationToken cancellationToken) {
        var startingPerson = await LoadStartingPersonAsync(
            treeId,
            from,
            cancellationToken);

        if (startingPerson is null)
            return NotFound();

        var targetExists = await _context.FamilyMembers.AnyAsync(
            member =>
                member.Id == to &&
                member.FamilyTreeId == treeId &&
                !member.IsArchived,
            cancellationToken);

        if (!targetExists)
            return NotFound();

        var relationship = _relationsIdentifier.Tree(startingPerson)
            .FirstOrDefault(result => result.Person.Id == to);

        return Ok(relationship is null ? null : ToResponse(relationship));
    }

    private async Task<FamilyMember?> LoadStartingPersonAsync(
        long treeId,
        long startingPersonId,
        CancellationToken cancellationToken) {
        if (!await _context.FamilyTrees.AnyAsync(
                tree => tree.Id == treeId,
                cancellationToken))
            return null;

        return await _dataLoader.LoadFamilyGraphAsync(
            treeId,
            startingPersonId,
            cancellationToken);
    }

    private static FamilyRelationshipResponse ToResponse(
        FamilyRelationshipResult result) {
        var label = result.Relationship;
        var category = GetCategory(label);
        var side = label.StartsWith("Paternal ", StringComparison.OrdinalIgnoreCase)
            ? "paternal"
            : label.StartsWith("Maternal ", StringComparison.OrdinalIgnoreCase)
                ? "maternal"
                : null;

        return new FamilyRelationshipResponse(
            result.Person.Id,
            result.Lineage,
            label,
            category,
            side,
            category == "in_law" || label.Contains("(by marriage)", StringComparison.OrdinalIgnoreCase),
            result.IsAdoptive);
    }

    private static string GetCategory(string label) {
        if (label.Contains("-in-law", StringComparison.OrdinalIgnoreCase) ||
            label.Contains("(by marriage)", StringComparison.OrdinalIgnoreCase))
            return "in_law";
        if (label.Contains("Grandparent", StringComparison.OrdinalIgnoreCase) ||
            label.Contains("Grandfather", StringComparison.OrdinalIgnoreCase) ||
            label.Contains("Grandmother", StringComparison.OrdinalIgnoreCase))
            return "grandparent";
        if (label.Contains("Grandchild", StringComparison.OrdinalIgnoreCase) ||
            label.Contains("Grandson", StringComparison.OrdinalIgnoreCase) ||
            label.Contains("Granddaughter", StringComparison.OrdinalIgnoreCase))
            return "grandchild";
        if (label.Contains("Father", StringComparison.OrdinalIgnoreCase) ||
            label.Contains("Mother", StringComparison.OrdinalIgnoreCase) ||
            label.Contains("Parent", StringComparison.OrdinalIgnoreCase))
            return "parent";
        if (label.Contains("Brother", StringComparison.OrdinalIgnoreCase) ||
            label.Contains("Sister", StringComparison.OrdinalIgnoreCase) ||
            label.Equals("Sibling", StringComparison.OrdinalIgnoreCase))
            return "sibling";
        if (label.Contains("Son", StringComparison.OrdinalIgnoreCase) ||
            label.Contains("Daughter", StringComparison.OrdinalIgnoreCase) ||
            label.Equals("Child", StringComparison.OrdinalIgnoreCase))
            return "child";
        if (label.Contains("Aunt", StringComparison.OrdinalIgnoreCase) ||
            label.Contains("Uncle", StringComparison.OrdinalIgnoreCase))
            return "aunt_uncle";
        if (label.Contains("Nephew", StringComparison.OrdinalIgnoreCase) ||
            label.Contains("Niece", StringComparison.OrdinalIgnoreCase))
            return "niece_nephew";
        if (label.Contains("Cousin", StringComparison.OrdinalIgnoreCase))
            return "cousin";
        if (label.Equals("Husband", StringComparison.OrdinalIgnoreCase) ||
            label.Equals("Wife", StringComparison.OrdinalIgnoreCase) ||
            label.Equals("Spouse", StringComparison.OrdinalIgnoreCase))
            return "spouse";
        return "other";
    }
}

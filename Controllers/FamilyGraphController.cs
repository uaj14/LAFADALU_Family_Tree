
using LafadaluFamilyTree.Data;
using LAFADALU.Services;
using LAFADALU.Services.FamilyGraph;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LafadaluFamilyTree.Controllers;

[ApiController]
[Route("api/familytrees")]
public sealed class FamilyGraphController : ControllerBase {
    private readonly FamilyTreeDbContext _context;
    private readonly FamilyRelationsDataLoader _dataLoader;
    private readonly FamilyGraphDataGenerator _graphGenerator;

    public FamilyGraphController(
        FamilyTreeDbContext context,
        FamilyRelationsDataLoader dataLoader,
        FamilyGraphDataGenerator graphGenerator) {
        _context = context;
        _dataLoader = dataLoader;
        _graphGenerator = graphGenerator;
    }

    /// <summary>
    /// Retrieves the family graph for a family tree.
    ///
    /// If no starting person is specified, the first member
    /// in the family tree is used as the starting point.
    ///
    /// The DataLoader retrieves the connected family graph.
    /// The generator converts it into nodes and links.
    /// ASP.NET Core automatically serializes the result to JSON.
    /// </summary>
    [HttpGet("{familyTreeId:long}/graph")]
    public async Task<IActionResult> GetFamilyGraph(
        long familyTreeId,
        [FromQuery] long? startingPersonId = null) {
        // Find a starting person if the caller did not specify one.
        var selectedPersonId = startingPersonId ??
            await _context.FamilyMembers
                .Where(m => m.FamilyTreeId == familyTreeId)
                .OrderBy(m => m.Id)
                .Select(m => (long?)m.Id)
                .FirstOrDefaultAsync();

        // No members were found in this family tree.
        if (selectedPersonId is null) {
            return NotFound(
                $"No family members found in family tree {familyTreeId}.");
        }

        // Make sure the specified starting person belongs to this tree.
        var personExists = await _context.FamilyMembers.AnyAsync(m =>
            m.Id == selectedPersonId.Value &&
            m.FamilyTreeId == familyTreeId);

        if (!personExists) {
            return NotFound(
                "The starting person does not belong to this family tree.");
        }

        // Load the connected family graph from PostgreSQL.
        var loadedGraph = await _dataLoader.LoadFamilyGraphAsync(
            familyTreeId,
            selectedPersonId.Value);

        if (loadedGraph is null) {
            return NotFound("The family graph could not be loaded.");
        }

        // Convert the loaded graph into D3-compatible nodes and links.
        var graph = _graphGenerator.Generate(loadedGraph);

        // ASP.NET Core automatically converts the result into JSON.
        return Ok(graph);
    }
}

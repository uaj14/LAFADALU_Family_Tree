using LAFADALU.Services;
using LAFADALU.Services.FamilyGraph;
using LafadaluFamilyTree.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;

namespace LafadaluFamilyTree.Controllers;

[ApiController]
[Route("api/familytrees")]
[Route("api/trees")]
public sealed class FamilyGraphController : ControllerBase {
    private readonly FamilyRelationsDataLoader _dataLoader;
    private readonly FamilyGraphDataGenerator _graphGenerator;
    private readonly FamilyTreeDbContext _context;

    public FamilyGraphController(
        FamilyRelationsDataLoader dataLoader,
        FamilyGraphDataGenerator graphGenerator,
        FamilyTreeDbContext context) {
        _dataLoader = dataLoader;
        _graphGenerator = graphGenerator;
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
}

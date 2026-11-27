using LAFADALU.Services;
using LAFADALU.Services.FamilyGraph;
using Microsoft.AspNetCore.Mvc;

namespace LafadaluFamilyTree.Controllers;

[ApiController]
[Route("api/familytrees")]
[Route("api/trees")]
public sealed class FamilyGraphController : ControllerBase {
    private readonly FamilyRelationsDataLoader _dataLoader;
    private readonly FamilyGraphDataGenerator _graphGenerator;

    public FamilyGraphController(
        FamilyRelationsDataLoader dataLoader,
        FamilyGraphDataGenerator graphGenerator) {
        _dataLoader = dataLoader;
        _graphGenerator = graphGenerator;
    }

    [HttpGet("{treeId:long}/graph")]
    [ProducesResponseType(typeof(FamilyGraphData), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetFamilyGraph(
        long treeId,
        [FromQuery] long? startingPersonId = null,
        CancellationToken cancellationToken = default) {
        var members = await _dataLoader.LoadFamilyTreeMembersAsync(
            treeId,
            cancellationToken);

        if (members.Count == 0) {
            return NotFound(
                $"No active family members found in family tree {treeId}.");
        }

        if (startingPersonId is not null &&
            members.All(m => m.Id != startingPersonId.Value)) {
            return NotFound(
                "The starting person does not belong to this family tree or is archived.");
        }

        return Ok(_graphGenerator.Generate(members));
    }
}

using LafadaluFamilyTree.Data;
using LafadaluFamilyTree.Models;
using LafadaluFamilyTree.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LafadaluFamilyTree.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
[ServiceFilter(typeof(TreeMembershipAuthorizationFilter))]
public sealed class MarriagesController : ControllerBase
{
    private readonly FamilyTreeDbContext _context;

    public MarriagesController(FamilyTreeDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Marriage>>> GetMarriages(
        [FromQuery] long? treeId,
        CancellationToken cancellationToken)
    {
        if (treeId is null)
            return BadRequest("A treeId query parameter is required.");

        return await _context.Marriages
            .AsNoTracking()
            .Where(marriage =>
                marriage.FamilyTreeId == treeId.Value &&
                !marriage.Spouse1.IsArchived &&
                !marriage.Spouse2.IsArchived)
            .ToListAsync(cancellationToken);
    }

    [HttpGet("{spouse1Id:long}/{spouse2Id:long}")]
    public async Task<ActionResult<Marriage>> GetMarriage(
        long spouse1Id,
        long spouse2Id,
        CancellationToken cancellationToken)
    {
        var marriage = await _context.Marriages
            .AsNoTracking()
            .SingleOrDefaultAsync(
                candidate =>
                    candidate.Spouse1Id == spouse1Id &&
                    candidate.Spouse2Id == spouse2Id &&
                    !candidate.Spouse1.IsArchived &&
                    !candidate.Spouse2.IsArchived,
                cancellationToken);

        return marriage is null ? NotFound() : marriage;
    }

    [HttpPut("{spouse1Id:long}/{spouse2Id:long}")]
    public async Task<IActionResult> PutMarriage(
        long spouse1Id,
        long spouse2Id,
        Marriage request,
        CancellationToken cancellationToken)
    {
        if (spouse1Id != request.Spouse1Id || spouse2Id != request.Spouse2Id)
            return BadRequest();

        var marriage = await _context.Marriages.SingleOrDefaultAsync(
            candidate =>
                candidate.Spouse1Id == spouse1Id &&
                candidate.Spouse2Id == spouse2Id,
            cancellationToken);

        if (marriage is null)
            return NotFound();

        if (marriage.FamilyTreeId != request.FamilyTreeId)
            return BadRequest("A marriage cannot be moved to another tree.");

        marriage.DateMarried = request.DateMarried;
        marriage.DateDivorced = request.DateDivorced;
        await _context.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpPost]
    public async Task<ActionResult<Marriage>> PostMarriage(
        Marriage request,
        CancellationToken cancellationToken)
    {
        var activeMemberCount = await _context.FamilyMembers.CountAsync(member =>
                member.FamilyTreeId == request.FamilyTreeId &&
                !member.IsArchived &&
                (member.Id == request.Spouse1Id || member.Id == request.Spouse2Id),
            cancellationToken);
        if (request.Spouse1Id == request.Spouse2Id || activeMemberCount != 2)
            return NotFound("Both spouses must be active members of the specified tree.");

        if (await DirectRelationshipRules.HasRelationshipAsync(
                _context,
                request.FamilyTreeId,
                request.Spouse1Id,
                request.Spouse2Id,
                cancellationToken))
        {
            return Conflict(DirectRelationshipRules.ConflictMessage);
        }

        var marriageToCreate = new Marriage
        {
            FamilyTreeId = request.FamilyTreeId,
            Spouse1Id = request.Spouse1Id,
            Spouse2Id = request.Spouse2Id,
            DateMarried = request.DateMarried,
            DateDivorced = request.DateDivorced
        };
        _context.Marriages.Add(marriageToCreate);
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (DirectRelationshipRules.IsRelationshipConflict(exception))
        {
            return Conflict(DirectRelationshipRules.ConflictMessage);
        }

        return CreatedAtAction(
            nameof(GetMarriage),
            new
            {
                spouse1Id = marriageToCreate.Spouse1Id,
                spouse2Id = marriageToCreate.Spouse2Id
            },
            marriageToCreate);
    }

    [HttpDelete("{spouse1Id:long}/{spouse2Id:long}")]
    public async Task<IActionResult> DeleteMarriage(
        long spouse1Id,
        long spouse2Id,
        CancellationToken cancellationToken)
    {
        var marriage = await _context.Marriages.SingleOrDefaultAsync(
            candidate =>
                candidate.Spouse1Id == spouse1Id &&
                candidate.Spouse2Id == spouse2Id,
            cancellationToken);

        if (marriage is null)
            return NotFound();

        _context.Marriages.Remove(marriage);
        await _context.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}

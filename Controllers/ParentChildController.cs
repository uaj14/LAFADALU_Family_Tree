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
public sealed class ParentChildController : ControllerBase
{
    private readonly FamilyTreeDbContext _context;

    public ParentChildController(FamilyTreeDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<ParentChild>>> GetParentChildren(
        [FromQuery] long? treeId,
        CancellationToken cancellationToken)
    {
        if (treeId is null)
            return BadRequest("A treeId query parameter is required.");

        return await _context.ParentChildren
            .AsNoTracking()
            .Where(link =>
                link.FamilyTreeId == treeId.Value &&
                !link.Parent.IsArchived &&
                !link.Child.IsArchived)
            .ToListAsync(cancellationToken);
    }

    [HttpGet("{parentId:long}/{childId:long}")]
    public async Task<ActionResult<ParentChild>> GetParentChild(
        long parentId,
        long childId,
        CancellationToken cancellationToken)
    {
        var link = await _context.ParentChildren
            .AsNoTracking()
            .SingleOrDefaultAsync(
                candidate =>
                    candidate.ParentId == parentId &&
                    candidate.ChildId == childId &&
                    !candidate.Parent.IsArchived &&
                    !candidate.Child.IsArchived,
                cancellationToken);

        return link is null ? NotFound() : link;
    }

    [HttpPut("{parentId:long}/{childId:long}")]
    public async Task<IActionResult> PutParentChild(
        long parentId,
        long childId,
        ParentChild request,
        CancellationToken cancellationToken)
    {
        if (parentId != request.ParentId || childId != request.ChildId)
            return BadRequest();

        var link = await _context.ParentChildren.SingleOrDefaultAsync(
            candidate =>
                candidate.ParentId == parentId &&
                candidate.ChildId == childId,
            cancellationToken);

        if (link is null)
            return NotFound();

        if (link.FamilyTreeId != request.FamilyTreeId)
            return BadRequest("A relationship cannot be moved to another tree.");

        link.Type = request.Type;
        await _context.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpPost]
    public async Task<ActionResult<ParentChild>> PostParentChild(
        ParentChild request,
        CancellationToken cancellationToken)
    {
        var activeMemberCount = await _context.FamilyMembers.CountAsync(member =>
                member.FamilyTreeId == request.FamilyTreeId &&
                !member.IsArchived &&
                (member.Id == request.ParentId || member.Id == request.ChildId),
            cancellationToken);
        if (request.ParentId == request.ChildId || activeMemberCount != 2)
            return NotFound("Both members must be active members of the specified tree.");

        if (await DirectRelationshipRules.HasRelationshipAsync(
                _context,
                request.FamilyTreeId,
                request.ParentId,
                request.ChildId,
                cancellationToken))
        {
            return Conflict(DirectRelationshipRules.ConflictMessage);
        }

        if (await ParentChildCycleRules.WouldCreateCycleAsync(
                _context,
                request.FamilyTreeId,
                request.ParentId,
                request.ChildId,
                cancellationToken))
        {
            return Conflict(ParentChildCycleRules.CycleMessage);
        }

        var linkToCreate = new ParentChild
        {
            FamilyTreeId = request.FamilyTreeId,
            ParentId = request.ParentId,
            ChildId = request.ChildId,
            Type = request.Type
        };
        _context.ParentChildren.Add(linkToCreate);
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (DirectRelationshipRules.IsParentChildConflict(exception))
        {
            return Conflict(
                ParentChildCycleRules.IsCycleViolation(exception)
                    ? ParentChildCycleRules.CycleMessage
                    : DirectRelationshipRules.ConflictMessage);
        }

        return CreatedAtAction(
            nameof(GetParentChild),
            new
            {
                parentId = linkToCreate.ParentId,
                childId = linkToCreate.ChildId
            },
            linkToCreate);
    }

    [HttpDelete("{parentId:long}/{childId:long}")]
    public async Task<IActionResult> DeleteParentChild(
        long parentId,
        long childId,
        CancellationToken cancellationToken)
    {
        var link = await _context.ParentChildren.SingleOrDefaultAsync(
            candidate =>
                candidate.ParentId == parentId &&
                candidate.ChildId == childId,
            cancellationToken);

        if (link is null)
            return NotFound();

        _context.ParentChildren.Remove(link);
        await _context.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}

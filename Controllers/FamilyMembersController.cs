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
public sealed class FamilyMembersController : ControllerBase
{
    private readonly FamilyTreeDbContext _context;

    public FamilyMembersController(FamilyTreeDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<TreeMemberResponse>>> GetFamilyMembers(
        [FromQuery] long? treeId,
        CancellationToken cancellationToken)
    {
        if (treeId is null)
            return BadRequest("A treeId query parameter is required.");

        var members = await _context.FamilyMembers
            .AsNoTracking()
            .Where(member =>
                member.FamilyTreeId == treeId.Value &&
                !member.IsArchived)
            .ToListAsync(cancellationToken);

        return members.Select(TreeMemberResponse.From).ToList();
    }

    [HttpGet("{id:long}")]
    public async Task<ActionResult<TreeMemberResponse>> GetFamilyMember(
        long id,
        CancellationToken cancellationToken)
    {
        var member = await _context.FamilyMembers
            .AsNoTracking()
            .SingleOrDefaultAsync(
                candidate => candidate.Id == id && !candidate.IsArchived,
                cancellationToken);

        return member is null
            ? NotFound()
            : TreeMemberResponse.From(member);
    }

    [HttpPut("{id:long}")]
    public async Task<IActionResult> PutFamilyMember(
        long id,
        FamilyMember request,
        CancellationToken cancellationToken)
    {
        if (id != request.Id)
            return BadRequest();

        var member = await _context.FamilyMembers.SingleOrDefaultAsync(
            candidate => candidate.Id == id,
            cancellationToken);

        if (member is null)
            return NotFound();

        member.FirstName = request.FirstName;
        member.LastName = request.LastName;
        member.Gender = request.Gender;
        member.BirthDate = request.BirthDate;
        member.DeathDate = request.DeathDate;
        member.PhotoUrl = request.PhotoUrl;
        member.Biography = request.Biography;

        await _context.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpPost]
    public async Task<ActionResult<TreeMemberResponse>> PostFamilyMember(
        FamilyMember request,
        CancellationToken cancellationToken)
    {
        if (request.Id != 0)
            return BadRequest("A new family member must not specify an id.");

        if (!await _context.FamilyTrees.AnyAsync(
                tree => tree.Id == request.FamilyTreeId,
                cancellationToken))
        {
            return NotFound("The family tree does not exist.");
        }

        var member = new FamilyMember
        {
            FamilyTreeId = request.FamilyTreeId,
            FirstName = request.FirstName,
            LastName = request.LastName,
            Gender = request.Gender,
            BirthDate = request.BirthDate,
            DeathDate = request.DeathDate,
            PhotoUrl = request.PhotoUrl,
            Biography = request.Biography
        };

        _context.FamilyMembers.Add(member);
        await _context.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(
            nameof(GetFamilyMember),
            new { id = member.Id },
            TreeMemberResponse.From(member));
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> DeleteFamilyMember(
        long id,
        CancellationToken cancellationToken)
    {
        var member = await _context.FamilyMembers.SingleOrDefaultAsync(
            candidate => candidate.Id == id,
            cancellationToken);

        if (member is null)
            return NotFound();

        var parentLinks = await _context.ParentChildren
            .Where(link => link.ParentId == id || link.ChildId == id)
            .ToListAsync(cancellationToken);
        var marriages = await _context.Marriages
            .Where(marriage =>
                marriage.Spouse1Id == id || marriage.Spouse2Id == id)
            .ToListAsync(cancellationToken);

        _context.ParentChildren.RemoveRange(parentLinks);
        _context.Marriages.RemoveRange(marriages);
        _context.FamilyMembers.Remove(member);
        await _context.SaveChangesAsync(cancellationToken);

        return NoContent();
    }
}

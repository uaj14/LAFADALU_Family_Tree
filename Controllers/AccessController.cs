using LAFADALU.Services;
using LafadaluFamilyTree.Contracts;
using LafadaluFamilyTree.Data;
using LafadaluFamilyTree.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LafadaluFamilyTree.Controllers;

// Who is in a tree and what they may do. Listing needs viewer; changing and removing needs admin.
[ApiController]
[Authorize]
[Route("api/trees/{treeId:long}/access")]
public sealed class AccessController : TreeControllerBase
{
    private readonly FamilyTreeDbContext _db;

    public AccessController(FamilyTreeDbContext db, TreeAccessService access) : base(access)
    {
        _db = db;
    }

    // GET api/trees/{treeId}/access
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<AccessResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(long treeId, CancellationToken ct)
    {
        var denied = await RequireAsync(treeId, TreeRole.Viewer, ct);
        if (denied is not null)
            return denied;

        var rows = await _db.UserFamilyTrees.AsNoTracking()
            .Where(m => m.TreeId == treeId)
            .OrderBy(m => m.User.Email)
            .Select(m => new
            {
                m.UserId,
                m.User.FirstName,
                m.User.LastName,
                m.User.Email,
                m.Role
            })
            .ToListAsync(ct);

        return Ok(rows.Select(r => new AccessResponse(
            r.UserId,
            DisplayName(r.FirstName, r.LastName),
            r.Email,
            TreeAccessService.ContractName(r.Role),
            null)).ToList());
    }

    // PATCH api/trees/{treeId}/access/{userId}
    [HttpPatch("{userId:long}")]
    [ProducesResponseType(typeof(AccessResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ChangeRole(
        long treeId,
        long userId,
        [FromBody] UpdateAccessRequest request,
        CancellationToken ct)
    {
        var denied = await RequireAsync(treeId, TreeRole.Admin, ct);
        if (denied is not null)
            return denied;

        var role = TreeRoleNames.ParseForAccess(request.Role);
        if (role is null)
            return Failure(StatusCodes.Status400BadRequest, "invalid_role", "Choose viewer, contributor or owner.", "role");

        var membership = await _db.UserFamilyTrees
            .Include(m => m.User)
            .SingleOrDefaultAsync(m => m.UserId == userId && m.TreeId == treeId, ct);

        if (membership is null)
            return NotFound();

        if (membership.Role == TreeRole.Admin &&
            role.Value != TreeRole.Admin &&
            await CountAdminsAsync(treeId, ct) <= 1)
        {
            return Failure(StatusCodes.Status409Conflict, "last_owner", "A tree must keep at least one owner.");
        }

        membership.Role = role.Value;
        await _db.SaveChangesAsync(ct);

        return Ok(ToResponse(membership));
    }

    // DELETE api/trees/{treeId}/access/{userId}
    [HttpDelete("{userId:long}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Remove(long treeId, long userId, CancellationToken ct)
    {
        var denied = await RequireAsync(treeId, TreeRole.Admin, ct);
        if (denied is not null)
            return denied;

        // Own access is removed through another route (leaving the tree), not here.
        if (userId == CurrentUserId!.Value)
            return Failure(StatusCodes.Status409Conflict, "cannot_remove_self", "You cannot remove your own access here.");

        var membership = await _db.UserFamilyTrees
            .SingleOrDefaultAsync(m => m.UserId == userId && m.TreeId == treeId, ct);

        if (membership is null)
            return NotFound();

        if (membership.Role == TreeRole.Admin && await CountAdminsAsync(treeId, ct) <= 1)
            return Failure(StatusCodes.Status409Conflict, "last_owner", "A tree must keep at least one owner.");

        _db.UserFamilyTrees.Remove(membership);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    private Task<int> CountAdminsAsync(long treeId, CancellationToken ct) =>
        _db.UserFamilyTrees.CountAsync(m => m.TreeId == treeId && m.Role == TreeRole.Admin, ct);

    private static AccessResponse ToResponse(UserFamilyTree membership) =>
        new(
            membership.UserId,
            DisplayName(membership.User.FirstName, membership.User.LastName),
            membership.User.Email,
            TreeAccessService.ContractName(membership.Role),
            null);
}

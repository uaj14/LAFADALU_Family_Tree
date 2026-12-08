using System.ComponentModel.DataAnnotations;
using LAFADALU.Services;
using LafadaluFamilyTree.Data;
using LafadaluFamilyTree.Models;
using LafadaluFamilyTree.Security;
using LAFADALU.Services.FamilyGraph;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LafadaluFamilyTree.Controllers;

/// <summary>Member data returned by the tree-scoped API.</summary>
public sealed record TreeMemberResponse(
    long Id,
    long FamilyTreeId,
    string FirstName,
    string LastName,
    GenderEnum Gender,
    DateOnly? BirthDate,
    DateOnly? DeathDate,
    bool? IsLiving,
    string? PhotoUrl,
    string? Biography)
{
    public static TreeMemberResponse From(FamilyMember member) =>
        new(
            member.Id,
            member.FamilyTreeId,
            member.FirstName,
            member.LastName,
            member.Gender,
            member.BirthVisibility == MemberVisibility.AllMembers
                ? member.BirthDate
                : null,
            member.DeathVisibility == MemberVisibility.AllMembers
                ? member.DeathDate
                : null,
            member.DeathVisibility == MemberVisibility.AllMembers
                ? member.DeathDate is null
                : null,
            member.PhotoVisibility == MemberVisibility.AllMembers
                ? member.PhotoUrl
                : null,
            member.BiographyVisibility == MemberVisibility.AllMembers
                ? member.Biography
                : null);
}

/// <summary>Family tree details and the signed-in user's role in the tree.</summary>
public sealed record TreeResponse(long Id, string Name, string? Description, string Role);

/// <summary>Fields used to create a family tree.</summary>
public sealed record CreateTreeRequest {
    [Required, MaxLength(200)]
    public required string Name { get; init; }

    public string? Description { get; init; }
}

/// <summary>Fields used to update editable family tree details.</summary>
public sealed record UpdateTreeRequest
{
    [Required, MaxLength(200)]
    public required string Name { get; init; }

    public string? Description { get; init; }
}

/// <summary>Fields used to create a member in a family tree.</summary>
public sealed record CreateTreeMemberRequest
{
    [Required, MaxLength(200)]
    public required string FirstName { get; init; }

    [Required, MaxLength(200)]
    public required string LastName { get; init; }

    public required GenderEnum Gender { get; init; }

    public DateOnly? BirthDate { get; init; }

    public DateOnly? DeathDate { get; init; }

    [MaxLength(2048)]
    public string? PhotoUrl { get; init; }

    public string? Biography { get; init; }
}

/// <summary>Fields used to update an existing family-tree member.</summary>
public sealed record UpdateTreeMemberRequest
{
    [Required, MaxLength(200)]
    public required string FirstName { get; init; }

    [Required, MaxLength(200)]
    public required string LastName { get; init; }

    public required GenderEnum Gender { get; init; }

    public DateOnly? BirthDate { get; init; }

    public DateOnly? DeathDate { get; init; }

    [MaxLength(2048)]
    public string? PhotoUrl { get; init; }

    public string? Biography { get; init; }
}

/// <summary>Represents a directed parent-to-child relationship.</summary>
public sealed record ParentLinkResponse(
    long ParentId,
    long ChildId,
    ParentChildType Type);

/// <summary>Fields used to create a parent-to-child relationship.</summary>
public sealed record CreateParentLinkRequest(
    long ParentId,
    long ChildId,
    ParentChildType Type);

/// <summary>Fields used to update a parent-to-child relationship.</summary>
public sealed record UpdateParentLinkRequest(ParentChildType Type);

/// <summary>Represents a marriage relationship between two members.</summary>
public sealed record MarriageResponse(
    long Spouse1Id,
    long Spouse2Id,
    DateOnly? DateMarried,
    DateOnly? DateDivorced);

/// <summary>Fields used to create a marriage relationship.</summary>
public sealed record CreateMarriageRequest(
    long Spouse1Id,
    long Spouse2Id,
    DateOnly? DateMarried,
    DateOnly? DateDivorced);

/// <summary>Fields used to update an existing marriage relationship.</summary>
public sealed record UpdateMarriageRequest(
    DateOnly? DateMarried,
    DateOnly? DateDivorced);

/// <summary>
/// Every route needs a signed-in user. TreeMembershipAuthorizationFilter checks the user's role
/// in this tree before any action runs, so the actions themselves do not repeat the check.
///
/// Rules (see frontend/CONTRACT.md, Permissions):
///   non-member           -> 404 (does not reveal that the tree exists)
///   viewer               -> read
///   editor               -> read, add, edit and remove people and direct links
///   admin                -> everything, including tree settings and deletion
/// </summary>
[ApiController]
[Authorize]
[ServiceFilter(typeof(TreeMembershipAuthorizationFilter))]
[Route("api/trees/{treeId:long}")]
public sealed class TreeDataController : ControllerBase
{
    private readonly FamilyTreeDbContext _context;
    public TreeDataController(FamilyTreeDbContext context)
    {
        _context = context;
    }

    // Lists only the trees the signed-in user belongs to.
    [HttpGet("/api/trees")]
    [ProducesResponseType(typeof(IReadOnlyList<TreeResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TreeResponse>>> GetTrees(
        CancellationToken cancellationToken) {
        var userId = TreeMembership.GetUserId(User);
        if (userId is null)
            return Unauthorized();

        var memberships = await _context.UserFamilyTrees
            .AsNoTracking()
            .Where(membership => membership.UserId == userId.Value)
            .OrderBy(membership => membership.TreeId)
            .Select(membership => new
            {
                membership.Tree.Id,
                membership.Tree.Name,
                membership.Tree.Description,
                membership.Role
            })
            .ToListAsync(cancellationToken);

        return Ok(memberships.Select(membership => new TreeResponse(
            membership.Id,
            membership.Name,
            membership.Description,
            TreeAccessService.ContractName(membership.Role))).ToList());
    }

    // Creates a private tree and makes the signed-in user its admin, in one transaction.
    [HttpPost("/api/trees")]
    [ProducesResponseType(typeof(TreeResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TreeResponse>> CreateTree(
        CreateTreeRequest request,
        CancellationToken cancellationToken) {
        var userId = TreeMembership.GetUserId(User);
        if (userId is null ||
            !await _context.Users.AnyAsync(user => user.Id == userId.Value, cancellationToken))
            return Unauthorized();

        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        var tree = new FamilyTree {
            CreatedBy = userId.Value,
            Name = request.Name,
            Description = request.Description
        };
        _context.FamilyTrees.Add(tree);
        await _context.SaveChangesAsync(cancellationToken);
        await TreeMembership.AddAdminAsync(
            _context,
            userId.Value,
            tree.Id,
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Created(
            $"/api/trees/{tree.Id}",
            new TreeResponse(tree.Id, tree.Name, tree.Description, "owner"));
    }

    [HttpGet]
    [ProducesResponseType(typeof(TreeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTree(long treeId, CancellationToken cancellationToken)
    {
        var userId = TreeMembership.GetUserId(User);
        if (userId is null)
            return Unauthorized();

        var membership = await _context.UserFamilyTrees
            .AsNoTracking()
            .Where(candidate => candidate.TreeId == treeId && candidate.UserId == userId.Value)
            .Select(candidate => new
            {
                candidate.Tree.Id,
                candidate.Tree.Name,
                candidate.Tree.Description,
                candidate.Role
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (membership is null)
            return NotFound();

        return Ok(new TreeResponse(
            membership.Id,
            membership.Name,
            membership.Description,
            TreeAccessService.ContractName(membership.Role)));
    }

    [HttpPut]
    [ProducesResponseType(typeof(TreeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateTree(
        long treeId,
        UpdateTreeRequest request,
        CancellationToken cancellationToken)
    {
        var tree = await _context.FamilyTrees.SingleOrDefaultAsync(
            candidate => candidate.Id == treeId,
            cancellationToken);

        if (tree is null)
            return NotFound();

        tree.Name = request.Name;
        tree.Description = request.Description;
        await _context.SaveChangesAsync(cancellationToken);

        return Ok(new TreeResponse(tree.Id, tree.Name, tree.Description, "owner"));
    }

    [HttpDelete]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteTree(long treeId, CancellationToken cancellationToken)
    {
        var tree = await _context.FamilyTrees.SingleOrDefaultAsync(
            candidate => candidate.Id == treeId,
            cancellationToken);

        if (tree is null)
            return NotFound();

        var members = await _context.FamilyMembers
            .Where(member => member.FamilyTreeId == treeId)
            .ToListAsync(cancellationToken);
        var parentLinks = await _context.ParentChildren
            .Where(link => link.FamilyTreeId == treeId)
            .ToListAsync(cancellationToken);
        var marriages = await _context.Marriages
            .Where(marriage => marriage.FamilyTreeId == treeId)
            .ToListAsync(cancellationToken);
        var invitations = await _context.Invitations
            .Where(invitation => invitation.TreeId == treeId)
            .ToListAsync(cancellationToken);
        var memberships = await _context.UserFamilyTrees
            .Where(membership => membership.TreeId == treeId)
            .ToListAsync(cancellationToken);

        _context.ParentChildren.RemoveRange(parentLinks);
        _context.Marriages.RemoveRange(marriages);
        _context.Invitations.RemoveRange(invitations);
        _context.UserFamilyTrees.RemoveRange(memberships);
        _context.FamilyMembers.RemoveRange(members);
        _context.FamilyTrees.Remove(tree);
        await _context.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    [HttpGet("members")]
    [ProducesResponseType(typeof(IReadOnlyList<TreeMemberResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMembers(long treeId, CancellationToken cancellationToken)
    {
        var members = await _context.FamilyMembers
            .AsNoTracking()
            .Where(member => member.FamilyTreeId == treeId && !member.IsArchived)
            .OrderBy(member => member.Id)
            .ToListAsync(cancellationToken);

        return Ok(members.Select(TreeMemberResponse.From).ToList());
    }

    [HttpGet("members/{memberId:long}")]
    [ProducesResponseType(typeof(TreeMemberResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMember(long treeId, long memberId, CancellationToken cancellationToken)
    {
        var member = await _context.FamilyMembers
            .AsNoTracking()
            .Where(candidate =>
                candidate.Id == memberId &&
                candidate.FamilyTreeId == treeId &&
                !candidate.IsArchived)
            .SingleOrDefaultAsync(cancellationToken);

        if (member is null)
            return NotFound();

        return Ok(TreeMemberResponse.From(member));
    }

    [HttpPost("members")]
    [ProducesResponseType(typeof(TreeMemberResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CreateMember(
        long treeId,
        CreateTreeMemberRequest request,
        CancellationToken cancellationToken)
    {
        var member = new FamilyMember
        {
            FamilyTreeId = treeId,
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
            nameof(GetMember),
            new { treeId, memberId = member.Id },
            TreeMemberResponse.From(member));
    }

    [HttpPut("members/{memberId:long}")]
    [ProducesResponseType(typeof(TreeMemberResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateMember(
        long treeId,
        long memberId,
        UpdateTreeMemberRequest request,
        CancellationToken cancellationToken)
    {
        var member = await _context.FamilyMembers.SingleOrDefaultAsync(
            candidate =>
                candidate.Id == memberId &&
                candidate.FamilyTreeId == treeId &&
                !candidate.IsArchived,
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
        return Ok(TreeMemberResponse.From(member));
    }

    [HttpDelete("members/{memberId:long}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteMember(
        long treeId,
        long memberId,
        CancellationToken cancellationToken)
    {
        // Archived members are excluded here too, matching the other member endpoints.
        var member = await _context.FamilyMembers.SingleOrDefaultAsync(
            candidate =>
                candidate.Id == memberId &&
                candidate.FamilyTreeId == treeId &&
                !candidate.IsArchived,
            cancellationToken);

        if (member is null)
            return NotFound();

        var parentLinks = await _context.ParentChildren
            .Where(link =>
                link.FamilyTreeId == treeId &&
                (link.ParentId == memberId || link.ChildId == memberId))
            .ToListAsync(cancellationToken);
        var marriages = await _context.Marriages
            .Where(marriage =>
                marriage.FamilyTreeId == treeId &&
                (marriage.Spouse1Id == memberId || marriage.Spouse2Id == memberId))
            .ToListAsync(cancellationToken);

        _context.ParentChildren.RemoveRange(parentLinks);
        _context.Marriages.RemoveRange(marriages);
        _context.FamilyMembers.Remove(member);
        await _context.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    [HttpGet("parent-links")]
    [ProducesResponseType(typeof(IReadOnlyList<ParentLinkResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetParentLinks(long treeId, CancellationToken cancellationToken)
    {
        var links = await _context.ParentChildren
            .AsNoTracking()
            .Where(link =>
                link.FamilyTreeId == treeId &&
                !link.Parent.IsArchived &&
                !link.Child.IsArchived)
            .OrderBy(link => link.ParentId)
            .ThenBy(link => link.ChildId)
            .Select(link => new ParentLinkResponse(
                link.ParentId,
                link.ChildId,
                link.Type))
            .ToListAsync(cancellationToken);

        return Ok(links);
    }

    [HttpPost("parent-links")]
    [ProducesResponseType(typeof(ParentLinkResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateParentLink(
        long treeId,
        CreateParentLinkRequest request,
        CancellationToken cancellationToken)
    {
        if (request.ParentId == request.ChildId ||
            !await HasActiveMembersAsync(treeId, request.ParentId, request.ChildId, cancellationToken))
        {
            return NotFound();
        }

        if (await DirectRelationshipRules.HasRelationshipAsync(
                _context,
                treeId,
                request.ParentId,
                request.ChildId,
                cancellationToken))
        {
            return Conflict(DirectRelationshipRules.ConflictMessage);
        }

        if (await ParentChildCycleRules.WouldCreateCycleAsync(
                _context,
                treeId,
                request.ParentId,
                request.ChildId,
                cancellationToken))
        {
            return Conflict(ParentChildCycleRules.CycleMessage);
        }

        var link = new ParentChild
        {
            FamilyTreeId = treeId,
            ParentId = request.ParentId,
            ChildId = request.ChildId,
            Type = request.Type
        };

        _context.ParentChildren.Add(link);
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

        return Created(
            $"/api/trees/{treeId}/parent-links",
            new ParentLinkResponse(link.ParentId, link.ChildId, link.Type));
    }

    [HttpPut("parent-links/{parentId:long}/{childId:long}")]
    [ProducesResponseType(typeof(ParentLinkResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateParentLink(
        long treeId,
        long parentId,
        long childId,
        UpdateParentLinkRequest request,
        CancellationToken cancellationToken)
    {
        var link = await _context.ParentChildren.SingleOrDefaultAsync(
            candidate =>
                candidate.FamilyTreeId == treeId &&
                candidate.ParentId == parentId &&
                candidate.ChildId == childId &&
                !candidate.Parent.IsArchived &&
                !candidate.Child.IsArchived,
            cancellationToken);

        if (link is null)
            return NotFound();

        link.Type = request.Type;
        await _context.SaveChangesAsync(cancellationToken);

        return Ok(new ParentLinkResponse(link.ParentId, link.ChildId, link.Type));
    }

    [HttpDelete("parent-links/{parentId:long}/{childId:long}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteParentLink(
        long treeId,
        long parentId,
        long childId,
        CancellationToken cancellationToken)
    {
        var link = await _context.ParentChildren.SingleOrDefaultAsync(
            candidate =>
                candidate.FamilyTreeId == treeId &&
                candidate.ParentId == parentId &&
                candidate.ChildId == childId,
            cancellationToken);

        if (link is null)
            return NotFound();

        _context.ParentChildren.Remove(link);
        await _context.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpGet("marriages")]
    [ProducesResponseType(typeof(IReadOnlyList<MarriageResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMarriages(long treeId, CancellationToken cancellationToken)
    {
        var marriages = await _context.Marriages
            .AsNoTracking()
            .Where(marriage =>
                marriage.FamilyTreeId == treeId &&
                !marriage.Spouse1.IsArchived &&
                !marriage.Spouse2.IsArchived)
            .OrderBy(marriage => marriage.Spouse1Id)
            .ThenBy(marriage => marriage.Spouse2Id)
            .Select(marriage => new MarriageResponse(
                marriage.Spouse1Id,
                marriage.Spouse2Id,
                marriage.DateMarried,
                marriage.DateDivorced))
            .ToListAsync(cancellationToken);

        return Ok(marriages);
    }

    [HttpPost("marriages")]
    [ProducesResponseType(typeof(MarriageResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateMarriage(
        long treeId,
        CreateMarriageRequest request,
        CancellationToken cancellationToken)
    {
        if (request.Spouse1Id == request.Spouse2Id ||
            !await HasActiveMembersAsync(treeId, request.Spouse1Id, request.Spouse2Id, cancellationToken))
        {
            return NotFound();
        }

        if (await DirectRelationshipRules.HasRelationshipAsync(
                _context,
                treeId,
                request.Spouse1Id,
                request.Spouse2Id,
                cancellationToken))
        {
            return Conflict(DirectRelationshipRules.ConflictMessage);
        }

        var marriage = new Marriage
        {
            FamilyTreeId = treeId,
            Spouse1Id = request.Spouse1Id,
            Spouse2Id = request.Spouse2Id,
            DateMarried = request.DateMarried,
            DateDivorced = request.DateDivorced
        };

        _context.Marriages.Add(marriage);
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (DirectRelationshipRules.IsRelationshipConflict(exception))
        {
            return Conflict(DirectRelationshipRules.ConflictMessage);
        }

        return Created(
            $"/api/trees/{treeId}/marriages",
            new MarriageResponse(
                marriage.Spouse1Id,
                marriage.Spouse2Id,
                marriage.DateMarried,
                marriage.DateDivorced));
    }

    [HttpPut("marriages/{spouse1Id:long}/{spouse2Id:long}")]
    [ProducesResponseType(typeof(MarriageResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateMarriage(
        long treeId,
        long spouse1Id,
        long spouse2Id,
        UpdateMarriageRequest request,
        CancellationToken cancellationToken)
    {
        var marriage = await _context.Marriages.SingleOrDefaultAsync(
            candidate =>
                candidate.FamilyTreeId == treeId &&
                candidate.Spouse1Id == spouse1Id &&
                candidate.Spouse2Id == spouse2Id &&
                !candidate.Spouse1.IsArchived &&
                !candidate.Spouse2.IsArchived,
            cancellationToken);

        if (marriage is null)
            return NotFound();

        marriage.DateMarried = request.DateMarried;
        marriage.DateDivorced = request.DateDivorced;
        await _context.SaveChangesAsync(cancellationToken);

        return Ok(new MarriageResponse(
            marriage.Spouse1Id,
            marriage.Spouse2Id,
            marriage.DateMarried,
            marriage.DateDivorced));
    }

    [HttpDelete("marriages/{spouse1Id:long}/{spouse2Id:long}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteMarriage(
        long treeId,
        long spouse1Id,
        long spouse2Id,
        CancellationToken cancellationToken)
    {
        var marriage = await _context.Marriages.SingleOrDefaultAsync(
            candidate =>
                candidate.FamilyTreeId == treeId &&
                candidate.Spouse1Id == spouse1Id &&
                candidate.Spouse2Id == spouse2Id,
            cancellationToken);

        if (marriage is null)
            return NotFound();

        _context.Marriages.Remove(marriage);
        await _context.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    private async Task<bool> HasActiveMembersAsync(
        long treeId,
        long member1Id,
        long member2Id,
        CancellationToken cancellationToken)
    {
        var memberCount = await _context.FamilyMembers.CountAsync(member =>
                member.FamilyTreeId == treeId &&
                !member.IsArchived &&
                (member.Id == member1Id || member.Id == member2Id),
            cancellationToken);
        return memberCount == 2;
    }
}

using LAFADALU.Services;
using LafadaluFamilyTree.Contracts;
using LafadaluFamilyTree.Data;
using LafadaluFamilyTree.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace LafadaluFamilyTree.Controllers;

// Creating, listing and revoking invitations (editor or above), previewing and accepting them.
[ApiController]
[Authorize]
[Route("api")]
public sealed class InvitationsController : TreeControllerBase
{
    private const int InvitationDays = 14;
    private const int LinkMaxUses = 10;

    private readonly FamilyTreeDbContext _db;
    private readonly IConfiguration _config;

    public InvitationsController(FamilyTreeDbContext db, TreeAccessService access, IConfiguration config)
        : base(access)
    {
        _db = db;
        _config = config;
    }

    // POST api/trees/{treeId}/invitations
    // Email is optional. Without an email the invitation is a shareable link, usable up to 10 times.
    [HttpPost("trees/{treeId:long}/invitations")]
    [ProducesResponseType(typeof(InvitationResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(long treeId, [FromBody] CreateInvitationRequest request, CancellationToken ct)
    {
        var denied = await RequireAsync(treeId, TreeRole.Editor, ct);
        if (denied is not null)
            return denied;

        var creatorId = CurrentUserId!.Value;
        var now = DateTime.UtcNow;

        var role = TreeRoleNames.ParseForInvitation(request.Role);
        if (role is null)
            return Failure(StatusCodes.Status400BadRequest, "invalid_role", "Choose viewer or contributor.", "role");

        string? email = null;
        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            email = NormalizeEmail(request.Email);
            if (email is null)
                return Failure(StatusCodes.Status400BadRequest, "invalid_email", "Enter a valid email address.", "email");

            var inviteeId = await _db.Users.AsNoTracking()
                .Where(u => u.Email == email)
                .Select(u => (long?)u.Id)
                .SingleOrDefaultAsync(ct);

            if (inviteeId is not null &&
                await _db.UserFamilyTrees.AnyAsync(m => m.UserId == inviteeId && m.TreeId == treeId, ct))
            {
                return Failure(StatusCodes.Status409Conflict, "already_member", "This person is already a member of the tree.");
            }

            if (await _db.Invitations.AnyAsync(i =>
                    i.TreeId == treeId &&
                    i.Email == email &&
                    i.Status == InvitationStatus.Pending &&
                    i.ExpiresAt > now,
                ct))
            {
                return Failure(StatusCodes.Status409Conflict, "duplicate_invitation", "A pending invitation for this email already exists.");
            }
        }

        var token = InvitationTokens.Create();
        var invitation = new Invitation
        {
            TreeId = treeId,
            Email = email,
            Role = role.Value,
            Status = InvitationStatus.Pending,
            TokenHash = InvitationTokens.Hash(token),
            CreatedBy = creatorId,
            CreatedAt = now,
            ExpiresAt = now.AddDays(InvitationDays),
            MaxUses = email is null ? LinkMaxUses : null,
            UseCount = 0
        };

        _db.Invitations.Add(invitation);
        await _db.SaveChangesAsync(ct);

        // The link is returned to the admin once. It is not logged, because a logged token can be used by anyone who reads the log.
        return Created(
            $"/api/trees/{treeId}/invitations/{invitation.Id}",
            ToResponse(invitation, BuildLink(token), now));
    }

    // GET api/trees/{treeId}/invitations
    [HttpGet("trees/{treeId:long}/invitations")]
    [ProducesResponseType(typeof(IReadOnlyList<InvitationResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(long treeId, CancellationToken ct)
    {
        var denied = await RequireAsync(treeId, TreeRole.Editor, ct);
        if (denied is not null)
            return denied;

        var now = DateTime.UtcNow;
        var invitations = await _db.Invitations.AsNoTracking()
            .Where(i => i.TreeId == treeId)
            .OrderByDescending(i => i.CreatedAt)
            .ToListAsync(ct);

        // Links are not listed: only the hash is stored.
        return Ok(invitations.Select(i => ToResponse(i, null, now)).ToList());
    }

    // DELETE api/trees/{treeId}/invitations/{invitationId}
    [HttpDelete("trees/{treeId:long}/invitations/{invitationId:long}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Revoke(long treeId, long invitationId, CancellationToken ct)
    {
        var denied = await RequireAsync(treeId, TreeRole.Editor, ct);
        if (denied is not null)
            return denied;

        var invitation = await _db.Invitations.SingleOrDefaultAsync(i =>
                i.Id == invitationId &&
                i.TreeId == treeId &&
                i.Status == InvitationStatus.Pending,
            ct);

        if (invitation is null)
            return NotFound();

        invitation.Status = InvitationStatus.Revoked;
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    // GET api/invitations/{token}
    // Email invitations can only be previewed by their intended recipient.
    [HttpGet("invitations/{token}")]
    [ProducesResponseType(typeof(InvitationPreviewResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Preview(string token, CancellationToken ct)
    {
        var userId = CurrentUserId;
        if (userId is null)
            return Unauthorized();

        var now = DateTime.UtcNow;
        var hash = InvitationTokens.Hash(token);

        var invitation = await _db.Invitations.AsNoTracking()
            .Include(i => i.Tree)
            .Include(i => i.CreatedByNavigation)
            .SingleOrDefaultAsync(i => i.TokenHash == hash, ct);

        if (invitation is null)
            return NotFound();

        if (invitation.Email is not null)
        {
            var email = await _db.Users.AsNoTracking()
                .Where(user => user.Id == userId.Value)
                .Select(user => user.Email)
                .SingleAsync(ct);

            if (!string.Equals(invitation.Email, email, StringComparison.OrdinalIgnoreCase))
            {
                return Failure(StatusCodes.Status403Forbidden, "wrong_account",
                    "This invitation was sent to a different email address.");
            }
        }

        return Ok(new InvitationPreviewResponse(
            invitation.Tree.Name,
            invitation.CreatedByNavigation.DisplayName,
            invitation.Email,
            TreeAccessService.ContractName(invitation.Role),
            null,
            EffectiveStatus(invitation, now),
            invitation.ExpiresAt));
    }

    // POST api/invitations/{token}/accept
    [HttpPost("invitations/{token}/accept")]
    [ProducesResponseType(typeof(TreeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    public async Task<IActionResult> Accept(string token, CancellationToken ct)
    {
        var userId = CurrentUserId;
        if (userId is null)
            return Unauthorized();

        var now = DateTime.UtcNow;
        var hash = InvitationTokens.Hash(token);

        var invitation = await _db.Invitations
            .Include(i => i.Tree)
            .SingleOrDefaultAsync(i => i.TokenHash == hash, ct);

        // One answer for missing, expired, revoked and used-up invitations.
        if (invitation is null || !IsUsable(invitation, now))
            return Failure(StatusCodes.Status410Gone, "invitation_not_valid",
                "This invitation is no longer valid. Ask the person who invited you for a new one.");

        var account = await _db.Users.AsNoTracking()
            .SingleAsync(u => u.Id == userId.Value, ct);

        if (invitation.Email is not null &&
            !string.Equals(invitation.Email, account.Email, StringComparison.OrdinalIgnoreCase))
        {
            return Failure(StatusCodes.Status403Forbidden, "wrong_account",
                "This invitation was sent to a different email address.");
        }

        var tree = invitation.Tree;
        var existingRole = await _db.UserFamilyTrees.AsNoTracking()
            .Where(m => m.UserId == userId.Value && m.TreeId == invitation.TreeId)
            .Select(m => (TreeRole?)m.Role)
            .SingleOrDefaultAsync(ct);

        // Accepting again changes nothing, and keeps the role the user already has.
        if (existingRole is not null)
        {
            return Ok(new TreeResponse(
                tree.Id,
                tree.Name,
                tree.Description,
                TreeAccessService.ContractName(existingRole.Value)));
        }

        var response = new TreeResponse(
            tree.Id,
            tree.Name,
            tree.Description,
            TreeAccessService.ContractName(invitation.Role));

        await using var transaction = await _db.Database.BeginTransactionAsync(ct);

        var claimed = invitation.Email is null
            ? await ClaimLinkUseAsync(invitation.Id, now, ct)
            : await ClaimEmailInvitationAsync(invitation.Id, now, ct);

        if (!claimed)
            return Failure(StatusCodes.Status410Gone, "invitation_not_valid",
                "This invitation is no longer valid. Ask the person who invited you for a new one.");

        _db.UserFamilyTrees.Add(new UserFamilyTree
        {
            UserId = userId.Value,
            TreeId = invitation.TreeId,
            Role = invitation.Role
        });
        await _db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return Ok(response);
    }

    private static bool IsUsable(Invitation invitation, DateTime now) =>
        invitation.Status == InvitationStatus.Pending && invitation.ExpiresAt > now;

    // The conditional update is the claim. Two requests cannot both take the last place.
    private async Task<bool> ClaimEmailInvitationAsync(long invitationId, DateTime now, CancellationToken ct) =>
        await _db.Invitations
            .Where(i => i.Id == invitationId && i.Status == InvitationStatus.Pending && i.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.Status, InvitationStatus.Accepted), ct) == 1;

    private async Task<bool> ClaimLinkUseAsync(long invitationId, DateTime now, CancellationToken ct)
    {
        var claimed = await _db.Invitations
            .Where(i =>
                i.Id == invitationId &&
                i.Status == InvitationStatus.Pending &&
                i.ExpiresAt > now &&
                i.MaxUses != null &&
                i.UseCount < i.MaxUses)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.UseCount, i => i.UseCount + 1), ct);

        if (claimed != 1)
            return false;

        // The last permitted use closes the link.
        await _db.Invitations
            .Where(i => i.Id == invitationId && i.MaxUses != null && i.UseCount >= i.MaxUses)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.Status, InvitationStatus.Accepted), ct);

        return true;
    }

    // A pending invitation past its expiry shows as expired, even before the status is updated.
    private static string EffectiveStatus(Invitation invitation, DateTime now) =>
        invitation.Status == InvitationStatus.Pending && invitation.ExpiresAt <= now
            ? "expired"
            : invitation.Status.ToString().ToLowerInvariant();

    private string BuildLink(string token)
    {
        var baseUrl = (_config["App:PublicBaseUrl"] ?? "http://localhost:5173").TrimEnd('/');
        return $"{baseUrl}/invite/{token}";
    }

    private static InvitationResponse ToResponse(Invitation invitation, string? link, DateTime now) =>
        new(
            invitation.Id,
            invitation.Email,
            TreeAccessService.ContractName(invitation.Role),
            EffectiveStatus(invitation, now),
            link,
            invitation.CreatedAt,
            invitation.ExpiresAt);
}

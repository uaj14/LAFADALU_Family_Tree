using System.Globalization;
using System.Net.Mail;
using System.Security.Claims;
using LAFADALU.Services;
using LafadaluFamilyTree.Models;
using Microsoft.AspNetCore.Mvc;

namespace LafadaluFamilyTree.Controllers;

// Shared rules for controllers that work on one tree. Same behaviour as TreeDataController.
public abstract class TreeControllerBase : ControllerBase
{
    private const int MaxEmailLength = 254;

    protected TreeControllerBase(TreeAccessService access)
    {
        Access = access;
    }

    protected TreeAccessService Access { get; }

    protected long? CurrentUserId =>
        long.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out var id)
            ? id
            : null;

    // Returns null when the request may continue, otherwise the response to send.
    //   not signed in          -> 401
    //   not a member           -> 404
    //   member, too few rights -> 403
    protected async Task<IActionResult?> RequireAsync(long treeId, TreeRole minimum, CancellationToken ct)
    {
        var userId = CurrentUserId;
        if (userId is null)
            return Unauthorized();

        var role = await Access.GetRoleAsync(userId.Value, treeId, ct);
        if (role is null)
            return NotFound();

        if (!TreeAccessService.Allows(role, minimum))
            return Failure(StatusCodes.Status403Forbidden, "insufficient_role", "You don't have permission to do this.");

        return null;
    }

    protected IActionResult Failure(int status, string error, string message, string? field = null) =>
        StatusCode(status, new
        {
            error,
            message,
            errors = field is null ? null : new Dictionary<string, string[]> { [field] = new[] { message } }
        });

    protected static string DisplayName(string firstName, string lastName) =>
        string.IsNullOrEmpty(lastName) ? firstName : $"{firstName} {lastName}";

    protected static string? NormalizeEmail(string? raw)
    {
        var email = (raw ?? string.Empty).Trim().ToLowerInvariant();
        if (email.Length is 0 or > MaxEmailLength)
            return null;

        try
        {
            return new MailAddress(email).Address == email ? email : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}

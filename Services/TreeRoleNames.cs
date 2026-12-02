using LafadaluFamilyTree.Models;

namespace LAFADALU.Services;

// Turns the names clients send into database roles. Accepts the contract names and the database names.
public static class TreeRoleNames
{
    // Invitations can grant viewer or editor only. Admin (owner) is granted through the access screen.
    public static TreeRole? ParseForInvitation(string? name) =>
        name?.Trim().ToLowerInvariant() switch
        {
            "viewer" => TreeRole.Viewer,
            "contributor" or "editor" => TreeRole.Editor,
            _ => null
        };

    public static TreeRole? ParseForAccess(string? name) =>
        name?.Trim().ToLowerInvariant() switch
        {
            "viewer" => TreeRole.Viewer,
            "contributor" or "editor" => TreeRole.Editor,
            "owner" or "admin" => TreeRole.Admin,
            _ => null
        };
}

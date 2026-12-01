using LafadaluFamilyTree.Data;
using LafadaluFamilyTree.Models;
using Microsoft.EntityFrameworkCore;

namespace LAFADALU.Services;

// Answers the question every tree endpoint asks first: what may this user do in this tree?
// The role comes from the user_family_tree table. A missing row means the user is not a member.
public sealed class TreeAccessService
{
    private readonly FamilyTreeDbContext _db;

    public TreeAccessService(FamilyTreeDbContext db)
    {
        _db = db;
    }

    // Null means the user is not a member of the tree.
    public Task<TreeRole?> GetRoleAsync(long userId, long treeId, CancellationToken cancellationToken) =>
        _db.UserFamilyTrees
            .AsNoTracking()
            .Where(membership => membership.UserId == userId && membership.TreeId == treeId)
            .Select(membership => (TreeRole?)membership.Role)
            .SingleOrDefaultAsync(cancellationToken);

    // Viewer < Editor < Admin. Written out so that a new enum value cannot silently change the order.
    public static int Rank(TreeRole role) => role switch
    {
        TreeRole.Viewer => 0,
        TreeRole.Editor => 1,
        TreeRole.Admin => 2,
        _ => -1
    };

    public static bool Allows(TreeRole? role, TreeRole minimum) =>
        role is not null && Rank(role.Value) >= Rank(minimum);

    // Names used by frontend/CONTRACT.md. The database keeps admin, editor, viewer.
    public static string ContractName(TreeRole role) => role switch
    {
        TreeRole.Admin => "owner",
        TreeRole.Editor => "contributor",
        _ => "viewer"
    };
}

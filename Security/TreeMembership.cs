using System.Globalization;
using System.Security.Claims;
using LafadaluFamilyTree.Data;
using Microsoft.EntityFrameworkCore;

namespace LafadaluFamilyTree.Security;

public static class TreeMembership
{
    public static long? GetUserId(ClaimsPrincipal principal) =>
        long.TryParse(
            principal.FindFirstValue(ClaimTypes.NameIdentifier),
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out var userId)
            ? userId
            : null;

    public static Task AddAdminAsync(
        FamilyTreeDbContext context,
        long userId,
        long treeId,
        CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO public.user_family_tree (user_id, tree_id, role) VALUES ({userId}, {treeId}, 'admin'::public.tree_role)",
            cancellationToken);
}

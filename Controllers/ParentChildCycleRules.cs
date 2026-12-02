using LafadaluFamilyTree.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LafadaluFamilyTree.Controllers;

internal static class ParentChildCycleRules
{
    public const string CycleConstraint = "parent_child_acyclic";
    public const string CycleMessage =
        "This parent-child link would create a cycle in the family tree.";

    public static async Task<bool> WouldCreateCycleAsync(
        FamilyTreeDbContext context,
        long treeId,
        long parentId,
        long childId,
        CancellationToken cancellationToken)
    {
        if (parentId == childId)
            return true;

        var links = await context.ParentChildren
            .AsNoTracking()
            .Where(link => link.FamilyTreeId == treeId)
            .Select(link => new { link.ParentId, link.ChildId })
            .ToListAsync(cancellationToken);

        var childrenByParent = links
            .GroupBy(link => link.ParentId)
            .ToDictionary(
                group => group.Key,
                group => group.Select(link => link.ChildId).ToArray());
        var pending = new Stack<long>();
        var visited = new HashSet<long>();
        pending.Push(childId);

        while (pending.TryPop(out var memberId))
        {
            if (!visited.Add(memberId))
                continue;

            if (memberId == parentId)
                return true;

            if (childrenByParent.TryGetValue(memberId, out var children))
            {
                foreach (var descendantId in children)
                    pending.Push(descendantId);
            }
        }

        return false;
    }

    public static bool IsCycleViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException postgresException &&
        postgresException.SqlState == PostgresErrorCodes.CheckViolation &&
        postgresException.ConstraintName == CycleConstraint;
}

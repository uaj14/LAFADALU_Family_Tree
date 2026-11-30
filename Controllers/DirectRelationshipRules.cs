using LafadaluFamilyTree.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LafadaluFamilyTree.Controllers;

internal static class DirectRelationshipRules
{
    public const string ConflictConstraint = "family_pair_single_relationship";
    public const string ConflictMessage =
        "Two family members can have only one direct relationship: parent-child or spouse.";

    public static async Task<bool> HasRelationshipAsync(
        FamilyTreeDbContext context,
        long treeId,
        long member1Id,
        long member2Id,
        CancellationToken cancellationToken)
    {
        var hasParentChildRelationship = await context.ParentChildren.AnyAsync(
            relationship =>
                relationship.FamilyTreeId == treeId &&
                ((relationship.ParentId == member1Id && relationship.ChildId == member2Id) ||
                 (relationship.ParentId == member2Id && relationship.ChildId == member1Id)),
            cancellationToken);

        if (hasParentChildRelationship)
            return true;

        return await context.Marriages.AnyAsync(
            relationship =>
                relationship.FamilyTreeId == treeId &&
                ((relationship.Spouse1Id == member1Id && relationship.Spouse2Id == member2Id) ||
                 (relationship.Spouse1Id == member2Id && relationship.Spouse2Id == member1Id)),
            cancellationToken);
    }

    public static bool IsRelationshipConflict(DbUpdateException exception)
    {
        if (exception.InnerException is not PostgresException postgresException)
            return false;

        if (postgresException.SqlState == PostgresErrorCodes.CheckViolation)
            return postgresException.ConstraintName == ConflictConstraint;

        return postgresException.SqlState == PostgresErrorCodes.UniqueViolation &&
               (postgresException.ConstraintName is "parent_child_pkey"
                   or "uq_parent_child"
                   or "marriages_pair_unique");
    }

    public static bool IsParentChildConflict(DbUpdateException exception) =>
        IsRelationshipConflict(exception) ||
        ParentChildCycleRules.IsCycleViolation(exception);
}

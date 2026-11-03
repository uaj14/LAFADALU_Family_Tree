using System;
using System.Linq;
using System.Threading.Tasks;
using LafadaluFamilyTree.Data;
using LafadaluFamilyTree.Models;
using Microsoft.EntityFrameworkCore;

namespace LAFADALU.Services
{
    public class FamilyRelationsDataLoader
    {
        private readonly FamilyTreeDbContext _context;

        public FamilyRelationsDataLoader(
            FamilyTreeDbContext context)
        {
            _context = context;
        }

        public async Task<FamilyMember?> LoadFamilyGraphAsync(
            long familyTreeId,
            long startingPersonId)
        {
            // Retrieve all members belonging to this family tree.
            var members = await _context.FamilyMembers
                .AsNoTracking()
                .Where(m => m.FamilyTreeId == familyTreeId)
                .ToListAsync();

            // Create a lookup for quickly finding members by ID.
            var membersById = members.ToDictionary(m => m.Id);
            var memberIds = members
                .Select(m => m.Id)
                .ToArray();

            // Find the starting person.
            if (!membersById.TryGetValue(
                startingPersonId,
                out var startingPerson))
            {
                return null;
            }

            // Retrieve parent-child relationships within this tree.
            var parentChildRelations = await _context.ParentChildren
                .AsNoTracking()
                .Where(r =>
                    memberIds.Contains(r.ParentId) &&
                    memberIds.Contains(r.ChildId))
                .ToListAsync();

            // Connect parents and children.
            foreach (var relation in parentChildRelations)
            {
                var parent = membersById[relation.ParentId];
                var child = membersById[relation.ChildId];

                relation.Parent = parent;
                relation.Child = child;

                parent.Children.Add(relation);
                child.Parents.Add(relation);
            }

            // Retrieve current marriages within this tree.
            var marriages = await _context.Marriages
                .AsNoTracking()
                .Where(m =>
                    memberIds.Contains(m.Spouse1Id) &&
                    memberIds.Contains(m.Spouse2Id) &&
                    m.DateDivorced == null)
                .ToListAsync();

            // Connect spouses.
            foreach (var marriage in marriages)
            {
                var spouse1 = membersById[marriage.Spouse1Id];
                var spouse2 = membersById[marriage.Spouse2Id];

                marriage.Spouse1 = spouse1;
                marriage.Spouse2 = spouse2;

                spouse1.MarriageSpouse1s.Add(marriage);
                spouse2.MarriageSpouse2s.Add(marriage);
            }

            return startingPerson;
        }
    }
}

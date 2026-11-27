using System;
using System.Linq;
using System.Threading.Tasks;
using LafadaluFamilyTree.Data;
using LafadaluFamilyTree.Models;
using Microsoft.EntityFrameworkCore;

namespace LAFADALU.Services {
    public class FamilyRelationsDataLoader {
        private readonly FamilyTreeDbContext _context;

        public FamilyRelationsDataLoader(FamilyTreeDbContext context) {
            _context = context;
        }

        public async Task<FamilyMember?> LoadFamilyGraphAsync(
            long familyTreeId,
            long startingPersonId,
            CancellationToken cancellationToken = default) {
            var members = await LoadFamilyTreeMembersAsync(
                familyTreeId,
                cancellationToken);
            return members.SingleOrDefault(m => m.Id == startingPersonId);
        }

        public async Task<List<FamilyMember>> LoadFamilyTreeMembersAsync(
            long familyTreeId,
            CancellationToken cancellationToken = default) {
            var members = await _context.FamilyMembers
                .AsNoTracking()
                .Where(m =>
                    m.FamilyTreeId == familyTreeId &&
                    !m.IsArchived)
                .ToListAsync(cancellationToken);

            var membersById = members.ToDictionary(m => m.Id);
            var memberIds = members
                .Select(m => m.Id)
                .ToArray();

            var parentChildRelations = await _context.ParentChildren
                .AsNoTracking()
                .Where(r =>
                    r.FamilyTreeId == familyTreeId &&
                    memberIds.Contains(r.ParentId) &&
                    memberIds.Contains(r.ChildId))
                .ToListAsync(cancellationToken);

            foreach (var relation in parentChildRelations) {
                var parent = membersById[relation.ParentId];
                var child = membersById[relation.ChildId];

                relation.Parent = parent;
                relation.Child = child;

                parent.Children.Add(relation);
                child.Parents.Add(relation);
            }

            var marriages = await _context.Marriages
                .AsNoTracking()
                .Where(m =>
                    m.FamilyTreeId == familyTreeId &&
                    memberIds.Contains(m.Spouse1Id) &&
                    memberIds.Contains(m.Spouse2Id))
                .ToListAsync(cancellationToken);

            foreach (var marriage in marriages) {
                var spouse1 = membersById[marriage.Spouse1Id];
                var spouse2 = membersById[marriage.Spouse2Id];

                marriage.Spouse1 = spouse1;
                marriage.Spouse2 = spouse2;

                spouse1.MarriageSpouse1s.Add(marriage);
                spouse2.MarriageSpouse2s.Add(marriage);
            }

            return members;
        }
    }
}

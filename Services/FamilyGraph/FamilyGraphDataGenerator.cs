
using LafadaluFamilyTree.Models;
using System.Collections.Generic;
using System.Linq;

namespace LAFADALU.Services.FamilyGraph {
    public sealed class FamilyGraphDataGenerator {
        public FamilyGraphData Generate(
            FamilyMember startingPerson) {
            return Generate(GetConnectedMembers(startingPerson));
        }

        public FamilyGraphData Generate(
            IEnumerable<FamilyMember> familyMembers) {
            var graph = new FamilyGraphData();
            var members = familyMembers
                .DistinctBy(member => member.Id)
                .ToDictionary(member => member.Id);

            // Convert discovered family members into visualization nodes.
            graph.Nodes = members.Values.Select(m =>
                new FamilyGraphNode {
                    Id = m.Id,
                    Name = $"{m.FirstName} {m.LastName}",
                    Gender = m.Gender.ToString(),
                    BirthDate = m.BirthVisibility == MemberVisibility.AllMembers
                        ? m.BirthDate
                        : null,
                    DeathDate = m.DeathVisibility == MemberVisibility.AllMembers
                        ? m.DeathDate
                        : null,
                    IsLiving = m.DeathVisibility == MemberVisibility.AllMembers
                        ? m.DeathDate is null
                        : null,
                    FamilyTreeId = m.FamilyTreeId
                }).ToList();

            // Dictionary prevents duplicate relationship links.
            var links = new Dictionary<
                (long Source, long Target, string Relationship),
                FamilyGraphLink>();

            // Generate links for every discovered family member.
            foreach (var member in members.Values) {
                // Generate parent-child links.
                foreach (var child in member.Children) {
                    // Only include links to discovered family members.
                    if (!members.ContainsKey(child.Child.Id))
                        continue;

                    var link = new FamilyGraphLink {
                        Source = member.Id,
                        Target = child.Child.Id,
                        Relationship = child.Type.ToString()
                    };

                    // Parent-child direction must be preserved.
                    var key = (
                        link.Source,
                        link.Target,
                        link.Relationship);

                    links.TryAdd(key, link);
                }

                // Generate marriage links where the member is spouse 1.
                foreach (var marriage in member.MarriageSpouse1s) {
                    // Ignore divorced marriages and undiscovered spouses.
                    if (marriage.DateDivorced != null ||
                        !members.ContainsKey(marriage.Spouse2.Id))
                        continue;

                    var link = new FamilyGraphLink {
                        Source = member.Id,
                        Target = marriage.Spouse2.Id,
                        Relationship = "spouse"
                    };

                    // Marriage is undirected, so normalize the IDs.
                    var key = (
                        System.Math.Min(link.Source, link.Target),
                        System.Math.Max(link.Source, link.Target),
                        link.Relationship);

                    links.TryAdd(key, link);
                }

                // Generate marriage links where the member is spouse 2.
                foreach (var marriage in member.MarriageSpouse2s) {
                    // Ignore divorced marriages and undiscovered spouses.
                    if (marriage.DateDivorced != null ||
                        !members.ContainsKey(marriage.Spouse1.Id))
                        continue;

                    var link = new FamilyGraphLink {
                        Source = member.Id,
                        Target = marriage.Spouse1.Id,
                        Relationship = "spouse"
                    };

                    // Normalize spouse IDs to avoid duplicate links.
                    var key = (
                        System.Math.Min(link.Source, link.Target),
                        System.Math.Max(link.Source, link.Target),
                        link.Relationship);

                    links.TryAdd(key, link);
                }
            }

            // Transfer the unique links into the final graph.
            graph.Links = links.Values.ToList();

            return graph;
        }

        private static IEnumerable<FamilyMember> GetConnectedMembers(
            FamilyMember startingPerson) {
            var members = new Dictionary<long, FamilyMember>();
            var queue = new Queue<FamilyMember>();
            queue.Enqueue(startingPerson);

            while (queue.Count > 0) {
                var member = queue.Dequeue();
                if (!members.TryAdd(member.Id, member))
                    continue;

                foreach (var parent in member.Parents)
                    queue.Enqueue(parent.Parent);

                foreach (var child in member.Children)
                    queue.Enqueue(child.Child);

                foreach (var marriage in member.MarriageSpouse1s) {
                    if (marriage.DateDivorced == null)
                        queue.Enqueue(marriage.Spouse2);
                }

                foreach (var marriage in member.MarriageSpouse2s) {
                    if (marriage.DateDivorced == null)
                        queue.Enqueue(marriage.Spouse1);
                }
            }

            return members.Values;
        }
    }
}

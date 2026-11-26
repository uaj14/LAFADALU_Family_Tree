
using LafadaluFamilyTree.Models;
using System.Collections.Generic;
using System.Linq;

namespace LAFADALU.Services.FamilyGraph {
    public sealed class FamilyGraphDataGenerator {
        public FamilyGraphData Generate(
            FamilyMember startingPerson) {
            var graph = new FamilyGraphData();

            // Dictionary prevents the same person being processed twice.
            // The database ID is used as the unique key.
            var members = new Dictionary<long, FamilyMember>();

            // Queue implements breadth-first graph traversal.
            var queue = new Queue<FamilyMember>();

            // Begin traversal with the selected family member.
            queue.Enqueue(startingPerson);

            // Discover everyone connected to the starting person.
            while (queue.Count > 0) {
                var member = queue.Dequeue();

                // Skip people already discovered.
                if (!members.TryAdd(member.Id, member))
                    continue;

                // Add both parents to the traversal queue.
                foreach (var parent in member.Parents)
                    queue.Enqueue(parent.Parent);

                // Add all children to the traversal queue.
                foreach (var child in member.Children)
                    queue.Enqueue(child.Child);

                // Find spouses where the current person is spouse 1.
                // Divorced marriages are excluded.
                foreach (var marriage in member.MarriageSpouse1s) {
                    if (marriage.DateDivorced == null)
                        queue.Enqueue(marriage.Spouse2);
                }

                // Find spouses where the current person is spouse 2.
                foreach (var marriage in member.MarriageSpouse2s) {
                    if (marriage.DateDivorced == null)
                        queue.Enqueue(marriage.Spouse1);
                }
            }

            // Convert discovered family members into visualization nodes.
            graph.Nodes = members.Values.Select(m =>
                new FamilyGraphNode {
                    Id = m.Id,
                    Name = $"{m.FirstName} {m.LastName}",
                    Gender = m.Gender.ToString(),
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
    }
}

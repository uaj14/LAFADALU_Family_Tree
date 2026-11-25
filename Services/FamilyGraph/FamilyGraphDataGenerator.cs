using LafadaluFamilyTree.Models;
using System.Collections.Generic;
using System.Linq;

namespace LAFADALU.Services.FamilyGraph {
    public sealed class FamilyGraphDataGenerator {
        public FamilyGraphData Generate(
            FamilyMember startingPerson) {
            var graph = new FamilyGraphData();

            var members = new HashSet<FamilyMember>();
            var queue = new Queue<FamilyMember>();

            queue.Enqueue(startingPerson);

            while (queue.Count > 0) {
                var member = queue.Dequeue();

                if (!members.Add(member))
                    continue;

                foreach (var parent in member.Parents)
                    queue.Enqueue(parent.Parent);

                foreach (var child in member.Children)
                    queue.Enqueue(child.Child);

                foreach (var marriage in member.MarriageSpouse1s)
                    queue.Enqueue(marriage.Spouse2);

                foreach (var marriage in member.MarriageSpouse2s)
                    queue.Enqueue(marriage.Spouse1);
            }

            graph.Nodes = members.Select(m =>
                new FamilyGraphNode {
                    Id = m.Id,
                    Name = $"{m.FirstName} {m.LastName}",
                    Gender = m.Gender.ToString(),
                    FamilyTreeId = m.FamilyTreeId
                }).ToList();

            graph.Links = members.SelectMany(m =>
                m.Children.Select(c =>
                    new FamilyGraphLink {
                        Source = m.Id,
                        Target = c.Child.Id,
                        Relationship = c.Type.ToString()
                    })
                .Concat(
                    m.MarriageSpouse1s.Select(marriage =>
                        new FamilyGraphLink {
                            Source = m.Id,
                            Target = marriage.Spouse2.Id,
                            Relationship = "spouse"
                        })
                )
                .Concat(
                    m.MarriageSpouse2s.Select(marriage =>
                        new FamilyGraphLink {
                            Source = m.Id,
                            Target = marriage.Spouse1.Id,
                            Relationship = "spouse"
                        })
                )
            ).ToList();

            return graph;
        }
    }
}
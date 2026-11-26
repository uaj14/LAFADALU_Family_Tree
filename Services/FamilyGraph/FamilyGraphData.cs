using System.Collections.Generic;

namespace LAFADALU.Services.FamilyGraph {
    public sealed class FamilyGraphData {
        // All people included in the family graph.
        public List<FamilyGraphNode> Nodes { get; set; } = new();

        // All relationships connecting those people.
        public List<FamilyGraphLink> Links { get; set; } = new();
    }
}
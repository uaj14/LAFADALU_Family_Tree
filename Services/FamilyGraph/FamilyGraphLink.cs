
namespace LAFADALU.Services.FamilyGraph {
    public sealed class FamilyGraphLink {
        // ID of the person from whom the relationship originates.
        // In parent-child relations, parents are set as the source and the children set as the target
        public long Source { get; set; }

        // ID of the person to whom the relationship points.
        public long Target { get; set; }

        // e.g. Biological, Adoptive or spouse.
        public string Relationship { get; set; } = string.Empty;
    }
}

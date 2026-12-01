public sealed class FamilyGraphNode {
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Gender { get; set; } = string.Empty;
    public DateOnly? BirthDate { get; set; }
    public DateOnly? DeathDate { get; set; }
    public bool? IsLiving { get; set; }
    public long FamilyTreeId { get; set; }
}
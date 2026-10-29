using System;
using System.Collections.Generic;

namespace LafadaluFamilyTree.Models;

public partial class FamilyMember
{
    public long Id { get; set; }

    public long FamilyTreeId { get; set; }

    public long? UserId { get; set; }

    public string FirstName { get; set; } = null!;

    public string LastName { get; set; } = null!;

    public DateOnly? BirthDate { get; set; }

    public DateOnly? DeathDate { get; set; }

    public string? PhotoUrl { get; set; }

    public string? Biography { get; set; }

    public bool IsArchived { get; set; }

    public DateTime? ArchivedAt { get; set; }

    public virtual FamilyTree FamilyTree { get; set; } = null!;

    public virtual ICollection<Marriage> MarriageSpouse1s { get; set; } = new List<Marriage>();

    public virtual ICollection<Marriage> MarriageSpouse2s { get; set; } = new List<Marriage>();

    public virtual User? User { get; set; }

    public virtual ICollection<FamilyMember> Children { get; set; } = new List<FamilyMember>();

    public virtual ICollection<FamilyMember> Parents { get; set; } = new List<FamilyMember>();
}

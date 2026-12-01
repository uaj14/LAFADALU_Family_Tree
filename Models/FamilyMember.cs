using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace LafadaluFamilyTree.Models;

public partial class FamilyMember {
    public long Id { get; set; }

    public long FamilyTreeId { get; set; }

    public long? UserId { get; set; }

    public string FirstName { get; set; } = null!;

    public string LastName { get; set; } = null!;
    
    public GenderEnum Gender { get; set; }

    public DateOnly? BirthDate { get; set; }

    public DateOnly? DeathDate { get; set; }

    public string? PhotoUrl { get; set; }

    public string? Biography { get; set; }

    public MemberVisibility BirthVisibility { get; set; }

    public MemberVisibility DeathVisibility { get; set; }

    public MemberVisibility PhotoVisibility { get; set; }

    public MemberVisibility BiographyVisibility { get; set; }

    public bool IsArchived { get; set; }

    public DateTime? ArchivedAt { get; set; }

    [ValidateNever]
    public virtual FamilyTree FamilyTree { get; set; } = null!;

    public virtual ICollection<Marriage> MarriageSpouse1s { get; set; } = new List<Marriage>();

    public virtual ICollection<Marriage> MarriageSpouse2s { get; set; } = new List<Marriage>();

    public virtual ICollection<ParentChild> Children { get; set; } = new List<ParentChild>();

    public virtual ICollection<ParentChild> Parents { get; set; } = new List<ParentChild>();
    public virtual User? User { get; set; }
    [NotMapped]
    public bool Visited { get; set; }
}

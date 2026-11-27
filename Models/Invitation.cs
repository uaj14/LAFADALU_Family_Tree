using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace LafadaluFamilyTree.Models;

public partial class Invitation
{
    public long Id { get; set; }

    public long TreeId { get; set; }

    public string? Email { get; set; }

    public string TokenHash { get; set; } = null!;

    public long CreatedBy { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime ExpiresAt { get; set; }

    public int? MaxUses { get; set; }

    public int UseCount { get; set; }

    [ValidateNever]
    public virtual User CreatedByNavigation { get; set; } = null!;

    [ValidateNever]
    public virtual FamilyTree Tree { get; set; } = null!;
}

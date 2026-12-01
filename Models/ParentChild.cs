using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace LafadaluFamilyTree.Models;

public partial class ParentChild {
    public long ParentId { get; set; }

    public long ChildId { get; set; }

    public ParentChildType Type { get; set; }

    public long FamilyTreeId { get; set; }

    [ValidateNever]
    public virtual FamilyMember Parent { get; set; } = null!;

    [ValidateNever]
    public virtual FamilyMember Child { get; set; } = null!;
}
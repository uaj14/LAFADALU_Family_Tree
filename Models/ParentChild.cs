using System;
using System.Collections.Generic;

namespace LafadaluFamilyTree.Models;

public partial class ParentChild {
    public long ParentId { get; set; }

    public long ChildId { get; set; }

    public ParentChildType Type { get; set; }

    public long FamilyTreeId { get; set; }

    public virtual FamilyMember Parent { get; set; } = null!;

    public virtual FamilyMember Child { get; set; } = null!;
}
using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace LafadaluFamilyTree.Models;

public partial class Marriage {
    public long Spouse1Id { get; set; }

    public long Spouse2Id { get; set; }

    public DateOnly? DateMarried { get; set; }

    public DateOnly? DateDivorced { get; set; }

    public long FamilyTreeId { get; set; }

    [ValidateNever]
    public virtual FamilyMember Spouse1 { get; set; } = null!;

    [ValidateNever]
    public virtual FamilyMember Spouse2 { get; set; } = null!;
}

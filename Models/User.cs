using System;
using System.Collections.Generic;

namespace LafadaluFamilyTree.Models;

public partial class User
{
    public long Id { get; set; }

    public string FirstName { get; set; } = null!;

    public string LastName { get; set; } = null!;

    public string Email { get; set; } = null!;

    public string PasswordHash { get; set; } = null!;

    public DateTime? EmailVerifiedAt { get; set; }

    public virtual ICollection<FamilyMember> FamilyMembers { get; set; } = new List<FamilyMember>();

    public virtual ICollection<FamilyTree> FamilyTrees { get; set; } = new List<FamilyTree>();

    public virtual ICollection<Invitation> Invitations { get; set; } = new List<Invitation>();

    public virtual ICollection<FamilyTree> Trees { get; set; } = new List<FamilyTree>();
}

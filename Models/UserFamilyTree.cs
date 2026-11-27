
namespace LafadaluFamilyTree.Models;

public partial class UserFamilyTree {
    public long UserId { get; set; }

    public long TreeId { get; set; }

    public TreeRole Role { get; set; }

    public virtual User User { get; set; } = null!;

    public virtual FamilyTree Tree { get; set; } = null!;
}

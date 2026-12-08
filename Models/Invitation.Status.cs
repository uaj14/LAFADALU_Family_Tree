namespace LafadaluFamilyTree.Models;

// Columns required by the invitations table. Kept in a separate file so the scaffolded
// Invitation.cs is not edited by hand.
public partial class Invitation
{
    // tree_role: viewer, editor, admin. Link invitations may only grant viewer or editor.
    public TreeRole Role { get; set; }

    // invitation_status: pending, accepted, revoked, expired.
    public InvitationStatus Status { get; set; } = InvitationStatus.Pending;
}
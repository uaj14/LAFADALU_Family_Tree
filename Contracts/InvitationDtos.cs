namespace LafadaluFamilyTree.Contracts;

// Shapes from frontend/CONTRACT.md (Invitations and membership).

public sealed record CreateInvitationRequest(string? Email, string? Role);

// Link is only returned when the invitation is created. Only a hash is stored, so the link cannot be shown again.
public sealed record InvitationResponse(
    long Id,
    string? Email,
    string Role,
    string Status,
    string? Link,
    DateTime CreatedAt,
    DateTime ExpiresAt);

public sealed record InvitationPreviewResponse(
    string TreeName,
    string InvitedBy,
    string? InvitedEmail,
    string Role,
    string? MemberName,
    string Status,
    DateTime ExpiresAt);

// MemberId is null until users can be linked to family members.
public sealed record AccessResponse(
    long UserId,
    string DisplayName,
    string Email,
    string Role,
    long? MemberId);

public sealed record UpdateAccessRequest(string? Role);

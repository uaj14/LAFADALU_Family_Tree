namespace LafadaluFamilyTree.Contracts;

// Request and response shapes from frontend/CONTRACT.md (Auth section).
// Tokens are not issued: sessions use an HttpOnly cookie, so Token is always null.

public sealed record RegisterRequest(string? Email, string? Password, string? DisplayName);

public sealed record LoginRequest(string? Email, string? Password);

public sealed record UserDto(long Id, string Email, string DisplayName);

public sealed record AuthResponse(string? Token, UserDto User);

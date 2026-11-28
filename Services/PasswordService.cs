using LafadaluFamilyTree.Models;
using Microsoft.AspNetCore.Identity;

namespace LAFADALU.Services;

// Password hashing with ASP.NET Core's PasswordHasher (PBKDF2-HMAC-SHA256, salted, iterated).
public sealed class PasswordService
{
    private readonly PasswordHasher<User> _hasher = new();

    // A real hash of a random value. Checking a password against it when the email is unknown
    // takes as long as a real check, so response times do not reveal which emails exist.
    private readonly string _decoyHash;

    public PasswordService()
    {
        _decoyHash = _hasher.HashPassword(new User(), Guid.NewGuid().ToString("N"));
    }

    public string Hash(User user, string password) =>
        _hasher.HashPassword(user, password);

    public bool Verify(User? user, string password)
    {
        if (user is null)
        {
            _hasher.VerifyHashedPassword(new User(), _decoyHash, password);
            return false;
        }

        var result = _hasher.VerifyHashedPassword(user, user.PasswordHash, password);
        return result is PasswordVerificationResult.Success
            or PasswordVerificationResult.SuccessRehashNeeded;
    }
}

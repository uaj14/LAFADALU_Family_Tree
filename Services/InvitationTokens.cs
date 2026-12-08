using System.Security.Cryptography;
using System.Text;

namespace LAFADALU.Services;

// Invitation tokens are 256 random bits. Only a SHA-256 hash is stored, so a database
// leak does not reveal any link that is still usable.
public static class InvitationTokens
{
    public static string Create()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    public static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}

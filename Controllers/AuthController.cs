using System.Globalization;
using System.Net.Mail;
using System.Security.Claims;
using LAFADALU.Services;
using LafadaluFamilyTree.Contracts;
using LafadaluFamilyTree.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using UserEntity = LafadaluFamilyTree.Models.User;

namespace LafadaluFamilyTree.Controllers;

// Sign-in endpoints for the React frontend (frontend/CONTRACT.md, Auth section).
// Paths are /api/auth/... because the frontend's base URL is /api by default.
[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public sealed class AuthController : ControllerBase
{
    private const int MinPasswordLength = 12;     // stronger than the 8 in the demo; see README
    private const int MaxPasswordLength = 128;    // limits hashing cost (denial-of-service)
    private const int MaxDisplayNameLength = 100;
    private const int MaxEmailLength = 254;

    private readonly FamilyTreeDbContext _db;
    private readonly PasswordService _passwords;
    private readonly ILogger<AuthController> _logger;

    public AuthController(FamilyTreeDbContext db, PasswordService passwords, ILogger<AuthController> logger)
    {
        _db = db;
        _passwords = passwords;
        _logger = logger;
    }

    // POST api/auth/register
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest? request, CancellationToken ct)
    {
        if (request is null)
            return Fail(StatusCodes.Status400BadRequest, "invalid_request", "Request body is required.");

        var email = NormalizeEmail(request.Email);
        if (email is null)
            return Fail(StatusCodes.Status400BadRequest, "invalid_email", "Enter a valid email address.", "email");

        var displayName = (request.DisplayName ?? string.Empty).Trim();
        if (displayName.Length == 0 || displayName.Length > MaxDisplayNameLength)
            return Fail(StatusCodes.Status400BadRequest, "invalid_display_name",
                $"Enter a display name of up to {MaxDisplayNameLength} characters.", "displayName");

        var password = request.Password ?? string.Empty;
        if (password.Length < MinPasswordLength || password.Length > MaxPasswordLength)
            return Fail(StatusCodes.Status400BadRequest, "invalid_password",
                $"Password must be between {MinPasswordLength} and {MaxPasswordLength} characters.", "password");

        var (firstName, lastName) = SplitName(displayName);
        var user = new UserEntity
        {
            FirstName = firstName,
            LastName = lastName,
            Email = email,
            PasswordHash = string.Empty
        };
        user.PasswordHash = _passwords.Hash(user, password);

        _db.Users.Add(user);
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            // The same answer whether or not the email exists, so this endpoint cannot be used to find accounts.
            return Fail(StatusCodes.Status409Conflict, "registration_failed",
                "We couldn't create an account with these details.");
        }

        await SignInAsync(user);
        return StatusCode(StatusCodes.Status201Created, new AuthResponse(null, ToDto(user)));
    }

    // POST api/auth/login
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Login([FromBody] LoginRequest? request, CancellationToken ct)
    {
        var email = NormalizeEmail(request?.Email);
        var password = request?.Password ?? string.Empty;

        UserEntity? user = email is null
            ? null
            : await _db.Users.SingleOrDefaultAsync(u => u.Email == email, ct);

        var passwordOk = password.Length is > 0 and <= MaxPasswordLength
            && _passwords.Verify(user, password);

        if (user is null || !passwordOk)
        {
            // Never log the email or password. The client gets one answer for every failure.
            _logger.LogWarning("Failed sign-in attempt.");
            return Fail(StatusCodes.Status401Unauthorized, "invalid_credentials",
                "Email or password is incorrect.");
        }

        await SignInAsync(user);
        return Ok(new AuthResponse(null, ToDto(user)));
    }

    // POST api/auth/logout
    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }

    // GET api/auth/me
    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        var userId = CurrentUserId;
        if (userId is null)
            return Unauthorized();

        var user = await _db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId.Value, ct);
        if (user is null)
        {
            // The account was deleted while the cookie was still valid.
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Unauthorized();
        }

        return Ok(ToDto(user));
    }

    private long? CurrentUserId =>
        long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), NumberStyles.None,
            CultureInfo.InvariantCulture, out var id) ? id : null;

    // The cookie carries only the user id. The email and name are not put in it.
    private async Task SignInAsync(UserEntity user)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString(CultureInfo.InvariantCulture))
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

        // SignInAsync replaces any existing cookie, which prevents session fixation.
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = false, AllowRefresh = false });
    }

    private static UserDto ToDto(UserEntity user) =>
        new(user.Id, user.Email, user.DisplayName);

    // Accepts a plain address only. "Name <a@b.c>" and similar forms are rejected.
    private static string? NormalizeEmail(string? raw)
    {
        var email = (raw ?? string.Empty).Trim().ToLowerInvariant();
        if (email.Length is 0 or > MaxEmailLength)
            return null;

        try
        {
            return new MailAddress(email).Address == email ? email : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    // "Ada Lovelace" becomes first "Ada", last "Lovelace". A single word goes in first_name.
    private static (string First, string Last) SplitName(string displayName)
    {
        var space = displayName.IndexOf(' ');
        return space < 0
            ? (displayName, string.Empty)
            : (displayName[..space], displayName[(space + 1)..].Trim());
    }

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    private IActionResult Fail(int status, string error, string message, string? field = null) =>
        StatusCode(status, new
        {
            error,
            message,
            errors = field is null ? null : new Dictionary<string, string[]> { [field] = new[] { message } }
        });
}

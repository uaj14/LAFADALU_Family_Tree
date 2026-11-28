namespace LafadaluFamilyTree.Security;

// Defends against cross-site request forgery for cookie sessions (defence in depth, on top of SameSite=Strict).
// A state-changing API request must come from an origin listed in Security:AllowedOrigins, or be
// marked same-origin by the browser (Sec-Fetch-Site). Requests with neither are refused.
public sealed class OriginCheckMiddleware
{
    private static readonly HashSet<string> StateChanging = new(StringComparer.OrdinalIgnoreCase)
    {
        HttpMethods.Post, HttpMethods.Put, HttpMethods.Patch, HttpMethods.Delete
    };

    private readonly RequestDelegate _next;
    private readonly HashSet<string> _allowedOrigins;

    public OriginCheckMiddleware(RequestDelegate next, IConfiguration configuration)
    {
        _next = next;
        _allowedOrigins = new HashSet<string>(
            configuration.GetSection("Security:AllowedOrigins").Get<string[]>() ?? [],
            StringComparer.OrdinalIgnoreCase);
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Path.StartsWithSegments("/api") && StateChanging.Contains(context.Request.Method))
        {
            var origin = context.Request.Headers.Origin.ToString();
            var fetchSite = context.Request.Headers["Sec-Fetch-Site"].ToString();

            var allowed = origin.Length > 0
                ? _allowedOrigins.Contains(origin)
                : string.Equals(fetchSite, "same-origin", StringComparison.OrdinalIgnoreCase);

            if (!allowed)
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(new
                {
                    error = "origin_not_allowed",
                    message = "This request was blocked."
                });
                return;
            }
        }

        await _next(context);
    }
}

using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using LafadaluFamilyTree.Models;
using LafadaluFamilyTree.Data;
using LafadaluFamilyTree.Security;
using LAFADALU.Services;
using LAFADALU.Services.FamilyGraph;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services
    .AddControllersWithViews()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter()));
builder.Services.AddOpenApi();

// Database. The connection string comes from user secrets or environment variables, never from appsettings.json.
builder.Services.AddDbContext<FamilyTreeDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        npgsqlOptions =>
        {
            npgsqlOptions.MapEnum<GenderEnum>("gender");
            npgsqlOptions.MapEnum<ParentChildType>("parent_child_type");
            npgsqlOptions.MapEnum<MemberVisibility>("member_visibility");
            npgsqlOptions.MapEnum<TreeRole>("tree_role");
            npgsqlOptions.MapEnum<InvitationStatus>("invitation_status");
        }));

// Services
builder.Services.AddScoped<FamilyRelationsDataLoader>();
builder.Services.AddScoped<FamilyRelationsIdentifier>();
builder.Services.AddScoped<FamilyGraphDataGenerator>();
builder.Services.AddScoped<TreeAccessService>();
builder.Services.AddSingleton<PasswordService>();
builder.Services.AddScoped<TreeMembershipAuthorizationFilter>();

// Authentication: an HttpOnly, Secure, SameSite=Strict cookie. The browser's JavaScript never sees the session.
// The "__Host-" prefix makes the browser refuse the cookie unless it is Secure, path "/", and host-only.
builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "__Host-lafadalu";
        options.Cookie.Path = "/";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Strict;

        // Short, fixed lifetime. Sliding expiry would keep a stolen cookie alive indefinitely.
        options.ExpireTimeSpan = TimeSpan.FromHours(4);
        options.SlidingExpiration = false;

        // API callers get status codes, not redirects to a login page.
        options.Events.OnRedirectToLogin = context =>
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
    });

// API controllers opt in to authentication and enforce per-tree membership and roles.
// A global fallback policy is deliberately not used: it would also block the MVC pages and static files.
builder.Services.AddAuthorization();

// Rate limiting: at most 10 sign-in or registration attempts per address every 15 minutes.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(15),
                QueueLimit = 0
            }));
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseRouting();
app.UseMiddleware<OriginCheckMiddleware>();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllers();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
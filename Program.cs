using LafadaluFamilyTree.Models;
using LafadaluFamilyTree.Data;
using LAFADALU.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();

// Database
builder.Services.AddDbContext<FamilyTreeDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        npgsqlOptions =>
            npgsqlOptions.MapEnum<GenderEnum>("gender")));

// Family relationship services
builder.Services.AddScoped<FamilyRelationsDataLoader>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider
        .GetRequiredService<FamilyTreeDbContext>();

    try
    {
        var members = await db.FamilyMembers
            .Include(m => m.Parents)
                .ThenInclude(pc => pc.Parent)
            .Include(m => m.Children)
                .ThenInclude(pc => pc.Child)
            .ToListAsync();

        foreach (var member in members)
        {
            Console.WriteLine(
                $"{member.FirstName} {member.LastName}: " +
                $"{member.Parents.Count} parents, " +
                $"{member.Children.Count} children");
        }

        Console.WriteLine("Navigation property test successful.");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Navigation property test failed: {ex}");
    }
}
app.Run();
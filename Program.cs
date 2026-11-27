
using System.Text.Json.Serialization;
using LafadaluFamilyTree.Models;
using LafadaluFamilyTree.Data;
using LAFADALU.Services;
using LAFADALU.Services.FamilyGraph;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services
    .AddControllersWithViews()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter()));
builder.Services.AddOpenApi();

// Database
builder.Services.AddDbContext<FamilyTreeDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        npgsqlOptions => {
            npgsqlOptions.MapEnum<GenderEnum>("gender");
            npgsqlOptions.MapEnum<ParentChildType>("parent_child_type");
            npgsqlOptions.MapEnum<MemberVisibility>("member_visibility");
        }));

// Family relationship services
builder.Services.AddScoped<FamilyRelationsDataLoader>();
builder.Services.AddScoped<FamilyGraphDataGenerator>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment()) {
    app.MapOpenApi();
}

if (!app.Environment.IsDevelopment()) {
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

// Enable attribute-routed API controllers.
app.MapControllers();

// Existing MVC routes.
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();

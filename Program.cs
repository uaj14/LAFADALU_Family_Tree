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
        {
            npgsqlOptions.MapEnum<GenderEnum>("gender");
            npgsqlOptions.MapEnum<ParentChildType>("parent_child_type");
        }));

// Family relationship services
builder.Services.AddScoped<FamilyRelationsDataLoader>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment()) {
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


using (var scope = app.Services.CreateScope()) {
    var services = scope.ServiceProvider;

    var db = services.GetRequiredService<FamilyTreeDbContext>();

    var loader = services.GetRequiredService<FamilyRelationsDataLoader>();

    try {
        const string startingPersonName = "John Fitzgerald Kennedy";

        Console.WriteLine();
        Console.WriteLine("========================================");
        Console.WriteLine(" FAMILY RELATIONSHIP ALGORITHM TEST");
        Console.WriteLine("========================================");

        // 1. Find the starting person.
        var candidates = await db.FamilyMembers
            .Where(m => m.LastName == "Kennedy")
            .ToListAsync();

        var startingPersonRecord = candidates.SingleOrDefault(m =>
            $"{m.FirstName} {m.LastName}".Equals(
                startingPersonName,
                StringComparison.OrdinalIgnoreCase));

        if (startingPersonRecord == null) {
            Console.WriteLine(
                $"Starting person not found: {startingPersonName}");

            Console.WriteLine("Available Kennedy records:");

            foreach (var member in candidates) {
                Console.WriteLine(
                    $"{member.Id}: {member.FirstName} {member.LastName}");
            }
        }
        else {
            long familyTreeId = startingPersonRecord.FamilyTreeId;
            long startingPersonId = startingPersonRecord.Id;

            Console.WriteLine($"Family tree ID: {familyTreeId}");
            Console.WriteLine(
                $"Starting person: {startingPersonName}");
            Console.WriteLine(
                $"Starting person ID: {startingPersonId}");

            // 2. Load the complete family graph from PostgreSQL.
            Console.WriteLine();
            Console.WriteLine("Loading family graph...");

            var startingPerson = await loader.LoadFamilyGraphAsync(
                familyTreeId,
                startingPersonId);

            if (startingPerson == null) {
                Console.WriteLine("Family graph could not be loaded.");
            }
            else {
                Console.WriteLine("Family graph loaded successfully.");

                // 3. Execute the relationship algorithm.
                Console.WriteLine();
                Console.WriteLine("Calculating family relationships...");
                Console.WriteLine();

                var identifier = new FamilyRelationsIdentifier();

                var results = identifier.Tree(startingPerson);

                // 4. Display the results.
                foreach (var result in results) {
                    Console.WriteLine(
                        $"{result.Person.FirstName} " +
                        $"{result.Person.LastName}: " +
                        $"{result.Relationship} " +
                        $"({result.Lineage})");
                }

                // 5. Verify the Visited flags have been reset.
                bool visitedFlagsReset = results.All(
                    r => !r.Person.Visited);

                Console.WriteLine();
                Console.WriteLine($"People identified: {results.Count}");

                Console.WriteLine(
                    visitedFlagsReset
                        ? "Visited flags reset successfully."
                        : "ERROR: Some Visited flags remain true.");

                Console.WriteLine();
                Console.WriteLine(
                    "Family relationship test completed.");
            }
        }
    }
    catch (Exception ex) {
        Console.WriteLine();
        Console.WriteLine("Family relationship test failed:");
        Console.WriteLine(ex);
    }
}

app.Run();
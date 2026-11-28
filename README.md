# LAFADALU_Family_Tree

## Local database configuration

The application and PostgreSQL integration tests read
`ConnectionStrings:DefaultConnection` from user secrets or the
`ConnectionStrings__DefaultConnection` environment variable. Configure a
local connection string without committing credentials:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=postgres;Username=postgres;Password=YOUR_LOCAL_PASSWORD" --project .\LafadaluFamilyTree.csproj
```

Then run the tests with `dotnet test .\LAFADALU.Tests\LAFADALU.Tests.csproj`.

## LegacySchemas
This directory contains .sql files that were previously used for testing, but are no longer up to date.

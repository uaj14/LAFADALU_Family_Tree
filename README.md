# LAFADALU_Family_Tree

## Set up the site locally

Use the same checkout for both the backend and frontend. In particular, do not
run Vite from an older copy of the repository: it may use the browser-only demo
adapter and save data only in that browser.

### 1. Prepare PostgreSQL

Use a PostgreSQL database that already exists and whose schema matches the
application's EF Core model. The checked-in default connection string targets
the database named `postgres`; user secrets or the
`ConnectionStrings__DefaultConnection` environment variable may override it.
Configure the connection string with .NET user secrets from the repository
root, replacing the example values only if you are using a different database:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=postgres;Username=postgres;Password=YOUR_LOCAL_PASSWORD" --project .\LafadaluFamilyTree.csproj
```

The connection string is intentionally kept out of source control. The
application reads it from user secrets or the
`ConnectionStrings__DefaultConnection` environment variable. This repository
does not currently create databases or apply EF migrations automatically.
Apply the current database upgrade scripts manually to the database named in
the effective connection string. For the checked-in default, use:

```powershell
Set-Location (git rev-parse --show-toplevel)
Test-Path .\Database\Upgrades\20261128_add_unspecified_gender.sql
psql -h localhost -p 5432 -U postgres -d postgres -f .\Database\Upgrades\20261128_add_unspecified_gender.sql
```

If you configure a different database name, make sure that database exists,
has the current application schema, and use that same name in both the
connection string and the `psql -d` argument. A database named `lafadalu` is
not created automatically; do not use that name unless you have created and
initialized it yourself. The upgrade adds the `unspecified` label to the
`gender` enum, which is needed when creating a person without selecting male
or female. SQL files in `LegacySchemas` are obsolete and should not be used to
initialize the current database.

### 2. Start the ASP.NET backend

From the repository root, start the HTTPS profile in a terminal and leave it
running:

```powershell
dotnet run --launch-profile https
```

The development profile listens on `https://localhost:7180` and
`http://localhost:5043`. The frontend's development proxy targets the HTTPS
address.

### 3. Start the frontend

Open a second terminal at the same checkout. Use Node.js 22.12 or newer:

```powershell
Set-Location .\frontend
Copy-Item .env.example .env.local
npm ci
npm run dev
```

Open the Vite URL, normally `http://localhost:5173`. The example environment
selects `VITE_BACKEND=dotnet`, sends `/api` requests through Vite to the ASP.NET
backend, and uses the backend's cookie-based registration and sign-in endpoints.
Register or sign in before creating a tree. The backend requires passwords of
at least 12 characters.

Keep Vite on port 5173: it is included in the backend's development origin
allowlist. If the port is occupied, stop the other Vite process and restart
this frontend; Vite is configured to fail instead of silently choosing another
port.

### 4. Confirm data is using the backend

After registering/signing in and creating a tree with its first person:

- The frontend should show backend API errors if the ASP.NET app is stopped;
  it should not silently switch to demo data.
- In browser developer tools, Network should show `/api/auth/...` and
  `/api/trees...` requests with successful responses.
- Check the same PostgreSQL database named in the connection string for the
  new records in `family_tree` and `family_member`.

To explicitly run the fictional browser-local demo instead, set
`VITE_BACKEND=mock` in `frontend\.env.local` and restart Vite. Mock-mode changes
are not written to PostgreSQL.

For frontend checks, run `npm run check` from `frontend`. For .NET tests, run
`dotnet test .\LAFADALU.Tests\LAFADALU.Tests.csproj` from the repository root.
Some integration tests require the configured PostgreSQL database.

## Backend and frontend scope

The frontend reads trees, people, parent links, and marriages from the
tree-scoped ASP.NET API; it builds the D3 layout in the browser from those
responses. The backend supports CRUD for these core resources. Invitations,
tree access management, visibility settings, and themes are not integrated in
the current frontend adapter. Use this adapter with a development database.

## LegacySchemas

This directory contains SQL files that were previously used for testing, but
are no longer up to date.

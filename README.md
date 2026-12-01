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
the effective connection string. For example, from the repository root,
replace `$databaseName` with the database from that connection string:

```powershell
$databaseName = "postgres"
psql -h localhost -p 5432 -U postgres -d $databaseName -f .\Database\Upgrades\20261128_add_unspecified_gender.sql
psql -h localhost -p 5432 -U postgres -d $databaseName -f .\Database\Upgrades\20261130_enforce_single_direct_relationship.sql
psql -h localhost -p 5432 -U postgres -d $databaseName -f .\Database\Upgrades\20261130_enforce_acyclic_parent_child.sql
```

If you configure a different database name, make sure that database exists,
has the current application schema, and use that same name in both the
connection string and the `psql -d` argument. A database named `lafadalu` is
not created automatically; do not use that name unless you have created and
initialized it yourself. The first upgrade adds the `unspecified` label to the
`gender` enum, which is needed when creating a person without selecting male
or female. The second enforces that a member pair can have only one direct
relationship. It refuses to install if existing data already violates the
rule; resolve any reported conflicts before retrying. The third upgrade
prevents parent-child links from creating cycles. It reports but retains
pre-existing cycles, so resolve any reported cycles separately if the database
must be fully acyclic. SQL files in
`LegacySchemas` are obsolete and should not be used to initialize the current
database.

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

### Reset the isolated relationship-test database

The integration-test fixture
`LAFADALU.Tests\Fixtures\synthetic_family_backup.sql` contains the schema and
base data for family tree ID 1. The setup script then runs
`Database\Seed\family_tree_2_family1_family2.sql` to create tree ID 2: two
complete copies of tree 1, with surnames `Family1` and `Family2`. Tree 2
contains 124 members, 122 parent-child links, and 62 marriages. In addition,
`G5-2-F-Spouse Family2` is a biological child of
`G4-15-F Family1` and `G4-16-M-Spouse Family1`; no other cross-family links
are present. The database is rebuilt separately from the application database
and does not change `postgres` or any other database.
The seeded account is user ID 1 (`test@test.ca`, password `pass`); its password
is stored using the application's ASP.NET Identity password-hashing format.
This intentionally weak password is for the isolated development/test database
only.

From the repository root, create or reset the dedicated `lafadalu_dev` database:

```powershell
.\build-dev-db.ps1
```

If `lafadalu_dev` already exists, reset that development database explicitly:

```powershell
.\build-dev-db.ps1 -Reset
```

The script prompts for the PostgreSQL password, restores the schema and fixture,
including the relationship database triggers, seeds both trees, and verifies
their members and relationships. User 1 owns both trees and has the seeded
test account email and hashed password.
`-Reset` drops **only** `lafadalu_dev`; do not change the script's fixed
database target. The script does not change application settings. Database
integration tests take the host and credentials from the configured
`ConnectionStrings:DefaultConnection` but override its database name to
`lafadalu_dev`, so they do not run against the site's configured database.
After restoring the test database, run the .NET test command above.

## Backend and frontend scope

The frontend reads trees, people, parent links, and marriages from the
tree-scoped ASP.NET API; it builds the D3 layout in the browser from those
responses. The backend supports CRUD for these core resources. Invitations,
tree access management, visibility settings, and themes are not integrated in
the current frontend adapter. Tree and graph APIs require a signed-in user
with a `viewer`, `editor`, or `admin` membership for the requested tree.
Viewers can read; editors can also update members and relationships; only
admins can rename or delete trees. Creating a tree assigns the signed-in user
the admin role. Use this adapter with a development database.

## LegacySchemas

This directory contains SQL files that were previously used for testing, but
are no longer up to date.

# LAFADALU Family Tree

A web app for building and sharing a family tree with your relatives. You add people and how they're connected, and the app draws the tree and labels everyone relative to whoever you pick ("paternal first cousin", "mother-in-law"). Owners, editors and viewers each get different permissions, and inviting relatives by email is in progress.

![Family tree view, seen from one person, with relationship labels](docs/tree-view.png)

*Screenshot from the built-in demo mode, which uses made-up sample data stored in the browser.*

**Stack:** React 19, D3, Vite · ASP.NET Core, Entity Framework Core · PostgreSQL

## Team

Built by a team of three for an Algonquin College course:

- **Jonathan An ([uaj14](https://github.com/uaj14))**: ASP.NET Core API, database schema, the relationship algorithm and backend tests
- **Ralph Lubin**: registration and sign-in, rate limiting, role checks on every tree route, test data and the dev database script
- **[Dawit Zelleke](https://github.com/DawitZelleke)**: React and D3 frontend

### What Dawit built

- The React frontend: accounts, trees, people, profiles, invitations and settings pages
- The D3 tree chart: generation rows, marriage and parent-child lines, zoom and pan, and keyboard controls (arrow keys pan, +/- zoom, Home fits the tree)
- Relationship labels from any person's point of view, "cousin" search, and highlighted paths between two people
- Owner, contributor and viewer permissions and per-person privacy in the UI, with invitations tied to the invited person's email
- The adapter that connects the frontend to the ASP.NET API, plus a browser-only demo mode
- The frontend test suite (`npm test` in `frontend/`)

## Set up the site locally

Use the same checkout for both the backend and frontend. In particular, do not
run Vite from an older copy of the repository: it may use the browser-only demo
adapter and save data only in that browser.

### 1. Prepare PostgreSQL

Requires **PostgreSQL 17 or newer**. The database fixture is a PostgreSQL 17+
dump (it sets `transaction_timeout`), so restoring it on an older server fails.

The site uses the `lafadalu_dev` database. The checked-in default connection
string in `appsettings.json` already targets it, without a password. The old
`postgres` database is outdated; do not point the site at it. Set the full
connection string, including your password, with .NET user secrets from the
repository root:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=lafadalu_dev;Username=postgres;Password=YOUR_LOCAL_PASSWORD" --project .\LafadaluFamilyTree.csproj
```

The `ConnectionStrings__DefaultConnection` environment variable may be used
instead. Keep the password out of source control.

Create the database with the setup script (see
[Create or reset the development database](#create-or-reset-the-development-database)
below):

```powershell
.\build-dev-db.ps1
```

The script creates `lafadalu_dev`, loads the schema and test data, and applies
every script in `Database\Upgrades` in date order. When a new upgrade script is
added, apply it to an existing database without resetting it:

```powershell
psql -h localhost -p 5432 -U postgres -d lafadalu_dev -f .\Database\Upgrades\<new_upgrade>.sql
```

The current upgrades are safe to run more than once. The first adds the
`unspecified` label to the `gender` enum, which is needed when creating a person
without selecting male or female. The second enforces that a member pair can
have only one direct relationship. It refuses to install if existing data
already violates the rule; resolve any reported conflicts before retrying. The
third prevents parent-child links from creating cycles. It reports but retains
pre-existing cycles, so resolve any reported cycles separately if the database
must be fully acyclic. SQL files in `LegacySchemas` are obsolete and should not
be used to initialize the current database.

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
Integration tests use the `lafadalu_dev` database. They create and then remove
temporary records, and some temporarily change and restore existing ones.

### Create or reset the development database

The integration-test fixture
`LAFADALU.Tests\Fixtures\synthetic_family_backup.sql` contains the schema and
base data for family tree ID 1. The setup script then runs
`Database\Seed\family_tree_2_family1_family2.sql` to create tree ID 2: two
complete copies of tree 1, with surnames `Family1` and `Family2`. Tree 2
contains 124 members, 122 parent-child links, and 62 marriages. In addition,
`G5-2-F-Spouse Family2` is a biological child of
`G4-15-F Family1` and `G4-16-M-Spouse Family1`; no other cross-family links
are present.
The seeded account is user ID 1 (`test@test.ca`, password `pass`); its password
is stored using the application's ASP.NET Identity password-hashing format.
This intentionally weak password is for local development only.

From the repository root, create or reset the dedicated `lafadalu_dev` database:

```powershell
.\build-dev-db.ps1
```

If `lafadalu_dev` already exists, reset that development database explicitly:

```powershell
.\build-dev-db.ps1 -Reset
```

The script prompts for the PostgreSQL password, restores the schema and fixture,
applies every upgrade script in `Database\Upgrades`, seeds both trees, and
verifies their members, relationships, and database triggers. User 1 owns both
trees and has the seeded test account email and hashed password.

> **Warning:** `lafadalu_dev` is also the site's database. `-Reset` deletes it
> and everything in it, including trees, people, and accounts you created
> through the site, and replaces it with the test data. Back it up first if you
> need to keep that data, for example
> `pg_dump -h localhost -U postgres -d lafadalu_dev -f lafadalu_dev_backup.sql`.

`-Reset` drops only `lafadalu_dev`; do not change the script's fixed database
target. The script does not change application settings. Database integration
tests take the host and credentials from the configured
`ConnectionStrings:DefaultConnection` and always use the `lafadalu_dev`
database. After creating or resetting the database, run the .NET test command
above.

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

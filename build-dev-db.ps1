param(
    [string]$PgHost = "localhost",
    [int]$Port = 5432,
    [string]$User = "postgres",
    [switch]$Reset
)

$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

# This script may only create or replace this isolated development database.
$Database = "lafadalu_dev"
$Fixture = Join-Path $PSScriptRoot "LAFADALU.Tests\Fixtures\synthetic_family_backup.sql"

if (-not (Test-Path $Fixture)) {
    throw "Missing test database fixture: $Fixture"
}

$psql = "C:\Program Files\PostgreSQL\18\bin\psql.exe"
if (-not (Test-Path $psql)) {
    $cmd = Get-Command psql -ErrorAction SilentlyContinue
    if (-not $cmd) {
        throw "psql.exe not found. Install PostgreSQL or add psql to PATH."
    }
    $psql = $cmd.Source
}

$secure = Read-Host "Password for PostgreSQL user $User" -AsSecureString
$bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
try {
    $env:PGPASSWORD = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr)
}
finally {
    [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr)
}

function Invoke-Psql {
    param(
        [string]$Db,
        [string[]]$Arguments
    )

    & $psql -h $PgHost -p $Port -U $User -d $Db -v ON_ERROR_STOP=1 @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "psql failed on database '$Db'."
    }
}

try {
    $exists = & $psql -h $PgHost -p $Port -U $User -d postgres -tAc `
        "SELECT 1 FROM pg_database WHERE datname='$Database';"
    if ($LASTEXITCODE -ne 0) {
        throw "Could not check PostgreSQL databases. Confirm the server is running and credentials are valid."
    }

    if ($exists -eq "1") {
        if (-not $Reset) {
            throw "Database '$Database' already exists. To replace only this development database, run again with -Reset."
        }

        Invoke-Psql "postgres" @("-c", "DROP DATABASE $Database WITH (FORCE);")
        Write-Host "Dropped existing $Database"
    }

    Invoke-Psql "postgres" @("-c", "CREATE DATABASE $Database;")
    Write-Host "Created $Database"

    Write-Host "Loading the schema and tree-1 fixture..."
    Invoke-Psql $Database @("-f", $Fixture)

    $sql = @"
SELECT
    (SELECT count(*) FROM family_tree),
    t.id,
    t.name,
    (SELECT count(*) FROM family_member WHERE family_tree_id = t.id),
    (SELECT count(*) FROM parent_child WHERE family_tree_id = t.id),
    (SELECT count(*) FROM marriages WHERE family_tree_id = t.id),
    (SELECT count(*) FROM user_family_tree
      WHERE tree_id = t.id AND user_id = 1 AND role = 'admin'),
    (SELECT count(*) FROM users
      WHERE id = t.created_by AND id = 1 AND email = 'test@test.ca'),
    (SELECT count(*) FROM users),
    (SELECT count(*) FROM users
      WHERE id = 1 AND email = 'test@test.ca' AND password_hash LIKE 'AQAAAA%'),
    (SELECT count(*) FROM pg_trigger
      WHERE tgrelid IN (
          'public.parent_child'::regclass,
          'public.marriages'::regclass
      )
      AND tgname IN (
          'parent_child_single_direct_relationship_trigger',
          'marriages_single_direct_relationship_trigger',
          'parent_child_z_acyclic_trigger'
      )
      AND NOT tgisinternal),
    (SELECT min(id) FROM family_member WHERE family_tree_id = t.id),
    (SELECT max(id) FROM family_member WHERE family_tree_id = t.id)
FROM family_tree t;
"@
    $row = & $psql -h $PgHost -p $Port -U $User -d $Database -tAF "|" -c $sql
    if ($LASTEXITCODE -ne 0) {
        throw "Could not validate restored family-tree data."
    }

    $values = $row.Trim().Split("|")
    if ($values.Count -ne 13) {
        throw "Expected exactly one family tree in the restored fixture."
    }

    $actual = @{
        TreeCount = [int]$values[0]
        TreeId = [int]$values[1]
        TreeName = $values[2]
        Members = [int]$values[3]
        ParentLinks = [int]$values[4]
        Marriages = [int]$values[5]
        Memberships = [int]$values[6]
        CreatorExists = [int]$values[7]
        Users = [int]$values[8]
        HashedTestAccount = [int]$values[9]
        RelationshipTriggers = [int]$values[10]
        FirstMemberId = [int]$values[11]
        LastMemberId = [int]$values[12]
    }

    if ($actual.TreeCount -ne 1 -or
        $actual.TreeId -ne 1 -or
        $actual.TreeName -ne "Synthetic Family Test" -or
        $actual.Members -ne 62 -or
        $actual.ParentLinks -ne 60 -or
        $actual.Marriages -ne 31 -or
        $actual.Memberships -ne 1 -or
        $actual.CreatorExists -ne 1 -or
        $actual.Users -ne 1 -or
        $actual.HashedTestAccount -ne 1 -or
        $actual.RelationshipTriggers -ne 3 -or
        $actual.FirstMemberId -ne 1 -or
        $actual.LastMemberId -ne 62) {
        throw "Restored fixture validation failed. Expected tree 1 with members 1-62 and test user 1 (test@test.ca) as owner/admin, with a hashed password and all relationship guards."
    }

    Write-Host ""
    Write-Host "Development database '$Database' is ready:"
    Write-Host "  Tree 1: $($actual.TreeName)"
    Write-Host "  Members: $($actual.Members)"
    Write-Host "  Member IDs: $($actual.FirstMemberId)-$($actual.LastMemberId)"
    Write-Host "  Test login: test@test.ca / pass"
    Write-Host "  Parent-child links: $($actual.ParentLinks)"
    Write-Host "  Marriages: $($actual.Marriages)"
    Write-Host "  Relationship guard triggers: $($actual.RelationshipTriggers)"
    Write-Host "  No other family trees are included."
}
finally {
    Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
}

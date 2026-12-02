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
$Seed = Join-Path $PSScriptRoot "Database\Seed\family_tree_2_family1_family2.sql"
$UpgradeDir = Join-Path $PSScriptRoot "Database\Upgrades"

if (-not (Test-Path $Fixture)) {
    throw "Missing test database fixture: $Fixture"
}
if (-not (Test-Path $Seed)) {
    throw "Missing family-tree-2 seed script: $Seed"
}

# Upgrade scripts are named YYYYMMDD_description.sql, so sorting by name applies them in date order.
$Upgrades = @(Get-ChildItem -Path $UpgradeDir -Filter "*.sql" -File | Sort-Object Name)
if ($Upgrades.Count -eq 0) {
    throw "No database upgrade scripts found in $UpgradeDir"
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
    # The fixture may already include some upgrades; each upgrade script is safe to re-run.
    foreach ($upgrade in $Upgrades) {
        Write-Host "Applying upgrade $($upgrade.Name)..."
        Invoke-Psql $Database @("-f", $upgrade.FullName)
    }
    Write-Host "Seeding two disconnected copies in family tree 2..."
    Invoke-Psql $Database @("-f", $Seed)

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
    (SELECT max(id) FROM family_member WHERE family_tree_id = t.id),
    (SELECT count(*) FROM family_tree WHERE id = 2 AND created_by = 1
      AND EXISTS (
          SELECT 1 FROM user_family_tree
          WHERE tree_id = 2 AND user_id = 1 AND role = 'admin'
      )),
    (SELECT count(*) FROM family_member WHERE family_tree_id = 2),
    (SELECT count(*) FROM family_member
      WHERE family_tree_id = 2 AND last_name = 'Family1'),
    (SELECT count(*) FROM family_member
      WHERE family_tree_id = 2 AND last_name = 'Family2'),
    (SELECT count(*) FROM parent_child WHERE family_tree_id = 2),
    (SELECT count(*) FROM marriages WHERE family_tree_id = 2),
    (SELECT count(*) FROM parent_child link
      JOIN family_member parent ON parent.id = link.parent_id
        AND parent.family_tree_id = link.family_tree_id
      JOIN family_member child ON child.id = link.child_id
        AND child.family_tree_id = link.family_tree_id
      WHERE link.family_tree_id = 2
        AND parent.last_name <> child.last_name
        AND parent.last_name = 'Family1'
        AND parent.first_name IN ('G4-15-F', 'G4-16-M-Spouse')
        AND child.last_name = 'Family2'
        AND child.first_name = 'G5-2-F-Spouse'
        AND link.type = 'biological'),
    (SELECT count(*) FROM parent_child link
      JOIN family_member parent ON parent.id = link.parent_id
        AND parent.family_tree_id = link.family_tree_id
      JOIN family_member child ON child.id = link.child_id
        AND child.family_tree_id = link.family_tree_id
      WHERE link.family_tree_id = 2
        AND parent.last_name <> child.last_name
        AND NOT (
            parent.last_name = 'Family1'
            AND parent.first_name IN ('G4-15-F', 'G4-16-M-Spouse')
            AND child.last_name = 'Family2'
            AND child.first_name = 'G5-2-F-Spouse'
            AND link.type = 'biological'
        )),
    (SELECT count(*) FROM marriages marriage
      JOIN family_member spouse1 ON spouse1.id = marriage.spouse1_id
        AND spouse1.family_tree_id = marriage.family_tree_id
      JOIN family_member spouse2 ON spouse2.id = marriage.spouse2_id
        AND spouse2.family_tree_id = marriage.family_tree_id
      WHERE marriage.family_tree_id = 2
        AND spouse1.last_name <> spouse2.last_name)
FROM family_tree t
WHERE t.id = 1;
"@
    $row = & $psql -h $PgHost -p $Port -U $User -d $Database -tAF "|" -c $sql
    if ($LASTEXITCODE -ne 0) {
        throw "Could not validate restored family-tree data."
    }

    $values = $row.Trim().Split("|")
    if ($values.Count -ne 22) {
        throw "Expected the two seeded family trees in the restored fixture."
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
        Tree2OwnedByTestUser = [int]$values[13]
        Tree2Members = [int]$values[14]
        Tree2Family1Members = [int]$values[15]
        Tree2Family2Members = [int]$values[16]
        Tree2ParentLinks = [int]$values[17]
        Tree2Marriages = [int]$values[18]
        Tree2CrossFamilyParentLinks = [int]$values[19]
        Tree2UnexpectedCrossFamilyParentLinks = [int]$values[20]
        Tree2CrossFamilyMarriages = [int]$values[21]
    }

    if (    $actual.TreeCount -ne 2 -or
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
        $actual.LastMemberId -ne 62 -or
        $actual.Tree2OwnedByTestUser -ne 1 -or
        $actual.Tree2Members -ne 124 -or
        $actual.Tree2Family1Members -ne 62 -or
        $actual.Tree2Family2Members -ne 62 -or
        $actual.Tree2ParentLinks -ne 122 -or
        $actual.Tree2Marriages -ne 62 -or
        $actual.Tree2CrossFamilyParentLinks -ne 2 -or
        $actual.Tree2UnexpectedCrossFamilyParentLinks -ne 0 -or
        $actual.Tree2CrossFamilyMarriages -ne 0) {
        throw "Restored fixture validation failed. Expected trees 1 and 2, the test account and relationship guards, and the complete two-family tree-2 dataset."
    }

    Write-Host ""
    Write-Host "Development database '$Database' is ready:"
    Write-Host "  Tree 1: $($actual.TreeName)"
    Write-Host "  Members: $($actual.Members)"
    Write-Host "  Member IDs: $($actual.FirstMemberId)-$($actual.LastMemberId)"
    Write-Host "  Test login: test@test.ca / pass"
    Write-Host "  Tree 2: $($actual.Tree2Members) members ($($actual.Tree2Family1Members) Family1, $($actual.Tree2Family2Members) Family2), $($actual.Tree2ParentLinks) parent links, $($actual.Tree2Marriages) marriages"
    Write-Host "  Cross-family biological parent links: $($actual.Tree2CrossFamilyParentLinks)"
    Write-Host "  Parent-child links: $($actual.ParentLinks)"
    Write-Host "  Marriages: $($actual.Marriages)"
    Write-Host "  Relationship guard triggers: $($actual.RelationshipTriggers)"
    Write-Host "  No other family trees are included."
}
finally {
    Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
}

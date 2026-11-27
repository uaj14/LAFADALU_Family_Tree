param(
    [string]$PgHost = "localhost",
    [int]$Port = 5432,
    [string]$User = "postgres",
    [string]$Database = "lafadalu_dev",
    [switch]$Reset,
    [switch]$RunTests
)

$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

# Locate psql
$psql = "C:\Program Files\PostgreSQL\18\bin\psql.exe"
if (-not (Test-Path $psql)) {
    $cmd = Get-Command psql -ErrorAction SilentlyContinue
    if (-not $cmd) { throw "psql.exe not found. Install PostgreSQL 18 or edit the path in this script." }
    $psql = $cmd.Source
}

# Ask for the password once and keep it only for this session
$secure = Read-Host "Password for user $User" -AsSecureString
$bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
$env:PGPASSWORD = [Runtime.InteropServices.Marshal]::PtrToStringAuto($bstr)
[Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr)

function Invoke-Psql {
    param([string]$Db, [string[]]$Arguments)
    & $psql -h $PgHost -p $Port -U $User -d $Db -v ON_ERROR_STOP=1 @Arguments
    if ($LASTEXITCODE -ne 0) { throw "psql failed on database '$Db'." }
}

try {
    # Check the files exist before touching the database
    $files = @(
        "LAFADALU.Tests\Fixtures\synthetic_family_backup.sql",
        "testquery.sql"
    )
    foreach ($f in $files) {
        if (-not (Test-Path $f)) { throw "Missing file: $f" }
    }

    # Create or reset the database
    $exists = & $psql -h $PgHost -p $Port -U $User -d postgres -tAc "SELECT 1 FROM pg_database WHERE datname='$Database';"
    if ($exists -eq "1") {
        if (-not $Reset) {
            throw "Database '$Database' already exists. Run again with -Reset to rebuild it."
        }
        Invoke-Psql "postgres" @("-c", "DROP DATABASE $Database;")
        Write-Host "Dropped $Database"
    }
    Invoke-Psql "postgres" @("-c", "CREATE DATABASE $Database;")
    Write-Host "Created $Database"

    # Load in the correct order
    foreach ($f in $files) {
        Write-Host "Loading $f ..."
        Invoke-Psql $Database @("-f", $f)
    }

    # Check the counts per family
    $sql = 'SELECT t.name, (SELECT count(*) FROM family_member m WHERE m.family_tree_id = t.id), (SELECT count(*) FROM parent_child p WHERE p.family_tree_id = t.id), (SELECT count(*) FROM marriages x WHERE x.family_tree_id = t.id) FROM family_tree t ORDER BY t.name;'
    $rows = & $psql -h $PgHost -p $Port -U $User -d $Database -tAF "|" -c $sql

    # Expected values: Kennedy from testquery.sql, synthetic from the fixture
    $expected = @{
        "JFK Immediate Family Test" = @{ Members = 16; Links = 26; Marriages = 2 }
        "Synthetic Family Test"     = @{ Members = 62 }
    }

    $seen = @{}
    Write-Host ""
    foreach ($row in $rows) {
        $p = $row.Split("|")
        $name = $p[0]
        $actual = @{ Members = [int]$p[1]; Links = [int]$p[2]; Marriages = [int]$p[3] }
        Write-Host ("{0,-28} members={1} links={2} marriages={3}" -f $name, $actual.Members, $actual.Links, $actual.Marriages)
        if ($expected.ContainsKey($name)) {
            $seen[$name] = $true
            foreach ($key in $expected[$name].Keys) {
                if ($actual[$key] -ne $expected[$name][$key]) {
                    throw "Count mismatch for '$name': $key is $($actual[$key]), expected $($expected[$name][$key])."
                }
            }
        }
    }
    foreach ($name in $expected.Keys) {
        if (-not $seen.ContainsKey($name)) { throw "Family '$name' is missing from the database." }
    }
    Write-Host ""
    Write-Host "Counts match. Database '$Database' is ready."

    # Optionally run the tests against the new database
    if ($RunTests) {
        $env:ConnectionStrings__DefaultConnection = "Host=$PgHost;Port=$Port;Database=$Database;Username=$User;Password=$($env:PGPASSWORD)"
        dotnet test
        if ($LASTEXITCODE -ne 0) { throw "dotnet test reported failures." }
    }
}
finally {
    Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
}
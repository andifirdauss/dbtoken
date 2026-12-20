$ErrorActionPreference = 'Stop'
$name = 'tokendb-oracle-' + [guid]::NewGuid().ToString('N').Substring(0, 8)
$previous = @($env:ORACLE_PASSWORD, $env:TOKENDB_DB_HR, $env:TOKENDB_TEST_CATALOG)
$env:ORACLE_PASSWORD = 'Tdb9a' + [guid]::NewGuid().ToString('N')
$password = 'Tdb7b' + [guid]::NewGuid().ToString('N')
$started = $false
try {
    docker run --rm -d --name $name -p '127.0.0.1::1521' -e ORACLE_PASSWORD gvenzl/oracle-free@sha256:48a3d9db7fa7c2a2fdbdf5fff7502c93e807349a2d625718fe61668cc3daa844
    if ($LASTEXITCODE) { throw 'Docker start failed' }
    $started = $true
    $ready = $false
    for ($i = 0; $i -lt 60; $i++) {
        docker exec $name healthcheck.sh
        if (-not $LASTEXITCODE) { $ready = $true; break }
        Start-Sleep -Seconds 2
    }
    if (-not $ready) { throw 'Oracle startup timeout' }
    @('WHENEVER SQLERROR EXIT SQL.SQLCODE', 'ALTER SESSION SET CONTAINER = FREEPDB1;', 'CREATE USER TOKENDATA NO AUTHENTICATION QUOTA UNLIMITED ON USERS;', 'EXIT') | docker exec -i $name sqlplus -s / as sysdba
    if ($LASTEXITCODE) { throw 'Schema setup failed' }
    docker cp "$PSScriptRoot/fixtures/oracle-discovery.sql" "${name}:/tmp/fixture.sql"
    if ($LASTEXITCODE) { throw 'Fixture copy failed' }
    docker exec $name sqlplus -s / as sysdba '@/tmp/fixture.sql'
    if ($LASTEXITCODE) { throw 'Fixture failed' }
    @('WHENEVER SQLERROR EXIT SQL.SQLCODE', 'ALTER SESSION SET CONTAINER = FREEPDB1;', "CREATE USER TOKENREAD IDENTIFIED BY $password;", 'GRANT CREATE SESSION TO TOKENREAD;', 'GRANT SELECT ON TOKENDATA."approved_employee" TO TOKENREAD;', 'GRANT SELECT ON TOKENDATA."approved_attendance" TO TOKENREAD;', 'GRANT SELECT ON TOKENDATA."approved_payload_limits" TO TOKENREAD;', 'SELECT version_full FROM product_component_version;', 'EXIT') | docker exec -i $name sqlplus -s / as sysdba
    if ($LASTEXITCODE) { throw 'Grants failed' }
    $binding = docker port $name 1521/tcp
    if ($binding -notmatch '^127\.0\.0\.1:(\d+)$') { throw 'Unexpected port' }
    $env:TOKENDB_DB_HR = "Data Source=127.0.0.1:$($Matches[1])/FREEPDB1;User Id=TOKENREAD;Password=$password;Connection Timeout=10"
    $env:TOKENDB_TEST_CATALOG = "$PSScriptRoot/fixtures/oracle-catalog.json"
    python "$PSScriptRoot/smoke_mcp.py" --live
    if ($LASTEXITCODE) { throw 'Live smoke failed' }
    if ($env:TOKENDB_TEST_SETUP_TOOL) {
        python "$PSScriptRoot/smoke_setup.py" $env:TOKENDB_TEST_SETUP_TOOL --live
        if ($LASTEXITCODE) { throw 'Live setup smoke failed' }
    }
}
finally {
    if ($started) { docker stop --timeout 10 $name }
    $env:ORACLE_PASSWORD, $env:TOKENDB_DB_HR, $env:TOKENDB_TEST_CATALOG = $previous
}

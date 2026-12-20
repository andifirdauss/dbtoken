$ErrorActionPreference = 'Stop'
$name = 'tokendb-test-' + [guid]::NewGuid().ToString('N').Substring(0, 8)
$previous = @($env:MSSQL_SA_PASSWORD, $env:SQLCMDPASSWORD, $env:TOKENDB_DB_HR)
$env:MSSQL_SA_PASSWORD = 'Tdb!9a' + [guid]::NewGuid().ToString('N')
$env:SQLCMDPASSWORD = $env:MSSQL_SA_PASSWORD
$password = 'Tdb!7b' + [guid]::NewGuid().ToString('N')
$started = $false
try {
    docker run --rm -d --name $name -p '127.0.0.1::1433' -e ACCEPT_EULA=Y -e MSSQL_PID=Developer -e MSSQL_SA_PASSWORD mcr.microsoft.com/mssql/server@sha256:aa8b3d8c1fcfbc2613c30c9f47df4cdb83cca7d1af3793809be23d9268dc8aff
    if ($LASTEXITCODE) { throw 'Docker start failed' }
    $started = $true
    for ($i = 0; $i -lt 40; $i++) {
        cmd /c "docker exec -e SQLCMDPASSWORD $name /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -b -Q `"SELECT 1;`" 2>nul"
        if (-not $LASTEXITCODE) { break }
        Start-Sleep -Seconds 2
    }
    docker exec -e SQLCMDPASSWORD $name /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -b -Q 'CREATE DATABASE TokenDbDiscovery;'
    if ($LASTEXITCODE) { throw 'Database setup failed' }
    docker cp "$PSScriptRoot/fixtures/sqlserver-discovery.sql" "${name}:/tmp/fixture.sql"
    if ($LASTEXITCODE) { throw 'Fixture copy failed' }
    docker exec -e SQLCMDPASSWORD $name /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -b -d TokenDbDiscovery -i /tmp/fixture.sql
    if ($LASTEXITCODE) { throw 'Fixture failed' }
    docker exec -e SQLCMDPASSWORD $name /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -b -d TokenDbDiscovery -Q "CREATE LOGIN tokendb_discovery WITH PASSWORD = '$password'; CREATE USER tokendb_discovery FOR LOGIN tokendb_discovery; GRANT SELECT ON dbo.approved_employee TO tokendb_discovery; GRANT SELECT ON dbo.approved_attendance TO tokendb_discovery; GRANT SELECT ON dbo.approved_payload_limits TO tokendb_discovery;"
    if ($LASTEXITCODE) { throw 'Grants failed' }
    $binding = docker port $name 1433/tcp
    if ($binding -notmatch '^127\.0\.0\.1:(\d+)$') { throw 'Unexpected port' }
    $env:TOKENDB_DB_HR = "Server=127.0.0.1,$($Matches[1]);Database=TokenDbDiscovery;User ID=tokendb_discovery;Password=$password;Encrypt=True;TrustServerCertificate=True"
    python "$PSScriptRoot/smoke_mcp.py" --live
    if ($LASTEXITCODE) { throw 'Live smoke failed' }
    if ($env:TOKENDB_TEST_SETUP_TOOL) {
        python "$PSScriptRoot/smoke_setup.py" $env:TOKENDB_TEST_SETUP_TOOL --live
        if ($LASTEXITCODE) { throw 'Live setup smoke failed' }
    }
}
finally {
    if ($started) { docker stop --timeout 10 $name }
    $env:MSSQL_SA_PASSWORD, $env:SQLCMDPASSWORD, $env:TOKENDB_DB_HR = $previous
}

$ErrorActionPreference = 'Stop'
$name = 'tokendb-maria-' + [guid]::NewGuid().ToString('N').Substring(0, 8)
$previous = @($env:MARIADB_ROOT_PASSWORD, $env:TOKENDB_DB_HR, $env:TOKENDB_TEST_CATALOG)
$env:MARIADB_ROOT_PASSWORD = 'Tdb!9a' + [guid]::NewGuid().ToString('N')
$password = 'Tdb!7b' + [guid]::NewGuid().ToString('N')
$started = $false
try {
    docker run --rm -d --name $name -p '127.0.0.1::3306' -e MARIADB_ROOT_PASSWORD -e MARIADB_DATABASE=tokendb mariadb@sha256:a106fece95d9c406df814614fb6c7922df0687a04b38810c794223e12758eca0
    if ($LASTEXITCODE) { throw 'Docker start failed' }
    $started = $true
    for ($i = 0; $i -lt 40; $i++) {
        docker exec $name healthcheck.sh --connect --innodb_initialized
        if (-not $LASTEXITCODE) { break }
        Start-Sleep -Seconds 2
    }
    docker cp "$PSScriptRoot/fixtures/mariadb-discovery.sql" "${name}:/tmp/fixture.sql"
    if ($LASTEXITCODE) { throw 'Fixture copy failed' }
    docker exec $name sh -c 'MYSQL_PWD="$MARIADB_ROOT_PASSWORD" mariadb -uroot < /tmp/fixture.sql'
    if ($LASTEXITCODE) { throw 'Fixture failed' }
    $grants = "CREATE USER 'tokendb_read'@'%' IDENTIFIED BY '$password'; GRANT SELECT ON tokendb.approved_employee TO 'tokendb_read'@'%'; GRANT SELECT ON tokendb.approved_attendance TO 'tokendb_read'@'%'; GRANT SELECT ON tokendb.approved_payload_limits TO 'tokendb_read'@'%'; SELECT VERSION();"
    $grants | docker exec -i $name sh -c 'MYSQL_PWD="$MARIADB_ROOT_PASSWORD" mariadb -uroot --skip-print-query-on-error'
    if ($LASTEXITCODE) { throw 'Grants failed' }
    $binding = docker port $name 3306/tcp
    if ($binding -notmatch '^127\.0\.0\.1:(\d+)$') { throw 'Unexpected port' }
    $env:TOKENDB_DB_HR = "Server=127.0.0.1;Port=$($Matches[1]);Database=tokendb;User ID=tokendb_read;Password=$password;SSL Mode=Disabled"
    $env:TOKENDB_TEST_CATALOG = "$PSScriptRoot/fixtures/mariadb-catalog.json"
    python "$PSScriptRoot/smoke_mcp.py" --live
    if ($LASTEXITCODE) { throw 'Live smoke failed' }
    if ($env:TOKENDB_TEST_SETUP_TOOL) {
        python "$PSScriptRoot/smoke_setup.py" $env:TOKENDB_TEST_SETUP_TOOL --live
        if ($LASTEXITCODE) { throw 'Live setup smoke failed' }
    }
}
finally {
    if ($started) { docker stop --timeout 10 $name }
    $env:MARIADB_ROOT_PASSWORD, $env:TOKENDB_DB_HR, $env:TOKENDB_TEST_CATALOG = $previous
}

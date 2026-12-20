# Menjalankan Redis sementara untuk suite .NET. Contoh: dua koneksi berbagi satu scope uji.
$ErrorActionPreference = 'Stop'
$name = 'tokendb-redis-' + [guid]::NewGuid().ToString('N').Substring(0, 8)
$previous = $env:TOKENDB_TEST_REDIS
$started = $false
try {
    docker run --rm -d --name $name -p '127.0.0.1::6379' redis@sha256:7f7d30b7fdd09467bac58198a1f166dd69789d348d4fe859cccb20e0cf287fbe
    if ($LASTEXITCODE) { throw 'Docker start failed' }
    $started = $true
    $binding = docker port $name 6379/tcp
    if ($binding -notmatch '^127\.0\.0\.1:\d+$') { throw 'Unexpected port' }
    $env:TOKENDB_TEST_REDIS = $binding
    dotnet test --solution "$PSScriptRoot/../TokenDB.slnx" --no-build
    if ($LASTEXITCODE) { throw 'Redis suite failed' }
}
finally {
    if ($started) { docker stop --timeout 10 $name }
    $env:TOKENDB_TEST_REDIS = $previous
}

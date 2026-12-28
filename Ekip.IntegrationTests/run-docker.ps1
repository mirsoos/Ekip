# Each invocation owns four new containers and unique, Docker-assigned ports.
# No existing containers, volumes, databases, Redis keys, or queues are reset.
[CmdletBinding()]
param([string] $Filter = '')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$run = [Guid]::NewGuid().ToString('N')
$db = "ekip_test_$run"
$password = "T$([Guid]::NewGuid().ToString('N'))"
$image = "ekip-integration-pg:$run"
$containers = [System.Collections.Generic.List[string]]::new()
$names = @('EKIP_TEST_TESTDB', 'EKIP_TEST_REDIS', 'EKIP_TEST_RABBITMQ', 'EKIP_TEST_STORAGE', 'EKIP_TEST_STORAGE_ACCESS_KEY', 'EKIP_TEST_STORAGE_SECRET_KEY')
$old = @{}
foreach ($name in $names) { $old[$name] = [Environment]::GetEnvironmentVariable($name, 'Process') }
$imageBuilt = $false
try {
    if (-not (Get-Command docker -ErrorAction SilentlyContinue)) { throw 'Docker CLI is required; no tests were started.' }
    & docker info --format '{{.ServerVersion}}' | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Docker daemon is not available; no tests were started.' }
    & docker build --tag $image (Join-Path $root 'Ekip.AppHost/docker/postgres')
    if ($LASTEXITCODE -ne 0) { throw 'Could not build the temporary PostgreSQL image.' }
    $imageBuilt = $true

    function Start-TestContainer([string[]] $DockerArgs) {
        $id = & docker run --detach @DockerArgs
        if ($LASTEXITCODE -ne 0 -or $id -notmatch '^[a-f0-9]{64}$') { throw 'Could not start a dedicated test container.' }
        $containers.Add($id)
        return $id
    }
    function Get-TestPort([string] $Id, [string] $ContainerPort) {
        $mapping = & docker port $Id $ContainerPort
        if ($LASTEXITCODE -ne 0 -or $mapping -notmatch '^127\.0\.0\.1:(\d+)$') { throw 'Unexpected Docker port binding.' }
        return $Matches[1]
    }
    function Wait-TestService([string] $Id, [string[]] $Command, [string] $User = '') {
        for ($i = 0; $i -lt 90; $i++) {
            $execOptions = @()
            if ($User) { $execOptions += @('--user', $User) }
            # PowerShell 5.1 turns native stderr into a terminating NativeCommandError
            # under Stop, even when stderr is redirected to $null. Readiness probes
            # intentionally fail until their service starts, so keep those probe
            # errors local and use Docker's exit code as the readiness signal.
            $previousErrorActionPreference = $ErrorActionPreference
            try {
                $ErrorActionPreference = 'Continue'
                & docker exec @execOptions $Id @Command 2>&1 | Out-Null
            }
            finally {
                $ErrorActionPreference = $previousErrorActionPreference
            }
            if ($LASTEXITCODE -eq 0) { return }
            $running = & docker inspect --format '{{.State.Running}}' $Id 2>$null
            if ($LASTEXITCODE -ne 0 -or $running -ne 'true') {
                & docker logs $Id 2>&1 | Write-Host
                throw "A new test container exited before becoming ready: $Id"
            }
            Start-Sleep -Seconds 1
        }
        throw "A new test container failed to become ready: $Id"
    }
    $pg = Start-TestContainer -DockerArgs @('-p','127.0.0.1::5432','-e',"POSTGRES_PASSWORD=$password",'-e',"POSTGRES_DB=$db",$image)
    $redis = Start-TestContainer -DockerArgs @('-p','127.0.0.1::6379','redis:7-alpine')
    $rabbit = Start-TestContainer -DockerArgs @('-p','127.0.0.1::5672','-e','RABBITMQ_DEFAULT_USER=ekiptest','-e',"RABBITMQ_DEFAULT_PASS=$password",'rabbitmq:3-alpine')
    $storage = Start-TestContainer -DockerArgs @('-p','127.0.0.1::9000','-e','RUSTFS_ACCESS_KEY=ekiptest','-e',"RUSTFS_SECRET_KEY=$password",'-e','RUSTFS_ADDRESS=:9000','rustfs/rustfs:latest','/data')
    Write-Host "Test containers: postgres=$pg redis=$redis rabbitmq=$rabbit storage=$storage"
    Wait-TestService -Id $pg -Command @('pg_isready','-U','postgres','-d',$db)
    Wait-TestService -Id $redis -Command @('redis-cli','ping')
    Wait-TestService -Id $rabbit -User 'rabbitmq' -Command @('rabbitmq-diagnostics','-q','check_running')
    $pgPort = Get-TestPort $pg '5432/tcp'
    $redisPort = Get-TestPort $redis '6379/tcp'
    $rabbitPort = Get-TestPort $rabbit '5672/tcp'
    $storagePort = Get-TestPort $storage '9000/tcp'
    $ready = $false
    for ($i = 0; $i -lt 90; $i++) {
        $socket = [System.Net.Sockets.TcpClient]::new()
        try { $socket.Connect('127.0.0.1', [int]$storagePort); $ready = $true; break }
        catch { Start-Sleep -Seconds 1 }
        finally { $socket.Dispose() }
    }
    if (-not $ready) { & docker logs $storage 2>&1 | Write-Host; throw "Object storage failed to become ready: $storage" }
    $env:EKIP_TEST_TESTDB = "Host=127.0.0.1;Port=$pgPort;Database=$db;Username=postgres;Password=$password;Include Error Detail=true"
    $env:EKIP_TEST_REDIS = "127.0.0.1:$redisPort"
    $env:EKIP_TEST_RABBITMQ = "amqp://ekiptest:${password}@127.0.0.1:$rabbitPort/"
    $env:EKIP_TEST_STORAGE = "http://127.0.0.1:$storagePort"
    $env:EKIP_TEST_STORAGE_ACCESS_KEY = 'ekiptest'
    $env:EKIP_TEST_STORAGE_SECRET_KEY = $password
    $project = Join-Path $root 'Ekip.IntegrationTests/Ekip.IntegrationTests.csproj'
    & dotnet build $project
    if ($LASTEXITCODE -ne 0) { throw "Integration test build failed with exit code $LASTEXITCODE." }
    $resultDir = Join-Path $root 'TestResults'
    New-Item -ItemType Directory -Force -Path $resultDir | Out-Null
    $report = Join-Path $resultDir "integration-$run.xml"
    $testLog = Join-Path $resultDir "integration-output-$run.log"
    Write-Host "Test report: $report"
    Write-Host "Test output: $testLog"
    $testArgs = @((Join-Path $root 'Ekip.IntegrationTests/bin/Debug/net10.0/Ekip.IntegrationTests.dll'), '-result-xml', $report)
    if ($Filter) { $testArgs += @('-filterVSTest', $Filter) }
    & dotnet @testArgs 2>&1 | Tee-Object -FilePath $testLog
    $testExitCode = $LASTEXITCODE
    $stateReport = Join-Path $resultDir "integration-state-$run.txt"
    Write-Host "Pre-cleanup state report: $stateReport"
    $state = @()
    $faultCount = @(Select-String -Path $testLog -SimpleMatch 'R-FAULT').Count
    $state += "R-FAULT log entries=$faultCount"
    $state += '=== RabbitMQ queues: name, ready, unacknowledged ==='
    $state += & docker exec --user rabbitmq $rabbit rabbitmqctl -q list_queues name messages_ready messages_unacknowledged 2>&1
    if ($LASTEXITCODE -ne 0) { throw 'Could not inspect the test RabbitMQ queues before cleanup.' }
    $state += '=== PostgreSQL inbox/outbox counts ==='
    $state += & docker exec $pg psql -U postgres -d $db -X -A -t -c "SELECT 'outbox_messages=' || count(*) FROM outbox_message UNION ALL SELECT 'outbox_states=' || count(*) FROM outbox_state UNION ALL SELECT 'inbox_undelivered=' || count(*) FROM inbox_state WHERE delivered IS NULL UNION ALL SELECT 'inbox_delivered=' || count(*) FROM inbox_state WHERE delivered IS NOT NULL;" 2>&1
    if ($LASTEXITCODE -ne 0) { throw 'Could not inspect the test inbox/outbox before cleanup.' }
    $state | Set-Content -Path $stateReport -Encoding utf8
    if ($testExitCode -ne 0) { throw "Integration tests failed with exit code $testExitCode." }
    if ($faultCount -or ($state -match '^(outbox_messages|outbox_states|inbox_undelivered)=[1-9]') -or
        ($state -match '^\S+\s+(?:[1-9]\d*\s+\d+|\d+\s+[1-9]\d*)\s*$') -or
        (Select-String -Path $testLog -SimpleMatch 'EventLogInternal' -Quiet)) {
        throw "Message processing did not finish cleanly. See $stateReport and $testLog."
    }
}
finally {
    foreach ($name in $names) { [Environment]::SetEnvironmentVariable($name, $old[$name], 'Process') }
    foreach ($id in $containers) { & docker rm --force --volumes $id | Out-Null }
    if ($imageBuilt) { & docker image rm $image | Out-Null }
}



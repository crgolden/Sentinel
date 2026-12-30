$script:failureExitCode = 1
$script:noCommandMessage = 'Use-IntegrationPostgres.ps1 was given no command to run'
$script:noBinariesFormat = 'SentinelDatabaseConnection is not set and no PostgreSQL is installed under {0}, and the integration tier needs one of them'
$script:stepFailedFormat = '{0} failed (exit {1}), and the integration tier needs its PostgreSQL'
$script:installFolder = 'PostgreSQL'
$script:initdb = 'initdb.exe'
$script:pgCtl = 'pg_ctl.exe'
$script:createdb = 'createdb.exe'
$script:owner = 'sentinel_owner'
$script:database = 'sentinel_test'
$script:hiddenWindowStyle = 'Hidden'
$script:connectionFormat = 'Host={0};Port={1};Username={2};Database={3}'
$script:clusterPrefix = 'sentinel-postgres-'
$script:initdbPattern = '*\bin\initdb.exe'
$script:guidFormat = 'N'
$script:logName = 'server.log'
$script:dataOption = '-D'
$script:logOption = '-l'
$script:hostOption = '-h'
$script:portOption = '-p'
$script:userOption = '-U'
$script:serverOption = '-o'
$script:serverFormat = '-p {0} -h {1} -F'
$script:initdbOptions = @('-A', 'trust', '-E', 'UTF8', '--no-sync')
$script:startOptions = @('-w', 'start')
$script:stopOptions = @('-m', 'immediate', '-w', 'stop')
$script:commandNameIndex = 0
$script:commandArgumentsSkip = 1

[string[]]$Command = @($args)
if (-not $Command.Count) {
    Write-Host $script:noCommandMessage
    exit $script:failureExitCode
}

function Invoke-PostgresTool([string]$Name, [string[]]$ToolArguments) {
    $start = [Diagnostics.ProcessStartInfo]::new((Join-Path $binaries $Name))
    foreach ($argument in $ToolArguments) { $start.ArgumentList.Add($argument) }
    $start.UseShellExecute = $true
    $start.WindowStyle = $script:hiddenWindowStyle
    $process = [Diagnostics.Process]::Start($start)
    $process.WaitForExit()
    if ($process.ExitCode) { throw ($script:stepFailedFormat -f $Name, $process.ExitCode) }
}

$cluster = $null
$started = $false
try {
    if ([string]::IsNullOrWhiteSpace($env:SentinelDatabaseConnection)) {
        $installed = Join-Path $env:ProgramFiles $script:installFolder
        $newest = Get-ChildItem -Path (Join-Path $installed $script:initdbPattern) -ErrorAction Ignore |
            Sort-Object { [double]$_.Directory.Parent.Name } | Select-Object -Last 1
        if (-not $newest) {
            Write-Host ($script:noBinariesFormat -f $installed)
            exit $script:failureExitCode
        }
        $binaries = $newest.DirectoryName
        $listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
        $listener.Start()
        $port = $listener.LocalEndpoint.Port
        $listener.Stop()
        $address = [Net.IPAddress]::Loopback.ToString()
        $cluster = Join-Path ([IO.Path]::GetTempPath()) ($script:clusterPrefix + [guid]::NewGuid().ToString($script:guidFormat))
        Invoke-PostgresTool $script:initdb (@($script:dataOption, $cluster, $script:userOption, $script:owner) + $script:initdbOptions)
        Invoke-PostgresTool $script:pgCtl (@($script:dataOption, $cluster, $script:logOption, (Join-Path $cluster $script:logName), $script:serverOption, ($script:serverFormat -f $port, $address)) + $script:startOptions)
        $started = $true
        Invoke-PostgresTool $script:createdb @($script:hostOption, $address, $script:portOption, $port, $script:userOption, $script:owner, $script:database)
        $env:SentinelDatabaseConnection = $script:connectionFormat -f $address, $port, $script:owner, $script:database
    }
    $global:LASTEXITCODE = $null
    & $Command[$script:commandNameIndex] @($Command | Select-Object -Skip $script:commandArgumentsSkip)
    $commandExit = $global:LASTEXITCODE
}
finally {
    if ($started) { Invoke-PostgresTool $script:pgCtl (@($script:dataOption, $cluster) + $script:stopOptions) }
    if ($cluster -and (Test-Path -LiteralPath $cluster)) { Remove-Item -LiteralPath $cluster -Recurse -Force }
}
if ($null -eq $commandExit) { exit $script:failureExitCode }
exit $commandExit

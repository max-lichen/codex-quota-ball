$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'build.ps1')

$exe = Join-Path $PSScriptRoot 'CodexQuota.exe'
$checks = Join-Path $PSScriptRoot 'checks'
$result = Join-Path $checks 'result.txt'
[void][IO.Directory]::CreateDirectory($checks)

$started = [DateTime]::UtcNow
$process = Start-Process -FilePath $exe -ArgumentList '--test' -WorkingDirectory $checks -WindowStyle Hidden -Wait -PassThru
if ([IO.File]::GetLastWriteTimeUtc($result) -lt $started) {
    throw "No new test result in $result (exit code $($process.ExitCode))."
}
Get-Content -LiteralPath $result -Encoding UTF8
if ($process.ExitCode -ne 0) {
    throw "Offline tests failed (exit code $($process.ExitCode))."
}

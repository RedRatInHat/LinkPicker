$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$target = [System.IO.Path]::GetFullPath((Join-Path $root '.artifacts\tests'))
[System.IO.Directory]::CreateDirectory($target) | Out-Null
$checks = Join-Path $target 'Checks.exe'
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'test-group.sqlite') -Destination (Join-Path $target 'test-group.sqlite') -Force
& (Join-Path $root 'Build.ps1') -TestOutput $checks
& $checks
if ($LASTEXITCODE -ne 0) { throw "LinkPicker tests failed ($LASTEXITCODE)" }
& "$PSScriptRoot\Registration.ps1"
& "$PSScriptRoot\Removal.ps1"

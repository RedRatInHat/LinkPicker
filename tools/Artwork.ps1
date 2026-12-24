$ErrorActionPreference='Stop'
$root = Split-Path -Parent $PSScriptRoot
$artwork = Join-Path $root '.artifacts\Artwork.exe'
[IO.Directory]::CreateDirectory((Split-Path -Parent $artwork)) | Out-Null
& "$root\Build.ps1" -TestOutput $artwork -Artwork
& $artwork "$root\dist\store" "$root\packaging\store\gallery.json"
if ($LASTEXITCODE -ne 0) { throw 'Artwork rendering failed.' }
Copy-Item -LiteralPath "$root\assets\icon-300.png" -Destination "$root\dist\store\StoreTile.png" -Force
foreach ($culture in @('en-US','ru-RU')) {
    Copy-Item -LiteralPath "$root\dist\store\$culture\01-picker.png" -Destination "$root\docs\$culture.png" -Force
}

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$out = Join-Path $root '.artifacts\icons'
[IO.Directory]::CreateDirectory($out) | Out-Null
& "$fw\csc.exe" /nologo /target:exe /platform:x64 /codepage:65001 /reference:System.Xaml.dll "/reference:$fw\WPF\WindowsBase.dll" "/reference:$fw\WPF\PresentationCore.dll" "/out:$out\Icons.exe" "$PSScriptRoot\Icons.cs"
if ($LASTEXITCODE -ne 0) { throw 'Icon compiler failed' }
& "$out\Icons.exe" $out "$root\assets\LinkPicker.png"
if ($LASTEXITCODE -ne 0) { throw 'Icon generation failed' }
foreach ($f in @('LinkPicker.ico','icon-44.png','icon-50.png','icon-150.png','icon-300.png','icon-512.png')) {
    Copy-Item -LiteralPath "$out\$f" -Destination "$root\assets" -Force
}

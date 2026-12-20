[CmdletBinding(DefaultParameterSetName='Preview')]
param(
    [Parameter(Mandatory=$true,ParameterSetName='Store')][ValidateNotNullOrEmpty()][string]$IdentityName,
    [Parameter(Mandatory=$true,ParameterSetName='Store')][ValidateNotNullOrEmpty()][string]$Publisher,
    [Parameter(Mandatory=$true,ParameterSetName='Store')][ValidateNotNullOrEmpty()][string]$PublisherDisplayName,
    [Parameter(ParameterSetName='Store')][ValidateNotNullOrEmpty()][string]$DisplayName = 'LinkPicker'
)
$ErrorActionPreference='Stop'
$root = Split-Path -Parent $PSScriptRoot
$kits = [Environment]::GetFolderPath('ProgramFilesX86')
$makeappx = Get-ChildItem -Path "$kits\Windows Kits\10\bin\*\x64\makeappx.exe" |
    Sort-Object { [Version]$_.Directory.Parent.Name } -Descending | Select-Object -First 1
if (-not $makeappx) { throw 'Install the Windows 10 or 11 SDK with MakeAppx.' }
$variant = $PSCmdlet.ParameterSetName
$stage = Join-Path $root ('.artifacts\msix-' + [guid]::NewGuid().ToString('N'))
$layout = Join-Path $stage 'layout'
$dist = Join-Path $root 'dist\msix'
[IO.Directory]::CreateDirectory("$layout\Assets") | Out-Null
[IO.Directory]::CreateDirectory($dist) | Out-Null
try {
    & "$root\Build.ps1" | Out-Null
    $app = Join-Path $root 'dist\portable\LinkPicker.exe'
    $version = [System.Reflection.AssemblyName]::GetAssemblyName($app).Version
    if ($version.Revision -ne 0) { throw 'The fourth component is reserved by the Store.' }
    [xml]$manifest = Get-Content -LiteralPath "$PSScriptRoot\AppxManifest.xml" -Raw -Encoding utf8
    $manifest.Package.Identity.Version = $version.ToString()
    if ($variant -eq 'Store') {
        if ($IdentityName -like '*.Preview' -or $Publisher -like '*Preview*') { throw 'Use Partner Center identity values.' }
        $manifest.Package.Identity.Name = $IdentityName
        $manifest.Package.Identity.Publisher = $Publisher
        $manifest.Package.Properties.PublisherDisplayName = $PublisherDisplayName
        $manifest.Package.Properties.DisplayName = $DisplayName
        $manifest.Package.Applications.Application.VisualElements.DisplayName = $DisplayName
    }
    $manifest.Save("$layout\AppxManifest.xml")
    foreach ($f in @('LinkPicker.exe','LICENSE','NOTICE','PRIVACY.md')) {
        Copy-Item -LiteralPath "$root\dist\portable\$f" -Destination $layout
    }
    Copy-Item -LiteralPath "$root\assets\icon-44.png" -Destination "$layout\Assets\Square44x44Logo.png"
    Copy-Item -LiteralPath "$root\assets\icon-150.png" -Destination "$layout\Assets\Square150x150Logo.png"
    Copy-Item -LiteralPath "$root\assets\icon-50.png" -Destination "$layout\Assets\StoreLogo.png"
    $package = "$dist\LinkPicker-$version-x64-$variant.msix"
    & $makeappx.FullName pack /d $layout /p "$stage\LinkPicker.msix" /o
    if ($LASTEXITCODE -ne 0) { throw 'MakeAppx rejected the package.' }
    & $makeappx.FullName unpack /p "$stage\LinkPicker.msix" /d "$stage\verified" /o | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Cannot unpack the package.' }
    foreach ($f in Get-ChildItem -LiteralPath $layout -Recurse -File) {
        $other = Join-Path "$stage\verified" $f.FullName.Substring($layout.Length + 1)
        if ((Get-FileHash -LiteralPath $f.FullName).Hash -ne (Get-FileHash -LiteralPath $other).Hash) { throw "Mismatch in $other" }
    }
    Copy-Item -LiteralPath "$stage\LinkPicker.msix" -Destination $package -Force
    Get-FileHash -LiteralPath $package
} finally {
    $expectedRoot = (Resolve-Path -LiteralPath "$root\.artifacts").Path
    $actual = (Resolve-Path -LiteralPath $stage).Path
    if ((Split-Path -Parent $actual) -eq $expectedRoot -and (Split-Path -Leaf $actual) -match '^msix-[a-f0-9]{32}$') {
        Remove-Item -LiteralPath $actual -Recurse -Force
    }
}

param([string] $TestOutput, [switch] $Artwork)
$ErrorActionPreference = 'Stop'
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $fw 'csc.exe'
$src = Join-Path $PSScriptRoot 'src'
$assets = Join-Path $PSScriptRoot 'assets'
$outDir = Join-Path $PSScriptRoot 'dist\portable'
$options = @(
    '/nologo', '/optimize+', '/platform:x64', '/codepage:65001', '/warnaserror+',
    '/reference:System.Drawing.dll', '/reference:System.Xaml.dll', '/reference:System.Runtime.Serialization.dll',
    '/reference:System.Web.Extensions.dll', '/reference:System.Runtime.WindowsRuntime.dll', '/reference:System.Runtime.dll',
    '/reference:System.Runtime.InteropServices.WindowsRuntime.dll',
    "/reference:$env:WINDIR\System32\WinMetadata\Windows.ApplicationModel.winmd",
    "/reference:$env:WINDIR\System32\WinMetadata\Windows.Storage.winmd",
    "/reference:$env:WINDIR\System32\WinMetadata\Windows.Foundation.winmd",
    "/reference:$fw\WPF\WindowsBase.dll", "/reference:$fw\WPF\PresentationCore.dll",
    "/reference:$fw\WPF\PresentationFramework.dll", "/reference:$fw\WPF\UIAutomationTypes.dll",
    "/win32manifest:$src\LinkPicker.manifest", "/win32icon:$assets\LinkPicker.ico",
    "/resource:$assets\rrh.png,RRH.png", "/resource:$assets\rrh-light.png,RRH.Light.png",
    "/resource:$PSScriptRoot\packaging\Remove-LinkPicker.ps1,Remove-LinkPicker.ps1"
)
foreach ($file in 'LICENSE','NOTICE','PRIVACY.md') {
    $options += "/resource:$PSScriptRoot\$file,Docs.$file"
}
foreach ($resource in Get-ChildItem -LiteralPath "$assets\flags" -Filter '*.png' -File) {
    $options += "/resource:$($resource.FullName),Flags.$($resource.Name)"
}
foreach ($resource in Get-ChildItem -LiteralPath "$PSScriptRoot\locales" -Filter '*.json' -File) {
    $options += "/resource:$($resource.FullName),Locale.$($resource.Name)"
}
$sources = @(Get-ChildItem -LiteralPath $src -Filter '*.cs' -File | Sort-Object Name | ForEach-Object FullName)
if ($TestOutput) {
    $sources += "$PSScriptRoot\tests\Checks.cs"
    $sources += "$PSScriptRoot\tests\Features.cs"
    $sources += "$PSScriptRoot\tests\Workflow.cs"
    $sources += "$PSScriptRoot\tests\Languages.cs"
    $sources += "$PSScriptRoot\tests\Agents.cs"
    if ($Artwork) { $sources += "$PSScriptRoot\tools\Artwork.cs" }
    $entry = if ($Artwork) { 'Artwork' } else { 'Checks' }
    $options += @('/target:exe', "/main:$entry", "/out:$TestOutput")
} else {
    [System.IO.Directory]::CreateDirectory($outDir) | Out-Null
    $options += @('/target:winexe', "/out:$outDir\LinkPicker.exe")
}
& $compiler @options @sources
if ($LASTEXITCODE -ne 0) { throw "Build failed ($LASTEXITCODE)" }
if (-not $TestOutput) {
    foreach ($file in @('LICENSE','NOTICE','Register.ps1','Unregister.ps1','PRIVACY.md','START-HERE.txt')) {
        Copy-Item -LiteralPath "$PSScriptRoot\$file" -Destination $outDir -Force
    }
    Write-Output "$outDir\LinkPicker.exe"
}

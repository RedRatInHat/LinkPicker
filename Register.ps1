# Register the unpackaged executable for this Windows user. An MSIX installation
# uses its manifest instead. Windows alone controls the default for each type.
[CmdletBinding()]
param([switch] $NoSettings)
$ErrorActionPreference = 'Stop'
$source = Join-Path $PSScriptRoot 'LinkPicker.exe'
if (-not (Test-Path -LiteralPath $source -PathType Leaf)) { $source = Join-Path $PSScriptRoot 'dist\portable\LinkPicker.exe' }
if (-not (Test-Path -LiteralPath $source -PathType Leaf)) { throw 'Build LinkPicker first or extract the entire release archive.' }
$install = Join-Path $env:LOCALAPPDATA 'Programs\LinkPicker'
$app = Join-Path $install 'LinkPicker.exe'
$cap = 'Software\LinkPicker\Capabilities'
$prog = 'LinkPicker.WebLink'
$class = "Software\Classes\$prog"
$htmlProg = 'LinkPicker.HTML'
$htmlClass = "Software\Classes\$htmlProg"
$registered = 'Software\RegisteredApplications'
$user = [Microsoft.Win32.Registry]::CurrentUser
$regName = 'LinkPicker'
$entry = $user.OpenSubKey($registered)
$command = '"' + $app + '" "%1"'
$previous = [Microsoft.Win32.Registry]::GetValue("HKEY_CURRENT_USER\$class\shell\open\command", '', $null)
$uninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\RedRatInHat.LinkPicker'
$uninstallCommand = '"' + $app + '" --uninstall'
$defaultTypes = 'http,https,.html,.htm'
$offered = $false
$existingUninstall = $user.OpenSubKey($uninstallKey)
if ($existingUninstall) {
    try {
        if ($existingUninstall.GetValue('UninstallString') -ne $uninstallCommand) { throw 'Another installation owns the uninstall entry.' }
        $offered = $existingUninstall.GetValue('LinkPickerDefaultsOffered') -eq $defaultTypes
    } finally { $existingUninstall.Dispose() }
}
if ($previous -and $previous -ne $command) { throw 'Another handler owns LinkPicker.WebLink.' }
$htmlEntry = $user.OpenSubKey($htmlClass)
$newAssociations = -not $offered -or -not $previous -or -not $htmlEntry -or -not (Test-Path -LiteralPath $app -PathType Leaf)
foreach ($type in '.html','.htm') {
    if ([Microsoft.Win32.Registry]::GetValue("HKEY_CURRENT_USER\$cap\FileAssociations",$type,'') -ne $htmlProg) {
        $newAssociations = $true
    }
}
if ($htmlEntry) {
    try {
        if ([Microsoft.Win32.Registry]::GetValue("HKEY_CURRENT_USER\$htmlClass\shell\open\command",'','') -ne $command) {
            throw 'Another handler owns LinkPicker.HTML.'
        }
    } finally { $htmlEntry.Dispose() }
}
if ($entry -and $entry.GetValue($regName) -and $entry.GetValue($regName) -ne $cap) { throw 'This registration belongs to another application.' }
if (Test-Path -LiteralPath $install) {
    if ((Get-Item -LiteralPath $install -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Unexpected installation directory.' }
    if ((Test-Path -LiteralPath $app) -and -not $previous) { throw 'The target executable is not a registered LinkPicker installation.' }
}
function Set-LinkPickerValue([string] $subkey, [string] $key, [string] $data) {
    $item = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey($subkey)
    try { $item.SetValue($key, $data, [Microsoft.Win32.RegistryValueKind]::String) } finally { $item.Dispose() }
}
[IO.Directory]::CreateDirectory($install) | Out-Null
if ($source -ne $app) {
    $staging = Join-Path $install ("update-" + [Guid]::NewGuid().ToString('N') + '.tmp')
    try {
        [IO.File]::Copy($source, $staging)
        if ((Get-FileHash -LiteralPath $source).Hash -ne (Get-FileHash -LiteralPath $staging).Hash) { throw 'File copy failed.' }
        if (Test-Path -LiteralPath $app) {
            if ((Get-Item -LiteralPath $app -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Unexpected executable link.' }
            [IO.File]::Replace($staging, $app, (Join-Path $install 'LinkPicker.previous'))
        } else { [IO.File]::Move($staging, $app) }
    } finally { if (Test-Path -LiteralPath $staging) { Remove-Item -LiteralPath $staging } }
}
$folder = Split-Path -Parent $source
foreach ($name in @('LICENSE','NOTICE','PRIVACY.md')) {
    $path = Join-Path $folder $name
    if ($folder -ne $install -and (Test-Path -LiteralPath $path -PathType Leaf)) {
        Copy-Item -LiteralPath $path -Destination $install -Force
    }
}
$description = if ([Globalization.CultureInfo]::CurrentUICulture.TwoLetterISOLanguageName -eq 'ru') {
    'Выберите браузер и профиль для каждой ссылки'
} else { 'Choose a browser and profile for each link' }
Set-LinkPickerValue $class '' $regName
Set-LinkPickerValue $class 'URL Protocol' ''
Set-LinkPickerValue $class 'FriendlyTypeName' 'Web link'
Set-LinkPickerValue "$class\DefaultIcon" '' ('"' + $app + '",0')
Set-LinkPickerValue "$class\Application" 'ApplicationName' $regName
Set-LinkPickerValue "$class\Application" 'ApplicationIcon' ('"' + $app + '",0')
Set-LinkPickerValue "$class\Application" 'ApplicationDescription' $description
Set-LinkPickerValue "$class\shell\open\command" '' $command
Set-LinkPickerValue $cap 'ApplicationName' $regName
Set-LinkPickerValue $cap 'ApplicationIcon' ('"' + $app + '",0')
Set-LinkPickerValue $cap 'ApplicationDescription' $description
Set-LinkPickerValue "$cap\URLAssociations" 'http' $prog
Set-LinkPickerValue "$cap\URLAssociations" 'https' $prog
Set-LinkPickerValue $htmlClass '' 'HTML'
Set-LinkPickerValue "$htmlClass\shell\open\command" '' $command
Set-LinkPickerValue "$htmlClass\DefaultIcon" '' ('"' + $app + '",0')
Set-LinkPickerValue "$htmlClass\Application" 'ApplicationName' $regName
Set-LinkPickerValue "$htmlClass\Application" 'ApplicationIcon' ('"' + $app + '",0')
foreach ($ext in '.html','.htm') {
    Set-LinkPickerValue "$cap\FileAssociations" $ext $htmlProg
    Set-LinkPickerValue "Software\Classes\$ext\OpenWithProgids" $htmlProg ''
}
Set-LinkPickerValue $registered $regName $cap
Set-LinkPickerValue $uninstallKey 'UninstallString' $uninstallCommand
Set-LinkPickerValue $uninstallKey 'DisplayName' 'LinkPicker'
Set-LinkPickerValue $uninstallKey 'Publisher' 'Red Rat in Hat'
Set-LinkPickerValue $uninstallKey 'DisplayIcon' ('"' + $app + '",0')
Set-LinkPickerValue $uninstallKey 'DisplayVersion' ([Diagnostics.FileVersionInfo]::GetVersionInfo($app).FileVersion)
if ($entry -and $entry.GetValue('Выбор браузера') -eq $cap) {
    $key = $user.OpenSubKey($registered, $true)
    try { $key.DeleteValue('Выбор браузера', $false) } finally { $key.Dispose() }
}
# Make rules reachable even when every link already has an automatic destination.
try {
    $link = Join-Path ([Environment]::GetFolderPath('Programs')) 'LinkPicker.lnk'
    if (-not (Test-Path -LiteralPath $link)) {
        $shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($link)
        $shortcut.TargetPath = $app
        $shortcut.WorkingDirectory = $install
        $shortcut.Description = $description
        $shortcut.Save()
    }
} catch { Write-Warning 'Start menu shortcut unavailable. Open LinkPicker.exe to edit preferences.' }
if (-not ('LinkPickerRegistration' -as [type])) {
    Add-Type -TypeDefinition 'using System;using System.Runtime.InteropServices;public static class LinkPickerRegistration{[DllImport("shell32.dll")]public static extern void SHChangeNotify(int evt,uint flags,IntPtr item1,IntPtr item2);}'
}
[LinkPickerRegistration]::SHChangeNotify(0x08000000,0,[IntPtr]::Zero,[IntPtr]::Zero)
Write-Output "Registered $app for HTTP, HTTPS, .html and .htm."
# Offer the system's single Set default action on install or the first
# upgrade from a web-only build. A repair must not repeat a declined prompt.
if ($newAssociations -and -not $NoSettings -and [Environment]::UserInteractive) {
    try {
        $setup = Start-Process -FilePath $app -ArgumentList '--configure-defaults' -WindowStyle Hidden -PassThru
        try {
            if (-not $setup.WaitForExit(10000) -or $setup.ExitCode -ne 0) { throw 'Windows Settings unavailable.' }
        } finally { $setup.Dispose() }
        Set-LinkPickerValue $uninstallKey 'LinkPickerDefaultsOffered' $defaultTypes
    } catch {
        Write-Warning 'Open LinkPicker > General > Open Windows Settings to choose your defaults.'
    }
}

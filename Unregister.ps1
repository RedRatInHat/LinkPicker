# Only for the unpackaged release. Preserve the user's list of portable browsers.
$ErrorActionPreference = 'Stop'
$install = Join-Path $env:LOCALAPPDATA 'Programs\LinkPicker'
$app = Join-Path $install 'LinkPicker.exe'
$prog = 'LinkPicker.WebLink'
$cap = 'Software\LinkPicker\Capabilities'
$user = [Microsoft.Win32.Registry]::CurrentUser
$cmd = [Microsoft.Win32.Registry]::GetValue("HKEY_CURRENT_USER\Software\Classes\$prog\shell\open\command",'','')
if ($cmd -ne ('"' + $app + '" "%1"')) { throw 'Expected LinkPicker registration not found.' }
if ((Get-Item -LiteralPath $install -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Unexpected installation directory.' }
if (-not ('LinkPickerRegistration' -as [type])) {
    Add-Type -TypeDefinition 'using System;using System.Runtime.InteropServices;public static class LinkPickerRegistration{[DllImport("shell32.dll")]public static extern void SHChangeNotify(int evt,uint flags,IntPtr item1,IntPtr item2);}'
}
$sha=[Security.Cryptography.SHA256]::Create()
try { $bindingId=[BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($app.ToUpperInvariant())),0,16).Replace('-','').ToLowerInvariant() }
finally { $sha.Dispose() }
if ((Test-Path -LiteralPath $app -PathType Leaf) -and
    (Test-Path -LiteralPath "$env:LOCALAPPDATA\LinkPicker\agents-$bindingId.json" -PathType Leaf)) {
    if ((Get-Item -LiteralPath $app).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Unexpected executable link.' }
    $cleanup = Start-Process -FilePath $app -ArgumentList '--cleanup-uninstall' -WindowStyle Hidden -Wait -PassThru
    if ($cleanup.ExitCode -ne 0) { throw 'Could not disconnect agents. Check the LinkPicker agent settings before removing the app.' }
}
$uninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\RedRatInHat.LinkPicker'
$entry = $user.OpenSubKey($uninstallKey)
if ($entry) {
    try { $owned = $entry.GetValue('UninstallString') -eq ('"' + $app + '" --uninstall') }
    finally { $entry.Dispose() }
    if ($owned) { $user.DeleteSubKey($uninstallKey,$false) }
}
$registered = $user.OpenSubKey('Software\RegisteredApplications', $true)
try {
    foreach ($name in @('LinkPicker', 'Выбор браузера')) {
        if ($registered.GetValue($name) -eq $cap) { $registered.DeleteValue($name, $false) }
    }
} finally { $registered.Dispose() }
$htmlProg = 'LinkPicker.HTML'
$htmlClass = "Software\Classes\$htmlProg"
if ([Microsoft.Win32.Registry]::GetValue("HKEY_CURRENT_USER\$htmlClass\shell\open\command",'','') -eq $cmd) {
    foreach ($ext in '.html','.htm') {
        $key = $user.OpenSubKey("Software\Classes\$ext\OpenWithProgids", $true)
        if ($key) { try { $key.DeleteValue($htmlProg, $false) } finally { $key.Dispose() } }
    }
    $user.DeleteSubKeyTree($htmlClass, $false)
}
$user.DeleteSubKeyTree("Software\Classes\$prog", $false)
$user.DeleteSubKeyTree($cap, $false)
[LinkPickerRegistration]::SHChangeNotify(0x08000000,0,[IntPtr]::Zero,[IntPtr]::Zero)
$link = Join-Path ([Environment]::GetFolderPath('Programs')) 'LinkPicker.lnk'
if (Test-Path -LiteralPath $link -PathType Leaf) {
    $shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($link)
    if ($shortcut.TargetPath -eq $app -and -not $shortcut.Arguments) { Remove-Item -LiteralPath $link }
}
foreach ($file in @('LinkPicker.exe', 'LinkPicker.previous', 'NOTICE', 'LICENSE', 'PRIVACY.md')) {
    $path = Join-Path $install $file
    if (Test-Path -LiteralPath $path -PathType Leaf) { Remove-Item -LiteralPath $path }
}
if (-not (Get-ChildItem -LiteralPath $install -Force)) { [IO.Directory]::Delete($install, $false) }
Write-Output 'Unregistered LinkPicker.'

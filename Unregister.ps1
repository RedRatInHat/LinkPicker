# Only for the unpackaged release. Preserve the user's list of portable browsers.
$ErrorActionPreference = 'Stop'
$install = Join-Path $env:LOCALAPPDATA 'Programs\LinkPicker'
$app = Join-Path $install 'LinkPicker.exe'
$prog = 'LinkPicker.WebLink'
$cap = 'Software\LinkPicker\Capabilities'
$user = [Microsoft.Win32.Registry]::CurrentUser
foreach ($scheme in @('http','https')) {
    $choice = "HKEY_CURRENT_USER\Software\Microsoft\Windows\Shell\Associations\UrlAssociations\$scheme\UserChoice"
    if ([Microsoft.Win32.Registry]::GetValue($choice, 'ProgId', '') -eq $prog) { throw "Choose a different default for $scheme in Windows Settings first." }
}
$cmd = [Microsoft.Win32.Registry]::GetValue("HKEY_CURRENT_USER\Software\Classes\$prog\shell\open\command",'','')
if ($cmd -ne ('"' + $app + '" "%1"')) { throw 'Expected LinkPicker registration not found.' }
if ((Get-Item -LiteralPath $install -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Unexpected installation directory.' }
$registered = $user.OpenSubKey('Software\RegisteredApplications', $true)
try {
    foreach ($name in @('LinkPicker', 'Выбор браузера')) {
        if ($registered.GetValue($name) -eq $cap) { $registered.DeleteValue($name, $false) }
    }
} finally { $registered.Dispose() }
$user.DeleteSubKeyTree("Software\Classes\$prog", $false)
$user.DeleteSubKeyTree($cap, $false)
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

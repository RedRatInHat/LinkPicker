# Embedded in LinkPicker. Only used after an explicit uninstall confirmation.
& {
    $ErrorActionPreference = 'Stop'
    function Assert-LinkPickerPath([string]$Path) {
        $check = [IO.Path]::GetFullPath($Path)
        while ($check) {
            if ((Test-Path -LiteralPath $check) -and
                ((Get-Item -Force -LiteralPath $check).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
                throw 'Unexpected link in an application path.'
            }
            $check = [IO.Path]::GetDirectoryName($check)
        }
    }
    function Remove-LinkPickerEmptyDirectory([string]$Path) {
        if ([IO.Directory]::Exists($Path) -and [IO.Directory]::GetFileSystemEntries($Path).Length -eq 0) {
            [IO.Directory]::Delete($Path,$false)
        }
    }
    function Test-LinkPickerFile([string]$Path,[string]$Hash) {
        if ($Hash -notmatch '^[A-F0-9]{64}$' -or -not [IO.File]::Exists($Path)) { return $false }
        Assert-LinkPickerPath $Path
        $stream = [IO.File]::OpenRead($Path)
        $sha = [Security.Cryptography.SHA256]::Create()
        try { return [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','') -eq $Hash }
        finally { $stream.Dispose(); $sha.Dispose() }
    }
    try {
        $parent = Get-Process -Id ([int]$env:LP_REMOVE_PID)
        $app = [IO.Path]::GetFullPath($parent.MainModule.FileName)
        $root = [IO.Path]::GetDirectoryName($app)
        $local = [Environment]::GetFolderPath('LocalApplicationData')
        $data = Join-Path $local 'LinkPicker'
        $portable = [IO.Path]::GetFileName($app) -eq 'LinkPicker.Portable.exe'
        if (-not $portable -and $app -ne (Join-Path $local 'Programs\LinkPicker\LinkPicker.exe')) { throw 'Unexpected install location.' }
        if ($app -notmatch '^[A-Za-z]:\\' -or $root -eq [IO.Path]::GetPathRoot($app)) { throw 'Unexpected directory.' }
        $version = [Diagnostics.FileVersionInfo]::GetVersionInfo($app)
        if ($version.ProductName -ne 'LinkPicker' -or $version.CompanyName -ne 'Red Rat in Hat' -or
            -not (Test-LinkPickerFile $app $env:LP_REMOVE_HASH)) { throw 'Unrecognized application.' }
        Assert-LinkPickerPath $data
        $name = if ($portable) { 'LinkPicker Portable' } else { 'LinkPicker' }
        $prog = if ($portable) { 'LinkPicker.Portable.WebLink' } else { 'LinkPicker.WebLink' }
        $scope = if ($portable) { 'Software\LinkPicker.Portable' } else { 'Software\LinkPicker' }
        $cap = "$scope\Capabilities"
        $class = "Software\Classes\$prog"
        $command = '"' + $app + '" "%1"'
        $owned = [Microsoft.Win32.Registry]::GetValue("HKEY_CURRENT_USER\$class\shell\open\command",'','')
        if ($owned -and $owned -ne $command) { throw 'Unexpected handler command.' }
        if ($owned -eq $command -and -not ('LinkPickerRegistration' -as [type])) {
            Add-Type -TypeDefinition 'using System;using System.Runtime.InteropServices;public static class LinkPickerRegistration{[DllImport("shell32.dll")]public static extern void SHChangeNotify(int evt,uint flags,IntPtr item1,IntPtr item2);}'
        }
        $settings = if ($portable) { 'portable.json','portable-browsers.txt' } else { 'settings.json' }
        foreach ($file in $settings) { Assert-LinkPickerPath (Join-Path $data $file) }
        [Console]::WriteLine('READY')
        if (-not $parent.WaitForExit(20000)) { return }
        if (-not (Test-LinkPickerFile $app $env:LP_REMOVE_HASH)) { return }
        if ([Microsoft.Win32.Registry]::GetValue("HKEY_CURRENT_USER\$class\shell\open\command",'','') -ne $owned) { return }
        if (Get-Process -Name ([IO.Path]::GetFileNameWithoutExtension($app)) -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $app }) { return }
        $user = [Microsoft.Win32.Registry]::CurrentUser
        if ($owned -eq $command) {
            $key = $user.OpenSubKey('Software\RegisteredApplications',$true)
            if ($key) {
                try {
                    if ($key.GetValue($name) -eq $cap) { $key.DeleteValue($name,$false) }
                    $legacy = -join ([char[]](1042,1099,1073,1086,1088,32,1073,1088,1072,1091,1079,1077,1088,1072))
                    if (-not $portable -and $key.GetValue($legacy) -eq $cap) { $key.DeleteValue($legacy,$false) }
                } finally { $key.Dispose() }
            }
            $htmlProg = if ($portable) { 'LinkPicker.Portable.HTML' } else { 'LinkPicker.HTML' }
            $htmlClass = "Software\Classes\$htmlProg"
            if ([Microsoft.Win32.Registry]::GetValue("HKEY_CURRENT_USER\$htmlClass\shell\open\command",'','') -eq $command) {
                foreach ($ext in '.html','.htm') {
                    $key = $user.OpenSubKey("Software\Classes\$ext\OpenWithProgids",$true)
                    if ($key) { try { $key.DeleteValue($htmlProg,$false) } finally { $key.Dispose() } }
                }
                $user.DeleteSubKeyTree($htmlClass,$false)
            }
            $user.DeleteSubKeyTree($class,$false)
            $user.DeleteSubKeyTree($cap,$false)
            # Leave protocol and file choices to Windows.
            [LinkPickerRegistration]::SHChangeNotify(0x08000000,0,[IntPtr]::Zero,[IntPtr]::Zero)
        }
        $key = $user.OpenSubKey($scope,$true)
        if ($key) {
            try {
                if (-not $portable) { $key.DeleteValue('ExtraBrowsers',$false) }
                $empty = $key.ValueCount -eq 0 -and $key.SubKeyCount -eq 0
            } finally { $key.Dispose() }
            if ($empty) { $user.DeleteSubKey($scope,$false) }
        }
        if (-not $portable) {
            $uninstall = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\RedRatInHat.LinkPicker'
            $entry = $user.OpenSubKey($uninstall)
            if ($entry) {
                try { $matchesCommand = $entry.GetValue('UninstallString') -eq ('"' + $app + '" --uninstall') }
                finally { $entry.Dispose() }
                if ($matchesCommand) { $user.DeleteSubKey($uninstall,$false) }
            }
            $shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) 'LinkPicker.lnk'
            if (Test-Path -LiteralPath $shortcut -PathType Leaf) {
                Assert-LinkPickerPath $shortcut
                $lnk = (New-Object -ComObject WScript.Shell).CreateShortcut($shortcut)
                if ($lnk.TargetPath -eq $app -and -not $lnk.Arguments) { Remove-Item -LiteralPath $shortcut }
            }
            $old = Join-Path $root 'LinkPicker.previous'
            if ([IO.File]::Exists($old)) {
                Assert-LinkPickerPath $old
                $info = [Diagnostics.FileVersionInfo]::GetVersionInfo($old)
                if ($info.ProductName -eq 'LinkPicker' -and $info.CompanyName -eq 'Red Rat in Hat') { Remove-Item -LiteralPath $old }
            }
        }
        foreach ($file in $settings) {
            $filePath = Join-Path $data $file
            Assert-LinkPickerPath $filePath
            if ([IO.File]::Exists($filePath)) { Remove-Item -LiteralPath $filePath }
        }
        Remove-LinkPickerEmptyDirectory $data
        $docs = @{'LICENSE'=$env:LP_LICENSE;'NOTICE'=$env:LP_NOTICE;'PRIVACY.md'=$env:LP_PRIVACY}
        if (-not $portable -or (Split-Path -Leaf $root) -eq 'LinkPicker Portable') {
            foreach ($file in $docs.Keys) {
                $filePath = Join-Path $root $file
                if (Test-LinkPickerFile $filePath $docs[$file]) { Remove-Item -LiteralPath $filePath }
            }
        }
        if (Test-LinkPickerFile $app $env:LP_REMOVE_HASH) { Remove-Item -LiteralPath $app }
        if (-not $portable -or (Split-Path -Leaf $root) -eq 'LinkPicker Portable') { Remove-LinkPickerEmptyDirectory $root }
    } catch {
        Add-Type -AssemblyName PresentationFramework
        [void][Windows.MessageBox]::Show($env:LP_REMOVE_ERROR,'LinkPicker')
    }
}

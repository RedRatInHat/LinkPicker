# Exercise the exact cleanup routine in a local fixture. Redirect the live
# profile, application path and registry root before executing any operation.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$source = Get-Content -Raw -Encoding UTF8 -LiteralPath "$root\packaging\Remove-LinkPicker.ps1"
$t=$null; $e=$null
[void][System.Management.Automation.Language.Parser]::ParseInput($source,[ref]$t,[ref]$e)
if ($e.Count) { throw 'Invalid removal script.' }
$source = $source.Replace('$parent.MainModule.FileName','$env:LP_FIXTURE_EXE').Replace("[Environment]::GetFolderPath('LocalApplicationData')",'$env:LP_FIXTURE_LOCAL').Replace("[Environment]::GetFolderPath('Programs')",'$env:LP_FIXTURE_LOCAL')
$source = $source.Replace('$user = [Microsoft.Win32.Registry]::CurrentUser','$user = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey($env:LP_FIXTURE_SUBKEY)')
$source = $source.Replace('HKEY_CURRENT_USER\','HKEY_CURRENT_USER\$env:LP_FIXTURE_SUBKEY\')
$source = $source.Replace('[LinkPickerRegistration]::SHChangeNotify(0x08000000,0,[IntPtr]::Zero,[IntPtr]::Zero)','$user.SetValue("ShellNotified",1)')
$source = $source.Replace('$parent.WaitForExit(20000)','$true').Replace('Get-Process -Name ([IO.Path]::GetFileNameWithoutExtension($app))','Get-Process -Name LinkPicker.NoSuchProcess')
$source = $source.Replace("[void][Windows.MessageBox]::Show(" + '$env:LP_REMOVE_ERROR' + ",'LinkPicker')",'[Console]::WriteLine("FAILED"); [Console]::Error.WriteLine($_.Exception.Message + " at " + $_.InvocationInfo.ScriptLineNumber)')
if ($source -match 'GetFolderPath|MainModule|WaitForExit|MessageBox|HKEY_CURRENT_USER\\(?!\$env:LP_FIXTURE_SUBKEY)|CurrentUser(?!\.CreateSubKey\(\$env:LP_FIXTURE_SUBKEY\))') { throw 'Unisolated cleanup test' }
$fixtureRoot = (Resolve-Path -LiteralPath "$root\.artifacts\tests").Path
foreach ($kind in 'Portable','Installed','Preserve','Foreign','DefaultHttps','DefaultHttp','DefaultBoth','BadHash') {
    $dir = Join-Path $fixtureRoot ("cleanup-" + [Guid]::NewGuid().ToString('N'))
    $sub = 'Software\LinkPicker.Tests.' + [Guid]::NewGuid().ToString('N')
    $portable = $kind -notin 'Installed','DefaultHttp','DefaultBoth'
    $target = if ($portable) { 'LinkPicker Portable\LinkPicker.Portable.exe' } else { 'Programs\LinkPicker\LinkPicker.exe' }
    $exe = Join-Path $dir $target
    $folder = Split-Path -Parent $exe
    [void][IO.Directory]::CreateDirectory($folder)
    [void][IO.Directory]::CreateDirectory("$dir\LinkPicker")
    $testKey = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey($sub)
    try {
        Copy-Item -LiteralPath "$fixtureRoot\Checks.exe" -Destination $exe
        $settings = if ($portable) { 'portable.json' } else { 'settings.json' }
        Set-Content -LiteralPath "$dir\LinkPicker\$settings" -Value '{}'
        if ($portable) { Set-Content -LiteralPath "$dir\LinkPicker\portable-browsers.txt" -Value 'browsers' }
        $prog = if ($portable) { 'LinkPicker.Portable.WebLink' } else { 'LinkPicker.WebLink' }
        $relative = "Software\Classes\$prog\shell\open\command"
        $cmd=$testKey.CreateSubKey($relative)
        $cmd.SetValue('', $(if ($kind -eq 'Foreign') { 'different app' } else { '"' + $exe + '" "%1"' }))
        $cmd.Dispose()
        $htmlProg = if ($portable) { 'LinkPicker.Portable.HTML' } else { 'LinkPicker.HTML' }
        $htmlClass = "Software\Classes\$htmlProg"
        $htmlCommand = $testKey.CreateSubKey("$htmlClass\shell\open\command")
        $htmlCommand.SetValue('', $(if ($kind -eq 'Preserve') { 'another app' } else { '"' + $exe + '" "%1"' }))
        $htmlCommand.Dispose()
        foreach ($ext in '.html','.htm') {
            $with = $testKey.CreateSubKey("Software\Classes\$ext\OpenWithProgids")
            $with.SetValue($htmlProg,'')
            $with.SetValue('Other','keep')
            $with.Dispose()
        }
        $uninstallKey='Software\Microsoft\Windows\CurrentVersion\Uninstall\RedRatInHat.LinkPicker'
        $entry=$testKey.CreateSubKey($uninstallKey)
        $entry.SetValue('UninstallString',$(if ($portable) {'another install'} else { '"' + $exe + '" --uninstall' }))
        $entry.Dispose()
        $name = if ($portable) { 'LinkPicker Portable' } else { 'LinkPicker' }
        $cap = if ($portable) { 'Software\LinkPicker.Portable\Capabilities' } else { 'Software\LinkPicker\Capabilities' }
        $testKey.CreateSubKey($cap).Dispose()
        $apps=$testKey.CreateSubKey('Software\RegisteredApplications')
        $apps.SetValue($name,$cap)
        $apps.SetValue('Other','Other.Capabilities')
        $apps.Dispose()
        $choices='Software\Microsoft\Windows\Shell\Associations\UrlAssociations'
        $expected=@{}
        foreach ($scheme in 'http','https') {
            $choice=$testKey.CreateSubKey("$choices\$scheme\UserChoice")
            $expected[$scheme]=if ($kind -in "Default$scheme",'DefaultBoth') { $prog } else { 'Other.ProgID' }
            $choice.SetValue('ProgId',$expected[$scheme])
            $choice.SetValue('Hash','unchanged')
            $choice.Dispose()
        }
        if ($kind -eq 'DefaultBoth') { Copy-Item -LiteralPath $exe -Destination "$folder\LinkPicker.previous" }
        $info = [Diagnostics.ProcessStartInfo]::new("$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe",'-NoLogo -NoProfile -NonInteractive -Command -')
        $info.CreateNoWindow=$true
        $info.UseShellExecute=$false
        $info.RedirectStandardInput=$true
        $info.RedirectStandardOutput=$true
        $info.RedirectStandardError=$true
        $info.EnvironmentVariables.Remove('PSModulePath')
        $info.EnvironmentVariables['LP_FIXTURE_EXE']=$exe
        $info.EnvironmentVariables['LP_FIXTURE_LOCAL']=$dir
        $info.EnvironmentVariables['LP_FIXTURE_SUBKEY']=$sub
        $info.EnvironmentVariables['LP_REMOVE_PID']="$PID"
        $info.EnvironmentVariables['LP_REMOVE_HASH']=$(if ($kind -eq 'BadHash') { '0'*64 } else { (Get-FileHash -LiteralPath $exe).Hash })
        foreach ($file in 'LICENSE','NOTICE','PRIVACY.md') {
            Copy-Item -LiteralPath "$root\$file" -Destination $folder
            $info.EnvironmentVariables["LP_"+[IO.Path]::GetFileNameWithoutExtension($file)]=(Get-FileHash -LiteralPath "$root\$file").Hash
        }
        if ($kind -eq 'Preserve') {
            Set-Content -LiteralPath "$dir\LinkPicker\settings.json" -Value 'other edition'
            Set-Content -LiteralPath "$folder\NOTICE" -Value 'custom'
            Set-Content -LiteralPath "$folder\Important.txt" -Value 'keep'
        }
        $child = [Diagnostics.Process]::Start($info)
        $child.StandardInput.WriteLine($source.TrimEnd())
        $child.StandardInput.WriteLine()
        $child.StandardInput.Close()
        if (-not $child.WaitForExit(16000)) { throw "Timeout for $kind" }
        $response = $child.StandardOutput.ReadToEnd().Trim()
        $err = $child.StandardError.ReadToEnd()
        $child.Dispose()
        $refuse = $kind -in 'BadHash','Foreign'
        if ($err -and -not $refuse) { throw "Failed for $kind $err" }
        if ($response -ne $(if ($refuse) {'FAILED'} else {'READY'})) { throw "Unexpected result for $kind = $response" }
        $entry=$testKey.OpenSubKey($uninstallKey)
        if (($null -ne $entry) -ne $portable) { throw "Unexpected uninstall registration for $kind" }
        if ($entry) { $entry.Dispose() }
        foreach ($scheme in 'http','https') {
            $choice=$testKey.OpenSubKey("$choices\$scheme\UserChoice")
            try {
                if ($choice.GetValue('ProgId') -ne $expected[$scheme] -or $choice.GetValue('Hash') -ne 'unchanged') {
                    throw "Windows choice changed for $kind $scheme"
                }
            } finally { $choice.Dispose() }
        }
        $apps=$testKey.OpenSubKey('Software\RegisteredApplications')
        try {
            if (($apps.GetValue($name) -eq $cap) -ne $refuse -or $apps.GetValue('Other') -ne 'Other.Capabilities' -or
                ($testKey.GetValue('ShellNotified') -eq 1) -eq $refuse) { throw "Wrong app registration or shell notification for $kind" }
        } finally { $apps.Dispose() }
        $capKey=$testKey.OpenSubKey($cap)
        if ($capKey) { $capKey.Dispose() }
        if (($null -ne $capKey) -ne $refuse) { throw "Wrong capabilities for $kind" }
        $keepHtml = $refuse -or $kind -eq 'Preserve'
        $htmlKey = $testKey.OpenSubKey($htmlClass)
        if ($htmlKey) { $htmlKey.Dispose() }
        if (($null -ne $htmlKey) -ne $keepHtml) { throw "Wrong HTML handler for $kind" }
        foreach ($ext in '.html','.htm') {
            $with = $testKey.OpenSubKey("Software\Classes\$ext\OpenWithProgids")
            try {
                if (($null -ne $with.GetValue($htmlProg)) -ne $keepHtml -or $with.GetValue('Other') -ne 'keep') {
                    throw "Wrong Open With entry for $kind $ext"
                }
            } finally { $with.Dispose() }
        }
        if ((Test-Path -LiteralPath $exe) -ne $refuse -or (Test-Path -LiteralPath "$dir\LinkPicker\$settings") -ne $refuse -or
            ($null -ne $testKey.OpenSubKey($relative)) -ne $refuse) { throw "Failed checks for $kind" }
        if ($kind -eq 'Preserve') {
            if ((Get-Content -LiteralPath "$dir\LinkPicker\settings.json") -ne 'other edition' -or
                (Get-Content -LiteralPath "$folder\NOTICE") -ne 'custom' -or (Get-Content -LiteralPath "$folder\Important.txt") -ne 'keep') { throw 'Unrelated file changed' }
        } elseif (-not $refuse -and ((Test-Path -LiteralPath $folder) -or (Test-Path -LiteralPath "$dir\LinkPicker"))) {throw "Leftovers for $kind"}
        Write-Output "Uninstall test passed: $kind"
    } finally {
        $testKey.Dispose()
        [Microsoft.Win32.Registry]::CurrentUser.DeleteSubKeyTree($sub,$false)
        $full=(Resolve-Path -LiteralPath $dir).Path
        if ((Split-Path -Parent $full) -eq $fixtureRoot -and (Split-Path -Leaf $full) -match '^cleanup-[0-9a-f]{32}$') {
            Remove-Item -LiteralPath $full -Recurse -Force
        }
    }
}

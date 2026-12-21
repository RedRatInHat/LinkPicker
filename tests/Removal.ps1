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
$source = $source.Replace('$parent.WaitForExit(20000)','$true').Replace('Get-Process -Name ([IO.Path]::GetFileNameWithoutExtension($app))','Get-Process -Name LinkPicker.NoSuchProcess')
$source = $source.Replace("[void][Windows.MessageBox]::Show(" + '$env:LP_REMOVE_ERROR' + ",'LinkPicker')",'[Console]::WriteLine("FAILED"); [Console]::Error.WriteLine($_.Exception.Message + " at " + $_.InvocationInfo.ScriptLineNumber)')
if ($source -match 'GetFolderPath|MainModule|WaitForExit|MessageBox|HKEY_CURRENT_USER\\(?!\$env:LP_FIXTURE_SUBKEY)|CurrentUser(?!\.CreateSubKey\(\$env:LP_FIXTURE_SUBKEY\))') { throw 'Unisolated cleanup test' }
$fixtureRoot = (Resolve-Path -LiteralPath "$root\.artifacts\tests").Path
foreach ($kind in 'Portable','Installed','Preserve','Foreign','Default','BadHash') {
    $dir = Join-Path $fixtureRoot ("cleanup-" + [Guid]::NewGuid().ToString('N'))
    $sub = 'Software\LinkPicker.Tests.' + [Guid]::NewGuid().ToString('N')
    $portable = $kind -ne 'Installed'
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
        $uninstallKey='Software\Microsoft\Windows\CurrentVersion\Uninstall\RedRatInHat.LinkPicker'
        $entry=$testKey.CreateSubKey($uninstallKey)
        $entry.SetValue('UninstallString',$(if ($portable) {'another install'} else { '"' + $exe + '" --uninstall' }))
        $entry.Dispose()
        if ($kind -eq 'Default') {
            $choice=$testKey.CreateSubKey('Software\Microsoft\Windows\Shell\Associations\UrlAssociations\https\UserChoice')
            $choice.SetValue('ProgId',$prog)
            $choice.Dispose()
        }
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
        $refuse = $kind -in 'BadHash','Default','Foreign'
        if ($err -and -not $refuse) { throw "Failed for $kind $err" }
        if ($response -ne $(if ($refuse) {'FAILED'} else {'READY'})) { throw "Unexpected result for $kind = $response" }
        $entry=$testKey.OpenSubKey($uninstallKey)
        if (($null -ne $entry) -ne $portable) { throw "Unexpected uninstall registration for $kind" }
        if ($entry) { $entry.Dispose() }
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

# Run the desktop installer in a disposable directory and private registry
# subtree. Substitute the OS handoff so the test never opens Settings.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$base = (Resolve-Path -LiteralPath "$root\.artifacts\tests").Path
$fixture = Join-Path $base ("install-" + [Guid]::NewGuid().ToString('N'))
$subkey = 'Software\LinkPicker.Tests.' + [Guid]::NewGuid().ToString('N')
$testKey = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey($subkey)
try {
    [void][IO.Directory]::CreateDirectory($fixture)
    Copy-Item -LiteralPath "$base\Checks.exe" -Destination "$fixture\LinkPicker.exe"
    $script = Get-Content -Raw -Encoding UTF8 -LiteralPath "$root\Register.ps1"
    $script = $script.Replace('$PSScriptRoot','$fixture').Replace('$env:LOCALAPPDATA','$fixture')
    $script = $script.Replace("[Environment]::GetFolderPath('Programs')",'$fixture')
    $script = $script.Replace('[Microsoft.Win32.Registry]::CurrentUser','$testKey')
    $script = $script.Replace('HKEY_CURRENT_USER\','HKEY_CURRENT_USER\$subkey\')
    $script = $script.Replace('[Environment]::UserInteractive','$true')
    $script = $script.Replace('[LinkPickerRegistration]::SHChangeNotify(0x08000000,0,[IntPtr]::Zero,[IntPtr]::Zero)','$testKey.SetValue("Notified",1)')
    $script = $script.Replace('Start-Process -FilePath $app -ArgumentList ''--configure-defaults'' -WindowStyle Hidden -PassThru','Invoke-TestHandoff $app')
    if ($script -match 'Start-Process|::SHChangeNotify|GetFolderPath|::CurrentUser|LOCALAPPDATA|PSScriptRoot|HKEY_CURRENT_USER\\(?!\$subkey\\)|UserChoice') {
        throw 'Desktop installation test is not isolated.'
    }
    $run = [ScriptBlock]::Create($script)
    $handoffs = [Collections.Generic.List[string]]::new()
    function Invoke-TestHandoff([string]$path) {
        if ($testKey.GetValue('Notified') -ne 1) { throw 'Settings requested before shell notification.' }
        $handoffs.Add($path)
        $process = [PSCustomObject]@{ExitCode=0}
        Add-Member -InputObject $process -MemberType ScriptMethod -Name WaitForExit -Value { return $true }
        Add-Member -InputObject $process -MemberType ScriptMethod -Name Dispose -Value { }
        return $process
    }
    $cap = 'Software\LinkPicker\Capabilities'
    $expected = "$fixture\Programs\LinkPicker\LinkPicker.exe"
    & $run -WarningAction Stop | Out-Null
    if ($handoffs.Count -ne 1 -or $handoffs[0] -ne $expected) { throw 'Expected one Settings handoff on fresh install.' }
    foreach ($type in 'http','https','.html','.htm') {
        $file = $type.StartsWith('.')
        $group = if ($file) { 'FileAssociations' } else { 'URLAssociations' }
        $prog = if ($file) { 'LinkPicker.HTML' } else { 'LinkPicker.WebLink' }
        $names = $testKey.OpenSubKey("$cap\$group")
        $cmd = $testKey.OpenSubKey("Software\Classes\$prog\shell\open\command")
        try {
            if ($names.GetValue($type) -ne $prog -or $cmd.GetValue('') -ne ('"' + $expected + '" "%1"')) {
                throw "Incorrect handler for $type"
            }
        } finally { $names.Dispose(); $cmd.Dispose() }
    }
    & $run -WarningAction Stop | Out-Null
    if ($handoffs.Count -ne 1) { throw 'A repair must not prompt again.' }
    $testKey.DeleteSubKeyTree("$cap\FileAssociations")
    $testKey.DeleteSubKeyTree('Software\Classes\LinkPicker.HTML')
    & $run -WarningAction Stop | Out-Null
    if ($handoffs.Count -ne 2) { throw 'Upgrade from web-only install missed the handoff.' }
    $testKey.DeleteSubKeyTree("$cap\FileAssociations")
    & $run -NoSettings | Out-Null
    if ($handoffs.Count -ne 2) { throw 'Silent install unexpectedly prompted.' }
    $entry = $testKey.OpenSubKey('Software\Microsoft\Windows\CurrentVersion\Uninstall\RedRatInHat.LinkPicker',$true)
    try { $entry.DeleteValue('LinkPickerDefaultsOffered') } finally { $entry.Dispose() }
    & $run -NoSettings | Out-Null
    if ($handoffs.Count -ne 2) { throw 'Unattended upgrade unexpectedly prompted.' }
    & $run -WarningAction Stop | Out-Null
    if ($handoffs.Count -ne 3) { throw 'An early HTML build with no prior handoff missed the offer.' }
    Write-Output 'Desktop registration passed: install, repair, web-only upgrade, silent setup.'
} finally {
    $testKey.Dispose()
    [Microsoft.Win32.Registry]::CurrentUser.DeleteSubKeyTree($subkey,$false)
    $full=(Resolve-Path -LiteralPath $fixture).Path
    if ((Split-Path -Parent $full) -eq $base -and (Split-Path -Leaf $full) -match '^install-[0-9a-f]{32}$') {
        Remove-Item -LiteralPath $full -Recurse -Force
    }
}

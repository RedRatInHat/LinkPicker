[CmdletBinding(DefaultParameterSetName='Preview')]
param(
    [Parameter(Mandatory=$true,ParameterSetName='Store')][string]$IdentityName,
    [Parameter(Mandatory=$true,ParameterSetName='Store')][string]$Publisher,
    [Parameter(Mandatory=$true,ParameterSetName='Store')][string]$PublisherDisplayName,
    [Parameter(ParameterSetName='Store')][string]$DisplayName = 'LinkPicker'
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$dist = Join-Path $root 'dist'
$variant = $PSCmdlet.ParameterSetName
Add-Type -AssemblyName System.IO.Compression.FileSystem

function Get-ArchiveEntryHash($entry) {
    $stream = $entry.Open()
    $sha = [Security.Cryptography.SHA256]::Create()
    try { [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','') }
    finally { $stream.Dispose(); $sha.Dispose() }
}

function Write-VerifiedArchive([string]$name, $files) {
    $output = Join-Path $dist $name
    $temp = $output + '.' + [Guid]::NewGuid().ToString('N') + '.tmp'
    try {
        $zip = [IO.Compression.ZipFile]::Open($temp,'Create')
        try {
            foreach ($path in $files.Keys) {
                [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$files[$path],$path) | Out-Null
            }
        } finally { $zip.Dispose() }
        $zip = [IO.Compression.ZipFile]::OpenRead($temp)
        try {
            if ($zip.Entries.Count -ne $files.Count) { throw "Unexpected file count in $name" }
            foreach ($path in $files.Keys) {
                if ((Get-ArchiveEntryHash $zip.GetEntry($path)) -ne (Get-FileHash -LiteralPath $files[$path]).Hash) {
                    throw "Archive mismatch in $name / $path"
                }
            }
        } finally { $zip.Dispose() }
        Move-Item -LiteralPath $temp -Destination $output -Force
        $hash = (Get-FileHash -LiteralPath $output).Hash.ToLowerInvariant()
        "$hash  $name" | Set-Content -LiteralPath "$output.sha256" -Encoding ASCII
        Write-Output "Verified $name ($($files.Count) files) $hash"
    } finally { if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp } }
}

& "$root\tests\Run.ps1"
& "$root\tools\Artwork.ps1"
& "$PSScriptRoot\Build-MSIX.ps1" @PSBoundParameters
$exe = "$dist\portable\LinkPicker.exe"
$version = [Reflection.AssemblyName]::GetAssemblyName($exe).Version
$release = $version.ToString(3)
$msix = "msix/LinkPicker-$version-x64-$variant.msix"
$package = [IO.Compression.ZipFile]::OpenRead("$dist\$msix")
try {
    if ((Get-ArchiveEntryHash $package.GetEntry('LinkPicker.exe')) -ne (Get-FileHash -LiteralPath $exe).Hash) {
        throw 'Portable and packaged executables must match.'
    }
    $reader = [IO.StreamReader]::new($package.GetEntry('AppxManifest.xml').Open())
    try { [xml]$manifest = $reader.ReadToEnd() } finally { $reader.Dispose() }
    if ($manifest.Package.Identity.Version -ne $version.ToString()) { throw 'Incorrect package version.' }
    if ($variant -eq 'Store' -and ($manifest.Package.Identity.Name -cne $IdentityName -or
        $manifest.Package.Identity.Publisher -cne $Publisher -or
        $manifest.Package.Properties.PublisherDisplayName -cne $PublisherDisplayName -or
        $manifest.Package.Properties.DisplayName -cne $DisplayName)) { throw 'Partner Center identity mismatch.' }
} finally { $package.Dispose() }

$portable = [ordered]@{}
foreach ($file in 'LinkPicker.exe','LICENSE','NOTICE','PRIVACY.md','Register.ps1','START-HERE.txt','Unregister.ps1') {
    $portable[$file] = "$dist\portable\$file"
}
$standalone = [ordered]@{}
$standalone['LinkPicker Portable/LinkPicker.Portable.exe'] = $exe
foreach ($file in 'LICENSE','NOTICE','PRIVACY.md') {
    $standalone["LinkPicker Portable/$file"] = "$dist\portable\$file"
}
$store = [ordered]@{}
$store[$msix] = "$dist\$msix"
$cultures = @($manifest.Package.Resources.Resource | ForEach-Object { $_.Language })
foreach ($path in @('README.md') + @($cultures | ForEach-Object { "$_/Listing.md" })) {
    Copy-Item -LiteralPath "$PSScriptRoot\store\$path" -Destination "$dist\store\$path" -Force
    $store["store/$path"] = "$dist\store\$path"
}
$store['store/StoreTile.png'] = "$dist\store\StoreTile.png"
foreach ($culture in $cultures) {
    foreach ($file in '01-picker.png','02-profiles.png','03-rules.png','04-mcp.png','05-privacy.png','06-setup.png','picker.png','setup.png') {
        $store["store/$culture/$file"] = "$dist\store\$culture\$file"
    }
}
Write-VerifiedArchive "LinkPicker-$release-windows-x64.zip" $portable
Write-VerifiedArchive "LinkPicker-$release-portable-x64.zip" $standalone
$suffix = if ($variant -eq 'Store') { 'Store' } else { 'Store-Preview' }
Write-VerifiedArchive "LinkPicker-$release-$suffix.zip" $store

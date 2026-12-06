[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root = Split-Path -Parent $PSScriptRoot

# Keep this an allowlist. Never archive an entire directory: it may contain local profiles.
$files = @(
    '.gitignore'
    'NuGet.Config'
    'README.md'
    'scripts/Build.ps1'
    'scripts/New-AppIcon.ps1'
    'scripts/Pack-Source.ps1'
    'src/MuseDesktop/AccountPopover.cs'
    'src/MuseDesktop/AccountStore.cs'
    'src/MuseDesktop/AccountSwitcher.cs'
    'src/MuseDesktop/App.config'
    'src/MuseDesktop/MainForm.cs'
    'src/MuseDesktop/MuseDesktop.csproj'
    'src/MuseDesktop/MuseDesktop.ico'
    'src/MuseDesktop/NavigationPolicy.cs'
    'src/MuseDesktop/Program.cs'
    'src/MuseDesktop/app.manifest'
    'tests/Test-Accounts.ps1'
    'tests/Test-Navigation.ps1'
)
if (Test-Path -LiteralPath (Join-Path $root 'LICENSE') -PathType Leaf) { $files += 'LICENSE' }

foreach ($entry in $files) {
    $item = Get-Item -LiteralPath (Join-Path $root $entry) -Force
    if ($item.PSIsContainer) { throw "Expected a source file: $entry" }
    while ($item -and $item.FullName -ne $root) {
        if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw "Linked files or directories are not allowed in the source archive: $entry"
        }
        $item = if ($item -is [IO.DirectoryInfo]) { $item.Parent } else { $item.Directory }
    }
    if (-not $item) { throw "Source path is outside the project: $entry" }
}

$dist = New-Item -ItemType Directory -Path (Join-Path $root 'dist') -Force
if ($dist.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'The output directory must not be linked.' }
$zip = Join-Path $dist.FullName 'muse-desktop-source.zip'
if (Test-Path -LiteralPath $zip) {
    if ((Get-Item -LiteralPath $zip -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) {
        throw 'The output file must not be linked.'
    }
}

# Explicit ZIP entries preserve the project layout and include .gitignore.
$stream = [IO.File]::Open($zip, [IO.FileMode]::Create)
try {
    $archive = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($entry in $files) {
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                $archive, (Join-Path $root $entry), $entry, [IO.Compression.CompressionLevel]::Optimal)
        }
    }
    finally { $archive.Dispose() }
}
finally { $stream.Dispose() }
Write-Output "Source package: $zip"

#requires -Version 5.1
<#
  make-zip.ps1 - packages the published folder build into a portable zip.

    .\tools\make-zip.ps1                 -> dist\TrafficWonder-Portable-1.0.1.zip
    .\tools\make-zip.ps1 -Version 1.2.0  -> dist\TrafficWonder-Portable-1.2.0.zip

  Run after build.ps1 (full, not -Fast). The player's local "save" folder is left out.
#>
param(
    [string]$Version = '1.0.1'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$dist = Join-Path $root 'dist\TrafficWonder'
$zip = Join-Path $root "dist\TrafficWonder-Portable-$Version.zip"
if (-not (Test-Path (Join-Path $dist 'TrafficWonder.exe'))) {
    throw "dist\TrafficWonder\TrafficWonder.exe not found - run build.ps1 first"
}
if (Test-Path $zip) { Remove-Item $zip -Force }

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zipFile = [System.IO.Compression.ZipFile]::Open($zip, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    $base = (Resolve-Path $dist).Path.TrimEnd('\') + '\'
    Get-ChildItem -LiteralPath $dist -Recurse -Force -File | Where-Object {
        # skip the local save folder (player progress) and debug symbols
        $rel = $_.FullName.Substring($base.Length)
        -not ($rel -like 'save\*') -and $_.Extension -ne '.pdb'
    } | ForEach-Object {
        $entry = $_.FullName.Substring($base.Length).Replace('\', '/')
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zipFile, $_.FullName, $entry, [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
} finally {
    $zipFile.Dispose()
}
$mb = [math]::Round((Get-Item $zip).Length / 1MB, 1)
Write-Host "Wrote $zip ($mb MB)"

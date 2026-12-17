#requires -Version 5.1
<#
  export-art.ps1 - exports the original vector-symbol artwork from work\TrafficWonder.swf
  into assets\art so the app can draw the original sprites and level _Top overlays.

    sprites\<name>\<frame>.png   Car (50 frames), TruckHead (8), BoxesAsset (7),
                                 BioDieselGarage (13), BuildingColor (8), TrafficLightAsset (3)
    top\top<N>.png               flattened Level<N>_Top overlay (0..44)
    top_art.json                 per level: png file, world position, size, baked child names

  Only needed when regenerating artwork (see docs\DATA_PIPELINE.md). Prerequisites, none of
  which ship with the repo: FFDec 26.6.0 unpacked into tools\ffdec, Java 21 on PATH or in
  JAVA_HOME, work\TrafficWonder.swf and an FFDec extraction in work\_raw (symbolClass\symbols.csv).
  Everything it writes stays inside the project folder.
#>
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$ff = Join-Path $root 'tools\ffdec\ffdec-cli.jar'
$java = if ($env:JAVA_HOME) { Join-Path $env:JAVA_HOME 'bin\java.exe' } else { 'java' }
$swf = Join-Path $root 'work\TrafficWonder.swf'
$raw = Join-Path $root 'work\_raw'
$art = Join-Path $root 'assets\art'
$work = Join-Path $root 'work\art-export'
Add-Type -AssemblyName System.Drawing

if (-not (Test-Path $ff)) { throw "Missing $ff - unpack FFDec 26.6.0 into tools\ffdec (see docs\DATA_PIPELINE.md)." }
if (-not (Test-Path $swf)) { throw "Missing $swf (rebuild the SWF first, see docs\DATA_PIPELINE.md)." }
$symbolsCsv = Join-Path $raw 'symbolClass\symbols.csv'
if (-not (Test-Path $symbolsCsv)) { throw "Missing $symbolsCsv (run the FFDec script/binaryData export first, see docs\DATA_PIPELINE.md)." }
New-Item -ItemType Directory -Force $art | Out-Null
New-Item -ItemType Directory -Force $work | Out-Null

function Export-Sprites([int[]]$ids, [string]$format, [string]$outDir) {
    if (Test-Path $outDir) { Remove-Item $outDir -Recurse -Force }
    New-Item -ItemType Directory -Force $outDir | Out-Null
    & $java -jar $ff -selectid ($ids -join ',') -format $format -export sprite $outDir $swf 2>&1 | Select-Object -Last 2 | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "FFDec export failed ($format)" }
}

# ---------------------------------------------------------------- sprite symbols
$spriteDefs = @(
    @{ Name = 'car'; Id = 1351 },
    @{ Name = 'truck'; Id = 1341 },
    @{ Name = 'box'; Id = 1299 },
    @{ Name = 'garage'; Id = 1100 },
    @{ Name = 'buildcol'; Id = 1115 },
    @{ Name = 'light'; Id = 1442 }
)
$sprOut = Join-Path $work 'sprites'
Export-Sprites ($spriteDefs | ForEach-Object { $_.Id }) 'sprite:png' $sprOut
$spritesRoot = Join-Path $art 'sprites'
foreach ($d in $spriteDefs) {
    $dir = Get-ChildItem $sprOut -Directory | Where-Object { $_.Name -like "DefineSprite_$($d.Id)_*" } | Select-Object -First 1
    if (-not $dir) { throw "Sprite export not found for $($d.Name) ($($d.Id))" }
    $dest = Join-Path $spritesRoot $d.Name
    if (Test-Path $dest) { Remove-Item $dest -Recurse -Force }
    New-Item -ItemType Directory -Force $dest | Out-Null
    foreach ($f in Get-ChildItem $dir.FullName -Filter *.png) { Copy-Item $f.FullName (Join-Path $dest $f.Name) -Force }
    Write-Host ("sprite {0,-8} frames={1}" -f $d.Name, (Get-ChildItem $dest -Filter *.png).Count)
}

# ---------------------------------------------------------------- level _Top symbols
$tops = @{}
foreach ($line in Get-Content $symbolsCsv) {
    $m = [regex]::Match($line, '^(\d+);"Level(\d+)_Top"$')
    if ($m.Success) { $tops[[int]$m.Groups[2].Value] = [int]$m.Groups[1].Value }
}
$topIds = $tops.Values | Sort-Object
Write-Host "level _Top symbols: $($topIds.Count)"
$pngOut = Join-Path $work 'top_png'
$svgOut = Join-Path $work 'top_svg'
Export-Sprites ([int[]]$topIds) 'sprite:png' $pngOut
Export-Sprites ([int[]]$topIds) 'sprite:svg' $svgOut

$topArt = Join-Path $art 'top'
if (Test-Path $topArt) { Remove-Item $topArt -Recurse -Force }
New-Item -ItemType Directory -Force $topArt | Out-Null

$levelsJson = [ordered]@{}
foreach ($lv in ($tops.Keys | Sort-Object)) {
    $id = $tops[$lv]
    $pngDir = Get-ChildItem $pngOut -Directory | Where-Object { $_.Name -like "DefineSprite_${id}_*" } | Select-Object -First 1
    $svgDir = Get-ChildItem $svgOut -Directory | Where-Object { $_.Name -like "DefineSprite_${id}_*" } | Select-Object -First 1
    if (-not $pngDir -or -not $svgDir) { throw "Missing _Top export for level $lv ($id)" }
    $png = Join-Path $pngDir.FullName '1.png'
    $svg = Get-Content (Join-Path $svgDir.FullName '1.svg') -Raw
    $gm = [regex]::Match($svg, '<g transform="matrix\(([^)]*)\)"')
    if (-not $gm.Success) { throw "No root transform in Level${lv}_Top SVG" }
    $p = $gm.Groups[1].Value -split ',\s*'
    $tx = [double]$p[4]; $ty = [double]$p[5]
    $children = @()
    foreach ($u in [regex]::Matches($svg, '<use\b[^>]*>')) {
        $im = [regex]::Match($u.Value, '\bid="([^"]+)"')
        if ($im.Success) { $children += $im.Groups[1].Value }
    }
    $img = [System.Drawing.Image]::FromFile($png)
    $w = $img.Width; $h = $img.Height
    $img.Dispose()
    Copy-Item $png (Join-Path $topArt ("top$lv.png")) -Force
    $levelsJson[[string]$lv] = [ordered]@{
        file     = "top/top$lv.png"
        x        = (-$tx)
        y        = (-$ty)
        w        = $w
        h        = $h
        children = $children
    }
}
$json = [ordered]@{ levels = $levelsJson } | ConvertTo-Json -Depth 6
[System.IO.File]::WriteAllText((Join-Path $art 'top_art.json'), $json, (New-Object System.Text.UTF8Encoding($false)))
Write-Host "top overlays: $($levelsJson.Count) -> $topArt"

# Car / TruckHead frames carry the symbol's green backdrop rectangle; strip it.
& (Join-Path $root 'tools\clean-sprites.ps1')
if ($LASTEXITCODE -ne 0) { throw 'clean-sprites.ps1 failed' }
Write-Host 'done'

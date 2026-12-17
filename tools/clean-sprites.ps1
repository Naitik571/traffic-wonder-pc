#requires -Version 5.1
<#
  clean-sprites.ps1 - FFDec exports the Car (1351) and TruckHead (1341) symbols with the
  symbol's solid green (0,255,1) backdrop rectangle (image 810, the first shape of every
  frame) rendered as opaque pixels. This removes that backdrop from the exported frames:

    assets\art\sprites\car\*.png
    assets\art\sprites\truck\*.png

  The backdrop is flood-filled from the image border (pure green + transparent pixels) and
  the anti-aliased green fringe next to the cleared area is softened / despilled.
  Called at the end of export-art.ps1; safe to run on its own.
#>
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
Add-Type -AssemblyName System.Drawing

function Test-BackdropGreen([int]$r, [int]$g, [int]$b, [int]$a) {
    if ($a -eq 0) { return $true }
    return ($g -ge 150 -and $r -le 90 -and $b -le 90 -and ($g - $r) -ge 90 -and ($g - $b) -ge 90)
}

function Clean-SpriteFile([string]$path) {
    $src = New-Object System.Drawing.Bitmap $path
    $w = $src.Width; $h = $src.Height
    $rect = New-Object System.Drawing.Rectangle 0, 0, $w, $h
    $data = $src.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::ReadOnly, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $bytes = New-Object byte[] ($data.Stride * $h)
    [System.Runtime.InteropServices.Marshal]::Copy($data.Scan0, $bytes, 0, $bytes.Length)
    $stride = $data.Stride
    $src.UnlockBits($data)
    $src.Dispose()

    $cleared = New-Object bool[] ($w * $h)
    $queue = New-Object 'System.Collections.Generic.Queue[int]'
    for ($x = 0; $x -lt $w; $x++) { $queue.Enqueue($x); $queue.Enqueue(($h - 1) * $w + $x) }
    for ($y = 0; $y -lt $h; $y++) { $queue.Enqueue($y * $w); $queue.Enqueue($y * $w + $w - 1) }

    while ($queue.Count -gt 0) {
        $i = $queue.Dequeue()
        if ($cleared[$i]) { continue }
        $x = $i % $w; $y = [int][Math]::Floor($i / $w)
        $o = $y * $stride + $x * 4
        $b = $bytes[$o]; $g = $bytes[$o + 1]; $r = $bytes[$o + 2]; $a = $bytes[$o + 3]
        if (-not (Test-BackdropGreen $r $g $b $a)) { continue }
        $cleared[$i] = $true
        if ($x -gt 0) { $queue.Enqueue($i - 1) }
        if ($x -lt $w - 1) { $queue.Enqueue($i + 1) }
        if ($y -gt 0) { $queue.Enqueue($i - $w) }
        if ($y -lt $h - 1) { $queue.Enqueue($i + $w) }
    }

    $changed = 0
    for ($y = 0; $y -lt $h; $y++) {
        for ($x = 0; $x -lt $w; $x++) {
            $i = $y * $w + $x
            $o = $y * $stride + $x * 4
            if ($cleared[$i]) {
                $bytes[$o] = 0; $bytes[$o + 1] = 0; $bytes[$o + 2] = 0; $bytes[$o + 3] = 0
                $changed++
                continue
            }
            # green fringe next to the cleared area: despill + fade
            $near = ($x -gt 0 -and $cleared[$i - 1]) -or ($x -lt $w - 1 -and $cleared[$i + 1]) -or
                    ($y -gt 0 -and $cleared[$i - $w]) -or ($y -lt $h - 1 -and $cleared[$i + $w])
            if (-not $near) { continue }
            $b = $bytes[$o]; $g = $bytes[$o + 1]; $r = $bytes[$o + 2]; $a = $bytes[$o + 3]
            $mx = [Math]::Max($r, $b)
            $excess = $g - $mx
            if ($excess -le 12 -or $a -eq 0) { continue }
            $f = [Math]::Max(0.0, 1.0 - ($excess / 150.0))
            $bytes[$o + 3] = [byte][Math]::Round($a * $f)
            $bytes[$o + 1] = [byte][Math]::Min(255, [Math]::Max(0, [Math]::Round($mx + $excess * 0.15)))
        }
    }

    $out = New-Object System.Drawing.Bitmap $w, $h, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $od = $out.LockBits((New-Object System.Drawing.Rectangle 0, 0, $w, $h), [System.Drawing.Imaging.ImageLockMode]::WriteOnly, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    for ($y = 0; $y -lt $h; $y++) {
        [System.Runtime.InteropServices.Marshal]::Copy($bytes, $y * $stride, [IntPtr]($od.Scan0.ToInt64() + $y * $od.Stride), $stride)
    }
    $out.UnlockBits($od)
    $out.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $out.Dispose()
    return $changed
}

$total = 0; $files = 0
foreach ($name in @('car', 'truck')) {
    $dir = Join-Path $root "assets\art\sprites\$name"
    if (-not (Test-Path $dir)) { continue }
    foreach ($f in Get-ChildItem $dir -Filter *.png) {
        $total += Clean-SpriteFile $f.FullName
        $files++
    }
}
Write-Host "clean-sprites: $files files, $total backdrop pixels cleared"

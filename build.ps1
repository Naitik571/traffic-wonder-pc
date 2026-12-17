#requires -Version 5.1
<#
  build.ps1 - builds Traffic Wonder PC Edition and refreshes dist\TrafficWonder.

    .\build.ps1              self-contained folder build  -> dist\TrafficWonder\TrafficWonder.exe
    .\build.ps1 -Fast        framework-dependent build    -> app\TrafficWonder\bin\Release\net8.0-windows
    .\build.ps1 -SingleFile  one-file exe (needs write access to %TEMP% on first launch)
    .\build.ps1 -Package     also builds the installer and the portable zip into dist\
    .\build.ps1 -NoVerify    skip the headless self-test after publishing

  Requirements: .NET 8 SDK. For -Package: Inno Setup 6 (ISCC.exe on PATH or in the default
  install folder). Everything it downloads (NuGet packages) stays inside work\nuget-packages.
#>
param(
    [switch]$Fast,
    [switch]$SingleFile,
    [switch]$NoVerify,
    [switch]$Package,
    [string]$Version = '1.0.0'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$proj = Join-Path $root 'app\TrafficWonder\TrafficWonder.csproj'
$env:NUGET_PACKAGES = Join-Path $root 'work\nuget-packages'
$dist = Join-Path $root 'dist\TrafficWonder'
$nugetCfg = Join-Path $root 'app\NuGet.config'
$work = Join-Path $root 'work'

if ($Fast -and $Package) { throw '-Fast only produces a quick dev build; drop -Fast to use -Package.' }

function Step($msg) { Write-Host "`n== $msg" -ForegroundColor Cyan }

Step 'Restoring + building (Release)'
& dotnet build $proj -c Release -nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'dotnet build failed' }

if (-not $Fast) {
    $out = $dist
    if ($SingleFile) {
        $out = Join-Path $root 'dist\TrafficWonder-single'
    } else {
        # Folder build: wipe old output first so stale runtime files never linger,
        # but keep the player's save folder (dist\TrafficWonder\save) if one exists.
        $script:saveKeep = Join-Path $work 'save-preserve'
        if (Test-Path $script:saveKeep) { Remove-Item $script:saveKeep -Recurse -Force }
        $saveDir = Join-Path $out 'save'
        if (Test-Path $saveDir) { Copy-Item $saveDir $script:saveKeep -Recurse -Force }
        if (Test-Path $out) { Remove-Item $out -Recurse -Force }
    }
    Step "Publishing self-contained win-x64 -> $out"
    $pubArgs = @(
        'publish', $proj, '-c', 'Release', '-r', 'win-x64', '--self-contained', 'true',
        '-p:DebugType=none', "-p:RestoreConfigFile=$nugetCfg", '-o', $out, '-nologo', '-v', 'q'
    )
    if ($SingleFile) {
        $pubArgs += @('-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true', '-p:EnableCompressionInSingleFile=true')
    }
    & dotnet @pubArgs
    if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed' }

    # Put the player's save folder back after the fresh publish.
    if ($script:saveKeep -and (Test-Path $script:saveKeep)) {
        Copy-Item $script:saveKeep (Join-Path $out 'save') -Recurse -Force
        Remove-Item $script:saveKeep -Recurse -Force
    }

    if (-not $NoVerify) {
        Step 'Self-test on the published build (writes work\selftest_dist.txt)'
        New-Item -ItemType Directory -Force -Path (Join-Path $work 'savedata-dist') | Out-Null
        $env:TW_SAVE_DIR = Join-Path $work 'savedata-dist'
        $log = Join-Path $work 'selftest_dist.txt'
        if (Test-Path $log) { Remove-Item $log -Force }
        $exe = Join-Path $out 'TrafficWonder.exe'
        # Launch through cmd's START /WAIT (CreateProcess) instead of ShellExecute: a freshly
        # published unsigned exe otherwise pops the SmartScreen "Open File - Security Warning"
        # dialog, which blocks an unattended build.
        Start-Process -FilePath 'cmd.exe' -ArgumentList '/c', "start `"`" /wait /D `"$out`" `"$exe`" --selftest `"$log`"" -Wait -WindowStyle Hidden | Out-Null
        if (Test-Path $log) {
            Get-Content $log -TotalCount 4 | ForEach-Object { Write-Host $_ }
        } else {
            Write-Warning 'Self-test produced no log; run the exe by hand to see the error.'
        }
    }

    if ($Package) {
        if ($SingleFile) { throw '-Package works with the normal folder build, not -SingleFile.' }
        $iscc = (Get-Command iscc.exe -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty Source)
        if (-not $iscc) {
            foreach ($c in @(
                (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),
                (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
                (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe')
            )) { if ($c -and (Test-Path $c)) { $iscc = $c; break } }
        }
        if (-not $iscc) { throw 'Inno Setup 6 (ISCC.exe) not found. Install it from https://jrsoftware.org/isdl.php, then re-run.' }

        Step "Building installer -> dist\TrafficWonder-Setup-$Version.exe"
        & $iscc "/DMyAppVersion=$Version" (Join-Path $root 'installer\TrafficWonder.iss')
        if ($LASTEXITCODE -ne 0) { throw 'Inno Setup failed' }

        Step "Building portable zip -> dist\TrafficWonder-Portable-$Version.zip"
        & (Join-Path $root 'tools\make-zip.ps1') -Version $Version
    }

    Write-Host "`nReady: $out\TrafficWonder.exe" -ForegroundColor Green
    if ($Package) {
        Write-Host ('Installer: ' + (Join-Path $root "dist\TrafficWonder-Setup-$Version.exe")) -ForegroundColor Green
        Write-Host ('Portable:  ' + (Join-Path $root "dist\TrafficWonder-Portable-$Version.zip")) -ForegroundColor Green
    }
} else {
    Write-Host "`nFast build ready: $(Join-Path $root 'app\TrafficWonder\bin\Release\net8.0-windows\TrafficWonder.exe')" -ForegroundColor Green
}

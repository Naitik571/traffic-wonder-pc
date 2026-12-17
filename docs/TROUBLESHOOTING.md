# Troubleshooting

## "Windows protected your PC" — SmartScreen wants me to click "Run anyway"

`TrafficWonder.exe` is a locally built, unsigned executable, so Windows Defender SmartScreen
flags it the first time it is started through **ShellExecute** — that is, double-clicking the
exe in Explorer, or running `Start-Process ...\TrafficWonder.exe` from PowerShell. A window
appears with only a **Don't run** button; the **Run anyway** button is hidden behind
**More info**. Nothing is wrong with the file; it has no Mark-of-the-Web and no crash log.

It does **not** appear when the exe is started with plain `CreateProcess`:

| How | Result |
|---|---|
| Installed from `TrafficWonder-Setup-<version>.exe`, launched from the Start Menu shortcut | no prompt on most PCs (the installer writes its own manifest) |
| `cmd /c start "" /D "<dir>" "<exe>"` | no prompt |
| `Start-Process <exe>` / double-click `TrafficWonder.exe` directly | **SmartScreen prompt** (unsigned exe, especially when it was downloaded) |

If SmartScreen does appear, click **More info → Run anyway**. For a prompt-free launch from a
script, use `cmd /c start "" /D "<dir>" "<exe>"`. If you want to double-click
`TrafficWonder.exe` directly without the prompt, turn off Windows Security →
App & browser control → Reputation-based protection → **Check apps and files**
(`HKCU\Software\Microsoft\Windows\CurrentVersion\AppHost\EnableWebContentEvaluation = 0`).
That is a system-wide security setting, so it is the user's decision — do not change it
unprompted. The `--selftest` / `--shot` modes can be run directly
(`& .\dist\TrafficWonder\TrafficWonder.exe --selftest work\selftest.txt`) or through
`Start-Process -Wait`, which has worked without a prompt.

## The exe won't start / starts and closes immediately

1. Check for `crash.log` next to `save.json` (see "Where are saves?" below). Unhandled
   exceptions are written there with a stack trace.
2. Make sure you run `dist\TrafficWonder\TrafficWonder.exe` **with the whole folder** — the
   exe needs the runtime DLLs and the `data\` folder beside it. Don't copy the exe alone.
3. If `dist\TrafficWonder` is missing or incomplete, rebuild: `.\build.ps1`.

## Single-file build fails with `0x800080A0`

The single-file self-contained exe (`.\build.ps1 -SingleFile` → `dist\TrafficWonder-single\`)
extracts its bundled native libraries to `%TEMP%\.net\...` on first launch. In a sandboxed
shell that write is denied and startup fails with `0x800080A0` (STATUS_ACCESS_DENIED).

Fixes, any one of:

- Use the default folder build (`.\build.ps1` → `dist\TrafficWonder\`), which needs no
  extraction and is what ships.
- Point extraction inside the project before launching:
  ```powershell
  $env:DOTNET_BUNDLE_EXTRACT_BASE_DIR = "$PWD\work\bundle-extract"
  dist\TrafficWonder-single\TrafficWonder.exe
  ```
- Run the single-file exe from a normal (non-sandboxed) desktop session where `%TEMP%` is
  writable.

## Where are saves, and what if `%APPDATA%` is blocked?

`AppPaths.DataDir` picks the first writable folder from this list (it writes a
`.write_probe` file to test):

1. `TW_SAVE_DIR` environment variable (used by tests, e.g. `work\savedata`)
2. `%APPDATA%\TrafficWonder`
3. `%LOCALAPPDATA%\TrafficWonder`
4. `<exe folder>\save`
5. `%TEMP%\TrafficWonder`

`save.json` and `crash.log` live in that folder. To reset progress, close the game and
delete `save.json` (or set `TW_SAVE_DIR` to a fresh folder to play with a clean profile).

In this workspace's sandboxed shell the exe cannot create `%APPDATA%\TrafficWonder`
(`UnauthorizedAccessException`), so it falls back automatically — that is expected, not a
bug. Launching from Explorer normally uses `%APPDATA%`.

## `dotnet` says "No sources found" / restore fails

`app\NuGet.config` pins the source to nuget.org and the package cache to
`..\work\nuget-packages`. If restore still complains:

- Make sure `app\NuGet.config` exists and contains the `nuget.org` source.
- Run the build through `.\build.ps1`, which also sets `NUGET_PACKAGES` to
  `work\nuget-packages`.
- Check you have the .NET 8 SDK: `dotnet --list-sdks` (needs 8.x).

## No audio

- Press **M** in game; mute state is saved in `save.json`.
- WPF `MediaPlayer` uses the Windows media stack; confirm the MP3s exist in
  `dist\TrafficWonder\data\sounds\`.
- Sound is simplified: one menu loop, one level loop, effect cues. Missing per-car music is
  expected (see `STATUS.md`).

## Levels 46–75 look plain

Expected: the APK has no background art for those levels. They show the procedural road map
and a "Community map · original art unavailable" badge. See `ROADMAP.md` §1.

## Text looks garbled in PowerShell (`Get-Content` shows `â€”` etc.)

The `.md` files are UTF-8; Windows PowerShell 5.1's console default encoding mangles some
characters on display. Read them with `Get-Content -Encoding UTF8` or open in an editor. The
files themselves are fine.

## Offscreen screenshots (`--shot`) are blank or stale

`SavePng` calls `InvalidateVisual()` before `RenderTargetBitmap.Render`; without it WPF
returned the previous visual. If you add new shots, keep that call. Make sure `--shot` is
given a directory that exists or can be created inside the project (e.g. `work\shots`).

## `--selftest` reports crashes for most levels

That is **normal**. The self-test drives naive BFS shortest routes, and independent shortest
paths cross each other. Only the summary matters: `unreachable=0`, `startRefused=0`,
`timeouts=0`, and 75 levels processed. See `TESTING.md`.

## `--selftest` on a boot-time run prints `levels in catalog: n/a`

Harmless: the `--selftest` entry point stubs the boot path and doesn't open a level first.
The per-level table below it is the real result.

## A dense level crashes the game instead of showing a result

Capture `crash.log` (in the save folder) and the level number, then check
`GameView.Play.cs` (`CheckCollisions`, `OnPassKnot`) with that level loaded via `--selftest`.
If it is a collision-judgement difference (near miss treated as hit), see `ROADMAP.md` §3.

## `build.ps1` says "cannot be loaded … is not digitally signed"

Windows blocks unsigned PowerShell scripts under the default execution policy. Either
double-click **`build.cmd`** (it runs `build.ps1` with `-ExecutionPolicy Bypass`) or run:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

## Rebuilding after changing code

```powershell
.\build.ps1              # full self-contained publish + self-test  (~175 MB output)
.\build.ps1 -Fast        # quick debug-style build in app\TrafficWonder\bin\Release\net8.0-windows
.\build.ps1 -NoVerify    # publish without running the self-test
```

(With the bypass prefix, or via `build.cmd`, if the script policy blocks it.)

Build output stays inside the project (`app\...\bin`, `obj`, `dist\`, `work\nuget-packages`).

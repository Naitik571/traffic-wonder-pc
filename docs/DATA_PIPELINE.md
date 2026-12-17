# Data pipeline

How the original APK became the JSON/art/sound files the app reads. You only need this if
you are regenerating the dataset or debugging an extraction issue.

> **What ships in this repo:** only the normalised, game-ready dataset in `assets/`. The
> original APK, the rebuilt SWF, FFDec and the raw FFDec export (`work/_raw`, `work/*.js`)
> are third-party / reverse-engineering scratch files and are **not** part of the repository.
> Re-creating them needs your own copy of
> `air.com.yoambulante.TrafficWonder-1.5.91-APK4Fun.com.apk`, FFDec 26.6.0 (unpacked into
> `tools/ffdec/`) and Java 21. Everything below writes to gitignored `work/`.

```
air.com.yoambulante.TrafficWonder-1.5.91-APK4Fun.com.apk
   │  unzip
   ├─ classes.dex                     AIR launcher only
   ├─ libCore.so                      Adobe AIR runtime (Android)
   └─ assets/TrafficWonderAndroid.swf   ← the game
           │  work/unswf.js  (strip 8-byte header, inflate zlib) + FWS header
           ▼
      work/TrafficWonder.swf  (43,564,538 bytes)
           │  tools/ffdec/ffdec-cli.jar (FFDec 26.6.0, Java 21)
           ├─ scripts  → work/_raw/scripts/com/yoambulante/*.as          (360 files)
           ├─ images   → work/_raw/images/*.jpg|png                      (1259)
           ├─ shapes   → work/_raw/shapes/*.svg                          (917)
           ├─ sounds   → work/_raw/sounds/*.mp3                          (79)
           ├─ fonts    → work/_raw/fonts/7_Franklin Gothic Heavy.ttf
           ├─ binaryData → work/_raw/binaryData/*.bin                    (76: level XML)
           ├─ texts, symbolClass CSV, frames
           │  work/build_levels.js  +  work/build_extra.js
           ▼
      work/_out/levels/level_00..74.json, index.json, mainmenu.json
      work/_out/quotes.json
           │  copy the game-ready files into the repo
           ▼
      assets/levels/*.json, assets/quotes.json
      assets/art/*.jpg, assets/art/menu_*.png, assets/art/sprites/, assets/art/top/
      assets/fonts/*.ttf, assets/sounds/*.mp3
           │  app/TrafficWonder/TrafficWonder.csproj <Content CopyToOutputDirectory>
           ▼
      dist/TrafficWonder/data/{levels,art,sounds,fonts,quotes.json}
```

## FFDec export commands

```powershell
java -jar tools\ffdec\ffdec-cli.jar -format script:as,text:plain,binaryData:raw `
     -export script,binaryData,symbolClass,text,font work\_raw work\TrafficWonder.swf

java -jar tools\ffdec\ffdec-cli.jar -format image:png_gif_jpeg_alpha,shape:svg,sound:mp3_wav_flv `
     -export image,shape,sound work\_raw work\TrafficWonder.swf
```

FFDec 26.6.0 zip SHA-256 verified: `91ca988d223ba111e0c73b70b2c4929e1d042083cae9c5be13bf605c5f5c2615`.

## Level file mapping

Level XML blobs are `DefineBinaryData` tags named like `1452_com.yoambulante.YoLevels_LevelXML_0.bin`
(level index at the end). `work/build_levels.js`:

- parses each XML (`<map name max_fuel min_medal_score colored_path>`, `<cars><car/>`,
  `<knots><knot/>`, `<traffic_lights><traffic_light/>`)
- emits JSON with camelCase fields used by `Models.cs`:
  `source, name, maxFuel, minMedalScore, coloredPath, cars[{type,knot,link,pos,loops,path[]}],
  knots[{id,type,links[],stops[],x,y,isDestination}], trafficLights[{type,knot,stopAt,x,y,
  rotation,counter,redLimit,greenLimit}], destinations[{knot,movie,rotation,skipAdd}], bounds, index`
- joins destinations with `YoLevels_LevelsLinks` (the `movie` name → colour via prefixes
  `yel, blu, red, pur, sea, ora, gre, other`; the numeric colour still comes from
  `knot.type − 2`).
- `mainmenu.json` is the same shape from the main-menu XML (148 knots, 7 AI cars).

**Parser gotcha (fixed):** traffic lights are `<traffic_light/>` *inside* `<traffic_lights>`
— initially parsed as zero lights. The dataset now has 35 lights in 12 levels (0-based):
35, 36, 37, 38, 43, 44, 45, 46, 48, 70, 73, 74.

**Mapping mismatch warning:** `work/_raw/manifest.json` still contains older caveats about
traffic lights and `colored_path`. The JSON and `GAME_RULES.md` are authoritative.
`coloredPath` is dead data in the original.

## Normalised dataset facts

- 75 levels, 403 cars (275 coloured + 128 AI), 4570 knots, 337 destinations, 111 stop-rule
  knots, 227 boxes, 19 bridges, 46 garages, 35 lights.
- Knot ids equal document order; every link is symmetric; all destinations resolve.
- Art: the 45 level backgrounds (`Level{n}_BG*.jpg`, 1166×768) and `mainmenu_bg.jpg` live in
  `assets/art/`. `tools/export-art.ps1` exports sprites to `assets/art/sprites/<symbol>/<frame>.png`
  and flattens each `Level{n}_Top` overlay to `assets/art/top/top{n}.png` with world position /
  size / child names in `assets/art/top_art.json`. It finishes by running
  `tools/clean-sprites.ps1`, which removes the opaque green backdrop FFDec bakes into the
  `car` / `truck` symbol frames (border flood-fill + fringe despill). Levels 46–75 have no
  `_Top`; the port draws `buildcol` colour plates there instead.
- Menu art: `menu_panel.png`, `menu_social.png`, `menu_exit.png` (cropped from the original
  MainMenuAsset), `mainmenu_bg.jpg`.
- Sounds: `assets/sounds/*.mp3`, named `snd_*`; the app looks them up by substring (e.g.
  `_snd_click_` finds `snd_click.mp3`).
- Font: `assets/fonts/7_Franklin Gothic Heavy.ttf`.

## Rebuild scripts

| Script | Where | Purpose |
|---|---|---|
| `unswf.js` | scratch, not shipped | APK asset → `work/TrafficWonder.swf` |
| `build_levels.js` | scratch, not shipped | binaryData XML → `levels/*.json` + `index.json` |
| `build_extra.js` | scratch, not shipped | quotes, mainmenu, manifest extras |
| `tools/export-art.ps1` | this repo | FFDec sprite export (`assets/art/sprites/`) + flattened `_Top` overlays (`top/`, `top_art.json`), then calls `clean-sprites.ps1` |
| `tools/clean-sprites.ps1` | this repo | strips the green backdrop from `sprites/car/*` and `sprites/truck/*` (flood-fill from border, despill/fade fringe) |
| `tools/make-zip.ps1` | this repo | packages `dist/TrafficWonder/` into `dist/TrafficWonder-Portable-<version>.zip` |

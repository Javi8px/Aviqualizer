# Session notes — 2026-12-05 (Aviqualizer 1.2.3)

Working file; committed with 1.2.3 so the next session picks up here.

## Where things stand

- Branch `source`. Version **1.2.3** in `Aviqualizer.csproj` and in the setup build.
- Installed copy: `C:\Program Files\Aviqualizer` (1.2.3, orange theme, 100 % scale, cable routing on).
- **The manual has not been updated for 1.2.3 on purpose.** `manual/manual.html` carries older
  edits that are not part of this release; leave it alone until the manual pass is done, then
  reprint both PDFs.

## What 1.2.3 contains

1. **Scale slider magnet**: whole percents 85–150 %, 100 % marked and held like a detent, 99/101
   reachable by pushing past it. Pointer-based (`PercentAtPointer`), ±1 % deadband.
2. **Spectrum panel three tones** (compact-bar look) in every palette except Retro; unlit tone is
   `tone * 0.22 + 4` of the shifted lit colour.
3. **Reset marks**: processing reset touches only processing sliders and leaves the preset; the
   effects reset returns to General. Both print a notice on the bottom line for 5 s; the effects
   mark's hover hint is already *Reset Effects & Preset back to General*.
4. **Nav tabs**: squared 3 px, mock-driven bevel (`Design mocks/buttons.png` → a copy in
   `Assets/Reference/buttons/tab-<palette>.png`); the bevel is the fill darkened in four 1 px steps
   (50 / 61 / 79 / 96 % of the fill), so it keeps the palette hue. Face ramps left → right.
5. **Every panel is squarer**: cards, strips, bars, preset rows, dropdown lists, lyrics sheet 6→3 px;
   routing help sheet 8→4 px. Buttons (Save current as…, Load, Delete, Check for updates, Donate,
   header icons, update offer) 6→3 px. The bezel frame and its corner arcs stay at 14 px.
6. **Power switch takes the app out of the audio path**: off bypasses the chain *and* hands Windows
   back the speakers (`EDIFIER G2000` here) by restoring the recorded physical default; on puts the
   cable back if it was in use. Verified: route=On → off (route=Off, hint says
   "Equaliser off — Windows is playing straight to “Luidsprekers (EDIFIER G2000)”.") → on (route=On).
7. **A station's own tags are read properly**: a stream that packs "Artist - Title" into the title
   with no artist gets the two separated for the bar; `Lyrics.Candidates` already tries the same
   split for LRCLIB, so those stations get lyrics.

## Decided against

- **AudD / ACRCloud song recognition for radio**: removed. AudD needs the user's own token (paid
  after 300 requests) and ACRCloud has no free plan (14-day trial only); AcoustID is free only for
  non-commercial use and is built for full files, not snippets; Shazam wrappers break its terms.
  A station that sends only its name therefore shows just the station — no recognition.

## Commands worth remembering

- Build app: `./.dotnet/dotnet.exe build Aviqualizer/Aviqualizer.csproj -c Release --nologo`
- Build setup: `powershell -File Installer/build-setup.ps1` → `dist/AviqualizerSetupv1.2.3.exe`
- Silent install: `MSYS_NO_PATHCONV=1 ./dist/AviqualizerSetupv1.2.3.exe /install "C:\Program Files\Aviqualizer" /silent /npm /autostart /log "C:\Temp\log.txt"`
- Kill the app: `powershell -NoProfile -Command "Stop-Process -Name Aviqualizer -Force"` — `taskkill`
  silently leaves it running and produces stale screenshots.
- Page shots: `.tmp-shot/page-shot.ps1 -TabName Equalizer|Presets|Settings`; tab probes:
  `tabs-shot4.ps1 -TabName <tab>`; power check: `power-test.ps1`.
- Reference buttons were rendered by `.tmp-shot/ref-buttons.ps1` (walks the theme swatches, crops the
  checked tab, 8× nearest-neighbour, writes `Assets/Reference/buttons/`).
- Manual PDFs (when the manual pass happens): `.tmp-manual/print-cdp.ps1 -out <pdf>` and the light
  edition with `?light`.

## Open items

- **Manual pass for 1.2.3**: squarer panels, bevel tabs, magnet slider, reset notices, the power
  switch's device handover, and the "radio shows what the station sends" note. `manual.html` is not
  committed in this release.
- Loose PNGs in the project root (`bar-*.png`, `corner-*.png`, `final-*.png`, `settings-*.png`,
  `slider-*.png`, `crop-*.png`, `half-*.png`, `scale-*.png`) are old probe screenshots, still
  untracked — safe to delete.
- `Design mocks/buttons.png` is the user's own mock; a copy lives in
  `Aviqualizer/Assets/Reference/tab-buttons.png` and the folder README describes it.

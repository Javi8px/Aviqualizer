# Aviqualizer — session logs

Readable record of the work done across chats; the per-change technical detail lives in
`HANDOFF.md` and each session below names the items it covers. The newest session is at the end.

## Session — 1 December 2026

The first chat: the mini player, the volume control, the faders, the power switch and the Retro
palette (items 32–45).

Project: `C:\projects\EQ app build` — WPF / .NET 10 EQ app ("Aviqualizer"), installed at
`C:\Program Files\Aviqualizer`.

## What was asked and what was done

1. **Mini player logo → the taskbar mark.**
   The compact bar's wordmark image was replaced with the same 20×20 tile that the taskbar and tray
   icon use (`AppIcon.CreateImageSource`), so it recolours with the theme. `HANDOFF.md` item 32.

2. **Double-click the main wordmark to collapse into the mini player.**
   The header wordmark became hit-testable; one click still drags the window, a double-click calls
   `SetCompact(true)`. Verified by a real double-click: 1180×760 → 1180×32 at the top edge.
   Item 33.

3. **Mini player volume bar should match the Windows volume bar.**
   The compact slider had been a mirror of the app's master gain (−20…+20 dB), which is a different
   quantity. It is now a 0–100 % Windows volume control: `AudioEngine.GetVolume`/`SetVolume` read and
   write the default output endpoint (the cable while routing, with the level pushed onto the real
   output), and `OnTick` pulls Windows changes back into the slider every ~200 ms unless the thumb is
   being dragged. Master gain stays in the Processing page. Item 34.

4. **Spectrum bars like `barsmotion.gif`.**
   `SpectrumView` went from continuous gradient bars to a segmented LED ladder: stacked rounded
   blocks, a dim unlit ladder, and three flat colour bands (accent / pale accent / near-white in the
   theme palette). Item 35.

5. **Click the bars to switch between the app theme and the retro colours.**
   Added a second palette (the clip's bright green / yellow / red with dark olive and maroon unlit
   steps), toggled by clicking the visualiser panel, persisted as `RetroBars` in
   `%APPDATA%\Aviqualizer\settings.json`. Item 36.

6. **Make the pillars match the reference's proportions.**
   The 96 bands are grouped into 24 wide pillars (peak of each 4-band group), ~34 px wide with 2.5–4.5
   px gaps and 6–10 steps — the clip's block proportions. Item 37.

7. **Remove the "Theme bars." / "Retro bars." status text.**
   The `ShowStatus` call was dropped from `Spectrum_Click`; the palette change is the feedback.
   Item 38.

8. **Band sliders as vertical faders (first attempt).**
   The ring dials under the curve were replaced with short faders in a strip under the plot.
   Item 39 — superseded by 9.

9. **Make the faders the main EQ, not a strip under a curve.**
   `EqGraph` was rewritten: the curve, its fill, its nodes and the strip are gone. The page is ten
   tall faders edge to edge (dim slot, glowing bar under a metal cap, gain above the cap, frequency
   under the foot, faint ±6 dB guides, hover tint). Drag anywhere in the column = −12…+12 dB, wheel
   nudges 0.5 dB, double-click sets that band to 0. Item 40.

10. **Faders redrawn to the slider reference.** Each band is now an outlined grey capsule with a
    dark channel, a fine tick ruler down one side, a diagonally hatched accent fill from the foot to
    the knob, and a round black grip knob with three lines. Follow-up: black outline, fill across
    the whole inside of the capsule, grip lines in the theme accent. Item 41.

11. **New wordmark from `Aviqualizer logo.jpeg`.** The gold “AVIQUALIZER” artwork replaces the old
    header logo. The JPEG's black background was keyed out (luminance → alpha, small specks dropped)
    into `Aviqualizer/Assets/av-wordmark.png`, so the existing `WordmarkBrush` opacity-mask recipe
    still paints it with the theme gradient — orange, green, pink and purple all recolour it. The
    mask is 1720×240 (the old one was 1361×199); the header `Viewbox` is unchanged, and the setup
    form now derives its header logo height from the mask's aspect instead of a fixed 274×40.
    Item 42.

12. **Polish round on the faders, the effect sliders, a power switch and a Retro theme.** The EQ
    fill is one saturated theme colour with no hatch, the ticks are palette-coloured, the housing/
    knob are black and the knob ring is black; the tone sliders (Clarity … Balance) use the same
    knob with vertical grip lines; a header power switch bypasses the processor and is remembered;
    and a seventh “Retro” palette uses the spectrum ladder's green/amber/red for the wordmark, pills,
    slider fills and its settings swatch. Items 42–45.

## Current state when this was saved

- Theme: **orange**; spectrum palette: **theme** (`RetroBars: false`); preset: **General**
  (gains +2, +1, 0, 0, 0, +1, +1, 0, 0, 0).
- Installed copy is current: `C:\Program Files\Aviqualizer`, `Uninstall.exe` refreshed, release DLL
  hash matches the installed DLL. App runs in the tray (`Aviqualizer.exe --tray`).
- Settings live in `%APPDATA%\Aviqualizer\settings.json`; presets in the same folder.

---

## Session — 2 December 2026 (compact bar polish and the manual)

Picks up after the 1 December log above; the technical detail for everything here is `HANDOFF.md`
items 73–78 (items 43–72, which cover the earlier bar work, are in that file too).

## What was asked and what was done

1. **“The hit colour should have the same symbol colour … red symbols means red hit glow.”**
   The transport glyphs lit up with `ThemeAccentStrong`, which in Retro is the ladder's *yellow* while
   the accent is red. Hover and press now derive from the symbol's own colour: `Theme.Lighten` mixes
   it 24 % / 44 % toward white (`ThemeAccentHover`, `ThemeAccentPress`) and a `DropShadowEffect` in
   `ThemeAccentGlowColor` adds the halo. A red theme glows red, an orange theme glows orange. Item 73.

2. **“The stop symbol looks too rounded, a stop button should always be square.”**
   `IconStop` still carried `RadiusX/Y="2.6"` from the rounded-pill era; zeroed. Item 74.

3. **“In retro the outline of the compact mini player looks green — make it dark, almost black.”**
   New `CompactFrame` brush: Retro gets `#141414`, every other theme keeps `ThemeLine`. The meter
   panel's housing was moved onto the same brush as well, so in Retro nothing around the ladders is
   green except the lit cells. Items 75–76.

4. **“Here too, change the green for the same dark colour as the outline.”** (the volume slider's
   unfilled half). It was `ThemeHover` (`#14200B` in Retro) with a `ThemeLine` ring. New `SliderTrack`
   brush: Retro `#141414`, other themes `ThemeHover`; the ring is `CompactFrame`. Every `GlowSlider`
   shares it, so the full window's sliders match. Item 77.

5. **“New screenshots for the manual PDF in landscape, remove the portrait manual, and show the new
   Compact Mini-Player in orange and in Retro, with the bars live while playing music.”**
   All app captures in `manual/img/` were re-shot from the installed build during playback, using a
   harness that expands the bar, selects tabs through UI Automation, and keeps the liveliest of six
   to eight frames per shot. New page 13 “The compact mini-player” carries the real 1340×23 strip in
   both palettes plus 3× detail crops; troubleshooting and files moved to 14 and 15. The portrait PDF
   and its CSS/script were deleted. `Aviqualizer-Manual-Landscape.pdf` is 15 pages, 4.05 MB. Item 78.

## Current state when this was saved

- Theme **orange**, compact bar **on**, parked at `1644,0` (1340×23, snapped to the top edge).
- Installed copy current (`C:\Program Files\Aviqualizer`); installer payload rebuilt and reinstalled
  after every change; app running in compact mode.
- Uncommitted: `App.xaml`, `MainWindow.xaml`, `MainWindow.xaml.cs`, `Theme.cs`, `Settings.cs`,
  `Controls/StereoMeterView.cs`, `HANDOFF.md`, `Installer/AviqualizerSetup/payload/app.zip`, all of
  `manual/` (new `compact-*` shots included), the landscape PDF (modified) and the portrait PDF
  (deleted). Nothing has been pushed.

## Notes worth remembering

- `dotnet` is not on PATH — use `./.dotnet/dotnet.exe`; `export MSYS_NO_PATHCONV=1
  MSYS2_ARG_CONV_EXCL='*'` before `/flag` arguments.
- `{DynamicResource …}` in a `ControlTemplate.Triggers` setter silently does nothing; put theme-driven
  triggers in `Style.Triggers` (this is what broke the transport hover twice).
- Expanding the compact bar writes `Compact: false` to the settings file, so any scripted run that
  wants the bar back must set `Compact: true` before starting the app.
- Headless Chrome writes the PDF/PNG a second or two after exiting: poll for the file.
- Screen captures need `SetForegroundWindow` first, or you silently photograph whatever window is in
  front (it reads as an all-black “regression”).

## To continue

- Build: `./.dotnet/dotnet.exe build Aviqualizer/Aviqualizer.csproj -c Release` (kill
  `Aviqualizer.exe` first; `dotnet` is not on PATH).
- Installer: `powershell -NoProfile -ExecutionPolicy Bypass -File Installer/build-setup.ps1`, then
  run `dist\AviqualizerSetup.exe` with `/install "C:\Program Files\Aviqualizer" /silent /npm`.
- After installing, copy `dist\AviqualizerSetup.exe` over `C:\Program Files\Aviqualizer\Uninstall.exe`
  and start the app with `--tray`.
- Screenshot trick used this session: UIA `SelectionItemPattern.Select()` on the `TabEq` radio button
  to open the Equalizer page, then `PrintWindow(..., 2)` so the capture works even when the window is
  behind other apps.

## Session — 3 December 2026 (spectrum 1.1, manual refresh, release v1.1)

This session picked up the full-screen visualiser and carried it through to a public release.

**What the user asked for, in order**

1. Scale the full-screen wall down again and fade its mirror further — `SidePad`/`TopPad` 0.20, mirror
   mask alphas 0x22 / 0x0E / 0x02.
2. "Match the mirroring" — the reflection went back to a true mirror (positions *and* colours), undoing
   the red→green continuation that had been built two turns earlier.
3. Give the app's own Equalizer spectrum the full-screen band order: ten bands, mirrored, 16 kHz at both
   edges and 63 Hz in the middle. That is `SpectrumView.HzScale` + `BandFor`, `ColumnCount="20"` in
   `MainWindow.xaml`, and the spread axis printing the mirrored labels.
4. Make the full-screen view work in every theme, in that theme's own colour — `RebuildFaded()` now
   builds the ramp per palette (`FadedRetroStops` in Retro, `FadedTintedStops` hue-rotated elsewhere).
5. Remove the two dotted L/R meter columns from the spectrum card and give their width to the bars.
6. Delete the now-unused `Controls/StereoDotMeter.cs`.
7. Commit the work (twice: the visualiser/spectrum, then the installer + payload).
8. Refresh the manual with the new features and all new screenshots.
9. Push it as a new GitHub release, version 1.1.
10. Save the chat for later — this entry and HANDOFF items 140-141.

**Where it stands**

- App 1.1.0 built, installed, running on Orange with the Equalizer tab open.
- `dist/AviqualizerSetup.exe` 9.88 MB rebuilt from the same source; payload hash matched the installed
  `Aviqualizer.dll` on every rebuild.
- Manual: 19 pages A4 landscape, 4.58 MB, every screenshot retaken; portrait edition deleted.
- Git: branch `source` pushed, tag `v1.1`, release <https://github.com/Weravi/Aviqualizer/releases/tag/v1.1>
  with the setup EXE attached. Uncommitted by choice: `HANDOFF.md`, `CHAT_LOG.md`, `RELEASE_NOTES.md`,
  `.gitignore`, and the loose reference images (`full open spectrum-Aviqualizer.png`, `icon-preview.png`,
  `manualbackground.jpeg`).

**To continue**

- Build: `cd Aviqualizer && ../.dotnet/dotnet.exe build Aviqualizer.csproj -c Release`; publish into
  `C:\Program Files\Aviqualizer`; then `powershell -NoProfile -ExecutionPolicy Bypass -File
  Installer/build-setup.ps1` for the setup EXE.
- Full-screen tunables: `Aviqualizer/FullSpectrumWindow.cs` (one object initialiser).
- Spectrum rendering: `Aviqualizer/Controls/SpectrumView.cs` — `HzScale`, `BandFor`, `BandRange`,
  `BlockBrush`, `RebuildFaded`, the mirror block in `OnRender`.
- Manual: edit `manual/manual.html`, shoot into `manual/img/` at the window's own 1180 × 706 bounds,
  then print through the CDP script (headless `--print-to-pdf` is dead on this machine — recipe in
  HANDOFF 141).

## Session — 4 December 2026 (routing tick, 1.2.1, two manual editions, screenshot mirror)

This session finished 1.2.1: the Settings tidy-up, the manual reshoot, a light-paper edition of the
manual, and the tooling that keeps the manual's pictures together. It ended by reinstalling 1.2.1 so the
installed folder matches the release, and by saving this entry for the next version.

**What the user asked for, in order**

1. "Use a checkbox for Stop Routing option, instead of the How Routing works button, put the info symbol
   behind the Audio Routing header text."
2. "Instead of get vb-cable button, make this a hyperlink to their website."
3. "Instead of this popup, use the ui at the bottom just like other hovering texts" — no WPF balloons left
   anywhere in the app.
4. Turn that help into a sheet over the Settings page: same theme text colour, ⓘ toggles it, click anywhere
   outside closes it, and it may cover the whole settings column (panel outline colours) but never the
   Check-for-updates and Donate buttons.
5. Green theme only: the filled buttons and tick boxes go from white to black ink.
6. Refresh the manual's screenshots with the red blocks lit (app and compact bar), include the new bezel
   frames, commit, bump to 1.2.1, make the installer look like the app, push release 1.2.1.
7. "Change the text bare transport symbols into Playback buttons", and redo the two spectrum-wall
   screenshots — "too many blocks, should look more natural with some bars high and some lower".
8. Make a light-mode manual on white paper, keep the first cover intact, keep the dark one, and upload the
   light variant to GitHub.
9. Rename the dark manual with a `-Dark` suffix so it matches `-Light`.
10. Put every screenshot the manual uses into a `Screenshots` folder under the assets folder.
11. Keep that folder in sync automatically whenever the manual's images are regenerated.
12. Reinstall 1.2.1 from `dist` so the installed folder is uniform.
13. Save the chat/project so it can be picked up for a new version.

**Where it stands**

- App and setup at 1.2.1; the install folder is uniform 1.2.1 (`Aviqualizer.exe`, `Aviqualizer.dll`,
  `Uninstall.exe`), uninstall entry DisplayVersion 1.2.1, no desktop shortcut, no Run value, Start-menu
  shortcut in the all-users ProgramData folder. App left running on Orange, both wall switches on.
- Manual: 21 pages in two editions from one source — `Aviqualizer-Manual-Landscape-Dark.pdf`
  (4,392,219 bytes) and `Aviqualizer-Manual-Landscape-Light.pdf` (4,353,117 bytes), the light one built
  from `manual.html?light`.
- `Aviqualizer/Assets/Screenshots/` mirrors the 31 images the manual prints, kept current by
  `manual/sync-screenshots.ps1`, a pre-commit hook (`.githooks`, enabled with `core.hooksPath`) and the
  print script.
- Git: `source` holds `4f5378c`, `4691b04`, `84da448`, `8d3c771` on top of the 1.2.1 cut; tag `v1.2.1` is
  on `37cd61d`. Release assets: setup 10,908,846, Dark PDF, Light PDF.
- Root cleaned by the user: five loose images from the first release removed, none referenced.

**To continue with a new version**

- Bump `<Version>` in `Aviqualizer/Aviqualizer.csproj` and `Installer/AviqualizerSetup/AviqualizerSetup.csproj`,
  `SetupEngine.DisplayVersion` (and any `FileVersion` stamp), the manual cover/colophon strings and
  `RELEASE_NOTES.md`; then rebuild the app, `Installer/build-setup.ps1`, and reinstall from `dist` with the
  four options unticked if the machine should stay as it is.
- Reprint both PDFs (`.tmp-manual/print-cdp.ps1`, once plain and once with `-url "…manual.html?light"`), run
  `manual/sync-screenshots.ps1`, and attach both PDFs plus the setup to the new release.
- Capture harness lives in the gitignored `.tmp-shot/` (`music.ps1`, `playwav.ps1`, `wallframes.ps1`,
  `wallscore.ps1`, `sheet.ps1`, `avq.ps1`); HANDOFF items 148-153 describe what each one does.

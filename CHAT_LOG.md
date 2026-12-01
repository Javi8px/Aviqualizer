# Aviqualizer — session log, 1 December 2026

Working record of the changes made in this chat. The per-change technical detail lives in
`HANDOFF.md` (items 32–42); this file is the readable summary to pick the work up later.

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

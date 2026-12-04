# Aviqualizer — handoff notes (continue after restart)

Last updated: 2026-12-04 (1.2.1: routing tick + inline help sheet, both manual editions, screenshot mirror)

## Where things stand

Everything is shipped and nothing is pending. App 1.2.1 is built, installed and running (Orange,
Equalizer tab); `dist/AviqualizerSetup.exe` (10.9 MB) is rebuilt from the same source and was run over
the existing install, so every file in `C:\Program Files\Aviqualizer` reports 1.2.1; the manual is
printed in two editions — `Aviqualizer-Manual-Landscape-Dark.pdf` (4,392,219 bytes) and
`Aviqualizer-Manual-Landscape-Light.pdf` (4,353,117 bytes), both 21 pages; and the work is committed on
branch `source`. Release v1.2.1 carries the setup and both PDFs. Items 148-153 below cover this
session.

- App source: `Aviqualizer/` (WPF, .NET 10, Oxanium, orange OLED theme, fixed-size window).
- Installer: `Installer/AviqualizerSetup/` → `dist/AviqualizerSetup.exe` (9.86 MB single file with the
  VB-CABLE pack embedded, WinForms, self-elevating). The .ico is 381 KB.
- Installed copy: `C:\Program Files\Aviqualizer`, DisplayName "Aviqualizer" (mixed case), uninstall
  entry under `HKLM\...\Uninstall\Aviqualizer` (DisplayVersion 1.2.1). The Start-menu shortcut lives in
  the all-users folder, `C:\ProgramData\Microsoft\Windows\Start Menu\Programs\Aviqualizer\`; there is
  **no** desktop shortcut (the reinstall left that option unticked).
- Autostart: the Run value is **not set** right now (`HKCU\...\Run` has no Aviqualizer value), so the
  app does not start with Windows. When it is set it reads
  `"C:\Program Files\Aviqualizer\Aviqualizer.exe" --tray`, and logon puts the app in the notification
  area with no window. `App.OnStartup` reads the switch,
  `MainWindow.StartInTray` calls `EnsureHandle()` (fires `SourceInitialized`, which creates the
  tray icon) and starts the engine without showing. Normal launch opens the window; the tray
  icon reopens it (`ShowFromTray` restores `ShowInTaskbar`).
- Audio state right now: Windows default = `Aviqualizer (VB-Audio Virtual Cable)` (the renamed
  stereo `CABLE Input`); recording side `CABLE Output` active; the 16-channel endpoint is
  **hidden** (see below). The app is running with its window open on the Equalizer tab (Orange).
- Icon: four bars in the original heights (0.71 / 1.00 / 0.86 / 0.62) drawn as stacked rounded
  segments on a shared row grid — dark ember top, one pale band, theme accent down to a cream floor
  line. 6 rows at 16-20 px, 8 at 24-64, 10 at 128-256. Drawn at runtime by `AppIcon.Draw`, so the
  taskbar, header, compact bar and tray follow every theme; Retro uses green/amber/red. The .ico is
  nine **BMP entries** (16-256, 381 KB; PNG 256 entries break `System.Drawing.Icon`). Setup mirrors
  the drawing in `Installer/AviqualizerSetup/AppMark.cs`. Details in items 121-122.

## What changed this session

1. **Stereo cable installed** (the reboot cleared the old 16ch driver). Install command **must
   pass `/cable`**: `Cable` defaults to `false` in `Options.cs`, so `/install ... /silent` alone
   logs "Virtual cable step skipped."
2. **App no longer mis-routes through the 16ch endpoint.** `VirtualCable.IsWide` marks it;
   `FindCableRecording` and `FindRoutableCable` refuse it; `GetRenderDevices` leaves it out of the
   output dropdown; `Start` returns a plain message if Windows is pointed at it.
3. **The "disturbing noise" was loopback feedback, not the cable.** With Windows on the speakers,
   the app captured that device with `WasapiLoopbackCapture` and rendered back into the same
   device, so its own output was captured again — a repeating echo. `AudioEngine.Start` now
   refuses to capture and render the same device, and `MainWindow.AutoRouteThroughCable` routes
   through the stereo cable on start, so it captures `CABLE Output` and plays to the speakers.
4. **The 16-channel endpoint is now hidden from the Windows device list.** The package registers
   it as `CABLE In 16ch`; after the driver re-creates it Windows names it `CABLE In 16 Ch` (space).
   `Disable-PnpDevice` and writing `DeviceState=2` are both reverted by the audio service, and
   deleting the `MMDevices` key just makes Windows re-create the endpoint (as the default device!).
   What holds is `IPolicyConfig::SetEndpointVisibility(id, false)` — the Sound panel's hide flag.
   It survives an `AudioEndpointBuilder` restart (DeviceState becomes `0x10000001`, endpoint drops
   out of `DeviceState.Active`). `SetupEngine.DisableWideEndpoints` hides it, `RestoreWideEndpoints`
   shows it on uninstall. All name checks ignore spaces (`IsWideName`, `VirtualCable.IsWide`).
5. **Icon letters equalised** (see above) and both exes rebuilt with it.
6. **New icon** (after the restart): `avq.jpeg` now drives the app exe, the tray icon (extracted from
   `Environment.ProcessPath`), the taskbar (the window uses the exe icon) and the setup EXE /
   `Uninstall.exe`. Built with a throwaway PowerShell + GDI+ script. Confirmed by reinstalling
   from `dist\AviqualizerSetup.exe` (`/install "C:\Program Files\Aviqualizer" /silent /cable
   /desktop /log <file>`): exit 0, the installed exe hash matched a fresh publish byte for byte, and
   the 32 px icon fingerprint is identical in the asset .ico, the setup EXE, `Aviqualizer.exe` and
   `Uninstall.exe`. Setup reported the cable already installed (endpoint left alone, 16 Ch re-hidden,
   default device restored), then the app was restarted with `--tray`.
7. **Compact bar.** The header has a collapse button (E73F). It stores the window bounds,
   hides `FullLayout` and shows `CompactLayout`: a 40 px taskbar-height bar centred on the top edge
   (as wide as the window, 1180 px) with
   the wordmark, the same spectrum feed (`CompactSpectrum`), a Presets menu (applies a preset in
   place; "All presets…" expands to the Presets tab), expand and close-to-tray. The bar is
   `Topmost`, drags by its empty area, snaps to the top edge within 24 px and expands on
   double-click. Expand restores the exact previous bounds. Checked by clicking both buttons:
   1180×760 at (1130,316) → 1180×40 at (1130,0) → back to 1180×760. Not checked visually.
8. **No microphone use.** The cable route used to open `CABLE Output (VB-Audio Virtual Cable)`,
   which Windows counts as a microphone, so the app showed up as a mic user (taskbar mic
   indicator, privacy list). `AudioEngine.Start` now taps the cable's *playback* side with
   `WasapiLoopbackCapture` and never opens an input endpoint; the peer's name is read (and the
   device disposed) only so the footer keeps saying `CABLE Output`. Verified with a throwaway
   probe: the old build had one active recording session (`CABLE Output: Aviqualizer`), the new
   build has **none**, while `Aviqualizer` still has an active session on the cable's playback
   side (the loopback tap) and on the speakers. A probe playing a 440 Hz tone into the cable
   through loopback captured peak 0.697 — identical to the cable's recording side — so the audio
   path is unchanged. A tone rendered into the cable with the app running metered peak 0.966 on
   `Luidsprekers (EDIFIER G2000)`, i.e. cable → equaliser → speakers still works end to end, and
   a taskbar capture afterwards shows network + volume only, no mic-in-use badge.
9. **Icon redrawn to the visualiser mark.** `new tray logo.png` (46×28, the app's own bars) is the
   reference. `Installer/make-icon.ps1` draws that mark as vectors at each size — black rounded
   tile `#070302`, four bars with the `#FFEBBE → #D65D14` gradient and a `#F8B66B` floor — and
   writes `Aviqualizer/Assets/aviqualizer.ico` (9 BMP entries, 16–256, 381 KB). Run it from the
   repo root after changing the design; it also drops `icon-preview.png` at the repo root. Rebuilt
   app + setup and updated the installed copy: the 32 px fingerprint is identical in the asset
   .ico, the publish exe, the installed exe, `dist\AviqualizerSetup.exe` and `Uninstall.exe`
   (`BC5B2E2C…`), and setup is 3.76 MB (was 3.94 with the old icon). The tray icon comes from
   `ExtractIcon(ProcessPath, 0)`, so it follows the exe automatically.
10. **Themes.** Settings → *Theme* has six round swatches: orange (default), pink, blue, green, red,
    purple. `Theme.cs` keeps the current orange palette as the reference and rotates its hue
    (`Shift`) for the other five, so orange is untouched and the rest keep the same light/dark
    relationships. `Theme.Apply` rewrites ~10 brush resources (`ThemeAccent`, `ThemeTextBright`,
    `ThemeLine`, `ThemePanel`, …), `EmberGradient`, `SliderFillGradient`, `WordmarkBrush` and the
    `ThemeAccentColor` used by drop shadows; the XAML reads all of them with `DynamicResource`.
    `SpectrumView`, `EqGraph` and `ToneSlider` rebuild their cached brushes on `Theme.Changed` and
    repaint. The header/compact wordmark is now a `Rectangle` filled with `WordmarkBrush` masked by
    `av-wordmark.png`, so the logo recolours with the theme. The choice is stored in
    `%AppData%\Aviqualizer\settings.json` (`Theme`) and applied in `App.OnStartup` before the window
    is created. Checked by screenshotting orange, pink and blue on both tabs: tab pill, buttons,
    spectrum bars, curve nodes/rings, sliders, footer text and wordmark all follow the palette.
11. **Virtual cables out of the output list.** `AudioEngine.GetRenderDevices` used to skip only the
    16-channel side, so `Aviqualizer (VB-Audio Virtual Cable)` appeared as a selectable output.
    Picking it made the engine render into the very device it captures, which is exactly the
    "would be playing into the device it captures" error. Virtual endpoints are now kept out of the
    list (they are only returned when nothing else exists). Checked on a running build: the
    dropdown lists the two physical speakers only and the footer reads
    `✓ Cable "CABLE Output …" → equaliser → "Luidsprekers (EDIFIER G2000)"` with no error.
12. **Preset row highlight.** `PresetItem`'s `IsSelected` trigger copied the tab pill's look
   (`EmberGradient` fill, `#FFD9A0` border, the same drop shadow, dark `#200D04` semibold text)
   instead of the old flat `#221004` / `#6B3A1B`. The row template's description now binds its
   colour to the item's `Foreground` at 0.78 opacity so it darkens with the name. Checked on a
   captured window shot: General reads like the selected `Presets` tab.

## Test checklist for tomorrow

In this folder (paths with spaces, so keep the quoting):

1. After logging in: the app should be running quietly in the tray with **no window open**.
   Click the tray icon → window opens; close button → back to tray.
2. Windows output list (flyout): should show `Aviqualizer (VB-Audio Virtual Cable)` and **no**
   `CABLE In 16 Ch`. If the 16ch entry is back after the reboot, run the installer again — it
   re-hides every 16ch endpoint it finds.
3. In the app footer, expect
   `✓ Cable "CABLE Output (VB-Audio Virtual Cable)" → equaliser → "Luidsprekers (EDIFIER G2000)"`.
   If it says "audio is doubled", the app is in loopback instead of the cable route.
4. Play music and move an effect slider: it should change the sound with no echo/distortion.
5. Quit from the tray (right click → Quit): Windows should get the speakers back
   (`RestoreDefaultDevice`). Start again: it should re-route.
6. Optional: run `/uninstall /silent`, reboot if Windows asks, and confirm the 16ch endpoint is
   shown again and the cable driver is gone.

## Known caveats

- The 16ch hide is a Core Audio visibility flag, not a driver removal. A driver reinstall or a
  Windows reset brings the endpoint back; the installer re-hides it on the next run.
- Persistence across a **reboot** was not observed in this session — only across an
  `AudioEndpointBuilder` restart. Verify in step 2.
- The app still changes the Windows default output at startup when a cable is installed. That is
  intentional (system equaliser) and is undone on quit, but it is a behaviour change from before.
- Tray icon visibility was not visually confirmed; the handle/attach path is the same code that
  already worked for close-to-tray.
- The cable is now captured by loopback on its playback side. Windows can idle that stream while
  nothing is rendering into the cable; not tested whether the first moment of playback after a
  long silence is clipped.

13. **Now-playing footer.** The cable route line is gone from the bottom of the window; a 38 px
    bar shows album art, title, artist and position/length instead. It reads the Windows media
    session through `Windows.Media.Control` (`PlayerWatcher.cs`, polled every 2 s), so it follows
    whatever player owns the session. With nothing playing it reads `Nothing playing · output:
    <device>`. The footer still carries a status line, but only for problems (engine stopped, same
    device, engine error) or a six-second confirmation (routing changed, preset saved …).
    The time line ticks from a local 1 s `_clockTimer` (`UpdateTime`); the 2 s media poll only
    re-anchors it when it is more than 5 s off or the track changed, because players report position
    in coarse, sometimes stale steps — re-anchoring every poll made the clock step backwards and
    jump forward. Sampled 5 s of a real track: 2:49 → 2:50 → 2:51 → 2:52 → 2:53.
    `TargetFramework` is now `net10.0-windows10.0.19041.0` for the WinRT projection, which adds
    `Microsoft.Windows.SDK.NET.dll` + `WinRT.Runtime.dll` and grows the setup from 3.8 MB to 9.8 MB.
    Verified live on a real track (`Matahale · Goldcher 0:31 / 3:12`, art loaded, corners not clipped)
    and installed. The idle branch (`Nothing playing`) has not been seen on screen because a media
    session was running the whole time.

14. **Compact bar track + transport.** The compact bar's "Presets" button is gone. Between the
    spectrum strip and the buttons sits a 300 px track area (`CompactTrack`: bright title +
    soft " · artist" runs, ellipsis) — drawn *under the bars* first, which was too faint, so it now has
    its own column. To its right sit four small `AccentButton` squares: previous,
    play/pause, stop, next. The icons are vector shapes from `App.xaml` (`IconPrevious`, `IconPlay`,
    `IconPause`, `IconStop`, `IconNext`) — the bar+triangle / bars / rounded-square symbol set the
    user supplied, filled with the button's `Foreground` so the hover colour follows. `IconPause` and
    the bar halves are `GeometryGroup` + `RectangleGeometry` with corner radii, which is where the
    rounded ends come from. There is no repeat button: the set has no fifth slot in the compact bar. WPF focus dotted rectangles are switched off with `FocusVisualStyle="{x:Null}"`.
    Clicking play/pause sets the glyph immediately and holds that intent for 3 s (`_playIntentUntil`),
    because a player can keep reporting the old status for a while and the 2 s poll would flip the
    icon back; `PlayerWatcher.ToggleAsync` also waits up to 1.2 s for the player to confirm. They drive the same Windows
    media session through `PlayerWatcher.ToggleAsync/StopAsync/PreviousAsync/NextAsync` and then
    re-read the session so the glyph flips. Verified by clicking pause/resume with UI Automation —
    the media really paused and resumed and the glyph followed. The presets context menu that lived
    behind that button was removed with it.

15. **No tray balloon on close.** Closing the window used to show the shell notification
    "Aviqualizer is still running" (once per session, guarded by `_trayHintShown`). That is gone:
    `HideToTray()` now only hides the window. `TrayIcon.Notify` is left in place but unused. Checked by
    clicking the close button: window handle 0, process still alive, no toast.

16. **Taskbar icon pinned to the asset.** The window had no `Icon`, so the taskbar drew whatever the
    shell had cached for the exe path and showed the old art. `MainWindow` now sets
    `Icon="Assets/aviqualizer.ico"` and the .ico is a `<Resource>` (it was only `ApplicationIcon`
    before). Verified with `WM_GETICON`: the big (32 px) window icon now comes back as the bars
    design. `ie4uinit.exe -show` was run once to flush the shell icon cache; if a stale icon ever
    reappears, restarting Explorer clears the rest.

17. **Tray + taskbar follow the theme.** `AppIcon.cs` redraws the bars mark with GDI+ using the same
    proportions as `Installer/make-icon.ps1`, but every colour runs through `Theme.Shift`, so the
    mark takes the active palette. `MainWindow.ApplyThemeIcon()` sets `Window.Icon` from a 32 px
    render and hands a 16 px `HICON` to `TrayIcon.ApplyIcon`, which owns and destroys the handle
    (`NIM_MODIFY`). It runs in the constructor, after `_tray.Attach`, and on every `Theme.Changed`.
    Verified: window icon bars average rgb goes orange (207,134,62) → pink (215,64,124) → purple
    (159,61,204) → orange, and a pink bars icon was seen in the tray overflow. The exe's own icon
    (Start menu, Explorer, installer) stays orange — only the running tray/taskbar art is themed.

18. **Taskbar button uses the themed icon.** The tray followed the palette but the taskbar stayed on the
    old "AVQ" mark even though the exe, the shell's file icon and `WM_GETICON` all reported the bars:
    the shell had cached the taskbar button icon under the process's exe-path identity and ignored the
    window icon (`WM_SETICON` had no effect). `App.OnStartup` now calls
    `SetCurrentProcessExplicitAppUserModelID("Aviqualizer.Equalizer")` before `base.OnStartup`, so the
    app has its own identity and the button is drawn from `Window.Icon`. The shell builds the button
    while the window appears and can miss the icon set in the constructor (it showed a blank window
    placeholder), so `Startup()` also re-applies `ApplyThemeIcon` once via
    `Dispatcher.BeginInvoke(..., DispatcherPriority.Background)`. Verified on the installed copy:
    purple bars on a cold start, then pink/green as the swatches are clicked.

19. **Volume bar in the compact bar.** `CompactBar` gained a column between the now-playing text and the
    transport buttons: a `GlowSlider` (the same glowing track/thumb the effect sliders use) bound to
    Master gain, −20…+20 dB, tooltip `Master gain ±n dB`. `CompactVolume_Changed` drives
    `MasterGainSlider.Value` (so the engine's `SetMasterGainDb` runs through the existing handler), and
    `Master_Changed` calls `SyncCompactVolume` so a change made in Processing or by "Reset effects"
    moves the compact thumb too; `_syncingVolume` stops the two from echoing each other. Verified:
    starts at 0 dB, dragging sets +12 dB and the Processing tab readout matches.

20. **Start with Windows toggle in Settings.** A `SquareCheck` style in `App.xaml` (18 px rounded square,
    accent gradient and a dark tick when on) renders the row "Start Aviqualizer with Windows" under
    Theme, with the note that it opens in the notification area. It reads and writes the same value the
    installer uses — `HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Run`, name `Aviqualizer`, data
    `"<exe>" --tray` (`Environment.ProcessPath`, so it survives a move after reinstall). The checkbox is
    filled from the registry in the constructor under `_suppress`. Verified: showed On from the
    installer's entry, unchecking removed the value, checking wrote the running exe with `--tray`.

21. **Processing help text restructured.** The right-hand column of the Processing tab (was titled "How it
    works") now opens with a white `Effects` header and its five stages in panel order (Clarity,
    Ambience, Surround Sound, Dynamic Boost, Bass Boost), then a white `Processing` header with the app's
    order — Volume leveling, Master gain, Filter Q, Balance — plus the limiter note. Balance was missing
    and now explains it turns one channel down: +n dB drops the left, −n dB the right, up to 20 dB.
    The column got its own `ScrollViewer` (no clipping at smaller sizes), the grid moved from 1.15*/1* to
    */1.3* and the doc spacing was tightened so the full list fits the page without scrolling.

22. **Installer header logo matches the app.** The setup form was showing the raw `av-wordmark.png`, which
    reads darker and flatter than the app because the app fills that PNG's alpha with
    `Theme.WordmarkGradient()` (`#FFE8C8 → #FF9A2E 0.55 → #E05C10`, 0,0 → 1,0.2). `LoadWordmark()` in
    `Installer/AviqualizerSetup/InstallForm.cs` now scales the mask to the app's header size (274×40),
    paints the same three-stop gradient at ~11° and copies the mask alpha into it, so the installer
    header is the same metal wordmark. Also: the log was a focusable `RichTextBox`, so clicking the empty
    box parked a blinking caret in the corner (the stray cursor in the screenshots). It is now a
    `LogBox : RichTextBox` with `ControlStyles.Selectable` off, `TabStop` off and `WM_SETFOCUS` ignored;
    verified two screenshots of the log area after a click are pixel-identical (no caret blink).

23. **Installer wording and field frame.** Subtitle is now "Installs the equaliser, its shortcuts and the
    VB-CABLE Virtual Audio Device." The install-folder `TextBox` was a `FixedSingle` system border, which
    read bright grey next to the Browse button, so it is now borderless inside a 28 px `Panel`
    (`BackColor = Card`) whose `Paint` draws the same 1 px `Stroke` line the button uses; the field and
    button line up at the same height. Text is inset 6 px.

24. **Version in the installer window.** `build-setup.ps1` reads the version off the app it just published
    (`AssemblyName.GetAssemblyName(publish\Aviqualizer.dll).Version.ToString(3)`) and passes it as
    `-p:Version=` to the setup publish, so the setup carries exactly the app's number instead of a
    hard-coded copy. `InstallForm` shows `Version x.y.z` bottom-left under the log (`Application.ProductVersion`,
    informational `+hash` stripped). Verified: "Version 1.0.0", matching the app's About line.

25. **Compact bar has square corners.** The slim bar is a `Border` with `CornerRadius="0"` now, and
    `SetWindowRounding(bool)` flips the DWM preference (`DWMWA_WINDOW_CORNER_PREFERENCE`: 2 =
    DWMWCP_ROUND, 1 = DWMWCP_DONOTROUND) — called `false` in `SetCompact(true)` and `true` when
    expanding, with `_hwnd` captured in `Window_SourceInitialized`. Verified 4× crops of both bar corners
    are square and the expanded window is rounded again.

26. **Collapsed bar is title-bar height.** `CompactHeight` went 40 → 32 so the bar sits level with a standard
    Windows title bar: wordmark 123×18 → 109×16, spectrum strip 26 → 22, track column 300 → 260, volume
    slider 132×22 → 118×18, transport buttons 26×24 → 24×22 with 11 px glyphs, expand/close 24 → 22, and
    the bar's inner margins 10,4 → 8,3. Everything still fits without clipping or overlap.

27. **Stereo bars in the collapsed bar.** The mini spectrum strip in `CompactBar` is now a
    `StereoMeterView`: two long horizontal bars, left over right, each filling from the left with the
    slider gradient, a bright cap and a peak tick that sinks back. `SpectrumAnalyzer.Push` also sums
    per-channel power into `LevelLeft`/`LevelRight` (-55…0 dBFS mapped to 0…1, instant attack, smooth
    release) and `OnTick` feeds `CompactMeter`. Bar height/gap scale down for the 22 px strip. The
    Equalizer page keeps its original `SpectrumView` bar spectrum.

28. **Compact transport buttons are square.** New `TransportButton` style in `App.xaml` (based on
    `AccentButton`, same gradient/border/hover) with `CornerRadius="0"`; the four transport buttons in
    the collapsed bar use it instead of `AccentButton`. Expand and close keep their rounded icon styles.
    Verified at 6× zoom: all four are sharp-cornered rectangles.

29. **Collapsed bar has no expand/close buttons.** Those two icon buttons were removed (and their two
    grid columns, plus the now-unused `Expand_Click` handler); the transport block took a 12 px right
    margin so it is not flush with the edge. Expanding is the bar's existing double-click
    (`CompactBar_MouseLeftButtonDown`, anywhere on the bar including the wordmark, which is
    hit-test-invisible). Verified: compact is 1180×32 with only the volume slider's two repeat buttons
    and the four transport buttons in the tree; a double-click on the wordmark returned 1180×760.

30. **Uninstall → reinstall tested end to end (final check).** Silent uninstall
    (`Uninstall.exe /uninstall /silent /log ...`) stopped the app, removed VB-CABLE (vendor uninstaller
    returned 1, expected: Windows clears the driver files at the next restart), removed the shortcuts,
    the `Run` entry, the Apps & features key and the install folder, and picked a new default playback
    device. `%APPDATA%\Aviqualizer` (settings + presets) survived. Silent reinstall
    (`/install "C:\Program Files\Aviqualizer" /silent /cable /log ...`) restored 15 payload files +
    `Uninstall.exe`, reinstalled the cable (exit 0), renamed the playback endpoint to "Aviqualizer",
    hid the 16-channel endpoint, restored the previous default device, recreated the Start menu
    shortcut, the `Run` entry and the Apps & features entry. Running it again with `/desktop /npm`
    recreated the desktop shortcut and skipped the already-present cable. App starts normally from
    the installed folder with the user's theme and presets intact.
    Note: the uninstaller needs a `Start-Process`-style detach — running it inline from bash holds the
    inherited pipe open and the tool call times out even though the uninstall finishes.

31. **Install keeps the volume you had.** A new cable endpoint is born at 100%, and the app mirrors the
    cable's volume onto the speakers, so the first run used to blast at 100%. `SetupEngine` now reads the
    default playback device's level and mute right before VB-CABLE is installed (`DefaultVolume`) and,
    after the cable endpoint is renamed, writes that level onto the cable (`AdoptDefaultVolume`) unless
    the cable is muted or already below 100% (a reinstall with a deliberate level).
    Verified with a full uninstall + fresh install: speakers at 35% → cable installed at 35%
    ("Volume: cable set to the level from before the install (35%)"); the reinstall case logs
    "nothing to carry over" / "already carries its own level" and changes nothing.
    Note: removing and reinstalling the cable without a reboot can leave a duplicate
    "Speakers (VB-Audio Virtual Cable)" endpoint in the device list; a restart clears the driver files
    and the extra entry.

32. **Compact bar uses the app mark, not the wordmark.** The mini player's left slot was the
    `av-wordmark.png` glyph strip in a `Viewbox`; it is now `Image x:Name="CompactLogo"` (20×20,
    high-quality scaling) fed from `AppIcon.CreateImageSource(64)` inside `ApplyThemeIcon`, so the
    bar carries exactly the art the taskbar and tray draw — bar mark on its rounded tile, recoloured
    with the active theme palette. `ApplyThemeIcon` runs at construction and on every theme change,
    so a palette switch updates the bar icon with the rest of the UI. The header wordmark in the full
    window is unchanged. Verified at 4× zoom in both the local build and the installed copy
    (`compact-logo.png`, `compact-logo-installed.png`, theme "green"): four-bar mark at the left edge,
    stereo bars, track, volume and transport all unchanged.

33. **Double-click the main wordmark to collapse.** The header wordmark was hit-test invisible so
    clicks fell through to `Header_MouseLeftButtonDown` (drag only). It now handles
    `HeaderWordmark_MouseLeftButtonDown`: one click still calls `DragMove()` (and marks the event
    handled so the header does not start a second drag), a double-click calls `SetCompact(true)` —
    the same path as the header's compact button, so the bar parks at the top edge, goes topmost and
    drops DWM rounding. Verified with a real double-click at the wordmark's centre in the running
    build: window went from 1180×760 at 1130,316 to 1180×32 at 1130,0, and the capture shows the
    compact bar with the app mark. The installed copy was checked the same way (1180×760 at 1130,316 →
    1180×32 at 1130,0) and its `Aviqualizer.dll` hash matches the release build.

34. **Compact bar volume = Windows volume.** The mini player's slider used to be a mirror of the app's
    master gain (-20…+20 dB), so it never agreed with the Windows flyout or the volume keys. It is now
    a 0–100% Windows volume control: `AudioEngine.GetVolume`/`SetVolume` read and write the default
    output endpoint (the cable while routing), and while routing the level is pushed onto the real
    output immediately instead of waiting for a change notification. `OnTick` pulls the endpoint level
    back into the slider every 5th 40 ms tick (~200 ms) unless the thumb is captured, so the volume
    keys, the flyout and other apps move the bar too. Master gain is unchanged and still lives in the
    main window; the compact bar no longer shows it (tooltip now reads "Volume N%"). Verified in the
    build and in the installed copy with UIA + NAudio: slider 42% → endpoint 42%, endpoint 77% →
    slider 77%, startup showed the existing 16% on both sides; the user's level was restored after
    each run.

35. **Spectrum redrawn as an LED ladder.** The Equalizer page's visualiser was continuous gradient bars
    with a bright cap, a glow and a reflection. It now draws the segmented look of the reference clip:
    each of the 96 columns is a stack of rounded blocks (~11 steps, 2 px gaps), the steps below the
    level stay as a dim ladder (`0x2A1308` shifted into the theme) and the lit steps follow a
    deep-accent → amber → pale-yellow ramp, so green/blue themes climb to yellow-green while the
    current purple theme climbs to pale pink. `SpectrumView` caches 32 lit brushes plus the dim brush
    and rebuilds them on `Theme.Changed`; sizes derive from `ActualHeight`, so no other layout changed.
    Verified by screenshot of the Equalizer page in the release build and again in the installed copy
    (compact bar's stereo meter untouched).

36. **Spectrum rebuilt to match `barsmotion.gif`, with a retro palette you can click to.** The
    visualiser now draws fewer, taller pillars (steps = height / 13, clamped 5–10; 2–3 px gaps,
    bar width = 80% of the slot) in three flat height bands instead of a smooth ramp: the foot up to
    60% is the accent, 60–88% the pale accent, the top 12% the near-white (theme palette, hue-rotated
    through `Theme.Shift`), OR the clip's bright green / yellow / red with dark olive and maroon unlit
    steps (retro palette, fixed colours). Clicking the visualiser border toggles the two palettes,
    saves `RetroBars` in `settings.json` and shows a status line; the border has `Cursor=\"Hand\"` and
    the control stays hit-test-invisible so the whole panel is the click target. Sizes and the two
    palettes are cached and rebuilt on `Theme.Changed`.
    Verified by screenshots of the Equalizer page in the release build and the installed copy (theme
    and retro), and by three clicks in the running app toggling `RetroBars` false → true → false in
    `settings.json`. Note: a WPF `ToolTip` on that border swallowed the second click, so the hint was
    removed and the status line carries the feedback instead.

37. **Spectrum widened to the reference's pillar proportions.** The 96 bands were still too thin to
    read like `barsmotion.gif`'s fat pillars, so the control now draws 24 columns, each taking the
    peak of its 4-band group, with `slot = width / 24`, bar width 72% of the slot (~34 px at 1180)
    and 6–10 steps with 2.5–4.5 px gaps — blocks come out roughly 4:1 wide-to-tall, the same as the
    clip. Colour bands, palettes, click toggle and persistence are unchanged from item 36. Verified
    by 2x screenshots of the Equalizer page in the release build (theme and retro) and in the
    installed copy (retro); installed `Aviqualizer.dll` hash matches the release build.

38. **No status line when switching bar palettes.** Clicking the visualiser used to write "Retro bars."
    / "Theme bars." into the footer above Now playing. That `ShowStatus` call is gone; the palette
    change itself is the feedback and `RetroBars` is still saved. Nothing else in the click handler
    changed.

39. **Band controls are vertical faders.** The little ring dial under each band is gone. Every band
    now has a `barsmotion`-style fader under the plot: a dim slot, a lit bar from the handle down to
    the foot in the theme accent with a glow, and a metal cap (grey vertical gradient, dark border,
    shadow, two grip stripes in the pale/dark accent) whose centre sits at the gain. Height 96 px with
    18 px handles; `PadBottom` went 66 → 132 and the frequency label moved under the fader. Dragging
    inside the fader strip maps through `DbForFader` (bottom = −12 dB, top = +12 dB), dragging in the
    plot keeps the old `DbFor`, and the mode is latched per drag so the handle cannot jump between the
    two mappings. Wheel and double-click-to-zero are unchanged. Verified with an Equalizer-page
    screenshot at 2× in the release build; installed copy and tray launch refreshed as usual.

40. **The faders are the EQ now (item 39 superseded).** The curve, its fill, its nodes and the
    small fader strip under the plot are gone. `EqGraph` renders ten tall faders edge to edge: dim
    slot, glowing accent bar from the metal cap down to the foot, gain above the cap, frequency
    under the foot, with faint +6/0/−6 dB guides and a hover tint per column. Stripes and bar are
    theme-shifted. The whole column maps linearly to −12…+12 dB (`DbFor` over `PadTop`…
    `Height − PadBottom`), so drag, wheel and double-click-to-zero work anywhere in the column; the
    old `_dragFader` split is gone. Verified with a 2x screenshot of the Equalizer page in the
    release build and in the installed copy (purple theme); installed DLL hash matches the build.

41. **Faders redrawn to the slider reference (replaces the hexagon cap of the first attempt).**
    `EqGraph` now draws: a capsule track (22 % of the band column, 16–28 px wide, radius 32 %) with
    a 1.8 px light-grey outline over a dark grey gradient; a darker inset channel (2.5 px inset); a
    fine tick ruler (1 px ticks every 2.6 px) down the free right-hand side of the channel; an
    accent fill (`innerWidth * 0.54` wide, rounded ends, clipped) running from the foot up to the
    knob with 45° hatch stripes (cream at 0x70, 4.2 px); and a round black knob (62 % of the track
    + 2.5 px radius) with a grey ring, a drop shadow and three grip lines that brighten while the
    band is hovered or dragged. The housing, ruler and knob use fixed neutral greys/black instead of
    `Theme.Shift`, because `Shift` multiplies saturation by 1.9 below l = 0.16 and tinted the
    near-blacks brown; only the fill gradient and the gain/frequency labels follow the palette.
    Follow-up: the outline is now black (2 px), the fill spans the full inside of the capsule
    (`trackWidth - 2.4`, radius = the track's) so the channel below the knob is solid, the tick
    ruler stays in the empty part above the knob, and the knob's three grip lines are drawn in the
    theme accent instead of near-white. Verified at 6× zoom and at 1:1 in the green theme, then
    installed (DLL `fb679a18…` matches).

42. **Wordmark replaced with `Aviqualizer logo.jpeg`.** The supplied gold artwork (1768×551, its
    top-left corner carrying a CapCut watermark) was keyed into an alpha mask: crop at x 15…1734,
    y 112…351 to drop the watermark, `alpha = clamp((luminance − 16) × 11)`, then remove connected
    components under ~60 px so the JPEG smears around the “A” disappear. Output is
    `Aviqualizer/Assets/av-wordmark.png`, 1720×240, white with alpha. Nothing else about the logo
    path changed: `MainWindow.xaml` still paints `WordmarkBrush` through that PNG as an opacity mask
    (the `Rectangle` is now 1720×240 to match the new aspect), so every palette recolours it, and
    `InstallForm.LoadWordmark` composes the same gradient over the mask — its height is now derived
    from the mask aspect (`274 × mask.Height / mask.Width` ≈ 38 px) instead of a hard-coded 274×40.
    The tray/taskbar icon is still the drawn bars mark (`AppIcon`), since a gold wordmark is
    illegible at 16 px. Verified with a 2× crop of the header in the orange theme; installed DLL
    `8dee5c2c…` matches.
    Follow-up (the edge read as ragged): the luminance ramp kept the JPEG's bevel fringe, which
    showed as a soft double outline. The mask is now a clean silhouette — binary at luminance ≥ 60,
    background flood-filled from the border so the creases and counters are filled, blobs under 200 px
    dropped, then 3×3 coverage averaged with a 5×5 blur and re-hardened (`(a − 0.30) / 0.40`). Result:
    one solid, evenly antialiased edge per letter with no fringe. Installed DLL `c0879099…` matches.
    Fill follow-up: the hatch stripes are gone and the fill is one clean saturated colour with only a
    slight vertical shade — `Shift(#FFB254)` → `Shift(#FF8A22)` at 0.55 → `Shift(#D65E08)` — which
    reproduces the solid green bar of the reference. `HatchPen` was removed with it. The tick ruler
    is no longer grey either: `TickPen` is `Shift(#FF9A2E)` at alpha 0xC8, so the little ticks take
    the palette colour like the fill and the knob grip.

    Follow-up on the faders: the housing gradient dropped from `#44444C→#2A2A31` to `#18181C→#08080B`,
    the channel from `#1D1D22` to `#050507`, and the knob from `#2C2C33→#030306` to `#141418→#000000`
    and the knob ring is black too (`#040406`, 1.8 px) instead of grey, so the sliders and knobs read
    black instead of grey. The fill's hidden
    top is now `handleY − 10` instead of `− 16`, which stops its corners peeking above the knob as a
    cream sliver.

    Second follow-up (the A read as a solid blob): filling every enclosed hole also filled the
    letter counters, so the A, Q and R lost their openings. The fill now only closes *thin* holes —
    a multi-source distance transform from the solid pixels gives each hole its inscribed thickness,
    and only holes whose thickest point is ≤ 4 px (the bevel creases) are filled; the counters are
    left open. Verified with a 4× capture of the app header; installed DLL `64096a53…` matches.

43. **The effect sliders use the fader knob.** `ToneSlider` (Clarity, Ambience, Surround Sound,
    Dynamic Boost, Bass Boost, and the Processing page's Volume leveling, Master gain, Filter Q,
    Balance) drew a pale cream dot with an accent halo. The handle is now the EQ fader's knob at a
    smaller scale: `KnobRadius` 9.5, black face gradient `#141418→#000000`, black 1.6 px ring, a
    drop shadow, and three grip lines in the theme accent (`#FFE2A6` shifted, 1.4 px, ±2.6 px apart).
    Because the round handle is much wider than the 4 px bar, the thumb now travels inside the bar's
    ends (`TrackLeft + KnobRadius … width − TrackLeft − TrackRightPad − KnobRadius`) and
    `SetFromPoint` maps clicks over that same inset range, so it never clips at 0 or max.
    Verified with 2× crops of the Effects column and the Processing column; installed DLL `e3c7c948…`
    matches. The grip lines are vertical (three lines at `knobX ± 2.6`, `knobY ± gripHalf`) rather
    than the faders' horizontal set, because this knob travels left to right; installed DLL after
    that change matches too.

44. **Header power switch.** A new `Controls/PowerButton` sits in the header between the tabs and the
    window buttons (32×32, 10 px gap): a dark disc with a thin bezel ring and a power glyph, drawn
    after `on off button.jpg` but *without* the brushed metal plate, and drawn rather than pasted so
    it stays crisp at 32 px and takes the palette — off is dark grey, on is the accent ring plus a
    soft glow, brighter on hover. Clicking it flips `AudioProcessor.Enabled` (the processor returns
    input untouched while false, so this is a real bypass) and the state is persisted as `Enabled` in
    `settings.json` (default true); `StartEngine` now seeds the processor from that switch instead of
    forcing true. Verified with 8× captures of both states in the pink theme; installed DLL hash
    matches the build.

45. **Retro palette (7th theme).** `Theme.Palettes` gains `{ Key = "retro", Name = "Retro", Hue = 140 }`,
    but unlike the six hue rotations it is built from the spectrum ladder's three colours —
    `#22D40F` green, `#FFD400` amber, `#FF2A14` red (the same constants `SpectrumView` uses for its
    retro bars). `Theme.Apply` overrides the resources for it: accent = green, accent-strong =
    amber, pale = `#E8F56A`, text = cream/olive, panels/lines = olive-black (`#050A02`, `#1B2610`,
    `#14200B`). `EmberGradient`, `WordmarkGradient`, `SliderGradient` and `GradientFor` return a
    green→amber→red `RetroGradient` for it, which is what the settings swatch shows, so the swatch
    button reads as the three bar colours. The drawn controls (faders, tone sliders, power button,
    spectrum) keep using `Theme.Shift`, i.e. the hue-140 green side of the family. Verified with
    screenshots of the Equalizer and Settings pages with the theme active; installed DLL matches.
    Follow-up: the power button, the effect sliders and the EQ fills were still hue-rotated greens,
    so `Theme` gained `Accent(orangeReference, retro)` (Shift normally, the flat `#22D40F` in retro)
    and the fills return a solid `RetroGreen` brush in that theme; the spectrum already used the
    ladder's own constants. All four green surfaces now match exactly. Then the effect/tone sliders
    (Clarity … Bass Boost, and the Processing page's four) were pulled to the ladder's amber
    `#FFD400` instead, with the unfilled track a dark amber `#3A3106` and the knob grip lines amber
    too, so they read as a second colour next to the green faders. The retro accent was also wrong:
    `Apply` passed the retro colours back through `Brush()`, which hue-rotates, so `#22D40F` came out
    blue (that was the blue outline on the preset/device combo). It uses a plain `Solid()` brush now,
    and the accent itself is the ladder's red `#FF2A14`, so hover/focus outlines are red; the accent
    shadow colour moved to the amber. The grip lines inside every round knob (effect sliders and the
    EQ faders, hovered and not) are the same ladder red `#FF2A14` in retro.

46. **The spectrum follows the theme; the click toggle is gone.** Clicking the visualiser used to flip
    `SpectrumView.Retro` and persist `RetroBars`. Since the Retro palette now carries those colours,
    the border no longer has `Cursor="Hand"` or a `MouseLeftButtonDown` handler, `Spectrum_Click` is
    deleted, `Settings.RetroBars` is removed, and `Spectrum.Retro` is seeded from `Theme.IsRetro` and
    re-set inside the `Theme.Changed` handler — so picking Retro in Settings switches the ladder on
    (and any other palette switches it off). Verified by launching with each theme: Retro draws the
    green/amber/red ladder, orange draws the orange palette. Installed DLL matches.

47. **The retro gradient ends on the ladder red.** `RetroGradient` (wordmark, tab pills, accent buttons,
    selected preset row, slider fills, theme swatch) had stops at 0 / 0.55 / 1, so the ramp was still
    passing through orange where the artwork ended. It is now green at 0, amber at 0.45, and **red from
    0.75 to 1**, so the last quarter is the flat `#FF2A14` — the logo's R, the selected tab and the
    preset row all finish on the bar red. Verified with the Presets page and a header crop in retro;
    installed DLL matches.

48. **The taskbar/tray mark uses the ladder in retro.** `AppIcon.Draw` (which feeds both the window
    icon and the `Shell_NotifyIcon` handle, rebuilt on every `Theme.Changed`) now picks a
    `RetroBarStops` ramp when `Theme.IsRetro`: red at the top of each bar, amber through the middle,
    green at the foot — the same banding as `SpectrumView`'s retro ladder — and the little floor line
    under the bars is the ladder green. Every other palette still uses the orange reference stops
    through `Themed()`. Verified by launching in retro and cropping the taskbar button at 4×; the
    tray icon shares the same Draw path. Note the `.ico` baked into the EXE by `Installer/make-icon.ps1`
    stays orange — it cannot follow the theme.

49. **Tabs light up on hover like the pickers do.** The `TabButton` template's `IsMouseOver` trigger
    only swapped the background for `ThemeHover`; it now also sets the 1 px border to
    `ThemeAccent` and adds a soft `DropShadowEffect` in `ThemeAccentColor` (blur 12, opacity 0.35),
    the same “lit edge” the preset/device combo shows. The `IsChecked` trigger still follows it, so
    the selected tab keeps its gradient pill. Verified by hovering a tab with a DPI-aware capture
    (the earlier hover shots missed because the PowerShell helper was DPI-virtualised); installed
    DLL matches.

50. **Neutral woven backdrop.** (Superseded by 51: the drawn weave was replaced with the real
    `background.jpg` texture.) `MainWindow.Resources` gained `UiBackdrop`, a `DrawingBrush` with
    `TileMode=Tile`, a 6×6 absolute viewport, a `#060606` base rect and two 45° hairlines in
    `#161616` — a fine carbon-style weave (the first pass used `#0D0D0F`/`#212127`, which read
    blue-ish because B was higher than R and G; both values are now equal-channel greys). It is used as the window `Background` and as the
    `FullLayout` border's background, so it shows through the header and the gaps between panels
    while the panels themselves stay `ThemePanel`. The two colours are literal on purpose: an earlier
    pass bound them to `ThemeBackdrop*` resources and the texture turned brown in orange and olive in
    retro — it must look the same in every palette. Verified by launching in retro and in orange and
    comparing crops of the empty header: identical weave, only the UI colours differ.

51. **Background is now the `background.jpg` texture.** `UiBackdrop` became an `ImageBrush` over
    `Assets/background.jpg` (`Stretch=UniformToFill`, centred) instead of the hand-drawn weave. The
    source JPG in the repo root is 3440×1440; it is resized once to 1720×720 (JPEG q92, ~160 KB — the
    window is 1180 wide, so that is 2× at 150% scaling) and checked in as a `<Resource>`, so it ships
    inside the DLL and still cannot change with the theme. It fills both the window background and
    the `FullLayout` border, exactly as the drawn version did.

52. **Panels are 85% opaque.** New `ThemePanelSoft` resource — `ThemePanel`'s colour with alpha `0xD9`
    (defined in `App.xaml` for design time and for both branches in `Theme.Apply`). Every card in
    `MainWindow.xaml` (tab pill container, visualiser, effects column, band-curve card, preset list,
    processing card, now-playing bar) now uses it, so the carbon texture reads faintly through them.
    The dropdown/popup and list-item templates in `App.xaml` keep solid `ThemePanel`, and so does the
    compact-bar meter. Note the effect is deliberately subtle — the panel is already almost black, so
    sampling shows the weave only as ±1–2 levels inside a card; lighten `ThemePanel` if it should be
    more obvious.

53. **Theme mark in the header.** A 34×34 `Image x:Name="HeaderLogo"` (high-quality scaling, not
    hit-testable) now sits just left of the wordmark `Viewbox` in the header `StackPanel`, and
    `ApplyThemeIcon` feeds it `AppIcon.CreateImageSource(64)` and the compact bar the same source
    (unchanged since item 139, when the header mark took the glass housing and the taskbar/tray kept
    the dark tile). One draw, one shape: the header and compact marks can never drift from each
    other, and both recolour on every `Theme.Changed`. Tabs and the window buttons still fit at 1180
    wide.

54. **PDF manual.** `Aviqualizer-Manual.pdf` (13 pages, A4 landscape) is at the repo root. Sources
    live in `manual/`: `manual.html` plus `manual/img/` (app captures at 1180×760, 560×360 gallery
    thumbs, and `cover.jpg` made from `landscape background.jpeg`). The pages are 1123×794 px divs
    with `@page { size: 297mm 210mm }`, printed with headless Chrome
    (`--headless=new --print-to-pdf --no-pdf-header-footer`); Chrome insists on an empty
    `--user-data-dir` per run or the screenshot silently lands nowhere. The manual covers the four
    tabs, routing, presets, processing, all seven themes with a Retro spread, tray/compact bar,
    troubleshooting, files/uninstall and licence; screenshots are the real app captured per palette
    by writing `settings.json` and driving the tabs through UI Automation.

55. **Setup got the mark and the themes.** The installer header now draws the same bars mark as the
    app header / taskbar / tray: `Installer/AviqualizerSetup/AppMark.cs` is a GDI+ port of
    `AppIcon.Draw` (same bar heights, same gradient stops, same retro ladder), placed 34 px at the
    left with the wordmark shifted 44 px right. The main menu also gained a **Theme** row of seven
    swatch pills (`ThemeSwatch.cs`) backed by `InstTheme.cs`, a System.Drawing port of
    `Theme.Palettes` / `Shift` / the retro family — so `AccentButton`, `AccentCheckBox`, the wordmark
    gradient and the mark all follow the picked palette, exactly like the app. `InstallForm`
    converted its colour constants to properties that read `InstTheme`, and rebuilds itself on
    `InstTheme.Changed` while carrying the folder, ticks, log and button state across. Deliberately
    **not** persisted: the swatch only re-colours setup, it does not write `settings.json`, so an
    update never changes the user's app theme. Verified by launching the built setup and clicking the
    retro and blue swatches (screenshots of all three states looked right).

56. **Setup swatch row cleaned up.** The row's label now reads **Installer theme** (it only recolours
    setup, so it no longer borrows the app's "Theme" wording); the swatches start at the measured
    label width + 14 px instead of a hard-coded 52, and stay on one line. The white square around a
    clicked swatch was two faults in `ThemeSwatch`: the base `Control` parked a dotted focus
    rectangle on the swatch after every click (fixed with `ControlStyles.Selectable = false` and
    `TabStop = false`), and the pill path was built on a `Width-1 × Height-1` box with a `Height/2`
    radius, which pushed the arc centres outside the rect and notched the corners — bounds are now
    `ClientRectangle` inset by the pen width with a radius of half the shorter side, so the active
    ring is a clean circle hugging the swatch. Verified by screenshot: clean circles at rest, and a
    circular ring on the blue swatch after clicking it with the pointer parked away.

57. **Preset list has no scrollbar.** `PresetList`'s template in `App.xaml` switched its inner
    `ScrollViewer` to `VerticalScrollBarVisibility="Hidden"` — the wheel still scrolls when custom
    presets push past the view, but the default white system bar (the only unstyled native control
    left in the window) is gone and the card reads as one surface. `PresetItem` also lost 1 px of
    padding and 1 px of bottom margin (`16,10` / `Margin 0,0,0,4`), so the eight built-in presets now
    fit the card at the default window size instead of overflowing by a few pixels and summoning the
    bar in the first place. Verified by screenshot of the installed app's Presets tab: no bar, all
    eight rows visible. Still default-styled (and still needed for their longer content): the
    Processing column and the Settings page scroll viewers.

58. **Manual re-shot and extended to 14 pages.** Every app capture in `manual/img/` was taken again
    from the installed build (7 × `eq-*`, `presets-*`, `processing-*`, `settings-orange`,
    `settings-retro`, and the 6 gallery thumbs re-derived from the new `eq-*` shots), so the Presets
    page now shows the card without the scrollbar. New **page 4 “The setup window”** (Chapter 1 ·
    continued) carries `installer-orange.png` and `installer-retro.png`, shot from the built setup at
    its native 660 × 592, plus a numbered walkthrough of the header mark, folder, checkboxes,
    **Installer theme** row, Install button and log; page 3 gained a short “The setup's own colour
    row” section and its tips row was tightened (margin 24→14, two paragraphs shortened) because the
    extra text pushed the cards off the page. Inserting the page shifted every later `data-page` and
    the table of contents by one (chapter numbers were kept by labelling the new page “Chapter 1 ·
    continued”, as the Retro page does). Verified by rendering the HTML and checking pages 3, 4, 7,
    10 and 11 for overflow; `Aviqualizer-Manual.pdf` is 14 pages A4 landscape, 3.94 MB.
    **Chrome headless gotcha:** in Chrome 158 `chrome.exe` returns exit 0 immediately and writes the
    PDF or PNG *a second or two later* — poll for the output file instead of `ls`-ing once, or a run
    looks silently broken.
59. **Manual copy pass and a portrait edition.** The red-marked revisions from the review are in:
    the cover title is now the app's own `Aviqualizer/Assets/av-wordmark.png` rendered plain white
    instead of typeset text; page 3's "Silent switches" block became a plain sentence ("The
    installation of the Audio Device will install and uninstall on the background") and the
    "Run at login" card no longer shows `--tray`; page 4's item 4 is only the seven-swatches
    sentence; the presets page lost its `presets.json` note; the Retro page lost the hex codes; the
    tray page lost both `settings.json` / `presets.json` mentions (and the "What is remembered"
    bullets now state the fact without naming files); the Files page's `%AppData%` bullet reads
    "Seven themes, power button and savable presets." and the backup card is gone, so that tips row
    is two cards; the troubleshooting row about the theme reset now says "Themes are fixed and
    cannot be changed." The landscape-only wording that repeated the deleted file paths (page 10's
    "saved to `%AppData%\Aviqualizer\settings.json`") was trimmed to match.
    `manual.html#portrait` re-flows the *same* source into A4 portrait: a head script swaps `@page`
    to 210 × 297 mm and sets `html.portrait`, whose rules stack the two-column spreads, keep the two
    setup shots side by side at 340 px, drop the themes gallery to two columns and the Retro cards to
    three, and tighten page 13's table. Those overrides need `!important` — several grids carry an
    inline `grid-template-columns`, which otherwise wins. Portrait still lands on 14 pages, so one
    table of contents serves both editions. Exports replace the old single file: repo root now has
    `Aviqualizer-Manual-Landscape.pdf` (3.94 MB) and `Aviqualizer-Manual-Portrait.pdf` (3.91 MB),
    both 14 pages, `/MediaBox` 841.92 × 594.96 and 594.96 × 841.92. Verified page by page in both
    builds with cropped screenshots of the rendered HTML.

60. **Compact bar slimmed down, and it remembers its spot.** The slim bar was 32 px tall, which sat
    proud of the title bar it gets parked on, and its now-playing column was a fixed 260 px, so
    long titles cut off early ("Desire (with Sam Smith) – Cedric Gervais Fes…"). `CompactHeight` is
    now **24**: the mark is 15 px, the spectrum box 16 px tall with `Padding="5,1"`, the transport
    buttons 21 × 18 with 9 px glyphs, the mark 18 px, and the whole strip's side margins are 6/4. The
    columns were re-cut — logo `Auto`, spectrum **`*`** with `MinWidth="200"`, now playing `Auto`
    capped at `MaxWidth="440"` with `TextTrimming`, then the volume slider and transport `Auto` — so a
    short title uses only its own width and the spectrum takes the slack, while a long one grows to
    440 px before it ellipsises. The track text has **20 px** of air on the left (was 12) and **28 px**
    on the right (was 8), 14 px before the slider and 8 px after the transport. Screenshotted at
    1180 × 24 while parked at 300,200: the first cut (spectrum fixed 200, track `*`) left ~600 px of
    dead space after the title, which is why the sizing went the other way round. The bar's volume handle is no longer the white glowing dot:
    `SliderThumb` in `App.xaml` is now the same black disc as the effect knobs — 15 px face with a
    `#141418`→black vertical gradient, `#040406` 1.6 px ring, black drop shadow and three 1.3 px
    amber grips (`ThemeAccentPale`), matching `ToneSlider`'s knob-and-grip look. Position now sticks:
    `Settings` gained `Compact`, `CompactLeft`, `CompactTop`; `RememberCompactSpot()` writes them on
    collapse, on every drag snap and on close, `SetCompact(true)` returns to that spot (clamped to the
    work area, falling back to the centred top edge the first time), and `Startup()` reopens the slim
    bar if that is how the app was left. Verified by restart: a clean start with `Compact: true`,
    `CompactLeft: 300`, `CompactTop: 200` put the bar at exactly 300,200 and left the file untouched;
    an install-time instance can land it elsewhere and re-save, so check that before blaming the
    restore. Rebuilt, reinstalled to `C:\Program Files\Aviqualizer`, tray instance relaunched with
    `--tray`.

61. **Compact bar: longer, untrimmed, themed edge, and the stereo ladders are back.** Four fixes, all
    visible in the slim bar:
    *(a) length* — the bar is now `expandedWidth + 160` (1340 at the default 1180 window) instead of
    exactly the window width, and the now-playing block is a fixed **470 px** column with
    `TextTrimming` gone and `ClipToBounds="True"`, so long titles are neither shortened nor allowed to
    run under the slider. Trade-off: past ~90 characters at 10 px the text clips at the column edge.
    *(b) outline* — `CompactLayout` had `Margin="1"`, which let the window's carbon backdrop show as a
    1 px dark frame outside the themed border, and that read as the black bar covering the outline.
    The margin is 0, so the `ThemeLine` stroke is the bar's outer edge. Verified by sampling
    `verify-compact.png`: all four edges and both corners read `#062C11`, and the pixels just outside
    are desktop grey, not black.
    *(c) meter* — `StereoMeterView` returned early on `h < 16`, and the slim bar's box (16 px tall minus
    1 px padding = 14) fell under it, so the bars vanished after the previous pass. The floor is now
    `h < 6`. The control was also rewritten to match the Equalizer page's visualiser: two horizontal
    **LED ladders** (one per channel) in three bands — theme accent → pale → near-white via
    `Theme.Shift`, or green/yellow/red in Retro — lit from the left to the level, dim past it, with one
    near-white segment marking the decaying peak. The segments are **sharp squares**, not pills: each
    block is as tall as its row and `DrawRectangle` is used with no corner radius, on a pitch of
    `rowHeight × 1.3` (a 30 % gap), the run centred in whatever width the border leaves over. The
    meter box is 18 px tall with `Padding="6,1"`, giving two ~6.7 px rows.     (The first cut drew rounded
    blocks and read as round dots; squares at the user's request.)
    *(e) drop-square colour* — the falling-edge square (the decaying peak marker) was drawn with
    `Lit[2]` unconditionally, so it was always the loud-end colour: red in Retro even while the bar was
    still green. Both the run and the marker now go through one `BandAt(index, steps)` helper, so the
    edge square matches the stretch it sits in — green while the bar is green, yellow once it reaches
    the middle band, red only at the loud end. Checked in **all seven palettes** with a captured sheet
    per theme (tone playing so the run was lit): orange, pink, blue, green, red and purple run accent →
    pale accent → near-white (their hue rotation of the orange reference), and the drop square is the
    same as the run it sits in; retro keeps green → yellow → red with the edge following. No palette
    needed a code change — the marker and the run share `BandAt`.
    *(f) single tail colour* — the unlit stretch used to cycle through the three band dims too, so past
    the level the squares went dark green → olive → brown. It is now one `Tail` brush per palette
    (`Theme.Shift(0x3A1B06)`, or `0x0A2E06` in Retro), so the tail is a flat dim band in every theme.
    Checked in Retro and Blue with a tone playing; the lit bands still change colour, the tail does not. Verified against the installed build in the Retro theme
    with a generated 900 Hz tone: lit run reads green in the low band and yellow past 60 %, with the
    edge matching (the tone still peaked around 70 % even at low amplitude, so the low-level green
    case rests on the shared `BandAt` logic rather than a screenshot).
    *(d) tray start no longer clobbers the spot* — launching with `--tray` never lays the window out,
    yet `RememberCompactSpot()` ran during the restore and saved the placeholder `Left`/`Top`
    (observed as `827,0`), which would then be the spot the bar came back to at logon. It now returns
    early unless `IsLoaded` and `ActualWidth > 1` and neither coordinate is NaN.
    Rebuilt, reinstalled, relaunched. Verified: a `--tray` start leaves `settings.json` untouched, and a
    visible start lands the bar at exactly 1340 × 24 at 300,200.

62. **Artist line matches the track title.** The artist `Run` carried its own smaller size in both
    places, so the two lines sat at different heights. `CompactArtistRun` lost `FontSize="9"` (it now
    inherits the bar's 10) and `NowArtistRun` lost `FontSize="11.5"` (inherits the footer's 12). The
    title keeps `SemiBold` and the artist stays in `ThemeTextSoft`, so they still read as two parts of
    one line. Confirmed on the installed build at 3x zoom in the slim bar.

63. **"Now playing" sits on the track's baseline.** The caption was its own `TextBlock` in a two-column
    grid next to the title/artist block, so the two were centred independently and the smaller 10 px
    caption never lined up with the 12 px track line. The inner grid is gone: the caption, title and
    artist are now runs in one `TextBlock`, which WPF lays out on a shared baseline, with the caption's
    12 px gap replaced by four NBSPs (`&#160;`). Caption keeps its 10 px size, `SemiBold` and
    `ThemeAccentStrong`; verified on the installed build with a 2x crop of the footer strip.

64. **Retro drops the gradients on the bar's volume and transport.** Both were riding `RetroGradient`
    (green → amber → red), which made the slider fill and the four transport pills ramp across colours.
    Retro now uses flat fills: `SliderFillGradient` becomes a solid `RetroYellow` brush and the transport
    pills get their own `TransportFill` resource — a solid `RetroRed` in retro, `EmberGradient()` in
    every hue theme (`Theme.Apply` writes both, so only retro changes). `TransportButton` in `App.xaml`
    now binds `Background="{DynamicResource TransportFill}"` instead of `EmberGradient`, which keeps
    the tabs, switches and switches' pills on the gradient. The slider's drop shadow still follows
    `ThemeAccentColor` (amber in retro), so the fill keeps a soft glow. Verified at 4x on the installed
    build in Retro: solid amber track, four solid red buttons.
    Follow-up: the pills sampled exactly `#FF2A14`, the same constant as the visualiser's red band, but
    read as orange because their `DropShadowEffect` halo was `ThemeAccentColor` — amber in retro — and
    the 16 px blur bled through the 3 px gaps between the 21 px buttons. The template now uses a
    `TransportGlowColor` resource: amber in the hue themes, `RetroRed` in retro. **Trap:**
    `DropShadowEffect.Color` needs a `Color`, not a `Brush` — pointing it at a `SolidColorBrush` resource
    throws `XamlParseException: '#FFFF2A14' is not a valid value for property 'Color'` at template load,
    which kills the app on startup (no window, `0xc000041d`/`0xe0434352` in the event log). Keep glow
    resources as `<Color>`/`Color`, and brush resources for `Background`.
    Then, by request, the pills went deeper than the ladder: `Theme.RetroDeepRed` = **#E00000** now feeds
    both `TransportFill` and `TransportGlowColor` in retro, while the meter and visualiser keep
    `RetroRed` #FF2A14. Compared side by side (visualiser under load, pills before/after) the #E00000
    pills read definitively red where #FF2A14 read orange-red — the trade-off is that they no longer
    match the bars' exact hue. Changing `Theme.RetroDeepRed` alone swings the pills back.

65. **Retro ladder restored in the compact meter, split 70 / 20 / 10.** Flattening the tail had left the
    slim bar's meter looking solid green: the level rarely passes the old 60 % boundary, and everything
    past the level was one dim colour, so the yellow and red zones were invisible. `StereoMeterView`
    now keeps a `BandedTail` flag — retro draws the three dim ladder colours (`Dim[0..2]`) past the
    level, so the green / yellow / red zones read even on a quiet bar, while the hue themes keep the
    single dim tail from the previous pass. Thresholds moved to `LowTop = 0.70` and `HighTop = 0.90`,
    giving green 70 %, yellow 20 %, red the last 10 %; measured on the installed build, red starts at
    87 % of the run (the 90 % boundary after segment rounding, ~66 segments across the box).

66. **Transport buttons light up on hover instead of gaining a white box, and lost their tooltips.**
    The white square was the hover trigger in the `TransportButton` template forcing
    `Bd.BorderBrush = ThemeTextBright` (the base border pointed at `ThemePale`, which is not defined
    anywhere, so the rim only existed on hover — hence a bare white outline). The border is gone
    (`BorderThickness="0"`) and hover/press now swap `Background` to a new `TransportFillLit` resource
    and deepen the glow (`BlurRadius` 24 then 30): retro jumps from `RetroDeepRed` #E00000 to
    `RetroRed` #FF2A14, so the pill visibly lights up; hue themes keep their ember gradient and get the
    stronger halo. Tooltips: the four buttons carried `ToolTip="Previous|Play|Stop|Next"`, and after
    deleting those WPF fell back to the bar's inherited `ToolTip="Drag to move, double-click to expand"`
    — which is why a hint still popped up under the cursor. The transport `StackPanel` now sets
    `ToolTipService.IsEnabled="False"`, which covers the whole cluster. Verified by hovering the pause
    button: no outline, no tip, and a fill sample along the button band reads #E00000 everywhere except
    #FF2A14 on the hovered pill.
    Follow-up: a tip still appeared, from two sources the first pass missed. (1) The bar's own
    `ToolTip="Drag to move, double-click to expand"` on `CompactBar`. (2) `UpdatePlayGlyph` set
    `CompactPlayButton.ToolTip = playing ? "Pause" : "Play"` in code, which a parent's
    `ToolTipService.IsEnabled="False"` does not suppress. Both removed, along with the volume slider's
    `ToolTip = VolumeText(...)` in `CompactVolume_Changed` / `SyncCompactVolume`, so the slim bar now
    has no tooltips at all. Verified by hovering five spots (bar middle, play, stop, volume slider,
    next) with a 2.3 s settle: no popup anywhere.

67. **The bar's volume fill switches colour by level, one flat colour at a time: green to 70 %,
    yellow from 71 to 90 %, red above 90 %.** The fill Border's `Background` binds to its Slider's
    `Foreground` (`SliderFill` in `App.xaml`), and `UpdateVolumeColour()` sets that to a frozen
    `SolidColorBrush` picked by band — called from `SyncCompactVolume`, `CompactVolume_Changed` and the
    `Theme.Changed` handler. Colours come from the new `Theme.BandColor(band)` helper (retro green /
    yellow / red, hue themes accent / pale / near-white), shared with the meter.
    First attempt was a three-stop gradient so the filled part itself showed the ramp; that is *not*
    wanted — at 100 % it read as a tri-colour bar. The fill is deliberately a single colour now.
    **Trap:** `GradientStop.Offset` is always a 0-1 fraction (pixel offsets silently clamp to 1 and the
    whole fill takes the first stop), and **for screen-testing**: the knob travels 86 px in a 104 px
    track, so clicking at 80 % of the slider's *width* lands near 96 % of its *value* — aim with
    `9 + value * 86`. Verified at 45 % (all #22D40F), 78 % (all #FFD400), 92 % (all #FF2A14). The test
    clicks leave Windows volume where the last one put it.

68. **The bar's content was running into Windows 11's rounded window corners; it now sits inside them.**
    The outer `Border` is deliberately margin 0 with a 1 px `ThemeLine` edge, but the inner `CompactBar`
    grid used `Margin="6,0,4,0"` — 4 px on the right, less than the ~8 px DWM corner radius, so the
    transport cluster was clipped by the frame. Changed to `8,0,8,0`; with the border and the transport
    stack's own 8 px margin the buttons now end ~16 px in, and the logo starts a matching distance from
    the left. Window width is untouched (the `*` spectrum column absorbs the 6 px).
    Second pass, after the content still read as touching the frame: the 18 px controls had only 2 px of
    black above and below the 1 px `ThemeLine` edge and their glow bled over it. Growing the bar to 26
    was **wrong** — the strip has to match the Windows caption-bar height it is docked against, and 26
    made it overhang. Final numbers: `CompactHeight` **24** (unchanged), grid `Margin="8,1,8,1"`, and
    the controls trimmed 18 → **16 px** (logo, spectrum panel, volume slider, all four transport
    buttons), so 16 + 2 margins + 2 border = 24 exactly, with 3 px of clearance inside the frame line
    top, bottom and both ends. The app calls `SetWindowRounding(false)` in compact mode, so DWM's rounded
    corners are *not* what clips the ends — it was purely spacing. Verified on the live bar: 1340x24 at
    1934,0, frame line alone on rows 0 and 23, transport fill on rows 4-19. Note the buttons' drop-shadow
    glow still tints the 3 px margins around them (that is the blur, not the fill).

69. **The volume knob was left oversized after the controls shrank to 16 px.** `SliderThumb` hard-coded an
    18x18 grid with a 15 px disc, so once `CompactVolume` became 16 px tall the thumb was taller than the
    track that hosts it: it spilled a pixel above and below the slider and read as "not in line" with the
    spectrum panel and the transport buttons. Trimmed to a 16x16 grid with a 13 px disc and 5.8 px grips,
    which is exactly the slider's own height, so the knob centres on the 7 px fill again. Only
    `CompactVolume` uses `GlowSlider`, so nothing else in the app is affected.
    Scaling check: the process reports **96 dpi / system DPI aware** (`GetDpiForWindow` +
    `GetProcessDpiAwareness`), and every compact metric is in DIPs — 24 tall bar, 16 px controls, 8 px
    margins, DIP font sizes — so the bar keeps the same proportion against the Windows caption strip at
    125 % or 150 %. A live 125 % run was not possible here: the machine is at 100 % and changing display
    scaling needs a sign-out. Caveat worth knowing: as a *system* DPI aware app, WPF re-renders only at
    the DPI it started with, so moving to a differently-scaled monitor blurs until restart; a
    PerMonitorV2 manifest would fix that if it ever matters.

70. **The bar's outer 1 px outline was sitting on top of the Windows fence; the strip is now 23 px.**
    `CompactHeight` 24 → **23**, so the `ThemeLine` edge lands one pixel inside the frame instead of
    overlapping it. Because 23 px minus the 1 px border top and bottom leaves an odd 21 px, the controls
    were put back to **17 px** (logo, spectrum panel, volume slider, all four transport buttons) and the
    grid went to `Margin="8,0,8,0"` — 17 + 2 margins + 2 border = 21, i.e. **2 px of black above and
    below on every side with no half-pixel rounding**. `UseLayoutRounding="True"` on `CompactLayout`
    keeps the 1 px edge on whole pixels. The volume knob dropped to a 15x15 grid (13 px disc unchanged)
    so it centres inside the 17 px slider without a half-pixel offset. Verified on the live bar: 1340x23
    at 1931,0, frame line on rows 0 and 22, panel border on rows 3 and 19, pure black on 1-2 and 20-21.

71. **The meter panel's outline had rounded ends; it now ends square on both sides.** The `Border`
    around `CompactMeter` was `CornerRadius="4"`, so the 4 px arc curved in over the first and last LED
    segments and read as the outline being eaten at the ends. `CornerRadius="0"` gives a straight
    vertical edge that runs the full 17 px height, matching the bar's own frame, with the segments still
    inset by the panel's 6 px padding. Verified at 10x on both ends (panel spans x 39-591, rows 3-19):
    a clean straight edge left and right, segments clear of it.

72. **The transport pills are gone: the four glyphs are now the buttons, painted in the theme accent.**
    `TransportButton` lost its filled `Border`, its glow and the hover fill swap; the template is just a
    transparent `Border` + `ContentPresenter`, so the 21x17 hit area stays but nothing is drawn behind
    the symbol. The glyphs already bound `Fill` to the Button's `Foreground`, so the colour is driven
    entirely by that: `ThemeAccent` normally, `ThemeAccentStrong` on hover, `ThemeAccentPale` on press.
    Removed as now-dead: the `TransportFill` / `TransportFillLit` / `TransportGlowColor` resources in
    `App.xaml` + `Theme.Apply`, and `Theme.RetroDeepRed` (its only job was the retro pill).
    **Trap:** the hover/press triggers must live in `Style.Triggers`, *not* `ControlTemplate.Triggers`.
    As template triggers, `Value="{DynamicResource ThemeAccentStrong}"` silently failed to resolve and
    the glyph kept its base colour — no error, hover just did nothing (a literal `#FF00FF` in the same
    trigger did apply, which is how the template-vs-style difference was pinned down). Verified by
    probing the pause glyph: #FF8A22 at rest, #FFC46A under the cursor.

73. **The transport symbols now light up in their own colour, whatever the theme.** `ThemeAccentStrong`
    was the wrong resource for the hover state: in retro the accent is red while its "strong" sibling is
    the ladder's yellow, so a red symbol jumped to yellow on hover. `Theme.Apply` now derives three
    things from the symbol colour itself (retro red, otherwise `Shift(#FF8A22)`, i.e. exactly what
    `ThemeAccent` holds): `ThemeAccentGlowColor` (a `Color`, for the halo), `ThemeAccentHover` and
    `ThemeAccentPress`, the last two being that colour mixed towards white by 24 % and 44 % via a new
    `Theme.Lighten`. The hover/press triggers swap the glyph tint *and* add a `DropShadowEffect` in
    `ThemeAccentGlowColor`, so a red theme glows red and an orange theme glows orange. Verified by
    hovering the pause glyph in both themes: orange #FF8A22 with an orange halo, retro red with a red
    halo. (The trigger still has to sit in `Style.Triggers`, see item 72.)

74. **The stop glyph was a rounded block; it is a plain square now.** `IconStop` was a
    `RectangleGeometry` with `RadiusX/Y="2.6"`, left over from the era of rounded pills. Zeroed, so the
    stop symbol reads as the square it is; the icon is still 9x9 with `Stretch="Uniform"`.

75. **The slim bar's outline is neutral in retro instead of green.** The outer border drew `ThemeLine`,
    which retro sets to `#1B2610` (a dark green) — against a black-and-red strip that read as a green
    frame. There is now a `CompactFrame` brush: retro gets `#1E1E1E` (dark, a shade above pure black,
    no hue at all), every other theme keeps `ThemeLine` so the warm outline is unchanged. Only the
    window's own 1 px edge changed; the meter panel's inner housing still uses `ThemeLine` and is
    still green in retro. Sampled the live bar in retro: top, bottom, left and right edges all
    `#1E1E1E` with `#000000` just inside.

76. **Darker frame, and the meter housing joins it.** `CompactFrame` dropped from `#1E1E1E` to
    `#141414` (almost black, just visible against the `#000000` inside), and the meter panel's own
    `BorderBrush` switched from `ThemeLine` to `CompactFrame`, so in retro the housing around the
    ladders is dark neutral instead of `#1B2610` green. Outside retro `CompactFrame` still resolves to
    `ThemeLine`, so nothing changed there. Verified on the live bar in retro: all four window edges
    `#141414`, and a 6x zoom shows the panel housing dark with green only in the ladder cells.

77. **The empty half of the volume track is neutral too in retro.** The `GlowSlider` track border drew
    `ThemeHover` (`#14200B`, dark green in retro) with a `ThemeLine` ring, so once the yellow fill stopped
    short the rest of the track was a green block. A new `SliderTrack` brush now paints it: retro gets
    `#141414`, every other theme gets `ThemeHover` as before, and the ring switched to `CompactFrame`
    (identical to `ThemeLine` outside retro). Applies to every `GlowSlider`, so the full window's effect
    sliders match. Verified in retro: the track right of the thumb reads `#141414` with a 4x zoom
    showing a dark neutral remainder behind the yellow fill.

78. **Manual re-shot with live meters, a compact mini-player page, and the portrait edition dropped.**
    Every app capture was taken again from the installed build *while music was playing* ("Shined On
    Me", then "Tantalizing"): 7 × `eq-*`, `presets-orange`, `processing-orange`, `settings-orange`,
    `settings-retro`, the 6 gallery thumbs re-derived from the new `eq-*` shots at 560 px, and two new
    strips for the bar. The capture harness expands the bar by double-clicking it, selects tabs through
    UI Automation (the tab `RadioButton`s expose a clickable point), and for each shot grabs six or
    eight frames 200 ms apart and keeps the frame with the most lit pixels — otherwise the spectrum is
    a frozen snapshot of whatever instant the click landed on. It also re-writes the theme in
    `settings.json` and restarts between palettes, then leaves the app in orange, compact, at its old
    spot. `manual/img/compact-orange.png` and `compact-retro.png` are the real 1340 × 23 strip (the
    bars are live there too), with `compact-*-zoom.png` a 3x nearest-neighbour crop of the last 440 px
    so the slider and glyphs are legible in print. New **page 13 “The compact mini-player”** (Chapter 8
    · continued) carries both strips at full measure plus the two zooms and three cards; troubleshooting
    and files moved to 14 and 15 and the contents list gained the row. Page 12 lost “compact bar” from
    its title and now points at page 13. The volume text was corrected: the bar's slider moves the
    **Windows volume** of the default output, not Master gain.
    The **portrait edition is gone**: `Aviqualizer-Manual-Portrait.pdf` deleted, the `html.portrait`
    rules and the `#portrait` head script removed from `manual.html`. `Aviqualizer-Manual-Landscape.pdf`
    is 15 pages A4 landscape, 4.05 MB, printed the same way (headless Chrome, `--print-to-pdf`,
    `--no-pdf-header-footer`, empty `--user-data-dir`). Checked pages 2, 12, 13 and 14 as crops of a
    full-height `--screenshot` render: contents list fits, strips sit inside the measure, no overflow.

79. **Switching the Windows default between the cable and the speakers no longer stops the equaliser.**
    The 1 s default-device watcher called `RefreshDevices()` for any change, which restarted the
    engine. Picking EDIFIER while Windows was on the cable made `Start` capture EDIFIER and render to
    EDIFIER, so the same-device guard refused and `StartEngine` ran `_timer.Stop()` — which also ended
    the watcher. Switching back to the cable was then never noticed: the app stayed off with "would be
    playing into the device it captures" until a device was re-picked in the app. `OnTick` now hands
    the change to `FollowDefaultDevice`: back on a cable it refreshes and, when the app was not routing,
    adopts the route; off the cable for a physical device it keeps the running cable loopback and the
    chosen output (silence) and shows "Windows is playing to X directly; pick the cable to route
    through the equaliser again". A failed `StartEngine` keeps the tick timer running instead of
    stopping it, so the watcher can bring the engine back. New helpers `AudioEngine.IsCableRender` /
    `GetRenderName`. Verified with a harness that sets the default through `IPolicyConfig` and meters
    the EDIFIER loopback while a 440 Hz tone plays into the cable: baseline peak 0.9661, after
    cable → EDIFIER → cable 0.9661 and no error line (before the fix the same round trip left peak
    0.0000 and the "Could not start audio" line, and the EDIFIER step already showed the error).
    Same result from the installed copy; `Aviqualizer.dll` hash `67837576…` matches the build.

80. **The extra "Luidsprekers (VB-Audio Virtual Cable)" playback endpoint is hidden.**
    A driver reinstall had left two render endpoints on the one `ROOT\MEDIA\0000` cable device (the
    renamed "Aviqualizer" one and a leftover "Luidsprekers" one, both active, sharing the single
    `CABLE Output`). `pnputil /remove-device` on the leftover succeeds but the audio service recreates
    the node on its next start; `IPolicyConfig::SetEndpointVisibility(id, false)` — the flag
    `SetupEngine.DisableWideEndpoints` uses for the 16ch side — holds across `AudioEndpointBuilder`
    restarts. It is hidden now, so the Windows flyout and the app see one cable playback endpoint.
    Only a driver uninstall + reboot + reinstall drops the registration itself; if it returns, note the
    installer's rename still touches only the first cable endpoint it finds.

81. **The upper half of every EQ fader is an unlit copy of the lit fill, not a ticked channel.**
    Above the knob the capsule showed the dark channel with the fine tick ruler; the request was for
    it to read like the fill below the knob, only unlit, so dragging just moves the boundary.
    `EqGraph` now paints the whole inside with `FaderFillDim` (the fill's hue at alpha `0x3C` over
    the dark channel — `Shift(#FF8A22)` in the palettes, the ladder green in retro) and the lit
    `FaderFill` over it from the knob down, both at the full inside width with the capsule's radius
    under one clip, so the top and bottom caps match. The tick ruler and `TickPen` are gone.
    Verified with a `PrintWindow` capture of the Equaliser page in the retro palette (bands
    +2/+1/0): one continuous capsule per band, dim green above the knob, bright green below.

82. **The gain readout moved into the knob, where the grip lines were.** The floating `+2` / `0`
    above each fader is gone; `DrawFader` now draws `FormatGain(gain)` centred in the black knob
    (SemiBold Oxanium, size `knobRadius * 0.68` shrunk a little for three characters, clamped
    7.5–11.5) after the knob face. The three grip lines and their pens are removed. The number is
    dim at rest (`GainTextDim`, the fill colour at alpha `0x78`) and lights to the fill's own colour
    (`GainTextLit`: the ladder green in retro, `Shift(#FF8A22)` elsewhere) while the band is hovered
    or dragged, so it matches the lit half of the fader. Verified with 4× nearest-neighbour crops of
    the first band in the retro palette, idle vs hovered: same position, dim green → bright green,
    no clipping inside the knob for `+2`. Lower bands (`+1`, `0`) match.

83. **The fader housing sits deeper: black rim and an inner shadow at the top.** The capsule read as a
    raised tube because its outline was `#050508` over a `#18181C → #08080B` housing. The pen is now
    pure black at 2.4 px and the housing gradient dropped to `#101014 → #050507`, so the rim separates
    from the panel; a new `FaderTopShade` (black at alpha `0x66` → transparent, drawn clipped inside
    the capsule over the top 22 px after both fills) darkens the lip the way a groove would. Verified
    with a `PrintWindow` crop of the Equaliser page and a 5× nearest-neighbour zoom of the first band:
    black edge all round, the dim fill fading out of shadow at the top, the bright fill unchanged
    below the knob.

84. **A faint lit lip under each fader seats it deeper in the panel.** With only the black rim and
    the top shadow, the bottom edge still met the surface flat. `DrawFader` now strokes a 1 px
    rounded outline 1 px outside the housing with `FaderLip`, a gradient pen in `#E4E4EC` that is
    fully transparent down to 90 % of the height and `0x30` from 96.5 %, so the light gathers around
    the bottom curve and fades up the straight sides without the cut ends a clipped ring left.
    Verified with a 5× nearest-neighbour zoom of the first band's foot in the orange palette: a soft
    grey lip under the black rim, bright fill and rim unchanged.

85. **The lip wraps the whole fader housing, not just the foot.** 84's gradient pen became a solid
    1 px `#E4E4EC` ring, still stroked 1 px outside the black rim, so every capsule now carries the
    lit edge up both sides and around the top as well as the bottom. Nothing else moved. Because a
    full ring reads stronger than the bottom-only arc did, the alpha was then toned from `0x30` to
    `0x26` so it stays a hint rather than a bezel. Verified with 5× nearest-neighbour zooms of the
    top and bottom of the first band in the orange palette: a continuous, subtle grey lip around the
    outline, black rim inside it, fills and knob unchanged.

86. **The hover/selection pill hugs the fader instead of filling the whole band slot.** `OnRender`
    drew it `slot - 2` wide (~112 px of a 114 px slot). It is now the housing plus a 4 px halo:
    `trackWidth + 8` wide, `top - 4 … bottom + 4`, radius `trackWidth * 0.32 + 4`, centred on the
    capsule, and the tint went from alpha `0x0C` to `0x12` so the glow still reads at the smaller
    size. Verified by hovering the first band on the Equaliser page and comparing `PrintWindow`
    crops with the cursor parked away: a tight glow around that fader only, other bands clean.

87. **The frequency label lights in the fill colour on hover.** It drew `ValueBrush` (near-white
    `Shift(#FFF6E6)`) when the band was active; it now uses the same `GainTextLit` as the in-knob
    readout — the ladder green in retro, `Shift(#FF8A22)` in the palettes — so the Hz label and the
    gain number light together and match the lit half of the fader. `ValueBrush` was then unused and
    removed. Verified with a hover capture of the first band and a 4× zoom of the label strip:
    `63 Hz` in the theme colour, the other labels still muted.

88. **Double-click the visualiser to spread it over the lower half.** The Equalizer page's spectrum
    card is now `SpectrumPanel` and handles `MouseLeftButtonDown`; on `ClickCount == 2` it calls
    `SetSpectrumExpanded`, which sets `Grid.SetRowSpan(SpectrumPanel, 2)` and collapses the effects
    + fader row (`EqLower`, newly named). A second double-click restores span 1 and the row's
    visibility. `SpectrumView` is `IsHitTestVisible="False"` so the border always receives the click.
    Nothing else changed, so deleting the handler plus the two names and row-span call reverts it.
    Verified by driving real double-clicks with `mouse_event` over the bars: normal → full-height
    24-column spectrum with effects and faders gone; second double-click → back to the starting
    frame (only the now-playing time differs).

89. **Expanding the spectrum keeps the LED block size instead of stretching it.** `SpectrumView`
    derived the block height from the panel (`steps = clamp(h / 10.5, 6, 10)`), so the expanded
    ~480 px panel gave ~45 px blocks that read as tall squares. Blocks are now fixed at the compact
    viewer's metrics (`BlockHeight 7.2`, `BlockGap 4.5`) and the ladder gains rows instead:
    `steps = clamp(round((h + gap) / (block + gap)), 6, 64)` — 10 steps at 112 px, ~42 at 480 px,
    with the same 72 %-of-slot bar width, corner radius and colour bands. Normal and expanded
    captures show identical wide, short blocks at both sizes, only more rows when expanded.

90. **Expanding and collapsing animate instead of jumping.** `SetSpectrumExpanded` now animates the
    card's real `Height` (100 px → page bottom, 260 ms `CubicEase` `EaseInOut`), so `SpectrumView`
    re-renders the ladder every frame at the current block size, and fades `EqLower` out/in
    (180 ms / 220 ms) so the effects and faders don't flash while the card grows over them. A
    `_spectrumAnimation` token lets a quick second double-click cancel the running animation; the
    completed callback settles `Height`, `EqLower.Visibility` and the z-order. `SpectrumPanel` now
    carries `Grid.RowSpan="2"` permanently — its height still keeps it inside row 1 when collapsed —
    because WPF layout-clips a child to its slot: with a one-row span the height animated to the page
    bottom but only the top 100 px was drawn. Verified with real double-clicks: a frame ~110 ms in
    shows the card part-grown, the settled frame fills the page, and collapsing returns the exact
    starting frame.

91. **A lagging cap block trails each falling bar.** The bar itself still follows the audio
    (`lit = round(value * steps)`), but each column keeps a cap (`_cap`, `_wait`) that rides up with
    the bar, waits `CapHoldTicks` (3 × 40 ms ≈ 120 ms) when the level falls, then peels off one block
    every `CapDropTicks` (1 × 40 ms ≈ 40 ms) until it meets the bar again. `OnRender` lights
    `s < lit || (cap > lit && s == cap)`, so the cap is a single lit block separated from the stack
    by the unlit rows, coloured by the band of the row it is passing through. `SyncSteps` rescales
    bar and cap when the ladder gains/loses rows, so expanding keeps the cap at the same height.
    First attempt (dropping the whole bar one block per tick) was rejected: the cap is what should
    lag, not the bar. Verified with music playing and a 2× zoom of the strip: single lit blocks sit
    above the stacks, detached by unlit rows, and step down over successive frames.

92. **Spectrum LED blocks are square.** `OnRender` draws each block with `dc.DrawRectangle` instead of
    `DrawRoundedRectangle` (the `corner` radius and its `Math.Min(stepHeight * 0.26, 2.4)` calc are
    gone). Verified with a 4× nearest-neighbour zoom of the strip: all four corners are sharp at both
    compact and expanded block sizes.

93. **The retro palette shows a red power switch when off.** `PowerButton.RebuildBrushes` now picks
    the off ring/glyph per palette: `Theme.RetroRed` (`#FF2A14`, hover `#FF6B57`) in retro, the old
    greys (`#323238` ring, `#4A4A52` hover, `#4E4E56` glyph) in every hue theme. The on state is
    untouched (retro green with bloom). Verified by patching `%APPDATA%\Aviqualizer\settings.json`
    to retro/off, retro/on and orange/off and reading the header: red ring + glyph, green ring +
    glyph with glow, grey ring + glyph. The original settings file was restored afterwards.

94. **The retro palette's faders are red.** `EqGraph`'s retro accents now use `Theme.RetroRed`
    instead of `Theme.RetroGreen`: the lit fill (`CreateFaderFill`), the dim upper fill
    (`CreateFaderFillDim`, 0x3C alpha over the dark channel), the in-knob gain text and active Hz
    label (`fillColour`), and the tight hover glow (`HoverColumn`, 0x12 alpha) so the hover tint no
    longer stays green. The spectrum ladder, power switch and title keep their own colours; hue
    palettes are untouched. Verified by launching a local build with `Theme: retro` patched into
    `settings.json` and a full-window capture: lit and unlit halves, knob readout and labels all red.
    The settings file was restored afterwards.

95. **The retro effect sliders are green.** `ToneSlider` used the ladder's amber for the fill and the
    retro red for the knob grips. In retro the fill is now `Theme.RetroGreen`, the knob grips use
    the same green (`Theme.Accent(..., Theme.RetroGreen)`), and the unfilled track is the ladder's
    dark green `#0A2E06` instead of dark amber, so all three belong together. Hue palettes keep
    their gradient fill and coloured grips. Verified with a 2× capture of the Effects panel in a
    retro build: filled and unfilled track, grips and readouts all read green.

96. **The retro Hz labels are red too.** The idle labels used `MutedBrush`, a hue-shifted warm grey
    that came out green in retro while only the active label turned red. In retro `MutedBrush` is now
    `Color.FromArgb(0xB0, 0xFF, 0x2A, 0x14)` (dim retro red), so idle labels are dim red and the
    hovered/dragged one stays the bright `GainTextLit` red; hue palettes keep the warm grey. Verified
    with a 2× capture of the label row in a retro build: all ten labels red, no green left.

97. **The fader capsules are square-ended.** `EqGraph.DrawFader` now draws the housing and the light
    lip with `DrawRectangle`, the inner channel with `DrawRectangle`, and clips the lit/dim fill with
    a plain `RectangleGeometry`, so the capsule and its fill have flat top and bottom edges instead
    of a `trackWidth * 0.32` radius. The hover glow is a plain rectangle too. The grip knob is still
    a circle. Verified with a 3× capture of three faders in retro: square top, square foot, fill
    flush to the housing; `radius` is no longer used in the method.

98. **Retro faders get 1 px tone lines for a 3D column.** `DrawFader` paints three 1 px vertical lines
    on each side of the lit fill — the edge columns themselves carry the tone (`fillX + 0/1/2` and
    mirrored `fillX + width - 1 - i`) so no bright sliver sits outside the lines, running from the
    fill top to the foot. They are mixes of `Theme.RetroRed` towards `#3A0402` at 22 %, 42 % and 62 %, so the line
    nearest the rim is darkest and they lighten towards the centre, staying inside the red hue. The
    brushes are built once in `RebuildBrushes` (`FaderTone`, empty for hue palettes) and drawn inside
    a `GuidelineSet` so the 1 px lines stay crisp instead of blurring, and inside the existing fill
    clip so they never leave the column. Verified with a 4× capture of two red faders: dark rim line,
    lighter inward lines, bright centre.

99. **The tone lines now run in every palette.** `FaderTone` is built from the palette accent
    (`fillColour`) instead of hard-coded reds: the shade is that accent at 22 % brightness (retro
    red gives `#380904`, almost the old `#3A0402`), mixed 62/42/22 % into the fill colour. The
    drawing path is palette-agnostic, so orange, blue, green, red and purple faders get the same
    three 1 px lines per side. Verified with an 8× capture of a blue fader: dark blue rim columns,
    two lighter inner lines, bright centre. Settings restored (the file was on orange at the time).

100. **Retro wordmark uses three solid blocks instead of a ramp.** `Theme.WordmarkGradient` returns
    `WordmarkSolid()` in retro: a horizontal gradient with hard stops, green `AVIQ`, yellow `UALI`,
    red `ZER`. The split points come from the mask itself (`Assets/av-wordmark.png`, 1720x240): the
    letters sit at x 3-1716, the Q/U gap is centred at 703 and the I/Z gap at 1236, i.e. 0.4087 and
    0.7186 of the width. The rectangle is filled through that mask, so the stops land in the letter
    gaps and each group is one flat retro colour; the other palettes keep the diagonal ramp.
    Verified with a 4× header capture in retro: AVIQ green, UALI yellow, ZER red, no fade.

101. **The unlit half of every fader is black.** `FaderFillDim` used to be the theme accent at 0x3C
    alpha (dark red/brown in retro), so above the knob read as a dim coloured glow. It is now the
    same brush as `FaderChannel` (`#050507`), and `CreateFaderFillDim` was deleted, so the part of
    the capsule above the knob is simply off in every palette. Verified with a 4× capture of a retro
    fader: black column above the knob, red below, no brown tint left.

102. **Manual: live captures and the expandable spectrum page.** `manual/img/eq-orange.png` and
    `eq-retro.png` were re-shot from the installed app while a real track was playing (`Don't Worry
    About Tomorrow · Housenick`, footer time ticking), so the ladder, the falling caps and the black
    upper half of the faders are all live. New `manual/img/spectrum-expanded.png` shows a
    double-clicked visualiser filling the page. The manual gained page 7 *The live spectrum*
    (expanded capture + how the double-click, the fixed block size and the lagging caps work), all
    later `data-page` numbers and the TOC shifted by one (now 16 pages), and the Retro page's text
    was brought up to date: red faders with a black unlit half, green effect sliders, the solid
    three-block wordmark and the red switch when off. `Aviqualizer-Manual-Landscape.pdf` reprinted
    with headless Chrome, 16 pages. Capture aids (synthesised WAV, hotkey/screenshot scripts) were
    deleted afterwards.

103. **Lyric panel in the now playing bar.** Double-clicking the bar (`NowBar_MouseLeftButtonDown`)
     toggles `LyricsPanel`: an opaque overlay (`ThemePanel`, *not* the translucent `ThemePanelSoft`,
     which let the page ghost through) in `BodyGrid` spanning rows 0-1, bottom-aligned, its height
     animated 0 → `EqLower.ActualHeight` (~472 px) so the visualiser and preset row stay visible.
     `Lyrics.cs` fetches from LRCLIB: `/api/get` with title/artist/duration, trying cleaned title
     variants ("Artist - Song", video brackets, feat.), then `/api/search` filtered to ±6 s. Every
     answer — including "no match" and "instrumental" — is cached as JSON in
     `%AppData%\Aviqualizer\lyrics\<hash>.json`, so a track is asked for once ever. Lines are fixed
     30 px `TextBlock`s in `LyricsStack`; `CompositionTarget.Rendering` binary-searches the current
     line and only touches the UI when the index changes; `[`/`]` shift by 50 ms
     (`Settings.LyricsOffsetMs`), Esc collapses. Verified on the installed build (hash
     `7493fc1d…`): at 0:12 nothing lit, at 0:24 line 1 lit in the accent colour and bold.
     Found on the way: Opera reports `Playing` while its SMTC position stays frozen at 4 ms for six
     seconds, so `ApplyNowPlaying` now re-anchors only when the raw position *changed* and differs
     from the local clock by >1.5 s. `_trackStamp` is gone; `_trackWatch` (Stopwatch) drives
     `TrackPosition()`, which the footer clock and the lyrics share.

104. **Lyric panel: one card with the bar, gap under the spectrum, bigger centred text.**
     `LyricsPanel` keeps the opaque `ThemePanel` fill but now carries `Margin="0,0,0,-10"` (the
     value of `NowBar.Margin.Top`) so its lower edge lands on the bar's top edge: no 10 px strip of
     page between them any more. Both meeting edges drop their border (`BorderThickness="1,1,1,0"`
     on the panel; `SetLyricsOpen` sets the bar to `1,0,1,1`) and square their touching corners (panel
     `12,12,0,0`, bar `0,0,10,10` while open, back to a uniform 10 and a 1 px border on close), so the
     two read as a single card with no seam. Height now comes from
     `EqLower.ActualHeight + EqLower.Margin.Top + NowBar.Margin.Top - LyricPanelGap` (10 px constant),
     which puts a 10 px gap under the spectrum card; `full` is `BodyGrid.ActualHeight - NowBar.Height`
     because the panel reaches the bar's top instead of stopping short of it. The `Lyrics` / `LRCLIB`
     header row is gone — the offset readout moved into the foot hint row (`LyricsHint`). Lines are
     `TextAlignment.Center`, 14 px (17.5 bold for the current one); the recentring maths is unchanged,
     so the sung line sits in the middle of the panel. Gotcha: `Thickness` order is left, top, right,
     bottom — `new Thickness(0,1,1,1)` on the bar leaves its top border on and drops the left one,
     which is exactly the 1 px green seam the first capture showed. Verified on the installed build
     (hash `4bad9ff2…`): backdrop gap y 226-235, panel 237-707, bar from 708 with no line between.

105. **Lyrics get a symbol button; hint line and timing nudge removed.** The foot row of
     `LyricsPanel` (`LyricsHint`) and its `Grid.RowDefinitions` are gone, so `LyricsViewport` is the
     panel's only child and fills it; `SetLyricsState`/`_lyricsStateText` went with it, as did the
     `[`/`]` handler in `MainWindow_PreviewKeyDown` (now Esc-only) and `Settings.LyricsOffsetMs`
     (dropped from the JSON class, and from `Lyrics_Render`, which uses `TrackPosition()` directly).
     The panel is now opened and closed by `LyricsToggle`, a `TransportButton` at the end of
     `NowBar` (new fourth `Auto` column after `NowTime`, 24×22, `Click="LyricsToggle_Click"` →
     `SetLyricsOpen(!_lyricsOpen)`). The glyph is `IconLyrics` in `App.xaml`: a `PathGeometry` of
     three ruled lines plus a quaver — stroked, not filled (`StrokeThickness 1.5`, round caps), so
     it takes the button's `Foreground` and therefore the palette accent and the existing hover
     glow. Geometry was pulled apart once (lines end at x 8.4, head starts at 8.9) because the first
     version had the note head touching the third line. Double-click on the bar and Esc still toggle
     the panel; only their on-screen instructions were removed. Verified on the installed build
     (hash `c21c5037…`): symbol in the bar at x≈1128-1152, click opens the panel with no footer and
     the sung line still centred, Esc closes it with the bar's rounded corners restored, and a real
     double-click at (590, 729) reopens it.

106. **Panel interiors are black in every palette.** The cards, the lyrics overlay, the compact
     meter housing, the dropdown popups and the ghost buttons all take `ThemePanel` /
     `ThemePanelSoft`, and both were hue-rotated near-blacks (`#070302`): the rotation kept a
     visible cast, so Retro's cards were dark green (`#050A02`) and Blue's were dark blue. Both
     resources are now `Solid()` neutral black — `#000000` and `#D9000000` (still 85 % opaque, so
     the carbon weave shows as ±1 level exactly as before) — set once for every palette, outside
     the `IsRetro` branch; the retro overrides are gone and `App.xaml`'s defaults match. Verified
     on the installed build (hash `557784ad…`) by driving the theme swatches with UI Automation and
     capturing the Equalizer page in all seven palettes: the modal panel pixel is `(1,1,1)` and the
     second `(2,2,2)` in every one, i.e. a neutral weave, with no palette showing a hue in the
     cards. The app was put back on Retro afterwards.

107. **Tried neutral black unlit LED cells, then reverted at the user's request.** Item 106
     blackened the card fills; the spectrum card still read as a coloured wall because `SpectrumView`
     paints every off cell in a dark tint of the palette (`Dim[0] = Shift(#3A1B06)`, retro `#0A2E06`
     green, `#3C3200`, `#3A0806`). A shared `OffLed = #0A0A0A` brush was briefly used for every
     `Dim[n]` and for `StereoMeterView`'s `Tail`, which flattened the retro ladder to black. That is
     **not** wanted: the unlit blocks keep their palette tints exactly as they were. Both files are
     back to the original dim colours, and the release-notes bullet for the change was removed. Only
     the panel fills (item 106) stay neutral black.

108. **Carbon-weave backdrop flattened to one tone.** `Aviqualizer/Assets/background.jpg`
     (1720×720, embedded as a WPF resource — the installed DLL has no `Assets/background.jpg`
     file) carried a radial glow: luminance rose from ~2 at the edges to ~13 in the middle, so the
     margins and the strips between cards looked lighter in the centre of the window. It was
     flattened by dividing out its own low-frequency illumination: luminance → Gaussian blur
     (radius 160) → `pixel × (4 / blur)` per channel, clipped, saved as JPEG q95. The weave
     survives (±1-2 levels), the large-scale glow does not: the processed bitmap measures 3-4 in
     every region, versus 2-13 before. Installed build hash `bcb9b856…`; on screen the header strip
     and all gaps sample 0-5 with no centre hotspot. The original art copies in the project root
     (`background.jpg`, `landscape background.jpeg`) are untouched — only the app asset changed.

109. **Effects help sheet behind an ⓘ button.** `EffectsInfoButton` (Segoe MDL2 `E946`, `TransportButton`
     so it takes `ThemeAccent` and the hover glow, 22×22, `Margin 7,0,0,0`) sits in a horizontal
     `StackPanel` beside the "Effects" title; the reset button still floats right in the same header
     grid. `EffectsHelpPanel` is a `Border` in row 1 of the card, `Margin="-16,0,-16,-10"` (the
     card's padding), `CornerRadius="0,0,11,11"`, opaque `ThemePanel` fill, holding a `ScrollViewer`
     of the five explanations. The card Border gained `ClipToBounds="True"` so the sheet, parked at
     `-ActualWidth` via `EffectsHelpShift`, never draws over the band curve. `EffectsInfo_Click`
     flips `_effectsHelpOpen`, makes the panel visible (and `UpdateLayout()`s it so `ActualWidth` is
     real on the first open), resets the scroll to the top and animates X to 0 (240 ms) or back to
     -width (190 ms), `CubicEase` in-out; on close `Completed` collapses the panel and clears the
     animation. The five descriptions and their intro were removed from the Processing tab (which
     now starts at its "Volume leveling" content); the right column there was retitled "The
     processing sliders" so it no longer repeated the left card's "Processing" heading. Verified on
     the installed build (hash `dbcd91d9…`): mid-animation capture shows the sheet clipped at the
     card edge and sliding in, the open state covers the sliders with all five entries and the
     header button still reachable, a second click restores the sliders, and the Processing tab no
     longer lists the five effects.

110. **Lyrics stopped drawing after a few minutes (fixed: WPF layout clip).** `LyricsStack` was a
     `StackPanel` inside `LyricsViewport`, a one-row `Grid` `*` row with `ClipToBounds="True"`.
     Once a sheet was long (a 400-line synthetic sheet measured 12,000 px) WPF's `Grid` arranged
     the stack in a 455 px slot and put a **layout clip** on it at the viewport's height, expressed
     in the stack's own coordinates. The scroll is a `RenderTransform` (translate Y), so that clip
     moved with the text: the stack only ever painted its first 455 px, and as the translate grew
     negative the visible part shrank (at y = −357 only the top three lines rendered; at y = −1287
     nothing at all). Turning both `ClipToBounds` off changed nothing, which is what proved it was
     a layout clip rather than the visible clip. Fix: the viewport is now a `Canvas` (children are
     arranged at their full desired size, so no layout clip) with the stack at `Canvas.Top="0"` and
     `Width="{Binding ActualWidth, ElementName=LyricsViewport}"` (a Canvas measures with infinite
     width, so the width must be bound for the centred lines). `ClipToBounds` on the canvas still
     keeps the lines inside the panel. Because `VerticalAlignment` no longer means anything on a
     canvas child, the one-off notes (no lyrics / instrumental / looking) are now centred by the
     same shift: `RecentreLyrics` sets `(viewport − lineHeight) / 2` when no lyric lines exist.
     Verified on the installed build (hash `70beeef5…`): with the 400-line diagnostic sheet the
     panel fills at a −4431 px shift, and a real track (Texture — Breathe) still shows a full panel
     with the sung line centred after 3½ minutes of scrolling. The temporary `AVQ_LYRIC_TEST` hook
     and the `lyricdiag.txt` logging were removed before the build.

111. **Expanding the spectrum folds the lyrics panel away.** `SetSpectrumExpanded` now starts with
     `if (expanded && _lyricsOpen) SetLyricsOpen(false);`, so the double-click on the visualiser
     closes the lyric panel (the usual 220 ms fold, bar corners restored) before the grow animation
     runs; the spectrum then owns the page as it does from a normal state. Verified on the installed
     build (hash `8dfae70e…`): with the panel open (lyrics showing, Tiesto — Tantilizing), a real
     double-click at client (600,175) leaves the visualiser filling the page with no lyric text or
     panel behind it, and the Now playing bar back to its rounded top. Collapsing the spectrum again
     behaves as before; the lyrics symbol still reopens the panel afterwards.

112. **Collapsing the spectrum restores the lyrics panel.** New field `_lyricsBeforeSpectrum`: set in
     `SetSpectrumExpanded(expanded: true)` to `_lyricsOpen` just before the panel is folded away. In
     the grow animation's `Completed`, on a collapse with the flag set, the panel is reopened via
     `Dispatcher.BeginInvoke(..., DispatcherPriority.Loaded)` → `UpdateLayout()` →
     `SetLyricsOpen(true)`. The dispatch matters: `EqLower` is `Visibility.Collapsed` while the
     spectrum is expanded, so its `ActualHeight` is 0 and `SetLyricsOpen` would fall back to the
     full-height target; running after layout gives it its real size, so the panel comes back at the
     same height as before. Verified on the installed build (hash `2d2299cd…`) with real mouse
     clicks: panel open (Tiesto — Tantilizing at the time, then Bieber — SPEED DEMON), double-click
     the spectrum → panel gone and visualiser filling the page; double-click again → normal layout
     with the panel open again, its top edge back at the usual y≈237 and lyrics visible. Expanding
     from a closed panel still leaves it closed on the way back (`_lyricsBeforeSpectrum` false).

113. **Lyrics asked for while the spectrum is grown shrink it first.** `SetLyricsOpen(true)` now
     starts with `if (open && _spectrumExpanded) { _lyricsAfterSpectrum = true; SetSpectrumExpanded(false); return; }`,
     so the panel never opens at the `full` height over the expanded visualiser (that fallback was
     what produced the full-page panel). The spectrum's collapse `Completed` handler now takes
     `_lyricsBeforeSpectrum || _lyricsAfterSpectrum`, clears both and reopens the panel after
     `UpdateLayout()` via `DispatcherPriority.Loaded` (the effects column is collapsed while the
     spectrum is full, so its height has to be measured again first). Expanding clears
     `_lyricsAfterSpectrum` so a later collapse cannot open a panel nobody asked for. Verified on
     the installed build (hash `01386025…`) with real clicks: double-click the spectrum → full-page
     visualiser; click the lyrics symbol → the spectrum shrinks back and the panel opens at its
     usual height (top y≈237), nothing overlapping.

114. **Lyrics read slightly larger on a fixed reading line.** `LyricFontNormal = 15` /
     `LyricFontCurrent = 18.5` (was 14 / 17.5), used by `BuildLyricLines`, `ShowLyricsNote` and
     `HighlightLyric`; the 30 px line height still holds both. `RecentreLyrics` keeps the plain
     `y = viewport / 2 - (index * LyricLineHeight + LyricLineHeight / 2.0)`. A clamp at the sheet's
     ends (`Math.Clamp(y, viewport - content, 0)`, so the text filled the panel edge to edge) was
     tried first and reverted on the user's request — they want the sung line always in the middle
     with the words scrolling down past it, blank space above at the start of a track and below at
     the end being the accepted consequence. Verified on the installed build (hash `6e7addfa…`)
     with a temporary `AVQ_LYRIC_SYNTH` 120-line sheet pinned through `AVQ_LYRIC_FORCE_INDEX` (both
     hooks removed before the final build): index 0 → “Line 1” on the middle reading line at y≈470
     with the rest below; index 119 → “Line 120” on the same y≈470 with empty space beneath. A real
     track (Dina Washington — What A Difference A Day Made, 2:19 of 2:31) put its last line on the
     same reading line, and the “no synced lyrics” note still centres.

115. **Retro tab colours, and the lyrics panel closes on a tab change.** Each header `RadioButton` now
     carries `Tag="green"` (Equalizer), `"yellow"` (Presets, Processing) or `"red"` (Settings). The
     `TabButton` template's checked fill moved out of the `IsChecked` trigger into three `MultiTrigger`s
     keyed on `IsChecked` + `Tag`, which set `Bd`'s `Background` to `TabPillGreen/Yellow/Red` and its
     glow colour to `TabPillXGlow`. `Theme.Apply` points those six resources at the retro ladder
     colours (`RetroGreen/RetroYellow/RetroRed`, solid) when Retro is active and at `EmberGradient` +
     `ThemeAccentColor` otherwise, so every other palette is pixel-identical to before (checked on
     Orange). A `MultiDataTrigger` version binding `Tag` through `RelativeSource=TemplatedParent` did
     not fire — the pills stayed empty with only the dark selected text — `MultiTrigger` with plain
     property conditions does. The `IsChecked` trigger now only sets Foreground/FontWeight; its old
     `ThemePale` border setter was dropped (that key does not exist, so it drew nothing).
     `Tab_Checked` also calls `SetLyricsOpen(false)` when the new tab is not `TabEq`, so the lyrics
     panel folds away instead of hanging over Presets/Processing/Settings. Verified on the installed
     build: Retro pills captured green/green, amber, amber, red with their glows; Orange still shows
     the ember gradient pill; with the panel open on Equalizer, selecting Processing left the
     Processing page with no panel behind it.

116. **The tab hover outline follows the tab's colour.** The `TabButton` hover used `ThemeAccent` for
     `Bd.BorderBrush` and `ThemeAccentColor` for the glow; in Retro `ThemeAccent` is `RetroRed`, so
     hovering the green or amber tabs drew a red rim (clearly visible on Presets). The generic hover
     trigger now only sets the hover fill and the bright foreground, and three `MultiTrigger`s keyed on
     `IsMouseOver` + `Tag` set the outline and the glow from `TabEdgeGreen/Yellow/Red` and
     `TabPillXGlow`. `Theme.Apply` points `TabEdge*` at `Solid(RetroGreen/RetroYellow/RetroRed)` in
     Retro and at `ThemeAccent` otherwise, so other palettes keep the exact hover they had. Verified on
     the installed build by hovering each tab in Retro at 3×: Presets and Processing ring amber,
     Settings rings red, Equalizer (checked, same green as its fill) stays a plain glowing pill; in
     Orange, Presets still rings the palette accent with the accent glow.

117. **The Effects help button is a square information mark.**      `EffectsInfoButton` no longer shows the
     Segoe MDL2 `E946` glyph: its content is an 18 px `Border` (CornerRadius 3.5, BorderThickness 1.6)
     holding a bold upright serif `i` — Georgia, 15 px, `LineHeight="15"` with
     `LineStackingStrategy="BlockLineHeight"` so the glyph box fits the button and the dot is not clipped
     — with both outline and letter `Foreground`-bound to the button so they take the theme colour and
     the hover glow from `TransportButton`. An italic version and a hand-placed dot under a dotless `ı`
     were tried first and rejected (the italic read as a 1; the separate dot sat behind the stem), as
     was a 17 px box with 14 px type. Verified on the installed build at 8× and at 1×: square outline
     with a bold serif i beside “Effects”, brightening to the pale accent with its glow while hovered.

118. **The help sheet moved out of the card and beside it.** A first attempt hid the sliders under a sheet
     inside the Effects card (a named `EffectsSliders` panel collapsed on open); the user's prototype shows
     the opposite — sliders stay on the left, a wide sheet rides out over the band curve and uses that
     room. So `EffectsHelpPanel` now sits in `EqLower`'s third column (after the `Graph` border, so it
     draws above it), wrapped in a `ClipToBounds` border that hides it while parked at
     `-ActualWidth`. `EffectsInfo_Click` is unchanged apart from its comment, and the `EffectsSliders`
     name/visibility swap was reverted.

     Two things worth remembering: the sheet must use `ThemePanel` (#000000), not `ThemePanelSoft`
     (#D9000000) — at 85% the curve bars and the "63 Hz … 16.00 kHz" labels showed through the text. And
     its contents copy the Processing tab's explanation column (`SectionLabel` + 12.5 SemiBold accent
     heading, 11.5/16 soft body, `MaxWidth="820"`), which is what the user meant by "use the space like
     you did for the Processing sliders explanation". Verified on the installed build: idle card with
     curve right, mid-slide text wiping in over the curve, open state with opaque sheet and all five
     sliders still at their values, then the curve back after the second ⓘ click.

     The user then asked for the 12 px gap between card and sheet to go: they should read as one panel.
     The sheet's clip border now sits in `Grid.Column="1"` with `ColumnSpan="2"`, so its left edge is
     the card's right edge, and it carries square left corners with no left border
     (`CornerRadius="0,12,12,0"`, `BorderThickness="0,1,1,1"`, `Padding="30,20,26,18"`). The card
     (`x:Name="EffectsCard"`) squares its own right side while the sheet is out — radius `12,0,0,12`,
     border `1,1,0,1`, background swapped from `ThemePanelSoft` to `ThemePanel` so the two surfaces match —
     and `EffectsInfo_Click`'s close-completion handler puts all three back. Verified: open state is one
     continuous rounded panel with a single outline and no seam; closed state has the card's rounded
     corners and the gap back, with the curve in place.

     Second follow-up from the user: the words were being sliced at the sheet's travelling left edge
     because they ride with it and the clip cuts them. `EffectsHelpScroll` (the ScrollViewer) now animates
     its `Opacity`: 0 while the sheet is parked and during the whole slide, then 1 over 150 ms starting at
     200 ms, so the text only appears once the panel has landed (slide shortened 240 → 210 ms). On close
     it fades to 0 over 90 ms from the start, well before the panel has travelled far, and the close
     completion handler clears the animation and resets `Opacity` to 1. Verified frame by frame at 90,
     180, 260, 340 ms: empty sheet over the curve, fully covered with no text, then the full text; no
     half-cut glyphs at any point. Do not move the fade earlier than the end of the slide — any overlap
     reintroduces the slicing the user reported.

     Third follow-up: the slider values (4, 1, 3, 5, 4) were creeping 1 px right on open. Cause: dropping
     the card's right border (`BorderThickness` `1,1,1,1` → `1,1,0,1`) hands the content area one extra
     pixel, and the right-aligned numbers take it. `EffectsInfo_Click` now also sets
     `EffectsCard.Padding` to `16,12,17,10` on open and back to `16,12,16,10` in the close-completion
     handler. Measured with a bright-pixel mask of the card region (x 20–268, y 290–660) on closed vs
     open captures: 2534 text pixels and the same bounding box `x[37..254] y[350..606]` in both, so the
     card interior is now pixel-identical across the toggle.

     Fourth follow-up, from a mock: the explanations should sit on the sliders' own rows so the two columns
     read across. The sheet keeps its heading and intro at the top, then `AlignEffectsHelp()` (called from
     `EffectsInfo_Click` after `UpdateLayout`) measures the real geometry and sets it every open:
     `EffectsHelpSpacer.Height` = distance from the spacer to the first slider's top, and `MinHeight` of
     `EffectsHelpRow1..5` = the pitch between sliders 1 and 2. Nothing is hardcoded to a window size —
     verified at 1180×760 (labels and headings both at y 350, Ambience both 404, Bass Boost both 566) and
     at 1180×940 (both at 448, 502, 664). Padding went 30,20,26,18 → 16,12,24,14 to match the card's own
     inner margin and put the two headings on one line.

     Gotcha: `TransformToAncestor` needs a real ancestor. Measuring the sliders against
     `EffectsHelpPanel` throws (the sheet is a sibling of the card), and the symptom is that the ⓘ click
     opens nothing at all — the sheet stays hidden. Measure everything against `EqLower`.

119. **The Processing tab got the same treatment.** It used to be two separate cards — a `*` column with
     the four sliders and a 1.3`*` column with the notes. It is now one border (`Padding="16,12,24,14"`,
     same surface and outline as the Equalizer's joined effects panel) holding a three-column grid:
     `252` for the header + `LevelingSlider`/`MasterGainSlider`/`FilterQSlider`/`BalanceSlider` + the
     Reset button, `24` of breathing room, `*` for the notes in a scroll viewer. The notes were split into
     `ProcessingHelpRow1..4` with a `ProcessingHelpSpacer` on top, and `AlignProcessingHelp()` does for
     them what `AlignEffectsHelp()` does for the effects: measure the sliders against `EffectsPage` and
     set the spacer height plus each row's `MinHeight` to the slider pitch. It runs from `Tab_Checked`
     via `Dispatcher.BeginInvoke(..., DispatcherPriority.Loaded)` when the Processing tab is selected,
     because the page has to be visible and laid out before anything can be measured. Verified on the
     installed build at 1180×760: label and note headings share their rows exactly (163, 221, 279, 337).

120. **Manual rewritten and re-shot (18 pages).** `manual/img/` was reshot from the running app:
     7 × `eq-*`, `presets-orange`, `processing-orange`, `settings-orange`, `settings-retro`, both
     compact strips and their 3× zooms, `spectrum-expanded`, the 6 thumbs (re-derived at 560 px) and two
     new ones — `eq-help.png` (the ⓘ sheet, cropped to the card so it is legible in print) and
     `lyrics-orange.png`. The cover now uses the user's `manualbackground.jpeg` at the repo root,
     downscaled to 2200×1186 and saved over `manual/img/cover.jpg` (quality 88, 634 KB); the veil in the
     CSS was kept and slightly lifted in the middle so the photograph reads.

     Text: page 2's contents list was rebuilt for 18 pages; page 5 gained the lyrics-symbol item; page 6
     mentions the ⓘ; new **page 7 The effects explanation** and **page 9 Lyrics panel**; page 8 gained the
     "lyric panel makes way" section (spectrum expand folds the lyrics, collapse reopens them); page 11
     (Processing) now describes the one-panel layout; page 14 (Retro) lists the per-tab pill colours
     (green Equalizer, amber Presets and Processing, red Settings, matching hover outlines); page 17 grew
     a "lyrics panel is empty" row. Everything after page 6 shifted by two, TOC included.

     Printing: headless Chrome stopped working on this machine in this session — it exits 0, prints
     nothing and writes no file, for `--print-to-pdf`, `--screenshot` and even `--dump-dom`, while normal
     GUI Chrome still runs. The PDF is now printed through the DevTools protocol instead:
     `.tmp-manual/print-cdp.ps1` launches Chrome with `--remote-debugging-port`, connects a
     `ClientWebSocket`, runs `Page.getLayoutMetrics`, `Page.captureScreenshot` (for a full-height render
     to crop pages from) and `Page.printToPDF` with `preferCSSPageSize`, then closes the browser. Verified:
     18 pages (`/Count 18`), 4.1 MB, contents and page numbers consistent, and pages 1, 2, 7, 9, 11, 14,
     17, 18 rendered and checked for overflow. The installer screenshots were left alone — that window has
     not changed.

121. **The icon is now segmented spectrum bars, in every theme.** `AppIcon.Draw` keeps the original four
     bar heights (0.71 / 1.00 / 0.86 / 0.62 of the tallest) and the cream floor line, but stacks each bar
     from rounded segments on a shared row grid instead of one solid rounded column: 6 rows at 16-20 px,
     8 at 24-64, 10 at 128-256. Every segment takes a solid colour sampled from the same vertical ramp,
     so bars line up row for row like the visualiser: dark ember at the top, one pale band, then the
     palette accent down to the baseline. `Theme.Shift` tints the ramp for Orange/Pink/Blue/Green/Red/
     Purple; Retro keeps its green-amber-red ladder (green foot, amber middle, red peak). Taskbar/window
     `Icon` (32 px), the header and compact-bar marks (64 px) and the tray handle (16 px) all come from
     this one renderer, so `ApplyThemeIcon()` recolours them on every theme change.

     `Installer/AviqualizerSetup/AppMark.cs` mirrors the whole renderer (the setup header mark is drawn at
     136 px and shown at 34), and `Installer/make-icon.ps1` mirrors it again to rebuild
     `Aviqualizer/Assets/aviqualizer.ico` for the two exes, shortcuts and Explorer. The .ico is still nine
     BMP entries (16-256); 381 KB.

122. **Setup buttons now use the app's designs.** Browse is a `GhostButton` (8 px corners, card fill,
     1 px themed line, hover fill + accent border); minimise/close are `WindowGlyphButton`s with the app's
     6 px rounded hover plate and white glyph; Install is an `AccentButton` whose accent glow is painted
     inside a 6 px inset (a WinForms paint is clipped to its own rectangle, so the halo lives in the
     margin) leaving a 34 px visual height like the app's accent button. The install control grew to
     194x46 at (440, 332) to carry that margin, and the install-folder frame/browse row is 32 px tall.

123. **Manual captures reshot against the new mark.** All seven `eq-*` shots, `settings-orange`,
     `settings-retro`, Presets, Processing, `spectrum-expanded`, `lyrics-orange`, both compact strips and
     their 3x zooms, the six 560 px thumbs and `eq-help` were retaken from the installed 1180x760 window;
     `installer-orange`/`installer-retro` were retaken from `dist\AviqualizerSetup.exe` in the new button
     style. The effects-sheet crop is still `(0,240,1180,456)`; the compact zooms are still
     `(880,0,440,23)` at 3x. PDF reprint (same CDP route as item 120) produced 18 pages / 4.13 MB, but
     the root PDF could not be replaced while Acrobat and Chrome held it open; the new file is parked
     beside it as `Aviqualizer-Manual-Landscape.new.pdf`. Close both viewers, then
     `mv -f Aviqualizer-Manual-Landscape.new.pdf Aviqualizer-Manual-Landscape.pdf` to finish.

124. **The EQ faders take the mouse again.** The slider-help sheet's outer wrapper `Border` in
     `MainWindow.xaml` (`Grid.Column="1" Grid.ColumnSpan="2"`, `Background="Transparent"`) stretches over
     the whole graph card and, sitting later in z-order, accepted every click meant for `EqGraph`, so
     dragging a fader changed nothing. It now carries
     `IsHitTestVisible="{Binding IsVisible, ElementName=EffectsHelpPanel}"`: while the sheet is parked the
     wrapper is click-through, and while the sheet is out it still hit-tests so the text scrolls. Verified
     on the installed build with the real mouse: a single click put 735 Hz at +1 and a drag took 214 Hz
     from 0 to +10 with the other nine bands unchanged, and the sheet still opens and closes over the
     graph. Rebuilding only the app's XAML is enough; no data or settings change.

125. **The spectrum stuttered while the lyrics panel was open.** `SetLyricsOpen` hooked
     `CompositionTarget.Rendering` to run `Lyrics_Render` for every rendered frame; that subscription
     keeps WPF's frame loop turning while the tree is static, and the visualiser's own 40 ms
     `DispatcherTimer` (`OnTick` → `Spectrum.SetBars`) is a `Background` item, so its 25 updates a second
     arrived unevenly and the bars jerked. Only the panel caused it — the handler came and went with it.
     The hook is gone: `_lyricTimer` is an ordinary `DispatcherTimer` (90 ms) started when the panel opens
     and stopped when it folds away, and `Lyrics_Render` became `Lyrics_Tick` (same binary search, same
     "only touch the UI when the line changes"). Process CPU with the panel open used to be ~80 % above
     the closed figure (141 ms vs 78 ms per 6 s) and now matches it. Verified on the installed build:
     panel opens with the "No synced lyrics for this track" note over the effects page, closes back to
     the effects card and faders. Note the `Lyrics.cs` fetch/cache side is untouched.

126. **The window sits in a thin metal bezel.** `FullLayout` (the full-layout window border)
     takes `BorderThickness="3"` and `BorderBrush="{DynamicResource BezelSilverRim}"` (swapped for the
     chosen metal at runtime); `BezelSilverRim` in
     `App.xaml` is a **vertical** near-black gradient whose bright stops sit inside the first ~2 % so the
     3 px top lip catches the light (#B4B4B4 over #3A3A3A) while the long sides stay #1C1C1C and the
     bottom edge a fainter #454545 — the dark raised frame of the user's reference, at a tenth of its
     width. `Grid x:Name="FrameEdge"` inside that border (`Grid.RowSpan="2"`, `ZIndex 30`,
     `IsHitTestVisible="False"`) adds the depth: a 12 px black-to-clear rectangle under the top rim, a
     9 px one over the bottom edge, and a 1 px `#66000000` trough border just inside the lip. The frame
     is deliberately palette-neutral (it reads as the panel's own metal, not themed chrome), so
     `Theme.Apply` no longer writes any frame brush.

     Corners: the rim's vertical gradient paints the straight edges and their arcs, but it falls to the
     side colour within ~15 px of height, so the light used to die a third of the way round the bend; a
     second 1 px stroke over the same arc then lit the rest of it, which is what made the corner show
     two bright patches and a seam where they met. Each corner is now **one filled quarter arc**:
     `Grid x:Name="CornerLip"` (sibling of `FullLayout`, `ZIndex 30`, `IsHitTestVisible="False"`,
     `Margin="1"`) holds four 14x14 tiles, and each tile clips a 28 px round `Border`
     (`CornerArcTL/TR/BL/BR`, `CornerRadius="14"`, `BorderThickness="3"` — exactly the rim's outer
     radius and its width) to its top-left quadrant. The tiles are identical and the right and bottom
     ones mirror themselves (`RenderTransformOrigin="0.5,0.5"` plus `ScaleX`/`ScaleY` −1), so one
     brush serves all four. `Bezel{Metal}Corner` fades by height over the 28 px tile, with the stops
     spread the way a quarter arc travels (height grows fastest at the lip end): #BEBEBE at the lip
     tangent, #9A9A9A at 45°, #232323 at the side tangent — the rim's own side colour — so the light
     runs round the whole bend in one go and hands over with no step at either tangent. Do **not**
     use a diagonal 0,0→1,1 gradient for this: along a quarter arc it is symmetric, so it lights both
     tangents and leaves the middle of the bend dark (that was the first attempt at this fix). The rim
     mirrors the same light: `BezelSilverRim` runs #B4B4B4 → #3A3A3A →
     #232323 → #1C1C1C → #232323 → #3A3A3A → #B4B4B4, so top and bottom match.

     Three metals, picked by the Silver / Gold / Matte black chips under the switch (`Settings.Bezel`,
     "silver" default, applied by `ApplyFrame()`): `App.xaml` holds a `Bezel{Metal}Rim` +
     `Bezel{Metal}Corner` pair for each (the old `Bezel{Metal}Lip` brushes are gone with the second
     corner stroke). Gold (#EBD3A0 lip, #2A2419 sides) is the same construction in warm
     brass; Matte black (#333333 → #1F1F1F band, a #383838 whisper of light) is deliberately near-even
     and unshiny. `MainWindow.BezelMetal` normalises the saved string to the brush-name stem, and
     `UpdateBezelSelection()` fills the active chip with `AccentButton` (the others take `GhostButton`).
     Adding a metal means one more brush pair and one more chip — no other code. `CornerLip` is collapsed by
     `ApplyFrame()` with the frame off and in `SetCompact(true)`, restored from `_settings.MetalFrame`
     on expand. (An earlier top-only version used a 20 px strip with `BorderThickness="1,1,1,0"`; if a
     strip is ever reintroduced, keep the 0 bottom — a 1 px bottom edge draws a stray hairline across
     the window.) **Revert path:** `Settings.MetalFrame` (default
     `true`) plus the *Bezel Frame* switch on the Settings page; `MainWindow.ApplyFrame()` collapses
     `FrameEdge` and `CornerLip` and takes the whole frame off, so unticking it restores the plain
     window with no rebuild (see item 128 — the off state is borderless, not a hairline). Verified on
     the installed app by ticking and unticking the switch through UI Automation and capturing with
     `PrintWindow` (screen grabs get occluded by the user's browser): on, the rim and its lit lip are
     there; off, the window has no visible outline at all.

     **A throwaway instance cannot be used for settings tests here.** `Settings.Folder` resolves
     `%APPDATA%` through the Windows known-folder API, so setting `$env:APPDATA` to a temp folder does
     nothing and the app silently reads the real user settings — and `Set-Content -Encoding UTF8`
     writes a BOM, which `JsonSerializer.Deserialize` rejects outright. Test preference changes on the
     installed app through UI Automation instead, and restore the original value afterwards.
     The compact bar keeps its own `CompactFrame` line on purpose — 3 px on a 23 px strip would eat the
     bar. The manual screenshots still show the old hairline.
     History: the first attempt was a bright brushed-silver rim with a theme-accent bloom at the top and
     bottom centre; the user asked for the dark raised frame above instead, so that version was replaced,
     not kept behind the switch. A second attempt re-did the lighting as rounded strokes (`WindowLip`,
     a diagonal white gradient) so the glow turned the corners by lighting the whole perimeter; the user
     preferred the look **before** it, so that version was reverted outright. They then asked for the
     narrower fix above — the lips carried round the corners — and then asked for the bottom edge lit the
     same as the top, which is what ships. So: a uniformly lit whole perimeter is rejected; lit top *and*
     bottom lips over dark sides is the accepted look. Do not re-introduce a full-perimeter stroke: the
     corner fill is the one place the band is lit the whole way round, and it has to keep its graded
     fade (bright at the lip tangent, gone by the side tangent), not become an even outline.

127. **The Settings page does not scroll at all.** It began as a `ScrollViewer` with
     `VerticalScrollBarVisibility="Auto"`, then `"Hidden"`; the user has since asked for no scrolling
     whatsoever, so `SettingsPage` in `MainWindow.xaml` is now a plain `StackPanel` (`Margin="2,2,24,6"`,
     `MaxWidth="820"`) and the sections were tightened until the page fits: 19 px *Audio routing*
     heading, 18/17 px body leading, dividers at `0,18,0,0`, section headings at `0,16,0,0` and the
     descriptions at `0,5,0,0`, theme row and hint at `0,8`/`0,6`, bezel chips at `28,8`. The whole
     page is ~595 px in a ~625 px page and the *Version* line ends ~44 px above the Now playing bar      at 1180x760 — measured on the installed build through UI Automation (version text bottom 978 px,
     window bottom 1076 px). If a section is added later, tighten these margins; do not bring the
     `ScrollViewer` back. Only `SettingsPage.Visibility` is touched in code (tab switch).

128. **The frame-off window has no outline (the "green line").** Unticking *Bezel Frame* used to set
     `FullLayout` back to 1 px of `ThemeLine`, and `ThemeLine` is hue-rotated with the palette
     (#1B2610 in Green, a dark pink in Pink, and so on), so the off state showed a thin rounded line
     in the theme's own colour — the user read the Green one as a stray green line and asked for it
     gone "also in other coloured themes". `ApplyFrame()` now gives the off state no border at all:
     `BorderBrush = Brushes.Transparent`, `BorderThickness = 0`, and `Margin`/`CornerRadius` go to
     0/0 so the carbon backdrop runs to the window edge and DWM does the corner rounding (keeping
     margin 1 with a 0 thickness would leave a 1 px ring of the window's own background behind the
     rounded paint, which reads as a seam). On keeps its shape — 3 px rim, radius 14 — except that the
     band now sits at the window edge itself (item 130). Verified
     on the installed build with `PrintWindow` in the Green theme — the brightest pixel anywhere on
     the outer 3 px ring of the window fell to 9,9,9 (it was the green line before) — and with the
     frame back on (silver rim and all four lit corners intact).

129. **The Now playing bar has no outline either.** Once the window edge was clean the user pointed at
     the line that was still left near the bottom corners, and confirmed it shows with the bezel on as
     well: it was `NowBar`'s own 1 px `ThemeLine` border, which is palette-tinted (a green rounded line
     in Green) and reads as a stray window outline because the bar sits at the bottom edge. `NowBar`
     and `LyricsPanel` now carry no border at all (`BorderBrush`/`BorderThickness` dropped from both in
     `MainWindow.xaml`, and the `NowBar.BorderThickness = open ? (1,0,1,1) : (1)` line in
     `SetLyricsOpen` is gone with them) — the sheet's L/R border would otherwise dangle 10 px into the
     bar, since the panel's lower edge still overlaps the bar's top by `NowBar.Margin.Top`. Both keep
     their fills (`ThemePanel` / `ThemePanelSoft`), so the pair reads as one card, and the bar still
     squares its top corners while the sheet is out. Do not put a `ThemeLine` outline back on either:
     near the window edge it stops reading as a card and starts reading as a coloured window border.
     Verified on the installed build in the Green theme with `PrintWindow` crops of the bottom-left and
     bottom-right corners, bezel framed and bare, plus the lyrics sheet open.

130. **The bezel covers the outermost pixel (no outline outside the frame).** The band used to sit at
     `Margin="1"` on `FullLayout` (and on `CornerLip`), so one pixel of window backdrop showed outside
     the metal and read as a thin outline round the frame; Windows 11 also paints its own 1 px window
     frame in that same pixel (system border colour), which is why it showed with the frame on as well
     as off. Both are fixed: `FullLayout` and `CornerLip` are `Margin="0"`, so the 3 px band starts at
     pixel 0 (verified with `PrintWindow`: row 0 at x=600 is the lip, 170,170,170, and the side columns
     are the band's #1C1C1C, with no dark sliver above or beside it), and `SetSystemBorder(false)` in
     `Window_SourceInitialized` sets `DWMWA_BORDER_COLOR` (34) to `DWMWA_COLOR_NONE` (0xFFFFFFFE) so DWM
     does not draw its frame over that pixel. Keep the margin at 0 for both tiles — a 1 px gap is enough
     to read as an outline. `DWMWA_VISIBLE_FRAME_BORDER_THICKNESS` (37) still reports 1 after the call,
     so do not use it to check this; judge the visible edge from the pixels `PrintWindow` returns.
     Removing the margin did not disturb the corners: the arcs still butt against the straight rim at
     both tangents.

131. **Settings order: bezel above start-up.** The user asked to swap *Bezel Frame* and *Start
     Aviqualizer with Windows* — the frame is cosmetic, so it belongs next to the theme. In
     `MainWindow.xaml`'s `SettingsPage` the `MetalFrameCheck` + its description + `BezelRow` (Silver /
     Gold / Matte black) now come first after the Theme divider (checkbox at `Margin="0,18,0,0"`, the
     same slot *Start with Windows* used), and `StartWithWindowsCheck` follows at `Margin="0,16,0,0"`.
     Nothing in code depends on the order — the handlers read the checkboxes and `BezelRow` by name.

132. **Bezel and start-up share one divider, between them.** The user wanted the frame to belong to
     the cosmetics, so the `Border` divider that used to sit between *Theme* and *Bezel Frame* is gone
     (`MetalFrameCheck` now follows `ThemeHint` directly at `0,20,0,0`) and a new one sits between the
     Silver / Gold / Matte black chips and *Start Aviqualizer with Windows* (`0,18,0,0`, with the
     checkbox at `0,14`). Verified on the installed build: no line between the swatch row and the
     bezel, one above the start-up option, and the whole page still ends above the Now playing bar.

133. **Retro buttons are the Settings-tab red; Retro ticks are green.** The user asked for the buttons
     in Retro to match the red Settings pill and for the checked boxes to go green. Three resources do
     it, all set per palette in `Theme.Apply` next to the tab pills: `ButtonFill` (the `AccentButton`
     background - the palette's `EmberGradient`, or `Solid(RetroRed)`), `ButtonGlowColor` (its
     `DropShadowEffect` colour - the palette accent, or `RetroRed`; a separate key because
     `ThemeAccentColor` also lights sliders and switches that must stay amber in Retro), and
     `GhostButtonEdge` (the outlined buttons' rim - `ThemeLineStrong`, or a dark red #4A1610). The
     `ButtonHoverEdge` is the rim a filled button lights up with under the pointer: `ThemeTextBright`
     everywhere (unchanged), a lighter red #FF7A55 in Retro, where the white rim looked foreign on the
     red pill. The checked box in `SquareCheck` reuses `TabPillGreen` / `TabPillGreenGlow`:
     those are exactly "the palette's pill gradient, or solid Retro green" already. Hover outlines still
     use `ThemeAccent`, which is RetroRed, so nothing green is left on a button.
     **`ThemePale` is referenced by `AccentButton`, `SquareCheck` and `EffectSwitch` but is defined
     nowhere** - a `DynamicResource` miss leaves the property unset, so those pale rims never drew.
     That is why the accent button's `BorderBrush` was left pointing at it: defining it would put a
     pale rim on buttons in every palette, which was not asked for. Verified on the installed build by
     switching to Retro through UI Automation and capturing the Settings and Presets pages (filled
     buttons red with red glow, ghost rims dark red, both checkboxes solid green), then switching back
     to Green and confirming the gradient buttons there are unchanged.

134. **The lyrics are much bigger.** `LyricLineHeight` 30 → **52**, `LyricFontNormal` 15 → **26**,
     `LyricFontCurrent` 18.5 → **33** (MainWindow.xaml.cs, right under the `// ---------- lyrics ----------`
     banner). The pitch has to stay a fixed constant: `RecentreLyrics` scrolls by
     `index * LyricLineHeight`, and every line `TextBlock` is built with `Height`/`LineHeight` equal to
     it, so changing the font without changing the pitch would desync the reading line. The panel
     height is derived from the layout (`BodyGrid`/`EqLower`), not from the pitch, so a bigger pitch
     only means fewer lines are in view — which is what the extra room was for. Verified on the
     installed build by opening the panel through UI Automation: every lyric row reports a 52 px
     bounding box (was 30) and the capture shows the 26 px lines. Note: with the player paused at a
     position before the first timestamp, `LyricIndexAt` returns -1, nothing is highlighted and line 0
     is centred at the reading line — that is why a paused panel can look unlit; it is not the font
     change.

135. **Stereo dot meters at the right end of the spectrum card.** New control
     `Controls/StereoDotMeter.cs` draws one channel: a 5-wide grid of 3 px dots on a 5 px pitch,
     lit from the foot to the level, one lit dot row for the falling peak (`PeakFall` 0.988 per
     40 ms tick, same as the compact meter). Band split 0.60 / 0.88 matches `SpectrumView`, and the
     brushes come from `Theme.BandColor` + `Theme.Shift`, so Retro gives the hardware green/amber/red.
     The card's content is now a Grid: `*` for `Spectrum`, a 16 px spacer, then a 61 px block
     (26 + 9 + 26) holding `SpectrumMeterLeft`, `SpectrumMeterRight` and their `L` / `R` captions in
     an Auto row at the foot (margin 4 above it). **Superseded by item 137 for the block size and
     margins** — read that before touching the layout. `MainWindow`'s frame loop feeds
     `spectrum.LevelLeft` / `LevelRight` into `SetLevel`. Two details that will bite if changed:
     the block is `IsHitTestVisible="False"` (otherwise the card's double-click to spread the
     spectrum dies on the dots), and `SyncRows` rescales the held peak when the card grows, so the
     peak does not jump when the visualiser is spread. Verified on the installed build: dots lit and
     moving in two frames ~0.9 s apart, and the spread card shows ~50 dot rows with the captions
     still at the foot.

137. **Stereo pair sizing, top alignment and gutters.** The block is 55 px (`23 + 9 + 23`, one
     cell per dot grid) and its grid column carries `Margin="16,0,22,0"`. The margins look
     asymmetric on purpose: the bars stop about 6 px inside their own control (half of
     `slot - barWidth`), so 16 + 6 and 22 are the same air, which centres the pair between the last
     bar and the panel outline. `StereoDotMeter` no longer steps on a fixed 5 px pitch: it takes
     `rows = floor((h + 2) / 5)` and then spreads them with `step = (h + 2) / rows`, so the top
     dot row lands on the bars' top row (measured: both 136) instead of up to 4 px below it, and
     the foot stays flush.      Dots stay 3 px; only the air between rows stretches. The caption strip under the meters is
     `MeterCaptionRow` and it is **12 px collapsed / 22 px spread**, set in the constructor (the
     window opens folded) and on each transition in `SetSpectrumExpanded`. 22 px is what keeps the
     dots' feet on the bars' foot in the spread view; collapsed, 12 px lets the columns run on until
     about y 206, leaving ~4 px of air above the `L` / `R` glyphs (which are bottom-aligned and
     overflow their row by design). Do not set one height for both states: at 22 px the collapsed
     columns stop 11 px short of where the user wants them, and at 12 px the spread view puts dots
     through the caption line. A version that reserved the strip in both states (so the bars also
     shrank to the `L` / `R` line when collapsed) was built, shown, and rolled back at the user's
     request — do not re-add it without asking. The `L` / `R` captions are bottom-aligned in the
     strip (`VerticalAlignment="Bottom"` with a **−3 px** bottom margin: the 10.5 px font's descent is
     empty, so a flush box still leaves the glyphs ~4 px high — the negative margin is what puts
     their bottoms exactly on the bars' foot, measured 210..217 against the bars' 217), and
     `SpectrumView.DrawAxis` sits the numbers on the same footing (`top + AxisHeight - text.Height
     + 3`). Re-centre them together or not at all; if the font size changes, re-measure both.

144. **NameDialog follows the palette.** `Controls/NameDialog.cs` had the ember values as literals
     (`#1C0E07` panel, `#6B3C20` border, `#F4E7D8`/`#F8EBDB` text, `#A9805F` hint, `#C83A12`
     error), so the Save preset window stayed brown under every theme while the window around it
     was green, red or blue. It now resolves `ThemePanel`, `ThemeLineStrong`, `ThemeTextBright` and
     `ThemeTextSoft` through a small `Theme(key)` helper at construction, which is when the dialog
     is built — no live theme switch needed while it is open. The empty-name warning stays a fixed
     red (`#D24B3A`): an error should not take the accent colour, and in Retro the accent *is* red.

     Checked on the live app: green panel with green Save button in the Green theme, and the same
     dialog comes up red-accented with the retro line and text colours after a switch to Retro.
     Any other dialog added later should do the same rather than copy colours.

143. **The preset list fits its eight rows without scrolling, in one column.** Seven built-ins plus
     the user's own presets did not fit the card at 706 px tall: the last row was cut at the card's
     edge with no bar to reveal it (`PresetList` hides its ScrollViewer by design). A two-column
     `UniformGrid` was built first and the user rejected it — they want the vertical list — so the
     fit is bought with pitch instead: `PresetItem` padding 16,10 -> 14,6 puts a row at 51 px and
     eight rows in ~410 px, which leaves about 35 px of card to spare at 706 px tall.

     The card is also `VerticalAlignment="Top"` so it hugs its rows, and the buttons row moved from
     the bottom of the page to directly under the card (`PresetsPage` rows are Auto/Auto/* and that
     row's grid is `VerticalAlignment="Top"`): with the card no longer stretching, a pinned footer
     left a hole in the middle of the page. Do not re-introduce the two columns; if more presets
     have to fit later, take the pitch down or shorten the descriptions — and keep it a list.

     Verified on the live app: all eight presets visible at once with no bar and nothing clipped,
     clicking a row selects and applies it (`Current:` follows), and clicking back to General
     restores it. Around ten user presets it would start to clip again.

142. **Panel transparency was tried, and the backdrop lift that made it visible was rejected.**
     `ThemePanelSoft` is now `#66000000` (40 % black) instead of `#D9000000`, in both `Theme.cs`
     (set on every palette) and the `App.xaml` default, so the card fills are translucent rather
     than paint. On its own that is invisible, and that is the point: `Assets/background.jpg`
     measures luminance 2-4 with the weave at ±1-2, so at 40 % the cards land at ~2.6 against a
     page of ~3.4 — one level, which is where they already were.

     Making the carbon actually read through the cards needed the backdrop lifted (ColorMatrix
     ×3.4 + 4, q95): that worked — page 15.2 / gap 15.4 / card 10.8 — but the user rejected it,
     because the window stopped reading as OLED black and turned graphite. The original bitmap is
     back in place (`Assets/background.jpg`, also `.tmp-shot/background-orig.jpg`). Do not lift the
     backdrop again; if the weave is ever to show through the panels, the contrast has to come from
     somewhere the user asks for, not from brightening this asset.

     `ThemePanel` stays fully opaque on purpose: it is the lyrics sheet, the effects help sheet and
     every popup — all of them cover content, so glass there would show the faders through text.

141. **The lyrics sheet slides, it no longer grows.** `SetLyricsOpen` used to animate
     `LyricsPanel.Height` from 0 to its target, which re-measures the panel and re-lays out every
     33 px lyric line on each frame. Now the panel is laid out once at full height and revealed by
     a `RectangleGeometry` clip on `LyricsPanel.Clip` whose `Rect` grows upward, while
     `LyricsSheet` carries a `TranslateTransform` (`LyricsSlide`) that rides the clip edge — so the
     sheet moves as one visual and the layout never runs during the animation. On completion the
     clip is set to `null` and the transform to 0, so a resize while open is never cut off.
     Durations: 360 ms open (was 280 — the surface is large, the eye follows it), 260 ms close.
     `FadeLyricsIn` (200 ms, `QuadraticEase`) crossfades the sheet whenever its content is replaced,
     because the lyrics arrive a moment after the open and the hard swap from "Looking for lyrics…"
     was the other visible jump.

     Measured with a temporary `CompositionTarget.Rendering` probe over three opens, at 1180x706:
     before mean 8.0 ms / p95 16 ms / worst frame 35-37 ms with 1 frame over 33 ms; after mean
     7.8-8.1 ms / p95 16 ms / worst 21-27 ms and **no** frame over 33 ms. The frame rate was
     already high, so do not expect the numbers to explain the whole complaint — the layout storm
     showed up as text stepping, which is why the fix is the clip, not a shorter animation. If the
     open is ever animated again, do not animate `Height` on this panel.

140. **The window is 54 px shorter, and the setup header now matches the app's glass mark.**
     `Height` 760 -> 706. Two things paid for it: `EqGraph.PadTop` 36 -> 24 (the band the user
     ringed in red was the dead air above the fader tracks; the +2 dB label still clears the track
     top), and the Settings page's vertical rhythm, which had been measured against 760 and would
     otherwise have run under the now playing bar — every gap there came down (divider 18 -> 10,
     section headings 16 -> 9, `Theme`/`About` spacing 5 -> 4, Bezel switch 20 -> 12, start-up
     switch 14 -> 8, buttons row 12 -> 9, routing text 10 -> 8, device text 8 -> 6). Do not raise
     the height back without undoing that budget: the page now ends ~12 px above the bar and has
     no ScrollViewer by design.

     Checked at 1180x706 on the live app: Equalizer (faders, effects, dot meters, captions), Presets
     (the list still scrolls by wheel with no bar — `PresetList` hides the ScrollViewer by design,
     and the last row clipping is that behaviour, not the height), Processing (all four sliders and
     notes fit, no scrollbar), Settings (ends above the bar, nothing clipped), spectrum spread and
     the lyrics panel (both still fold correctly at the new page height — they read `EqPage` /
     `LyricsViewport` heights, no constants).

     The setup header mark now mirrors the app's housing: `AppMark.cs` gained
     `DrawGlassFrost`/`DrawGlassSurface`/`FillBand` with the same numbers as `AppIcon`, and
     `InstallForm.BuildHeader` draws it at `markSize * 2` (68) instead of `* 4` so the rim keeps the
     weight it has in the app's 64 -> 34 header. Verified in a real setup window (660x592): the
     mark shows the frosted tile and lit rim beside the wordmark.

139. **The mark has a clear glass housing inside the app; the shipped icon keeps the dark tile.**
     `AppIcon.Draw(int size, bool glass = true)` splits the two uses: `glass: false` fills the
     rounded tile with the original `#070302` and is what the **taskbar/title bar**
     (`CreateImageSource(32, glass: false)`) and **tray** (`CreateHandle(16, glass: false)`) get,
     and what `Installer/make-icon.ps1` writes into `Assets/aviqualizer.ico` (9 BMP entries,
     16–256, 381 KB). `glass: true` is only used for the **in-app marks** — the 64 px image behind
     `HeaderLogo` and `CompactLogo` in `ApplyThemeIcon`. The user rejected the housing on the OS
     icon (it vanished on a light desktop and read as a frame on a dark taskbar) but wants it in
     the window, so do not put glass back into Draw's default path or into the .ico. With glass,
     `AppIcon.Draw` calls two passes: `DrawGlassFrost` before the bars (a vertical white gradient
     30/12/8/20 alpha, so the surface exists even on black) and `DrawGlassSurface` after them (halo
     >= 24 px whose region is the enlarged squircle with the tile **excluded**; two -38 degree
     sweeps at 34/24 alpha clipped to the tile, >= 32 px; a rim gradient white 245 -> 120 -> cool
     72 -> 165 at 135 degrees with `PenAlignment.Inset`, width 1.1 % of the tile; an inner dark
     shade at 78 alpha that gives the edge thickness, >= 24 px; an inner white hairline at
     >= 64 px; and a dark outer hairline so it reads on white). Alphas are multiplied by 0.85 below
     48 px. The two passes matter: the sweep and rim sit **over** the artwork, which is what makes
     the housing legible at 32-64 px. An earlier single-pass version with no frost was too faint in
     the real window and had to be redone. A later attempt at a pure-white pixel-grid rim for
     16-32 px (filled rectangles instead of a stroke, brighter frost) was rejected — it read as
     brackets around the bars, not as glass; the soft gradient rim is deliberate, so do not
     re-brighten it without asking. The glass routine now lives only in C#
     (`DrawGlassFrost`, `DrawGlassSurface`, `FillBand`); the two mirror functions were deleted from
     `Installer/make-icon.ps1`, which draws the dark tile and nothing else. Verified: the header
     mark still shows the frosted tile and lit rim at 6x, the 32 px taskbar button and the 16 px
     tray icon show the plain dark tile (raw 16 px frame pixel at the tile edge is (255,7,3,2)),
     and the installed DLL hash matched the Release build after redeploy. The setup header
     (`Installer/AviqualizerSetup/AppMark.cs`) also draws the dark tile, so it now agrees with the
     .ico again — leave it alone.

138. **The spectrum columns are closer together.** `SpectrumView.OnRender` uses
     `Math.Clamp(slot * 0.86, 2, 40)` for the pillar width instead of `0.72`, which halves the air
     between neighbours (12 px -> 6 px at 1180 px wide, bars 30.8 -> 36.8 px). The column span is
     the card's width, so halving the air necessarily widens the bars — the user asked for exactly
     that after seeing the mock in `.tmp-shot/mock-columns.png`. The block thickness, the 4.5 px gap
     between blocks and the column count are unchanged. If the window is ever made resizable and
     the bars hit the 40 px cap, the air grows again from that point.

136. **The spread visualiser gained a frequency axis, and its foot now matches the dots.**
     `SpectrumView.ShowAxis` reserves a 22 px strip at the foot (`AxisHeight`) and draws the ten
     `AudioProcessor.BandFreqs` labels there on the faders' own axis rule — `x = 18 + (w - 36) / 10
     * (i + 0.5)`, the pads EqGraph uses — at 10.5 px SemiBold in the same muted brush rule as the
     faders' Hz labels. Do not "improve" this to true log placement (it crowded the low end) or to
     per-column placement (`column = band / 4`, so each number sits over its own pillar): both were
     built, shown, and rejected in favour of the even fader slots. The meter
     block's caption row is a fixed 22 px (`Height="22"`, captions `VerticalAlignment="Center"`,
     meters with no bottom margin), so a dot column ends on exactly the line the bars end on, and
     `L` / `R` sit on the numbers' baseline. `MainWindow.SetSpectrumExpanded` turns the axis on
     as the card starts to grow, but only turns it off in `grow.Completed` after a collapse, so
     the bars do not drop while the card is still full height. Verified on the installed build in
     both states with a real double-click (`open.png`, `open-corner.png`, `closed.png` in
     `.tmp-shot/`).

140. **The spectrum speaks the equaliser's own ten bands, and it can go full screen (1.1).**
     `SpectrumView.HzScale` replaces the even share of the 96 analyser bars with one pillar per
     `AudioProcessor.BandFreqs` band, each pillar the peak of the bars between the midpoints to its
     neighbours (`BandRange`). The halves are mirrored (`BandFor`): the left half counts down 16 kHz →
     63 Hz, the right half counts back up, so the bass meets in the middle. `MainWindow.xaml` sets
     `HzScale="True" ColumnCount="20"` (mono: 20 pillars, ten a half) and the full-screen view sets
     `ColumnCount="10"` with `Stereo` (ten a channel). The spread axis (`DrawAxis`) sits each label in
     its own pillar slot and prints the mirrored order, 16.00 kHz … 63 Hz … 16.00 kHz. The dotted L/R
     columns (`Controls/StereoDotMeter.cs`, deleted, and their grid in the spectrum card) are gone; the
     bars fill the card, and the `MeterCaptionRow` heights are no longer swapped by
     `SetSpectrumExpanded`.

     `FullSpectrumWindow` (new) is a borderless topmost window sized by hand from `SystemParameters`
     (maximising stops at the work area): right-click the spectrum card to open, Esc / right-click /
     double-click to close. `SpectrumAnalyzer` keeps per-channel FFT windows (`SnapshotLeft` /
     `SnapshotRight`, `Compute(source, target)` runs three FFTs per block). The rendering is
     `SpectrumView` itself with `Mirror`, `HideUnlit`, `Stereo`, `FadedGradient`, `MirrorGap`,
     `MirrorRows`, `DropTicks`, `SidePad`, `TopPad`, `CenterPad`, `TileHeight`, `TileGap`, `BarShare`:
     bars in the top half, a black band (`MirrorGap` = screen height × 0.025), then a reflection that
     fades out under an opacity mask. Scale of the wall lives in `FullSpectrumWindow` (currently
     `SidePad 0.20`, `TopPad 0.20` → 60 % of the width, 18 rows, 74 px pillars); it was dialled down
     twice at the user's request.

     Colouring: `BlockBrush` maps the ramp across each pillar's own height so green/yellow/red all
     show on short bars, and the ramp itself is rebuilt per palette in `RebuildFaded()` — the clip's
     sampled stops (`FadedRetroStops`, 22A500 → FF0505) in Retro, and `FadedTintedStops` (written in
     the orange reference palette and passed through `Theme.Shift`) everywhere else, so the wall is
     never retro green on a blue or pink app. The dim trail under a dropping cap is the same ramp at
     22 % brightness. The reflection is a true mirror (positions **and** colours) — an inverted
     red→green reading was built at the user's request and then reverted when they asked for the
     mirroring to match the JPG.

141. **Manual reprinted for 1.1, version bumped, release published.** `manual/manual.html` gains page 9
     *The full-screen visualiser* (two up: Retro and Orange, plus three notes and three tips), page 2's
     contents and every `data-page` after it shift by one (19 pages), page 8 gained *The bands, mirrored*
     and *The whole screen*, page 6's *Live spectrum* paragraph was rewritten off 24 columns / 96 bands,
     and the cover and last page now say 1.1. Every capture in `manual/img/` was retaken from the
     installed 1180 × 706 window (seven `eq-*`, Presets, Processing, both Settings, the ⓘ sheet cropped
     `(0,240,1180,696)`, `spectrum-expanded`, `lyrics-orange` with real lyrics, both compact strips and
     their `(880,0,440,23)` zooms, two full-screen shots cropped `(650,330,2790,1090)`, the six 560 px
     thumbs, and both installer shots taken from the rebuilt setup with **Version 1.1.0** in the
     footer). `Aviqualizer.csproj` carries `<Version>1.1.0</Version>` (the setup takes its version from
     that DLL through `build-setup.ps1 -p:Version=`), and `SetupEngine` writes `DisplayVersion 1.1.0`.

     Printing still needs the DevTools route: `chrome --headless=new --print-to-pdf` exits 0 and writes
     nothing on this machine. The working script (recreate it under `.tmp-manual/` if needed) starts GUI
     Chrome with `--remote-debugging-port=9222 --user-data-dir=<tmp>`, connects a
     `System.Net.WebSockets.ClientWebSocket` to the page target from `http://127.0.0.1:9222/json`, then
     `Emulation.setEmulatedMedia(print)`, `Page.getLayoutMetrics` (content height ÷ 794 = page count),
     `Page.printToPDF` with `preferCSSPageSize`, and `Page.captureScreenshot` per page with
     `captureBeyondViewport` + `clip` — the per-page PNGs are how overflow is caught (page 8 overflowed
     twice and needed 100 px of text cut).

     Screenshot gotchas worth keeping: UI Automation's `BoundingRectangle` is the visible window
     (1180 × 706) and is what the manual shots are cropped to — do **not** add the 27 px shadow margin,
     it shifts every element by 28 px relative to the saved images. Tabs switch reliably through UIA
     `SelectionItemPattern`; real clicks need `SetForegroundWindow` first, and the app's clicks land at
     window offset +1121,678 (lyrics note) / +1084,41 (collapse) / +560,163 (spectrum card). The setup
     window's swatches look like they sit at x 341 in the image but their hit boxes are 22 px wide at
     `1515 + 31k` screen columns and 699-721 rows — clicking the visible circle edge misses them, which is
     also why `mouse_event` at the drawn centre did nothing. Themes were switched by rewriting
     `%AppData%\Aviqualizer\settings.json` (`"Theme"`) and restarting, which does mean the running app
     was killed and relaunched repeatedly for the captures; it was left running on Orange afterwards.

     Shipped: commits `2fef0f9` (spectrum + mirrored order), `a413520` (installer sources + payload),
     `cdea3e9` (manual + 1.1.0), tag `v1.1`, release <https://github.com/Weravi/Aviqualizer/releases/tag/v1.1>
     with `AviqualizerSetup.exe` (10,355,886 bytes) attached.

148. **Routing row, inline help, green ink (1.2.1).** The Start/Stop routing buttons became one tick,
     `RouteCheck` ("Route through cable"), with `_updatingRoute` guarding the programmatic sets; the
     Build-a-cable button became `CableLink`, a hyperlink to `vb-audio.com/Cable` whose hint prints on the
     page's bottom line (the rubber tooltip was moved to the wrapping `TextBlock`, because the balloon
     killer only covers `FrameworkElement`). The ⓘ beside the **Audio routing** heading toggles
     `RoutingHelpPanel` — an in-code overlay in `Grid.Row="0"`, `MaxWidth 832`, stretched, outlined with
     `BezelBlackRim`, kept above the footer row — and `MainWindow_PreviewMouseDown` closes it on a click
     outside (it ignores clicks inside the sheet and on the ⓘ). No `MessageBox` and no WPF balloons are
     left in Settings. `Theme.PillInkColour()` / `InstTheme.PillInk` give the Green palette black button
     and tick ink; the bezel chips glow with a blurred copy of their own housing outline
     (`ChipState.Glow`, `ChipHoverRim`) instead of growing a ring.

149. **The manual's wall page, and "playback buttons".** The two fullscreen pictures on page 9 are now
     the page-10 framing with both wall switches off: captured at 3440 × 1440, cropped
     `-x 557 -y 17 -w 2329 -h 1300 -zoom 0.3877` → 903 × 504 (the small "both off" thumbnail on page 10
     is the same crop at `-zoom 0.19923` → 464 × 259). The section heading "Bare transport symbols" reads
     **Playback buttons**, with the prose, the Retro caption and the "Nothing to hover" card reworded to
     match. `.tmp-shot/music.ps1` renders the bed that replaced the old square tone: ten log-spaced bands
     whose levels swing over ~26 dB on two slow clocks each (plus a kick on the bass bands), rendered in
     C# because a PowerShell sample loop is far too slow. `.tmp-shot/wallframes.ps1` opens the wall and
     captures N frames; `wallscore.ps1` measures each pillar's top; `sheet.ps1` builds a contact sheet;
     `findcrop.ps1` recovers the exact crop/zoom an old manual image was made with by comparing it to the
     raw full-screen capture.

150. **Light-paper edition.** `manual/manual.html?light` adds `html.light` to the root before parse, and a
     scoped `html.light .page:not(.cover) …` block inks every page after the cover for paper (white page,
     `#17130F` text, `#BB5A00` accent, `#FBF8F3` cards, `#E7DFD4` hairlines, light code chips, softer image
     shadows, deeper `#0C7A05/#98700A/#C11400` LED names). The cover is untouched: its rendered PNG is
     byte-identical in both editions (md5 checked). Inline `style="color:#FF8A22"` spans became `.hl`, the
     three LED bolds became `.led-green/-amber/-red`, so the light sheet can retint them. Printed by
     `print-cdp.ps1 -url "…manual.html?light"`; the dark edition is the same source without the query.
     Asset names now pair: `Aviqualizer-Manual-Landscape-Dark.pdf` and `-Light.pdf` (the old
     `…-Landscape.pdf` was renamed with `git mv` and deleted from the release).

151. **Screenshots reference folder that keeps itself in step.** `Aviqualizer/Assets/Screenshots/` holds a
     copy of every image `manual.html` loads (31 PNGs) plus a README. `manual/sync-screenshots.ps1` reads the
     `src="img/…"` references, copies what is new or changed (hash compared), deletes copies the page no
     longer loads, and fails with the filename if the page points at a missing image.
     `.githooks/pre-commit` runs it whenever a commit touches `manual/` and stages the result; it is enabled
     per clone with `git config core.hooksPath .githooks` (set here). The PDF print script calls the mirror
     too. Neither the app's csproj nor the setup project globs `Assets/`, so the folder is never packed —
     verified: build 0 warnings / 0 errors, no new output files.

152. **Release v1.2.1 and the uniform install.** Tag `v1.2.1` sits on `37cd61d`; the four commits after it
     are documentation only (`4f5378c` light edition, `4691b04` bare wall page, `84da448` Dark rename,
     `8d3c771` screenshot mirror). Release assets: `AviqualizerSetup.exe` (10,908,846),
     `Aviqualizer-Manual-Landscape-Dark.pdf` (4,392,219), `Aviqualizer-Manual-Landscape-Light.pdf`
     (4,353,117). Reinstalling `dist/AviqualizerSetup.exe` with **all four options unticked** left the
     machine as it was — no desktop link, no Run value, the cable detected and left alone — and made the
     install folder uniform (`Aviqualizer.exe`, `Aviqualizer.dll`, `Uninstall.exe` all 1.2.1, uninstall
     entry DisplayVersion 1.2.1). Setup clicks used for this, on the 660 × 592 window: option rows at
     x 36, y 198 / 222 / 250 / 278; **Install** at (537, 355); close at (630, 32).

153. **The working folder as of this handoff.** Root holds only `Aviqualizer/`, `Installer/`, `manual/`,
     `dist/`, the two manual PDFs and the four documents. Five loose images from the first release
     (`background.jpg`, `land-preview.png`, `landscape background.jpeg`, `new logo.jpeg`,
     `new tray logo.png`) were deleted by the user and are unreferenced anywhere. `.tmp-shot/` (capture
     harness) and `.tmp-manual/` (print scripts, page renders) are gitignored scratch — recreate them from
     this file if they are gone. There is no test project: verification is the clean Release build plus
     live-app checks.

## Build / run reminders

- **Never close the user's running app.** The user asked for this explicitly after repeated restarts.
  Build, then verify against the freshly built exe straight from
  `Aviqualizer/bin/Release/net10.0-windows10.0.19041.0/win-x64/Aviqualizer.exe` — the app has no
  single-instance guard, so a second window runs fine alongside theirs. Deploy only when the app is
  already closed: `C:/Program Files/Aviqualizer/Aviqualizer.dll` is locked while it runs (copying over
  it fails with "Device or resource busy"). If a build is waiting, say so and leave it; do not taskkill.
- dotnet: `./.dotnet/dotnet.exe` (SDK 10.0.404 locally).
- App: `./.dotnet/dotnet.exe build Aviqualizer/Aviqualizer.csproj -c Release`
- Installer: `powershell -NoProfile -ExecutionPolicy Bypass -File Installer/build-setup.ps1`
- Install silently:
  `Start-Process -FilePath 'dist\AviqualizerSetup.exe' -ArgumentList '/install "C:\Program Files\Aviqualizer" /silent /cable /log "<log>"' -Wait`
- Build fails with `Access to the path '...\dist\AviqualizerSetup.exe' is denied` if an Explorer
  window shows `dist` (preview pane locks the file) or a setup instance is still running.
- Git Bash rewrites `/flag` arguments: always `export MSYS_NO_PATHCONV=1 MSYS2_ARG_CONV_EXCL='*'`.
  With that variable set, `taskkill`/`tasklist` take single-slash switches (`taskkill /F /IM`);
  `//F` is passed through literally and the command fails. Only a *test* instance we launched ourselves
  may be closed that way; the copy of `bin\...\Aviqualizer.exe` only fails with MSB3027 when the build
  output itself is being run, which is why verification copies live in a temp folder or run from the
  build output of the previous run, never from the installed directory.
- `Start-Process -ArgumentList` must be one quoted string, otherwise `/install "C:\Program Files\..."`
  splits and installs to `C:\Program`.
- Icon cache: the .ico is embedded in the exes, so rebuild + reinstall is enough; if Explorer still
  shows old art, restart Explorer and delete `%LOCALAPPDATA%\Microsoft\Windows\Explorer\iconcache*.db`.
- Verifying endpoints needs NAudio: a throwaway console project that references
  `NAudio.dll`, `NAudio.Core.dll`, `NAudio.Wasapi.dll` and prints
  `EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active)` is the quickest check.
  Note `new System.Drawing.Icon(exe, 256, 256)` fails on an exe — use `ExtractAssociatedIcon`.
- The `MMDevices` endpoint keys are owned by TrustedInstaller. Taking them over needs
  `SeTakeOwnershipPrivilege` in a SYSTEM scheduled task plus recursive ownership of the subkeys;
  a plain elevated delete fails. (Only needed for diagnostics — the visibility flag avoids it.)

## Assets

- `AV logo.jpeg` — source wordmark (glyph runs: "AV", "I", "Q", "UAL"; y 619–821).
- `new logo.jpeg`, `avivi logo primary.jpg`, `install.jpg` — additional user art sources.
- `Aviqualizer/Assets/`: `av-wordmark.png`, `av-icon.png`, `aviqualizer.ico`,
  `Fonts/Oxanium-*.ttf` (+ `OFL.txt`, required by the licence).

Git: branch `source`, remote `origin` (which redirects to `github.com/Javi8px/Aviqualizer`), working
history in `CHAT_LOG.md` and the numbered items above.

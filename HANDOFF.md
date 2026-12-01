# Aviqualizer — handoff notes (continue after restart)

Last updated: 2026-12-01, end of session (resume 2026-12-02)

## Where things stand

App and installer are built and installed; nothing is half-applied.

- App source: `Aviqualizer/` (WPF, .NET 10, Oxanium, orange OLED theme, fixed-size window).
- Installer: `Installer/AviqualizerSetup/` → `dist/AviqualizerSetup.exe` (3.94 MB single file,
  WinForms, self-elevating). It grew from 2.9 MB because the .ico is now 419 KB.
- Installed copy: `C:\Program Files\Aviqualizer`, DisplayName "Aviqualizer" (mixed case),
  Start-menu + desktop shortcuts, uninstall entry under `HKLM\...\Uninstall\Aviqualizer`.
- Autostart: `HKCU\...\Run\Aviqualizer` = `"C:\Program Files\Aviqualizer\Aviqualizer.exe" --tray`,
  so logon puts the app in the notification area, no window. `App.OnStartup` reads the switch,
  `MainWindow.StartInTray` calls `EnsureHandle()` (fires `SourceInitialized`, which creates the
  tray icon) and starts the engine without showing. Normal launch opens the window; the tray
  icon reopens it (`ShowFromTray` restores `ShowInTaskbar`).
- Audio state right now: Windows default = `Aviqualizer (VB-Audio Virtual Cable)` (the renamed
  stereo `CABLE Input`); recording side `CABLE Output` active; the 16-channel endpoint is
  **hidden** (see below). The app is running in tray mode.
- Icon: the gold **AVQ** wordmark from `avq.jpeg` (1376x768, gold on pure black). The black is
  keyed to alpha (luma threshold 0.06, source colour kept so the gold stays saturated); sizes up to
  48 px come from an alpha-sharpened copy (halo removed) so the glyph edges survive the downscale,
  64 px and up keep the glow. Trimmed to the glyph bounds, square with 2 % padding, sizes 16-256,
  **BMP entries** (PNG 256 px entries break `System.Drawing.Icon`).
  Caveat: it is a 3:1 wordmark, so the glyphs are only ~5 px tall at 16 px — a monogram would be
  more legible in the notification area.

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
    `ApplyThemeIcon` feeds it `AppIcon.CreateImageSource(64)` — the same source as the taskbar icon,
    the tray icon and the compact bar. One draw, one shape: the header mark can never drift from the
    taskbar/tray/retro-ladder mark, and it recolours on every `Theme.Changed`. Tabs and the window
    buttons still fit at 1180 wide.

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

## Build / run reminders

- dotnet: `./.dotnet/dotnet.exe` (SDK 10.0.404 locally).
- App: `./.dotnet/dotnet.exe build Aviqualizer/Aviqualizer.csproj -c Release`
- Installer: `powershell -NoProfile -ExecutionPolicy Bypass -File Installer/build-setup.ps1`
- Install silently:
  `Start-Process -FilePath 'dist\AviqualizerSetup.exe' -ArgumentList '/install "C:\Program Files\Aviqualizer" /silent /cable /log "<log>"' -Wait`
- Build fails with `Access to the path '...\dist\AviqualizerSetup.exe' is denied` if an Explorer
  window shows `dist` (preview pane locks the file) or a setup instance is still running.
- Git Bash rewrites `/flag` arguments: always `export MSYS_NO_PATHCONV=1 MSYS2_ARG_CONV_EXCL='*'`.
  With that variable set, `taskkill`/`tasklist` take single-slash switches (`taskkill /F /IM`);
  `//F` is passed through literally and the command fails. Kill `Aviqualizer.exe` before every
  build, or the copy of `bin\...\Aviqualizer.exe` fails with MSB3027.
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

No git repository here; everything is uncommitted working files.

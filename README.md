# Aviqualizer — a Windows system equaliser

A desktop equaliser for the Windows sound output. The interface follows the layout
of FxSound's main window (preset and device on top, a wide live visualiser, the
effect column on the left, the band curve on the right) redrawn in the Aviqualizer
palette: true OLED black with orange ember accents and the AV diamond mark.

## What it does

* Captures system audio through a **virtual cable** (VB-CABLE / VoiceMeeter): apps play
  into it, Aviqualizer equalises it and renders to your real speakers, so nothing
  bypasses the DSP. Falls back to WASAPI loopback on the default output when no cable
  is present.
* Runs the **FxSound DSP chain**, ported to C# (see `Audio/FxDsp.cs`):
  * **10-band graphic EQ** — FxSound's band centres (62.5, 116, 214, 397, 735,
    1361, 2520, 4666, 8640, 16000 Hz), ±12 dB, with FxSound's own parametric
    filter design and its low-boost / low-frequency Q limits.
  * **Clarity** (the engine's *Fidelity*) — a 2nd-order Butterworth high-pass at
    ~1.7 kHz driven into a sine curve, mixed back with the dry signal.
  * **Ambience** — the Lex plate reverb (delay lattice with damping and bandwidth
    filtering), decay and mix mapped from the slider.
  * **Surround Sound** — mid/side widening; side gain up to ×3.1 with the mid
    slightly reduced.
  * **Bass Boost** — a 90 Hz peaking bell, Q 2.5, 0–15 dB.
  * **Dynamic Boost** — level-dependent boost into a 0.75 ms look-ahead limiter
    that holds every peak at −0.3 dBFS. Always running, so the output cannot clip.
  * **Volume leveling** — steers loudness toward a target RMS (−18 dBFS at 1,
    −6 dBFS at 4), including FxSound's quiet-passage lift.
  * **Master gain** (−20…+20 dB), **balance**, and **Filter Q** (1–3× the bands' Q).
* Plays the processed audio to the device chosen in the device dropdown.
* Live spectrum visualiser (FFT, 96 log-spaced bands).

The DSP is a port of FxSound's open-source engine
([fxsound2/fxsound-app](https://github.com/fxsound2/fxsound-app), AGPL-3.0),
including the parameter mappings in `dfxpComm.cpp` and the filters in `ptutil/`.
That licence applies to this code too: if you distribute the app, honour AGPL-3.0.

## UI

True black (#000000) surfaces with orange glass accents and glow.

* **Equalizer** — preset and output device side by side, the spectrum panel, the
  five effect sliders (Clarity, Ambience, Surround Sound, Dynamic Boost, Bass
  Boost) and the 10-band curve. Drag a node vertically to change its band, double
  click to zero it, scroll to nudge it; each band shows its gain, frequency and a
  ring that follows the setting. The reset glyph clears the effects.
* **Presets** — General, Music, Movies, Gaming, Speech, Bass Boost, Flat plus your
  own; saving, loading and deleting.
* **Processing** — Volume leveling, Master gain, Filter Q and Balance, with a
  description of every stage.
* **Settings** — audio routing and version info.

Saved presets live in `%AppData%\Aviqualizer\presets.json` (they include the
effect amounts and volume leveling).

## Running it

```bash
cd Aviqualizer
../.dotnet/dotnet.exe run
```

or build a single executable:

```bash
cd Aviqualizer
../.dotnet/dotnet.exe publish -c Release -r win-x64 --self-contained false
```

## Installer

`Installer/build-setup.ps1` publishes the app, packs it (together with the VB-CABLE
package from `Installer/driver/`) into the setup payload and writes the single-file
`dist/AviqualizerSetupv<version>.exe`.

The setup installs to `%ProgramFiles%\Aviqualizer`, adds a Start menu shortcut, an
optional desktop shortcut, an optional run-at-login entry (which starts the app in
the notification area, `Aviqualizer.exe --tray`) and an entry in Apps & features,
and copies itself in as `Uninstall.exe`. The payload covers the
whole app, so nothing downloads at install time.

The default install also sets up the cable: setup runs VB-Audio's own signed
`VBCABLE_Setup_x64.exe -i -h`, renames the cable's playback side to
`Aviqualizer (VB-Audio Virtual Cable)` (the bracketed part is the driver's adapter
name), then hides the 16-channel endpoint the driver always registers
(`CABLE In 16ch` / `CABLE In 16 Ch`) so it stops appearing in the Windows device
list. Disabling that endpoint does not hold - the audio service re-activates it -
but its Core Audio visibility flag does. Setup puts the previous Windows default
device back afterwards.

Uninstalling removes the cable again: the vendor uninstaller runs with `-u -h`, and
setup tells you to restart. VB-Audio's own manual requires that restart - Windows
finishes clearing the driver files then, and reinstalling before the restart fails
because the driver service is still marked for deletion. Presets are kept.

VB-CABLE is free donationware by VB-Audio Software (vb-audio.com/Cable) and is
shipped unchanged; its licence allows bundling and silent deployment as long as it
is credited and not resold.

Silent switches:

```text
AviqualizerSetup.exe /install [folder] /silent /cable /desktop /autostart|/noautostart /launch /log <file>
AviqualizerSetup.exe /uninstall /silent
AviqualizerSetup.exe /dryrun
```

## Making it a *system* equaliser

Windows has no user-mode audio processing object, so a normal application cannot
rewrite what every other app sends to the speakers. It needs to sit **between**
Windows and the hardware, which is what a virtual audio cable provides.

* **Cable routing (works system-wide)** – install [VB-CABLE](https://vb-audio.com/Cable/)
  (free) or VoiceMeeter, then tick **Route through cable** on the Settings tab.
  The app makes `CABLE Input` the Windows default, captures `CABLE Output`,
  equalises it and plays the result to the device chosen in the output dropdown.
  Untick **Route through cable** or close the app and Windows gets its speakers back — the
  previous default device is restored automatically.
* **Loopback (no cable installed)** – the app taps the default output while the
  original audio keeps playing, so you hear the untouched signal with a processed
  copy layered on top. Every adjustment then sounds weak or doubled; the status
  line and the Settings tab say so.
* Apps that pick an output device explicitly (some games, voice chat) bypass the
  cable — point them at the default device.
* **If FxSound is also installed**, its driver adds a virtual "FxSound Speakers"
  endpoint and keeps reclaiming the Windows default. Close FxSound (or leave its
  power off and its output on a device you do not use) before routing through the
  cable, otherwise the two enhancers process the same stream.

Reset clears the graph and the effects.

## Layout

```
Aviqualizer/
├── App.xaml                 ember theme: tabs, sliders, combo boxes, list items
├── MainWindow.xaml(.cs)     window layout, tabs, presets, wiring
├── Assets/
│   ├── av-wordmark.png      gold Aviqualizer wordmark used in the header
│   ├── av-icon.png          AVQ monogram in a gradient square trim, keyed to transparency
│   └── aviqualizer.ico      app/window/taskbar/setup icon (AVQ in square trim, 16-256 px)
├── Audio/
│   ├── AudioEngine.cs       cable / loopback capture → process → render
│   ├── VirtualCable.cs      detects VB-CABLE, VoiceMeeter and FxSound endpoints
│   ├── DefaultDevice.cs     switches the Windows default playback endpoint
│   ├── FxDsp.cs             the FxSound DSP engine port
│   │                        (EQ + leveling, exciter, plate reverb, widener,
│   │                        bass bell, look-ahead limiter, slider mappings)
│   ├── AudioProcessor.cs    public facade and chain order
│   ├── LinearResampler.cs   rate conversion when capture ≠ output rate
│   ├── SpectrumAnalyzer.cs  radix-2 FFT for the visualiser
│   ├── Preset.cs            preset definitions
│   └── PresetStore.cs       user presets in %AppData%
└── Controls/
    ├── EqGraph.cs           band curve with gain labels, frequency labels, rings
    ├── SpectrumView.cs      ember bar spectrum
    ├── ToneSlider.cs        effect / processing amount slider
    └── NameDialog.cs        dark "save preset" dialog
```

Latency is roughly 150–200 ms end to end, which is fine for music but noticeable
for video lip-sync.

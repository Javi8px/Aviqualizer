# Aviqualizer

A system equaliser for Windows. This repository is the download page — grab the setup below.

## Download

* **[AviqualizerSetup.exe](AviqualizerSetup.exe)** — the installer, with VB-CABLE routing included
* **[Aviqualizer-Manual-Landscape.pdf](Aviqualizer-Manual-Landscape.pdf)** — the 14-page user manual
* [Latest release](https://github.com/joeyavivi83-pixel/Aviqualizer/releases/latest) — the same files in one place

Run the setup, then restart Windows if the cable driver asks for it. It installs to `C:\Program Files\Aviqualizer`, adds a Start menu shortcut and an entry in Apps & features. Uninstall with `Uninstall.exe /uninstall /silent`; your presets are kept.

Silent switches: `AviqualizerSetup.exe /install [folder] /silent /cable /desktop /autostart /launch /log <file>`

## What it does

10-band graphic EQ, Clarity, Ambience, Surround Sound, Bass Boost and Dynamic Boost with a look-ahead limiter, volume leveling, master gain, balance, seven colour themes, live spectrum, tray and compact modes, built-in and saved presets.

## Requirements

Windows 10/11 x64.

## Credits and licence

The DSP is a port of FxSound's open-source engine ([fxsound2/fxsound-app](https://github.com/fxsound2/fxsound-app), AGPL-3.0). Corresponding source is available from the maintainer on request. VB-CABLE is free donationware by VB-Audio Software ([vb-audio.com/Cable](https://vb-audio.com/Cable/)), shipped unchanged with credit.

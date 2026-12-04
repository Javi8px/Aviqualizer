# Aviqualizer — release notes

Newest first. Each release gets its own `##` heading (version or `Unreleased` — date) with
`### Added`, `### Changed` and `### Fixed` lists underneath, written for the person using the
app rather than for the code.

## 1.2.1 — 4 December 2026

### Added

- **The routing explanation sits on the page.** The ⓘ beside *Audio routing* now opens a sheet over
  the Settings page instead of a message box: it is drawn in the page's own colours and outline, covers
  the settings column while it is up, closes when you click the ⓘ again or anywhere outside it, and
  never reaches the *Check for updates* and *Donate on Ko-fi* buttons below.
- **The cable download is a link.** *Get VB-CABLE (free)* is a text link beside the routing tick, and
  its hint appears on the bottom line with every other hover text rather than in a floating balloon.

### Changed

- **Routing is a tick box.** *Route through cable* replaces the Start/Stop routing buttons: tick it to
  send Windows through the cable, untick it to hand the speakers back. The help moved behind the ⓘ on
  the heading, so the row is left to the switch and the link.
- **The bezel chips glow instead of growing a housing.** Selecting a metal lights its existing glass
  outline a little brighter; hovering brightens that same glass rim instead of tinting it with the
  bezel metal. The three plates on the Settings page are redrawn to match.
- **Green reads black.** The Green palette's filled buttons, checked tabs and tick marks are black
  rather than white, which the ramp's pale end was swallowing.

## 1.2 — 4 December 2026

### Added

- **A tip jar on the Settings page.** *Donate on Ko-fi* sits in the About corner, under the official
  Ko-fi cup, and opens ko-fi.com/javi8 in the browser. It is the same outlined button as *Check for
  updates*, on its own row above the About line, so the version line stays where it was.
- **Dim Lights.** A sixth slider under Bass Boost pulls the window's own lit colour down towards the
  panel — filled pills, faders, spectrum blocks and the power ring — from 10 (the window as drawn) to
  0 (the deepest dim). It changes no sound; it is there for a dark desk at night, and the black ink on
  a filled pill keeps the muted state readable.
- **The wall can carry the track and the lyrics.** Two switches under Settings → *Full Screen
  Visualiser* decide whether the full-screen view shows the sleeve, title and artist across its top and
  the sung line under the reflection. Both are on out of the box; turn them off and the wall is just the
  bars.

### Changed

- **The theme row shows the app's own mark, one per palette.** The seven round colour discs are gone;
  each theme is now the segmented-bar mark in its clear glass housing, drawn in that palette's own
  colours on the same 34 px tile as the header icon. The theme in use is drawn at full strength and the
  other six sit back at a little over half, so the row itself says which one is on.
- **The "Active theme: …" line is gone.** The swatch row already shows the choice, so the sentence
  under it has been removed and the Bezel Frame switch now follows the row directly.
- **Retro's buttons carry black text.** The filled buttons, the tab labels, the selected preset row and
  the tick in a checked box are black in the Retro palette instead of white, which reads far better on
  the red fills. Every other palette keeps its cream text.
- **The setup window picks a theme the same way the app does.** Its seven gradient pills are replaced by
  the app's glass housing mark, drawn in each palette and dimmed the way the Settings row dims the six
  that are not in use, and its header wordmark now wears the app's own gradient — dark ember to pale
  metal, or the three solid Retro blocks — instead of a diagonal wash across the letters. The rest of
  the window follows: the app's carbon weave behind everything, its 3 px steel bezel round the edge,
  and the folder field and log sitting on the same rounded 40 % smoke cards as the app's panels
  (a 1 px matte black rim over 40 % smoke, 6 px corners). The controls are the app's own too —
  Install is the AccentButton pill (the ember gradient, or Retro's solid red with black ink), Browse
  is the GhostButton plate that only lights its rim, and the tick boxes are the 18 px SquareCheck
  with the bezel rim when empty, the green pill and glowing tick when set.
- **The manual is rewritten for 1.2.** Every app capture is taken again from this build, and the book
  gains a page on the wall's track bar and lyrics, a page on the three bezel metals, a Dim Lights
  before-and-after, the save-preset dialog, and the new installer shots. Requirements now read
  Windows 11 only. 21 pages, A4 landscape.

## 1.1 — 2 December 2026

### Added

- **A help button on the Effects card.** The theme-coloured ⓘ beside the "Effects" title slides a
  sheet in from the left over the five sliders, explaining Clarity, Ambience, Surround Sound,
  Dynamic Boost and Bass Boost; the same button slides it back out. The explanations have moved
  here from the Processing tab, which now describes only the processing sliders it controls.
- **Read the lyrics from the Now playing bar.** A panel folds up out of the bar over the
  effects column and the band curve and shows time-synced lyrics for whatever Windows is playing,
  the sung line lit in the theme colour at the middle of the panel with the lines above and below
  scrolling past it. The panel and the bar are one card — square corners and no dividing line where
  they meet — and it stops a small gap below the spectrum so the visualiser and preset row stay in
  view. The lyrics are centred and set a size larger than before. The lyrics come from
  LRCLIB (lrclib.net), a free open lyrics library — no account, no key — and each track is asked for
  once and then kept on disk, so it works offline afterwards. A track with no lyrics or an
  instrumental says so instead of showing a blank panel. The note-and-lines symbol at the right end
  of the bar opens and closes it; double-clicking the bar or pressing Esc still does the same, and
  the panel carries no footer line.
- Double-clicking the spectrum smoothly grows the visualiser over the lower half of the Equalizer
  page while the effects and faders fade out; double-click again to shrink it back and bring them
  back.

### Changed

- **The window sits in a thin raised bezel.** The outline is now a three-pixel black frame instead of
  the flat one-pixel line: pale light rides the top and bottom lips equally, runs the whole way round
  each corner as a single even fade and hands over to the dark sides with no step, and the bezel drops a
  soft shadow onto the page under the top rim, so the window reads as one panel sitting proud of the
  carbon weave. The band runs right to the window edge, so no sliver of backdrop shows outside it.
  *Settings → Bezel Frame* takes it off altogether — a bare window with no outline at all — and the
  choice is remembered.

- **The bezel comes in three metals.** Under the *Bezel Frame* switch, Silver, Gold and Matte black
  pick what the frame is made of: silver keeps the pale steel lip, gold turns it a warm brass while the
  sides stay dark, and matte black drops the gloss to an almost even charcoal band. The chip in use is
  filled in, and the choice is remembered on the next start.

- **The Bezel Frame switch moved up beside the theme swatches.** It is a look, not start-up
  behaviour, so it now sits directly under *Theme* (with its Silver / Gold / Matte black chips), and
  *Start Aviqualizer with Windows* follows it. The dividing line moved with them: there is none
  between the theme swatches and the bezel any more, and one now separates the bezel from the
  start-up option.

- **The preset list shows every preset without scrolling.** The rows are a little closer together
  and the card hugs them, with Save / Load / Delete sitting directly underneath instead of at the
  bottom of the page, so all seven built-ins and your own presets are visible in one vertical list.
- **The lyrics panel opens in one smooth glide.** The sheet now slides up as a single piece behind
  its own edge instead of the panel growing frame by frame, so the lines no longer step as they
  move; the open takes a little longer (360 ms) and the lyrics fade in when they arrive, instead of
  snapping over the "Looking for lyrics…" line.
- **The window is 54 px shorter.** 760 → 706: the empty band above the equaliser's faders is
  gone — the faders now start almost at the top of their card — and the Settings page's spacing
  was tightened to match, so it still ends above the now playing bar. Nothing gained a scrollbar.
- **The setup window's mark matches the app's.** The installer header now draws the same glass
  housing as the app header, so the two read as the same product.
- **The mark in the header sits in clear glass.** Inside the window, the four bars now stand on a
  glass housing — a wafer of frost, a rim lit at the top left, an inner shade that gives the edge
  thickness, two specular sweeps over the artwork and a soft halo outside the tile. The taskbar,
  tray and Explorer/setup icons keep the original dark tile, which survives a light desktop and
  does not read as a frame on a dark taskbar.
- **The spectrum columns sit closer together.** Half the air between neighbouring pillars is
  gone — 6 px instead of 12 px — so the bars read as a continuous LED wall; the pillars are simply
  wider, with the block thickness and the gaps between blocks untouched.
- **The spectrum card now carries a stereo pair.** At its right end sit two perforated dot
  columns — L and R, lit from the foot with a peak dot that falls behind the level — with their
  captions underneath, inside the card. The pair is centred in the space between the bars and the
  frame, with the same air either side, and its dots start on the bars' top line, meeting the bars'
  foot when the spectrum is spread. The
  dots follow the palette exactly as the bars do (green, amber, red in Retro), and they gain rows
  rather than growing when the spectrum is spread over the page.
- **The spread visualiser has a frequency scale.** When the spectrum fills the page its bars lift
  off the floor onto a 22 px axis — 63 Hz to 16.00 kHz, on the same evenly slotted scale as the
  faders — and the stereo dots' feet line up with the bars' feet, with L, R and the numbers sharing
  one baseline.
- **The lyrics are set much larger.** The sung line is now 33 px with the lines around it at 26 px,
  on a 52 px pitch (was 18.5 / 15 on a 30 px pitch), so the words fill the panel instead of leaving
  most of it empty and read easily from across the room.
- **The Settings page has no scrollbar and nothing to scroll.** The whole page now fits the window,
  so it is one flat page rather than a scrolling one: the sections sit a little closer together and
  the version line at the bottom ends above the Now playing bar, with the wheel doing nothing there.

- **A new mark: the bars are now a spectrum ladder.** The logo in the window header, the taskbar, the
  notification area and the setup window keeps its four bar heights and its cream floor line, but each
  bar is built from stacked segments that line up row for row across the mark — dark ember at the top, a
  pale band, then the theme's accent down to the base. It recolours with the theme swatches exactly like
  the rest of the chrome; Retro draws the green/amber/red ladder. The app, tray and setup all use the same
  drawing, so the icon matches wherever it appears.

- **The setup window's buttons match the app.** Install has the app's accent gradient, pale border and
  soft glow; Browse is the dark outlined secondary button with the same rounded corners; minimise and
  close get the rounded hover plate and white glyph instead of square Windows Forms highlights.

- **Manual refreshed, now 18 pages.** Every app capture was taken again from the current build, the cover
  uses the new alley photograph, and two pages are new: *The effects explanation* (the ⓘ sheet) and
  *Lyrics panel*. The Processing and Retro pages describe the joined panel and the per-tab pill colours.

- **The Processing tab is one panel too.** Its sliders and their notes now share a single card, with each
  note on its slider's row — Volume leveling beside Volume leveling, and so on down to Balance.

- **The effects explanation slides out beside the sliders.** Clicking the ⓘ beside “Effects” brings a wide
  panel out from behind the card and over the band curve, where it holds the five explanations laid out
  like the Processing tab notes. The sliders stay visible and usable on the left, and while the sheet is
  out card and sheet join into one panel with no gap and a single outline; the ⓘ again gives the curve
  back. The words fade in once the sheet has landed, so no letter is ever caught half-cut by its edge,
  and the sliders and their values stay exactly where they are when you click the ⓘ. Each explanation
  sits on its slider's row — Clarity beside Clarity, Bass Boost beside Bass Boost — so the panel reads
  across like a table.

- **The Effects help button wears the square information mark.** Instead of the round Windows glyph it is
  now a rounded square outline holding a bold upright serif “i”, drawn in the button’s own colour so it
  follows the theme and lights up with the hover.

- **Retro's buttons are red and its ticks green.** In Retro the filled buttons (Stop routing, the
  selected metal chip, Save current as…) wore a gradient that starts green, and the outlined ones a
  dark green rim, so the settings page read as a green page. The filled buttons now take the same
  solid red as the Settings tab, glow included, the outlined buttons a dark red rim, and the checked
  boxes are solid green with a green glow. Hovering a filled button now lights its rim in a lighter
  red instead of white, which sat oddly on the red pill. Every other palette is unchanged.
- **Retro gives the header tabs a colour each.** Switching tabs in the Retro theme now shows Equalizer
  in neon green, Presets and Processing in amber and Settings in red: a solid pill with a glow of the
  same colour, the way the slider fills are drawn, instead of the green-to-red gradient pill. Hovering
  a tab lights its outline and glow in that same colour, so the green and amber tabs no longer get a
  red rim. Every other theme keeps the ember gradient and its accent-coloured hover.
- **The lyrics panel closes when you leave the Equalizer page.** Clicking Presets, Processing or
  Settings folds it back into the now playing bar; it no longer stays open over another tab.

- **The lyrics read a little larger on a fixed reading line.** The sung line stays in the middle of
  the panel throughout the song and the words travel down past it, from the first line to the last;
  lines are 15 px with the sung line at 18.5 px (was 14/17.5).

- Double-clicking the spectrum while the lyrics panel is open now folds the lyrics away first, so
  the grown visualiser has the page to itself instead of sharing it with the panel; double-clicking
  it back to its normal size brings the lyrics panel out again when it was out before, so the view
  returns to the state you left. The other direction works the same way: asking for lyrics while
  the visualiser is grown shrinks it back to its usual size first, and the panel opens at its
  normal height instead of stretching over the spectrum.
- **The carbon-weave backdrop is one flat tone.** The texture used to brighten towards the
  middle of the window, so the area between and around the cards looked lighter there. It is now
  the same near-black everywhere, with the weave still faintly visible.
- **The inside of every panel is black again.** The cards, the lyrics panel and the bar's meter
  housing used to pick up a faint tint from the palette — dark green in Retro, dark blue in Blue —
  which read as a green fill behind the controls. They are now the same neutral black in all seven
  palettes, with the carbon-weave texture still faintly showing through.
- The part of a fader above the knob is now black instead of a dim tint of the theme colour, so it
  reads as switched off in every palette.
- The equaliser fader housings and their fill are square at the top and bottom instead of rounded;
  the grip knob stays round.
- The spectrum's LED blocks have square corners instead of rounded ones.
- In the Retro palette the Aviqualizer wordmark is three solid colours — AVIQ green, UALI yellow,
  ZER red — instead of one fading gradient.
- The equaliser faders carry three thin tone lines down each side of the lit fill — darkest at the
  rim and lighter towards the middle, in each palette's own colour — so every column reads with a
  little depth.
- In the Retro palette the equaliser faders are red instead of green, matching the palette's red,
  and their frequency labels are red too — dim red at rest, bright red for the band under the pointer.
- In the Retro palette the Effects sliders are green instead of amber, with the knob grips in the
  same green and a dark green unfilled track.
- In the Retro palette the power switch turns red when the equaliser is bypassed, so the off state
  reads at a glance; the other palettes keep the grey off state.
- Spectrum bars now leave a single lit peak block behind when the level falls: it waits a moment at
  the top, then steps down one LED block at a time until it meets the bar, taking the colour of the
  band it is passing through.
- Hovering a fader now shows a tight glow around that slider's housing instead of highlighting the
  whole column.
- A fader's frequency label now lights in the theme colour on hover, matching the gain value in the
  knob.
- The equaliser faders read as one continuous capsule: the part above the grip is the same
  full-width fill as the part below it, shown in a dim, unlit shade of the theme colour. The tick
  ruler above the knob is gone, so moving a fader simply shifts the line between lit and unlit.
- The gain value now sits inside the fader knob, replacing the three grip lines, and lights up in
  the theme's fader colour while you drag it instead of floating above the slider.
- The fader housing has a black rim and a soft shadow under its top edge, so the sliders sit into
  the panel instead of standing on it.
- A faint lit edge runs around the whole fader housing, finishing the recessed look.

### Fixed

- **The Save preset dialog follows the theme.** It carried the old ember colours as fixed values, so
  it stayed brown and orange in every palette. Its panel, border, title, hint and text now come
  from the theme like the rest of the window, and the empty-name warning is a plain red instead of
  the palette's orange.
- **No coloured line around the window when the bezel is off.** Unticking *Bezel Frame* left a
  one-pixel outline that was drawn in the palette's line colour, so it read as a green rounded line
  in the Green theme — and as a pink, blue or red one in the others. The frame-off window is now
  borderless: the carbon weave runs straight to the window edge and Windows rounds the corners, so
  no line of any colour is left there.
- **Nothing shows outside the bezel.** The metal band used to stop one pixel short of the window
  edge, and that pixel of backdrop read as a thin outline running round the outside of the frame;
  Windows' own one-pixel window border sat in the same place. The band now covers the outermost
  pixel and the system border is switched off, so the first thing at the edge is the metal itself.
- **The Now playing bar has no outline.** Its one-pixel border was drawn in the palette's line colour,
  and because the bar sits at the very bottom of the window its rounded ends showed as a green line
  just above the bottom corners (pink, blue or red in the other palettes) — with or without the bezel.
  The bar and the lyrics sheet that folds out of it now read by their fill alone, in every theme.
- **The spectrum no longer stutters while the lyrics panel is open.** The open panel kept the
  window redrawing on every rendered frame — a per-frame render hook picked the sung line — and the
  visualiser, which steps 25 times a second on its own timer, came out jerky behind it. The lyric
  line is now read from the track's clock a few times a second like the other timers, so the
  spectrum animates exactly as it does with the panel folded away.
- **The equaliser faders respond to the mouse again.** An invisible help-sheet layer stretched over
  the fader card was swallowing every click, so dragging a slider did nothing. Clicking or dragging a
  fader now sets that band as before, and the effects help sheet still slides out over the graph.
- **The lyrics keep scrolling.** A few minutes into a track the panel used to stop drawing below
  the current line — the sung line drifted down to the bottom edge, then the words disappeared,
  leaving a blank panel. The lines now stay in view for the whole song, with the sung line held in
  the middle.
- **Switching the Windows playback device no longer stops the equaliser.** Moving the default
  output from `Aviqualizer (VB-Audio Virtual Cable)` to your speakers (or back) used to stop
  the audio engine with "Aviqualizer would be playing into the device it captures", and it
  stayed off until a device was re-picked in the app. The app now keeps its cable capture
  running while Windows is on another device, shows a short notice that Windows is bypassing
  it, and resumes processing by itself as soon as the cable is selected again. Picking the
  cable in Windows also switches routing on in the app, so the Route / Stop routing button and
  the status text stay in step.
- If the audio engine cannot start (for example the app's output is the same device Windows
  is playing to), it keeps watching for device changes instead of going quiet, so a later
  switch can bring it back without touching the app.
- **The elapsed time no longer jerks backwards.** Some players (browsers in particular) freeze the
  playhead they report while the song keeps going; the old clock trusted every reading and reset
  itself, so the time and the lyrics would jump back. It now keeps its own clock and only re-anchors
  when the player reports a genuinely new position that disagrees with it.

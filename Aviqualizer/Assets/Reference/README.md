# Reference artwork

Pictures of the app's own drawing, exported at a large size so they can be reused (store art,
manual, social posts) without screenshotting the window. Nothing here is loaded by the app;
it is a reference shelf, not a runtime asset.

All of it was rendered by the app itself — `AppIcon`, the `WordmarkBrush` gradient, the bezel
brushes, `PowerButton` and the `BezelChipButton` template — so these images cannot drift from what
the window draws.

## glass/ — the mark in its clear glass housing, 512 × 512 PNG, transparent

The tile the Settings theme row offers, one per palette, at 16× its on-screen size.

`glass-orange.png` `glass-pink.png` `glass-blue.png` `glass-green.png` `glass-red.png`
`glass-purple.png` `glass-retro.png`

## logo/ — the wordmark, transparent PNG

- `wordmark-<palette>.png` — 3440 × 480, the header's 1720 × 240 artwork at twice the size.
- `wordmark-orange-4x.png` — 6880 × 960, four times the header, for print or a hero image.

Same seven palettes as above.

## bezel/ — the window frame in its three metals, 2360 × 1412 PNG

The real frame at 2×: 14 px outer radius, 3 px sides, 5 px lips, the corner tiles over the bends,
black interior.

`bezel-silver.png` `bezel-gold.png` `bezel-black.png`

## chips/ — the Settings bezel chips, 512 × 512 PNG, transparent

The three metal pickers under `Bezel Frame`: the glass tile with that metal's frame corner inside.
Each is drawn at its native 34 px on a 50 px transparent stage — the extra room is for the glow,
which would otherwise be cropped — and scaled up from there.

`chip-silver.png` `chip-gold.png` `chip-black.png` are the unlit chips; `chip-silver-on.png`,
`chip-gold-on.png` and `chip-black-on.png` are the same chips as the metal in use, with the glass
edge lit in white. The light is part of the template, not the palette, so the three chips look the
same in every theme.

## power/ — the header on/off switch, 512 × 512 PNG, transparent

Drawn at its native 32 px and scaled up, so the ring and glyph keep their real weight.

`power-<palette>-on.png` and `power-<palette>-off.png` for all seven palettes. Off is the neutral
grey for the hue themes and red for retro; on takes the palette's accent.

## buttons/ — the checked header tab, 960 × 368 PNG, one per palette

The tab as the window draws it: the squared bevel and the left-to-right ramp, captured at 8× from
its real 120 × 46 crop of the header strip, so the strip's own plate is in the picture too.

`tab-orange.png` `tab-pink.png` `tab-blue.png` `tab-green.png` `tab-red.png` `tab-purple.png`
`tab-retro.png`

Retro keeps the ladder's flat colour with black ink; every other palette wears the shifted ember
ramp with the light ink.

## tab-buttons.png — the header-tab mock, 90 × 21 PNG

The hand-drawn reference the checked header tabs follow: squared corners, a four-step rim that
darkens inwards, and a face that brightens from left to right. The only picture on this shelf the
app did not draw — the window builds the same bevel out of the tab's own fill rather than the
mock's flat browns (see `Theme.TabCentreGradient`), so the rim keeps the palette's hue.

## Palettes

`orange` (reference, hue 24), `pink` (330), `blue` (205), `green` (140), `red` (2),
`purple` (275), `retro` (the three-colour spectrum ladder: green `#22D40F`, yellow `#FFD400`,
red `#FF2A14`).

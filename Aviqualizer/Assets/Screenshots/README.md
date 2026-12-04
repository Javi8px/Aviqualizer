# Manual screenshots

Reference copies of every picture the user manual prints — the 31 images `manual/manual.html`
loads from `manual/img/`.

They are copies, not the originals: `manual/img/` is the live set the manual and the PDFs are
built from, so a reshoot means replacing the files there and letting the mirror catch up:

    powershell -ExecutionPolicy Bypass -File manual/sync-screenshots.ps1

The mirror reads the `src="img/…"` references in `manual/manual.html`, copies anything new or
changed, and deletes copies the page no longer loads. It also runs by itself before any commit
that touches `manual/`, through `.githooks/pre-commit` — enable that once per clone with
`git config core.hooksPath .githooks`.

How they were taken (Aviqualizer 1.2.1):

- App shots are window captures of the running 1180 × 706 window, taken while audio was playing
  so the meters and spectrum are lit.
- `fullscreen-*`, `wall-*` and `detail-*` come from the full-screen wall on a 3440 × 1440 display,
  cropped to the wall's content box.
- `thumb-*` are the seven theme marks; `bezel-*-corner` are the frame's top-left corner plates.
- `installer-*` are the setup window at 660 × 592.

The cover photograph the manual uses (`manual/img/cover.jpg`) is not here: it is not a screenshot.

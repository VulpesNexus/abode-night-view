# Abode Night View

[![build](https://github.com/VulpesNexus/abode-night-view/actions/workflows/build.yml/badge.svg)](https://github.com/VulpesNexus/abode-night-view/actions/workflows/build.yml)

A display-only dimmer for Adobe document viewports for those late-night crunching sessions.

*Please remember to turn it off when doing print preparation or color proofing.*

It lays a black, click-through window over each open document in InDesign, Illustrator, InCopy, Photoshop, and Acrobat. The page gets darker. The document itself, the panels, the menus, and the rest of your desktop stay as they are.

<p align="center">
  <img src="docs/dimming.png" alt="InDesign with the same document twice: on the left the page is white, on the right it is gray, with the toolbars, panels, and rulers identical in both" width="900">
</p>

The same InDesign document, a keystroke apart. The page goes from 255 to 204, and everything around it is pixel-identical; [how that was measured](docs/compatibility.md#the-dimming-is-exact).

---

## Start it

Get *AbodeNightView-….exe* from the [latest release](https://github.com/VulpesNexus/abode-night-view/releases/latest) and run it: one file, 480 KB, no installer, and no admin rights. It is unsigned, so SmartScreen will warn on first run: *More info* > *Run anyway*.

A certain fish appears in the tray. Its menu has everything:

- *Enabled* switches the dimming on and off, *Schedule* does that by the clock, and *Strength* says how dark it gets.
- *Targets* says which programs are dimmed, and *Region* how much of their windows.
- *Shortcuts...* sets keyboard shortcuts of your own. [None is bound out of the box](docs/design-notes.md#why-no-shortcut-is-bound-out-of-the-box).

The settings lie beside the program and [come along to a new version](docs/usage.md#settings). [Usage](docs/usage.md) explains the rest.

---

## What gets dimmed

Every visible document gets an overlay of its own, also when several are tiled or float in windows of their own.

| product | what the overlay covers by default | rulers dimmed | on by default |
|---|---|---|---|
| InDesign | the canvas: page *and* pasteboard, inside the rulers and scrollbars | no | yes |
| Illustrator | the canvas: artboards *and* pasteboard | yes, if shown | yes |
| InCopy | the whole document viewport | yes, if shown | yes |
| Photoshop | the whole document viewport, image and pasteboard | yes, if shown | **no** |
| Acrobat | the page area, inside the scrollbar | n/a | yes |

Photoshop starts switched off because its viewport is mostly [the image itself, not paper](docs/design-notes.md#why-photoshop-is-off-by-default). The rulers depend on [how each program lays out its windows](docs/compatibility.md#rulers).

### Also dim

Some other places show the page as white as it is. They stay that way unless you tick them under *Also dim*:

- **Previews in dialogs:** the picture in *Image Size*, the blur filters, *Export As*, *Free Distort*, *Print*, the options for placed files, and [many other dialogs](docs/compatibility.md#previews-in-dialogs) of all five programs. Color pickers, swatches, and *Camera Raw* are left alone, and so is everything doubtful.
- **Navigator panel** of Photoshop and Illustrator.
- **Page thumbnails** of Acrobat, in the panel of that name and in *Organize Pages*.

If a preview stays bright, [*Diagnostics...*](docs/usage.md#diagnostics-and-what-to-send-with-a-bug-report) says why.

---

## Color-critical work

**Switch it off before you judge a color, a proof, or a black point.** Nothing changes in your document or in an export, but everything in the viewport looks darker than it is, and its contrast and saturation seem different as well. It is a comfort filter, not a color-management tool, and it does not pretend to be one.

---

## Safety check

- **It never touches a document.** It asks Windows where the windows are and places its own above them. It sends nothing to an Adobe program, loads nothing into one, and opens no document.
- **It looks at no pixels, unless you tick *Previews in dialogs*.** Then, except in Acrobat, it looks at the picture of an open dialog to find the preview. That is done in memory only, and nothing of it is kept, written, or sent.
- **It installs nothing.** No registry entry, no service, no startup entry, no admin rights, no network, and no telemetry. It writes its settings, a copy of them in your profile, and the reports you ask for.

The full [Safety check](docs/safety.md) says exactly what is read and when, and how to verify it yourself.

---

## Compatibility

Windows 10 21H2 or later. Tested with InDesign, Illustrator, Photoshop, and InCopy 2026 and 2027 and with Acrobat 26, on Windows 11. There is no list of versions in the program: a later Adobe release works as long as its windows are built the same way, and *--probe* says what is missing if they are not.

[Compatibility](docs/compatibility.md) has what was tried and how, and the [known limitations](docs/compatibility.md#known-limitations).

---

## Documentation

| | |
|---|---|
| [Usage](docs/usage.md) | The tray menu, the schedule, shortcuts, settings, the command line, and what to send with a bug report |
| [Safety check](docs/safety.md) | What the program does, what it reads, and what it leaves alone |
| [Compatibility](docs/compatibility.md) | What was tested, on what, how sure — and the known limitations |
| [Design notes](docs/design-notes.md) | Why it is like this: the one filter, the modes that were removed, and the wording in the tray |
| [Internals](docs/internals.md) | The compositor math, the adapters, z-order, input, tracking, and how a preview is found |
| [Development](docs/development.md) | Building, verifying it yourself, performance, and the repository layout |

[CHANGELOG.md](CHANGELOG.md) is the release history, [FEASIBILITY.md](FEASIBILITY.md) the engineering log, and [MACOS.md](MACOS.md) a shelved study for macOS.

---

## License

[GNU General Public License](LICENSE), version 3 or later (`GPL-3.0-or-later`): you may use it, read it, change it, and pass it on, and anything you pass on carries the same freedoms and the same source. It comes with **no warranty**.

Copyright © 2026 Vixen420.

Bugs and Adobe versions that will not attach: [Issues](https://github.com/VulpesNexus/abode-night-view/issues) — attach the output of *--diagnostics* and, if a product refused to attach, *--probe*.

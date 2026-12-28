# Abode Night View

[![build](https://github.com/VulpesNexus/abode-night-view/actions/workflows/build.yml/badge.svg)](https://github.com/VulpesNexus/abode-night-view/actions/workflows/build.yml)

A display-only dimmer for Adobe document viewports for those late-night crunching sessions.

*Please remember to turn it off when doing print preparation or color proofing.*

**Abode Night View** parks a black, click-through, layered window over each Adobe document canvas and lets the Windows compositor multiply it down. The panels, the menus, the toolbar, and everything else on your desktop are untouched. Whoever wants to can switch on more: the previews in dialogs, the *Navigator* panel, and the page thumbnails in Acrobat.

**It never modifies a document.** It reads window geometry and paints its own windows. It does not open, script, message, hook, or inject into any Adobe application, and nothing it does can reach a saved file or an export. As it comes, it looks at nothing that another program has drawn. Only with [the previews in dialogs](#also-dim) switched on does it look at the picture of an open dialog, in memory only, and nothing of it is kept, written, or sent. The [Safety check](#safety-check) says exactly what is read.

<p align="center">
  <img src="docs/dimming.png" alt="InDesign with the same document twice: on the left the page is white, on the right it is gray, with the toolbars, panels, and rulers identical in both" width="900">
</p>

The same InDesign document, a keystroke apart. The page goes from 255 to 204; the toolbar, the panels, the rulers, and the rest of the desktop are pixel-identical. The pasteboard is part of the canvas, so it dims with the page. That is the whole product: the dimming is applied to the document viewport, to what you have ticked under *Also dim*, and to nothing else. The ratio is measured, not asserted — the numbers for all five products are in [Compatibility](docs/compatibility.md#the-dimming-is-exact).

---

## Start it

```text
AbodeNightView.exe          start it; a certain fish appears in the tray
tray icon's Enabled item    on / off
tray icon's Schedule item   on and off by the clock, on a range you set
```

One file, 480 KB — no installer, no admin rights, no runtime to download. Settings land beside the executable, so the folder is portable, and a copy in your profile carries them over to a new version run from another folder; see [Settings](docs/usage.md#settings). It is unsigned, so SmartScreen will warn on first run: *More info* > *Run anyway*.

**No keyboard shortcut is bound out of the box**, on purpose — a global hotkey is taken from every program on the machine, not just from Adobe, and no combination is free of AltGr, free inside Adobe, and present on every keyboard at once. Set your own through the tray icon, under *Shortcuts*; the editor tells you what each one would cost you on *your* keyboard. See [Shortcuts](docs/usage.md#shortcuts).

---

## What gets dimmed

One overlay per **visible document viewport** — not per application. Two documents tiled side by side get two overlays, and a document that floats in a window of its own gets one there; four applications get four; an application with no document open gets none.

| product | what the overlay covers by default | rulers dimmed | on by default |
|---|---|---|---|
| InDesign | the canvas, inside the rulers and scrollbars | no | yes |
| Illustrator | the canvas: artboards *and* pasteboard | yes, if shown | yes |
| InCopy | the whole document viewport | yes, if shown | yes |
| Photoshop | the whole document viewport, image and pasteboard | yes, if shown | **no** |
| Acrobat | the page area, inside the scrollbar | n/a | yes |

You can change the region per product through the tray icon, under *Region*: *Canvas only*, *Document viewport* (adds rulers and scrollbars), *Application client area*, or *Whole window*.

Photoshop starts switched off deliberately, and the ruler column is a consequence of how each application lays its windows out rather than a policy — both are explained in [Design notes](docs/design-notes.md#why-photoshop-is-off-by-default) and [Compatibility](docs/compatibility.md#rulers).

### Also dim

Some other places show the page as white as it is, next to a dimmed document. They are left alone unless you tick them, under *Also dim* in the tray menu. Each works in the products it names, if these are ticked under *Targets*.

- **Previews in dialogs.** The picture is dimmed like the document, and the rest of the dialog stays as it is. In Photoshop, that is *Image Size*, *Color Range*, the blur filters and most others, the *Filter Gallery*, *Liquify*, *Export As*, and the print dialog; in Illustrator *Print*, *Free Distort*, and the options for brushes and for imported files, among others; in InDesign and InCopy the options for placed files, and in InDesign *Print* and *Print Booklet*; in Acrobat *Print*, *Set Page Boxes*, *Watermark*, and some more. Lists, swatches, and whatever colors are chosen from are left alone, *Camera Raw* as a whole, and so is everything doubtful. To find the picture, the program has to look at the dialog, except in Acrobat; see the [Safety check](#safety-check).
- **Navigator panel** of Photoshop and Illustrator. The page in it is dimmed by its place, docked or not. No picture of it is read.
- **Page thumbnails** of Acrobat, in the panel of that name and in *Organize Pages*. They are dimmed by their place as well.

**Nearly all of this has been tried by a script**, with made-up pages, at 100 % scaling, and with the interface in English: in Photoshop, Illustrator, and InDesign 2026 and 2027, in InCopy 2027, and in Acrobat 26.3. It was also used by hand for an evening, on December 28, 2026, with all three switched on, and nothing wrong was noticed. Which programs and dialogs were opened was not written down. [Compatibility](docs/compatibility.md#previews-in-dialogs) has the list of dialogs, and what to expect in another language. If a preview stays bright although it is switched on, the report says why: see [Diagnostics](docs/usage.md#diagnostics-and-what-to-send-with-a-bug-report).

---

## Color-critical work

**Disable Abode Night View for color-critical visual judgment.**

It changes nothing in your document and nothing in an export. It does change what you see: a neutral multiply of every pixel inside the viewport. Tone, contrast, and apparent saturation are all affected. Switch it off through the tray icon, under *Enabled*, or with a shortcut of your own — before you judge a color, a proof, or a black point.

It is a comfort filter, not a color-management tool, and it does not pretend to be one.

---

## Safety check

If you want to satisfy yourself before running it on a machine with unsaved work:

- **No injection.** `SetWinEventHook` is called with `WINEVENT_OUTOFCONTEXT` and a null module handle — the callback runs in *this* process. No DLL is loaded into any Adobe application.
- **No hooks into input.** `RegisterHotKey` only; no `WH_KEYBOARD_LL`, no `SetWindowsHookEx` of any kind, no synthetic input.
- **No persistence.** Nothing is written to the registry, no service, no scheduled task, no startup entry. The only files it creates are its own *.ini*, a copy of it in *%APPDATA%\AbodeNightView* that a new version starts from (none with *--portable*), and the reports you ask for.
- **No network.** There is no socket, no HTTP client, no telemetry.
- **No elevation.** No manifest requests it and nothing needs it.
- **No writes to Adobe.** It calls window *query* APIs and positions its own windows. It never sends a message to an Adobe window, never posts input to one, never scripts one, and never opens a document.
- **No look at pixels, unless you ask for it.** As it comes, the program goes by windows alone, by their rectangles, classes, and styles, and in Acrobat by the names that it gives to its views, and looks at nothing that another program has drawn. The *Navigator* panel, the page thumbnails, and the previews in Acrobat's dialogs, if you tick those, are found in the same way. The one exception is *Previews in dialogs* in the other products, because a preview is not a window there. With that ticked, the program copies the picture of the dialog into memory, searches it for a rectangle, and overwrites it, together with everything that the search has written down about it. That is done only while a dialog of a ticked product is open: ten to thirty times in the first six seconds, some 75 times if it cannot be searched yet, every second and a half after that, and more often for a moment after its layout has changed. In a dialog whose preview is known by its place, such as *Print* in Illustrator or InDesign, only that place is copied, with the edges of the dialog and its text fields, and that every 0.4 s later on as well. *Camera Raw*, *New Document*, and the file dialogs of Windows (*Open*, *Place*, *Save As*) are left alone altogether. Nothing of the picture is kept, written, or sent. What remains until you exit is where the rectangles were, and a few numbers about each, such as how much of it is bright; *Diagnostics...* shows them. The code is [one short file](src/DialogPicture.cs).
- **What such a picture can hold besides the dialog.** The program reads that one window and never the screen. But whatever an application has yet to paint in it is a copy of what the screen shows in its place, other programs included. So after a dialog has opened, after each change of its size, and when it comes back from beyond the edge of the screen, the program waits until the application says that it has painted it, however long that takes. Then it copies only the edges and the controls at first, and the rest once these show that the dialog is there, or after two seconds. An application that says so too early can still make it copy what the screen shows in that place. That stays in memory, is overwritten after the search, and is never kept and never sent. A part that the graphics card draws is never painted at all, so every window in a dialog that is not known to be painted is left out of the copy, and a dialog that mostly consists of such windows is not looked at.
- **Photographs only on request.** *--verify* and *--baseline*, which measure the dimming, photograph the document view on the screen and the strips beside it, and *--shot*, which the tests use, photographs the part of the screen it is given. They run when you start them, and at no other time.

The whole Win32 surface is 67 imports, all documented functions: window, DPI, monitor, bitmap, and DWM calls, plus a few for the console, the keyboard layout, the notification area, and renaming the settings file into place. *--diagnostics* lists which of them this machine actually has.

You do not have to take any of that on trust either — [*--verify*](docs/development.md#verifying-it-yourself) measures it.

---

## Compatibility

InDesign, Illustrator, InCopy, Photoshop, and Acrobat **2026 are tested and measured** on Windows 11; the Windows floor is Windows 10 21H2. InDesign, Illustrator, and Photoshop **2027 were tested by hand and with a script**, InCopy 2027 with the script, without measuring the light, and behaved the same. There is no version whitelist anywhere in the source — a product is recognized by structure, so a future Adobe release attaches normally if it still looks the same, and *--probe* says exactly which step failed if it does not.

Full matrices, evidence levels, and known limitations: [docs/compatibility.md](docs/compatibility.md).

---

## Documentation

| | |
|---|---|
| [Usage](docs/usage.md) | The tray menu, the schedule, shortcuts, settings, the command line, and what to send with a bug report |
| [Compatibility](docs/compatibility.md) | What was tested, on what, how sure — and the known limitations |
| [Design notes](docs/design-notes.md) | Why it is like this: the one filter, the modes that were removed, and the wording in the tray |
| [Internals](docs/internals.md) | The compositor math, the adapters, z-order, input, tracking, and how a preview is found |
| [Development](docs/development.md) | Building, verifying it yourself, performance, and the repository layout |

Further reading: [FEASIBILITY.md](FEASIBILITY.md) is the engineering log — what was tried and what it measured. [MACOS.md](MACOS.md) is a shelved macOS feasibility study. [CHANGELOG.md](CHANGELOG.md) is the release history.

---

## License

**GNU General Public License, version 3 or later** (`GPL-3.0-or-later`). The full text is in [LICENSE](LICENSE); every source file carries an SPDX header; the *About* box shows the notice with the license linked, which is the form the GPL itself asks for.

In short, and without replacing the text: you may use it, read it, change it, and pass it on, and anything you pass on carries the same freedoms and the same source. It comes with **no warranty**, which is not boilerplate here — this is a utility that draws over other programs' windows, and the [Safety check](#safety-check) above is what is offered instead of a promise.

Copyright © 2026 Vixen420.

Bugs and Adobe versions that will not attach: [Issues](https://github.com/VulpesNexus/abode-night-view/issues) — attach the output of *--diagnostics* and, if a product refused to attach, *--probe*.

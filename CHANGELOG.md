# Changelog

All notable changes to Abode Night View. The engineering log — what was tried, what it measured, and what was rejected on the strength of that — is in [FEASIBILITY.md](FEASIBILITY.md); this file is the short version.

Versions follow [semantic versioning](https://semver.org/). The version is written in exactly one place, `src/AssemblyInfo.cs`, and everything else — `--version`, the *About* box, the tray header, Explorer's *Details* tab — reads it back out of the built binary's own version resource.

---

## 1.6.0

The page stays covered while you work, and other places that show it can be dimmed along with it.

### Added

- **The preview pictures in Photoshop's dialogs can be dimmed, if you switch that on.** *Image Size*, *Color Range*, the blur filters and most others, the *Filter Gallery*, *Liquify*, the print dialog, *Save for Web*, and *Export As* show a preview, which glares next to the dimmed document. With *Previews in dialogs* ticked under *Also dim* in the tray menu, the picture is dimmed like the document; the rest of the dialog stays as it is. The dimming follows the dialog when it is moved or resized, stays when the preview shows something dark, is there at once when the same dialog is opened again, and is gone the moment the dialog is. Lists, graphs, swatches, color fields, and tables of colors are left alone, *Camera Raw* as a whole, and so is everything doubtful: a preview that stays bright is an annoyance, but a color field that is dimmed shows wrong colors.

  It is off as it comes, and needs Photoshop to be ticked under *Targets*. The first notification after the update says that there is something new. *--previews=on* and `previews=1` in the settings file switch it on as well.

  **To find a preview, the program has to look at the picture of the open dialog.** Without this switch, it goes by windows alone, as before, and looks at nothing that another program has drawn. The picture stays in memory, only for the search, and only of a dialog of a ticked product; nothing of it is kept, written, or sent. Parts of a dialog that the graphics card draws are left out of it, because Windows hands out what the screen shows in their place. The [Safety check](README.md#safety-check) has the details.

  **This has been tried in Photoshop 2026 (27.11.2) and 2027 (28.0.1) by a script**, with made-up pages and at 100 % scaling. It was also used by hand for an evening, on December 28, 2026, with everything under *Also dim* switched on, and nothing wrong was noticed. Which programs and dialogs were opened was not written down.

- **So can those in the dialogs of Illustrator, InDesign, InCopy, and Acrobat**, with the same switch: *Print*, *Print Booklet*, *Free Distort*, the options for brushes and for imported and placed files, *Set Page Boxes*, *Watermark*, and some more. [Compatibility](docs/compatibility.md#previews-in-dialogs) has the list. In the first three, the program knows the sizes of these dialogs in English. In another language, it goes by the size of the preview, which most of them keep there; that has only been tried with made-up dialogs. In Acrobat, a preview is a window, and no dialog is looked at. With the interface in English, a script has tried this in Illustrator and InDesign 2026 and 2027, InCopy 2027, and Acrobat 26.3.

- **A document that floats in a window of its own is dimmed like any other** in Illustrator, InDesign, InCopy, and Photoshop. Until now, it was left out there. InDesign's *Story Editor* is such a window, too. A script has tried it in all of these, in 2027 and, but for InCopy, in 2026.

- **The Navigator panel of Photoshop and Illustrator can be dimmed as well**, which shows the whole page all the time. It is off as it comes, too: *Navigator panel* under *Also dim*, *--navigator=on*, or `navigator=1` in the settings file switches it on. It is dimmed by its place, docked, floating, or as the flyout of an icon, down to the line over its zoom field; no picture of it is read. A script has tried it in Photoshop 2026 and 2027, docked and floating, and in Illustrator 2026 and 2027 as well.

- **And so can the page thumbnails of Acrobat**, in the panel of that name and in *Organize Pages*: *Page thumbnails* under *Also dim*, *--thumbnails=on*, or `thumbnails=1`. Off as it comes. They are told by their names and dimmed by their place, without a look. A script has tried both in Acrobat 26.3.

- *Diagnostics...* under the tray icon lists the last twenty different dialogs with their size, their controls, and every rectangle that could have been a preview, with the reason why it was dimmed or not. No title, no text, and nothing of a picture is in it. *--probe* names the class of window that is taken for a dialog.

- A setting that is on or off understands `on` and `off` as well, in any case.

### Fixed

- **A window of an application can no longer stay hidden because of this program.** An application may hide its window and show it again within a few milliseconds, as to change something about it. If an overlay on that window was destroyed in the same moment, Windows left the window hidden: the whole application was gone from the screen, with its documents in it, although it went on running. Exiting this program at the wrong moment could do the same. 1.5.1 has this fault as well. It was found with windows made up for it, and whether an Adobe application ever does this so quickly is not known. Overlays are now kept until the exit, and destroyed one second after they have been taken off their windows.

- **A change in the tray is no longer lost when another program reads the settings file at that moment.** Most programs let nobody write to a file while they read it, if only for a few milliseconds. The save failed then, and nothing tried it again, so the next launch had the old setting unless something else had been changed in the meantime. A save now waits for up to 0.2 s, and if that is not enough, it is tried again during the next minute and on exit. A launch that finds the file locked waits for as long, instead of running with defaults at once.

- **While one Adobe application is busy, the others no longer wait for it.** The tie that keeps an overlay on top of its application window also joined the mouse and keyboard input of all applications that had one. While one of them was computing, a click into another one arrived only when it was done, and after a click on the tray icon, the dimming stood still everywhere until then.

- **Clicking, zooming, and moving panels no longer make the dimming flicker.** Each overlay is tied to its application window so that Windows keeps it on top. When Windows refused that tie once, which it does for a window that is just closing, the overlay did without it until the program was restarted, and every click then showed the undimmed page for up to a quarter of a second. A refused tie is now asked for again a second later, and *--diagnostics* counts the refusals.

- **No bright edge runs along any more while a window or a dock of panels is made wider or narrower.** The application gives the page its new place after everything else, and the dimming followed up to a quarter of a second later, at every step. It follows within a few hundredths of a second now.

- **Opening another document or application no longer uncovers the page you are on.** The new window could be given the overlay that lay on another page, which stayed bright until it got a new one.

- **Two documents side by side both stay dimmed while the window is made smaller.** One of the two pages could be bright for two seconds or more. That was found and tried with windows made up for it.

- **A burst of window movement no longer makes the dimming blink.** While an application rebuilds its document view, the overlay waits for it. That wait was meant to last about a second but was counted in window events, and moving a window or a panel used it up within milliseconds.

- **An Adobe application no longer stays undimmed because of the process number it got.** Windows gives the number of a program that has ended to a new one. The name that went with it was kept, so that an Adobe application with such a number was taken for the other program until *Re-scan for Adobe applications* or a restart.

- **An application that hangs no longer leaves dark rectangles behind.** Windows then shows a picture of its window, which can be moved and minimized. The dimming stayed where the window had been, on the bare desktop, until the application answered. It now goes as soon as that picture is somewhere else.

---

## 1.5.1

A report made to be attached to a public issue no longer carries window titles, and the schedule respects what was set by hand.

### Changed

- Counts agree with their number: the notification says "1 overlay is active" where it said "1 overlay(s) active", *--diagnostics* says "2 windows" where it said "2 window(s)", and *--verify* does the same for its own counts. The notification and *--diagnostics* put "Shortcuts" in quotation marks, and *--help* lists *--off*.

### Fixed

- **The windows fit their text above 100 % display scaling.** The *Schedule* and *Strength* windows kept their size while their text grew: at 125 % the sentence under the *Strength* slider was cut off, and at 150 % the second line of both sentences under *Schedule* was missing. In the *Shortcuts* window, the last line of the introduction lost the tails of its letters at most scalings. All four windows now grow with the display; at 100 % they look as before.

- **The *Shortcuts* window receives a combination that is already in use.** Your shortcuts stayed active while it was open, so pressing the one for *Quit* closed the program, and a combination could not be moved from one row to another. They are now released until the window closes. *Apply* changes everything or nothing, says so when two rows share a combination, and *Tab* and *Shift+Tab* move between the boxes instead of being captured.

- **`--probe` no longer writes window titles.** For a running product with no window of the expected class, it listed every visible window of that process with its title, and an Adobe window's title can carry the name of the open document, in a report the issue form asks people to attach. The list now gives the class and the rectangle only.

- **`--schedule=off` keeps the stored range.** It switched the schedule off and also put its range back to 20:00 – 07:00, which the next save wrote to the settings file.

- **Setting the clock no longer undoes a manual override.** Any change of the system time, even a correction by a second, put the dimming back to what the schedule said. It now acts only when the new time is on the other side of a boundary, as it does the rest of the time.

- **Values given on the command line are no longer saved.** They were meant for one launch, but the next save, a click on *Enabled* for example, wrote them all to the settings file: after a start with *--products=indesign*, the other products stayed switched off. This covers *--on*, *--off*, and *--schedule=* too.

---

## 1.5.0

Settings survive an update, and a save can no longer damage them.

### Added

- **Updating keeps your settings.** Every save also writes a per-user copy to *%APPDATA%\AbodeNightView\AbodeNightView.ini*, and each launch brings that copy up to date. A copy with no *AbodeNightView.ini* beside it, such as a new version unzipped into a folder named for its version, starts from the per-user copy instead of from defaults, and its startup notification says so. A file beside the executable still wins, a Night View 1.0 file included. A launch that cannot read the settings it should start from, because a file is locked or a redirected *AppData* is offline, runs with defaults, says so, and saves nothing, so those defaults never replace the settings on disk.

- **Coming from 1.4.3 or earlier, the old version's settings are found next to the new one.** Those versions wrote no per-user copy. On a machine that has never had one, the first launch looks in release-named folders next to its own folder, next to the *Extract All* wrapper around it, and one level inside either, so the old and new versions may have been unpacked in either shape or one inside the other. Only a file that Save wrote counts, the most recent one is carried over, and it is left untouched. Nothing else on the disk is read, and once the per-user folder exists the search never runs again, so deleting both settings files still returns to defaults. `Audit.exe --selftest` proves it against *tests\fixtures\AbodeNightView-1.4.3.ini*, a file written by the 1.4.3 release binary, in every one of those layouts.

- **`--portable` keeps everything in the executable's folder.** Nothing is read from or written to *%APPDATA%*, no earlier version is looked for, and an unwritable folder reports failed saves instead of falling back. *Audit.exe* and *tests\verify-overlay.ps1* always pass it, so a test run cannot inherit or overwrite the settings of the person running it.

- *--diagnostics* reports the per-user copy and where this launch's settings were carried over from. Every path in its settings rows, and every error message that may quote one, now writes *%APPDATA%* and *%USERPROFILE%* in place of the folders that name the account, since the report is what an issue asks for.

### Fixed

- **A save can no longer leave a damaged settings file.** Saves wrote a temporary file and then copied it over *AbodeNightView.ini*, under a comment saying that a power loss would leave the old file intact. The copy truncated the file and rewrote it in place, and nothing was flushed, so a crash or a power cut shortly after a change could leave a zero-filled file that loaded as defaults. A save now flushes the new file to the disk and renames it over the old one with `MoveFileEx`, a single journaled operation on NTFS; the self-test checks that the settings file is a new file afterward, not the old one rewritten. The rename is refused while another program has the file open. With delete sharing, the file is swapped in by `ReplaceFile` instead; without it, the file is rewritten in place and flushed. Either way *--diagnostics* says so.

- **A held strength shortcut no longer saves on every step.** Each save flushes two files on the UI thread, about 15 ms a save on an NVMe drive and more on a USB stick, and a held key repeats about 30 times a second. The steps are now saved once, half a second after they stop. Exiting, signing out, restarting, and shutting down all write a pending save first, and clicks still save at once.

---

## 1.4.3

- **The tray wording now identifies items without implying a menu hierarchy.** The executable’s shortcut, audit, and notification messages say that an item is under the tray icon. The manuals and issue forms use the same wording.

- **Diagnostic commands now preserve redirected output.** A GUI-subsystem executable launched by a release harness uses its supplied output stream rather than creating an invisible console and waiting for input.

- Documentation now consistently marks interactive labels and keys, uses American spelling and serial commas, and reserves arrows for transformations.

---

## 1.4.2

One change, in the *About* box.

- **The product name is the link to the source, and the `Source code:` line is gone.** The repository stood in the dialog twice: once as that line and once as the link the line had been turned into. The URL was also the longest string in a window that is about a program rather than an address, so it moves to a tooltip on the title — which is where that line's one piece of information belongs. A reader who wants to know where it points before clicking still can.

  The title does the three things that make a link look like one: link blue, underline under the pointer, hand cursor. With no repository configured it stays a plain label, so the guarantee that a build made before the repository existed shows no dead link is unchanged.

- Documentation follows the style guide's rule for commands, paths, and keys: italics in prose rather than code spans, which stay for what is actually code. Menu paths are written with `>` rather than an arrow, matching Adobe's own documentation; arrows that mean one thing became another — luminance before and after, canvas sizes, window traversals — are unchanged.

---

## 1.4.1

Nothing in the program behaves differently. What changed is how it spells itself, what its documents say, and where the published binary comes from: this is the first release built from its own tag rather than from whatever was checked out at the time.

### Changed

- **American spelling throughout** — 190 replacements across 25 files. Most are comments and prose, but a few reach the screen: `--diagnostics` and the *Targets* menu now say `MINIMIZED`, and `--verify` names the `center` sample. **`Greyscale` is deliberately not among them.** It is the name of a mode that existed in 1.1 and, in lower case, a value that can still be sitting in somebody's settings file: `Modes.Retired` matches it byte for byte, and the release build asserts that `Greyscale (experimental)` is *absent* from the artifact. Respelling the prose would leave the documents naming something the code does not; respelling the assertion would leave it hunting for a string no build has ever contained, which is a test that passes because it can no longer fail. Proper nouns and stored values keep the spelling they were given.
- **The serial comma**, in 43 lists that were missing it. Lists whose final *and* belongs to a single item — "running and unreadable", "float and dock panels" — are not that kind of list and were left alone, as were the ones that end without a conjunction at all.
- **`assets/source-icon-cool.png` no longer carries an XMP packet.** Saving it out of Photoshop wrote the editing software and its version, two timestamps carrying a UTC offset, and the document lineage identifiers into the file. None of that is artwork, and all of it would have been published along with the picture. The metadata chunk was cut out of the PNG stream rather than the image being re-encoded, so the pixels are provably untouched rather than probably untouched: 0 of 50,304 differ, and the `.ico` built from it after is byte for byte the one built before. `source-icon.png` never had a packet.
- Five double hyphens standing in for em dashes, in prose, are em dashes.
- Six numeric ranges written with a hyphen are en dashes, which is how every other range in these documents is written — `36-38 refreshes/s` in `measurements\` was the same measurement as `36–38 refreshes/s` in FEASIBILITY.md, spelled two ways in two files.

### Fixed

- **The About screenshot showed the stock Windows application icon.** The program was never at fault. `AppIcon` reads the picture out of the running executable's own Win32 icon group, and the screenshot harness is built by hand, without `-win32icon` — so it had no icon group, `LoadImage` returned NULL, `ExtractAssociatedIcon` fell back to the stock picture, and the *About* box faithfully drew what it was handed. Established by reading the shipped binary's resources directly (icon group 32512, entries at every size asked for) and by rendering what `AppIcon` actually returns, rather than by inspecting the code and believing it. The harness now embeds the icon. `about.png` is the only screenshot that changed: it is the only window that paints the icon into its body rather than leaving it to the title bar.
- **The release build's portable-settings check failed on every GitHub-hosted
  Windows runner**, whose `%TEMP%` is an 8.3 short path: `C:\Users\RUNNER~1\`
  `AppData\Local\Temp`. The check built the path it expected out of `%TEMP%`
  and compared it as a string against the path the program reports — and
  Windows hands a process the *long* form of its own module path. Two spellings
  of one directory, and the program was right in both of them. The directory is
  now established by identity rather than by spelling: a marker file is written
  beside the executable and looked for in the directory `--diagnostics` names.
  The failure quotes both paths now, too, because the first machine it ever
  failed on is one nobody can log into.

---

## 1.4.0

The tray icon carries the state; the two places that report the state stop reporting a strength when nothing is being dimmed; and the *Strength* window and the hover text each say one thing less.

### Added

- **The tray icon follows the state**: the plain artwork when the dimming is off, the same character in sunglasses when it is on. The notification balloon has carried that pair since 1.3.0; the icon that raised the notification did not, so the toast and the tray could be showing two different faces for one state. Both now resolve through the same function, and the two `.ico` resources are named `state-off` / `state-on` for what they are rather than for the one thing that used to read them.
- The state artwork gained 16, 20, and 24 px entries. It carried nothing below 32, which is what a balloon asks for; a notification area asks for SM_CXSMICON, and an `.ico` whose smallest entry is 32 px is a tray icon the shell has to halve — and halving a two-pixel sunglasses bar is how the on state stops being distinguishable at a glance. The release build reads the sizes back out of the generated containers rather than trusting the list that generated them.
- **The README shows what the utility does**, rather than only what its windows look like: the same InDesign page white and then gray with the toolbars, panels, and rulers pixel-identical either side, and the other four products beside it. Sampling those captures gives 254.8 → 204.2, a ratio of 0.802 against the 0.800 the *Strength* window states.

### Changed

- **Switched off, the hover text is `Abode Night View: [OFF]` and nothing else.** It used to carry the strength as well, which is a number describing an effect that is not being applied to anything: the hover read `55%` over a screen that was not dimmed at all. A stored setting is not a state. The value is still one click away on the Strength item, where it is being read as a setting rather than as a description of the screen.
- **Switched off, the notification is `[OFF]` and nothing else** — no percentage, and no `k`. k is the multiplier the compositor applies, which is exactly why it leaves with the percentage: switched off there is no multiply, so `k = 0.45` was naming a coefficient nothing was multiplying by, on the one notification whose whole job is to say the dimming has stopped.
- Both of those came from one composite format string with `ON`/`OFF` substituted into it, so the strength was structurally impossible to omit. The release build now fails if either format literal is still in the artifact.
- **The hover no longer reports an application with no document open.** It is the most ordinary thing an Adobe application can be doing — sitting on its own home screen, between jobs — and where the *Targets* menu says it about one named product among several, the hover was saying it about the desktop as a whole, where it distinguished nothing. `no target`, `unsupported version`, and `nothing to dim` remain; the fourth case is now silence, which is what "nothing is wrong" should look like. A running product this build cannot read also now outranks it, where it used to lose to it.
- **The Strength window puts the setting above the slider and its consequence below it**: `20% (k = 0.80)` over the control, `255 (pure white) now displays as 204.` under it, in gray. All three readings used to sit on one line above the slider, pipe-separated, which asks the eye to do the splitting; and the percentage and k are one fact in two units, so they belong together while the sentence about a pixel belongs next to the thing that changes it. "20% dim" lost the word "dim" — the sentence underneath already says which way the number runs, on a window titled Strength with one control in it. The window is a third narrower as a result, because its width was set by that long line.
- Both Strength strings moved into `TrayState`, which is where every other line the user reads already lives. They were the last two still being formatted at the point of display, and therefore the last two no test could read.
- `--diagnostics` calls its icon rows `window icon` and `state artwork`, and adds `tray icon shows`. The row labeled `tray icon` reported the source the tray no longer uses.
- The release script deletes the generated `.ico` files and lets `build.ps1` regenerate them, instead of regenerating them itself with its own copy of the size list. The two lists had already been written down twice; the release script's copy would have silently overridden the build's and shipped 1.4.0 without the sizes the tray icon needs.

---

## 1.3.0

First public release.

### Added

- **A schedule.** On and off by the clock, on a range you set, and edge triggered — switching it off by hand at 01:00 stays off until the range next begins or ends, instead of being undone by the resync timer a quarter of a second later.
- **Configurable shortcuts**, with an editor that tells you what each combination would cost you on *your* keyboard: whether it is AltGr on this layout, and which character you would stop being able to type.
- **Notification artwork that carries the state** it is announcing — the plain icon when the dimming is off, the same character in sunglasses when it is on. Windows Forms offers four stock pictures for a balloon; the shell has taken an arbitrary one since Windows XP SP2, so the notification is raised through `Shell_NotifyIcon` directly, with a fall back to the ordinary balloon at every step and `--diagnostics` reporting which path was taken.
- **An About box** with the version, the author, the repository, and the GNU GPL notice.
- **Four distinct answers to "why is nothing dimmed"** — not running, running and unreadable, running with no document open, attached — told apart structurally rather than guessed at, in the tray menu, the notification, and `--probe`.

### Changed

- **No keyboard shortcut is bound out of the box.** The old `Ctrl+Alt` defaults were withdrawn: they are AltGr on a great many keyboards, and a global hotkey is taken from every program on the machine rather than only from Adobe.
- The tray tooltip and the notification no longer name the filter. With one filter left it was the same word in every possible state, and a third of a 63-character budget. The room went to writing the product's name out in full.
- Everything a product has to say about itself now goes in one parenthesis after its name — `Photoshop 2026 (no document open)` — and the tray text is produced by pure functions, so every line the user reads can be asserted mechanically.
- **The Strength window reads `20% dim | 255 (pure white) displays as 204 | k = 0.80`.** Three readings of one number, and the middle one now names its input as well as its output: `white 255 becomes 204` left the reader to work out which way the arithmetic ran. The window grew to fit the longest of them.

### Fixed

- **`--diagnostics` could stop on a message box nobody was there to click.** Writing the report and opening it were caught together, so a machine with no handler registered for `.txt` — a build agent, a stripped server install — was told the report could not be *written* when it had been, and told so in a modal dialog, on a command-line switch that runs unattended. The two are now caught separately: a failed open is silent, and only a failed write interrupts.
- **An overlay kept the owner link after it stopped using it.** Attaching makes the overlay an owned window of the Adobe frame; nothing ever took that back. A released overlay therefore stayed owned by a window it was no longer on, and since Windows destroys a window's owned windows along with the owner, the pooled spare was a window volunteered for destruction the next time that application quit — paid back as a create/destroy cycle the pool exists to avoid. The decision to re-own also trusted a cached handle, and window handles are recycled: a stale one matching a brand-new frame would skip the re-own and leave the overlay owned by whatever else had been given that handle. The link is now dropped on detach and before the window is destroyed, and the re-own asks the window rather than the cache. `Audit.exe` asserts both directions in its lifecycle section.
- **The hover text and the tray menu contradicted each other.** A Photoshop that was running, selected, and showing no document was `Photoshop 2026 (no document open)` in the menu and `no target` on hover, at the same moment, about the same program. The two were answering different questions — the menu surveyed the desktop, the hover counted attached overlays and called zero of them "no target" — and the comment above the tooltip claimed they could not disagree. There is now one survey and two renderings of it, and the hover names the same four states the menu does: `no target`, `no document open`, `unsupported version`, `nothing to dim`.
- **The hover text went stale.** It was rebuilt only when the user clicked something, so opening a document left it reading `no target` until the next visit to the menu. It now also refreshes when the number of overlays or of detected frames changes.
- **An unticked product reported a different state from a ticked one.** The engine only tracks windows for products that are switched on, and anything else was assumed unhookable — so a perfectly healthy Photoshop sitting on its welcome screen was reported as an unsupported version.
- **The same product was called two different things** in the tray menu and in the notification, seconds apart, for the same reason.
- **The Schedule window counted down to something that was not going to happen.** Opening it with the schedule switched off read "Off now, until 20:00". The range and what the schedule is doing about it are now two separate sentences, and the second one says "Schedule is currently off."
- **Runs of spaces inside labels.** Six places padded a separator by hand, and Photoshop's own `ProductName` resource ends in a space, which put a hole in every label built by concatenating it.
- **The About box icon was noise.** `Icon.ToBitmap()` cannot read a PNG-compressed `.ico` entry; it walks the payload as a device-independent bitmap. The icon is now painted through `Graphics.DrawIcon`, and the release build refuses a source tree that calls `ToBitmap` at all.
- Text in the *Shortcuts* window was cut off rather than wrapped, because an `AutoSize` label is exactly as wide as its longest hard-coded line.

---

## Earlier releases

Reconstructed from the notes and the code rather than from a changelog kept at the time, so this is what can be established, not a complete record.

### 1.2.0 — removed

- **Greyscale** and **Shader**, after measurement rather than opinion. Neither can be done without capturing the screen, and capture costs a frame of latency by construction. See [Design notes](docs/design-notes.md#rendering-why-there-is-one-filter).
- **Warm.** Cheap, deterministic, and it did the wrong thing to color.

Neutral is what is left, and it is what the compositor can do for free: a black layered window at alpha *a*, composited as `out = src*a + dst*(1-a)`, which for a black source is a per-channel multiply by `k = 1-a`.

A settings file naming `greyscale`, `shader`, or `warm` still loads: the value is normalized to `neutral` and written back, silently, because there is nothing the user has to do about it.

### 1.1.0

`greyscale` and `shader` were listed in the *Mode* menu in this release, grayed out with the reason; neither could be selected. Settings carry `schema=`, bumped whenever a key changes meaning rather than whenever a key is added, and unknown keys are preserved through a round trip.

### 1.0.0 — Night View

One product, InDesign. Its `NightView.ini` is still imported on first run, and its `target=` key — which named a *region* back when there was only one product — becomes `region.indesign=`. The old file is left where it is, so downgrading still works.

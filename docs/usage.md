# Usage

How to drive Abode Night View. For *why* it behaves this way, see [Design notes](design-notes.md).

- [The tray menu](#the-tray-menu)
- [The schedule](#the-schedule)
- [Shortcuts](#shortcuts)
- [Command line](#command-line)
- [Settings](#settings)
- [Diagnostics, and what to send with a bug report](#diagnostics-and-what-to-send-with-a-bug-report)

---

## The tray menu

```
Abode Night View 1.6.0            <- click for About
──────────────────────────
✓ Enabled                          <- reads "Disabled", unticked, when off
✓ Schedule (20:00 – 07:00)  >      <- reads "(off)" when there is no schedule
      Off
    ✓ On from 20:00 to 07:00
      ──────────
      Set range...
──────────────────────────
Targets (4 selected, 3 running)  >
      ✓ Acrobat
      ✓ Illustrator 2026
      ✓ InDesign 2026
        Photoshop 2026 (no document open)
      ──────────
      Not running: InCopy

Region  >
      InDesign 2026  >   ✓ Canvas only / Document viewport / ...

Also dim (nothing)  >               <- names what is ticked, such as "(previews)"
      Previews in dialogs (Acrobat, Illustrator, InCopy, InDesign, Photoshop)
      Navigator panel (Illustrator, Photoshop)
      Page thumbnails (Acrobat)     <- "(needs Acrobat under Targets)" while that is not ticked

Strength (55%)  >   ... ✓ 55% (k = 0.45) ...  Custom... (55%)
──────────────────────────
✓ Include in screen captures
──────────────────────────
Shortcuts...
Re-scan for Adobe applications
Diagnostics...
Probe Adobe applications...
──────────────────────────
Exit
```

The tray menu is drawn by Windows into a menu that only exists while a pointer is held still, so it is written out here rather than photographed. Everything else on this page is the window itself, rendered by the same code that shows it to you.

*Targets* lists every product this utility knows about, alphabetically, with the name read from the running executable's own `ProductName` resource — so a release from a year nobody here has seen still appears correctly. Whatever there is to say about a product goes in one parenthesis after its name: `Photoshop 2026 (no document open)`, `InDesign 2027 (unsupported version)`, `Illustrator 2026 (2 windows, no document open)`. *Not running:* appears only when something compatible *is* running.

*Region* sets, per product, how much of the window the overlay covers: *Canvas only*, *Document viewport* (adds rulers and scrollbars), *Application client area*, or *Whole window*.

*Strength* puts the setting above the slider and its consequence below it: `20% (k = 0.80)` over the control, and `255 (pure white) now displays as 204.` under it. The percentage is what you chose; k is what the compositor multiplies by.

*Also dim* has what can be dimmed besides the documents. None of the three is ticked as it comes. They follow the same switch, schedule, and strength as the documents, and each works in the products it names, as far as these are ticked under *Targets*.

*Previews in dialogs* dims the preview pictures in dialogs: *Image Size*, the blur filters, and others in Photoshop, and *Print*, the import options, and some more in the other products; [Compatibility](compatibility.md#previews-in-dialogs) has the list. Only the picture is dimmed, and only if it is clearly one; a list, a graph, a swatch, a color field, or a table of colors stays as it is. In Photoshop, a preview that is dark when the dialog opens is dimmed once it shows something bright. Without the tick, no dialog is looked at. [Internals](internals.md#previews-in-dialogs) says how a preview is found, and the README's [Safety check](../README.md#safety-check) what is read for it.

*Navigator panel* dims the page in the *Navigator* of Photoshop and Illustrator with its pasteboard, down to the line over the zoom field, wherever the panel is: docked, floating, or as the flyout of an icon. It goes with its tab, and it is left alone while no document is open. It is found by its place alone, and no picture of it is read.

*Page thumbnails* dims the small pages in Acrobat, in the panel of that name and in *Organize Pages*, down to the edges of these views. They are found by their place alone as well.

**Every checkmark is computed when the menu opens**, from the live state. Nothing stores a tick. The tooltip and the menu are produced by the same two functions from the same values, so they cannot disagree — asserted mechanically in `Audit.exe --selftest`.

The top line opens *About*: the version read out of the binary's own version resource, who wrote it, a link to the repository, and the GNU GPL notice with the license linked.

<p align="center">
  <img src="strength.png"  alt="The Strength window: a slider, with the percentage and the multiplier k above it and the value white 255 lands on below" width="296">
  <img src="about.png"     alt="The About window: product, version, author, repository, and the GNU GPL notice" width="446">
</p>

### The tray icon, the hover text, and the notification

**The tray icon and the notification both carry the artwork for the state** — the plain icon when the dimming is off, the same character in sunglasses when it is on — so the state is readable before any sentence under it has been, and from the taskbar without hovering over anything at all.

Hover text is exactly:

```text
Abode Night View: [ON] | 55%
Abode Night View: [OFF]
```

Switched on, a reason is appended when nothing is being dimmed *and there is something worth saying about it*, because "on but doing nothing" is otherwise indistinguishable from broken:

| what is true                                      | hover says            |
| ------------------------------------------------- | --------------------- |
| nothing selected is running                       | `no target`           |
| running, and this build cannot read its windows   | `unsupported version` |
| running and readable, but minimized or off-screen | `nothing to dim`      |
| running, and showing no document                  | *nothing*             |

The notification opens with the same state, on a line of its own:

```text
[ON] 55% (k = 0.45)
[OFF]
```

Under it come how to switch it back on when it is off, the schedule if there is one, what each running product is doing, and how many overlays are active. That is the number of document views; what is ticked under *Also dim* is not counted.

At the first launch after an update from 1.5.1 or earlier, it also says that previews can be dimmed. That comes right after the state and is one line long, because Windows 10 shows no more than four lines of a notification, about 36 characters each. With a schedule or several products running, the end is not shown.

It appears at launch, and whenever the switch is thrown **by hand** — the tray item, a double-click on the icon, or a shortcut. The clock does not raise one: a scheduled change at 03:00 is not worth waking anybody for.

---

## The schedule

A page of white paper at 2am is a lamp, and "2am" is a fact the machine already knows. The *Schedule* item under the tray icon switches the dimming on and off by the clock, on a range you set:

```
tray icon's Schedule item, then Set range...      On at [20:00]   Off at [07:00]
AbodeNightView.exe --schedule=20:00-07:00
AbodeNightView.exe --schedule=off
```

<p align="center">
  <img src="schedule.png" alt="The Schedule window: two spin fields for the range, and a sentence saying what the schedule is doing about it" width="436">
</p>

**It is off until you ask for it.** Putting a filter over somebody's artwork unasked is the one thing a display-only tool must not do, so nothing switches itself on until you have said so once.

**The range wraps.** 20:00 to 07:00 crosses midnight, which is the normal case rather than the awkward one. The start minute is included and the end minute is excluded, so nothing belongs to both ends.

**A manual override stands.** The schedule is *edge* triggered: it acts when the answer to "should this be on now?" changes, not continuously. Switch it off by hand at 01:00 and it stays off until 07:00 — a schedule that re-asserted itself every quarter second would make the tray item look broken for half the night.

**The clock can move.** Daylight saving, a manual correction, a laptop waking up and resynchronizing with a time server: each of those is a boundary that has silently gone past. `SystemEvents.TimeChanged` re-evaluates rather than waiting for the next one.

**What it is about to do is on the item, not under it.** The Schedule item reads `Schedule (20:00 – 07:00)` or `Schedule (off)` before the pointer ever reaches the drop-down, so the submenu carries the two choices and the range editor and nothing else. The editor's own sentence is the longer form:

```text
Dimming is set to switch on at 20:00 and off at 07:00. On now, until 07:00 tomorrow.
```

The first half describes the range being edited and the second describes what the schedule is doing about it — which, with the schedule switched off, is `Schedule is currently off.` Those are two separate statements because a range can be set up for later use while the schedule is not running, and a countdown to a change that is not going to happen is worse than no sentence at all.

---

## Shortcuts

**Nothing is bound out of the box**, on purpose — see [Why nothing is bound](design-notes.md#why-no-shortcut-is-bound-out-of-the-box).

Set your own through the tray icon, under *Shortcuts*. *Esc* cancels a row and *Backspace* clears it, both of which the dialog says. *Tab* and *Shift+Tab* move between the boxes. While the window is open your shortcuts are released, so a combination you already use can be pressed into another box, and two actions can exchange theirs. Nothing pre-announces that a combination might be refused; *Apply* reports the ones Windows actually refuses, at the moment it refuses them, and then changes none of your shortcuts.

<p align="center">
  <img src="shortcuts.png" alt="The Shortcuts window: four rows to click and press a combination into, all unbound out of the box" width="455">
</p>

The editor asks the **live keyboard layout** (`ToUnicodeEx`) what `AltGr+<key>` actually types and quotes the character back:

```text
Ctrl+Alt+Q is AltGr+Q on this keyboard, which types "@". Taking it stops
that being typable in any program while Abode Night View runs.
```

A combination that is free on *this* keyboard and is AltGr somewhere else still gets the older, general warning — a copy passed to someone on another layout is the case the first check cannot see.

**Upgrading from 1.2 removes the four old defaults.** *Ctrl+Alt+N*, *Ctrl+Alt+Up*, *Ctrl+Alt+Down*, and *Ctrl+Alt+Q* are deleted from an existing settings file **only where they are still exactly what 1.2 wrote** — those were never a choice. A combination you set yourself is left alone, including *Ctrl+Alt+N* if you deliberately bind it back. The notification at launch says that they were withdrawn, so a key that stops working is never a silent change.

---

## Command line

```
AbodeNightView.exe                     start, using AbodeNightView.ini
AbodeNightView.exe --on                start switched on regardless of settings
AbodeNightView.exe --off
AbodeNightView.exe --schedule=20:00-07:00    switch on and off by the clock
AbodeNightView.exe --schedule=off      no schedule; switch it by hand
AbodeNightView.exe --strength=55       dim to 55% (k = 0.45)
AbodeNightView.exe --region=canvas     canvas | document | client | window, all products
AbodeNightView.exe --region.photoshop=document
AbodeNightView.exe --products=indesign,illustrator      only these, this run
AbodeNightView.exe --previews=on       dim the previews in dialogs as well
AbodeNightView.exe --navigator=on      dim the page in the Navigator panel as well
AbodeNightView.exe --thumbnails=on     dim the page thumbnails in Acrobat as well
AbodeNightView.exe --zmode=above       chase the z-order instead of owning the window
AbodeNightView.exe --capture=exclude   keep the overlays out of screenshots (Win10 2004+)
AbodeNightView.exe --pid=1234          track one process only
AbodeNightView.exe --portable          settings beside the executable only; no per-user copy

Diagnostics:
AbodeNightView.exe --version           one line: version | arch | CLR | Windows
AbodeNightView.exe --diagnostics       write AbodeNightView-diagnostics.txt
AbodeNightView.exe --probe             why did this Adobe version not attach?
AbodeNightView.exe --probe=photoshop
AbodeNightView.exe --verify            photometric and structural self-test
AbodeNightView.exe --baseline          capture the reference, switched OFF
AbodeNightView.exe --watch=25          log every overlay transition for 25 seconds
```

Product ids: `indesign`, `illustrator`, `incopy`, `photoshop`, `acrobat`.

What you give on the command line holds for that launch and is not saved; a change you make afterward through the tray or a shortcut is. To keep a value, set it through the tray, or put the switch in the shortcut you start Abode Night View from.

*--version* is one line of pure ASCII, on purpose. It is the line that gets pasted into a bug report, and it comes back through whatever codepage the reporter's console happens to be set to:

```text
Abode Night View 1.6.0 | x64 | .NET Framework 4.0.30319.42000 | Windows 10.0.26200
```

**Output from the diagnostic subcommands can look empty from PowerShell.** This is a GUI-subsystem binary, so double-clicking it never flashes a console — and the cost of that is that a shell does not *wait* for it. Pipe or redirect and the shell waits:

```powershell
.\AbodeNightView.exe --probe 2>&1 | Out-String -Width 200
Start-Process .\AbodeNightView.exe --version -NoNewWindow -Wait -RedirectStandardOutput out.txt
```

---

## Settings

*AbodeNightView.ini*, next to the executable. If that folder is not writable — Program Files, a network share, a read-only download — the settings live in *%APPDATA%\AbodeNightView\AbodeNightView.ini* instead, rather than silently losing every change.

**Updating keeps your settings.** Every change is also written to *%APPDATA%\AbodeNightView\AbodeNightView.ini*, and each launch brings that copy up to date. A copy of Abode Night View with no *AbodeNightView.ini* beside it — a new version unzipped into a folder of its own, or a download run from wherever the browser saved it — starts from that copy, says so in its startup notification, and keeps a file of its own from then on. A file beside the executable always wins over the copy.

**Coming from 1.4.3 or earlier?** Those versions never wrote the per-user copy, so on a machine that has never had one, the first launch of a newer version looks for the old version's settings where a release lands. It looks only in folders named like a release (*Abode Night View 1.4.3*, *AbodeNightView-1.4.3*): next to its own folder, next to the wrapper Explorer's *Extract All* puts around it, and one level inside either, so it does not matter whether the old and the new version were dragged out of the zip, extracted with *Extract All*, or one unzipped inside the other. It starts from the most recently saved file it finds, says so in its startup notification, and leaves the old file untouched. Nothing else on the disk is read. If you kept the old version somewhere else, copy its *AbodeNightView.ini* next to the new executable before the first launch.

**To return to defaults,** exit Abode Night View and delete both files: the *AbodeNightView.ini* beside the executable and the one in *%APPDATA%\AbodeNightView*. Leave that folder itself in place: while it exists, an earlier version's settings next door are never brought back.

**To keep everything in the folder,** start it with *--portable*. Nothing is then read from or written to *%APPDATA%*, no earlier version is looked for, and a folder that is not writable fails to save, and says so in *--diagnostics*, instead of falling back. The switch applies to one launch, so put it in the shortcut you start Abode Night View from.

```ini
schema=3
enabled=1
strength=55
mode=neutral
captures=1
previews=0
navigator=0
thumbnails=0
zmode=owned

schedule=0
schedule.from=20:00
schedule.to=07:00

target.indesign=1
target.illustrator=1
target.incopy=1
target.photoshop=0
target.acrobat=1

region.indesign=canvas
region.photoshop=document

hotkey.toggle=
hotkey.brighter=
hotkey.darker=
hotkey.quit=
```

A setting that is on or off understands `1`, `on`, `true`, and `yes`, and `0`, `off`, `false`, and `no`, in any case, and so do *--previews=*, *--navigator=*, and *--thumbnails=*. A value that is none of these gives the default. For these three, that is off, so no dialog is looked at because of a typing error.

An empty `hotkey.` value means nothing is bound, which is what ships. See [Shortcuts](#shortcuts) for why, and for what an upgrade from 1.2 does to the four values that used to be there.

Everything you change through the tray is written here immediately and is the default next time: enabled state, strength, mode, the schedule, per-product on/off, per-product region, what is ticked under *Also dim*, and the shortcuts. The strength shortcuts save once, half a second after you stop pressing them, rather than on every step. A save flushes the new file to the disk and renames it over the old one, so on an NTFS drive a crash or a power cut leaves the previous settings or the new ones, never a damaged file. FAT and exFAT drives, which many USB sticks use, cannot promise that. If another program has the file open and lets nobody write to it, the save waits for up to 0.2 s, and is tried again during the next minute and on exit. If the settings a launch should start from exist but cannot be read — a file another program has locked for longer than that, a redirected *AppData* that is offline — that launch runs with defaults, says so in its startup notification, and saves nothing, so the defaults never replace the settings on disk. Restart it once the file is readable again.

**Coming from Night View 1.0?** A *NightView.ini* next to the executable is imported automatically on first run, and so is one in *%APPDATA%\NightView* when there is no per-user copy yet and *--portable* is not given. One key changed meaning — `target=` named a *region* back when InDesign was the only product, so it becomes `region.indesign=`. Everything else keeps its name and its value. The old file is left where it is, so downgrading still works.

Unknown keys are preserved, not discarded: a settings file written by a newer version survives a round trip through an older one. Invalid values are clamped or rejected — an out-of-range strength used to go straight to the alpha and could produce an opaque black rectangle over the canvas.

`mode=` is normalized on load. A file naming a mode this build cannot render — 1.1's `greyscale` or `shader`, a hand-edited value, a mode from some later release — starts on `neutral` and is written back as `neutral` on the next save, silently. There is no error, because there is nothing the user needs to do: the only way either of those could be in a file is by typing it in, since neither was ever selectable.

---

## Diagnostics, and what to send with a bug report

```text
AbodeNightView.exe --diagnostics
```

writes *AbodeNightView-diagnostics.txt*: Windows build, DPI awareness actually applied, which optional APIs this machine has, every monitor with its rectangle and scaling, every recognized Adobe application with its version and resolved viewports, the live overlay slots, and the settings as loaded. No document names, no file contents, no window titles other than the application frames.

```text
AbodeNightView.exe --probe
```

is the one to run when something *should* be dimmed and is not. Per product it prints the process names and frame class it looks for, the structure it requires, what it found, and — on failure — a short list of the visible window classes it saw instead:

```
== Adobe InCopy  (id incopy)
   expected structure   frame class 'incopy' > ... > OWL.TabGroup > OWL.Document > inner view container
   product name         Adobe InCopy 2026
   product version      21.5.1
   viewports found      0
   VALIDATION           NO DOCUMENT OPEN – the application's own window
                        framework is there and there is no document view
                        inside it. Open a document and re-run.
                          visible descendant classes, largest first:
                            OWL.Dock                    x4    largest 42,71 2518x1285
                            ...
```

Attach both to an [issue](https://github.com/VulpesNexus/abode-night-view/issues).

**A preview in a dialog that stays bright although *Previews in dialogs* is ticked, or something that should not be dimmed and is,** is explained by the running program alone. Open the dialog, then choose *Diagnostics...* under the tray icon; the command line starts a copy of its own, which has seen no dialog. The report lists the last twenty different dialogs, the latest first:

```
    previews in dialogs    on; 2 dialogs so far, 14 looks, the longest 9 ms
      Photoshop PSFloatC 533x371, dpi 96, 43 visible controls; 9 looks, the longest 9 ms, the last at 22:14:07
        background 83,83,83, 86 % of the places looked at; 42 controls seen
        10,31 287x256      bright  35 %  not dimmed: a bar beside it, as high as itself, like the field in the Color Picker
                           edges 100/96/100/96, inside 95, paper 0, colored 90, one color 4, four 6, ...
      Photoshop PSFloatC 321x311, dpi 96, 7 visible controls; 5 looks, the longest 4 ms, the last at 22:13:51
        background 83,83,83, 97 % of the places looked at; 7 controls seen
        10,10 208x208      bright  99 %  DIMMED: a picture
                           edges 100/100/100/100, inside 99, paper 46, colored 0, one color 52, four 56, ...
```

A line `left out: not known to be painted` names a window in the dialog whose place is not looked at, and `NOT SEARCHED` says why a dialog as a whole was not. Each other rectangle was large enough to be asked about. The first line says what it was taken for, and the second has the numbers behind that, in percent. There is no title of a dialog, no text of a control, and nothing of a picture in the report.

In Illustrator, InDesign, and InCopy, a preview counts only if it has the size of a known one, so a line may say `no preview of this size is known`. With an interface that is not in English, or in another version, that can be a preview all the same. The first line of the dialog, `InDesign #32770 568x579, dpi 96, ...`, and the rectangles under it are what it takes to add it.

If the dialog is not in the list, look at the end of it for a line like `Photoshop SomeClass with a title bar, 656x413: not a dialog this build knows`. Those are the other windows that the application has open at that moment, so leave the dialog open while the report is written. Many of them are panels. Under `Navigator panel`, the report lists the panels that are open, with their size and the first control in each, and says which one it takes for the *Navigator*.

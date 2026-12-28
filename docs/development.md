# Development

Building it, proving it works, and where everything lives.

- [Building](#building)
- [Verifying it yourself](#verifying-it-yourself)
- [Performance](#performance)
- [Distributing it](#distributing-it)
- [Still worth doing by hand](#still-worth-doing-by-hand)
- [Repository layout](#repository-layout)

---

## Building

```powershell
git clone https://github.com/VulpesNexus/abode-night-view.git
cd abode-night-view

.\build.ps1              # everything: the app plus the prototypes and harness
.\build.ps1 -Release     # only dist\AbodeNightView.exe
.\build-release.ps1      # clean, regenerate the icon, build, smoke-test, hash
.\tools\package.ps1      # wrap that same binary with LICENSE and the manual
```

The compiler is *csc.exe* from `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319` — an OS component on every Windows 10 and 11 machine. Nothing to download, no SDK to version-match. It is a C# 5 compiler, so no string interpolation, no local functions, no null-conditional operators.

*build.cmd* and *build-release.cmd* are thin wrappers. Note that **cmd.exe cannot `cd` into a directory whose name contains non-ASCII characters** — it resolves paths in the OEM codepage — so on such a path, use the PowerShell scripts directly.

Not bit-for-bit reproducible: the compiler stamps an MVID and a timestamp into every assembly. Everything else is fixed by the script. The SHA-256 printed at the end identifies the binary that shipped.

**A release carries two assets.** *AbodeNightView-<version>.exe* is the headline download and is still the whole distribution — it needs no other file. *AbodeNightView-<version>.zip* is that same binary with `LICENSE`, `CHANGELOG.md` and *docs\usage.md* beside it, for the reader who wants them: conveying object code under the GPL is supposed to carry a copy of the license with it, and the *About* box carrying the notice is not the same thing. *tools\package.ps1* builds it. It runs **after** *build-release.ps1*, whose first step empties `dist\`, and it never compiles: the zip has to hold the same bytes that ship on their own, not a rebuild of the same source. It refuses to package a binary whose version disagrees with *src\AssemblyInfo.cs*, copies only tracked files, and rewrites any link that leaves the package to this repository at the tag.

**A clean checkout builds.** No binary is tracked: the `.ico` files are generated from `assets\*.png` by *tools\make-icon.ps1* on the first build, and the *.exe* files, the reports, and the settings file are all ignored. Nothing in the repository is a build output except the words describing one.

---

## Verifying it yourself

Nothing here is on trust.

```powershell
# 1. reference, with Abode Night View OFF
.\AbodeNightView.exe --baseline --focus

# 2. switch it on, then
.\AbodeNightView.exe --verify --focus

# any product:
.\AbodeNightView.exe --verify --focus --product=illustrator
```

*--verify* checks the resolved rectangle, the extended styles, the layered alpha, that it is not topmost, that it is not the foreground window, that it is above the frame, that it is owned by the frame, that hit-testing falls through at nine points, that the application's own popups are above it, that the canvas dimmed to the predicted k, and that chrome outside the canvas did not change at all.

It **refuses to produce a result it cannot stand behind**: it aborts if you took the baseline with the overlay already on, and if something is covering the canvas.

```powershell
.\AbodeNightView.exe --watch=25    # then click, drag, type for 25 seconds
```

logs every transition with a duration, and reports count / median / p95 / p99 / max plus how many exceeded the frame budget at 30, 60, 120, and 144 Hz. Idle with four applications tracked: **0 transitions, 0 undimmed intervals.**

Development-tree tools:

```powershell
.\Audit.exe               # mechanical checks against windows it owns: about
                          #   300 on one monitor, more on several
.\Audit.exe --windows-only     # without what reads the screen or needs the
                               #   foreground
.\Audit.exe --previews-only    # only what is dimmed besides the documents, the
                               #   previews in dialogs above all
.\Audit.exe --selftest    # hotkeys, settings, migration, adapters,
                          #   the schedule, finding previews, the Navigator,
                          #   the notification, restart state, dialog layout,
                          #   text measurement, text spacing, and the license
                          #   notice
.\ProtoA.exe dump --proc=Illustrator
.\Transfer.exe off.png on.png
```

*Audit.exe* deliberately does not depend on Adobe. It builds its own windows — including synthetic frames with real `OWL.Document` hierarchies, and panels and dialogs with the classes and controls of the real ones — so geometry, photometry, ownership, input transparency, lifecycle, windows that are hidden and shown again, the exit, the whole multi-target state machine, the *Navigator*, the page thumbnails, and the previews in dialogs are measured on demand rather than when the canvas happens to be unobstructed.

Without a switch, it takes over the desktop for about eight minutes: it moves the pointer, clicks, presses keys, opens the tray menu, and photographs the screen. A virtual machine is the best place for it. *--windows-only* does none of that, and no dialog is looked at: the previews in dialogs are switched off, but for Acrobat, where they are windows and nothing is read. On a desktop that is not shown, Windows may answer a look with a picture of the one that is.

---

## Performance

Idle, five Adobe applications tracked, five overlays live, measured over 60 s against the 1.2.0 release binary:

```text
0.91 % of one core     49.9 MB working set     288 handles     6 threads
```

Switched off, with all five applications still open: **0.00 %**, 36.8 MB. Full table and methodology in [*measurements/performance.md*](../measurements/performance.md). Both figures were taken on a machine that was also running a game, so treat them as an upper bound rather than a floor.

Tracking is event-driven; the 250 ms timer is a safety net, not the mechanism. There is no capture, no swap chain, and no per-frame work — the overlays are ordinary layered windows and their cost is a blend DWM was already doing.

The previews in dialogs cost nothing while no dialog is open. While one is, looking at it took about 4 % of one core in the first six seconds, and about 0.9 % after that; see [*measurements/previews.md*](../measurements/previews.md).

---

## Distributing it

*dist\AbodeNightView.exe* is the whole distribution. Hand a tester that one file.

It is **unsigned**, so SmartScreen will warn on first run: *More info* > *Run anyway*. There is no way around that short of a code-signing certificate. The binary does carry a full Win32 version block — product, description, version, copyright — because an unsigned binary that says who and what it is looks considerably less suspicious than one that says nothing.

Settings land beside the exe, so the folder is portable: copy it to a USB stick and it keeps its configuration. Put it somewhere unwritable and it falls back to *%APPDATA%\AbodeNightView\AbodeNightView.ini* and says so in *--diagnostics*. That same file is also kept as a per-user copy of the folder's settings, which is what a tester's next build starts from when it lands in a different folder. *--portable* switches the copy off, and *Audit.exe* and *tests\verify-overlay.ps1* always pass it, so a test run can neither inherit nor overwrite the settings of the person running it. Whoever starts the program in a test has to do the same: it asks Windows for that folder, so a variable `APPDATA` that points elsewhere protects nothing. See [Settings](usage.md#settings).

---

## Still worth doing by hand

Things that need a person at the keyboard, which no amount of harness replaces.

Already done, and recorded as **manual visual validation** rather than as a measurement — a person looked at the screen and reported what they saw:

- multi-Adobe targeting behaves as expected across the four applications open at once;
- the tray state and menu behavior were inspected;
- **125 % display scaling showed no visible defect in the dimming**;
- 1.6.0 was used for an evening, on December 28, 2026, with everything under *Also dim* switched on, and nothing wrong was noticed. Which programs, years, and dialogs were opened was not written down, so all of the list below is still worth doing.

Still outstanding:

- **Working with the previews in Photoshop's dialogs**, with *Previews in dialogs* ticked. A script has opened them, at 100 % scaling, and compared what is covered with what is in them; [Compatibility](compatibility.md#previews-in-dialogs) has the list. It has not worked in them. Drag the picture in the preview, zoom in and out, move the sliders, resize *Image Size*, *Smart Sharpen*, the *Filter Gallery*, and *Liquify* by hand, close them with *OK*, *Cancel*, *Esc*, and the title bar, and look for a preview that stays bright or becomes so, and above all for a dark rectangle that stays behind. Open the tray menu while Photoshop is busy with a filter. Go to *2-Up* in *Export As*, and open *Reduce Noise*, which the script has not. Open a dialog on a picture at 800 % or more; its preview is expected to stay bright. On a scaled monitor, and with a second one. *Diagnostics...* under the tray icon has the reasons.
- **Working with the dialogs of Illustrator, InDesign, InCopy, and Acrobat**, with *Previews in dialogs* ticked: go through the pages of *Print* and *Print Booklet*, switch *Show Preview* off and on, resize *Map Art*, and look for anything that is dimmed and is no preview. In Acrobat, look at *Fill & Sign* > *Add signature* for that, and at *Import as Layer*, *Add Printer Marks*, and *Advanced Print Setup*, which the script has not opened. Above all with an interface that is not in English: whether a preview is dimmed there, and if it is not, what *Diagnostics...* says about that dialog.
- **Working with documents that float.** A script has tried them, but it cannot click. Take a document out of its tabs and put it back, with another one open in the main window and without, click into two that float by turns, move it over the one in the main window and over another one that floats, and across two monitors. Look for a page that is dimmed twice or not at all.
- **Working with the *Navigator*.** Drag the frame in it, zoom with the slider, change its tab group, dock and undock it, collapse it to an icon, resize the dock, and go through the full screen modes with *F*. Look for a dark rectangle where the panel is not, and for a page that is dimmed twice.
- **What is no preview and has not been looked at yet.** Look for anything that is dimmed in: the newer *Color Picker* with rounded controls, small and enlarged, with H, S, B, L, a, and b selected in turn; the older one with *Only Web Colors* ticked; the *Gradient Editor* and its list of presets; the *Color Table* of an indexed picture; *Color Libraries*; the other pages of *Layer Style*; *New Document* with templates that show photos; *Curves* with a bent curve; and *Levels*, a second time on a picture it has just been applied to.
- **Two documents side by side, InDesign's presentation mode, and Acrobat's full screen.** No script has tried them in the programs. Make the window smaller and larger with two documents in it, and look for a page that is bright.
- **A real editing session under `--watch=25`.** Click, drag frames, edit text, open menus and dialogs, float and dock panels, switch documents, and move the window between monitors. Anything that flashes leaves a timed line. Idle is clean; a working session is the test that matters.
- **A monitor at 150 %, 4K, or a mixed-DPI pair.** On documents, the code is scaling-independent by construction; 100 % is measured and 125 % has been eyeballed. Where a preview is in a known dialog, and where the page in the *Navigator* ends, is known in pixels at 100 % and multiplied by the scaling of the interface. A script has tried that at 150 % in Illustrator and InDesign.
- Toggle InDesign's *GPU Performance* off and re-run *--probe* — canvas *discovery* in CPU mode is the one thing the renderer-independence measurement does not cover.
- *tests\verify-document-safety.ps1* before and after a session, plus the control run, to confirm from outside that nothing touched the file.

---

## Repository layout

Every source file carries an SPDX header, and the *About* box shows the license notice with the license linked, which is the form the GPL itself asks for.

```
src/
  Common.cs               Win32 layer, DPI cascade, ViewportLocator
  Targets.cs              Adobe adapters, registry, discovery, --probe
  AbodeNightView.cs       overlay window, controller, tray, entry point
  Settings.cs             portable-first .ini, migration from Night View 1.0
  ProductPrefs.cs         what the settings say about one product
  UiState.cs              tray text, mode normalization, About and the license
                          notice - pure functions
  Schedule.cs             wall-clock range arithmetic - pure functions
  Tracking.cs             when to ask again, how long to wait, and when a window
                          that hangs has been moved away - pure functions
  Previews.cs             finding the preview in the picture of a dialog, and
                          keeping it covered - pure functions
  DialogPicture.cs        the picture of one dialog, for a moment: the only look
                          at pixels while the program runs
  PreviewWatch.cs         the open dialogs, and what is covered in them
  Navigator.cs            which panel is the Navigator, and where the page is in it
  Balloon.cs              the notification, and the artwork on it
  Dialogs.cs              the Schedule and Strength windows, and display scaling
  Hotkeys.cs              parser, manager, live-layout AltGr probe, editor dialog,
                          and RichLabel - a label that lays out its own words so
                          a key name can be italicized inside a sentence
  Diagnostics.cs          the --diagnostics report
  Verify_Overlay.cs       --verify / --baseline / --watch / --shot
  VerifyMain.cs           entry point for the standalone Verify.exe; the verifier
                          is compiled twice from one source
  AssemblyInfo.cs         assembly and Win32 VERSIONINFO metadata
  Harness.cs              synthetic Adobe-shaped windows and dialogs (dev only)
  MadeUpDialogs.cs        what those dialogs look like, pixel by pixel (dev only)
  Audit.cs                the mechanical harness (dev only)
  AuditPreviews.cs        its part about the previews in dialogs (dev only)
  SelfTest.cs             hotkeys, settings, migration, adapters, schedule,
                          previews (dev only)
  ProtoA_HwndInspector.cs window hierarchy dumper (dev only)
  Transfer_Curve.cs       per-level transfer function (dev only)
  TestTarget.cs           single controllable target window (dev only)

experiments/
  ProtoC_MagnifierOverlay.cs   the Magnification API rig that settled Greyscale.
                          Research, not product: nothing here ships

measurements/
  magnification-api.md    what the Magnification API actually does
  performance.md          idle and active overhead
  previews.md             the previews in dialogs: times, costs, and what Windows
                          does with new, hung, and ownerless windows
  rulers.md               which products dim their rulers, and why

tests/                    document-safety scripts, an InDesign state probe, and
                          an overlay check against InDesign
tests/fixtures/           settings files written by released binaries, for the
                          self-test; see tests/fixtures/README.md
tools/make-icon.ps1       regenerates an .ico from a source PNG, at the sizes
                          asked for. Builds three: the application icon from
                          assets/source-icon.png, and the two notification icons
                          from source-icon.png and source-icon-cool.png
tools/package.ps1         assembles the release .zip from tracked files
docs/                     this documentation and the screenshots it shows
```

*FEASIBILITY.md* is the engineering log — what was tried and what it measured. *MACOS.md* is a shelved macOS feasibility study. Neither is required reading to work on the utility; both are the record of why it looks like this.

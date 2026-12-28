# Compatibility

What was tested, on what, how sure — and what is known not to work.

- [The dimming is exact](#the-dimming-is-exact)
- [Evidence levels](#evidence-levels)
- [Adobe products](#adobe-products)
- [Displays](#displays)
- [Operating systems](#operating-systems)
- [Future Adobe versions](#future-adobe-versions)
- [Rulers](#rulers)
- [What the Illustrator overlay covers](#what-the-illustrator-overlay-covers)
- [Previews in dialogs](#previews-in-dialogs)
- [The Navigator](#the-navigator)
- [Page thumbnails](#page-thumbnails)
- [Documents that float](#documents-that-float)
- [Known limitations](#known-limitations)

---

## The dimming is exact

204 is not an approximation. At 20 %, the *Strength* window reads `20% (k = 0.80)` and `255 (pure white) now displays as 204.`, and sampling the page in the two captures behind the [front-page screenshot](../README.md) gave 254.8 and 204.2 — a measured ratio of 0.802 against a stated 0.800. The same measurement across all five products gives 0.802, 0.809, and 0.803 for InDesign, Acrobat, and InCopy; Illustrator reads lower only because the two captures are not scrolled to the same pixel.

<p align="center">
  <img src="products.jpg" alt="Illustrator, Photoshop, Acrobat, and InCopy, each shown switched off and switched on" width="820">
</p>

---

## Evidence levels

Six evidence levels, used strictly:

- **Tested** — run here, measured, numbers recorded in this repository.
- **Tested by a script** — a script worked in the real application, and where the overlays were was compared with where they belong. Nobody looked at the screen, and the light was not measured unless it says so.
- **Tested by hand** — used on a real machine and looked at, with no numbers taken.
- **Structurally expected** — the code path is version-independent and the structure it needs is documented, but this exact version has not been run.
- **Experimental** — implemented but not trusted.
- **Unsupported** — will not attach.

"Supported" here means *tested*, measured, by a script, or by hand as the evidence column says, not "I see no reason it wouldn't work". The two are kept apart everywhere in this documentation.

---

## Adobe products

Every ratio below is `canvas luminance with the overlay on ÷ canvas luminance with it off`, at strength 55, where the alpha implies **k = 0.451**. All five 2026 versions were measured in one session against *dist\AbodeNightView.exe* 1.2.0, with all five overlays live at the same time.

| product | version tested | status | evidence |
|---|---|---|---|
| InDesign | 2026 (21.5.1) | Supported | **Tested** — verify 13/13, canvas 183.71 → 82.87, ratio **0.451** |
| Illustrator | 2026 (30.7.0) | Supported | **Tested** — verify 13/13, canvas 118.14 → 53.06, ratio **0.449** |
| InCopy | 2026 (21.5.1) | Supported | **Tested** — verify 12/12, canvas 147.15 → 66.13, ratio **0.449**. Promoted from "structurally expected" only after a document was open and the viewport actually validated |
| Photoshop | 2026 (27.9) | Supported, **off by default** | **Tested** — verify 13/13, canvas 141.02 → 63.53, ratio **0.450**. See [why the default is off](design-notes.md#why-photoshop-is-off-by-default) |
| Acrobat | 26.1.21771.0 | Supported | **Tested** — verify 14/14, canvas 207.02 → 93.98, ratio **0.454** |
| InDesign | 2027 (22.0.1) | Supported | **Tested by hand** on 2026-12-12 — five minutes of use, the canvas dimmed as expected. This is a human looking at the screen, not the verifier's measurement, and it is recorded as such. On 2026-12-28 also with a script, which looked where the overlays were and not at the light: see [Beside the programs themselves](../measurements/previews.md#6-beside-the-programs-themselves) |
| Illustrator | 2027 (31.0.1) | Supported | **Tested by hand** on 2026-12-12 — five minutes of use, the canvas dimmed as expected. Not measured. With the script as well |
| InCopy | 2027 (22.0.1) | Supported | **Tested** with that script, without measuring the light |
| Photoshop | 2027 (28.0) | Supported, **off by default** | **Tested by hand** on 2026-12-12 — over an hour of use, the canvas dimmed as expected. Not measured. With the script as well (28.0.1) |
| InDesign / Illustrator / Photoshop / InCopy / Acrobat, other years | — | Expected | **Structurally expected** — there is no version whitelist; see [Future Adobe versions](#future-adobe-versions). Partly demonstrated: Illustrator **28.7.10** (2024, two majors older than the measured 30.7.0) resolved its viewport unchanged and the overlay landed exactly on the canvas rectangle — 7 structural checks, 0 failures. The photometric half was not taken, because Adobe's own "an older version is installed" dialog was sitting over the canvas and the verifier refuses to measure through an obstruction |
| After Effects, Premiere Pro, Media Encoder | — | Unsupported | Deliberate. The viewport is video, usually dark, and color-critical. Dimming it is the wrong tool |
| Audition | — | Unsupported | No page-like viewport |
| Bridge | — | Unsupported | A thumbnail grid on a dark ground; nothing white to dim |
| Lightroom Classic, Animate, Dreamweaver, XD | — | Not investigated | Not installed on the machine this was built on. Saying anything about them would be guessing |

1.6.0 was also used by hand for an evening, on December 28, 2026, with everything under *Also dim* switched on, and nothing wrong was noticed. Which programs, years, and dialogs were opened was not written down, so that counts for no row of the tables on this page.

---

## Displays

| configuration | status |
|---|---|
| 1920×1080, 2560×1440, 1440×2560 portrait, 1280×720 | **Tested** — 17/17 rectangles exact |
| three monitors, negative desktop coordinates, monitor-edge straddling | **Tested** |
| 100 % scaling | **Tested** — every measurement on documents in the Adobe applications |
| **125 % scaling** | **Tested by hand** — run on a real 125 % desktop; no visible defects in the dimming. This is a human looking at the screen, not an automated measurement, and it is recorded as such |
| other scaling factors, mixed-DPI setups, 4K, HDR, Remote Desktop | Not tested. The overlay code holds no logical-pixel constants for documents, and the text of the program's own windows is checked at 100 to 200 % in the self-test; see [Known limitations](#known-limitations) |

---

## Operating systems

| platform | status | backend |
|---|---|---|
| Windows 11 (26200) | **Tested** | Win32 + DWM layered composition |
| Windows 11, other builds | Structurally expected | same |
| Windows 10 22H2 (19045) | **Tested** on stand-in windows | same. All of *Audit.exe* passes in a virtual machine; no Adobe application was tried there |
| Windows 10 21H2 (19044) | Structurally expected | same |
| Windows 10 before 2004 (19041) | Degraded | everything works except screen-capture exclusion, which is version-gated and reported |
| Windows 8.1 and older | Unsupported | not claimed, not tested; Adobe does not support its 2026 applications there either |
| macOS | **Shelved** | Research only. No implementation, no build, no support claim, until there is Apple hardware to test on — see [MACOS.md](../MACOS.md) |

**The Windows floor is Windows 10 version 21H2 (build 19044)**, chosen because that is the oldest Windows on which Adobe supports the applications this attaches to. Every API used is present from there on, including `WDA_EXCLUDEFROMCAPTURE` (needs 19041). The DPI, monitor, and cloaking APIs are all reached through a fallback cascade, so an older Windows degrades rather than crashes — but that is a property of the code, not a tested claim.

---

## Future Adobe versions

There is no version table anywhere in the source. A product is recognized by **process name plus frame window class**, and then the structure is *validated*:

```text
Illustrator.exe running
  -> a top-level window of class 'illustrator'
  -> ... > OWL.TabGroup > OWL.Document > inner view container
  -> attach
```

An Adobe release from a year that did not exist when this was built attaches normally if it still looks like that, and appears in the tray menu under its own name — which is read from the executable's `ProductName` resource, so it says "Adobe Illustrator 2028" without anybody having typed that.

If the structure has changed, nothing is dimmed and *--probe* says exactly which step failed and what it found instead. That is the difference between a version whitelist and capability detection: the failure is diagnosable without a rebuild.

---

## Rulers

InDesign's rulers are **not dimmed**. Illustrator's and Photoshop's **are**, if you have them switched on. That is not a policy; it is a difference in how the two lay their windows out, and it decides the matter on its own.

InDesign's canvas is a real child window that is inset from the document container by exactly the strips Adobe paints the rulers and scrollbars into:

```text
OWL.Document        43,132  2094x1259
  canvas child      59,148  2063x1227      <- inset 16 left, 16 top
                                              (rulers), 15 right, 16 bottom
                                              (scrollbars)
```

Dimming the canvas therefore leaves them alone for free, measured at ratio **1.000** on all four strips. It also follows *View > Show/Hide Rulers* with no code involved: hide them and the same child window grows to `43,132 2079x1243`, reclaiming the strip, and the overlay follows on the next tick.

Illustrator and Photoshop put their canvas child at the *same origin* as the document container — `42,100 1893x1250` inside `42,100 1909x1291` — and paint the rulers inside it. There is no ruler window to measure and nothing in the geometry that distinguishes a ruler from the artwork under it. Measured on Illustrator at strength 35: the rulers dim to **0.657**, the canvas to 0.646.

Excluding them would mean a hard-coded strip thickness. That fails for the same reason a hard-coded anything fails here: Adobe scales the ruler with its own **UI Scaling** preference, which is independent of the Windows DPI, so a constant that is right on this machine is wrong on the next one — and being wrong means either an undimmed band inside the canvas or a dimmed band across the artwork. Left as a known cosmetic limitation rather than guessed at.

The *--verify* run asserts this: every strip the canvas rectangle excludes is photographed with the overlay off and on and must not have been multiplied by k. Full numbers in [*measurements/rulers.md*](../measurements/rulers.md).

---

## What the Illustrator overlay covers

The overlay covers the whole document viewport, so it dims the artboards, the pasteboard *and the artwork on them*. It does not replace white artboards with dark ones and it is not a UI theme: it is an optical filter over everything in that rectangle. In practice that is what you want — the glare is the artboard — but artwork inside the artboard is dimmed by exactly the same factor.

---

## Previews in dialogs

Off as it comes; *Previews in dialogs* under *Also dim* switches it on.

| product | status | evidence |
|---|---|---|
| Photoshop | Tested by a script | **Tested** in 2026 (27.11.2) and 2027 (28.0.1) on Windows 11, at 100 % scaling, with made-up pages: a script opened 86 different dialogs in each, and some of these in the other interface colors, and what was covered was compared with what is in them. Everything else was tested on stand-in windows with the same classes, sizes, and controls |
| Illustrator | Tested by a script | **Tested** in 2026 (30.8.3) and 2027 (31.0.1) on Windows 11, at 100 % scaling, with the interface in English, and with made-up pages: a script opened 20 dialogs in each, and what was covered was compared with what is in them. All eleven whose own preview is covered were among them, and in 2026 eight of these with the interface at 150 %. Some 80 more without a preview were only recorded |
| InDesign | Tested by a script | **Tested** in 2026 (21.6.1) and 2027 (22.0.1) in the same way, with ten dialogs, among them all six whose preview is covered, and in 2027 also with the interface at 150 %. Some 55 more were recorded in 2027 |
| InCopy | Tested by a script | **Tested** in 2027 (22.0.1) in the same way, with the three dialogs whose preview is covered |
| Acrobat | Tested by a script | **Tested** in 26.3 (26.3.22210.0) in the same way, with the six dialogs that are named below |

**Covered in Photoshop**, exactly and only there: the preview of *Image Size*, also after a change of its size; of *Color Range* and *Replace Color*; of *Gaussian Blur*, *Motion Blur*, *Surface Blur*, *Box Blur*, *Smart Blur*, *Unsharp Mask*, *Smart Sharpen*, *Add Noise*, *Dust & Scratches*, *Median*, *High Pass*, *Minimum*, *Maximum*, *Emboss*, *Oil Paint*, *Trace Contour*, *Diffuse*, and *Wind*; of the older filters *Twirl*, *Ripple*, *Polar Coordinates*, *Spherize*, *Pinch*, *ZigZag*, *Crystallize*, *Pointillize*, *Mezzotint*, *Lens Flare*, *Wave*, and *Shear*; the large one of the *Filter Gallery*, *Mosaic*, *Lens Blur*, *Lens Correction*, *Adaptive Wide Angle* and its magnifier, *Vanishing Point*, and the print dialog, with the pasteboard around the page; the picture in *Liquify*, which the graphics card draws, and which is not looked at but dimmed by its place, between the two scroll bars; the one in *Save for Web*, without the color table, also with two and with four pictures; and the one in *Export As*, with the dark area around the page. *Sky Replacement* and *Match Color* have no preview, but the picture of the chosen sky and that of the source are dimmed, because they are pictures and glare like one. In *Select and Mask*, the document is still a document view of the main window, and is dimmed as one. In a dark interface, the white squares on which some of the older filters draw what they do in lines are dimmed as well, that of *Radial Blur* among them. **Left alone:** *Camera Raw*, on purpose; the older *Color Picker* with H, S, B, L, a, and b selected, the table of 2 to 256 colors in *Save for Web*, the lists of the *Filter Gallery*, *Layer Style*, *Levels*, *Curves*, *Threshold*, *Fill*, *Stroke*, and every other dialog without a preview that was opened, *Preferences* among them. *New Document*, *File Info*, and the file dialogs of Windows (*Open*, *Place*, *Save As*) are not looked at.

**Covered in Illustrator:** the preview of *Print*, *Free Distort*, *Map Art* of *3D (Classic)*, *PDF Import Options*, *Photoshop Import Options*, and *Graph Design*, and those of the *Calligraphic*, *Scatter*, *Art*, *Bristle*, and *Pattern Brush Options*; and in the dialogs that come from Photoshop, *Save for Web*, the *Effect Gallery*, and effects such as *Crystallize* and *Smart Blur*, the same as there. **In InDesign:** that of *Print*, *Print Booklet* on its page *Preview*, *Place PDF*, *Place InDesign Document*, *Image Import Options*, and *Insert MathML*. **In InCopy:** that of the three dialogs to place files, which are those of InDesign. **In Acrobat:** that of *Print*, *Set Page Boxes*, *Add Watermark*, *Add Background*, and *Flattener Preview*, and both of *Add Header and Footer*.

**Left alone in Illustrator, InDesign, and InCopy:** every other dialog, among them *Color Picker*, *Stroke Styles*, *Export for Screens*, and the preview strip of *New Stroke Style*. *New Document* and the file dialogs of Windows (*Open*, *Place*, *Save As*) are not looked at, nor is anything in Acrobat. **Not examined**, among others: *Recolor Artwork*, *PNG Options*, *Place PDF*, *Graph Column*, *Graph Marker*, and the options of the *Eraser* and *Blob Brush* tools in Illustrator; *Composite Font* and the import options for PDF comments in InDesign, and those for SVG files in InDesign and InCopy; *Combine Files* with files in it, *Loupe*, and *Pan & Zoom* in Acrobat; and Adobe's own dialogs for cloud documents.

**In Acrobat, any other preview of at least 200 by 200 pixels is covered as well.** By its own layouts, *Import as Layer*, *Add Printer Marks*, *Advanced Print Setup*, *Preview and Select Page Range*, *Hidden Text Found*, and a few others have one. None of these has been opened. No dialog about color, such as *Output Preview*, *Convert Colors*, or *Ink Manager*, has a field of that size there. The only such fields that are no preview are in *Select Signature Image*, where a signature is typed, drawn, or imported, and whether Acrobat still opens that dialog is not known.

**In another language**, the dialogs of Illustrator, InDesign, and InCopy can have other sizes than the ones the program knows, which are those of the English interface. Most of the previews in them keep theirs, because these are fixed numbers in the files of both applications, the same for all languages. Two are as wide as what is around them, in *Place PDF* and *Print Booklet*, so these may stay bright in another language. So may that of InDesign's *Print* in the light interface, which is nearly as light as the dialog, and the brush tip in *Calligraphic Brush Options*. *Map Art* can be resized, so it is only covered if it opens at its English size. Where the size of a dialog is not known, the program searches it for a preview that has the size of a known one, and covers that some 0.2 s after the dialog has opened, instead of at once. When somebody goes on to another page of such a dialog, what is in that place then can stay dimmed for up to three seconds. This follows from the files, and has been tried with made-up dialogs only. If a preview stays bright, open the dialog and choose *Diagnostics...*: the line with the class and the size of the dialog is all that it takes to add it.

**Not tried in Photoshop:** another scaling than 100 %, a second monitor, the newer *Color Picker* with rounded controls, *Export As* with two pictures, a bent curve in *Curves*, and *Reduce Noise*, which did not open.

**On stand-in windows**, on Windows 10 at 100, 125, and 150 % scaling, the preview was covered to the pixel, stayed covered through clicks, moves, resizing, and changes of the picture, and was uncovered when the dialog closed, was hidden, was minimized with its application, hung, or was killed, also while its own application or another one was busy. The numbers are in [*measurements/previews.md*](../measurements/previews.md).

---

## The Navigator

Off as it comes; *Navigator panel* under *Also dim* switches it on.

| product | status | evidence |
|---|---|---|
| Photoshop | Tested by a script | **Tested** in 2026 (27.11.2) and 2027 (28.0.1) on Windows 11, at 100 % scaling: docked at three sizes, behind another tab and in front again, with one document, with two, and without any, in full screen mode with the menu bar, floating, and already floating when the program was started. As the flyout of an icon, the windows were only recorded, and the dimming was tested on windows built like them: covered to the pixel, gone and back with the tab, along with every change of size, and never twice |
| Illustrator | Tested by a script | **Tested** in 2026 (30.8.3) and 2027 (31.0.1): floating, with one document, with two, and while one floats, and in 2026 with the interface at 150 %; and docked, with one document and with two, zoomed, and while the edge of its dock was dragged. Behind another tab, it was tested on windows built like it |

---

## Page thumbnails

Off as it comes; *Page thumbnails* under *Also dim* switches it on.

**Tested** by a script in Acrobat 26.3 (26.3.22210.0): the panel opened, and closed by its tab, with another page and with another document, and *Organize Pages* in the place of the document. Scrolling, and the way back from there, were tested on windows with the same names. The views are covered to their edges, with the gray around the pages.

The panels with small pages in the other products stay bright: *Pages* in InDesign, and *Layers*, *Links*, *Asset Export*, and *Flattener Preview* in Illustrator. No window and no name tells them from any other panel, and the program does not look at panels.

---

## Documents that float

A document that has been taken out of its tabs is in a window of its own. It is dimmed like any other, as it comes. **Tested** by a script in Illustrator, InDesign, and Photoshop 2026 and 2027, and in InCopy 2027: taken out of its tabs and put back, moved, resized, zoomed, and in front by turns with the document in the main window. Each of them was covered exactly, but for up to 0.3 s when it was taken out or put back. Two that float over each other were tried in Photoshop, and clicks between them on windows built like these. InDesign's *Story Editor* is such a document as well. In 2026 and 2027, it was covered 0.05 to 0.16 s after it had opened, and the overlay followed within 0.05 s while it was moved and resized.

---

## Known limitations

**A preview in a dialog can stay bright.** The search leaves alone whatever is not clearly a picture. In a dark interface, that is a preview in flat colors of which less than a quarter is white paper, a comic without shading on a colored background for example; a blur dialog that opens with a radius of some 30 pixels or more, because what is left of the picture then changes as evenly as a gradient does; and a dialog that opens on large square pixels, as on a picture at 800 % or more, because a table of colors looks like that. In a light interface, it is line art in black and white as well, because lists and graphs are drawn the same way there, and a blank page is only recognized in the top left corner of its dialog, where *Image Size* and the blur dialogs have it. In the light colors of Photoshop, the preview of *Color Range* stayed bright, and so did the white squares on which *Twirl* and *Shear* draw their lines. A preview smaller than 40 pixels (at 100 % scaling), a long one less than 100 pixels high, or one with a scroll bar at its right edge and none under it is not recognized either. And one with a gutter in the very gray of the interface near its right edge, and a narrow strip of even color after that, looks like the *Color Picker*. *Diagnostics...* under the tray icon says which rule it was. None of this holds for the older filters and the large ones, such as the *Filter Gallery*: their preview has two scroll bars, and is dimmed whatever is in it. Nor does it matter in Illustrator, InDesign, and InCopy for a dialog that is known by its size.

**Acrobat with *No Scaling* has not been tried.** On a scaled display, with *Scale for screen resolution* in its preferences set to that, its dialogs may be smaller than the program expects, and their previews may stay bright.

**One color field can be dimmed.** In the older *Color Picker*, with *Only Web Colors* ticked, S selected, and the color #333333 chosen, half of the bar beside the field has the color of the darkest interface, and the bar is what the field is told by. It is uncovered as soon as another color is chosen.

**A preview is bright for a moment when a dialog is opened for the first time.** It is covered once two looks at it agree. In Photoshop, that was 0.03 to 0.14 s after the preview had become bright, with an earlier build that was some 0.02 s faster. On a machine that was busy with other work, it was 0.1 to 0.5 s, and up to 1.2 s in the large dialogs, such as the *Filter Gallery*: Photoshop takes longer to paint a dialog then, and the program waits for it. The next time, a dialog of the same shape is covered at once. In Illustrator, the dialogs that come from Photoshop are covered in the same way, 0.2 to 0.5 s after they had appeared for effects, and 0.8 to 1.8 s for *Save for Web*. Of the others in Illustrator, InDesign, and InCopy, only one whose size is not known is covered late. In Acrobat, nothing is looked at, but on a busy computer a cover took up to 1 s.

**Not tried in the programs themselves:** two documents side by side, InDesign's presentation mode, and Acrobat's full screen. No script has, and nothing was written down about them from work by hand. Side by side, both documents are dimmed on windows built like theirs.

**A document that is put beside another one can be bright for up to two seconds.** A window is searched for new documents when one goes, and otherwise at every eighth look. One in the same group of tabs takes the place of another and is dimmed at once.

**After an application has hung, a page can be bright for a moment.** Once it answers again after more than five seconds, Windows puts its windows in order, and until that is done, an overlay can lie under its window. That took 0.2 s at most in Acrobat on a busy computer, but up to two seconds with *Previews in dialogs* ticked, when a dialog came up at the same moment. Or it lies over that dialog, which is dimmed as a whole until then: seen four times in Acrobat with *Previews in dialogs* ticked, for 0.7 to 1.4 s.

**A dialog an application raises while it is in the background looks dimmed.** Windows will not let a non-foreground process take the top of the z-order — explicitly raising it does not help either; that was measured. Clicking the dialog fixes it instantly, and the overlay is click-through so the dialog is fully usable meanwhile. Not fixed, because the fix is the adjacency rule already measured as a flicker cause. The dialogs that the program follows with *Previews in dialogs* ticked are the exception, in every product: one that opens in the background is above the overlay a quarter of a second later at most, unless the application has just come back from a hang.

**An Adobe application running as administrator flickers.** Windows does not let a program with normal rights tie its window to one of a program with administrator rights, so the overlay can only be put back on top after each click. Start both with the same rights. *--diagnostics* shows it as a growing number of refused owner links.

**Illustrator, Photoshop, and InCopy dim their rulers along with the canvas.** Their canvas child window starts at the document origin and the rulers are painted inside it, so there is no rectangle to exclude — see [Rulers](#rulers) for the measurements and for why a fixed inset was rejected. InDesign is unaffected: its rulers sit outside the canvas window and stay at full brightness, but for about one frame at a time while a dock or the window is made wider or narrower.

**Display scaling: 100 % is measured, 125 % has been checked by eye, the rest is untested.** All three monitors on the development machine are 96 DPI, so every number on documents in the Adobe applications is a 100 % number; 125 % was run by hand on a real desktop with no visible defects in the dimming, which is a person looking at a screen rather than a measurement. The dimming of documents in the Adobe applications has not been tried above that, or with mixed scaling. On stand-in windows at 125 and 150 %, the overlays were in their places, and the previews were exact to the pixel. The program's own windows were also looked at on real 100, 125, and 150 % displays, in a virtual machine. What *is* established mechanically: there is not one hard-coded pixel coordinate in the path of an overlay on a document, every rectangle there is a physical-pixel `GetWindowRect` fed straight to `SetWindowPos`, and the process is made PerMonitorV2-aware before any window exists. Where the preview is in a known dialog, and where the page in the *Navigator* ends, is known in pixels at 100 % and multiplied by the scaling of the interface.

**Global shortcuts beat the application's own** — which is why none is bound out of the box. `RegisterHotKey` is a system-wide grab dispatched before the focused application sees the key, so anything you bind is taken from every program on the machine. Collisions with another application are detected and reported rather than silently swallowed, and the editor warns before you take a key your own keyboard layout needs. See [Shortcuts](usage.md#shortcuts).

**The schedule is edge triggered, and that is deliberate.** Switching the dimming off by hand inside a scheduled period keeps it off until the range next begins or ends, rather than for a quarter of a second. The cost is that "put it back the way the schedule wants it, now" is not a thing you can ask for; the answer is to wait for the boundary, or to switch it by hand.

**Product toggles apply to every instance** of that product. Two InDesign windows are either both dimmed or both not. `--pid=` restricts the whole utility to one process if you need that.

**Acrobat's floating page toolbar** is an owned window that sits over the page. It is re-seated above the overlay on activation, so it is undimmed while you are working in Acrobat. If you have not clicked into Acrobat since it appeared, it may be dimmed with the page.

# Internals

How the dimming is produced, and how the windows that produce it are found and kept in place.

- [How it works](#how-it-works)
- [The limitation this leaves](#the-limitation-this-leaves)
- [Architecture](#architecture)
- [Z-order](#z-order)
- [Input](#input)
- [Tracking](#tracking)
- [Previews in dialogs](#previews-in-dialogs)
- [The Navigator](#the-navigator)
- [Page thumbnails](#page-thumbnails)

---

## How it works

The overlay is a black window with `WS_EX_LAYERED` and `SetLayeredWindowAttributes(alpha)`. DWM composites it source-over:

```text
out = src·α + dst·(1−α)
    = 0·α   + dst·(1−α)
    = dst · k                 where k = 1 − α
```

A black source turns alpha blending into an exact per-channel multiply, computed by the compositor, with no screen capture, no duplicated rendering, and no added latency. 55 % strength is k = 0.45.

**Measured, not assumed.** *Transfer.exe* recovers the per-level curve from a before/after capture of a six-step wedge:

```
   in    out     in·k    linear-blend
     0    0.0      0.0            0.0
    32   14.0     14.5           19.0
    64   29.0     28.9           42.0
   128   58.0     57.8           88.0
   192   87.0     86.7          133.9
   255  115.0    115.2          179.2

  best-fit k = 0.4517
  mean |error| vs  out = in·k      : 0.22 levels
  mean |error| vs  blend in linear : 26.32 levels
```

DWM composites layered windows in **sRGB-encoded values** — a plain 8-bit multiply. No gamma correction belongs anywhere in the path. This was measured twice on unrelated targets: 7,593,903 pixel pairs over InDesign's GPU-composited canvas (k = 0.4510, 0.21 levels from a pure multiply) and 2,845,152 over a plain GDI window with no Direct3D anywhere (k = 0.4517, 0.22 levels). The two agreeing is what establishes that **the dimming does not depend on the target's renderer** — it is identical over a window Adobe did not draw.

---

## The limitation this leaves

Alpha blending gives you `out = k·dst + c·α` and nothing else. One shared `k`, no per-channel gain, no channel mixing, no curve. So white lands at 115 rather than the 130 a compressed-highlight curve would give, and the midtones sit lower than ideal:

| in | Neutral gives | a tone curve would give |
|---|---|---|
| 0 | 0 | 0 |
| 32 | 14 | 28 |
| 128 | 58 | 85 |
| 255 | 115 | 130 |

That is a real cost, honestly paid for zero latency. The modes that would have avoided it, and the measurements that removed them, are in [Design notes](design-notes.md#rendering-why-there-is-one-filter).

---

## Architecture

```
                 discovery: one EnumWindows pass
                            |
        +-------------------+-------------------+
        |                   |                   |
   InDesignTarget    IllustratorTarget    AcrobatTarget      <- adapters
        |                   |                   |
        +-------------------+-------------------+
                            |
                   validated viewports
                            |
                    overlay controller
                            |
        +-----------+-------+-------+-----------+
     overlay     overlay        overlay      overlay         <- one per viewport
```

**Product-specific knowledge lives only in the adapters.** Each one knows its process names, its frame window class, and the *structural relationship* its viewport sits in — and validates that relationship before it will return a rectangle. The overlay engine below them knows nothing about Adobe.

The four OWL products share one adapter class parameterized by name, because they measurably share one hierarchy:

```
<frame class>                indesign | illustrator | incopy | Photoshop
  OWL.Dock
    OWL.TabPane
      OWL.TabGroup
        OWL.Document         <- the document viewport
          <inner container>  <- the canvas, strictly inside it
```

| product | OWL.Document | inner container | inner/outer |
|---|---|---|---|
| InDesign | 43,132 2094×1259 | 59,148 2063×1227 | 96 % |
| Illustrator | 42,100 1909×1291 | 42,100 1893×1250 | 94 % |
| Photoshop | 663,1532 1470×939 | 663,1532 1454×923 | 97 % |

The inner container's *class* is not shared — InDesign and Illustrator use `DroverLord - Window Class`, Photoshop uses `Static` — so the canvas is found by the geometric relationship (largest visible descendant strictly inside `OWL.Document`, at least half its area). That was already the verified InDesign rule; it now lives in one place and every product uses the same code.

**The canvas gets its place last.** While a window, or a dock in it, is made wider or narrower, the application lays out `OWL.Document` first and what is in it up to 0.03 s later. So the program listens to the events of every window in there that is large enough to be the canvas, by the same measure of half the area. The canvas alone would not do: in Illustrator, there is a container of the view's own size around it, which is smaller for a moment while the view grows, counts as the canvas, and then grows as well. Until 1.5.1, only the next tick saw all this, and a bright edge ran along for up to a quarter of a second.

**A document that floats is one more frame.** Taken out of its tabs, it is in a top-level window of its own, an `OWL.DocumentWindow`, which the main window owns and which has the same hierarchy inside. The same in Illustrator, InDesign, and Photoshop 2026 and 2027, and in InCopy 2027. So its overlay belongs to that window, and lies above the one on the page in the main window. In Illustrator and InDesign, the view takes its own window along when its document is taken out of its tabs, and back again. So a view that is known counts only while it is still in the window it was found in.

Acrobat is a different framework and gets its own adapter: `AcrobatSDIWindow` → an `AVL_AVView` whose **window text** is `AVPageView`. Acrobat names its views in the title rather than the class, which is a far stronger key than a class shared by 23 windows in the same process.

**What this deliberately is not:** a "largest child window" heuristic applied to every Adobe application. That is the exact mistake the first audit removed — it picked up transient windows during editing and dragged the overlay onto the wrong rectangle. Generalizing meant *one lifecycle and one overlay engine plus small validated adapters*, not one clever guess.

**x64 only.** The research prototype uses the Magnification API, which Microsoft documents as unsupported under WOW64, so everything here is built x64 and there is no x86 build.

---

## Z-order

Each overlay is made an **owned window** of its application frame (`SetWindowLongPtr(GWLP_HWNDPARENT)`). Windows then keeps an owned window above its owner and raises the pair together, so activating the application cannot produce even the one-frame gap that chasing the z-order leaves behind.

**The link comes with something nobody asked for, which is taken back at once.** Between two processes, it merges the input queue of the overlays' thread with that of the application, and through this thread, those of all applications that have an overlay. While one of them was busy, a click into another one arrived only when that one answered: 2.7 s late, with one that took no message for 3 s. Opening the tray menu made the overlays' thread wait as well, and a dialog that closed in the meantime left its overlay behind, a dark rectangle on the bare page. The link does not depend on the merged queues, so `AttachThreadInput` takes them apart again right after it. *Audit.exe* keeps one application busy and clicks into another one, opens the menu, and closes dialogs meanwhile. The numbers are in [*measurements/previews.md*](../measurements/previews.md).

The link is also **given back**. It is the only state this program leaves inside another process's window tree, so it is dropped the moment an overlay stops being attached — when the document goes away, and before the window is destroyed at exit. Two reasons, neither cosmetic: Windows is documented to destroy a window's owned windows along with the owner, so a pooled spare left owned is a window volunteered for destruction the next time the application quits (measured since, one that belongs to another process stays instead, visible and without an owner, which is no better); and the check that decides whether to re-own asks the window (`GetWindow(GW_OWNER)`) rather than a cached handle, because window handles are recycled and a stale one can match a brand-new frame. *Audit.exe* asserts both halves — that detaching returns the owner to `NULL`, and that reacquiring takes it back rather than silently degrading to `zmode=above`.

**An overlay is let go of long before it is destroyed.** An application puts a window that it shows or raises in order together with everything the window owns. If one of those is destroyed in that moment, Windows drops the window itself from the order, and with `ShowWindow`, it stays hidden. For the main window, that is the whole application. Until 1.5.1, an overlay that was not needed any more was destroyed as soon as the window under it was hidden, and an application that showed its window again within 2 ms hit that very moment. With a made-up window with two documents, the window was missing in 18 of 80 tries with 1.5.1, and with a build in between even in 22 of 24, and once in 15 exits. An overlay that is only hidden and has no owner any more does no harm: 0 of 940 tries. So overlays stay in the pool until the exit, where all are let go of at once and destroyed a second later. Meanwhile, the program answers what an application asks its overlays, and another copy can be started. Whatever closes all windows of a program, such as *taskkill* without */F*, does not close an overlay. One way is left that this program can do nothing about: when it is killed, its windows go at once. In more than 100 kills beside a window that was hidden and shown all the time, that did no harm.

**A refused link is asked for again.** Windows turns the link down, with error 87, in two cases: the frame has just been closed, or its program runs with administrator rights and Abode Night View does not. Until 1.5.1, one refusal was final. The overlay fell back to chasing the z-order and stayed there for the rest of the session, on every frame it was used for afterward, and each click into the application then showed the bare page until the chase caught up. Recorded in Photoshop on a copy that had been running for four days: 75 bare moments in two and a half minutes of work, up to 260 ms long. A refusal is now remembered for the frame that refused, and that frame is asked again a second later. *--diagnostics* counts the refusals and names the last one. *Audit.exe* produces one on demand, by making the overlay the owner of the frame first, and checks that clicks uncover the page while the link is missing and no longer do once it is back.

Ownership is necessary but **not sufficient**, and the invariant is re-checked every sync. Three separate faults are corrected:

1. **Not above the owner at all.** "An owned window is above its owner" is enforced when the owner is *activated*, not when it is re-ordered some other way. Showing another owned window raises the owner without taking the overlay with it, and the dimming then silently stops. Regression-tested: reproduced deterministically, recovery measured at 59–185 ms single-target and 135–250 ms with several targets tracked, over four consecutive runs.
2. **A foreign window sandwiched between overlay and owner**, or one that has overlays of its own: a dialog that is followed (see [Previews in dialogs](#previews-in-dialogs)), a panel, or a document that floats. With two maximized Adobe applications on one monitor, InDesign's overlay can be left above Illustrator's frame — legitimately above *its own* owner the whole time — and Illustrator's canvas is then dimmed twice. Measured before the fix: Illustrator's canvas came out at k = 0.176 against a requested 0.451, with every structural check passing. A dialog gets there when its application is in the background: Windows leaves it under what is there already. It is the dialog that is moved then, so the overlay is not told, and it is put right within a quarter of a second.
3. **Just activated.** Activating an application raises its frame with every window it owns, and Windows puts ours at the *top* of that group — above the application's own floating panels, and above a dialog that has just opened. It is re-seated when the event about the activation comes in, and once more when Windows has moved it. That can be half a millisecond after the event has been handled, and it undoes what was put right then, so the overlay goes by the message that a window gets when its place in the z-order has changed (`WM_WINDOWPOSCHANGED`).

What is deliberately **not** checked is "is the overlay adjacent to its owner", continuously. That was tried and measured as the flicker cause: the owner's own transient windows appear between the two many times a second while you edit, and every correction is a visible flash. Windows belonging to the owner are therefore ignored; only a foreign window, one with overlays of its own, or an activation is a fault.

---

## Input

`WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW`, `WS_EX_APPWINDOW` cleared, `WM_NCHITTEST` → `HTTRANSPARENT`, `WM_MOUSEACTIVATE` → `MA_NOACTIVATE`, `ShowWithoutActivation`. Measured: `WindowFromPoint` never returns the overlay at any of 81 probe points; the overlay is never the foreground window; it never appears in *Alt+Tab* or the taskbar.

---

## Tracking

One global WinEvent hook (foreground, move/size, minimize) plus **one per tracked process**, added and removed as applications start and quit. A process-scoped hook dies with the process it was created for, so it is re-armed — without that, quitting and restarting an Adobe application silently dropped tracking back to the 250 ms safety-net timer.

`WINEVENT_OUTOFCONTEXT` with a null module handle: **no DLL enters any Adobe process.**

**A document view stays on the list for as long as it is there.** A window is searched for its views when one of them goes, and otherwise at every eighth look. The search leaves out what sticks out of the window, because that is no view in its place. But while a window with two documents side by side is made smaller, one of the two has its new place already, and the other one still sticks out. If the search came by just then, that page was bright until the next one. So what is still there stays, also when it is not found.

**An overlay that is on its page stays on it.** When a window or a document appears, the overlays that already cover a viewport are kept there first, and only then does the new viewport get one. In a single pass, the newcomer took the first overlay in the pool, which was the one on another page, and that page was bare until it was given a replacement.

**A view that is gone for a moment is sat out.** An application that rebuilds its document view has none for a few milliseconds, and hiding the overlay on the first failed lookup is a flash. It is kept where it was for four failed lookups, and in any case for half a second. The time matters as much as the count: every window event is a lookup, and moving a window sends dozens of them.

**A program that hangs keeps its overlays until somebody moves its window.** Once it has taken no message for five seconds, Windows shows a picture of the window in its place, a window of the class `Ghost`. The page glares in that as it did before, so nothing is uncovered. (A click on it raises it above the overlay, and the page is bright then.) But it can also be moved and minimized, while the window itself is still where it was to every query, and the overlays would stay behind on the bare desktop. So when there has been a ghost with the rectangle of the window and there is none any more, they are taken away until the program answers.

---

## Previews in dialogs

Photoshop paints the preview of a filter, or of *Image Size*, straight into the dialog, and Illustrator, InDesign, and InCopy do the same. There is no window to ask for its rectangle, so this is the one place where the program looks at pixels to find out where an overlay belongs. It does so only with *Previews in dialogs* ticked, which it is not as it comes: without the tick, no dialog is followed, no timer runs, and nothing is looked at. The dimming itself is what it is everywhere else: a black layered window, blended by DWM. The numbers behind this section are in [*measurements/previews.md*](../measurements/previews.md).

**Which windows.** The adapter names the classes and the style of a product's dialogs. For Photoshop, these are four classes, each with a title bar, recorded in Photoshop 2026 and 2027: `PSFloatC` for *Image Size*, most filters, and many others; `StandardMultiplugin_WindowClass` for the older filters, such as *Twirl* and *Crystallize*; `PSFilter_WindowClass` for the *Filter Gallery* and the other large filters; and `#32770`, the standard dialog of Windows, for *Save for Web* and *Export As*. Without a title bar, a `PSFloatC` is one of the small pickers for gradients, patterns, and contours, which are left alone. So are alerts (`PSDialogBox`).

**Of Photoshop's standard dialogs, only two are taken**, and it takes four things to be one of them: a window of the class `DroverLord - Window Class` directly in it that covers at least three quarters of its width and height from the upper left corner on, a dialog that can be resized, at least 800 by 600 pixels at 100 %, and a text field in its left fifth that is in its uppermost or its lowest quarter. *Levels*, *Curves*, and the other adjustments of Photoshop 2027 are built the same way, have no preview but graphs and sliders full of colors, and are left out by the second and the third: none of the 14 that were recorded can be resized, and the widest has 704 by 450 pixels, the highest 410 by 536. *Save for Web* has 1119 by 842 and *Export As* 1200 by 860. The limit is closer to the small ones, because the two may have to be smaller on a small screen; and where 800 by 600 pixels at its scaling are more than four fifths of the work area, those four fifths are the limit. *New Document* can be resized, has 1080 by 690, and no preview, but templates whose pictures would be taken for one. The text field leaves it out: *Save for Web* has its zoom in the lower left corner, and *Export As* the size to export in near the upper left one, while the fields of *New Document* are on the right. A dialog that has been told by all of this stays what it is until it is gone, because the windows in it go first when it closes. The file dialogs of Windows are standard dialogs as well, large, and can be resized. They show the names and pictures of files, so they are never looked at: there is no window of that class in them. *Audit.exe* opens a real one to check that.

**What is read.** `GetDC` and `BitBlt` copy the client area of that one window, without a message to the application. `PrintWindow` would ask the application to draw itself, and the accessibility interfaces would call into it. The copy is searched on a worker thread and then overwritten. So is everything the search has written down about it on the way, which shows what the picture looks like, too: a map of the background, where every piece begins and ends in each row, and the colors in the order they were met. *Audit.exe* looks for all of that in the memory of the program once a dialog has closed.

**What is not known to be painted is left out of the copy.** The graphics card can draw a window inside a dialog past the picture of that dialog, as it does in *Liquify* (`Liquify_D3D12Window`). Windows hands out something at its place all the same: a copy of what the screen showed there when somebody first touched the picture of the dialog, whosever windows those were. Seen in Photoshop on Windows 11, where it was the lock screen. `GetUpdateRect` does not tell, because the window has said that it is painted. So it goes by the class: the controls of Windows count as painted (Photoshop draws most of its own, and none has been found that was not), and so do `PSViewC` in a `PSFloatC`, and the windows of the class `DroverLord` in these standard dialogs. The place of every other window is not asked for at all: the copy is made in pieces around it, and thrown away if another such window has appeared in the meantime. To the finder, it is a control. It stays left out until the dialog closes, also when the window is hidden or gone, because nobody may have painted over what was there. If such places fill more than half of a dialog, the dialog is not looked at.

**Between two scroll bars, such a window is dimmed by its place.** The scroll bars say that it is a view of a picture, as they do for a painted one, and *Liquify* has them. There is nothing to look for then and nothing to wait for: the overlay is on it from the moment the dialog appears, whatever is in it, and follows that window. An application moves its windows one after the other, so that the scroll bars are not where the picture ends for a moment while the dialog is resized. That is sat out for half a second. When the window itself is hidden or gone, the overlay goes at once.

**Camera Raw is left alone on purpose**, because everything in it is there to judge the brightness and the colors of a photo by. It is a `PSFilter_WindowClass`, like the *Filter Gallery*, and is told by the windows in it, whose classes begin with `CR`. And it has no two scroll bars around a view, as all the others of that class do. Without them, no dialog of that class is looked at, so *Camera Raw* is not either while its own windows do not exist yet.

**In Illustrator, InDesign, and InCopy, a dialog is told by its size.** Nearly all of theirs are standard dialogs that one window of the class `DroverLord` fills. (A few of InDesign, such as *Check Spelling*, are windows of that class themselves. None of them is known to have a preview, and they are not followed.) Only the text fields in them are windows, and some dialogs have none, so there is nothing else to tell one by. *src\Targets.cs* has the sizes of seventeen dialogs, and where the preview is in each. Two are special. *Calligraphic Brush Options* has two previews, side by side; each is judged by itself, but the second one only counts while the first one is there. And *Print* in Illustrator is not always as wide, 680 pixels as a rule, but once 733 and once 824, so it is known by its height and one of its text fields as well. The place of the preview is covered as soon as the dialog opens. Then the edges of the dialog, its text fields, and that place with eight pixels around it are copied, and nothing else of it. There has to be a box with exactly those edges, with the background of the dialog outside of at least three of them, and with something in it. If there is not, this is another dialog of the same size, or another page of this one, and the cover goes: at once when the dialog has just opened, and within a second when somebody goes on to another page later. No window says that, so such a dialog is looked at every 0.4 s for as long as it is open. If the box is empty, because the preview is switched off in the dialog, it goes within two seconds, and is not there the next time. *Print Booklet* has text fields in that place on its first page. They go up to 0.7 s before the dialog does, and leave it looking like the page with the preview. So after the first moment, a preview is only covered when a look has found it.

**The size of a dialog depends on the language, that of most previews does not.** An application makes room for its texts when it opens a dialog. Most previews have fixed numbers in the files of InDesign and Illustrator, one for all languages. Two are as wide as what is around them, in *Place PDF* and *Print Booklet*, so they may have another size there. So any other dialog of that kind is searched like one of Photoshop's, and of what is found, only a rectangle with the size of a known preview counts. The interface can be scaled from 100 to 400 %, apart from the display, and a text field of one line says by how much. In a dialog with such a field, only the sizes at that scaling count, give or take three pixels; in any other, those at every scaling, give or take one at 100 %. Of 141 other dialogs that were opened with the interface at 100 %, none has one, and none is found in their pictures at 150, 200, and 250 %. InDesign's *Print* is not found that way in the light interface, because the box with its preview is nearly as light as the dialog. That rule also leaves alone what the search would take for a picture, such as the list in *Stroke Styles*.

**Of the dialogs there that can be resized, only *Map Art* is taken**, by its size when it opens and by its one text field, because other dialogs can be dragged to that size. Its preview grows with it. *New Document* can be resized as well, and shows somebody's files, so it is never looked at, whatever size it has: it has a button in its title bar to close it, and no dialog with a preview there does. The file dialogs of Windows have no window of the class `DroverLord`. *Save for Web*, the *Effect Gallery*, and effects such as *Crystallize* are Photoshop's own dialogs in Illustrator, too, and are told as they are there.

**In Acrobat, a preview is a window**: a static control without any style, which a label always has. One of at least 200 by 200 pixels at 100 %, or 600 by 100 as in *Add Header and Footer*, is dimmed by its place. No dialog of Acrobat is ever looked at.

*src\DialogPicture.cs* is the only code that reads pixels while the program runs; *--verify*, *--baseline*, and *--shot*, which photograph the screen, are commands of their own.

**What counts as a preview.** The background is the most frequent color around the controls and along the edges of the dialog. It has to be on half of these places, or all along the edges: around the fields of *Export As*, there is another shade, and with the dialog made smaller, less than half is left. Whatever is neither background nor under a control, hangs together, and is a solid rectangle of at least 40 by 40 pixels (at 100 % scaling) is a candidate. Background that is less than three pixels thick separates nothing: a line of the dialog's own gray across a page, such as a blurred panel border, would tear it in two. (So two previews that stand closer together than that are covered as one, with the gap between them.) Small things that touch the rectangle, such as a label or a focus ring, are cut off first. A flat box is searched once more, for a small picture on a pasteboard of its own, which has to hold nearly everything that is bright in the box: on a black page, a caption is not dimmed without the speech balloons beside it. (On a panel with controls on it, it does not have to, because text fields are bright as well.)

**A view with two scroll bars is a preview, whatever is in it.** The older filters and the large ones, such as the *Filter Gallery*, show the picture in one, with a scroll bar to the right of it and a second one under it, which ends where the first one begins. A list has only the first. The scroll bars also say where the view ends, and how thick the line around all of it is. It is covered whole, the pasteboard around a small page included, as soon as there is something bright in it.

Of the other candidates, these are left alone:

| left alone | how it is told |
|---|---|
| a list | a scroll bar at its edge; or one to the right of it, as high as itself and no farther away than it is wide |
| a group of controls | mostly background inside its frame, or controls on it |
| a swatch, an icon, a graph | flat colors without white paper, or flat from top to bottom, as the bars of a histogram are; below 100 pixels, whatever has little detail, or is a long bar |
| the field in the *Color Picker* | a bar to the right of it that is as high as itself, at least 16 pixels wide, with free space after it, and away from the field by a third of its own width or more, but not by more than that width. In the older *Color Picker*, the mark on the bar comes so close to both that field, mark, and bar are one piece to the search; the bar is at the right end of it then. The size of the field does not tell: in the older one, it has 256 by 256 pixels, and the newer one can be resized. Nor do the colors, because the Lab planes bend as a blurred picture does. The bar has one color from left to right, and a clear one in at least half of its height: a gradation that comes to the gray of the dialog near the right edge of a preview leaves a gap and a strip there as well. Nothing else in such a dialog is a preview either: a white swatch can look like a blank page |
| a graph with the histogram of a photo, which has as much detail as a picture | in *Curves*, a thin bar with all tones right under it, as wide as itself, and another one to the left of it, as high. In *Levels* and *Threshold* in a scaled interface, where the bars run into each other: each column goes from the same ground to the color of the bars without turning back, and they are of many heights |
| another color field, a gradient | colors in even steps along straight lines, in both directions or from top to bottom |
| a table of colors | flat cells of many colors between the lines of a grid, at least six of them and at least 8 pixels apart, at any scaling, because Photoshop's interface can be smaller than what the monitor is set to. (The squares behind a transparent picture are a grid of two colors) |
| a dark picture | less than 3 % of it is brighter than dimmed white |
| what the graphics card draws | reads as black throughout, so nothing is known about it |

In a dark theme, a drawing in flat colors is a page if it is colorless with some white in it, or if a quarter of it is white. In a light theme, lists and graphs are drawn on white, too, and nothing tells one without a scroll bar from line art on a page. There, such a drawing is only taken for a page when it is nearly blank and in the corner where *Image Size* and the blur dialogs have their preview, with every control to the right of it or below it. In doubt, a rectangle stays as it is.

A blur with a radius of some 30 pixels or more leaves so little of a picture that it changes in even steps as well. A dialog that opens with such a radius keeps its preview bright. One that is already covered stays covered.

**When.** With no dialog open, nothing runs: no timer, no thread, no buffer. A new dialog is looked at as soon as its application has painted it, about 45 ms after it has appeared at the earliest, and again some 30 ms later, and covered when two looks agree. After that, the looks become rare, 0.4 s apart at first and 1.5 s later on, unless a control in the dialog appears, moves, or goes. (In a dialog that is told by its size, they stay 0.4 s apart. While a message or another dialog is open over one, so that it is disabled, there are none once its covers have settled: nobody can change anything in it, and Illustrator leaves out the tip of the brush in *Calligraphic Brush Options* then.) One in which that happens all the time is looked at closely for two seconds and every 0.4 s after that. So once a dialog has been resized for longer than two seconds without a pause, it can take about a second until a preview that keeps its proportions is covered exactly again. One that keeps its distances to the edges of the dialog stays covered exactly all the while. Where the picture was is remembered for as long as the program runs, so that the next dialog of the same shape is covered before it has drawn itself. The shape is the class, the size, the scaling, and the place of every control that can be seen.

**It is not looked at before its application says that it has painted it, however long that takes.** Until then, a new window is blank, and whoever touches its picture first makes Windows fill it with a copy of what the screen shows in its place. That is not the dialog but whatever lies there, under it or over it, the window of any other program included, and from then on, it is there for all to see. The same goes for the new part of a dialog that has been made larger. `GetUpdateRect` says, without a message, whether the application has yet to paint the dialog or anything in it. That is asked after a dialog has appeared, after each change of its size, and when a part of it comes back from beyond the edge of a display, and the answer has to be no twice in a row, about 15 ms apart. After a change of size or a return of a dialog that has been looked at before, it has to be no for 300 ms, because Windows can lose what an application draws in the new part if somebody reads the window just then, and that part shows a copy of the screen until it is drawn again. (One that takes longer than 300 ms from the beginning of its painting to its first drawing can still lose it.) The cover stays on the preview meanwhile. What lies beyond that edge may never have been painted, and is not reliably the picture of the dialog: it was read as black, as white, and as what had been there before. So it is left out of the search. A preview that is dragged partly off the screen would hang together with it.

**And it is not searched before it shows that it is there.** That answer comes from the application, which gives it when it begins to paint and not when it is through. One that takes its time in between has a copy of the screen in its dialog, and a white page in that is large, solid, and bright, just like a preview. So in the first two seconds after a dialog has been painted, only its edges are copied at first, and its controls with eight pixels around each. Three quarters of the controls have to show in that, each with one even color around it, at least half of them on the background, and that background has to be all along the four edges. Only then is the rest copied and searched. A text has something at the place of every control as well, but its lines do not end where the dialog does. Of made-up windows of other programs under recorded dialogs, 42 % would have passed for the dialog by its controls, and 1 % do by both. In Photoshop, nothing but scroll bars interrupts it in any of the dialogs that were recorded. Most of those are controls, which do not count here. The one at the right edge of *Export As* is painted, so that edge is allowed to have another color.

A dialog of Illustrator or InDesign without a text field has no such control. There, the edges are all there is, and they have to have one of the four grays of the interface.

If that background is white, the dialog is not searched either: no interface of these applications is as light, but a page is. Scroll bars do not count as controls here, because they stand between two things. Of the others, only those count of which there is something in the dialog: Photoshop does not hide the controls it has no use for at the moment, but parks them 10,000 pixels below the dialog, where Windows still calls them visible, and an empty label is 0 pixels wide. After those two seconds, the dialog is copied as a whole and searched in any case, because there can be dialogs whose controls hardly show.

**What remains:** an application that says too early that it has painted can make the program copy what the screen shows there, those few places of it at least. That is in memory only, is overwritten after the search, and is never kept and never sent. A cover that came of it goes, or shrinks to the preview that is found then, as soon as there is a sign that the dialog had not drawn itself before: the background has changed between two looks, or an edge has got it that did not have it. (Another window with the very background of the dialog and nothing at its edges would give no such sign. That cover goes only when its place is empty.)

**Once covered, it stays covered**, for as long as something fills its place, dark or not. A place that is empty is waited for, for 1.5 s, because a preview is erased before it is drawn anew. The overlay can still grow then, but not shrink, except in the first second after the dialog has appeared or has been resized: until the application has painted it anew, the window shows the old picture, which may be the larger one. (And when the dialog turns out to have drawn itself only now, as above.) A dialog that is resized by hand stretches the overlay along with it until the next look. Controls that appear in its place uncover it at once. (Not in the first quarter of a second after a dialog has been resized by hand: the application moves its controls a moment later than its window.) So does a look that finds the *Color Picker*: whatever was covered there before its bar could be seen was no preview, and a color field must not stay dimmed.

**The overlay belongs to the dialog**, not to the application frame. The dialog and the overlay on the page are both owned by the frame, and a click into the dialog raises it above everything else the frame owns. What the dialog owns comes along. Apart from that, the pool, the owner link, and the z-order rules above are the same for both.

**And it goes with the dialog, because the program sees to it.** Windows does not: when the owner is closed, or its process is killed, an overlay that belongs to another process stays on the screen, visible and without an owner. Measured on Windows 10 and Windows 11. So a dialog that closes or hides is the first thing the window hook looks for, and a timer that runs only while a dialog is open checks about 30 times a second that each one is still there. A dialog whose program hangs counts as closed until the program answers again: Windows shows a picture of the window in its place, and that can be moved away from under the overlay.

**The thread that owns the overlays is never kept waiting.** Windows makes the application wait for it when it raises, activates, shows, or hides a window that owns one of them. (Moving, resizing, and disabling such a window do not wait.) Reading and searching therefore happen on a worker, one dialog at a time, and a result that comes back to a dialog that has closed or changed is thrown away.

One wait remains. When an application that has hung comes back, Windows puts its windows in order again and has this thread do the part for the overlays that belong to them. For that, the thread has to wait for the application in turn, and a page can be bright meanwhile. That was 0.2 s at most with the program as it comes, and up to two seconds with *Previews in dialogs* ticked: see [the measurements](../measurements/previews.md#6-beside-the-programs-themselves).

---

## The Navigator

The *Navigator* of Photoshop and Illustrator shows the whole page for as long as somebody works. With *Navigator panel* ticked, which it is not as it comes, that is dimmed as well. It is a panel, so there are windows to go by, and nothing in it is read. In Photoshop:

```
OWL.Palette          one for each panel; of a tab group, only the one in front can be seen
  PSViewC            the page, a line under it, a slider, and two buttons are painted here
    Edit             the zoom field, in the lower left corner
```

**It is told by that field.** The *Navigator* is the only panel whose view has a single control, a text field of one line in its lower left corner. Recorded in Photoshop 2026 and 2027; of the 23 panels of 2027 that were opened one after another, no other one is built like that. The page ends at the line over the field, 7 pixels above it at 100 %, and that is measured by the height of the field instead of the scaling of the display, because Photoshop can scale its interface by itself. While a panel is resized, its field is somewhere else for a moment, so the panel is taken for the *Navigator* for another half a second. After that, it is left alone, but not forgotten: a group that somebody has collapsed to its tabs is covered again at once when it is expanded.

**Illustrator builds it in another way.** The view is a `DroverLord`, the field begins 31 pixels from the left edge, because one of the buttons is beside it, and it is in two more windows of that class. The page ends 9 pixels above it. The same in Illustrator 2026 and 2027, and with its interface at 150 %. Of 40 panels in each, only *CSS Properties* has a single text field in that corner as well, but one of many lines.

**It goes and comes with its tab.** The application hides the panel of a tab that is no longer in front and shows the other one. The window hook follows the view and every window it is in, so the overlay goes in the same moment and is back in the same moment. The windows of the application are searched for a new *Navigator* when a panel appears, and every two seconds in case an event was lost.

**Docked, it is one more rectangle in the application's window**, with the same owner and the same z-order rules as the document views. It is left out where that place is dimmed already: when the region is the whole window or its client area, and when a document reaches that far and lies under the panels. As the flyout of an icon (`OWL.FrameDrawer`), floating, or in full screen mode with the menu bar (both `OWL.Dock`), it is in a window of its own that lies above all of that, and its overlay belongs to that window, as with a dialog. Without a document, the panel is empty and dark, and is left alone, but not within the first half a second: while the view of a document is rebuilt, or another document is chosen, there is none for a moment.

---

## Page thumbnails

Acrobat shows small pages in the panel *Page Thumbnails* and in *Organize Pages*. With *Page thumbnails* ticked, which it is not as it comes, both are dimmed whole. They are told in the way the document view is, by an `AVL_AVView` whose window text is `AV2MetadataThumbnailView` or `AVThumbnailViewForApp`, and nothing in them is read. Each is one more rectangle in the application's window, and is left out when the region is the client area or the whole window. *Organize Pages* takes the place of the document. A document view that is gone is otherwise waited for, but not once small pages are in its place.

The panels with small pages in InDesign and Illustrator stay bright. They are one `DroverLord` like every other panel, without a name, and telling them apart would take looking at them for as long as somebody works.

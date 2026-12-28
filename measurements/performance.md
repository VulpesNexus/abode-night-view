# Idle and active overhead

Machine: Windows 11 Pro 26200.8457, 28 logical processors, 3 monitors. Build: AbodeNightView.exe 1.2.0, x64, .NET Framework 4.x.

Adobe applications open throughout: InDesign 21.5.1, Illustrator 30.7.0, InCopy 21.5.1, Photoshop 27.9, Acrobat 26.1. The 1.2.0 rows were taken with a document open in all five, so five viewports were tracked; the 1.1.0 rows below them had four, because InCopy had nothing open.

The 1.2.0 rows were also taken on a machine simultaneously running a game and a dozen other applications. Read them as an upper bound.

CPU is measured as the delta in `Process.TotalProcessorTime` over a fixed wall-clock window and expressed as a percentage of ONE core. The counter has a ~15.6 ms tick, so a 15 s window resolves to about 0.1 %; the 60 s row is the one to quote.

| state                              | window | CPU (one core) | working set | private | handles | threads |
|------------------------------------|--------|----------------|-------------|---------|---------|---------|
| **1.2.0** 5 targets, 5 overlays, idle | 60 s | **0.91 %**     | 49.9 MB     | —       | 288     | 6       |
| **1.2.0** globally OFF, 5 applications open | 60 s | **0.00 %** | 36.8 MB   | —       | 282     | 6       |
| 4 targets, 4 overlays, idle        | 60 s   | **0.55 %**     | 49.1 MB     | 33.1 MB | 287     | 9       |
| 4 targets, 4 overlays, idle        | 15 s   | 0.63 %         | 49.2 MB     | 33.1 MB | 287     | 9       |
| 1 target, 1 overlay, idle          | 15 s   | 1.04 %         | 47.9 MB     | 32.5 MB | 285     | 7       |
| no product selected (`--products=none`) | 15 s | 0.00 %      | 36.9 MB     | 25.5 MB | 280     | 7       |
| globally OFF, 4 applications open  | 15 s   | 0.00 %         | 36.7 MB     | 26.1 MB | 280     | 7       |

The 1-target row reading *higher* than the 4-target row is measurement noise at this resolution, not a real inversion; both are under 1 % of one core. What the table does establish is the shape: tracking is event-driven, so the cost is roughly flat in the number of targets, and it goes to zero — not to "small" — when there is nothing to dim.

## Where the work happens

* one 250 ms safety-net timer, always
* one global WinEvent hook (foreground / move-size / minimize)
* **one WinEvent hook per tracked process**, added and removed as applications start and quit: 5 processes tracked in the 1.2.0 rows, so 6 hooks in total
* one `EnumWindows` pass per 250 ms tick to notice applications appearing and disappearing (~200 top-level windows, class name each)
* a full descendant walk per tracked frame every ~2 s, or immediately when a structural event says the viewport may have changed. InDesign has 545 descendants, Photoshop 657, Illustrator 397, Acrobat 31.

Between those walks the cached viewport handles are revalidated with three cheap calls each (`IsWindow`, `IsWindowVisible`, `GetWindowRect`).

## While a window or a dock is made wider or narrower

Until 1.5.1, the program listened to the view of a document but not to the canvas in it, which gets its new place last. So a bright edge ran along until the next tick. Now it listens to every window in the view that is large enough to be the canvas. This is what that changes, and what it costs.

Machine: the same, on December 28, 2026, with the screen locked and up to two Adobe applications and other work at a time. Beside Illustrator 2026 (30.8.3), InDesign 2027 (22.0.1), and Photoshop 2027 (28.0.1), one to three sessions with each build. "Before" is one that listened to the canvas only where a document floats, "after" the one that does so everywhere. A script did the work. A second program looked every 5 to 20 ms, as a rule, whether the page was covered exactly, heard the same window events, and took the processor cycles of Abode Night View twice a second.

| a page was not covered exactly | before | after |
|---|---|---|
| Illustrator: the window resized | 34 to 48 % of the time, 0.56 s at most | 6 %, 0.25 s |
| Illustrator: the edge of a dock dragged | 11 to 15 %, 0.49 s | 1 to 3 %, 0.03 s |
| Illustrator: a dock folded and unfolded | 5 to 13 %, 0.22 s | 1 to 2 %, 0.04 s |
| InDesign: the window resized | 14 to 40 %, 0.25 s | 3 to 4 %, 0.03 s |
| InDesign: the edge of a dock dragged | 49 to 77 %, 0.71 s | 11 to 13 %, 0.03 s |
| InDesign: all panels hidden, and shown again | 2 to 14 %, 0.22 s | 0 to 3 %, 0.04 s |
| Photoshop: the window resized, and all panels hidden and shown | 0 to 3 %, 0.12 s | 0 to 3 %, 0.09 s |

Photoshop never had that edge: there, the whole view is dimmed and not the canvas in it. What is left in Illustrator comes from the script. It resized the window from outside, so that Illustrator counted as hung now and then, and its overlay was taken away for a moment. That was so with both builds.

| events a second about a place, and share of ONE core | all of them | that count now | before | after |
|---|---|---|---|---|
| at rest | 0 to 40 | 0 to 0.4 | 0.2 to 1.6 % | 0.3 to 1.4 % |
| scrolled, typed, and drawn, Illustrator and InDesign, and zoomed, InDesign | 0 | 0 | 0.3 to 1.7 % | 0.3 to 2.2 % |
| the same and zoomed, Photoshop | 0 to 14 | 0 | 0.2 to 6.3 % | 0.3 to 6.4 % |
| zoomed, Illustrator | 33 to 74 | 8 to 12 | 0.7 to 0.9 % | 0.7 to 0.9 % |
| a floating panel moved, Illustrator | 21 to 24 | 0 | 0.7 to 5.2 % | 0.5 to 5.8 % |
| the window resized | 38 to 198 | 4 to 15 | 1.4 to 3.5 % | 1.4 to 3.7 % |
| the edge of a dock dragged, Illustrator | 44 to 51 | 9 | 1.3 to 1.7 % | 1.3 to 1.8 % |
| the same, InDesign | 27 to 64 | at least 4 to 8 | 2.8 to 4.1 % | 6.7 to 7.1 % |
| a document that floats, moved and resized | 8 to 222 | 2 to 45 | 2.3 to 7.7 % | 1.6 to 9.2 % |

So the new events come when a page changes its size, a few for each time that the application lays out its window anew. No application sends them on and on, so there is nothing to bundle. They cost the most in InDesign, which lays out its window 10 to 12 times a second while a dock is dragged: some 2 to 3 ms of processor time more each time.

On a stand-in that was laid out 30 times a second for five seconds, the share was 5.6 to 6.1 % before and 6.0 to 6.1 % after, and the page was covered exactly in 80 to 90 % of all looks before and in all of them after.

**What a script could not do.** It does not hold a mouse button. The edges of the docks were dragged, and InDesign was typed into, with messages that were posted to the application. Typing in Illustrator and Photoshop, and drawing, went through their scripting.

## GPU

Not separately measurable here: the overlays are ordinary layered windows, so their cost is a blend DWM was already doing for the desktop. There is no capture, no swap chain, and no per-frame work of our own — which is precisely the difference between this and the Magnification-API path measured in `magnification-api.md`, which redraws a copy 36–38 times a second whether anything changed or not.

## Overlay count

One overlay per *visible document viewport*, not per product and not per application:

* Illustrator with one document open → 1
* an application showing two documents side by side (*Window > Arrange*) → 2
* four applications, one document each → 4
* nothing open → 0

What is not needed any more stays in a pool, hidden, until the exit; see [*docs/internals.md*](../docs/internals.md#z-order). So that has as many windows as were ever needed at once. Each costs 4 USER and 6 GDI objects, and no memory that could be measured with ten documents, neither of the program nor of the compositor of Windows.

Measured mechanically in `Audit.exe` (Multiple targets), where opening and closing documents and applications moves the count up and down and back to zero.

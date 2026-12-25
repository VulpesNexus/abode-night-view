# The previews in dialogs

How fast a preview in a dialog is covered and uncovered, what that costs, and what Windows does with windows that are new, hung, or left without an owner. The rules that follow from it are in [Internals](../docs/internals.md#previews-in-dialogs).

**No Adobe application was involved.** The dialogs are stand-ins with the window classes, the styles, the sizes, and the controls that were recorded in Photoshop 2027, and a preview that is painted straight into them. Tool: `Audit.exe --previews-only`.

Machine: a virtual machine with Windows 10 22H2 (19045), one processor core, 1920x1080, and a desktop that is drawn by the processor instead of a graphics card. Build: AbodeNightView.exe 1.6.0, x64.

---

## 1. What Windows does

### A new window is blank, until somebody touches its picture

A stand-in was shown over a document and not painted for half a second. This is what was on the screen in its place in the meantime:

| | on the screen |
|---|---|
| nobody looks at it | white, 6 of 6 times |
| its picture is read after 30 ms, with `GetDC` and `BitBlt` | what lies under it, 3 of 3 times, once with a frame of its own opening animation mixed in |
| the same, but Windows opens it without an animation | white, 3 of 3 times |

So a look that comes too early is a look at the document, and it changes what is on the screen until the application paints. The program has to wait for that. `GetUpdateRect` says whether there is something left to paint, without a message to the application. Asked every 2 ms, from another process, about a stand-in whose program took no message for 900 ms, it answered at once each time: *to be painted* until 916 ms, and *painted* from 919 ms on (Windows 11).

### An overlay outlives its owner

Windows is documented to destroy a window's owned windows together with it. For an owned window that belongs to another process, that is not what happens:

| | the owner is gone after | the overlay then, on Windows 10 (19045) and Windows 11 (26200) |
|---|---|---|
| the owner is closed | 2 to 27 ms | still there, visible, and without an owner |
| its process is killed | 4 to 40 ms | the same |

A dark rectangle would stay on the bare desktop, for as long as Abode Night View runs. So it is the program that has to take it away, and there are three ways for it to notice: the window event, a check about 30 times a second while a dialog is open, and the search for windows every quarter of a second.

### A hung dialog is replaced, not hidden

`IsHungAppWindow` says that a program hangs 5.0 s after it took its last message, and about 25 ms later, Windows has put a window of the class `Ghost` in the place of the dialog, and one in the place of the frame. To every query, the dialog itself is still visible and where it was. A ghost is there to be moved out of the way, as Microsoft documents it, and what lies on the dialog would stay behind. When the program answers again, the ghosts are gone within 25 ms.

---

## 2. How fast

From the first look after the call that changed the dialog, with looks about 2.5 ms apart: 0 ms means that the overlay was right at the first one. Where something was done more than once, the first number is the median.

| the overlay is | 100 % | 125 % | 150 % |
|---|---|---|---|
| covered after a dialog has appeared, the first time: *Image Size* and a blur | 179 and 307 ms | 217 and 129 ms | 257 and 110 ms |
| after a dialog that was late to draw itself has done so | 56 ms | 48 ms | 75 ms |
| after a dialog of a shape seen before has appeared, 8 times | 0 ms, at most 0 | 0 ms, at most 0 | 0 ms, at most 0 |
| in place again after a move, 20 times | 3 ms, at most 8 | 2 ms, at most 5 | 2 ms, at most 5 |
| in place again after a change of size, 12 times | 2 ms, at most 7 | 2 ms, at most 7 | 0 ms, at most 6 |
| gone after the dialog has closed, 6 times | 0 ms, at most 3 | 0 ms, at most 0 | 0 ms, at most 0 |
| the same in quick succession, 30 dialogs open for 0 to 145 ms | 0 ms, at most 0 | 0 ms, at most 9 | 0 ms, at most 0 |
| gone after the dialog has been hidden, 3 times | 0 ms, at most 0 | 0 ms, at most 0 | 0 ms, at most 5 |
| gone after three controls have appeared in its place | 16 ms | 4 ms | 13 ms |
| gone after the program of the dialog has been killed | 32 ms | 1 ms | 33 ms |
| gone after the program of the dialog has hung | 5036 ms | 5045 ms | 5033 ms |

**The first cover** takes two looks that agree, 30 ms apart at best. The rest is the processor of the guest, which is drawing the opening of the window at the same time.

**Clicks.** The pointer clicked by turns into the application and into the covered preview, ten times each. All ten arrived in the dialog, and the overlay was above it at the moment they did, and in every look after that. With an overlay that belongs to the application frame, as the one on the document does, the dialog was above it at that moment in 10 of 10. That is why the overlay belongs to the dialog.

**To the pixel.** The screen was photographed and compared with what the stand-in had painted: multiplied by k = 0.451 in the preview, and as it is around it. The largest difference in any channel of any pixel was 0 levels, at all three scalings.

**Displays.** Measured with a program of its own, which is not in the repository. With two dialogs open, a change from 1920x1080 to 1680x1050 and back never left an overlay beside its preview. A change of the scaling, from 100 to 175 % and then to 125 %, did for up to 0.4 s, because the title bar changes its height and the preview with it. The overlay stayed inside its dialog.

---

## 3. What it costs

Processor time of the program in two runs. The counter has steps of 15.6 ms, so the short rows are rough.

| | processor time | of one core |
|---|---|---|
| a document view alone, 40 s | 0 and 0 ms | 0.0 % |
| *Image Size*, 640x374, covered: its first 6 s | 47 and 141 ms | 0.8 and 2.3 % |
| the 40 s after that | 63 and 78 ms | 0.2 % |
| *Curves*, 470x420, with nothing to cover: its first 6 s | 31 and 0 ms | 0.5 and 0.0 % |
| the 40 s after that | 94 and 109 ms | 0.2 and 0.3 % |

One look at a dialog took 1 to 9 ms, from 321x311 pixels at 100 % to 1164x740 at 150 %, and the first one of a run 14 to 52 ms, because the code for it is compiled then. With no dialog open, there is no look, no timer, and no thread.

---

## 4. How often the search is right

On made-up pictures, because there was nothing else to try it on:

| | tried | wrong |
|---|---|---|
| previews that have to be found to the pixel, in *Image Size* and in a blur dialog, in Photoshop's four interface colors, at 100, 150, and 200 % (`Audit.exe --selftest`) | 198 | 0 |
| the same two with a picture that is to be left alone, a dark one for example, and eleven other dialogs in which nothing may be dimmed: lists, graphs, swatches, color fields, groups of controls | 234 | 0 |
| dialogs that have not drawn themselves, over a page in every position, asked for the proof that they have | 8,424 | 34 |

The first two lines say that the rules do what they are meant to, and not that they are right about Photoshop, because they were made with these pictures in view. In the 34, the page happened to end where the controls of the dialog will be. Such a cover would be in the wrong place until 0.3 to 0.4 s after the dialog has drawn itself. That line was measured with a program of its own, which is not in the repository.

---

## 5. What this does not say

- **Whether Photoshop's previews can be read, and whether its dialogs look as expected.** Nothing here has seen the real ones. A preview that is drawn by the graphics card reads as black and stays as it is.
- **How long it takes on a machine with a graphics card,** where a window's picture may have to come back from it first. The times above are those of one emulated processor core without one.
- **Two monitors with different scaling.** The guest had one.

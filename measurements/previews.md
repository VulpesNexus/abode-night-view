# The previews in dialogs, and the Navigator

Both are off as the program comes. How fast a preview in a dialog is covered and uncovered, what that costs, and what Windows does with windows that are new, hung, tied to each other, or left without an owner. The rules that follow from it are in [Internals](../docs/internals.md#previews-in-dialogs).

**Unless a paragraph says so, no Adobe application was involved.** The dialogs are stand-ins with the window classes, the styles, the sizes, and the controls that were recorded in Photoshop 2027, or, where it says so, in Illustrator 2026 and InDesign 2027, and a preview that is painted straight into them. Some are made up after what those dialogs look like, *Curves* for example. Tool: `Audit.exe --previews-only`.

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

What the reader gets is a copy of what the screen shows in that place, and that is not only what lies under the dialog. A stand-in that lay over a white page, with a red window of another program over a part of it, was left unpainted for 2.6 to 4.5 s and read 31 times in the meantime. Each time, 87 % of its picture was the page and 13 % the red window. Once it had been painted, neither was in there. The new part of a window that has been painted and is then made larger behaves in the same way. Read 0, 30, 150, and 600 ms after the change, before its program had painted it, the new part was red all over where a red window lay over it, and black where none did. (Measured with programs of their own, which are not in the repository.)

So a look that comes too early is a look at the screen, and it changes what is on the screen until the application paints. The program has to wait for that, however long it takes, after a dialog has appeared and after each change of its size. `GetUpdateRect` says whether there is something left to paint, without a message to the application. Asked every 2 ms, from another process, about a stand-in whose program took no message for 900 ms, it answered at once each time: *to be painted* until 916 ms, and *painted* from 919 ms on (Windows 11).

**That answer is about the beginning of the painting, not its end.** A stand-in confirmed its paint message at once and drew 1.5 s later, with a page of another program under it and a window over it. It was called painted all that time, and 64 % of its picture was the page and 20 % the window (Windows 10). Nobody has seen Photoshop do that. What the program does about it is in [Internals](../docs/internals.md#previews-in-dialogs).

**Whatever is never painted keeps that copy.** A stand-in had three child windows for which nobody painted anything, one of them drawn by Direct3D (a flip-model swap chain). It lay over a white page, and a red window lay over the lower half of the three. Its picture was read once before it had been painted, by its own process or by another one, and again 0.6 s after that, when `GetUpdateRect` said that nothing was left to paint:

| | what is read at the three places, on Windows 10 (19045) |
|---|---|
| nobody read it before it was painted | black |
| somebody did, 60 ms after the dialog had appeared, or had been made larger | the page, and below it, the red window, 8 of 8 times |

In *Liquify* in Photoshop 2027, on Windows 11, the lock screen was read at the place of the window that the graphics card draws; who had touched it first is not known. With the places left out, by a clip region or by separate copies around them, not one pixel there was written, in all of 48 copies. The program makes separate copies. (Measured with programs of their own, which are not in the repository. The audit has the same case, with a page over the place, which the program would take for a preview.)

### Reading a window can cost it what it draws next

A stand-in with the layout of *Image Size* was made 260 pixels wider, and took some time within its paint message before it drew. One second later, the window of another program that lay over the new part in half of the cases was moved away, and the screen was compared with what the stand-in had drawn. This is how often the new part, or what had lain under that window, was not its own, of 8 times each:

| it draws after | 0 ms | 20 ms | 40 ms | 60 ms | 80 ms | 120 ms | 160 ms | 200 ms |
|---|---|---|---|---|---|---|---|---|
| with a program that never reads a window | 0 | 0 | 0 | 0 | 0 | 0 | | |
| with an earlier build, which waited for 30 ms | 0 | 2 | 4 | 6 | 2 | 0 | | |
| with 150 ms | 0 | 0 | 0 | 0 | 0 | 0 | 1 | 5 |
| with 300 ms, as it is now | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |

It stays like that until the dialog draws itself again. A dialog that had just appeared was right every time, with each of them. (Windows 10. Measured with programs of their own, which are not in the repository.)

### An overlay outlives its owner

Windows is documented to destroy a window's owned windows together with it. For an owned window that belongs to another process, that is not what happens:

| | the owner is gone after | the overlay then, on Windows 10 (19045) and Windows 11 (26200) |
|---|---|---|
| the owner is closed | 2 to 27 ms | still there, visible, and without an owner |
| its process is killed | 4 to 40 ms | the same |

A dark rectangle would stay on the bare desktop, for as long as Abode Night View runs. So it is the program that has to take it away, and there are three ways for it to notice: the window event, a check about 30 times a second while a dialog is open, and the search for windows every quarter of a second.

### A hung dialog is replaced, not hidden

`IsHungAppWindow` says that a program hangs 5.0 s after it took its last message, and about 25 ms later, Windows has put a window of the class `Ghost` in the place of the dialog, and one in the place of the frame. To every query, the dialog itself is still visible and where it was. A ghost is there to be moved out of the way, as Microsoft documents it, and what lies on the dialog would stay behind. When the program answers again, the ghosts are gone within 25 ms.

The window of the application gets such a ghost as well, with the very same rectangle, also when it is maximized. In the virtual machine, the ghost of a stand-in with a document and a docked *Navigator* was dragged by its title bar and then minimized, with the mouse of the machine:

| | an earlier build | this one |
|---|---|---|
| dragged | both overlays stay where the window was, on the bare desktop, until the program answers, 25 s later | both are gone 0.1 s after it has begun to move |
| minimized | the same, also when the window was maximized | nothing is left on the desktop |
| nobody touches it for 9 s | the document stays covered | the document stays covered |

### An owner in another process ties the input of both together

Giving an overlay an owner in another process (`GWLP_HWNDPARENT`) also attaches the input queue of its thread to that of the owner, as `AttachThreadInput` does. With an overlay on each of two applications, all three share one queue. The first application took no message for 3 s, and this is what the second one had of it:

| | without Abode Night View | tied | tied, and the queues taken apart again |
|---|---|---|---|
| a click into it arrives after | 36 to 45 ms | 2,715 and 2,724 ms | 24 and 26 ms |
| it activates its own window within | 1 to 5 ms | 2,724 and 2,716 ms | 3 and 1 ms |
| it opens a dialog within | 2 to 5 ms | 2,712 and 2,705 ms | 45 and 8 ms |

The overlays suffer as well, once a window of Abode Night View is open that takes part in the input. With the tray menu open, the second application closed a dialog, and its overlay stayed on the bare page for 3.4 s, until the first one answered. With the queues taken apart, not one of 2,575 looks, 2.3 ms apart, saw it without its dialog. The owner link itself does not depend on them: the overlay is still raised with its owner.

One wait stays, with the queues taken apart or not. An application that raises, activates, shows, or hides its window waits for the thread of the overlay on it: 1.36 s, when that thread took no message for 1.5 s. Moving, resizing, and disabling the window took 0.5 to 8 ms in the same test. (Both tests were made with programs of their own, which are not in the repository, the first one in the guest, the second one on Windows 11.)

---

## 2. How fast

From the first look after the call that changed the dialog, with looks about 2.5 ms apart: 0 ms means that the overlay was right at the first one. Where something was done more than once, the first number is the median. In the last four rows, a program takes no message for a few seconds.

| the overlay is | 100 % | 125 % | 150 % |
|---|---|---|---|
| covered after a dialog has appeared, the first time: *Image Size* and a blur | 244 and 146 ms | 275 and 319 ms | 268 and 167 ms |
| after *Liquify* has appeared, by the place of its picture and without a look, 6 times | 0 ms, at most 10 | 0 ms, at most 0 | 0 ms, at most 4 |
| after a dialog of Illustrator or InDesign with a known size has appeared, the first time as well, 17 of them in two interface colors | 0 to 9 ms, at most 45 | 0 ms, at most 36 | 0 to 20 ms, at most 35 |
| after one with another size has appeared, as in another language, 4 times | 112 to 146 ms | 105 to 206 ms | 120 to 186 ms |
| gone again from a dialog that only happens to have such a size, 2 times | 111 and 112 ms | 86 and 102 ms | 102 and 115 ms |
| after a dialog that was late to draw itself has done so | 43 ms | 73 ms | 70 ms |
| after a dialog of a shape seen before has appeared, 8 times | 0 ms, at most 0 | 0 ms, at most 0 | 0 ms, at most 0 |
| in place again after a move, 20 times | 2 ms, at most 6 | 3 ms, at most 6 | 3 ms, at most 11 |
| in place again after a change of size, 12 times | 2 ms, at most 4 | 2 ms, at most 3 | 2 ms, at most 6 |
| *(the one on the page)* under the dialog again, after that had got under it | 69 ms | 224 ms | 191 ms |
| gone after the dialog has closed, 6 times | 0 ms, at most 2 | 0 ms, at most 4 | 0 ms, at most 2 |
| the same in quick succession, 30 dialogs open for 0 to 145 ms | 0 ms, at most 0 | 0 ms, at most 0 | 0 ms, at most 0 |
| gone after the dialog has been hidden, 3 times | 0 ms, at most 0 | 0 ms, at most 0 | 0 ms, at most 0 |
| gone after three controls have appeared in its place | 28 ms | 2 ms | 20 ms |
| gone after the program of the dialog has been killed | 1 ms | 41 ms | 37 ms |
| gone after the program of the dialog has hung | 5039 ms | 5027 ms | 5050 ms |
| the same with the tray menu open | 5022 ms | 5043 ms | 5033 ms |
| gone after the dialog has closed, with another application busy and the tray menu open | 0 ms | 0 ms | 0 ms |
| *(no overlay)* a click has arrived in one application, with another one busy | 9 ms | 9 ms | 10 ms |

**The first cover** takes two looks that agree, some 30 ms apart at best, and before the first one, the program asks twice whether there is anything left to paint, 15 ms apart. The rest is the processor of the guest, which is drawing the opening of the window at the same time. With 60 dialogs, each of a size of its own, and a quarter of them late to paint, the median was 117 ms and 106 ms in two runs. An earlier build that asked once came to 97 and 86 ms.

**In Photoshop itself** (28.0.1, Windows 11, 100 % scaling, the second-darkest interface color, a made-up page), a script opened 27 dialogs while the program was running, and the screen was read 30 to 60 times a second. That was the earlier build. The first number is the median.

| from the moment the dialog is there | |
|---|---|
| the preview has become bright, which is Photoshop's own time | 79 ms, 31 to 578 |
| it is covered after that, in 18 dialogs opened for the first time | 64 ms, 33 to 142 |
| it is covered in a dialog of a shape seen before, 3 of them | 13 ms, 0 to 50, each time before it was bright |
| the overlay is gone after the dialog | 0 to 15 ms |

With the build of December 27, 2026, in Photoshop 2026 (27.11.2) and 2027, and the machine busy with other work, a cover came 67 to 535 ms after the preview had become bright, 105 times, with a median of 210 ms, and 179 to 1,187 ms after that in the large dialogs, 25 times, with a median of 458 ms. Photoshop takes longer to say that a dialog is painted then, and the program does not look before that. It took up to 3 s to draw a preview itself; the 40 that took one to two were covered 67 to 534 ms after that.

*Color Range*, a third of whose controls are parked far below the dialog, was bright from 280 ms and covered from 344 ms on. Before such controls were left out, it took 3.4 s.

**Clicks.** The pointer clicked by turns into the application and into the covered preview, ten times each. All ten arrived in the dialog, and the overlay was above it at the moment they did, and in every look after that. With an overlay that belongs to the application frame, as the one on the document does, the dialog was above it at that moment in 10 of 10. That is why the overlay belongs to the dialog.

**To the pixel.** The screen was photographed and compared with what the stand-in had painted: multiplied by k = 0.451 in the preview, and as it is around it. The largest difference in any channel of any pixel was 0 levels, at all three scalings.

**The Navigator** is covered by its place, so there is nothing to wait for but the window event. On stand-ins with the windows of the panel:

| the overlay on the page in it is | Windows 10, in the virtual machine | Windows 11 |
|---|---|---|
| gone after another tab of its group has been clicked, 8 times | 0 ms, at most 0 | 10 ms, at most 17 |
| back after its own tab has been clicked, 8 times | 0 ms, at most 0 | 10 ms, at most 14 |
| in place again after a change of its size, 12 times | 0 ms, at most 0 | 5 ms, at most 13 |
| in place again after a move of the application, 10 times | 0 ms, at most 0 | 23 ms, at most 28 |
| there after a flyout has appeared, 6 times | 25 ms, at most 34 | 3 ms, at most 12 |
| gone after the flyout has been hidden, 5 times | 17 ms, at most 31 | 3 ms, at most 13 |

**Displays.** Measured with a program of its own, which is not in the repository. With two dialogs open, a change from 1920x1080 to 1680x1050 and back never left an overlay beside its preview. A change of the scaling, from 100 to 175 % and then to 125 %, did for up to 0.4 s, because the title bar changes its height and the preview with it. The overlay stayed inside its dialog.

---

## 3. What it costs

Processor time of the program, by the cycle counter of the processor. (The time that Windows counts for a process moves in steps of 15.6 ms and misses a part of what a timer starts: it came to between 0 and 73 % of the figures below.)

| | processor time | of one core |
|---|---|---|
| a document view alone, 30 s | 29 ms | 0.1 % |
| *Image Size*, covered: its first 6 s | 236 ms | 3.9 % |
| the 30 s after that | 255 ms | 0.8 % |
| *Layer Style*, with nothing to cover: its first 6 s | 225 ms | 3.7 % |
| the 30 s after that | 286 ms | 0.9 % |

The slowest look at each dialog took 7 to 48 ms at 100 % and 14 to 47 ms at 150 %. The very first one took 74 and 116 ms, because Windows has yet to compile what it needs. (The virtual machine shared its processor with other work. When it did not, the slowest look at each dialog took 2 to 26 ms at 100 %.) With no dialog open, there is no look, no timer, and no thread; what the first row shows is the search for windows four times a second.

---

## 4. How often the search is right

The first four rows are from Photoshop itself, 2026 (27.11.2) and 2027 (28.0.1), the next one is from pictures of its dialogs, those of Illustrator, InDesign, and InCopy are recorded ones, and the others are made up:

| | tried | wrong |
|---|---|---|
| dialogs that a script opened with the program running beside it, of 86 kinds in each year, some of them in other interface colors as well | 300 | 5 previews not found: that of *Color Range* in the lightest color, 3 times, and a page in two flat colors in *Save for Web*, twice. Two pictures dimmed that are no previews, the chosen sky in *Sky Replacement* and the source in *Match Color*, which glare like one |
| in some of these, looks at the older *Color Picker* with H, S, B, L, a, and b selected (111), at the table in *Save for Web* with nine numbers of colors from 2 to 256 (18), and at *Curves* of 2026 with the histograms of four photos and both grids, the curve being straight (28) | 157 | 0 |
| the *Navigator*, after each change: docked, behind another tab, with and without a document, and in full screen mode (88), and floating (24) | 112 | 0 |
| dialogs with the program as it comes, in which nothing may be dimmed | 8 | 0 |
| dialogs of recorded layouts that have not drawn themselves, over a page, line art, text, and a photo in every position, all of it on white paper, asked for the proof that they have | 6,221 | 0 |
| 58 recorded layouts over windows with lines of text on white, cream, gray, and dark paper, and over lists and a plain color, asked for the same | 17,400 | 35; by the controls alone, as in an earlier build, 6,540 |
| the same over gray and dark pages with photos between the lines | 3,480 | 1; by the controls alone, 867, and a photo was taken for a preview in 583 of them |
| 67 recorded layouts over made-up windows of other programs, with lines of text, lists, and pictures on 17 background colors, asked for the same | 20,100 | 201; by the controls alone, as in an earlier build, 8,516 |
| 434 pictures of dialogs that were recorded in Illustrator, InDesign, and InCopy, at up to four scalings from 100 to 250 %, with the place of the preview withheld, searched for a preview of a known size | 1,473 | 0 |
| another collection, imitated with other tools and larger: dialogs in which nothing may be dimmed | 2,928 | 0 |
| the recorded *Color Picker* with the field and the bar of each of its nine modes, 27 colors, with *Only Web Colors* ticked and not, in the four interface colors, with the interface at the scaling of the monitor and at another one | 7,776 | 8 |
| the newer *Color Picker* as the self-test makes it up, at twelve sizes from 130x249 to 1600x460, with the plane of five modes, dark to light, in the four interface colors | 7,040 | 0 |
| the color table of *Save for Web* with 33 to 256 colors at random, in the four interface colors, with the interface and the monitor each at 100 to 200 % | 9,152 | 0; in an earlier build, 1,660, all of them with the interface smaller than the scaling of the monitor |
| the graphs in *Curves*, *Levels*, and *Threshold* of Photoshop 2026 with made-up histograms, of photos and with gaps for example, in the four interface colors, with the interface and the monitor each at 100 to 200 % | 11,712 | 0 |
| the graph in *Curves* with the histograms of 38 ordinary pictures, with both grids and three curves | 1,368 | 0; in an earlier build, 478 |
| the panels of Photoshop 2026 and 2027 that were recorded, asked which one is the *Navigator*: 3 of them are | 108 | 0 |
| previews in thirteen dialogs of that collection that are bright enough to be dimmed, in dark themes | 5,138 | 301 not found, 9 at the wrong size |
| the same in light themes | 5,217 | 2,206 not found, 10 at the wrong size |

**The self-test tries the same rules at every run** (`Audit.exe --selftest`), says how often, and fails if a single one is wrong: previews that have to be found to the pixel in *Image Size*, a blur dialog, *Color Range*, two of the older filters, the *Filter Gallery*, *Save for Web*, *Export As*, and others, in Photoshop's four interface colors or the two dark ones, at 100, 150, and 200 %; every dialog of Illustrator and InDesign that is told by its size, with pictures and without, in the four interface colors, at 100 and 150 %, and made wider, as in another language; the sizes of all other dialogs that were recorded there; *New Document* at every size that somebody can give it; and pictures, lists, graphs, swatches, color fields, and tables of colors that are to be left alone.

It says that the rules do what they are meant to, and not that they are right about Photoshop, because they were made with these pictures in view. The other collection was made without them, but some of the rules were corrected with it, so it is not a proof either. In light themes, what is not found is line art and flat color, which look like a list or a graph there. The 8 are the case that is named under [Known limitations](../docs/compatibility.md#known-limitations). The rows of the table were measured with programs of their own, which are not in the repository.

---

## 5. What is left in memory

A dialog showed a picture made of 4,096 colors that hardly occur by chance, and another one a black page with white bars, each of another width. Once each had been open for about two seconds and had closed, all of the program's memory was searched for them:

| | 100 % | 125 % | 150 % | without the overwriting |
|---|---|---|---|---|
| of the 4,096 colors | 8 | 9 | 10 | 4,096 |
| rows of the page, in the map of where the background is | 0 | 0 | 0 | 1,076 |
| rows of the page, in the list of where each bar begins and ends | 0 | 0 | 0 | 5,204 |

A few of the colors turn up by chance. The last column is an earlier build, at 100 %, which overwrote the picture itself, but not what the search had written down about it.

---

## 6. Beside the programs themselves

On December 28, 2026, a script worked in the programs, with the build of that day beside them, and another one looked every 3 to 24 milliseconds where the overlays were and where the windows of the documents. The computer was locked and busy with two of them at a time. First without a tick under *Also dim*, then with all three.

| | dialogs | what was covered in them |
|---|---|---|
| Illustrator 2026 (30.8.3) and 2027 (31.0.1) | 20 each | the known place in all eleven that have one, and nothing else in them; the previews of *Save for Web* and two effects; nothing in the other six |
| Illustrator 2026, interface at 150 % | 10 | the known place in all eight, and nothing in the other two |
| InDesign 2026 (21.6.1) and 2027 (22.0.1) | 10 each | the known place in all six, and nothing in the other four |
| InDesign 2027, interface at 150 % | 8 | the known place in all six, and nothing in the other two |
| InCopy 2027 (22.0.1) | 3 | the known place in all three |
| Acrobat 26.3 (26.3.22210.0) | 6 | the preview in all six, both in *Add Header and Footer* |

Without the ticks, all of these were opened as well, and nothing was covered in any of them. (At 150 %, all three were ticked before the first one was opened.) With them, a known place was covered 0.06 s after the dialog had appeared in the median, and after 0.2 s at most, in Illustrator, InDesign, and InCopy (57 dialogs; *Print Booklet* is left out, because it opens on another page, and so is a *Print* of 733 pixels in Illustrator, covered after 1.6 s by a build that did not know that width yet). In Acrobat, it was 0.06 s and 1 s (81 dialogs), because that was so busy at times that it took up to 37 s to open one.

| how long a page was not covered exactly, at most | Illustrator | InDesign | InCopy | Photoshop | Acrobat |
|---|---|---|---|---|---|
| another document in front, also with one that floats | 0.03 s | 0.03 s | 0 | 0 | not tried |
| the first document of a program | 0.30 s | 0.30 s | 0.15 s | not tried | not tried |
| another document opened, or one closed | 0.08 s | 0.09 s | 0 | 0 | 0 |
| a document taken out of its tabs, and put back | 0.29 s | 0.26 s | 0.21 s | 0.16 s | not tried |
| a panel opened or closed, zoomed, scrolled | 0.23 s | 0 | 0 | 0.03 s | 0.24 s |

Here, 0 means that nothing was seen. Only Illustrator was scrolled. When the last document of a window is closed or taken out, its overlay stays there for up to another 0.7 s, because a view that is gone for a moment is waited for.

While a window that floated was resized, its overlay was one step behind in these sessions, for up to 0.26 s. That has been cured since. Tried again, it was 0.03 s at most in Illustrator 2026 and 0.05 s in InDesign 2027, and on windows built like these, it was 3 ms in the median, where it had been 185. The 0.23 s with a panel in Illustrator had the same cause, and that has been cured as well: see [*performance.md*](performance.md#while-a-window-or-a-dock-is-made-wider-or-narrower).

**After an application has hung, a page can be bright for longer.** It was for 2.0 and 0.7 s in Acrobat, when *Add Header and Footer* and *Add Watermark* came up 27 and 12 s after they had been asked for, and once for 0.6 s in Illustrator, which had been busy with two brush dialogs. Whoever has not answered for five seconds counts as hung. When Acrobat came back, Windows put its windows in order again and had the thread of this program do the part for the overlays, and the thread had to wait for Acrobat in turn. Meanwhile, an overlay can lie under its window, and none of them moves.

With Acrobat slowed down on purpose, the thread had to wait eight more times, for 0.5 to 0.9 s, and what it was waiting for was recorded in three of these. A page was bright in six of them, for 0.4 to 0.9 s, and a dialog was dimmed as a whole in one, because the overlay of the page lay over it. In sessions that were not slowed down, it had to wait three times, for 0.9 to 1.8 s, and each time the dialog was dimmed, for 0.7 to 1.4 s. Such long waits were only seen with *Previews in dialogs* ticked. Probably it is because the program has an overlay for the dialog to make at that very moment, and when it comes to what Windows asks for, the application is busy again. With the program as it comes, Windows asked for the same 42 times in three sessions, and it was done within 0.2 s each time.

**The program does not keep a dialog from opening.** The same four dialogs were opened by turns without it and with it, 16 times each. From their appearance until nothing in them was left to be painted, they took 0.47 and 0.46 s in InDesign 2027, and 0.64 and 0.43 s in Illustrator 2026 (medians), and 0.76 and 0.81 s with the watcher as well. An older copy of the program was running all the time, and the one on trial was made to overlook its overlays. Before that, the two put theirs under each other's by turns, and a dialog in InDesign took 1.7 s instead of 0.3 s. Otherwise, only one copy can run. Acrobat was not tried in this way.

---

## 7. What this does not say

- **How it is to work with.** A script has opened the dialogs and closed them again. By hand, 1.6.0 was used for an evening, on December 28, 2026, with everything under *Also dim* switched on, and nothing wrong was noticed. Which programs and dialogs were opened was not written down.
- **The *Navigator* as the flyout of an icon in Photoshop itself.** Its windows were recorded there, and the rest was tried on windows built like them. Docked and floating, a script has tried it.
- **Photoshop at another scaling than 100 %.** Its dialogs are larger there, and nobody has looked at how it draws them. Nothing in the dialogs that were read was drawn by the graphics card; such a preview would read as black, and stay as it is.
- **Two monitors with different scaling.** The guest had one.

// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 Vixen420
//
// Abode Night View is free software: you may redistribute it and/or modify it
// under the terms of the GNU General Public License as published by the Free
// Software Foundation, either version 3 of the License, or (at your option) any
// later version. It comes with ABSOLUTELY NO WARRANTY. See the file LICENSE, or
// <https://www.gnu.org/licenses/>, for the full text.

// ============================================================================
//  Abode Night View - Audit: the previews in dialogs
// ----------------------------------------------------------------------------
//  The shipping program against dialogs that this process owns: window classes,
//  styles, and controls as recorded in Photoshop, and a preview that is painted
//  into the view (StandInDialog in Harness.cs). What the finder makes of a picture
//  is for the self-test. Here it is about real windows: is the overlay on the
//  preview to the pixel, does it stay there through clicks, moves, and changes of
//  the picture, and above all, is it gone when the dialog is?
//
//  This part looks at the screen, moves the pointer, clicks, and presses keys, so
//  it needs a desktop of its own, such as a virtual machine's. --windows-only
//  leaves it out. --previews-only runs nothing else.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static partial class Audit
{
    [DllImport("user32.dll")] static extern void mouse_event(uint flags, int dx, int dy, uint data, IntPtr extra);
    [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, IntPtr extra);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern bool PostMessageW(IntPtr h, uint msg, IntPtr wp, IntPtr lp);
    [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint ms);

    const string PreviewHarness = "--products=none --adapter=harness:Harness:Audit:" + SyntheticApp.FrameClass +
                                  ":photoshop --region=canvas --zmode=owned --strength=";

    static void Previews()
    {
        Say("  Previews in dialogs");
        Say("  ------------------------------------------------------------------");
        timeBeginPeriod(1);

        StopNv();
        Pump(200);
        // A shortcut to switch it off by hand, as somebody would.
        File.WriteAllText(Path.Combine(_sandbox, "AbodeNightView.ini"), "schema=3\r\nhotkey.toggle=Ctrl+Alt+Shift+F11\r\n");

        using (var app = new SyntheticApp("Harness A", new Rectangle(60, 60, 940, 720), 1))
        {
            Pump(300);
            Bitmap bare = null;
            _nv = Start("--on " + PreviewHarness + _strength);
            _nvPid = (uint)_nv.Id;
            bool ready = Await(delegate(List<IntPtr> o) { return Covers(app.CanvasRect(0)); }, 15000);
            Check(ready, "precondition: the page is covered", OverlayCount());
            if (!ready) return;
            IntPtr page = OverlayOver(app.CanvasRect(0));
            SetForegroundWindow(app.Frame);
            Pump(1500);                              // its notification comes and goes elsewhere

            Native.RECT where = MadeUpDialog.Rect(180, 150, 700, 480);
            bare = Photo(where);
            Covering(app, page);
            Leaving(app, where, bare);
            NotDrawnYet(app);
            OtherDialogs(app);
            LiveReport(app);
        }
        Pump(500);
        Check(Overlays().Count == 0, "with everything closed, no overlay is left", OverlayCount());
        SwitchedOff();
        StopNv();
        try { File.Delete(Path.Combine(_sandbox, "AbodeNightView.ini")); } catch { }
    }

    // ------------------------------------------------------- on the preview

    static void Covering(SyntheticApp app, IntPtr page)
    {
        Native.RECT canvas = app.CanvasRect(0);
        using (var d = new StandInDialog(app.Frame, MadeUpDialog.ImageSize(), 50, null, 180, 150, "Stand-in for Image Size"))
        {
            d.Shows(Picture.Manga(d.Preview.W, d.Preview.H));
            var pageSeen = new Watcher(() => Native.IsWindowVisible(page) && Native.RectOf(page).Same(canvas) &&
                                             IsAbove(page, app.Frame));
            d.Show();
            double ms = Until(() => On(d) != IntPtr.Zero, 5000, pageSeen);
            IntPtr ov = On(d);
            Check(ov != IntPtr.Zero, "a preview in a dialog is covered exactly", ov == IntPtr.Zero
                  ? "want " + d.Preview + ", have " + AllRects() : d.Preview + " after " + Ms(ms));
            if (ov == IntPtr.Zero) return;
            Check(Native.GetWindow(ov, Native.GW_OWNER) == d.Handle && IsAbove(ov, d.Handle),
                  "its overlay belongs to the dialog and is above it", null);
            Pump(700, pageSeen);                     // Windows fades a new dialog in
            Check(pageSeen.Missed == 0, "and is not the one that was on the page", pageSeen.ToString());

            int inside, outside;
            Compare(d, out inside, out outside);
            Check(inside <= 2 && outside <= 1, "on the screen, the preview is dimmed and the rest of the dialog is not",
                  "at most " + inside + " levels from the prediction inside, " + outside + " outside");
            Keep(d, "audit-preview-on.png");

            // --- the switch --------------------------------------------------
            Shortcut();
            ms = Until(() => Overlays().Count == 0, 3000);
            Check(ms >= 0, "the shortcut that switches the dimming off uncovers it", ms < 0 ? AllRects() : Ms(ms));
            Pump(200);
            Compare(d, out inside, out outside, 1);
            Check(inside <= 1 && outside <= 1, "to the pixel", "at most " + Math.Max(inside, outside) + " levels off");
            Keep(d, "audit-preview-off.png");
            Shortcut();
            ms = Until(() => On(d) != IntPtr.Zero && Covers(canvas), 3000);
            Check(ms >= 0, "and pressed again, covers it and the page", ms < 0 ? AllRects() : Ms(ms));
            Pump(300);
            ov = On(d);
            page = OverlayOver(canvas);
            pageSeen = new Watcher(() => Native.IsWindowVisible(page) && Native.RectOf(page).Same(canvas) &&
                                         IsAbove(page, app.Frame));

            // --- clicks ------------------------------------------------------
            // The frame first, so that the click into the dialog has to raise it.
            // An overlay that belongs to the frame is below the dialog then, until
            // the program puts it back. That takes up to a quarter of a second on a
            // busy machine, but only a millisecond on one that has nothing else to
            // do, and no look falls into it. So the one that counts is taken while
            // the click arrives.
            var on = new Watcher(() => On(d) == ov && IsAbove(ov, d.Handle));
            var then = new Watcher(() => On(d) == ov && IsAbove(ov, d.Handle));
            d.Clicked = then.Look;
            int clicks = d.Clicks;
            for (int i = 0; i < 10; i++)
            {
                Click(app.ClientRect.Left + 12, app.ClientRect.Top + 12);
                Pump(60, on, pageSeen);
                Click(d.Preview.Left + 30 + 20 * i, d.Preview.Top + 40 + 25 * i);
                Pump(60, on, pageSeen);
            }
            d.Clicked = null;
            Check(d.Clicks == clicks + 10, "clicks on the covered preview arrive in the dialog", d.Clicks - clicks + " of 10");
            Check(on.Missed == 0 && then.Missed == 0, "and do not uncover it",
                  then + " while they arrive, and in " + on.Missed + " of " + on.Looks + " afterward");

            // --- moving ------------------------------------------------------
            var times = new Times();
            for (int i = 1; i <= 20; i++)
            {
                d.MoveTo(180 + 9 * i, 150 + 6 * i);
                times.Add(Until(() => On(d) == ov, 1000, pageSeen));
            }
            Check(times.AtOnce, "it follows the dialog at once", "20 moves, " + times);

            // --- resizing ----------------------------------------------------
            d.Shows(Picture.Manga(1000, 1000));
            times = new Times();
            Native.RECT c = Native.ClientRectOnScreen(d.Handle);
            for (int i = 1; i <= 12; i++)
            {
                d.SetClient(c.W + 12 * i, c.H + 9 * i);
                times.Add(Until(() => On(d) == ov, 1000, pageSeen));
                Pump(100, pageSeen);
            }
            Check(times.AtOnce, "and stretches with a preview that is resized, at once", "12 steps, " + times);
            on = new Watcher(() => On(d) == ov);
            Pump(1200, on, pageSeen);
            Check(on.Missed == 0, "exactly, and without a correction afterward", on.ToString());

            // --- a dark picture ----------------------------------------------
            d.Shows(Picture.Night(1000, 1000, 0));
            on = new Watcher(() => On(d) == ov);
            Pump(3500, on, pageSeen);
            Check(on.Missed == 0, "a preview that has turned dark stays covered", on.ToString());
            d.Shows(Picture.Blurred(1000, 1000));
            Pump(1500, on, pageSeen);
            Check(on.Missed == 0, "and so does any other picture in its place", on.ToString());
            Check(pageSeen.Missed == 0, "all the while, the overlay on the page is not disturbed", pageSeen.ToString());
            Say("    it costs " + Cost(6000) + " % of one processor core while this dialog is open");
        }
        Pump(400);
        Say("    and " + Cost(6000) + " % with the page alone");
    }

    /// <summary>What the program under test uses, in percent of one core.</summary>
    static string Cost(int ms)
    {
        _nv.Refresh();
        double before = _nv.TotalProcessorTime.TotalMilliseconds;
        var sw = Stopwatch.StartNew();
        System.Threading.Thread.Sleep(ms);
        _nv.Refresh();
        return ((_nv.TotalProcessorTime.TotalMilliseconds - before) * 100 / sw.Elapsed.TotalMilliseconds)
               .ToString("0.0", CultureInfo.InvariantCulture);
    }

    // ------------------------------------------------- and gone with the dialog

    static void Leaving(SyntheticApp app, Native.RECT where, Bitmap bare)
    {
        // The same dialog six times: searched the first time, remembered from then on.
        var layout = MadeUpDialog.Blur();
        Times again = new Times(), closed = new Times(), hidden = new Times();
        int pixels = 0;
        for (int i = 0; i < 6; i++)
        {
            var d = new StandInDialog(app.Frame, layout, 50, Picture.Manga(400, 400), 260, 200);
            d.Show();
            double t = Until(() => On(d) != IntPtr.Zero, 5000);
            if (i > 0) again.Add(t);
            else Check(t >= 0, "a dialog without a size grip is covered as well", t < 0 ? "never" : "after " + Ms(t));
            Pump(i == 0 ? 900 : 350);
            Native.RECT r = d.Preview;

            if (i % 2 == 1)
            {
                d.Hide();
                hidden.Add(Until(() => On(r) == IntPtr.Zero, 2000));
                Pump(300);
                d.Show();
                again.Add(Until(() => On(d) != IntPtr.Zero, 2000));
                Pump(300);
            }
            d.Dispose();
            closed.Add(Until(() => On(r) == IntPtr.Zero, 2000));
            Pump(400);                               // Windows fades a closing dialog out
            pixels = Math.Max(pixels, Difference(bare, Photo(where)));
        }
        Check(again.AtOnce, "opened or shown again, it is covered at once", again.ToString());
        Check(closed.AtOnce, "closed, it takes its overlay along at once", closed.ToString());
        Check(hidden.AtOnce, "and hidden as well", hidden.ToString());
        Check(pixels <= 1, "and the screen looks as before it was opened", "at most " + pixels + " levels off");

        // Each of a size of its own, so that every one has to be searched, and some
        // close while that is being done.
        closed = new Times();
        for (int i = 0; i < 30; i++)
        {
            var d = new StandInDialog(app.Frame, layout, 50, Picture.Manga(400, 400), 260, 200);
            Native.RECT c = Native.ClientRectOnScreen(d.Handle);
            d.SetClient(c.W + 2 + i, c.H + 2);
            d.Show();
            Pump(5 * i);
            d.Dispose();
            closed.Add(Until(() => Overlays().Count == 1, 2000));
        }
        Pump(500);
        Check(closed.AtOnce && Overlays().Count == 1 && Covers(app.CanvasRect(0)),
              "30 dialogs in quick succession leave nothing behind", closed + "; now " + AllRects());

        // --- with the frame, and with the switch -----------------------------
        using (var d = new StandInDialog(app.Frame, layout, 50, Picture.Manga(400, 400), 260, 200))
        {
            d.Show();
            Until(() => On(d) != IntPtr.Zero, 3000);
            Native.RECT r = d.Preview;
            app.Minimize();
            double t = Until(() => Overlays().Count == 0, 3000);
            Check(t >= 0, "minimized with its application, it is uncovered", t < 0 ? AllRects() : Ms(t));
            app.Restore();
            t = Until(() => On(d) != IntPtr.Zero, 3000);
            Check(t >= 0, "and covered again when that comes back", t < 0 ? AllRects() : Ms(t));

            // Another page of the dialog: controls where the preview was.
            r = d.Preview;
            d.PutControlsOnPreview();
            t = Until(() => On(r) == IntPtr.Zero, 3000);
            Check(t >= 0 && t <= 150, "controls that appear in its place uncover it", t < 0 ? "never" : Ms(t));
        }
        Pump(300);

        AnotherProgram(app);
    }

    /// <summary>
    /// A dialog that shows what lies under it, as one can until it has drawn itself: a
    /// white page where the preview will be, the gray around the page where the
    /// controls will be, and no sign of any of them.
    /// </summary>
    static void NotDrawnYet(SyntheticApp app)
    {
        var layout = MadeUpDialog.ImageSize();
        using (var d = new StandInDialog(app.Frame, layout, 50, Picture.Manga(1000, 1000), 180, 150))
        {
            // A size of its own, or it would be covered from memory.
            Native.RECT c = Native.ClientRectOnScreen(d.Handle);
            d.SetClient(c.W, c.H + 6);
            c = Native.ClientRectOnScreen(d.Handle);
            var under = new Picture(c.W, c.H, Picture.Gray(60));
            under.Fill(0, c.H / 3, d.Preview.Right - c.Left, c.H, Picture.Gray(255));
            uint dpi = Native.DpiOf(d.Handle);
            PreviewReading r = PreviewFinder.Find(under.Px, c.W, c.H, layout.ControlsAt(dpi / 96.0), (int)dpi, false);
            Check(r.Candidates.Exists(x => x.Kind == PreviewKind.Picture),
                  "precondition: a page under a dialog would pass for its preview",
                  r.Failure ?? Wording.Count(r.Candidates.Count, "candidate", "candidates"));

            d.ShowsInstead(under);
            d.Show();
            var none = new Watcher(() => OwnedBy(d.Handle) == IntPtr.Zero);
            Pump(1000, none);
            Check(none.Missed == 0, "but is not taken for it while the controls cannot be seen", none.ToString());
            d.ShowsInstead(null);
            double t = Until(() => On(d) != IntPtr.Zero, 3000);
            Check(t >= 0 && t <= 700, "and once the dialog has drawn itself, its own preview is covered",
                  t < 0 ? "want " + d.Preview + ", have " + AllRects() : Ms(t));
        }
        Pump(400);
    }

    /// <summary>A dialog of a program that is killed while it is open, and of one
    /// that hangs.</summary>
    static void AnotherProgram(SyntheticApp app)
    {
        IntPtr dialog;
        Process other = Elsewhere(out dialog);
        try
        {
            double t = dialog == IntPtr.Zero ? -1 : Until(() => OwnedBy(dialog) != IntPtr.Zero, 5000);
            Check(t >= 0, "a dialog of another process is covered, too", t < 0 ? "never" : Ms(t));
            if (t < 0) return;
            Pump(300);
            Native.RECT r = Native.RectOf(OwnedBy(dialog));
            other.Kill();
            t = Until(() => On(r) == IntPtr.Zero, 3000);
            Check(t >= 0 && t <= 150, "killed, it takes the overlay along", t < 0 ? "still there after 3 s" : Ms(t));
            other.WaitForExit(3000);
            Pump(600);

            other = Elsewhere(out dialog);
            t = dialog == IntPtr.Zero ? -1 : Until(() => OwnedBy(dialog) != IntPtr.Zero, 5000);
            if (t < 0) { Check(false, "precondition: the next one is covered", null); return; }
            r = Native.RectOf(OwnedBy(dialog));
            Pump(300);
            PostMessageW(dialog, HarnessNative.WM_HANG, new IntPtr(9000), IntPtr.Zero);
            var sw = Stopwatch.StartNew();
            t = Until(() => On(r) == IntPtr.Zero, 8000);
            Say("    Windows calls it hung: " + Native.IsHungAppWindow(dialog) + "; its window is visible " +
                Native.IsWindowVisible(dialog) + ", cloaked " + Native.IsCloaked(dialog) + "; stand-ins of Windows: " + Ghosts());
            Check(t >= 0, "a program that hangs has its preview uncovered", t < 0 ? "not within 8 s" : Ms(t));
            var none = new Watcher(() => OwnedBy(dialog) == IntPtr.Zero);
            Pump((int)Math.Max(0, 8800 - sw.ElapsedMilliseconds), none);
            Check(none.Missed == 0, "for as long as it hangs", none.ToString());
            t = Until(() => OwnedBy(dialog) != IntPtr.Zero, 4000);
            Check(t >= 0, "and covered again once it answers", t < 0 ? "never" : Ms(sw.Elapsed.TotalMilliseconds) + " after it hung");
            other.Kill();
            other.WaitForExit(3000);
            Pump(600);

            // One that is busy with something else before it paints its dialog. Until
            // then, the dialog is blank, unless somebody touches its picture.
            other = Elsewhere(out dialog, true);
            Pump(700);
            Native.RECT c = Native.ClientRectOnScreen(dialog);
            var seen = new Dictionary<int, bool>();
            if (!c.IsEmpty) using (Bitmap b = Photo(c)) foreach (int px in Pixels(b)) seen[px] = true;
            Check(seen.Count == 1, "a dialog that has yet to be painted is not touched", "on the screen, " +
                  Wording.Count(seen.Count, "color", "colors"));
        }
        finally
        {
            try { if (!other.HasExited) { other.Kill(); other.WaitForExit(3000); } } catch { }
        }
        Pump(600);
    }

    /// <summary>Audit.exe --stand-in [--late]: a frame with an open dialog, until
    /// somebody ends the process. A late one paints the dialog after 1.2 s, and has a
    /// size of its own, or it would be covered from memory.</summary>
    static int StandIn(bool late)
    {
        var app = new SyntheticApp("Harness elsewhere", new Rectangle(1040, 60, 800, 600), 1);
        Pump(200);
        var d = new StandInDialog(app.Frame, MadeUpDialog.Blur(), 50, Picture.Manga(400, 400), 1200, 160);
        Native.RECT c = Native.ClientRectOnScreen(d.Handle);
        if (late) { d.SetClient(c.W + 1, c.H + 1); d.ShowAndPaintLater(1200); }
        else d.Show();
        Application.Run();
        return 0;
    }

    static Process Elsewhere(out IntPtr dialog, bool late = false)
    {
        Process p = Process.Start(new ProcessStartInfo(typeof(Audit).Assembly.Location, late ? "--stand-in --late" : "--stand-in")
        { UseShellExecute = false, CreateNoWindow = true });
        IntPtr found = IntPtr.Zero;
        Until(delegate
        {
            Native.EnumWindows((h, lp) =>
            {
                uint pid; Native.GetWindowThreadProcessId(h, out pid);
                if (pid == p.Id && Native.IsWindowVisible(h) && Native.ClassOf(h) == StandInDialog.DialogClass) found = h;
                return found == IntPtr.Zero;
            }, IntPtr.Zero);
            return found != IntPtr.Zero;
        }, 8000);
        dialog = found;
        return p;
    }

    static string Ghosts()
    {
        string s = "";
        Native.EnumWindows((h, lp) =>
        {
            if (Native.ClassOf(h) == "Ghost" && Native.IsWindowVisible(h)) s += (s == "" ? "" : ", ") + Native.RectOf(h);
            return true;
        }, IntPtr.Zero);
        return s == "" ? "none" : s;
    }

    // --------------------------------------------------- what is left alone

    static void OtherDialogs(SyntheticApp app)
    {
        foreach (var layout in new[] { MadeUpDialog.ColorPicker(0), MadeUpDialog.LayerStyle(), MadeUpDialog.Curves() })
            using (var d = new StandInDialog(app.Frame, layout, 50, null, 120, 110))
            {
                d.Show();
                var none = new Watcher(() => OwnedBy(d.Handle) == IntPtr.Zero);
                Pump(1500, none);
                Check(none.Missed == 0 && Covers(app.CanvasRect(0)), layout.Name + ": nothing in it is covered", none.ToString());
            }

        // A picker without a title bar is not a dialog, whatever it shows.
        using (var d = new StandInDialog(app.Frame, MadeUpDialog.Blur(), 50, Picture.Manga(400, 400), 260, 200))
        {
            long style = Native.GetWindowLongPtrW(d.Handle, Native.GWL_STYLE).ToInt64();
            Native.SetWindowLongPtr(d.Handle, Native.GWL_STYLE, new IntPtr(style & ~(long)Native.WS_CAPTION));
            d.Show();
            var none = new Watcher(() => OwnedBy(d.Handle) == IntPtr.Zero);
            Pump(1200, none);
            Check(none.Missed == 0, "a window of that class without a title bar is left alone", none.ToString());
        }
        Pump(300);
    }

    // ----------------------------------------------------- report and switch

    /// <summary>
    /// The live report, and the switch, through the tray menu. That is the only way
    /// to them, and it is a menu of the program under test, so it may be sent
    /// messages.
    /// </summary>
    static void LiveReport(SyntheticApp app)
    {
        using (var d = new StandInDialog(app.Frame, MadeUpDialog.ImageSize(), 50, Picture.Manga(1000, 1000), 180, 150))
        {
            d.Show();
            Until(() => On(d) != IntPtr.Zero, 3000);
            Pump(800);                               // covered from memory; let it be looked at, too
            string report = Report();
            Check(report.Contains("on document views and 1 on previews in dialogs") && report.Contains(" 1 on document views"),
                  "the report counts the document views and the previews apart", Line(report, "overlays in use"));
            Native.RECT c = Native.ClientRectOnScreen(d.Handle), r = d.Preview;
            string line = Line(report, (r.Left - c.Left) + "," + (r.Top - c.Top) + " " + r.W + "x" + r.H);
            Check(line.Contains("DIMMED"), "it says where the preview is and that it is dimmed", line);
            Check(report.Contains("colors in even steps") && report.Contains("a scroll bar at its edge"),
                  "and why other parts of dialogs are not", Line(report, "colors in even steps"));
            Check(report.IndexOf(StandInDialog.Secret, StringComparison.OrdinalIgnoreCase) < 0,
                  "but no title and no text of a control", null);
            foreach (string l in Section(report)) Say("      " + l);

            IntPtr menu = TrayMenu();
            if (menu != IntPtr.Zero) KeepRect(Native.RectOf(menu), "audit-tray-menu.png");
            Choose(menu, 7);                         // Dim previews in dialogs, counted from the bottom
            double t = Until(() => On(d) == IntPtr.Zero, 3000);
            string ini = File.ReadAllText(Path.Combine(_sandbox, "AbodeNightView.ini"));
            Check(t >= 0 && Covers(app.CanvasRect(0)), "switched off in the tray, the preview is uncovered and the page is not",
                  t < 0 ? AllRects() : Ms(t));
            Check(ini.Contains("previews=0"), "and that is saved", null);
            Choose(TrayMenu(), 7);
            t = Until(() => On(d) != IntPtr.Zero, 3000);
            Check(t >= 0, "switched on again, it is covered", t < 0 ? AllRects() : Ms(t));

            // Targets, and in there the first one, which is the only one that runs.
            Choose(TrayMenu(), 10, VK_RIGHT, VK_RETURN);
            t = Until(() => Overlays().Count == 0, 3000);
            Check(t >= 0, "with its product no longer ticked, neither the preview nor the page is covered", t < 0 ? AllRects() : Ms(t));
            Choose(TrayMenu(), 10, VK_RIGHT, VK_RETURN);
            t = Until(() => On(d) != IntPtr.Zero && Covers(app.CanvasRect(0)), 3000);
            Check(t >= 0, "ticked again, both are", t < 0 ? AllRects() : Ms(t));
        }
        Pump(300);
    }

    static void SwitchedOff()
    {
        StopNv();
        using (var app = new SyntheticApp("Harness A", new Rectangle(60, 60, 940, 720), 1))
        {
            _nv = Start("--on --previews=off " + PreviewHarness + _strength);
            _nvPid = (uint)_nv.Id;
            Await(delegate(List<IntPtr> o) { return Covers(app.CanvasRect(0)); }, 15000);
            using (var d = new StandInDialog(app.Frame, MadeUpDialog.ImageSize(), 50, Picture.Manga(1000, 1000), 180, 150))
            {
                d.Show();
                var none = new Watcher(() => OwnedBy(d.Handle) == IntPtr.Zero);
                Pump(2000, none);
                int inside, outside;
                Compare(d, out inside, out outside, 1);
                Check(none.Missed == 0 && inside <= 1 && outside <= 1, "with --previews=off, nothing in a dialog is covered", none.ToString());
                string line = Line(Report(), "previews in dialogs  ");
                Check(line.Contains("no dialog is looked at") && line.Contains("0 looks"), "and no dialog is looked at", line);
            }
        }
    }

    /// <summary>Let the running copy write its report, and read it.</summary>
    static string Report()
    {
        string file = Path.Combine(_sandbox, "AbodeNightView-diagnostics.txt");
        try { File.Delete(file); } catch { }
        Choose(TrayMenu(), 3);
        string text = "";
        Until(delegate
        {
            try { text = File.ReadAllText(file); } catch { }
            return text.Contains("End of report.");
        }, 15000);
        // It is opened for reading as well. Close that window again.
        Until(delegate
        {
            bool closed = false;
            Native.EnumWindows((h, lp) =>
            {
                if (!Native.IsWindowVisible(h) || !Native.TitleOf(h).Contains("AbodeNightView-diagnostics")) return true;
                PostMessageW(h, HarnessNative.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                closed = true;
                return true;
            }, IntPtr.Zero);
            return closed;
        }, 6000);
        Pump(500);
        return text;
    }

    static string Line(string report, string with)
    {
        foreach (string l in report.Split('\n')) if (l.Contains(with)) return l.Trim();
        return "no line with \"" + with + "\"";
    }

    static List<string> Section(string report)
    {
        var lines = new List<string>(); bool here = false;
        foreach (string raw in report.Split('\n'))
        {
            string l = raw.TrimEnd();
            if (l.StartsWith("    previews in dialogs")) here = true;
            else if (here && !l.StartsWith("      ")) break;
            if (here) lines.Add(l.Substring(4));
        }
        return lines;
    }

    /// <summary>Open the tray menu, as a right click on the icon does.</summary>
    static IntPtr TrayMenu()
    {
        Func<IntPtr> open = delegate
        {
            IntPtr menu = IntPtr.Zero;
            Native.EnumWindows((h, lp) =>
            {
                uint pid; Native.GetWindowThreadProcessId(h, out pid);
                if (pid == _nvPid && Native.IsWindowVisible(h) && Native.TitleOf(h) != "AbodeNV Overlay" &&
                    Native.RectOf(h).H > 150) menu = h;
                return menu == IntPtr.Zero;
            }, IntPtr.Zero);
            return menu;
        };
        SetCursorPos(Screen.PrimaryScreen.Bounds.Width - 200, Screen.PrimaryScreen.Bounds.Height - 60);
        Native.EnumWindows((h, lp) =>
        {
            uint pid; Native.GetWindowThreadProcessId(h, out pid);
            if (pid == _nvPid && !Native.IsWindowVisible(h) && Native.ClassOf(h).StartsWith("WindowsForms10.Window.0."))
                PostMessageW(h, 0x800, IntPtr.Zero, new IntPtr(0x205));      // NotifyIcon's message, right button up
            return true;
        }, IntPtr.Zero);
        Until(() => open() != IntPtr.Zero, 4000);
        Pump(400);
        return open();
    }

    const int VK_RETURN = 0x0D, VK_UP = 0x26, VK_RIGHT = 0x27;

    /// <summary>Press the arrow key up that many times, and then these keys, or Enter
    /// if there are none.</summary>
    static void Choose(IntPtr menu, int up, params int[] then)
    {
        if (menu == IntPtr.Zero) { Check(false, "the tray menu opens", null); return; }
        var keys = new List<int>();
        for (int i = 0; i < up; i++) keys.Add(VK_UP);
        if (then.Length == 0) keys.Add(VK_RETURN); else keys.AddRange(then);
        foreach (int key in keys)
        {
            PostMessageW(menu, 0x0100, new IntPtr(key), new IntPtr(1));
            PostMessageW(menu, 0x0101, new IntPtr(key), new IntPtr(unchecked((int)0xC0000001)));
            Pump(60);
        }
        Pump(200);
    }

    // ------------------------------------------------------------------ util

    /// <summary>Asks the same question all the time while something else goes on, and
    /// counts how often the answer was no.</summary>
    sealed class Watcher
    {
        readonly Func<bool> _ok;
        public int Missed, Looks;
        public Watcher(Func<bool> ok) { _ok = ok; }
        public void Look() { Looks++; if (!_ok()) Missed++; }
        public override string ToString() { return "not so in " + Missed + " of " + Looks + " looks"; }
    }

    /// <summary>
    /// How long something took each time. "At once" is a median of 40 ms: with the
    /// window events, it takes a few, and without them, the timer that is the safety
    /// net takes 125 on average. The median, because a machine that is busy with
    /// something else can be late once.
    /// </summary>
    sealed class Times
    {
        readonly List<double> _ms = new List<double>();
        int _never;
        public void Add(double ms) { if (ms < 0) _never++; else _ms.Add(ms); _ms.Sort(); }
        double Median { get { return _ms.Count == 0 ? double.MaxValue : _ms[_ms.Count / 2]; } }
        public bool AtOnce { get { return _never == 0 && Median <= 40 && _ms[_ms.Count - 1] <= 300; } }
        public override string ToString()
        {
            return (_never > 0 ? "NEVER in " + _never + " of " + (_never + _ms.Count) + "; " : "") +
                   (_ms.Count == 0 ? "" : "median " + Ms(Median) + ", at most " + Ms(_ms[_ms.Count - 1]));
        }
    }

    static void Pump(int ms, params Watcher[] watchers)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalMilliseconds < ms) { Pump(1); foreach (var w in watchers) w.Look(); }
    }

    /// <summary>How many milliseconds until it is so, or -1.</summary>
    static double Until(Func<bool> ok, int ms, params Watcher[] watchers)
    {
        var sw = Stopwatch.StartNew();
        while (true)
        {
            if (ok()) return sw.Elapsed.TotalMilliseconds;
            if (sw.Elapsed.TotalMilliseconds >= ms) return -1;
            Pump(1);
            foreach (var w in watchers) w.Look();
        }
    }

    static string Ms(double ms) { return ms.ToString("0", CultureInfo.InvariantCulture) + " ms"; }

    /// <summary>The overlay that is exactly on this dialog's preview.</summary>
    static IntPtr On(StandInDialog d) { return On(d.Preview); }

    static IntPtr On(Native.RECT r) { return r.IsEmpty ? IntPtr.Zero : OverlayOver(r); }

    static IntPtr OwnedBy(IntPtr window)
    {
        foreach (IntPtr h in Overlays()) if (Native.GetWindow(h, Native.GW_OWNER) == window) return h;
        return IntPtr.Zero;
    }

    static string AllRects()
    {
        string s = "";
        foreach (IntPtr h in Overlays()) s += (s == "" ? "" : ", ") + Native.RectOf(h);
        return s == "" ? "no overlay" : s;
    }

    static void Click(int x, int y)
    {
        SetCursorPos(x, y);
        mouse_event(0x0002, 0, 0, 0, IntPtr.Zero);
        mouse_event(0x0004, 0, 0, 0, IntPtr.Zero);
    }

    /// <summary>Ctrl+Alt+Shift+F11, as a keyboard sends it.</summary>
    static void Shortcut()
    {
        byte[] keys = { 0x11, 0x12, 0x10, 0x7A };
        foreach (byte k in keys) keybd_event(k, 0, 0, IntPtr.Zero);
        for (int i = keys.Length - 1; i >= 0; i--) keybd_event(keys[i], 0, 2, IntPtr.Zero);
    }

    static Bitmap Photo(Native.RECT r)
    {
        string file = Path.Combine(_outDir, "audit-look.png");
        Shot(r, file);
        using (var b = new Bitmap(file)) return new Bitmap(b);
    }

    static int[] Pixels(Bitmap b)
    {
        var px = new int[b.Width * b.Height];
        var data = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly,
                              System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        Marshal.Copy(data.Scan0, px, 0, px.Length);
        b.UnlockBits(data);
        return px;
    }

    /// <summary>The largest difference in any channel of any pixel.</summary>
    static int Difference(Bitmap a, Bitmap b)
    {
        int[] p = Pixels(a), q = Pixels(b);
        int most = 0;
        for (int i = 0; i < p.Length; i++)
            for (int s = 0; s <= 16; s += 8) most = Math.Max(most, Math.Abs(((p[i] >> s) & 255) - ((q[i] >> s) & 255)));
        return most;
    }

    /// <summary>The dialog on the screen against what it has painted, multiplied by k
    /// in its preview: the largest difference in there, and around it.</summary>
    static void Compare(StandInDialog d, out int inside, out int outside, double k = 0)
    {
        if (k == 0) k = 1 - Math.Round(_strength * 2.55) / 255;
        Native.RECT c = Native.ClientRectOnScreen(d.Handle), r = d.Preview;
        inside = outside = 0;
        int[] seen;
        using (Bitmap b = Photo(c)) seen = Pixels(b);
        for (int y = 0; y < c.H; y++)
            for (int x = 0; x < c.W; x++)
            {
                bool here = x + c.Left >= r.Left && x + c.Left < r.Right && y + c.Top >= r.Top && y + c.Top < r.Bottom;
                int a = seen[y * c.W + x], b = d.Face.Px[y * c.W + x], off = 0;
                for (int s = 0; s <= 16; s += 8)
                    off = Math.Max(off, Math.Abs(((a >> s) & 255) - (int)Math.Round(((b >> s) & 255) * (here ? k : 1))));
                if (here) inside = Math.Max(inside, off); else outside = Math.Max(outside, off);
            }
    }

    static void Keep(StandInDialog d, string name) { KeepRect(Native.RectOf(d.Handle), name); }

    static void KeepRect(Native.RECT r, string name)
    {
        r.Left -= 30; r.Top -= 30; r.Right += 30; r.Bottom += 30;
        Rectangle s = Screen.PrimaryScreen.Bounds;
        r.Left = Math.Max(s.Left, r.Left); r.Top = Math.Max(s.Top, r.Top);
        r.Right = Math.Min(s.Right, r.Right); r.Bottom = Math.Min(s.Bottom, r.Bottom);
        Shot(r, Path.Combine(_outDir, name));
        Say("    wrote " + name);
    }
}

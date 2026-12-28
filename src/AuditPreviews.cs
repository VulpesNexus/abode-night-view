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
//  The shipping program against dialogs that this process owns, with the window
//  classes and the styles of Photoshop's, and a preview that is painted into the
//  view (StandInDialog in Harness.cs). MadeUpDialogs.cs says which of the layouts are
//  recorded and which are made up. What the finder makes of a picture is for the
//  self-test. Here it is about real windows: is the overlay on the preview to the
//  pixel, does it stay there through clicks, moves, and changes of the picture, and
//  above all, is it gone when the dialog is?
//
//  And about what is promised: the picture is looked at only while it may be, and
//  nothing of it is left in the memory of the program afterward.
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
    [DllImport("kernel32.dll")] static extern bool QueryProcessCycleTime(IntPtr process, out ulong cycles);
    [DllImport("kernel32.dll")] static extern bool QueryThreadCycleTime(IntPtr thread, out ulong cycles);
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread();

    /// <summary>Without a word about the previews and the Navigator, or with both switched
    /// on.</summary>
    const string AsItComes = "--products=none --adapter=harness:Harness:Audit:" + SyntheticApp.FrameClass +
                             ":photoshop --region=canvas --zmode=owned --strength=", PreviewHarness = "--previews=on " + AsItComes;

    static void Previews()
    {
        Say("  Previews in dialogs");
        Say("  ------------------------------------------------------------------");
        timeBeginPeriod(1);

        StopNv();
        Pump(200);
        // Without any settings, there is no news. All of them are written down at once, or the
        // second start would take them for those of an earlier version.
        string ini = Path.Combine(_sandbox, "AbodeNightView.ini");
        File.Delete(ini);
        _nv = Start("--off " + AsItComes + _strength);
        Check(Saved("strength=") && Saved("previews=0") && Saved("navigator=0") && Saved("thumbnails=0"),
              "without any settings, the first start writes all of them down, so that the second one has no news either", null);
        StopNv();
        // Settings of a version that knew no previews, with Photoshop ticked, and a
        // shortcut to switch it off by hand, as somebody would.
        File.WriteAllText(ini, "schema=3\r\nstrength=55\r\ntarget.photoshop=1\r\nhotkey.toggle=Ctrl+Alt+Shift+F11\r\n");

        NothingUnlessAsked();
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
            // Bring it to the front as a person would. Windows leaves the dialog of an
            // application in the background under whatever is there already.
            Click(app.ClientRect.Left + 12, app.ClientRect.Top + 12);
            Pump(1500);                              // its notification comes and goes elsewhere

            Native.RECT where = MadeUpDialog.Rect(180, 150, 700, 480);
            bare = Photo(where);
            Covering(app, page);
            Leaving(app, where, bare);
            NotDrawnYet(app);
            NotPainted(app);
            PaintedLaterThanSaid(app);
            BusyPrograms(app);
            OtherWindows(app);
            OtherDialogs(app);
            LiveReport(app);
            NothingKept(app);
        }
        Pump(500);
        Check(Overlays().Count == 0, "with everything closed, no overlay is left", OverlayCount());
        SwitchedOff();
        KnownBySize();
        InAcrobat();
        StopNv();
        try { File.Delete(Path.Combine(_sandbox, "AbodeNightView.ini")); } catch { }
    }

    // ---------------------------------------------------------- as it comes

    /// <summary>
    /// After an update, with nothing about previews or the Navigator in the settings: the
    /// document is dimmed and nothing else, and no dialog is looked at.
    /// </summary>
    static void NothingUnlessAsked()
    {
        using (var app = new SyntheticApp("Harness A", new Rectangle(60, 60, 1240, 760), 1))
        {
            app.PanelWidth = 420;
            app.SetBounds(new Rectangle(60, 60, 1240, 760));
            Native.RECT c = app.ClientRect;
            using (var panel = new StandInPanels(app, false, new Rectangle(c.W - 410, 40, 380, 520)))
            {
                _nv = Start("--on " + AsItComes + _strength);
                _nvPid = (uint)_nv.Id;
                bool ready = Await(delegate(List<IntPtr> o) { return Covers(app.CanvasRect(0)); }, 15000);
                Check(ready, "precondition: the document is covered", OverlayCount());
                Check(Saved("previews=0") && Saved("navigator=0") && Saved("thumbnails=0"),
                      "all three switches are written down at the first start after an update, so that they are announced only once", null);
                Click(app.ClientRect.Left + 12, app.ClientRect.Top + 12);
                Pump(1500);
                var alone = new Watcher(() => Overlays().Count == 1 && Covers(app.CanvasRect(0)));
                foreach (var layout in new[] { MadeUpDialog.ImageSize(), MadeUpDialog.Crystallize(), MadeUpDialog.Liquify(900, 500) })
                    using (var d = new StandInDialog(app.Frame, layout, 50, Picture.Manga(1000, 1000), 180, 110))
                    {
                        d.Show();
                        Pump(900, alone);
                    }
                Check(alone.Missed == 0, "as it comes, nothing but the document is dimmed: no preview in a dialog, and not the Navigator", alone.ToString());
                string report = Report(), line = Line(report, "previews in dialogs  ");
                Check(line.Contains("off") && line.Contains("0 dialogs so far, 0 looks") && report.Contains("off (no panel is looked for)"),
                      "and no dialog is followed or looked at", line);
                Say("    it costs " + Cost(6000) + " % of one processor core");

                // Switched on in the tray, one after the other.
                Choose(TrayMenu(), 8, VK_RIGHT, VK_DOWN, VK_RETURN);
                double t = Until(() => Covers(panel.Page), 3000);
                Check(t >= 0 && Saved("navigator=1") && Saved("previews=0"), "ticked in the tray, the Navigator is dimmed, and only that is saved", t < 0 ? AllRects() : Ms(t));
                int inside, line1;
                using (Bitmap b = Photo(panel.View))
                {
                    int[] px = Pixels(b);
                    int k = (int)Math.Round(255 * (1 - Math.Round(_strength * 2.55) / 255));
                    int high = panel.Page.H;
                    inside = Math.Abs((px[b.Width * (high - 1) + b.Width / 2] & 255) - k);
                    line1 = 255 - (px[b.Width * high + b.Width / 2] & 255);
                }
                Check(inside <= 2 && line1 <= 1, "to the pixel: the last row of the page is dimmed, and the line under it is not",
                      inside + " and " + line1 + " levels off");
                KeepRect(panel.View, "audit-navigator.png");
                report = Report();
                line = Line(report, ": the Navigator");
                Check(report.Contains("Navigator panel        on, and dimmed") && line.Contains("1 control, Edit ") && report.Contains(" 1 on document views, 1 on the Navigator, 0 on page thumbnails, and 0 on"),
                      "the report says which panel it is, and does not count it as a document view", line);

                // The menu as somebody sees it, with that item open.
                IntPtr menu = TrayMenu();
                if (menu != IntPtr.Zero)
                {
                    Press(menu, 8, VK_RIGHT);
                    Native.RECT m = Native.RectOf(menu);
                    m.Left -= 420;
                    KeepRect(m, "audit-tray-also.png");
                }
                CloseTrayMenu();
                CloseTrayMenu();
                Choose(TrayMenu(), 8, VK_RIGHT, VK_DOWN, VK_RETURN);
                t = Until(() => !Covers(panel.Page), 3000);
                Check(t >= 0 && Covers(app.CanvasRect(0)), "and with the tick gone, it is not", t < 0 ? AllRects() : Ms(t));
            }
        }
        StopNv();
        File.WriteAllText(Path.Combine(_sandbox, "AbodeNightView.ini"), "schema=3\r\ntarget.photoshop=1\r\nhotkey.toggle=Ctrl+Alt+Shift+F11\r\n");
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
            var under = new Watcher(() => !IsAbove(page, d.Handle));
            d.Show();
            double ms = Until(() => On(d) != IntPtr.Zero, 5000, pageSeen, under);
            IntPtr ov = On(d);
            Check(ov != IntPtr.Zero, "a preview in a dialog is covered exactly", ov == IntPtr.Zero
                  ? "want " + d.Preview + ", have " + AllRects() : d.Preview + " after " + Ms(ms));
            if (ov == IntPtr.Zero) return;
            Check(Native.GetWindow(ov, Native.GW_OWNER) == d.Handle && IsAbove(ov, d.Handle),
                  "its overlay belongs to the dialog and is above it", null);
            Pump(700, pageSeen, under);              // Windows fades a new dialog in
            Check(pageSeen.Missed == 0, "and is not the one that was on the page", pageSeen.ToString());
            Check(under.Missed <= 5, "which stays under the dialog and does not dim it", under.ToString());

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

            // Under that one, as with an application in the background. It is the dialog
            // that has been moved, so the overlay is not told.
            Native.SetWindowPos(d.Handle, page, 0, 0, 0, 0,
                                Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
            bool beneath = IsAbove(page, d.Handle);
            ms = HowLongAbove(page, d.Handle);
            Check(beneath && ms <= 400 && On(d) == ov, "a dialog that has got under it is above it again soon",
                  beneath ? "after " + Ms(ms) : "it could not be put there");
            Say("    it costs " + Cost(6000) + " % of one processor core while this dialog is open");
        }
        Pump(400);
        Say("    and " + Cost(6000) + " % with the page alone");
    }

    /// <summary>What the program under test uses, in percent of one core. In cycles of
    /// the processor: the time that Windows counts for a process moves in steps of
    /// 15.6 ms and misses most of what a timer starts.</summary>
    static string Cost(int ms)
    {
        ulong from, to, before, after;
        var sw = Stopwatch.StartNew();
        QueryThreadCycleTime(GetCurrentThread(), out from);
        while (sw.ElapsedMilliseconds < 100) { }                       // how many cycles a millisecond has
        QueryThreadCycleTime(GetCurrentThread(), out to);
        double perMs = (to - from) / sw.Elapsed.TotalMilliseconds;

        QueryProcessCycleTime(_nv.Handle, out before);
        sw.Restart();
        System.Threading.Thread.Sleep(ms);
        QueryProcessCycleTime(_nv.Handle, out after);
        return ((after - before) * 100 / perMs / sw.Elapsed.TotalMilliseconds).ToString("0.00", CultureInfo.InvariantCulture);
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

            // Another page of the dialog: controls where the preview was. By now, it is
            // looked at only every second and a half.
            Pump(DialogCovers.NewForMs + 800);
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

    /// <summary>
    /// A window in a dialog that its application does not paint, such as the one in Liquify,
    /// which the graphics card draws. Somebody has touched the picture of the dialog before it
    /// was painted, while a window of another program lay over that place. From then on,
    /// Windows hands out a copy of that window with the picture, and nothing says so.
    /// </summary>
    static void NotPainted(SyntheticApp app)
    {
        var layout = MadeUpDialog.WithAWindow();
        double k = Native.DpiOf(app.Frame) / 96.0;
        using (var d = new StandInDialog(app.Frame, layout, 50, null, 260, 200))
        {
            Native.RECT c = Native.ClientRectOnScreen(d.Handle), hole = MadeUpDialog.Scaled(layout.Controls[0].Rect, k);
            using (Form over = PictureWindow(Picture.Manga(hole.W, hole.H), c.Left + hole.Left, c.Top + hole.Top))
            {
                over.Show();
                Pump(400);
                d.ShowTouched(h => PictureOf(h));
                Pump(300);
            }
            var none = new Watcher(() => OwnedBy(d.Handle) == IntPtr.Zero);
            Pump(1500, none);
            Picture all = PictureOf(d.Handle);
            List<DialogControl> windows = layout.ControlsAt(k);
            PreviewReading r = PreviewFinder.Find((int[])all.Px.Clone(), all.W, all.H, windows.FindAll(x => !x.LeftOut), (int)(96 * k), false);
            Check(r.Candidates.Exists(x => x.Kind == PreviewKind.Picture && x.Rect.Same(hole)) && !Native.GetUpdateRect(d.Handle, IntPtr.Zero, false),
                  "precondition: Windows hands out a window that lay over a dialog as a part of its picture, and calls the dialog painted",
                  r.Failure ?? Wording.Count(r.Candidates.Count, "candidate", "candidates"));
            Check(none.Missed == 0, "but the place of a window that is not known to be painted is left out", none.ToString());

            // The same, from inside. As if it had only just appeared, the second time. And the first
            // copy of a new dialog, which is of a few places only.
            for (int i = 0; i < 3; i++)
            {
                var px = new int[all.W * all.H];
                string failure = null;
                var places = i == 1 ? new List<Native.RECT>() : new List<Native.RECT> { hole };
                List<Native.RECT> only = i == 2 ? PreviewFinder.PlacesOfProof(windows, all.W, all.H, (int)(96 * k)) : null;
                var reader = new System.Threading.Thread(delegate()
                { failure = DialogPicture.Read(d.Handle, (uint)Process.GetCurrentProcess().Id, new PhotoshopTarget(), all.W, all.H, places, only, px); });
                reader.Start();
                reader.Join();
                int inside = 0, other = 0, copied = 0;
                for (int y = 0; y < all.H; y++)
                    for (int x = 0; x < all.W; x++)
                    {
                        int p = px[y * all.W + x] & 0xFFFFFF;
                        bool there = only == null || only.Exists(a => x >= a.Left && x < a.Right && y >= a.Top && y < a.Bottom);
                        if (x >= hole.Left && x < hole.Right && y >= hole.Top && y < hole.Bottom) { if (p != 0) inside++; }
                        else if (p != (there ? all.Px[y * all.W + x] & 0xFFFFFF : 0)) other++;
                        else if (there) copied++;
                    }
                if (i == 0) Check(failure == null && inside == 0 && other == 0, "no pixel of it is copied, and all others are",
                                  failure ?? inside + " and " + other);
                else if (i == 1) Check(failure != null && Array.TrueForAll(px, p => p == 0), "and nothing at all when such a window has just appeared", failure);
                else Check(failure == null && inside == 0 && other == 0 && copied > 0 && copied < px.Length / 2,
                           "at first, only the edges and the controls are copied, with a few pixels around each", failure ?? copied * 100L / px.Length + " % of the dialog");
            }
        }
        Pump(300);
    }

    static Native.RECT _cameraRaw;

    /// <summary>
    /// An application that takes its paint message first and draws later. Windows calls its dialog
    /// painted from then on, while there is a copy in it of what the screen shows in its place. So
    /// the program does look at it. What is promised is that nothing of that is left, and that no
    /// cover comes of it which stays.
    /// </summary>
    static void PaintedLaterThanSaid(SyntheticApp app)
    {
        var place = new Rectangle(1040, 40, 860, 700);                 // where that dialog opens, and its application is not
        int left, top;
        using (var same = new StandInDialog(app.Frame, MadeUpDialog.Blur(), 50, null, 1200, 160))
        {
            Native.RECT c = Native.ClientRectOnScreen(same.Handle);
            left = c.Left - place.X; top = c.Top - place.Y;
        }
        Picture text = Picture.TextOfManyColors(place.Width, place.Height, left, top, (int)(208 * Native.DpiOf(app.Frame) / 96.0));
        IntPtr dialog;
        for (int i = 0; i < 2; i++)
        {
            Process other = null;
            try
            {
                using (Form under = PictureWindow(text, place.X, place.Y))
                {
                    under.Show();
                    Pump(300);
                    other = Elsewhere(out dialog, "early");
                    var none = new Watcher(() => OwnedBy(dialog) == IntPtr.Zero);
                    Pump(1100, none);
                    if (i == 0)
                    {
                        Picture held = PictureOf(dialog);
                        int foreign = 0;
                        foreach (int px in held.Px) if ((px & 0xFFFFFF) == 0xF3F4F6) foreign++;
                        Check(foreign > held.Px.Length / 3 && !Native.GetUpdateRect(dialog, IntPtr.Zero, false),
                              "precondition: an application says that it has painted its dialog, and what is in it is the window of another program", foreign * 100L / held.Px.Length + " %");
                        Check(none.Missed == 0, "nothing in that is taken for a preview", none.ToString());
                        // It has not drawn itself yet, so that the last look was at the other window.
                        other.Kill();
                        other.WaitForExit(3000);
                    }
                }
                if (i == 0)
                {
                    Pump(700);
                    Traces its = new Traces(), mine = new Traces();
                    its.LookIn(_nv, 0);
                    mine.LookIn(Process.GetCurrentProcess(), 0);
                    Check(mine.Colors > Picture.RareColors * 9 / 10 && its.None, "and nothing of that window is left in the memory of the program",
                          its + ", while this process has " + mine.Colors + " of the colors");
                    GC.KeepAlive(text);
                    continue;
                }
                // After two seconds without a proof, it is searched all the same, and that picture is
                // found in it. The dialog draws itself 1.2 s after that.
                Native.RECT want = PreviewElsewhere(app, dialog, MadeUpDialog.Blur());
                double early = Until(() => OwnedBy(dialog) != IntPtr.Zero, 5000);
                Native.RECT first = Native.RectOf(OwnedBy(dialog));
                double t = Until(() => On(want) != IntPtr.Zero, 5000);
                var alone = new Watcher(() => On(want) != IntPtr.Zero && Overlays().FindAll(h => Native.GetWindow(h, Native.GW_OWNER) == dialog).Count == 1);
                Pump(1000, alone);
                Check(early >= 0 && !first.Same(want) && t >= 0 && t <= 2500 && alone.Missed == 0,
                      "what was covered before it has drawn itself does not stay, and its own preview is covered exactly", t < 0 ? "want " + want + ", have " + AllRects()
                      : "covered at " + first + " after " + Ms(1100 + early) + ", and at " + want + " " + Ms(t) + " later");

                // The same with what it becomes wider by, under a picture in another program.
                Pump(DialogCovers.UndrawnMs);
                const int wider = 170;
                Native.RECT c = Native.ClientRectOnScreen(dialog);
                using (Form over = PictureWindow(Picture.Photo(wider, c.H), c.Right, c.Top))
                {
                    over.Show();
                    Pump(300);
                    PostMessageW(dialog, HarnessNative.WM_CLAIM, new IntPtr(wider), new IntPtr(1500));
                    Until(() => Native.ClientRectOnScreen(dialog).W > c.W, 1000);
                    Native.RECT wide = PreviewElsewhere(app, dialog, MadeUpDialog.Blur());
                    var on = new Watcher(() => On(want) != IntPtr.Zero && Overlays().FindAll(h => Native.GetWindow(h, Native.GW_OWNER) == dialog).Count == 1);
                    Pump(1200, on);
                    Check(on.Missed == 0, "made wider, it keeps its cover as it is until that part is drawn, and gets no other one", on + "; now " + AllRects());
                    t = Until(() => On(wide) != IntPtr.Zero && OwnedBy(dialog) == On(wide), 5000);
                    Check(t >= 0 && t <= 1500, "and is covered exactly after that", t < 0 ? "want " + wide + ", have " + AllRects() : Ms(t));
                }
            }
            finally
            {
                try { if (other != null && !other.HasExited) { other.Kill(); other.WaitForExit(3000); } } catch { }
            }
            Pump(600);
        }
    }

    /// <summary>Where the preview is in the dialog of a stand-in in another process, whatever size
    /// that has.</summary>
    static Native.RECT PreviewElsewhere(SyntheticApp app, IntPtr dialog, MadeUpDialog layout)
    {
        Native.RECT c = Native.ClientRectOnScreen(dialog);
        using (var same = new StandInDialog(app.Frame, layout, 50, null, 0, 0))
        {
            same.SetClient(c.W, c.H);
            Native.RECT its = Native.ClientRectOnScreen(same.Handle), r = same.Preview;
            r.Left += c.Left - its.Left; r.Right += c.Left - its.Left; r.Top += c.Top - its.Top; r.Bottom += c.Top - its.Top;
            return r;
        }
    }

    /// <summary>What Windows hands out as the picture of a window: all of it.</summary>
    static Picture PictureOf(IntPtr window)
    {
        Native.RECT c = Native.ClientRectOnScreen(window);
        var p = new Picture(c.W, c.H, 0);
        using (var b = new Bitmap(c.W, c.H, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
        {
            using (var g = Graphics.FromImage(b))
            {
                IntPtr from = GetDC(window), to = g.GetHdc();
                BitBlt(to, 0, 0, c.W, c.H, from, 0, 0, 0x00CC0020);
                g.ReleaseHdc(to); ReleaseDC(window, from);
            }
            Array.Copy(Pixels(b), p.Px, p.Px.Length);
        }
        return p;
    }

    /// <summary>A window on top of all others with this picture in it.</summary>
    static Form PictureWindow(Picture p, int x, int y)
    {
        var b = new Bitmap(p.W, p.H, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
        var data = b.LockBits(new Rectangle(0, 0, p.W, p.H), System.Drawing.Imaging.ImageLockMode.WriteOnly, b.PixelFormat);
        Marshal.Copy(p.Px, 0, data.Scan0, p.Px.Length);
        b.UnlockBits(data);
        Form f = RedWindow(x, y, p.W, p.H);
        f.BackgroundImage = b;
        return f;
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
            IntPtr frame = Native.GetWindow(dialog, Native.GW_OWNER);
            var page = new Watcher(() => OwnedBy(frame) != IntPtr.Zero);
            PostMessageW(dialog, HarnessNative.WM_HANG, new IntPtr(9000), IntPtr.Zero);
            var sw = Stopwatch.StartNew();
            t = Until(() => On(r) == IntPtr.Zero, 8000, page);
            Say("    Windows calls it hung: " + Native.IsHungAppWindow(dialog) + "; its window is visible " +
                Native.IsWindowVisible(dialog) + ", cloaked " + Native.IsCloaked(dialog) + "; stand-ins of Windows: " + Ghosts());
            Check(t >= 0, "a program that hangs has its preview uncovered", t < 0 ? "not within 8 s" : Ms(t));
            var none = new Watcher(() => OwnedBy(dialog) == IntPtr.Zero);
            Pump((int)Math.Max(0, 8800 - sw.ElapsedMilliseconds), none, page);
            Check(none.Missed == 0, "for as long as it hangs", none.ToString());
            t = Until(() => OwnedBy(dialog) != IntPtr.Zero, 4000, page);
            Check(t >= 0, "and covered again once it answers", t < 0 ? "never" : Ms(sw.Elapsed.TotalMilliseconds) + " after it hung");
            Pump(500, page);
            Check(page.Missed == 0, "its document stays covered all the while, because nobody has moved its window", page.ToString());
            r = Native.RectOf(OwnedBy(dialog));
            Pump(300);
            PostMessageW(dialog, HarnessNative.WM_HANG, new IntPtr(7500), IntPtr.Zero);
            sw.Restart();
            Pump(500);
            ClickTrayIcon();
            Until(() => On(r) == IntPtr.Zero, 8000);
            Check(sw.ElapsedMilliseconds <= 6000, "a program that hangs has its preview uncovered with the tray menu open, too",
                  sw.ElapsedMilliseconds <= 6000 ? Ms(sw.ElapsedMilliseconds) : "not within 8 s");
            CloseTrayMenu();
            other.Kill();
            other.WaitForExit(3000);
            Pump(600);

            // One that is busy with something else before it paints its dialog. Until
            // then, the dialog is blank, unless somebody touches its picture. Windows
            // fills it with a copy of the screen in that case, and with that, a part of
            // a window that lies over it.
            other = Elsewhere(out dialog, "late");
            Native.RECT c = Native.ClientRectOnScreen(dialog);
            using (Form over = RedWindow(c.Left + 40, c.Top + 60, 120, 90))
            {
                over.Show();
                Pump(2800);
            }
            Pump(250);
            var seen = new Dictionary<int, bool>();
            if (!c.IsEmpty) using (Bitmap b = Photo(c)) foreach (int px in Pixels(b)) seen[px] = true;
            Check(seen.Count == 1, "a dialog that has yet to be painted is not touched, however long that takes", "after 3 s, " +
                  Wording.Count(seen.Count, "color", "colors") + " on the screen");
            t = Until(() => OwnedBy(dialog) != IntPtr.Zero, 5000);
            Check(t >= 0, "and is covered once it has been", t < 0 ? "never" : Ms(t) + " after that look");

            // The same with the new part of a dialog that has become wider.
            const int wider = 170;
            r = Native.RectOf(OwnedBy(dialog));
            c = Native.ClientRectOnScreen(dialog);
            using (Form over = RedWindow(c.Right + 10, c.Top + 10, wider - 40, 120))
            {
                over.Show();
                Pump(300);
                PostMessageW(dialog, HarnessNative.WM_GROW, new IntPtr(wider), new IntPtr(2500));
                Until(() => Native.ClientRectOnScreen(dialog).W > c.W, 1000);
                Pump(900);
            }
            Pump(250);
            int red = 0;
            using (Bitmap b = Photo(new Native.RECT { Left = c.Right, Top = c.Top, Right = c.Right + wider, Bottom = c.Bottom }))
                foreach (int px in Pixels(b)) if ((px >> 16 & 255) > 60 && (px >> 8 & 255) < 30 && (px & 255) < 30) red++;
            Check(red == 0, "nor is one that has become wider, before that has been painted",
                  Wording.Count(red, "pixel", "pixels") + " of a window that lay over the new part");
            t = Until(() => OwnedBy(dialog) != IntPtr.Zero && Native.RectOf(OwnedBy(dialog)).W == r.W + wider, 5000);
            Check(t >= 0, "and its preview is covered at the new size after that",
                  t < 0 ? "want " + (r.W + wider) + " wide, have " + AllRects() : null);
            other.Kill();
            other.WaitForExit(3000);
            Pump(600);

            // And with what comes back from beyond the edge of the screen, where it was never
            // painted.
            other = Elsewhere(out dialog, "away");
            Pump(DialogCovers.UndrawnMs + 500);
            PostMessageW(dialog, HarnessNative.WM_COME, new IntPtr(900), new IntPtr(2200));
            Until(() => Native.RectOf(dialog).Left > 800, 1000);
            var places = new List<Native.RECT>();
            var sw2 = Stopwatch.StartNew();
            while (sw2.ElapsedMilliseconds < 3400)
            {
                Pump(5);
                IntPtr its = OwnedBy(dialog);
                if (its == IntPtr.Zero) continue;
                Native.RECT place = Native.RectOf(its);
                if (!places.Exists(p => p.Same(place))) places.Add(place);
            }
            Native.RECT whole = PreviewElsewhere(app, dialog, MadeUpDialog.ImageSize());
            Check(places.Count > 0 && places[places.Count - 1].Same(whole) && places.TrueForAll(p => TargetRegistry.Inside(p, whole, 0)),
                  "nor is a part of one that has come back onto the screen, before it has been painted",
                  "its preview at " + whole + ", covered at " + string.Join(", then ", places.ConvertAll(p => p.ToString()).ToArray()));
        }
        finally
        {
            try { if (!other.HasExited) { other.Kill(); other.WaitForExit(3000); } } catch { }
        }
        Pump(600);
    }

    /// <summary>
    /// An application that is busy takes no message for a while. Nobody else is to wait
    /// for it: not another application, not the tray menu, and above all, not the
    /// overlay of a dialog that closes in the meantime. All of them did, as long as the
    /// owner links tied their input queues together.
    /// </summary>
    static void BusyPrograms(SyntheticApp app)
    {
        IntPtr dialog;
        Process other = Elsewhere(out dialog);
        try
        {
            Native.RECT r;
            using (var d = new StandInDialog(app.Frame, MadeUpDialog.Blur(), 50, Picture.Manga(400, 400), 260, 200))
            {
                d.Show();
                double t = Until(() => On(d) != IntPtr.Zero && OwnedBy(dialog) != IntPtr.Zero, 6000);
                Check(t >= 0, "precondition: the dialogs of two applications are covered", t < 0 ? AllRects() : null);
                if (t < 0) return;
                ClickBeside(dialog);                                   // the other one is in front
                Pump(400);
                PostMessageW(dialog, HarnessNative.WM_HANG, new IntPtr(3000), IntPtr.Zero);
                Pump(200);
                int clicks = d.Clicks;
                var sw = Stopwatch.StartNew();
                Click(d.Preview.Left + 60, d.Preview.Top + 60);
                t = Until(() => d.Clicks > clicks, 5000);
                Check(t >= 0 && t <= 500, "while one application is busy, a click into another one arrives at once", t < 0 ? "never" : Ms(t));
                Pump((int)Math.Max(0, 3200 - sw.ElapsedMilliseconds));

                // Busy once more, because a click that was late has used up the first time.
                // In front as well: that is the one Windows waits for when a menu opens.
                ClickBeside(dialog);
                Pump(400);
                PostMessageW(dialog, HarnessNative.WM_HANG, new IntPtr(3000), IntPtr.Zero);
                Pump(200);
                ClickTrayIcon();
                sw.Restart();
                Pump(400);
                r = d.Preview;
                d.Dispose();
                t = Until(() => On(r) == IntPtr.Zero, 5000);
                Check(t >= 0 && t <= 150, "with the tray menu open, a dialog that closes takes its overlay along at once",
                      t < 0 ? "not within 5 s" : Ms(t));
                Until(() => OpenMenu() != IntPtr.Zero, 5000);
                Check(OpenMenu() != IntPtr.Zero && sw.ElapsedMilliseconds <= 1000, "and that menu does open",
                      sw.ElapsedMilliseconds <= 1000 ? null : "after " + Ms(sw.ElapsedMilliseconds));
                CloseTrayMenu();
            }
            Pump(3000);

            // The same with one application, which closes its own dialog while it is busy.
            if (OwnedBy(dialog) == IntPtr.Zero) { Check(false, "precondition: the dialog of the other one is still covered", null); return; }
            r = Native.RectOf(OwnedBy(dialog));
            ClickBeside(dialog);
            Pump(400);
            PostMessageW(dialog, HarnessNative.WM_BUSY, new IntPtr(1200), new IntPtr(3000));
            Pump(300);
            ClickTrayIcon();
            Until(() => !Native.IsWindowVisible(dialog), 4000);
            double gone = Until(() => On(r) == IntPtr.Zero, 5000);
            Check(gone >= 0 && gone <= 150, "and so does a dialog that the busy application closes itself", gone < 0 ? "not within 5 s" : Ms(gone));
            CloseTrayMenu();
        }
        finally
        {
            try { if (!other.HasExited) { other.Kill(); other.WaitForExit(3000); } } catch { }
        }
        Pump(600);
    }

    static Form RedWindow(int x, int y, int w, int h)
    {
        return new Form
        {
            FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, ShowInTaskbar = false, TopMost = true,
            BackColor = Color.Red, Bounds = new Rectangle(x, y, w, h),
        };
    }

    /// <summary>On the dialog, but beside its preview and its controls.</summary>
    static void ClickBeside(IntPtr dialog)
    {
        Native.RECT c = Native.ClientRectOnScreen(dialog);
        Click(c.Right - 8, c.Bottom - 6);
    }

    /// <summary>Audit.exe --stand-in [MODE]: a frame with an open dialog, until somebody ends
    /// the process. With a mode, the dialog has a size of its own, or it would be covered from
    /// memory. "late" paints it after 3.5 s, "early" says at once that it has painted it and
    /// draws it 3.2 s later, and "away" is Image Size, and opens it with 200 pixels of
    /// it beyond the left edge of the screen.</summary>
    static int StandIn(string mode)
    {
        var app = new SyntheticApp("Harness elsewhere", mode == "early" ? new Rectangle(1040, 760, 420, 280) : new Rectangle(1040, 60, 800, 600), 1);
        Pump(200);
        var d = new StandInDialog(app.Frame, mode == "away" ? MadeUpDialog.ImageSize() : MadeUpDialog.Blur(), 50, Picture.Manga(700, 500), 1200, 160);
        Native.RECT c = Native.ClientRectOnScreen(d.Handle);
        switch (mode)
        {
            case "late": d.SetClient(c.W + 1, c.H + 1); d.ShowAndPaintLater(3500); break;
            case "early": d.SetClient(c.W + 3, c.H + 3); d.ShowAndDrawLater(3200); break;
            case "away": d.SetClient(c.W + 2, c.H + 2); d.MoveTo(Screen.PrimaryScreen.Bounds.Left - 200, 160); d.Show(); break;
            default: d.Show(); break;
        }
        Application.Run();
        return 0;
    }

    static Process Elsewhere(out IntPtr dialog, string mode = "")
    {
        Process p = Process.Start(new ProcessStartInfo(typeof(Audit).Assembly.Location, "--stand-in " + mode)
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

    /// <summary>
    /// The older filters and the Filter Gallery have other window classes, their controls are
    /// children of the dialog itself, and their preview is in a view with two scroll bars.
    /// In Color Range, a third of the controls are parked far below the dialog.
    /// </summary>
    static void OtherWindows(SyntheticApp app)
    {
        foreach (var layout in new[] { MadeUpDialog.Crystallize(), MadeUpDialog.Shear(), MadeUpDialog.FilterGallery(1100, 600), MadeUpDialog.ColorRange() })
        {
            Picture shown = Picture.Blank(1400, 1000);                 // a page with a black border, in any of these sizes
            Native.RECT box = MadeUpDialog.Scaled(layout.Preview, Native.DpiOf(app.Frame) / 96.0);
            for (int i = 0; i < 3; i++) shown.Outline(6 + i, 6 + i, box.W - 12 - 2 * i, box.H - 12 - 2 * i, 0);
            Native.RECT r;
            using (var d = new StandInDialog(app.Frame, layout, 50, shown, 200, 40))
            {
                d.Show();
                double t = Until(() => On(d) != IntPtr.Zero, 5000);
                Check(t >= 0 && t <= 1200, layout.Name + ", a window of the class " + Native.ClassOf(d.Handle) + ": covered exactly, and before long",
                      t < 0 ? "want " + d.Preview + ", have " + AllRects() : Ms(t));
                r = d.Preview;
                IntPtr ov = On(d);
                int clicks = d.Clicks;
                var on = new Watcher(() => ov != IntPtr.Zero && On(d) == ov && IsAbove(ov, d.Handle));
                Click(app.ClientRect.Left + 12, app.ClientRect.Top + 12);
                Click(r.Left + 40, r.Top + 60);
                d.Shows(Picture.Night(1400, 1000, 0));
                Pump(700, on);
                Check(on.Missed == 0 && d.Clicks == clicks + 1, "a click into it and another picture in it do not uncover it",
                      on + ", " + Wording.Count(d.Clicks - clicks, "click", "clicks"));
            }
            double gone = Until(() => On(r) == IntPtr.Zero, 2000);
            Check(gone >= 0 && gone <= 100, "and it takes its overlay along", gone < 0 ? AllRects() : Ms(gone));
            Pump(400);
        }
        ByItsPlace(app);
        StandardDialogs(app);
        OffTheScreen(app);
    }

    /// <summary>
    /// Every program has dialogs of the class #32770. Of those in Photoshop, the two with a
    /// preview are taken, and no other one: not an adjustment, which is built the same way,
    /// nor New Document, which is as large, and above all not the file dialog of Windows.
    /// </summary>
    static void StandardDialogs(SyntheticApp app)
    {
        bool small = Native.DpiOf(app.Frame) > 96;                     // at 150 %, the full size would not fit on the screen
        var colors = new List<int>();
        for (int i = 0; i < 256; i++) colors.Add(Picture.RareColor(i));
        foreach (var layout in new[] { small ? MadeUpDialog.SaveForWeb(860, 610, colors) : MadeUpDialog.SaveForWeb(1119, 842, colors),
                                       small ? MadeUpDialog.ExportAs(860, 610) : MadeUpDialog.ExportAs() })
        {
            Native.RECT r;
            using (var d = new StandInDialog(app.Frame, layout, 50, null, 120, 30))
            {
                Native.RECT p = d.Preview;
                d.Shows(layout.Name == "Export As" ? Picture.OnADarkArea(p.W, p.H, 0.9) : Picture.Manga(p.W, p.H));
                d.Show();
                // A line that touches the picture is covered with it, so by 3 pixels more at most,
                // times the scaling.
                int more = (int)Math.Ceiling(3 * Native.DpiOf(app.Frame) / 96.0);
                double t = Until(() => OwnedBy(d.Handle) != IntPtr.Zero, 5000);
                Pump(700);
                r = t < 0 ? new Native.RECT() : Native.RectOf(OwnedBy(d.Handle));
                Check(t >= 0 && t <= 1500 && Overlays().Count == 2 && TargetRegistry.Inside(p, r, 0) && TargetRegistry.Inside(r, p, more),
                      layout.Name + ", a standard dialog: its picture is covered, and nothing else in it", "want " + p + ", have " + AllRects() + ", " + Ms(t));
            }
            double gone = Until(() => On(r) == IntPtr.Zero, 2000);
            Check(gone >= 0 && gone <= 100, "and it takes its overlay along", gone < 0 ? AllRects() : Ms(gone));
            Pump(300);
        }
        using (var d = new StandInDialog(app.Frame, MadeUpDialog.CurvesOf2027(), 50, Picture.Manga(500, 500), 180, 110))
        {
            d.Show();
            var none = new Watcher(() => Overlays().Count == 1);
            Pump(1500, none);
            Check(none.Missed == 0, "an adjustment that is built the same way is left alone", none.ToString());
        }
        Pump(300);
        foreach (bool fields in new[] { true, false })
        {
            // Of a size that none of the others has, by which the report is asked for it.
            MadeUpDialog layout = small ? MadeUpDialog.NewDocument(850, 604, fields) : MadeUpDialog.NewDocument(1080, 690, fields);
            using (var d = new StandInDialog(app.Frame, layout, 50, null, 120, 30))
            {
                Native.RECT p = d.Preview, c = Native.ClientRectOnScreen(d.Handle);
                d.Shows(Picture.Photo(p.W, p.H));
                d.Show();
                var none = new Watcher(() => Overlays().Count == 1);
                Pump(3000, none);
                string all = Report(), unknown = Line(all, "Harness #32770 with a title bar");
                Check(none.Missed == 0 && unknown.Contains("not a dialog this build knows") && !all.Contains("Harness #32770 " + c.W + "x" + c.H),
                      layout.Name + ", which is large as well: left alone, and never looked at", none + ", " + unknown);
            }
            Pump(300);
        }
        using (var d = new StandInDialog(app.Frame, small ? MadeUpDialog.SaveForWeb(860, 610, colors) : MadeUpDialog.SaveForWeb(1119, 842, colors), 50, null, 120, 30))
        {
            Native.RECT p = d.Preview;
            d.Shows(Picture.Manga(p.W, p.H));
            d.ShowControl("Edit", false, 8);                           // the zoom
            d.Show();
            var none = new Watcher(() => Overlays().Count == 1);
            Pump(1500, none);
            d.ShowControl("Edit", true, 8);
            double t = Until(() => OwnedBy(d.Handle) != IntPtr.Zero, 3000);
            Check(none.Missed == 0 && t >= 0, "Save for Web is not known by a zoom that cannot be seen yet, and is once it can", none + ", then " + Ms(t));
            Pump(700);
            for (int i = 0; i < 9; i++) d.ShowControl("Edit", false, i);
            var stays = new Watcher(() => Overlays().Count == 2);
            Pump(1500, stays);
            Check(stays.Missed == 0, "from then on, it stays covered when its fields go before it does, as when it closes", stays.ToString());
        }
        Pump(300);

        // A real one, with everything Windows puts into it.
        string folder = Path.Combine(_sandbox, "pictures");
        Directory.CreateDirectory(folder);
        for (int i = 0; i < 6; i++) using (var b = new Bitmap(400, 500)) { using (var g = Graphics.FromImage(b)) g.Clear(Color.White); b.Save(Path.Combine(folder, "page " + i + ".png")); }
        var opener = new System.Threading.Thread(delegate()
        {
            using (var files = new OpenFileDialog { InitialDirectory = folder, Filter = "PNG|*.png" }) files.ShowDialog();
        });
        opener.SetApartmentState(System.Threading.ApartmentState.STA);
        opener.Start();
        IntPtr dialog = IntPtr.Zero;
        double open = Until(delegate { dialog = FileDialog(); return dialog != IntPtr.Zero; }, 15000);
        if (open >= 0) Native.SetWindowPos(dialog, IntPtr.Zero, 100, 60, Math.Min(1300, Screen.PrimaryScreen.Bounds.Width - 150), Math.Min(950, Screen.PrimaryScreen.Bounds.Height - 130), Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
        var left = new Watcher(() => Overlays().Count == 1);
        Pump(2500, left);
        Native.RECT f = Native.RectOf(dialog);
        uint style = (uint)Native.GetWindowLongPtrW(dialog, Native.GWL_STYLE).ToInt64();
        Check(open >= 0 && f.W >= 900 && f.H >= 700 && (style & Native.WS_THICKFRAME) != 0, "precondition: a file dialog of Windows is open, large, and can be resized",
              Native.ClassOf(dialog) + " " + f);
        Check(left.Missed == 0, "it is left alone", left.ToString());
        string report = Report(), known = Line(report, "Harness #32770 with a title bar");
        Native.RECT inner = Native.ClientRectOnScreen(dialog);
        Check(known.Contains("not a dialog this build knows") && !report.Contains("Harness #32770 " + inner.W + "x" + inner.H), "and never looked at", known);
        PostMessageW(dialog, HarnessNative.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
        Until(() => !opener.IsAlive, 5000);
        Pump(300);
    }

    static IntPtr FileDialog()
    {
        IntPtr found = IntPtr.Zero;
        uint mine = (uint)Process.GetCurrentProcess().Id;
        Native.EnumWindows((h, lp) =>
        {
            uint pid; Native.GetWindowThreadProcessId(h, out pid);
            if (pid == mine && Native.IsWindowVisible(h) && Native.ClassOf(h) == MadeUpDialog.StandardDialog) found = h;
            return found == IntPtr.Zero;
        }, IntPtr.Zero);
        return found;
    }

    /// <summary>
    /// The picture in Liquify is in a window that the graphics card draws. That is not looked
    /// at, so there is nothing to wait for: it is covered by its place.
    /// </summary>
    static void ByItsPlace(SyntheticApp app)
    {
        Times covered = new Times(), closed = new Times(), sizes = new Times(), blinks = new Times();
        double hidden = -1, back = -1;
        for (int i = 0; i < 6; i++)
        {
            Native.RECT r;
            using (var d = new StandInDialog(app.Frame, MadeUpDialog.Liquify(1120 + 2 * i, 560), 50, null, 40, 60))
            {
                d.Show();
                covered.Add(Until(() => On(d) != IntPtr.Zero, 3000));
                IntPtr ov = On(d);
                if (i == 0)
                {
                    Check(Native.GetWindow(ov, Native.GW_OWNER) == d.Handle && IsAbove(ov, d.Handle),
                          "the overlay on the picture in Liquify belongs to the dialog and is above it", null);
                    Native.RECT c = Native.ClientRectOnScreen(d.Handle);
                    for (int n = 1; n <= 10; n++)
                    {
                        d.SetClient(c.W + 12 * n, c.H + 7 * n);
                        sizes.Add(Until(() => On(d) == ov, 1000));
                        Pump(60);
                    }
                    r = d.Preview;
                    d.ShowControl("Liquify_D3D12Window", false);
                    hidden = Until(() => On(r) == IntPtr.Zero, 2000);
                    Pump(700);                       // nor is its place read while that window is hidden
                    d.ShowControl("Liquify_D3D12Window", true);
                    back = Until(() => On(r) != IntPtr.Zero, 2000);
                    Pump(100);
                    for (int n = 0; n < 8; n++)
                    {
                        d.ShowControl("Liquify_D3D12Window", false);
                        Pump(5);
                        d.ShowControl("Liquify_D3D12Window", true);
                        double bare = 0;             // when it was last seen without its overlay
                        var sw = Stopwatch.StartNew();
                        while (sw.ElapsedMilliseconds < 350) { Pump(1); if (On(r) == IntPtr.Zero) bare = sw.Elapsed.TotalMilliseconds; }
                        blinks.Add(bare);
                    }
                    _liquify = Native.ClientRectOnScreen(d.Handle);
                }
                r = d.Preview;
            }
            closed.Add(Until(() => On(r) == IntPtr.Zero, 2000));
            Pump(350);
        }
        Check(covered.AtOnce, "that picture is covered exactly, by its place and at once", covered.ToString());
        Check(sizes.AtOnce, "when the dialog is resized, the overlay follows at once", "10 steps, " + sizes);
        Check(hidden >= 0 && hidden <= 100 && back >= 0 && back <= 300, "it goes with that window, and comes back with it",
              hidden < 0 || back < 0 ? "never" : Ms(hidden) + " and " + Ms(back));
        Check(blinks.AtOnce, "gone for a few milliseconds only, it is covered again at once", "8 times, " + blinks);
        Check(closed.AtOnce, "and with the dialog", closed.ToString());
        using (var d = new StandInDialog(app.Frame, MadeUpDialog.Liquify(1000, 520), 50, null, 40, 60))
        {
            d.Show();
            Until(() => On(d) != IntPtr.Zero, 3000);
            Pump(300);
            Native.RECT c = Native.ClientRectOnScreen(d.Handle);
            d.PauseAfterPicture = 8;
            Watcher moving = Meanwhile(() => HasOverlay(d.Handle), delegate
            {
                for (int n = 1; n <= 40; n++) { int more = 9 * (n <= 20 ? n : 40 - n); d.SetClient(c.W + more, c.H + more); Pump(12); }
            });
            Check(moving.Missed == 0 && On(d) != IntPtr.Zero, "nor is it uncovered while the scroll bars are a moment behind the picture", "40 steps, " + moving);
        }
        Pump(300);
    }

    static Native.RECT _liquify;

    /// <summary>A dialog that is dragged partly off the screen, and back. What is beyond the
    /// edge of the screen can read as black.</summary>
    static void OffTheScreen(SyntheticApp app)
    {
        Rectangle screen = Screen.PrimaryScreen.Bounds;
        using (var d = new StandInDialog(app.Frame, MadeUpDialog.ImageSize(), 50, Picture.Manga(1000, 1000), 300, 200))
        {
            d.Show();
            Until(() => On(d) != IntPtr.Zero, 5000);
            Pump(DialogCovers.FinalMs + 300);
            IntPtr ov = On(d);
            Native.RECT r = Native.RectOf(d.Handle);
            var on = new Watcher(() => ov != IntPtr.Zero && On(d) == ov);
            foreach (var to in new[] { new Point(300, screen.Bottom - r.H * 2 / 3), new Point(screen.Left - r.W / 4, 200), new Point(300, screen.Top - r.H / 4),
                                       new Point(screen.Right - r.W / 3, 200) })
            {
                d.MoveTo(to.X, to.Y);
                Until(() => On(d) == ov, 1000);
                Pump(1700, on);
            }
            d.MoveTo(300, 200);
            Until(() => On(d) == ov, 1000);
            Pump(1700, on);
            Check(on.Missed == 0, "dragged partly off the screen and back, a dialog keeps its cover as it is", on + "; now " + AllRects());
        }
        Pump(400);

        // One that opens there is covered as far as it can be seen. Opened again where all of it
        // can be, it is not: what was a part is not remembered.
        for (int i = 0; i < 2; i++)
            using (var d = new StandInDialog(app.Frame, MadeUpDialog.Blur(), 50, Picture.Manga(400, 400), 300, 200))
            {
                Native.RECT c = Native.ClientRectOnScreen(d.Handle);
                d.SetClient(c.W + 5, c.H + 7);       // a shape of its own
                if (i == 0) d.MoveTo(screen.Left - c.W / 4, 200);
                Native.RECT part = d.Preview;
                part.Left = Math.Max(part.Left, screen.Left);
                var right = new Watcher(() => OwnedBy(d.Handle) == IntPtr.Zero || On(part) != IntPtr.Zero);
                d.Show();
                double t = Until(() => On(part) != IntPtr.Zero, 5000, right);
                Pump(1000, right);
                Check(t >= 0 && right.Missed == 0, i == 0 ? "a dialog that opens partly off the screen is covered as far as it can be seen"
                                                          : "and opened again on it, all of its preview is covered, and never a part", t < 0 ? "want " + part + ", have " + AllRects() : right + ", " + Ms(t));
            }
        Pump(400);
    }

    // --------------------------------------------------- what is left alone

    static void OtherDialogs(SyntheticApp app)
    {
        foreach (bool bars in new[] { false, true })
            using (var d = new StandInDialog(app.Frame, MadeUpDialog.CameraRaw(bars), 50, Picture.Manga(1200, 800), 80, 70))
            {
                d.Show();
                var none = new Watcher(() => OwnedBy(d.Handle) == IntPtr.Zero);
                Pump(1500, none);
                Check(none.Missed == 0 && Covers(app.CanvasRect(0)), "Camera Raw is left alone" + (bars ? ", also if it had two scroll bars" : ""), none.ToString());
                _cameraRaw = Native.ClientRectOnScreen(d.Handle);
            }

        // The windows that Camera Raw is told by may not exist yet when it appears.
        var bare = new MadeUpDialog("a large filter without scroll bars", 900, 560, true, "Edit 700 40 90 16; Edit 700 80 90 16; Button 700 480 100 26; Button 700 516 100 26")
        { Class = "PSFilter_WindowClass", Preview = MadeUpDialog.Rect(20, 20, 600, 500) };
        using (var d = new StandInDialog(app.Frame, bare, 50, Picture.Manga(900, 750), 80, 70))
        {
            d.Show();
            var none = new Watcher(() => OwnedBy(d.Handle) == IntPtr.Zero);
            Pump(1500, none);
            Check(none.Missed == 0, "and so is a dialog of its class without scroll bars", none.ToString());
        }
        Pump(300);

        foreach (var layout in new[] { MadeUpDialog.ColorPicker(4, 0.6), MadeUpDialog.NewerColorPicker(249, 249, 4, 0.6), MadeUpDialog.LayerStyle(), MadeUpDialog.Curves() })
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
        using (var unknown = new StandInDialog(app.Frame, MadeUpDialog.OnlyControls(), 50, null, 1300, 500))
        {
            d.Show();
            Until(() => On(d) != IntPtr.Zero, 3000);
            // One without a title bar, as a dialog of a later version could be another.
            long style = Native.GetWindowLongPtrW(unknown.Handle, Native.GWL_STYLE).ToInt64();
            Native.SetWindowLongPtr(unknown.Handle, Native.GWL_STYLE, new IntPtr(style & ~(long)Native.WS_CAPTION));
            unknown.Show();
            Pump(800);                               // covered from memory; let it be looked at, too
            string report = Report();
            unknown.Hide();
            string left = Line(report, "not a dialog this build knows");
            Check(left.Contains(StandInDialog.DialogClass + " without a title bar"), "the report names a window that was not taken for a dialog", left);
            Check(report.Contains(" 1 on document views, 0 on the Navigator, 0 on page thumbnails, and 1 on previews in dialogs"),
                  "the report counts the document views and the previews apart", Line(report, "overlays in use"));
            Native.RECT c = Native.ClientRectOnScreen(d.Handle), r = d.Preview;
            string line = Line(report, (r.Left - c.Left) + "," + (r.Top - c.Top) + " " + r.W + "x" + r.H);
            Check(line.Contains("DIMMED"), "it says where the preview is and that it is dimmed", line);
            Check(report.Contains("like the field in the Color Picker") && report.Contains("a scroll bar at its edge"),
                  "and why other parts of dialogs are not", Line(report, "like the field in the Color Picker"));
            Check(report.Contains("left out: not known to be painted, a Liquify_D3D12Window"),
                  "what is left out of the picture of a dialog", Line(report, "left out"));
            string view = Line(report, "DIMMED by its place"), whole = Line(report, " " + _liquify.W + "x" + _liquify.H + ",");
            Check(view.Contains("Liquify_D3D12Window") && whole.Contains("never looked at"),
                  "that the picture in Liquify is dimmed by its place, without a look", view + "  /  " + whole);
            string raw = Line(report, " " + _cameraRaw.W + "x" + _cameraRaw.H + ",");
            Check(raw.Contains("never looked at") && report.Contains("Camera Raw, which is left alone on purpose"),
                  "and that Camera Raw is left alone", raw);
            Check(report.IndexOf(StandInDialog.Secret, StringComparison.OrdinalIgnoreCase) < 0,
                  "but no title and no text of a control is in it", null);
            foreach (string l in Section(report)) Say("      " + l);

            // Only the report can say that nothing is looked at while the program is
            // switched off.
            Shortcut();
            Until(() => Overlays().Count == 0, 3000);
            Pump(300);
            string looks = Line(Report(), "previews in dialogs  ");
            Pump(1500);
            string later = Line(Report(), "previews in dialogs  ");
            Check(looks == later && looks.Contains(" looks"), "switched off by hand, the program looks at no dialog", later);
            Shortcut();
            Until(() => On(d) != IntPtr.Zero && Covers(app.CanvasRect(0)), 3000);

            IntPtr menu = TrayMenu();
            if (menu != IntPtr.Zero) KeepRect(Native.RectOf(menu), "audit-tray-menu.png");
            Choose(menu, 8, VK_RIGHT, VK_RETURN);    // Also dim, counted from the bottom, and in there the first one
            double t = Until(() => On(d) == IntPtr.Zero, 3000);
            Check(t >= 0 && Covers(app.CanvasRect(0)), "switched off in the tray, the preview is uncovered and the page is not",
                  t < 0 ? AllRects() : Ms(t));
            Check(Saved("previews=0"), "and that is saved", null);
            Choose(TrayMenu(), 8, VK_RIGHT, VK_RETURN);
            t = Until(() => On(d) != IntPtr.Zero, 3000);
            Check(t >= 0 && Saved("previews=1"), "switched on again, it is covered, and that is saved", t < 0 ? AllRects() : Ms(t));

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

    /// <summary>
    /// Is anything of the picture left in the memory of the program once the dialog has
    /// closed? Neither the picture itself is to be there, nor what the search has written
    /// down about it.
    /// </summary>
    static void NothingKept(SyntheticApp app)
    {
        Traces left = new Traces(), mine = new Traces();
        foreach (Picture shown in new[] { Picture.Bars(1000, 1000), Picture.ManyColors(1000, 1000) })
        {
            int at;
            using (var d = new StandInDialog(app.Frame, MadeUpDialog.ImageSize(), 50, shown, 180, 150))
            {
                d.Show();
                Until(() => On(d) != IntPtr.Zero, 5000);
                Pump(1500);
                at = d.Preview.Left - Native.ClientRectOnScreen(d.Handle).Left;
            }
            Pump(700);
            left.LookIn(_nv, at);
            mine.LookIn(Process.GetCurrentProcess(), at);
            GC.KeepAlive(shown);
        }
        Check(mine.Colors > Picture.RareColors * 9 / 10 && left.None,
              "nothing of a picture is left in the memory of the program once its dialog has closed",
              left + ", while this process has " + mine.Colors + " of the colors");
    }

    // ------------------------------------------- Illustrator and InDesign

    /// <summary>
    /// The dialogs of Illustrator and InDesign: covered as soon as they open when their size is
    /// known, and let go when a look says that something else is there.
    /// </summary>
    static void KnownBySize()
    {
        foreach (string product in new[] { "illustrator", "indesign" })
        {
            bool ai = product == "illustrator";
            StopNv();
            File.WriteAllText(Path.Combine(_sandbox, "AbodeNightView.ini"), "schema=3\r\nhotkey.toggle=Ctrl+Alt+Shift+F11\r\n");
            using (var app = new SyntheticApp("Harness A", new Rectangle(60, 60, 1240, 800), 1))
            {
                _nv = Start("--on " + PreviewHarness.Replace(":photoshop", ":" + product) + _strength);
                _nvPid = (uint)_nv.Id;
                Func<int, int> scaled = v => (int)Math.Round(v * Native.DpiOf(app.Frame) / 96.0);
                Await(delegate(List<IntPtr> o) { return Covers(app.CanvasRect(0)); }, 15000);
                Click(app.ClientRect.Left + 12, app.ClientRect.Top + 12);
                Pump(1500);

                // --- as soon as they open ------------------------------------
                foreach (int theme in new[] { 83, 240 })
                {
                    var at = new Times();
                    int missed = 0, looks = 0, inside = 0, outside = 0;
                    string worst = "";
                    foreach (var layout in ai ? MadeUpDialog.OfIllustrator() : MadeUpDialog.OfInDesign())
                    {
                        // Larger than its place at any scaling, and the dialog nowhere near the taskbar.
                        Picture content = theme == 83 ? Picture.Manga(1200, 900) : Picture.Blank(1200, 900);
                        using (var d = new StandInDialog(app.Frame, layout, theme, content, 180, 10))
                        {
                            d.Show();
                            at.Add(Until(() => On(d) != IntPtr.Zero, 3000));
                            // Past the two seconds after which nobody asks for a proof any more.
                            var on = new Watcher(() => On(d) != IntPtr.Zero);
                            Pump(layout.Name == "Free Distort" ? 3000 : 700, on);
                            if (on.Missed > 0) worst += (worst == "" ? "" : ", ") + layout.Name;
                            missed += on.Missed; looks += on.Looks;
                            int a, b;
                            Compare(d, out a, out b);
                            inside = Math.Max(inside, a); outside = Math.Max(outside, b);
                            if (layout.Name == "Free Distort") Keep(d, "audit-free-distort-" + theme + ".png");
                        }
                    }
                    Check(at.AtOnce, (ai ? "Illustrator" : "InDesign") + ", interface " + theme + ": every known preview is covered as soon as its dialog opens, the first time as well", at.ToString());
                    Check(missed == 0, "and stays covered when it has been looked at", missed + " of " + looks + " looks" + (worst == "" ? "" : ": " + worst));
                    Check(inside <= 2 && outside <= 1, "on the screen, it is dimmed and the rest of the dialog is not", "at most " + inside + " levels off inside, " + outside + " outside");
                }

                // --- with a message open over it -----------------------------
                if (ai)
                    using (var d = new StandInDialog(app.Frame, MadeUpDialog.Calligraphic(), 83, Picture.Manga(1200, 900), 180, 10))
                    {
                        d.Show();
                        double t = Until(() => On(d) != IntPtr.Zero, 3000);
                        Pump(1500);
                        var without = new Picture(d.Face.W, d.Face.H, 0);
                        Array.Copy(d.Face.Px, without.Px, without.Px.Length);
                        Native.RECT c = Native.ClientRectOnScreen(d.Handle), tip = d.Also;
                        without.Fill(tip.Left - c.Left, tip.Top - c.Top, tip.W, tip.H, Picture.Gray(83));
                        var on = new Watcher(() => On(d) != IntPtr.Zero);
                        HarnessNative.EnableWindow(d.Handle, false);
                        d.ShowsInstead(without);
                        Pump(3500, on);
                        HarnessNative.EnableWindow(d.Handle, true);
                        d.ShowsInstead(null);
                        Pump(900, on);
                        Check(t >= 0 && on.Missed == 0, "a dialog that is disabled, because a message is open over it, keeps both covers, although Illustrator leaves out the tip of the brush then", on.ToString());
                    }

                // --- something else in that place ----------------------------
                foreach (var layout in MadeUpDialog.OfAKnownSizeByChance())
                {
                    if (layout.H == 310 != ai) continue;                 // the size of Free Distort, or of Place PDF
                    using (var d = new StandInDialog(app.Frame, layout, 83, null, 180, 110))
                    {
                        d.Show();
                        double last = LastSeenOn(d, 3000);
                        Check(last <= 400, "another dialog of the same size, with " + layout.Name + ", is let go at once", last < 0 ? "never covered" : "covered until " + Ms(last));
                    }
                }

                // --- in another language -------------------------------------
                foreach (int theme in new[] { 83, 240 })
                {
                    // Of another size each time, because a dialog that has been seen is remembered.
                    MadeUpDialog other = (ai ? MadeUpDialog.FreeDistort() : MadeUpDialog.PlacePdf()).InAnotherLanguage(theme == 83 ? 60 : 72, 24);
                    using (var d = new StandInDialog(app.Frame, other, theme, Picture.Manga(1200, 900), 180, 110))
                    {
                        d.Show();
                        double t = Until(() => On(d) != IntPtr.Zero, 5000);
                        var on = new Watcher(() => On(d) != IntPtr.Zero);
                        Pump(800, on);
                        Check(t >= 0 && t <= 1500 && on.Missed == 0, "in a wider dialog, as in another language, the preview is found by its own size, interface " + theme,
                              t < 0 ? "want " + d.Preview + ", have " + AllRects() : "after " + Ms(t));
                    }
                }
                using (var d = new StandInDialog(app.Frame, MadeUpDialog.StrokeStyles(), 83, null, 180, 110))
                using (var templates = new StandInDialog(app.Frame, MadeUpDialog.NewDocument(1064, 651), 83, Picture.Photo(754, 605), 200, 130))
                {
                    d.Show();
                    var none = new Watcher(() => OwnedBy(d.Handle) == IntPtr.Zero && OwnedBy(templates.Handle) == IntPtr.Zero);
                    Pump(2800, none);
                    d.Hide();
                    templates.Show();
                    Pump(2800, none);
                    Check(none.Missed == 0, "a list that a search would take for a picture is left alone, and so is New Document", none.ToString());
                    string report = Report(), list = Line(report, "#32770 " + scaled(420) + "x" + scaled(369)), made = Line(report, "with a title bar, ");
                    Check(list.Contains(" look") && !list.Contains("never") && report.Contains("no preview of this size is known"),
                          "the report names the size and the class of a dialog that is not known, and why nothing in it is dimmed", list);
                    Check(!report.Contains("#32770 " + scaled(1064) + "x" + scaled(651)) && made.Contains("#32770"), "and New Document has never been looked at", made);
                }
                using (var same = new StandInDialog(app.Frame, MadeUpDialog.NewDocument(ai ? 551 : 753, ai ? 400 : 562, false), 83, Picture.Photo(900, 900), 200, 130))
                {
                    string before = Line(Report(), "previews in dialogs  ");
                    same.Show();
                    var none = new Watcher(() => OwnedBy(same.Handle) == IntPtr.Zero);
                    Pump(2800, none);
                    string after = Line(Report(), "previews in dialogs  ");
                    Check(none.Missed == 0 && before == after && before.Contains(" looks"), "nor when it has the size of a dialog with a preview", after);
                }

                if (ai) { SwitchedOffPreview(app); Growing(app); }
                else TurningPages(app);
            }
        }
        StopNv();
    }

    /// <summary>"Show Preview" is off: an outline with nothing in it.</summary>
    static void SwitchedOffPreview(SyntheticApp app)
    {
        MadeUpDialog layout = MadeUpDialog.PhotoshopImport();
        for (int i = 0; i < 2; i++)
            using (var d = new StandInDialog(app.Frame, layout, 83, null, 180, 110))
            {
                d.Show();
                if (i == 0)
                {
                    double last = LastSeenOn(d, 4000);
                    Check(last <= 2500, "with the preview switched off in the dialog, its place is not dimmed for long", "until " + Ms(last));
                    continue;
                }
                var never = new Watcher(() => OwnedBy(d.Handle) == IntPtr.Zero);
                Pump(2800, never);
                Check(never.Missed == 0, "and not at all the next time", never.ToString());
                d.Shows(Picture.Manga(1200, 900));
                double on = Until(() => On(d) != IntPtr.Zero, 4000);
                Check(on >= 0, "switched on, it is covered", on < 0 ? AllRects() : "after " + Ms(on));
            }
    }

    static void Growing(SyntheticApp app)
    {
        using (var d = new StandInDialog(app.Frame, MadeUpDialog.MapArt(), 83, Picture.Manga(1800, 1400), 180, 110))
        {
            d.Show();
            Until(() => On(d) != IntPtr.Zero, 3000);
            Pump(400);
            // Not all of these steps can be told from another dialog by the size alone: at the first
            // one, this could still be the dialog as it opens, and at a quarter more in both
            // directions, it could be one at 125 %.
            Native.RECT c = Native.ClientRectOnScreen(d.Handle);
            var times = new Times();
            string wrong = null;
            foreach (int[] more in new[] { new[] { 2, 0 }, new[] { 12, 9 }, new[] { 60, 40 }, new[] { 90, 80 }, new[] { c.W / 4, c.H / 4 }, new[] { 170, 120 }, new[] { 190, 130 }, new[] { 60, 40 }, new[] { 3, 0 } })
            {
                d.SetClient(c.W + more[0], c.H + more[1]);
                double t = Until(() => On(d) != IntPtr.Zero, 1000);
                times.Add(t);
                if (t < 0) wrong = wrong ?? more[0] + " and " + more[1] + " pixels more: want " + d.Preview + ", have " + AllRects();
                Pump(more[0] == c.W / 4 ? 1500 : 100);
            }
            var on = new Watcher(() => On(d) != IntPtr.Zero);
            Pump(1500, on);
            Check(wrong == null && times.AtOnce && on.Missed == 0, "the preview in Map Art stays covered while the dialog is resized, and grows with it", wrong ?? "9 steps, " + times);
        }
    }

    /// <summary>Print Booklet: its first page has text fields where the second one has the preview. When
    /// it closes, they are gone before it is.</summary>
    static void TurningPages(SyntheticApp app)
    {
        MadeUpDialog first = MadeUpDialog.Booklet(false);
        int dark = 0, looks = 0;
        for (int i = 0; i < 4; i++)
            using (var d = new StandInDialog(app.Frame, first, 83, null, 180, 110))
            {
                d.Show();
                var none = new Watcher(() => OwnedBy(d.Handle) == IntPtr.Zero);
                Pump(300);
                Pump(i == 0 ? 2500 : 300, none);
                for (int j = 0; j < first.Controls.Count; j++) d.ShowControl("Edit", false, j);
                Pump(400, none);
                d.Hide();
                dark += none.Missed; looks += none.Looks;
            }
        Check(dark == 0, "a page of a dialog with text fields in the place of the preview is not dimmed, nor when they go before the dialog does", dark + " of " + looks);
        using (var d = new StandInDialog(app.Frame, first, 83, null, 180, 110))
        {
            d.Show();
            Pump(500);
            for (int j = 0; j < first.Controls.Count; j++) d.ShowControl("Edit", false, j);
            d.Shows(Picture.Manga(1200, 900));
            double t = Until(() => On(d) != IntPtr.Zero, 4000);
            Check(t >= 0 && t <= 2500, "on the page with the preview, it is covered", t < 0 ? "want " + d.Preview + ", have " + AllRects() : "after " + Ms(t));

            // On to the last page, and back. No window changes with that.
            Pump(2600);
            Times away = new Times(), back = new Times();
            foreach (var page in new[] { MadeUpDialog.BookletSummary(), WithAList(), MadeUpDialog.BookletSummary() })
            {
                d.TurnTo(page, null);
                double last = LastSeenOn(d, 4000);
                away.Add(last < 0 ? 0 : last);
                d.TurnTo(first, Picture.Manga(1200, 900));
                back.Add(Until(() => On(d) != IntPtr.Zero, 4000));
                Pump(2600);
            }
            Check(away.Within(1100), "on the last page, and on one with a list in that place, it is let go within about a second", "3 times, " + away);
            Check(back.Within(1100), "and back on the page with the preview, it is covered again as soon as that", "3 times, " + back);

            // Its size is all that it was known by.
            Native.RECT c = Native.ClientRectOnScreen(d.Handle);
            d.SetClient(c.W + 90, c.H + 40);
            t = Until(() => OwnedBy(d.Handle) == IntPtr.Zero, 3000);
            Check(t >= 0 && t <= 100, "and with another size, it is let go until it has been found", t < 0 ? AllRects() : Ms(t));
        }
    }

    /// <summary>Acrobat, where everything is a window: its dialogs are not looked at, and the
    /// switch for the small pages is in the tray.</summary>
    static void InAcrobat()
    {
        StopNv();
        File.WriteAllText(Path.Combine(_sandbox, "AbodeNightView.ini"), "schema=3\r\n");
        using (var app = new StandInAcrobat(new Rectangle(60, 60, 1240, 760)))
        {
            _nv = Start("--on --products=none --adapter=harness:Harness:Audit:" + StandInAcrobat.FrameClass + ":acrobat --previews=on --strength=" + _strength);
            _nvPid = (uint)_nv.Id;
            Until(() => Covers(app.Page), 15000);
            using (var d = new StandInDialog(app.Frame, MadeUpDialog.OfAcrobat()[0], 240, null, 180, 90))
            {
                d.Show();
                double t = Until(() => Covers(d.ControlAt(0)), 3000);
                Pump(3000);
                string report = Report(), line = Line(report, "; never looked at");
                Check(t >= 0 && line.Contains("#32770") && report.Contains("its previews are windows, so there is nothing to look for") && Line(report, "previews in dialogs  ").Contains(" 0 looks"),
                      "a preview of Acrobat is dimmed by its place, and the dialog is not looked at", line);
            }
            Until(() => Overlays().Count == 1, 3000);
            foreach (bool on in new[] { true, false })
            {
                Choose(TrayMenu(), 8, VK_RIGHT, VK_DOWN, VK_DOWN, VK_RETURN);
                double t = Until(() => Covers(app.Small) == on && Overlays().Count == (on ? 2 : 1), 3000);
                Check(t >= 0 && Covers(app.Page) && Saved("thumbnails=" + (on ? 1 : 0)), "page thumbnails, " + (on ? "ticked in the tray, are dimmed" : "no longer ticked, are not") + ", and that is saved", t < 0 ? AllRects() : Ms(t));
                if (on) Check(Report().Contains(" 1 on document views, 0 on the Navigator, 1 on page thumbnails, and 0 on previews in dialogs"), "the report counts them apart", null);
            }
        }
        StopNv();
        Pump(300);
    }

    /// <summary>A page of Print Booklet that does not exist: a list fills the place of the
    /// preview but for its lowest part.</summary>
    static MadeUpDialog WithAList()
    { return MadeUpDialog.Drawing("Print Booklet with a list", 753, 562, "", default(Native.RECT), MadeUpDialog.Rect(180, 52, 558, 290)); }

    /// <summary>When something was last seen on this dialog, from now on: in ms, or -1 for
    /// never.</summary>
    static double LastSeenOn(StandInDialog d, int ms)
    {
        double last = -1;
        var time = Stopwatch.StartNew();
        while (time.Elapsed.TotalMilliseconds < ms)
        {
            if (OwnedBy(d.Handle) != IntPtr.Zero) last = time.Elapsed.TotalMilliseconds;
            Application.DoEvents();
            System.Threading.Thread.Sleep(1);
        }
        return last;
    }

    static void SwitchedOff()
    {
        SwitchedOff("previews=off in the settings", "previews=off\r\n", "");
        SwitchedOff("--previews=OFF, and on in the settings", "previews=on\r\n", "--previews=OFF ");
        SwitchedOff("--previews=sure, and on in the settings", "previews=on\r\n", "--previews=sure ");
    }

    static void SwitchedOff(string how, string settings, string argument)
    {
        StopNv();
        File.WriteAllText(Path.Combine(_sandbox, "AbodeNightView.ini"), "schema=3\r\n" + settings);
        using (var app = new SyntheticApp("Harness A", new Rectangle(60, 60, 940, 720), 1))
        {
            _nv = Start("--on " + argument + AsItComes + _strength);
            _nvPid = (uint)_nv.Id;
            Await(delegate(List<IntPtr> o) { return Covers(app.CanvasRect(0)); }, 15000);
            // In front, or the overlay on the page would lie over the dialog.
            Click(app.ClientRect.Left + 12, app.ClientRect.Top + 12);
            Pump(300);
            using (var d = new StandInDialog(app.Frame, MadeUpDialog.ImageSize(), 50, Picture.Manga(1000, 1000), 180, 150))
            {
                d.Show();
                var none = new Watcher(() => OwnedBy(d.Handle) == IntPtr.Zero);
                Pump(1500, none);
                int inside, outside;
                Compare(d, out inside, out outside, 1);
                Check(none.Missed == 0 && inside <= 1 && outside <= 1, "with " + how + ", nothing in a dialog is covered",
                      none + ", and on the screen at most " + Math.Max(inside, outside) + " levels off");
                if (inside > 1 || outside > 1) Keep(d, "audit-preview-left.png");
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

    /// <summary>Is this line in the settings file, or in a moment? It is written after the
    /// switch has taken effect.</summary>
    static bool Saved(string line)
    {
        return Until(delegate
        {
            try { return File.ReadAllText(Path.Combine(_sandbox, "AbodeNightView.ini")).Contains(line); }
            catch (IOException) { return false; }
        }, 2000) >= 0;
    }

    /// <summary>Open the tray menu, and wait until it is there. Another window that comes to
    /// the front at the same moment closes it again.</summary>
    static IntPtr TrayMenu()
    {
        for (int i = 0; i < 3; i++)
        {
            ClickTrayIcon();
            Until(() => OpenMenu() != IntPtr.Zero, 4000);
            Pump(400);
            if (OpenMenu() != IntPtr.Zero) break;
        }
        return OpenMenu();
    }

    static IntPtr OpenMenu()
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
    }

    static void CloseTrayMenu()
    {
        IntPtr menu = OpenMenu();
        if (menu != IntPtr.Zero) PostMessageW(menu, 0x0100, new IntPtr(VK_ESCAPE), new IntPtr(1));
        Until(() => OpenMenu() == IntPtr.Zero, 2000);
        Pump(200);
    }

    /// <summary>What a right click on the icon does.</summary>
    static void ClickTrayIcon()
    {
        SetCursorPos(Screen.PrimaryScreen.Bounds.Width - 200, Screen.PrimaryScreen.Bounds.Height - 60);
        Native.EnumWindows((h, lp) =>
        {
            uint pid; Native.GetWindowThreadProcessId(h, out pid);
            if (pid == _nvPid && !Native.IsWindowVisible(h) && Native.ClassOf(h).StartsWith("WindowsForms10.Window.0."))
                PostMessageW(h, 0x800, IntPtr.Zero, new IntPtr(0x205));      // NotifyIcon's message, right button up
            return true;
        }, IntPtr.Zero);
    }

    const int VK_RETURN = 0x0D, VK_ESCAPE = 0x1B, VK_UP = 0x26, VK_RIGHT = 0x27, VK_DOWN = 0x28;

    /// <summary>Press the arrow key up that many times, and then these keys, or Enter
    /// if there are none.</summary>
    static void Choose(IntPtr menu, int up, params int[] then)
    {
        if (menu == IntPtr.Zero) { Check(false, "the tray menu opens", null); return; }
        Press(menu, up, then.Length == 0 ? new[] { VK_RETURN } : then);
    }

    static void Press(IntPtr menu, int up, params int[] then)
    {
        var keys = new List<int>();
        for (int i = 0; i < up; i++) keys.Add(VK_UP);
        keys.AddRange(then);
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
    /// window events, it takes a few. Without them, it would be 125 on average on a
    /// document view, where a timer of 250 ms is the safety net, but only 15 on a
    /// dialog, which has a faster one, so that these checks do not tell whether the
    /// event about a dialog has arrived. The median, because a machine that is busy
    /// with something else can be late once.
    /// </summary>
    sealed class Times
    {
        readonly List<double> _ms = new List<double>();
        int _never;
        public void Add(double ms) { if (ms < 0) _never++; else _ms.Add(ms); _ms.Sort(); }
        double Median { get { return _ms.Count == 0 ? double.MaxValue : _ms[_ms.Count / 2]; } }
        public bool AtOnce { get { return Median <= 40 && Within(300); } }
        public bool Within(double ms) { return _never == 0 && _ms[_ms.Count - 1] <= ms; }
        public override string ToString()
        {
            return (_never > 0 ? "NEVER in " + _never + " of " + (_never + _ms.Count) + "; " : "") +
                   (_ms.Count == 0 ? "" : "median " + Ms(Median) + ", at most " + Ms(_ms[_ms.Count - 1]));
        }
    }

    /// <summary>
    /// Look from a thread of its own for as long as this takes. What is done meanwhile is what an
    /// application does, and this thread is the application: it cannot see what is on the screen
    /// between two of its own steps.
    /// </summary>
    static Watcher Meanwhile(Func<bool> ok, Action act)
    {
        var seen = new Watcher(ok);
        using (var done = new System.Threading.ManualResetEvent(false))
        {
            var eye = new System.Threading.Thread(delegate() { while (!done.WaitOne(1)) seen.Look(); }) { IsBackground = true };
            eye.Start();
            try { act(); } finally { done.Set(); eye.Join(); }
        }
        return seen;
    }

    /// <summary>Does a window of another program, so an overlay, belong to this one? For that
    /// other thread, so nothing is asked that would wait for the first one, such as a
    /// title.</summary>
    static bool HasOverlay(IntPtr owner)
    {
        uint mine = (uint)Process.GetCurrentProcess().Id;
        bool any = false;
        Native.EnumWindows((h, p) =>
        {
            uint pid; Native.GetWindowThreadProcessId(h, out pid);
            any = pid != mine && Native.IsWindowVisible(h) && Native.GetWindow(h, Native.GW_OWNER) == owner;
            return !any;
        }, IntPtr.Zero);
        return any;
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
    /// <summary>What is on its preview, if there is something on the second one as well where it has two.</summary>
    static IntPtr On(StandInDialog d) { return d.Also.IsEmpty || On(d.Also) != IntPtr.Zero ? On(d.Preview) : IntPtr.Zero; }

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
        Native.RECT c = Native.ClientRectOnScreen(d.Handle), r = d.Preview, also = d.Also;
        inside = outside = 0;
        int[] seen;
        using (Bitmap b = Photo(c)) seen = Pixels(b);
        for (int y = 0; y < c.H; y++)
            for (int x = 0; x < c.W; x++)
            {
                bool here = x + c.Left >= r.Left && x + c.Left < r.Right && y + c.Top >= r.Top && y + c.Top < r.Bottom ||
                            x + c.Left >= also.Left && x + c.Left < also.Right && y + c.Top >= also.Top && y + c.Top < also.Bottom;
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

/// <summary>
/// What there is of two pictures in the memory of a process: of the one with many rare
/// colors, how many of these; and of the one with bars, a map of what is black in it, one
/// byte for each pixel, and the places where the white bars of a row begin and end.
/// </summary>
internal sealed class Traces
{
    [DllImport("kernel32.dll")] static extern IntPtr VirtualQueryEx(IntPtr process, IntPtr at, out MemoryRegion region, IntPtr size);
    [DllImport("kernel32.dll")] static extern bool ReadProcessMemory(IntPtr process, IntPtr at, byte[] to, IntPtr size, out IntPtr read);

    [StructLayout(LayoutKind.Sequential)]
    struct MemoryRegion
    { public IntPtr Base, Allocation; public uint AllocationProtect, Partition; public IntPtr Size; public uint State, Protect, Type, Unused; }

    /// <summary>Different colors, and rows of the bars.</summary>
    public int Colors, Maps, Stretches;

    /// <summary>A few of the colors are always there, by chance.</summary>
    public bool None { get { return Colors < Picture.RareColors / 20 && Maps == 0 && Stretches == 0; } }

    public override string ToString()
    {
        return Colors + " of " + Picture.RareColors + " colors, " + Wording.Count(Maps, "row", "rows") + " of a map, " +
               Wording.Count(Stretches, "row", "rows") + " of stretches";
    }

    const int Piece = 1 << 20, Longest = 1 << 12;
    readonly byte[] _bytes = new byte[Piece + Longest];
    readonly int[] _numbers = new int[(Piece + Longest) / 4];
    readonly bool[] _rare = new bool[1 << 24];                         // the colors that have not been found yet

    public Traces() { for (int i = 0; i < Picture.RareColors; i++) _rare[Picture.RareColor(i)] = true; }

    /// <param name="left">Where the picture begins in a row of the dialog.</param>
    public void LookIn(Process process, int left)
    {
        const int Committed = 0x1000, Guarded = 0x100, NoAccess = 1, Image = 0x1000000;
        MemoryRegion m;
        for (long at = 0; VirtualQueryEx(process.Handle, new IntPtr(at), out m, new IntPtr(Marshal.SizeOf(typeof(MemoryRegion)))) != IntPtr.Zero;
             at = m.Base.ToInt64() + m.Size.ToInt64())
        {
            if (m.State != Committed || (m.Protect & (Guarded | NoAccess)) != 0 || m.Type == Image) continue;
            for (long from = 0; from < m.Size.ToInt64(); from += Piece)
            {
                IntPtr read;
                long size = Math.Min(_bytes.Length, m.Size.ToInt64() - from);
                Array.Clear(_bytes, 0, _bytes.Length);
                if (!ReadProcessMemory(process.Handle, new IntPtr(m.Base.ToInt64() + from), _bytes, new IntPtr(size), out read)) continue;
                Buffer.BlockCopy(_bytes, 0, _numbers, 0, _bytes.Length);
                for (int i = 0; i < Piece / 4; i++)
                {
                    int n = _numbers[i], c = n & 0xFFFFFF;
                    if (_rare[c] && (n == c || n >> 24 == -1)) { _rare[c] = false; Colors++; }
                    if (n == left + Picture.BarWidths[0] && IsRowOfStretches(i, left)) Stretches++;
                }
                for (int i = 0; i < Piece; i++)
                    if (_bytes[i] <= 1 && _bytes[i + Picture.BarWidths[0]] == 1 - _bytes[i] && IsRowOfMap(i)) Maps++;
            }
        }
    }

    /// <summary>Is there one byte for each pixel here, of one value where it is black and
    /// of the other where it is white?</summary>
    bool IsRowOfMap(int at)
    {
        int black = _bytes[at];
        for (int bar = 0; bar < Picture.BarWidths.Length; bar++)
            for (int i = 0; i < Picture.BarWidths[bar]; i++) if (_bytes[at++] != (bar % 2 == 0 ? black : 1 - black)) return false;
        return true;
    }

    /// <summary>Are there both ends of one white bar after the other here, each time with
    /// the same numbers in between? As stretches in a row, or as boxes, where the top is
    /// between them.</summary>
    bool IsRowOfStretches(int at, int left)
    {
        for (int step = 2; step <= 12; step++)
        {
            bool all = true;
            int here = at, x = left + Picture.BarWidths[0];
            for (int bar = 1; bar < Picture.BarWidths.Length - 1 && all; bar += 2)
            {
                int end = x + Picture.BarWidths[bar];
                all = _numbers[here] == x && (_numbers[here + 1] == end || _numbers[here + 2] == end);
                here += step;
                x = end + Picture.BarWidths[bar + 1];
            }
            if (all) return true;
        }
        return false;
    }
}

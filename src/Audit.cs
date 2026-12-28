// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 Vixen420
//
// Abode Night View is free software: you may redistribute it and/or modify it
// under the terms of the GNU General Public License as published by the Free
// Software Foundation, either version 3 of the License, or (at your option) any
// later version. It comes with ABSOLUTELY NO WARRANTY. See the file LICENSE, or
// <https://www.gnu.org/licenses/>, for the full text.

// ============================================================================
//  Abode Night View - Audit: the mechanical half of the compatibility audit
// ----------------------------------------------------------------------------
//  Runs the overlay against a window this process owns and can therefore put
//  anywhere, at any size, on any monitor, on demand. That turns several things
//  that are normally "reasoned about" into measurements:
//
//    geometry     does the overlay land on the exact client rectangle, at
//                 every size and position tested, including a monitor whose
//                 desktop coordinates are negative, and a window straddling
//                 two monitors -- and how long does it take to catch up?
//    photometry   what is the real per-level transfer function? The target
//                 paints an exact step wedge, so one capture pair measures all
//                 six levels rather than inferring them from a mean.
//    renderer     the target is plain GDI with no Direct3D anywhere. If the
//                 dimming is identical over it and over InDesign's
//                 GPU-composited canvas, the overlay does not depend on the
//                 target's renderer.
//    ownership    an owned dialog over the target must sit ABOVE the overlay,
//                 which is the mechanism that keeps InDesign's menus and modal
//                 dialogs undimmed.
//    input        the overlay must never be what WindowFromPoint returns.
//    steadiness   a click, a refused owner link, a second window, and a view that
//                 is gone for a moment must not uncover the page, and the overlay
//                 on it must not stay above the application's own windows.
//    Floating     a document in a window of its own is covered like one in the
//                 application's window, and neither overlay lies on the other
//    Acrobat      small pages and the previews in dialogs are covered by the names and
//                 the styles of their windows
//    Navigator    the page in that panel is covered by its place, docked or as a
//                 flyout, and only while the panel is in front.
//    previews     the preview in a dialog is covered, stays so, and is uncovered
//                 the moment the dialog is gone (AuditPreviews.cs).
//
//  Not shipped. Development tree only.
//
//  Usage:  Audit.exe [--exe=path\AbodeNightView.exe] [--strength=55] [--out=dir]
//                    [--windows-only]   leave out what reads the screen or needs
//                                       the foreground, so that a desktop nobody
//                                       is looking at will do
//                    [--previews-only]  only the part about previews in dialogs
// ============================================================================

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

internal static partial class Audit
{
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Native.POINT p);
    [DllImport("kernel32.dll")] static extern IntPtr GetConsoleWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);

    static int _pass, _fail;
    static readonly List<string> _lines = new List<string>();

    static void Say(string s) { Console.WriteLine(s); _lines.Add(s); }

    static void Check(bool ok, string what, string detail)
    {
        Say("  [" + (ok ? "PASS" : "FAIL") + "] " + what + (detail == null ? "" : "  " + detail));
        if (ok) _pass++; else _fail++;
    }

    // ---------------------------------------------------------------- target

    static AuditTarget _form;
    static Process _nv;
    static string _outDir;
    static string _sandboxExe, _sandbox;
    static int _strength = 55;
    static bool _windowsOnly;

    /// <summary>Launch the private copy of the shipping binary with given arguments.</summary>
    /// <remarks>Always --portable. A scratch folder with no settings file would
    /// otherwise start from the per-user copy of the person running the audit,
    /// and every change the audit made would be written back into it.
    /// With --windows-only, it is also told to look at no dialog. On a desktop that
    /// is not shown, Windows may answer a look at a window with a picture of the one
    /// that is.</remarks>
    /// <param name="ofAcrobat">Whether it is only about Acrobat, where the program looks at no
    /// dialog.</param>
    static Process Start(string args, bool ofAcrobat = false)
    {
        return Process.Start(new ProcessStartInfo(_sandboxExe, args + (_windowsOnly && !ofAcrobat ? " --previews=off" : "") + " --portable")
        { UseShellExecute = false, WorkingDirectory = _sandbox });
    }

    static void StopNv()
    {
        try { if (_nv != null && !_nv.HasExited) { _nv.Kill(); _nv.WaitForExit(3000); } } catch { }
        _nv = null;
        for (int i = 0; i < 40 && Overlays().Count > 0; i++) Pump(50);
    }

    /// <summary>Every visible overlay window on the desktop, in z-order.</summary>
    static List<IntPtr> Overlays()
    {
        var l = new List<IntPtr>();
        Native.EnumWindows((h, p) =>
        {
            if (!Native.IsWindowVisible(h)) return true;
            if (Native.TitleOf(h) != "AbodeNV Overlay") return true;
            l.Add(h);
            return true;
        }, IntPtr.Zero);
        return l;
    }

    /// <summary>Wait until the overlay set matches a predicate, or give up.</summary>
    static bool Await(Func<List<IntPtr>, bool> ok, int ms)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < ms)
        {
            Pump(25);
            if (ok(Overlays())) return true;
        }
        return ok(Overlays());
    }

    [STAThread]
    static int Main(string[] argv)
    {
        Native.ApplyBestDpiAwareness();
        // Paths in this project contain non-ASCII characters; without this the
        // report prints them as mojibake in the console OEM codepage.
        try { Console.OutputEncoding = new System.Text.UTF8Encoding(false); } catch { }

        if (Array.IndexOf(argv, "--selftest") >= 0) return SelfTest.Run();
        if (Array.IndexOf(argv, "--stand-in") >= 0) return StandIn(argv[argv.Length - 1]);

        string exe = Path.Combine(
            Path.GetDirectoryName(typeof(Audit).Assembly.Location) ?? ".", "AbodeNightView.exe");
        int strength = 55;
        bool previewsOnly = false;
        _outDir = Path.GetDirectoryName(typeof(Audit).Assembly.Location) ?? ".";
        foreach (var a in argv)
        {
            if (a.StartsWith("--exe=")) exe = a.Substring(6);
            else if (a.StartsWith("--strength=")) strength = int.Parse(a.Substring(11));
            else if (a.StartsWith("--out=")) _outDir = a.Substring(6);
            else if (a == "--windows-only") _windowsOnly = true;
            else if (a == "--previews-only") previewsOnly = true;
        }
        _strength = strength;

        if (FindWindowEx(IntPtr.Zero, IntPtr.Zero, null, "AbodeNV Overlay") != IntPtr.Zero)
        {
            Console.WriteLine("An Abode Night View overlay is already running. Exit it first " +
                              "(through the tray icon's Exit item) so this audit drives its own copy.");
            return 2;
        }

        Application.EnableVisualStyles();
        _form = new AuditTarget("Abode NV audit target", new Rectangle(120, 120, 1200, 840));
        Pump(400);

        Say("Abode Night View - mechanical audit");
        Say("======================================");
        Say("  audit pid    " + Process.GetCurrentProcess().Id);
        Say("  target HWND  0x" + _form.Handle.ToInt64().ToString("X8"));
        Say("  strength     " + strength + "%   k = " +
            (1.0 - strength / 100.0).ToString("0.000", CultureInfo.InvariantCulture));
        Say("");

        try
        {
            // Phase 1 -- capture the undimmed wedge BEFORE the overlay exists.
            Native.RECT client = Native.ClientRectOnScreen(_form.Handle);
            string off = Path.Combine(_outDir, "audit-off.png");
            if (!_windowsOnly && !previewsOnly)
            {
                IntPtr blocker = CoveredBy(client, _form.Handle);
                if (blocker != IntPtr.Zero)
                    Say("  [WARN] " + Native.ClassOf(blocker) + " is covering the target; the wedge " +
                        "captures will be contaminated and Transfer.exe's fit will be meaningless.");
                Shot(client, off);
                Say("  wrote " + off + "  " + client);
            }

            // Phase 2 -- start Abode Night View against this window.
            //
            // From a private copy in a scratch folder, so it reads and writes its
            // own settings file and cannot disturb the one the user is living with.
            string sandbox = Path.Combine(Path.GetTempPath(), "abodenv-audit");
            Directory.CreateDirectory(sandbox);
            string exeCopy = Path.Combine(sandbox, "AbodeNightView.exe");
            File.Copy(exe, exeCopy, true);
            foreach (string junk in new[] { "AbodeNightView.ini", "AbodeNightView-verify.txt",
                                            "NightView.ini" })
            { try { File.Delete(Path.Combine(sandbox, junk)); } catch { } }
            _sandboxExe = exeCopy; _sandbox = sandbox;
            if (previewsOnly) { _form.Hide(); Previews(); return Finish(); }

            // --products=none FIRST, so none of the real Adobe applications the
            // person running this audit happens to have open gets an overlay, and
            // then one runtime adapter aimed at this process. Getting that order
            // wrong is not a small mistake: the run before this comment existed
            // dimmed the whole client area of every Adobe window on the machine
            // and then measured the wrong one.
            _nv = Start("--on --products=none --adapter=audit:Audit:Audit:NVAuditTarget " +
                        "--region=client --strength=" + strength + " --zmode=owned");
            _nvPid = _nv == null ? 0 : (uint)_nv.Id;

            IntPtr ov = IntPtr.Zero;
            for (int i = 0; i < 200 && ov == IntPtr.Zero; i++)
            {
                Pump(50);
                ov = FindWindowEx(IntPtr.Zero, IntPtr.Zero, null, "AbodeNV Overlay");
            }
            Check(ov != IntPtr.Zero, "overlay started and attached to a non-Adobe target",
                  ov == IntPtr.Zero ? "never appeared" : "0x" + ov.ToInt64().ToString("X8"));
            if (ov == IntPtr.Zero) return Finish();

            // Wait for the overlay to be ON the target, not merely to exist. The
            // window is created early in Abode Night View's startup and parked off-screen
            // until the first Sync(), so a fixed delay here photographed an
            // undimmed screen and "measured" a transfer function of exactly 1.0.
            var settle = Stopwatch.StartNew();
            bool placed = false;
            while (settle.Elapsed.TotalMilliseconds < 8000)
            {
                Pump(10);
                if (Native.IsWindowVisible(ov) && Native.RectOf(ov).Same(client)) { placed = true; break; }
            }
            Check(placed, "overlay reached the target rectangle before measuring",
                  settle.Elapsed.TotalMilliseconds.ToString("0", CultureInfo.InvariantCulture) + " ms");
            Pump(300);

            // Phase 3 -- photometry on the same rectangle.
            if (!_windowsOnly)
            {
                string on = Path.Combine(_outDir, "audit-on.png");
                IntPtr blocker2 = CoveredBy(client, _form.Handle);
                Shot(client, on);
                Say("  wrote " + on + "   overlay at " + Native.RectOf(ov) +
                    ", visible " + Native.IsWindowVisible(ov));
                Check(blocker2 == IntPtr.Zero,
                      "nothing else was covering the target while the wedge was photographed",
                      blocker2 == IntPtr.Zero ? "Transfer.exe can be run on these two captures"
                                              : Native.ClassOf(blocker2) + " was in the way");
                Say("");
            }

            Geometry(ov);
            Say("");
            if (!_windowsOnly)
            {
                Ownership(ov);
                Say("");
                InputTransparency(ov);
                Say("");
            }
            Lifecycle(ov);
            Say("");

            MultiTarget();
            Say("");
            Steadiness();
            Say("");
            ComingAndGoing();
            Say("");
            Navigator();
            Say("");
            Floating();
            Say("");
            OfAcrobat();
            Say("");
            AskingWindows();
            if (!_windowsOnly)
            {
                Say("");
                Previews();
            }
        }
        finally { }

        return Finish();
    }

    static int Finish()
    {
        try { if (_nv != null && !_nv.HasExited) { _nv.Kill(); _nv.WaitForExit(3000); } } catch { }
        try { if (_form != null) _form.Dispose(); } catch { }
        Say("");
        Say("  " + _pass + " passed, " + _fail + " failed.");
        try { File.WriteAllLines(Path.Combine(_outDir, "audit-report.txt"), _lines.ToArray()); } catch { }
        return _fail == 0 ? 0 : 1;
    }

    // -------------------------------------------------------------- geometry

    /// <summary>
    /// Move and resize the target through rectangles chosen to break any hidden
    /// assumption about resolution, origin, or monitor, and measure how closely
    /// and how quickly the overlay follows.
    /// </summary>
    static void Geometry(IntPtr ov)
    {
        Say("  Geometry tracking");
        Say("  ------------------------------------------------------------------");
        Say("    " + Pad("rectangle", 26) + Pad("monitor", 14) + Pad("settled", 9) + "error");

        var tests = new List<KeyValuePair<string, Rectangle>>();
        // A lambda, not a local function: the in-box csc for .NET Framework is a
        // C# 5 compiler and local functions are C# 7.
        Action<string, Rectangle> Add =
            (n, r) => tests.Add(new KeyValuePair<string, Rectangle>(n, r));

        foreach (Screen s in Screen.AllScreens)
        {
            Rectangle b = s.Bounds;
            Add("centered on " + s.DeviceName.Replace(@"\\.\", ""),
                new Rectangle(b.X + b.Width / 6, b.Y + b.Height / 6, b.Width * 2 / 3, b.Height * 2 / 3));
            Add("full " + s.DeviceName.Replace(@"\\.\", ""), b);
        }

        // Common panel resolutions, as window sizes, on the primary monitor.
        Rectangle p = Screen.PrimaryScreen.Bounds;
        Add("1280x720 window", new Rectangle(p.X + 40, p.Y + 40, 1280, 720));
        Add("1920x1080 window", new Rectangle(p.X, p.Y, Math.Min(1920, p.Width), Math.Min(1080, p.Height)));
        Add("2560x1440 window", new Rectangle(p.X, p.Y, Math.Min(2560, p.Width), Math.Min(1440, p.Height)));

        // The shapes that break naive code.
        Add("tiny", new Rectangle(p.X + 500, p.Y + 500, 160, 120));
        Add("wide and thin", new Rectangle(p.X, p.Y + 300, p.Width, 60));
        Add("tall and thin", new Rectangle(p.X + 300, p.Y, 90, p.Height));

        // Straddling a monitor edge, and off the top-left of the desktop.
        Screen[] all = Screen.AllScreens;
        for (int i = 0; i < all.Length; i++)
            for (int j = i + 1; j < all.Length; j++)
            {
                Rectangle a = all[i].Bounds, b2 = all[j].Bounds;
                if (a.Right == b2.Left || b2.Right == a.Left)
                {
                    int edge = a.Right == b2.Left ? a.Right : b2.Right;
                    int top = Math.Max(a.Top, b2.Top) + 100;
                    Add("straddling a vertical edge", new Rectangle(edge - 400, top, 800, 600));
                }
                if (a.Bottom == b2.Top || b2.Bottom == a.Top)
                {
                    int edge = a.Bottom == b2.Top ? a.Bottom : b2.Bottom;
                    int left = Math.Max(a.Left, b2.Left) + 100;
                    Add("straddling a horizontal edge", new Rectangle(left, edge - 300, 900, 600));
                }
            }

        int minX = Native.GetSystemMetrics(Native.SM_XVIRTUALSCREEN);
        int minY = Native.GetSystemMetrics(Native.SM_YVIRTUALSCREEN);
        Add("at the virtual-desktop origin", new Rectangle(minX, minY, 700, 500));
        if (minY < 0) Add("negative Y coordinates", new Rectangle(2600, minY + 20, 900, 1200));
        if (minX < 0) Add("negative X coordinates", new Rectangle(minX + 20, 200, 900, 700));

        // Back to something ordinary, twice, to prove repeated moves settle.
        Add("back to the start", new Rectangle(p.X + 120, p.Y + 120, 1200, 840));

        // One throwaway move first. The very first measurement after the overlay
        // process starts also pays for its tray icon, its hooks and its balloon,
        // and timing that as if it were steady-state tracking would be misleading.
        var warm = Stopwatch.StartNew();
        _form.Bounds = new Rectangle(p.X + 200, p.Y + 200, 900, 600);
        while (warm.Elapsed.TotalMilliseconds < 4000)
        {
            Pump(4);
            if (Native.RectOf(ov).Same(Native.ClientRectOnScreen(_form.Handle))) break;
        }
        Say("    (warm-up move settled in " +
            warm.Elapsed.TotalMilliseconds.ToString("0", CultureInfo.InvariantCulture) +
            " ms; startup cost, not tracking latency)");

        foreach (var t in tests)
        {
            _form.Bounds = t.Value;
            Pump(60);
            Native.RECT want = Native.ClientRectOnScreen(_form.Handle);

            var sw = Stopwatch.StartNew();
            Native.RECT got = new Native.RECT();
            bool okRect = false;
            while (sw.Elapsed.TotalMilliseconds < 2000)
            {
                Pump(4);
                got = Native.RectOf(ov);
                if (got.Same(want) && Native.IsWindowVisible(ov)) { okRect = true; break; }
            }
            double ms = sw.Elapsed.TotalMilliseconds;

            IntPtr mon = Native.MonitorFromWindow(_form.Handle, Native.MONITOR_DEFAULTTONEAREST);
            var mi = Native.MONITORINFOEX.Create();
            string dev = Native.GetMonitorInfoW(mon, ref mi)
                ? mi.szDevice.Replace(@"\\.\DISPLAY", "D") : "?";

            string err = okRect ? "exact" :
                string.Format(CultureInfo.InvariantCulture, "want {0} got {1}", want, got);
            Say("    " + Pad(t.Key, 26) + Pad(dev, 14) +
                Pad(okRect ? ms.ToString("0", CultureInfo.InvariantCulture) + " ms" : "-", 9) + err);
            if (!okRect) _fail++; else _pass++;
        }
        Say("    " + tests.Count + " rectangles tested.");
    }

    // ------------------------------------------------------------- ownership

    /// <summary>
    /// An owned window shown after the overlay must land above it. This is exactly
    /// the relationship InDesign's modal dialogs and floating panels have with the
    /// frame, and it is why owning the overlay does not bury them.
    /// </summary>
    static void Ownership(IntPtr ov)
    {
        Say("  Owned-window ordering (the mechanism that keeps dialogs undimmed)");
        Say("  ------------------------------------------------------------------");

        Check(IsAbove(ov, _form.Handle), "precondition: the overlay starts above its owner", null);

        // Regression test for the defect this audit found. Push the overlay below
        // the frame by hand -- which is what showing an owned window does as a side
        // effect -- and require Abode Night View to notice and repair it. Owned mode used
        // to hard-code "the z-order is fine", so this never recovered and the
        // dimming simply stopped with nothing to report it.
        // SWP_NOOWNERZORDER raises the frame WITHOUT bringing its owned windows
        // along, which is exactly the state Windows leaves behind when another
        // owned window is shown. Deterministic, unlike trying to push the overlay
        // down directly -- Windows sometimes clamps that back.
        //
        // Showing an owned window first is what makes this reliable. On its own the
        // raise sometimes leaves the overlay where it was and the test then passes
        // without ever having reproduced anything -- a regression test that cannot
        // fail is not a regression test. Both steps together are the exact sequence
        // a real application performs when it opens a floating panel.
        //
        // The target has to be FOREGROUND for the raise to take. A process that is
        // not in the foreground cannot move a window to the top of the z-order --
        // Windows silently clamps it -- and the run where that happened reported
        // "repaired in 174 ms" for a burial that never occurred.
        //
        // The burial has to be SAMPLED FAST. Repair is driven by the window event
        // the raise itself produces, so it can complete within a few milliseconds
        // -- and a run that waits 60 ms before looking sees a perfectly correct
        // z-order and reports "repaired" for a burial it never observed. Poll at
        // 2 ms, and if the burial genuinely cannot be produced, say so instead of
        // passing.
        // The burial is produced DIRECTLY -- SetWindowPos(overlay, frame, ...)
        // places the overlay immediately below its own owner -- rather than by
        // raising the frame and hoping. Two reasons. It is deterministic, and it
        // is the exact state to be repaired, whereas the indirect route now
        // usually fails to produce it at all: the product re-seats on activation
        // and repairs from the window event the raise itself generates, so the
        // window of opportunity is a few milliseconds wide. A regression test
        // that only sometimes creates the condition is a regression test that
        // only sometimes tests anything, and the version before this comment
        // silently reported success on runs where nothing had been buried.
        bool sank = false, recovered = false;
        double recoveryMs = 0;

        Native.SetWindowPos(ov, _form.Handle, 0, 0, 0, 0,
            Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE |
            Native.SWP_NOOWNERZORDER | Native.SWP_NOSENDCHANGING);
        sank = !IsAbove(ov, _form.Handle);

        if (sank)
        {
            var rec = Stopwatch.StartNew();
            while (rec.Elapsed.TotalMilliseconds < 3000)
            {
                Pump(2);
                if (IsAbove(ov, _form.Handle)) { recovered = true; break; }
            }
            recoveryMs = rec.Elapsed.TotalMilliseconds;
        }
        Pump(150);

        if (!sank)
            Say("  [SKIP] Windows refused to place the overlay below its owner, so the " +
                "burial could not be produced and nothing was proved here.");
        else
            Check(recovered, "overlay repairs itself after being pushed below its owner",
                  recovered ? recoveryMs.ToString("0", CultureInfo.InvariantCulture) + " ms"
                            : "still buried after 3 s");

        // -- Case A: the application is FOREGROUND ---------------------------
        //
        // This is the case that matters and the one that is asserted, because it
        // is what happens every time a user opens a menu, a panel or a dialog in
        // the application they are working in.
        Say("");
        Say("    Case A - the owning application is FOREGROUND (the normal case)");
        bool fg = SetForegroundWindow(_form.Handle);
        Pump(500);
        fg = Native.GetForegroundWindow() == _form.Handle;
        if (!fg)
        {
            // Windows grants that only to a process that has the foreground itself.
            // A click gets it for anyone, as it does for a person.
            Native.RECT c = Native.ClientRectOnScreen(_form.Handle);
            Click(c.Left + 20, c.Top + 20);
            Pump(500);
            fg = Native.GetForegroundWindow() == _form.Handle;
        }
        if (!fg)
            Say("      [SKIP] could not bring the target to the foreground; " +
                "Windows refused the focus change, so Case A cannot be asserted here.");
        DialogCase(ov, fg, "A");

        // -- Case B: the application is in the BACKGROUND ---------------------
        //
        // Forced deterministically by activating the console window, which belongs
        // to conhost -- a different process. Recorded rather than asserted: what
        // happens here is a Windows rule, not an Abode Night View decision. A process that
        // is not in the foreground cannot take the top of the z-order, so a window
        // it shows lands below whatever is already there, including our overlay.
        Say("");
        Say("    Case B - the owning application is in the BACKGROUND (characterized, not asserted)");
        IntPtr con = GetConsoleWindow();
        if (con != IntPtr.Zero) SetForegroundWindow(con);
        Pump(500);
        Say("      foreground is 0x" + Native.GetForegroundWindow().ToInt64().ToString("X8") +
            ", the target frame is 0x" + _form.Handle.ToInt64().ToString("X8"));
        DialogCase(ov, false, "B");

        // A topmost window -- which is what real menus (#32768) are -- must win in
        // every case, foreground or not, because WS_EX_TOPMOST outranks the whole
        // non-topmost band regardless of who is active.
        Say("");
        Native.RECT c2 = Native.ClientRectOnScreen(_form.Handle);
        using (var top = new Form
        {
            Text = "Audit topmost",
            StartPosition = FormStartPosition.Manual,
            Bounds = new Rectangle(c2.Left + 200, c2.Top + 200, 300, 160),
            FormBorderStyle = FormBorderStyle.None,
            ShowInTaskbar = false,
            TopMost = true,
            BackColor = Color.White,
        })
        {
            top.Show();
            Pump(400);
            Check(!IsAbove(ov, top.Handle),
                  "a topmost window (what menus are) sits above the overlay, " +
                  "even with the app in the background", null);
            top.Close();
        }
        Pump(200);
    }

    /// <summary>
    /// Show an owned dialog and report where it landed relative to the overlay.
    /// Asserted only when <paramref name="assert"/> is true; otherwise recorded.
    /// </summary>
    static void DialogCase(IntPtr ov, bool assert, string label)
    {
        Native.RECT c = Native.ClientRectOnScreen(_form.Handle);
        using (var dlg = new Form
        {
            Text = "Audit dialog " + label,
            StartPosition = FormStartPosition.Manual,
            Bounds = new Rectangle(c.Left + 60, c.Top + 60, 420, 220),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            ShowInTaskbar = false,
            BackColor = Color.White,
        })
        {
            dlg.Show(_form);                      // owner = the target frame
            Pump(500);
            DumpGroup(ov, dlg.Handle, "owned dialog shown normally");
            bool ok = !IsAbove(ov, dlg.Handle);
            if (assert)
                Check(ok, "an owned dialog opened after the overlay sits above it", null);
            else
                Say("      -> dialog above overlay: " + ok +
                    (ok ? "" : "   (KNOWN: a background process cannot take the z-order)"));

            // The unactivated variant: SW_SHOWNA. Same question, no activation at all.
            using (var quiet = new Form
            {
                Text = "Audit unactivated " + label,
                StartPosition = FormStartPosition.Manual,
                Bounds = new Rectangle(c.Left + 120, c.Top + 120, 400, 200),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                ShowInTaskbar = false,
                BackColor = Color.White,
            })
            {
                Native.SetWindowLongPtr(quiet.Handle, Native.GWLP_HWNDPARENT, _form.Handle);
                Native.SetWindowPos(quiet.Handle, IntPtr.Zero, 0, 0, 0, 0,
                    Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOZORDER |
                    Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
                Pump(500);
                DumpGroup(ov, quiet.Handle, "owned window shown WITHOUT activation (SW_SHOWNA)");
                Say("      -> unactivated window above overlay: " + !IsAbove(ov, quiet.Handle));
                quiet.Close();
            }
            Pump(200);

            Check(IsAbove(ov, _form.Handle),
                  "case " + label + ": the overlay is still above its owner throughout", null);
            dlg.Close();
        }
        Pump(300);
    }

    // ------------------------------------------------------------ hit-testing

    static void InputTransparency(IntPtr ov)
    {
        Say("  Input transparency");
        Say("  ------------------------------------------------------------------");

        Native.RECT r = Native.RectOf(ov);
        int probes = 0, through = 0;
        var missed = new List<string>();
        for (int gy = 0; gy <= 8; gy++)
            for (int gx = 0; gx <= 8; gx++)
            {
                var p = new Native.POINT();
                p.X = r.Left + 2 + (r.W - 5) * gx / 8;
                p.Y = r.Top + 2 + (r.H - 5) * gy / 8;
                IntPtr h = WindowFromPoint(p);
                probes++;
                if (h != ov) through++; else missed.Add(p.X + "," + p.Y);
            }
        Check(through == probes, "WindowFromPoint never returns the overlay",
              through + "/" + probes + " points" +
              (missed.Count > 0 ? "; hit at " + string.Join(" ", missed.ToArray()) : ""));

        Check(Native.GetForegroundWindow() != ov, "the overlay is not the foreground window",
              "foreground = 0x" + Native.GetForegroundWindow().ToInt64().ToString("X8"));

        uint ex = (uint)Native.GetWindowLongPtrW(ov, Native.GWL_EXSTYLE).ToInt64();
        const uint TRANSPARENT = 0x20, NOACTIVATE = 0x8000000, LAYERED = 0x80000,
                   TOOLWINDOW = 0x80, APPWINDOW = 0x40000;
        Check((ex & TRANSPARENT) != 0, "WS_EX_TRANSPARENT: mouse messages pass through", null);
        Check((ex & NOACTIVATE) != 0, "WS_EX_NOACTIVATE: cannot be activated by a click", null);
        Check((ex & LAYERED) != 0, "WS_EX_LAYERED: composited, not painted over", null);
        Check((ex & TOOLWINDOW) != 0 && (ex & APPWINDOW) == 0,
              "WS_EX_TOOLWINDOW without WS_EX_APPWINDOW: never in Alt+Tab or the taskbar",
              "exstyle 0x" + ex.ToString("X8"));
    }

    // -------------------------------------------------------------- lifecycle

    /// <summary>
    /// What happens when the tracked application disappears. The overlay must hide
    /// itself and must not leave a stray window over the desktop.
    /// </summary>
    static void Lifecycle(IntPtr ov)
    {
        Say("  Lifecycle");
        Say("  ------------------------------------------------------------------");

        _form.Hide();
        Pump(1600);                       // 4 misses at the 250 ms safety-net rate
        Check(!Native.IsWindowVisible(ov), "overlay hides when the target window goes away",
              "visible = " + Native.IsWindowVisible(ov));

        // Hiding is only half of detaching. The overlay is owned by the target --
        // a link into ANOTHER process's window tree -- and a released slot that
        // stays owned is a window we have volunteered to have destroyed the moment
        // the application quits. This is checked here rather than trusted because
        // nothing about it is visible: the overlay looks correct either way.
        IntPtr ownerAfterDetach = Native.GetWindow(ov, Native.GW_OWNER);
        Check(ownerAfterDetach == IntPtr.Zero,
              "and hands the owner link back instead of staying owned by a window it left",
              "owner = 0x" + ownerAfterDetach.ToInt64().ToString("X8"));

        _form.Show();
        Pump(1200);
        Native.RECT want = Native.ClientRectOnScreen(_form.Handle);
        bool back = false;
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalMilliseconds < 2500)
        {
            Pump(10);
            if (Native.IsWindowVisible(ov) && Native.RectOf(ov).Same(want)) { back = true; break; }
        }
        Check(back, "overlay reacquires the target when it comes back",
              back ? sw.Elapsed.TotalMilliseconds.ToString("0", CultureInfo.InvariantCulture) + " ms"
                   : "did not reacquire within 2.5 s");

        // ... and takes the link back, so giving it up on detach is not a one-way
        // door that quietly leaves the overlay running as zmode=above afterwards.
        IntPtr ownerAfterReacquire = Native.GetWindow(ov, Native.GW_OWNER);
        Check(ownerAfterReacquire == _form.Handle,
              "and takes ownership again, rather than degrading to chasing the z-order",
              "owner = 0x" + ownerAfterReacquire.ToInt64().ToString("X8") +
              ", target = 0x" + _form.Handle.ToInt64().ToString("X8"));

        _form.Minimize();
        Pump(1600);
        Check(!Native.IsWindowVisible(ov), "overlay hides while the target is minimized", null);

        _form.Restore();
        Pump(1200);
        Check(Native.IsWindowVisible(ov), "overlay returns on restore", null);
    }

    // ------------------------------------------------------------------ util

    /// <summary>
    /// Print the top-level windows of the audit process plus the overlay, in true
    /// z-order. Nothing about window ordering is worth arguing over when the actual
    /// list can be printed.
    /// </summary>
    static void DumpGroup(IntPtr ov, IntPtr dlg, string when)
    {
        Say("    z-order, top first -- " + when);
        var wanted = new List<IntPtr> { ov, dlg, _form.Handle };
        uint mypid = (uint)Process.GetCurrentProcess().Id;
        int rank = 0;
        Native.EnumWindows((h, p) =>
        {
            if (!Native.IsWindowVisible(h)) return true;
            if (!wanted.Contains(h)) return true;
            rank++;
            string name = h == ov ? "overlay" : h == dlg ? "owned dialog" : "target frame";
            Say(string.Format(CultureInfo.InvariantCulture,
                "      {0}. {1,-14} 0x{2:X8}  owner=0x{3:X8}",
                rank, name, h.ToInt64(), Native.GetWindow(h, Native.GW_OWNER).ToInt64()));
            return true;
        }, IntPtr.Zero);
        if (mypid == 0) { }
    }

    static bool IsAbove(IntPtr a, IntPtr b)
    {
        for (IntPtr h = a; h != IntPtr.Zero; h = Native.GetWindow(h, Native.GW_HWNDNEXT))
            if (h == b) return true;
        return false;
    }

    static string Pad(string s, int n)
    { return s.Length >= n ? s.Substring(0, n - 1) + " " : s.PadRight(n); }

    /// <summary>Run the message loop for roughly this many milliseconds.</summary>
    static void Pump(int ms)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalMilliseconds < ms)
        { Application.DoEvents(); Thread.Sleep(1); }
    }

    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr d, int x, int y, int w, int h,
                                                       IntPtr s, int sx, int sy, uint rop);

    /// <summary>
    /// Is anything that is not ours covering the rectangle we are about to
    /// photograph? Sampled on a 5x5 grid, because a window can cover a corner
    /// without covering the center.
    ///
    /// This exists because it did happen. The two wedge captures feed Transfer.exe,
    /// which fits the transfer function over every pixel in them, and on a run
    /// where an unrelated full-screen window was sitting across two thirds of the
    /// target the fit came back k = 0.8073 against a per-level table that plainly
    /// said 0.456. Every assertion in this audit passed, because none of them looks
    /// at those pixels. A photometric input nobody checked is exactly the failure
    /// this harness has been bitten by before: a number that is wrong rather than
    /// a test that fails. --verify has had this guard from the start; the audit
    /// did not.
    /// </summary>
    static IntPtr CoveredBy(Native.RECT r, IntPtr mine)
    {
        uint minePid; Native.GetWindowThreadProcessId(mine, out minePid);
        for (int gy = 0; gy < 5; gy++)
            for (int gx = 0; gx < 5; gx++)
            {
                var pt = new Native.POINT();
                pt.X = r.Left + (int)((gx + 0.5) * r.W / 5);
                pt.Y = r.Top + (int)((gy + 0.5) * r.H / 5);
                IntPtr h = WindowFromPoint(pt);
                if (h == IntPtr.Zero) continue;
                uint pid; Native.GetWindowThreadProcessId(h, out pid);
                if (pid == minePid) continue;              // ours, or our overlay
                if (pid == _nvPid) continue;
                return h;
            }
        return IntPtr.Zero;
    }

    static uint _nvPid;

    static void Shot(Native.RECT r, string path)
    {
        using (var bmp = new Bitmap(r.W, r.H, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
        {
            using (var g = Graphics.FromImage(bmp))
            {
                IntPtr src = GetDC(IntPtr.Zero), dst = g.GetHdc();
                BitBlt(dst, 0, 0, r.W, r.H, src, r.Left, r.Top, 0x00CC0020 | 0x40000000);
                g.ReleaseHdc(dst); ReleaseDC(IntPtr.Zero, src);
            }
            bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        }
    }

    // ---------------------------------------------------------- multi-target

    /// <summary>
    /// Everything about tracking SEVERAL Adobe-shaped windows at once, driven
    /// against synthetic frames this process owns.
    ///
    /// These use a real OwlTarget adapter -- the same class, and therefore the
    /// same viewport validation, that InDesign and Illustrator go through -- so
    /// what is being tested is the shipping rule and not a stand-in for it.
    /// </summary>
    static void MultiTarget()
    {
        Say("  Multiple targets");
        Say("  ------------------------------------------------------------------");

        StopNv();
        try { _form.Hide(); } catch { }
        Pump(300);

        string harness = "--on --products=none " +
                         "--adapter=harness:Harness:Audit:" + SyntheticApp.FrameClass + ":owl " +
                         "--region=canvas --strength=" + _strength + " --zmode=owned";

        SyntheticApp a = null, b = null;
        try
        {
            a = new SyntheticApp("Harness A", new Rectangle(60, 60, 940, 720), 1);
            Pump(400);
            Check(a.Documents.Count == 1, "synthetic frame built an OWL.Document",
                  Wording.Count(a.Documents.Count, "document", "documents") + ", class " +
                  (a.Documents.Count > 0 ? Native.ClassOf(a.Documents[0]) : "-"));

            _nv = Start(harness);

            bool one = Await(delegate(List<IntPtr> o) { return o.Count == 1; }, 15000);
            Check(one, "one synthetic Adobe frame produces exactly one overlay",
                  OverlayCount());
            if (!one) return;

            Native.RECT want = a.CanvasRect(0);
            bool exact = Await(delegate(List<IntPtr> o)
            { return o.Count == 1 && Native.RectOf(o[0]).Same(want); }, 5000);
            Check(exact, "overlay lands on the canvas the OWL rule validated",
                  "want " + want + "   got " + First());

            // --- a second document in the SAME frame: Window > Arrange > 2-up ---
            a.SetViewportCount(2);
            Pump(200);
            bool two = Await(delegate(List<IntPtr> o) { return o.Count == 2; }, 6000);
            Check(two, "a second document in the same frame gets its own overlay",
                  OverlayCount());
            Check(two && Covers(a.CanvasRect(0)) && Covers(a.CanvasRect(1)),
                  "both tiled documents are covered exactly",
                  a.CanvasRect(0) + " and " + a.CanvasRect(1));

            // --- a second application window -------------------------------
            b = new SyntheticApp("Harness B", new Rectangle(1060, 120, 820, 640), 1);
            Pump(300);
            bool three = Await(delegate(List<IntPtr> o) { return o.Count == 3; }, 8000);
            Check(three, "a second application window is discovered and tracked",
                  OverlayCount());
            Check(three && Covers(b.CanvasRect(0)),
                  "the second application's canvas is covered exactly", b.CanvasRect(0).ToString());

            // --- moving one frame must not disturb the other ---------------
            Native.RECT bWas = b.CanvasRect(0);
            a.SetBounds(new Rectangle(140, 180, 760, 620));
            Pump(120);
            var sw = Stopwatch.StartNew();
            bool followed = Await(delegate(List<IntPtr> o)
            { return o.Count == 3 && Covers(a.CanvasRect(0)) && Covers(a.CanvasRect(1)); }, 4000);
            sw.Stop();
            Check(followed, "overlays follow one frame being moved and resized",
                  sw.ElapsedMilliseconds + " ms");
            Check(Covers(bWas), "the other application's overlay did not move", bWas.ToString());

            // --- the z-order burial that the first audit found --------------
            //     Reproduced here on the SECOND application, to prove the repair
            //     is per overlay and not a property of there being only one.
            //
            // Sampled at 1 ms. Repair is driven by the window event the raise
            // itself produces and has been measured completing in 32 ms, so a
            // test that waits 30 ms before looking sees a correct z-order and
            // reports success for a burial it never observed. That happened.
            bool buried = false;
            double repairMs = 0;
            IntPtr bOverlay = OverlayOver(b.CanvasRect(0));
            if (bOverlay != IntPtr.Zero)
            {
                Native.SetWindowPos(bOverlay, b.Frame, 0, 0, 0, 0,
                    Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE |
                    Native.SWP_NOOWNERZORDER | Native.SWP_NOSENDCHANGING);
                buried = !IsAbove(bOverlay, b.Frame);
            }
            Say("    burial reproduced: " + buried);

            if (!buried)
            {
                Say("    [SKIP] Windows refused to sink it; nothing was proved here.");
            }
            else
            {
                var rec = Stopwatch.StartNew();
                bool repaired = Await(delegate(List<IntPtr> o)
                {
                    IntPtr ovb = OverlayOver(b.CanvasRect(0));
                    return ovb != IntPtr.Zero && IsAbove(ovb, b.Frame);
                }, 5000);
                repairMs = rec.Elapsed.TotalMilliseconds;
                Check(repaired, "a buried overlay repairs itself, with several targets tracked",
                      repairMs.ToString("0", CultureInfo.InvariantCulture) + " ms");
            }
            Check(Covers(a.CanvasRect(0)) && Covers(a.CanvasRect(1)),
                  "the other application's overlays were not disturbed by the repair", null);
            b.ClosePopups();
            Pump(200);

            // --- minimize one frame ----------------------------------------
            a.Minimize();
            bool onlyB = Await(delegate(List<IntPtr> o) { return o.Count == 1; }, 5000);
            Check(onlyB, "minimizing one application hides only its overlays",
                  OverlayCount() + " left");
            Check(onlyB && Covers(b.CanvasRect(0)),
                  "the application still on screen keeps its overlay", null);
            a.Restore();
            Pump(200);
            Check(Await(delegate(List<IntPtr> o) { return o.Count == 3; }, 6000),
                  "restoring it brings its overlays back", OverlayCount());

            // --- destroying a frame ----------------------------------------
            //     Windows destroys a window's OWNED windows with it, and our
            //     overlays are deliberately owned. This is the case that could
            //     leave the utility running with no window to draw into.
            b.Dispose(); b = null;
            Pump(200);
            Check(Await(delegate(List<IntPtr> o) { return o.Count == 2; }, 8000),
                  "closing an application removes exactly its overlays",
                  OverlayCount() + " left");
            Check(Covers(a.CanvasRect(0)) && Covers(a.CanvasRect(1)),
                  "the surviving application is still covered exactly", null);

            // --- and a new one afterwards, which is the recovery path -------
            b = new SyntheticApp("Harness C", new Rectangle(1200, 300, 700, 560), 1);
            Pump(300);
            Check(Await(delegate(List<IntPtr> o)
            { return o.Count == 3 && Covers(b.CanvasRect(0)); }, 8000),
                  "a new application window afterwards is tracked normally",
                  OverlayCount());

            // --- closing a document, not the application ---------------------
            a.SetViewportCount(1);
            Pump(200);
            Check(Await(delegate(List<IntPtr> o) { return o.Count == 2; }, 6000),
                  "closing one document of two drops one overlay",
                  OverlayCount());
        }
        finally
        {
            if (b != null) b.Dispose();
            if (a != null) a.Dispose();
        }

        Pump(300);
        Check(Await(delegate(List<IntPtr> o) { return o.Count == 0; }, 8000),
              "every target closing leaves no overlay behind", OverlayCount());
        bool alive = false;
        try { alive = _nv != null && !_nv.HasExited; } catch { }
        Check(alive, "the utility survives every target disappearing", null);

        // --- global OFF -------------------------------------------------------
        StopNv();
        SyntheticApp c = null;
        try
        {
            c = new SyntheticApp("Harness D", new Rectangle(200, 200, 900, 700), 1);
            Pump(300);
            _nv = Start(harness.Replace("--on ", "--off "));
            Pump(3000);
            Check(Overlays().Count == 0, "global OFF creates no overlay for any target",
                  OverlayCount());
        }
        finally { if (c != null) c.Dispose(); }
        StopNv();
    }

    /// <summary>
    /// The page must not be bare for a moment, whatever the application does. Each
    /// of these uncovered it once, and none of them is visible to a check that
    /// looks at a settled state: they are sampled while they happen.
    /// </summary>
    static void Steadiness()
    {
        Say("  Steadiness");
        Say("  ------------------------------------------------------------------");

        StopNv();
        Pump(200);
        string harness = "--on --products=none " +
                         "--adapter=harness:Harness:Audit:" + SyntheticApp.FrameClass + ":owl " +
                         "--region=canvas --strength=" + _strength + " --zmode=owned";
        SyntheticApp a = null, b = null;
        try
        {
            a = new SyntheticApp("Harness A", new Rectangle(60, 60, 940, 720), 1);
            Pump(300);
            _nv = Start(harness);
            bool ready = Await(delegate(List<IntPtr> o) { return Covers(a.CanvasRect(0)); }, 15000);
            Check(ready, "precondition: the page is covered", OverlayCount());
            if (!ready) return;
            IntPtr ov = OverlayOver(a.CanvasRect(0));

            int bare = BareAfterClicks(a, ov);
            Check(bare == 0, "raising the application, as a click does, leaves the page covered",
                  "bare after " + bare + " of 20");

            // --- on top of a panel -----------------------------------------
            //     Where Windows puts the overlay when it raises everything the
            //     application owns. It can do so after the event about that has been
            //     handled, so the program must not depend on the event.
            //
            //     First under the panel, where it belongs: a panel that is opened in the
            //     background does not get on top of anything by itself.
            const uint order = Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER;
            Native.RECT c = a.CanvasRect(0);
            IntPtr panel = a.ShowOwnedPopup(new Rectangle(c.Left + 60, c.Top + 60, 300, 200));
            Pump(300);
            // The overlay can be back before anybody has seen it up there, so another
            // panel shows that these two calls do put a window on top.
            IntPtr another = a.ShowOwnedPopup(new Rectangle(c.Left + 400, c.Top + 60, 100, 100));
            Pump(300);
            Native.SetWindowPos(another, panel, 0, 0, 0, 0, order);
            bool under = IsAbove(panel, another);
            Native.SetWindowPos(another, Native.GetWindow(panel, Native.GW_HWNDPREV), 0, 0, 0, 0, order);
            Check(under && IsAbove(another, panel), "precondition: a window can be put under a panel and on top of it", null);
            double most = 0;
            for (int i = 0; i < 10; i++)
            {
                Native.SetWindowPos(ov, panel, 0, 0, 0, 0, order);
                Pump(50);
                Native.SetWindowPos(ov, Native.GetWindow(panel, Native.GW_HWNDPREV), 0, 0, 0, 0, order);
                most = Math.Max(most, HowLongAbove(ov, panel));
            }
            Check(most <= 60 && IsAbove(ov, a.Frame), "the overlay, put on top of a panel, goes back under it by itself",
                  "within " + most.ToString("0", CultureInfo.InvariantCulture) + " ms each time");
            a.ClosePopups();
            Pump(200);

            // --- a refused owner link --------------------------------------
            //     The overlay goes back to the pool, which holds only this one, and
            //     is made the owner of the frame. It is then the one the frame gets
            //     back, and cannot be owned by it.
            a.HideFrame();
            Await(delegate(List<IntPtr> o) { return o.Count == 0; }, 5000);
            a.SetOwner(ov);
            a.ShowFrame();
            bool refused = Await(delegate(List<IntPtr> o) { return Covers(a.CanvasRect(0)); }, 5000) &&
                           OverlayOver(a.CanvasRect(0)) == ov &&
                           Native.GetWindow(ov, Native.GW_OWNER) != a.Frame;
            Check(refused, "precondition: Windows refused the owner link", null);
            a.SetOwner(IntPtr.Zero);

            // The same twenty again, while the link is missing. This is the flicker
            // itself, and a check of it is worth nothing unless it can be seen here.
            bare = BareAfterClicks(a, ov, 0);
            Check(bare > 0, "precondition: without the link, the same clicks do uncover it",
                  "bare after " + bare + " of 20");

            var sw = Stopwatch.StartNew();
            bool again = Await(delegate(List<IntPtr> o)
            { return Native.GetWindow(ov, Native.GW_OWNER) == a.Frame; }, 4000);
            Check(again, "a refused owner link is asked for again, and taken",
                  again ? sw.ElapsedMilliseconds + " ms" : "still not owned after 4 s");
            Pump(300);
            bare = BareAfterClicks(a, ov);
            Check(bare == 0, "and clicks leave the page covered again", "bare after " + bare + " of 20");

            // --- a second application window -------------------------------
            Native.RECT page = a.CanvasRect(0);
            b = new SyntheticApp("Harness B", new Rectangle(1060, 120, 820, 640), 1);
            int gaps = 0, looks = 0;
            sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 1500)
            {
                Pump(1);
                looks++;
                if (!Native.IsWindowVisible(ov) || !Native.RectOf(ov).Same(page)) gaps++;
            }
            Check(gaps == 0 && Covers(b.CanvasRect(0)),
                  "a second window gets an overlay of its own, not the one of the first",
                  "moved away in " + gaps + " of " + looks + " looks");
            b.Dispose(); b = null;
            Await(delegate(List<IntPtr> o) { return o.Count == 1; }, 5000);

            // --- the window, and a dock in it, larger and smaller -----------
            //     The canvas gets its place last, after the view that is tracked. Without
            //     its own event, a bright edge runs along until the next tick.
            Times window = new Times(), dock = new Times(), full = new Times();
            for (int i = 1; i <= 48; i++)
            {
                int by = 12 * (i % 12 <= 6 ? i % 12 : 12 - i % 12);
                if (i > 12) a.PanelWidth = 5 * by;
                a.CanvasFills = i > 24;
                Native.RECT was = a.CanvasRect(0);
                a.SetBounds(new Rectangle(60, 60, 940 + (i <= 12 ? by : 0), 720 - (i <= 12 ? by / 2 : 0)), () => Pump(40));
                double ms = Until(() => Covers(a.CanvasRect(0)), 1000);
                // A canvas that fills its view is late only when both get larger: until it has
                // grown as well, it is the largest window in the view.
                if (i <= 24) (i <= 12 ? window : dock).Add(ms);
                else if (a.CanvasRect(0).W > was.W) full.Add(ms);
            }
            a.CanvasFills = false;
            a.SetBounds(new Rectangle(60, 60, 940, 720));
            Until(() => Covers(a.CanvasRect(0)), 1000);
            Check(window.AtOnce, "the overlay follows at once when the window is made larger or smaller", "12 times, " + window);
            Check(dock.AtOnce, "and when a dock in it is made wider or narrower", "12 times, " + dock);
            Check(full.AtOnce, "also if the canvas fills its view, as in Illustrator while the edge of a dock is dragged", "12 times, " + full);

            // --- the document view is rebuilt while the window is moving ----
            ov = OverlayOver(a.CanvasRect(0));
            a.SetViewportCount(0);
            int hidden = 0; looks = 0;
            sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 200)
            {
                a.Nudge();
                Pump(1);
                looks++;
                if (!Native.IsWindowVisible(ov)) hidden++;
            }
            a.SetViewportCount(1);
            Check(ov != IntPtr.Zero && hidden == 0,
                  "a view that is rebuilt within a fifth of a second does not make it blink",
                  "hidden in " + hidden + " of " + looks + " looks");
            Check(Await(delegate(List<IntPtr> o) { return o.Count == 1 && Covers(a.CanvasRect(0)); }, 4000),
                  "and it is on the new view afterward", First());

            a.SetViewportCount(0);
            Check(Await(delegate(List<IntPtr> o) { return o.Count == 0; }, 3000),
                  "a document that is really closed takes its overlay along", OverlayCount());
        }
        finally
        {
            if (b != null) b.Dispose();
            if (a != null) a.Dispose();
        }
        StopNv();
    }

    /// <summary>
    /// The Navigator of Photoshop, from windows that are built like its own. Nothing is read
    /// there, so a desktop that nobody sees will do.
    /// </summary>
    static void Navigator()
    {
        Say("  Navigator panel");
        Say("  ------------------------------------------------------------------");
        StopNv();
        Pump(200);
        string harness = "--on --products=none --adapter=harness:Harness:Audit:" + SyntheticApp.FrameClass +
                         ":photoshop --strength=" + _strength + " --zmode=owned --navigator=";
        using (var app = new SyntheticApp("Harness A", new Rectangle(60, 60, 1240, 760), 1))
        {
            app.PanelWidth = 420;
            app.SetBounds(new Rectangle(60, 60, 1240, 760));
            Native.RECT c = app.ClientRect;
            using (var panel = new StandInPanels(app, false, new Rectangle(c.W - 410, 40, 380, 520)))
            {
                _nv = Start(harness + "on --region=canvas");
                bool ready = Await(delegate(List<IntPtr> o) { return Covers(app.CanvasRect(0)) && Covers(panel.Page); }, 15000);
                Check(ready, "the page in the Navigator is covered exactly, down to the line over its zoom field",
                      "want " + panel.Page + " and " + app.CanvasRect(0) + ", have " + AllRects());
                if (!ready) return;
                IntPtr page = OverlayOver(app.CanvasRect(0)), ov = OverlayOver(panel.Page);
                Check(Native.GetWindow(ov, Native.GW_OWNER) == app.Frame && IsAbove(ov, app.Frame) && Overlays().Count == 2,
                      "its overlay belongs to the application and is above it, and is the only one besides that on the document", OverlayCount());

                // --- the tabs of its group ----------------------------------
                Native.RECT canvas = app.CanvasRect(0);
                var pageSeen = new Watcher(() => Native.IsWindowVisible(page) && Native.RectOf(page).Same(canvas) && IsAbove(page, app.Frame));
                Times gone = new Times(), back = new Times();
                Native.RECT r = panel.Page;
                for (int i = 0; i < 8; i++)
                {
                    panel.Turn(false);
                    gone.Add(Until(() => !Covers(r), 2000, pageSeen));
                    Pump(120, pageSeen);
                    panel.Turn(true);
                    back.Add(Until(() => Covers(r), 2000, pageSeen));
                    Pump(120, pageSeen);
                }
                Check(gone.AtOnce, "with the other panel of its group in front, it is uncovered at once", "8 times, " + gone);
                Check(back.AtOnce, "and covered again at once when it is back", "8 times, " + back);
                panel.Turn(false);
                var alone = new Watcher(() => Overlays().Count == 1);
                Pump(150);
                Pump(900, alone, pageSeen);
                Check(alone.Missed == 0, "the other panel is left alone", alone.ToString());
                panel.Turn(true);
                Until(() => Covers(r), 2000, pageSeen);

                // --- its size -----------------------------------------------
                var sizes = new Times();
                for (int i = 1; i <= 12; i++)
                {
                    panel.SetBounds(new Rectangle(c.W - 410 + 6 * i, 40, 380 - 6 * i, 520 + (i % 3 - 1) * 45));
                    sizes.Add(Until(() => Covers(panel.Page), 1000, pageSeen));
                    Pump(60, pageSeen);
                }
                Check(sizes.AtOnce, "it follows the panel when that is resized, at once", "12 sizes, " + sizes);
                Check(pageSeen.Missed == 0, "all the while, the overlay on the document is not disturbed", pageSeen.ToString());
                Native.RECT cut = panel.Page;
                panel.Narrow(200);
                cut.Right = Native.RectOf(panel.Outer).Right;
                double narrow = Until(() => Covers(cut), 1000);
                panel.SetBounds(new Rectangle(c.W - 410, 40, 380, 520));
                Check(narrow >= 0 && narrow <= 300 && Until(() => Covers(panel.Page), 1000) >= 0, "in a dock that is narrower than the panel, only what can be seen of it is covered",
                      narrow < 0 ? "want " + cut + ", have " + AllRects() : Ms(narrow));

                // --- not the Navigator any more -----------------------------
                Native.RECT its = panel.Page;
                var held = new Watcher(() => Covers(its));
                panel.ShowField(false);
                Pump(300, held);
                double let = Until(() => !Covers(its), 3000);
                panel.ShowField(true);
                double found = Until(() => Covers(its), 3000);
                Check(held.Missed == 0 && let >= 0, "a panel that has not looked like the Navigator for a while is let go, but not at once",
                      let < 0 ? "still covered after 3 s" : held + " at first, gone after " + Ms(300 + let));
                Check(found >= 0 && found <= 300, "and found again when it does", found < 0 ? AllRects() : Ms(found));
                Times off = new Times(), expanded = new Times();
                for (int i = 0; i < 3; i++)
                {
                    panel.Collapse(true);
                    off.Add(Until(() => !Covers(its), 2000));
                    Pump(TrackingRules.HoldMs + 600);
                    panel.Collapse(false);
                    expanded.Add(Until(() => Covers(its), 3000));
                    Pump(100);
                }
                Check(off.AtOnce && expanded.AtOnce, "collapsed to its tabs for a while, it is covered again at once when it is back", "3 times, " + expanded);
                IntPtr decoy = StandInPanels.ViewAlone(app, new Rectangle(c.W - 410, 590, 300, 120));
                Pump(2400);
                Check(Overlays().Count == 2, "a view like that which is in no panel is left alone", AllRects());
                HarnessNative.DestroyWindow(decoy);

                // --- with the application -----------------------------------
                var moves = new Times();
                for (int i = 1; i <= 10; i++)
                {
                    app.SetBounds(new Rectangle(60 + 9 * i, 60 + 5 * i, 1240, 760));
                    moves.Add(Until(() => Covers(app.CanvasRect(0)) && Covers(panel.Page), 1000));
                }
                Check(moves.AtOnce, "and the application when that is moved", "10 moves, " + moves);
                app.Minimize();
                double t = Until(() => Overlays().Count == 0, 3000);
                app.Restore();
                double again = Until(() => Covers(app.CanvasRect(0)) && Covers(panel.Page), 3000);
                Check(t >= 0 && again >= 0, "minimized with it, it is uncovered, and covered again afterward", t < 0 || again < 0 ? AllRects() : null);

                // --- without a document -------------------------------------
                app.SetViewportCount(0);
                t = Until(() => Overlays().Count == 0, 4000);
                Check(t >= 0, "without a document, the panel is empty, and is not covered", t < 0 ? AllRects() : Ms(t));
                app.SetViewportCount(1);
                t = Until(() => Covers(app.CanvasRect(0)) && Covers(panel.Page), 4000);
                Check(t >= 0, "with the next one, it is", t < 0 ? AllRects() : Ms(t));

                // --- over the document --------------------------------------
                //     As in full screen mode: the document fills the window, and the panels
                //     lie over it, where they are dimmed along with it.
                app.PanelWidth = 0;
                app.SetViewportCount(1);
                Native.SetWindowPos(panel.Outer, Native.HWND_TOP, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
                Until(() => Covers(app.CanvasRect(0)), 4000);
                Pump(700);
                Check(Overlays().Count == 1 && Covers(app.CanvasRect(0)), "over a document, it is dimmed with that and not twice", AllRects());
                app.PanelWidth = 420;
                app.SetViewportCount(1);
                Until(() => Covers(app.CanvasRect(0)) && Covers(panel.Page), 4000);
            }
            double closed = Until(() => Overlays().Count == 1, 2000);
            Check(closed >= 0 && closed <= 100, "a panel that is closed takes its overlay along", closed < 0 ? AllRects() : Ms(closed));

            // --- a flyout ---------------------------------------------------
            Native.RECT f = Native.RectOf(app.Frame);
            using (var fly = new StandInPanels(app, true, new Rectangle(f.Left + 300, f.Top + 200, 260, 330)))
            {
                Times shown = new Times(), hidden = new Times();
                for (int i = 0; i < 6; i++)
                {
                    fly.Show();
                    shown.Add(Until(() => Covers(fly.Page), 2000));
                    Pump(120);
                    if (i == 5) break;
                    fly.Hide();
                    hidden.Add(Until(() => Overlays().Count == 1, 2000));
                    Pump(120);
                }
                IntPtr ov = OverlayOver(fly.Page);
                Check(shown.AtOnce, "as a flyout in a window of its own, it is covered as well", "6 times, " + shown);
                Check(ov != IntPtr.Zero && Native.GetWindow(ov, Native.GW_OWNER) == fly.Outer && IsAbove(ov, fly.Outer),
                      "by an overlay that belongs to that window and is above it", AllRects());
                Check(hidden.AtOnce, "and goes with it", "5 times, " + hidden);
                var moves = new Times();
                for (int i = 1; i <= 10; i++)
                {
                    fly.SetBounds(new Rectangle(f.Left + 300 + 12 * i, f.Top + 200 + 7 * i, 260 + 4 * i, 330));
                    moves.Add(Until(() => Covers(fly.Page), 1000));
                }
                Check(moves.AtOnce, "it follows that window", "10 moves, " + moves);

                // Under the overlay on the document, as with an application in the background.
                // The program can be quicker than the question whether it is there.
                IntPtr page = OverlayOver(app.CanvasRect(0));
                bool beneath = false;
                for (int i = 0; i < 5 && !beneath; i++)
                {
                    Native.SetWindowPos(fly.Outer, page, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
                    beneath = IsAbove(page, fly.Outer);
                }
                double ms = HowLongAbove(page, fly.Outer);
                Check(beneath && ms <= 400, "a flyout that has got under the overlay on the document is above it again soon",
                      beneath ? "after " + Ms(ms) : "it could not be put there");
            }
            closed = Until(() => Overlays().Count == 1, 2000);
            Check(closed >= 0 && closed <= 100, "closed, it leaves nothing behind", closed < 0 ? AllRects() : Ms(closed));

            // --- floating, since before the program was started -------------
            StopNv();
            using (var floating = new StandInPanels(app, true, new Rectangle(f.Left + 300, f.Top + 200, 260, 330), "OWL.Dock"))
            {
                floating.Show();
                _nv = Start(harness + "on --region=canvas");
                double t = Until(() => Covers(app.CanvasRect(0)) && Covers(floating.Page), 8000);
                Check(t >= 0, "one that was floating before the program was started is covered as well", t < 0 ? "want " + floating.Page + ", have " + AllRects() : null);
            }

            // --- in Illustrator ---------------------------------------------
            StopNv();
            using (var docked = new StandInPanels(app, false, new Rectangle(c.W - 410, 40, 380, 520), "OWL.FrameDrawer", true))
            using (var fly = new StandInPanels(app, true, new Rectangle(f.Left + 300, f.Top + 200, 260, 330), "OWL.Dock", true))
            {
                _nv = Start(harness.Replace(":photoshop", ":illustrator") + "on --region=canvas");
                double t = Until(() => Covers(app.CanvasRect(0)) && Covers(docked.Page), 15000);
                Pump(300);
                Check(t >= 0 && Overlays().Count == 2, "the Navigator of Illustrator is covered down to the line over its zoom field", "want " + docked.Page + ", have " + AllRects());
                Times shown = new Times(), hidden = new Times();
                for (int i = 0; i < 4; i++)
                {
                    fly.Show();
                    shown.Add(Until(() => Covers(fly.Page), 2000));
                    Pump(100);
                    fly.Hide();
                    hidden.Add(Until(() => Overlays().Count == 2, 2000));
                    Pump(100);
                }
                Check(shown.AtOnce && hidden.AtOnce, "floating as well, and it goes with its window", "4 times, " + shown + ", and " + hidden);
                Times gone = new Times(), back = new Times();
                for (int i = 0; i < 4; i++)
                {
                    docked.Turn(false);
                    gone.Add(Until(() => Overlays().Count == 1, 2000));
                    Pump(100);
                    docked.Turn(true);
                    back.Add(Until(() => Covers(docked.Page), 2000));
                    Pump(100);
                }
                Check(gone.AtOnce && back.AtOnce, "with the other panel of its group in front, it is uncovered, and covered again when it is back", "4 times, " + gone + ", and " + back);
            }
            StopNv();
            using (var docked = new StandInPanels(app, false, new Rectangle(c.W - 410, 40, 380, 520)))
            {
                _nv = Start(harness.Replace(":photoshop", ":illustrator") + "on --region=canvas");
                Until(() => Covers(app.CanvasRect(0)), 15000);
                Pump(900);
                Check(Overlays().Count == 1, "and one that is built like Photoshop's is no Navigator there", AllRects());
            }

            // --- the whole window is dimmed ---------------------------------
            StopNv();
            using (new StandInPanels(app, false, new Rectangle(c.W - 410, 40, 380, 520)))
            using (var fly = new StandInPanels(app, true, new Rectangle(f.Left + 300, f.Top + 200, 260, 330)))
            {
                fly.Show();
                foreach (string region in new[] { Region.Client, Region.Window })
                {
                    Native.RECT all = app.ClientRect;                  // it is never dimmed beyond that
                    _nv = Start(harness + "on --region=" + region);
                    Until(() => Covers(all) && Covers(fly.Page), 15000);
                    Pump(700);
                    if (region == Region.Client)
                        Check(Overlays().Count == 2 && Covers(all) && Covers(fly.Page),
                              "where the whole window is dimmed, a docked one is not dimmed twice, and a flyout, which lies over that, is", AllRects());
                    Watcher rebuilt = Meanwhile(() => HasOverlay(fly.Outer), delegate
                    {
                        foreach (int ms in new[] { 0, 10, 60, 200, 0, 10, 60, 200 }) { app.SetViewportCount(0); Thread.Sleep(ms); app.SetViewportCount(1); Pump(300); }
                    });
                    Watcher chosen = Meanwhile(() => HasOverlay(fly.Outer), delegate { for (int i = 0; i < 12; i++) { app.TurnDocument(i % 2 * 10); Pump(300); } });
                    Check(rebuilt.Missed == 0 && chosen.Missed == 0, "with the region " + region + ", it stays covered while the document is rebuilt, and when another one is chosen",
                          rebuilt + ", and in " + chosen.Missed + " of " + chosen.Looks);
                    if (region == Region.Client)
                    {
                        app.SetViewportCount(0);
                        double t = Until(() => Overlays().Count == 1, 4000);
                        Check(t >= 0 && Covers(all), "and without a document, it is not", AllRects());
                    }
                    app.SetViewportCount(1);
                    StopNv();
                }

                // Off, and with a typing error on the command line or in the settings.
                foreach (string how in new[] { "off", "sure", "" })
                {
                    File.WriteAllText(Path.Combine(_sandbox, "AbodeNightView.ini"), "schema=3\r\nnavigator=" + (how == "" ? "banana" : "on") + "\r\n");
                    _nv = Start((how == "" ? harness.Replace("--navigator=", "") : harness + how) + " --region=canvas");
                    Until(() => Covers(app.CanvasRect(0)), 15000);
                    Pump(900);
                    Check(Overlays().Count == 1 && Covers(app.CanvasRect(0)), "with " + (how == "" ? "navigator=banana in the settings" : "--navigator=" + how) + ", neither is covered", AllRects());
                    StopNv();
                }
                File.Delete(Path.Combine(_sandbox, "AbodeNightView.ini"));
            }
        }
        Pump(300);
    }

    /// <summary>
    /// Documents in windows of their own, beside one in the application's window. Nothing is read
    /// here, either.
    /// </summary>
    static void Floating()
    {
        Say("  Documents that float");
        Say("  ------------------------------------------------------------------");
        StopNv();
        Pump(200);
        SearchedAgain();
        string harness = "--on --products=none --adapter=harness:Harness:Audit:" + SyntheticApp.FrameClass +
                         ":photoshop --strength=" + _strength + " --zmode=owned --navigator=on --region=";
        using (var app = new SyntheticApp("Harness A", new Rectangle(60, 60, 1240, 760), 1))
        using (var one = new StandInFloat(app, new Rectangle(500, 300, 640, 420)))
        using (var two = new StandInFloat(app, new Rectangle(700, 180, 520, 380)))
        {
            one.Show();
            _nv = Start(harness + "canvas");
            Native.RECT docked = app.CanvasRect(0);
            bool ready = Await(delegate(List<IntPtr> o) { return Covers(docked) && Covers(one.Canvas); }, 15000);
            Check(ready, "a document that floats is covered exactly, like the one in the application's window",
                  "want " + one.Canvas + " and " + docked + ", have " + AllRects());
            if (!ready) return;
            IntPtr page = OverlayOver(docked), ov = OverlayOver(one.Canvas);
            Check(Overlays().Count == 2 && Native.GetWindow(ov, Native.GW_OWNER) == one.Handle && IsAbove(ov, one.Handle) &&
                  Native.GetWindow(page, Native.GW_OWNER) == app.Frame && IsAbove(one.Handle, page) && IsAbove(page, app.Frame),
                  "each overlay belongs to the window of its document, and the one on the page is under the document that floats", OverlayCount());

            var pageSeen = new Watcher(() => Native.IsWindowVisible(page) && Native.RectOf(page).Same(docked) && IsAbove(page, app.Frame));
            Times shown = new Times(), hidden = new Times(), moves = new Times(), sizes = new Times();
            for (int i = 0; i < 6; i++)
            {
                two.Show();
                shown.Add(Until(() => Covers(two.Canvas), 2000, pageSeen));
                Pump(120, pageSeen);
                two.Hide();
                hidden.Add(Until(() => Overlays().Count == 2, 2000, pageSeen));
                Pump(120, pageSeen);
            }
            Check(shown.AtOnce && hidden.AtOnce, "taken out of its tabs, one is covered at once, and closed, it takes its overlay along", "6 times, " + shown + ", and " + hidden);
            two.Show();
            Until(() => Covers(two.Canvas), 2000);
            for (int i = 1; i <= 10; i++)
            {
                two.SetBounds(new Rectangle(700 - 14 * i, 180 + 9 * i, 520, 380));
                moves.Add(Until(() => Covers(two.Canvas), 1000, pageSeen));
            }
            Check(moves.AtOnce, "it follows that window at once when it is moved", "10 times, " + moves);
            // Larger and smaller, as with a corner that is dragged. The canvas gets its size last,
            // after everything that is tracked, and its own event has to do.
            for (int i = 1; i <= 12; i++)
            {
                int by = i <= 6 ? i : 12 - i;
                two.SetBounds(new Rectangle(560, 270, 520 + 12 * by, 380 + 10 * by), () => Pump(40, pageSeen));
                sizes.Add(Until(() => Covers(two.Canvas), 1000, pageSeen));
            }
            Check(sizes.AtOnce, "and when it is resized, although the canvas gets its place after everything else", "12 times, " + sizes);
            Check(pageSeen.Missed == 0, "all the while, the overlay in the application's window is not disturbed", pageSeen.ToString());
            TakenAlong(app, one);
            page = OverlayOver(app.CanvasRect(0));
            docked = app.CanvasRect(0);

            // A document that floats can get under what lies on another one, as a dialog does that
            // opens while its application is in the background. It would be dimmed twice then.
            foreach (var above in new[] { new { Name = "that on the page", Top = page }, new { Name = "that on the other one", Top = OverlayOver(one.Canvas) } })
            {
                bool over = false;
                for (int i = 0; i < 5 && !over; i++)
                {
                    Native.SetWindowPos(two.Handle, above.Top, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
                    over = IsAbove(above.Top, two.Handle);
                }
                double ms = HowLongAbove(above.Top, two.Handle);
                Check(over && ms <= 400, "a document that has got under another overlay, " + above.Name + ", is above it again soon", over ? "after " + Ms(ms) : "it could not be put there");
            }
            if (!_windowsOnly) ClickingBetween(app, one, two);
            two.Hide();
            Until(() => Overlays().Count == 2, 2000);

            // The Navigator is there for whatever document there is.
            app.PanelWidth = 420;
            app.SetViewportCount(0);
            Native.RECT c = app.ClientRect;
            using (var panel = new StandInPanels(app, false, new Rectangle(c.W - 410, 40, 380, 520)))
            {
                foreach (string region in new[] { Region.Canvas, Region.Client })
                {
                    if (region == Region.Client) { StopNv(); _nv = Start(harness + region); }
                    using (var fly = region == Region.Canvas ? null : new StandInPanels(app, true, new Rectangle(140, 160, 260, 330)))
                    {
                        if (fly != null) fly.Show();
                        double t = Until(() => fly == null ? Covers(panel.Page) && Covers(one.Canvas) : Covers(fly.Page) && Covers(Native.ClientRectOnScreen(one.Handle)), 8000);
                        Check(t >= 0, "with a document that floats and none in the application's window, the Navigator is covered, with the region " + region, AllRects());
                        // Minimized, it is still open. The panel stays, because the application's window does.
                        Func<bool> still = () => Covers(fly == null ? panel.Page : fly.Page);
                        HarnessNative.ShowWindow(one.Handle, 7 /*SW_SHOWMINNOACTIVE*/);
                        var seen = new Watcher(still);
                        Pump(2600, seen);
                        bool small = Native.IsIconic(one.Handle);
                        // Nothing is known of what was in it when the program is started, or when it has
                        // forgotten everything, as it does when the screen has been locked.
                        StopNv();
                        _nv = Start(harness + region);
                        t = Until(still, 8000);
                        Check(t >= 0 && Native.IsIconic(one.Handle), "and is covered when the program is started while that is minimized", t < 0 ? AllRects() : Ms(t));
                        HarnessNative.ShowWindow(one.Handle, 4 /*SW_SHOWNOACTIVATE*/);
                        t = Until(() => fly == null ? Covers(one.Canvas) : Covers(Native.ClientRectOnScreen(one.Handle)), 3000);
                        Check(small && seen.Missed == 0 && t >= 0 && still(), "and stays covered while that is minimized", seen + ", and the document is covered again after " + Ms(t));
                        one.Hide();
                        t = Until(() => !Covers(fly == null ? panel.Page : fly.Page), 5000);
                        Check(t >= 0, "and is not when that has closed as well", t < 0 ? AllRects() : Ms(t));
                        one.Show();
                    }
                }
            }
        }
        StopNv();
        Pump(300);
    }

    [DllImport("ntdll.dll")] static extern int NtSuspendProcess(IntPtr process);
    [DllImport("ntdll.dll")] static extern int NtResumeProcess(IntPtr process);

    /// <summary>What the application does before the program under test gets to look. Nothing in it may
    /// raise, show, or hide a window that owns an overlay: Windows would wait for the program.</summary>
    static void WhileHeldUp(Action act)
    {
        NtSuspendProcess(_nv.Handle);
        try { act(); } finally { NtResumeProcess(_nv.Handle); }
    }

    /// <summary>
    /// A document that is dragged from the tabs of the application's window to one that floats, and
    /// back, and takes its view along. By the time the program looks, that is as valid as before,
    /// but in another window.
    /// </summary>
    static void TakenAlong(SyntheticApp app, StandInFloat other)
    {
        var moved = new Times();
        string wrong = null;
        for (int i = 0; i < 12; i++)
        {
            IntPtr given = IntPtr.Zero;
            Action away = delegate { given = app.GiveDocument(other.Group); other.ShowDocument(false); };
            if (i % 2 == 0) WhileHeldUp(away); else away();
            Func<Native.RECT> there = () => Native.RectOf(Native.GetWindow(given, 5 /*GW_CHILD*/));
            double t = Until(() => Covers(app.CanvasRect(0)) && Covers(there()) && OverlaysOn(app.Frame) == 1 && OverlaysOn(other.Handle) == 1, 700);
            moved.Add(t);
            if (t < 0) wrong = wrong ?? "away " + i + ": want " + app.CanvasRect(0) + " and " + there() + ", have " + AllRects();
            Pump(80);
            Action back = delegate { app.TakeDocument(given); other.ShowDocument(true); };
            if (i % 2 == 0) WhileHeldUp(back); else back();
            t = Until(() => Covers(app.CanvasRect(0)) && Covers(other.Canvas) && OverlaysOn(app.Frame) == 1 && OverlaysOn(other.Handle) == 1, 700);
            moved.Add(t);
            if (t < 0) wrong = wrong ?? "back " + i + ": want " + app.CanvasRect(0) + " and " + other.Canvas + ", have " + AllRects();
            Pump(80);
        }
        Check(moved.Within(700), "a document that takes its view along to another window, and back, leaves no page bright in either, and no overlay behind", wrong ?? "24 times, " + moved);

        // The only one: the main window has no page any more, and must have no overlay, either. It
        // would lie under the one that floats, and stay when that is closed.
        Native.RECT was = app.CanvasRect(0);
        using (var last = new StandInFloat(app, new Rectangle(was.Left + 60, was.Top + 40, 420, 320)))
        {
            last.Show();
            last.ShowDocument(false);
            Until(() => OverlaysOn(last.Handle) == 0, 2000);
            Pump(400);
            WhileHeldUp(delegate { app.GiveDocument(last.Group, true); });
            double t = Until(() => OverlaysOn(app.Frame) == 0 && OverlaysOn(last.Handle) == 1, 1500);
            Check(t >= 0, "and the only document of the main window leaves nothing there when it floats", t < 0 ? OverlaysOn(app.Frame) + " overlays on the main window, " + AllRects() : Ms(t));
            last.Hide();
            t = Until(() => OverlaysOn(last.Handle) + OverlaysOn(app.Frame) == 0, 1500);
            Check(t >= 0 && t <= 100, "nor when it is closed", t < 0 ? AllRects() : Ms(t));
        }
        app.SetViewportCount(1);
        Until(() => Covers(app.CanvasRect(0)), 3000);
    }

    static int OverlaysOn(IntPtr owner) { return Overlays().FindAll(o => Native.GetWindow(o, Native.GW_OWNER) == owner).Count; }

    /// <summary>
    /// A search that is asked for has to come. Here because the view has been hidden and is there
    /// again before the program looks; a choice under Region asks for it in the same way.
    /// </summary>
    static void SearchedAgain()
    {
        string harness = "--on --products=none --adapter=harness:Harness:Audit:" + SyntheticApp.FrameClass + ":photoshop --strength=" + _strength + " --region=canvas";
        using (var app = new SyntheticApp("Harness A", new Rectangle(60, 60, 1240, 760), 1))
        {
            app.PanelWidth = 500;
            app.SetBounds(new Rectangle(60, 60, 1240, 760));
            _nv = Start(harness);
            bool ready = Until(() => Covers(app.CanvasRect(0)), 15000) >= 0;
            Pump(600);
            WhileHeldUp(delegate { HarnessNative.ShowWindow(app.Documents[0], HarnessNative.SW_HIDE); HarnessNative.ShowWindow(app.Documents[0], HarnessNative.SW_SHOWNA); });
            Pump(300);
            Native.RECT beside = app.AddDocumentBeside();
            double t = Until(() => Covers(app.CanvasRect(0)) && Covers(beside), 4000);
            Check(ready && t >= 0, "a second document beside the first one is covered within a few seconds, also after the view of the first one was gone for a moment", t < 0 ? "want " + beside + ", have " + AllRects() : Ms(t));
        }
        StopNv();
        Pump(200);
    }

    /// <summary>
    /// Windows that go and come back, and overlays that are not needed any more.
    ///
    /// An application puts a window that it shows in order together with everything the window
    /// owns. If an overlay is destroyed in that moment, Windows drops the window from the order,
    /// and it stays hidden: a whole application is gone from the screen, with its documents in it.
    /// </summary>
    static void ComingAndGoing()
    {
        Say("  Windows that go and come back");
        Say("  ------------------------------------------------------------------");
        StopNv();
        Pump(200);
        string harness = "--on --products=none --adapter=harness:Harness:Audit:" + SyntheticApp.FrameClass + ":owl --region=canvas --strength=" + _strength + " --zmode=owned";
        using (var app = new SyntheticApp("Harness A", new Rectangle(60, 60, 1240, 760), 2))
        {
            Func<bool> both = () => Covers(app.CanvasRect(0)) && Covers(app.CanvasRect(1));
            // Hidden and shown at once, as to change its style, with a moment between the two or none.
            Func<int, bool> back = ms =>
            {
                HarnessNative.ShowWindow(app.Frame, HarnessNative.SW_HIDE);
                var gap = Stopwatch.StartNew();
                while (gap.Elapsed.TotalMilliseconds < ms) { }
                HarnessNative.ShowWindow(app.Frame, HarnessNative.SW_SHOW);
                if (Native.IsWindowVisible(app.Frame)) return true;
                Pump(100);
                SyntheticApp.Reveal(app.Frame);
                return false;
            };
            _nv = Start(harness);
            bool ready = Until(both, 15000) >= 0;
            int gone = 0;
            var again = new Times();
            for (int i = 0; i < 24; i++)
            {
                Pump(30);
                if (!back(i % 4)) gone++;
                again.Add(Until(both, 3000));
            }
            Check(ready && gone == 0, "a window with two documents that is hidden and shown again at once is there each time", "missing afterward " + gone + " of 24 times");
            Check(again.Within(1000), "and both documents are covered again", "24 times, " + again);

            IntPtr spare = OverlayOver(app.CanvasRect(1));
            app.SetViewportCount(1);
            Until(() => Overlays().Count == 1 && Covers(app.CanvasRect(0)), 3000);
            Pump(300);
            Check(Native.IsWindow(spare) && !Native.IsWindowVisible(spare) && Native.GetWindow(spare, Native.GW_OWNER) == IntPtr.Zero,
                  "an overlay that is not needed any more is hidden and belongs to nobody, and is not destroyed", OverlayCount());
            app.SetViewportCount(2);
            Until(both, 3000);

            // As taskkill does, which posts this to every window of a program.
            IntPtr first = OverlayOver(app.CanvasRect(0));
            PostMessageW(first, HarnessNative.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            Pump(400);
            Check(first != IntPtr.Zero && Native.IsWindow(first) && Covers(app.CanvasRect(0)), "an overlay that is asked to close stays", OverlayCount());

            // The exit, while the application hides and shows its window all the time.
            List<IntPtr> overlays = Overlays();
            TellToExit(_nv);
            var sw = Stopwatch.StartNew();
            double letGo = -1, destroyed = -1, left = -1;
            gone = 0;
            while (sw.ElapsedMilliseconds < 5000 && left < 0)
            {
                double at = sw.Elapsed.TotalMilliseconds;
                if (letGo < 0 && overlays.TrueForAll(o => !Native.IsWindowVisible(o) && Native.GetWindow(o, Native.GW_OWNER) == IntPtr.Zero)) letGo = at;
                if (destroyed < 0 && overlays.Exists(o => !Native.IsWindow(o))) destroyed = at;
                if (_nv.HasExited) left = at;
                if (!back((int)at % 3)) gone++;
                Pump(3);
            }
            Check(gone == 0 && overlays.Count == 2 && letGo >= 0 && letGo <= 500 && destroyed - letGo >= 500 && left >= 0,
                  "at the exit, all overlays are let go of at once and destroyed later, and the window is there all the while",
                  "let go of after " + Ms(letGo) + ", destroyed after " + Ms(destroyed) + ", exited after " + Ms(left) + ", missing " + gone + " times");

            // And another copy can be started before that is over.
            Process last = _nv = Start(harness);
            Until(both, 15000);
            TellToExit(last);
            Until(() => Overlays().Count == 0, 3000);
            _nv = Start(harness);
            bool still = !last.HasExited;
            double t = Until(both, 8000);
            Check(still && t >= 0, "another copy can be started as soon as they are gone", still ? "covered after " + Ms(t) : "the first one had exited already");
        }
        StopNv();
        Pump(200);

        // One view gets its new place, and the others still stick out of a window that has been made
        // smaller. Meanwhile, the program searches the window again, which it does at every eighth look.
        using (var app = new SyntheticApp("Harness A", new Rectangle(60, 60, 1240, 760), 3))
        {
            _nv = Start(harness);
            Func<bool> two = () => Covers(app.CanvasRect(0)) && Covers(app.CanvasRect(1));
            bool ready = Until(() => two() && Covers(app.CanvasRect(2)), 15000) >= 0;
            Pump(600);
            IntPtr second = OverlayOver(app.CanvasRect(1));
            var seen = new Watcher(() => Native.IsWindowVisible(second));
            var follows = new Times();
            for (int i = 1; i <= 6; i++)
            {
                int parts = 0;
                app.SetBounds(new Rectangle(60, 60, 1240, i % 2 == 1 ? 660 : 760), delegate
                {
                    // At last, the third one is closed in the same moment.
                    if (i == 5 && parts++ == 0) HarnessNative.ShowWindow(app.Documents[2], HarnessNative.SW_HIDE);
                    for (int k = 0; k < 12; k++) { app.NudgeDocument(0); Pump(8, seen); }
                });
                follows.Add(Until(two, 4000, seen));
                Pump(100, seen);
            }
            Check(ready && seen.Missed == 0 && follows.Within(400), "of documents side by side, all stay covered while the window is made smaller and larger, also when one is closed meanwhile", seen + "; " + follows);
        }
        StopNv();
        Pump(200);
    }

    /// <summary>As with the shortcut for it, whose number in the program is 4.</summary>
    static void TellToExit(Process program)
    {
        Native.EnumWindows((h, lp) =>
        {
            uint pid; Native.GetWindowThreadProcessId(h, out pid);
            if (pid == (uint)program.Id) PostMessageW(h, 0x0312 /*WM_HOTKEY*/, new IntPtr(4), IntPtr.Zero);
            return true;
        }, IntPtr.Zero);
    }

    /// <summary>
    /// Clicks by turns into the application's window, into two documents that float over it and over
    /// each other, and into another application. Windows raises everything an application owns
    /// together, and keeps the order in it. So this is about what the program does at that moment:
    /// an overlay that it puts too high dims a document that it does not belong to as well.
    /// </summary>
    static void ClickingBetween(SyntheticApp app, StandInFloat one, StandInFloat two)
    {
        two.SetBounds(new Rectangle(400, 200, 520, 380));
        Until(() => Covers(two.Canvas) && Covers(one.Canvas) && Covers(app.CanvasRect(0)), 3000);
        Pump(400);
        IntPtr[] windows = { app.Frame, one.Handle, two.Handle },
                 overlays = { OverlayOver(app.CanvasRect(0)), OverlayOver(one.Canvas), OverlayOver(two.Canvas) };
        Func<bool> right = delegate
        {
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                    if (!IsAbove(overlays[i], windows[i]) || i != j && IsAbove(windows[j], windows[i]) && !IsAbove(windows[j], overlays[i])) return false;
            return true;
        };
        bool before = right(), seesIt = false;
        for (int i = 0; i < 5 && !seesIt; i++)
        {
            Native.SetWindowPos(two.Handle, overlays[0], 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
            seesIt = !right();
        }
        double again = Until(right, 2000);
        Check(before && seesIt && again >= 0, "precondition: each overlay is right over the window of its document, and it is seen when one is not", seesIt ? "put right after " + Ms(again) : "a wrong order was not seen");
        Native.RECT main = app.ClientRect, first = Native.RectOf(one.Handle), second = Native.RectOf(two.Handle);
        var wrong = new Times();
        int there = 0;
        using (var other = new SyntheticApp("Harness B", new Rectangle(1320, 120, 420, 320), 1))
        {
            Native.RECT away = other.ClientRect;
            Pump(300);
            foreach (int at in new[] { 0, 3, 0, 1, 2, 3, 1, 0, 3, 2, 1, 3, 0, 2, 3, 0 })
            {
                if (at == 0) Click(main.Left + 12, main.Top + 12);
                else if (at == 1) Click(first.Right - 20, first.Bottom - 14);
                else if (at == 2) Click(second.Left + 60, second.Top + 12);
                else Click(away.Left + 12, away.Top + 12);
                var seen = new Watcher(right);
                Pump(400, seen);
                if (Native.GetForegroundWindow() == (at == 3 ? other.Frame : windows[at])) there++;
                wrong.Add(400.0 * seen.Missed / Math.Max(1, seen.Looks));
            }
        }
        Check(there == 16, "precondition: each click has brought its window to the front", there + " of 16");
        Check(wrong.AtOnce && right(), "with each click into one of the three, or into another application, no document is dimmed twice for more than a moment", "16 clicks, " + wrong);
    }

    /// <summary>
    /// Acrobat, where the small pages and the previews are windows. Nothing is read there, by the
    /// program or by this test.
    /// </summary>
    static void OfAcrobat()
    {
        Say("  Acrobat: page thumbnails, and previews in dialogs");
        Say("  ------------------------------------------------------------------");
        StopNv();
        Pump(200);
        string harness = "--on --products=none --adapter=harness:Harness:Audit:" + StandInAcrobat.FrameClass +
                         ":acrobat --strength=" + _strength + " --zmode=owned --previews=on ";
        using (var app = new StandInAcrobat(new Rectangle(60, 60, 1240, 760)))
        {
            _nv = Start(harness + "--thumbnails=on", true);
            bool ready = Await(delegate(List<IntPtr> o) { return Covers(app.Page) && Covers(app.Small); }, 15000);
            Check(ready && Overlays().Count == 2, "the page and the small pages beside it are covered exactly, and no other view",
                  "want " + app.Page + " and " + app.Small + ", have " + AllRects());
            if (!ready) return;
            IntPtr page = OverlayOver(app.Page), small = OverlayOver(app.Small);
            Check(Native.GetWindow(small, Native.GW_OWNER) == app.Frame && IsAbove(small, app.Frame), "both overlays belong to the application", null);
            var pageSeen = new Watcher(() => Native.IsWindowVisible(page) && Native.RectOf(page).Same(app.Page) && IsAbove(page, app.Frame));
            Times gone = new Times(), back = new Times(), turned = new Times();
            for (int i = 0; i < 6; i++)
            {
                app.ShowPanel(false, i % 2 == 1);
                gone.Add(Until(() => Overlays().Count == 1, 2000, pageSeen));
                Pump(100, pageSeen);
                app.ShowPanel(true, i % 2 == 1);
                back.Add(Until(() => Covers(app.Small), 2000, pageSeen));
                Pump(100, pageSeen);
            }
            Check(gone.AtOnce && back.AtOnce, "the panel closed, it is uncovered at once, and opened again, it is covered at once, also with another view in it", gone + ", and " + back);
            Check(pageSeen.Missed == 0, "all the while, the overlay on the page is not disturbed", pageSeen.ToString());
            var seen = new Native.RECT();
            Times scrolled = new Times();
            foreach (int up in new[] { 9, 18, 27, 36, 45, 120 })
            {
                app.Scroll(up);
                seen = app.Small;
                seen.Top = Math.Max(seen.Top, app.Page.Top); seen.Bottom = app.Page.Bottom;
                scrolled.Add(Until(() => Covers(seen), 2000, pageSeen));
                Pump(60, pageSeen);
            }
            Check(scrolled.AtOnce, "of small pages that go on beyond the panel, only what can be seen is covered, and at once when that changes", "6 times, " + scrolled);

            for (int i = 0; i < 4; i++)
            {
                app.Organize(true);
                turned.Add(Until(() => Covers(app.Organized) && Overlays().Count == 1, 3000));
                Pump(100);
                app.Organize(false);
                turned.Add(Until(() => Covers(app.Page) && Covers(seen) && Overlays().Count == 2, 3000));
                Pump(100);
            }
            // A document that is gone is waited for, for half a second. Small pages in its place are not.
            Check(turned.Within(300), "in Organize Pages, the pages in the place of the document are covered in a moment, and not twice", "8 times, " + turned);

            using (var second = new StandInAcrobat(new Rectangle(140, 120, 1240, 760)))
            {
                second.Empty();
                Pump(700);
                Times taken = new Times(), rest = new Times();
                string wrong = null;
                for (int i = 0; i < 8; i++)
                {
                    IntPtr to = i % 2 == 0 ? second.Frame : app.Frame;
                    app.TakeAlong(to);
                    // Of the small pages, which have been scrolled, only what can be seen.
                    Func<Native.RECT> pages = () => { Native.RECT r = app.Small, p = app.Page; r.Top = Math.Max(r.Top, p.Top); r.Bottom = Math.Min(r.Bottom, p.Bottom); return r; };
                    Func<Native.RECT, bool> there = r => { IntPtr ov = OverlayOver(r); return ov != IntPtr.Zero && Native.GetWindow(ov, Native.GW_OWNER) == to && IsAbove(ov, to); };
                    double ms = Until(() => there(app.Page) && there(pages()), 3000);
                    taken.Add(ms);
                    if (ms < 0) wrong = wrong ?? "to " + (to == app.Frame ? "the first" : "the other") + ": want " + app.Page + " and " + pages() + ", have " + AllRects();
                    rest.Add(Until(() => Overlays().Count == 2, 2000));
                    Pump(150 + 70 * i);
                }
                Check(rest.Within(1000), "a page that is taken along to another window leaves no overlay behind for longer than a view is waited for", "8 times, " + rest);
                Check(taken.AtOnce, "and it and the small pages with it are covered there at once", "8 times, " + taken + (wrong == null ? "" : "; " + wrong));
            }
            Until(() => Overlays().Count == 2, 3000);

            // --- its dialogs ------------------------------------------------
            foreach (var layout in MadeUpDialog.OfAcrobat())
                using (var d = new StandInDialog(app.Frame, layout, 240, null, 180, 90))
                {
                    int previews = layout.Name == "Add Header and Footer" ? 2 : 1;
                    d.Show();
                    double on = Until(() => { for (int i = 0; i < previews; i++) if (!Covers(d.ControlAt(i))) return false; return true; }, 3000, pageSeen);
                    var still = new Watcher(() => Overlays().Count == 2 + previews && Covers(d.ControlAt(0)));
                    Pump(700, still, pageSeen);
                    IntPtr ov = OverlayOver(d.ControlAt(0));
                    bool owned = ov != IntPtr.Zero && Native.GetWindow(ov, Native.GW_OWNER) == d.Handle && IsAbove(ov, d.Handle);
                    d.Hide();
                    double off = Until(() => Overlays().Count == 2, 2000, pageSeen);
                    Check(on >= 0 && on <= 300 && still.Missed == 0 && owned && off >= 0 && off <= 100,
                          "the preview in " + layout.Name + " is covered by its place, and nothing else in it, until the dialog is gone", "after " + Ms(on) + ", gone after " + Ms(off));
                }

            // --- off --------------------------------------------------------
            foreach (string how in new[] { "off", "sure", "" })
            {
                StopNv();
                File.WriteAllText(Path.Combine(_sandbox, "AbodeNightView.ini"), "schema=3\r\nthumbnails=" + (how == "" ? "banana" : "on") + "\r\n");
                _nv = Start(harness.Replace("--previews=on ", "") + (how == "" ? "" : "--thumbnails=" + how));
                Until(() => Covers(app.Page), 15000);
                using (var d = new StandInDialog(app.Frame, MadeUpDialog.OfAcrobat()[0], 240, null, 180, 90))
                {
                    d.Show();
                    Pump(900);
                    Check(Overlays().Count == 1 && Covers(app.Page), "with " + (how == "" ? "thumbnails=banana in the settings" : "--thumbnails=" + how) + ", and nothing about previews, only the page is covered", AllRects());
                }
            }
            StopNv();
            File.Delete(Path.Combine(_sandbox, "AbodeNightView.ini"));
            _nv = Start(harness + "--thumbnails=on --region=client");
            double t = Until(() => Covers(app.Client), 15000);
            Pump(900);
            Check(t >= 0 && Overlays().Count == 1, "where the whole window is dimmed, the small pages are not dimmed twice", AllRects());
        }
        StopNv();
        Pump(300);
    }

    /// <summary>
    /// Whose name is asked for when the windows are searched, and for how long it is kept. An
    /// Adobe application that gets the number of a process that has ended would have its name.
    /// And which windows count in a dialog. The program under test does not run here.
    /// </summary>
    static void AskingWindows()
    {
        Say("  What the windows say");
        Say("  ------------------------------------------------------------------");
        StopNv();
        var kept = (Dictionary<uint, string>)typeof(TargetRegistry).GetField("_pidNames", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
        var photoshop = new[] { TargetRegistry.ById("photoshop") };
        // As it comes, only who has a large window is asked for its name, in case that is an Adobe
        // application of an unknown version. With the previews on, so is who has a dialog of a class
        // that Photoshop uses. The other program has both.
        foreach (bool dialogs in new[] { false, true })
        {
            Action search = delegate
            {
                List<DetectedFrame> frames = TargetRegistry.Discover(photoshop, dialogs ? new List<DetectedDialog>() : null);
                if (!dialogs) TargetRegistry.Survey(photoshop, frames);
            };
            TargetRegistry.ForgetAll();
            IntPtr dialog;
            using (Process other = Elsewhere(out dialog))
            {
                uint pid = (uint)other.Id;
                search();
                bool asked = kept.ContainsKey(pid);
                other.Kill();
                other.WaitForExit(3000);
                Until(() => !Native.IsWindow(dialog), 3000);
                search();
                Check(asked && !kept.ContainsKey(pid), "the name of a program is forgotten with its last window, with the previews " + (dialogs ? "on" : "off"),
                      asked ? null : "it was never asked for");
            }
        }
        using (var app = new SyntheticApp("Harness A", new Rectangle(60, 60, 940, 720), 1))
        using (var d = new StandInDialog(app.Frame, MadeUpDialog.CurvesOf2027(), 50, null, 180, 110))
        {
            d.Show();
            TargetRegistry.Discover(photoshop, new List<DetectedDialog>());
            Check(!kept.ContainsKey((uint)Process.GetCurrentProcess().Id), "and nobody asks for it because of a standard dialog, which every program has", null);
        }

        // Which windows in a dialog are left out of its picture: those of an unknown class, and a
        // static that is large enough to be there to show something.
        using (var app = new SyntheticApp("Harness A", new Rectangle(60, 60, 940, 720), 1))
        using (var d = new StandInDialog(app.Frame, new MadeUpDialog("statics", 500, 400, true, "Static 20 20 99 200; Static 140 20 120 120; Button 300 20 120 120; Liquify_D3D12Window 300 200 40 40"), 50, null, 180, 110))
        {
            d.Show();
            List<DialogControl> all = DialogPicture.WindowsIn(d.Handle, Native.ClientRectOnScreen(d.Handle), photoshop[0]), left = all.FindAll(w => w.LeftOut);
            Check(all.Count == 4 && left.Count == 2 && left[0].Class == "Static" && left[0].Rect.W == left[0].Rect.H && left[1].Class == "Liquify_D3D12Window",
                  "in a dialog, a large static and a window of an unknown class are left out of its picture", string.Join(", ", left.ConvertAll(w => w.Class + " " + w.Rect).ToArray()));
        }
        Pump(300);
    }

    static double HowLongAbove(IntPtr overlay, IntPtr window)
    {
        var sw = Stopwatch.StartNew();
        while (IsAbove(overlay, window) && sw.ElapsedMilliseconds < 1000) Pump(1);
        return sw.Elapsed.TotalMilliseconds;
    }

    /// <summary>Raise the frame twenty times and count how often that put it over
    /// the overlay. Looked at at once: the repair takes milliseconds, and those
    /// are the flicker.</summary>
    static int BareAfterClicks(SyntheticApp app, IntPtr ov, int pause = 40)
    {
        int bare = 0;
        for (int i = 0; i < 20; i++)
        {
            app.RaiseOver(ov);
            if (!IsAbove(ov, app.Frame)) bare++;
            Pump(pause);
        }
        return bare;
    }

    static string OverlayCount()
    { return Wording.Count(Overlays().Count, "overlay", "overlays"); }

    static string First()
    {
        var o = Overlays();
        return o.Count == 0 ? "(none)" : Native.RectOf(o[0]).ToString();
    }

    /// <summary>Is some visible overlay exactly on this rectangle?</summary>
    static bool Covers(Native.RECT r)
    {
        if (r.IsEmpty) return false;
        foreach (IntPtr h in Overlays()) if (Native.RectOf(h).Same(r)) return true;
        return false;
    }

    static IntPtr OverlayOver(Native.RECT r)
    {
        foreach (IntPtr h in Overlays()) if (Native.RectOf(h).Same(r)) return h;
        return IntPtr.Zero;
    }
}

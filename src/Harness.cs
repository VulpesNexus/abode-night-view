// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 Vixen420
//
// Abode Night View is free software: you may redistribute it and/or modify it
// under the terms of the GNU General Public License as published by the Free
// Software Foundation, either version 3 of the License, or (at your option) any
// later version. It comes with ABSOLUTELY NO WARRANTY. See the file LICENSE, or
// <https://www.gnu.org/licenses/>, for the full text.

// ============================================================================
//  Abode Night View - synthetic Adobe-shaped windows for the audit
// ----------------------------------------------------------------------------
//  Why raw Win32 and not WinForms
//      The adapters recognize a product by its frame window CLASS and validate
//      the viewport by its structural relationship -- an OWL.Document whose
//      parent is an OWL.TabGroup. To test that machinery mechanically, the
//      harness has to be able to produce windows with exactly those class names.
//      WinForms cannot: NativeWindow rewrites a requested class name into
//      "WindowsForms10.<name>.app.0.<hash>", so a Control claiming to be
//      "OWL.Document" registers as something else and the thing under test is
//      never exercised. RegisterClassW takes the name it is given.
//
//      Window classes are per-process unless CS_GLOBALCLASS is set, and it is
//      not set here, so registering "OWL.Document" inside the audit process
//      cannot affect Adobe or anything else on the machine.
//
//  What it builds, per frame:
//
//      NVHarnessFrame                       top-level, movable, resizable
//        OWL.Dock                           one per viewport, side by side
//          OWL.TabPane
//            OWL.TabGroup
//              OWL.Document                 <- what the adapter must find
//                NVHarnessInner             <- inset like a scrollbar; the canvas
//
//  The inner canvas paints the same six-level step wedge the single-window
//  target does, so photometry works per viewport rather than per application.
//
//  And over it, owned by the frame, a dialog as Photoshop builds one:
//
//      PSFloatC                             a title bar, and for some a size grip
//        PSViewC                            fills it; the preview is painted here
//          Static, Edit, ComboBox, ...      real controls
//
//      StandardMultiplugin_WindowClass      the older filters: the preview is painted
//        ScrollBar, Edit, Button, ...       into the window itself
//      PSFilter_WindowClass                 the Filter Gallery, which is built like them
//
//  Not shipped. Development tree only.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;

internal static class HarnessNative
{
    public delegate IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wp, IntPtr lp);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct WNDCLASS
    {
        public uint style;
        public WndProc lpfnWndProc;
        public int cbClsExtra, cbWndExtra;
        public IntPtr hInstance, hIcon, hCursor, hbrBackground;
        [MarshalAs(UnmanagedType.LPWStr)] public string lpszMenuName;
        [MarshalAs(UnmanagedType.LPWStr)] public string lpszClassName;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PAINTSTRUCT
    {
        public IntPtr hdc;
        public int fErase;
        public Native.RECT rcPaint;
        public int fRestore, fIncUpdate;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] rgbReserved;
    }

    [DllImport("user32.dll")] public static extern IntPtr SetParent(IntPtr h, IntPtr parent);
    [DllImport("user32.dll")] public static extern bool EnableWindow(IntPtr h, bool on);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern ushort RegisterClassW(ref WNDCLASS c);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr CreateWindowExW(uint exStyle, string cls, string name, uint style,
        int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr DefWindowProcW(IntPtr h, uint msg, IntPtr wp, IntPtr lp);
    [DllImport("user32.dll")] public static extern bool DestroyWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr h, int x, int y, int w, int hh, bool repaint);
    [DllImport("user32.dll")] public static extern bool InvalidateRect(IntPtr h, IntPtr r, bool erase);
    [DllImport("user32.dll")] public static extern IntPtr BeginPaint(IntPtr h, out PAINTSTRUCT ps);
    [DllImport("user32.dll")] public static extern bool EndPaint(IntPtr h, ref PAINTSTRUCT ps);
    [DllImport("user32.dll")] public static extern int FillRect(IntPtr dc, ref Native.RECT r, IntPtr brush);
    [DllImport("user32.dll")] public static extern IntPtr LoadCursorW(IntPtr inst, IntPtr name);
    [DllImport("user32.dll")] public static extern bool UpdateWindow(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr CallWindowProcW(IntPtr was, IntPtr h, uint msg, IntPtr wp, IntPtr lp);
    [DllImport("gdi32.dll")] public static extern int SetDIBitsToDevice(IntPtr dc, int x, int y, uint w, uint h,
        int fromX, int fromY, uint first, uint lines, int[] bits, int[] head, uint usage);
    [DllImport("gdi32.dll")] public static extern int ExcludeClipRect(IntPtr dc, int left, int top, int right, int bottom);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateSolidBrush(int color);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr o);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr GetModuleHandleW(string n);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr security, uint how, uint flags, IntPtr template);
    [DllImport("kernel32.dll")]
    static extern bool DeviceIoControl(IntPtr file, uint code, byte[] given, int size, byte[] back, int room, out int got, IntPtr overlapped);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

    /// <summary>
    /// Let every attempt to open this file fail, as with one that is only in the cloud while the
    /// program for that is not running. Windows leaves such a file to whoever has marked it, and
    /// nobody knows this mark. It can still be deleted.
    /// </summary>
    public static bool MakeUnreadable(string file)
    {
        var mark = new byte[28];                                      // tag, length of the data, whose it is, data
        BitConverter.GetBytes(0x1234u).CopyTo(mark, 0);
        BitConverter.GetBytes((ushort)4).CopyTo(mark, 4);
        new Guid("5b1f7c2e-3a52-4c1d-9d0f-6f0a9b1c2d3e").ToByteArray().CopyTo(mark, 8);
        IntPtr h = CreateFileW(file, 0x40000000 /*GENERIC_WRITE*/, 0, IntPtr.Zero, 3 /*OPEN_EXISTING*/, 0x02200000 /*the file itself*/, IntPtr.Zero);
        if (h == new IntPtr(-1)) return false;
        int got;
        bool ok = DeviceIoControl(h, 0x000900A4 /*FSCTL_SET_REPARSE_POINT*/, mark, mark.Length, null, 0, out got, IntPtr.Zero);
        CloseHandle(h);
        return ok;
    }

    public const uint WS_OVERLAPPEDWINDOW = 0x00CF0000, WS_CHILD = 0x40000000,
                      WS_VISIBLE = 0x10000000, WS_POPUP = 0x80000000,
                      WS_CLIPCHILDREN = 0x02000000, WS_CLIPSIBLINGS = 0x04000000,
                      WS_BORDER = 0x00800000;
    public const uint WM_PAINT = 0x000F, WM_ERASEBKGND = 0x0014, WM_CLOSE = 0x0010,
                      WM_DESTROY = 0x0002, WM_SIZE = 0x0005, WM_LBUTTONDOWN = 0x0201;

    /// <summary>To a window of the harness: take no message for wParam milliseconds,
    /// as a program that hangs.</summary>
    public const uint WM_HANG = 0x8001;

    /// <summary>To a stand-in dialog: be busy for wParam milliseconds, close, and be busy
    /// for lParam more.</summary>
    public const uint WM_BUSY = 0x8002;

    /// <summary>To a stand-in dialog: become wParam pixels wider, and be busy for lParam
    /// milliseconds before painting that.</summary>
    public const uint WM_GROW = 0x8003;

    /// <summary>To a stand-in dialog: move to wParam from the left edge of the desktop, and be
    /// busy for lParam milliseconds before painting anything.</summary>
    public const uint WM_COME = 0x8004;

    /// <summary>To a stand-in dialog: become wParam pixels wider, say that this has been painted,
    /// and draw it lParam milliseconds later.</summary>
    public const uint WM_CLAIM = 0x8005;
    public const int GWLP_WNDPROC = -4;
    public const int SW_SHOW = 5, SW_SHOWNA = 8, SW_HIDE = 0, SW_MINIMIZE = 6, SW_RESTORE = 9;
    public static readonly IntPtr IDC_ARROW = new IntPtr(32512);

    public static int Bgr(int r, int g, int b) { return r | (g << 8) | (b << 16); }
}

/// <summary>
/// One synthetic Adobe-shaped application window. Everything the audit needs to
/// do to it -- move it, resize it, add a document, close a document, raise it
/// without its owned windows, put an owned dialog over it -- is a method here,
/// so the multi-target behavior can be tested without touching Adobe at all.
/// </summary>
internal sealed class SyntheticApp : IDisposable
{
    public const string FrameClass = "NVHarnessFrame";
    internal const string InnerClass = "NVHarnessInner";
    private const string PopupClass = "NVHarnessPopup";

    public static readonly int[] Levels = { 0, 32, 64, 128, 192, 255 };

    private static bool _registered;
    private static HarnessNative.WndProc _proc;      // must outlive every window
    private static readonly Dictionary<IntPtr, int> _fill = new Dictionary<IntPtr, int>();
    private static readonly Dictionary<IntPtr, bool> _wedge = new Dictionary<IntPtr, bool>();

    /// <summary>The views of the stand-in dialogs, which paint themselves.</summary>
    internal static readonly Dictionary<IntPtr, StandInDialog> Dialogs = new Dictionary<IntPtr, StandInDialog>();

    public IntPtr Frame { get; private set; }
    public readonly List<IntPtr> Documents = new List<IntPtr>();
    private readonly List<IntPtr> _all = new List<IntPtr>();
    private readonly List<IntPtr> _popups = new List<IntPtr>();
    private int _viewports;

    /// <summary>Room at the right that the documents leave to panels.</summary>
    public int PanelWidth;

    /// <summary>No scroll bars: the canvas is as large as the view it is in. So it is in Illustrator
    /// while the edge of a dock is dragged.</summary>
    public bool CanvasFills;

    /// <summary>What a window of the harness is filled with.</summary>
    internal static void Fill(IntPtr h, int color) { _fill[h] = color; }

    // ------------------------------------------------------------- registration

    internal static void EnsureClasses()
    {
        if (_registered) return;
        _registered = true;
        _proc = Proc;
        IntPtr inst = HarnessNative.GetModuleHandleW(null);
        IntPtr cursor = HarnessNative.LoadCursorW(IntPtr.Zero, HarnessNative.IDC_ARROW);

        // The Adobe names are deliberate: the adapter under test matches on them.
        foreach (string name in new[] { FrameClass, InnerClass, PopupClass, AuditTarget.TargetClass,
                                        "OWL.Dock", "OWL.TabPane", "OWL.TabGroup", "OWL.Document",
                                        StandInDialog.DialogClass, StandInDialog.ViewClass,
                                        "StandardMultiplugin_WindowClass", "PSFilter_WindowClass",
                                        "Liquify_D3D12Window", "CRProxyPane", "CRHistogram", StandInDialog.PaneClass,
                                        "OWL.Palette", "OWL.ResizeGripper", "OWL.FrameDrawer", "OWL.ShadowView", "OWL.DocumentWindow",
                                        "GroupBox", StandInAcrobat.FrameClass, "AVL_AVView" })
        {
            var wc = new HarnessNative.WNDCLASS
            {
                style = 0x0003,                     // CS_HREDRAW | CS_VREDRAW
                lpfnWndProc = _proc,
                hInstance = inst,
                hCursor = cursor,
                hbrBackground = IntPtr.Zero,        // WM_PAINT does all of it
                lpszClassName = name,
            };
            HarnessNative.RegisterClassW(ref wc);
        }
    }

    private static IntPtr Proc(IntPtr h, uint msg, IntPtr wp, IntPtr lp)
    {
        if (msg == HarnessNative.WM_ERASEBKGND) return new IntPtr(1);
        StandInDialog dialog;
        Dialogs.TryGetValue(h, out dialog);
        if (dialog != null && msg == HarnessNative.WM_LBUTTONDOWN)
        {
            dialog.Clicks++;
            if (dialog.Clicked != null) dialog.Clicked();
        }
        if (dialog == null && msg == HarnessNative.WM_LBUTTONDOWN) StandInFloat.Clicked(h);
        if (dialog != null && msg == HarnessNative.WM_SIZE && h == dialog.Handle) dialog.Arrange();
        if (msg == HarnessNative.WM_HANG) System.Threading.Thread.Sleep(wp.ToInt32());
        if (dialog != null && msg == HarnessNative.WM_BUSY)
        {
            System.Threading.Thread.Sleep(wp.ToInt32());
            dialog.Dispose();
            System.Threading.Thread.Sleep(lp.ToInt32());
            return IntPtr.Zero;
        }
        if (dialog != null && msg == HarnessNative.WM_GROW)
        {
            dialog.GrowAndPaintLater(wp.ToInt32(), lp.ToInt32());
            return IntPtr.Zero;
        }
        if (dialog != null && msg == HarnessNative.WM_CLAIM)
        {
            dialog.GrowAndDrawLater(wp.ToInt32(), lp.ToInt32());
            return IntPtr.Zero;
        }
        if (dialog != null && msg == HarnessNative.WM_COME)
        {
            // Not with MoveWindow, which has a window paint itself before it returns.
            Native.SetWindowPos(dialog.Handle, IntPtr.Zero, wp.ToInt32(), Native.RectOf(dialog.Handle).Top, 0, 0,
                                Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
            System.Threading.Thread.Sleep(lp.ToInt32());
            return IntPtr.Zero;
        }
        if (msg == HarnessNative.WM_PAINT)
        {
            HarnessNative.PAINTSTRUCT ps;
            IntPtr dc = HarnessNative.BeginPaint(h, out ps);
            Native.RECT c; Native.GetClientRect(h, out c);
            bool wedge;
            if (dialog != null) dialog.Paint(h, dc);
            else if (_wedge.TryGetValue(h, out wedge) && wedge && ShowsPage) PaintPage(dc, c);
            else if (_wedge.TryGetValue(h, out wedge) && wedge) PaintWedge(dc, c);
            else
            {
                int col;
                if (!_fill.TryGetValue(h, out col)) col = HarnessNative.Bgr(40, 40, 40);
                IntPtr br = HarnessNative.CreateSolidBrush(col);
                HarnessNative.FillRect(dc, ref c, br);
                HarnessNative.DeleteObject(br);
            }
            HarnessNative.EndPaint(h, ref ps);
            return IntPtr.Zero;
        }
        return HarnessNative.DefWindowProcW(h, msg, wp, lp);
    }

    /// <summary>
    /// Horizontal bands of exact 8-bit gray, so one capture of the canvas contains
    /// every input level we want to measure and the output for each is the mean of
    /// a large uniform region rather than a single pixel.
    /// </summary>
    private static void PaintWedge(IntPtr dc, Native.RECT c)
    {
        int n = Levels.Length;
        for (int i = 0; i < n; i++)
        {
            var band = new Native.RECT
            {
                Left = 0,
                Top = c.H * i / n,
                Right = c.W,
                Bottom = c.H * (i + 1) / n,
            };
            IntPtr br = HarnessNative.CreateSolidBrush(
                HarnessNative.Bgr(Levels[i], Levels[i], Levels[i]));
            HarnessNative.FillRect(dc, ref band, br);
            HarnessNative.DeleteObject(br);
        }
    }

    /// <summary>A white page on a gray pasteboard instead of the wedge.</summary>
    internal static bool ShowsPage;

    private static void PaintPage(IntPtr dc, Native.RECT c)
    {
        var page = new Native.RECT { Left = c.W / 4, Top = c.H / 4, Right = c.W * 3 / 4, Bottom = c.H * 3 / 4 };
        foreach (var part in new[] { new KeyValuePair<Native.RECT, int>(c, 60), new KeyValuePair<Native.RECT, int>(page, 255) })
        {
            Native.RECT r = part.Key;
            IntPtr br = HarnessNative.CreateSolidBrush(HarnessNative.Bgr(part.Value, part.Value, part.Value));
            HarnessNative.FillRect(dc, ref r, br);
            HarnessNative.DeleteObject(br);
        }
    }

    // ------------------------------------------------------------- construction

    public SyntheticApp(string title, Rectangle rect, int viewports)
    {
        EnsureClasses();
        IntPtr inst = HarnessNative.GetModuleHandleW(null);
        Frame = HarnessNative.CreateWindowExW(0, FrameClass, title,
            HarnessNative.WS_OVERLAPPEDWINDOW | HarnessNative.WS_CLIPCHILDREN |
            HarnessNative.WS_CLIPSIBLINGS,
            rect.X, rect.Y, rect.Width, rect.Height, IntPtr.Zero, IntPtr.Zero, inst, IntPtr.Zero);
        _fill[Frame] = HarnessNative.Bgr(32, 32, 32);
        Reveal(Frame);
        SetViewportCount(viewports);
    }

    /// <summary>The first ShowWindow of a process obeys whoever started it, and a
    /// launcher that starts programs hidden has said "hide". The second does as it
    /// is told.</summary>
    internal static void Reveal(IntPtr h)
    {
        HarnessNative.ShowWindow(h, HarnessNative.SW_SHOW);
        HarnessNative.ShowWindow(h, HarnessNative.SW_SHOW);
    }

    /// <summary>Open or close documents. This is the tabbed/tiled case, mechanically.</summary>
    public void SetViewportCount(int n)
    {
        foreach (IntPtr h in _all) HarnessNative.DestroyWindow(h);
        _all.Clear(); Documents.Clear(); _behind = IntPtr.Zero;
        _viewports = Math.Max(0, n);
        Layout();
    }

    public int ViewportCount { get { return _viewports; } }

    private void Layout(Action before = null)
    {
        Native.RECT client = Native.ClientRectOnScreen(Frame);
        int w = client.W, h = client.H;
        if (_viewports <= 0 || w <= 0 || h <= 0) return;

        // Leave a strip of application chrome on all four sides, so a viewport is
        // never the whole client area -- an overlay that covered the chrome would
        // otherwise pass a test it should fail.
        const int chrome = 40;
        int usableW = w - chrome * 2 - PanelWidth, usableH = h - chrome * 2;
        if (usableW <= 40 || usableH <= 40) return;

        bool rebuild = Documents.Count != _viewports;
        int colW = usableW / _viewports;

        for (int i = 0; i < _viewports; i++)
        {
            int x = chrome + i * colW, y = chrome;
            int cw = colW - 8, ch = usableH;

            if (rebuild)
            {
                IntPtr inst = HarnessNative.GetModuleHandleW(null);
                uint child = HarnessNative.WS_CHILD | HarnessNative.WS_VISIBLE |
                             HarnessNative.WS_CLIPCHILDREN | HarnessNative.WS_CLIPSIBLINGS;

                IntPtr dock = HarnessNative.CreateWindowExW(0, "OWL.Dock", "", child,
                    x, y, cw, ch, Frame, IntPtr.Zero, inst, IntPtr.Zero);
                IntPtr pane = HarnessNative.CreateWindowExW(0, "OWL.TabPane", "", child,
                    0, 0, cw, ch, dock, IntPtr.Zero, inst, IntPtr.Zero);
                IntPtr group = HarnessNative.CreateWindowExW(0, "OWL.TabGroup", "", child,
                    0, 0, cw, ch, pane, IntPtr.Zero, inst, IntPtr.Zero);
                _fill[dock] = _fill[pane] = _fill[group] = HarnessNative.Bgr(64, 64, 64);
                _all.Add(dock); _all.Add(pane); _all.Add(group);
                Documents.Add(MakeDocument(group, cw - 2, ch - 25, child));
            }
            else
            {
                IntPtr doc = Documents[i];
                IntPtr group = Native.GetParent(doc);
                IntPtr pane = Native.GetParent(group);
                IntPtr dock = Native.GetParent(pane);
                HarnessNative.MoveWindow(dock, x, y, cw, ch, true);
                HarnessNative.MoveWindow(pane, 0, 0, cw, ch, true);
                HarnessNative.MoveWindow(group, 0, 0, cw, ch, true);
                HarnessNative.MoveWindow(doc, 1, 24, cw - 2, ch - 25, true);
                IntPtr inner = Native.GetWindow(doc, 5 /*GW_CHILD*/);
                if (before != null) before();
                if (inner != IntPtr.Zero)
                    HarnessNative.MoveWindow(inner, 0, 0, cw - 2 - (CanvasFills ? 0 : 16), ch - 25 - (CanvasFills ? 0 : 16), true);
            }
        }
    }

    private IntPtr MakeDocument(IntPtr group, int w, int h, uint style)
    {
        IntPtr inst = HarnessNative.GetModuleHandleW(null);
        // The document is inset inside the tab group, exactly as the tab strip
        // insets it in a real Adobe window.
        IntPtr doc = HarnessNative.CreateWindowExW(0, "OWL.Document", "", style,
            1, 24, w, h, group, IntPtr.Zero, inst, IntPtr.Zero);
        // ... and the canvas is inset inside the document by the width of a
        // scrollbar, which is what makes region=canvas differ from
        // region=document at all.
        IntPtr inner = HarnessNative.CreateWindowExW(0, InnerClass, "", style | HarnessNative.WS_VISIBLE,
            0, 0, w - 16, h - 16, doc, IntPtr.Zero, inst, IntPtr.Zero);
        _fill[doc] = HarnessNative.Bgr(96, 96, 96);
        _wedge[inner] = true;
        _all.Add(doc); _all.Add(inner);
        return doc;
    }

    // ------------------------------------------------------------------ actions

    /// <summary>Choose another document of the same tab group: the view of the one in front is
    /// hidden, and that of the other one is shown this many milliseconds later.</summary>
    public void TurnDocument(int ms)
    {
        IntPtr old = Documents[0];
        Native.RECT r = Native.RectOf(old);
        if (_behind == IntPtr.Zero)
            _behind = MakeDocument(Native.GetParent(old), r.W, r.H, HarnessNative.WS_CHILD | HarnessNative.WS_CLIPCHILDREN | HarnessNative.WS_CLIPSIBLINGS);
        HarnessNative.ShowWindow(old, HarnessNative.SW_HIDE);
        System.Threading.Thread.Sleep(ms);
        HarnessNative.ShowWindow(_behind, HarnessNative.SW_SHOWNA);
        Documents[0] = _behind; _behind = old;
    }
    private IntPtr _behind;

    /// <summary>The document in front goes to this tab group, along with its view, as one that is
    /// dragged out of its tabs, and the next one of its own group is shown.</summary>
    /// <param name="only">There is no other one.</param>
    public IntPtr GiveDocument(IntPtr group, bool only = false)
    {
        IntPtr given = Documents[0];
        Native.RECT r = Native.RectOf(given), g = Native.ClientRectOnScreen(group);
        if (_behind == IntPtr.Zero && !only)
            _behind = MakeDocument(Native.GetParent(given), r.W, r.H, HarnessNative.WS_CHILD | HarnessNative.WS_CLIPCHILDREN | HarnessNative.WS_CLIPSIBLINGS);
        HarnessNative.SetParent(given, group);
        Fit(given, g.W, g.H);
        if (only) { Documents.Clear(); return given; }
        HarnessNative.ShowWindow(_behind, HarnessNative.SW_SHOWNA);
        Documents[0] = _behind; _behind = IntPtr.Zero;
        return given;
    }

    /// <summary>And back, in front of the one that is there.</summary>
    public void TakeDocument(IntPtr given)
    {
        IntPtr here = Documents[0], group = Native.GetParent(here);
        Native.RECT g = Native.ClientRectOnScreen(group);
        HarnessNative.SetParent(given, group);
        Fit(given, g.W, g.H);
        HarnessNative.ShowWindow(here, HarnessNative.SW_HIDE);
        Documents[0] = given; _behind = here;
    }

    private static void Fit(IntPtr doc, int w, int h)
    {
        HarnessNative.MoveWindow(doc, 1, 24, w - 2, h - 25, true);
        HarnessNative.MoveWindow(Native.GetWindow(doc, 5 /*GW_CHILD*/), 0, 0, w - 2 - 16, h - 25 - 16, true);
    }

    /// <summary>A second document in the room for panels, as after putting two side by side. The
    /// first one is not touched.</summary>
    public Native.RECT AddDocumentBeside()
    {
        Native.RECT c = Native.ClientRectOnScreen(Frame);
        IntPtr inst = HarnessNative.GetModuleHandleW(null), group = Frame;
        const uint child = HarnessNative.WS_CHILD | HarnessNative.WS_VISIBLE | HarnessNative.WS_CLIPCHILDREN | HarnessNative.WS_CLIPSIBLINGS;
        int w = PanelWidth - 60, h = c.H - 80;
        foreach (string cls in new[] { "OWL.Dock", "OWL.TabPane", "OWL.TabGroup" })
        {
            bool first = group == Frame;
            group = HarnessNative.CreateWindowExW(0, cls, "", child, first ? c.W - PanelWidth + 10 : 0, first ? 40 : 0, w, h, group, IntPtr.Zero, inst, IntPtr.Zero);
            _all.Add(group);
        }
        return Native.RectOf(Native.GetWindow(MakeDocument(group, w - 2, h - 25, child), 5 /*GW_CHILD*/));
    }

    /// <param name="before">What happens before a canvas gets its place, which comes last.</param>
    public void SetBounds(Rectangle r, Action before = null)
    {
        HarnessNative.MoveWindow(Frame, r.X, r.Y, r.Width, r.Height, true);
        Layout(before);
    }

    public Native.RECT ClientRect { get { return Native.ClientRectOnScreen(Frame); } }

    /// <summary>Screen rect of one viewport's canvas, i.e. what region=canvas should give.</summary>
    public Native.RECT CanvasRect(int i)
    {
        if (i < 0 || i >= Documents.Count) return new Native.RECT();
        IntPtr inner = Native.GetWindow(Documents[i], 5 /*GW_CHILD*/);
        return Native.RectOf(inner == IntPtr.Zero ? Documents[i] : inner);
    }

    public Native.RECT DocumentRect(int i)
    {
        if (i < 0 || i >= Documents.Count) return new Native.RECT();
        return Native.RectOf(Documents[i]);
    }

    /// <summary>
    /// An owned top-level window over the frame, shown WITHOUT activation. This is
    /// the exact shape of an Adobe floating panel or modeless dialog, and showing
    /// one is what used to bury the overlay permanently.
    /// </summary>
    public IntPtr ShowOwnedPopup(Rectangle r)
    {
        IntPtr inst = HarnessNative.GetModuleHandleW(null);
        IntPtr p = HarnessNative.CreateWindowExW(0, PopupClass, "Harness dialog",
            HarnessNative.WS_POPUP | HarnessNative.WS_BORDER,
            r.X, r.Y, r.Width, r.Height, Frame, IntPtr.Zero, inst, IntPtr.Zero);
        _fill[p] = HarnessNative.Bgr(200, 60, 60);
        HarnessNative.ShowWindow(p, HarnessNative.SW_SHOWNA);
        _popups.Add(p);
        return p;
    }

    public void ClosePopups()
    {
        foreach (IntPtr p in _popups) HarnessNative.DestroyWindow(p);
        _popups.Clear();
    }

    /// <summary>
    /// Raise the frame WITHOUT bringing its owned windows along. This is the state
    /// Windows leaves behind when another owned window is shown, and it is the
    /// deterministic way to reproduce the overlay being buried.
    /// </summary>
    public void RaiseWithoutOwned()
    {
        Native.SetWindowPos(Frame, Native.HWND_TOP, 0, 0, 0, 0,
            Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE |
            Native.SWP_NOOWNERZORDER);
    }

    /// <summary>
    /// Raise the frame with everything it owns: what a click into the application
    /// that is already in front does to the z-order.
    ///
    /// Not to the top, as the click does it. Windows clamps that for a process
    /// that is not in the foreground, the frame then stays where it was, and the
    /// check passes without anything having happened. Just above
    /// <paramref name="overlay"/> is allowed to anyone and is the same question:
    /// does the overlay come along?
    /// </summary>
    public void RaiseOver(IntPtr overlay)
    {
        Native.SetWindowPos(Frame, Native.GetWindow(overlay, Native.GW_HWNDPREV), 0, 0, 0, 0,
            Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
    }

    /// <summary>
    /// Give the frame an owner, or none. With an overlay as the owner, that overlay
    /// cannot be owned by the frame in turn, and Windows turns the link down with
    /// error 87: the same answer it gives for a frame that has just been closed and
    /// for one of a program with administrator rights, but on demand.
    /// </summary>
    public void SetOwner(IntPtr owner)
    {
        Native.SetWindowLongPtr(Frame, Native.GWLP_HWNDPARENT, owner);
    }

    /// <summary>Move the frame by one pixel and back. Each call is a burst of the
    /// window events that make the program look again.</summary>
    public void Nudge()
    {
        Native.RECT r = Native.RectOf(Frame);
        HarnessNative.MoveWindow(Frame, r.Left + 1, r.Top, r.W, r.H, false);
        HarnessNative.MoveWindow(Frame, r.Left, r.Top, r.W, r.H, false);
    }

    /// <summary>Move one of its document views by one pixel and back.</summary>
    public void NudgeDocument(int i)
    {
        const uint only = Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE;
        Native.SetWindowPos(Documents[i], IntPtr.Zero, 2, 24, 0, 0, only);
        Native.SetWindowPos(Documents[i], IntPtr.Zero, 1, 24, 0, 0, only);
    }

    public void Minimize() { HarnessNative.ShowWindow(Frame, HarnessNative.SW_MINIMIZE); }
    public void Restore() { HarnessNative.ShowWindow(Frame, HarnessNative.SW_RESTORE); Layout(); }
    public void HideFrame() { HarnessNative.ShowWindow(Frame, HarnessNative.SW_HIDE); }
    public void ShowFrame() { HarnessNative.ShowWindow(Frame, HarnessNative.SW_SHOW); Layout(); }
    public void Repaint() { HarnessNative.InvalidateRect(Frame, IntPtr.Zero, true); }

    public void Dispose()
    {
        ClosePopups();
        if (Frame != IntPtr.Zero) { HarnessNative.DestroyWindow(Frame); Frame = IntPtr.Zero; }
        _all.Clear(); Documents.Clear();
    }

    /// <summary>
    /// An owned, unactivated top-level window over any owner. Standalone version of
    /// ShowOwnedPopup, so the single-target phase can reproduce the burial the same
    /// way the multi-target phase does.
    /// </summary>
    internal static IntPtr CreateOwnedPopup(IntPtr owner, Rectangle r)
    {
        EnsureClasses();
        IntPtr p = HarnessNative.CreateWindowExW(0, PopupClass, "Harness dialog",
            HarnessNative.WS_POPUP | HarnessNative.WS_BORDER,
            r.X, r.Y, r.Width, r.Height, owner, IntPtr.Zero,
            HarnessNative.GetModuleHandleW(null), IntPtr.Zero);
        _fill[p] = HarnessNative.Bgr(200, 60, 60);
        HarnessNative.ShowWindow(p, HarnessNative.SW_SHOWNA);
        return p;
    }

    /// <summary>A bare top-level window of a dedicated class, painting the wedge.</summary>
    internal static IntPtr CreateWedgeWindow(string cls, string title, Rectangle r)
    {
        EnsureClasses();
        IntPtr h = HarnessNative.CreateWindowExW(0, cls, title,
            HarnessNative.WS_OVERLAPPEDWINDOW | HarnessNative.WS_CLIPSIBLINGS,
            r.X, r.Y, r.Width, r.Height, IntPtr.Zero, IntPtr.Zero,
            HarnessNative.GetModuleHandleW(null), IntPtr.Zero);
        _wedge[h] = true;
        Reveal(h);
        return h;
    }
}

/// <summary>
/// A document in a window of its own, as after Float in Window: the application's window owns it,
/// and it is built the same way inside. Hidden until <see cref="Show"/>.
/// </summary>
internal sealed class StandInFloat : IDisposable
{
    public readonly IntPtr Handle;
    private readonly IntPtr[] _inside = new IntPtr[5];

    public StandInFloat(SyntheticApp app, Rectangle r)
    {
        const uint child = HarnessNative.WS_CHILD | HarnessNative.WS_VISIBLE | HarnessNative.WS_CLIPCHILDREN | HarnessNative.WS_CLIPSIBLINGS;
        IntPtr inst = HarnessNative.GetModuleHandleW(null);
        Handle = HarnessNative.CreateWindowExW(0x080C0100, "OWL.DocumentWindow", "", HarnessNative.WS_POPUP | HarnessNative.WS_OVERLAPPEDWINDOW | HarnessNative.WS_CLIPCHILDREN,
                                               r.X, r.Y, r.Width, r.Height, app.Frame, IntPtr.Zero, inst, IntPtr.Zero);
        IntPtr parent = Handle;
        string[] classes = { "OWL.Dock", "OWL.TabPane", "OWL.TabGroup", "OWL.Document", SyntheticApp.InnerClass };
        for (int i = 0; i < 5; i++) parent = _inside[i] = HarnessNative.CreateWindowExW(0, classes[i], "", child, 0, 0, 10, 10, parent, IntPtr.Zero, inst, IntPtr.Zero);
        SetBounds(r);
    }

    /// <param name="before">What happens before the canvas gets its place. That comes last, and in
    /// Illustrator it was up to 0.03 s after the view around it.</param>
    public void SetBounds(Rectangle r, Action before = null)
    {
        HarnessNative.MoveWindow(Handle, r.X, r.Y, r.Width, r.Height, true);
        Native.RECT c = Native.ClientRectOnScreen(Handle);
        for (int i = 0; i < 3; i++) HarnessNative.MoveWindow(_inside[i], 0, 0, c.W, c.H, true);
        HarnessNative.MoveWindow(_inside[3], 1, 1, c.W - 2, c.H - 2, true);
        if (before != null) before();
        HarnessNative.MoveWindow(_inside[4], 16, 16, c.W - 34, c.H - 34, true);
    }

    public Native.RECT Canvas { get { return Native.RectOf(_inside[4]); } }

    /// <summary>Its tab group, and whether its own document is the one in front.</summary>
    public IntPtr Group { get { return _inside[2]; } }
    public void ShowDocument(bool show) { HarnessNative.ShowWindow(_inside[3], show ? HarnessNative.SW_SHOWNA : HarnessNative.SW_HIDE); }

    public void Show() { HarnessNative.ShowWindow(Handle, HarnessNative.SW_SHOWNA); }
    public void Hide() { HarnessNative.ShowWindow(Handle, HarnessNative.SW_HIDE); }
    public void Dispose() { if (Native.IsWindow(Handle)) HarnessNative.DestroyWindow(Handle); }

    /// <summary>One of its styles, WS_EX_NOACTIVATE, says that Windows does not bring it to the
    /// front when it is clicked. So the application has to.</summary>
    internal static void Clicked(IntPtr window)
    {
        IntPtr top = Native.GetAncestor(window, Native.GA_ROOT);
        if (Native.ClassOf(top) == "OWL.DocumentWindow") HarnessNative.SetForegroundWindow(top);
    }
}

/// <summary>
/// A window built like that of Acrobat, whose views have names: the page, a panel at the right
/// with the small pages, and the view of Organize Pages, which takes the place of the page.
/// </summary>
internal sealed class StandInAcrobat : IDisposable
{
    public const string FrameClass = "NVHarnessAcrobat";
    public readonly IntPtr Frame;
    private readonly IntPtr _scroll, _page, _panel, _container, _organize, _other;
    private IntPtr _small;

    public StandInAcrobat(Rectangle r)
    {
        SyntheticApp.EnsureClasses();
        IntPtr inst = HarnessNative.GetModuleHandleW(null);
        Frame = HarnessNative.CreateWindowExW(0, FrameClass, "Harness Acrobat", HarnessNative.WS_OVERLAPPEDWINDOW | HarnessNative.WS_CLIPCHILDREN,
                                              r.X, r.Y, r.Width, r.Height, IntPtr.Zero, IntPtr.Zero, inst, IntPtr.Zero);
        Native.RECT c = Native.ClientRectOnScreen(Frame);
        int side = 300, w = c.W - side, h = c.H - 40;
        _scroll = View("AVScrollView", Frame, 0, 40, w, h, true);
        _page = View("AVPageView", _scroll, 0, 0, w - 17, h, true);
        _panel = View("AV2MetadataPanel", Frame, w, 40, side, h, true);
        _small = View("AV2MetadataThumbnailView", _panel, 11, 54, side - 11, h - 54, true);
        _other = View("AVBookmarkView", _panel, 11, 0, side - 11, 54, true);
        _container = View("AVThumbnailViewForAppContainer", Frame, 0, 40, w, h, false);
        _organize = View("AVThumbnailViewForApp", _container, 0, 0, w, h, true);
        SyntheticApp.Reveal(Frame);
    }

    private static IntPtr View(string name, IntPtr parent, int x, int y, int w, int h, bool shown)
    {
        return HarnessNative.CreateWindowExW(0, "AVL_AVView", name, HarnessNative.WS_CHILD | HarnessNative.WS_CLIPCHILDREN | HarnessNative.WS_CLIPSIBLINGS |
                                             (shown ? HarnessNative.WS_VISIBLE : 0), x, y, w, h, parent, IntPtr.Zero, HarnessNative.GetModuleHandleW(null), IntPtr.Zero);
    }

    public Native.RECT Page { get { return Native.RectOf(_page); } }
    public Native.RECT Small { get { return Native.RectOf(_small); } }
    public Native.RECT Organized { get { return Native.RectOf(_organize); } }
    public Native.RECT Client { get { return Native.ClientRectOnScreen(Frame); } }

    /// <param name="anew">Whether the view with the small pages goes with the panel, and is another
    /// window the next time.</param>
    public void ShowPanel(bool show, bool anew = false)
    {
        if (anew && !show) { HarnessNative.DestroyWindow(_small); _small = IntPtr.Zero; }
        HarnessNative.ShowWindow(_panel, show ? HarnessNative.SW_SHOWNA : HarnessNative.SW_HIDE);
        Native.RECT p = Native.RectOf(_panel);
        if (anew && show) _small = View("AV2MetadataThumbnailView", _panel, 11, 54, p.W - 11, p.H - 54, true);
    }

    public void Organize(bool on)
    {
        HarnessNative.ShowWindow(_scroll, on ? HarnessNative.SW_HIDE : HarnessNative.SW_SHOWNA);
        ShowPanel(!on);
        HarnessNative.ShowWindow(_container, on ? HarnessNative.SW_SHOWNA : HarnessNative.SW_HIDE);
    }

    /// <summary>The page and the panel, taken along to another window of the application. This is
    /// what other programs do with a document that gets a window of its own.</summary>
    public void TakeAlong(IntPtr window)
    {
        HarnessNative.SetParent(_scroll, window);
        HarnessNative.SetParent(_panel, window);
    }

    /// <summary>Nothing is in it: neither a page nor a panel.</summary>
    public void Empty()
    {
        HarnessNative.ShowWindow(_scroll, HarnessNative.SW_HIDE);
        HarnessNative.ShowWindow(_panel, HarnessNative.SW_HIDE);
    }

    /// <summary>Make the small pages higher than the panel they are in, as if it scrolled them.</summary>
    public void Scroll(int up)
    {
        Native.RECT p = Native.RectOf(_panel);
        HarnessNative.MoveWindow(_small, 11, 54 - up, p.W - 11, p.H + 400, true);
    }

    public void Dispose() { if (Native.IsWindow(Frame)) HarnessNative.DestroyWindow(Frame); }
}

/// <summary>
/// Two panels in one tab group, the Navigator and another one, built as Photoshop builds
/// them, or Illustrator: docked at the right edge of a stand-in frame, or in a window of their
/// own, as the flyout of an icon is. They paint nothing but white.
/// </summary>
internal sealed class StandInPanels : IDisposable
{
    /// <summary>The dock, or the window of the flyout.</summary>
    public readonly IntPtr Outer;

    private const int Tabs = 24;
    private readonly IntPtr _shadow, _pane, _group, _field, _bar;
    private readonly IntPtr[] _palettes = new IntPtr[2], _views = new IntPtr[2], _grips = new IntPtr[2], _boxes = new IntPtr[2];
    private readonly bool _illustrator;
    private readonly double _k;

    /// <param name="flyout">In a window of its own.</param>
    /// <param name="where">In the client area of the frame, or on the screen for a
    /// flyout.</param>
    /// <param name="cls">The class of that window. A floating group is in an OWL.Dock.</param>
    public StandInPanels(SyntheticApp app, bool flyout, Rectangle where, string cls = "OWL.FrameDrawer", bool illustrator = false)
    {
        SyntheticApp.EnsureClasses();
        _illustrator = illustrator;
        _k = Native.DpiOf(app.Frame) / 96.0;
        const uint child = HarnessNative.WS_CHILD | HarnessNative.WS_VISIBLE | HarnessNative.WS_CLIPCHILDREN | HarnessNative.WS_CLIPSIBLINGS;
        if (flyout)
        {
            _shadow = Make("OWL.ShadowView", HarnessNative.WS_POPUP, app.Frame);
            Outer = Make(cls, HarnessNative.WS_POPUP | HarnessNative.WS_CLIPCHILDREN, _shadow);
        }
        else Outer = Make("OWL.Dock", child, app.Frame);
        _pane = flyout ? Outer : Make("OWL.TabPane", child, Outer);
        _group = Make("OWL.TabGroup", child, _pane);
        for (int i = 0; i < 2; i++)
        {
            _palettes[i] = Make("OWL.Palette", i == 0 ? child : child & ~HarnessNative.WS_VISIBLE, _group);
            _grips[i] = Make("OWL.ResizeGripper", child, _palettes[i]);
            _views[i] = Make(illustrator ? StandInDialog.PaneClass : "PSViewC", child, _palettes[i]);
            SyntheticApp.Fill(_views[i], HarnessNative.Bgr(255, 255, 255));
        }
        if (illustrator) for (int i = 0; i < 2; i++) _boxes[i] = Make(StandInDialog.PaneClass, child, i == 0 ? _views[0] : _boxes[0]);
        _field = Make("Edit", child, illustrator ? _boxes[1] : _views[0]);
        _bar = Make("ScrollBar", child | 1, _views[1]);
        SetBounds(where);
        if (!flyout) Native.SetWindowPos(Outer, Native.HWND_TOP, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
    }

    private static IntPtr Make(string cls, uint style, IntPtr parent)
    {
        return HarnessNative.CreateWindowExW(0, cls, "", style, 0, 0, 10, 10, parent, IntPtr.Zero,
                                             HarnessNative.GetModuleHandleW(null), IntPtr.Zero);
    }

    /// <summary>As on a drag of an edge: from the outside to the inside, and the controls
    /// last.</summary>
    public void SetBounds(Rectangle r)
    {
        int tabs = (int)(Tabs * _k), w = r.Width - 2, h = r.Height - tabs - 1;
        Func<double, int> s = v => (int)Math.Round(v * _k);
        HarnessNative.MoveWindow(Outer, r.X, r.Y, r.Width, r.Height, true);
        if (_pane != Outer) HarnessNative.MoveWindow(_pane, 0, 0, r.Width, r.Height, true);
        HarnessNative.MoveWindow(_group, 0, 0, r.Width, r.Height, true);
        for (int i = 0; i < 2; i++)
        {
            HarnessNative.MoveWindow(_palettes[i], 1, tabs, w, h, true);
            HarnessNative.MoveWindow(_views[i], 0, 0, w, h, true);
            HarnessNative.MoveWindow(_grips[i], w - s(15), h - s(15), s(15), s(15), true);
        }
        HarnessNative.MoveWindow(_bar, w - s(16), 0, s(16), h, true);
        if (!_illustrator) { HarnessNative.MoveWindow(_field, s(2), h - s(18), s(52), s(12), true); return; }
        HarnessNative.MoveWindow(_boxes[0], s(31), h - s(17), s(47), s(14), true);
        foreach (IntPtr inner in new[] { _boxes[1], _field }) HarnessNative.MoveWindow(inner, 0, 0, s(47), s(14), true);
    }

    /// <summary>Where the page is, as measured at 100 %: down to the line, which is 7 pixels
    /// above the field in Photoshop, and 9 in Illustrator.</summary>
    public Native.RECT Page
    {
        get
        {
            Native.RECT r = Native.RectOf(_views[0]), f = Native.RectOf(_field);
            r.Bottom = f.Top - (int)Math.Round(_illustrator ? f.H * 9 / 14.0 : f.H * 7 / 12.0, MidpointRounding.AwayFromZero);
            return r;
        }
    }

    public Native.RECT View { get { return Native.RectOf(_views[0]); } }

    /// <summary>A click on the tab of the Navigator, or on the other one.</summary>
    public void Turn(bool navigator)
    {
        HarnessNative.ShowWindow(_palettes[navigator ? 1 : 0], HarnessNative.SW_HIDE);
        HarnessNative.ShowWindow(_palettes[navigator ? 0 : 1], HarnessNative.SW_SHOWNA);
    }

    /// <summary>Collapse the group to its tabs, or expand it again. The field keeps its place in
    /// the view, so nothing says that it is back.</summary>
    public void Collapse(bool collapsed)
    {
        Native.RECT r = Native.RectOf(_group);
        int tabs = (int)(Tabs * _k), w = r.W - 2, h = collapsed ? 0 : r.H - tabs - 1;
        HarnessNative.MoveWindow(_palettes[0], 1, tabs, w, h, true);
        HarnessNative.MoveWindow(_views[0], 0, 0, w, h, true);
    }

    /// <summary>Without its zoom field, nobody can tell that this is the Navigator.</summary>
    public void ShowField(bool show) { HarnessNative.ShowWindow(_field, show ? HarnessNative.SW_SHOWNA : HarnessNative.SW_HIDE); }

    /// <summary>Make the dock narrower, and nothing in it.</summary>
    public void Narrow(int w)
    {
        Native.RECT r = Native.RectOf(Outer), c = Native.ClientRectOnScreen(Native.GetParent(Outer));
        HarnessNative.MoveWindow(Outer, r.Left - c.Left, r.Top - c.Top, w, r.H, true);
    }

    /// <summary>A view with such a field in it that is in no panel.</summary>
    public static IntPtr ViewAlone(SyntheticApp app, Rectangle r)
    {
        const uint child = HarnessNative.WS_CHILD | HarnessNative.WS_VISIBLE | HarnessNative.WS_CLIPCHILDREN | HarnessNative.WS_CLIPSIBLINGS;
        double k = Native.DpiOf(app.Frame) / 96.0;
        Func<double, int> s = v => (int)Math.Round(v * k);
        IntPtr view = Make("PSViewC", child, app.Frame), field = Make("Edit", child, view);
        SyntheticApp.Fill(view, HarnessNative.Bgr(255, 255, 255));
        HarnessNative.MoveWindow(view, r.X, r.Y, r.Width, r.Height, true);
        HarnessNative.MoveWindow(field, s(2), r.Height - s(18), s(52), s(12), true);
        return view;
    }

    public void Show() { if (_shadow != IntPtr.Zero) HarnessNative.ShowWindow(_shadow, HarnessNative.SW_SHOWNA); HarnessNative.ShowWindow(Outer, HarnessNative.SW_SHOWNA); }
    public void Hide() { HarnessNative.ShowWindow(Outer, HarnessNative.SW_HIDE); if (_shadow != IntPtr.Zero) HarnessNative.ShowWindow(_shadow, HarnessNative.SW_HIDE); }

    public void Dispose()
    {
        if (Native.IsWindow(Outer)) HarnessNative.DestroyWindow(Outer);
        if (_shadow != IntPtr.Zero && Native.IsWindow(_shadow)) HarnessNative.DestroyWindow(_shadow);
    }
}

/// <summary>
/// A dialog with the window classes, the styles, and the controls of one of
/// Photoshop's, which paints its preview the way Photoshop does: straight into the
/// view, or into itself where it has none, with no window of its own. The controls are
/// real windows at the recorded places. They paint nothing. The view paints what they
/// look like, too, so that the whole dialog is known to the pixel.
/// </summary>
internal sealed class StandInDialog : IDisposable
{
    public const string DialogClass = "PSFloatC", ViewClass = "PSViewC", PaneClass = "DroverLord - Window Class";

    /// <summary>In the title and in every control, to be looked for in the report,
    /// where neither has any business.</summary>
    public const string Secret = "nobody-reads-this";

    public readonly IntPtr Handle, View;
    public int Clicks;

    /// <summary>Called when a click arrives. By then, it has raised the dialog, and
    /// no other program has had a chance to do anything about it.</summary>
    public Action Clicked;

    private static readonly HarnessNative.WndProc _silent = Silent;      // must outlive every window
    private static readonly Dictionary<IntPtr, IntPtr> _was = new Dictionary<IntPtr, IntPtr>();

    private readonly MadeUpDialog _layout;
    private readonly int _theme;
    private readonly double _k;
    private readonly List<IntPtr> _controls = new List<IntPtr>();
    private Picture _content, _face, _plain;

    /// <summary>Hidden until <see cref="Show"/>.</summary>
    /// <param name="content">What the preview shows, from its top left corner. Larger
    /// than the preview, if the dialog is to be resized. Null for a dialog without a
    /// preview.</param>
    public StandInDialog(IntPtr owner, MadeUpDialog layout, int theme, Picture content, int x, int y,
                         string title = Secret)
    {
        SyntheticApp.EnsureClasses();
        _layout = layout; _theme = theme; _content = content;
        _k = Native.DpiOf(owner) / 96.0;
        IntPtr inst = HarnessNative.GetModuleHandleW(null);
        bool standard = layout.Class == MadeUpDialog.StandardDialog, hasView = layout.Class == DialogClass || standard;
        Handle = HarnessNative.CreateWindowExW(standard ? 0x10101u : hasView ? 0x101u : 0u, layout.Class, title,
            standard ? layout.Style : hasView ? layout.Resizable ? 0x84CC0031 : 0x84C80031 : layout.Resizable ? 0x04C40000u : 0x04C80000u,
            x, y, 300, 200, owner, IntPtr.Zero, inst, IntPtr.Zero);
        View = !hasView ? Handle : HarnessNative.CreateWindowExW(0, standard ? layout.Pane : ViewClass, "",
            HarnessNative.WS_CHILD | HarnessNative.WS_VISIBLE | HarnessNative.WS_CLIPSIBLINGS,
            0, 0, 10, 10, Handle, IntPtr.Zero, inst, IntPtr.Zero);
        foreach (var c in layout.Controls) Add(c.Class, c.Class == "Static" ? c.Style : 0);
        SyntheticApp.Dialogs[Handle] = this;
        SyntheticApp.Dialogs[View] = this;
        SetClient((int)Math.Round(layout.W * _k), (int)Math.Round(layout.H * _k));
    }

    private void Add(string cls, uint style = 0)
    {
        IntPtr h = HarnessNative.CreateWindowExW(0, cls, Secret, HarnessNative.WS_CHILD | HarnessNative.WS_VISIBLE | style |
            (cls == "ComboBox" ? 0x3u : cls == "ScrollBar" ? 0x1u : 0u), 0, 0, 1, 1, View, IntPtr.Zero,
            HarnessNative.GetModuleHandleW(null), IntPtr.Zero);
        _was[h] = Native.SetWindowLongPtr(h, HarnessNative.GWLP_WNDPROC,
                                          Marshal.GetFunctionPointerForDelegate(_silent));
        _controls.Add(h);
    }

    /// <summary>A control that leaves the painting to the view under it.</summary>
    private static IntPtr Silent(IntPtr h, uint msg, IntPtr wp, IntPtr lp)
    {
        if (msg == HarnessNative.WM_ERASEBKGND) return new IntPtr(1);
        if (msg == HarnessNative.WM_PAINT)
        {
            HarnessNative.PAINTSTRUCT ps;
            HarnessNative.BeginPaint(h, out ps);
            HarnessNative.EndPaint(h, ref ps);
            return IntPtr.Zero;
        }
        return HarnessNative.CallWindowProcW(_was[h], h, msg, wp, lp);
    }

    /// <summary>Where one of the controls is on the screen.</summary>
    public Native.RECT ControlAt(int i) { return Native.RectOf(_controls[i]); }

    /// <summary>The preview on the screen, whatever the dialog's size and place are
    /// now. It keeps its distances to the edges, as the one in Image Size does.</summary>
    public Native.RECT Preview
    {
        get
        {
            Native.RECT c = Native.ClientRectOnScreen(Handle), r = Inside(c.W, c.H);
            r.Left += c.Left; r.Right += c.Left; r.Top += c.Top; r.Bottom += c.Top;
            return r;
        }
    }

    /// <summary>The second one, or empty.</summary>
    public Native.RECT Also
    {
        get
        {
            Native.RECT c = Native.ClientRectOnScreen(Handle), r = MadeUpDialog.Scaled(_layout.Also, _k);
            if (r.IsEmpty) return r;
            r.Left += c.Left; r.Right += c.Left; r.Top += c.Top; r.Bottom += c.Top;
            return r;
        }
    }

    private Native.RECT Inside(int w, int h)
    {
        Native.RECT r = MadeUpDialog.Scaled(_layout.Preview, _k);
        if (r.IsEmpty) return r;
        r.Right += w - (int)Math.Round(_layout.W * _k);
        r.Bottom += h - (int)Math.Round(_layout.H * _k);
        return r;
    }

    /// <summary>Put everything where it belongs in a client area of the present
    /// size: what is to the right of the preview moves along with the right
    /// edge.</summary>
    internal void Arrange()
    {
        Native.RECT c = Native.ClientRectOnScreen(Handle);
        if (c.IsEmpty || _busy) return;
        int wider = c.W - (int)Math.Round(_layout.W * _k), higher = c.H - (int)Math.Round(_layout.H * _k);
        if (View != Handle) HarnessNative.MoveWindow(View, 0, 0, c.W, c.H, false);
        foreach (bool first in new[] { true, false })
        {
            for (int i = 0; i < _controls.Count && i < _layout.Controls.Count; i++)
            {
                MadeUpControl control = _layout.Controls[i];
                Native.RECT r = MadeUpDialog.Scaled(control.Rect, _k), view = _layout.Preview;
                // The preview, where it is a window, and the scroll bars at its edges are
                // stretched. Everything else moves with the right edge.
                bool itself = control.LeftOut && control.Rect.Same(view), side = control.Class == "ScrollBar" && control.Rect.Left == view.Right,
                     under = control.Class == "ScrollBar" && control.Rect.Top == view.Bottom;
                if (itself != first) continue;
                HarnessNative.MoveWindow(_controls[i], r.Left + (itself || under ? 0 : wider), r.Top + (under ? higher : 0),
                                         r.W + (itself || under ? wider : 0), r.H + (itself || side ? higher : 0), false);
            }
            if (first && PauseAfterPicture > 0) System.Threading.Thread.Sleep(PauseAfterPicture);
        }
        Draw(c.W, c.H, wider);
    }

    /// <summary>For how many milliseconds the window with the picture is ahead of the others when
    /// the dialog is resized. Photoshop moves its windows one after the other.</summary>
    internal int PauseAfterPicture;

    private void Draw(int w, int h, int wider)
    {
        // The controls and everything else, as made up, and then the preview.
        Picture plain = _plain ?? (_plain = _layout.Paint(_theme, _k, null));
        var face = new Picture(w, h, Picture.Gray(_theme));
        for (int y = 0; y < Math.Min(h, plain.H); y++)
            for (int x = 0; x < plain.W; x++)
                if (x + wider >= 0 && x + wider < w) face.Px[y * w + x + wider] = plain.Px[y * plain.W + x];
        Native.RECT r = Inside(w, h);
        if (_content != null && !r.IsEmpty)
            for (int y = 0; y < Math.Min(r.H, _content.H); y++)
                Array.Copy(_content.Px, y * _content.W, face.Px, (r.Top + y) * w + r.Left, Math.Min(r.W, _content.W));
        _face = face;
        HarnessNative.InvalidateRect(View, IntPtr.Zero, false);
        HarnessNative.UpdateWindow(View);
    }

    internal void Paint(IntPtr window, IntPtr dc)
    {
        Picture p = _instead ?? _face;
        if (window != View || p == null || _claims) return;
        foreach (var c in _layout.Controls)
        {
            // Nobody paints a window that the graphics card draws.
            if (!c.LeftOut || c.Rect.Same(_layout.Preview)) continue;
            Native.RECT r = MadeUpDialog.Scaled(c.Rect, _k);
            HarnessNative.ExcludeClipRect(dc, r.Left, r.Top, r.Right, r.Bottom);
        }
        var head = new int[10];                   // a BITMAPINFOHEADER: 32 bits, the top row first
        head[0] = 40; head[1] = p.W; head[2] = -p.H; head[3] = 1 | 32 << 16;
        HarnessNative.SetDIBitsToDevice(dc, 0, 0, (uint)p.W, (uint)p.H, 0, 0, 0, (uint)p.H, p.Px, head, 0);
    }

    /// <summary>The client area as it is painted, to compare the screen with.</summary>
    public Picture Face { get { return _face; } }

    /// <summary>Let this be seen instead of the dialog, controls and all; or the
    /// dialog again, with null.</summary>
    public void ShowsInstead(Picture p) { _instead = p; Arrange(); }
    private Picture _instead;

    /// <summary>Let the preview show something else, and draw it now.</summary>
    public void Shows(Picture content) { _content = content; Arrange(); }

    /// <summary>Another page of this dialog, which is drawn by the same windows.</summary>
    /// <param name="content">What its preview shows, or null if it has none.</param>
    public void TurnTo(MadeUpDialog page, Picture content)
    {
        _plain = page.Paint(_theme, _k, null);
        Shows(content);
    }

    public void SetClient(int w, int h)
    {
        Native.RECT outer = Native.RectOf(Handle), c = Native.ClientRectOnScreen(Handle);
        HarnessNative.MoveWindow(Handle, outer.Left, outer.Top, w + outer.W - c.W, h + outer.H - c.H, true);
        Arrange();
    }

    public void MoveTo(int x, int y)
    {
        Native.RECT outer = Native.RectOf(Handle);
        HarnessNative.MoveWindow(Handle, x, y, outer.W, outer.H, true);
    }

    /// <summary>Three controls right on the preview, as when the page of a dialog is
    /// turned.</summary>
    public void PutControlsOnPreview()
    {
        Native.RECT c = Native.ClientRectOnScreen(Handle), r = Inside(c.W, c.H);
        for (int i = 0; i < 3; i++)
        {
            Add("Button");
            HarnessNative.MoveWindow(_controls[_controls.Count - 1], r.Left + 20, r.Top + 20 + 40 * i, 120, 26, false);
        }
        _content = null;
        Draw(c.W, c.H, c.W - (int)Math.Round(_layout.W * _k));
    }

    public void Show()
    {
        SyntheticApp.Reveal(Handle);
        HarnessNative.UpdateWindow(View);
    }

    /// <summary>Show it, and do nothing else for a while: an application that is busy
    /// with something else before it paints.</summary>
    public void ShowAndPaintLater(int ms)
    {
        SyntheticApp.Reveal(Handle);
        System.Threading.Thread.Sleep(ms);
    }

    /// <summary>Show it, and let somebody touch its picture before it is painted. That is when
    /// Windows fills it with a copy of what the screen shows there, and wherever the
    /// application paints nothing, the copy stays.</summary>
    public void ShowTouched(Action<IntPtr> touch)
    {
        SyntheticApp.Reveal(Handle);
        System.Threading.Thread.Sleep(60);
        touch(Handle);
        HarnessNative.UpdateWindow(View);
    }

    /// <summary>Become wider, and paint that later.</summary>
    internal void GrowAndPaintLater(int by, int ms)
    {
        Native.RECT outer = Native.RectOf(Handle);
        _busy = true;
        Native.SetWindowPos(Handle, IntPtr.Zero, 0, 0, outer.W + by, outer.H,
                            Native.SWP_NOMOVE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
        System.Threading.Thread.Sleep(ms);
        _busy = false;
        Arrange();
    }
    private bool _busy;

    /// <summary>Show it, say that it has been painted, as an application does that takes its paint
    /// message first and draws when it has what it needs, and draw it later.</summary>
    public void ShowAndDrawLater(int ms)
    {
        _claims = true;
        Show();
        DrawIn(ms);
    }

    /// <summary>Become wider, and the same with that.</summary>
    internal void GrowAndDrawLater(int by, int ms)
    {
        Native.RECT outer = Native.RectOf(Handle);
        _claims = _busy = true;                   // its controls stay where they are until then
        HarnessNative.MoveWindow(Handle, outer.Left, outer.Top, outer.W + by, outer.H, true);
        Native.RECT c = Native.ClientRectOnScreen(Handle);
        if (View != Handle) HarnessNative.MoveWindow(View, 0, 0, c.W, c.H, true);
        HarnessNative.UpdateWindow(View);
        _busy = false;
        DrawIn(ms);
    }

    private void DrawIn(int ms)
    {
        var timer = new System.Windows.Forms.Timer { Interval = ms };
        timer.Tick += delegate { timer.Dispose(); _claims = false; Arrange(); };
        timer.Start();
    }
    private bool _claims;

    public void Hide() { HarnessNative.ShowWindow(Handle, HarnessNative.SW_HIDE); }

    /// <summary>Hide or show a control of this class.</summary>
    /// <param name="which">Which of them, counted from 0.</param>
    public void ShowControl(string cls, bool show, int which = 0)
    {
        IntPtr h = _controls[_layout.Controls.IndexOf(_layout.Controls.FindAll(c => c.Class == cls)[which])];
        HarnessNative.ShowWindow(h, show ? HarnessNative.SW_SHOWNA : HarnessNative.SW_HIDE);
    }

    public void Dispose()
    {
        if (!Native.IsWindow(Handle)) return;
        HarnessNative.DestroyWindow(Handle);
        SyntheticApp.Dialogs.Remove(Handle);
        SyntheticApp.Dialogs.Remove(View);
        foreach (IntPtr h in _controls) _was.Remove(h);
    }
}

/// <summary>
/// The single-window target the first four audit phases drive.
///
/// It is a raw window rather than a WinForms Form for one reason: it needs a
/// window class of its own. The harness aims the shipping engine at a target by
/// class name, and every WinForms window in this process shares one class -- so
/// with a Form as the target, the audit's own test DIALOGS matched the adapter
/// too, were tracked as extra applications, and the overlay moved onto them.
/// Two ownership assertions failed for that reason and neither failure was
/// about the product.
/// </summary>
internal sealed class AuditTarget : System.Windows.Forms.IWin32Window, IDisposable
{
    public const string TargetClass = "NVAuditTarget";

    public IntPtr Handle { get; private set; }

    public AuditTarget(string title, Rectangle r)
    {
        Handle = SyntheticApp.CreateWedgeWindow(TargetClass, title, r);
    }

    public Rectangle Bounds
    {
        get { var w = Native.RectOf(Handle); return new Rectangle(w.Left, w.Top, w.W, w.H); }
        set { HarnessNative.MoveWindow(Handle, value.X, value.Y, value.Width, value.Height, true); }
    }

    public void Show() { HarnessNative.ShowWindow(Handle, HarnessNative.SW_SHOW); }
    public void Hide() { HarnessNative.ShowWindow(Handle, HarnessNative.SW_HIDE); }
    public void Minimize() { HarnessNative.ShowWindow(Handle, HarnessNative.SW_MINIMIZE); }
    public void Restore() { HarnessNative.ShowWindow(Handle, HarnessNative.SW_RESTORE); }

    public void Dispose()
    {
        if (Handle != IntPtr.Zero) { HarnessNative.DestroyWindow(Handle); Handle = IntPtr.Zero; }
    }
}

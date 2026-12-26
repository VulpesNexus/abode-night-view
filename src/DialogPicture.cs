// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 Vixen420
//
// Abode Night View is free software: you may redistribute it and/or modify it
// under the terms of the GNU General Public License as published by the Free
// Software Foundation, either version 3 of the License, or (at your option) any
// later version. It comes with ABSOLUTELY NO WARRANTY. See the file LICENSE, or
// <https://www.gnu.org/licenses/>, for the full text.

// ============================================================================
//  Abode Night View - the picture of one dialog, for a moment
// ----------------------------------------------------------------------------
//  While it runs, this is the only place where the program looks at pixels that
//  another program has drawn. What it reads:
//
//    * the client area of ONE window, whose handle it is given: a dialog of a
//      product that is ticked under Targets, while it is open, and only with the
//      previews switched on (AbodeNightView.cs decides that, in DialogOf and in
//      Rediscover);
//    * from that window's own picture, not from the screen. What the application has
//      painted is in there, and nothing that lies over it or under it. But what it has
//      yet to paint is a copy of what the screen shows in its place, whosever windows
//      those are. So a dialog that has appeared, has another size than before, or was
//      partly beyond the edge of a display is not looked at until its application says
//      that it has painted it, however long that takes (PreviewWatch.IsToBePainted).
//      Then only its edges and its controls are copied at first, and the rest once they
//      show that the dialog is there (PreviewFinder.PlacesOfProof), or after two seconds.
//      An application that says so too early can still make the program copy what the
//      screen shows in that place. That is in memory only, is overwritten after the
//      search like all of it, and is never kept and never sent;
//    * without what is beyond the edge of a display. It may never have been painted, and
//      the finder is told to leave it out;
//    * without the windows in it that nobody knows to be painted. The graphics card can
//      draw one past the picture of the dialog, as it does in Liquify, and what Windows
//      hands out in its place is what the screen shows there: on Windows 11, that was
//      the lock screen. Only the classes of Windows' own controls are known, and the one
//      that the adapter of the product names for such a dialog. The places of all others
//      are left out of the copy, so that no pixel of them is asked for, and a dialog that
//      they fill for the most part is not looked at (PreviewWatch.WhyNot).
//
//  What becomes of it: rectangles are searched for in it, on a thread of its own,
//  and then it is overwritten with zeros, along with everything that the search has
//  written down about it (PreviewFinder.Notes). It is not kept, not written to a
//  file, and not sent anywhere.
//
//  GetDC and BitBlt take the picture from Windows, without a message to the
//  application. That is why it is not done with PrintWindow, which asks the
//  application to draw itself.
//
//  (--verify, --baseline, and --shot photograph the screen. They are commands of
//  their own, in Verify_Overlay.cs, and do nothing unless they are asked for.)
// ============================================================================

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;

internal static class DialogPicture
{
    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public int biSize, biWidth, biHeight;
        public short biPlanes, biBitCount;
        public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
    }

    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(
        IntPtr dc, ref BITMAPINFOHEADER head, uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll")] private static extern bool GdiFlush();
    [DllImport("gdi32.dll", SetLastError = true)] private static extern bool BitBlt(
        IntPtr to, int x, int y, int w, int h, IntPtr from, int fromX, int fromY, uint rop);

    private const uint SRCCOPY = 0x00CC0020, BLACKNESS = 0x00000042;

    /// <summary>
    /// The windows in a dialog that can be seen, relative to its client area: the controls,
    /// and those that are left out of the picture. A control is told by its class alone. In
    /// Photoshop, most of them are drawn by the application, and nobody has found one that was
    /// not painted. What the application is known to paint is neither, and nor is an outline.
    /// </summary>
    public static List<DialogControl> WindowsIn(IntPtr dialog, Native.RECT client, AdobeTarget product)
    {
        int large = PreviewFinder.SmallSide * (int)Native.DpiOf(dialog) / 96;
        string painted = product.PaintedClass(Native.ClassOf(dialog));
        var list = new List<DialogControl>();
        foreach (IntPtr h in Native.Descendants(dialog))
        {
            if (!Native.IsWindowVisible(h)) continue;
            var c = new DialogControl { Window = h, Class = Native.ClassOf(h), Rect = Native.RectOf(h) };
            uint type = (uint)Native.GetWindowLongPtrW(h, Native.GWL_STYLE).ToInt64() & 0x1F;
            switch (c.Class.ToLowerInvariant())
            {
                case "button":
                    if ((type & 0xF) == 7) continue;                             // BS_GROUPBOX
                    break;
                case "static":
                    if (type >= 7 && type <= 9 || type == 0x12) continue;        // SS_BLACKFRAME to SS_WHITEFRAME, SS_ETCHEDFRAME
                    // One this large is there to show something. The document in Photoshop's
                    // own window is in a static, too, and the graphics card draws it.
                    c.LeftOut = c.Rect.W >= large && c.Rect.H >= large;
                    break;
                case "edit": case "combobox": case "comboboxex32": case "scrollbar": case "listbox":
                case "syslistview32": case "systreeview32": case "msctls_trackbar32": case "msctls_updown32":
                case "msctls_progress32": case "richedit20w": case "richedit50w": case "syslink":
                    break;
                default:
                    if (c.Class == painted) continue;
                    c.LeftOut = true;
                    break;
            }
            c.Rect.Left -= client.Left; c.Rect.Right -= client.Left; c.Rect.Top -= client.Top; c.Rect.Bottom -= client.Top;
            list.Add(c);
        }
        return list;
    }

    /// <summary>A client area without these places, in pieces that do not overlap.</summary>
    public static List<Native.RECT> Around(int w, int h, IList<Native.RECT> places)
    {
        var rows = new List<int> { 0, h };
        foreach (Native.RECT r in places) foreach (int y in new[] { r.Top, r.Bottom }) rows.Add(Math.Max(0, Math.Min(h, y)));
        rows.Sort();
        var pieces = new List<Native.RECT>();
        for (int i = 1; i < rows.Count; i++)
        {
            int top = rows[i - 1], bottom = rows[i], x = 0;
            var across = new List<Native.RECT>();
            foreach (Native.RECT r in places) if (!r.IsEmpty && r.Top < bottom && r.Bottom > top) across.Add(r);
            across.Sort((a, b) => a.Left.CompareTo(b.Left));
            across.Add(new Native.RECT { Left = w, Right = w });
            foreach (Native.RECT r in across)
            {
                var piece = new Native.RECT { Left = x, Top = top, Right = Math.Min(w, r.Left), Bottom = bottom };
                if (!piece.IsEmpty) pieces.Add(piece);
                x = Math.Max(x, r.Right);
            }
        }
        return pieces;
    }

    /// <summary>Does the dialog still have this size, and is every window in it that is to be
    /// left out inside one of these places?</summary>
    private static bool IsAsBefore(IntPtr dialog, AdobeTarget product, int w, int h, List<Native.RECT> leftOut)
    {
        Native.RECT client = Native.ClientRectOnScreen(dialog);
        return client.W == w && client.H == h &&
               PreviewFinder.InPicture(WindowsIn(dialog, client, product), w, h)
                            .TrueForAll(c => !c.LeftOut || leftOut.Exists(r => TargetRegistry.Inside(c.Rect, r, 0)));
    }

    private static Native.RECT Common(Native.RECT a, Native.RECT b)
    {
        return new Native.RECT { Left = Math.Max(a.Left, b.Left), Top = Math.Max(a.Top, b.Top),
                                 Right = Math.Min(a.Right, b.Right), Bottom = Math.Min(a.Bottom, b.Bottom) };
    }

    /// <summary>
    /// Copy the client area of a dialog into <paramref name="px"/>, 0x..RRGGBB row
    /// by row. The caller clears that when it is done.
    /// </summary>
    /// <param name="process">The process the dialog belongs to. Window handles are
    /// used again, so a dialog that has just closed must not become a look at some
    /// other window.</param>
    /// <param name="leftOut">The places that are not to be read, as
    /// <see cref="WindowsIn"/> has found them. They are black in the result.</param>
    /// <param name="only">Copy these places and nothing else, or everything with null.</param>
    /// <returns>Null, or why it could not be read.</returns>
    public static string Read(IntPtr dialog, uint process, AdobeTarget product, int w, int h, List<Native.RECT> leftOut,
                              List<Native.RECT> only, int[] px)
    {
        // The thread that owns the overlays must not wait for this: the application
        // would wait for that thread. It is the one with a message loop.
        if (System.Windows.Forms.Application.MessageLoop) return "asked for on the wrong thread";

        // Asked for no window at all, GetDC hands out the whole screen.
        if (dialog == IntPtr.Zero) return "no window";
        uint now;
        if (Native.GetWindowThreadProcessId(dialog, out now) == 0 || now != process) return "closed meanwhile";
        if (!IsAsBefore(dialog, product, w, h, leftOut)) return "its windows have just changed";

        IntPtr from = GetDC(dialog);
        if (from == IntPtr.Zero) return "closed meanwhile";
        IntPtr to = IntPtr.Zero, bitmap = IntPtr.Zero, was = IntPtr.Zero;
        try
        {
            to = CreateCompatibleDC(from);
            var head = new BITMAPINFOHEADER { biSize = 40, biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32 };
            IntPtr bits;
            bitmap = CreateDIBSection(to, ref head, 0, out bits, IntPtr.Zero, 0);
            if (bitmap == IntPtr.Zero) return "no memory for a picture of this size";
            was = SelectObject(to, bitmap);
            only = only ?? new List<Native.RECT> { new Native.RECT { Right = w, Bottom = h } };
            foreach (Native.RECT piece in Around(w, h, leftOut))
                foreach (Native.RECT place in only)
                {
                    Native.RECT r = Common(piece, place);
                    if (!r.IsEmpty && !BitBlt(to, r.Left, r.Top, r.W, r.H, from, r.Left, r.Top, SRCCOPY))
                        return "Windows did not give its picture, error " +
                               Marshal.GetLastWin32Error().ToString(CultureInfo.InvariantCulture);
                }
            GdiFlush();
            // If another window has appeared in it meanwhile, its place may have been read. It
            // goes no further than here, where it is overwritten below.
            if (!IsAsBefore(dialog, product, w, h, leftOut)) return "its windows have just changed";
            Marshal.Copy(bits, px, 0, w * h);
            return null;
        }
        finally
        {
            if (was != IntPtr.Zero)
            {
                BitBlt(to, 0, 0, w, h, IntPtr.Zero, 0, 0, BLACKNESS);      // leave nothing in freed memory
                GdiFlush();
                SelectObject(to, was);
            }
            if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
            if (to != IntPtr.Zero) DeleteDC(to);
            // Refused when the dialog has closed in between, and nothing else frees it
            // then: it comes back when this thread ends, and the pool ends its threads
            // once there has been nothing to look at for a while. One handle each time,
            // of 10,000 that a process may have.
            ReleaseDC(dialog, from);
        }
    }
}

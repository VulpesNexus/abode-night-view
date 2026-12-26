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
//      those are. So a dialog that has appeared, or has another size than before, is
//      not looked at until its application has painted it, however long that takes
//      (PreviewWatch.IsToBePainted), and should the controls of a new one not be in
//      the picture then, nothing is searched for in it (PreviewFinder.Find). What lies
//      beyond the edge of the display reads as black, and the finder is told so.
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
    /// Copy the client area of a dialog into <paramref name="px"/>, 0x..RRGGBB row
    /// by row. The caller clears that when it is done.
    /// </summary>
    /// <param name="process">The process the dialog belongs to. Window handles are
    /// used again, so a dialog that has just closed must not become a look at some
    /// other window.</param>
    /// <returns>Null, or why it could not be read.</returns>
    public static string Read(IntPtr dialog, uint process, int w, int h, int[] px)
    {
        // The thread that owns the overlays must not wait for this: the application
        // would wait for that thread. It is the one with a message loop.
        if (System.Windows.Forms.Application.MessageLoop) return "asked for on the wrong thread";

        // Asked for no window at all, GetDC hands out the whole screen.
        if (dialog == IntPtr.Zero) return "no window";
        uint now;
        if (Native.GetWindowThreadProcessId(dialog, out now) == 0 || now != process) return "closed meanwhile";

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
            if (!BitBlt(to, 0, 0, w, h, from, 0, 0, SRCCOPY))
                return "Windows did not give its picture, error " +
                       Marshal.GetLastWin32Error().ToString(CultureInfo.InvariantCulture);
            GdiFlush();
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

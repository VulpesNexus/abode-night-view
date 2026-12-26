// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 Vixen420
//
// Abode Night View is free software: you may redistribute it and/or modify it
// under the terms of the GNU General Public License as published by the Free
// Software Foundation, either version 3 of the License, or (at your option) any
// later version. It comes with ABSOLUTELY NO WARRANTY. See the file LICENSE, or
// <https://www.gnu.org/licenses/>, for the full text.

// ============================================================================
//  Abode Night View - the Navigator panel of Photoshop
// ----------------------------------------------------------------------------
//  The Navigator shows the whole page, as white as it is, for as long as somebody
//  works. It is found by its windows alone. No picture of it is read, so there is
//  nothing to wait for either:
//
//      OWL.Palette          one for each panel; of those in a tab group, only the one
//        PSViewC            in front can be seen
//          Edit             the zoom field, the only control of the Navigator
//
//  Photoshop paints everything else into the PSViewC: the page on its pasteboard, a
//  line under both, and under that the slider and two buttons beside the field. Recorded
//  in Photoshop 2026 and 2027. Of the 23 panels of 2027 that were opened one after the
//  other, no other one has a single text field in that corner.
//
//  Docked, a panel is deep inside the application's own window. As the flyout of an
//  icon (OWL.FrameDrawer), floating, or over a document in full screen mode (OWL.Dock),
//  it is in a window of its own. Which window its overlay belongs to, and whether there
//  is a document to show, is for AbodeNvContext to say.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

/// <summary>What is known about the panel from outside.</summary>
internal static class NavigatorPanel
{
    public const string PaletteClass = "OWL.Palette", ViewClass = "PSViewC";

    /// <summary>
    /// How much of a panel's view, at its bottom, is not the page but the line under it and
    /// the controls, in pixels. 0 if this is not the Navigator.
    ///
    /// At 100 %, the zoom field is 52 by 12 pixels, 2 from the left and 6 from the bottom, and
    /// the line is 7 above it. Everything is measured by the height of the field and not by
    /// the scaling of the display, because Photoshop can scale its interface by itself.
    /// </summary>
    public static int Strip(int w, int h, IEnumerable<DialogControl> controls, int dpi)
    {
        List<DialogControl> seen = PreviewFinder.InPicture(controls, w, h);
        if (seen.Count != 1 || !"Edit".Equals(seen[0].Class, StringComparison.OrdinalIgnoreCase)) return 0;
        Native.RECT field = seen[0].Rect;
        int one = field.H;
        if (one < 8 || one > 26 * Math.Max(96, dpi) / 96) return 0;                  // of a single line, at up to 200 %
        if (field.W < 3 * one || field.W > 7 * one || field.Left < 0 || field.Left > one) return 0;
        if (field.Bottom > h || h - field.Bottom > one) return 0;
        int strip = h - field.Top + (7 * one + 6) / 12;
        return strip < h ? strip : 0;
    }
}

/// <summary>Where the page is in a Navigator that can be seen.</summary>
internal struct NavigatorPlace
{
    /// <summary>The view, and the top-level window it is in: that of the application, or one of
    /// its own.</summary>
    public IntPtr View, Top;

    /// <summary>On the screen.</summary>
    public Native.RECT Page;
}

/// <summary>
/// The Navigators that are open. There is one per Photoshop at most, but not always at the
/// same place, and it may be behind another tab.
/// </summary>
internal sealed class NavigatorWatch
{
    /// <summary>Every so many calls, the application's window is searched again, in case an
    /// event was missed. That is 200 to 650 windows, so not each time.</summary>
    private const int SearchEvery = 8;

    private sealed class Panel
    {
        public IntPtr View;
        public int Strip;

        /// <summary>Since when it has not looked like the Navigator any more, or null. While a
        /// panel is resized, its field can be somewhere else for a moment.</summary>
        public int? DoubtSince;

        /// <summary>The view, and every window it is in.</summary>
        public List<IntPtr> Around = new List<IntPtr>();
    }

    private readonly List<Panel> _panels = new List<Panel>();
    private readonly List<IntPtr> _searched = new List<IntPtr>();
    private int _calls;

    /// <summary>These are the windows of the applications, and the other ones they have panels
    /// in.</summary>
    public void Follow(List<IntPtr> frames, List<IntPtr> drawers)
    {
        bool again = ++_calls % SearchEvery == 0;
        _searched.RemoveAll(f => !frames.Contains(f));
        foreach (IntPtr f in frames)
        {
            if (!again && _searched.Contains(f)) continue;
            Search(f);
            if (!_searched.Contains(f)) _searched.Add(f);
        }
        foreach (IntPtr d in drawers) Search(d);
    }

    /// <summary>A window has appeared, or a text field has got another place.</summary>
    /// <returns>True when there is a Navigator now that was not known.</returns>
    public bool Appeared(IntPtr window)
    {
        string cls = Native.ClassOf(window);
        if (cls.StartsWith("OWL.", StringComparison.Ordinal)) return Search(window);
        return Look(cls == NavigatorPanel.ViewClass ? window : Native.GetParent(window));
    }

    /// <summary>Is this window a Navigator, something in it, or something it is in?</summary>
    public bool Has(IntPtr window)
    {
        if (_panels.Count == 0) return false;
        IntPtr parent = Native.GetParent(window);
        return _panels.Exists(p => p.Around.Contains(window) || p.View == parent);
    }

    public void Clear() { _panels.Clear(); _searched.Clear(); }

    private bool Search(IntPtr window)
    {
        bool any = false;
        foreach (IntPtr h in Native.Descendants(window))
            if (Native.IsWindowVisible(h) && Native.ClassOf(h) == NavigatorPanel.ViewClass && Look(h)) any = true;
        return any;
    }

    private bool Look(IntPtr view)
    {
        if (_panels.Exists(p => p.View == view) || !IsOfAPanel(view)) return false;
        int strip = StripOf(view);
        if (strip == 0) return false;
        _panels.Add(new Panel { View = view, Strip = strip });
        return true;
    }

    private static bool IsOfAPanel(IntPtr view)
    {
        return view != IntPtr.Zero && Native.IsWindowVisible(view) && Native.ClassOf(view) == NavigatorPanel.ViewClass &&
               Native.ClassOf(Native.GetParent(view)) == NavigatorPanel.PaletteClass;
    }

    private static int StripOf(IntPtr view)
    {
        Native.RECT c = Native.ClientRectOnScreen(view);
        return NavigatorPanel.Strip(c.W, c.H, ControlsOf(view, c), (int)Native.DpiOf(view));
    }

    private static List<DialogControl> ControlsOf(IntPtr view, Native.RECT client)
    {
        var list = new List<DialogControl>();
        foreach (IntPtr h in Native.Descendants(view))
        {
            if (!Native.IsWindowVisible(h)) continue;
            Native.RECT r = Native.RectOf(h);
            r.Left -= client.Left; r.Right -= client.Left; r.Top -= client.Top; r.Bottom -= client.Top;
            list.Add(new DialogControl { Window = h, Class = Native.ClassOf(h), Rect = r });
        }
        return list;
    }

    /// <summary>Where the pages are now.</summary>
    public List<NavigatorPlace> Places(int now)
    {
        var places = new List<NavigatorPlace>();
        foreach (var p in new List<Panel>(_panels))
        {
            if (!Native.IsWindow(p.View)) { _panels.Remove(p); continue; }
            IntPtr top = Native.GetAncestor(p.View, Native.GA_ROOT);
            p.Around.Clear();
            for (IntPtr h = p.View; h != IntPtr.Zero && h != top; h = Native.GetParent(h)) p.Around.Add(h);
            p.Around.Add(top);
            if (!Native.IsWindowVisible(p.View)) { p.DoubtSince = null; continue; }      // behind another tab
            // One that does not look like the Navigator any more is left alone, but stays known for
            // as long as it exists: collapsed to its tabs, it does not, and it is to be covered at
            // once when it is back.
            int strip = StripOf(p.View);
            if (strip > 0) p.Strip = strip;
            if (!TrackingRules.Counts(strip > 0, ref p.DoubtSince, now)) continue;

            Native.RECT page = Native.ClientRectOnScreen(p.View);
            page.Bottom -= p.Strip;
            foreach (IntPtr h in p.Around)                      // a dock can be narrower than what is in it
            {
                Native.RECT r = Native.ClientRectOnScreen(h);
                page.Left = Math.Max(page.Left, r.Left); page.Top = Math.Max(page.Top, r.Top);
                page.Right = Math.Min(page.Right, r.Right); page.Bottom = Math.Min(page.Bottom, r.Bottom);
            }
            if (!page.IsEmpty) places.Add(new NavigatorPlace { View = p.View, Top = top, Page = page });
        }
        return places;
    }

    /// <summary>For the report: the panels in these windows, and what is in them. Classes and
    /// rectangles, and no text.</summary>
    public static string Describe(string product, IEnumerable<IntPtr> tops)
    {
        var sb = new StringBuilder();
        foreach (IntPtr top in tops)
            foreach (IntPtr h in Native.Descendants(top))
            {
                if (!IsOfAPanel(h)) continue;
                Native.RECT c = Native.ClientRectOnScreen(h);
                List<DialogControl> controls = PreviewFinder.InPicture(ControlsOf(h, c), c.W, c.H);
                string first = controls.Count == 0 ? "" : ", " + controls[0].Class + " " + controls[0].Rect;
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "      {0} panel {1}x{2} at {3},{4}, {5}{6}: {7}", product, c.W, c.H, c.Left, c.Top,
                    Wording.Count(controls.Count, "control", "controls"), first, StripOf(h) > 0 ? "the Navigator" : "another one"));
            }
        return sb.ToString();
    }
}

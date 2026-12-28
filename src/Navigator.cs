// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 Vixen420
//
// Abode Night View is free software: you may redistribute it and/or modify it
// under the terms of the GNU General Public License as published by the Free
// Software Foundation, either version 3 of the License, or (at your option) any
// later version. It comes with ABSOLUTELY NO WARRANTY. See the file LICENSE, or
// <https://www.gnu.org/licenses/>, for the full text.

// ============================================================================
//  Abode Night View - the Navigator panel of Photoshop and of Illustrator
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
//  In Illustrator, the view is a DroverLord, one of the buttons is to the left of the
//  field, and the field is in two more windows of the class DroverLord. Recorded in
//  Illustrator 2026 and 2027, where 40 panels were opened one after the other. Only CSS
//  Properties has a single text field in that corner as well, but one of many lines.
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

/// <summary>How a product builds its Navigator: the class of the view in the panel, and, by the
/// height of the zoom field, how far from the left edge that begins and how far above it the
/// page ends.</summary>
internal sealed class NavigatorLayout
{
    public string View;
    public double LeastLeft, MostLeft, Above;
}

/// <summary>What is known about the panel from outside.</summary>
internal static class NavigatorPanel
{
    public const string PaletteClass = "OWL.Palette";

    /// <summary>What a text field of Illustrator is in. It has nothing to show itself.</summary>
    private const string Container = "DroverLord - Window Class";

    /// <summary>
    /// How much of a panel's view, at its bottom, is not the page but the line under it and
    /// the controls, in pixels. 0 if this is not the Navigator.
    ///
    /// At 100 %, the zoom field of Photoshop is 52 by 12 pixels, 2 from the left and 6 from the
    /// bottom, and the line is 7 above it. That of Illustrator is 47 by 14, 31 from the left and 3
    /// from the bottom, and the line is 9 above it. Everything is measured by the height of the
    /// field and not by the scaling of the display, because both can scale their interface by
    /// themselves.
    /// </summary>
    public static int Strip(int w, int h, IEnumerable<DialogControl> controls, int dpi, NavigatorLayout layout)
    {
        List<DialogControl> seen = PreviewFinder.InPicture(controls, w, h);
        seen.RemoveAll(c => c.Class == Container);
        if (seen.Count != 1 || !"Edit".Equals(seen[0].Class, StringComparison.OrdinalIgnoreCase)) return 0;
        Native.RECT field = seen[0].Rect;
        int one = field.H;
        if (one < 8 || one > 26 * Math.Max(96, dpi) / 96) return 0;                  // of a single line, at up to 200 %
        if (field.W < 3 * one || field.W > 7 * one || field.Left < layout.LeastLeft * one || field.Left > layout.MostLeft * one) return 0;
        if (field.Bottom > h || h - field.Bottom > one) return 0;
        int strip = h - field.Top + (int)(layout.Above * one + 0.5);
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
/// The Navigators that are open. There is one per application at most, but not always at the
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
        public NavigatorLayout Layout;
        public int Strip;

        /// <summary>Since when it has not looked like the Navigator any more, or null. While a
        /// panel is resized, its field can be somewhere else for a moment.</summary>
        public int? DoubtSince;

        /// <summary>The view, and every window it is in.</summary>
        public List<IntPtr> Around = new List<IntPtr>();
    }

    private readonly Func<IntPtr, NavigatorLayout> _layoutOf;
    private readonly List<Panel> _panels = new List<Panel>();
    private readonly List<IntPtr> _searched = new List<IntPtr>();
    private int _calls;

    /// <param name="layoutOf">How the application that a window belongs to builds its Navigator, or
    /// null.</param>
    public NavigatorWatch(Func<IntPtr, NavigatorLayout> layoutOf) { _layoutOf = layoutOf; }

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
        if (Native.ClassOf(window).StartsWith("OWL.", StringComparison.Ordinal)) return Search(window);
        // The view, or something in it, at any depth.
        for (IntPtr h = window; h != IntPtr.Zero; h = Native.GetParent(h))
            if (Native.ClassOf(Native.GetParent(h)) == NavigatorPanel.PaletteClass) return Look(h);
        return false;
    }

    /// <summary>Is this window a Navigator, something in it, or something it is in?</summary>
    public bool Has(IntPtr window)
    {
        if (_panels.Count == 0) return false;
        for (IntPtr h = window; h != IntPtr.Zero; h = Native.GetParent(h)) if (_panels.Exists(p => p.View == h)) return true;
        return _panels.Exists(p => p.Around.Contains(window));
    }

    public void Clear() { _panels.Clear(); _searched.Clear(); }

    private bool Search(IntPtr window)
    {
        bool any = false;
        foreach (IntPtr h in Native.Descendants(window))
            if (Look(h)) any = true;
        return any;
    }

    private bool Look(IntPtr view)
    {
        if (view == IntPtr.Zero || !Native.IsWindowVisible(view) || Native.ClassOf(Native.GetParent(view)) != NavigatorPanel.PaletteClass ||
            _panels.Exists(p => p.View == view)) return false;
        NavigatorLayout layout = _layoutOf(view);
        if (!IsOfAPanel(view, layout)) return false;
        int strip = StripOf(view, layout);
        if (strip == 0) return false;
        _panels.Add(new Panel { View = view, Layout = layout, Strip = strip });
        return true;
    }

    private static bool IsOfAPanel(IntPtr view, NavigatorLayout layout)
    {
        return layout != null && Native.IsWindowVisible(view) && Native.ClassOf(view) == layout.View &&
               Native.ClassOf(Native.GetParent(view)) == NavigatorPanel.PaletteClass;
    }

    private static int StripOf(IntPtr view, NavigatorLayout layout)
    {
        Native.RECT c = Native.ClientRectOnScreen(view);
        return NavigatorPanel.Strip(c.W, c.H, ControlsOf(view, c), (int)Native.DpiOf(view), layout);
    }

    private static List<DialogControl> ControlsOf(IntPtr view, Native.RECT client)
    {
        var list = new List<DialogControl>();
        foreach (IntPtr h in Native.Descendants(view)) if (Native.IsWindowVisible(h)) list.Add(DialogControl.Of(h, client));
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
            int strip = StripOf(p.View, p.Layout);
            if (strip > 0) p.Strip = strip;
            if (!TrackingRules.Counts(strip > 0, ref p.DoubtSince, now)) continue;

            Native.RECT page = TargetRegistry.VisiblePart(p.View);
            page.Bottom = Math.Min(page.Bottom, Native.ClientRectOnScreen(p.View).Bottom - p.Strip);
            if (!page.IsEmpty) places.Add(new NavigatorPlace { View = p.View, Top = top, Page = page });
        }
        return places;
    }

    /// <summary>For the report: the panels in these windows, and what is in them. Classes and
    /// rectangles, and no text.</summary>
    public static string Describe(string product, NavigatorLayout layout, IEnumerable<IntPtr> tops)
    {
        var sb = new StringBuilder();
        foreach (IntPtr top in tops)
            foreach (IntPtr h in Native.Descendants(top))
            {
                if (!IsOfAPanel(h, layout)) continue;
                Native.RECT c = Native.ClientRectOnScreen(h);
                List<DialogControl> controls = PreviewFinder.InPicture(ControlsOf(h, c), c.W, c.H);
                string first = controls.Count == 0 ? "" : ", " + controls[0].Class + " " + controls[0].Rect;
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "      {0} panel {1}x{2} at {3},{4}, {5}{6}: {7}", product, c.W, c.H, c.Left, c.Top,
                    Wording.Count(controls.Count, "control", "controls"), first, StripOf(h, layout) > 0 ? "the Navigator" : "another one"));
            }
        return sb.ToString();
    }
}

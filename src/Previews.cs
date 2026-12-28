// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 Vixen420
//
// Abode Night View is free software: you may redistribute it and/or modify it
// under the terms of the GNU General Public License as published by the Free
// Software Foundation, either version 3 of the License, or (at your option) any
// later version. It comes with ABSOLUTELY NO WARRANTY. See the file LICENSE, or
// <https://www.gnu.org/licenses/>, for the full text.

// ============================================================================
//  Abode Night View - where the preview picture is in a dialog
// ----------------------------------------------------------------------------
//  Photoshop paints the preview of a filter, or of Image Size, straight into the
//  dialog. It is not a window, so there is nothing to ask for its rectangle. It
//  has to be found in the picture of the dialog: a solid rectangle that is not
//  background, not a control, and not a part of the interface.
//
//  Illustrator, InDesign, and InCopy do the same. The sizes of the previews in there
//  are known, and mostly their places, too, so that there is only to be seen whether
//  one is there (KnownPreview).
//
//  When in doubt, leave it. A preview that stays bright is an annoyance. A color
//  field that is dimmed shows wrong colors to somebody who is choosing one.
//
//  Everything in this file is a function of numbers: an array of pixels, the
//  rectangles of the visible controls, and a time in milliseconds. There is no
//  window, no clock, and no thread in it, so the self-test can put it through
//  made-up dialogs in every theme and through any sequence of events. The numbers
//  of real windows come from PreviewWatch.cs.
//
//      PreviewFinder   one picture of a dialog in, rectangles and reasons out
//      DialogCovers    what is covered in one open dialog, and when to look again
// ============================================================================

using System;
using System.Collections.Generic;
using System.Globalization;

/// <summary>A visible standard control, relative to the dialog's client area.</summary>
internal struct DialogControl
{
    public Native.RECT Rect;
    public string Class;

    /// <summary>Its handle and its style, where it is a real one.</summary>
    public IntPtr Window;
    public uint Style;

    /// <summary>One of the windows in a dialog with this client area.</summary>
    public static DialogControl Of(IntPtr window, Native.RECT client)
    {
        Native.RECT r = Native.RectOf(window);
        r.Left -= client.Left; r.Right -= client.Left; r.Top -= client.Top; r.Bottom -= client.Top;
        return new DialogControl { Window = window, Class = Native.ClassOf(window), Rect = r,
                                   Style = (uint)Native.GetWindowLongPtrW(window, Native.GWL_STYLE).ToInt64() };
    }

    public bool ScrollBar { get { return "ScrollBar".Equals(Class, StringComparison.OrdinalIgnoreCase); } }

    /// <summary>Not a control, but a window that nobody knows to be painted. Its place is left
    /// out of the picture, and holds nothing. See DialogPicture.</summary>
    public bool LeftOut;
}

/// <summary>What a solid rectangle in a dialog was taken for. Only Picture is
/// dimmed.</summary>
internal enum PreviewKind
{
    Picture,

    /// <summary>A picture perhaps, but with nothing bright enough in it.</summary>
    Dark,

    /// <summary>Black throughout: a black picture, or one the graphics card draws,
    /// which reads as black.</summary>
    Black,

    /// <summary>Not a rectangle, once what merely touches it is taken away.</summary>
    Shape,

    /// <summary>A scroll bar at its edge, or right beside it.</summary>
    List,

    /// <summary>An outline with mostly background inside.</summary>
    Frame,

    /// <summary>An area with controls on it.</summary>
    Panel,

    /// <summary>Flat colors: a swatch, an icon, a graph; or a low, long bar.</summary>
    Flat,

    /// <summary>A graph that tones are set in: the one in Curves, by the bars with all tones
    /// along two of its sides, or a histogram.</summary>
    Graph,

    /// <summary>The field in the Color Picker, by the bar beside it.</summary>
    Picker,

    /// <summary>Colors in even steps: another field to choose a color from, a
    /// gradient.</summary>
    Color,

    /// <summary>Cells at equal distances: a table of colors.</summary>
    Table,

    /// <summary>In Illustrator or InDesign: not of the size of any preview that is known.</summary>
    Other,
}

/// <summary>What is known about the preview in a dialog of Illustrator or InDesign.</summary>
internal struct KnownPreview
{
    /// <summary>Its place, by the size of the dialog, and that of a second one in a few. Then nothing
    /// is searched for, only whether they are there, and nothing but these places, with a few pixels
    /// around them, has to be in the picture. Null or empty when the dialog has another size.</summary>
    public IList<Native.RECT> Places;

    /// <summary>Whether a rectangle has the size of a preview that is known. Then nothing else is
    /// one.</summary>
    public Predicate<Native.RECT> IsSize;

    public bool IsOne { get { return IsSize != null; } }
}

/// <summary>A rectangle that was large and solid enough to be asked about.</summary>
internal sealed class PreviewCandidate
{
    public Native.RECT Rect;
    public PreviewKind Kind;

    /// <summary>How much of it is bright, in percent, counted in small tiles.</summary>
    public int Bright;

    /// <summary>How much of it is not background, in percent.</summary>
    public int Inside;

    /// <summary>The other numbers behind the decision, for the report.</summary>
    public string Numbers = "";

    /// <summary>This is in the place where a preview should be, and is something else. So this is
    /// another dialog, or another page of it.</summary>
    public bool SomethingElse;

    public string Reason
    {
        get
        {
            switch (Kind)
            {
                case PreviewKind.Picture: return "a picture";
                case PreviewKind.Dark: return "not dimmed: dark already";
                case PreviewKind.Black: return "not dimmed: reads as black, as a picture drawn by the graphics card does";
                case PreviewKind.Shape: return "not dimmed: not a solid rectangle";
                case PreviewKind.List: return "not dimmed: a scroll bar at its edge or right beside it, so a list";
                case PreviewKind.Frame: return "not dimmed: a frame, mostly background inside";
                case PreviewKind.Panel: return "not dimmed: controls on it";
                case PreviewKind.Flat: return "not dimmed: flat colors, like a swatch or a graph";
                case PreviewKind.Graph: return "not dimmed: all tones along two of its sides, like the graph in Curves, or bars side by side, like a histogram";
                case PreviewKind.Picker: return "not dimmed: a bar beside it, as high as itself, like the field in the Color Picker";
                case PreviewKind.Color: return "not dimmed: colors in even steps, like a gradient";
                case PreviewKind.Table: return "not dimmed: lines at equal distances, like a table of colors";
                case PreviewKind.Other: return "not dimmed: no preview of this size is known";
            }
            return "not dimmed";
        }
    }
}

/// <summary>What one look at a dialog found.</summary>
internal sealed class PreviewReading
{
    /// <summary>Why nothing could be looked for, or null.</summary>
    public string Failure;

    /// <summary>The background color, 0xRRGGBB, and how clear it was in percent.</summary>
    public int Background, BackgroundShare;

    /// <summary>How many of the controls can be seen in the picture.</summary>
    public int ControlsSeen;

    /// <summary>The edges along which the dialog has another color than its background, as in
    /// <see cref="AdobeTarget.OddEdges"/>.</summary>
    public int OddEdges;

    /// <summary>The parts of the dialog that were on a display, or null for all of
    /// it.</summary>
    public IList<Native.RECT> OnDisplay;

    public readonly List<PreviewCandidate> Candidates = new List<PreviewCandidate>();

    public bool IsColorPicker { get { return Candidates.Exists(c => c.Kind == PreviewKind.Picker); } }
}

// ---------------------------------------------------------------------------
//  Finding it
// ---------------------------------------------------------------------------
internal static class PreviewFinder
{
    // Lengths are for 100 % scaling and grow with it.

    /// <summary>Nothing narrower or lower than this is a preview.</summary>
    public const int MinSide = 40;

    /// <summary>Below this, a rectangle is as likely a swatch, an icon, or a button,
    /// and has to be full of detail to count as a picture. If it is long as well, it is
    /// a bar, such as the one with all hues in Hue/Saturation.</summary>
    public const int SmallSide = 100;

    /// <summary>The level that counts as bright. White under the default strength
    /// comes out at 115, so anything above that stands out next to a dimmed
    /// page.</summary>
    public const int BrightLevel = 120;

    /// <summary>The share of bright tiles, in percent, from which a picture is
    /// worth dimming. Of the preview in Image Size, that is a patch of about
    /// 57 by 57 pixels.</summary>
    public const int BrightShare = 3;

    private const int Tile = 8;              // tiles, not pixels: light text on a dark list is not a bright area
    private const int Tolerance = 3;         // per channel, still the background color
    private const int Edge = 5;              // pixels, at any scaling: as far as the edge of a dialog is looked at
    private const int FarthestRing = 8;      // pixels away from a control, for the same purpose
    private const int Thick = 3;             // pixels: background narrower than this separates nothing
    private const int ClearShare = 50;       // percent of the places looked at
    private const int Samples = 20000;       // per candidate; enough for a share in percent
    private const int MostCandidates = 12;
    private const int FewestLines = 6;       // of a table; a page with a strip of four panels has five at most
    private const int FlatCells = 60;        // percent of a table: of cells of 12 pixels with a line between them, 69 are flat
    private const int ManyColors = 40;       // percent: the four most frequent colors of a palette have less, a checkerboard has more
    private const int ThinnestBar = 16;      // pixels, at any scaling: the one in the Color Picker has 19 at least
    private const int EmptyShare = 20;       // percent: with less than this in it, the place of a preview is empty
    private const int Slack = 3;             // pixels: an edge of a known place can be as far off, with the rounding of a scaled interface
    public const int Around = 8;             // pixels: and as far around it is looked for the background of the dialog
    private const int Whole = 97;            // percent of an edge. In every dialog whose preview is whole in the recorded picture, it is 100
    private static readonly int[] InterfaceGrays = { 50, 83, 184, 240 };
    private const int Full = 70;             // percent of a column: a bar from black to white has the background color on its
                                             // way, and with web colors only, that is up to a quarter of it

    /// <summary>
    /// Look for preview pictures in the picture of a dialog's client area.
    /// </summary>
    /// <param name="px">0x..RRGGBB, row by row, <paramref name="w"/> by
    /// <paramref name="h"/>. It is only read, but for what is on no display.</param>
    /// <param name="isNew">The dialog has just appeared, or got another size, and has yet to
    /// prove that it has drawn itself.</param>
    /// <param name="onDisplay">The parts of the dialog that are on a display, or null when all
    /// of it is. The rest may never have been painted, and can read as black or white. It is
    /// overwritten with the background color, or it would hang together with the preview, and
    /// be covered as a part of it once the dialog is back.</param>
    /// <param name="odd">The edges along which it has another color than its background, as far
    /// as that is known.</param>
    /// <param name="onlyProof">Stop after that proof. All it takes is in <see cref="PlacesOfProof"/>,
    /// so the rest of the picture need not be there.</param>
    /// <param name="known">Of a dialog of Illustrator or InDesign. Empty for all others.</param>
    public static PreviewReading Find(int[] px, int w, int h, IList<DialogControl> controls, int dpi, bool isNew,
                                      IList<Native.RECT> onDisplay = null, int odd = 0, bool onlyProof = false,
                                      KnownPreview known = default(KnownPreview))
    {
        var notes = new Notes();
        try { return Find(px, w, h, InPicture(controls, w, h), dpi, isNew, onDisplay, odd, onlyProof, known, notes); }
        finally { notes.Overwrite(); }
    }

    /// <summary>The places in the picture of a dialog that show whether it has drawn itself: along
    /// its edges, and its controls with a few pixels around each.</summary>
    public static List<Native.RECT> PlacesOfProof(IEnumerable<DialogControl> controls, int w, int h, int dpi)
    {
        int away = (int)Math.Round(FarthestRing * Math.Max(1.0, dpi / 96.0));
        var places = new List<Native.RECT>
        {
            new Native.RECT { Right = w, Bottom = Math.Min(h, Edge) }, new Native.RECT { Top = Math.Max(0, h - Edge), Right = w, Bottom = h },
            new Native.RECT { Right = Math.Min(w, Edge), Bottom = h }, new Native.RECT { Left = Math.Max(0, w - Edge), Right = w, Bottom = h },
        };
        foreach (var c in InPicture(controls, w, h))
            places.Add(new Native.RECT { Left = Math.Max(0, c.Rect.Left - away), Top = Math.Max(0, c.Rect.Top - away),
                                         Right = Math.Min(w, c.Rect.Right + away), Bottom = Math.Min(h, c.Rect.Bottom + away) });
        return places;
    }

    /// <summary>
    /// The controls of which there is something in a client area of this size. A control that
    /// Photoshop does not need at the moment is not hidden, but parked 10,000 pixels
    /// below the dialog, and an empty label is 0 pixels wide. Windows calls both visible.
    /// </summary>
    public static List<DialogControl> InPicture(IEnumerable<DialogControl> controls, int w, int h)
    {
        var list = new List<DialogControl>();
        foreach (var c in controls)
            if (!c.Rect.IsEmpty && c.Rect.Left < w && c.Rect.Top < h && c.Rect.Right > 0 && c.Rect.Bottom > 0) list.Add(c);
        return list;
    }

    /// <summary>Is there something of this on a display?</summary>
    private static bool IsOn(IList<Native.RECT> onDisplay, int left, int top, int right, int bottom)
    {
        for (int i = 0; i < onDisplay.Count; i++)
        {
            Native.RECT r = onDisplay[i];
            if (left < r.Right && right > r.Left && top < r.Bottom && bottom > r.Top) return true;
        }
        return false;
    }

    /// <summary>
    /// What a search writes down about the picture: where the background is, where every
    /// stretch and every piece of the rest begins and ends, how much of each row and column
    /// a piece fills, and the colors, in the order they were met. Each of these shows what
    /// the picture looks like. So they are overwritten at the end, as the picture itself is.
    ///
    /// None of them grows, and none is small: a list that outgrows its array, and an array
    /// that the garbage collector moves, leave a copy behind.
    /// </summary>
    private sealed class Notes
    {
        private const int Fewest = 85000;                      // bytes; from there on, an array stays where it is
        private readonly List<Array> _arrays = new List<Array>();

        /// <summary>How often each color occurs, for whoever counts at the moment.</summary>
        public readonly Dictionary<int, int> Colors = new Dictionary<int, int>(2 * Samples);

        public bool[] Map(int n) { return Keep(new bool[Math.Max(n, Fewest)]); }
        public int[] Sums(int n) { return Keep(new int[Math.Max(n, Fewest / 4)]); }
        public Run[] Runs(int n) { return Keep(new Run[Math.Max(n, Fewest / 20)]); }
        public Blob[] Blobs(int n) { return Keep(new Blob[Math.Max(n, Fewest / 24)]); }

        private T[] Keep<T>(T[] array) { _arrays.Add(array); return array; }

        public void Overwrite()
        {
            foreach (Array a in _arrays) Array.Clear(a, 0, a.Length);
            Colors.Clear();
        }
    }

    private static PreviewReading Find(int[] px, int w, int h, IList<DialogControl> controls, int dpi, bool isNew,
                                       IList<Native.RECT> onDisplay, int odd, bool onlyProof, KnownPreview known, Notes notes)
    {
        var found = new PreviewReading { OnDisplay = onDisplay };
        double k = Math.Max(1.0, dpi / 96.0);

        var taken = new bool[w * h];
        foreach (var c in controls)
            for (int y = Math.Max(0, c.Rect.Top); y < Math.Min(h, c.Rect.Bottom); y++)
                for (int x = Math.Max(0, c.Rect.Left); x < Math.Min(w, c.Rect.Right); x++)
                    taken[y * w + x] = true;
        if (onDisplay != null)
            for (int y = 0, i = 0; y < h; y++)
                for (int x = 0; x < w; x++, i++) if (!IsOn(onDisplay, x, y, x + 1, y + 1)) taken[i] = true;

        // Where many controls stand on something of another shade, less than half of the places
        // have the background color. It is the one all along the edges all the same.
        found.Background = BackgroundOf(px, w, h, controls, taken, k, notes.Colors, out found.BackgroundShare);
        found.OddEdges = OddEdges(px, w, h, taken, found.Background, notes.Colors);
        if (found.BackgroundShare < ClearShare && (found.OddEdges & ~odd) != 0)
        { found.Failure = "no clear background color"; return found; }
        if (found.Background == 0)
        { found.Failure = "reads as black, as a dialog drawn by the graphics card does"; return found; }
        if (onDisplay != null)
            for (int y = 0, i = 0; y < h; y++)
                for (int x = 0; x < w; x++, i++) if (!IsOn(onDisplay, x, y, x + 1, y + 1)) px[i] = found.Background;

        // A window that has just appeared can hold what is on the screen under it, up
        // to the moment it draws itself: another picture, on another background. The
        // controls tell. Once nearly all of them can be seen where they are, and at
        // least half of them on the background, the rest is the dialog's own as well.
        // Not the scroll bars: they stand between two things. Nor what has been left out of
        // the picture. And on paper white, none of it counts: that is a page under the
        // dialog, and no interface is as light.
        //
        // Lines of text have something at the place of every control as well. But they do not
        // end where the dialog does, and it has its background all along its edges. That also
        // says whether it has drawn what it has become larger by.
        //
        // In a dialog of Illustrator or InDesign without a text field, there is no control, and the
        // edges are all there is. They have to have one of the four grays of the interface then.
        int asked = 0, onIt = 0;
        foreach (var c in controls)
        {
            if (c.ScrollBar || c.LeftOut || onDisplay != null && !IsOn(onDisplay, c.Rect.Left, c.Rect.Top, c.Rect.Right, c.Rect.Bottom)) continue;
            asked++;
            int around;
            if (!IsDrawn(px, w, h, taken, c.Rect, k, notes.Colors, out around)) continue;
            found.ControlsSeen++;
            if (Near(around, found.Background)) onIt++;
        }
        bool bare = asked == 0 && !(known.IsOne && Array.Exists(InterfaceGrays, g => Near(found.Background, g << 16 | g << 8 | g)));
        if (isNew && (bare || found.ControlsSeen * 4 < asked * 3 || onIt * 2 < asked || Near(found.Background, 0xFFFFFF) ||
                      (found.OddEdges & ~odd) != 0))
        {
            found.Failure = string.Format(CultureInfo.InvariantCulture,
                "not drawn yet: {0} of {1} controls can be seen, {2} on the background, and {3} of its edges", found.ControlsSeen, asked, onIt,
                (found.OddEdges & ~odd) == 0 ? "all" : "not all");
            return found;
        }
        if (onlyProof) return found;
        if (known.Places != null && known.Places.Count > 0)
        {
            foreach (Native.RECT place in known.Places)
            {
                PreviewCandidate there = In(place, px, w, h, controls, found.Background, onDisplay);
                there.SomethingElse = there.Kind == PreviewKind.Panel || there.Kind == PreviewKind.Shape;
                found.Candidates.Add(there);
            }
            // The first one says whether it is this dialog at all. Without it, the second one is none.
            if (found.Candidates[0].SomethingElse)
                foreach (var c in found.Candidates)
                {
                    c.SomethingElse = true;
                    if (c.Kind == PreviewKind.Picture) c.Kind = PreviewKind.Other;
                }
            return found;
        }

        Search(px, w, taken, controls, k, found, new Native.RECT { Right = w, Bottom = h }, found.Background, notes);
        if (known.IsOne)
            foreach (var c in found.Candidates)
                if (c.Kind == PreviewKind.Picture || c.Kind == PreviewKind.Flat && c.Bright >= BrightShare)
                    c.Kind = known.IsSize(c.Rect) ? PreviewKind.Picture : PreviewKind.Other;

        // The Color Picker has no preview. What is as white as a blank page there is the
        // color that has been chosen.
        if (found.IsColorPicker)
            foreach (var c in found.Candidates) if (c.Kind == PreviewKind.Picture) c.Kind = PreviewKind.Flat;
        return found;
    }

    /// <summary>
    /// What is in the place where the preview of this dialog is known to be. It need not look like
    /// a picture, and it can be as white as a list. But it is a box with exactly these edges, and
    /// with the background of the dialog around it. If that is not there, this is another dialog
    /// that happens to have the same size, or another page of this one.
    ///
    /// A switch such as "Show Preview" can leave the box empty: an outline, with the background of
    /// the dialog in it. And while a part of it is on no display, the size of the dialog has to do.
    /// </summary>
    private static PreviewCandidate In(Native.RECT place, int[] px, int w, int h, IList<DialogControl> controls, int background, IList<Native.RECT> onDisplay)
    {
        int n = 0, inside = 0, bright = 0;
        for (int y = place.Top + Slack; y < place.Bottom - Slack; y++)
            for (int x = place.Left + Slack; x < place.Right - Slack; x++, n++)
            {
                if (!Near(px[y * w + x], background)) inside++;
                if (Luma(px[y * w + x]) >= BrightLevel) bright++;
            }
        int edges = 0, clear = 0;
        for (int side = 0; side < 4; side++)
        {
            if (Exists(-Slack, Slack, d => Content(place, side, d, px, w, h, background) >= Whole)) edges++;
            if (Exists(Slack + 1, Around, d => Content(place, side, d, px, w, h, background) <= 100 - Whole)) clear++;
        }
        return new PreviewCandidate
        {
            Rect = place, Inside = 100 * inside / Math.Max(1, n), Bright = 100 * bright / Math.Max(1, n),
            Numbers = string.Format(CultureInfo.InvariantCulture, "in the place of the preview; {0} of its edges are there, {1} are clear outside", edges, clear),
            Kind = IsOn(place, controls) ? PreviewKind.Panel
                 : onDisplay != null && !new List<Native.RECT>(onDisplay).Exists(r => TargetRegistry.Inside(place, r, -Around)) ? PreviewKind.Picture
                 : edges < 4 || clear < 3 ? PreviewKind.Shape : inside * 100L < EmptyShare * n ? PreviewKind.Frame : PreviewKind.Picture,
        };
    }

    private static bool Exists(int from, int to, Predicate<int> ok)
    {
        for (int i = from; i <= to; i++) if (ok(i)) return true;
        return false;
    }

    /// <summary>How much of a line along one side of a rectangle is not background, in percent.</summary>
    /// <param name="side">0 is the left one, 1 the top, 2 the right, and 3 the bottom.</param>
    /// <param name="away">How far outside of it the line is, in pixels.</param>
    private static int Content(Native.RECT r, int side, int away, int[] px, int w, int h, int background)
    {
        bool upright = side % 2 == 0;
        int at = side == 0 ? r.Left - away : side == 1 ? r.Top - away : side == 2 ? r.Right - 1 + away : r.Bottom - 1 + away;
        int from = (upright ? r.Top : r.Left) + Slack, to = (upright ? r.Bottom : r.Right) - Slack, other = 0;
        if (at < 0 || at >= (upright ? w : h) || from >= to) return 50;           // neither there nor clear
        for (int i = from; i < to; i++) if (!Near(px[upright ? i * w + at : at * w + i], background)) other++;
        return 100 * other / (to - from);
    }

    /// <summary>Is there a control in this place?</summary>
    public static bool IsOn(Native.RECT place, IList<DialogControl> controls)
    {
        foreach (var c in controls)
        {
            int x = (c.Rect.Left + c.Rect.Right) / 2, y = (c.Rect.Top + c.Rect.Bottom) / 2;
            if (x >= place.Left && x < place.Right && y >= place.Top && y < place.Bottom) return true;
        }
        return false;
    }

    /// <summary>
    /// Look at every solid thing in <paramref name="area"/>, whose background color
    /// is given.
    ///
    /// A flat box may hold a picture in turn: a small document in the middle of the
    /// preview, on a pasteboard of another gray than the dialog. So the inside of
    /// one is searched as well, once, and the picture is then what is on it. Not on
    /// white, though. That is a list or a graph in a light theme, or a page, and a
    /// part of a page is not dimmed. Nor is a part of a black one: unless nearly all
    /// that is bright is in the pictures on it, the box is no pasteboard, but a night
    /// scene, and what was found there is a caption with speech balloons beside it.
    /// </summary>
    /// <param name="notes">Where everything goes that is written down on the way.</param>
    private static void Search(int[] px, int w, bool[] taken, IList<DialogControl> controls, double k,
                               PreviewReading found, Native.RECT area, int background, Notes notes)
    {
        bool onABox = background != found.Background;
        int side = (int)Math.Round(MinSide * k);
        Run[] runs;
        var blobs = Blobs(px, w, taken, area, background, (int)Math.Round(Thick * k), side, notes, out runs);
        int[] row = notes.Sums(area.H), column = notes.Sums(area.W + 1);
        blobs.Sort(delegate(Blob a, Blob b)        // the largest first, and always in the same order
        {
            int by = ((long)b.Box.W * b.Box.H).CompareTo((long)a.Box.W * a.Box.H);
            if (by == 0) by = a.Box.Top.CompareTo(b.Box.Top);
            return by != 0 ? by : a.Box.Left.CompareTo(b.Box.Left);
        });

        foreach (var b in blobs)
        {
            if (found.Candidates.Count >= MostCandidates) return;
            double[] edges;
            Native.RECT box = b.Box;
            bool solid = Trim(runs, b.First, k, row, column, ref box, out edges);
            if (box.W < side || box.H < side) continue;
            if (onABox && 10L * box.W * box.H >= 9L * area.W * area.H) continue;      // the flat box itself
            bool view = IsView(ref box, w, taken.Length / w, controls, k);
            int main, share; bool drawn;
            PreviewCandidate c = Judge(px, w, taken.Length / w, controls, k, found.Background, background, box, view, edges,
                                       notes.Colors, out main, out share, out drawn);
            if (!solid && c.Kind != PreviewKind.Frame) c.Kind = PreviewKind.Shape;
            found.Candidates.Add(c);
            if (view) continue;                                        // dimmed whole, or not at all

            bool flat = (c.Kind == PreviewKind.Flat || c.Kind == PreviewKind.Panel) && share >= 30;
            bool pasteboard = c.Kind == PreviewKind.Picture && drawn && share >= 50;
            if (onABox || White(main) || !flat && !pasteboard) continue;
            int first = found.Candidates.Count;
            Search(px, w, taken, controls, k, found, box, main, notes);
            var pictures = found.Candidates.GetRange(first, found.Candidates.Count - first);
            pictures.RemoveAll(x => x.Kind != PreviewKind.Picture);
            if (pictures.Count == 0) continue;
            if (c.Kind == PreviewKind.Panel) continue;                 // no page: it has controls on it, and they are bright as well
            long on = 0;
            foreach (var x in pictures) on += Bright(px, w, x.Rect, main);
            int line = (int)Math.Round(Thick * k);                     // the outline of the box is not on it
            var within = new Native.RECT { Left = box.Left + line, Top = box.Top + line, Right = box.Right - line, Bottom = box.Bottom - line };
            if (on * 10 < Bright(px, w, within, main) * 9) found.Candidates.RemoveAll(pictures.Contains);
            else c.Kind = PreviewKind.Flat;
        }
    }

    /// <summary>How many pixels in this box are bright and do not have the color of the
    /// pasteboard.</summary>
    private static long Bright(int[] px, int w, Native.RECT box, int pasteboard)
    {
        long n = 0;
        for (int y = box.Top; y < box.Bottom; y++)
            for (int x = box.Left; x < box.Right; x++)
                if (Luma(px[y * w + x]) >= BrightLevel && !Near(px[y * w + x], pasteboard)) n++;
        return n;
    }

    // --------------------------------------------------------- background

    /// <summary>
    /// The most frequent color around the visible controls and along the edge of
    /// the client area. Not directly around: an application that paints its own
    /// text fields draws the border of one there.
    /// </summary>
    private static int BackgroundOf(int[] px, int w, int h, IList<DialogControl> controls,
                                    bool[] taken, double k, Dictionary<int, int> count, out int share)
    {
        count.Clear();
        int all = 0;
        foreach (int d in new[] { 3, 6 })
        {
            int away = (int)Math.Round(d * k);
            foreach (var c in controls)
                all += Along(px, w, h, taken, count, c.Rect.Left - away, c.Rect.Top - away,
                             c.Rect.Right + away - 1, c.Rect.Bottom + away - 1);
        }
        foreach (int d in new[] { 1, Edge - 1 })
            all += Along(px, w, h, taken, count, d, d, w - 1 - d, h - 1 - d);

        int best = 0, most = 0;
        foreach (var kv in count) if (kv.Value > most) { most = kv.Value; best = kv.Key; }
        share = all == 0 ? 0 : (int)(100L * most / all);
        return best;
    }

    /// <summary>
    /// The edges along which there is something else than the background color, on more than a
    /// twentieth of their length. A control, such as a scroll bar, does not count. There are two
    /// lines to look at along each, a pixel from the end and four, and one of them will do,
    /// because a frame around everything can be on the other.
    /// </summary>
    private static int OddEdges(int[] px, int w, int h, bool[] taken, int background, Dictionary<int, int> count)
    {
        int odd = 0;
        for (int side = 0; side < 4; side++)
        {
            bool clean = false;
            foreach (int d in new[] { 1, Edge - 1 })
            {
                int other = 0;                                         // twice as many as there are: this outline has no width
                count.Clear();
                Along(px, w, h, taken, count, side == 2 ? w - 1 - d : d, side == 3 ? h - 1 - d : d,
                                              side == 0 ? d : w - 1 - d, side == 1 ? d : h - 1 - d);
                foreach (var kv in count) if (!Near(kv.Key, background)) other += kv.Value;
                if (other * 10L <= (side % 2 == 0 ? h : w)) clean = true;
            }
            if (!clean) odd |= 1 << side;
        }
        return odd;
    }

    /// <summary>Count the colors along the outline of a rectangle.</summary>
    private static int Along(int[] px, int w, int h, bool[] taken, Dictionary<int, int> count,
                             int left, int top, int right, int bottom)
    {
        int n = 0;
        for (int x = left; x <= right; x++)
        { n += Count(px, w, h, taken, count, x, top); n += Count(px, w, h, taken, count, x, bottom); }
        for (int y = top + 1; y < bottom; y++)
        { n += Count(px, w, h, taken, count, left, y); n += Count(px, w, h, taken, count, right, y); }
        return n;
    }

    private static int Count(int[] px, int w, int h, bool[] taken, Dictionary<int, int> count, int x, int y)
    {
        if (x < 0 || y < 0 || x >= w || y >= h || taken[y * w + x]) return 0;
        int c = px[y * w + x] & 0xFFFFFF, was;
        count.TryGetValue(c, out was);
        count[c] = was + 1;
        return 1;
    }

    /// <summary>Is there one even color around this control, and something else in its
    /// place? Not necessarily the background: controls can stand on a panel of
    /// another shade. Six pixels away, or eight, or three: the box around a text field can end
    /// right at six, and a frame around a few controls can be closer than that.</summary>
    private static bool IsDrawn(int[] px, int w, int h, bool[] taken, Native.RECT r, double k, Dictionary<int, int> count,
                                out int around)
    {
        around = 0;
        foreach (int d in new[] { 6, FarthestRing, 3 })
        {
            int away = (int)Math.Round(d * k), most = 0, even = 0, inside = 0;
            count.Clear();
            int all = Along(px, w, h, taken, count, r.Left - away, r.Top - away, r.Right + away - 1, r.Bottom + away - 1);
            foreach (var kv in count) if (kv.Value > most) { most = kv.Value; around = kv.Key; }
            foreach (var kv in count) if (Near(kv.Key, around)) even += kv.Value;
            if (all == 0 || even * 5 < all * 3) continue;

            for (int y = Math.Max(0, r.Top); y < Math.Min(h, r.Bottom); y++)
                for (int x = Math.Max(0, r.Left); x < Math.Min(w, r.Right); x++)
                    if (!Near(px[y * w + x], around) && ++inside >= 4) return true;
        }
        return false;
    }

    internal static bool Near(int a, int b)
    {
        int r = ((a >> 16) & 255) - ((b >> 16) & 255);
        int g = ((a >> 8) & 255) - ((b >> 8) & 255);
        int l = (a & 255) - (b & 255);
        return r <= Tolerance && r >= -Tolerance && g <= Tolerance && g >= -Tolerance &&
               l <= Tolerance && l >= -Tolerance;
    }

    // -------------------------------------------------- connected content

    /// <summary>A stretch of content in one row, from Left up to but not including
    /// Right, and which one is the next of the same piece, or -1.</summary>
    private struct Run { public int Y, Left, Right, Label, Next; }

    /// <summary>A connected piece, and the first and the last of its stretches.</summary>
    private struct Blob { public Native.RECT Box; public int First, Last; }

    /// <summary>
    /// Everything in the area that is neither background nor under a control, in
    /// connected pieces of a certain size at least.
    ///
    /// A picture can have the background color in it, and where it does so from edge to
    /// edge, it would fall into two: the border of a panel does it, once it has been
    /// blurred or scaled down to that very gray. So background only counts where it is
    /// a few pixels thick.
    /// </summary>
    private static List<Blob> Blobs(int[] px, int w, bool[] taken, Native.RECT area, int background, int thick, int side,
                                    Notes notes, out Run[] runs)
    {
        // Where a square of background of that size ends, to the right and downward; and
        // then, backward, whatever lies in one. Outside the area, all is background.
        int aw = area.W + 2 * thick, ah = area.H + 2 * thick;
        bool[] ground = notes.Map(aw * ah);
        var tall = new int[aw];
        for (int y = 0, i = 0; y < ah; y++)
        {
            int wide = 0, at = (area.Top + y - thick) * w + area.Left - thick;
            bool row = y >= thick && y < ah - thick;
            for (int x = 0; x < aw; x++, i++, at++)
            {
                bool content = row && x >= thick && x < aw - thick && !taken[at] && !Near(px[at], background);
                wide = content ? 0 : wide + 1;
                tall[x] = wide >= thick ? tall[x] + 1 : 0;
                ground[i] = tall[x] >= thick;
            }
        }
        Array.Clear(tall, 0, aw);
        for (int y = ah - 1, i = aw * ah - 1; y >= 0; y--)
        {
            int wide = 0;
            for (int x = aw - 1; x >= 0; x--, i--)
            {
                wide = ground[i] ? thick : wide - 1;
                tall[x] = wide > 0 ? thick : tall[x] - 1;
                ground[i] = tall[x] > 0;
            }
        }

        // What is under a control is left out as well. How many stretches remain? Each
        // begins and ends at something that is not content, at the latest at the margin.
        int many = 0;
        for (int y = area.Top; y < area.Bottom; y++)
            for (int x = area.Left, i = (y - area.Top + thick) * aw + thick; x < area.Right; x++, i++)
            {
                if (taken[y * w + x]) ground[i] = true;
                else if (!ground[i] && ground[i - 1]) many++;
            }

        runs = notes.Runs(many);
        var parent = new List<int>();
        int n = 0, above = 0, aboveEnd = 0;
        for (int y = area.Top; y < area.Bottom; y++)
        {
            int start = n, p = above, line = (y - area.Top + thick) * aw + thick - area.Left;
            for (int x = area.Left; x < area.Right; )
            {
                if (ground[line + x]) { x++; continue; }
                int left = x;
                while (!ground[line + x]) x++;

                int label = -1;
                while (p < aboveEnd && runs[p].Right < left) p++;
                int q = p;
                for (; q < aboveEnd && runs[q].Left <= x; q++)
                    label = label < 0 ? Root(parent, runs[q].Label) : Join(parent, label, runs[q].Label);
                if (q > p) p = q - 1;      // that one may touch the next stretch as well
                if (label < 0) { label = parent.Count; parent.Add(label); }
                runs[n++] = new Run { Y = y, Left = left, Right = x, Label = label, Next = -1 };
            }
            above = start; aboveEnd = n;
        }

        Blob[] all = notes.Blobs(parent.Count);                 // by the label of the first stretch
        for (int i = 0; i < n; i++)
        {
            Run r = runs[i];
            int root = Root(parent, r.Label);
            Blob b = all[root];
            if (b.Box.IsEmpty) b = new Blob { Box = new Native.RECT { Left = r.Left, Top = r.Y, Right = r.Right }, First = i };
            else runs[b.Last].Next = i;
            b.Last = i;
            b.Box.Left = Math.Min(b.Box.Left, r.Left);
            b.Box.Right = Math.Max(b.Box.Right, r.Right);
            b.Box.Bottom = r.Y + 1;
            all[root] = b;
        }
        var blobs = new List<Blob>();
        for (int i = 0; i < parent.Count; i++) if (all[i].Box.W >= side && all[i].Box.H >= side) blobs.Add(all[i]);
        return blobs;
    }

    private static int Root(List<int> parent, int i)
    {
        while (parent[i] != i) { parent[i] = parent[parent[i]]; i = parent[i]; }
        return i;
    }

    private static int Join(List<int> parent, int a, int b)
    {
        a = Root(parent, a); b = Root(parent, b);
        if (a < b) { parent[b] = a; return a; }
        parent[a] = b;
        return b;
    }

    /// <summary>
    /// Take away what only touches the rectangle, such as a label, a focus ring, or
    /// a line around it: move each side inward until six lines in a row are covered
    /// for two fifths at least. The rest of an edge may have the background color; a
    /// picture is allowed to.
    /// </summary>
    /// <param name="first">The first stretch of the piece.</param>
    /// <param name="row">Room for the sums of the rows, and <paramref name="column"/> for
    /// those of the columns.</param>
    /// <param name="box">The box around the piece; the rectangle afterward, if there
    /// is one.</param>
    /// <param name="edges">How much of the left, top, right, and bottom edge is
    /// content, from 0 to 1.</param>
    /// <returns>False when there is no solid rectangle in it.</returns>
    private static bool Trim(Run[] runs, int first, double k, int[] row, int[] column, ref Native.RECT box, out double[] edges)
    {
        int deep = (int)Math.Round(6 * k);
        Native.RECT now = box;
        edges = null;
        while (true)
        {
            Array.Clear(row, 0, now.H);
            Array.Clear(column, 0, now.W + 1);
            for (int i = first; i >= 0; i = runs[i].Next)
            {
                Run r = runs[i];
                if (r.Y < now.Top || r.Y >= now.Bottom) continue;
                int left = Math.Max(r.Left, now.Left), right = Math.Min(r.Right, now.Right);
                if (left >= right) continue;
                row[r.Y - now.Top] += right - left;
                column[left - now.Left]++; column[right - now.Left]--;
            }
            for (int x = 1; x < now.W; x++) column[x] += column[x - 1];

            int l = Solid(column, now.W, now.H, deep, false), t = Solid(row, now.H, now.W, deep, false);
            int e = Solid(column, now.W, now.H, deep, true), u = Solid(row, now.H, now.W, deep, true);
            bool none = l < 0 || t < 0 || e <= l || u <= t;
            if (edges == null || !none)
                edges = none ? new[] { (double)column[0] / now.H, (double)row[0] / now.W,
                                       (double)column[now.W - 1] / now.H, (double)row[now.H - 1] / now.W }
                             : new[] { (double)column[l] / now.H, (double)row[t] / now.W,
                                       (double)column[e] / now.H, (double)row[u] / now.W };
            if (none) return false;
            if (l == 0 && t == 0 && e == now.W - 1 && u == now.H - 1) { box = now; return true; }

            now = new Native.RECT { Left = now.Left + l, Top = now.Top + t,
                                    Right = now.Left + e + 1, Bottom = now.Top + u + 1 };
        }
    }

    /// <summary>The first line, from one end or the other, with which enough covered
    /// lines in a row begin; -1 if there is none.</summary>
    private static int Solid(int[] line, int n, int length, int deep, bool fromTheEnd)
    {
        for (int i = 0, run = 0; i < n; i++)
        {
            run = line[fromTheEnd ? n - 1 - i : i] * 5 >= length * 2 ? run + 1 : 0;
            if (run == deep) return fromTheEnd ? n - 1 - (i - deep + 1) : i - deep + 1;
        }
        return -1;
    }

    // ----------------------------------------------------- picture or not

    /// <param name="theme">The background color of the dialog.</param>
    /// <param name="background">The color around this rectangle, which is another one
    /// inside a flat box.</param>
    /// <param name="view">It is a view of a picture, by its scroll bars. Then all that is left
    /// to ask is whether there is something bright in it.</param>
    /// <param name="main">Its most frequent color, and in <paramref name="share"/> how
    /// much of it has that, in percent.</param>
    /// <param name="drawn">It is drawn in flat colors.</param>
    private static PreviewCandidate Judge(int[] px, int w, int h, IList<DialogControl> controls, double k,
                                          int theme, int background, Native.RECT box, bool view, double[] edges,
                                          Dictionary<int, int> colors, out int main, out int share, out bool drawn)
    {
        // Tiles: how much is bright, and how much is white paper.
        int tile = (int)Math.Round(Tile * k), tiles = 0, bright = 0, paper = 0;
        for (int top = box.Top; top < box.Bottom; top += tile)
            for (int left = box.Left; left < box.Right; left += tile)
            {
                long luma = 0, spread = 0; int n = 0;
                for (int y = top; y < Math.Min(box.Bottom, top + tile); y++)
                    for (int x = left; x < Math.Min(box.Right, left + tile); x++)
                    {
                        int c = px[y * w + x], r = (c >> 16) & 255, g = (c >> 8) & 255, b = c & 255;
                        luma += (54 * r + 183 * g + 19 * b) >> 8;
                        spread += Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b));
                        n++;
                    }
                tiles++;
                if (luma >= (long)BrightLevel * n) bright++;
                if (luma >= 240L * n && spread <= 24L * n) paper++;
            }

        // Single pixels, evenly spread: what it is drawn with. The step shares no
        // factor with the width, or it would run down the same columns and see
        // only one phase of a dot pattern.
        long area = (long)box.W * box.H;
        int step = (int)Math.Max(1, area / Samples);
        while (SharesFactor(step, box.W)) step++;
        colors.Clear();
        int apart = (int)Math.Round(8 * k), centers = 0, straight = 0, down = 0;
        int seen = 0, inside = 0, black = 0, flat = 0, upright = 0, smooth = 0, pure = 0, colored = 0;
        for (long i = 0; i < area; i += step)
        {
            int x = box.Left + (int)(i % box.W), y = box.Top + (int)(i / box.W), at = y * w + x;
            seen++;
            int c = px[at] & 0xFFFFFF;
            if (!Near(c, background)) inside++;
            int right = px[x + 1 < box.Right ? at + 1 : at] & 0xFFFFFF;
            int below = px[y + 1 < box.Bottom ? at + w : at] & 0xFFFFFF;
            if (c == 0) black++;
            if (c == right && c == below) flat++;
            if (c == below) upright++;
            if (Step(c, right) <= 8 && Step(c, below) <= 8) smooth++;
            int r = (c >> 16) & 255, g = (c >> 8) & 255, b = c & 255;
            int high = Math.Max(r, Math.Max(g, b)), low = Math.Min(r, Math.Min(g, b));
            if (high >= 40 && 100 * (high - low) >= 93 * high) pure++;
            if (high - low >= 32) colored++;
            int was;
            colors.TryGetValue(c, out was);
            colors[c] = was + 1;

            if (x - apart < box.Left || x + apart >= box.Right || y - apart < box.Top || y + apart >= box.Bottom) continue;
            centers++;
            if (!Straight(px[at - apart * w], c, px[at + apart * w])) continue;
            down++;
            if (Straight(px[at - apart], c, px[at + apart])) straight++;
        }

        main = 0; share = 0;
        foreach (var kv in colors) if (kv.Value > share) { share = kv.Value; main = kv.Key; }
        share = 100 * share / seen;
        var most = new List<int>(colors.Values);
        most.Sort();
        int four = 0;
        for (int i = most.Count - 1; i >= 0 && i >= most.Count - 4; i--) four += most[i];

        int Inside = 100 * inside / seen;
        var found = new PreviewCandidate { Rect = box, Bright = 100 * bright / tiles, Inside = Inside };
        int Paper = 100 * paper / tiles, Colored = 100 * colored / seen,
            Four = 100 * four / seen, Flat = 100 * flat / seen, Upright = 100 * upright / seen, Smooth = 100 * smooth / seen,
            Even = centers == 0 ? 0 : 100 * straight / centers, Down = centers == 0 ? 0 : 100 * down / centers,
            Pure = 100 * pure / seen;
        found.Numbers = string.Format(CultureInfo.InvariantCulture,
            "edges {0:0}/{1:0}/{2:0}/{3:0}, inside {4}, paper {5}, colored {6}, one color {7}, four {8}, flat {9}, " +
            "upright {10}, smooth {11}, even {12}, downward {13}, pure {14}",
            100 * edges[0], 100 * edges[1], 100 * edges[2], 100 * edges[3], Inside, Paper, Colored, share, Four,
            Flat, Upright, Smooth, Even, Down, Pure);

        // A computed field changes in even steps along straight lines: in both
        // directions, but for a few kinks where pure hues meet, or from top to bottom
        // with the hues, which bend, from left to right. A blurred picture is as smooth,
        // but bends in both, unless the blur is a very strong one. The planes of Lab
        // bend as well, so the field in the Color Picker is not told by its colors.
        bool computed = Flat < 90 && Smooth >= 97 && (Even >= 90 || Even >= 60 && Pure >= 3 || Down >= 97 && Colored >= 10);

        // Drawn in flat colors, as an interface is, and as line art on a page can be.
        // The bars of a graph are flat only from top to bottom once there are gaps
        // between them. In a dark theme, the page is the one that is black, white, and
        // gray, with some white paper or in one light tone all over, or has a lot of
        // paper, whatever is on it. In a light theme that proves nothing, because lists
        // and graphs are drawn on white there, too: only a page that is nearly blank
        // counts, and only in the corner where a preview is, with every control to the
        // right of it or below it.
        drawn = Flat >= 90 || Four >= 90 && (Flat >= 80 || Upright >= 95);
        bool page = Luma(theme) >= 150 ? Paper >= 90 && InTheCorner(box, controls)
                                       : Colored < 10 && (Paper >= BrightShare || share >= 95 && Luma(main) >= BrightLevel) ||
                                         Paper >= 25;
        bool small = box.W < SmallSide * k || box.H < SmallSide * k;
        bool bar = small && Math.Max(box.W, box.H) >= 4 * Math.Min(box.W, box.H);

        if (view) found.Kind = black >= seen * 0.995 ? PreviewKind.Black : found.Bright < BrightShare ? PreviewKind.Dark : PreviewKind.Picture;
        else if (edges[0] + edges[1] + edges[2] + edges[3] < 3.0) found.Kind = PreviewKind.Shape;
        else if (HasScrollBar(box, controls, k)) found.Kind = PreviewKind.List;
        else if (Inside < 50) found.Kind = PreviewKind.Frame;
        else if (HasControls(box, controls)) found.Kind = PreviewKind.Panel;
        else if (background == theme && IsPicker(px, w, h, box, background)) found.Kind = PreviewKind.Picker;
        else if (HasTones(px, w, h, box)) found.Kind = PreviewKind.Graph;
        else if (black >= seen * 0.995) found.Kind = PreviewKind.Black;
        else if (found.Bright < BrightShare) found.Kind = PreviewKind.Dark;
        else if (computed) found.Kind = PreviewKind.Color;
        else if (IsHistogram(px, w, box, k)) found.Kind = PreviewKind.Graph;
        else if (bar || small && Four >= 60 || drawn && !page) found.Kind = PreviewKind.Flat;
        else if (Four < ManyColors ? Flat >= FlatCells && IsTable(px, w, box, k, true)
                                   : Four < 90 && Flat >= 70 && IsTable(px, w, box, k, false)) found.Kind = PreviewKind.Table;
        else found.Kind = PreviewKind.Picture;
        return found;
    }

    /// <summary>
    /// The graph in Curves. With a fine grid and the histogram of a photo in it, it is as full of
    /// detail as a picture. But there is a thin bar with all tones right under it, as wide as
    /// itself, and another one beside it to the left, as high.
    /// </summary>
    private static bool HasTones(int[] px, int w, int h, Native.RECT box)
    {
        // By its size, because the interface can have another scaling than the monitor. Each bar
        // is a hundredth of it wide, and as far away.
        int reach = Math.Min(box.W, box.H) / 20;
        bool under = false, beside = false;
        for (int i = -reach; i < reach && !(under && beside); i++)
        {
            int y = box.Bottom + i, x = box.Left + i;
            under = under || y < h && IsRamp(px, y * w + box.Left + reach, 1, box.W - 2 * reach);
            beside = beside || x >= 0 && IsRamp(px, (box.Top + reach) * w + x, w, box.H - 2 * reach);
        }
        return under && beside;
    }

    /// <summary>Do the colors go evenly from one end of this line to the other, over most of what
    /// there is between dark and light?</summary>
    private static bool IsRamp(int[] px, int at, int step, int n)
    {
        int first = px[at], last = px[at + (n - 1) * step];
        if (Step(first, last) < 160) return false;
        for (int s = 0; s <= 16; s += 8)
        {
            int from = (first >> s) & 255, to = (last >> s) & 255;
            for (int i = 0; i < n; i++)
            {
                int c = (px[at + i * step] >> s) & 255;
                if (Math.Abs(c - from - (to - from) * i / (n - 1)) > 32) return false;
            }
        }
        return true;
    }

    /// <summary>
    /// A histogram, as in Levels and Threshold. In a scaled interface, its bars run into each
    /// other, and it has as many colors as a picture. But from the top down, there is the same
    /// ground over all of them, and each goes from that to the color of the bars without ever
    /// turning back. And they are of many heights, or two colors above each other would be one.
    /// </summary>
    private static bool IsHistogram(int[] px, int w, Native.RECT box, double k)
    {
        // Without its outline. That can be thicker than the scaling of the monitor says.
        int line = Math.Max((int)Math.Round(Thick * k), Math.Min(box.W, box.H) / 25);
        int left = box.Left + line, right = box.Right - line, top = box.Top + line, bottom = box.Bottom - line, ground = 0, most = 0;
        for (int i = 1; i < 8; i++)                                    // the color that most columns begin with
        {
            int color = px[top * w + left + (right - left) * i / 8], same = 0;
            for (int x = left; x < right; x++) if (Near(px[top * w + x], color)) same++;
            if (same > most) { most = same; ground = color; }
        }
        int fit = 0, steps = 0, last = 0, dark = Luma(ground), light = 0;
        for (int x = left; x < right; x++) light += Luma(px[(bottom - 1) * w + x]) - dark;
        int up = light >= 0 ? 1 : -1;                                  // light bars on dark, or the other way round
        for (int x = left; x < right; x++)
        {
            int far = dark, y = top, high = 0;
            for (; y < bottom; y++)
            {
                int c = Luma(px[y * w + x]);
                if ((c - far) * up < -Tolerance) break;
                if ((c - far) * up > 0) far = c;
                if (Math.Abs(c - dark) > 2 * Tolerance) high++;
            }
            if (y == bottom) fit++;
            if (Math.Abs(high - last) > 1) steps++;
            last = high;
        }
        return fit * 10 >= (right - left) * 9 && steps * 10 >= right - left;
    }

    /// <summary>
    /// The field in the Color Picker, by the bar to the right of it, for what is the same all
    /// over the field. Its size does not tell: the older Color Picker has a field of 256 by 256
    /// pixels, the newer one can be resized, and the scaling of both need not be the
    /// monitor's. The bar tells. It is as high as the field, 19 to 22 pixels wide at 100 %, and
    /// two thirds of its own width away. A scroll bar is closer, and another picture is wider.
    ///
    /// In the older one, the mark on the bar comes so close to both that field, mark, and bar
    /// hang together. The bar is at the right end of the box then.
    /// </summary>
    private static bool IsPicker(int[] px, int w, int h, Native.RECT box, int background)
    {
        int end = EndOf(px, w, (box.Left + box.Right) / 2, box, background), from = end;
        while (from < w && Filled(px, w, from, box.Top, box.Bottom, background) < Full) from++;
        int to = EndOf(px, w, from, box, background), gap = from - end, wide = to - from;
        if (wide < ThinnestBar || 10 * gap < 3 * wide || gap > wide) return false;

        // It has one color from left to right, and a clear one in most rows. A gradation that
        // comes to the gray of the dialog near the edge of a preview has not, nor has the frame
        // of a page after a blur.
        int even = 0, clear = 0;
        for (int y = box.Top; y < box.Bottom; y++)
        {
            int left = px[y * w + from + wide / 4], right = px[y * w + from + wide * 3 / 4];
            if (Near(left, right)) even++;
            if (Step(left, background) > 4 * Tolerance) clear++;
        }
        if (even * 10 < box.H * 9 || clear * 2 < box.H) return false;

        // After it, there is room, and nothing but the other mark: another picture can begin
        // with a strip as narrow as that.
        int free = to;
        while (free < w && Filled(px, w, free, box.Top, box.Bottom, background) > 30) free++;
        if (free - to > wide / 2) return false;

        // The field can be in two pieces: a gray one has the gray of the dialog in it, from
        // edge to edge. So the bar says how high it is, and the field has to go on along it.
        // It is asked in its middle, unless what stands there is a gap between two strips.
        int at = (from + to) / 2, top = box.Top, bottom = box.Bottom;
        if (Filled(px, w, at, top, bottom, background) < Full) at = from;
        while (Near(px[top * w + at], background)) top++;
        while (Near(px[(bottom - 1) * w + at], background)) bottom--;
        int high = bottom - top;
        if (10 * (box.H - high) > box.H) return false;
        for (int y = top - 1; y >= 0 && top - y <= wide; y--) if (!Near(px[y * w + at], background)) top = y;
        for (int y = bottom; y < h && y - bottom < wide; y++) if (!Near(px[y * w + at], background)) bottom = y + 1;
        return bottom - top >= 8 * wide && Filled(px, w, (box.Left + end) / 2, top, bottom, background) >= Full;
    }

    /// <summary>Where what stands in this column ends to the right: before three columns in a
    /// row that are not full. A line around it can be a pixel or two away.</summary>
    private static int EndOf(int[] px, int w, int x, Native.RECT box, int background)
    {
        int end = x;
        for (; x < w && x - end < Thick; x++) if (Filled(px, w, x, box.Top, box.Bottom, background) >= Full) end = x + 1;
        return end;
    }

    /// <summary>How much of this column, between two rows, is not background, in
    /// percent.</summary>
    private static int Filled(int[] px, int w, int x, int top, int bottom, int background)
    {
        int n = 0;
        for (int y = top; y < bottom; y++) if (!Near(px[y * w + x], background)) n++;
        return 100 * n / (bottom - top);
    }

    private static bool InTheCorner(Native.RECT box, IList<DialogControl> controls)
    {
        foreach (var c in controls) if (c.Rect.Left < box.Right && c.Rect.Top < box.Bottom) return false;
        return true;
    }

    /// <summary>
    /// Cells of many colors, such as the table of an indexed picture or a book of inks: the
    /// lines of a grid, in one direction at least. They are there to choose a color from.
    /// </summary>
    /// <param name="palette">So many colors that it can only be one. A line need not go all the
    /// way then: the last row can end anywhere, the lines between the rows are in every
    /// column, and one cell can have the color of the dialog. The squares behind a
    /// transparent picture are a grid as well, but of two colors.</param>
    private static bool IsTable(int[] px, int w, Native.RECT box, double k, bool palette)
    {
        int tenths = palette ? 6 : 9;
        return Lines(px, w, box, k, false, tenths) >= FewestLines || Lines(px, w, box, k, true, tenths) >= FewestLines;
    }

    /// <summary>How many lines cross the box, from top to bottom or from left to right, if
    /// they are at equal distances. 0 if they are not.</summary>
    /// <param name="tenths">Over how much of the length the picture has to change at a
    /// line.</param>
    private static int Lines(int[] px, int w, Native.RECT box, double k, bool upright, int tenths)
    {
        int n = upright ? box.W : box.H, length = upright ? box.H : box.W, step = upright ? 1 : w, along = upright ? w : 1;
        int lines = 0, last = 0, apart = 0;
        for (int i = 1; i < n; i++)
        {
            int at = box.Top * w + box.Left + i * step, other = 0;
            for (int j = 0; j < length; j++, at += along) if (((px[at] ^ px[at - step]) & 0xFFFFFF) != 0) other++;
            if (other * 10L < (long)length * tenths) continue;
            if (lines > 0 && i - last <= 3 * k) continue;              // the other side of the same line
            if (lines == 1) apart = i - last;
            else if (lines > 1 && Math.Abs(i - last - apart) > 1 + k) return 0;
            if (lines == 1 && apart < Tile) return 0;                  // at any scaling: the interface can be smaller than the monitor's
            lines++; last = i;
        }
        return lines;
    }

    /// <summary>Is there a view of a picture among these windows: a scroll bar, and a second
    /// one under it that ends where the first one begins?</summary>
    public static bool HasView(IList<DialogControl> controls, int dpi)
    {
        foreach (var side in controls)
        {
            Native.RECT v = side.Rect, box = new Native.RECT { Left = v.Left - 1, Top = v.Top, Right = v.Left, Bottom = v.Bottom };
            if (side.ScrollBar && IsView(ref box, int.MaxValue, int.MaxValue, controls, Math.Max(1.0, dpi / 96.0))) return true;
        }
        return false;
    }

    /// <summary>
    /// Those of the windows that are left out of the picture which are a view of one all the
    /// same, as the scroll bars around them say. The picture in Liquify is in such a window. It
    /// is not looked at, so it is dimmed by its place, whatever is in it. Of one inside another,
    /// only the outer one, which Windows names first: it would be dimmed twice.
    /// </summary>
    public static List<DialogControl> ViewsByPlace(List<DialogControl> controls, int dpi)
    {
        var views = new List<DialogControl>();
        foreach (var c in controls)
        {
            Native.RECT box = c.Rect;
            if (c.LeftOut && IsView(ref box, int.MaxValue, int.MaxValue, controls, Math.Max(1.0, dpi / 96.0)) &&
                !views.Exists(v => TargetRegistry.Inside(c.Rect, v.Rect, 0))) views.Add(c);
        }
        return views;
    }

    /// <summary>
    /// Is this a view of a picture? The older filters and the Filter Gallery show the picture
    /// in one, with a scroll bar to the right of it, as high as itself, and a second one
    /// under it, which ends where the first one begins. A list has only the first.
    ///
    /// There is a line around the view and its scroll bars. The first one begins and ends with
    /// the view, so it also says how thick that line is.
    /// </summary>
    /// <param name="box">The view alone, without that line, if it is one.</param>
    private static bool IsView(ref Native.RECT box, int w, int h, IList<DialogControl> controls, double k)
    {
        int reach = (int)Math.Round(4 * k);
        foreach (var side in controls)
        {
            Native.RECT v = side.Rect;
            if (!side.ScrollBar || Math.Abs(v.Left - box.Right) > reach || Math.Abs(v.Top - box.Top) > reach) continue;
            foreach (var under in controls)
            {
                Native.RECT u = under.Rect;
                if (!under.ScrollBar || Math.Abs(u.Top - v.Bottom) > reach || Math.Abs(u.Right - v.Left) > reach) continue;
                box = new Native.RECT { Left = box.Left + Math.Max(0, v.Top - box.Top), Top = Math.Max(0, v.Top),
                                        Right = Math.Min(w, v.Left), Bottom = Math.Min(h, v.Bottom) };
                return true;
            }
        }
        return false;
    }

    /// <summary>A scroll bar at the edge of this box, along half of it at least; or one to the
    /// right of it, no farther away than it is wide, and exactly as high.</summary>
    private static bool HasScrollBar(Native.RECT box, IList<DialogControl> controls, double k)
    {
        int reach = (int)Math.Round(4 * k);
        foreach (var c in controls)
        {
            if (!c.ScrollBar) continue;
            int across = Math.Min(box.Right, c.Rect.Right) - Math.Max(box.Left, c.Rect.Left);
            int down = Math.Min(box.Bottom, c.Rect.Bottom) - Math.Max(box.Top, c.Rect.Top);
            if (c.Rect.H >= c.Rect.W ? across >= -reach && down * 2 >= box.H
                                     : down >= -reach && across * 2 >= box.W) return true;
            if (c.Rect.Left >= box.Right && c.Rect.Left - box.Right <= c.Rect.W &&
                Math.Abs(c.Rect.Top - box.Top) <= reach && Math.Abs(c.Rect.Bottom - box.Bottom) <= reach) return true;
        }
        return false;
    }

    /// <summary>
    /// Are there controls on this rectangle? At least three, or some that take up a
    /// fifth of it: a single small one may lie on a preview, such as the zoom
    /// percentage while the pointer is over it.
    /// </summary>
    internal static bool HasControls(Native.RECT box, IList<DialogControl> controls)
    {
        int on = 0; long under = 0;
        foreach (var c in controls)
        {
            int x = (c.Rect.Left + c.Rect.Right) / 2, y = (c.Rect.Top + c.Rect.Bottom) / 2;
            if (x < box.Left || x >= box.Right || y < box.Top || y >= box.Bottom) continue;
            on++; under += (long)c.Rect.W * c.Rect.H;
        }
        return on >= 3 || under * 5 >= (long)box.W * box.H;
    }

    private static int Luma(int c)
    { return (54 * ((c >> 16) & 255) + 183 * ((c >> 8) & 255) + 19 * (c & 255)) >> 8; }

    private static bool White(int c) { return Near(c, 0xFFFFFF) || Luma(c) >= 240; }

    /// <summary>The middle one of three colors is halfway between the others, but for
    /// rounding.</summary>
    private static bool Straight(int a, int middle, int b)
    {
        for (int s = 0; s <= 16; s += 8)
            if (Math.Abs(((a >> s) & 255) + ((b >> s) & 255) - 2 * ((middle >> s) & 255)) > 2) return false;
        return true;
    }

    /// <summary>The largest difference in one channel.</summary>
    private static int Step(int a, int b)
    {
        int r = Math.Abs(((a >> 16) & 255) - ((b >> 16) & 255));
        int g = Math.Abs(((a >> 8) & 255) - ((b >> 8) & 255));
        int l = Math.Abs((a & 255) - (b & 255));
        return Math.Max(r, Math.Max(g, l));
    }

    private static bool SharesFactor(int a, int b)
    {
        while (b != 0) { int t = a % b; a = b; b = t; }
        return a > 1;
    }
}

// ---------------------------------------------------------------------------
//  Keeping it covered
// ---------------------------------------------------------------------------
/// <summary>One covered picture, relative to the dialog's client area.</summary>
internal sealed class PreviewCover
{
    /// <summary>Tells the covers of one dialog apart, so that an overlay stays with
    /// its picture when another one comes or goes.</summary>
    public int Id;

    public Native.RECT Rect;

    /// <summary>Two looks at this dialog have found it. False while it is only
    /// remembered from the last dialog of the same shape.</summary>
    public bool Found;

    /// <summary>The layout has changed since it was found, so it has to be found
    /// again to stay.</summary>
    public bool Moved;

    /// <summary>The dialog had not drawn itself when it was found. So that was no picture of its
    /// own, and only one that is found in its place now keeps it.</summary>
    public bool Premature;

    /// <summary>Found when the layout had been the same for a while. Before that, the
    /// dialog may not have been painted since it was resized: what was found is the old
    /// picture then, and a smaller one may still take its place.</summary>
    public bool Final;

    /// <summary>When a look first did not find anything there any more, or null.</summary>
    public int? MissingSince;
}

/// <summary>
/// What is covered in one open dialog, and when to look at it again.
///
/// Three rules carry it. Nothing is covered on the strength of a single look,
/// because the dialog may still be drawing itself. Once covered, a picture stays
/// covered while something solid is in its place, however dark it has become: a
/// preview that is redrawn must not blink. And what is covered has to be there:
/// when controls take its place, or the place is empty for a while, the cover
/// goes. So it does, at once, when the dialog turns out to be the Color Picker.
/// </summary>
internal sealed class DialogCovers
{
    /// <summary>Between two looks, the second of which is to confirm the first, and
    /// how long that pace is kept up for a dialog that never holds still. It has held
    /// still when its layout has been the same for the last of these.</summary>
    public const int SoonMs = 30, SoonForMs = 2000, StillMs = 500;

    /// <summary>Between looks at a dialog that holds still, while it is new and
    /// after that.</summary>
    public const int LaterMs = 400, NewForMs = 6000, SeldomMs = 1500;

    /// <summary>How long a covered place may be empty. A preview that is drawn anew
    /// is erased first. After a change of layout, that is a poor explanation.</summary>
    public const int EmptyMs = 1500, EmptyAfterChangeMs = 300;

    /// <summary>For how long a new dialog has to prove that it has drawn itself
    /// before it is searched, and how long a cover that is only remembered stays
    /// without a look that could be used. The second has to be the longer one: a
    /// dialog in which few controls can be seen would lose its cover, and get it
    /// back a moment later, each time it is opened. Both begin once its application
    /// has painted it. Until then, there is no look, and the cover stays.</summary>
    public const int UndrawnMs = 2000, FaithMs = 3000;

    /// <summary>How long a layout has to have been the same before what is found in it
    /// is final.</summary>
    public const int FinalMs = 1000;

    /// <summary>For how long after a change of size controls in a covered place say nothing.
    /// The application moves its controls a moment after that, and until then, the cover
    /// that has grown with the dialog lies on some of them.</summary>
    public const int RearrangeMs = 250;

    public readonly List<PreviewCover> Covers = new List<PreviewCover>();

    private readonly bool _stretches;
    private string _shape;
    private int _w, _h, _ids;
    private int _changedAt, _unsettledAt, _newAt;
    private int? _background, _odd, _unreadSince, _resizedAt;
    private bool _settled;
    private PreviewReading _last;
    private IList<Native.RECT> _onDisplay;

    /// <param name="stretches">The dialog can be resized by hand, and its preview
    /// then grows with it. One that cannot only changes its size to make room for
    /// more controls.</param>
    public DialogCovers(bool stretches, int now) { _stretches = stretches; Unsettle(now); _changedAt = _newAt = now; }

    /// <summary>The layout the covers belong to, as given to <see cref="Layout"/>.</summary>
    public string Shape { get { return _shape; } }

    /// <summary>True once two looks in a row have agreed, until one does not.</summary>
    public bool Settled { get { return _settled; } }

    /// <summary>The place of the preview is known. Then a look copies little more than that place,
    /// and it is the only way to see that somebody has gone on to another page, so such a dialog
    /// is looked at as often later on as at first.</summary>
    public bool Known;

    /// <summary>
    /// The client area has this size now. Called on every move of the window, so
    /// that a preview being stretched stays covered in between two looks: its
    /// distances to the edges of the dialog stay the same.
    /// </summary>
    /// <returns>True when it had another size before.</returns>
    public bool Resize(int w, int h, int now)
    {
        if (w == _w && h == _h) return false;
        bool first = _w == 0;
        // Of two previews side by side, nobody can say which one gets the room.
        bool stretch = _stretches && Covers.Count == 1;
        for (int i = Covers.Count - 1; i >= 0; i--)
        {
            PreviewCover c = Covers[i];
            c.Moved = true;
            if (stretch) { c.Rect.Right += w - _w; c.Rect.Bottom += h - _h; }
            if (c.Rect.Right > w || c.Rect.Bottom > h || c.Rect.IsEmpty) Covers.RemoveAt(i);
        }
        _w = w; _h = h;
        if (first) return true;
        Change(now);
        _resizedAt = now;
        return true;
    }

    /// <summary>
    /// The dialog has this shape now: its class, its size, and where its controls
    /// are. A shape seen before is covered at once where its picture was. A cover
    /// with controls on it now is dropped at once: something else is there. Not while
    /// the dialog is being resized by hand; the next look says what is there then.
    /// </summary>
    /// <param name="remembered">Where pictures were in a dialog of this shape, or
    /// null.</param>
    /// <returns>True when it had another shape before.</returns>
    public bool Layout(string shape, IList<DialogControl> controls, IList<Native.RECT> remembered, int now)
    {
        if (shape == _shape) return false;
        _shape = shape;
        Change(now);

        bool rearranged = _stretches && _resizedAt.HasValue && unchecked(now - _resizedAt.Value) < RearrangeMs;
        for (int i = Covers.Count - 1; i >= 0; i--)
        {
            Covers[i].Moved = true;
            if (!rearranged && PreviewFinder.HasControls(Covers[i].Rect, controls)) Covers.RemoveAt(i);
        }
        if (remembered == null) return true;

        var kept = new List<PreviewCover>();
        foreach (var r in remembered)
        {
            PreviewCover was = At(r);
            if (was != null) Covers.Remove(was);
            kept.Add(new PreviewCover { Id = was != null ? was.Id : ++_ids, Rect = r });
        }
        Covers.Clear();
        Covers.AddRange(kept);
        return true;
    }

    /// <summary>
    /// A look has found this. Changes what is covered once two looks in a row, at
    /// the same layout, agree.
    /// </summary>
    public void Take(PreviewReading found, int now)
    {
        if (found.Failure != null)
        {
            // It says nothing about the picture. But a cover that has not been found
            // in this layout does not stay on faith forever.
            _last = null;
            if (!_unreadSince.HasValue) _unreadSince = now;
            if (unchecked(now - _unreadSince.Value) >= FaithMs) Covers.RemoveAll(c => !Sure(c));
            return;
        }
        _unreadSince = null;
        _onDisplay = found.OnDisplay;
        // The first one that could be searched: the second is to follow at once,
        // however long it took to get here.
        if (!_background.HasValue) Unsettle(now);
        // The background of a dialog does not change. If it seems to have changed, the dialog had
        // not drawn itself before, and nothing from then counts. If one of its edges has only now
        // got that color, it had not drawn all of itself, and that is the same.
        else if (!PreviewFinder.Near(_background.Value, found.Background) ||
                 _odd.HasValue && found.OnDisplay == null && (_odd.Value & ~found.OddEdges) != 0)
        {
            _last = null;
            foreach (var c in Covers) { c.Moved = true; c.Premature = c.Found; }
        }
        _background = found.Background;
        _odd = found.OnDisplay == null ? found.OddEdges : (int?)null;

        // What was taken for a preview in it before its bar could be seen was none, and a
        // color field that stays dimmed shows wrong colors.
        if (found.IsColorPicker) Covers.Clear();

        bool first = _last == null, agree = !first && Same(Pictures(_last), Pictures(found));
        _last = found;
        if (!agree)
        {
            if (_settled || first && unchecked(now - _changedAt) >= StillMs) Unsettle(now);
            return;
        }
        _settled = true;

        var pictures = Pictures(found);
        var missing = new List<PreviewCover>(Covers);
        foreach (var r in pictures)
        {
            PreviewCover c = At(r);
            if (c == null) { c = new PreviewCover { Id = ++_ids }; Covers.Add(c); }
            else missing.Remove(c);
            c.Rect = r;
            c.Found = true; c.Moved = c.Premature = false; c.MissingSince = null;
            c.Final = unchecked(now - _changedAt) >= FinalMs;
        }
        foreach (var c in missing)
        {
            // An empty place is waited for: a preview is erased before it is drawn
            // anew, and one that is only remembered may not have been drawn yet. Not
            // when something else is there, unless the cover has been found in this
            // very layout, and not when a picture has turned up that overlaps it. Where
            // the place is known, something else in it is another page of the dialog,
            // and the wait is shorter. A place without anything in it is not that.
            bool another = found.Candidates.Exists(x => x.SomethingElse && SamePlace(x.Rect, c.Rect)), wait = Sure(c) || !another && !Anything(found, c.Rect),
                 page = found.Candidates.Exists(x => x.SomethingElse && x.Inside > 0 && SamePlace(x.Rect, c.Rect));
            foreach (var r in pictures) if (Common(c.Rect, r) > 0) wait = false;
            if (MissingFor(c, now) >= (c.Moved || page ? EmptyAfterChangeMs : EmptyMs) || !wait) Covers.Remove(c);
        }
    }

    private static int MissingFor(PreviewCover c, int now)
    {
        if (!c.MissingSince.HasValue) c.MissingSince = now;
        return unchecked(now - c.MissingSince.Value);
    }

    /// <summary>
    /// How long after one look the next one is due.
    ///
    /// A new dialog in which nothing has been found yet is looked at again after a
    /// quarter of the time it has been open: a preview that takes a second to be
    /// drawn is then covered a quarter of a second later at most, and a dialog
    /// without one costs a few looks.
    /// </summary>
    /// <param name="took">What the last look cost, in milliseconds. A large dialog
    /// is looked at less often, so that looking, once the dialog holds still, stays
    /// below a twentieth of one processor core.</param>
    public int Pause(int now, int took)
    {
        if (!_settled && unchecked(now - _unsettledAt) < SoonForMs) return Math.Max(SoonMs, 2 * took);

        int age = unchecked(now - _newAt);
        bool missing = false;
        foreach (var c in Covers) if (c.MissingSince.HasValue) missing = true;
        if (missing) return Math.Max(EmptyAfterChangeMs / 3, 20 * took);
        if (!Known && age >= NewForMs && unchecked(now - _changedAt) >= SoonForMs) return Math.Max(SeldomMs, 20 * took);
        if (Covers.Count == 0) return Math.Max(Math.Min(LaterMs, Math.Max(SoonMs, age / 4)), 4 * took);
        return Math.Max(LaterMs, 20 * took);
    }

    private void Unsettle(int now) { _settled = false; _unsettledAt = now; }

    /// <summary>Another layout. It is looked at as a new dialog is, unless it is only the
    /// next one of many: a dialog that goes on changing is not chased.</summary>
    private void Change(int now)
    {
        if (unchecked(now - _changedAt) >= StillMs) { Unsettle(now); _newAt = now; }
        _last = null; _odd = null; _settled = false; _changedAt = now;
    }

    /// <summary>Found by looking, in the layout the dialog has now.</summary>
    private static bool Sure(PreviewCover c) { return c.Found && !c.Moved; }

    /// <summary>
    /// The places where there is a picture, no two of which overlap: two covers on
    /// one spot would dim it twice.
    ///
    /// What was found to be a picture counts, and so does whatever fills at least
    /// half of a place that is covered. That was a picture a moment ago, and dark,
    /// flat, or ragged is what it is now. Where the cover is only remembered, or the
    /// layout has changed, a list or a color field in its place is no picture. And where the
    /// dialog had not drawn itself when the cover was found, nothing else is one, either. Nor is
    /// anything in a place that is known, once the box is not there any more: that is another page
    /// of the dialog, whatever fills it.
    ///
    /// Once it is final, a covered place can grow, but it does not shrink. The box a
    /// preview is shown in stays as it is; the picture in it can become smaller, and so
    /// can what is seen of it, when a part of its edge takes on the background color.
    ///
    /// Of a place that is partly on no display, a look says little. What has been found there
    /// was found when it could be seen, so it stays as it is until that is so again.
    /// </summary>
    private List<Native.RECT> Pictures(PreviewReading found)
    {
        var list = new List<Native.RECT>();
        foreach (var c in Covers) if (Sure(c) && !IsOnDisplay(c.Rect)) list.Add(c.Rect);
        foreach (var c in found.Candidates)
        {
            bool picture = c.Kind == PreviewKind.Picture;
            PreviewCover cover = At(c.Rect);
            // A flat box around the covered picture is not the picture.
            bool still = cover != null && !cover.Premature && !c.SomethingElse && Fills(c, cover.Rect) &&
                         (Sure(cover) || c.Kind == PreviewKind.Dark || c.Kind == PreviewKind.Black ||
                          c.Kind == PreviewKind.Flat || c.Kind == PreviewKind.Shape);
            if (!picture && !still) continue;

            Native.RECT place = cover == null ? c.Rect : !IsOnDisplay(cover.Rect) ? cover.Rect
                              : picture ? Sure(cover) && cover.Final ? Both(cover.Rect, c.Rect) : c.Rect
                              : Sure(cover) || c.Kind == PreviewKind.Shape ? cover.Rect : c.Rect;
            bool free = true;
            foreach (var other in list) if (Common(other, place) > 0) free = false;
            if (free) list.Add(place);
        }
        return list;
    }

    private bool IsOnDisplay(Native.RECT r)
    {
        long seen = 0;
        if (_onDisplay != null) foreach (var part in _onDisplay) seen += Common(part, r);
        return _onDisplay == null || seen == (long)r.W * r.H;
    }

    private PreviewCover At(Native.RECT r)
    {
        foreach (var c in Covers) if (SamePlace(c.Rect, r)) return c;
        return null;
    }

    private static bool Anything(PreviewReading found, Native.RECT place)
    {
        foreach (var c in found.Candidates) if (Fills(c, place)) return true;
        return false;
    }

    /// <summary>What of all that was found is the thing under this cover: of those that lie in
    /// its place, the one that has the most in common with it. Null if there is
    /// none.</summary>
    internal static PreviewCandidate Under(PreviewReading found, Native.RECT cover)
    {
        PreviewCandidate best = null; double most = 0;
        foreach (var c in found.Candidates)
        {
            long both = Common(c.Rect, cover);
            double share = (double)both / ((long)c.Rect.W * c.Rect.H + (long)cover.W * cover.H - both);
            if (Fills(c, cover) && share > most) { most = share; best = c; }
        }
        return best;
    }

    /// <summary>It lies in this place, and it is more than an outline.</summary>
    private static bool Fills(PreviewCandidate c, Native.RECT place)
    { return (c.Inside >= 50 || c.Kind == PreviewKind.Picture) && 2 * Common(c.Rect, place) >= (long)c.Rect.W * c.Rect.H; }

    /// <summary>At least half of the smaller one is common to both, so that a
    /// picture which has become smaller inside its box is still at its place.</summary>
    internal static bool SamePlace(Native.RECT a, Native.RECT b)
    { return 2 * Common(a, b) >= Math.Min((long)a.W * a.H, (long)b.W * b.H); }

    private static long Common(Native.RECT a, Native.RECT b)
    {
        long w = Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left);
        long h = Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Top, b.Top);
        return w <= 0 || h <= 0 ? 0 : w * h;
    }

    private static Native.RECT Both(Native.RECT a, Native.RECT b)
    {
        return new Native.RECT { Left = Math.Min(a.Left, b.Left), Top = Math.Min(a.Top, b.Top),
                                 Right = Math.Max(a.Right, b.Right), Bottom = Math.Max(a.Bottom, b.Bottom) };
    }

    private static bool Same(List<Native.RECT> a, List<Native.RECT> b)
    {
        if (a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++) if (!a[i].Same(b[i])) return false;
        return true;
    }
}

// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 Vixen420
//
// Abode Night View is free software: you may redistribute it and/or modify it
// under the terms of the GNU General Public License as published by the Free
// Software Foundation, either version 3 of the License, or (at your option) any
// later version. It comes with ABSOLUTELY NO WARRANTY. See the file LICENSE, or
// <https://www.gnu.org/licenses/>, for the full text.

// ============================================================================
//  Abode Night View - the open dialogs, and the previews covered in them
// ----------------------------------------------------------------------------
//  Follows the dialogs of the ticked products from the moment they appear to the
//  moment they are gone, and says which rectangles in them are to be dimmed. The
//  overlays themselves belong to AbodeNvContext, which treats a dialog like one
//  more window with viewports: the same pool, the same owner link, the same rules
//  for the z-order. Only the owner is the dialog, not the application frame. A
//  click into the dialog raises it over everything the frame owns, and what the
//  dialog owns comes along.
//
//  With no dialog open, nothing runs here: no timer, no thread, no buffer.
//
//  Which thread
//      Everything is on the thread that owns the window hooks and the overlays,
//      except reading a dialog's picture and searching it, which is done on a
//      worker thread, one dialog at a time. Windows makes the application wait for
//      our thread when it raises, activates, shows, or hides a window that owns one
//      of ours, so that thread must never be busy for long.
//
//  How a dialog can go
//      closed or hidden        the window event uncovers it at once; should that
//                              be lost, the timer notices within 30 ms, and after
//                              that the search for windows (each of the three is
//                              enough, so no test misses one of them). Windows does
//                              not do it: it leaves the overlay where it is, visible
//                              and without an owner (measured on Windows 10 and 11)
//      its program ends        the same
//      its program hangs       Windows puts a picture of the window in its place,
//                              which can be moved away while the window itself
//                              cannot. It counts as closed until the program
//                              answers again
//      minimized with its frame, or on another virtual desktop      uncovered
//      its product unticked, the program or the previews switched off, by hand or
//      by the clock            Clear()
//      the displays change     Clear(), and followed again from the start
//      while it is being read  the result is thrown away
// ============================================================================

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Windows.Forms;

internal sealed class PreviewWatch : IDisposable
{
    /// <summary>Of the timer, while a dialog is open. Windows makes about 30 of it, and
    /// about 15 of the other one, which is for once: when a dialog has been painted, until
    /// that is asked for the second time.</summary>
    private const int TickMs = 20, QuietMs = 10;

    /// <summary>For how long there has to be nothing left to paint once a dialog that has been
    /// looked at has another size. Its application says so when it begins to paint, and Windows
    /// can lose what it draws after that if somebody reads the window just then: the new part
    /// stays a copy of the screen. With 150 ms, that still happened to applications that took as
    /// long as that to draw. It has never been seen in a new dialog.</summary>
    private const int ResizedMs = 300;

    /// <summary>Nothing larger is read: that is not a dialog but a place to work
    /// in.</summary>
    private const int MostPixels = 8000000;

    /// <summary>And no smaller array is used. The garbage collector moves small ones,
    /// and leaves behind what was in them.</summary>
    private const int FewestPixels = 100000;

    private const int MostRemembered = 64, MostNotes = 20, MostPlaces = 16;

    private sealed class OpenDialog
    {
        /// <summary>The same record a document window has, so that the overlays on
        /// both are placed by the same code.</summary>
        public readonly FrameTrack Track = new FrameTrack();

        public string Class;
        public DialogCovers Covers;
        public Native.RECT Client;
        public List<DialogControl> Controls;
        public int Dpi;
        public string Alone;            // what it is, if it is left alone on purpose

        /// <summary>It is told by its size, and where its previews are then, one or two. Nothing else in
        /// it is looked at.</summary>
        public bool Known;
        public List<Native.RECT> Places = new List<Native.RECT>();

        /// <summary>A dialog of the same kind with another size. Only what has the size of a preview
        /// that is known is one in it.</summary>
        public bool Sized;

        /// <summary>The windows in it that are dimmed by their place, without a look, and since when
        /// they do not look like that any more.</summary>
        public List<DialogControl> Views = new List<DialogControl>();
        public int? DoubtSince;

        /// <summary>The places that are not to be read: where a window is that is not known to be
        /// painted, or was since the dialog has been open. When it has gone, there may still be
        /// what it left there, or what nobody has painted over.</summary>
        public readonly List<Native.RECT> Unpainted = new List<Native.RECT>();

        public int DueAt;               // the next look

        /// <summary>At how many looks in a row its application had nothing left to paint, since it
        /// appeared, since its size last changed, and since a part of it came back onto a
        /// display. Its picture is not looked at before the second one, however long that
        /// takes: an application says so when it begins to paint, and by then, it is through as a
        /// rule.</summary>
        public int Quiet, QuietAt;      // and when that was so for the first time
        public int? PaintedAt;          // when it was last so for the second time, or for ResizedMs
        public bool Proven;             // since then, a look has shown that it has drawn itself
        public int Odd;                 // the edges of it that had another color than the background
        public bool Touched;            // something in it has moved, appeared, or gone
        public bool PartlyAway;         // at the last look, a part of it was on no display
        public Note Note;
    }

    /// <summary>What the report says about one dialog. No title, no text of a
    /// control, nothing of the picture but numbers.</summary>
    private sealed class Note
    {
        public string Shape, Product, Class;
        public int W, H, Dpi, Controls, Looks, Longest;
        public DateTime Last;
        public PreviewReading Found;
        public List<Native.RECT> Covered = new List<Native.RECT>();
        public List<DialogControl> LeftOut = new List<DialogControl>(), Views = new List<DialogControl>();
    }

    private readonly Action _changed;
    private readonly SynchronizationContext _here = new WindowsFormsSynchronizationContext();
    private readonly System.Windows.Forms.Timer _timer = new System.Windows.Forms.Timer { Interval = TickMs };

    private readonly Dictionary<IntPtr, OpenDialog> _open = new Dictionary<IntPtr, OpenDialog>();

    /// <summary>Where the pictures were in a dialog of a certain shape, for as long as
    /// this program runs. The newest shape is last.</summary>
    private readonly List<KeyValuePair<string, List<Native.RECT>>> _remembered =
        new List<KeyValuePair<string, List<Native.RECT>>>();

    private readonly List<Note> _notes = new List<Note>();      // the newest first
    private int _dialogs, _looks, _longest;

    private bool _looking, _disposed;
    private int[] _px;

    /// <param name="changed">Called, on this thread, when other rectangles are to be
    /// dimmed than before.</param>
    public PreviewWatch(Action changed)
    {
        _changed = changed;
        _timer.Tick += OnTick;
    }

    // ---------------------------------------------------- what is open now

    /// <summary>These are all the dialogs on the screen. The caller places the
    /// overlays afterward.</summary>
    public void Follow(List<DetectedDialog> dialogs)
    {
        if (_open.Count > 0)
            foreach (IntPtr h in new List<IntPtr>(_open.Keys))
                if (!dialogs.Exists(d => d.Hwnd == h)) Closed(h);
        foreach (var d in dialogs) Opened(d);
    }

    /// <summary>
    /// A dialog has appeared. If one of its shape has been seen before, it is covered
    /// from here on. The caller places the overlays afterward.
    ///
    /// Its picture is not looked at yet. In this moment that would nearly always be
    /// what lies under the dialog, because it has not drawn itself.
    /// </summary>
    public void Opened(DetectedDialog found)
    {
        if (_open.ContainsKey(found.Hwnd) || !Shown(found.Hwnd)) return;
        uint style = (uint)Native.GetWindowLongPtrW(found.Hwnd, Native.GWL_STYLE).ToInt64();
        var d = new OpenDialog { Class = Native.ClassOf(found.Hwnd) };
        d.Track.Adapter = found.Adapter; d.Track.Frame = found.Hwnd; d.Track.Pid = found.Pid;
        d.Track.Label = found.Label + " (dialog)";
        d.Covers = new DialogCovers((style & Native.WS_THICKFRAME) != 0, Environment.TickCount);
        Native.RECT client = Native.ClientRectOnScreen(found.Hwnd);
        d.Known = d.Covers.Known = found.Adapter.PlacesIn(d.Class, style, client.W, client.H, DialogPicture.WindowsIn(found.Hwnd, client, found.Adapter)).Count > 0;
        d.Sized = d.Known || found.Adapter.HasKnownPreviews(d.Class, style);
        _open[found.Hwnd] = d;
        _dialogs++;
        if (!_timer.Enabled) TickIn(TickMs);
        Layout(d);
        d.DueAt = unchecked(Environment.TickCount + DialogCovers.SoonMs);
    }

    /// <summary>A window has closed or has been hidden. True if it was a dialog that
    /// is followed: whatever lies on it has to go now.</summary>
    public bool Closed(IntPtr window)
    {
        if (!_open.Remove(window)) return false;
        if (_open.Count == 0) Idle();
        return true;
    }

    public bool IsOpen(IntPtr window) { return _open.ContainsKey(window); }

    /// <summary>Something inside a window has moved, appeared, or gone. If that window
    /// is an open dialog, it may have another layout now.</summary>
    /// <returns>True when it is dimmed by its place, so that the overlay has to follow at
    /// once.</returns>
    public bool Touched(IntPtr window)
    {
        if (_open.Count == 0) return false;
        OpenDialog d;
        if (_open.TryGetValue(Native.GetAncestor(window, Native.GA_ROOT), out d)) d.Touched = true;
        foreach (var o in _open.Values) if (o.Views.Exists(v => v.Window == window)) return true;
        return false;
    }

    /// <summary>Follow no dialog any more. What is remembered of them stays.</summary>
    public void Clear()
    {
        _open.Clear();
        Idle();
    }

    /// <summary>Start over, as after a fresh start of the program.</summary>
    public void Forget()
    {
        Clear();
        _remembered.Clear();
    }

    public void Dispose()
    {
        _disposed = true;
        Clear();
        _timer.Dispose();
    }

    private void Idle()
    {
        _timer.Stop();
        if (!_looking) _px = null;
    }

    private static bool Shown(IntPtr h)
    { return Native.IsWindow(h) && Native.IsWindowVisible(h) && !Native.IsIconic(h) && !Native.IsHungAppWindow(h); }

    /// <summary>
    /// The rectangles to be dimmed, in screen coordinates, each with a number that
    /// stays the same for as long as the same picture is covered.
    /// </summary>
    public void AddTo(List<KeyValuePair<FrameTrack, Native.RECT>> wanted, List<IntPtr> ids)
    {
        foreach (var d in _open.Values)
        {
            IntPtr h = d.Track.Frame;
            if (!Shown(h) || Native.IsCloaked(h)) continue;
            Native.RECT client = Native.ClientRectOnScreen(h);
            if (client.IsEmpty) continue;
            if (d.Covers.Resize(client.W, client.H, Environment.TickCount)) { d.Touched = true; d.Quiet = 0; }

            var places = new List<KeyValuePair<IntPtr, Native.RECT>>();
            foreach (var c in d.Covers.Covers)
                places.Add(new KeyValuePair<IntPtr, Native.RECT>(new IntPtr(c.Id), new Native.RECT
                {
                    Left = client.Left + c.Rect.Left, Top = client.Top + c.Rect.Top,
                    Right = client.Left + c.Rect.Right, Bottom = client.Top + c.Rect.Bottom,
                }));
            foreach (var v in d.Views)
                if (Native.IsWindowVisible(v.Window)) places.Add(new KeyValuePair<IntPtr, Native.RECT>(v.Window, Native.RectOf(v.Window)));
            foreach (var place in places)
            {
                Native.RECT r = place.Value;
                r.Left = Math.Max(r.Left, client.Left); r.Top = Math.Max(r.Top, client.Top);
                r.Right = Math.Min(r.Right, client.Right); r.Bottom = Math.Min(r.Bottom, client.Bottom);
                if (r.IsEmpty) continue;
                wanted.Add(new KeyValuePair<FrameTrack, Native.RECT>(d.Track, r));
                ids.Add(place.Key);
            }
        }
    }

    // ------------------------------------------------------------- looking

    private void OnTick(object sender, EventArgs e)
    {
        bool changed = false;
        int now = Environment.TickCount;
        OpenDialog next = null;
        foreach (var d in new List<OpenDialog>(_open.Values))
        {
            IntPtr h = d.Track.Frame;
            if (!Shown(h)) { Closed(h); changed = true; continue; }
            if (d.Touched)
            {
                d.Touched = false;
                if (Layout(d)) { changed = true; if (d.Covers.Pause(now, 0) <= DialogCovers.SoonMs) d.DueAt = now; }
            }
            if (Native.IsCloaked(h)) continue;                         // on another virtual desktop
            if (d.PartlyAway && OnDisplay(Native.ClientRectOnScreen(h)) == null) { d.PartlyAway = false; d.Quiet = 0; d.DueAt = now; }
            if (next == null || unchecked(d.DueAt - next.DueAt) < 0) next = d;
        }
        if (next != null && !_looking && unchecked(now - next.DueAt) >= 0) changed |= Look(next);
        if (next != null && next.Quiet == 1 && !next.PaintedAt.HasValue) TickIn(QuietMs);
        else if (_open.Count > 0 && _timer.Interval != TickMs) TickIn(TickMs);
        if (changed) _changed();
    }

    /// <summary>Let the timer begin anew.</summary>
    private void TickIn(int ms)
    {
        _timer.Stop();
        _timer.Interval = ms;
        _timer.Start();
    }

    /// <summary>
    /// See which layout the dialog has now.
    /// </summary>
    /// <returns>True when it is another one than before. What is covered may have
    /// changed with it.</returns>
    private bool Layout(OpenDialog d)
    {
        IntPtr h = d.Track.Frame;
        Native.RECT client = Native.ClientRectOnScreen(h);
        if (client.IsEmpty) return false;
        int dpi = (int)Native.DpiOf(h);
        List<DialogControl> controls = DialogPicture.WindowsIn(h, client, d.Track.Adapter);
        // Moved in the meantime: the rectangles do not belong together.
        if (!Native.ClientRectOnScreen(h).Same(client)) { d.Touched = true; return false; }
        d.Alone = null;
        foreach (IntPtr c in Native.Descendants(h)) d.Alone = d.Alone ?? d.Track.Adapter.LeftAlone(Native.ClassOf(c));

        controls = PreviewFinder.InPicture(controls, client.W, client.H);
        List<string> parts = controls.ConvertAll(c => c.Class + " " + c.Rect);
        parts.Sort(StringComparer.Ordinal);
        string shape = d.Track.Adapter.Id + " " + d.Class + " " + client.W + "x" + client.H + " " + dpi + " dpi; " +
                       string.Join("; ", parts.ToArray());
        bool had = d.Places.Count > 0;
        if (d.Known) d.Places = PlacesNow(d, client, dpi, controls);
        // What comes back from beyond the edge of a display may never have been painted there.
        if (d.PartlyAway && !client.Same(d.Client)) d.Quiet = 0;
        d.Client = client; d.Controls = controls; d.Dpi = dpi;
        foreach (var c in controls) if (c.LeftOut) LeaveOut(d.Unpainted, c.Rect);

        int now = Environment.TickCount;
        // While the dialog is resized, there are moments in which the scroll bars are not where the
        // picture ends. They are sat out, with another look at the next tick. A window that is
        // hidden or gone is uncovered all the same: AddTo asks for that.
        List<DialogControl> views = d.Alone != null ? new List<DialogControl>() : PreviewFinder.ViewsByPlace(controls, dpi);
        if (d.Alone == null) views.AddRange(controls.FindAll(c => d.Track.Adapter.IsPreview(c, dpi)));
        bool asBefore = d.Alone != null || views.Count > 0 || d.Views.Count == 0;
        if (TrackingRules.Counts(asBefore, ref d.DoubtSince, now) && !asBefore) d.Touched = true;
        else d.Views = views;
        if (d.Covers.Resize(client.W, client.H, now)) d.Quiet = 0;
        // A preview whose place is known is covered as soon as the dialog opens, unless it was not there
        // the last time. Later on, only after a look: when such a dialog closes, its text fields go
        // first, up to 0.7 seconds before it, and it looks like the page with the preview then.
        List<Native.RECT> places = d.Known && d.Covers.Shape != null ? null : Remembered(shape);
        if (places == null && d.Covers.Shape == null && d.Places.Count > 0 && !d.Places.Exists(p => PreviewFinder.IsOn(p, controls))) places = d.Places;
        bool other = d.Covers.Layout(shape, controls, places, now);
        if (had && d.Places.Count == 0) d.Covers.Covers.Clear();
        if (d.Note == null) d.Note = NoteFor(shape);
        d.Note.Shape = shape; d.Note.Product = d.Track.Adapter.ShortName; d.Note.Class = d.Class;
        d.Note.W = client.W; d.Note.H = client.H; d.Note.Dpi = dpi;
        d.Note.LeftOut = controls.FindAll(c => c.LeftOut);
        d.Note.Views = d.Views;
        d.Note.Controls = controls.Count - d.Note.LeftOut.Count;
        return other;
    }

    /// <summary>Where the preview is in a dialog that is told by its size. One that can be resized
    /// has another size later on, and its preview grows with it. When any other one does, or when a
    /// display has another scaling, it is searched like one that has never been known.</summary>
    private static List<Native.RECT> PlacesNow(OpenDialog d, Native.RECT client, int dpi, List<DialogControl> controls)
    {
        uint style = (uint)Native.GetWindowLongPtrW(d.Track.Frame, Native.GWL_STYLE).ToInt64();
        List<Native.RECT> places = d.Track.Adapter.PlacesIn(d.Class, style, client.W, client.H, controls);
        if (places.Count > 0 || dpi != d.Dpi || (style & Native.WS_THICKFRAME) == 0) return places;
        return d.Places.ConvertAll(p => { p.Right += client.W - d.Client.W; p.Bottom += client.H - d.Client.H; return p; });
    }

    /// <summary>Remember a place that is not to be read. One inside another is not kept, and of
    /// many, only the rectangle around all of them.</summary>
    private static void LeaveOut(List<Native.RECT> places, Native.RECT r)
    {
        if (places.Exists(p => TargetRegistry.Inside(r, p, 0))) return;
        places.RemoveAll(p => TargetRegistry.Inside(p, r, 0));
        places.Add(r);
        if (places.Count <= MostPlaces) return;
        foreach (Native.RECT p in places)
        {
            r.Left = Math.Min(r.Left, p.Left); r.Top = Math.Min(r.Top, p.Top);
            r.Right = Math.Max(r.Right, p.Right); r.Bottom = Math.Max(r.Bottom, p.Bottom);
        }
        places.Clear();
        places.Add(r);
    }

    /// <summary>Why this dialog is not looked at as it is now, or null.</summary>
    private static string WhyNot(OpenDialog d)
    {
        if (d.Alone != null) return d.Alone + ", which is left alone on purpose";
        if (d.Track.Adapter.HasPreviewWindows) return "its previews are windows, so there is nothing to look for";
        if (d.Track.Adapter.HasOnlyViews(d.Class) && !PreviewFinder.HasView(d.Controls, d.Dpi))
            return "no view with two scroll bars in it, and nothing else is looked for";
        long all = (long)d.Client.W * d.Client.H, read = 0;
        foreach (Native.RECT r in DialogPicture.Around(d.Client.W, d.Client.H, d.Unpainted)) read += (long)r.W * r.H;
        return 2 * read < all ? "most of it is a window that is not known to be painted"
             : Native.IsStretched(d.Track.Frame) ? "scaled by Windows, so that its picture has another size"
             : all > MostPixels ? "too large for a dialog" : null;
    }

    /// <summary>
    /// Look at a dialog: at its layout now, and at its picture on the worker thread,
    /// unless that one is still busy with another dialog.
    /// </summary>
    /// <returns>True when what is covered may have changed already.</returns>
    private bool Look(OpenDialog d)
    {
        bool changed = Layout(d);
        int now = Environment.TickCount;
        d.DueAt = unchecked(now + DialogCovers.SoonMs);                // unless a look says otherwise
        if (d.Controls == null || _looking) return changed;

        IntPtr h = d.Track.Frame;
        // With another dialog or a message open over it, it is disabled. Nobody can change anything in
        // it then, but Illustrator leaves out the tip of the brush in its brush options, which would be
        // uncovered, and bright for a moment when it is back.
        if (d.Covers.Settled && !Native.IsWindowEnabled(h)) { d.DueAt = unchecked(now + DialogCovers.LaterMs); return changed; }
        string cannot = WhyNot(d);
        if (cannot != null)
        {
            string before = Signature(d.Covers);
            d.Note.Found = new PreviewReading { Failure = cannot };
            d.Note.Last = DateTime.Now;
            d.Covers.Take(d.Note.Found, now);
            if (d.Alone != null) d.Covers.Covers.Clear();
            d.DueAt = unchecked(now + DialogCovers.SeldomMs);
            return changed || Signature(d.Covers) != before;
        }
        if (d.Quiet < 2)
        {
            if (IsToBePainted(d)) d.Quiet = 0;
            else if (d.Quiet == 0) { d.Quiet = 1; d.QuietAt = now; }
            else if (!d.PaintedAt.HasValue || unchecked(now - d.QuietAt) >= ResizedMs) d.Quiet = 2;
            if (d.Quiet < 2)
            {
                if (d.Quiet == 1) d.DueAt = now;
                d.Note.Found = new PreviewReading { Failure = "its program has yet to paint it, so it is not looked at" };
                d.Note.Last = DateTime.Now;
                return changed;
            }
            d.PaintedAt = now;
            d.Proven = false;
        }
        bool isNew = unchecked(now - d.PaintedAt.Value) < DialogCovers.UndrawnMs;
        int w = d.Client.W, height = d.Client.H, dpi = d.Dpi, odd = d.Track.Adapter.OddEdges(d.Class) | d.Odd;
        _looking = true;
        if (_px == null || _px.Length < w * height) _px = new int[Math.Max(FewestPixels, w * height)];
        int[] px = _px;
        uint pid = d.Track.Pid;
        AdobeTarget product = d.Track.Adapter;
        string shape = d.Covers.Shape;
        var leftOut = new List<Native.RECT>(d.Unpainted);
        List<DialogControl> controls = d.Controls.FindAll(c => !c.LeftOut);
        controls.AddRange(leftOut.ConvertAll(r => new DialogControl { Class = "", Rect = r, LeftOut = true }));
        List<Native.RECT> onDisplay = OnDisplay(d.Client);
        d.PartlyAway = onDisplay != null;
        // Of one that may not have drawn itself yet, only what shows that is copied at first. And
        // where the place of the preview is known, nothing but that place besides.
        var known = new KnownPreview { Places = d.Places, IsSize = d.Sized ? r => product.IsOfAKnownPreview(r, controls) : (Predicate<Native.RECT>)null };
        const int around = PreviewFinder.Around;
        List<Native.RECT> proof = PreviewFinder.PlacesOfProof(controls, w, height, dpi),
                          near = d.Places.ConvertAll(p => { p.Left -= around; p.Top -= around; p.Right += around; p.Bottom += around; return p; });
        near.AddRange(proof);
        var steps = new List<List<Native.RECT>> { d.Places.Count == 0 ? null : near };
        if (isNew && !d.Proven) steps.Insert(0, proof);
        ThreadPool.QueueUserWorkItem(delegate
        {
            var took = System.Diagnostics.Stopwatch.StartNew();
            long first = 0;
            PreviewReading found = null;
            try
            {
                foreach (List<Native.RECT> only in steps)
                {
                    first = took.ElapsedMilliseconds;
                    string failure = DialogPicture.Read(h, pid, product, w, height, leftOut, only, px);
                    found = failure != null ? new PreviewReading { Failure = failure }
                                            : PreviewFinder.Find(px, w, height, controls, dpi, isNew, onDisplay, odd, only == proof, known);
                    if (found.Failure != null) break;
                }
            }
            catch (Exception e) { found = new PreviewReading { Failure = "the search failed: " + e.GetType().Name }; }
            finally { Array.Clear(px, 0, w * height); }                // the picture has done its work, and the finder has cleaned up
            took.Stop();
            try
            {
                _here.Post(delegate { _looking = false; Took(d, shape, found, onDisplay == null, (int)took.ElapsedMilliseconds, (int)(took.ElapsedMilliseconds - first)); }, null);
            }
            catch (Exception) { }                                      // the program is exiting
        });
        return changed;
    }

    /// <summary>
    /// Has the application yet to paint this dialog, or something in it? A new dialog is
    /// not looked at before it has done so, and neither is one that has another size, or
    /// one that was partly beyond the edge of a display.
    /// Whoever touches the picture of such a window first makes Windows fill what has
    /// not been painted with a copy of what the screen shows in its place, and that can
    /// be the window of any other program, under the dialog or over it.
    ///
    /// Windows takes the answer from the application, which says so when it begins to
    /// paint. One that says so and draws much later is not found out here. So there are two
    /// looks in a row at this (OpenDialog.Quiet), and then a look at a few places of the
    /// dialog, whether it is there (PreviewFinder.PlacesOfProof), before all of it is copied.
    ///
    /// Not asked about what is left out of the picture: a window that the graphics card
    /// draws may never say that it has been painted.
    /// </summary>
    private static bool IsToBePainted(OpenDialog d)
    {
        IntPtr dialog = d.Track.Frame;
        if (Native.GetUpdateRect(dialog, IntPtr.Zero, false)) return true;
        foreach (IntPtr h in Native.Descendants(dialog))
        {
            if (!Native.IsWindowVisible(h) || !Native.GetUpdateRect(h, IntPtr.Zero, false)) continue;
            Native.RECT r = Native.RectOf(h);
            r.Left -= d.Client.Left; r.Right -= d.Client.Left; r.Top -= d.Client.Top; r.Bottom -= d.Client.Top;
            if (!d.Note.LeftOut.Exists(c => c.Rect.Same(r))) return true;
        }
        return false;
    }

    /// <summary>The parts of this client area that are on a display, relative to it, or null
    /// when all of it is.</summary>
    private static List<Native.RECT> OnDisplay(Native.RECT client)
    {
        var parts = new List<Native.RECT>();
        long area = 0;
        foreach (Screen s in Screen.AllScreens)
        {
            var r = new Native.RECT
            {
                Left = Math.Max(client.Left, s.Bounds.Left) - client.Left, Top = Math.Max(client.Top, s.Bounds.Top) - client.Top,
                Right = Math.Min(client.Right, s.Bounds.Right) - client.Left, Bottom = Math.Min(client.Bottom, s.Bounds.Bottom) - client.Top,
            };
            if (r.IsEmpty) continue;
            parts.Add(r);
            area += (long)r.W * r.H;
        }
        return area >= (long)client.W * client.H ? null : parts;
    }

    /// <summary>A look has come back, perhaps to a dialog that has closed, been
    /// resized, or been replaced in the meantime. Then it is worth nothing.</summary>
    /// <param name="whole">All of the dialog was on a display. If not, what was found may be a
    /// part of the preview, and is not remembered for the next dialog.</param>
    /// <param name="last">What the last of its steps took. That is what the next look will
    /// take.</param>
    private void Took(OpenDialog d, string shape, PreviewReading found, bool whole, int ms, int last)
    {
        if (_disposed) return;
        _looks++; _longest = Math.Max(_longest, ms);
        if (_open.Count == 0) Idle();
        OpenDialog still;
        if (!_open.TryGetValue(d.Track.Frame, out still) || still != d) return;

        int now = Environment.TickCount;
        bool changed = false;
        if (shape == d.Covers.Shape)
        {
            string before = Signature(d.Covers);
            d.Covers.Take(found, now);
            changed = Signature(d.Covers) != before;
            if (d.Covers.Settled && whole) Remember(shape, d.Covers, d.Known);
            if (found.Failure == null) d.Proven = true;
            if (found.Failure == null && whole) d.Odd = found.OddEdges;

            Note n = d.Note;
            n.Looks++; n.Longest = Math.Max(n.Longest, ms); n.Last = DateTime.Now; n.Found = found;
            n.Covered.Clear();
            foreach (var c in d.Covers.Covers) n.Covered.Add(c.Rect);
        }
        d.DueAt = unchecked(now + d.Covers.Pause(now, last));
        TickIn(TickMs);                                                // or the next look would wait for a tick more
        if (changed) _changed();
    }

    private static string Signature(DialogCovers covers)
    {
        var sb = new StringBuilder();
        foreach (var c in covers.Covers) sb.Append(c.Id).Append(' ').Append(c.Rect.ToString()).Append(';');
        return sb.ToString();
    }

    // -------------------------------------------------------------- memory

    private List<Native.RECT> Remembered(string shape)
    {
        foreach (var kv in _remembered) if (kv.Key == shape) return kv.Value;
        return null;
    }

    /// <param name="known">There is a preview in it as a rule, so that there was none is worth to
    /// be remembered as well.</param>
    private void Remember(string shape, DialogCovers covers, bool known)
    {
        var rects = new List<Native.RECT>();
        foreach (var c in covers.Covers) if (c.Found && !c.Moved && !c.MissingSince.HasValue) rects.Add(c.Rect);
        if (rects.Count == 0 && covers.Covers.Count > 0) return;       // not known yet
        _remembered.RemoveAll(kv => kv.Key == shape);
        if (rects.Count == 0 && !known) return;
        _remembered.Add(new KeyValuePair<string, List<Native.RECT>>(shape, rects));
        if (_remembered.Count > MostRemembered) _remembered.RemoveAt(0);
    }

    // -------------------------------------------------------------- report

    /// <summary>One note per dialog that was opened, or per shape when the same one
    /// is opened again. A dialog that is resized stays one note.</summary>
    private Note NoteFor(string shape)
    {
        Note n = _notes.Find(x => x.Shape == shape) ?? new Note();
        _notes.Remove(n);
        _notes.Insert(0, n);
        if (_notes.Count > MostNotes) _notes.RemoveAt(_notes.Count - 1);
        return n;
    }

    /// <summary>
    /// The part of the live report that says why a preview was dimmed, or was not.
    /// It has to be enough to find that out from afar, and it goes to a public
    /// issue: classes, rectangles, colors of the background, and shares in percent.
    /// </summary>
    public string Describe(bool on)
    {
        var sb = new StringBuilder();
        sb.AppendLine("    previews in dialogs    " + (on ? "on" : "off (no dialog is looked at)") + "; " +
                      Wording.Count(_dialogs, "dialog", "dialogs") + " so far, " + Wording.Count(_looks, "look", "looks") +
                      (_looks == 0 ? "" : ", the longest " + _longest + " ms"));
        foreach (var n in _notes)
        {
            string dialog = string.Format(CultureInfo.InvariantCulture, "      {0} {1} {2}x{3}, dpi {4}, {5}",
                n.Product, n.Class, n.W, n.H, n.Dpi, Wording.Count(n.Controls, "visible control", "visible controls"));
            if (n.Found == null) { sb.AppendLine(dialog + "; not looked at yet, or closed before that"); continue; }
            sb.AppendLine(dialog + (n.Looks == 0 ? "; never looked at" : string.Format(CultureInfo.InvariantCulture,
                "; {0}, the longest {1} ms, the last at {2:HH:mm:ss}", Wording.Count(n.Looks, "look", "looks"), n.Longest, n.Last)));
            foreach (var c in n.LeftOut)
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "        {0,-18} left out: not known to be painted, a {1}{2}", c.Rect, c.Class,
                    n.Views.Exists(v => v.Window == c.Window) ? "; DIMMED by its place" : ""));
            if (n.Found.BackgroundShare > 0) sb.AppendLine(string.Format(
                CultureInfo.InvariantCulture, "        background {0},{1},{2}, {3} % of the places looked at; {4} seen",
                n.Found.Background >> 16, n.Found.Background >> 8 & 255, n.Found.Background & 255, n.Found.BackgroundShare,
                Wording.Count(n.Found.ControlsSeen, "control", "controls")));
            if (n.Found.Failure != null) sb.AppendLine("        NOT SEARCHED: " + n.Found.Failure);
            else if (n.Found.Candidates.Count == 0) sb.AppendLine("        nothing of the size of a preview in it");
            List<PreviewCandidate> under = n.Covered.ConvertAll(r => DialogCovers.Under(n.Found, r));
            foreach (var c in n.Found.Candidates)
            {
                bool dimmed = under.Contains(c);
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "        {0,-18} bright {1,3} %  {2}",
                    c.Rect, c.Bright, !dimmed ? c.Kind == PreviewKind.Picture ? "a picture, not dimmed yet" : c.Reason
                                              : c.Kind == PreviewKind.Picture ? "DIMMED: a picture" : "DIMMED: a picture a moment ago"));
                sb.AppendLine("                           " + c.Numbers);
            }
        }
        return sb.ToString();
    }
}

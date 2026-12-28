// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 Vixen420
//
// Abode Night View is free software: you may redistribute it and/or modify it
// under the terms of the GNU General Public License as published by the Free
// Software Foundation, either version 3 of the License, or (at your option) any
// later version. It comes with ABSOLUTELY NO WARRANTY. See the file LICENSE, or
// <https://www.gnu.org/licenses/>, for the full text.

// ============================================================================
//  Abode Night View - Adobe application target adapters
// ----------------------------------------------------------------------------
//  Why adapters and not one clever heuristic
//      The first audit removed a "largest child window" style guess because it
//      picked up transient windows during editing and dragged the overlay onto
//      the wrong rectangle. That lesson does not stop applying just because
//      there are now several products to support. So: the overlay engine is
//      product-agnostic, and everything a product-specific is confined to a
//      small adapter that knows the process name, the frame window class, and
//      the STRUCTURAL RELATIONSHIP its viewport sits in. Each adapter validates
//      that relationship before it will hand back a rectangle, and says why in
//      --probe when it cannot.
//
//  What was measured on this machine, 2026-08-21, with ProtoA.exe
//
//      InDesign 21.5.1 / Illustrator 30.7.0 / InCopy 21.5.1 / Photoshop 27.9
//      all use Adobe's OWL framework and all lay the document out identically:
//
//          <frame class>                 indesign | illustrator | incopy | Photoshop
//            OWL.Dock
//              OWL.TabPane
//                OWL.TabGroup
//                  OWL.Document          <- document viewport, incl. rulers/scrollbars
//                    <inner container>   <- canvas proper, strictly inside
//
//      measured, frame maximized on a 2560x1440 monitor:
//
//          product       OWL.Document        inner container      inner/outer
//          InDesign      43,132 2094x1259    59,148 2063x1227     96 %
//          Illustrator   42,100 1909x1291    42,100 1893x1250     94 %
//          Photoshop    663,1532 1470x939   663,1532 1454x923     97 %
//
//      The inner container's class is NOT shared -- InDesign and Illustrator use
//      "DroverLord - Window Class", Photoshop uses "Static" -- so the canvas is
//      found by the geometric relationship (largest visible descendant strictly
//      inside OWL.Document and at least half its area), which was already the
//      verified InDesign rule and which is re-validated per product here.
//
//      Acrobat 26.1.21771.0 is a different framework entirely and gets its own
//      adapter:
//
//          AcrobatSDIWindow
//            ... AVL_AVView 'AVScrollView'
//                  AVL_AVView 'AVPageView'   <- page area, 652,83 647x949
//
//      Acrobat names its views in the WINDOW TEXT rather than the class, which
//      is a stronger key than a class shared by 23 windows in the same process.
//
//  Version policy
//      There is no version whitelist anywhere in this file. A product is
//      recognized by process name + frame window class, and then the structure
//      is probed and validated. An Adobe release from a year that did not exist
//      when this was written attaches normally if it still looks like this, and
//      is reported in diagnostics as an unverified version rather than refused.
//      The display name comes from the executable's own ProductName resource
//      ("Adobe InDesign 2026"), so the tray menu is right about a product year
//      nobody here has ever seen.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;

// ---------------------------------------------------------------------------
//  Regions
// ---------------------------------------------------------------------------
internal static class Region
{
    public const string Canvas = "canvas";       // innermost content area
    public const string Document = "document";   // document viewport incl. rulers/scrollbars
    public const string Client = "client";       // whole application client area
    public const string Window = "window";       // whole application window rect

    /// <summary>
    /// Normalize a region name, including the legacy InDesign-only spelling.
    /// Returns null for absent, empty or unrecognized input -- deliberately NOT
    /// "canvas". This used to fall back to canvas, and the caller that asked
    /// "what did the settings file say for this product?" could not tell an absent
    /// key from a real choice, so every product silently got canvas and the
    /// per-product default was never applied. Photoshop shipped pointing at the
    /// wrong rectangle because of it.
    /// </summary>
    public static string Normalize(string s)
    {
        if (string.IsNullOrEmpty(s)) return null;
        s = s.Trim().ToLowerInvariant();
        if (s == "owldoc") return Document;       // Night View 1.0 wrote this
        if (s == Canvas || s == Document || s == Client || s == Window) return s;
        return null;                              // unknown: caller decides
    }

    public static string Pretty(string s)
    {
        switch (Normalize(s))
        {
            case Canvas: return "Canvas only";
            case Document: return "Document viewport";
            case Client: return "Application client area";
            case Window: return "Whole window";
        }
        return s;
    }
}

// ---------------------------------------------------------------------------
//  Why a product is, or is not, being dimmed
// ---------------------------------------------------------------------------
/// <summary>
/// "Nothing is dimmed" has four completely different causes and one symptom,
/// and the difference between them is the whole content of a bug report. They
/// are separated here so the tray menu can say which one it is, rather than
/// leaving the user to infer it from an absence.
/// </summary>
internal enum TargetStatus
{
    /// <summary>No process, or a process with no visible window yet (starting up).</summary>
    NotRunning,

    /// <summary>Attached: the expected structure was found and validated.</summary>
    Attached,

    /// <summary>The application is recognized, and no document is open in it.</summary>
    NoDocument,

    /// <summary>
    /// The application is running and visible, and this build cannot hook into
    /// it: either no top-level window of the expected class exists, or the
    /// frame is there and the viewport hierarchy inside it is not one this
    /// build knows how to read. Both mean a version whose windows have been
    /// rearranged, and both are worth naming rather than being folded into
    /// "not running".
    /// </summary>
    Unsupported,
}

/// <summary>A dialog that is told by the size of its client area, and where the preview is in
/// it. Both at 100 %, and with the interface in English.</summary>
internal struct KnownDialog
{
    public readonly int W, H;
    public readonly Native.RECT Preview;

    /// <summary>A second one beside it, in one of these dialogs. It is not one that a search looks
    /// for, because a swatch can be as small.</summary>
    public readonly Native.RECT Also;

    /// <summary>One of its text fields, where the size is not enough to know it by. Empty for most.</summary>
    public readonly Native.RECT Field;

    /// <summary>It can be resized by hand. So can others, up to the same size, but they have no text
    /// field there.</summary>
    public readonly bool Sizable;

    /// <summary>The height of a scroll bar that hangs on the lower edge of the preview, so that a
    /// search finds both as one.</summary>
    public readonly int Bar;

    public KnownDialog(int w, int h, int left, int top, int width, int height,
                       Native.RECT field = default(Native.RECT), bool sizable = false, Native.RECT also = default(Native.RECT), int bar = 0)
    {
        W = w; H = h; Field = field; Sizable = sizable; Also = also; Bar = bar;
        Preview = At(left, top, width, height);
    }

    public static Native.RECT At(int left, int top, int width, int height)
    { return new Native.RECT { Left = left, Top = top, Right = left + width, Bottom = top + height }; }

    /// <summary>Whether one of these windows is that field at this scaling, give or take two
    /// pixels.</summary>
    public bool HasField(List<DialogControl> inside, double k)
    {
        Native.RECT f = Field;
        return !f.IsEmpty && inside.Exists(c => c.Class == "Edit" && Math.Abs(c.Rect.Left - f.Left * k) <= 2 && Math.Abs(c.Rect.Top - f.Top * k) <= 2 &&
                                                Math.Abs(c.Rect.W - f.W * k) <= 2 && Math.Abs(c.Rect.H - f.H * k) <= 2);
    }
}

// ---------------------------------------------------------------------------
//  One adapter per Adobe product family
// ---------------------------------------------------------------------------
internal abstract class AdobeTarget
{
    /// <summary>Settings key suffix and --probe argument. Stable forever.</summary>
    public abstract string Id { get; }

    /// <summary>Fallback label, used before a running instance tells us its real name.</summary>
    public abstract string Family { get; }

    /// <summary>
    /// The family name with the "Adobe" taken off the front. Every product this
    /// utility knows about is an Adobe one, so in a list of them the word
    /// carries no information and only makes the list harder to scan. Family
    /// keeps the full name, and that is what the probe and the diagnostics
    /// report print, where the reader may not have that context.
    /// </summary>
    public string ShortName { get { return Shorten(Family); } }

    /// <summary>
    /// The same treatment for a label that came out of the running executable's
    /// own ProductName resource: "Adobe InDesign 2026" becomes "InDesign 2026".
    /// </summary>
    public static string Shorten(string name)
    {
        if (string.IsNullOrEmpty(name)) return name;
        string s = name.Trim();
        return s.StartsWith("Adobe ", StringComparison.OrdinalIgnoreCase)
            ? s.Substring(6).Trim()
            : s;
    }

    /// <summary>Process names, without ".exe", case-insensitive.</summary>
    public abstract string[] ProcessNames { get; }

    /// <summary>Frame (application) window classes, matched exactly, case-insensitive.</summary>
    public abstract string[] FrameClasses { get; }

    /// <summary>Region used when the user has never chosen one for this product.</summary>
    public virtual string DefaultRegion { get { return Region.Canvas; } }

    /// <summary>
    /// Whether the product is dimmed when the user has never expressed a preference.
    /// The policy is SEMANTIC, not a confidence rating: products whose viewport is
    /// predominantly white paper or artboard default on; products where dimming
    /// changes the artwork you are judging default off. Confidence is reported
    /// separately, in --probe and the compatibility table in docs/compatibility.md.
    /// </summary>
    public virtual bool DefaultEnabled { get { return true; } }

    /// <summary>
    /// Shown by --probe and documented in docs/design-notes.md. Deliberately NOT in
    /// the tray menu: it is a sentence of rationale, and a menu item is a place for
    /// a name and a state, not for an argument. The default it explains still holds
    /// either way -- the note was never what made Photoshop start switched off.
    /// May be null.
    /// </summary>
    public virtual string SemanticNote { get { return null; } }

    /// <summary>Human description of the structure this adapter requires.</summary>
    public abstract string ExpectedStructure { get; }

    /// <summary>Validated document viewports inside one frame window. May be empty.</summary>
    public abstract List<IntPtr> Viewports(IntPtr frame);

    /// <summary>The innermost content window of a viewport. Never zero: falls back to the viewport.</summary>
    public abstract IntPtr Canvas(IntPtr viewport);

    /// <summary>Is this window in the viewport large enough to be its canvas? Never, where the canvas
    /// is the viewport itself.</summary>
    public virtual bool MayBeCanvas(IntPtr viewport, IntPtr window) { return false; }

    /// <summary>The container that includes rulers and scrollbars. Never zero.</summary>
    public virtual IntPtr Document(IntPtr viewport) { return viewport; }

    /// <summary>
    /// The window classes of this product's dialogs, if the previews in them are to be
    /// dimmed. None means that they are left alone and never looked into, which is the
    /// answer for every product whose dialogs nobody has examined yet.
    /// </summary>
    public virtual string[] DialogClasses { get { return new string[0]; } }

    public bool HasDialogs { get { return DialogClasses.Length > 0; } }

    /// <summary>Whether a top-level window of such a class is a dialog, by its
    /// styles.</summary>
    public virtual bool IsDialog(string cls, uint style) { return true; }

    /// <summary>
    /// The class of the windows in such a dialog that are known to be painted into the
    /// picture of the dialog, besides the controls of Windows, or null. The graphics card may
    /// draw any other one, so those are left out when a dialog is looked at. See
    /// DialogPicture.
    /// </summary>
    public virtual string PaintedClass(string dialogClass) { return null; }

    /// <summary>
    /// The edges along which such a dialog can have another color than its background, as bits: 1
    /// is the left one, 2 the top, 4 the right, and 8 the bottom. What has other colors along any
    /// other edge is not the dialog yet. See PreviewFinder.
    /// </summary>
    public virtual int OddEdges(string dialogClass) { return 0; }

    /// <summary>Whether every program has dialogs of this class, so that it takes more to know
    /// one of this product: see <see cref="IsDialogBy"/>.</summary>
    public virtual bool IsCommon(string cls) { return false; }

    /// <summary>Whether one of a common class can be a dialog of this product, by the size of its
    /// client area and one of the windows directly in it.</summary>
    /// <param name="room">The work area of the display it is on.</param>
    /// <param name="at">Where that window is, relative to the client area.</param>
    public virtual bool IsDialogBy(string cls, uint style, int w, int h, int dpi, Native.RECT room, string inside, Native.RECT at) { return false; }

    /// <summary>Whether it is one then, by one of all the windows in it. It takes both.</summary>
    public virtual bool IsToldBy(string cls, int w, int h, int dpi, DialogControl inside) { return false; }

    /// <summary>Whether a window of a common class is a dialog of this product, by all the windows
    /// in it.</summary>
    /// <param name="directly">Whether one of them is right in it, and not in another one.</param>
    public virtual bool IsDialogOf(string cls, uint style, int w, int h, int dpi, Native.RECT room, List<DialogControl> inside, Predicate<DialogControl> directly)
    {
        return inside.Exists(c => directly(c) && IsDialogBy(cls, style, w, h, dpi, room, c.Class, c.Rect)) &&
               inside.Exists(c => IsToldBy(cls, w, h, dpi, c));
    }

    /// <summary>
    /// The dialogs of a common class that are told by their size alone. In InDesign, InCopy, and
    /// Illustrator, the application draws all of a dialog but its text fields, so there is nothing
    /// else to tell one by.
    ///
    /// The size of a dialog can be another one in another language, because the application makes
    /// room for its texts. That of most previews is written down in its files, one for all
    /// languages. So in all other dialogs of that kind, whatever has the size of one of these
    /// previews is a preview, and nothing else is.
    /// </summary>
    public virtual KnownDialog[] KnownDialogs { get { return new KnownDialog[0]; } }

    /// <summary>Whether this dialog is one of that kind. It cannot be resized then, and has no
    /// system menu, and so no button in its title bar. New Document, which shows somebody's files,
    /// can be, and has one.</summary>
    public bool HasKnownPreviews(string dialogClass, uint style)
    { return KnownDialogs.Length > 0 && IsCommon(dialogClass) && (style & (Native.WS_THICKFRAME | Native.WS_SYSMENU)) == 0; }

    /// <summary>
    /// Has a rectangle the size of one of the known previews, in a dialog with these windows in it?
    ///
    /// The interface can be scaled from 100 to 400 % in steps of a quarter, apart from the display.
    /// A text field of one line says by how much: it is 16 pixels high at 100 %, and 23 or 24 at
    /// 150 %. Only sizes at that scaling count then, because another box can have the size of a
    /// preview at a smaller one, as the angles of Smart Guides at 250 % have that of a brush at
    /// 100 %. They may be off by three pixels, as two of them are by two at 150 %. Without
    /// such a field, every scaling counts, but no more than a pixel at 100 %.
    /// </summary>
    public bool IsOfAKnownPreview(Native.RECT r, List<DialogControl> inside)
    {
        int line = 0;
        foreach (var c in inside) if (c.Class == "Edit" && (line == 0 || c.Rect.H < line)) line = c.Rect.H;
        int only = line >= 14 && line <= 66 ? (int)Math.Round(line / 4.0) : 0;         // in quarters
        foreach (KnownDialog d in KnownDialogs)
            for (int q = 4; q <= 16; q++)
            {
                double k = q / 4.0, off = only > 0 ? 3 : k;
                if (only > 0 && q != only || Math.Abs(d.Preview.W * k - r.W) > off) continue;
                if (Math.Abs(d.Preview.H * k - r.H) <= off || Math.Abs((d.Preview.H + d.Bar) * k - r.H) <= off) return true;
            }
        return false;
    }

    /// <summary>
    /// Where the preview is in a dialog of this size, and the second one where there are two. None
    /// for all that are not known. The interface can be scaled in steps of a quarter, apart from the
    /// display.
    ///
    /// The width may differ by four pixels. Of the 80 sizes of Illustrator's dialogs and the 60 of
    /// InDesign's, which were opened one after the other, none comes as close as that to another one
    /// that is known. Only Print in Illustrator is not always as wide: 17 times of 20, it had 680
    /// pixels, and once each 682, 733, and 824. It is known by a text field then, and grows to the
    /// right of its preview.
    ///
    /// But a dialog that can be resized can be given any size. Of those, New Document, which shows
    /// somebody's files, has a system menu, and none that has one is known. For the others, such
    /// as Save for Web or Find Font, the size counts only together with a text field, and only for
    /// the one that is known and can be resized as well. The preview of that one grows with it.
    /// </summary>
    /// <param name="inside">The windows in it, relative to its client area.</param>
    public List<Native.RECT> PlacesIn(string dialogClass, uint style, int w, int h, List<DialogControl> inside)
    {
        var places = new List<Native.RECT>();
        bool sizable = (style & Native.WS_THICKFRAME) != 0;
        if (IsCommon(dialogClass) && (style & Native.WS_SYSMENU) == 0)
            foreach (KnownDialog d in KnownDialogs)
                for (int q = 4; q <= 16; q++)
                {
                    double k = q / 4.0;
                    bool asWide = Math.Abs(d.W * k - w) <= 4 * k || !sizable && w > d.W * k && d.HasField(inside, k);
                    if (!asWide || Math.Abs(d.H * k - h) >= 1 || d.Sizable != sizable || sizable && !d.HasField(inside, k)) continue;
                    int wider = sizable ? w - (int)Math.Round(d.W * k) : 0;
                    foreach (Native.RECT p in new[] { d.Preview, d.Also })
                        if (!p.IsEmpty)
                            places.Add(new Native.RECT { Left = (int)Math.Round(p.Left * k), Top = (int)Math.Round(p.Top * k),
                                                         Right = (int)Math.Round(p.Right * k) + wider, Bottom = (int)Math.Round(p.Bottom * k) });
                    return places;
                }
        return places;
    }

    /// <summary>Whether a preview is a window of its own in the dialogs of this product. Then it is
    /// dimmed by its place, and none of its dialogs is ever looked at.</summary>
    public virtual bool HasPreviewWindows { get { return false; } }

    /// <summary>Whether a window in a dialog is such a preview.</summary>
    public virtual bool IsPreview(DialogControl window, int dpi) { return false; }

    /// <summary>What a dialog with a window of this class in it is, if it is left alone on
    /// purpose: neither dimmed nor looked at. Otherwise null.</summary>
    public virtual string LeftAlone(string cls) { return null; }

    /// <summary>How this product builds its Navigator, or null if it has none that can be dimmed.
    /// See Navigator.cs.</summary>
    public virtual NavigatorLayout Navigator { get { return null; } }
    public bool HasPanels { get { return Navigator != null; } }

    /// <summary>The classes of the windows it has panels in then that are not docked: the flyout of
    /// a panel that is an icon, and a group of panels that floats, or lies over the document in
    /// full screen mode.</summary>
    public string[] PanelClasses { get { return HasPanels ? new[] { "OWL.FrameDrawer", "OWL.Dock" } : new string[0]; } }

    /// <summary>Whether this window shows the pages of a document in small, by a name that the
    /// application itself gives to it. Nothing in it is looked at.</summary>
    public virtual bool IsThumbnails(IntPtr window) { return false; }

    /// <summary>Whether this product has such windows.</summary>
    public virtual bool HasThumbnails { get { return false; } }

    /// <summary>Whether dialogs of this class have their preview between two scroll bars, and
    /// nothing to look for without them.</summary>
    public virtual bool HasOnlyViews(string dialogClass) { return false; }

    /// <summary>
    /// Why this frame is or is not being dimmed, for a frame already matched to
    /// this adapter.
    ///
    /// The distinction that matters is NoDocument against Unsupported. The two
    /// look identical from outside -- nothing is dimmed -- and they need
    /// opposite responses: open a document, or send a bug report naming the
    /// version. Guessing between them is what the old single "validation
    /// failed" line did, and it guessed "no document is open" every time.
    /// </summary>
    public virtual TargetStatus Inspect(IntPtr frame)
    { return Viewports(frame).Count > 0 ? TargetStatus.Attached : TargetStatus.Unsupported; }

    public bool OwnsProcess(string processName)
    {
        foreach (string p in ProcessNames)
            if (string.Equals(p, processName, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    public bool OwnsFrameClass(string cls)
    {
        foreach (string c in FrameClasses)
            if (string.Equals(c, cls, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    public bool OwnsDialogClass(string cls)
    {
        foreach (string c in DialogClasses)
            if (string.Equals(c, cls, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    /// <summary>
    /// Resolve one viewport to a screen rectangle for the requested region, or an
    /// empty rect. Clipping to the frame client is the caller's job.
    /// </summary>
    public Native.RECT RectOf(IntPtr frame, IntPtr viewport, string region)
    {
        switch (Region.Normalize(region))
        {
            case Region.Window: return Native.RectOf(frame);
            case Region.Client: return Native.ClientRectOnScreen(frame);
            case Region.Document:
                {
                    IntPtr d = Document(viewport);
                    return d == IntPtr.Zero ? new Native.RECT() : Native.RectOf(d);
                }
            default:
                {
                    IntPtr c = Canvas(viewport);
                    return c == IntPtr.Zero ? new Native.RECT() : Native.RectOf(c);
                }
        }
    }
}

// ---------------------------------------------------------------------------
//  Adobe OWL products: InDesign, Illustrator, InCopy, Photoshop
// ---------------------------------------------------------------------------
internal class OwlTarget : AdobeTarget
{
    private readonly string _id, _family, _proc, _frameClass;
    private readonly KnownDialog[] _known;

    protected const string Standard = "#32770", Drover = "DroverLord - Window Class";

    public OwlTarget(string id, string family, string proc, string frameClass, params KnownDialog[] known)
    { _id = id; _family = family; _proc = proc; _frameClass = frameClass; _known = known; }

    public override string Id { get { return _id; } }
    public override string Family { get { return _family; } }
    public override string[] ProcessNames { get { return new[] { _proc }; } }

    /// <summary>
    /// The application's window, and that of a document that floats: a top-level window of its
    /// own, which the first one owns, and which is built the same way inside. In Illustrator,
    /// InDesign, and Photoshop 2026 and 2027, and in InCopy 2027, it has this class.
    /// </summary>
    public override string[] FrameClasses { get { return new[] { _frameClass, "OWL.DocumentWindow" }; } }

    public override string ExpectedStructure
    {
        get
        {
            return "frame class '" + _frameClass +
                   "' > ... > OWL.TabGroup > OWL.Document > inner view container";
        }
    }

    /// <summary>
    /// Every dialog with a preview that was recorded in InDesign, InCopy, and Illustrator is a
    /// standard one with a title bar, filled by one window of the class DroverLord. Its buttons,
    /// lists, and previews are drawn into that one, and only a text field is a window of its own. So
    /// is a dialog of Photoshop that comes from there. The file dialogs of Windows have no such
    /// window.
    ///
    /// Of those that can be resized, only one that is known by its size and by its text field is
    /// taken, and none that has a system menu. New Document can be resized and has one, and it shows
    /// somebody's files.
    /// </summary>
    public override string[] DialogClasses { get { return _known.Length > 0 ? new[] { Standard } : new string[0]; } }
    public override KnownDialog[] KnownDialogs { get { return _known; } }

    public override bool IsDialog(string cls, uint style) { return (style & Native.WS_CAPTION) == Native.WS_CAPTION; }
    public override bool IsCommon(string cls) { return cls == Standard; }

    public override bool IsDialogBy(string cls, uint style, int w, int h, int dpi, Native.RECT room, string inside, Native.RECT at)
    { return inside == Drover && at.Left == 0 && at.Top == 0 && at.Right == w && at.Bottom == h; }

    public override bool IsToldBy(string cls, int w, int h, int dpi, DialogControl inside) { return inside.Class == Drover; }

    /// <summary>Photoshop has none that are known by their size, and rules of its own.</summary>
    public override bool IsDialogOf(string cls, uint style, int w, int h, int dpi, Native.RECT room, List<DialogControl> inside, Predicate<DialogControl> directly)
    {
        return base.IsDialogOf(cls, style, w, h, dpi, room, inside, directly) &&
               (KnownDialogs.Length == 0 || HasKnownPreviews(cls, style) || PlacesIn(cls, style, w, h, inside).Count > 0);
    }

    /// <summary>In the document view, the graphics card draws into a window of that class. In the
    /// dialogs, all of them have been found to be painted.</summary>
    public override string PaintedClass(string dialogClass) { return dialogClass == Standard ? Drover : null; }

    /// <summary>
    /// Every visible OWL.Document whose PARENT is an OWL.TabGroup. The parent check
    /// is the whole point: it is what stops a panel, a flyout or a transient editing
    /// window from being mistaken for the document, and it is what will fail loudly
    /// if a future Adobe release rearranges the hierarchy, instead of quietly
    /// dimming the wrong thing.
    ///
    /// More than one is normal and correct -- Window > Arrange > 2-up tiles two
    /// documents side by side and both are visible at once.
    /// </summary>
    public override List<IntPtr> Viewports(IntPtr frame)
    {
        var found = new List<IntPtr>();
        if (frame == IntPtr.Zero || !Native.IsWindow(frame)) return found;

        Native.RECT client = Native.ClientRectOnScreen(frame);
        long clientArea = (long)client.W * client.H;
        if (clientArea <= 0) return found;

        foreach (IntPtr h in Native.Descendants(frame))
        {
            if (!Native.IsWindowVisible(h)) continue;
            if (!Native.ClassOf(h).Equals("OWL.Document", StringComparison.OrdinalIgnoreCase)) continue;
            if (!Native.ClassOf(Native.GetParent(h)).Equals("OWL.TabGroup", StringComparison.OrdinalIgnoreCase))
                continue;

            var r = Native.RectOf(h);
            if (r.IsEmpty) continue;
            if (!TargetRegistry.Inside(r, client, 8)) continue;
            if ((long)r.W * r.H * 25 < clientArea) continue;   // < 4 % of the client is not a document
            found.Add(h);
        }
        return found;
    }

    public override IntPtr Canvas(IntPtr viewport)
    {
        IntPtr inner = TargetRegistry.LargestStrictlyInside(viewport, HalfOfIt);
        return inner == IntPtr.Zero ? viewport : inner;
    }

    private const int HalfOfIt = 2;
    public override bool MayBeCanvas(IntPtr viewport, IntPtr window)
    {
        Native.RECT all = Native.RectOf(viewport), r = Native.RectOf(window);
        return (long)r.W * r.H * HalfOfIt >= (long)all.W * all.H;
    }

    /// <summary>
    /// The discriminator is the OWL framework itself. If any OWL.* window is
    /// visible inside the frame then this IS the application we know, built the
    /// way we know, and the only missing piece is a document. If there is no
    /// OWL window at all, the frame is made of something this build has never
    /// seen and no amount of opening documents will help.
    ///
    /// It errs toward NoDocument on purpose: that message costs a user who
    /// does have a document open one confused moment, where a wrong
    /// "unsupported version" costs them the belief that the utility works with
    /// their Adobe release at all.
    /// </summary>
    public override TargetStatus Inspect(IntPtr frame)
    {
        if (Viewports(frame).Count > 0) return TargetStatus.Attached;
        foreach (IntPtr h in Native.Descendants(frame))
        {
            if (!Native.IsWindowVisible(h)) continue;
            if (Native.ClassOf(h).StartsWith("OWL.", StringComparison.OrdinalIgnoreCase))
                return TargetStatus.NoDocument;
        }
        return TargetStatus.Unsupported;
    }
}

// ---------------------------------------------------------------------------
//  Adobe Acrobat
// ---------------------------------------------------------------------------
internal sealed class AcrobatTarget : AdobeTarget
{
    private readonly string _id, _family, _proc, _frameClass;

    public AcrobatTarget() : this("acrobat", "Adobe Acrobat", "Acrobat", "AcrobatSDIWindow") { }

    /// <summary>The same rules for a window that only looks like Acrobat. See
    /// GenericTarget.Parse.</summary>
    public AcrobatTarget(string id, string family, string proc, string frameClass)
    { _id = id; _family = family; _proc = proc; _frameClass = frameClass; }

    public override string Id { get { return _id; } }
    public override string Family { get { return _family; } }
    public override string[] ProcessNames { get { return new[] { _proc }; } }
    public override string[] FrameClasses { get { return new[] { _frameClass }; } }
    public override string DefaultRegion { get { return Region.Canvas; } }

    public override string ExpectedStructure
    {
        get { return "frame class 'AcrobatSDIWindow' > ... > AVL_AVView titled 'AVPageView'"; }
    }

    /// <summary>
    /// Acrobat identifies its views by window TEXT, not by class -- there are 23
    /// AVL_AVView windows in a plain single-document session and only one of them
    /// is called AVPageView. Reading the text is a much stronger key than the
    /// class, and it survived from Acrobat's oldest builds into 26.1.
    /// </summary>
    public override List<IntPtr> Viewports(IntPtr frame)
    {
        var found = new List<IntPtr>();
        if (frame == IntPtr.Zero || !Native.IsWindow(frame)) return found;

        Native.RECT client = Native.ClientRectOnScreen(frame);
        long clientArea = (long)client.W * client.H;
        if (clientArea <= 0) return found;

        foreach (IntPtr h in Native.Descendants(frame))
        {
            if (!Native.IsWindowVisible(h)) continue;
            if (!Native.ClassOf(h).Equals("AVL_AVView", StringComparison.OrdinalIgnoreCase)) continue;
            if (!Native.TitleOf(h).Equals("AVPageView", StringComparison.Ordinal)) continue;

            var r = Native.RectOf(h);
            if (r.IsEmpty) continue;
            if (!TargetRegistry.Inside(r, client, 8)) continue;
            if ((long)r.W * r.H * 25 < clientArea) continue;
            found.Add(h);
        }
        return found;
    }

    /// <summary>AVPageView already excludes the scrollbars, so it IS the canvas.</summary>
    public override IntPtr Canvas(IntPtr viewport) { return viewport; }

    /// <summary>The views with small pages have names, too: in the panel Page Thumbnails, and in
    /// Organize Pages, where one takes the place of the document.</summary>
    private static readonly string[] SmallPages = { "AV2MetadataThumbnailView", "AVThumbnailViewForApp" };
    public override bool HasThumbnails { get { return true; } }

    public override bool IsThumbnails(IntPtr window)
    {
        return Native.ClassOf(window).Equals("AVL_AVView", StringComparison.OrdinalIgnoreCase) &&
               Array.IndexOf(SmallPages, Native.TitleOf(window)) >= 0;
    }

    /// <summary>Its dialogs are standard ones, too, but every element in them is a window, a
    /// preview as well. So nothing in them is looked at. One GroupBox fills each.</summary>
    public override bool HasPreviewWindows { get { return true; } }
    public override string[] DialogClasses { get { return new[] { "#32770" }; } }
    public override bool IsDialog(string cls, uint style) { return (style & Native.WS_CAPTION) == Native.WS_CAPTION; }
    public override bool IsCommon(string cls) { return true; }

    public override bool IsDialogBy(string cls, uint style, int w, int h, int dpi, Native.RECT room, string inside, Native.RECT at)
    { return inside == "GroupBox" && at.Left == 0 && at.Top == 0 && at.Right == w && at.Bottom == h; }

    public override bool IsToldBy(string cls, int w, int h, int dpi, DialogControl inside) { return IsPreview(inside, dpi); }

    /// <summary>
    /// A static that is a place to draw in, and says so by having no style of its own: a label
    /// has several. At 100 %, the one in Print is 248 by 306 pixels, in Set Page Boxes 300 by 300,
    /// in Background, Watermark, and Flattener Preview larger, and the two in Header and Footer
    /// are 821 by 105, and 650 at least. By Acrobat's own layouts, all others as large show a page
    /// as well, but for the fields of Select Signature Image, which may no longer be used. The
    /// largest of the smaller ones that shows something else has 320 by 180.
    /// </summary>
    public override bool IsPreview(DialogControl window, int dpi)
    {
        int w = window.Rect.W * 96 / dpi, h = window.Rect.H * 96 / dpi;
        return window.Class == "Static" && (window.Style & 0xFFFF) == 0 && (w >= 200 && h >= 200 || w >= 600 && h >= 100);
    }

    /// <summary>
    /// Same reasoning as the OWL adapter: an AVL_AVView anywhere in the frame
    /// means this is Acrobat's own view framework and only the page view is
    /// missing, which is what no open document looks like. None at all means a
    /// frame built out of something else.
    /// </summary>
    public override TargetStatus Inspect(IntPtr frame)
    {
        if (Viewports(frame).Count > 0) return TargetStatus.Attached;
        foreach (IntPtr h in Native.Descendants(frame))
        {
            if (!Native.IsWindowVisible(h)) continue;
            if (Native.ClassOf(h).Equals("AVL_AVView", StringComparison.OrdinalIgnoreCase))
                return TargetStatus.NoDocument;
        }
        return TargetStatus.Unsupported;
    }

    /// <summary>The enclosing AVScrollView adds the scrollbars back.</summary>
    public override IntPtr Document(IntPtr viewport)
    {
        IntPtr p = Native.GetParent(viewport);
        if (p != IntPtr.Zero && Native.ClassOf(p).Equals("AVL_AVView", StringComparison.OrdinalIgnoreCase)
            && Native.TitleOf(p).Equals("AVScrollView", StringComparison.Ordinal))
            return p;
        return viewport;
    }
}

// ---------------------------------------------------------------------------
//  A frame window that belongs to a recognized product
// ---------------------------------------------------------------------------
internal sealed class DetectedFrame
{
    public AdobeTarget Adapter;
    public IntPtr Frame;
    public uint Pid;
    public string ProductName;      // "Adobe InDesign 2026", read from the executable
    public string ProductVersion;   // "21.5.1"

    public string Label
    {
        get { return string.IsNullOrEmpty(ProductName) ? Adapter.Family : ProductName; }
    }

    /// <summary>The label without the leading "Adobe", for the tray menu.</summary>
    public string ShortLabel { get { return AdobeTarget.Shorten(Label); } }

    public override string ToString()
    {
        return string.Format(CultureInfo.InvariantCulture, "{0} pid {1} frame 0x{2:X8}",
                             Label, Pid, Frame.ToInt64());
    }
}

/// <summary>An open dialog of a recognized product.</summary>
internal sealed class DetectedDialog
{
    public AdobeTarget Adapter;
    public IntPtr Hwnd;
    public uint Pid;
    public string Label;            // of the product; never the dialog's own title
}

// ---------------------------------------------------------------------------
//  The registry and the discovery pass
// ---------------------------------------------------------------------------
internal static class TargetRegistry
{
    /// <summary>The dialogs of InDesign with a preview, the same in 2026 and 2027, and in a dark
    /// and a light interface. InCopy has some of them.</summary>
    private static readonly KnownDialog[] InDesignDialogs =
    {
        new KnownDialog(568, 579, 15, 311, 140, 170),     // Print
        new KnownDialog(753, 562, 180, 52, 558, 330, bar: 13),    // Print Booklet, on its page "Preview"
        new KnownDialog(622, 361, 25, 52, 165, 145),      // Place PDF
        new KnownDialog(652, 369, 28, 46, 155, 140),      // Place InDesign Document
        new KnownDialog(621, 455, 15, 40, 130, 130),      // Image Import Options
        new KnownDialog(721, 466, 385, 41, 320, 345),     // Insert MathML
    };

    /// <summary>
    /// Order matters only for presentation. Photoshop's default-off is a semantic
    /// decision documented on the class; see AdobeTarget.DefaultEnabled.
    /// </summary>
    public static readonly AdobeTarget[] All = new AdobeTarget[]
    {
        new OwlTarget("indesign",    "Adobe InDesign",    "InDesign",    "indesign", InDesignDialogs),
        new IllustratorTarget(),
        new OwlTarget("incopy",      "Adobe InCopy",      "InCopy",      "incopy", InDesignDialogs),
        new PhotoshopTarget(),
        new AcrobatTarget(),
    };

    public static AdobeTarget ById(string id)
    {
        foreach (var t in All)
            if (string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase)) return t;
        return null;
    }

    // ------------------------------------------------------------ geometry --

    public static bool Inside(Native.RECT inner, Native.RECT outer, int slack)
    {
        return inner.Left >= outer.Left - slack && inner.Top >= outer.Top - slack &&
               inner.Right <= outer.Right + slack && inner.Bottom <= outer.Bottom + slack;
    }

    /// <summary>What can be seen of a window of all the windows it is in: a dock can be narrower
    /// than a panel in it.</summary>
    public static Native.RECT VisiblePart(IntPtr window)
    {
        Native.RECT part = Native.ClientRectOnScreen(window);
        IntPtr top = Native.GetAncestor(window, Native.GA_ROOT);
        for (IntPtr h = window; h != IntPtr.Zero && h != top; )
        {
            h = Native.GetParent(h);
            Native.RECT r = Native.ClientRectOnScreen(h);
            part.Left = Math.Max(part.Left, r.Left); part.Top = Math.Max(part.Top, r.Top);
            part.Right = Math.Min(part.Right, r.Right); part.Bottom = Math.Min(part.Bottom, r.Bottom);
        }
        return part;
    }

    /// <summary>
    /// Largest visible descendant strictly inside <paramref name="parent"/> and at
    /// least 1/<paramref name="minFraction"/> of its area. This is the verified
    /// InDesign canvas rule, lifted out so every OWL product uses the same one
    /// implementation and they cannot drift apart.
    ///
    /// The area floor is what rules out the transient children Adobe applications
    /// spawn while you drag a frame or edit text; without it, "largest inside"
    /// picks one of those up and the overlay jumps to the wrong rectangle.
    /// </summary>
    public static IntPtr LargestStrictlyInside(IntPtr parent, int minFraction)
    {
        if (parent == IntPtr.Zero || !Native.IsWindow(parent)) return IntPtr.Zero;
        Native.RECT pr = Native.RectOf(parent);
        long pa = (long)pr.W * pr.H;
        if (pa <= 0) return IntPtr.Zero;

        IntPtr best = IntPtr.Zero; long bestArea = -1;
        foreach (IntPtr h in Native.Descendants(parent))
        {
            if (!Native.IsWindowVisible(h)) continue;
            var r = Native.RectOf(h);
            if (r.IsEmpty) continue;
            if (!Inside(r, pr, 0)) continue;
            long a = (long)r.W * r.H;
            if (a >= pa) continue;                       // must be STRICTLY smaller
            if (a * minFraction < pa) continue;           // and not a scrap
            if (a > bestArea) { bestArea = a; best = h; }
        }
        return best;
    }

    // ----------------------------------------------------------- discovery --

    private static readonly Dictionary<uint, string> _pidNames = new Dictionary<uint, string>();
    private static readonly Dictionary<uint, string[]> _pidVersion = new Dictionary<uint, string[]>();

    /// <summary>Forget cached per-process facts. Called when a process exits, and for one that has
    /// no window any more.</summary>
    public static void Forget(uint pid) { _pidNames.Remove(pid); _pidVersion.Remove(pid); }

    public static void ForgetAll() { _pidNames.Clear(); _pidVersion.Clear(); }

    private static string NameOf(uint pid)
    {
        string n;
        if (_pidNames.TryGetValue(pid, out n)) return n;
        try { using (var p = Process.GetProcessById((int)pid)) n = p.ProcessName; }
        catch { n = ""; }
        _pidNames[pid] = n;
        return n;
    }

    /// <summary>
    /// ProductName and ProductVersion straight out of the running executable, e.g.
    /// "Adobe Illustrator 2026" / "30.7.0". This is how a product year nobody has
    /// tested still gets a correct label without a version table anywhere.
    /// Cached: reading the version resource is not free and it cannot change while
    /// the process lives.
    /// </summary>
    private static string[] VersionOf(uint pid)
    {
        string[] v;
        if (_pidVersion.TryGetValue(pid, out v)) return v;
        v = new string[] { null, null };
        try
        {
            using (var p = Process.GetProcessById((int)pid))
            {
                var fi = p.MainModule.FileVersionInfo;
                v[0] = Squeeze(fi.ProductName);
                v[1] = Squeeze(fi.ProductVersion);
            }
        }
        catch { }      // 32-bit target, protected process, race with exit: all fine
        _pidVersion[pid] = v;
        return v;
    }

    /// <summary>
    /// A version-resource string as something that can be put in a sentence:
    /// trimmed, and with any run of whitespace inside it reduced to one space.
    ///
    /// This is not tidiness for its own sake. Photoshop's ProductName resource
    /// ends in a space, so every label built as name + " " + something came out
    /// with a gap in it -- reported as a double space in the tray menu and in
    /// the diagnostics report, and fixed once here rather than at each of the
    /// six places that print a product name.
    /// </summary>
    public static string Squeeze(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        var sb = new StringBuilder(s.Length);
        bool gap = false;
        foreach (char c in s)
        {
            if (char.IsWhiteSpace(c)) { gap = sb.Length > 0; continue; }
            if (gap) { sb.Append(' '); gap = false; }
            sb.Append(c);
        }
        return sb.ToString();
    }

    /// <summary>
    /// One EnumWindows pass over the whole desktop, classifying top-level windows
    /// by class. This is deliberately NOT Process.GetProcessesByName per product:
    /// that takes a full process snapshot per call, and there are five products.
    /// Enumerating windows is roughly two hundred cheap calls and it also gives us
    /// the frame handle we were going to have to look up anyway.
    ///
    /// A process name check is still applied, so a third-party window that happens
    /// to register the class "illustrator" cannot be mistaken for Illustrator.
    /// </summary>
    /// <param name="dialogs">Gets the open dialogs of the same products, in the same
    /// pass. Null when nobody wants to know.</param>
    /// <param name="panels">The same for the windows with panels that are not docked.</param>
    /// <param name="open">Which windows are dialogs that are followed already.</param>
    public static List<DetectedFrame> Discover(IEnumerable<AdobeTarget> adapters, List<DetectedDialog> dialogs = null,
                                               List<IntPtr> panels = null, Predicate<IntPtr> open = null)
    {
        var wanted = new List<AdobeTarget>(adapters);
        var result = new List<DetectedFrame>();
        if (wanted.Count == 0) return result;

        var seen = new HashSet<uint>();
        Native.EnumWindows((h, lp) =>
        {
            if (!Native.IsWindowVisible(h)) return true;
            string cls = Native.ClassOf(h);
            uint pid; Native.GetWindowThreadProcessId(h, out pid);
            seen.Add(pid);

            if (dialogs != null)
                foreach (var t in wanted)
                {
                    DetectedDialog d = AsDialog(h, cls, pid, t, open != null && open(h));
                    if (d != null) { dialogs.Add(d); return true; }
                }
            if (panels != null)
                foreach (var t in wanted)
                    if (Array.IndexOf(t.PanelClasses, cls) >= 0 && t.OwnsProcess(NameOf(pid))) { panels.Add(h); return true; }

            AdobeTarget hit = null;
            foreach (var t in wanted)
            {
                // A frame class of "*" means "any top-level window of that
                // process". No shipped adapter uses it; it exists so the audit
                // harness can point the real engine at a window it controls
                // without the engine needing a test mode.
                bool classOk = t.OwnsFrameClass(cls) || t.OwnsFrameClass("*");
                if (!classOk) continue;
                if (!t.OwnsProcess(NameOf(pid))) continue;
                hit = t; break;
            }
            if (hit == null) return true;

            string[] v = VersionOf(pid);
            result.Add(new DetectedFrame
            {
                Adapter = hit,
                Frame = h,
                Pid = pid,
                ProductName = v[0],
                ProductVersion = v[1],
            });
            return true;
        }, IntPtr.Zero);

        // Windows uses the number of a process again once it has ended. An Adobe application that
        // gets one would have the name of the other program, and never be dimmed.
        foreach (uint pid in new List<uint>(_pidNames.Keys)) if (!seen.Contains(pid)) Forget(pid);
        return result;
    }

    /// <summary>The window as a dialog of this product, or null.</summary>
    /// <param name="open">It is followed already, and stays that dialog until it is gone. Its size
    /// can change, and when it closes, the windows in it go before it does.</param>
    public static DetectedDialog AsDialog(IntPtr h, string cls, uint pid, AdobeTarget t, bool open = false)
    {
        uint style = (uint)Native.GetWindowLongPtrW(h, Native.GWL_STYLE).ToInt64();
        if (!t.OwnsDialogClass(cls) || !t.IsDialog(cls, style)) return null;
        if (t.IsCommon(cls) && !open)
        {
            Native.RECT client = Native.ClientRectOnScreen(h);
            int dpi = (int)Native.DpiOf(h);
            var display = Native.MONITORINFOEX.Create();
            Native.GetMonitorInfoW(Native.MonitorFromWindow(h, Native.MONITOR_DEFAULTTONEAREST), ref display);
            List<DialogControl> inside = Native.Descendants(h).FindAll(Native.IsWindowVisible).ConvertAll(c => DialogControl.Of(c, client));
            if (!t.IsDialogOf(cls, style, client.W, client.H, dpi, display.rcWork, inside, c => Native.GetParent(c.Window) == h)) return null;
        }
        // Last: every program has standard dialogs, and which one it is, is nobody's business.
        if (!t.OwnsProcess(NameOf(pid))) return null;
        return new DetectedDialog { Adapter = t, Hwnd = h, Pid = pid, Label = VersionOf(pid)[0] ?? t.Family };
    }

    /// <summary>
    /// For the report: the windows that are open in the products whose dialogs are
    /// looked into, and are neither the application nor a dialog this build knows. A
    /// dialog of a later version, whose class has another name, is in here. The class
    /// and the size, and no title. Many of these are panels, so there is one line for
    /// a class, with the largest.
    /// </summary>
    public static List<string> NotDialogs(IEnumerable<AdobeTarget> adapters)
    {
        var count = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var largest = new Dictionary<string, Native.RECT>();
        Native.EnumWindows((h, lp) =>
        {
            if (!Native.IsWindowVisible(h)) return true;
            string cls = Native.ClassOf(h);
            uint pid; Native.GetWindowThreadProcessId(h, out pid);
            foreach (var t in adapters)
            {
                if (!t.HasDialogs || !t.OwnsProcess(NameOf(pid)) || t.OwnsFrameClass(cls)) continue;
                if (AsDialog(h, cls, pid, t) != null) continue;
                uint style = (uint)Native.GetWindowLongPtrW(h, Native.GWL_STYLE).ToInt64();
                string kind = t.ShortName + " " + cls +
                              ((style & Native.WS_CAPTION) == Native.WS_CAPTION ? " with a title bar" : " without a title bar");
                int n; count.TryGetValue(kind, out n); count[kind] = n + 1;
                Native.RECT r = Native.RectOf(h), was;
                if (!largest.TryGetValue(kind, out was) || (long)r.W * r.H > (long)was.W * was.H) largest[kind] = r;
            }
            return true;
        }, IntPtr.Zero);

        var lines = new List<string>();
        foreach (var kv in count)
            lines.Add(kv.Key + ", " + largest[kv.Key].W + "x" + largest[kv.Key].H +
                      (kv.Value == 1 ? "" : ", the largest of " + kv.Value) + ": not a dialog this build knows");
        return lines;
    }

    // -------------------------------------------------------------- survey --

    private const int WS_EX_TOOLWINDOW = 0x00000080;

    /// <summary>
    /// Why each adapter is or is not attached, right now.
    ///
    /// The expensive half is conditional on purpose: the desktop is only
    /// re-enumerated for products that produced no frame at all, because every
    /// remaining question can only arise for those. With every product attached
    /// this costs nothing beyond the frames already in hand.
    ///
    /// The caller passes the frames IT is tracking, and it only tracks products
    /// the user has switched on. So "no frame in the list" does not mean "no
    /// frame" -- an unticked Photoshop that is running perfectly well arrives
    /// here indistinguishable from a version whose windows cannot be read. That
    /// is why the missing ones are re-discovered and INSPECTED rather than
    /// assumed unhookable: an unticked product must report the same state as a
    /// ticked one, and the same state --probe reports, since a user comparing
    /// the two and finding them different has no way to tell which is lying.
    /// </summary>
    public static Dictionary<string, TargetStatus> Survey(
        IEnumerable<AdobeTarget> adapters, List<DetectedFrame> found)
    {
        var wanted = new List<AdobeTarget>(adapters);
        var status = new Dictionary<string, TargetStatus>(StringComparer.OrdinalIgnoreCase);
        foreach (var t in wanted) status[t.Id] = TargetStatus.NotRunning;

        // A product with frames gets the BEST answer any of its frames gives.
        // Two InDesign windows, one with a document open and one without, is
        // "attached" -- something is being dimmed -- not "no document open".
        foreach (var d in found)
        {
            if (!status.ContainsKey(d.Adapter.Id)) continue;
            status[d.Adapter.Id] = Better(status[d.Adapter.Id], d.Adapter.Inspect(d.Frame));
        }

        var missing = new List<AdobeTarget>();
        foreach (var t in wanted) if (status[t.Id] == TargetStatus.NotRunning) missing.Add(t);
        if (missing.Count == 0) return status;

        // Ask the desktop for the ones we were handed no frame for. Anything
        // that comes back has a frame window this build recognizes, so it gets
        // the real answer rather than a guess.
        foreach (var d in Discover(missing))
            if (status.ContainsKey(d.Adapter.Id))
                status[d.Adapter.Id] = Better(status[d.Adapter.Id], d.Adapter.Inspect(d.Frame));

        var unknown = new List<AdobeTarget>();
        foreach (var t in missing) if (status[t.Id] == TargetStatus.NotRunning) unknown.Add(t);
        if (unknown.Count == 0) return status;

        // Still nothing. If the process is nevertheless showing something that
        // looks like an application frame, then it is running and this build
        // cannot read its windows -- which is the one case "unsupported version"
        // is meant to name.
        List<uint> pids = FramedPids();
        foreach (var t in unknown)
            foreach (uint pid in pids)
                if (t.OwnsProcess(NameOf(pid))) { status[t.Id] = TargetStatus.Unsupported; break; }

        return status;
    }

    private static int Rank(TargetStatus s)
    {
        switch (s)
        {
            case TargetStatus.Attached: return 3;
            case TargetStatus.NoDocument: return 2;
            case TargetStatus.Unsupported: return 1;
        }
        return 0;
    }

    private static TargetStatus Better(TargetStatus a, TargetStatus b)
    { return Rank(b) > Rank(a) ? b : a; }

    /// <summary>
    /// Processes that own at least one window that LOOKS like an application
    /// frame. "The process exists" is the wrong question and asking it produces
    /// a false alarm on every launch: an Adobe application spends a long time
    /// starting with a process, a splash screen and no frame, and calling that
    /// an unsupported version would be wrong every single time.
    ///
    /// So the test is structural rather than temporal -- unowned, not a tool
    /// window, and big -- which is what a main window is and what a splash, a
    /// dialog and a background helper are not. It is a heuristic and it is only
    /// used to decide which of two MESSAGES to show; --probe is the
    /// authoritative answer and it lists what it actually found.
    /// </summary>
    private static List<uint> FramedPids()
    {
        var pids = new List<uint>();
        Native.EnumWindows((h, lp) =>
        {
            if (!Native.IsWindowVisible(h)) return true;
            if (Native.GetWindow(h, Native.GW_OWNER) != IntPtr.Zero) return true;
            long ex = Native.GetWindowLongPtrW(h, Native.GWL_EXSTYLE).ToInt64();
            if ((ex & WS_EX_TOOLWINDOW) != 0) return true;
            Native.RECT r = Native.RectOf(h);
            if (r.W < 640 || r.H < 480) return true;
            uint pid; Native.GetWindowThreadProcessId(h, out pid);
            if (!pids.Contains(pid)) pids.Add(pid);
            return true;
        }, IntPtr.Zero);
        return pids;
    }

    /// <summary>The one place a status is turned into words, so the tray menu,
    /// the balloon and the reports cannot describe the same state differently.</summary>
    public static string Explain(TargetStatus s)
    {
        switch (s)
        {
            case TargetStatus.Attached: return "attached";
            case TargetStatus.NoDocument: return "no document open";
            case TargetStatus.Unsupported: return "unsupported version";
        }
        return "not running";
    }

    // --------------------------------------------------------------- probe --

    /// <summary>
    /// The structured answer to "why did this version fail to attach?". Written
    /// for someone reading it in a bug report with no debugger and no Visual
    /// Studio, so it names each thing it looked for and what it found instead.
    /// </summary>
    /// <param name="previews">Whether the previews in dialogs are dimmed, and, with
    /// <paramref name="navigator"/>, the Navigator, and, with <paramref name="thumbnails"/>, small
    /// pages.</param>
    public static void Probe(System.IO.TextWriter w, AdobeTarget only, bool previews, bool navigator, bool thumbnails)
    {
        var adapters = new List<AdobeTarget>();
        if (only != null) adapters.Add(only); else adapters.AddRange(All);

        foreach (var t in adapters)
        {
            w.WriteLine();
            w.WriteLine("== " + t.Family + " (id " + t.Id + ")");
            w.WriteLine("   process names        " + string.Join(", ", t.ProcessNames));
            w.WriteLine("   frame window class   " + string.Join(", ", t.FrameClasses));
            w.WriteLine("   expected structure   " + t.ExpectedStructure);
            w.WriteLine("   previews in dialogs  " + (!t.HasDialogs ? "not known here: its dialogs are not looked at"
                : (previews ? "on" : "off, so no dialog is looked at") + "; dialogs are " + string.Join(", ", t.DialogClasses) + ", with a title bar"));
            w.WriteLine("   Navigator panel      " + (!t.HasPanels ? "not known here"
                : (navigator ? "on" : "off") + "; it is docked, or in a window of its own, " + string.Join(" or ", t.PanelClasses)));
            w.WriteLine("   page thumbnails      " + (!t.HasThumbnails ? "not known here" : thumbnails ? "on" : "off"));
            w.WriteLine("   default region       " + t.DefaultRegion);
            w.WriteLine("   default state        " + (t.DefaultEnabled ? "on" : "off") +
                        (t.SemanticNote == null ? "" : " – " + t.SemanticNote));

            var frames = Discover(new[] { t });
            if (frames.Count == 0)
            {
                bool running = false;
                foreach (string pn in t.ProcessNames)
                {
                    try { if (Process.GetProcessesByName(pn).Length > 0) running = true; }
                    catch { }
                }
                if (!running) { w.WriteLine("   RESULT               not running."); continue; }

                w.WriteLine("   RESULT               UNSUPPORTED VERSION – the process is running and no");
                w.WriteLine("                        window of the expected class exists, so there is");
                w.WriteLine("                        nothing for Abode Night View to attach to.");
                w.WriteLine("                        This is what a renamed frame class looks like. Send");
                w.WriteLine("                        this report with the product version above.");
                w.WriteLine("                        Visible top-level classes in that process:");
                foreach (string line in TopLevelClasses(t)) w.WriteLine("                          " + line);
                continue;
            }

            foreach (var f in frames)
            {
                w.WriteLine("   ----");
                w.WriteLine("   product name         " + (f.ProductName ?? "(version resource unreadable)"));
                w.WriteLine("   product version      " + (f.ProductVersion ?? "?"));
                w.WriteLine("   pid                  " + f.Pid);
                w.WriteLine("   frame HWND           " + Hex(f.Frame) + " class " + Native.ClassOf(f.Frame));
                w.WriteLine("   frame rect           " + Native.RectOf(f.Frame) +
                            (Native.IsIconic(f.Frame) ? " (MINIMIZED)" : ""));
                w.WriteLine("   frame client rect    " + Native.ClientRectOnScreen(f.Frame));
                w.WriteLine("   frame DPI            " + Native.DpiOf(f.Frame) + " (" +
                            (Native.DpiOf(f.Frame) * 100 / 96) + "%)");

                var vps = f.Adapter.Viewports(f.Frame);
                w.WriteLine("   viewports found      " + vps.Count);
                if (vps.Count == 0)
                {
                    // Which of the two failures this is, rather than a guess at
                    // the friendlier one. See AdobeTarget.Inspect.
                    TargetStatus st = f.Adapter.Inspect(f.Frame);
                    if (st == TargetStatus.NoDocument)
                    {
                        w.WriteLine("   VALIDATION           NO DOCUMENT OPEN – the application's own window");
                        w.WriteLine("                        framework is there and there is no document view");
                        w.WriteLine("                        inside it. Open a document and re-run.");
                    }
                    else
                    {
                        w.WriteLine("   VALIDATION           UNSUPPORTED VERSION – the frame is there and the");
                        w.WriteLine("                        expected viewport hierarchy inside it is not.");
                        w.WriteLine("                        Expected: " + f.Adapter.ExpectedStructure);
                        w.WriteLine("                        Nothing will be dimmed for this window. Send this");
                        w.WriteLine("                        report with the product version above.");
                    }
                    foreach (string line in Skeleton(f.Frame)) w.WriteLine("                          " + line);
                    continue;
                }

                w.WriteLine("   VALIDATION           passed");
                int i = 0;
                foreach (IntPtr vp in vps)
                {
                    i++;
                    IntPtr canvas = f.Adapter.Canvas(vp);
                    IntPtr doc = f.Adapter.Document(vp);
                    w.WriteLine("     viewport " + i);
                    w.WriteLine("       container          " + Hex(vp) + " " + Native.ClassOf(vp) +
                                " " + Native.RectOf(vp));
                    w.WriteLine("       parent             " + Native.ClassOf(Native.GetParent(vp)));
                    w.WriteLine("       region=document    " + Hex(doc) + " " + Native.ClassOf(doc) +
                                " " + Native.RectOf(doc));
                    w.WriteLine("       region=canvas      " + Hex(canvas) + " " + Native.ClassOf(canvas) +
                                " " + Native.RectOf(canvas) +
                                (canvas == vp ? " (no inner container; using the viewport)" : ""));
                }
            }
        }
    }

    internal static List<string> TopLevelClasses(AdobeTarget t)
    {
        var seen = new List<string>();
        Native.EnumWindows((h, lp) =>
        {
            if (!Native.IsWindowVisible(h)) return true;
            uint pid; Native.GetWindowThreadProcessId(h, out pid);
            if (!t.OwnsProcess(NameOf(pid))) return true;
            // No title: an Adobe window's title carries the document's name, and
            // this report is what people attach to a public issue.
            string line = Native.ClassOf(h) + " " + Native.RectOf(h);
            if (!seen.Contains(line)) seen.Add(line);
            return true;
        }, IntPtr.Zero);
        if (seen.Count == 0) seen.Add("(none visible)");
        return seen;
    }

    /// <summary>
    /// A deliberately SMALL structural summary: the visible descendant classes and
    /// how many of each, biggest first. Dumping every HWND is what ProtoA.exe is
    /// for; this has to stay short enough to paste into a bug report.
    /// </summary>
    private static List<string> Skeleton(IntPtr frame)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var biggest = new Dictionary<string, Native.RECT>(StringComparer.Ordinal);
        foreach (IntPtr h in Native.Descendants(frame))
        {
            if (!Native.IsWindowVisible(h)) continue;
            string c = Native.ClassOf(h);
            var r = Native.RectOf(h);
            int n; counts[c] = counts.TryGetValue(c, out n) ? n + 1 : 1;
            Native.RECT b;
            if (!biggest.TryGetValue(c, out b) || (long)r.W * r.H > (long)b.W * b.H) biggest[c] = r;
        }
        var keys = new List<string>(counts.Keys);
        keys.Sort((a, b) =>
        {
            var ra = biggest[a]; var rb = biggest[b];
            return ((long)rb.W * rb.H).CompareTo((long)ra.W * ra.H);
        });
        var outp = new List<string>();
        outp.Add("visible descendant classes, largest first:");
        int shown = 0;
        foreach (string k in keys)
        {
            if (shown++ >= 12) { outp.Add("  ... and " + (keys.Count - 12) + " more classes"); break; }
            outp.Add(string.Format(CultureInfo.InvariantCulture, "  {0,-32} x{1,-4} largest {2}",
                                   k, counts[k], biggest[k]));
        }
        return outp;
    }

    private static string Hex(IntPtr h)
    { return "0x" + h.ToInt64().ToString("X8", CultureInfo.InvariantCulture); }
}

// ---------------------------------------------------------------------------
//  Illustrator, some of whose dialogs come from Photoshop
// ---------------------------------------------------------------------------
internal class IllustratorTarget : OwlTarget
{
    private static readonly PhotoshopTarget Photoshop = new PhotoshopTarget();

    public IllustratorTarget() : this("illustrator", "Adobe Illustrator", "Illustrator", "illustrator") { }

    /// <summary>The same rules for a window that only looks like Illustrator. See
    /// GenericTarget.Parse.</summary>
    public IllustratorTarget(string id, string family, string proc, string frameClass)
        : base(id, family, proc, frameClass,
               new KnownDialog(334, 310, 15, 22, 304, 210),      // Free Distort
               new KnownDialog(551, 400, 11, 91, 530, 213, field: KnownDialog.At(330, 13, 84, 16), sizable: true),      // Map Art, of 3D (Classic)
               new KnownDialog(682, 648, 15, 253, 204, 252, field: KnownDialog.At(63, 513, 109, 16)),    // Print, or wider
               new KnownDialog(329, 508, 88, 21, 152, 152),      // PDF Import Options
               new KnownDialog(369, 530, 26, 72, 98, 123),       // Photoshop Import Options
               new KnownDialog(343, 371, 225, 193, 103, 100),    // Graph Design
               new KnownDialog(536, 372, 209, 93, 200, 72, also: KnownDialog.At(127, 92, 72, 72)),       // Calligraphic Brush Options: its strokes, and its tip
               new KnownDialog(607, 613, 15, 256, 289, 279),     // Art Brush Options
               new KnownDialog(396, 524, 41, 116, 320, 70),      // Bristle Brush Options
               new KnownDialog(637, 596, 15, 253, 334, 265),     // Pattern Brush Options
               new KnownDialog(622, 486, 420, 264, 130, 130))    // Scatter Brush Options
    { }

    /// <summary>The Effect Gallery and the other effects of Photoshop are its own dialogs, down to
    /// their classes, and so is Save for Web.</summary>
    public override string[] DialogClasses
    { get { return new[] { Standard, "StandardMultiplugin_WindowClass", "PSFilter_WindowClass" }; } }

    public override bool IsDialogOf(string cls, uint style, int w, int h, int dpi, Native.RECT room, List<DialogControl> inside, Predicate<DialogControl> directly)
    { return base.IsDialogOf(cls, style, w, h, dpi, room, inside, directly) || (style & Native.WS_SYSMENU) == 0 && Photoshop.IsDialogOf(cls, style, w, h, dpi, room, inside, directly); }

    public override int OddEdges(string dialogClass) { return Photoshop.OddEdges(dialogClass); }
    public override bool HasOnlyViews(string dialogClass) { return Photoshop.HasOnlyViews(dialogClass); }

    public override NavigatorLayout Navigator
    { get { return new NavigatorLayout { View = Drover, LeastLeft = 1.5, MostLeft = 3, Above = 9 / 14.0 }; } }
}

// ---------------------------------------------------------------------------
//  Photoshop, which is the same machinery and a different product question
// ---------------------------------------------------------------------------
internal sealed class PhotoshopTarget : OwlTarget
{
    public PhotoshopTarget() : this("photoshop", "Adobe Photoshop", "Photoshop", "Photoshop") { }

    /// <summary>The same rules for a window that only looks like Photoshop. See
    /// GenericTarget.Parse.</summary>
    public PhotoshopTarget(string id, string family, string proc, string frameClass)
        : base(id, family, proc, frameClass) { }

    /// <summary>
    /// Off unless the user asks for it. Not because it does not work -- it works
    /// exactly as well as Illustrator does, and was measured doing so -- but
    /// because of what it means. InDesign and Illustrator viewports are mostly
    /// white paper you are laying content onto; dimming them dims the glare.
    /// A Photoshop viewport is mostly the IMAGE, and dimming it changes the
    /// apparent brightness of the thing you are editing. Whole-canvas dimming is
    /// a legitimate thing to want at 2am, but it is not a safe default, and the
    /// tool must not pretend it is only dimming "the paper" when there is no paper.
    /// </summary>
    public override bool DefaultEnabled { get { return false; } }

    public override string SemanticNote
    {
        get { return "dims the image itself, not just the surround"; }
    }

    /// <summary>
    /// The whole document viewport rather than the canvas, because in Photoshop
    /// the pasteboard around the image is a large part of what is bright, and the
    /// canvas/pasteboard split is not a distinct window the way rulers are.
    /// </summary>
    public override string DefaultRegion { get { return Region.Document; } }

    /// <summary>
    /// Photoshop's dialogs with a preview are top-level windows of four classes, with a title
    /// bar. The preview is painted, and no window, in all of them but Liquify.
    ///
    ///     PSFloatC                         one PSViewC fills it and has the controls:
    ///                                      Image Size, most filters, Layer Style
    ///     StandardMultiplugin_WindowClass  the controls are its own children: the
    ///                                      older filters, such as Twirl or Crystallize
    ///     PSFilter_WindowClass             the same: the Filter Gallery and the other large
    ///                                      filters
    ///     #32770                           a standard dialog, filled by one window of the
    ///                                      class DroverLord: Save for Web and Export As
    ///
    /// Without a title bar, a PSFloatC is one of the small pickers for gradients,
    /// patterns, and contours, which stay as they are. The panels are OWL windows, and an
    /// alert is a PSDialogBox.
    /// Recorded in Photoshop 2026 and 2027.
    /// </summary>
    public override string[] DialogClasses
    { get { return new[] { "PSFloatC", "StandardMultiplugin_WindowClass", "PSFilter_WindowClass", Standard }; } }

    public override bool IsDialog(string cls, uint style)
    { return (style & Native.WS_CAPTION) == Native.WS_CAPTION && (cls != Standard || (style & Native.WS_THICKFRAME) != 0); }

    public override bool IsCommon(string cls) { return cls == Standard; }

    /// <summary>
    /// Save for Web or Export As, and nothing else of this class, together with IsToldBy.
    ///
    /// Levels, Curves, and all other adjustments of Photoshop 2027 are built the same way.
    /// They have no preview, but graphs and sliders full of colors. None of them can be
    /// resized, and the widest has 704 by 450 pixels at 100 % (Curves), the highest 410 by 536
    /// (Black &amp; White). The two with a preview can be resized, and have 1119 by 842 and
    /// 1200 by 860. The limit is in between, closer to the small ones, because the two may
    /// have to be smaller on a small screen. Where 800 by 600 pixels at the scaling of the
    /// display are more than four fifths of its work area, those four fifths are the limit.
    ///
    /// The file dialogs of Windows are standard dialogs as well, can be resized, and are as
    /// large. They show the names and the pictures of files and must never be looked at. They
    /// have no window of that class.
    /// </summary>
    public override bool IsDialogBy(string cls, uint style, int w, int h, int dpi, Native.RECT room, string inside, Native.RECT at)
    {
        return cls == Standard && inside == Drover &&
               w >= Math.Min(800 * dpi / 96, room.W * 4 / 5) && h >= Math.Min(600 * dpi / 96, room.H * 4 / 5) &&
               at.Left == 0 && at.Top == 0 && 4 * at.W >= 3 * w && 4 * at.H >= 3 * h;      // a moment behind while it is resized
    }

    /// <summary>
    /// By a text field at the left edge, near the bottom or the top. Save for Web has the zoom
    /// there, at 57,778 in its 1119 by 842 pixels, and Export As the size to export in, at 42,82
    /// in its 1200 by 860. Both were there at every size and in every view that was recorded,
    /// because they keep their distance to the corner.
    ///
    /// New Document can be resized and is built the same way, with 1080 by 690 pixels. It has no
    /// preview, but templates, whose pictures would be taken for one, so it must never be looked
    /// at. Its four fields are for the details on the right.
    ///
    /// The limits are parts of the dialog, because Photoshop can scale its interface by itself.
    /// The zoom ends 103 pixels from the left at 100 %, which is less than a fifth from a width of
    /// 515 on. The size ends 100 below the top, less than a quarter from a height of 400 on: a
    /// small screen with a strong scaling has no more than some 450 for a dialog.
    /// </summary>
    public override bool IsToldBy(string cls, int w, int h, int dpi, DialogControl inside)
    {
        Native.RECT at = inside.Rect;
        return cls == Standard && inside.Class == "Edit" && !at.IsEmpty && at.Left >= 0 && at.Top >= 0 && at.Bottom <= h &&
               5 * at.Right <= w && (4 * at.Bottom <= h || 4 * at.Top >= 3 * h);
    }

    public override string PaintedClass(string dialogClass) { return dialogClass == "PSFloatC" ? "PSViewC" : base.PaintedClass(dialogClass); }

    /// <summary>Of all dialogs that were recorded, only Export As has something at an edge: a scroll
    /// bar at the right one.</summary>
    public override int OddEdges(string dialogClass) { return dialogClass == Standard ? 4 : 0; }

    public override NavigatorLayout Navigator
    { get { return new NavigatorLayout { View = "PSViewC", LeastLeft = 0, MostLeft = 1, Above = 7 / 12.0 }; } }

    /// <summary>
    /// Camera Raw is a dialog like the Filter Gallery, and everything in it is there to
    /// judge the brightness and the colors of a photo by. Its picture is in a CRProxyPane
    /// and its histogram in a CRHistogram.
    /// </summary>
    public override string LeftAlone(string cls)
    { return cls.StartsWith("CR", StringComparison.Ordinal) ? "Camera Raw" : null; }

    /// <summary>
    /// The Filter Gallery, Lens Blur, Lens Correction, Adaptive Wide Angle, Vanishing Point,
    /// and Liquify have the two scroll bars. Camera Raw has not, so it is not looked at
    /// either while the windows it is told by do not exist yet.
    /// </summary>
    public override bool HasOnlyViews(string dialogClass) { return dialogClass == "PSFilter_WindowClass"; }
}

// ---------------------------------------------------------------------------
//  A target described entirely on the command line
// ---------------------------------------------------------------------------
/// <summary>
/// Not a product adapter. This exists so the audit harness can aim the shipping
/// engine at a window it owns and drive it deterministically -- the alternative
/// is a test mode inside the engine, which means the thing being tested is not
/// the thing that ships. The frame is treated as its own viewport, so only the
/// client and window regions are meaningful.
/// </summary>
internal sealed class GenericTarget : AdobeTarget
{
    private readonly string _id, _family, _proc, _frameClass;

    public GenericTarget(string id, string family, string proc, string frameClass)
    { _id = id; _family = family; _proc = proc; _frameClass = frameClass; }

    /// <summary>
    /// Parse an --adapter= value: id:Family:process:frameclass[:owl|:photoshop|:illustrator|:indesign|:acrobat].
    /// With the optional trailing "owl" the result is a real OwlTarget, so the
    /// harness exercises the SAME viewport validation the Adobe products use
    /// rather than a stand-in that always says yes. With "photoshop", "illustrator", "indesign",
    /// or "acrobat" it is a real one, which knows its dialogs as well. Returns null if malformed.
    /// </summary>
    public static AdobeTarget Parse(string spec)
    {
        if (string.IsNullOrEmpty(spec)) return null;
        string[] p = spec.Split(':');
        if (p.Length < 4) return null;
        for (int i = 0; i < 4; i++) if (p[i].Length == 0) return null;
        if (p.Length >= 5 && p[4].Equals("owl", StringComparison.OrdinalIgnoreCase))
            return new OwlTarget(p[0], p[1], p[2], p[3]);
        if (p.Length >= 5 && p[4].Equals("photoshop", StringComparison.OrdinalIgnoreCase))
            return new PhotoshopTarget(p[0], p[1], p[2], p[3]);
        if (p.Length >= 5 && p[4].Equals("illustrator", StringComparison.OrdinalIgnoreCase))
            return new IllustratorTarget(p[0], p[1], p[2], p[3]);
        if (p.Length >= 5 && p[4].Equals("indesign", StringComparison.OrdinalIgnoreCase))
            return new OwlTarget(p[0], p[1], p[2], p[3], TargetRegistry.ById("indesign").KnownDialogs);
        if (p.Length >= 5 && p[4].Equals("acrobat", StringComparison.OrdinalIgnoreCase))
            return new AcrobatTarget(p[0], p[1], p[2], p[3]);
        return new GenericTarget(p[0], p[1], p[2], p[3]);
    }

    public override string Id { get { return _id; } }
    public override string Family { get { return _family; } }
    public override string[] ProcessNames { get { return new[] { _proc }; } }
    public override string[] FrameClasses { get { return new[] { _frameClass }; } }
    public override string DefaultRegion { get { return Region.Client; } }
    public override string ExpectedStructure
    { get { return "process '" + _proc + "', frame class '" + _frameClass + "'"; } }

    public override List<IntPtr> Viewports(IntPtr frame)
    {
        var l = new List<IntPtr>();
        if (frame != IntPtr.Zero && Native.IsWindow(frame)) l.Add(frame);
        return l;
    }

    public override IntPtr Canvas(IntPtr viewport) { return viewport; }
}

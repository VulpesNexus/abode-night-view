// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 Vixen420
//
// Abode Night View is free software: you may redistribute it and/or modify it
// under the terms of the GNU General Public License as published by the Free
// Software Foundation, either version 3 of the License, or (at your option) any
// later version. It comes with ABSOLUTELY NO WARRANTY. See the file LICENSE, or
// <https://www.gnu.org/licenses/>, for the full text.

// ============================================================================
//  Abode Night View – self-test for the parts that have no visible output
// ----------------------------------------------------------------------------
//  Hotkey parsing, hotkey registration, and settings persistence are all code
//  paths whose failure mode is silence: a shortcut that does nothing, a setting
//  that quietly reverts. This exercises them directly, including the two things
//  that can only be tested against the real API -- that a collision is DETECTED
//  rather than silently swallowed, and that a rejected rebind leaves the
//  previous shortcut still working.
//
//  Not shipped. Development tree only.  Audit.exe --selftest
// ============================================================================

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class SelfTest
{
    static int _pass, _fail;

    /// <summary>A folder no save can reach, for the tests of a save that fails.</summary>
    const string Unreachable = @"Z:\nonexistent-drive-for-the-test";

    [StructLayout(LayoutKind.Sequential)]
    struct FileInformation
    {
        public uint Attributes;
        public System.Runtime.InteropServices.ComTypes.FILETIME Created, Accessed, Written;
        public uint VolumeSerial, SizeHigh, SizeLow, Links, IndexHigh, IndexLow;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GetFileInformationByHandle(Microsoft.Win32.SafeHandles.SafeFileHandle file,
                                                  out FileInformation info);

    /// <summary>The file's identity on its volume, which a rename carries with the
    /// file and a rewrite in place leaves where it was.</summary>
    static ulong FileId(string path)
    {
        using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        {
            FileInformation info;
            if (!GetFileInformationByHandle(fs.SafeFileHandle, out info)) return 0;
            return ((ulong)info.IndexHigh << 32) | info.IndexLow;
        }
    }

    static void Check(bool ok, string what, string detail)
    {
        Console.WriteLine("  [" + (ok ? "PASS" : "FAIL") + "] " + what +
                          (detail == null ? "" : "  " + detail));
        if (ok) _pass++; else _fail++;
    }

    public static int Run()
    {
        Console.WriteLine("Abode Night View – self-test");
        Console.WriteLine("============================");
        Console.WriteLine();

        Parsing();
        Console.WriteLine();
        Registration();
        Console.WriteLine();
        Scaling();
        Console.WriteLine();
        Settings();
        Console.WriteLine();
        DurableSaves();
        Console.WriteLine();
        UserCopy();
        Console.WriteLine();
        PreviousVersion();
        Console.WriteLine();
        DeferredSaves();
        Console.WriteLine();
        OneLaunch();
        Console.WriteLine();
        Migration();
        Console.WriteLine();
        Adapters();
        Console.WriteLine();
        Schedule();
        Console.WriteLine();
        Tracking();
        Console.WriteLine();
        NothingLeftBehind();
        LeavingOut();
        Console.WriteLine();
        FindingPreviews();
        FindingInOddDialogs();
        Console.WriteLine();
        CoveringPreviews();
        Console.WriteLine();
        TellingTheNavigator();
        Console.WriteLine();
        Notification();
        Console.WriteLine();
        MenuState();
        Console.WriteLine();
        GlobalState();
        Console.WriteLine();
        RetiredModes();
        Console.WriteLine();
        Spacing();
        Console.WriteLine();
        About();

        Console.WriteLine();
        Console.WriteLine("  " + _pass + " passed, " + _fail + " failed.");
        return _fail == 0 ? 0 : 1;
    }

    // ------------------------------------------------------------ tracking

    /// <summary>
    /// The two rules behind an overlay that does not flicker, and the one for a window that
    /// hangs, on numbers alone. Audit.exe checks the same against real windows, but nobody can
    /// move the picture of a hung one there.
    /// </summary>
    static void Tracking()
    {
        Console.WriteLine("  Tracking rules");
        Console.WriteLine("  --------------");

        Check(TrackingRules.MayAsk(null, 0) && TrackingRules.MayAsk(null, int.MinValue),
              "a frame that never refused the owner link is asked", null);
        int refused = 1000000, wait = TrackingRules.AskAgainMs;
        Check(!TrackingRules.MayAsk(refused, refused) && !TrackingRules.MayAsk(refused, refused + wait - 1),
              "one that has just refused is left alone for a moment", wait + " ms");
        Check(TrackingRules.MayAsk(refused, refused + wait) && TrackingRules.MayAsk(refused, refused + 3600000),
              "and is asked again after that, however long ago it was", null);
        int late = int.MaxValue - 100;
        Check(!TrackingRules.MayAsk(late, unchecked(late + wait - 1)) &&
              TrackingRules.MayAsk(late, unchecked(late + wait)),
              "also when the tick count wraps in between", null);

        bool few = true;
        for (int n = 1; n <= TrackingRules.MissesToSitOut; n++) few = few && TrackingRules.Hold(n, 60000);
        Check(few, "a few failed lookups are sat out at any pace",
              TrackingRules.MissesToSitOut.ToString(CultureInfo.InvariantCulture));
        Check(TrackingRules.Hold(TrackingRules.MissesToSitOut + 1, 0) &&
              TrackingRules.Hold(5000, TrackingRules.HoldMs - 1),
              "and a burst of them does not use the time up", TrackingRules.HoldMs + " ms");
        Check(!TrackingRules.Hold(TrackingRules.MissesToSitOut + 1, TrackingRules.HoldMs),
              "a view that stays away is let go", null);

        // Each step: whether the window hangs, and where the pictures of hung windows are.
        Native.RECT at = MadeUpDialog.Rect(160, 120, 1240, 760), moved = MadeUpDialog.Rect(510, 320, 1240, 760), minimized = MadeUpDialog.Rect(-32000, -32000, 160, 28);
        bool seen = false;
        Func<bool, Native.RECT[], bool> left = (hangs, there) => TrackingRules.HasLeft(hangs, at, new List<Native.RECT>(there), ref seen);
        Check(!TrackingRules.HasLeft(false, at, null, ref seen) && !left(true, new Native.RECT[0]) && !left(true, new[] { moved }) && !left(true, new[] { moved, at }) && !left(true, new[] { at }),
              "a window that hangs keeps its overlay, as long as what Windows shows of it is in its place", null);
        Check(left(true, new[] { moved }) && left(true, new[] { minimized }) && left(true, new Native.RECT[0]), "and loses it when that is moved or minimized", null);
        Check(!left(true, new[] { at }) && left(true, new[] { moved }) && !TrackingRules.HasLeft(false, at, null, ref seen) && !left(true, new[] { moved }),
              "it is back when that is, or when the program answers", null);

        int? since = null;
        bool held = TrackingRules.Counts(true, ref since, late) && TrackingRules.Counts(false, ref since, late) &&
                    TrackingRules.Counts(false, ref since, unchecked(late + TrackingRules.HoldMs - 1));
        Check(held && !TrackingRules.Counts(false, ref since, unchecked(late + TrackingRules.HoldMs)) && TrackingRules.Counts(true, ref since, late) && !since.HasValue,
              "what is not so any more counts for as long, from the first look on that says so", null);
    }

    // -------------------------------- Illustrator, InDesign, and Acrobat

    /// <summary>
    /// The sizes of all dialogs that Illustrator 2026 and InDesign 2027 have opened, and InDesign 2026
    /// in part, one after the other, but for those with a preview that is known.
    /// </summary>
    const string OthersOfIllustrator =
        "219x207 219x290 221x310 230x260 244x261 270x260 289x121 289x194 299x121 299x183 299x208 299x214 299x276 299x324 299x392 300x297 310x401 314x254 324x339 " +
        "326x336 326x381 326x385 326x402 329x137 329x231 337x457 341x229 344x133 344x304 353x120 359x137 367x353 375x278 377x289 380x190 386x517 389x289 400x435 " +
        "400x532 402x216 402x269 405x281 406x314 409x536 410x438 411x567 411x617 411x622 412x574 417x150 422x482 428x371 440x470 454x378 454x403 465x467 467x592 " +
        "470x615 476x231 490x208 494x100 510x323 510x410 510x427 557x371 597x509 792x758 840x551",
                 OthersOfInDesign =
        "162x103 257x113 327x92 357x376 373x472 383x318 384x541 385x288 392x92 405x273 409x166 410x92 412x313 413x102 416x179 420x335 420x369 439x448 441x447 " +
        "452x237 458x108 460x467 462x467 472x250 478x651 486x358 489x347 495x470 499x216 507x403 526x380 532x350 535x228 540x389 548x159 554x336 561x457 563x486 " +
        "565x296 575x345 576x633 592x263 612x703 661x511 663x419 670x634 685x504 686x354 721x686 740x150 746x681 752x528 752x625 909x687";

    /// <summary>
    /// Which dialogs of the other products have a preview, and where it is. In Illustrator and
    /// InDesign they are told by their size, because they have hardly any windows, and in Acrobat by
    /// a window. Then what the finder says to one of the first kind: whether there is a box in that
    /// place, and nothing about the rest. And what it says to a dialog of another size, as there is
    /// one in another language: there, the size of the preview has to do.
    /// </summary>
    static void ToldBySize()
    {
        const string standard = MadeUpDialog.StandardDialog, pane = "DroverLord - Window Class";
        AdobeTarget ai = TargetRegistry.ById("illustrator"), id = TargetRegistry.ById("indesign"), ic = TargetRegistry.ById("incopy"), acro = TargetRegistry.ById("acrobat");
        Native.RECT room = MadeUpDialog.Rect(0, 0, 2560, 1392);
        const uint fixedSize = 0x96C00084, sized = 0x96C40084, newDocument = 0x96CC0084;
        var nothing = new List<DialogControl>();
        // At the scaling that its size has.
        Func<AdobeTarget, MadeUpDialog, int, int, List<Native.RECT>> placesIn = (t, d, w, h) => t.PlacesIn(standard, d.Resizable ? sized : fixedSize, w, h, d.ControlsAt((double)h / d.H));
        Func<List<Native.RECT>, string> told = places => places.Count == 0 ? "nowhere" : string.Join(" and ", places.ConvertAll(p => p.ToString()).ToArray());
        Func<AdobeTarget, uint, int, int, List<DialogControl>, string, Native.RECT, bool> takesOne = (t, style, w, h, fields, inside, at) =>
            t.OwnsDialogClass(standard) && t.IsDialog(standard, style) && !t.IsDialog(standard, 0x96000084) && t.IsCommon(standard) &&
            t.IsDialogOf(standard, style, w, h, 96, room, new List<DialogControl>(fields) { new DialogControl { Class = inside, Rect = at } }, c => c.Class == inside);
        Func<AdobeTarget, uint, int, int, string, Native.RECT, bool> takes = (t, style, w, h, inside, at) =>
            takesOne(t, style, w, h, new List<DialogControl> { new DialogControl { Class = "Edit", Rect = MadeUpDialog.Rect(70, h - 48, 560, 16) } }, inside, at);

        string wrong = null;
        double[] scalings = { 1, 1.25, 1.5, 1.75, 2, 2.5, 3 };
        foreach (var set in new Dictionary<AdobeTarget, MadeUpDialog[]> { { ai, MadeUpDialog.OfIllustrator() }, { id, MadeUpDialog.OfInDesign() }, { ic, MadeUpDialog.OfInDesign() } })
            foreach (var d in set.Value)
                foreach (double k in scalings)
                {
                    int w = (int)Math.Round(d.W * k), h = (int)Math.Round(d.H * k);
                    var want = new List<Native.RECT> { MadeUpDialog.Scaled(d.Preview, k) };
                    if (!d.Also.IsEmpty) want.Add(MadeUpDialog.Scaled(d.Also, k));
                    if (!takesOne(set.Key, d.Resizable ? sized : fixedSize, w, h, d.ControlsAt(k), pane, MadeUpDialog.Rect(0, 0, w, h)) || told(placesIn(set.Key, d, w, h)) != told(want))
                        wrong = wrong ?? set.Key.Id + ", " + d.Name + " at " + 100 * k + " %: " + told(placesIn(set.Key, d, w, h));
                }
        Check(wrong == null, "the dialogs of Illustrator, InDesign, and InCopy with a preview are told by their size, and where it is", wrong);
        wrong = null;
        int others = 0;
        foreach (var set in new Dictionary<AdobeTarget, string> { { ai, OthersOfIllustrator }, { id, OthersOfInDesign } })
            foreach (string size in set.Value.Split(' '))
            {
                string[] f = size.Split('x');
                int w = int.Parse(f[0]), h = int.Parse(f[1]);
                others++;
                // One of a fixed size is searched for a preview of a known size. One that can be
                // resized is not, as New Document, which shows somebody's files.
                if (set.Key.PlacesIn(standard, fixedSize, w, h, nothing).Count > 0 || set.Key.PlacesIn(standard, sized, w, h, nothing).Count > 0 || !takes(set.Key, fixedSize, w, h, pane, MadeUpDialog.Rect(0, 0, w, h)) ||
                    takes(set.Key, sized, w, h, pane, MadeUpDialog.Rect(0, 0, w, h))) wrong = wrong ?? set.Key.Id + " " + size;
            }
        Check(wrong == null && others > 100, "no other dialog of both has such a size, and one that can be resized is left alone", wrong ?? Wording.Count(others, "size", "sizes"));
        wrong = null;
        // Somebody can drag it to any size. Its system menu keeps it out. If another version had none,
        // its text fields would: it has nine in Illustrator, and twelve in InDesign and InCopy.
        int tried = 0;
        foreach (AdobeTarget t in new[] { ai, id, ic })
        {
            var near = new bool[2561, 1393];             // only there can the size say yes
            foreach (KnownDialog d in t.KnownDialogs)
                for (double k = 1; k <= 4; k += 0.25)
                    for (int w = (int)(d.W * k - 4 * k) - 2; w <= d.W * k + 4 * k + 2; w++)
                        for (int h = (int)(d.H * k) - 2; h <= d.H * k + 3; h++) if (w < 2561 && h < 1393) near[w, h] = true;
            for (int w = 500; w <= 2560; w++)
                for (int h = 400; h <= 1392; h++, tried++)
                {
                    if (t.PlacesIn(standard, newDocument, w, h, nothing).Count > 0) wrong = wrong ?? t.Id + " " + w + "x" + h;
                    if (!near[w, h]) continue;
                    foreach (double k in new[] { 1, 1.5, 2 })
                    {
                        var inside = new List<DialogControl> { new DialogControl { Class = pane, Rect = MadeUpDialog.Rect(0, 0, w, h) } };
                        for (int i = 0; i < (t == ai ? 9 : 12); i++)
                            inside.Add(new DialogControl { Class = "Edit", Rect = MadeUpDialog.Scaled(MadeUpDialog.Rect((int)(w / k) - 285 + 110 * (i % 2), 98 + 46 * (i / 2), i == 0 ? 234 : 84, 16), k) });
                        foreach (uint style in new[] { newDocument, newDocument & ~0x40000u, sized })
                            if (t.IsDialogOf(standard, style, w, h, (int)(96 * k), room, inside, c => c.Class == pane)) wrong = wrong ?? t.Id + " " + w + "x" + h + " with the style " + style.ToString("X8");
                    }
                }
        }
        // In Illustrator, a dialog is also taken if it looks like Save for Web, which has a text field at
        // the lower left. So has New Document, for its search. Nobody has seen whether that one grows with
        // the dialog. If it does not, only the system menu keeps the dialog out on a wide display.
        foreach (bool grows in new[] { false, true })
            for (int w = 900; w <= 5120; w += 5)
                for (int h = 500; h <= 2112; h += 4, tried++)
                {
                    var inside = new List<DialogControl> { new DialogControl { Class = pane, Rect = MadeUpDialog.Rect(0, 0, w, h) }, new DialogControl { Class = "Edit", Rect = MadeUpDialog.Rect(72, h - 48, grows ? w - 511 : 553, 16) } };
                    if (ai.IsDialogOf(standard, newDocument, w, h, 96, MadeUpDialog.Rect(0, 0, 5120, 2160), inside, c => c.Class == pane)) wrong = wrong ?? "illustrator " + w + "x" + h + " with its search field" + (grows ? " as wide as it is" : "");
                }
        Check(wrong == null, "New Document is never looked at, neither that of Illustrator nor that of InDesign, at whatever size somebody gives it", wrong ?? Wording.Count(tried, "size", "sizes"));
        wrong = null;
        // Neither is anything else that can be resized: Map Art is known by its text field as well.
        foreach (AdobeTarget t in new[] { ai, id })
            foreach (KnownDialog d in t.KnownDialogs)
                foreach (double k in scalings)
                {
                    int w = (int)Math.Round(d.W * k), h = (int)Math.Round(d.H * k);
                    if (takes(t, sized, w, h, pane, MadeUpDialog.Rect(0, 0, w, h))) wrong = wrong ?? t.Id + " " + w + "x" + h;
                    MadeUpDialog web = MadeUpDialog.SaveForWeb(w, h);
                    if (ai.PlacesIn(standard, sized, w, h, web.ControlsAt(1)).Count > 0) wrong = wrong ?? web.Name + " " + w + "x" + h;
                }
        Check(wrong == null, "nor is any other one that can be resized known by its size, such as Find Font, Export for Screens, or Save for Web", wrong);
        wrong = null;
        // Map Art grows to the right and downward, and its preview with it. Its text field stays where
        // it is, so the size alone never says that the interface has another scaling.
        MadeUpDialog map = MadeUpDialog.MapArt();
        for (int w = 547; w <= 555; w++)
            if (told(ai.PlacesIn(standard, sized, w, 400, map.ControlsAt(1))) != MadeUpDialog.Rect(11, 91, w - 21, 213).ToString()) wrong = wrong ?? w + "x400: " + told(ai.PlacesIn(standard, sized, w, 400, map.ControlsAt(1)));
        for (int w = 556; w <= 1600; w++)
            for (int h = 400; h <= 1200; h++)
                if (ai.PlacesIn(standard, sized, w, h, map.ControlsAt(1)).Count > 0) wrong = wrong ?? w + "x" + h + ": " + told(ai.PlacesIn(standard, sized, w, h, map.ControlsAt(1)));
        Check(wrong == null && told(ai.PlacesIn(standard, sized, 827, 600, new List<DialogControl> { new DialogControl { Class = "Edit", Rect = MadeUpDialog.Rect(495, 20, 126, 23) } })) == MadeUpDialog.Rect(16, 136, 797, 320).ToString(),
              "Map Art is known by its text field as well, at 100 and 150 % as recorded, and at no other size on the way", wrong);
        wrong = null;
        foreach (string inside in new[] { "DUIViewWndClassName", "DirectUIHWND", "Edit", "Button", "ComboBoxEx32", "Static", "" })
            if (takes(ai, fixedSize, 334, 310, inside, MadeUpDialog.Rect(0, 0, 334, 310))) wrong = wrong ?? inside;
        Check(wrong == null && !takes(ai, fixedSize, 334, 310, pane, MadeUpDialog.Rect(0, 0, 334, 200)) && !takes(ai, fixedSize, 334, 310, pane, MadeUpDialog.Rect(10, 0, 334, 310)) &&
              !ai.OwnsDialogClass("OWL.Dock") && !id.OwnsDialogClass("PSFloatC"),
              "nor is one of that size that no such window fills, or any other window", wrong);
        wrong = null;

        // Print in Illustrator has another width now and then. One of its text fields has to be there: at
        // 150 % and 1244 pixels, it is as large as Scatter Brush Options at 200 %.
        MadeUpDialog print = Array.Find(MadeUpDialog.OfIllustrator(), d => d.Name == "Print");
        foreach (double k in scalings)
            for (int wide = (int)(660 * k); wide <= 1400 * k; wide++)
            {
                int high = (int)Math.Round(648 * k);
                bool near = Math.Abs(682 * k - wide) <= 4 * k;
                Func<uint, int, List<DialogControl>, bool> there = (style, h, fields) =>
                    ai.PlacesIn(standard, style, wide, h, fields).Exists(p => p.Same(MadeUpDialog.Scaled(print.Preview, k)));
                if (there(fixedSize, high, print.ControlsAt(k)) != (near || wide > 682 * k) || there(fixedSize, high, nothing) != near ||
                    there(sized, high, print.ControlsAt(k)) || there(fixedSize, high + 2, print.ControlsAt(k))) wrong = wrong ?? wide + "x" + high + " at " + 100 * k + " %";
            }
        Check(wrong == null, "Print in Illustrator is known at whatever width it has, by its height and a text field", wrong);
        wrong = null;

        // What Illustrator has from Photoshop.
        Func<MadeUpDialog, bool> shares = d =>
        {
            List<DialogControl> inside = d.ControlsAt(1);
            inside.Add(new DialogControl { Class = pane, Rect = MadeUpDialog.Rect(0, 0, d.W, d.H) });
            return ai.IsDialogOf(standard, sized, d.W, d.H, 96, room, inside, c => c.Class == pane);
        };
        Check(shares(MadeUpDialog.SaveForWeb()) && shares(MadeUpDialog.SaveForWeb(2504, 1313)) && shares(MadeUpDialog.SaveForWeb(1102, 800)) && !shares(MadeUpDialog.NewDocument()) && !shares(MadeUpDialog.StrokeStyles()) &&
              ai.PlacesIn(standard, sized, 2504, 1313, nothing).Count == 0 && ai.OwnsDialogClass("PSFilter_WindowClass") && ai.OwnsDialogClass("StandardMultiplugin_WindowClass") &&
              ai.HasOnlyViews("PSFilter_WindowClass"), "Save for Web and the effects of Photoshop are told in Illustrator as they are there", null);

        // In Acrobat, by the window that the preview is.
        foreach (var d in MadeUpDialog.OfAcrobat())
            foreach (double k in scalings)
            {
                int dpi = (int)Math.Round(96 * k), previews = 0;
                foreach (var c in d.ControlsAt(k)) if (acro.IsPreview(c, dpi)) previews++;
                if (previews != (d.Name == "Add Header and Footer" ? 2 : 1)) wrong = wrong ?? d.Name + " at " + 100 * k + " %: " + previews;
            }
        Func<string, bool> plain = c => acro.IsPreview(new MadeUpDialog("", 900, 700, false, c).ControlsAt(1)[0], 96);
        // By Acrobat's own layouts, a page to import as a layer has 400x430, and one for printer marks
        // 264x264. The card in Personalize Your Digital ID has 320x180, and the sample of a barcode 185x115.
        Check(wrong == null && plain("Static 10 10 200 200 plain") && !plain("Static 10 10 500 300") && !plain("Static 10 10 140 139 plain") && !plain("Static 10 10 185 115 plain") &&
              !plain("Static 10 10 320 180 plain") && plain("Static 10 10 264 264 plain") && plain("Static 10 10 400 430 plain") &&
              !plain("Button 10 10 400 300 plain") && !plain("GroupBox 0 0 684 654 plain") && acro.KnownDialogs.Length == 0 &&
              Array.TrueForAll(TargetRegistry.All, x => x.HasPreviewWindows == (x == acro)),
              "in Acrobat, the preview is a window, told from a label by its style and from a small picture by its size", wrong);
        wrong = null;

        // What the finder says to such a dialog. Half of these pictures would be a list or a swatch
        // to a search.
        int looks = 0;
        Func<MadeUpDialog, int, double, Picture, bool, PreviewReading> look = (d, theme, k, content, isNew) =>
        {
            Picture p = d.Paint(theme, k, content);
            looks++;
            AdobeTarget t = placesIn(ai, d, p.W, p.H).Count == 0 ? id : ai;
            return PreviewFinder.Find(p.Px, p.W, p.H, d.ControlsAt(k), (int)Math.Round(96 * k), isNew, null, 0, false,
                                      new KnownPreview { Places = placesIn(t, d, p.W, p.H), IsSize = r => t.IsOfAKnownPreview(r, d.ControlsAt(k)) });
        };
        Func<PreviewReading, Native.RECT, Native.RECT, bool> has = (r, at, also) =>
            r.Failure == null && r.Candidates.Count == (also.IsEmpty ? 1 : 2) && r.Candidates[0].Rect.Same(at) && (also.IsEmpty || r.Candidates[1].Rect.Same(also)) &&
            r.Candidates.TrueForAll(c => c.Kind == PreviewKind.Picture && !c.SomethingElse);
        var all = new List<MadeUpDialog>(MadeUpDialog.OfIllustrator());
        all.AddRange(MadeUpDialog.OfInDesign());
        foreach (var d in all)
            foreach (int theme in MadeUpDialog.Themes)
                foreach (double k in new[] { 1, 1.5 })
                {
                    Native.RECT at = MadeUpDialog.Scaled(d.Preview, k), also = MadeUpDialog.Scaled(d.Also, k);
                    foreach (var content in new Dictionary<string, Picture> { { "a blank page", new Picture(at.W, at.H, 0xFFFFFF) }, { "a photo", Picture.Photo(at.W, at.H) },
                                                                              { "a page on gray", Picture.Of(at.W, at.H, (x, y) => Math.Abs(2 * x - at.W) < at.W / 2 ? 0xFFFFFF : Picture.Gray(149)) }, { "a black page", new Picture(at.W, at.H, 0) } })
                        if (!has(look(d, theme, k, content.Value, false), at, also)) wrong = wrong ?? d.Name + " in " + theme + ", " + content.Key;
                    if (look(d, theme, k, null, false).Candidates[0].Kind == PreviewKind.Picture) wrong = wrong ?? d.Name + " in " + theme + ", empty";
                }
        Check(wrong == null, "whatever the preview shows is found in its place, in every interface, and an empty place is not a preview",
              wrong ?? Wording.Count(looks, "dialog", "dialogs"));
        wrong = null;
        foreach (int theme in MadeUpDialog.Themes)
            foreach (var d in new[] { MadeUpDialog.Booklet(false), MadeUpDialog.BookletSummary() })
                if (!look(d, theme, 1, null, false).Candidates.TrueForAll(c => c.Kind != PreviewKind.Picture)) wrong = wrong ?? theme.ToString(CultureInfo.InvariantCulture);
        Check(wrong == null, "nor are the text fields and the text that are there on other pages of a dialog", wrong);
        wrong = null;

        // Nothing but the edges, the text fields, and that place has to be in the picture.
        foreach (var d in all)
        {
            Picture whole = d.Paint(83, 1, new Picture(d.Preview.W, d.Preview.H, 0xFFFFFF)), part = new Picture(d.W, d.H, 0);
            var places = PreviewFinder.PlacesOfProof(d.ControlsAt(1), d.W, d.H, 96);
            const int around = PreviewFinder.Around;
            var known = new List<Native.RECT> { d.Preview };
            if (!d.Also.IsEmpty) known.Add(d.Also);
            foreach (Native.RECT p in known) places.Add(MadeUpDialog.Rect(p.Left - around, p.Top - around, p.W + 2 * around, p.H + 2 * around));
            foreach (Native.RECT r in places)
                for (int y = Math.Max(0, r.Top); y < Math.Min(d.H, r.Bottom); y++)
                    for (int x = Math.Max(0, r.Left); x < Math.Min(d.W, r.Right); x++) part.Px[y * d.W + x] = whole.Px[y * d.W + x];
            PreviewReading read = PreviewFinder.Find(part.Px, d.W, d.H, d.ControlsAt(1), 96, true, null, 0, false, new KnownPreview { Places = known, IsSize = r => true });
            if (!has(read, d.Preview, d.Also)) wrong = wrong ?? d.Name + ": " + (read.Failure ?? "not found");
        }
        Check(wrong == null, "and it takes nothing of the dialog but its edges, its text fields, and that place with a few pixels around it", wrong);
        wrong = null;

        // Without a text field, the edges have to prove that the dialog has drawn itself.
        MadeUpDialog bare = MadeUpDialog.FreeDistort();
        Func<Picture, PreviewReading> asNew = p => PreviewFinder.Find(p.Px, p.W, p.H, new List<DialogControl>(), 96, true, null, 0, false,
                                                                      new KnownPreview { Places = new[] { bare.Preview }, IsSize = r => ai.IsOfAKnownPreview(r, nothing) });
        Picture under = bare.Paint(83, 1, Picture.Manga(bare.Preview.W, bare.Preview.H));
        under.Fill(bare.W - 5, 40, 5, 200, 0xFFFFFF);
        bool grays = true;
        foreach (int theme in MadeUpDialog.Themes) grays &= asNew(bare.Paint(theme, 1, Picture.Manga(bare.Preview.W, bare.Preview.H))).Failure == null;
        Check(grays && asNew(under).Failure != null && asNew(bare.Paint(120, 1, null)).Failure != null && asNew(new Picture(bare.W, bare.H, 0xFFFFFF)).Failure != null &&
              asNew(Picture.Photo(bare.W, bare.H)).Failure != null,
              "a new dialog without a text field has to have one of the grays of the interface along all of its edges", null);

        // Another dialog of the same size.
        foreach (int theme in MadeUpDialog.Themes)
            foreach (var d in MadeUpDialog.OfAKnownSizeByChance())
            {
                PreviewReading read = look(d, theme, 1, null, true);
                var covers = new DialogCovers(false, 1000);
                covers.Resize(d.W, d.H, 1000);
                AdobeTarget t = placesIn(ai, d, d.W, d.H).Count == 0 ? id : ai;
                covers.Layout("one", d.ControlsAt(1), placesIn(t, d, d.W, d.H), 1000);
                int before = covers.Covers.Count;
                covers.Take(read, 1100);
                covers.Take(read, 1100 + DialogCovers.SoonMs);
                if (!read.Candidates[0].SomethingElse || before != 1 || covers.Covers.Count != 0) wrong = wrong ?? d.Name + " in " + theme + ": " + (read.Failure ?? read.Candidates[0].Kind + ", " + read.Candidates[0].Numbers);
            }
        Check(wrong == null, "a known size with a list, text fields, a field of colors, or a few words in that place is let go with the second look", wrong);
        wrong = null;

        // The same when a preview has been there for a while: another page of the dialog, which is
        // drawn by the same windows, so that nothing but the picture says so.
        foreach (int theme in MadeUpDialog.Themes)
            foreach (var turned in new[] { new { From = MadeUpDialog.Booklet(), To = MadeUpDialog.BookletSummary() }, new { From = MadeUpDialog.PlacePdf(), To = MadeUpDialog.OfAKnownSizeByChance()[0] },
                                           new { From = MadeUpDialog.FreeDistort(), To = MadeUpDialog.OfAKnownSizeByChance()[2] }, new { From = MadeUpDialog.FreeDistort(), To = MadeUpDialog.OfAKnownSizeByChance()[3] } })
            {
                Native.RECT at = turned.From.Preview;
                PreviewReading before = look(turned.From, theme, 1, Picture.Manga(at.W, at.H), false), after = look(turned.To, theme, 1, null, false);
                var covers = new DialogCovers(false, 0);
                covers.Resize(turned.From.W, turned.From.H, 0);
                covers.Layout("one", new List<DialogControl>(), new List<Native.RECT> { at }, 0);
                foreach (int t in new[] { 100, 130, 530, 930, 1330, 1730, 5000 }) covers.Take(before, t);
                bool there = covers.Covers.Count == 1 && covers.Covers[0].Rect.Same(at);
                int gone = 6000;
                while (covers.Covers.Count > 0 && gone < 12000) { covers.Take(after, gone); if (covers.Covers.Count > 0) gone += Math.Max(DialogCovers.SoonMs, covers.Pause(gone, 2)); }
                if (!there || gone > 6500) wrong = (wrong == null ? "" : wrong + "; ") + turned.To.Name + " in " + theme + ": " + (there ? (gone - 6000) + " ms" : "not covered before") + ", " + after.Candidates[0].Kind + ", " + after.Candidates[0].Inside + " % inside";
            }
        Check(wrong == null, "what comes into a known place later on, with another page of the dialog, is let go within half a second of the first look", wrong);
        wrong = null;

        // A preview that is erased before it is drawn anew leaves nothing in its place, not even its
        // outline. That is no other page, and the cover stays for as long as an empty place is waited for.
        foreach (int theme in MadeUpDialog.Themes)
            foreach (var erased in new[] { MadeUpDialog.PlacePdf(), MadeUpDialog.FreeDistort() })
                foreach (int ms in new[] { 600, 1000, 1400 })
                    for (int begins = 0; begins < 400; begins += 80)
                    {
                        Native.RECT at = erased.Preview;
                        Picture gone = erased.Paint(theme, 1, null);
                        gone.Fill(at.Left - 4, at.Top - 4, at.W + 8, at.H + 8, Picture.Gray(theme));
                        AdobeTarget owner = erased.Name == "Free Distort" ? ai : id;
                        PreviewReading drawn = look(erased, theme, 1, Picture.Manga(at.W, at.H), false),
                                       empty = PreviewFinder.Find(gone.Px, gone.W, gone.H, erased.ControlsAt(1), 96, false, null, 0, false, new KnownPreview { Places = placesIn(owner, erased, erased.W, erased.H), IsSize = x => owner.IsOfAKnownPreview(x, erased.ControlsAt(1)) });
                        var covers = new DialogCovers(false, 0);
                        covers.Resize(erased.W, erased.H, 0);
                        covers.Layout("one", new List<DialogControl>(), new List<Native.RECT> { at }, 0);
                        int t = 100, fewest = 9;
                        while (t < 5000) { covers.Take(drawn, t); t += Math.Max(DialogCovers.SoonMs, covers.Pause(t, 2)); }
                        for (int from = t + begins; t < from + ms + 1500; t += Math.Max(DialogCovers.SoonMs, covers.Pause(t, 2)))
                        {
                            covers.Take(t >= from && t < from + ms ? empty : drawn, t);
                            fewest = Math.Min(fewest, covers.Covers.Count);
                        }
                        if (fewest != 1) wrong = wrong ?? erased.Name + " in " + theme + ", empty for " + ms + " ms";
                    }
        Check(wrong == null, "a known place that is empty for up to 1.4 s, as while a preview is drawn anew, keeps its cover", wrong);
        wrong = null;

        // Two in one dialog, each judged by itself: Illustrator leaves out the second one while the dialog
        // is disabled. Without the first one, it is another dialog, whatever is in the other place.
        MadeUpDialog brush = MadeUpDialog.Calligraphic();
        foreach (int theme in MadeUpDialog.Themes)
        {
            Picture both = brush.Paint(theme, 1, new Picture(brush.Preview.W, brush.Preview.H, 0xFFFFFF)), none = brush.Paint(theme, 1, null), late = brush.Paint(theme, 1, new Picture(brush.Preview.W, brush.Preview.H, 0xFFFFFF));
            late.Fill(brush.Also.Left, brush.Also.Top, brush.Also.W, brush.Also.H, Picture.Gray(theme));
            none.Fill(brush.Preview.Left - 4, brush.Preview.Top - 4, brush.Preview.W + 8, brush.Preview.H + 8, Picture.Gray(theme));
            var covers = new DialogCovers(false, 0);
            covers.Resize(brush.W, brush.H, 0);
            covers.Layout("one", brush.ControlsAt(1), placesIn(ai, brush, brush.W, brush.H), 0);
            string course = covers.Covers.Count.ToString(CultureInfo.InvariantCulture);
            int now = 0;
            foreach (Picture p in new[] { both, late, both, none })
            {
                PreviewReading r = PreviewFinder.Find((int[])p.Px.Clone(), p.W, p.H, brush.ControlsAt(1), 96, false, null, 0, false,
                                                      new KnownPreview { Places = placesIn(ai, brush, brush.W, brush.H), IsSize = x => ai.IsOfAKnownPreview(x, brush.ControlsAt(1)) });
                for (int i = 0; i < 7; i++) covers.Take(r, now += DialogCovers.LaterMs);
                course += " " + covers.Covers.Count + (covers.Covers.Count == 1 && covers.Covers[0].Rect.Same(brush.Preview) ? "a" : "");
            }
            if (course != "2 2 1a 2 0") wrong = wrong ?? theme + ": " + course;
        }
        Check(wrong == null && !ai.IsOfAKnownPreview(brush.Also, nothing), "the brush tip beside the strokes is covered as well, stays by itself, and is nothing to search for", wrong);
        wrong = null;

        // Another language: the dialog has another size, and the preview its own one. The scroll bar of
        // Print Booklet comes along with that.
        int found = 0, tries = 0;
        foreach (var d in all)
            foreach (int theme in MadeUpDialog.Themes)
                foreach (int wider in new[] { 24, 70 })
                {
                    if (d.Resizable) continue;
                    double k = wider == 70 && d.H < 600 ? 1.5 : 1;
                    MadeUpDialog other = d.InAnotherLanguage(wider, wider / 2);
                    AdobeTarget t = Array.Exists(ai.KnownDialogs, x => x.H == d.H && x.Preview.Same(d.Preview)) ? ai : id;
                    Native.RECT at = MadeUpDialog.Scaled(other.Preview, k), allowed = at;
                    allowed.Bottom += d.Bar > 0 ? (int)(13 * k) : 0;
                    var misses = new List<string>();
                    foreach (Picture content in new[] { Picture.Manga(at.W, at.H), new Picture(at.W, at.H, 0xFFFFFF), Picture.Photo(at.W, at.H) })
                    {
                        Picture p = other.Paint(theme, k, content);
                        PreviewReading read = PreviewFinder.Find(p.Px, p.W, p.H, other.ControlsAt(k), (int)(96 * k), true, null, 0, false,
                                                                 new KnownPreview { Places = placesIn(t, other, p.W, p.H), IsSize = r => t.IsOfAKnownPreview(r, other.ControlsAt(k)) });
                        List<PreviewCandidate> pictures = read.Candidates.FindAll(c => c.Kind == PreviewKind.Picture);
                        tries++;
                        if (pictures.Exists(c => !TargetRegistry.Inside(c.Rect, allowed, 2))) wrong = wrong ?? d.Name + " in " + theme + ": " + pictures[0].Rect;
                        if (pictures.Count == 1 && TargetRegistry.Inside(at, pictures[0].Rect, 2)) found++;
                        else misses.Add(read.Failure ?? (read.Candidates.Count == 0 ? "nothing" : read.Candidates[0].Kind + " " + read.Candidates[0].Rect));
                    }
                    if (misses.Count == 3) wrong = wrong ?? d.Name + " in " + theme + " at " + 100 * k + " %: " + misses[0];
                }
        Check(wrong == null && found * 10 >= tries * 9, "in a dialog that is wider, as in another language, the preview is found by its own size, and nothing else is", wrong ?? found + " of " + tries);
        wrong = null;

        // At which scaling a size counts. All of these were recorded, or are a recorded box at another scaling.
        foreach (var x in new[] {
            new { T = ai, Size = "130x130", Field = 16, Known = true, What = "Scatter Brush Options" }, new { T = ai, Size = "193x193", Field = 23, Known = true, What = "the same at 150 %" },
            new { T = ai, Size = "130x130", Field = 40, Known = false, What = "the angles of Smart Guides at 250 %" }, new { T = ai, Size = "195x195", Field = 60, Known = false, What = "the same at 375 %" },
            new { T = id, Size = "130x130", Field = 32, Known = false, What = "a grid for transparency at 200 %" }, new { T = id, Size = "195x195", Field = 48, Known = false, What = "the same at 300 %" },
            new { T = ai, Size = "98x123", Field = 123, Known = true, What = "Photoshop Import Options, whose text field has several lines" }, new { T = ai, Size = "147x184", Field = 184, Known = true, What = "the same at 150 %" },
            new { T = ai, Size = "304x210", Field = 0, Known = true, What = "Free Distort, without a text field" }, new { T = ai, Size = "456x315", Field = 0, Known = true, What = "the same at 150 %" },
            new { T = id, Size = "558x343", Field = 0, Known = true, What = "Print Booklet with its scroll bar" }, new { T = id, Size = "558x330", Field = 0, Known = true, What = "the same without it" },
            new { T = id, Size = "837x515", Field = 0, Known = true, What = "the same at 150 %" }, new { T = id, Size = "277x310", Field = 0, Known = false, What = "the list in Stroke Styles" } })
        {
            var inside = new List<DialogControl>();
            if (x.Field > 0) foreach (int more in new[] { 200, 0, 1 }) inside.Add(new DialogControl { Class = "Edit", Rect = MadeUpDialog.Rect(300, 40, 80, x.Field + more) });
            string[] f = x.Size.Split('x');
            if (x.T.IsOfAKnownPreview(MadeUpDialog.Rect(20, 30, int.Parse(f[0]), int.Parse(f[1])), inside) != x.Known) wrong = wrong ?? x.What + ": " + x.Size;
        }
        Check(wrong == null, "a size counts only at the scaling that the text fields of the dialog have, where it has any", wrong);
        wrong = null;
        string taken = "", kinds = "";
        foreach (int theme in MadeUpDialog.Themes)
        {
            Picture p = MadeUpDialog.StrokeStyles().Paint(theme, 1, null);
            Func<KnownPreview, PreviewReading> read = known => PreviewFinder.Find(p.Px, p.W, p.H, new List<DialogControl>(), 96, false, null, 0, false, known);
            if (Dims(read(default(KnownPreview)))) taken += " " + theme;
            foreach (var c in read(default(KnownPreview)).Candidates) kinds += "; " + theme + ": " + c.Kind + " " + c.Rect + ", " + c.Numbers;
            if (Dims(read(new KnownPreview { IsSize = r => id.IsOfAKnownPreview(r, nothing) }))) wrong = wrong ?? theme.ToString(CultureInfo.InvariantCulture);
        }
        Check(wrong == null && taken != "", "the list in Stroke Styles, which is a picture to a mere search, has no such size", wrong ?? "a search takes it for one in" + (taken == "" ? " no interface" + kinds : taken));
    }

    // ----------------------------------------------------- the Navigator

    /// <summary>
    /// Which panel of Photoshop and of Illustrator is the Navigator, and where the page ends in it:
    /// on numbers, as recorded from outside. Audit.exe has windows of that kind.
    /// </summary>
    static void TellingTheNavigator()
    {
        Console.WriteLine("  The Navigator panel");
        Console.WriteLine("  -------------------");

        NavigatorLayout layout = TargetRegistry.ById("photoshop").Navigator;
        // The size of the view, and each control as class, x, y, width, and height.
        Func<int, int, string, double, int> strip = (w, h, controls, k) =>
        {
            var list = new List<DialogControl>();
            foreach (string c in controls.Split(';'))
            {
                if (c.Trim() == "") continue;
                string[] f = c.Trim().Split(' ');
                list.Add(new DialogControl { Class = f[0], Rect = MadeUpDialog.Scaled(MadeUpDialog.Rect(int.Parse(f[1]), int.Parse(f[2]), int.Parse(f[3]), int.Parse(f[4])), k) });
            }
            return NavigatorPanel.Strip((int)Math.Round(w * k), (int)Math.Round(h * k), list, 96, layout);
        };
        Check(strip(378, 492, "Edit 2 474 52 12", 1) == 25, "in the Navigator of Photoshop 2027, the page ends at the line over the zoom field",
              "378x" + (492 - strip(378, 492, "Edit 2 474 52 12", 1)) + " of 378x492");
        Check(strip(378, 500, "Edit 2 482 52 12", 1) == 25, "and in that of 2026",
              "378x" + (500 - strip(378, 500, "Edit 2 482 52 12", 1)) + " of 378x500");

        string wrong = null;
        foreach (string panel in new[] {
            "Layers 378x399: ScrollBar 362 89 16 285; Edit 183 67 32 12; Edit 183 39 32 12; ComboBox 3 35 131 23; ComboBox 3 7 88 23",
            "Styles 378x492: ScrollBar 362 66 16 400; Edit 24 12 345 15",
            "Swatches 378x500: ScrollBar 362 110 16 364; Edit 22 56 199 12; Edit 129 10 52 12",
            "Channels 378x391: ScrollBar 362 4 16 362",
            "History 206x95: ",
            "Paths 215x189: Edit 138 93 51 12; Edit 31 93 51 12; Edit 31 67 51 12; Edit 138 46 51 12; Edit 31 46 51 12",
            "Timeline 1466x126: ScrollBar 423 106 1027 20; Button 653 59 138 24" })
        {
            string[] f = panel.Split(new[] { ' ', 'x', ':' }, 4);
            if (strip(int.Parse(f[1]), int.Parse(f[2]), f[3], 1) != 0) wrong = wrong ?? f[0];
        }
        Check(wrong == null, "seven other panels are not taken for it", wrong);

        // One condition out at a time.
        foreach (string panel in new[] {
            "nothing in it: ", "a second control beside the field: Edit 2 474 52 12; Button 330 474 20 12", "something else in the corner: ComboBox 2 474 52 12",
            "the field farther to the right: Edit 40 474 52 12", "the field higher up: Edit 2 440 52 12", "the field at the top: Edit 2 6 52 12",
            "a field as wide as the panel: Edit 2 474 374 12", "a field for one figure: Edit 2 474 20 12", "a field for several lines: Edit 2 400 200 86",
            "a field that reaches out of it: Edit 2 484 52 12", "a field that begins outside: Edit -4 474 52 12", "a flat line: Edit 2 482 28 5" })
        {
            string[] f = panel.Split(':');
            if (strip(378, 492, f[1], 1) != 0) wrong = wrong ?? f[0];
        }
        Check(wrong == null, "nor is one with " + (wrong ?? "anything else in it, or with the field anywhere else"), null);
        Check(strip(378, 24, "Edit 2 6 52 12", 1) == 0, "nor one so low that there is no page over the field", null);
        Check(strip(378, 492, "Edit 2 474 52 12; Edit 2 10474 52 12; ScrollBar 362 4 0 400", 1) == 25,
              "a control that Photoshop has parked elsewhere, or that is empty, does not matter", null);

        // Photoshop can scale its interface by itself, so the field is the measure.
        foreach (double k in new[] { 1.25, 1.5, 2 })
        {
            int page = (int)Math.Round(492 * k) - strip(378, 492, "Edit 2 474 52 12", k), want = (int)Math.Round(467 * k);
            if (Math.Abs(page - want) > 1) wrong = k * 100 + " %: " + page + ", not " + want;
        }
        Check(wrong == null, "at 125, 150, and 200 %, the page ends in proportion", wrong);

        // Illustrator. Its field is in two more windows, and one button is to the left of it.
        const string box = "DroverLord";
        layout = TargetRegistry.ById("illustrator").Navigator;
        Func<string, string> nested = f => f.Replace("Edit", box) + "; " + f.Replace("Edit", box) + "; " + f;
        int hundred = strip(240, 132, nested("Edit 31 115 47 14").Replace(box, "DroverLord-Window-Class"), 1);
        Check(hundred == 0, "precondition: what the field is in only counts for nothing by its exact class", null);
        Func<int, int, int[], int> of = (w, h, f) =>
        {
            var at = MadeUpDialog.Rect(f[0], f[1], f[2], f[3]);
            var list = new List<DialogControl> { new DialogControl { Class = "DroverLord - Window Class", Rect = at }, new DialogControl { Class = "DroverLord - Window Class", Rect = at },
                                                 new DialogControl { Class = "Edit", Rect = at } };
            return NavigatorPanel.Strip(w, h, list, 96, layout);
        };
        Check(of(240, 132, new[] { 31, 115, 47, 14 }) == 26 && Math.Abs(of(360, 198, new[] { 47, 173, 70, 20 }) - 39) <= 1,
              "in the Navigator of Illustrator 2026, the page ends at the line over the zoom field, also with its interface at 150 %",
              "240x" + (132 - of(240, 132, new[] { 31, 115, 47, 14 })) + " of 240x132, and 360x" + (198 - of(360, 198, new[] { 47, 173, 70, 20 })) + " of 360x198");
        foreach (string panel in new[] {
            "3D and Materials 241x927: Edit 169 478 43 14; Edit 149 426 43 14; Edit 149 396 43 14; Edit 149 366 43 14", "Actions 240x125: ", "Align 240x175: Edit 81 150 34 14",
            "Asset Export 332x949: Edit 86 778 128 15; Edit 15 778 42 16", "CSS Properties 240x210: Edit 9 126 223 64", "Gradient 240x361: Edit 89 339 47 14; Edit 89 313 47 14; Edit 92 191 47 14; Edit 92 165 47 14",
            "Image Trace 277x358: Edit 227 161 32 14", "Layers 332x949: Edit 38 13 245 16", "Magic Wand 230x143: Edit 161 101 41 14; Edit 161 68 41 14; Edit 161 42 41 14; Edit 161 9 41 14",
            "SVG Interactivity 240x177: Edit 60 35 172 14", "Transparency 230x150: Edit 145 9 47 14", "Tabs 430x73: Edit 338 9 14 14; Edit 226 9 59 14; Edit 134 9 46 14",
            "Paragraph 230x193: Edit 162 144 60 14; Edit 46 144 60 14; Edit 46 111 60 14; Edit 162 85 60 14; Edit 46 85 60 14",
            "one of Photoshop 240x132: Edit 2 114 52 12", "the field farther to the right 240x132: Edit 60 115 47 14", "at the left edge 240x132: Edit 0 115 47 14", "higher up 240x132: Edit 31 90 47 14" })
        {
            int colon = panel.IndexOf(':'), space = panel.LastIndexOf(' ', colon);
            string[] f = panel.Substring(space + 1, colon - space - 1).Split('x');
            if (strip(int.Parse(f[0]), int.Parse(f[1]), panel.Substring(colon + 1), 1) != 0) wrong = wrong ?? panel.Substring(0, space);
        }
        Check(wrong == null, "no other panel with a text field is taken for it, nor is one with the field elsewhere", wrong);
        layout = TargetRegistry.ById("photoshop").Navigator;
        Check(of(240, 132, new[] { 31, 115, 47, 14 }) == 0 && TargetRegistry.ById("indesign").Navigator == null && TargetRegistry.ById("acrobat").Navigator == null,
              "and it is told in each product by its own measures, and not at all in the others", null);
    }

    // ------------------------------------------------- previews in dialogs

    static readonly int[] DarkThemes = { 50, 83 }, LightThemes = { 184, 240 };

    /// <summary>
    /// The finder on dialogs that are painted here, in Photoshop's four interface
    /// colors and at three scalings. It has to give the preview to the pixel, and
    /// nothing else. MadeUpDialogs.cs says what of them is recorded and what is
    /// invented.
    /// </summary>
    static void FindingPreviews()
    {
        Console.WriteLine("  Finding the preview in a dialog");
        Console.WriteLine("  ------------------------------------------------------------------");

        foreach (var make in new Func<MadeUpDialog>[] { MadeUpDialog.ImageSize, MadeUpDialog.Blur })
        {
            Find("a manga page", make(), (w, h, theme) => Picture.Manga(w, h), true);
            Find("a blank white page", make(), (w, h, theme) => Picture.Blank(w, h), true);
            Find("night with a small light patch", make(), (w, h, theme) => Picture.Night(w, h, 0.08), true);
            Find("a photo", make(), (w, h, theme) => Picture.Photo(w, h), true);
            Find("a colorful picture after a strong blur", make(), (w, h, theme) => Picture.Blurred(w, h), true);
            Find("a photo with the dialog's own color along its edges", make(),
                 (w, h, theme) => Picture.WallAtTheEdge(w, h, Picture.Gray(theme)), true);
            Find("a figure on a transparent layer", make(), (w, h, theme) => Picture.FigureOnTransparent(w, h, 12), true, DarkThemes);
            Find("a page in one light tone", make(), (w, h, theme) => new Picture(w, h, Picture.Gray(190)), true, DarkThemes);
            Find("a page with lines of the dialog's own color through it", make(),
                 (w, h, theme) => Picture.BordersInTheDialogsColor(w, h, Picture.Gray(theme)), true);

            Find("night with a tiny light patch", make(), (w, h, theme) => Picture.Night(w, h, 0.005), false, says: "Dark");
            Find("nothing but black, as where the graphics card draws", make(), (w, h, theme) => new Picture(w, h, 0), false, says: "Black");
        }
        // Two whose only windows are text fields, each in a box of its own.
        var palette = new List<int>();
        for (int i = 0; i < 256; i++) palette.Add(Picture.Gray(i));
        var mixed = new List<int>();
        for (int i = 0; i < 256; i++) mixed.Add(Picture.RareColor(i));
        foreach (var table in new[] { palette, mixed, mixed.GetRange(0, 64), mixed.GetRange(0, 200) })
            Find("a manga page, and a table of " + table.Count + (table == palette ? " grays" : " colors"), MadeUpDialog.SaveForWeb(1119, 842, table),
                 (w, h, theme) => Picture.Manga(w, h), true, where: MadeUpDialog.Rect(49, 43, 728, 664), about: 2);
        // With the interface at another scaling than the monitor, which Photoshop has a setting for.
        string wrong = null;
        int tables = 0;
        foreach (int theme in MadeUpDialog.Themes)
            foreach (var table in new[] { palette, mixed, mixed.GetRange(0, 64) })
                foreach (double k in new[] { 1, 1.25, 1.5, 2 })
                {
                    MadeUpDialog save = MadeUpDialog.SaveForWeb(1119, 842, table);
                    Native.RECT where = MadeUpDialog.Scaled(MadeUpDialog.Rect(49, 43, 728, 664), k);
                    Native.RECT box = MadeUpDialog.Scaled(save.Preview, k);
                    Picture p = save.Paint(theme, k, Picture.Manga(box.W, box.H));
                    foreach (int dpi in new[] { 96, 120, 144, 168, 192 })
                    {
                        PreviewReading found = PreviewFinder.Find(p.Px, p.W, p.H, save.ControlsAt(k), dpi, false);
                        List<PreviewCandidate> dims = found.Candidates.FindAll(c => c.Kind == PreviewKind.Picture);
                        tables++;
                        if (dims.Count != 1 || !TargetRegistry.Inside(dims[0].Rect, where, (int)(4 * k)) || !TargetRegistry.Inside(where, dims[0].Rect, (int)(4 * k)))
                            wrong = wrong ?? table.Count + " colors, theme " + theme + ", the interface at " + k * 100 + " % and the monitor at " + dpi * 100 / 96 + " %: " + Saw(found);
                    }
                }
        Check(wrong == null, "Save for Web: the picture is found and the table is not dimmed, at any two scalings", wrong ?? tables + " times");
        // With a last row that is nearly full, or just begun, fewer of the lines cross all of it.
        for (int n = 55; n <= 63; n++)
            Find("a manga page, and a table of " + n + " colors", MadeUpDialog.SaveForWeb(1119, 842, mixed.GetRange(0, n)),
                 (w, h, theme) => Picture.Manga(w, h), true, DarkThemes, where: MadeUpDialog.Rect(49, 43, 728, 664), about: 2);
        Find("a photo", MadeUpDialog.SaveForWeb(1119, 842, mixed), (w, h, theme) => Picture.Photo(w, h), true, where: MadeUpDialog.Rect(49, 43, 728, 664), about: 2);
        // Made smaller, less than half of the places around its fields and along its edges have the
        // background color.
        foreach (int[] export in new[] { new[] { 1200, 860 }, new[] { 960, 720 }, new[] { 860, 610 } })
            Find("a page that fills most of the dark area, at " + export[0] + "x" + export[1], MadeUpDialog.ExportAs(export[0], export[1]),
                 (w, h, theme) => Picture.OnADarkArea(w, h, 0.95), true, where: MadeUpDialog.Rect(320, 38, export[0] - 640, export[1] - 46), about: 2);
        // Of the 30 controls that Windows calls visible in this one, 18 can be seen.
        Find("a manga page", MadeUpDialog.ColorRange(), (w, h, theme) => Picture.Manga(w, h), true, says: "Frame Picture");
        Find("a photo", MadeUpDialog.OnAPanel(), (w, h, theme) => Picture.Photo(w, h), true);

        // The older filters and the Filter Gallery show the picture in a view with two scroll
        // bars. Such a view is dimmed whole, in every theme, whatever is in it.
        foreach (var make in new Func<MadeUpDialog>[] { MadeUpDialog.Crystallize, MadeUpDialog.PolarCoordinates, () => MadeUpDialog.FilterGallery() })
        {
            string says = make().Name == "Crystallize" ? "" : make().Name == "Polar Coordinates" ? " Frame" : " List List Frame";
            Find("a small page of line art on its pasteboard", make(), (w, h, theme) =>
            {
                var p = new Picture(w, h, Picture.Gray(theme - 6));
                p.Fill(w / 4, h / 10, w / 2, h * 4 / 5, 0xFFFFFF);
                p.Outline(w / 4 + 9, h / 10 + 9, w / 2 - 18, h * 4 / 5 - 18, 0);
                return p;
            }, true, says: "Picture" + says);
        }
        Find("line art on white", MadeUpDialog.Crystallize(), (w, h, theme) =>
        {
            Picture p = Picture.Blank(w, h);
            p.Ellipse(w * 0.5, h * 0.5, w * 0.3, h * 0.4, 2, 0);
            return p;
        }, true, says: "Picture");
        Find("a page with lines of the dialog's own color through it", MadeUpDialog.Crystallize(),
             (w, h, theme) => Picture.BordersInTheDialogsColor(w, h, Picture.Gray(theme)), true);
        Find("night with a tiny light patch", MadeUpDialog.Crystallize(), (w, h, theme) => Picture.Night(w, h, 0.005), false, says: "Dark");
        Find("nothing but black, as where the graphics card draws", MadeUpDialog.Crystallize(), (w, h, theme) => new Picture(w, h, 0), false, says: "Black");

        Find(null, MadeUpDialog.LayerStyle(), null, false, says: "List Flat Flat");
        for (int plane = 0; plane < 4; plane++) Find(null, MadeUpDialog.ColorPicker(plane), null, false, says: "Picker Flat");
        // With any color but a pure one chosen, by its saturation, brightness, or
        // lightness, and on a monitor that shows more colors than most.
        foreach (double value in new[] { 0.2, 0.5, 0.9 }) Find(null, MadeUpDialog.ColorPicker(1, value), null, false, says: "Picker Flat");
        Find(null, MadeUpDialog.ColorPicker(1, 0.5, true), null, false, says: "Picker Flat");
        Find(null, MadeUpDialog.ColorPicker(2, 0.6, true), null, false, says: "Picker Flat");
        Find(null, MadeUpDialog.ColorPicker(4, 0.6), null, false, says: "Picker Flat");
        Find(null, MadeUpDialog.ColorPicker(4, 0.8, true), null, false, says: "Picker Flat");
        // The newer one, as it opens, and as narrow, as wide, and as high as somebody may
        // have made it.
        for (int plane = 0; plane < 5; plane++) Find(null, MadeUpDialog.NewerColorPicker(249, 249, plane, 0.6), null, false, says: "Picker Flat");
        foreach (var field in new[] { new[] { 164, 249 }, new[] { 640, 330 }, new[] { 300, 700 } })
            Find(null, MadeUpDialog.NewerColorPicker(field[0], field[1], 4, 0.6), null, false, says: "Picker Flat");
        Find(null, MadeUpDialog.Swatches(), null, false, says: "Flat Color Dark");
        Find(null, MadeUpDialog.PaleColors(), null, false, says: "Flat");
        Find(null, MadeUpDialog.ColorTable(true, false), null, false, says: "Table");
        Find(null, MadeUpDialog.ColorTable(true, true), null, false, says: "Table");
        Find(null, MadeUpDialog.ColorTable(false, true), null, false, says: "Table");
        Find(null, MadeUpDialog.Inks(), null, false, says: "Table");
        Find(null, MadeUpDialog.Thumbnails(), null, false, says: "List");
        foreach (int rows in new[] { 0, 1, 12 }) Find(null, MadeUpDialog.ShortList(rows), null, false, says: "Dark");
        Find(null, MadeUpDialog.HueBars(), null, false, says: "Flat");
        Find(null, MadeUpDialog.Card(), null, false, says: "Panel");
        foreach (Histogram of in new[] { Histogram.OfAPhoto, Histogram.WithGaps, Histogram.OfNothing })
        {
            Find(null, MadeUpDialog.Curves(of), null, false);
            Find(null, MadeUpDialog.Levels(of), null, false, says: of == Histogram.OfNothing ? "Dark" : "Graph");
        }
        Find(null, MadeUpDialog.Threshold(Histogram.OfAPage), null, false, says: "Flat");
        // Photoshop 2026 looks another way there, and is looked at. With the histogram of a photo and
        // a fine grid, the graph in Curves has as much detail as a picture.
        foreach (Histogram of in new[] { Histogram.OfAPhoto, Histogram.WithGaps })
        {
            foreach (int grid in new[] { 4, 10 })
                foreach (bool bent in new[] { false, true }) Graph(MadeUpDialog.CurvesOf2026(of, grid, bent), "Graph");
            Graph(MadeUpDialog.LevelsOf2026(of), null);
            Graph(MadeUpDialog.ThresholdOf2026(of), null);
        }
        Find(null, MadeUpDialog.CanvasSize(), null, false, says: "Flat");
        Find(null, MadeUpDialog.Groups(), null, false, says: "Frame Frame");
        Find(null, MadeUpDialog.OnlyControls(), null, false, says: "");
        Find(null, MadeUpDialog.Progress(), null, false, says: "");

        // What an application may draw against or around the preview.
        MadeUpDialog size = MadeUpDialog.ImageSize();
        Find("a manga page, with a line around it, a focus ring, and a label touching it", size,
             (w, h, theme) => Picture.Manga(w, h), true, null, (p, theme, k) =>
             {
                 int line = Picture.Gray(theme < 128 ? theme + 30 : theme - 40), r = (int)(10 * k), one = (int)k;
                 p.Fill(4, 4, one, p.H - 8, line); p.Fill(4, 4, p.W / 2, one, line); p.Fill(4, r * 3, r - 4, one, line);
                 p.Fill((int)(311 * k) + 1, (int)(60 * k), (int)(5 * k), (int)(120 * k), 0x3080F0);
             });
        Find("a manga page, on a gray that is not the same everywhere", size, (w, h, theme) => Picture.Manga(w, h), true, null,
             (p, theme, k) =>
             {
                 for (int i = p.Px.Length / 2; i < p.Px.Length; i++) if (p.Px[i] == Picture.Gray(theme)) p.Px[i] = Picture.Gray(theme + 2);
             });
        Find("a manga page", MadeUpDialog.Numbers(), (w, h, theme) => Picture.Manga(w, h), true);

        // A black page is dimmed whole. What is bright on it can be a solid rectangle as
        // well, and beside it, there can be more.
        Find("a page with wide black margins", size, (w, h, theme) => Picture.BlackMargins(w, h), true, DarkThemes);
        Find("a night scene with speech balloons and a caption", MadeUpDialog.LargePreview(), (w, h, theme) => Picture.NightScene(w, h),
             true, DarkThemes);
        Find("one with a balloon and a caption that is brighter than that", MadeUpDialog.LargePreview(),
             (w, h, theme) => Picture.NightScene(w, h, false), true, DarkThemes);
        Find("panels as wide as the page", size, (w, h, theme) => Picture.WidePanels(w, h), true, DarkThemes);
        Find("color art without shading, on white paper", size, (w, h, theme) => Picture.FlatArt(w, h), true, DarkThemes);
        Find("an empty transparent layer", size, (w, h, theme) => Picture.Transparent(w, h, w / 37), true, DarkThemes);

        // A small document: the page is in the middle of the box, on another gray.
        Native.RECT inner = MadeUpDialog.Rect(100, 90, 120, 170);
        Find("a small page on a pasteboard of its own", size, (w, h, theme) => new Picture(w, h, Picture.Gray(theme < 128 ? 38 : 205)),
             true, null, (p, theme, k) => Put(p, inner, k), inner);
        Native.RECT tiny = MadeUpDialog.Rect(120, 130, 84, 84);
        MadeUpDialog roomy = MadeUpDialog.ImageSize();
        roomy.Preview = MadeUpDialog.Rect(10, 10, 301, 354);
        Find("a tiny photo on a pasteboard with a light line around it", roomy, (w, h, theme) => new Picture(w, h, Picture.Gray(38)), true,
             DarkThemes, (p, theme, k) =>
             {
                 Native.RECT o = MadeUpDialog.Scaled(roomy.Preview, k);
                 for (int i = 0; i < (int)k; i++) p.Outline(o.Left + i, o.Top + i, o.W - 2 * i, o.H - 2 * i, Picture.Gray(214));
                 Native.RECT r = MadeUpDialog.Scaled(tiny, k);
                 p.Put(Picture.Photo(r.W, r.H), r.Left, r.Top);
             }, tiny);
        Find("a small page in an outline", size, null, true, null, (p, theme, k) =>
             {
                 Native.RECT o = MadeUpDialog.Scaled(size.Preview, k);
                 p.Outline(o.Left, o.Top, o.W, o.H, Picture.Gray(theme < 128 ? theme + 30 : theme - 40));
                 Put(p, inner, k);
             }, inner);

        // One bit, or outlines on white: the page of a dark theme. In a light theme
        // this is what a list and a graph look like, and it is left alone.
        Func<int, int, int, Picture> ink = (w, h, theme) =>
        {
            Picture p = Picture.Manga(w, h);
            for (int i = 0; i < p.Px.Length; i++) p.Px[i] = (p.Px[i] & 255) > 150 ? 0xFFFFFF : 0;
            return p;
        };
        Find("a page in black and white only, in a dark theme", size, ink, true, DarkThemes);
        Find("a page in black and white only, in a light theme", size, ink, false, LightThemes);
        MadeUpDialog list = MadeUpDialog.LayerStyle();
        list.Controls.RemoveAll(c => c.Class == "ScrollBar");
        Find("its list without the scroll bar", list, null, false, says: "Dark Flat Flat");

        // A window that has not drawn itself yet holds what is under it on the
        // screen: here the pasteboard of a document, with the page on it.
        var under = new Picture(640, 374, Picture.Gray(60));
        under.Put(Picture.Manga(380, 300), 120, 40);
        PreviewReading early = PreviewFinder.Find(under.Px, 640, 374, size.ControlsAt(1), 96, true);
        Check(early.Failure != null && early.Failure.StartsWith("not drawn yet"),
              "a dialog that has not drawn itself yet is not mistaken for what is under it", early.Failure);
        Picture whole = size.Paint(50, 1, Picture.Manga(276, 299));
        PreviewReading done = PreviewFinder.Find(whole.Px, 640, 374, size.ControlsAt(1), 96, true);
        Check(done.Failure == null && done.ControlsSeen == size.Controls.Count, "in one that has, every control can be seen",
              done.ControlsSeen + " of " + size.Controls.Count);
        foreach (var c in size.Controls)             // labels that say nothing
            if (c.Class == "Static") whole.Fill(c.Rect.Left, c.Rect.Top, c.Rect.W, c.Rect.H, Picture.Gray(50));
        PreviewReading silent = PreviewFinder.Find(whole.Px, 640, 374, size.ControlsAt(1), 96, true);
        PreviewReading older = PreviewFinder.Find(whole.Px, 640, 374, size.ControlsAt(1), 96, false);
        Check(silent.Failure != null && older.Failure == null && older.Candidates.Count == 1,
              "one whose controls hardly show is searched all the same once it is no longer new", silent.Failure);

        // Nothing to go by.
        var any = new Random(6);
        var noise = new Picture(300, 200, 0);
        for (int i = 0; i < noise.Px.Length; i++) noise.Px[i] = any.Next(0x1000000);
        var nothing = new List<DialogControl>();
        PreviewReading r1 = PreviewFinder.Find(noise.Px, 300, 200, nothing, 96, false);
        PreviewReading r2 = PreviewFinder.Find(new int[300 * 200], 300, 200, nothing, 96, false);
        Check(r1.Failure != null && r1.Candidates.Count == 0, "a dialog without a clear background color is given up", r1.Failure);
        Check(r2.Failure != null && r2.Failure.Contains("graphics card"),
              "and so is one that reads as black, which the report explains", r2.Failure);

        Picture big = MadeUpDialog.ImageSize().Paint(50, 2, Picture.Manga(602, 708));
        var sw = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 10; i++) PreviewFinder.Find(big.Px, big.W, big.H, MadeUpDialog.ImageSize().ControlsAt(2), 192, true);
        Console.WriteLine("         Image Size at 200 %: " + sw.ElapsedMilliseconds / 10 + " ms to search");
    }

    static DialogControl Control(int x, int y, int w, int h, bool scrollBar = false)
    { return new DialogControl { Rect = MadeUpDialog.Rect(x, y, w, h), Class = scrollBar ? "ScrollBar" : "Edit" }; }

    /// <summary>One look at a dialog of 540 by 380 pixels in a dark theme that has these
    /// controls and whatever else is painted into it.</summary>
    static PreviewReading See(List<DialogControl> controls, Action<Picture> paint, bool isNew = true)
    {
        var any = new Random(1);
        var p = new Picture(540, 380, Picture.Gray(50));
        paint(p);
        foreach (var c in controls) p.Text(c.Rect.Left + 2, c.Rect.Top, Math.Max(12, c.Rect.W - 4), c.Rect.H, Picture.Gray(214), any);
        return PreviewFinder.Find(p.Px, p.W, p.H, controls, 96, isNew);
    }

    static string Saw(PreviewReading r)
    {
        string s = r.Failure ?? "";
        foreach (var c in r.Candidates) s += (s == "" ? "" : "; ") + c.Rect + " " + c.Kind;
        return s == "" ? "nothing" : s;
    }

    static bool Dims(PreviewReading r) { return r.Candidates.Exists(c => c.Kind == PreviewKind.Picture); }

    static string Pictures(PreviewReading r)
    { return string.Join("; ", r.Candidates.FindAll(c => c.Kind == PreviewKind.Picture).ConvertAll(c => c.Rect.ToString()).ToArray()); }

    /// <summary>
    /// One dialog for each rule of the finder that none of the others needs. Every one of
    /// these comes out wrong without its rule.
    /// </summary>
    static void FindingInOddDialogs()
    {
        var right = new List<DialogControl> { Control(420, 10, 100, 26), Control(420, 44, 100, 26), Control(420, 78, 100, 18),
                                              Control(420, 120, 100, 14), Control(420, 150, 100, 14) };
        Picture photo = Picture.Photo(300, 300);
        PreviewReading r = See(right, p =>
        {
            for (int y = 0; y < 260; y++)
                for (int x = 0; x < 260; x++)
                    if ((x - 130) * (x - 130) + (y - 130) * (y - 130) < 128 * 128) p.Px[(y + 40) * p.W + x + 40] = photo.Px[y * 300 + x];
        });
        Check(!Dims(r) && r.Candidates.Count == 1, "a round picture is no rectangle", Saw(r));
        r = See(right, p =>
        {
            for (int y = 0; y < 300; y++)
                for (int x = 0; x < 300; x++) if (x < 10 || y % 8 < 5) p.Px[(y + 40) * p.W + x + 40] = photo.Px[y * 300 + x];
        });
        Check(!Dims(r) && r.Candidates.Count == 1, "nor is one in strips that hang together at one side", Saw(r));
        r = See(right, p => { p.Fill(20, 20, 340, 340, Picture.Gray(255)); p.Put(Picture.Photo(90, 90), 60, 60); });
        Check(r.Candidates.Count == 1 && Dims(r) && r.Candidates[0].Rect.W == 340,
              "a white page with a small photo on it is dimmed whole, and not the photo alone", Saw(r));

        var controls = new List<DialogControl>(right) { Control(20, 160, 360, 16, true) };
        r = See(controls, p => { for (int i = 0; i < 4; i++) p.Put(Picture.Photo(90, 118), 20 + 90 * i, 40); });
        Check(!Dims(r) && r.Candidates.Exists(c => c.Kind == PreviewKind.List), "a list that scrolls sideways is a list", Saw(r));
        controls = new List<DialogControl>(right) { Control(322, 200, 16, 40, true) };
        r = See(controls, p => p.Put(photo, 20, 20));
        Check(Dims(r), "a short scroll bar beside a preview does not make it one", Saw(r));
        // Lists of gradients, which are pictures to a program, with their scroll bar a few
        // pixels away.
        foreach (var bar in new[] { Control(330, 20, 16, 300, true), Control(345, 20, 16, 300, true), Control(330, 60, 16, 260, true), Control(330, 20, 16, 260, true) })
        {
            bool its = bar.Rect.Left == 330 && bar.Rect.H == 300;
            r = See(new List<DialogControl>(right) { bar }, p => p.Put(photo, 20, 20));
            Check(Dims(r) == !its && r.Candidates.Exists(c => c.Kind == PreviewKind.List) == its,
                  (its ? "one as high as the picture makes it a list, up to its own width away" : "one that is not, or is farther away, does not") + " (" + bar.Rect + ")", Saw(r));
        }
        r = See(new List<DialogControl>(right) { Control(74, 20, 16, 300, true) }, p => p.Put(Picture.Photo(270, 300), 100, 20));
        Check(Dims(r), "nor does one to the left of it, which belongs to something else", Saw(r));

        // With a second one under it, it is a view of a picture. Where the two begin and end is
        // what tells: the first of these is one, and the others are lists.
        // With one of the two farther to the right, it is neither.
        foreach (var bars in new[] { new[] { Control(320, 20, 16, 300, true), Control(140, 320, 180, 16, true) },
                                     new[] { Control(320, 20, 16, 300, true), Control(140, 332, 180, 16, true) },
                                     new[] { Control(320, 20, 16, 300, true), Control(100, 320, 180, 16, true) },
                                     new[] { Control(320, 60, 16, 260, true), Control(140, 320, 180, 16, true) },
                                     new[] { Control(320, 20, 16, 300, true), Control(140, 320, 180, 16) },
                                     new[] { Control(360, 20, 16, 300, true), Control(180, 320, 180, 16, true) },
                                     new[] { Control(320, 20, 16, 300), Control(140, 320, 180, 16, true) } })
        {
            var with = new List<DialogControl>(right); with.AddRange(bars);
            bool view = bars[0].Rect.Same(MadeUpDialog.Rect(320, 20, 16, 300)) && bars[1].Rect.Same(MadeUpDialog.Rect(140, 320, 180, 16)) &&
                        bars[0].ScrollBar && bars[1].ScrollBar, neither = bars[0].Rect.Left == 360;
            r = See(with, p => p.Put(photo, 20, 20));
            Check(view || neither ? Pictures(r) == "20,20 300x300" : !Dims(r) && r.Candidates.Exists(c => c.Kind == PreviewKind.List),
                  (view ? "a scroll bar at its right and one at its bottom make a view of a picture" : neither ? "one farther away has nothing to do with it"
                   : "no other two do") + " (" + bars[0].Class + " " + bars[0].Rect + " and " + bars[1].Class + " " + bars[1].Rect + ")", Saw(r));
        }

        var cut = new List<DialogControl>(right) { Control(320, -2, 16, 384, true), Control(140, 379, 180, 16, true) };
        r = See(cut, p => p.Fill(20, 0, 300, 380, Picture.Gray(200)), false);
        Check(Pictures(r) == "20,0 300x380", "of a view that is cut off, all there is of it is dimmed", Saw(r));

        // What an older filter does is shown in lines on a white square, too, and in some of
        // them, the whole page is shown on a small pasteboard. Next to a dimmed page, both are
        // as bright as the preview.
        foreach (int theme in DarkThemes)
        {
            MadeUpDialog twirl = MadeUpDialog.Twirl(), shear = MadeUpDialog.Shear();
            Picture small = Picture.Blank(100, 142);
            for (int i = 0; i < 3; i++) small.Outline(6 + i, 6 + i, 88 - 2 * i, 130 - 2 * i, 0);
            Picture one = twirl.Paint(theme, 1, Picture.Manga(256, 256)), two = shear.Paint(theme, 1, small);
            r = PreviewFinder.Find(one.Px, one.W, one.H, twirl.ControlsAt(1), 96, true);
            Check(r.Failure == null && Pictures(r) == "9,9 256x256; 294,199 128x128", "Twirl: the preview and the white square are found", Saw(r));
            r = PreviewFinder.Find(two.Px, two.W, two.H, shear.ControlsAt(1), 96, true);
            Check(r.Failure == null && Pictures(r) == "109,210 100x142; 8,6 130x130", "Shear: the small page and the white graph are found", Saw(r));
        }
        controls = new List<DialogControl>(right) { Control(50, 60, 220, 160) };
        r = See(controls, p => p.Put(photo, 20, 20));
        Check(!Dims(r), "an area with one large control on it is no picture", Saw(r));
        r = See(right, p => { for (int i = 0; i < 24; i++) p.Fill(10 + 65 * (i % 6), 10 + 65 * (i / 6), 50, 50, 0x40A8E0); });
        Check(r.Candidates.Count == 12, "of a wall of small things, only so many are asked about", r.Candidates.Count.ToString(CultureInfo.InvariantCulture));

        // The step from one sample to the next would be five here, and five fits into
        // 300: every sample would be in a column that has the color of the dialog.
        MadeUpDialog size = MadeUpDialog.ImageSize();
        size.Preview = MadeUpDialog.Rect(10, 10, 300, 354);
        Find("a photo behind a pattern of fine lines", size, (w, h, theme) => Picture.BehindBlinds(w, h, Picture.Gray(theme)), true);

        // Fields of another size than the one in the Color Picker: all hues at half the
        // saturation, and a and b of Lab.
        foreach (int plane in new[] { 1, 4 })
        {
            r = See(right, p => p.Put(Picture.ColorField(300, 240, plane, 0.55), 20, 20));
            Check(!Dims(r) && r.Candidates.Count == 1, "a color field of another size is told by its colors (" + plane + ")", Saw(r));
        }

        // Photoshop has a setting for the scaling of its interface: here 125 % on a
        // monitor with 100 %.
        MadeUpDialog picker = MadeUpDialog.ColorPicker(4, 0.6, true);
        Picture seen = picker.Paint(50, 1.25, null);
        r = PreviewFinder.Find(seen.Px, seen.W, seen.H, picker.ControlsAt(1.25), 96, true);
        Check(!Dims(r), "and the one in the Color Picker by its bar, also at another scaling than the monitor's", Saw(r));
        seen = picker.Paint(50, 2, null);
        r = PreviewFinder.Find(seen.Px, seen.W, seen.H, picker.ControlsAt(2), 96, true);
        Check(!Dims(r) && r.Candidates.Exists(c => c.Rect.Same(MadeUpDialog.Rect(618, 94, 122, 138))),
              "nor is there a preview in that dialog, however large and white the chosen color is shown", Saw(r));
        // With web colors only, there are six grays, and one of them is nearly that of the
        // darkest interface. It runs through a gray field from edge to edge, and it takes up a
        // quarter of a bar with every lightness.
        foreach (int plane in new[] { 1, 4 })
        {
            MadeUpDialog web = MadeUpDialog.ColorPicker(plane, plane == 1 ? 0 : 0.9);
            Picture drawn = web.Paint(50, 2, null);
            seen = Picture.Of(drawn.W, drawn.H, (x, y) =>
            {
                int c = drawn.Px[y * drawn.W + x];
                return ((c >> 16 & 255) + 25) / 51 * 51 << 16 | ((c >> 8 & 255) + 25) / 51 * 51 << 8 | ((c & 255) + 25) / 51 * 51;
            });
            r = PreviewFinder.Find(seen.Px, seen.W, seen.H, web.ControlsAt(2), 96, true);
            Check(!Dims(r) && r.Candidates.Exists(c => c.Kind == PreviewKind.Picker), "with web colors only as well (" + plane + ")", Saw(r));
        }

        // A picture with everything beside it but such a bar: each of these differs from one in
        // a single measure.
        foreach (bool sharp in new[] { false, true })
        {
            Picture square = sharp ? Picture.Manga(257, 257) : Picture.Blurred(257, 257);
            string what = sharp ? "beside a page, " : "beside a blurred picture, ";
            Beside(right, square, what + "a bar as high as it is, 12 pixels away and 19 wide", true, p => p.Fill(289, 60, 19, 257, 0xD84030));
            Beside(right, square, what + "the same with a line around it, a pixel away", true, p => { p.Fill(289, 60, 19, 257, 0xD84030); p.Outline(287, 58, 23, 261, 0x202020); });
            foreach (int gap in new[] { 1, 2 })
                Beside(right, square, what + "one with a gap from top to bottom, " + gap + " wide", true, p => { p.Fill(289, 60, 9, 257, 0xD84030); p.Fill(298 + gap, 60, 9, 257, 0xD84030); });
            Beside(right, square, what + "two uprights that are too wide for one, a pixel apart", false, p => { p.Fill(292, 60, 20, 257, 0xD84030); p.Fill(313, 60, 20, 257, 0xD84030); });
            Beside(right, square, what + "a strip of another picture", false, p => p.Put(Picture.Photo(20, 257), 290, 60));
            Beside(right, square, what + "one that is too thin", false, p => p.Fill(283, 60, 10, 257, 0xD84030));
            Beside(right, square, what + "one that is as close as a scroll bar", false, p => p.Fill(281, 60, 17, 257, 0xD84030));
            Beside(right, square, what + "one that is far away", false, p => p.Fill(317, 60, 19, 257, 0xD84030));
            Beside(right, square, what + "one that is shorter", false, p => p.Fill(289, 60, 19, 206, 0xD84030));
            Beside(right, square, what + "one that is much higher", false, p => { p.Fill(20, 220, 257, 97, Picture.Gray(50)); p.Fill(289, 60, 19, 257, 0xD84030); }, 160);
            Beside(right, square, what + "a column of marks", false, p => { for (int y = 60; y < 317; y += 32) p.Fill(289, y, 19, 14, 0xD84030); });
        }
        // A gradation that comes to the gray of the lightest interface near its right edge: there is
        // a gap in it then, and a strip after that, also where it hardly changes any more. Nor is a
        // cover taken away for it.
        string taken = null;
        foreach (double k in new[] { 1, 1.5, 2 })
            foreach (var dialog in new[] { MadeUpDialog.ImageSize(), MadeUpDialog.Blur() })
            {
                Native.RECT box = MadeUpDialog.Scaled(dialog.Preview, k);
                int when = 0;
                DialogCovers covers = Covering(false, box, dialog.ControlsAt(k), ref when);
                foreach (Picture shown in new[] { Picture.Manga(box.W, box.H), Picture.Of(box.W, box.H, (x, y) => Picture.Gray(40 + 215 * x / (box.W - 1))),
                         Picture.Of(box.W, box.H, (x, y) => Picture.Gray((int)Math.Round(255 - 22 / (1 + Math.Exp((box.W - 39 * k - x) / (12 * k)))))) })
                    for (int i = 0; i < 2; i++)
                    {
                        Picture all = dialog.Paint(240, k, shown);
                        r = PreviewFinder.Find(all.Px, all.W, all.H, dialog.ControlsAt(k), (int)(96 * k), false);
                        covers.Take(r, when += DialogCovers.SeldomMs);
                        if (r.IsColorPicker || !Covered(covers, box)) taken = taken ?? dialog.Name + " at " + k * 100 + " %: " + Saw(r) + ", " + Covers(covers);
                    }
            }
        Check(taken == null, "a gradation through the gray of the dialog is no field with a bar beside it, and stays covered", taken);
        r = See(right, p => { p.Put(Picture.Blurred(257, 257), 20, 60); p.Put(Picture.Photo(100, 257), 315, 60); });
        Check(r.Candidates.FindAll(c => c.Kind == PreviewKind.Picture).Count == 2, "another picture beside it is none, either", Saw(r));
        r = See(right, p =>
        {
            p.Put(Picture.Blurred(200, 257), 10, 60);
            p.Put(Picture.Photo(190, 257), 222, 60);
            p.Fill(244, 80, 168, 110, Picture.Gray(50));               // a panel in the very color of the dialog
        });
        Check(r.Candidates.Exists(c => c.Kind == PreviewKind.Picture && c.Rect.Left == 10), "nor one that begins with a strip as narrow as a bar", Saw(r));
        r = See(right, p => { p.Fill(20, 40, 340, 300, 0); p.Fill(60, 90, 120, 200, 0xFFFFFF); p.Fill(192, 90, 19, 200, 0xFFFFFF); });
        Check(Dims(r) && !r.IsColorPicker && r.Candidates[0].Rect.W == 340, "nor is a narrow panel beside a wide one on a black page", Saw(r));

        // Conditions that decide between a picture and something that only looks like it.
        Alone(right, "soft gray stripes from top to bottom", Picture.Of(300, 300, (x, y) => Picture.Gray((int)(140 + 80 * Math.Sin(x / 23.0)))));
        foreach (int apart in new[] { 30, 80 })
            Alone(right, "a gradation with lines over it, " + apart + " pixels apart", Picture.Of(300, 300, (x, y) =>
                  x % apart == 10 || y % apart == 10 ? 0 : Picture.Gray((int)(40 + 0.35 * x + 0.35 * y))));
        Alone(right, "fine stripes", Picture.Of(300, 300, (x, y) => Picture.Gray((y / 7 % 2 == 0 ? 230 : 120) - 12 * (x / 50))));
        Alone(right, "four panels of the same height", Picture.FourPanels(300, 300));
        Alone(right, "a transparent layer with a figure on it", Picture.FigureOnALayer(300, 300, 16));
        Alone(right, "a colorful picture after a very strong blur", Picture.Blurred(300, 300, 1.6));
        Alone(right, "a low, wide photo", Picture.Photo(250, 90));
        Alone(right, "a photo two pixels from the edge of the dialog", photo, 2);

        // Which controls count: two of these eight can be seen, one of them in part. The
        // others are empty, or beside, above, or far below the dialog.
        var parked = new[] { Control(420, 10, 100, 26), Control(530, 370, 90, 30), Control(420, 40, 0, 14), Control(420, 60, 60, 0),
                             Control(-80, 10, 80, 14), Control(10, -30, 60, 30), Control(540, 10, 60, 14), Control(55, 10067, 60, 14) };
        Check(PreviewFinder.InPicture(parked, 540, 380).Count == 2 && PreviewFinder.InPicture(parked, 540, 380)[1].Rect.Left == 530,
              "of the controls that Windows calls visible, only those count of which there is something in the dialog", null);

        // Partly off the screen, where a dialog can read as black, and back: what was covered stays
        // as it is, also when nothing of it can be seen for a while. And a dialog that opens
        // there has what can be seen of its preview covered.
        foreach (var dialog in new[] { MadeUpDialog.ImageSize(), MadeUpDialog.Blur(), MadeUpDialog.Crystallize(), MadeUpDialog.ColorRange() })
        {
            string all = null, part = null;
            foreach (double k in new[] { 1, 1.5 })
            {
                Native.RECT place = MadeUpDialog.Scaled(dialog.Preview, k);
                Picture whole = dialog.Paint(83, k, Picture.Manga(place.W, place.H));
                int dpi = (int)(96 * k), w = whole.W, h = whole.H;
                foreach (var on in new[] { MadeUpDialog.Rect(0, 0, w, h * 2 / 3), MadeUpDialog.Rect(0, 0, w * 3 / 5, h), MadeUpDialog.Rect(w / 5, 0, w * 4 / 5, h),
                                           MadeUpDialog.Rect(0, 60, w, h - 60), MadeUpDialog.Rect(0, 0, w / 3, h), MadeUpDialog.Rect(w * 4 / 5, 0, w / 5, h),
                                           MadeUpDialog.Rect(0, h * 9 / 10, w, h / 10) })
                {
                    var left = new Picture(w, h, 0);
                    for (int y = on.Top; y < on.Bottom; y++) Array.Copy(whole.Px, y * w + on.Left, left.Px, y * w + on.Left, on.W);
                    var parts = new[] { on };
                    int now = 0;
                    DialogCovers covers = Covering(dialog.Resizable, place, dialog.ControlsAt(k), ref now);
                    now += DialogCovers.FinalMs;
                    for (int i = 0; i < 8; i++)
                    {
                        bool away = i > 1 && i < 6;
                        covers.Take(away ? PreviewFinder.Find((int[])left.Px.Clone(), w, h, dialog.ControlsAt(k), dpi, false, parts)
                                         : PreviewFinder.Find(whole.Px, w, h, dialog.ControlsAt(k), dpi, false), now += DialogCovers.SeldomMs);
                        if (!Covered(covers, place)) all = all ?? k * 100 + " %, " + on + ": " + Covers(covers);
                    }
                    var there = new Native.RECT { Left = Math.Max(on.Left, place.Left), Top = Math.Max(on.Top, place.Top),
                                                  Right = Math.Min(on.Right, place.Right), Bottom = Math.Min(on.Bottom, place.Bottom) };
                    // Not with its title bar above the screen, nor where none of its controls can be
                    // seen, which are the proof that it has drawn itself.
                    bool view = dialog.Name == "Crystallize";             // its scroll bars say how far it goes
                    if (view && on.Top > 0 || on.W < w / 2 || on.H < h / 2) continue;
                    r = PreviewFinder.Find(left.Px, w, h, dialog.ControlsAt(k), dpi, true, parts);
                    if (!Dims(r) || !view && Pictures(r) != there.ToString()) part = part ?? k * 100 + " %, " + on + ": " + Saw(r) + ", not " + there;
                }
            }
            Check(all == null, dialog.Name + ", partly or almost entirely off the screen and back: the cover stays as it is", all);
            Check(part == null, "and when it opens there, what can be seen of the preview is found", part);
        }

        // One that opens there is covered as far as it can be seen, and that grows with it. If
        // its shape is known, all of its preview is covered from the start.
        {
            var dialog = MadeUpDialog.ImageSize();
            Picture whole = dialog.Paint(83, 1, Picture.Manga(dialog.Preview.W, dialog.Preview.H));
            foreach (bool known in new[] { false, true })
            {
                int now = 1000;
                string steps = "";
                var covers = new DialogCovers(true, now);
                covers.Resize(whole.W, whole.H, now);
                covers.Layout("known", dialog.ControlsAt(1), known ? new[] { dialog.Preview } : null, now);
                foreach (int high in new[] { 150, 220, whole.H })
                {
                    var on = new[] { MadeUpDialog.Rect(0, 0, whole.W, high) };
                    for (int i = 0; i < 4; i++)
                    {
                        var left = new Picture(whole.W, whole.H, 0);
                        Array.Copy(whole.Px, left.Px, high * whole.W);
                        covers.Take(PreviewFinder.Find(left.Px, left.W, left.H, dialog.ControlsAt(1), 96, false, high == whole.H ? null : on), now += DialogCovers.SeldomMs);
                    }
                    steps += (steps == "" ? "" : ", then ") + Covers(covers);
                }
                string want = known ? "10,10 276x299, then 10,10 276x299, then 10,10 276x299" : "10,10 276x140, then 10,10 276x210, then 10,10 276x299";
                Check(steps == want, known ? "one of a shape seen before has all of its preview covered there" : "and as more of it can be seen, more of it is covered", steps);
            }

            // Of a shape seen before, with nothing in that place this time.
            int then = 1000;
            var kept = new DialogCovers(true, then);
            kept.Resize(whole.W, whole.H, then);
            kept.Layout("known", dialog.ControlsAt(1), new[] { dialog.Preview }, then);
            Picture none = dialog.Paint(83, 1, null);
            var half = new[] { MadeUpDialog.Rect(0, 0, whole.W, 150) };
            for (int i = 0; i < 5; i++)
                kept.Take(PreviewFinder.Find((int[])none.Px.Clone(), none.W, none.H, dialog.ControlsAt(1), 96, false, half), then += DialogCovers.EmptyMs / 2);
            Check(kept.Covers.Count == 0, "but not for long when there is none, although a part of its place cannot be seen", Covers(kept));
        }

        // With the edge of the screen twelve pixels beside the preview, what is beyond it is as
        // black, as high, and as wide as a bar.
        var aside = new List<DialogControl> { Control(20, 10, 100, 26), Control(20, 44, 100, 26), Control(20, 78, 100, 18), Control(20, 120, 100, 14) };
        var edge = new Picture(540, 380, Picture.Gray(50));
        var strokes = new Random(1);
        foreach (var c in aside) edge.Text(c.Rect.Left + 2, c.Rect.Top, 96, c.Rect.H, Picture.Gray(214), strokes);
        edge.Put(Picture.Blurred(250, 300), 259, 40);
        edge.Fill(521, 0, 19, 380, 0);
        r = PreviewFinder.Find(edge.Px, 540, 380, aside, 96, true, new[] { MadeUpDialog.Rect(0, 0, 521, 380) });
        Check(Pictures(r) == "259,40 250x300", "the edge of the screen is not mistaken for the bar beside a color field", Saw(r));

        Check(_proofs > 300 && _proofFailed == null, "the few places that are copied first of a new dialog say the same about it as the whole picture",
              _proofFailed ?? _proofs + " times");

        // Proof that a new dialog has drawn itself. The page is what lies under it.
        Action<Picture> page = p => p.Fill(20, 60, 230, 300, Picture.Gray(255));
        r = See(new List<DialogControl>(), page);
        Check(r.Failure != null, "a new dialog without controls has no proof that it has drawn itself", Saw(r));
        controls = new List<DialogControl> { Control(330, 30, 60, 14), Control(330, 60, 60, 14), Control(330, 90, 60, 14), Control(330, 120, 60, 14) };
        r = See(controls, p => { page(p); p.Fill(310, 10, 120, 160, Picture.Gray(120)); });
        Check(r.Failure != null, "nor has one whose controls are on another color than the rest", Saw(r));
        controls.AddRange(new[] { Control(330, 200, 60, 14), Control(330, 230, 60, 14), Control(330, 260, 60, 14), Control(330, 290, 60, 14) });
        r = See(controls, p => { page(p); p.Put(Picture.Photo(240, 200), 295, 180); });
        Check(r.Failure != null, "nor one that has drawn half of them", Saw(r));
        Check(Dims(See(controls, page)), "with all of them where they belong, it is searched", null);
        controls.RemoveRange(4, 4);
        r = See(controls, p => { page(p); for (int x = 318; x < 402; x += 2) p.Fill(x, 18, 1, 38, Picture.Gray(214)); });
        Check(Dims(r) && r.ControlsSeen == 3, "and with three of four, when nothing around the other one is even", Saw(r));
        controls.Add(Control(250, 60, 16, 300, true));
        controls.Add(Control(70, 360, 180, 16, true));
        Check(Dims(See(controls, p => { page(p); p.Fill(266, 70, 9, 280, 0); })), "scroll bars, which stand between two things, are not asked", null);
        r = See(controls, p => { p.Fill(0, 0, 540, 380, Picture.Gray(255)); p.Put(Picture.Photo(200, 260), 20, 60); });
        Check(r.Failure != null, "a page with something at the place of every control is not mistaken for a dialog", Saw(r));

        // Lines of text have something at the place of every control as well, and the program under
        // the dialog need not be white. But its lines do not end where the dialog does.
        controls = new List<DialogControl>();
        for (int i = 0; i < 8; i++) controls.Add(Control(330, 26 + 40 * i, 90, 14));
        foreach (int[] text in new[] { new[] { 0xF5F5F5, 20 }, new[] { 0xFDF6E3, 20 }, new[] { 0x1F1E21, 20 }, new[] { 0xF5F5F5, 40 } })
        {
            var under = new Picture(540, 380, text[0]);
            for (int y = 30 % text[1]; y < 380; y += text[1])
                for (int x = -8; x < 540; x += 34) under.Fill(x, y, 27, 7, text[0] == 0x1F1E21 ? 0xD8D8D8 : 0x202020);
            under.Put(Picture.Photo(200, 220), 20, 60);
            r = PreviewFinder.Find(under.Px, 540, 380, controls, 96, true);
            PreviewReading later = PreviewFinder.Find(under.Px, 540, 380, controls, 96, false);
            Check(r.Failure != null && later.ControlsSeen == 8 && later.OddEdges != 0,
                  "nor is a text, which has that, too, by its edges (" + text[0].ToString("X6", CultureInfo.InvariantCulture) + ", a line every " + text[1] + " pixels)", Saw(r));
        }
        foreach (int line in new[] { 1, 4 })
        {
            r = See(controls, p => { page(p); p.Outline(line, line, 540 - 2 * line, 380 - 2 * line, Picture.Gray(90)); });
            Check(Dims(r), "a line around everything in a dialog, " + Wording.Count(line, "pixel", "pixels") + " from its edges, says nothing against it", Saw(r));
        }

        // The same for what a dialog has become larger by: a window that lies under that part, or
        // over it.
        size = MadeUpDialog.ImageSize();
        size.Preview = MadeUpDialog.Rect(10, 10, 276, 299);
        Picture drawn2 = size.Paint(50, 1, Picture.Manga(276, 299));
        foreach (int[] more in new[] { new[] { 60, 0, 0 }, new[] { 0, 60, 0 }, new[] { 12, 0, 0 }, new[] { 12, 0, 4 }, new[] { 0, 12, 8 }, new[] { 0, 0, 0 } })
        {
            var grown = new Picture(drawn2.W + more[0], drawn2.H + more[1], 0xF1FFFD);
            for (int y = 0; y < drawn2.H; y++) Array.Copy(drawn2.Px, y * drawn2.W, grown.Px, y * grown.W, drawn2.W);
            r = PreviewFinder.Find(grown.Px, grown.W, grown.H, size.ControlsAt(1), 96, true, null, more[2]);
            bool whole = more[0] + more[1] == 0;
            if (more[2] == 0) Check((r.Failure == null) == whole, whole ? "with nothing left to draw, it is searched"
                                    : "a dialog that has grown by " + more[0] + "x" + more[1] + " is not searched before that part is drawn", Saw(r));
            else Check(r.Failure == null, "unless that edge is known to have another color, as in Export As (" + more[2] + ")", Saw(r));
        }
    }

    /// <summary>This picture, in a dark theme, with something drawn beside it. Is it taken for
    /// the field in the Color Picker, or found exactly?</summary>
    static void Beside(List<DialogControl> controls, Picture shown, string what, bool picker, Action<Picture> more, int high = 0)
    {
        PreviewReading r = See(controls, p => { p.Put(shown, 20, 60); more(p); });
        Native.RECT box = MadeUpDialog.Rect(20, 60, shown.W, high == 0 ? shown.H : high);
        Check(picker ? r.IsColorPicker && !Dims(r) : !r.IsColorPicker && r.Candidates.Exists(c => c.Kind == PreviewKind.Picture && c.Rect.Same(box)),
              what + (picker ? ", makes it a color field" : ", does not"), Saw(r));
    }

    /// <summary>This picture, in a dark theme, is found exactly.</summary>
    static void Alone(List<DialogControl> controls, string what, Picture shown, int x = 20)
    {
        PreviewReading r = See(controls, p => p.Put(shown, x, 40));
        Check(r.Candidates.Count > 0 && r.Candidates.FindAll(c => c.Kind == PreviewKind.Picture).Count == 1 &&
              r.Candidates.Exists(c => c.Kind == PreviewKind.Picture && c.Rect.Same(MadeUpDialog.Rect(x, 40, shown.W, shown.H))),
              what + ": found exactly", Saw(r));
    }

    /// <summary>
    /// A search writes a lot down about the picture, and all of it has to be overwritten
    /// afterward: this looks for it in the memory of this very process. Audit.exe does the
    /// same with the running program, once a dialog has closed.
    ///
    /// It comes before the other tests of the finder. Their pictures stay in memory until
    /// they are collected, and by chance, they hold some of the colors this one looks for:
    /// up to 156 of them, where 204 would be a failure.
    /// </summary>
    static void NothingLeftBehind()
    {
        Console.WriteLine("  What a search leaves in memory");
        Console.WriteLine("  ------------------------------------------------------------------");

        var left = new Traces();                     // with all the memory it needs, or that would take the place of what is looked for
        foreach (bool bars in new[] { true, false })
        {
            MadeUpDialog d = MadeUpDialog.ImageSize();
            Picture shown = bars ? Picture.Bars(d.Preview.W, d.Preview.H) : Picture.ManyColors(d.Preview.W, d.Preview.H);
            Picture p = d.Paint(50, 1, shown);
            PreviewFinder.Find(p.Px, p.W, p.H, d.ControlsAt(1), 96, true);
            Array.Clear(p.Px, 0, p.Px.Length);
            Array.Clear(shown.Px, 0, shown.Px.Length);
            left.LookIn(System.Diagnostics.Process.GetCurrentProcess(), d.Preview.Left);
        }
        Check(left.None, "a search leaves nothing behind in memory that shows what the picture looks like", left.ToString());
    }

    /// <summary>
    /// What is never read: a window in a dialog that nobody knows to be painted. Its place
    /// is not asked for, and says nothing to the finder. And Camera Raw as a whole.
    /// </summary>
    static void LeavingOut()
    {
        var any = new Random(4);
        string wrong = null;
        int pieces = 0;
        for (int n = 0; n < 3000 && wrong == null; n++)
        {
            int w = any.Next(1, 60), h = any.Next(1, 40);
            var places = new List<Native.RECT>();
            for (int i = any.Next(5); i > 0; i--)
                places.Add(MadeUpDialog.Rect(any.Next(-10, w + 10), any.Next(-10, h + 10), any.Next(0, w + 10), any.Next(0, h + 10)));
            var asked = new int[w * h];
            foreach (Native.RECT r in DialogPicture.Around(w, h, places))
            {
                pieces++;
                if (r.IsEmpty || r.Left < 0 || r.Top < 0 || r.Right > w || r.Bottom > h) { wrong = "reaches out of it: " + r; break; }
                for (int y = r.Top; y < r.Bottom; y++) for (int x = r.Left; x < r.Right; x++) asked[y * w + x]++;
            }
            for (int y = 0; y < h && wrong == null; y++)
                for (int x = 0; x < w; x++)
                    if (asked[y * w + x] != (places.Exists(r => x >= r.Left && x < r.Right && y >= r.Top && y < r.Bottom) ? 0 : 1))
                        wrong = x + "," + y + " of " + w + "x" + h + " is asked for " + asked[y * w + x] + " times";
        }
        Check(wrong == null, "of the picture of a dialog, no pixel is asked for where something is to be left out, and every other one once",
              wrong ?? "3000 dialogs in " + pieces + " pieces");
        Native.RECT whole = DialogPicture.Around(300, 200, new List<Native.RECT>())[0];
        Check(DialogPicture.Around(300, 200, new List<Native.RECT>()).Count == 1 && whole.Same(MadeUpDialog.Rect(0, 0, 300, 200)),
              "in one piece when there is nothing to leave out", whole.ToString());

        var photoshop = new PhotoshopTarget();
        Check(photoshop.PaintedClass("PSFloatC") == "PSViewC" && photoshop.PaintedClass("#32770") == "DroverLord - Window Class" &&
              photoshop.PaintedClass("PSFilter_WindowClass") == null && photoshop.PaintedClass("StandardMultiplugin_WindowClass") == null,
              "Photoshop is known to paint one class of window in one kind of dialog, and another one in another", null);
        Check(photoshop.LeftAlone("CRProxyPane") == "Camera Raw" && photoshop.LeftAlone("CRHistogram") == "Camera Raw" &&
              Array.TrueForAll(new[] { "PSViewC", "Edit", "ComboBox", "ScrollBar", "Liquify_D3D12Window", "" }, c => photoshop.LeftAlone(c) == null),
              "a dialog is Camera Raw by the windows in it, and left alone then", photoshop.LeftAlone("CRHistogram"));

        // Photoshop's large filters are of the same class as Camera Raw, and what tells them
        // from it from the first moment on are the two scroll bars.
        Func<int[][], List<DialogControl>> bars = all =>
        {
            var list = new List<DialogControl> { Control(1381, 238, 144, 22) };
            foreach (int[] r in all)
                list.Add(new DialogControl { Rect = new Native.RECT { Left = r[0], Top = r[1], Right = r[2], Bottom = r[3] }, Class = "ScrollBar" });
            return list;
        };
        Check(photoshop.HasOnlyViews("PSFilter_WindowClass") && !photoshop.HasOnlyViews("PSFloatC") &&
              !photoshop.HasOnlyViews("StandardMultiplugin_WindowClass"),
              "Camera Raw is not looked at either before those windows exist: it has no view between two scroll bars", null);
        Check(PreviewFinder.HasView(bars(new[] { new[] { 241, 972, 1334, 988 }, new[] { 1334, 9, 1350, 972 }, new[] { 1606, 9, 1622, 988 } }), 96) &&
              PreviewFinder.HasView(bars(new[] { new[] { 276, 972, 1470, 988 }, new[] { 1470, 9, 1486, 972 } }), 96) &&
              PreviewFinder.HasView(bars(new[] { new[] { 274, 1332, 2523, 1348 }, new[] { 2523, 73, 2539, 1332 } }), 96),
              "the Filter Gallery, Liquify, and Vanishing Point have one", null);
        Check(!PreviewFinder.HasView(bars(new int[0][]), 96) &&
              !PreviewFinder.HasView(bars(new[] { new[] { 1606, 9, 1622, 988 }, new[] { 1869, 431, 1885, 960 } }), 96),
              "Camera Raw has none, and neither do lists", null);

        // Such a window is a view of a picture all the same, if it has the two scroll bars, and
        // is dimmed by its place. As recorded in Liquify, and at 150 %.
        foreach (double k in new[] { 1, 1.5 })
        {
            List<DialogControl> liquify = MadeUpDialog.Liquify(1900, 997).ControlsAt(k), found = PreviewFinder.ViewsByPlace(liquify, (int)(96 * k));
            Check(found.Count == 1 && found[0].Rect.Same(MadeUpDialog.Scaled(MadeUpDialog.Rect(44, 9, 1426, 963), k)),
                  "the picture in Liquify is told by the scroll bars around it" + (k == 1 ? "" : ", at 150 % as well"),
                  found.Count == 0 ? "nothing found" : found[0].Rect.ToString());
        }
        Check(PreviewFinder.ViewsByPlace(MadeUpDialog.WithAWindow().ControlsAt(1), 96).Count == 0 &&
              PreviewFinder.ViewsByPlace(MadeUpDialog.CameraRaw(false).ControlsAt(1), 96).Count == 0 &&
              PreviewFinder.ViewsByPlace(MadeUpDialog.FilterGallery().ControlsAt(1), 96).Count == 0,
              "a window without them is none, and neither is a view that is painted", null);
        var one = MadeUpDialog.Liquify(1900, 997).ControlsAt(1);
        one.RemoveAt(0);
        Check(PreviewFinder.ViewsByPlace(one, 96).Count == 0, "nor one with a scroll bar at its right only, as a list has it", null);
        one = MadeUpDialog.Liquify(1900, 997).ControlsAt(1);
        int its = one.FindIndex(c => c.LeftOut);
        foreach (int less in new[] { 0, 2 })
        {
            Native.RECT inside = one[its].Rect;
            inside.Right -= less; inside.Bottom -= less;
            one.Insert(its + 1, new DialogControl { Rect = inside, Class = "SomeWindow", LeftOut = true });
        }
        List<DialogControl> only = PreviewFinder.ViewsByPlace(one, 96);
        Check(only.Count == 1 && only[0].Class == "Liquify_D3D12Window", "with other windows inside that one, only the outer one counts", Wording.Count(only.Count, "window", "windows"));
        one = bars(new[] { new[] { 20, 220, 320, 236 }, new[] { 320, 20, 336, 220 } });
        one.Add(new DialogControl { Rect = MadeUpDialog.Rect(20, 20, 300, 200), Class = "ListBox" });
        Check(PreviewFinder.HasView(one, 96) && PreviewFinder.ViewsByPlace(one, 96).Count == 0, "nor a control of Windows with both", null);

        // What is left out reads as black. In a dialog that is new, it is no sign that
        // something has not been drawn, and beside a preview, it changes nothing.
        var d = MadeUpDialog.ImageSize();
        Picture p = d.Paint(83, 1, Picture.Manga(d.Preview.W, d.Preview.H));
        var windows = d.ControlsAt(1);
        for (int i = 0; i < 12; i++) windows.Add(new DialogControl { Rect = MadeUpDialog.Rect(300 + 27 * i, 300, 26, 40), Class = "SomeWindow", LeftOut = true });
        p.Fill(300, 300, 12 * 27, 40, 0);
        PreviewReading r2 = PreviewFinder.Find(p.Px, p.W, p.H, windows, 96, true);
        Check(Pictures(r2) == d.Preview.ToString(), "beside places that have been left out, a preview is found as ever", Saw(r2));
        var under = new Picture(p.W, p.H, Picture.Gray(83));
        under.Fill(10, 10, 276, 299, Picture.Gray(255));
        under.Fill(300, 300, 12 * 27, 40, 0);
        windows.RemoveAll(c => !c.LeftOut && c.Rect.Left < 480);
        r2 = PreviewFinder.Find(under.Px, p.W, p.H, windows, 96, true);
        Check(r2.Failure != null, "and in a dialog that has not drawn itself yet, they do not pass for controls that have", Saw(r2));
        windows = d.ControlsAt(1);
        windows.Add(new DialogControl { Rect = d.Preview, Class = "SomeWindow", LeftOut = true });
        p.Fill(d.Preview.Left, d.Preview.Top, d.Preview.W, d.Preview.H, 0);
        r2 = PreviewFinder.Find(p.Px, p.W, p.H, windows, 96, true);
        Check(r2.Failure == null && r2.Candidates.Count == 0, "and at such a place, nothing is", Saw(r2));
    }

    static void Put(Picture p, Native.RECT inner, double k)
    {
        Native.RECT r = MadeUpDialog.Scaled(inner, k);
        p.Put(Picture.Manga(r.W, r.H), r.Left, r.Top);
    }

    /// <param name="shows">What the preview shows, or null for a dialog that has
    /// none.</param>
    /// <param name="dimmed">Whether exactly the preview, or <paramref name="where"/>,
    /// has to be found. Otherwise nothing may be.</param>
    /// <param name="says">What everything in it is taken for, in the first theme at
    /// 100 %, or null if that does not matter. The report gives it as the
    /// reason.</param>
    /// <param name="about">By how many pixels it may be off, at 100 %. A frame of one-pixel lines
    /// around the preview belongs to it or not, depending on the scaling.</param>
    static void Find(string shows, MadeUpDialog d, Func<int, int, int, Picture> preview, bool dimmed, int[] themes = null,
                     Action<Picture, int, double> retouch = null, Native.RECT where = default(Native.RECT), string says = null, int about = 0)
    {
        string wrong = null, reasons = null;
        int looks = 0;
        foreach (int theme in themes ?? MadeUpDialog.Themes)
            foreach (double k in new[] { 1, 1.5, 2 })
            {
                Native.RECT box = MadeUpDialog.Scaled(d.Preview, k);
                Picture p = d.Paint(theme, k, preview == null ? null : preview(box.W, box.H, theme));
                if (retouch != null) retouch(p, theme, k);
                Native.RECT want = where.IsEmpty ? box : MadeUpDialog.Scaled(where, k);

                int odd = TargetRegistry.ById("photoshop").OddEdges(d.Class);
                PreviewReading r = PreviewFinder.Find(p.Px, p.W, p.H, d.ControlsAt(k), (int)(96 * k), true, null, odd);
                ProveFirst(p, d.ControlsAt(k), (int)(96 * k), odd, r);
                int pictures = 0; bool exact = false; string saw = r.Failure, kinds = "";
                foreach (var c in r.Candidates)
                {
                    saw = (saw == null ? "" : saw + "; ") + c.Rect + " " + c.Kind;
                    kinds += (kinds == "" ? "" : " ") + c.Kind;
                    if (c.Kind != PreviewKind.Picture) continue;
                    pictures++;
                    exact = TargetRegistry.Inside(c.Rect, want, (int)(about * k)) && TargetRegistry.Inside(want, c.Rect, (int)(about * k));
                }
                if (looks++ == 0 && says != null && kinds != says) wrong = "taken for: " + saw + ", not for: " + says;
                if (reasons == null) reasons = saw ?? "nothing to consider";
                if (r.Failure == null && (dimmed ? pictures == 1 && exact : pictures == 0)) continue;
                if (wrong == null) wrong = "theme " + theme + " at " + k * 100 + " %: " + (saw ?? "nothing");
            }
        Check(wrong == null, d.Name + (shows == null ? "" : ", " + shows) + (dimmed ? ": found exactly" : ": left alone"),
              wrong ?? (dimmed ? looks + " times" : reasons));
    }

    /// <summary>In a dialog in which tones are set, nothing is dimmed, whatever scaling the interface
    /// has, and whatever the monitor.</summary>
    static void Graph(MadeUpDialog d, string says)
    {
        string wrong = null, saw = null;
        foreach (int theme in MadeUpDialog.Themes)
            foreach (double k in new[] { 1, 1.25, 1.5, 2 })
            {
                Picture p = d.Paint(theme, k, null);
                foreach (int dpi in new[] { 96, 120, 144, 192 })
                {
                    PreviewReading r = PreviewFinder.Find(p.Px, p.W, p.H, d.ControlsAt(k), dpi, false);
                    saw = saw ?? Saw(r);
                    if (r.Failure != null || Dims(r) || says != null && !r.Candidates.Exists(c => c.Kind.ToString() == says))
                        wrong = wrong ?? "theme " + theme + ", the interface at " + k * 100 + " % and the monitor at " + dpi * 100 / 96 + " %: " + Saw(r);
                }
            }
        Check(wrong == null, d.Name + ": left alone, at any two scalings", wrong ?? saw);
    }

    /// <summary>
    /// Of a new dialog, only a few places are copied at first: those that show whether it has drawn
    /// itself. They have to say the same as the whole picture.
    /// </summary>
    static void ProveFirst(Picture p, List<DialogControl> controls, int dpi, int odd, PreviewReading whole)
    {
        var few = new Picture(p.W, p.H, 0);
        foreach (Native.RECT r in PreviewFinder.PlacesOfProof(controls, p.W, p.H, dpi))
            for (int y = r.Top; y < r.Bottom; y++) Array.Copy(p.Px, y * p.W + r.Left, few.Px, y * p.W + r.Left, r.W);
        PreviewReading first = PreviewFinder.Find(few.Px, p.W, p.H, controls, dpi, true, null, odd, true);
        _proofs++;
        if (first.Failure != whole.Failure || first.Background != whole.Background || first.BackgroundShare != whole.BackgroundShare ||
            first.ControlsSeen != whole.ControlsSeen || first.OddEdges != whole.OddEdges || first.Candidates.Count > 0)
            _proofFailed = _proofFailed ?? p.W + "x" + p.H + " at " + dpi + " dpi: " + (first.Failure ?? "drawn") + ", and in the whole picture: " + (whole.Failure ?? "drawn");
    }

    static int _proofs;
    static string _proofFailed;

    /// <summary>
    /// What is covered in an open dialog, and when it is looked at again, through
    /// sequences of events that would take minutes with real windows. The clock
    /// starts just before the tick count wraps, as it does every 49.7 days.
    /// </summary>
    static void CoveringPreviews()
    {
        Console.WriteLine("  Keeping a preview covered");
        Console.WriteLine("  ------------------------------------------------------------------");

        Native.RECT a = MadeUpDialog.Rect(10, 10, 300, 350), none = new Native.RECT();
        var ok = MadeUpDialog.ImageSize().ControlsAt(1);
        int t = int.MaxValue - 100;

        // --- two looks ---------------------------------------------------
        var d = new DialogCovers(true, t);
        d.Resize(640, 374, t);
        d.Layout("A", ok, null, t);
        d.Take(See(PreviewKind.Picture, a), t);
        Check(d.Covers.Count == 0, "one look covers nothing: the dialog may still be drawing itself", null);
        Check(d.Pause(t, 5) == DialogCovers.SoonMs, "the second one follows at once", d.Pause(t, 5) + " ms");
        d.Take(See(PreviewKind.Picture, MadeUpDialog.Rect(10, 10, 300, 200)), t += 40);
        Check(d.Covers.Count == 0, "two looks that differ cover nothing either", null);
        d.Take(See(PreviewKind.Picture, a), t += 40);
        Check(!d.Settled, "and settle nothing", null);
        d.Take(new PreviewReading { Failure = "not drawn yet" }, t += 40);
        d.Take(See(PreviewKind.Picture, a), t += 40);
        Check(d.Covers.Count == 0, "nor do two with one between them that failed", Covers(d));
        PreviewReading before2 = See(PreviewKind.Picture, a);
        before2.Background = 0x323232;
        d.Take(before2, t += 40);
        Check(d.Covers.Count == 0, "nor two on different background colors", Covers(d));
        d.Take(See(PreviewKind.Picture, a), t += 40);
        d.Take(See(PreviewKind.Picture, a), t += 40);
        Check(Covered(d, a), "two that agree do", Covers(d));
        int id = d.Covers.Count == 0 ? 0 : d.Covers[0].Id;

        // --- it stays ----------------------------------------------------
        string left = null;
        foreach (PreviewKind kind in new[] { PreviewKind.Dark, PreviewKind.Black, PreviewKind.Flat, PreviewKind.Color, PreviewKind.List })
            for (int i = 0; i < 4; i++)
            {
                d.Take(See(kind, a), t += 5000);
                if (!Covered(d, a) || d.Covers[0].Id != id) left = left ?? kind.ToString();
            }
        Check(left == null, "a covered picture stays covered, whatever it shows from then on", left);
        Settle(d, See(PreviewKind.Picture, MadeUpDialog.Rect(10, 60, 300, 300)), ref t);
        Check(Covered(d, a), "also where a part of it has the dialog's own color for a while", Covers(d));
        Settle(d, See(PreviewKind.Dark, MadeUpDialog.Rect(100, 90, 80, 120)), ref t);
        Check(Covered(d, a), "or where a smaller picture is in its box", Covers(d));
        for (int i = 0; i < 3; i++) d.Take(See(PreviewKind.Shape, MadeUpDialog.Rect(10, 10, 300, 330)), t += 2000);
        Check(Covered(d, a), "or where so much of its edge has that color that it is no rectangle any more", Covers(d));
        d.Take(See(PreviewKind.Picture, MadeUpDialog.Rect(60, 80, 90, 90)), t += 2000);
        Check(d.Settled, "a picture that is moved about in its box is no reason to look more often", null);
        d.Take(new PreviewReading { Failure = "no clear background color" }, t += 40);
        d.Take(new PreviewReading { Failure = "no clear background color" }, t += 9000);
        Check(Covered(d, a), "a look that failed says nothing about it", Covers(d));

        PreviewReading several = See(PreviewKind.Picture, a);
        several.Candidates.Insert(0, new PreviewCandidate { Kind = PreviewKind.Frame, Rect = MadeUpDialog.Rect(0, 0, 330, 370), Inside = 44 });
        several.Candidates.Insert(0, new PreviewCandidate { Kind = PreviewKind.Flat, Rect = MadeUpDialog.Rect(4, 4, 320, 360), Inside = 99 });
        several.Candidates.Add(new PreviewCandidate { Kind = PreviewKind.Picture, Rect = MadeUpDialog.Rect(40, 40, 60, 60), Inside = 99 });
        Check(DialogCovers.Under(several, a) == several.Candidates[2] && DialogCovers.Under(several, MadeUpDialog.Rect(400, 10, 90, 90)) == null,
              "in the report, only that is dimmed, and not what is around it or in it", null);

        DialogCovers late = Covering(false, a, ok, ref t);
        late.Take(See(PreviewKind.Picker, a), t += 40);
        Check(late.Covers.Count == 0, "but not in the Color Picker, once its bar has been seen", Covers(late));

        DialogCovers grows = Covering(true, MadeUpDialog.Rect(50, 50, 200, 250), ok, ref t);
        Settle(grows, See(PreviewKind.Picture, a), ref t);
        Check(Covered(grows, a), "a cover grows with its picture", Covers(grows));
        t += DialogCovers.FinalMs;
        Settle(grows, See(PreviewKind.Picture, a), ref t);
        Native.RECT larger = MadeUpDialog.Rect(10, 10, 320, 352);
        Settle(grows, See(PreviewKind.Picture, larger), ref t);
        Check(Covered(grows, larger), "at any time", Covers(grows));

        // --- it goes -----------------------------------------------------
        Settle(d, See(PreviewKind.Picture, none), ref t);
        d.Take(See(PreviewKind.Picture, none), t += DialogCovers.EmptyMs - 41);
        Check(Covered(d, a), "an empty place is waited for: a preview is erased before it is drawn anew", Covers(d));
        Check(d.Pause(t, 5) <= 100, "and watched closely", d.Pause(t, 5) + " ms");
        d.Take(See(PreviewKind.Picture, a), t += 40);
        d.Take(See(PreviewKind.Picture, a), t += 40);
        Settle(d, See(PreviewKind.Picture, none), ref t);
        d.Take(See(PreviewKind.Picture, none), t += DialogCovers.EmptyMs - 41);
        Check(Covered(d, a), "each time anew, once it has been seen again", Covers(d));
        d.Take(See(PreviewKind.Picture, none), t += 100);
        Check(d.Covers.Count == 0, "a place that stays empty is uncovered", Covers(d));

        // --- resized by hand ---------------------------------------------
        d = Covering(true, a, ok, ref t);
        d.Resize(800, 500, t += 10);
        Check(Covered(d, MadeUpDialog.Rect(10, 10, 460, 476)),
              "a dialog resized by hand stretches the cover before the next look", Covers(d));
        d.Resize(700, 400, t += 10);
        d.Layout("A2", ok, null, t);
        d.Take(See(PreviewKind.Picture, MadeUpDialog.Rect(10, 10, 356, 372)), t += 40);
        d.Take(See(PreviewKind.Picture, MadeUpDialog.Rect(10, 10, 356, 372)), t += 40);
        Check(Covered(d, MadeUpDialog.Rect(10, 10, 356, 372)), "and two looks later it is exact again", Covers(d));
        d.Resize(300, 200, t += 10);
        Check(d.Covers.Count == 0 || d.Covers[0].Rect.Right <= 300 && !d.Covers[0].Rect.IsEmpty,
              "a cover never reaches out of the dialog", Covers(d));

        // The application moves its controls a moment later. The cover has grown over them.
        foreach (bool byHand in new[] { true, false })
        {
            d = Covering(byHand, a, ok, ref t);
            d.Resize(860, 534, t += 10);
            if (!byHand) d.Covers[0].Rect = MadeUpDialog.Rect(10, 10, 520, 510);
            d.Layout("B1", ok, null, t += 5);
            Check((d.Covers.Count == 1) == byHand, byHand ? "controls that have yet to move do not uncover it" :
                  "in a dialog that cannot be resized by hand, they do: that is another page of it", Covers(d));
        }
        d = Covering(true, a, ok, ref t);
        d.Resize(860, 534, t += 10);
        d.Layout("B1", ok, null, t += DialogCovers.RearrangeMs);
        Check(d.Covers.Count == 0, "and so do controls that stay in its place", Covers(d));

        // The application paints a while after the last step. Until then, the old picture
        // is in the window, and it is larger here.
        d = Covering(true, a, ok, ref t);
        d.Resize(560, 340, t += 10);
        d.Layout("A3", ok, null, t);
        Native.RECT stale = MadeUpDialog.Rect(10, 10, 300, 330), now = MadeUpDialog.Rect(10, 10, 220, 316);
        Settle(d, See(PreviewKind.Picture, stale), ref t);
        Settle(d, See(PreviewKind.Picture, now), ref t);
        Check(Covered(d, now), "a dialog that is painted late after that ends up with an exact cover, too", Covers(d));
        t += DialogCovers.FinalMs;
        Settle(d, See(PreviewKind.Picture, now), ref t);
        Settle(d, See(PreviewKind.Picture, MadeUpDialog.Rect(10, 60, 220, 266)), ref t);
        Check(Covered(d, now), "and once the layout has been the same for a while, that does not shrink any more", Covers(d));

        d = Covering(true, a, ok, ref t);
        d.Resize(640, 380, t += 10);
        Settle(d, See(PreviewKind.List, MadeUpDialog.Rect(10, 10, 300, 356)), ref t);
        Check(d.Covers.Count == 0, "a list in its place at the new size uncovers it", Covers(d));
        d = new DialogCovers(true, t);
        d.Resize(640, 374, t);
        d.Layout("A", ok, null, t);
        d.Take(See(PreviewKind.Picture, a), t += 40);
        d.Resize(641, 374, t += 5);
        d.Take(See(PreviewKind.Picture, a), t += 40);
        Check(d.Covers.Count == 0, "two looks at different sizes confirm nothing", Covers(d));

        d = Covering(false, a, ok, ref t);
        d.Resize(640, 600, t += 10);
        Check(Covered(d, a), "in a dialog that only makes room for more controls, it keeps its place", Covers(d));

        d = new DialogCovers(true, t);
        d.Resize(640, 374, t);
        d.Layout("A", ok, null, t);
        Native.RECT before = MadeUpDialog.Rect(10, 10, 150, 200), after = MadeUpDialog.Rect(170, 10, 150, 200);
        Settle(d, See(PreviewKind.Picture, before, after), ref t);
        Check(d.Covers.Count == 2, "two pictures side by side are both covered", Covers(d));
        d.Resize(800, 500, t += 10);
        Check(d.Covers.Count == 2 && d.Covers[0].Rect.Right <= d.Covers[1].Rect.Left,
              "and do not run into each other when the dialog is resized", Covers(d));
        Settle(d, See(PreviewKind.Picture, MadeUpDialog.Rect(10, 10, 310, 200), before, after), ref t);
        Check(Covered(d, MadeUpDialog.Rect(10, 10, 310, 200)), "nor is a spot ever covered twice", Covers(d));

        // --- another layout ----------------------------------------------
        var here = new List<DialogControl>();
        for (int i = 0; i < 3; i++) here.Add(new DialogControl { Rect = MadeUpDialog.Rect(40, 40 + 30 * i, 100, 20) });
        d.Layout("B", here, null, t += DialogCovers.RearrangeMs);
        Check(d.Covers.Count == 0, "controls that take its place uncover it at once", Covers(d));

        d = Covering(false, a, ok, ref t);
        d.Layout("B", ok, null, t += 10);
        Settle(d, See(PreviewKind.Picture, none), ref t);
        Check(Covered(d, a), "after another change of layout, an empty place is waited for as well", Covers(d));
        d.Take(See(PreviewKind.Picture, none), t += DialogCovers.EmptyAfterChangeMs);
        Check(d.Covers.Count == 0, "but not for long", DialogCovers.EmptyAfterChangeMs + " ms");

        d = Covering(false, a, ok, ref t);
        d.Layout("B", ok, null, t += 10);
        Settle(d, See(PreviewKind.List, a), ref t);
        Check(d.Covers.Count == 0, "and a list or a color field in its place then uncovers it", Covers(d));

        d = Covering(false, a, ok, ref t);
        id = d.Covers[0].Id;
        d.Layout("B", ok, new List<Native.RECT> { a }, t += 10);
        Check(d.Covers.Count == 1 && d.Covers[0].Id == id, "a place that is covered and remembered keeps its overlay", null);

        d = Covering(false, a, ok, ref t);
        Native.RECT beside = MadeUpDialog.Rect(260, 10, 300, 350);
        Settle(d, See(PreviewKind.Picture, beside), ref t);
        Check(Covered(d, beside), "a picture that has moved takes its cover along: two on one spot would dim it twice", Covers(d));

        // --- found before it was drawn -----------------------------------
        d = Covering(false, a, ok, ref t);
        PreviewReading other = See(PreviewKind.Picture, none);
        other.Background = 0x323232;
        Settle(d, other, ref t);
        d.Take(other, t += DialogCovers.EmptyAfterChangeMs);
        Check(d.Covers.Count == 0, "what was found on another background color was not in this dialog", Covers(d));
        foreach (PreviewKind kind in new[] { PreviewKind.Flat, PreviewKind.Dark, PreviewKind.List, PreviewKind.Shape })
        {
            d = Covering(false, a, ok, ref t);
            other = See(kind, a);
            other.Background = 0x323232;
            Settle(d, other, ref t);
            d.Take(other, t += 40);
            if (d.Covers.Count > 0) left = left ?? kind.ToString();
        }
        Check(left == null, "and nothing else in its place keeps the cover, as it would in a dialog that had drawn itself", left);

        // Half drawn: a blank part hangs together with the preview, and is there long enough to be
        // final. The edge it reaches to says so.
        Native.RECT all = MadeUpDialog.Rect(0, 0, 310, 374);
        foreach (bool drawnLater in new[] { true, false })
        {
            d = Covering(true, all, ok, ref t);
            t += DialogCovers.FinalMs;
            PreviewReading half = See(PreviewKind.Picture, all), exact = See(PreviewKind.Picture, a);
            half.OddEdges = 1 | 2 | 8;
            exact.OddEdges = drawnLater ? 0 : half.OddEdges;
            Settle(d, half, ref t);
            Settle(d, exact, ref t);
            d.Take(exact, t += 40);
            Check(Covered(d, drawnLater ? a : all), drawnLater ? "what was found before all of the dialog had drawn itself shrinks to what is there"
                                                               : "without such a sign, a smaller picture is no reason for that", Covers(d));
        }

        // --- remembered --------------------------------------------------
        d = new DialogCovers(false, t);
        d.Resize(640, 374, t);
        d.Layout("A", ok, new List<Native.RECT> { a }, t);
        Check(Covered(d, a), "a dialog of a shape seen before is covered before the first look", Covers(d));
        Settle(d, See(PreviewKind.Dark, a), ref t);
        Check(Covered(d, a), "and stays so, although this time the picture is dark", Covers(d));

        d = new DialogCovers(false, t);
        d.Resize(640, 374, t);
        d.Layout("A", ok, new List<Native.RECT> { a }, t);
        Settle(d, See(PreviewKind.Picture, none), ref t);
        Check(Covered(d, a), "nothing drawn there yet is no reason to uncover it", Covers(d));
        Settle(d, See(PreviewKind.Frame, a), ref t);
        Check(Covered(d, a), "nor is its empty outline", Covers(d));
        Settle(d, See(PreviewKind.Color, a), ref t);
        Check(d.Covers.Count == 0, "but a color field there is: what was remembered was another dialog", Covers(d));

        d = new DialogCovers(false, t);
        d.Resize(640, 374, t);
        d.Layout("A", ok, new List<Native.RECT> { a }, t);
        Settle(d, See(PreviewKind.Shape, MadeUpDialog.Rect(10, 10, 300, 330)), ref t);
        Check(Covered(d, a), "a picture with ragged edges, on the other hand, keeps it", Covers(d));
        d = new DialogCovers(false, t);
        d.Resize(640, 374, t);
        d.Layout("A", ok, new List<Native.RECT> { a }, t);
        Settle(d, See(PreviewKind.Flat, MadeUpDialog.Rect(300, 0, 330, 374)), ref t);
        Check(Covered(d, a), "something that only touches the place does not take it", Covers(d));

        d = new DialogCovers(false, t);
        d.Resize(640, 374, t);
        d.Layout("A", ok, new List<Native.RECT> { a }, t);
        d.Take(new PreviewReading { Failure = "not drawn yet" }, t += 40);
        d.Take(new PreviewReading { Failure = "not drawn yet" }, t += DialogCovers.UndrawnMs);
        Check(Covered(d, a), "a dialog that takes its time to draw itself keeps what is remembered", Covers(d));
        Settle(d, See(PreviewKind.Picture, none), ref t);
        Check(Covered(d, a), "also when its preview is drawn last", Covers(d));
        d.Layout("B", ok, null, t);
        d.Take(new PreviewReading { Failure = "reads as black" }, t += 40);
        d.Take(new PreviewReading { Failure = "reads as black" }, t += DialogCovers.FaithMs);
        Check(d.Covers.Count == 0, "but one that cannot be read at all does not keep it on faith", Covers(d));

        // --- how often ---------------------------------------------------
        d = new DialogCovers(false, t);
        d.Resize(640, 374, t);
        d.Layout("A", ok, null, t);
        int opened = t, looks = 0, longest = 0;
        for (; t - opened < 6000; looks++)
        {
            d.Take(See(PreviewKind.Picture, none), t);
            int pause = d.Pause(t, 5), age = t - opened;
            if (pause > Math.Max(DialogCovers.SoonMs, age / 4)) longest = pause;
            t += pause;
        }
        Check(longest == 0 && looks < 40, "a dialog without a preview is looked at less and less often",
              looks + " times in 6 s, never later than a quarter of its age");
        Check(d.Pause(t, 5) == DialogCovers.SeldomMs, "and then only now and then", d.Pause(t, 5) + " ms");

        d = new DialogCovers(false, t);
        d.Resize(640, 374, t);
        d.Layout("A", ok, null, t);
        opened = t; looks = 0;
        int hasty = 0;
        for (; t - opened < 20000; looks++)      // never the same twice
        {
            d.Take(See(PreviewKind.Picture, MadeUpDialog.Rect(10, 10, 300, 100 + looks % 200)), t);
            int pause = d.Pause(t, 5);
            if (t - opened > 2100 && pause < 300) hasty++;
            t += pause;
        }
        Check(d.Covers.Count == 0 && hasty == 0, "one that never holds still is not chased for longer than two seconds",
              looks + " looks in 20 s");

        // Another place for a control 20 times a second, and the same picture all the time.
        d = new DialogCovers(false, t);
        d.Resize(640, 374, t);
        opened = t; hasty = 0;
        for (int i = 0; t - opened < 10000; i++, t += 50)
        {
            d.Layout("moves " + i, ok, null, t);
            d.Take(See(PreviewKind.Picture, a), t);
            if (t - opened > 2100 && d.Pause(t, 5) < DialogCovers.LaterMs) hasty++;
        }
        Check(hasty == 0 && d.Pause(t, 5) == DialogCovers.LaterMs, "nor one whose controls keep moving, and it is not forgotten either",
              d.Pause(t, 5) + " ms after 10 s");
        d.Layout("at rest", ok, null, t);
        d.Take(See(PreviewKind.Picture, a), t += DialogCovers.StillMs);
        Check(d.Pause(t, 5) == DialogCovers.SoonMs, "once they have come to rest, a look is confirmed at once", d.Pause(t, 5) + " ms");
        d.Take(See(PreviewKind.Picture, a), t += DialogCovers.SoonMs);
        Check(Covered(d, a), "and the preview is covered", Covers(d));
        d.Layout("another one", ok, null, t += DialogCovers.StillMs);
        Check(d.Pause(t, 5) == DialogCovers.SoonMs, "and from then on, another layout is looked at at once again", d.Pause(t, 5) + " ms");

        d = new DialogCovers(false, t);
        d.Resize(640, 374, t);
        d.Layout("A", ok, null, t);
        Check(d.Pause(t, 90) == 180, "a look that is expensive slows down even the first ones", "after 90 ms, " + d.Pause(t, 90) + " ms");
        Settle(d, See(PreviewKind.Picture, none), ref t);
        Check(d.Pause(t + 3000, 300) == 1200, "and those in a dialog without a preview", "after 300 ms, " + d.Pause(t + 3000, 300) + " ms");

        d = Covering(false, a, ok, ref t);
        Check(d.Pause(t, 5) == DialogCovers.LaterMs, "a covered one is looked at now and then", d.Pause(t, 5) + " ms");
        Check(d.Pause(t, 90) >= 1800, "and less often when a look is expensive", "after 90 ms, " + d.Pause(t, 90) + " ms");
        Check(d.Pause(t + 7000, 200) == 4000, "also later on", "after 200 ms, " + d.Pause(t + 7000, 200) + " ms");
        DialogCovers empty = Covering(false, a, ok, ref t);
        Settle(empty, See(PreviewKind.Picture, none), ref t);
        Check(empty.Pause(t, 50) == 1000, "and also while its place is empty", "after 50 ms, " + empty.Pause(t, 50) + " ms");
        t += DialogCovers.NewForMs;
        Check(d.Pause(t, 5) == DialogCovers.SeldomMs, "seldom once it has been open for a while", d.Pause(t, 5) + " ms");
        d.Take(See(PreviewKind.Picture, MadeUpDialog.Rect(320, 10, 200, 200), a), t);
        Check(d.Pause(t, 5) == DialogCovers.SoonMs, "a look that finds something new is confirmed at once", d.Pause(t, 5) + " ms");
        d = Covering(false, a, ok, ref t);
        d.Layout("B", ok, null, t += DialogCovers.NewForMs);
        Check(d.Pause(t, 5) == DialogCovers.SoonMs, "and so is another layout", d.Pause(t, 5) + " ms");
        d = Covering(true, a, ok, ref t);
        d.Resize(700, 400, t += 60000);
        Check(d.Pause(t, 5) == DialogCovers.SoonMs, "and another size", d.Pause(t, 5) + " ms");
        d = new DialogCovers(false, t);
        d.Resize(640, 374, t);
        d.Layout("A", ok, null, t);
        d.Take(new PreviewReading { Failure = "not drawn yet" }, t += 2 * DialogCovers.UndrawnMs);
        d.Take(See(PreviewKind.Picture, a), t += 40);
        Check(d.Pause(t, 5) == DialogCovers.SoonMs, "and so is the first picture of a dialog that took long to draw itself",
              d.Pause(t, 5) + " ms");

        t = int.MaxValue - 1000;
        d = Covering(false, a, ok, ref t);
        int young = d.Pause(unchecked(t + 3000), 5), old = d.Pause(unchecked(t + DialogCovers.NewForMs), 5);
        Check(young == DialogCovers.LaterMs && old == DialogCovers.SeldomMs, "all of it also when the tick count wraps in between",
              young + " ms, then " + old + " ms");
    }

    /// <summary>A look that found solid rectangles of one kind. An empty one is
    /// left out.</summary>
    static PreviewReading See(PreviewKind kind, params Native.RECT[] rects)
    {
        var r = new PreviewReading();
        foreach (var x in rects)
            if (!x.IsEmpty)
                r.Candidates.Add(new PreviewCandidate { Kind = kind, Rect = x, Inside = kind == PreviewKind.Frame ? 5 : 90 });
        return r;
    }

    /// <summary>Two looks in a row that find the same.</summary>
    static void Settle(DialogCovers d, PreviewReading r, ref int t)
    { d.Take(r, t += 40); d.Take(r, t += 40); }

    static DialogCovers Covering(bool stretches, Native.RECT a, IList<DialogControl> controls, ref int t)
    {
        var d = new DialogCovers(stretches, t);
        d.Resize(640, 374, t);
        d.Layout("A", controls, null, t);
        Settle(d, See(PreviewKind.Picture, a), ref t);
        return d;
    }

    static bool Covered(DialogCovers d, Native.RECT r) { return d.Covers.Count == 1 && d.Covers[0].Rect.Same(r); }

    static string Covers(DialogCovers d)
    {
        string s = "";
        foreach (var c in d.Covers) s += (s == "" ? "" : ", ") + c.Rect;
        return s == "" ? "nothing covered" : s;
    }

    // ------------------------------------------------------------- parsing

    static void Parsing()
    {
        Console.WriteLine("  Hotkey parsing");
        Console.WriteLine("  ------------------------------------------------------------------");

        // Accepted forms, with the canonical text each should print back as.
        string[,] good =
        {
            { "Ctrl+Alt+N",        "Ctrl+Alt+N" },
            { "ctrl+alt+n",        "Ctrl+Alt+N" },
            { "  Ctrl + Alt + N ", "Ctrl+Alt+N" },
            { "Ctrl+Alt+Up",       "Ctrl+Alt+Up" },
            { "Ctrl+Shift+F9",     "Ctrl+Shift+F9" },
            { "Win+Alt+D",         "Alt+Win+D" },
            { "Ctrl+Alt+Num5",     "Ctrl+Alt+Num5" },
            { "Ctrl+Alt+VK:0x4E",  "Ctrl+Alt+N" },     // raw code, layout-proof
            { "Alt+Space",         "Alt+Space" },
            { "Ctrl+Alt+PgDn",     "Ctrl+Alt+PageDown" },
            { "Ctrl+Alt+PageDown", "Ctrl+Alt+PageDown" },
            { "Ctrl+Alt+Esc",      "Ctrl+Alt+Esc" },
            { "Ctrl+Alt+NumAdd",   "Ctrl+Alt+NumAdd" },
        };
        for (int i = 0; i < good.GetLength(0); i++)
        {
            HotkeySpec s; string err;
            bool ok = HotkeySpec.TryParse(good[i, 0], out s, out err);
            string got = ok ? s.ToString() : "(" + err + ")";
            bool matches = ok && got == good[i, 1];
            Check(matches, "parse \"" + good[i, 0] + "\"", "-> " + got);
        }

        // Rejected forms. Each must come back with a reason, never an exception.
        string[] bad = { "", "Ctrl", "Ctrl+Alt", "N", "F5", "Ctrl+Alt+Nonsense",
                         "Ctrl+Alt+N+M", "%%%", "VK:0x999" };
        foreach (string b in bad)
        {
            HotkeySpec s; string err;
            bool ok = HotkeySpec.TryParse(b, out s, out err);
            Check(!ok, "reject \"" + b + "\"", ok ? "ACCEPTED as " + s : err);
        }

        // Round trip: whatever we print must parse back to the same thing, or the
        // settings file would drift every time it is saved and reloaded.
        foreach (string t in new[] { "Ctrl+Alt+N", "Ctrl+Alt+Up", "Ctrl+Alt+Down",
                                     "Ctrl+Alt+Q", "Ctrl+Shift+Alt+F12", "Ctrl+Alt+NumPad0" })
        {
            HotkeySpec a, b2; string e1, e2;
            bool ok = HotkeySpec.TryParse(t, out a, out e1) &&
                      HotkeySpec.TryParse(a.ToString(), out b2, out e2) &&
                      a.Mods == b2.Mods && a.Vk == b2.Vk;
            Check(ok, "round trip \"" + t + "\"", ok ? a.ToString() : "drifted");
        }

        // The AltGr warning must fire on Ctrl+Alt+<printable> and nowhere else,
        // or it is either useless or noise.
        var altgr = new[] { "Ctrl+Alt+N", "Ctrl+Alt+5", "Ctrl+Alt+Period" };
        var safe = new[] { "Ctrl+Alt+F9", "Ctrl+Alt+Num5", "Ctrl+Alt+Up",
                           "Ctrl+Shift+N", "Win+Alt+N" };
        foreach (string t in altgr)
        {
            HotkeySpec s; string e;
            HotkeySpec.TryParse(t, out s, out e);
            Check(s.CollidesWithAltGr, "AltGr warning fires for " + t, null);
        }
        foreach (string t in safe)
        {
            HotkeySpec s; string e;
            HotkeySpec.TryParse(t, out s, out e);
            Check(!s.CollidesWithAltGr, "AltGr warning stays quiet for " + t, null);
        }
    }

    // -------------------------------------------------------- registration

    /// <summary>Change one binding; null, or the reason it was refused.</summary>
    static string Rebind(HotkeyManager mgr, HotkeyBinding b, HotkeySpec to)
    {
        var want = new Dictionary<HotkeyBinding, HotkeySpec>();
        want[b] = to;
        var refused = mgr.RebindAll(want);
        return refused.Count == 0 ? null : refused[0];
    }

    static void Registration()
    {
        Console.WriteLine("  Hotkey registration (against the real Win32 API)");
        Console.WriteLine("  ------------------------------------------------------------------");

        var mgr = new HotkeyManager(id => { });
        var a = new HotkeyBinding(101, "test.a", "Test A", "Ctrl+Alt+Shift+F9", true);
        HotkeySpec sp; string err;
        HotkeySpec.TryParse(a.Default, out sp, out err);
        a.Spec = sp;
        mgr.Add(a);
        int failed = mgr.RegisterAll();
        Check(failed == 0 && a.Registered, "register an unused combination",
              a.Registered ? a.Spec.ToString() : a.Error);

        // A SECOND owner of the same combination must be refused, and must say so.
        var mgr2 = new HotkeyManager(id => { });
        var b = new HotkeyBinding(102, "test.b", "Test B", "Ctrl+Alt+Shift+F9", true);
        b.Spec = sp;
        mgr2.Add(b);
        mgr2.RegisterAll();
        Check(!b.Registered && b.Error != null,
              "a combination already taken is refused, with a reason",
              b.Error ?? "REGISTERED ANYWAY - a silent double registration");

        // Rebinding onto a taken combination must fail AND leave the old one live.
        var c = new HotkeyBinding(103, "test.c", "Test C", "Ctrl+Alt+Shift+F10", true);
        HotkeySpec spc; HotkeySpec.TryParse(c.Default, out spc, out err);
        c.Spec = spc;
        mgr2.Add(c);
        mgr2.RegisterAll();
        bool cWas = c.Registered;
        string rerr = Rebind(mgr2, c, sp);               // onto the taken one
        Check(rerr != null && c.Spec.ToString() == "Ctrl+Alt+Shift+F10" && c.Registered,
              "a rejected rebind reverts and keeps the previous shortcut working",
              (cWas ? "" : "(was not registered to begin with) ") +
              "spec=" + c.Spec + " registered=" + c.Registered + " err=" + rerr);

        // A successful rebind must release the old combination, or Abode Night View
        // would leak registrations and eventually hold keys nobody asked for.
        HotkeySpec spd; HotkeySpec.TryParse("Ctrl+Alt+Shift+F11", out spd, out err);
        rerr = Rebind(mgr2, c, spd);
        bool ok2 = rerr == null;
        var probe = new HotkeyManager(id => { });
        var p = new HotkeyBinding(104, "test.p", "Probe", "Ctrl+Alt+Shift+F10", true);
        p.Spec = spc;
        probe.Add(p);
        probe.RegisterAll();
        Check(ok2 && p.Registered, "a successful rebind releases the old combination",
              ok2 ? (p.Registered ? "old combination is free again" : "STILL HELD: " + p.Error)
                  : "rebind failed: " + rerr);
        probe.Dispose();

        // Dispose must release everything.
        mgr.Dispose(); mgr2.Dispose();
        var after = new HotkeyManager(id => { });
        var q = new HotkeyBinding(105, "test.q", "Probe2", "Ctrl+Alt+Shift+F9", true);
        q.Spec = sp;
        after.Add(q);
        after.RegisterAll();
        Check(q.Registered, "Dispose releases every registration",
              q.Registered ? null : q.Error);
        after.Dispose();

        Together();

        // The editor is only ever reached by clicking a tray menu item, so a
        // constructor or layout fault in it would never show up in any other test.
        // Build it, realize its handle, lay it out, and take it down again.
        try
        {
            var mgr3 = new HotkeyManager(id => { });
            foreach (var name in new[] { "toggle", "brighter", "darker", "quit" })
            {
                var bind = new HotkeyBinding(200 + name.Length, "hotkey." + name, name,
                                             "Ctrl+Alt+Shift+F" + (13 + name.Length), true);
                HotkeySpec s3; string e3;
                HotkeySpec.TryParse("Ctrl+Alt+N", out s3, out e3);
                bind.Spec = s3;
                mgr3.Add(bind);
            }
            using (var dlg = new HotkeyEditor(mgr3))
            {
                dlg.Show();
                for (int i = 0; i < 30; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(10); }
                bool laidOut = dlg.ClientSize.Width > 100 && dlg.ClientSize.Height > 100;
                Check(laidOut, "the Shortcuts dialog builds, lays out and closes",
                      "client size " + dlg.ClientSize.Width + "x" + dlg.ClientSize.Height);

                // The reported fault was text that read as cut off. Whatever
                // the label says, the window has to be wide enough to draw all
                // of it, and every line has to fit inside the label.
                // PreferredSize is WinForms' OWN answer to "how big does this
                // label need to be", wrapping included. Measuring the text a
                // second way here would only test that two measurements agree.
                bool fits = true; string worst = null;
                foreach (Control ctl in Walk(dlg))
                {
                    var lbl = ctl as Label;
                    if (lbl == null || !lbl.AutoSize) continue;
                    Size need = lbl.PreferredSize;
                    if (need.Width <= lbl.Width && need.Height <= lbl.Height) continue;
                    fits = false;
                    worst = "\"" + lbl.Text.Substring(0, Math.Min(30, lbl.Text.Length)) +
                            "...\" needs " + need.Width + "x" + need.Height +
                            ", has " + lbl.Width + "x" + lbl.Height;
                }
                Check(fits, "and every line of its text fits inside the window",
                      worst ?? "all labels fit");

                // The explanation is a RichLabel so that Esc and Backspace can
                // be set apart from the sentence they are in. What has to be
                // true of it: the markup is markup and not something the reader
                // sees, and the reader sees the sentences we think they see.
                RichLabel blurb = null;
                foreach (Control ctl in Walk(dlg))
                { var r = ctl as RichLabel; if (r != null) { blurb = r; break; } }

                Check(blurb != null, "the explanation is a RichLabel", null);
                if (blurb != null)
                {
                    Check(blurb.Text.Contains("<i>Esc</i>") && blurb.Text.Contains("<i>Backspace</i>"),
                          "with the key names marked up for italics", null);
                    Check(blurb.PlainText.IndexOf('<') < 0,
                          "and no markup left anywhere in what is read out", blurb.PlainText);
                    Check(blurb.PlainText.Contains("Esc cancels that row.") &&
                          blurb.PlainText.Contains("Backspace clears it.") &&
                          blurb.PlainText.Contains("By default, nothing is bound."),
                          "the three things it has to say are all in it", null);
                }

                // The standing note about Apply is gone: an error is reported
                // when there IS one, not pre-announced on every visit.
                bool preannounced = false;
                foreach (Control ctl in Walk(dlg))
                    if ((ctl.Text ?? "").IndexOf("can only be known by trying it",
                                                 StringComparison.Ordinal) >= 0) preannounced = true;
                Check(!preannounced, "and nothing warns about failures that have not happened", null);

                // All four rows ask for one combination here. That used to be
                // reported as taken by another application.
                string said = "";
                foreach (Control ctl in Walk(dlg))
                { var apply = ctl as Button; if (apply != null && apply.Text == "Apply") apply.PerformClick(); }
                foreach (Control ctl in Walk(dlg))
                    if ((ctl.Text ?? "").StartsWith("No shortcut was changed.")) said = ctl.Text;
                Check(dlg.DialogResult == DialogResult.None && said.Contains("Two actions share Ctrl+Alt+N.") &&
                      !said.Contains("another application"),
                      "two rows asking for one combination are told so, and nothing is registered",
                      said.Replace("\n", " "));

                // Tab is how a window is used without a mouse. IsInputKey is
                // what decides whether a key reaches the box or moves the focus.
                Control keys = null;
                foreach (Control ctl in Walk(dlg)) if (ctl is TextBox) { keys = ctl; break; }
                var takes = keys.GetType().GetMethod("IsInputKey", System.Reflection.BindingFlags.Instance |
                                                                   System.Reflection.BindingFlags.NonPublic);
                Func<Keys, bool> box = k => (bool)takes.Invoke(keys, new object[] { k });
                Check(!box(Keys.Tab) && !box(Keys.Shift | Keys.Tab),
                      "Tab and Shift+Tab move between the boxes instead of being captured", null);
                Check(box(Keys.Control | Keys.Tab) && box(Keys.Left) && box(Keys.Return) && box(Keys.Escape),
                      "and every other key still reaches the box", null);

                dlg.Close();
            }
            mgr3.Dispose();
        }
        catch (Exception ex)
        {
            Check(false, "the Shortcuts dialog builds, lays out and closes",
                  ex.GetType().Name + ": " + ex.Message);
        }

        RichText();

        // Nothing is bound out of the box, which makes "unset" the SHIPPED state
        // rather than an error case. It has to be distinguishable from "asked
        // for and refused" everywhere it is reported, or the first thing a new
        // user sees is a warning that four shortcuts are unavailable.
        var blank = new HotkeyManager(id => { });
        var u = new HotkeyBinding(107, "test.u", "Unset", "", true);
        HotkeySpec none; string ne;
        HotkeySpec.TryParse("", out none, out ne);
        u.Spec = none;
        blank.Add(u);
        int blankFailures = blank.RegisterAll();
        Check(u.Unset && !u.Registered && !u.Failed && u.Error == null,
              "an unbound action is unset, not failed", "Error=" + (u.Error ?? "(null)"));
        Check(blankFailures == 0,
              "and it is not counted as a shortcut the user did not get", null);

        // Clearing a binding has to actually clear it. This used to fall through
        // to Register, come back false, and silently restore the old
        // combination -- so a shortcut could be set and never unset.
        HotkeySpec keep; HotkeySpec.TryParse("Ctrl+Alt+Shift+F14", out keep, out err);
        var v = new HotkeyBinding(108, "test.v", "Clearable", "Ctrl+Alt+Shift+F14", true);
        v.Spec = keep;
        var live = new HotkeyManager(id => { });
        live.Add(v);
        live.RegisterAll();
        bool clearedOk = Rebind(live, v, new HotkeySpec()) == null;
        Check(clearedOk && v.Unset && !v.Registered,
              "clearing a bound shortcut clears it rather than restoring the old one",
              v.Spec.ToString());
        live.Dispose();
        blank.Dispose();

        // The layout probe must not fire on a combination this keyboard cannot
        // produce with AltGr, and must not throw on any input. What it answers
        // depends on the layout loaded right now, so the assertion is that it
        // answers at all and stays quiet where AltGr is not even involved.
        string typed;
        HotkeySpec plainShift; HotkeySpec.TryParse("Ctrl+Shift+F9", out plainShift, out err);
        Check(!plainShift.AltGrIsUsedHere(out typed),
              "the live-layout AltGr probe stays quiet where there is no Ctrl+Alt", null);
        HotkeySpec fkey; HotkeySpec.TryParse("Ctrl+Alt+F9", out fkey, out err);
        Check(!fkey.AltGrIsUsedHere(out typed),
              "and on a function key, which is not an AltGr character on any layout", null);
        HotkeySpec letter; HotkeySpec.TryParse("Ctrl+Alt+N", out letter, out err);
        letter.AltGrIsUsedHere(out typed);          // must not throw whatever it answers
        Check(true, "and it answers for Ctrl+Alt+<letter> without throwing",
              typed == null ? "this layout types nothing there" : "this layout types \"" + typed + "\"");
    }

    /// <summary>
    /// What the Shortcuts window asks of the manager: let go of everything while
    /// it is open, then take a set of changes together or not at all.
    /// </summary>
    static void Together()
    {
        string err;
        HotkeySpec k1, k2, k3;
        HotkeySpec.TryParse("Ctrl+Alt+Shift+F15", out k1, out err);
        HotkeySpec.TryParse("Ctrl+Alt+Shift+F16", out k2, out err);
        HotkeySpec.TryParse("Ctrl+Alt+Shift+F17", out k3, out err);

        var other = new HotkeyManager(id => { });
        var held = new HotkeyBinding(120, "test.held", "Held", "", true) { Spec = k3 };
        other.Add(held);
        other.RegisterAll();

        var mgr = new HotkeyManager(id => { });
        var one = new HotkeyBinding(121, "test.one", "One", "", true) { Spec = k1 };
        var two = new HotkeyBinding(122, "test.two", "Two", "", true) { Spec = k2 };
        mgr.Add(one); mgr.Add(two);
        mgr.RegisterAll();

        mgr.Suspend();
        var visitor = new HotkeyManager(id => { });
        var v = new HotkeyBinding(123, "test.visitor", "Visitor", "", true) { Spec = k1 };
        visitor.Add(v);
        visitor.RegisterAll();
        Check(v.Registered && !one.Registered && !two.Registered,
              "Suspend lets go of every shortcut, so the window can receive the keys", v.Error);
        Check(!mgr.Summary().Contains("NOT REGISTERED"),
              "and the diagnostics report does not call that a failure", mgr.Summary().Trim());
        visitor.Dispose();
        mgr.RegisterAll();
        Check(one.Registered && two.Registered && !mgr.Suspended,
              "RegisterAll takes them back when it closes", one.Error ?? two.Error);

        var want = new Dictionary<HotkeyBinding, HotkeySpec>();
        want[one] = k2; want[two] = k1;
        var refused = mgr.RebindAll(want);
        Check(refused.Count == 0 && one.Registered && two.Registered &&
              one.Spec.ToString() == k2.ToString() && two.Spec.ToString() == k1.ToString(),
              "two actions can exchange their shortcuts", string.Join(" ", refused.ToArray()));

        // One of the two changes is possible and the other is not.
        HotkeySpec free; HotkeySpec.TryParse("Ctrl+Alt+Shift+F18", out free, out err);
        want.Clear(); want[one] = free; want[two] = k3;
        refused = mgr.RebindAll(want);
        Check(refused.Count == 1 && refused[0].StartsWith("Two (Ctrl+Alt+Shift+F17)") &&
              one.Registered && two.Registered &&
              one.Spec.ToString() == k2.ToString() && two.Spec.ToString() == k1.ToString(),
              "one refused change leaves every shortcut as it was", string.Join(" ", refused.ToArray()));

        // A shortcut that was already unavailable is not part of the question.
        var stuck = new HotkeyBinding(124, "test.stuck", "Stuck", "", true) { Spec = k3 };
        mgr.Add(stuck);
        want.Clear(); want[one] = free;
        refused = mgr.RebindAll(want);
        Check(refused.Count == 0 && one.Registered && one.Spec.ToString() == free.ToString() && stuck.Failed,
              "and one that was unavailable before does not block the others", string.Join(" ", refused.ToArray()));

        mgr.Dispose(); other.Dispose();
        Check(mgr.RegisterAll() == 0 && !one.Registered,
              "nothing is registered again once the program is exiting", null);
    }

    /// <summary>
    /// Every window at every scaling. A machine at 150% differs from this one in
    /// two ways: its default font is larger, and WinForms multiplies the sizes of
    /// a form that declares what they were written for. Both are done by hand
    /// here, the second only where the form declares it, because the build server
    /// runs at 100%, where a window that never scales looks perfect.
    /// </summary>
    static void Scaling()
    {
        Console.WriteLine("  The windows at 100% to 200% scaling");
        Console.WriteLine("  ------------------------------------------------------------------");

        var mgr = new HotkeyManager(id => { });
        mgr.Add(new HotkeyBinding(130, "hotkey.toggle", "Toggle", "", true));
        mgr.Add(new HotkeyBinding(131, "hotkey.brighter", "Brighter (-5%)", "", false));
        var windows = new Dictionary<string, Func<Form>>
        {
            { "Schedule", () => new ScheduleDialog(new NightSchedule()) },
            { "Strength", () => new StrengthDialog(55) },
            { "Shortcuts", () => new HotkeyEditor(mgr) },
        };
        foreach (var w in windows)
        {
            string cut = null;
            foreach (float k in new[] { 1f, 1.25f, 1.5f, 1.75f, 2f })
                using (Form f = w.Value())
                {
                    Font plain = f.Font;
                    f.Font = new Font(plain.FontFamily, plain.SizeInPoints * k, plain.Style);
                    if (f.AutoScaleMode == AutoScaleMode.Dpi) f.Scale(new SizeF(k, k));
                    f.PerformLayout();
                    foreach (Control ctl in Walk(f))
                    {
                        var lbl = ctl as Label;
                        if (lbl == null || cut != null) continue;
                        Size need = lbl.AutoSize ? lbl.PreferredSize
                            : TextRenderer.MeasureText(lbl.Text, lbl.Font, new Size(lbl.Width, int.MaxValue),
                                                       TextFormatFlags.WordBreak);
                        bool covered = false;
                        foreach (Control o in lbl.Parent.Controls)
                            if (o != lbl && o.Bounds.IntersectsWith(lbl.Bounds)) covered = true;
                        if (need.Width <= lbl.Width && need.Height <= lbl.Height && !covered) continue;
                        cut = (int)(k * 100) + "%: \"" + lbl.Text + "\" needs " + need.Width + "x" + need.Height +
                              ", has " + lbl.Width + "x" + lbl.Height + (covered ? ", and is covered" : "");
                    }
                }
            Check(cut == null, "no text in the " + w.Key + " window is cut off or covered", cut);
        }
        mgr.Dispose();
    }

    // ------------------------------------------------------------ schedule

    /// <summary>
    /// The schedule is arithmetic on a wall clock, which is exactly the kind of
    /// thing that looks obviously right and is wrong at midnight. The wrapping
    /// range is the normal case here, not the corner case, so it is tested
    /// first and hardest.
    /// </summary>
    static void Schedule()
    {
        Console.WriteLine("  Schedule");
        Console.WriteLine("  ------------------------------------------------------------------");

        ClockTime t;
        Check(ClockTime.TryParse("20:00", out t) && t.Hour == 20 && t.Minute == 0,
              "\"20:00\" parses", t.ToString());
        Check(ClockTime.TryParse("8:5", out t) && t.Hour == 8 && t.Minute == 5,
              "\"8:5\" parses and prints back padded", t.ToString());
        Check(ClockTime.TryParse("0800", out t) && t.Hour == 8 && t.Minute == 0,
              "a four-digit time parses", t.ToString());
        Check(ClockTime.TryParse("7", out t) && t.Hour == 7 && t.Minute == 0,
              "a bare hour parses", t.ToString());
        Check(ClockTime.TryParse("8h30", out t) && t.Hour == 8 && t.Minute == 30,
              "and so does 8h30", t.ToString());
        foreach (string bad in new[] { "", "24:00", "12:60", "-1:00", "banana", "12:xx" })
            Check(!ClockTime.TryParse(bad, out t), "reject \"" + bad + "\"", null);
        Check(ClockTime.Of(7, 0).ToString() == "07:00" && ClockTime.Of(20, 5).ToString() == "20:05",
              "times print zero-padded and 24-hour, on every machine", null);

        // The wrapping range: 20:00 to 07:00 is a night, and every hour of it
        // has to be inside.
        var night = new NightSchedule { Active = true, From = ClockTime.Of(20, 0), To = ClockTime.Of(7, 0) };
        DateTime day = new DateTime(2026, 8, 27);
        Check(night.Covers(day.AddHours(23)), "23:00 is inside 20:00-07:00", null);
        Check(night.Covers(day.AddHours(3)), "03:00 is inside it (the range wrapped midnight)", null);
        Check(night.Covers(day.AddHours(20)), "20:00 itself is inside: the start is included", null);
        Check(!night.Covers(day.AddHours(7)), "07:00 is outside: the end is excluded", null);
        Check(!night.Covers(day.AddHours(12)), "and midday is outside", null);

        // The non-wrapping range falls out of the same expression.
        var daytime = new NightSchedule { Active = true, From = ClockTime.Of(9, 0), To = ClockTime.Of(17, 0) };
        Check(daytime.Covers(day.AddHours(12)), "midday is inside 09:00-17:00", null);
        Check(!daytime.Covers(day.AddHours(3)), "and 03:00 is not", null);

        var whole = new NightSchedule { Active = true, From = ClockTime.Of(0, 0), To = ClockTime.Of(0, 0) };
        Check(whole.Covers(day.AddHours(3)) && whole.Covers(day.AddHours(15)),
              "a zero-length range is the whole day, not none of it", null);

        DateTime next = night.NextChange(day.AddHours(23));
        Check(next == day.AddDays(1).AddHours(7),
              "at 23:00 the next change is 07:00 tomorrow", next.ToString("yyyy-MM-dd HH:mm"));
        next = night.NextChange(day.AddHours(12));
        Check(next == day.AddHours(20), "at midday it is 20:00 today",
              next.ToString("yyyy-MM-dd HH:mm"));
        next = night.NextChange(day.AddHours(20));
        Check(next == day.AddDays(1).AddHours(7),
              "and exactly on a boundary it is the NEXT one, not this one again",
              next.ToString("yyyy-MM-dd HH:mm"));

        Check(night.Range == "20:00 – 07:00", "the range prints with an en dash", night.Range);
        Check(night.Status(day.AddHours(23)).StartsWith("On now"),
              "the status says what it is doing", night.Status(day.AddHours(23)));
        Check(night.Status(day.AddHours(12)).StartsWith("Off now"),
              "and in the other state", night.Status(day.AddHours(12)));

        // The editor shows Plan while a range is being typed, INCLUDING a range
        // typed with the schedule switched off, so it must not be in the present
        // tense and must not depend on Active at all.
        Check(night.Plan == "Dimming is set to switch on at 20:00 and off at 07:00.",
              "the plan states the range without claiming to be running", night.Plan);
        var parked = new NightSchedule { Active = false, From = ClockTime.Of(20, 0), To = ClockTime.Of(7, 0) };
        Check(parked.Plan == night.Plan,
              "and reads the same whether the schedule is running or not", parked.Plan);

        // The bug this replaced: a schedule that is switched off was still
        // counting down to a change it was never going to make.
        Check(parked.Status(day.AddHours(12)) == "Schedule is currently off.",
              "a schedule that is off says so, instead of counting down to nothing",
              parked.Status(day.AddHours(12)));
        Check(parked.Status(day.AddHours(23)).IndexOf("until", StringComparison.Ordinal) < 0,
              "at no hour of the day does an off schedule promise a change",
              parked.Status(day.AddHours(23)));

        // --schedule=
        NightSchedule cli = NightSchedule.Parse("20:00-07:00");
        Check(cli != null && cli.Active && cli.From.Hour == 20 && cli.To.Hour == 7,
              "--schedule=20:00-07:00 parses", cli == null ? "(null)" : cli.Range);
        cli = NightSchedule.Parse("20:00 – 07:00");
        Check(cli != null && cli.Active && cli.From.Hour == 20,
              "and so does the en-dash form the menu prints", cli == null ? "(null)" : cli.Range);
        Check(NightSchedule.Parse("off") != null && !NightSchedule.Parse("off").Active,
              "--schedule=off parses", null);
        Check(NightSchedule.Parse("nonsense") == null && NightSchedule.Parse("20:00-") == null,
              "a malformed range is refused rather than half-applied", null);

        // And what each of them does to a stored range that is not the default.
        var stored = new NightSchedule { Active = true, From = ClockTime.Of(22, 15), To = ClockTime.Of(6, 45) };
        cli = stored.Apply("off");
        Check(!cli.Active && cli.Range == "22:15 – 06:45",
              "--schedule=off switches the schedule off and keeps its range", cli.Range);
        cli = stored.Apply("21:00-05:30");
        Check(cli.Active && cli.Range == "21:00 – 05:30",
              "a range on the command line replaces the stored one", cli.Range);
        cli = stored.Apply("nonsense");
        Check(cli.Active && cli.Range == "22:15 – 06:45",
              "and a malformed one leaves it as it was", cli.Range);

        // What leaves a manual override standing, a clock correction included:
        // the same answer again is not a reason to act.
        Check(!NightSchedule.Crossed(true, true) && !NightSchedule.Crossed(false, false),
              "the same answer again crosses no boundary, so an override stands", null);
        Check(NightSchedule.Crossed(true, false) && NightSchedule.Crossed(false, true),
              "a changed answer is a boundary, in both directions", null);
        Check(NightSchedule.Crossed(null, true) && NightSchedule.Crossed(null, false),
              "and so is the first answer of all", null);

        // Through the real settings file.
        string realPath = Config.Path;
        string dir = Path.Combine(Path.GetTempPath(),
            "abodenv-sched-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(dir);
        string ini = Path.Combine(dir, "AbodeNightView.ini");
        try
        {
            Config.UseFile(ini);
            Config.Load();
            Check(!NightSchedule.Load().Active,
                  "a clean first boot has no schedule: nothing switches itself on unasked", null);

            foreach (var kv in night.Values()) Config.Set(kv.Key, kv.Value);
            Config.Save();
            Config.Load();
            NightSchedule back = NightSchedule.Load();
            Check(back.Active && back.From.Minutes == night.From.Minutes &&
                  back.To.Minutes == night.To.Minutes,
                  "a schedule survives a save and reload", back.Range);

            File.WriteAllText(ini, "schema=3\nschedule=1\nschedule.from=banana\nschedule.to=\n");
            Config.Load();
            NightSchedule broken = NightSchedule.Load();
            Check(broken.From.Minutes == NightSchedule.DefaultFrom.Minutes &&
                  broken.To.Minutes == NightSchedule.DefaultTo.Minutes,
                  "a corrupted range falls back to the documented default", broken.Range);
        }
        finally
        {
            Config.UseFile(realPath);
            Config.Load();
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    // -------------------------------------------------------- notification

    /// <summary>
    /// The balloon carries the artwork for the state it is announcing, which
    /// takes a Win32 field Windows Forms never exposed and two private fields
    /// read by reflection. Every part of that can rot without anything visible
    /// breaking -- the fallback is a perfectly ordinary notification with a blue
    /// "i" on it -- so each part is asserted separately here.
    /// </summary>
    static void Notification()
    {
        Console.WriteLine("  Notification balloon");
        Console.WriteLine("  ------------------------------------------------------------------");

        // 1. The artwork is in the binary at all. A -resource: flag dropped from
        //    the build is invisible until somebody looks at a notification.
        byte[] off = Resource(Balloon.OffResource), on = Resource(Balloon.OnResource);
        Check(off != null && off.Length > 0, "the switched-off artwork is embedded",
              off == null ? "MISSING" : off.Length + " bytes");
        Check(on != null && on.Length > 0, "the switched-on artwork is embedded",
              on == null ? "MISSING" : on.Length + " bytes");
        Check(off != null && on != null && !Same(off, on),
              "and they are two different pictures, not the same file wired up twice", null);

        // 2. It loads as an icon with a live HICON, which is the only form the
        //    shell will take a balloon icon in.
        Icon aOff = Balloon.Art(false), aOn = Balloon.Art(true);
        Check(aOff != null && aOff.Handle != IntPtr.Zero,
              "the switched-off icon loads and has a handle",
              aOff == null ? "null" : aOff.Width + "x" + aOff.Height);
        Check(aOn != null && aOn.Handle != IntPtr.Zero,
              "the switched-on icon loads and has a handle",
              aOn == null ? "null" : aOn.Width + "x" + aOn.Height);
        Check(aOff != null && aOn != null && aOff.Handle != aOn.Handle,
              "and the two states are not the same icon", null);
        Check(aOn != null && aOn.Width >= SystemInformation.IconSize.Width,
              "the icon is at least the size the shell asks for",
              aOn == null ? "null" : aOn.Width + " vs SM_CXICON " + SystemInformation.IconSize.Width);
        Check(Balloon.Artwork.IndexOf("FAILED", StringComparison.Ordinal) < 0 &&
              Balloon.Artwork.IndexOf("NOT IN THIS BUILD", StringComparison.Ordinal) < 0,
              "and --diagnostics has nothing to complain about", Balloon.Artwork);

        // 2b. The same artwork at the other end of the ladder. The tray icon now
        //     follows the state too, and a tray asks at SM_CXSMICON -- 16 px at
        //     100% scaling, 32 at 200%. The resource originally carried nothing
        //     below 32, so this is the assertion that the small entries are
        //     there: an icon LARGER than the size asked for is one the shell has
        //     to shrink, and shrinking a 2 px sunglasses bar is how the on state
        //     stops being distinguishable from the off state at a glance.
        foreach (int px in new[] { 16, 20, 24, 32 })
        {
            Icon small = Balloon.Art(true, px);
            Check(small != null && small.Width > 0 && small.Width <= px,
                  "the on artwork has an entry at or below " + px + "px",
                  small == null ? "null" : small.Width + "x" + small.Height + " for " + px);
        }
        int tray = SystemInformation.SmallIconSize.Width;
        Check(Balloon.Art(false, tray) != null && Balloon.Art(true, tray) != null &&
              Balloon.Art(false, tray).Handle != Balloon.Art(true, tray).Handle,
              "and the two states are still two pictures at the tray's own size",
              tray + "px");
        Check(Balloon.Art(true, tray).Handle == Balloon.Art(true, tray).Handle &&
              Balloon.Art(true, 96).Handle != Balloon.Art(true, 16).Handle,
              "the cache is keyed by size, so the tray and the balloon do not " +
              "hand each other the wrong one", null);

        // 3. The reflection. This is the part with a real chance of breaking on
        //    a future runtime, and the point of testing it is to find out from
        //    the harness rather than from a user's screenshot.
        string why;
        bool custom = Balloon.CanCustomise(out why);
        Check(custom, "NotifyIcon still exposes the window and id fields the shell call needs",
              custom ? null : why);

        // 4. Truncation. szInfo is a fixed-size field in the struct and the
        //    marshaller THROWS on an over-long string -- at the moment there is
        //    something to say, which is the worst possible moment.
        Check(Balloon.Fit("short", 255) == "short", "a short message is left alone", null);
        Check(Balloon.Fit(null, 255) == "" && Balloon.Fit("", 255) == "",
              "and nothing at all is not a crash", null);
        string big = new string('x', 40) + " " + new string('y', 400);
        string cut = Balloon.Fit(big, 255);
        Check(cut.Length <= 255, "an over-long message is cut to what the field holds",
              cut.Length + " chars");
        Check(cut.EndsWith("\u2026"), "and says that it was cut", null);
        string wordy = string.Join(" ", Words(60));
        string cutWordy = Balloon.Fit(wordy, 100);
        Check(cutWordy.Length <= 100 && !cutWordy.Contains("  "),
              "a cut lands on a word boundary when there is one", cutWordy.Length + " chars");

        // 5. What is said at one launch only is not what is cut off, however much else
        //    there is to say.
        string news = TrayState.PreviewsAreNew, targets = "";
        foreach (string name in new[] { "Acrobat", "Illustrator 2026", "InCopy 2026", "InDesign 2026", "Photoshop 2026" })
            targets += TrayState.Labeled(name, "unsupported version, cannot attach") + "\r\n";
        var all = new List<string> { TrayState.ShortcutsUnavailable(9), "Settings carried over from your previous copy" };
        var day = new NightSchedule { Active = true, From = ClockTime.Of(20, 0), To = ClockTime.Of(20, 0) };
        foreach (bool isOn in new[] { true, false })
        {
            string longest = TrayState.Notification(isOn, 55, "Ctrl+Alt+Shift+Win+Page Down", news, "Schedule " + day.Range + ". " +
                                                    day.Status(DateTime.Now), targets + TrayState.OverlaysActive(12), all);
            Check(longest.Length > 400 && Balloon.Fit(longest, 255).Contains("\n" + news + "\n"),
                  "what is new is said in full, " + (isOn ? "switched on" : "and switched off as well"), longest.Length + " chars to be cut");
            // Windows 10 shows four lines. How to switch it on takes one, or two with a long
            // shortcut.
            int before = 0;
            foreach (string line in longest.Substring(0, longest.IndexOf(news, StringComparison.Ordinal)).TrimEnd('\n').Split('\n'))
                before += (line.Length + LineOfANotification - 1) / LineOfANotification;
            Check(news.Length <= LineOfANotification && before <= 3, "within the four lines that Windows shows, " + (isOn ? "switched on" : "and switched off as well"),
                  before + " before it, and " + news.Length + " chars");
        }
        string usual = TrayState.Notification(true, 55, "the tray icon", null, null, TrayState.OverlaysActive(1), new List<string>());
        Check(usual == "[ON] 55% (k = 0.45)\n1 overlay is active", "and at any other launch, nothing takes its place", usual.Replace("\n", " / "));
    }

    /// <summary>What fits into one line of a notification in Windows 10, in characters. As
    /// photographed at 100, 125, and 150 %: this news fills a line, and with ", too" at its
    /// end, it was cut off there.</summary>
    const int LineOfANotification = 36;

    static string[] Words(int n)
    {
        var w = new string[n];
        for (int i = 0; i < n; i++) w[i] = "word" + i;
        return w;
    }

    /// <summary>An embedded resource as bytes, or null if it is not there.</summary>
    static byte[] Resource(string name)
    {
        using (Stream s = System.Reflection.Assembly.GetExecutingAssembly()
                                                    .GetManifestResourceStream(name))
        {
            if (s == null) return null;
            var buf = new byte[s.Length];
            int got = 0;
            while (got < buf.Length)
            {
                int n = s.Read(buf, got, buf.Length - got);
                if (n <= 0) break;
                got += n;
            }
            return buf;
        }
    }

    static bool Same(byte[] a, byte[] b)
    {
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
        return true;
    }

    /// <summary>
    /// RichLabel lays out its own words, which means it also has to MEASURE its
    /// own words, and the obvious way of doing that is wrong: MeasureText
    /// returns the real width plus a per-font overhang constant, so adding it up
    /// word by word adds the constant once per word and puts a visible double
    /// space between every pair. That is the regression this guards.
    /// </summary>
    static void RichText()
    {
        const TextFormatFlags flags = TextFormatFlags.NoPadding |
                                      TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
        var unbounded = new Size(int.MaxValue, int.MaxValue);

        using (var rl = new RichLabel())
        {
            rl.Text = "one <i>two</i> three";
            Check(rl.PlainText == "one two three",
                  "RichLabel reports its text without the markup in it", rl.PlainText);

            // Word by word must add up to what the line measures in one call.
            rl.Text = "Click a box and press the desired combination.";
            int mine = rl.PreferredSize.Width;
            int whole = TextRenderer.MeasureText(rl.Text, rl.Font, unbounded, flags).Width;
            Check(Math.Abs(mine - whole) <= 3,
                  "and lays out a line to the same width as measuring it in one go",
                  "word by word " + mine + ", whole line " + whole);

            // Wrapping stays inside the width it was given, and pays for it in
            // height rather than by running off the edge.
            int oneLine = rl.PreferredSize.Height;
            rl.MaximumSize = new Size(120, 0);
            Size wrapped = rl.PreferredSize;
            Check(wrapped.Width <= 120, "it wraps inside the width it is given", wrapped.ToString());
            Check(wrapped.Height > oneLine, "and gets taller instead of being cut off",
                  wrapped.Height + " vs " + oneLine);

            // A blank line is a blank line, not a no-op.
            rl.MaximumSize = Size.Empty;
            rl.Text = "a";
            int single = rl.PreferredSize.Height;
            rl.Text = "a\nb";
            int two = rl.PreferredSize.Height;
            rl.Text = "a\n\nb";
            int three = rl.PreferredSize.Height;
            Check(two > single && three > two,
                  "a paragraph break leaves an empty line between the paragraphs",
                  single + " / " + two + " / " + three);
        }

        // PreferredSize is the label's own answer, so asking whether the label
        // is that big cannot show that the answer is too small. This draws it
        // with room to spare below and looks for ink there. In pixels, because
        // that is what a display scaling changes: 11 is 100% and 22 is 200%.
        string cut = null;
        for (int px = 11; px <= 22; px++)
            using (var font = new Font("Microsoft Sans Serif", px, GraphicsUnit.Pixel))
            using (var rl = new RichLabel { AutoSize = false, Font = font, Text = "gjpqy <i>gjpqy</i>",
                                            BackColor = Color.White, ForeColor = Color.Black })
            {
                Size need = rl.PreferredSize;
                rl.Size = new Size(need.Width, need.Height * 2);
                using (var bmp = new Bitmap(rl.Width, rl.Height))
                {
                    rl.DrawToBitmap(bmp, new Rectangle(Point.Empty, rl.Size));
                    int last = -1;
                    for (int y = 0; y < bmp.Height; y++)
                        for (int x = 0; x < bmp.Width; x++)
                            if (bmp.GetPixel(x, y).R < 128) last = y;
                    if (last >= 0 && last < need.Height) continue;
                    cut = (cut == null ? "" : cut + "; ") + px + " px: " + need.Height +
                          " rows, last ink in row " + (last + 1);
                }
            }
        Check(cut == null, "and the last line keeps the tails of its letters at every text size", cut);
    }

    /// <summary>Every control in a form, however deeply nested.</summary>
    static System.Collections.Generic.List<Control> Walk(Control root)
    {
        var all = new System.Collections.Generic.List<Control>();
        foreach (Control c in root.Controls) { all.Add(c); all.AddRange(Walk(c)); }
        return all;
    }

    // ------------------------------------------------------------ settings

    static void Settings()
    {
        Console.WriteLine("  Settings persistence and corruption tolerance");
        Console.WriteLine("  ------------------------------------------------------------------");

        string path = Config.Path;
        Console.WriteLine("         settings file: " + path);

        // A file full of junk must load as defaults, not throw and not poison a
        // value. The strength case matters most: an out-of-range number used to
        // go straight to the alpha and could produce an opaque black rectangle.
        string tmp = Path.Combine(Path.GetTempPath(), "AbodeNV-selftest.ini");
        File.WriteAllText(tmp,
            "this line has no equals sign\n" +
            "[a section header]\n" +
            "# a comment\n" +
            "; another comment\n" +
            "strength=99999\n" +
            "warm=-40\n" +
            "enabled=banana\n" +
            "mode=\n" +
            "hotkey.toggle=Ctrl+Alt+Nonsense\n" +
            "\0\0\0binary junk\0\0\n");

        // Point the real loader at the junk file. Anything less than this is
        // testing a copy of the logic rather than the logic.
        string realPath = Config.Path;
        try
        {
            Config.UseFile(tmp);
            Config.Load();
            Check(Config.Int("strength", 55, 0, 90) == 90,
                  "an absurd strength clamps to the maximum",
                  "99999 -> " + Config.Int("strength", 55, 0, 90));
            Check(Config.Int("warm", 60, 0, 255) == 0,
                  "a negative value clamps to the minimum",
                  "-40 -> " + Config.Int("warm", 60, 0, 255));
            Check(Config.Int("nosuchkey", 42, 0, 90) == 42,
                  "a missing key returns the default", null);
            // This used to assert that "banana" read as FALSE, which is what the
            // old parser did: anything that was not 1/true/yes was false. A
            // corrupted settings file therefore switched the utility off silently
            // and looked like a broken build. Corruption must fall back to the
            // DEFAULT, not to one particular value.
            Check(Config.Bool("enabled", true) == true,
                  "a non-boolean value falls back to the default rather than to false",
                  "banana -> " + Config.Bool("enabled", true));
            Check(Config.Bool("enabled", false) == false,
                  "...and the default is honored in both directions", null);
            string unread = null;
            foreach (string word in new[] { "1", "on", "ON", "true", "True", "yes", " YES " }) if (Config.Switch(word) != true) unread = word;
            foreach (string word in new[] { "0", "off", "Off", "OFF", "false", "FALSE", "no", " No " }) if (Config.Switch(word) != false) unread = word;
            foreach (string word in new[] { "", "2", "none", "banana", "offf" }) if (Config.Switch(word) != null) unread = word;
            Check(unread == null, "every usual word for on and off is understood, in any case, and nothing else", unread);
            Check(Config.Str("mode", "neutral") == "neutral",
                  "an empty value falls back to the default", null);
            Check(Config.Str("this line has no equals sign", "?") == "?",
                  "a line with no separator is ignored", null);
            Check(Config.Str("# a comment", "?") == "?" &&
                  Config.Str("[a section header]", "?") == "?",
                  "comments and section headers are ignored", null);

            HotkeySpec s2; string err2;
            bool parsed2 = HotkeySpec.TryParse(Config.Str("hotkey.toggle", "Ctrl+Alt+N"),
                                               out s2, out err2);
            Check(!parsed2, "a corrupted hotkey line is rejected, leaving the action unbound", err2);

            // A file that does not exist at all must load as empty, not throw.
            string gone = Path.Combine(Path.GetTempPath(), "AbodeNV-selftest-absent.ini");
            try { File.Delete(gone); } catch { }
            Config.UseFile(gone);
            Config.Load();
            Check(Config.Int("strength", 55, 0, 90) == 55,
                  "a missing settings file loads as defaults", null);

            // And a save into a directory that cannot exist must be reported.
            Config.UseFile(Path.Combine(Unreachable, "AbodeNightView.ini"));
            Config.Save();
            Check(!Config.LastSaveOk && Config.LastSaveError != null,
                  "a failed save is recorded rather than thrown",
                  Config.LastSaveError);
        }
        finally
        {
            Config.UseFile(realPath);
            Config.Load();
            try { File.Delete(tmp); } catch { }
        }
    }


    // ------------------------------------------------------- durable saves

    /// <summary>
    /// A save has to REPLACE the settings file, not rewrite it where it lies. A
    /// rewrite in place truncates the file first, so a crash or a power cut in the
    /// middle of one leaves a short or zero-filled file, which loads as defaults.
    /// That is what 1.4.3 and earlier did, under a comment saying the opposite.
    /// </summary>
    /// <summary>Another program that has this file open for that long, and shares nothing but
    /// reading, or not even that. It has it when this returns, and disposing of it waits for the
    /// end.</summary>
    static IDisposable HeldFor(string file, int ms, FileShare share = FileShare.Read)
    {
        var open = new System.Threading.ManualResetEvent(false);
        var holder = new System.Threading.Thread(delegate()
        {
            using (new FileStream(file, FileMode.Open, FileAccess.Read, share)) { open.Set(); System.Threading.Thread.Sleep(ms); }
        });
        holder.Start();
        open.WaitOne();
        return new Joined { Thread = holder };
    }

    sealed class Joined : IDisposable
    {
        public System.Threading.Thread Thread;
        public void Dispose() { Thread.Join(); }
    }

    static void DurableSaves()
    {
        Console.WriteLine("  Saves replace the settings file rather than rewriting it");
        Console.WriteLine("  ------------------------------------------------------------------");

        string realPath = Config.Path;
        string dir = Path.Combine(Path.GetTempPath(),
            "abodenv-save-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(dir);
        string ini = Path.Combine(dir, "AbodeNightView.ini");
        string tmp = ini + ".tmp";
        const string original = "schema=3\nstrength=35\n";
        try
        {
            File.WriteAllText(ini, original);
            Config.UseFile(ini);
            Config.Load();

            // With nothing else holding the file, the save renames a new file into
            // place. The file's NTFS identity tells a new file from the old one
            // rewritten: a copy over an existing file keeps the old identity.
            ulong before = FileId(ini);
            Config.Set("strength", 70);
            Config.Save();
            Check(Config.LastSaveOk && Config.LastWriteFallback == null,
                  "the save renames its file into place", Config.LastSaveError ?? Config.LastWriteFallback);
            Check(FileId(ini) != before,
                  "the settings file is a new file, not the old one rewritten in place", null);
            Check(File.ReadAllText(ini).Contains("strength=70") && !File.Exists(tmp),
                  "it holds the change, and no temporary file is left behind", null);

            // Another program reading the file, with delete sharing, as an indexer
            // or a scanner does. The rename is refused, but the file must still be
            // swapped rather than rewritten: that program's handle, opened before
            // the save, goes on reading the old file whole, where a rewrite in
            // place would show it the new text or a truncated file.
            string seen, previous = File.ReadAllText(ini);
            using (var held = new FileStream(ini, FileMode.Open, FileAccess.Read,
                                             FileShare.ReadWrite | FileShare.Delete))
            {
                Config.Set("strength", 75);
                Config.Save();
                using (var reader = new StreamReader(held)) seen = reader.ReadToEnd();
            }
            Check(Config.LastSaveOk && File.ReadAllText(ini).Contains("strength=75") && !File.Exists(tmp),
                  "a file another program has open with delete sharing still takes the change",
                  Config.LastSaveError);
            Check(seen == previous,
                  "by a swap: the handle opened before the save still reads the old file, whole",
                  seen.Replace("\r", "").Replace("\n", "|"));
            // Which swap depends on the Windows build: this one refuses the rename
            // and uses ReplaceFile, while one that renames over an open file with
            // POSIX semantics needs no fallback at all. Rewriting in place is the
            // one answer that is wrong everywhere.
            Check(Config.LastWriteFallback == null || Config.LastWriteFallback.Contains("ReplaceFile"),
                  "and if the rename was refused, --diagnostics is told it was swapped in by ReplaceFile",
                  Config.LastWriteFallback ?? "renamed; this Windows allows it");

            // Held open WITHOUT delete sharing, nothing can swap the file. The
            // change must still land, by rewriting the file in place, and the save
            // must say that it did.
            using (new FileStream(ini, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                Config.Set("strength", 65);
                Config.Save();
            }
            Check(Config.LastSaveOk && File.ReadAllText(ini).Contains("strength=65") && !File.Exists(tmp) &&
                  Config.LastWriteFallback != null && Config.LastWriteFallback.Contains("in place"),
                  "a file held open without delete sharing is rewritten in place, and that is recorded",
                  Config.LastWriteFallback ?? Config.LastSaveError);
            Config.Set("strength", 70);
            Config.Save();
            Check(Config.LastSaveOk && Config.LastWriteFallback == null,
                  "and the next save that can rename clears the record", Config.LastWriteFallback);

            // A program that reads the file and shares nothing but reading, as most do. While it
            // has the file open, none of the three routes is allowed. It is through in a moment.
            before = FileId(ini);
            var time = System.Diagnostics.Stopwatch.StartNew();
            using (HeldFor(ini, 60))
            {
                Config.Set("strength", 45);
                Config.Save();
            }
            Check(Config.LastSaveOk && File.ReadAllText(ini).Contains("strength=45") && FileId(ini) != before && !File.Exists(tmp),
                  "a save waits for a program that has the file open for a moment, and is a swap then", Config.LastSaveError ?? time.ElapsedMilliseconds + " ms");

            // One that takes longer: the change is not on the disk yet, and the file is the old one,
            // whole. It is written as soon as that is possible, and nobody has to do anything for it.
            Func<bool, bool> write = patient => { Config.Save(patient); return Config.LastSaveOk; };
            using (var save = new DeferredSave(write, 20))
            {
                string old = File.ReadAllText(ini);
                using (new FileStream(ini, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    Config.Set("strength", 50);
                    save.Now();
                    Check(!Config.LastSaveOk && Config.LastSaveError != null && File.ReadAllText(ini) == old && save.Pending,
                          "one that has it open for longer keeps the change from the disk, which is said, and leaves the file as it was", Config.LastSaveError ?? "saved");
                    PumpFor(100, () => !save.Pending);
                }
                bool waiting = save.Pending;
                PumpFor(5000, () => !save.Pending);
                Check(waiting && File.ReadAllText(ini).Contains("strength=50") && !save.Pending && Config.LastSaveOk, "the save is tried again until it gets through", Config.LastSaveError);
            }
            using (var save = new DeferredSave(write, 60000))
            {
                using (new FileStream(ini, FileMode.Open, FileAccess.Read, FileShare.Read)) { Config.Set("strength", 35); save.Now(); }
                bool waiting = save.Pending && !File.ReadAllText(ini).Contains("strength=35");
                save.Flush();
                Check(waiting && File.ReadAllText(ini).Contains("strength=35") && !save.Pending, "and once more on exit", (waiting ? "" : "it was not waiting; ") + Config.LastSaveError);
            }
            Config.Set("strength", 70);
            Config.Save();

            // A launch that finds the file locked for a moment, as a scanner does it.
            using (HeldFor(ini, 60, FileShare.None)) Config.Load();
            Check(!Config.LoadFailed && Config.Int("strength", 55, 0, 90) == 70,
                  "a launch waits for a program that has the file for itself for a moment, instead of running with defaults", Config.LoadFailed ? Config.LastSaveError : null);
            using (new FileStream(ini, FileMode.Open, FileAccess.Read, FileShare.None)) Config.Load();
            bool gaveUp = Config.LoadFailed;
            Config.Load();
            Check(gaveUp && !Config.LoadFailed && Config.Int("strength", 55, 0, 90) == 70,
                  "but not forever, and the next launch reads it", null);

            // An interrupted save leaves its temporary file. It is never read, and
            // the next save writes over it.
            File.WriteAllText(tmp, "\0\0\0 half a file");
            Config.Load();
            Check(Config.Int("strength", 55, 0, 90) == 70,
                  "a temporary file left by an interrupted save is not what loads", null);
            Config.Set("strength", 40);
            Config.Save();
            Check(Config.LastSaveOk && File.ReadAllText(ini).Contains("strength=40") && !File.Exists(tmp),
                  "and the next save writes over it", Config.LastSaveError);
            File.WriteAllText(tmp, "left behind");
            using (HeldFor(tmp, 60, FileShare.ReadWrite | FileShare.Delete))
            {
                Config.Set("strength", 25);
                Config.Save();
            }
            Check(Config.LastSaveOk && File.ReadAllText(ini).Contains("strength=25") && !File.Exists(tmp),
                  "also when another program has it open for a moment", Config.LastSaveError);

            // A save that cannot write its temporary file must not touch the real one.
            byte[] kept = File.ReadAllBytes(ini);
            Directory.CreateDirectory(tmp);
            Config.Set("strength", 10);
            Config.Save();
            Check(!Config.LastSaveOk && Config.LastSaveError != null,
                  "a save that cannot write its temporary file fails and says so", Config.LastSaveError);
            Check(Convert.ToBase64String(File.ReadAllBytes(ini)) == Convert.ToBase64String(kept),
                  "and leaves the settings file byte for byte as it was", null);
            Directory.Delete(tmp);
        }
        finally
        {
            Config.UseFile(realPath);
            Config.Load();
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    // ----------------------------------------------------- per-user copy

    /// <summary>
    /// An update is a new copy of the executable, and it is usually in a new
    /// place: a release zip unzips into a folder named for its version. Settings
    /// kept only beside the executable stay behind in the old folder, so the new
    /// version would start from defaults. The per-user copy is what carries them.
    /// This walks through that update with both files pointed into a scratch
    /// folder, so the real per-user copy is never read or written.
    /// </summary>
    static void UserCopy()
    {
        Console.WriteLine("  The per-user copy an update starts from");
        Console.WriteLine("  ------------------------------------------------------------------");

        string realPath = Config.Path;
        string root = Path.Combine(Path.GetTempPath(),
            "abodenv-user-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        string oldDir = Path.Combine(root, "Abode Night View 1.4.3");
        string newDir = Path.Combine(root, "Abode Night View 1.4.4");
        string oldIni = Path.Combine(oldDir, "AbodeNightView.ini");
        string newIni = Path.Combine(newDir, "AbodeNightView.ini");
        // Its folder is deliberately not created: the first write has to.
        string user = Path.Combine(root, "AppData", "AbodeNightView", "AbodeNightView.ini");
        Directory.CreateDirectory(oldDir);
        Directory.CreateDirectory(newDir);
        try
        {
            // Every other test points the settings at a file with UseFile. That
            // must switch the per-user copy off, or those tests would write into
            // the real one.
            Config.UseFile(oldIni);
            Check(Config.UserPath == null && Config.UserCopy == null,
                  "a test pointed at a settings file has no per-user copy to reach", null);

            // The copy being replaced: configured once, then only ever launched.
            File.WriteAllText(oldIni, "schema=3\nstrength=20\nenabled=0\nregion.photoshop=document\n");
            Config.UseFiles(oldIni, user);
            Config.Load();
            Check(Config.SeededFrom == null && Config.Int("strength", 55, 0, 90) == 20,
                  "a copy with a settings file of its own loads that file", null);
            Config.RefreshUserCopy();
            Check(File.Exists(user) && Config.LastUserCopyError == null,
                  "launching it writes the per-user copy, creating its folder", Config.LastUserCopyError);
            Check(File.ReadAllText(user).StartsWith("# Abode Night View per-user settings."),
                  "and the copy says what it is for", null);

            DateTime stamp = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(user, stamp);
            Config.RefreshUserCopy();
            Check(File.GetLastWriteTimeUtc(user) == stamp,
                  "the next launch, with nothing changed, writes nothing", null);

            // The new version, unzipped beside the old one.
            Config.UseFiles(newIni, user);
            Config.Load();
            Check(Config.SeededFrom == user,
                  "a copy with no settings file of its own starts from the per-user copy", Config.SeededFrom);
            Check(Config.Int("strength", 55, 0, 90) == 20 && !Config.Bool("enabled", true) &&
                  Config.Str("region.photoshop", "?") == "document",
                  "its strength, its off state, and a region all carry over",
                  "strength=" + Config.Int("strength", 55, 0, 90));
            Config.Save();
            Check(Config.LastSaveOk && File.ReadAllText(newIni).Contains("strength=20"),
                  "its first save gives it a settings file of its own", Config.LastSaveError);
            Check(File.ReadAllText(newIni).StartsWith(
                      "# Abode Night View settings. To return to defaults, delete this file and " +
                      "%APPDATA%\\AbodeNightView\\AbodeNightView.ini."),
                  "which says that returning to defaults now means deleting both files", null);
            Config.Load();
            Check(Config.SeededFrom == null,
                  "so it starts from the per-user copy once, not on every launch", null);

            Config.Set("strength", 45);
            Config.Save();
            Check(File.ReadAllText(user).Contains("strength=45"),
                  "a change is written to the per-user copy as well", null);

            // Another program has that one open, and not the file beside the executable. An update
            // starts from the copy, so the change is not saved before it is there as well.
            using (var save = new DeferredSave(patient => { Config.Save(patient); return Config.Saved; }, 20))
            {
                bool waits;
                using (new FileStream(user, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    Config.Set("strength", 30);
                    save.Now();
                    waits = save.Pending && File.ReadAllText(newIni).Contains("strength=30") && File.ReadAllText(user).Contains("strength=45");
                }
                PumpFor(5000, () => !save.Pending);
                Check(waits && !save.Pending && File.ReadAllText(user).Contains("strength=30") && Config.LastUserCopyError == null,
                      "a change that could not be written to it, because another program has it open, is tried again until it is there", (waits ? "" : "it was not waiting; ") + Config.LastUserCopyError);

                // No other trouble with it is worth that, or a profile that is out of reach would be
                // asked for again and again. Here a file is in the place of its folder.
                File.WriteAllText(Path.Combine(root, "blocked"), "");
                Config.UseFiles(newIni, Path.Combine(root, "blocked", "AbodeNightView.ini"));
                Config.Load();
                Config.Set("strength", 35);
                save.Now();
                Check(!save.Pending && Config.LastSaveOk && Config.LastUserCopyError != null, "but not if its folder cannot be reached", Config.LastUserCopyError);
                Config.UseFiles(newIni, user);
                Config.Load();
            }

            // A settings file beside the executable always wins.
            Config.UseFiles(oldIni, user);
            Config.Load();
            Check(Config.SeededFrom == null && Config.Int("strength", 55, 0, 90) == 20,
                  "a copy with its own settings file ignores a newer per-user copy", null);
            Config.RefreshUserCopy();
            Check(File.ReadAllText(user).Contains("strength=20"),
                  "and launching it brings the per-user copy back to its own settings", null);

            // A Night View 1.0 file beside the executable is a file beside the
            // executable, and wins over the per-user copy like any other.
            string third = Path.Combine(root, "third");
            Directory.CreateDirectory(third);
            File.WriteAllText(Path.Combine(third, "NightView.ini"), "strength=35\n");
            Config.UseFiles(Path.Combine(third, "AbodeNightView.ini"), user);
            Config.Load();
            Check(Config.MigratedFrom != null && Config.SeededFrom == null &&
                  Config.Int("strength", 55, 0, 90) == 35,
                  "a Night View 1.0 file beside the executable is imported, not the per-user copy",
                  "strength=" + Config.Int("strength", 55, 0, 90));

            // --portable reads nothing outside the folder, a 1.0 file included.
            bool wasPortableOnly = Config.PortableOnly;
            try
            {
                Config.PortableOnly = true;
                Check(Config.LegacyInAppData() == null,
                      "--portable does not look for a Night View 1.0 file in AppData", Config.LegacyInAppData());
            }
            finally { Config.PortableOnly = wasPortableOnly; }

            // A settings file that exists and cannot be read. What loads is
            // defaults, and saving them anywhere would, sooner or later, replace
            // the good settings: in the per-user copy directly, or beside the
            // executable, where they would win on the next launch and be copied
            // over the per-user copy from there.
            Config.UseFiles(oldIni, user);
            Config.Load();
            Config.RefreshUserCopy();
            string good = File.ReadAllText(user);
            string goodBeside = File.ReadAllText(oldIni);
            using (new FileStream(oldIni, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Config.Load();
                Check(Config.LoadFailed && Config.Int("strength", 55, 0, 90) == 55,
                      "an unreadable settings file is a failed load, and defaults are what loads", null);
                Config.RefreshUserCopy();
                Config.Set("strength", 80);
                Config.Save();
                Check(!Config.LastSaveOk && Config.LastSaveError != null,
                      "a save after a failed load is refused, and says why", Config.LastSaveError);
            }
            Check(File.ReadAllText(user) == good && File.ReadAllText(oldIni) == goodBeside,
                  "neither the per-user copy nor the file beside the executable was touched", null);
            Check(Config.LastUserCopyError != null,
                  "and --diagnostics is told why the copy was not written", Config.LastUserCopyError);
            Config.Load();
            Config.RefreshUserCopy();
            Check(!Config.LoadFailed && File.ReadAllText(user) == good,
                  "the next launch reads the good settings again, and the copy stays as it was", null);

            // The same when the per-user copy is the file that cannot be read, in a
            // folder with no settings file of its own. Saving defaults there would
            // create a file that wins over the copy on every launch after.
            string fourth = Path.Combine(root, "fourth");
            string fourthIni = Path.Combine(fourth, "AbodeNightView.ini");
            Directory.CreateDirectory(fourth);
            using (new FileStream(user, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Config.UseFiles(fourthIni, user);
                Config.Load();
                Check(Config.LoadFailed && Config.SeededFrom == null,
                      "an unreadable per-user copy is a failed load, not a carried-over start", Config.SeededFrom);
            }
            Config.Save();
            Check(File.ReadAllText(user) == good && !File.Exists(fourthIni),
                  "and the defaults that loaded instead are written nowhere", null);
            Config.Load();
            Check(!Config.LoadFailed && Config.SeededFrom == user,
                  "so the next launch, with the copy readable again, starts from it", Config.SeededFrom);

            // A per-user folder that is not there at all: a redirected AppData
            // that is offline looks exactly like that.
            string offline = Path.Combine(root, "offline-profile", "AbodeNightView", "AbodeNightView.ini");
            string fifthIni = Path.Combine(Dir(Path.Combine(root, "fifth")), "AbodeNightView.ini");
            Config.UseFiles(fifthIni, offline);
            Config.Load();
            Config.Save();
            Check(Config.LoadFailed && !File.Exists(fifthIni),
                  "a per-user folder that cannot be reached is a failed load too, and nothing is saved", null);
            Dir(Path.Combine(root, "offline-profile"));
            Config.Load();
            Check(!Config.LoadFailed,
                  "while one that has merely never been created, under a folder that is there, is a first run", null);

            // A read-only executable folder: the settings file IS the per-user copy.
            Config.UseFiles(user, user);
            Config.Load();
            Check(Config.UserCopy == null && Config.SeededFrom == null,
                  "when the settings file is the per-user copy, there is no second file", null);
            Config.Set("strength", 60);
            Config.Save();
            string alone = File.ReadAllText(user);
            Check(Config.LastSaveOk && alone.Contains("strength=60") &&
                  alone.StartsWith("# Abode Night View settings. Delete this file to return to defaults."),
                  "and a save writes it once, as the settings file", Config.LastSaveError);

            // Losing the per-user copy costs the next update, not this change.
            Config.UseFiles(oldIni, Path.Combine(Unreachable, "AbodeNightView", "AbodeNightView.ini"));
            Config.Load();
            Config.Set("strength", 25);
            Config.Save();
            Check(Config.LastSaveOk && File.ReadAllText(oldIni).Contains("strength=25"),
                  "a per-user copy that cannot be written does not fail the save", Config.LastSaveError);
            Check(Config.LastUserCopyError != null,
                  "but is reported", Config.LastUserCopyError);

            string appdata = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string shown = Config.Redact(Path.Combine(appdata, "AbodeNightView", "AbodeNightView.ini"));
            Check(shown == @"%APPDATA%\AbodeNightView\AbodeNightView.ini",
                  "the per-user copy is reported without the account name in its path", shown);
            string quoted = Config.Redact("Access to the path '" +
                Path.Combine(appdata.ToUpperInvariant(), "AbodeNightView", "AbodeNightView.ini.tmp") + "' is denied.");
            Check(quoted.IndexOf(appdata, StringComparison.OrdinalIgnoreCase) < 0 &&
                  quoted.Contains(@"'%APPDATA%\AbodeNightView\AbodeNightView.ini.tmp'"),
                  "and so is an error message that quotes it, in any letter case", quoted);
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).TrimEnd('\\');
            string longer = profile + "by\\Downloads\\AbodeNightView.exe";
            Check(Config.Redact(longer) == longer &&
                  Config.Redact(profile + "\\Downloads") == "%USERPROFILE%\\Downloads" &&
                  Config.Redact(profile) == "%USERPROFILE%",
                  "the profile is replaced only where its folder name ends, not inside a longer one",
                  Config.Redact(longer));

            // Every save now flushes two files. Measured, because it runs on the UI
            // thread and a shortcut held down saves on every step.
            Config.UseFiles(oldIni, user);
            Config.Load();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 10; i++) { Config.Set("strength", 30 + i); Config.Save(); }
            sw.Stop();
            Console.WriteLine("         10 saves, both files flushed: " + sw.ElapsedMilliseconds + " ms");
        }
        finally
        {
            Config.UseFile(realPath);
            Config.Load();
            try { Directory.Delete(root, true); } catch { }
        }
    }

    // --------------------------------------------------- previous version

    /// <summary>
    /// 1.4.3 and earlier wrote no per-user copy, so the first update from one of
    /// them has only the old version's own settings file to go on, wherever it
    /// was unpacked. tests\fixtures\AbodeNightView-1.4.3.ini was written by the
    /// 1.4.3 release binary itself (see tests\fixtures\README.md), and this lays
    /// it out the two ways a release zip ends up on a disk, puts a new copy next
    /// to it, and checks that every setting in it arrives.
    /// </summary>
    static void PreviousVersion()
    {
        Console.WriteLine("  Settings carried over from an earlier version next to this one");
        Console.WriteLine("  ------------------------------------------------------------------");

        string fixture = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                                      "tests", "fixtures", "AbodeNightView-1.4.3.ini");
        if (!File.Exists(fixture))
        {
            Check(false, "the 1.4.3 settings fixture is present", fixture);
            return;
        }
        string old143 = File.ReadAllText(fixture);

        string realPath = Config.Path;
        string root = Path.Combine(Path.GetTempPath(),
            "abodenv-prev-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        // Each layout gets a profile of its own. The profile folder exists, as
        // AppData always does; the per-user copy's folder inside it does not,
        // as on a machine that only ever ran 1.4.3.
        int profiles = 0;
        Func<string> freshCopy = () =>
            Path.Combine(Dir(Path.Combine(root, "profile" + (++profiles))), "AbodeNightView", "AbodeNightView.ini");
        Func<string, string> newCopyIn = folder => Path.Combine(Dir(folder), "AbodeNightView.ini");
        try
        {
            // Both extracted with Explorer's Extract All, which wraps the zip's folder.
            string oldIni = Put(Path.Combine(root, "extract-all", "AbodeNightView-1.4.3", "Abode Night View 1.4.3"), old143);
            string newIni = newCopyIn(Path.Combine(root, "extract-all", "AbodeNightView-1.5.0", "Abode Night View 1.5.0"));
            string user = freshCopy();
            Config.UseFiles(newIni, user);
            Config.Load();
            Check(Config.SeededFrom == oldIni,
                  "Extract All, both: a new copy finds the 1.4.3 settings", Config.SeededFrom);

            int keys = 0, same = 0;
            string differs = null;
            foreach (string raw in old143.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int eq = line.IndexOf('=');
                keys++;
                string want = line.Substring(eq + 1), got = Config.Str(line.Substring(0, eq), "(absent)");
                if (got == want || (want.Length == 0 && got == "(absent)")) same++;
                else if (differs == null) differs = line + " loaded as " + got;
            }
            Check(keys >= 20 && same == keys,
                  "every setting the 1.4.3 file holds loads with its value", same + " of " + keys + (differs == null ? "" : ", " + differs));
            Check(Config.Int("strength", 55, 0, 90) == 35 && !Config.Bool("enabled", true) &&
                  NightSchedule.Load().Active && NightSchedule.Load().Range == "22:15 – 06:45",
                  "including the strength, the off state, and the schedule", NightSchedule.Load().Range);
            Check(!Config.Has(ProductPrefs.PreviewsKey) && !ProductPrefs.DimPreviews && !ProductPrefs.DimNavigator,
                  "settings that version did not have start at their default: nothing but documents is dimmed", null);
            bool told = Array.TrueForAll(TargetRegistry.All, t => ProductPrefs.News(new[] { t }) == TrayState.PreviewsAreNew),
                 others = ProductPrefs.News(new AdobeTarget[0]) == null;

            Config.Set(ProductPrefs.PreviewsKey, "0");                 // as the program does with every setting at the first start
            Config.Save();
            Check(Config.LastSaveOk && File.Exists(newIni) && File.Exists(user) &&
                  File.ReadAllText(newIni).Contains("strength=35") && File.ReadAllText(user).Contains("strength=35"),
                  "the first save gives the new copy its own file and fills the per-user copy", Config.LastSaveError);
            Check(File.ReadAllText(oldIni) == old143,
                  "and the 1.4.3 file is left exactly as it was, so going back still works", null);
            Config.Load();
            Check(Config.SeededFrom == null, "after that, the new copy loads its own file", Config.SeededFrom);
            Check(told && others && ProductPrefs.News(TargetRegistry.All) == null,
                  "that previews can be dimmed is news at the first start with any product ticked, and never again", null);

            // Returning to defaults: both files deleted, the per-user folder left.
            File.Delete(newIni);
            File.Delete(user);
            Config.Load();
            Check(Config.SeededFrom == null && Config.Int("strength", 55, 0, 90) == 55,
                  "deleting both settings files returns to defaults, even with 1.4.3's folder next door",
                  Config.SeededFrom);
            Check(ProductPrefs.News(TargetRegistry.All) == null, "without any settings, as after a fresh install, nothing is news", null);

            // The zip's folder dragged out, or extracted "here": two siblings.
            string dragged = Path.Combine(root, "dragged");
            string draggedOld = Put(Path.Combine(dragged, "Abode Night View 1.4.3"), old143);
            Config.UseFiles(newCopyIn(Path.Combine(dragged, "Abode Night View 1.5.0")), freshCopy());
            Config.Load();
            Check(Config.SeededFrom == draggedOld && Config.Int("strength", 55, 0, 90) == 35,
                  "dragged out, both: the 1.4.3 folder beside it is found", Config.SeededFrom);

            // This is the only launch that looks for it, and a scanner can have the file for itself.
            Config.UseFiles(newCopyIn(Path.Combine(dragged, "Abode Night View 1.5.0")), freshCopy());
            using (HeldFor(draggedOld, 60, FileShare.None)) Config.Load();
            Check(!Config.LoadFailed && Config.SeededFrom == draggedOld && Config.Int("strength", 55, 0, 90) == 35,
                  "also when another program has it for itself for a moment", Config.SeededFrom ?? "not found");
            using (new FileStream(draggedOld, FileMode.Open, FileAccess.Read, FileShare.None)) Config.Load();
            bool said = Config.LoadFailed;
            Config.Save();
            said &= !File.Exists(Config.Path);
            Config.Load();
            Check(said && Config.SeededFrom == draggedOld && Config.Int("strength", 55, 0, 90) == 35,
                  "and if it takes longer, nothing is saved, and the next launch finds it", Config.SeededFrom ?? "not found");

            // One that cannot be opened at all, such as one that is only in the cloud while the
            // program for that is not running, would be the same at every launch.
            string away = Path.Combine(root, "away"), awayOld = Put(Path.Combine(away, "Abode Night View 1.4.3"), old143);
            Config.UseFiles(newCopyIn(Path.Combine(away, "Abode Night View 1.5.0")), freshCopy());
            if (!HarnessNative.MakeUnreadable(awayOld)) Console.WriteLine("  [SKIP] the drive of the temporary files has no reparse points, so nothing was proved here.");
            else
            {
                string why = null;
                try { File.ReadAllText(awayOld); } catch (IOException e) { why = "error " + (System.Runtime.InteropServices.Marshal.GetHRForException(e) & 0xFFFF); }
                Config.Load();
                bool began = !Config.LoadFailed && Config.Int("strength", 55, 0, 90) == 55;
                Config.Set("strength", "70");
                Config.Save();
                Config.Load();
                Check(why != null && began && Config.LastSaveOk && !Config.LoadFailed && Config.Int("strength", 55, 0, 90) == 70,
                      "one that cannot be opened at all does not keep the program from ever saving anything", why ?? "it could be read");
            }

            // The two shapes mixed, either way round.
            string mixA = Path.Combine(root, "old-dragged-new-extracted");
            string mixAOld = Put(Path.Combine(mixA, "Abode Night View 1.4.3"), old143);
            Config.UseFiles(newCopyIn(Path.Combine(mixA, "AbodeNightView-1.5.0", "Abode Night View 1.5.0")), freshCopy());
            Config.Load();
            Check(Config.SeededFrom == mixAOld,
                  "old dragged out, new extracted with Extract All: found", Config.SeededFrom);

            string mixB = Path.Combine(root, "old-extracted-new-dragged");
            string mixBOld = Put(Path.Combine(mixB, "AbodeNightView-1.4.3", "Abode Night View 1.4.3"), old143);
            Config.UseFiles(newCopyIn(Path.Combine(mixB, "Abode Night View 1.5.0")), freshCopy());
            Config.Load();
            Check(Config.SeededFrom == mixBOld,
                  "old extracted with Extract All, new dragged out: found", Config.SeededFrom);

            // The new version unzipped inside the old one's folder.
            string inside = Path.Combine(root, "inside");
            string insideOld = Put(Path.Combine(inside, "Abode Night View 1.4.3"), old143);
            Config.UseFiles(newCopyIn(Path.Combine(inside, "Abode Night View 1.4.3", "AbodeNightView-1.5.0",
                                                   "Abode Night View 1.5.0")), freshCopy());
            Config.Load();
            Check(Config.SeededFrom == insideOld,
                  "the new version unzipped inside the old one's folder: found", Config.SeededFrom);

            // Two earlier versions: the more recently written file was the one in
            // use -- here the one whose name sorts FIRST, so finding order cannot
            // pass for the rule.
            string newer = Put(Path.Combine(dragged, "Abode Night View 1.4.2"),
                               old143.Replace("strength=35", "strength=10"));
            File.SetLastWriteTimeUtc(draggedOld, File.GetLastWriteTimeUtc(newer).AddDays(-3));
            Config.UseFiles(newCopyIn(Path.Combine(dragged, "Abode Night View 1.5.0")), freshCopy());
            Config.Load();
            Check(Config.SeededFrom == newer && Config.Int("strength", 55, 0, 90) == 10,
                  "with two earlier versions beside it, the most recently written file wins, whatever its name",
                  Config.SeededFrom);

            // A per-user copy, once one exists, is newer than anything found this way.
            string withCopy = freshCopy();
            Dir(Path.GetDirectoryName(withCopy));
            File.WriteAllText(withCopy, "schema=3\nstrength=60\n");
            Config.UseFiles(newCopyIn(Path.Combine(dragged, "Abode Night View 1.5.0")), withCopy);
            Config.Load();
            Check(Config.SeededFrom == withCopy && Config.Int("strength", 55, 0, 90) == 60,
                  "a per-user copy wins over an earlier version found nearby", Config.SeededFrom);

            // What is not read: folders not named like a release, and a file named
            // like ours that Save did not write.
            string decoys = Path.Combine(root, "decoys");
            Put(Path.Combine(decoys, "Some Other Tool"), old143);
            Put(Path.Combine(decoys, "Abode Night View notes"), "strength=90\n");
            Config.UseFiles(newCopyIn(Path.Combine(decoys, "Abode Night View 1.5.0")), freshCopy());
            Config.Load();
            Check(Config.SeededFrom == null && Config.Int("strength", 55, 0, 90) == 55,
                  "a folder not named like a release, and a file Save did not write, are both ignored",
                  Config.SeededFrom);

            // Only a copy inside a release-named wrapper looks a level further up.
            string loose = Path.Combine(root, "loose");
            Put(Path.Combine(loose, "AbodeNightView-1.4.3", "Abode Night View 1.4.3"), old143);
            Config.UseFiles(newCopyIn(Path.Combine(loose, "Tools", "Dimmer")), freshCopy());
            Config.Load();
            Check(Config.SeededFrom == null,
                  "a copy in folders of the user's own naming does not search above them", Config.SeededFrom);

            // Nothing outside the folder under --portable, or with the copy off.
            string draggedNew = Path.Combine(dragged, "Abode Night View 1.5.0", "AbodeNightView.ini");
            bool wasPortableOnly = Config.PortableOnly;
            try
            {
                Config.PortableOnly = true;
                Config.UseFiles(draggedNew, freshCopy());
                Config.Load();
                Check(Config.SeededFrom == null && Config.Int("strength", 55, 0, 90) == 55,
                      "--portable does not look at earlier versions", Config.SeededFrom);
            }
            finally { Config.PortableOnly = wasPortableOnly; }
            Config.UseFile(draggedNew);
            Config.Load();
            Check(Config.SeededFrom == null,
                  "and neither does a copy with the per-user copy off", Config.SeededFrom);
        }
        finally
        {
            Config.UseFile(realPath);
            Config.Load();
            try { Directory.Delete(root, true); } catch { }
        }
    }

    static string Dir(string path) { Directory.CreateDirectory(path); return path; }

    static string Put(string folder, string text)
    {
        string file = Path.Combine(Dir(folder), "AbodeNightView.ini");
        File.WriteAllText(file, text);
        return file;
    }

    // --------------------------------------------------- deferred saves

    static void OneLaunch()
    {
        Console.WriteLine("  Values given on the command line");
        Console.WriteLine("  ------------------------------------------------------------------");

        // Started with --strength=90 --products=indesign --schedule=off --previews=off.
        var stored = new System.Collections.Generic.Dictionary<string, string>
        { { "strength", "20" }, { "target.indesign", "1" }, { "target.acrobat", "1" }, { "enabled", "1" },
          { ProductPrefs.PreviewsKey, "1" } };
        foreach (var kv in new NightSchedule { Active = true, From = ClockTime.Of(21, 0), To = ClockTime.Of(6, 0) }.Values())
            stored[kv.Key] = kv.Value;
        var live = new System.Collections.Generic.Dictionary<string, string>(stored);
        live["strength"] = "90"; live["target.acrobat"] = "0"; live["schedule"] = "0";
        live[ProductPrefs.PreviewsKey] = "0";

        var launch = new LaunchValues();
        launch.Note(stored, live);
        string wrong = null;
        foreach (var kv in live)
            if (launch.ToSave(kv.Key, kv.Value) != stored[kv.Key]) wrong = kv.Key;
        Check(wrong == null, "a save keeps the stored value of everything the command line changed", wrong);
        Check(launch.ToSave("enabled", "0") == "0", "and still saves what was changed by hand", null);
        Check(launch.ToSave("strength", "85") == "85" && launch.ToSave("strength", "90") == "90",
              "a setting the command line gave is saved again once it is changed by hand", null);
        Check(launch.ToSave("target.acrobat", "0") == "1",
              "without affecting the others", null);

        // --schedule=22:00-05:00, then the range is set to 23:00-05:00 in the tray.
        launch = new LaunchValues();
        launch.Note(new System.Collections.Generic.Dictionary<string, string>
                    { { NightSchedule.KeyFrom, "21:00" }, { NightSchedule.KeyTo, "06:00" } },
                    new System.Collections.Generic.Dictionary<string, string>
                    { { NightSchedule.KeyFrom, "22:00" }, { NightSchedule.KeyTo, "05:00" } });
        launch.Forget(NightSchedule.KeyFrom); launch.Forget(NightSchedule.KeyTo);
        Check(launch.ToSave(NightSchedule.KeyFrom, "23:00") == "23:00" &&
              launch.ToSave(NightSchedule.KeyTo, "05:00") == "05:00",
              "a range set by hand is saved whole, not half from the settings file", null);
    }

    /// <summary>
    /// A strength shortcut held down repeats about 30 times a second, and every
    /// save flushes two files. The steps have to be saved once, after they stop
    /// -- and nothing may be lost to that, on exit or when another save comes
    /// along first.
    /// </summary>
    static void DeferredSaves()
    {
        Console.WriteLine("  Saves from a held strength shortcut wait for it to stop");
        Console.WriteLine("  ------------------------------------------------------------------");

        int saves = 0;
        using (var save = new DeferredSave(patient => { saves++; return true; }))
        {
            // Steps 150 ms apart for longer than the delay, as a held key or a few
            // quick presses make them: a save that waited only for the FIRST step
            // would land in the middle of these.
            bool quiet = true;
            for (int step = 0; step < 6; step++)
            {
                save.Soon();
                PumpFor(150, () => false);
                if (saves != 0) quiet = false;
            }
            Check(quiet && save.Pending && 6 * 150 > DeferredSave.Delay,
                  "steps that keep coming for longer than the delay write nothing yet", Wording.Count(saves, "save", "saves"));
            PumpFor(DeferredSave.Delay * 3, () => saves > 0);
            Check(saves == 1 && !save.Pending,
                  "they are written once, after the steps stop", Wording.Count(saves, "save", "saves"));

            save.Soon();
            save.Now();
            Check(saves == 2 && !save.Pending,
                  "a save made meanwhile, from a click, writes the pending change with it", Wording.Count(saves, "save", "saves"));
            PumpFor(DeferredSave.Delay * 2, () => saves > 2);
            Check(saves == 2, "and it is not written a second time", Wording.Count(saves, "save", "saves"));

            save.Soon();
            save.Flush();
            Check(saves == 3 && !save.Pending, "exiting writes a pending save first", Wording.Count(saves, "save", "saves"));
            save.Flush();
            Check(saves == 3, "and with nothing pending, exiting writes nothing", Wording.Count(saves, "save", "saves"));
        }

        // A save that never gets through: tried again less and less often, and then no more. A new
        // change begins anew, and exiting tries it whatever has been before.
        int tries = 0;
        string waited = "";
        var at = new List<long>();
        var time = System.Diagnostics.Stopwatch.StartNew();
        using (var save = new DeferredSave(patient => { tries++; waited += patient ? "w" : "-"; at.Add(time.ElapsedMilliseconds); return false; }, 20))
        {
            save.Now();
            PumpFor(3000, () => tries > 1 + DeferredSave.Tries);
            bool slower = at.Count > 4 && at[at.Count - 1] - at[at.Count - 2] > 4 * (at[2] - at[1]);
            Check(tries == 1 + DeferredSave.Tries && slower && save.Pending, "a save that never gets through is tried again less and less often, and then no more", tries + " tries at " + string.Join(", ", at.ConvertAll(x => x.ToString(CultureInfo.InvariantCulture)).ToArray()) + " ms");
            tries = 0;
            save.Now();
            PumpFor(100, () => tries > 1);
            Check(tries > 1, "with the next change, that begins anew", tries + " tries");
            PumpFor(3000, () => tries > DeferredSave.Tries);
            tries = 0;
            save.Soon();
            PumpFor(DeferredSave.Delay + 1000, () => tries > 1);
            Check(tries > 1 && waited.EndsWith("w-"), "and with one by a strength shortcut, and the first of these tries waits for the file as well", tries + " tries, " + waited);
            int soFar = tries;
            save.Flush();
            Check(tries == soFar + 1 && save.Pending, "and exiting tries it once more", null);
            Check(waited.StartsWith("w------w------w-") && waited.EndsWith("-w") && waited.IndexOf('w', 15) == waited.Length - 1,
                  "only the change itself and the exit wait for the file, and no try in between", waited);
        }
    }

    static void PumpFor(int ms, Func<bool> done)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < ms && !done())
        {
            Application.DoEvents();
            System.Threading.Thread.Sleep(10);
        }
    }

    // ----------------------------------------------------------- migration

    /// <summary>
    /// A Night View 1.0 settings file must come forward without the user losing
    /// anything, and the one key whose MEANING changed must be translated rather
    /// than carried over verbatim.
    ///
    /// Schema 3 is the other direction: something has to be TAKEN AWAY, and
    /// only from the users who never chose it. That is the whole difficulty of
    /// withdrawing a default, and it is what the second half of this tests.
    /// </summary>
    static void Migration()
    {
        Console.WriteLine("  Settings migration from Night View 1.0");
        Console.WriteLine("  ------------------------------------------------------------------");

        WithdrawnDefaults();

        string realPath = Config.Path;
        string dir = Path.Combine(Path.GetTempPath(),
            "abodenv-migrate-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(dir);
        try
        {
            string old = Path.Combine(dir, "NightView.ini");
            File.WriteAllText(old,
                "# Night View settings.\n" +
                "strength=35\n" +
                "mode=warm\n" +
                "warm=77\n" +
                "target=owldoc\n" +
                "enabled=0\n" +
                "captures=0\n" +
                "zmode=above\n" +
                "hotkey.toggle=Ctrl+Alt+J\n" +
                "something.from.the.future=42\n");

            Config.UseFile(Path.Combine(dir, "AbodeNightView.ini"));
            Config.Load();

            Check(Config.MigratedFrom != null, "a Night View 1.0 file next to the new one is found",
                  Config.MigratedFrom);
            Check(Config.Int("strength", 55, 0, 90) == 35, "strength survives migration",
                  "35 -> " + Config.Int("strength", 55, 0, 90));
            Check(Config.Str("mode", "neutral") == "warm" && Config.Int("warm", 60, 0, 255) == 77,
                  "mode and warmth survive migration", null);
            Check(Config.Bool("enabled", true) == false, "the off state survives migration", null);
            Check(Config.Str("zmode", "owned") == "above", "the z-order mode survives migration", null);
            Check(Config.Str("hotkey.toggle", "?") == "Ctrl+Alt+J",
                  "a customized shortcut survives migration", null);

            // The one key that changed meaning: "target" named a region, and there
            // was only one product it could apply to.
            Check(Config.Str("region.indesign", "?") == Region.Document,
                  "target=owldoc becomes region.indesign=document",
                  Config.Str("region.indesign", "(absent)"));
            Check(Config.Str("target", "(gone)") == "(gone)",
                  "the ambiguous old key is not left behind", null);
            Check(Config.Str("something.from.the.future", "?") == "42",
                  "an unknown key is preserved, not discarded", null);

            // Saving must produce the new file and leave the old one alone, so a
            // downgrade is still possible.
            Config.Save();
            Check(Config.LastSaveOk && File.Exists(Path.Combine(dir, "AbodeNightView.ini")),
                  "the migrated settings are written to the new file", null);
            Check(File.Exists(old), "the Night View 1.0 file is left in place", null);

            // And a second load must NOT re-import: the new file wins.
            Config.UseFile(Path.Combine(dir, "AbodeNightView.ini"));
            Config.Load();
            Check(Config.MigratedFrom == null, "migration happens once, not on every launch", null);
            Check(Config.Int("strength", 55, 0, 90) == 35, "the migrated value is what loads", null);
            Check(Config.Int("schema", 0, 0, 99) == Config.Schema,
                  "a schema version is recorded", "schema=" + Config.Int("schema", 0, 0, 99));
        }
        finally
        {
            Config.UseFile(realPath);
            Config.Load();
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    /// <summary>
    /// The 1.2 default shortcuts were Ctrl+Alt+&lt;key&gt;, which IS AltGr on every
    /// layout that has one, so they were withdrawn. Withdrawing a default means
    /// deleting a line out of settings files that already exist, and the line
    /// looks identical whether the user chose it or inherited it. The only
    /// honest discriminator is "is it still exactly what we wrote?" -- which is
    /// what this asserts, in both directions.
    /// </summary>
    static void WithdrawnDefaults()
    {
        string realPath = Config.Path;
        string dir = Path.Combine(Path.GetTempPath(),
            "abodenv-withdraw-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(dir);
        string ini = Path.Combine(dir, "AbodeNightView.ini");
        try
        {
            // A 1.2 file that was never touched: all four are the shipped
            // defaults and all four go.
            File.WriteAllText(ini,
                "schema=2\n" +
                "hotkey.toggle=Ctrl+Alt+N\n" +
                "hotkey.brighter=Ctrl+Alt+Up\n" +
                "hotkey.darker=Ctrl+Alt+Down\n" +
                "hotkey.quit=Ctrl+Alt+Q\n" +
                "strength=55\n");
            Config.UseFile(ini);
            Config.Load();
            Check(Config.Str("hotkey.toggle", "") == "" && Config.Str("hotkey.quit", "") == "",
                  "an untouched 1.2 file loses the four Ctrl+Alt defaults it never chose",
                  "dropped " + Config.DroppedHotkeys);
            Check(Config.DroppedHotkeys == 4,
                  "and the withdrawal is counted, so the startup notification can report it",
                  Config.DroppedHotkeys.ToString());
            Check(Config.Int("strength", 0, 0, 90) == 55,
                  "everything else in the file is untouched", null);

            // A file where the user picked their own: theirs is a choice, and a
            // choice is not ours to withdraw.
            File.WriteAllText(ini,
                "schema=2\n" +
                "hotkey.toggle=Ctrl+Shift+F9\n" +
                "hotkey.quit=Ctrl+Alt+Q\n");
            Config.Load();
            Check(Config.Str("hotkey.toggle", "") == "Ctrl+Shift+F9",
                  "a shortcut the user set themselves survives the withdrawal",
                  Config.Str("hotkey.toggle", "(gone)"));
            Check(Config.Str("hotkey.quit", "") == "" && Config.DroppedHotkeys == 1,
                  "and only the one they never touched is dropped", null);

            // Idempotent: a file already at schema 3 is left alone, so somebody
            // who deliberately binds Ctrl+Alt+N back keeps it.
            File.WriteAllText(ini, "schema=3\nhotkey.toggle=Ctrl+Alt+N\n");
            Config.Load();
            Check(Config.Str("hotkey.toggle", "") == "Ctrl+Alt+N" && Config.DroppedHotkeys == 0,
                  "and rebinding one deliberately, at schema 3, is not undone on the next launch",
                  Config.Str("hotkey.toggle", "(gone)"));
        }
        finally
        {
            Config.UseFile(realPath);
            Config.Load();
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    // ------------------------------------------------------------ adapters

    /// <summary>
    /// The target registry is data as much as code, and the failure mode of a
    /// mistake in it is a product that silently never attaches.
    /// </summary>
    static void Adapters()
    {
        Console.WriteLine("  Target adapters");
        Console.WriteLine("  ------------------------------------------------------------------");

        var ids = new System.Collections.Generic.List<string>();
        bool wellFormed = true;
        foreach (var t in TargetRegistry.All)
        {
            if (string.IsNullOrEmpty(t.Id) || string.IsNullOrEmpty(t.Family) ||
                t.ProcessNames.Length == 0 || t.FrameClasses.Length == 0 ||
                string.IsNullOrEmpty(t.ExpectedStructure)) wellFormed = false;
            if (Region.Normalize(t.DefaultRegion) == null) wellFormed = false;
            if (ids.Contains(t.Id)) wellFormed = false;
            ids.Add(t.Id);
            if (TargetRegistry.ById(t.Id) != t) wellFormed = false;
        }
        Check(wellFormed, "every adapter is well formed and uniquely addressable",
              string.Join(", ", ids.ToArray()));
        Check(TargetRegistry.ById("nosuchproduct") == null,
              "an unknown product id resolves to nothing rather than to the first one", null);

        // Regions, including the one spelling Night View 1.0 wrote.
        Check(Region.Normalize("owldoc") == Region.Document,
              "the legacy region name maps forward", null);
        Check(Region.Normalize("  CANVAS  ") == Region.Canvas,
              "region names are trimmed and case-insensitive", null);
        Check(Region.Normalize("banana") == null,
              "an unknown region is rejected rather than guessed at", null);
        Check(Region.Normalize(null) == null && Region.Normalize("") == null,
              "an absent region is reported as absent, not silently defaulted", null);

        // --probe goes to a public issue, and an Adobe window's title carries the
        // name of the document in it.
        using (var f = new Form { Text = "secret-document-name.indd", ShowInTaskbar = false })
        {
            f.Show();
            string me;
            using (var p = System.Diagnostics.Process.GetCurrentProcess()) me = p.ProcessName;
            var lines = TargetRegistry.TopLevelClasses(new GenericTarget("x", "X", me, "*"));
            bool clean = lines.Count > 0 && lines[0] != "(none visible)";
            foreach (string line in lines) if (line.Contains("secret-document-name")) clean = false;
            Check(clean, "--probe lists a product's windows without their titles", lines[0]);

            // The live report does the same for windows that could be a dialog of a
            // version whose dialogs have another class.
            var mine = new PhotoshopTarget("x", "X", me, "NoSuchFrame");
            lines = TargetRegistry.NotDialogs(new AdobeTarget[] { mine });
            string at = f.Width + "x" + f.Height;
            Check(lines.Exists(l => l.Contains(Native.ClassOf(f.Handle) + " with a title bar") && l.Contains(at)) &&
                  !lines.Exists(l => l.Contains("secret-document-name")),
                  "and the live report the windows that are no dialogs it knows, also without", lines.Count == 0 ? "none" : lines[0]);
            using (var small = new Form { Size = new Size(200, 120), ShowInTaskbar = false })
            {
                small.Show();
                lines = TargetRegistry.NotDialogs(new AdobeTarget[] { mine });
            }
            Check(lines.Exists(l => l.Contains(at + ", the largest of ")), "with one line for a class, and the size of the largest in it",
                  lines.Count == 0 ? "none" : lines[0]);
            Check(TargetRegistry.NotDialogs(new[] { TargetRegistry.ById("indesign") }).Count == 0,
                  "but none of a product whose dialogs are not looked at", null);

            uint pid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
            Check(TargetRegistry.AsDialog(f.Handle, "PSFloatC", pid, TargetRegistry.ById("photoshop")) == null &&
                  TargetRegistry.AsDialog(f.Handle, "PSFloatC", pid, mine) != null,
                  "a window with the class of Photoshop's dialogs is one only in Photoshop", null);
        }

        // The runtime adapter the audit harness uses.
        AdobeTarget g = GenericTarget.Parse("id:Family:proc:Cls");
        Check(g != null && g.Id == "id" && g.ProcessNames[0] == "proc" && g.FrameClasses[0] == "Cls",
              "--adapter= parses a four-field descriptor", null);
        AdobeTarget owl = GenericTarget.Parse("h:H:p:C:owl");
        Check(owl is OwlTarget, "--adapter=...:owl builds a real OWL adapter, not a stand-in", null);
        AdobeTarget shop = GenericTarget.Parse("h:H:p:C:photoshop");
        Check(shop is PhotoshopTarget && shop.Id == "h" && shop.OwnsProcess("p") && shop.OwnsFrameClass("C") && !shop.OwnsProcess("Photoshop"),
              "and --adapter=...:photoshop a real Photoshop adapter for another window", null);
        Check(GenericTarget.Parse("too:few") == null &&
              GenericTarget.Parse("") == null &&
              GenericTarget.Parse("a::c:d") == null,
              "a malformed --adapter= descriptor is refused", null);
        Check(TargetRegistry.ById("id") == null,
              "a runtime adapter is not in the shipped registry", null);

        // Photoshop is off by default on purpose, and that decision is part of the
        // product rather than an accident of ordering.
        AdobeTarget ps = TargetRegistry.ById("photoshop");
        Check(ps != null && !ps.DefaultEnabled && ps.SemanticNote != null,
              "Photoshop defaults off and says why", ps == null ? null : ps.SemanticNote);
        AdobeTarget id = TargetRegistry.ById("indesign");
        Check(id != null && id.DefaultEnabled && id.DefaultRegion == Region.Canvas,
              "InDesign keeps its verified default: on, canvas", null);
        Check(ps != null && ps.DefaultRegion == Region.Document,
              "Photoshop's default region is the whole document viewport",
              ps == null ? null : ps.DefaultRegion);

        // Which windows are looked into. The styles are those recorded in Photoshop:
        // Image Size, a dialog without a size grip, an older filter, the Filter Gallery, and
        // a picker for gradients.
        Check(ps.IsDialog("PSFloatC", 0x94CC0031) && ps.IsDialog("PSFloatC", 0x94C80031) && ps.IsDialog("StandardMultiplugin_WindowClass", 0x14C80000) &&
              ps.IsDialog("PSFilter_WindowClass", 0x14C40000),
              "Photoshop's windows with a title bar are dialogs", string.Join(", ", ps.DialogClasses));
        Check(!ps.IsDialog("PSFloatC", 0x94000040), "and its small pickers without one are not", null);
        Check(ps.OwnsDialogClass("PSFloatC") && ps.OwnsDialogClass("StandardMultiplugin_WindowClass") && ps.OwnsDialogClass("PSFilter_WindowClass") &&
              ps.OwnsDialogClass("#32770") && !ps.OwnsDialogClass("PSDialogBox") && !ps.OwnsDialogClass("Photoshop"),
              "of four classes; an alert and the application itself are not among them", null);

        // Every program has standard dialogs, and in Photoshop, the file dialog of Windows is
        // one. Save for Web and Export As are told by four things, each of which is needed. The
        // first three are their size, that it can be changed, and a window that fills them.
        Native.RECT room = MadeUpDialog.Rect(0, 0, 2560, 1392);
        Func<uint, int, int, int, string, int[], bool> taken = (style, w, h, dpi, inside, at) =>
            ps.IsDialog("#32770", style) && ps.IsCommon("#32770") && !ps.IsCommon("PSFloatC") &&
            ps.IsDialogBy("#32770", style, w, h, dpi, room, inside, MadeUpDialog.Rect(at[0], at[1], at[2], at[3]));
        const string pane = "DroverLord - Window Class";
        const uint sized = 0x96CC0084, fixedSize = 0x96C80084;
        var screens = new List<int[]>();
        Check(taken(sized, 1119, 842, 96, pane, new[] { 0, 0, 1119, 842 }) && taken(sized, 1200, 860, 96, pane, new[] { 0, 0, 1200, 860 }) &&
              taken(sized, 1679, 1263, 144, pane, new[] { 0, 0, 1679, 1263 }),
              "Save for Web and Export As are dialogs to look at", null);
        string wrong = null;
        foreach (int[] size in new[] { new[] { 704, 450 }, new[] { 410, 536 }, new[] { 426, 351 }, new[] { 418, 392 }, new[] { 472, 342 }, new[] { 463, 196 } })
            if (taken(fixedSize, size[0], size[1], 96, pane, new[] { 0, 0, size[0], size[1] }) || taken(sized, size[0], size[1], 96, pane, new[] { 0, 0, size[0], size[1] }))
                wrong = wrong ?? size[0] + "x" + size[1];
        Check(wrong == null, "the adjustments of Photoshop 2027, which are built the same way, are not: they are smaller", wrong);
        Check(!taken(fixedSize, 1200, 860, 96, pane, new[] { 0, 0, 1200, 860 }), "nor is a large one that cannot be resized", null);
        Check(!taken(sized, 1000, 700, 144, pane, new[] { 0, 0, 1000, 700 }), "nor one that is only large because of the scaling", null);
        // On a small screen, or a strongly scaled one, there may be no room for 800 by 600. The
        // two have what is left without the task bar and their title bar there, and a tenth less
        // if they are not maximized.
        foreach (int[] screen in new[] { new[] { 1366, 768, 100 }, new[] { 1366, 768, 125 }, new[] { 1920, 1080, 150 }, new[] { 1920, 1080, 175 },
                                         new[] { 1920, 1200, 200 }, new[] { 2560, 1600, 250 }, new[] { 3840, 2160, 300 } })
        {
            int scale = screen[2], dpi = 96 * scale / 100;
            room = MadeUpDialog.Rect(0, 0, screen[0], screen[1] - 48 * scale / 100);
            int w = room.W * 9 / 10, h = (room.H - 31 * scale / 100) * 9 / 10;
            if (!taken(sized, w, h, dpi, pane, new[] { 0, 0, w, h }) || taken(sized, w, h * 3 / 4, dpi, pane, new[] { 0, 0, w, h * 3 / 4 }) ||
                taken(fixedSize, w, h, dpi, pane, new[] { 0, 0, w, h }))
                wrong = wrong ?? screen[0] + "x" + screen[1] + " at " + scale + " %: " + w + "x" + h;
            // And at the least size that is taken there, for the fourth thing below.
            foreach (int[] size in new[] { new[] { w, h }, new[] { room.W * 4 / 5, room.H * 4 / 5 } })
                screens.Add(new[] { size[0], size[1], scale });
        }
        room = MadeUpDialog.Rect(0, 0, 2560, 1392);
        Check(wrong == null, "where a screen has no room for that size, four fifths of it are enough", wrong);
        foreach (string inside in new[] { "DUIViewWndClassName", "DirectUIHWND", "WorkerW", "ReBarWindow32", "Edit", "Button", "ComboBoxEx32", "Static", "ScrollBar", "" })
            if (taken(sized, 1200, 860, 96, inside, new[] { 0, 0, 1200, 860 })) wrong = wrong ?? inside;
        Check(wrong == null, "and never the file dialogs of Windows, whatever is in them", wrong);
        Check(!taken(sized, 1200, 860, 96, pane, new[] { 990, 194, 148, 18 }) && !taken(sized, 1200, 860, 96, pane, new[] { 0, 0, 1200, 400 }) &&
              !taken(sized, 1200, 860, 96, pane, new[] { 60, 0, 1140, 860 }) && !taken(sized, 1200, 860, 96, pane, new[] { 0, 60, 1200, 800 }),
              "nor one that such a window does not fill, from the upper left corner on", null);

        // All of that holds for New Document as well. The fourth thing is a text field at the
        // left edge, near the bottom or the top. The made-up ones have theirs where they were
        // recorded in both years, at these five sizes.
        Func<MadeUpDialog, int, int, double, bool> told = (d, w, h, k) =>
            d.ControlsAt(k).Exists(c => ps.IsToldBy("#32770", w, h, 96, c));
        Func<MadeUpDialog, double, bool> tells = (d, k) => told(d, (int)Math.Round(d.W * k), (int)Math.Round(d.H * k), k);
        double[] scalings = { 1, 1.25, 1.5, 1.75, 2, 2.5, 3 };
        foreach (var d in new[] { MadeUpDialog.SaveForWeb(), MadeUpDialog.SaveForWeb(1359, 982),
                                  MadeUpDialog.ExportAs(), MadeUpDialog.ExportAs(1440, 1000), MadeUpDialog.ExportAs(960, 720) })
            foreach (double k in scalings) if (!tells(d, k)) wrong = wrong ?? d.Name + " " + d.W + "x" + d.H + " at " + k * 100 + " %";
        Check(wrong == null, "the zoom tells Save for Web, and the size to export in Export As, at every size that was recorded", wrong);
        foreach (int[] size in screens)
            foreach (var d in new[] { MadeUpDialog.SaveForWeb(size[0] * 100 / size[2], size[1] * 100 / size[2]), MadeUpDialog.ExportAs(size[0] * 100 / size[2], size[1] * 100 / size[2]) })
                if (!told(d, size[0], size[1], size[2] / 100.0)) wrong = wrong ?? d.Name + ", " + size[0] + "x" + size[1] + " at " + size[2] + " %";
        Check(wrong == null && screens.Count == 14, "and on a small screen, or a strongly scaled one", wrong);

        MadeUpDialog made = MadeUpDialog.NewDocument();
        Picture templates = made.Paint(50, 1, Picture.Photo(made.Preview.W, made.Preview.H));
        Check(taken(sized, made.W, made.H, 96, pane, new[] { 0, 0, made.W, made.H }) &&
              Dims(PreviewFinder.Find(templates.Px, templates.W, templates.H, made.ControlsAt(1), 96, false)),
              "precondition: New Document has the first three things, and pictures that a search would find", null);
        foreach (int[] size in new[] { new[] { 1080, 690 }, new[] { 810, 610 }, new[] { 1600, 1000 }, new[] { 2400, 1300 } })
            foreach (double k in scalings)
                if (tells(MadeUpDialog.NewDocument(size[0], size[1]), k) || tells(MadeUpDialog.NewDocument(size[0], size[1], false), k))
                    wrong = wrong ?? size[0] + "x" + size[1] + " at " + k * 100 + " %";
        Check(wrong == null, "New Document is not to be looked at: its fields are on the right, or not there yet", wrong);
        foreach (var other in new Dictionary<string, string> {
            { "beside a list", "Edit 160 60 50 20; Edit 230 100 640 20; Edit 160 650 50 20" }, { "in the middle of the edge", "Edit 42 160 36 18; Edit 42 340 36 18; Edit 42 500 36 18" },
            { "as wide as the templates", "Edit 24 652 560 24; Edit 24 60 560 24" }, { "without a size", "Edit 0 0 0 0; Edit 42 82 36 0" },
            { "put away below", "Edit 42 5000 36 18" }, { "to the left", "Edit -32000 82 36 18" }, { "or above", "Edit 42 -400 36 18" },
            { "of another kind", "Button 42 82 36 18; ComboBox 42 82 36 18; Static 57 636 46 16; ScrollBar 57 636 46 16" } })
            if (tells(new MadeUpDialog(other.Key, 900, 700, true, other.Value), 1)) wrong = wrong ?? other.Key;
        Check(wrong == null, "nor is any with a field that is elsewhere, or with something else at that place", wrong);
        ToldBySize();
        var probe = new StringWriter();
        TargetRegistry.Probe(probe, ps, false, true, false);
        Check(Array.TrueForAll(ps.DialogClasses, c => probe.ToString().Contains(c)), "and --probe names the classes it looks for", null);
        Check(probe.ToString().Contains("previews in dialogs  off") && probe.ToString().Contains("Navigator panel      on"),
              "and says whether the previews and the Navigator are dimmed", null);

        // The tray menu lists products by the short name. "Adobe" in front of
        // every line sorts nothing and tells the reader nothing.
        bool shortened = true;
        var names = new System.Collections.Generic.List<string>();
        foreach (var t in TargetRegistry.All)
        {
            names.Add(t.ShortName);
            if (t.ShortName.StartsWith("Adobe", StringComparison.OrdinalIgnoreCase)) shortened = false;
            if (t.Family.IndexOf(t.ShortName, StringComparison.Ordinal) < 0) shortened = false;
        }
        Check(shortened, "every product has a short name with no \"Adobe\" in it",
              string.Join(", ", names.ToArray()));
        Check(TargetRegistry.ById("indesign").ShortName == "InDesign" &&
              TargetRegistry.ById("acrobat").ShortName == "Acrobat",
              "and it is the family name minus the word, not a second hand-typed list", null);
        Check(AdobeTarget.Shorten("Adobe InDesign 2026") == "InDesign 2026",
              "a ProductName read from a running executable is shortened the same way",
              AdobeTarget.Shorten("Adobe InDesign 2026"));
        Check(AdobeTarget.Shorten("InCopy") == "InCopy" && AdobeTarget.Shorten("") == "" &&
              AdobeTarget.Shorten(null) == null,
              "and a name with nothing to strip, or no name at all, survives it", null);

        // The full name is still what the reports print: --probe is read by
        // somebody who may not have the context the tray menu has.
        Check(TargetRegistry.ById("indesign").Family == "Adobe InDesign",
              "the full family name is kept for the probe and the diagnostics", null);

        // Statuses. Every product is NotRunning against an empty frame list, so
        // this asserts the shape of the answer rather than the machine's state.
        var survey = TargetRegistry.Survey(TargetRegistry.All,
                                           new System.Collections.Generic.List<DetectedFrame>());
        Check(survey.Count == TargetRegistry.All.Length,
              "the survey answers for every adapter, once each", survey.Count + " entries");
        Check(TargetRegistry.Explain(TargetStatus.Unsupported) == "unsupported version" &&
              TargetRegistry.Explain(TargetStatus.NoDocument) == "no document open" &&
              TargetRegistry.Explain(TargetStatus.NotRunning) == "not running",
              "the four statuses have one set of words between them", null);

        // The caller only tracks frames for products the user has switched ON,
        // so the survey is asked about products it was handed no frame for on
        // every single call. The answer must not depend on that: an unticked
        // Photoshop that is running and has no document open was being reported
        // as an unsupported version, which is a bug report about a version that
        // is fine.
        //
        // On a machine with no Adobe application running this passes trivially
        // -- both sides are all NotRunning -- and on one with any of them open
        // it is the whole of the fault.
        var frames = TargetRegistry.Discover(TargetRegistry.All);
        var withFrames = TargetRegistry.Survey(TargetRegistry.All, frames);
        var withNone = TargetRegistry.Survey(TargetRegistry.All,
                                             new System.Collections.Generic.List<DetectedFrame>());
        string disagreed = null;
        foreach (var t in TargetRegistry.All)
            if (withFrames[t.Id] != withNone[t.Id])
                disagreed = t.Id + ": " + TargetRegistry.Explain(withFrames[t.Id]) +
                            " with its frame, " + TargetRegistry.Explain(withNone[t.Id]) + " without";
        Check(disagreed == null,
              "the survey says the same thing whether a product is being tracked or not",
              disagreed ?? (Wording.Count(frames.Count, "frame", "frames") + " on this desktop"));

        // And the other half of the same fault: whatever the survey says about a
        // running product, --probe has to agree, because they are the two places
        // a user reads the answer and there is no way to tell which is lying.
        string mismatch = null;
        foreach (var d in frames)
        {
            TargetStatus direct = d.Adapter.Inspect(d.Frame);
            if (Rank(withFrames[d.Adapter.Id]) < Rank(direct))
                mismatch = d.Adapter.Id + ": survey says " +
                           TargetRegistry.Explain(withFrames[d.Adapter.Id]) +
                           ", its own window says " + TargetRegistry.Explain(direct);
        }
        Check(mismatch == null, "and never a worse answer than the window itself gives",
              mismatch ?? "nothing to contradict");
    }

    /// <summary>The survey's own ordering, restated here so the test does not
    /// have to reach into it: attached beats no-document beats unsupported.</summary>
    static int Rank(TargetStatus s)
    {
        if (s == TargetStatus.Attached) return 3;
        if (s == TargetStatus.NoDocument) return 2;
        if (s == TargetStatus.Unsupported) return 1;
        return 0;
    }

    // ---------------------------------------------------- menu state on boot

    /// <summary>
    /// The reported bug was that Strength, Mode and Target all had the right
    /// RUNTIME values after a restart and the tray menu showed nothing ticked.
    /// The fix is structural -- every checkmark is now computed from live state
    /// when the menu opens, and nothing stores a tick -- so what is left to test
    /// is that the state a restart produces is the state the user last chose.
    ///
    /// That is what this does: write a settings file, load it through the real
    /// loader, and assert the exact values the menu will render, for each of the
    /// cases the menu can be wrong in.
    /// </summary>
    static void MenuState()
    {
        Console.WriteLine("  What a restart restores (what the tray menu renders)");
        Console.WriteLine("  ------------------------------------------------------------------");

        string realPath = Config.Path;
        string dir = Path.Combine(Path.GetTempPath(),
            "abodenv-menu-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(dir);
        string ini = Path.Combine(dir, "AbodeNightView.ini");

        AdobeTarget indesign = TargetRegistry.ById("indesign");
        AdobeTarget photoshop = TargetRegistry.ById("photoshop");
        AdobeTarget acrobat = TargetRegistry.ById("acrobat");

        try
        {
            // --- clean first boot: no file at all ---------------------------
            Config.UseFile(ini);
            Config.Load();
            Check(Config.Int("strength", 55, 0, 90) == 55 &&
                  Config.Str("mode", "neutral") == "neutral" &&
                  Config.Bool("enabled", true),
                  "clean first boot: the documented defaults are what loads", null);
            Check(!ProductPrefs.DimPreviews && !ProductPrefs.DimNavigator,
                  "clean first boot: nothing but documents is dimmed, and no dialog is looked at", null);
            Check(ProductPrefs.Enabled(indesign) && !ProductPrefs.Enabled(photoshop),
                  "clean first boot: per-product defaults are the adapters' own", null);
            Check(ProductPrefs.RegionOf(indesign) == Region.Canvas &&
                  ProductPrefs.RegionOf(photoshop) == Region.Document,
                  "clean first boot: per-product regions are the adapters' own",
                  "indesign=" + ProductPrefs.RegionOf(indesign) +
                  " photoshop=" + ProductPrefs.RegionOf(photoshop));

            // --- normal restart after the user changed things ----------------
            File.WriteAllText(ini,
                "schema=2\n" +
                "strength=35\n" +
                "mode=warm\n" +
                "enabled=0\n" +
                "previews=0\n" +
                "navigator=1\n" +
                "target.indesign=0\n" +
                "target.photoshop=1\n" +
                "region.indesign=window\n" +
                "region.photoshop=canvas\n");
            Config.Load();
            Check(Config.Int("strength", 55, 0, 90) == 35, "restart: strength is the last chosen value",
                  "35 -> " + Config.Int("strength", 55, 0, 90));
            Check(Config.Str("mode", "neutral") == "warm", "restart: mode is the last chosen value", null);
            Check(Config.Bool("enabled", true) == false, "restart: the off state is remembered", null);
            Check(!ProductPrefs.DimPreviews && ProductPrefs.DimNavigator, "restart: so is what else is dimmed", null);
            Check(!ProductPrefs.Enabled(indesign) && ProductPrefs.Enabled(photoshop),
                  "restart: per-product choices survive, including turning a default around", null);
            Check(ProductPrefs.RegionOf(indesign) == Region.Window &&
                  ProductPrefs.RegionOf(photoshop) == Region.Canvas,
                  "restart: per-product regions survive", null);
            Check(ProductPrefs.Enabled(acrobat) && ProductPrefs.RegionOf(acrobat) == Region.Canvas,
                  "restart: a product the file says nothing about keeps its default", null);

            // --- corrupted values -------------------------------------------
            File.WriteAllText(ini,
                "strength=not-a-number\n" +
                "mode=\n" +
                "enabled=perhaps\n" +
                "previews=sometimes\n" +
                "target.indesign=maybe\n" +
                "region.indesign=sideways\n");
            Config.Load();
            Check(Config.Int("strength", 55, 0, 90) == 55,
                  "corrupt: a non-numeric strength falls back to the default", null);
            Check(Config.Bool("enabled", true) == true,
                  "corrupt: a non-boolean enabled falls back to the default, not to off", null);
            string looked = ProductPrefs.DimPreviews ? "sometimes" : null;
            foreach (string value in new[] { "off", "OFF", "0", "no", "false", "2", "", "sure", "banana" })
            {
                File.WriteAllText(ini, "previews=" + value + "\nnavigator=" + value + "\n");
                Config.Load();
                if (ProductPrefs.DimPreviews || ProductPrefs.DimNavigator) looked = "\"" + value + "\"";
            }
            Check(looked == null, "previews and the Navigator with any value but one for on are left alone, and no dialog is looked at", looked);
            File.WriteAllText(ini, "previews=On\n");
            Config.Load();
            Check(ProductPrefs.DimPreviews && !ProductPrefs.DimNavigator, "with one for on, they are dimmed, and only they", null);
            File.WriteAllText(ini, "navigator=1\n");
            Config.Load();
            Check(!ProductPrefs.DimPreviews && ProductPrefs.DimNavigator, "and the Navigator likewise", null);
            File.WriteAllText(ini, "target.indesign=maybe\nregion.indesign=sideways\n");
            Config.Load();
            Check(ProductPrefs.Enabled(indesign) == indesign.DefaultEnabled,
                  "corrupt: a non-boolean product toggle falls back to its default", null);
            Check(ProductPrefs.RegionOf(indesign) == Region.Canvas,
                  "corrupt: an unrecognized region falls back to the adapter's default",
                  ProductPrefs.RegionOf(indesign));

            // --- a file written by a version that does not exist yet ---------
            File.WriteAllText(ini,
                "schema=99\n" +
                "strength=45\n" +
                "mode=hyperspectral\n" +
                "target.indesign=1\n" +
                "target.somethingnew=1\n" +
                "region.indesign=hologram\n" +
                "brandnewkey=whatever\n");
            Config.Load();
            Check(Config.Int("strength", 55, 0, 90) == 45,
                  "future file: keys this version understands are still honored", null);
            Check(Region.Normalize(Config.Str("region.indesign", "")) == null,
                  "future file: an unknown region is rejected, not guessed at", null);
            Check(ProductPrefs.RegionOf(indesign) == Region.Canvas,
                  "future file: and the product falls back to its own default", null);
            Check(Config.Str("brandnewkey", "?") == "whatever" &&
                  Config.Str("target.somethingnew", "?") == "1",
                  "future file: unknown keys are preserved, not discarded", null);
            Config.Save();
            string written = File.ReadAllText(ini);
            Check(written.Contains("brandnewkey=whatever") &&
                  written.Contains("target.somethingnew=1"),
                  "future file: and they survive a save by this version", null);
            Check(Config.Int("schema", 0, 0, 999) == Config.Schema,
                  "future file: the schema stamp is brought back to this version's",
                  "99 -> " + Config.Int("schema", 0, 0, 999));
        }
        finally
        {
            Config.UseFile(realPath);
            Config.Load();
            try { Directory.Delete(dir, true); } catch { }
        }
    }
    // ----------------------------------------------- the global Enabled item

    /// <summary>
    /// The reported bug was that the top-level item read "Enabled" with no tick,
    /// in both states, so the menu never said whether the utility was actually on.
    /// There were two faults behind that and they are tested separately here:
    /// the item did not change its word, and the menu it lived in had no margin
    /// to draw a tick in, so Checked rendered as nothing at all.
    ///
    /// The second is the interesting one. Every checkmark in the program was
    /// already derived from live state and every value was already correct; the
    /// menu was styled such that none of them could be seen. No assertion about
    /// state could have caught it, which is why there is now an assertion about
    /// the menu being able to show state.
    /// </summary>
    static void GlobalState()
    {
        Console.WriteLine("  The global Enabled/Disabled item");
        Console.WriteLine("  ------------------------------------------------------------------");

        Check(TrayState.EnabledText(true) == "Enabled",
              "enabled=true renders the word \"Enabled\"", TrayState.EnabledText(true));
        Check(TrayState.EnabledText(false) == "Disabled",
              "enabled=false renders the word \"Disabled\"", TrayState.EnabledText(false));
        Check(TrayState.EnabledText(true) != TrayState.EnabledText(false),
              "the two states are distinguishable by the word alone", null);

        var menu = new ContextMenuStrip();
        TrayMenuStyle.Apply(menu);
        Check(TrayMenuStyle.CanDrawChecks(menu),
              "the tray menu has a margin to draw a checkmark in",
              "ShowCheckMargin=" + menu.ShowCheckMargin + " ShowImageMargin=" + menu.ShowImageMargin);

        var plain = new ContextMenuStrip();
        plain.ShowCheckMargin = false; plain.ShowImageMargin = false;
        Check(!TrayMenuStyle.CanDrawChecks(plain),
              "and the styling the bug came from is still recognized as broken", null);

        var item = new ToolStripMenuItem(TrayState.EnabledText(true));
        item.Checked = true;
        Check(item.Text == "Enabled" && item.Checked,
              "an ON item carries both the word and the tick", null);
        item.Text = TrayState.EnabledText(false); item.Checked = false;
        Check(item.Text == "Disabled" && !item.Checked,
              "an OFF item carries neither", null);
        menu.Dispose(); plain.Dispose(); item.Dispose();

        // Tooltip and menu must agree. They are given the same state and asked
        // separately; if the two ever disagree the tray is lying in one of them.
        for (int i = 0; i < 2; i++)
        {
            bool on = i == 0;
            string tip = TrayState.Tooltip(on, 55, 1, 1, 0, 0);
            string word = TrayState.EnabledText(on);
            Check(tip.Contains("[ON]") == (word == "Enabled") &&
                  tip.Contains("[OFF]") == (word == "Disabled"),
                  "tooltip and menu agree for enabled=" + on, tip + "  /  " + word);
        }

        Check(TrayState.Tooltip(true, 55, 1, 1, 0, 0) == "Abode Night View: [ON] | 55%",
              "tooltip is exactly the format asked for", TrayState.Tooltip(true, 55, 1, 1, 0, 0));
        Check(TrayState.Tooltip(false, 55, 1, 1, 0, 0) == "Abode Night View: [OFF]",
              "and switched off it is the tag alone", TrayState.Tooltip(false, 55, 1, 1, 0, 0));
        Check(!TrayState.Tooltip(true, 55, 1, 1, 0, 0).Contains("Neutral"),
              "the only mode there is is not named: the word never varies", null);

        // ------------------------------------------------------------------
        // Reported: switched off, the hover still read "| 55%" -- a strength
        // describing an effect that was not being applied to anything. Asserted
        // over the whole range rather than at one value, because the fault was
        // in the format string, so it was true of every strength at once.
        // ------------------------------------------------------------------
        foreach (int v in new[] { 0, 1, 20, 55, 99, 100 })
        {
            string off = TrayState.Tooltip(false, v, 0, 1, 1, 0);
            Check(off == "Abode Night View: [OFF]",
                  "off carries no strength, whatever the stored strength is", off);
        }
        Check(TrayState.Tooltip(false, 55, 0, 1, 1, 0).IndexOf('%') < 0,
              "and no percent sign for a number to hang off", null);
        Check(TrayState.Tooltip(true, 55, 0, 0, 0, 0).EndsWith("| no target"),
              "on with nothing running at all says no target",
              TrayState.Tooltip(true, 55, 0, 0, 0, 0));
        Check(!TrayState.Tooltip(false, 55, 0, 0, 0, 0).Contains("no target"),
              "off does not, because there is nothing to be missing", null);
        Check(TrayState.Tooltip(true, 100, 0, 0, 0, 0).Length <= TrayState.TooltipLimit,
              "the longest tooltip still fits the shell's 63-character limit",
              TrayState.Tooltip(true, 100, 0, 0, 0, 0).Length + " characters");

        // ------------------------------------------------------------------
        // The originally reported bug, as an assertion. Photoshop is running,
        // selected, and showing its welcome screen: the menu calls that
        // "Photoshop 2026 (no document open)" and the tooltip used to call the
        // same machine "no target", which is the one thing it must never say
        // about a product that is running.
        //
        // What the hover says INSTEAD has since changed -- see below -- so the
        // assertion is on the contradiction, not on the replacement wording.
        // ------------------------------------------------------------------
        string menuRow = TrayState.Labeled("Photoshop 2026", "no document open");
        string hover   = TrayState.Tooltip(true, 55, 0, 1, 1, 0);

        Check(!hover.Contains("no target"),
              "a running selected product is never called 'no target'", hover);
        Check(menuRow.Contains("no document open"),
              "the menu still says it per product, where it tells products apart",
              menuRow);

        // ------------------------------------------------------------------
        // Reported: "no document open" on the hover is noise. It is the most
        // ordinary state an Adobe application can be in, and unlike the menu --
        // which says it about ONE named product among several -- the hover said
        // it about the whole desktop, where it distinguished nothing. The hover
        // now says nothing at all in that case, and silence is asserted as a
        // value rather than left to whatever a fourth phrase would have been.
        // ------------------------------------------------------------------
        Check(TrayState.IdleReason(1, 1, 0) == null,
              "no document open is not a reason the hover gives any more", null);
        Check(hover == "Abode Night View: [ON] | 55%",
              "so the hover is the state and the strength, and stops there", hover);
        Check(hover.IndexOf('|') == hover.LastIndexOf('|'),
              "one separator, not a trailing one with nothing after it", hover);

        Check(TrayState.IdleReason(0, 0, 0) == "no target",
              "nothing running is the only thing called no target", null);
        Check(TrayState.IdleReason(1, 0, 1) == "unsupported version",
              "a running product this build cannot read says which", null);
        Check(TrayState.IdleReason(1, 0, 0) == "nothing to dim",
              "running, readable and off-screen is neither of the above", null);
        Check(TrayState.IdleReason(2, 1, 1) == "unsupported version",
              "with several reasons at once the anomalous one wins, not the " +
              "ordinary one it used to lose to", null);

        foreach (int r in new[] { 0, 1, 4 })
            foreach (int nd in new[] { 0, 1 })
                foreach (int un in new[] { 0, 1 })
                {
                    string t = TrayState.Tooltip(true, 90, 0, r, nd, un);
                    Check(t.Length <= TrayState.TooltipLimit,
                          "every reason still fits the 63-character budget", t);
                    Check(!t.EndsWith("|") && !t.EndsWith("| "),
                          "and a silent reason leaves no dangling separator", t);
                }

        // ------------------------------------------------------- the readout
        //
        // The Strength window: the setting and its coefficient above the
        // slider, what they do to a pixel below it. It was all one line with
        // three readings pipe-separated, which asks the eye to do the
        // splitting. Both halves are asserted because they are the two strings
        // the user reads on that dialog and there is nothing else on it.
        Check(TrayState.StrengthHeadline(20) == "20% (k = 0.80)",
              "the headline is the setting and the coefficient it means",
              TrayState.StrengthHeadline(20));
        Check(TrayState.StrengthNote(20) == "255 (pure white) now displays as 204.",
              "and the line under the slider says what that does to a pixel",
              TrayState.StrengthNote(20));

        Check(TrayState.StrengthHeadline(0) == "0% (k = 1.00)" &&
              TrayState.StrengthNote(0) == "255 (pure white) now displays as 255.",
              "0% leaves white alone and k is 1", null);

        // 25, not 26, and that is not a typo. k is 1 - 90/100.0, which in binary
        // is 0.09999999999999998 rather than 0.1, so the product is
        // 25.499999999999996 and lands below the halfway point. Written down
        // because the obvious "correction" to 26 is a change to a number the
        // user reads, made on the strength of arithmetic done on paper.
        Check(TrayState.StrengthHeadline(90) == "90% (k = 0.10)" &&
              TrayState.StrengthNote(90) == "255 (pure white) now displays as 25.",
              "the darkest setting reports the value the arithmetic actually gives",
              TrayState.StrengthNote(90));

        Check(!TrayState.StrengthHeadline(55).Contains("dim"),
              "the headline does not also say which way the number runs: the " +
              "sentence under the slider already does", TrayState.StrengthHeadline(55));
        foreach (int v in new[] { 0, 20, 55, 90 })
        {
            Check(TrayState.StrengthHeadline(v).IndexOf('|') < 0 &&
                  TrayState.StrengthNote(v).IndexOf('|') < 0,
                  "nothing on the dialog is pipe-separated any more",
                  TrayState.StrengthHeadline(v) + "  /  " + TrayState.StrengthNote(v));
            Check(TrayState.StrengthHeadline(v).IndexOf("  ", StringComparison.Ordinal) < 0 &&
                  TrayState.StrengthNote(v).IndexOf("  ", StringComparison.Ordinal) < 0,
                  "and no run of spaces got into either line at " + v + "%", null);
        }

        // The notification balloon's first line. Asserted character for
        // character: it is the one line the user reads at launch, and k is the
        // number that means something physical.
        Check(TrayState.StatusLine(true, 55) == "[ON] 55% (k = 0.45)",
              "the balloon states the state, the strength and k, and nothing else",
              TrayState.StatusLine(true, 55));
        Check(TrayState.StatusLine(true, 0) == "[ON] 0% (k = 1.00)" &&
              TrayState.StatusLine(true, 90) == "[ON] 90% (k = 0.10)",
              "k is 1 - strength/100 at both ends of the range", null);
        Check(!TrayState.StatusLine(true, 55).Contains("Neutral"),
              "and it does not name the mode either", null);

        // Switched off there is no multiply, so there is no k to report and no
        // percentage of an effect that is not happening. Same fault as the
        // hover, same shape of assertion: over the range, because it was the
        // format string that was wrong rather than any one value.
        foreach (int v in new[] { 0, 1, 20, 55, 99, 100 })
            Check(TrayState.StatusLine(false, v) == "[OFF]",
                  "the notification says only that it is off", TrayState.StatusLine(false, v));
        Check(TrayState.StatusLine(false, 55).IndexOf("k =", StringComparison.Ordinal) < 0,
              "no coefficient is quoted for a multiply that is not being done", null);

        // The counts under it agree with what they count, the verb included.
        Check(TrayState.OverlaysActive(0) == "No overlay is active" &&
              TrayState.OverlaysActive(1) == "1 overlay is active" &&
              TrayState.OverlaysActive(2) == "2 overlays are active",
              "the overlay count agrees at zero, one, and two", TrayState.OverlaysActive(1));
        Check(TrayState.ShortcutsUnavailable(1).StartsWith("1 shortcut is unavailable – ") &&
              TrayState.ShortcutsUnavailable(2).StartsWith("2 shortcuts are unavailable – "),
              "and so does the number of shortcuts Windows refused", TrayState.ShortcutsUnavailable(1));
        Check(Wording.Count(0, "window", "windows") == "0 windows" &&
              Wording.Count(1, "window", "windows") == "1 window" &&
              Wording.Count(2, "window", "windows") == "2 windows",
              "as does a bare count in a report", Wording.Count(1, "window", "windows"));
    }

    // ------------------------------------------------------- retired modes

    /// <summary>
    /// Greyscale and Shader were removed in 1.2.0. A settings file naming one --
    /// or naming a mode from some future release -- must start on Neutral rather
    /// than select a filter this build has no code to render.
    /// </summary>
    static void RetiredModes()
    {
        Console.WriteLine("  Modes that no longer exist");
        Console.WriteLine("  ------------------------------------------------------------------");

        Check(Modes.Normalize("greyscale") == Modes.Neutral,
              "mode=greyscale normalizes to neutral", null);
        Check(Modes.Normalize("shader") == Modes.Neutral,
              "mode=shader normalizes to neutral", null);
        Check(Modes.Normalize("warm") == Modes.Neutral,
              "mode=warm normalizes to neutral", null);
        Check(Modes.Normalize("hyperspectral") == Modes.Neutral,
              "an unknown future mode normalizes to neutral", null);
        Check(Modes.Normalize(null) == Modes.Neutral && Modes.Normalize("") == Modes.Neutral,
              "missing and empty normalize to neutral", null);
        Check(Modes.Normalize("  NEUTRAL  ") == Modes.Neutral,
              "and a real mode survives whitespace and case", null);
        Check(Modes.WasRetired("greyscale") && Modes.WasRetired("shader"),
              "the removed modes are still recognized as former modes", null);
        Check(!Modes.WasRetired("hyperspectral"),
              "and something that never existed is not", null);
        Check(Modes.Supported.Length == 1 && Modes.Supported[0] == Modes.Neutral,
              "exactly one mode ships, which is why there is no Mode submenu", null);
        Check(Modes.Pretty("greyscale") == "Neutral",
              "a retired mode's display name is that of the mode actually rendering", null);

        // End to end, through the real settings loader.
        string realPath = Config.Path;
        string dir = Path.Combine(Path.GetTempPath(),
            "abodenv-mode-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(dir);
        string ini = Path.Combine(dir, "AbodeNightView.ini");
        try
        {
            File.WriteAllText(ini, "schema=2\nmode=greyscale\nstrength=55\n");
            Config.UseFile(ini);
            Config.Load();
            string loaded = Modes.Normalize(Config.Str("mode", Modes.Neutral));
            Check(loaded == Modes.Neutral,
                  "a 1.1 settings file naming a removed mode loads as neutral", loaded);
            Config.Set("mode", loaded);
            Config.Save();
            Check(File.ReadAllText(ini).Contains("mode=neutral"),
                  "and is written back normalized, so it is corrected once and stays that way", null);
        }
        finally
        {
            Config.UseFile(realPath);
            Config.Load();
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    // -------------------------------------------------------------- spacing

    /// <summary>
    /// Every line the user reads, checked for a run of spaces in the middle of
    /// it.
    ///
    /// This was a real defect and an invisible one: "Photoshop 2026  – no
    /// document open" and "Off  – switch it on and off yourself" came from six
    /// separate places that each padded a separator by hand, and no test could
    /// see them because the text was built inside the menu code. The label text
    /// now comes from TrayState, which is a pure function, which is a thing a
    /// harness can read.
    ///
    /// A leading run of spaces is indentation and is left alone; this is about
    /// gaps INSIDE a sentence.
    /// </summary>
    static void Spacing()
    {
        Console.WriteLine("  Text spacing");
        Console.WriteLine("  ------------------------------------------------------------------");

        var lines = new System.Collections.Generic.List<string>();

        // The tray, in both of its states, at both ends of the strength range.
        foreach (bool on in new[] { true, false })
        {
            lines.Add(TrayState.EnabledText(on));
            lines.Add(TrayState.ScheduleItem(on, "20:00 – 07:00"));
            foreach (int v in new[] { 0, 55, 90 })
            {
                lines.Add(TrayState.StrengthItem(v));
                lines.Add(TrayState.StatusLine(on, v));

                // Every hover the tray can produce: attached, and each of the
                // four reasons it can give for dimming nothing.
                lines.Add(TrayState.Tooltip(on, v, 2, 1, 0, 0));
                lines.Add(TrayState.Tooltip(on, v, 0, 0, 0, 0));
                lines.Add(TrayState.Tooltip(on, v, 0, 1, 1, 0));
                lines.Add(TrayState.Tooltip(on, v, 0, 1, 0, 1));
                lines.Add(TrayState.Tooltip(on, v, 0, 1, 0, 0));
            }
        }
        for (int sel = 0; sel <= 5; sel++)
            lines.Add(TrayState.TargetsItem(sel, sel == 0 ? 0 : 1));
        foreach (string some in new[] { "", "Photoshop", "InDesign Photoshop", "Acrobat Illustrator InCopy InDesign Photoshop" })
        {
            Func<bool, List<KeyValuePair<string, bool>>> products = ticked =>
                new List<string>(some.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)).ConvertAll(p => new KeyValuePair<string, bool>(p, ticked));
            foreach (string what in new[] { TrayState.PreviewsInDialogs, TrayState.NavigatorPanel, TrayState.PageThumbnails })
            {
                lines.Add(TrayState.ViewItem(what, products(true)));
                lines.Add(TrayState.ViewItem(what, products(false)));
            }
        }
        foreach (bool one in new[] { false, true })
            foreach (bool other in new[] { false, true })
                foreach (bool third in new[] { false, true }) lines.Add(TrayState.AlsoDimItem(one, other, third));
        lines.Add(TrayState.PreviewsAreNew);

        // Product rows, built the way the menu and the notification build them,
        // from a name with the ragged whitespace Adobe's own version resource
        // actually contains.
        string name = AdobeTarget.Shorten(TargetRegistry.Squeeze("Adobe Photoshop 2026 "));
        lines.Add(TrayState.Labeled(name, "no document open"));
        lines.Add(TrayState.Labeled(name, "unsupported version"));
        lines.Add(TrayState.Labeled(name, "unsupported version, cannot attach"));
        lines.Add(TrayState.Labeled(name, (string)null));
        lines.Add(TrayState.Labeled(name, "2 windows", "no document open"));
        lines.Add(TrayState.Labeled(name, null, "no document open"));
        lines.Add(TrayState.Labeled(name, "2 windows", null));
        foreach (var t in TargetRegistry.All)
        {
            lines.Add(TrayState.Labeled(t.ShortName, TargetRegistry.Explain(TargetStatus.NoDocument)));
            lines.Add(TrayState.Labeled(t.ShortName, TargetRegistry.Explain(TargetStatus.Unsupported)));
            lines.Add(TrayState.Labeled(t.ShortName, Region.Pretty(t.DefaultRegion)));
        }

        // The schedule, at every hour of a day, said and unsaid.
        var sch = new NightSchedule { Active = true, From = ClockTime.Of(20, 0), To = ClockTime.Of(7, 0) };
        var idle = new NightSchedule { Active = false, From = ClockTime.Of(20, 0), To = ClockTime.Of(7, 0) };
        lines.Add(sch.Range);
        lines.Add(sch.Plan);
        lines.Add(idle.Plan);
        for (int h = 0; h < 24; h++)
        {
            DateTime at = DateTime.Today.AddHours(h);
            lines.Add(sch.Status(at));
            lines.Add(idle.Status(at));
            lines.Add(sch.Plan + " " + sch.Status(at));
            lines.Add(idle.Plan + " " + idle.Status(at));
        }

        // The About box, paragraph by paragraph.
        foreach (string line in AboutInfo.DialogText("1.3.0").Replace("\r\n", "\n").Split('\n'))
            lines.Add(line);

        string worst = null;
        int checkedLines = 0;
        foreach (string line in lines)
        {
            if (line == null) continue;
            checkedLines++;
            string body = line.TrimStart();
            if (body.IndexOf("  ", StringComparison.Ordinal) < 0) continue;
            if (worst == null) worst = "\"" + line + "\"";
        }
        Check(worst == null, "no run of spaces inside any line the user reads",
              worst ?? (checkedLines + " lines checked"));

        // And the shape asked for, stated as itself rather than only
        // as the absence of a fault.
        Check(TrayState.Labeled("Photoshop 2026", "no document open") ==
              "Photoshop 2026 (no document open)",
              "a product row reads \"Photoshop 2026 (no document open)\"",
              TrayState.Labeled("Photoshop 2026", "no document open"));
        Check(TrayState.Labeled("Photoshop 2026", "2 windows", "no document open") ==
              "Photoshop 2026 (2 windows, no document open)",
              "and two things to say share the one parenthesis",
              TrayState.Labeled("Photoshop 2026", "2 windows", "no document open"));
        Check(TrayState.Labeled("Photoshop 2026", (string)null) == "Photoshop 2026" &&
              TrayState.Labeled("Photoshop 2026", "") == "Photoshop 2026",
              "and nothing to say leaves an empty parenthesis off entirely", null);
        Check(TrayState.ScheduleItem(true, "20:00 – 07:00") == "Schedule (20:00 – 07:00)" &&
              TrayState.ScheduleItem(false, "20:00 – 07:00") == "Schedule (off)",
              "the Schedule item carries the state, so the submenu does not have to",
              TrayState.ScheduleItem(false, "20:00 – 07:00"));
        Check(TrayState.AlsoDimItem(false, false, false) == "Also dim (nothing)" && TrayState.AlsoDimItem(true, false, false) == "Also dim (previews)" &&
              TrayState.AlsoDimItem(false, true, false) == "Also dim (navigator)" && TrayState.AlsoDimItem(false, false, true) == "Also dim (thumbnails)" &&
              TrayState.AlsoDimItem(true, true, true) == "Also dim (previews, navigator, thumbnails)",
              "the item for everything besides the documents says what is ticked under it", TrayState.AlsoDimItem(true, true, true));
        // The products that have it, and those of them that are ticked under Targets.
        Func<string, string, string, string> item = (what, products, ticked) =>
            TrayState.ViewItem(what, new List<string>(products.Split(' ')).ConvertAll(p => new KeyValuePair<string, bool>(p, Array.IndexOf(ticked.Split(' '), p) >= 0)));
        const string all = "Acrobat Illustrator InCopy InDesign Photoshop", two = "Illustrator Photoshop";
        Check(item(TrayState.PreviewsInDialogs, all, all) == "Previews in dialogs (Acrobat, Illustrator, InCopy, InDesign, Photoshop)" &&
              item(TrayState.NavigatorPanel, two + " Photoshop", all) == "Navigator panel (Illustrator, Photoshop)" && item(TrayState.PageThumbnails, "Acrobat", all) == "Page thumbnails (Acrobat)",
              "each of them names the products it works in", item(TrayState.NavigatorPanel, two, all));
        const string asItComes = "Acrobat Illustrator InCopy InDesign";
        Check(item(TrayState.PreviewsInDialogs, all, asItComes) == "Previews in dialogs (Acrobat, Illustrator, InCopy, InDesign)" &&
              item(TrayState.NavigatorPanel, two, asItComes) == "Navigator panel (Illustrator)",
              "and none that is not ticked under Targets, as Photoshop is not when the program comes", item(TrayState.NavigatorPanel, two, asItComes));
        Check(item(TrayState.PreviewsInDialogs, all, "") == "Previews in dialogs (needs one of its programs under Targets)" &&
              item(TrayState.NavigatorPanel, two, "Acrobat InDesign") == "Navigator panel (needs Illustrator or Photoshop under Targets)" &&
              item(TrayState.PageThumbnails, "Acrobat", two) == "Page thumbnails (needs Acrobat under Targets)",
              "and says what it takes while its tick has no effect", item(TrayState.PreviewsInDialogs, all, ""));
        Check(TrayState.PreviewsAreNew.Contains("previews can be dimmed") && TrayState.AlsoDimItem(true, false, false).Contains("dim (previews)"),
              "and the first notification after an update says that they can be dimmed, in the same words", TrayState.PreviewsAreNew);
        Check(TrayState.StrengthItem(55) == "Strength (55%)" &&
              TrayState.StatusLine(true, 55) == "[ON] 55% (k = 0.45)",
              "and there is no space between the number and the per-cent sign",
              TrayState.StrengthItem(55) + "  /  " + TrayState.StatusLine(true, 55));

        // Where the double space actually came from: Photoshop's ProductName
        // resource ends in a space, so every label built as name + " " + note
        // had a gap in it. Squeezed once, on the way in.
        Check(TargetRegistry.Squeeze("Adobe Photoshop 2026 ") == "Adobe Photoshop 2026" &&
              TargetRegistry.Squeeze("  Adobe   Photoshop\t2026  ") == "Adobe Photoshop 2026",
              "a version resource with ragged whitespace is squeezed on the way in",
              "\"" + TargetRegistry.Squeeze("Adobe Photoshop 2026 ") + "\"");
        Check(TargetRegistry.Squeeze("") == "" && TargetRegistry.Squeeze(null) == null &&
              TargetRegistry.Squeeze("   ") == "",
              "and an empty or unreadable one survives it without throwing", null);
        Check(AdobeTarget.Shorten(TargetRegistry.Squeeze("Adobe Photoshop 2026 ")) == "Photoshop 2026",
              "so the name the menu shows is exactly the name, with nothing after it",
              "\"" + AdobeTarget.Shorten(TargetRegistry.Squeeze("Adobe Photoshop 2026 ")) + "\"");
    }

    // ---------------------------------------------------------------- about

    static void About()
    {
        Console.WriteLine("  About box");
        Console.WriteLine("  ------------------------------------------------------------------");

        Check(AboutInfo.ProductName == "Abode Night View",
              "product name", AboutInfo.ProductName);
        Check(AboutInfo.Attribution == "Vibecoded by Vixen420 in August 2026.",
              "attribution is the exact wording asked for", AboutInfo.Attribution);

        // The version is read from a binary's own version resource. Assert that
        // against the shipped executable rather than against this harness, which
        // is built without the version metadata on purpose.
        string exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "AbodeNightView.exe");
        if (File.Exists(exe))
        {
            string v = AboutInfo.VersionFrom(exe);
            Check(v.Length > 0 && v[0] >= '0' && v[0] <= '9' && v.Contains("."),
                  "the version is read out of the executable, not hard-coded", exe + " -> " + v);
        }
        else
        {
            Console.WriteLine("  [SKIP] no AbodeNightView.exe beside the harness to read a version from.");
        }
        Check(AboutInfo.VersionFrom("no-such-file.exe").Length > 0,
              "an unreadable file yields a fallback rather than an exception",
              AboutInfo.VersionFrom("no-such-file.exe"));

        string body = AboutInfo.DialogText("9.9.9");
        Check(body.Contains("Abode Night View") && body.Contains("Version 9.9.9") &&
              body.Contains(AboutInfo.Attribution),
              "the dialog says the product, the version and who wrote it", null);
        Check(body.Contains(AboutInfo.Copyright) && AboutInfo.Copyright.Contains(AboutInfo.Author),
              "and states a copyright naming the same author", AboutInfo.Copyright);

        // ------------------------------------------------------------ links

        // Every URL the dialog offers, checked as a URL rather than as a
        // sentence: a link that is one typo away from correct looks right in a
        // screenshot and goes nowhere when a stranger clicks it.
        foreach (string url in new[] { AboutInfo.AuthorUrl, AboutInfo.RepositoryUrl,
                                       AboutInfo.LicenseUrl, AboutInfo.LicenseTextUrl })
        {
            Uri parsed;
            bool ok = Uri.TryCreate(url, UriKind.Absolute, out parsed) &&
                      parsed.Scheme == Uri.UriSchemeHttps &&
                      url.IndexOf(' ') < 0;
            Check(ok, "a real https URL: " + url, ok ? null : "not a usable absolute https URL");
        }

        Check(AboutInfo.HasRepository &&
              AboutInfo.RepositoryUrl == "https://github.com/VulpesNexus/abode-night-view",
              "the repository link points at the published repository",
              AboutInfo.RepositoryUrl);
        Check(AboutInfo.AuthorUrl == "https://github.com/VulpesNexus",
              "and the author's name links to the author's profile", AboutInfo.AuthorUrl);

        // The dialog turns a name into a link by FINDING it in the sentence, so
        // the name has to be in the sentence. If a rewording ever drops it, the
        // link silently disappears rather than landing on the wrong words --
        // this is what notices that it has gone.
        Check(AboutInfo.Attribution.IndexOf(AboutInfo.Author, StringComparison.Ordinal) >= 0,
              "the author's name appears in the attribution, so it can be linked there",
              AboutInfo.Attribution);

        // ---------------------------------------------------------- license

        Check(AboutInfo.LicenseId == "GPL-3.0-or-later",
              "the license is stated as an SPDX identifier", AboutInfo.LicenseId);
        Check(AboutInfo.License.Length == 3,
              "the notice is the GPL's own three paragraphs", Wording.Count(AboutInfo.License.Length, "paragraph", "paragraphs"));
        Check(AboutInfo.License[0].Contains("free software") &&
              AboutInfo.License[0].Contains("GNU General Public License") &&
              AboutInfo.License[0].Contains("version 3 of the License") &&
              AboutInfo.License[0].Contains("any later version"),
              "the grant names the license, version 3, and the or-later option", null);
        Check(AboutInfo.License[1].Contains("WITHOUT ANY WARRANTY") &&
              AboutInfo.License[1].Contains("MERCHANTABILITY") &&
              AboutInfo.License[1].Contains("FITNESS FOR A PARTICULAR PURPOSE"),
              "the disclaimer is intact and still in capitals, as the license prints it", null);
        Check(AboutInfo.License[2].Contains("You should have received a copy") &&
              AboutInfo.License[2].Contains(AboutInfo.LicenseUrl),
              "and the last paragraph carries the address the dialog makes clickable", null);

        foreach (string para in AboutInfo.License)
            Check(body.Contains(para), "it is all in what the dialog says",
                  para.Substring(0, Math.Min(40, para.Length)) + "...");

        // The whole point of a notice is that it is the license's wording and
        // not a summary of it. A stray double space is how a paste turns into a
        // retype, and it is what the rest of this release went looking for.
        string joined = string.Join(" ", AboutInfo.License);
        Check(joined.IndexOf("  ", StringComparison.Ordinal) < 0,
              "with no stray double space anywhere in it", null);

        // The COPYING file the third paragraph promises the reader.
        string copying = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "LICENSE");
        if (File.Exists(copying))
        {
            string text = File.ReadAllText(copying);
            Check(text.Contains("GNU GENERAL PUBLIC LICENSE") && text.Contains("Version 3"),
                  "and the full license text ships beside the binary",
                  text.Length.ToString(CultureInfo.InvariantCulture) + " bytes");
        }
        else
        {
            Console.WriteLine("  [SKIP] no LICENSE beside the harness (it lives in the repository root).");
        }
    }
}

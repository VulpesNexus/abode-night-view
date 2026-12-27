// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 Vixen420
//
// Abode Night View is free software: you may redistribute it and/or modify it
// under the terms of the GNU General Public License as published by the Free
// Software Foundation, either version 3 of the License, or (at your option) any
// later version. It comes with ABSOLUTELY NO WARRANTY. See the file LICENSE, or
// <https://www.gnu.org/licenses/>, for the full text.

// ============================================================================
//  Abode Night View - per-product preferences
// ----------------------------------------------------------------------------
//  Split out from both Targets.cs and the tray code on purpose. It needs the
//  adapter registry AND the settings file, and it is exactly what the tray menu
//  renders as checkmarks after a restart -- so it is kept as ordinary static
//  functions that a self-test can drive against a real settings file, rather
//  than living inside a Form where the only way to check it is to look at it.
//  The switch for the previews in dialogs is here for the same reason.
// ============================================================================

/// <summary>
/// The two per-product questions -- is it on, and what region does it dim --
/// answered from the settings file with the adapter's own default as the
/// fallback.
///
/// These live here, outside the tray code, for one reason: they are exactly what
/// the tray menu renders as checkmarks after a restart, and a checkmark that is
/// wrong is invisible until somebody notices the utility is dimming the wrong
/// thing. Being ordinary static functions, they can be tested against a real
/// settings file rather than against a screenshot.
/// </summary>
internal static class ProductPrefs
{
    public static bool Enabled(AdobeTarget t)
    {
        string key = "target." + t.Id;
        return Config.Has(key) ? Config.Bool(key, t.DefaultEnabled) : t.DefaultEnabled;
    }

    /// <summary>
    /// An ABSENT key means "use the adapter's default", which is not the same as
    /// an empty or unrecognized value. Collapsing those two cases is how every
    /// product silently ended up on "canvas" and Photoshop pointed at the wrong
    /// rectangle; Region.Normalize returns null for absent so they stay distinct.
    /// </summary>
    public static string RegionOf(AdobeTarget t)
    {
        string key = "region." + t.Id;
        if (!Config.Has(key)) return t.DefaultRegion;
        string v = Region.Normalize(Config.Str(key, ""));
        return v ?? t.DefaultRegion;
    }

    public const string PreviewsKey = "previews", NavigatorKey = "navigator", ThumbnailsKey = "thumbnails";

    /// <summary>
    /// Whether the previews in dialogs are dimmed, the page in the Navigator panel, and small pages. Only
    /// if somebody has asked for it: what is dimmed besides the documents is everybody's own
    /// choice, and for the previews, the program looks at the picture of a dialog, which it
    /// does at nobody's window otherwise. A value that cannot be read means off as well.
    /// </summary>
    public static bool DimPreviews { get { return Config.Bool(PreviewsKey, false); } }
    public static bool DimNavigator { get { return Config.Bool(NavigatorKey, false); } }
    public static bool DimThumbnails { get { return Config.Bool(ThumbnailsKey, false); } }

    /// <summary>
    /// What the first notification says is new, or null: with settings from a version that dimmed
    /// documents and nothing else, that there is something else to switch on. Only for somebody
    /// who has a product ticked that it is about, and once, because the first save writes the
    /// setting down. Without any settings, everything is new, and nothing is said. Every version
    /// has written down the strength.
    /// </summary>
    public static string News(System.Collections.Generic.IEnumerable<AdobeTarget> ticked)
    {
        if (Config.Has("strength") && !Config.Has(PreviewsKey)) foreach (var t in ticked) if (t.HasDialogs) return TrayState.PreviewsAreNew;
        return null;
    }
}

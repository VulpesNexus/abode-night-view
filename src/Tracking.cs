// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 Vixen420
//
// Abode Night View is free software: you may redistribute it and/or modify it
// under the terms of the GNU General Public License as published by the Free
// Software Foundation, either version 3 of the License, or (at your option) any
// later version. It comes with ABSOLUTELY NO WARRANTY. See the file LICENSE, or
// <https://www.gnu.org/licenses/>, for the full text.

// ============================================================================
//  Abode Night View - the tracking decisions that need no window
// ----------------------------------------------------------------------------
//  Pure functions of a count, a number of milliseconds, and rectangles, so that
//  the self-test can put them through every case without a window and without
//  waiting.
// ============================================================================

using System.Collections.Generic;

internal static class TrackingRules
{
    // ------------------------------------------------------------- owner link

    /// <summary>How long a frame that turned the owner link down is left alone.</summary>
    public const int AskAgainMs = 1000;

    /// <summary>
    /// May the frame be asked for the owner link (again)?
    ///
    /// Windows refuses the link in two cases, both with error 87: the frame has
    /// just been closed, or its program runs with administrator rights and this
    /// one does not. The first is over within milliseconds, so a refusal is never
    /// final. It used to be. One refusal put the overlay on chasing the z-order
    /// for the rest of the session, on every frame it was used for afterward,
    /// and each click then showed the bare page until the chase caught up:
    /// 75 times in two and a half minutes of work, for up to 260 ms.
    /// </summary>
    public static bool MayAsk(int? refusedAt, int now)
    {
        // Environment.TickCount wraps every 49.7 days; the difference does not care.
        return !refusedAt.HasValue || unchecked(now - refusedAt.Value) >= AskAgainMs;
    }

    // ------------------------------------------------------ lost document view

    /// <summary>Failed lookups that are always sat out: about 1 s when nothing
    /// but the 250 ms safety-net timer is asking.</summary>
    public const int MissesToSitOut = 4;

    /// <summary>The time a lost view is sat out for, however often it is asked for.</summary>
    public const int HoldMs = 500;

    /// <summary>
    /// Keep the overlay where it was, although its view cannot be found just now?
    ///
    /// A count alone does not say how long that has been so. Every window event
    /// asks once, and moving a window or a panel sends dozens of them, so the four
    /// misses that were meant to last about a second were used up within
    /// milliseconds, and the overlay blinked while the application was still
    /// rebuilding its view.
    /// </summary>
    public static bool Hold(int misses, int msSinceFirstMiss)
    {
        return misses <= MissesToSitOut || msSinceFirstMiss < HoldMs;
    }

    // ------------------------------------------------------------ hung windows

    /// <summary>
    /// Has the picture been moved away that Windows shows in the place of a hung window?
    ///
    /// It shows one once a program has taken no message for five seconds, and that can be moved
    /// and minimized. To every query, the window itself is still where it was, and what lies on it
    /// would stay behind on the bare desktop. As long as nobody has moved the picture, the page
    /// glares in it as it did before, so a program that hangs is no reason to uncover it.
    /// </summary>
    /// <param name="ghosts">Where Windows shows such pictures now, of whichever windows.</param>
    /// <param name="seen">Whether there has been one in the place of this window since it hangs.</param>
    public static bool HasLeft(bool hung, Native.RECT window, List<Native.RECT> ghosts, ref bool seen)
    {
        bool there = hung && ghosts.Exists(g => g.Same(window));
        seen = hung && (seen || there);
        return seen && !there;
    }

    /// <summary>
    /// Does what was so a moment ago count as so? For as long after the first look that says
    /// otherwise, because an application moves its windows one after the other, and hides one
    /// before it shows the next.
    /// </summary>
    /// <param name="since">When that first look was, or null while it is so.</param>
    public static bool Counts(bool isSo, ref int? since, int now)
    {
        if (isSo) since = null;
        else if (!since.HasValue) since = now;
        return isSo || unchecked(now - since.Value) < HoldMs;
    }
}

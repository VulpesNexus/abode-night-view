// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 Vixen420
//
// Abode Night View is free software: you may redistribute it and/or modify it
// under the terms of the GNU General Public License as published by the Free
// Software Foundation, either version 3 of the License, or (at your option) any
// later version. It comes with ABSOLUTELY NO WARRANTY. See the file LICENSE, or
// <https://www.gnu.org/licenses/>, for the full text.

// ============================================================================
//  Abode Night View - made-up dialogs for the tests of the preview finder
// ----------------------------------------------------------------------------
//  The size and the controls of Image Size, of a blur dialog, of Layer Style, of
//  Color Range, of the Color Picker, of four older filters, and of the Filter Gallery
//  are those of Photoshop 2027 at 100 % scaling, recorded from outside: window classes
//  and rectangles. So are the places of the previews, and those of the field, the bar,
//  and the marks in the Color Picker. A newer Color Picker is drawn after public
//  pictures of it. So are the size, the text fields, and the preview of the dialogs of
//  Illustrator, InDesign, and Acrobat. The other dialogs are invented after what they
//  look like.
//  Everything else that is painted is invented, too, the pictures in the previews
//  included: it is drawn here, pixel by pixel, into an array.
//
//  The self-test paints whole dialogs with it. The audit makes real windows of
//  the same layouts, with the pictures in them (Harness.cs).
//
//  Not shipped. Development tree only.
// ============================================================================

using System;
using System.Collections.Generic;

internal sealed class MadeUpControl
{
    public string Class;

    /// <summary>The part of its style that depends on the class. "plain" is one without.</summary>
    public uint Style;
    public Native.RECT Rect;

    /// <summary>Windows in Photoshop's dialogs that are not known to be painted.</summary>
    public static readonly string[] NotPainted = { "Liquify_D3D12Window", "CRProxyPane", "CRHistogram" };
    public bool LeftOut { get { return Array.IndexOf(NotPainted, Class) >= 0; } }
}

/// <summary>A picture, 0xRRGGBB row by row.</summary>
internal sealed class Picture
{
    public readonly int W, H;
    public readonly int[] Px;

    public Picture(int w, int h, int color)
    {
        W = w; H = h; Px = new int[w * h];
        for (int i = 0; i < Px.Length; i++) Px[i] = color;
    }

    public static int Gray(int v) { v = v < 0 ? 0 : v > 255 ? 255 : v; return v << 16 | v << 8 | v; }

    public static int Mix(int a, int b, double t)
    {
        t = t < 0 ? 0 : t > 1 ? 1 : t;
        int c = 0;
        for (int s = 0; s <= 16; s += 8)
            c |= (int)Math.Round(((a >> s) & 255) * (1 - t) + ((b >> s) & 255) * t) << s;
        return c;
    }

    public void Fill(int x, int y, int w, int h, int color)
    {
        for (int j = Math.Max(0, y); j < Math.Min(H, y + h); j++)
            for (int i = Math.Max(0, x); i < Math.Min(W, x + w); i++) Px[j * W + i] = color;
    }

    public void Outline(int x, int y, int w, int h, int color)
    {
        Fill(x, y, w, 1, color); Fill(x, y + h - 1, w, 1, color);
        Fill(x, y, 1, h, color); Fill(x + w - 1, y, 1, h, color);
    }

    public void Put(Picture p, int x, int y)
    {
        for (int j = 0; j < p.H; j++) Array.Copy(p.Px, j * p.W, Px, (y + j) * W + x, p.W);
    }

    /// <summary>An ellipse with a soft edge, filled or, with a pen, as an outline.</summary>
    public void Ellipse(double cx, double cy, double rx, double ry, double pen, int color)
    {
        for (int y = Math.Max(0, (int)(cy - ry - 2)); y < Math.Min(H, cy + ry + 3); y++)
            for (int x = Math.Max(0, (int)(cx - rx - 2)); x < Math.Min(W, cx + rx + 3); x++)
            {
                double dx = (x - cx) / rx, dy = (y - cy) / ry;
                double d = (Math.Sqrt(dx * dx + dy * dy) - 1) * Math.Min(rx, ry);
                double cover = pen > 0 ? pen / 2 + 0.5 - Math.Abs(d) : 0.5 - d;
                if (cover > 0) Px[y * W + x] = Mix(Px[y * W + x], color, cover);
            }
    }

    /// <summary>Something like writing: strokes of uneven strength on a line.</summary>
    public void Text(int x, int y, int w, int h, int color, Random any)
    {
        for (int i = x; i < x + w; i += any.Next(2, 4))
        {
            if (any.Next(6) == 0) { i += h / 3; continue; }
            int top = y + h / 4 + any.Next(Math.Max(1, h / 4)), tall = any.Next(h / 4, Math.Max(h / 4 + 1, h / 2));
            for (int j = top; j < Math.Min(H, top + tall); j++)
                if (i >= 0 && i < W && j >= 0) Px[j * W + i] = Mix(Px[j * W + i], color, 0.4 + 0.6 * any.NextDouble());
        }
    }

    // ------------------------------------------------ what a preview can show

    /// <summary>A manga page: white paper, black lines, gray screentones.</summary>
    public static Picture Manga(int w, int h)
    {
        var any = new Random(11);
        var p = new Picture(w, h, Gray(255));
        int x0 = w / 16, y0 = h / 14, mid = h * 9 / 20, split = w * 11 / 20;
        // Two dot tones, as they look once they have been scaled down for a preview.
        for (int y = y0; y < mid; y++)
            for (int x = x0; x < split; x++)
                p.Px[y * w + x] = Gray((int)(190 + 45 * Math.Sin(x * 1.7 + y * 0.9) * Math.Sin(y * 1.7 - x * 0.9)));
        for (int y = mid + h / 5; y < h - y0; y++)
            for (int x = x0; x < w - x0; x++)
                p.Px[y * w + x] = Gray((int)(225 - 60.0 * (y - mid) / h + 30 * Math.Sin(x * 2.1) * Math.Sin(y * 2.1)));
        p.Ellipse(split / 2, mid * 0.62, w * 0.17, h * 0.15, 0, Gray(255));
        p.Ellipse(split / 2, mid * 0.62, w * 0.17, h * 0.15, 2, 0);
        p.Ellipse(split / 2, mid * 0.45, w * 0.18, h * 0.08, 0, 0);
        p.Ellipse(w * 0.72, h * 0.72, w * 0.16, h * 0.13, 0, Gray(12));
        p.Ellipse(w * 0.76, mid * 0.45, w * 0.13, h * 0.11, 0, Gray(255));
        p.Ellipse(w * 0.76, mid * 0.45, w * 0.13, h * 0.11, 1.5, 0);
        for (int i = 0; i < 4; i++) p.Text((int)(w * 0.68), (int)(mid * 0.33) + i * h / 36, w / 7, h / 40 + 2, 0, any);
        for (int i = 0; i < 26; i++)      // speed lines
        {
            double a = i * 0.24, c = Math.Cos(a), s = Math.Sin(a);
            for (double t = w * 0.2; t < w * 0.45; t += 0.5)
            {
                int x = (int)(w * 0.3 + c * t), y = (int)(h * 0.75 + s * t);
                if (x > x0 && y > mid && x < w - x0 && y < h - y0) p.Px[y * w + x] = Mix(p.Px[y * w + x], 0, 0.7);
            }
        }
        int pen = Math.Max(2, w / 110);
        foreach (var r in new[] { new[] { x0, y0, split - x0, mid - y0 }, new[] { split + w / 40, y0, w - x0 - split - w / 40, mid - y0 },
                                  new[] { x0, mid + h / 50, w - 2 * x0, h - y0 - mid - h / 50 } })
            for (int i = 0; i < pen; i++) p.Outline(r[0] + i, r[1] + i, r[2] - 2 * i, r[3] - 2 * i, 0);
        return p;
    }

    public static Picture Blank(int w, int h) { return new Picture(w, h, Gray(255)); }

    /// <summary>The same with a figure over the squares that has many colors, so that the lines
    /// between the squares do not go all the way.</summary>
    public static Picture FigureOnTransparent(int w, int h, int side)
    {
        Picture p = Transparent(w, h, side);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                double dx = (x - w * 0.5) / (w * 0.19), dy = (y - h * 0.5) / (h * 0.19);
                if (dx * dx * dx * dx + dy * dy * dy * dy < 1) p.Px[y * w + x] = Mix(0xD87040, 0x204070, y / 5 * 5.0 / h);
            }
        return p;
    }

    /// <summary>A page in the middle of a dark area, with the zoom under it.</summary>
    /// <param name="share">How high it is, as a part of the area.</param>
    public static Picture OnADarkArea(int w, int h, double share)
    {
        var p = new Picture(w, h, Gray(25));
        int high = (int)(h * share), wide = Math.Min(w * 9 / 10, high * 12 / 17);
        p.Put(Manga(wide, high), (w - wide) / 2, (h - high) / 2);
        p.Text(w / 2 - 20, h - 26, 40, 14, Gray(214), new Random(3));
        return p;
    }

    /// <summary>The page with two of its panel borders blurred until they have the very
    /// color of the dialog, from edge to edge.</summary>
    public static Picture BordersInTheDialogsColor(int w, int h, int color)
    {
        Picture p = Manga(w, h);
        int pen = Math.Max(2, w / 150);
        p.Fill(0, h * 3 / 5, w, pen, color);
        p.Fill(w * 2 / 5, 0, pen, h, color);
        return p;
    }

    /// <summary>A page with wide black margins, half white and half gray inside.</summary>
    public static Picture BlackMargins(int w, int h)
    {
        var p = new Picture(w, h, 0);
        p.Fill(w / 7, h / 8, w * 5 / 7, h * 3 / 8, Gray(255));
        p.Fill(w / 7, h / 2, w * 5 / 7, h * 3 / 8, Gray(200));
        p.Ellipse(w * 0.45, h * 0.45, w * 0.2, h * 0.2, 3, 0);
        return p;
    }

    /// <summary>Panels as wide as the page, each of another height and in another
    /// gray.</summary>
    public static Picture WidePanels(int w, int h)
    {
        var p = new Picture(w, h, Gray(255));
        int[] tall = { 11, 7, 16, 9, 13, 8, 17 }, gray = { 255, 190, 60, 225, 140, 90, 210 };
        for (int i = 0, y = 0; i < tall.Length; y += h * tall[i++] / 100)
        {
            p.Fill(0, y, w, h, Gray(gray[i]));
            p.Fill(0, y, w, 2, 0);
            p.Ellipse(w * (0.2 + 0.1 * i), y + h * tall[i] / 200, w * 0.06, h * tall[i] / 300.0, 2, Gray(255 - gray[i]));
        }
        return p;
    }

    /// <summary>A black page with a caption in a box and a speech balloon; or, crowded,
    /// with a second balloon and a face.</summary>
    public static Picture NightScene(int w, int h, bool crowded = true)
    {
        var any = new Random(8);
        var p = new Picture(w, h, 0);
        if (crowded) p.Ellipse(w * 0.35, h * 0.62, w * 0.09, h * 0.13, 0, Gray(235));
        foreach (double x in crowded ? new[] { 0.2, 0.6 } : new[] { 0.2 })
        {
            p.Ellipse(w * x, h * 0.25, w * 0.11, h * 0.16, 0, Gray(255));
            for (int i = 0; i < 4; i++) p.Text((int)(w * (x - 0.06)), (int)(h * 0.18) + i * h / 28, w / 9, h / 36, 0, any);
        }
        p.Fill(w * 5 / 8, h * 7 / 10, w / 3, h / 4, Gray(255));
        for (int i = 0; i < 3; i++) p.Text(w * 5 / 8 + w / 30, h * 3 / 4 + i * h / 18, w / 4, h / 24, 0, any);
        return p;
    }

    /// <summary>Color art without any shading, on white paper.</summary>
    public static Picture FlatArt(int w, int h)
    {
        var p = new Picture(w, h, Gray(255));
        p.Ellipse(w * 0.5, h * 0.95, w * 0.4, h * 0.35, 0, 0x5078C8);
        p.Ellipse(w * 0.5, h * 0.42, w * 0.3, h * 0.3, 0, 0x8C3C28);
        p.Ellipse(w * 0.5, h * 0.45, w * 0.2, h * 0.2, 0, 0xFFE2CD);
        foreach (double r in new[] { 0.4, 0.3, 0.2 })
            p.Ellipse(w * 0.5, r == 0.4 ? h * 0.95 : r == 0.3 ? h * 0.42 : h * 0.45, w * r, r == 0.4 ? h * 0.35 : h * r, 2, 0x281414);
        return p;
    }

    /// <summary>An empty transparent layer: gray and white squares.</summary>
    public static Picture Transparent(int w, int h, int square)
    {
        var p = new Picture(w, h, Gray(255));
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if ((x / square + y / square) % 2 == 1) p.Px[y * w + x] = Gray(204);
        return p;
    }

    /// <summary>The same with a figure on it, painted in a few flat tones.</summary>
    public static Picture FigureOnALayer(int w, int h, int square)
    {
        Picture p = Transparent(w, h, square);
        for (int i = 0; i < 9; i++) p.Ellipse(w * 0.5, h * 0.5, w * (0.29 - 0.03 * i), h * (0.29 - 0.03 * i), 0, Mix(0x8C3C28, 0xFFE2CD, i / 8.0));
        return p;
    }

    /// <summary>Four panels as wide as the page and all of the same height.</summary>
    public static Picture FourPanels(int w, int h)
    {
        var p = new Picture(w, h, 0);
        for (int i = 0; i < 4; i++)
        {
            p.Fill(0, i * h / 4 + 2, w, h / 4 - 2, Gray(255 - 45 * i));
            p.Ellipse(w * (0.3 + 0.1 * i), (i + 0.5) * h / 4, w * 0.2, h * 0.1, 0, Gray(60 + 50 * i));
        }
        return p;
    }

    /// <summary>Each point has the gray, or the color, that this makes of its place.</summary>
    public static Picture Of(int w, int h, Func<int, int, int> color)
    {
        var p = new Picture(w, h, 0);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) p.Px[y * w + x] = color(x, y);
        return p;
    }

    /// <summary>The widths of black and white bars, by turns. No two are the same, so
    /// that what a search writes down about a row of them occurs nowhere else.</summary>
    public static readonly int[] BarWidths = { 23, 7, 19, 11, 29, 6, 17, 13, 21, 9, 27, 8, 31, 10, 15, 12, 43 };

    /// <summary>These bars, upright, on black.</summary>
    public static Picture Bars(int w, int h)
    {
        var p = new Picture(w, h, 0);
        for (int i = 0, x = 0; i < BarWidths.Length; x += BarWidths[i++]) if (i % 2 == 1) p.Fill(x, 30, BarWidths[i], 290, Gray(255));
        return p;
    }

    /// <summary>So many colors that hardly occur in a memory by chance.</summary>
    public const int RareColors = 4096;

    /// <summary>One of them. It is worked out each time, because a list of them would be
    /// found there.</summary>
    public static int RareColor(int i)
    {
        uint n = unchecked((uint)(i % RareColors + 1) * 2654435765u);
        n = unchecked((n ^ n >> 13) * 0x5BD1E995u);
        n ^= n >> 15;
        return (int)(n & 0xBFFFFF | 0x400100);
    }

    public static Picture ManyColors(int w, int h) { return Of(w, h, (x, y) => RareColor(y * w + x)); }

    /// <summary>
    /// A window with a text and a picture in these colors, as somebody could have it open beside an
    /// application. With the blur dialog over it, there is something at the place of every
    /// control, and a picture nearly where its preview is.
    /// </summary>
    /// <param name="cx">Where the dialog begins in it, and in <paramref name="cy"/>.</param>
    /// <param name="side">Of the picture.</param>
    public static Picture TextOfManyColors(int w, int h, int cx, int cy, int side)
    {
        return Of(w, h, delegate(int x, int y)
        {
            int left = x - cx, down = y - cy + 8 + 18 * 100;
            bool picture = left >= 27 && left < 27 + side && y - cy >= 20 && y - cy < 20 + side,
                 word = down % 18 < 5 && (left + 34 * 100 + 13 * (down / 18 - 100)) % 34 < 24;
            return picture || word ? RareColor(y * w + x) : 0xF3F4F6;
        });
    }

    /// <summary>A photo in which every fifth column has the color of the
    /// dialog.</summary>
    public static Picture BehindBlinds(int w, int h, int color)
    {
        Picture p = Photo(w, h);
        for (int x = 5; x < w; x += 5) p.Fill(x, 0, 1, h, color);
        return p;
    }

    /// <summary>Night, with one light patch of the given share of the area.</summary>
    public static Picture Night(int w, int h, double light)
    {
        var any = new Random(5);
        var p = new Picture(w, h, 0);
        for (int i = 0; i < p.Px.Length; i++) p.Px[i] = Gray(14 + any.Next(9));
        if (light > 0)
        {
            double r = Math.Sqrt(light * w * h / Math.PI);
            p.Ellipse(w * 0.6, h * 0.4, r * 1.2, r / 1.2, 0, Gray(250));
        }
        return p;
    }

    /// <summary>Light and dark in all sizes, in unsure colors, with grain: what a
    /// photo looks like to a program.</summary>
    public static Picture Photo(int w, int h) { return Clouds(w, h, new[] { 90, 45, 22, 11, 5 }, 0.35, 7); }

    /// <summary>The same once a strong blur has gone over a colorful one: nothing in
    /// it is sharp, as in a color field.</summary>
    /// <param name="more">Stronger by this factor.</param>
    public static Picture Blurred(int w, int h, double more = 1) { return Clouds(w, h, new[] { (int)(110 * more), (int)(70 * more) }, 1, 0); }

    private static Picture Clouds(int w, int h, int[] sizes, double color, int grain)
    {
        var any = new Random(3);
        var p = new Picture(w, h, 0);
        var sum = new double[4][];
        for (int c = 0; c < 4; c++)
        {
            sum[c] = new double[w * h];
            double weight = 1;
            foreach (int size in sizes)
            {
                int gw = w / size + 3, gh = h / size + 3;
                var grid = new double[gw * gh];
                for (int i = 0; i < grid.Length; i++) grid[i] = any.NextDouble() * 2 - 1;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        double fx = (double)x / size, fy = (double)y / size;
                        int ix = (int)fx, iy = (int)fy;
                        fx -= ix; fy -= iy; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
                        int at = iy * gw + ix;
                        sum[c][y * w + x] += weight *
                            ((grid[at] * (1 - fx) + grid[at + 1] * fx) * (1 - fy) +
                             (grid[at + gw] * (1 - fx) + grid[at + gw + 1] * fx) * fy);
                    }
                weight *= 0.6;
            }
        }
        for (int i = 0; i < p.Px.Length; i++)
        {
            int px = 0;
            for (int c = 0; c < 3; c++)
            {
                double v = 128 + 95 * ((1 - color) * 1.6 * sum[3][i] + color * 1.3 * sum[c][i]);
                if (grain > 0) v += any.Next(-grain, grain + 1);
                px = px << 8 | Math.Max(0, Math.Min(255, (int)v));
            }
            p.Px[i] = px;
        }
        return p;
    }

    /// <summary>A photo that has exactly the color of the dialog around it along
    /// parts of its left and top edges, a wall for example.</summary>
    public static Picture WallAtTheEdge(int w, int h, int color)
    {
        Picture p = Photo(w, h);
        for (int y = h / 4; y < h * 3 / 5; y++) p.Fill(0, y, w / 9 + (int)(6 * Math.Sin(y * 0.3)), 1, color);
        for (int x = w / 2; x < w * 4 / 5; x++) p.Fill(x, 0, 1, h / 12 + (int)(4 * Math.Sin(x * 0.4)), color);
        return p;
    }

    // --------------------------------------------- parts of the interface

    /// <summary>A pure color, by its place on the circle from 0 to 1.</summary>
    private static int Hue(double turn)
    {
        double f = 6 * (turn - Math.Floor(turn)); int i = (int)f, up = (int)(255 * (f - i)), down = 255 - up;
        int r = i == 0 || i == 5 ? 255 : i == 1 ? down : i == 4 ? up : 0;
        int g = i == 1 || i == 2 ? 255 : i == 3 ? down : i == 0 ? up : 0;
        int b = i == 3 || i == 4 ? 255 : i == 5 ? down : i == 2 ? up : 0;
        return r << 16 | g << 8 | b;
    }

    /// <summary>What the Color Picker shows, with the ring at the color that is
    /// chosen: 0, one hue, from white to the pure color and down to black; 1, all
    /// hues, down to black; 2, all hues, down to white; 3, red across and blue
    /// upward; 4, a and b of Lab.</summary>
    /// <param name="value">What is the same all over the plane, from 0 to 1: the
    /// saturation in 1, the brightness in 2, the lightness in 4.</param>
    /// <param name="wide">On a monitor with more colors than most (Display P3), whose
    /// numbers for the same color are others.</param>
    public static Picture ColorField(int w, int h, int plane, double value = 1, bool wide = false)
    {
        var p = new Picture(w, h, 0);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                double across = (double)x / (w - 1), up = 1 - (double)y / (h - 1);
                double[] c = plane == 0 ? Hsb(0.08, across, up)
                           : plane == 1 ? Hsb(across, value, up)
                           : plane == 2 ? Hsb(across, up, value)
                           : plane == 3 ? new[] { across, 0.35, up }
                           : Lab(100 * value, 255 * across - 128, 255 * up - 128);
                if (wide) c = DisplayP3(c);
                for (int i = 0; i < 3; i++) p.Px[y * w + x] = p.Px[y * w + x] << 8 | (int)(255 * c[i] + 0.5);
            }
        p.Ellipse(w * 0.7, h * 0.3, w / 42.0, h / 42.0, 1, Gray(255));
        return p;
    }

    private static double[] Hsb(double turn, double saturation, double brightness)
    {
        var c = new double[3];
        for (int i = 0; i < 3; i++)
        {
            double pure = Math.Min(1, Math.Max(0, Math.Abs((6 * turn + 6 - 2 * i) % 6 - 3) - 1));
            c[i] = brightness * (1 - saturation * (1 - pure));
        }
        return c;
    }

    private static double[] Encoded(double r, double g, double b)
    {
        var c = new[] { r, g, b };
        for (int i = 0; i < 3; i++)
        {
            double v = Math.Min(1, Math.Max(0, c[i]));
            c[i] = v <= 0.0031308 ? 12.92 * v : 1.055 * Math.Pow(v, 1 / 2.4) - 0.055;
        }
        return c;
    }

    private static double Linear(double v) { return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }

    private static double[] Lab(double lightness, double a, double b)
    {
        double y = (lightness + 16) / 116;
        double[] f = { y + a / 500, y, y - b / 200 };
        for (int i = 0; i < 3; i++) f[i] = f[i] > 6.0 / 29 ? f[i] * f[i] * f[i] : 3 * 36.0 / 841 * (f[i] - 4.0 / 29);
        f[0] *= 0.9642; f[2] *= 0.8249;
        return Encoded(3.1338561 * f[0] - 1.6168667 * f[1] - 0.4906146 * f[2],
                       -0.9787684 * f[0] + 1.9161415 * f[1] + 0.0334540 * f[2],
                       0.0719453 * f[0] - 0.2289914 * f[1] + 1.4052427 * f[2]);
    }

    private static double[] DisplayP3(double[] c)
    {
        double r = Linear(c[0]), g = Linear(c[1]), b = Linear(c[2]);
        return Encoded(0.8224620 * r + 0.1775380 * g, 0.0331942 * r + 0.9668058 * g, 0.0170826 * r + 0.0723974 * g + 0.9105200 * b);
    }

    /// <summary>From white to black in even steps of lightness, so through every
    /// gray, that of the dialog included.</summary>
    public static Picture LightnessStrip(int w, int h)
    {
        var p = new Picture(w, h, 0);
        for (int y = 0; y < h; y++) p.Fill(0, y, w, 1, Gray((int)(255 * Lab(100 * (1 - (y + 0.5) / h), 0, 0)[1] + 0.5)));
        return p;
    }

    public static Picture HueStrip(int w, int h)
    {
        var p = new Picture(w, h, 0);
        for (int y = 0; y < h; y++) p.Fill(0, y, w, 1, Hue(1 - (y + 1.0) / h));
        return p;
    }

    public static Picture HueBar(int w, int h)
    {
        var p = new Picture(w, h, 0);
        for (int x = 0; x < w; x++) p.Fill(x, 0, 1, h, Hue((double)x / w));
        return p;
    }

    /// <summary>A histogram, and with <paramref name="curve"/> a grid and a curve
    /// over it.</summary>
    public static Picture Graph(int w, int h, bool curve, Histogram of, int paper, int bars, int lines, int ink)
    {
        var any = new Random(9);
        var p = new Picture(w, h, paper);
        for (int x = 0; x < w; x++)
        {
            double t = (double)x / w, hill = Math.Exp(-Math.Pow((t - 0.35) * 5, 2)) + 0.6 * Math.Exp(-Math.Pow((t - 0.8) * 9, 2));
            int tall = (int)(h * 0.75 * hill * (0.8 + 0.2 * any.NextDouble())), level = 256 * x / w;
            if (of == Histogram.WithGaps && (int)Math.Round((int)Math.Round(level / 1.46) * 1.46) != level) tall = 0;
            if (of == Histogram.OfAPage) tall = t < 0.02 || t > 0.98 ? h : 0;
            if (of == Histogram.OfNothing) tall = 0;
            p.Fill(x, h - tall, 1, tall, bars);
        }
        if (curve)
        {
            for (int i = 1; i < 4; i++) { p.Fill(w * i / 4, 0, 1, h, lines); p.Fill(0, h * i / 4, w, 1, lines); }
            for (int x = 0; x < w; x++)
            {
                double t = (double)x / w, y = h * (1 - Math.Pow(t, 0.8));
                p.Fill(x, (int)y, 1, 2, ink);
            }
        }
        p.Outline(0, 0, w, h, lines);
        return p;
    }

    /// <summary>How high the bar of each level is in such a histogram, from 0 to 1.</summary>
    private static double[] Heights(Histogram of)
    {
        var any = new Random(9);
        var high = new double[256];
        for (int i = 0; i < 256; i++)
        {
            double t = i / 255.0, hill = Math.Exp(-Math.Pow((t - 0.35) * 5, 2)) + 0.6 * Math.Exp(-Math.Pow((t - 0.8) * 9, 2));
            high[i] = hill * (0.85 + 0.15 * any.NextDouble());
            if (of == Histogram.WithGaps && (int)Math.Round((int)Math.Round(i / 1.46) * 1.46) != i) high[i] = 0;
            if (of == Histogram.OfAPage) high[i] = i < 5 || i > 250 ? 1 : 0;
            if (of == Histogram.OfNothing) high[i] = 0;
        }
        return high;
    }

    /// <summary>As Photoshop 2026 draws it in Levels and Threshold: it is scaled as a picture is, so
    /// that a pixel can have a part of one bar and a part of the next.</summary>
    public static Picture HistogramOf2026(int w, int h, Histogram of, int paper, int bars)
    {
        double[] high = Heights(of);
        return Of(w, h, delegate(int x, int y)
        {
            double sum = 0, from = 256.0 * x / w, to = 256.0 * (x + 1) / w;
            for (int i = (int)from; i < to && i < 256; i++)
                sum += (Math.Min(i + 1, to) - Math.Max(i, from)) * Math.Max(0, Math.Min(1, y + 1 - (h - 1) * (1 - high[i])));
            return Gray((int)Math.Round(paper + (bars - paper) * sum / (to - from)));
        });
    }

    /// <summary>The graph in Curves of Photoshop 2026: the bars of the histogram are two pixels wide
    /// and blend with each other and with the grid, which has lines as wide, and the curve is
    /// smooth.</summary>
    /// <param name="grid">Four by four cells, or ten by ten.</param>
    public static Picture CurveOf2026(int w, int h, int theme, Histogram of, int grid, bool bent)
    {
        int[] c = theme == 50 ? new[] { 0x29, 0x26, 0x20, 103, 255 } : theme == 83 ? new[] { 0x45, 0x3E, 0x39, 137, 255 }
                : theme == 184 ? new[] { 0xD1, 0x99, 0x8F, 83, 15 } : new[] { 0xFC, 0xD9, 0xCC, 153, 41 };
        var level = new double[w * h];
        for (int i = 0; i < level.Length; i++) level[i] = c[0];
        for (int i = 1; i < grid; i++)
            for (int two = -1; two < 1; two++)
            {
                for (int y = 0; y < h; y++) level[y * w + w * i / grid + two] = i * 2 == grid ? c[2] : c[1];
                for (int x = 0; x < w; x++) level[(h * i / grid + two) * w + x] = i * 2 == grid ? c[2] : c[1];
            }
        double[] high = Heights(of);
        for (int i = 0; i < 256; i++)
            for (int two = 0; two < 2; two++)
                for (int x = i * (w - 1) / 255 + two, y = 0; x < w && y < h; y++)
                    level[y * w + x] += 0.485 * Math.Max(0, Math.Min(1, y + 1 - (h - (h - 1) * high[i]))) * (c[3] - level[y * w + x]);
        for (int straight = bent ? 1 : 0; straight >= 0; straight--)       // with the curve bent, there is a thinner line where it was
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                {
                    double t = x / (w - 1.0), bend = bent && straight == 0 ? 0.12 : 0, slope = 1 - bend * 2 * Math.PI * Math.Cos(2 * Math.PI * t);
                    double off = Math.Abs(y - (h - 1) * (1 - t + bend * Math.Sin(2 * Math.PI * t))) / Math.Sqrt(1 + slope * slope);
                    level[y * w + x] += Math.Max(0, Math.Min(1, (straight == 0 ? 1.5 : 1) - off)) * ((straight == 0 ? c[4] : (c[0] + c[4]) / 2) - level[y * w + x]);
                }
        return Of(w, h, (x, y) => Gray((int)Math.Round(level[y * w + x])));
    }

    /// <summary>All tones from one end to the other.</summary>
    public static Picture Tones(int w, int h, bool upright)
    { return Of(w, h, (x, y) => Gray(upright ? 255 - 252 * y / (h - 1) : 5 + 248 * x / (w - 1))); }
}

/// <summary>What a graph shows: a photo; the same once Levels has been applied to it,
/// which leaves gaps between the bars; a page in black and white, so one bar at each
/// end; or a picture with nothing to count in it.</summary>
internal enum Histogram { OfAPhoto, WithGaps, OfAPage, OfNothing }

// ---------------------------------------------------------------------------
//  Dialogs
// ---------------------------------------------------------------------------
internal sealed class MadeUpDialog
{
    /// <summary>Photoshop's four interface colors.</summary>
    public static readonly int[] Themes = { 50, 83, 184, 240 };

    public readonly string Name;
    public readonly int W, H;
    public readonly bool Resizable;
    public readonly List<MadeUpControl> Controls = new List<MadeUpControl>();

    /// <summary>The window class. The controls of a PSFloatC, and of a standard dialog, are in
    /// a window that fills it; those of the others are its own children.</summary>
    public string Class = "PSFloatC";
    public const string StandardDialog = "#32770";

    /// <summary>The class of the window that fills a standard dialog.</summary>
    public string Pane = "DroverLord - Window Class";

    /// <summary>A standard dialog has a button in its title bar to close it. Those of Illustrator
    /// and InDesign with a preview have none.</summary>
    public bool SystemMenu = true;
    public uint Style { get { return 0x86C00084 | (Resizable ? 0x40000u : 0) | (SystemMenu ? 0x80000u : 0); } }

    /// <summary>Where the preview is, or empty.</summary>
    public Native.RECT Preview;

    /// <summary>Where a second, small one is, or empty: a white square with the outline of a brush
    /// tip.</summary>
    public Native.RECT Also;

    /// <summary>How wide the scroll bar is that hangs on its lower right corner, 13 pixels high.
    /// Zero for none.</summary>
    public int Bar;

    /// <summary>Paints whatever else the application draws by itself. Gets the
    /// picture to paint into, the gray level of the theme, and the scaling.</summary>
    public Action<Picture, int, double> Drawn = delegate { };

    public MadeUpDialog(string name, int w, int h, bool resizable, string controls)
    {
        Name = name; W = w; H = h; Resizable = resizable;
        foreach (string line in controls.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string[] f = line.Trim().Split(' ');
            Controls.Add(new MadeUpControl { Class = f[0], Rect = Rect(int.Parse(f[1]), int.Parse(f[2]), int.Parse(f[3]), int.Parse(f[4])),
                                             Style = f.Length > 5 ? 0u : f[0] == "Static" ? 0x2100u : 0x1080u });
        }
    }

    public static Native.RECT Rect(int x, int y, int w, int h)
    { return new Native.RECT { Left = x, Top = y, Right = x + w, Bottom = y + h }; }

    public static Native.RECT Scaled(Native.RECT r, double k)
    {
        return new Native.RECT { Left = (int)Math.Round(r.Left * k), Top = (int)Math.Round(r.Top * k),
                                 Right = (int)Math.Round(r.Right * k), Bottom = (int)Math.Round(r.Bottom * k) };
    }

    // Recorded.

    public static MadeUpDialog ImageSize()
    {
        return new MadeUpDialog("Image Size", 640, 374, true,
            "Static 345 14 69 14; Static 423 15 167 14; Static 343 43 71 14; Static 448 43 181 14; Static 375 69 39 14;" +
            "ComboBox 419 67 210 17; Static 365 99 49 14; Edit 422 99 64 15; ComboBox 497 96 132 23; Static 361 130 53 14;" +
            "Edit 422 130 64 15; ComboBox 497 127 132 23; Static 340 161 74 14; Edit 422 161 64 15; ComboBox 497 158 132 23;" +
            "Button 330 189 84 18; ComboBox 419 188 210 23; Static 321 247 266 14; Static 321 266 167 14;" +
            "Button 321 327 150 26; Button 479 327 150 26") { Preview = Rect(10, 10, 276, 299) };
    }

    public static MadeUpDialog Blur() { return Blur(208); }

    /// <param name="side">Of its preview, which is a square of 208 pixels in every filter that
    /// has one of these dialogs.</param>
    public static MadeUpDialog Blur(int side)
    {
        return new MadeUpDialog("a blur dialog" + (side == 208 ? "" : " with a preview of " + side + " pixels"), 321, 311, false,
            "Static 79 226 70 14; Static 10 256 53 14; Edit 70 256 50 15; Static 131 256 35 14;" +
            "Button 233 10 78 26; Button 233 44 78 26; Button 233 78 78 18")
        {
            Preview = Rect(10, 10, side, side),
            Drawn = (p, theme, k) =>
            {
                int ink = theme < 128 ? 214 : 30;                     // the - and + buttons, and a slider
                foreach (int x in new[] { 52, 158 }) p.Fill((int)(x * k), (int)(232 * k), (int)(11 * k), (int)(2 * k), Picture.Gray(ink));
                p.Fill((int)(163 * k) - 1, (int)(228 * k), (int)(2 * k), (int)(11 * k), Picture.Gray(ink));
                p.Fill((int)(10 * k), (int)(284 * k), (int)(301 * k), (int)(3 * k), Picture.Gray(theme < 128 ? theme + 50 : theme - 60));
                p.Ellipse(90 * k, 290 * k, 6 * k, 6 * k, 0, Picture.Gray(ink));
            },
        };
    }

    /// <summary>The list on the left is drawn, with a real scroll bar at its edge.
    /// At the right, the style is shown on a small square.</summary>
    public static MadeUpDialog LayerStyle()
    {
        return new MadeUpDialog("Layer Style", 776, 493, false,
            "Static 10 13 41 12; Edit 57 13 205 12; ScrollBar 222 40 16 414; Static 285 81 67 12; ComboBox 356 78 117 23;" +
            "Static 310 103 42 12; Edit 470 103 37 12; Static 511 103 14 12; Static 294 158 57 12; Edit 470 158 37 12;" +
            "Static 511 158 14 12; Static 303 176 49 12; Static 296 194 55 12; ComboBox 356 191 63 23; Button 355 213 166 12;" +
            "Button 355 228 165 12; Button 355 243 151 12; Button 355 258 139 12; Button 355 273 144 12; Static 279 302 49 12;" +
            "ComboBox 332 299 88 23; Static 282 327 69 12; Static 360 327 24 12; Static 441 327 24 12; Static 268 370 84 12;" +
            "Static 360 370 24 12; Static 441 370 24 12; Button 636 10 130 26; Button 636 44 130 26; Button 636 78 130 26;" +
            "Button 662 113 78 18")
        {
            Drawn = (p, theme, k) =>
            {
                var any = new Random(2);
                bool dark = theme < 128;
                int paper = Picture.Gray(dark ? theme - 9 : 255), ink = Picture.Gray(dark ? 214 : 20);
                p.Fill((int)(10 * k), (int)(40 * k), (int)(212 * k), (int)(414 * k), paper);
                p.Fill((int)(10 * k), (int)(94 * k), (int)(212 * k), (int)(27 * k), Picture.Gray(dark ? theme + 40 : 205));
                for (int i = 0; i < 15; i++)
                {
                    p.Outline((int)(16 * k), (int)((46 + 27 * i) * k), (int)(13 * k), (int)(13 * k), ink);
                    p.Text((int)(36 * k), (int)((46 + 27 * i) * k), (int)((70 + any.Next(80)) * k), (int)(14 * k), ink, any);
                }
                p.Fill((int)(424 * k), (int)(191 * k), (int)(30 * k), (int)(20 * k), 0xE04020);                    // a color
                p.Fill((int)(662 * k), (int)(140 * k), (int)(64 * k), (int)(64 * k), Picture.Gray(dark ? 90 : 250));
                p.Fill((int)(672 * k), (int)(150 * k), (int)(44 * k), (int)(44 * k), Picture.Gray(160));
                p.Fill((int)(268 * k), (int)(385 * k), (int)(256 * k), (int)(9 * k), Picture.Gray(255));
            },
        };
    }

    /// <summary>With an outline around the preview and most of the controls. The first of the two
    /// sliders has its label and its number in the dialog, and Photoshop has parked four others
    /// far below it. Two labels are empty.</summary>
    public static MadeUpDialog ColorRange()
    {
        return new MadeUpDialog("Color Range", 426, 555, false,
            "Static 30 12 49 14; ComboBox 83 10 216 17; Button 20 40 105 18; Button 133 40 164 18; Static 55 67 60 14; Edit 205 66 36 15;" +
            "Static 248 67 0 14; Static 55 10067 60 14; Edit 205 10066 36 15; Static 248 10067 17 14; Static 55 134 43 14;" +
            "Edit 205 133 36 15; Static 248 134 17 14; Static 55 10134 43 14; Edit 205 10133 36 15; Static 248 10134 0 14;" +
            "Static 55 10134 43 14; Edit 155 10133 36 15; Edit 205 10133 36 15; Static 248 10134 0 14; Button 76 488 87 18;" +
            "Button 171 488 73 18; Static 10 528 111 14; ComboBox 125 525 185 23; Button 326 20 90 26; Button 326 54 90 26;" +
            "Button 326 96 90 26; Button 326 130 90 26; Button 326 215 68 18; Button 326 10248 70 18")
        {
            Preview = Rect(60, 196, 200, 284),
            Drawn = (p, theme, k) => p.Outline((int)(11 * k), (int)(18 * k), (int)(298 * k), (int)(497 * k), Picture.Gray(theme < 128 ? theme - 21 : theme - 50)),
        };
    }

    private const string OlderFilter = "StandardMultiplugin_WindowClass",
                         TwoScrollBars = "ScrollBar 119 265 146 16; ScrollBar 265 9 16 256;";

    /// <summary>The view of an older filter, 256 by 256 pixels, with a scroll bar at its right and
    /// one at its bottom, the zoom to the left of the second one, and a line around all
    /// of it.</summary>
    private static void DrawView(Picture p, int theme, double k)
    {
        int line = Picture.Gray(theme < 128 ? theme - 21 : theme - 50), one = (int)k;
        for (int i = 1; i <= one; i++)
        {
            Native.RECT r = Scaled(Rect(9, 9, 272, 272), k);
            p.Outline(r.Left - i, r.Top - i, r.W + 2 * i, r.H + 2 * i, line);
        }
        foreach (int x in new[] { 16, 33 }) p.Outline((int)(x * k), (int)(268 * k), (int)(11 * k), (int)(11 * k), Picture.Gray(theme < 128 ? 214 : 30));
        p.Outline((int)(48 * k), (int)(266 * k), (int)(70 * k), (int)(15 * k), line);
    }

    public static MadeUpDialog Crystallize()
    {
        return new MadeUpDialog("Crystallize", 457, 339, false, TwoScrollBars + "Edit 266 293 50 13; Button 345 12 100 26; Button 345 46 100 26")
        { Class = OlderFilter, Preview = Rect(9, 9, 256, 256), Drawn = DrawView };
    }

    /// <summary>With two radio buttons close to the frame around them.</summary>
    public static MadeUpDialog PolarCoordinates()
    {
        return new MadeUpDialog("Polar Coordinates", 406, 350, false, TwoScrollBars +
            "Button 14 296 125 16; Button 14 320 125 16; Button 294 12 100 26; Button 294 46 100 26")
        {
            Class = OlderFilter, Preview = Rect(9, 9, 256, 256),
            Drawn = (p, theme, k) =>
            {
                DrawView(p, theme, k);
                p.Outline((int)(8 * k), (int)(290 * k), (int)(274 * k), (int)(52 * k), Picture.Gray(theme < 128 ? theme - 21 : theme - 50));
            },
        };
    }

    /// <summary>With what the filter does shown on a white square as well, in lines.</summary>
    public static MadeUpDialog Twirl()
    {
        return new MadeUpDialog("Twirl", 434, 339, false, TwoScrollBars + "Edit 203 293 50 13; Button 308 12 100 26; Button 308 46 100 26")
        {
            Class = OlderFilter, Preview = Rect(9, 9, 256, 256),
            Drawn = (p, theme, k) =>
            {
                DrawView(p, theme, k);
                int x = (int)(294 * k), y = (int)(199 * k), side = (int)(128 * k);
                p.Fill(x, y, side, side, Picture.Gray(255));
                for (int i = 0; i < side; i++)
                {
                    int bend = (int)(side / 11.0 * Math.Sin(2 * Math.PI * i / side));
                    p.Fill(x + i, y + side / 2 + bend, 1, 1, 0);
                    p.Fill(x + side / 2 - bend, y + i, 1, 1, 0);
                }
            },
        };
    }

    /// <summary>Without a scroll bar: the whole page, small, on a pasteboard, and a white
    /// graph.</summary>
    public static MadeUpDialog Shear()
    {
        return new MadeUpDialog("Shear", 318, 363, false, "Button 210 6 100 26; Button 210 40 100 26; Button 12 159 91 16; Button 12 175 119 16")
        {
            Class = OlderFilter, Preview = Rect(109, 210, 100, 142),
            Drawn = (p, theme, k) =>
            {
                Func<int, int> s = v => (int)Math.Round(v * k);
                int line = Picture.Gray(theme < 128 ? theme - 21 : theme - 50);
                p.Fill(s(8), s(205), s(302), s(152), Picture.Gray(theme - 6));
                p.Outline(s(8), s(205), s(302), s(152), line);
                p.Outline(s(8), s(148), s(127), s(49), line);
                p.Fill(s(8), s(6), s(130), s(130), Picture.Gray(255));
                p.Outline(s(8), s(6), s(130), s(130), 0);
                for (int i = 0; i < s(130); i += 2) for (int j = 1; j < 4; j++) { p.Fill(s(8) + i, s(6 + 32 * j), 1, 1, 0); p.Fill(s(8 + 32 * j), s(6) + i, 1, 1, 0); }
                p.Fill(s(73), s(6), 1, s(130), 0);
            },
        };
    }

    public static MadeUpDialog FilterGallery() { return FilterGallery(1900, 997); }

    /// <summary>A large view with two scroll bars, the second of which is not in use, and two
    /// lists, one of them with small pictures. It can be resized: the lists keep their
    /// width, and the view has the rest.</summary>
    public static MadeUpDialog FilterGallery(int w, int h)
    {
        Func<string, int, int, int, int, string> at = (cls, x, y, wide, high) => cls + " " + x + " " + y + " " + wide + " " + high + ";";
        return new MadeUpDialog("the Filter Gallery", w, h, true,
            at("ScrollBar", 241, h - 25, w - 807, 16) + at("ScrollBar", w - 566, 9, 16, h - 34) + at("ScrollBar", w - 294, 9, 16, h - 18) +
            at("Button", w - 240, 12, 207, 26) + at("Button", w - 240, 46, 207, 26) + at("ComboBox", w - 250, 88, 200, 21) + at("Edit", w - 91, 120, 50, 13) +
            at("Edit", w - 91, 161, 50, 13) + at("Edit", w - 91, 202, 50, 13) + at("ScrollBar", w - 31, 431, 16, h - 468))
        {
            Class = "PSFilter_WindowClass", Preview = Rect(9, 9, w - 575, h - 34),
            Drawn = (p, theme, k) =>
            {
                var any = new Random(21);
                Func<int, int> s = v => (int)Math.Round(v * k);
                int panel = Picture.Gray(theme - 6), line = Picture.Gray(theme < 128 ? theme - 21 : theme - 50), ink = Picture.Gray(theme < 128 ? 214 : 30);
                foreach (int i in new[] { 0, 1, 2 })
                    p.Outline(s(6) + i, s(6) + i, s(w - 553) - 2 * i, s(h - 12) - 2 * i, i == 0 ? Picture.Gray(160) : i == 1 ? Picture.Gray(120) : line);
                p.Fill(s(9), s(h - 25), s(w - 559), s(16), Picture.Gray(theme - 3));
                foreach (int x in new[] { 15, 32 }) p.Outline(s(x), s(h - 22), s(11), s(11), ink);
                p.Fill(s(w - 541), s(9), s(247), s(h - 18), panel);
                p.Outline(s(w - 541), s(9), s(263), s(h - 18), line);
                for (int i = 0; i < 6; i++) p.Text(s(w - 500), s(13 + 22 * i), s(70), s(14), ink, any);
                Picture small = Picture.Photo(s(64), s(42));
                for (int i = 0; i < 6; i++)
                {
                    p.Put(small, s(w - 531 + 82 * (i % 3)), s(142 + 71 * (i / 3)));
                    p.Text(s(w - 525 + 82 * (i % 3)), s(186 + 71 * (i / 3)), s(50), s(12), ink, any);
                }
                p.Outline(s(w - 265), s(98), s(253), s(321), line);
                p.Fill(s(w - 263), s(430), s(248), s(h - 467), panel);
                p.Outline(s(w - 263), s(430), s(248), s(h - 467), line);
                p.Text(s(w - 235), s(436), s(60), s(14), ink, any);
            },
        };
    }

    /// <summary>With a field of 256 by 256 pixels, a bar twelve pixels beside it for what is
    /// the same all over the field, and a mark on both sides of that bar, two pixels from the
    /// field and one from the bar.</summary>
    public static MadeUpDialog ColorPicker(int plane, double value = 1, bool wide = false)
    {
        string name = plane + (value == 1 ? "" : ", " + (int)Math.Round(100 * value) + " %") + (wide ? ", many colors" : "");
        return new MadeUpDialog("the Color Picker (" + name + ")", 533, 371, false,
            "Static 10 10 286 14; Button 10 298 118 18; Static 325 31 27 14; Static 317 117 44 14; Button 407 10 116 26;" +
            "Button 407 44 116 26; Button 407 85 116 26; Button 407 127 116 26; Button 309 171 43 18; Edit 358 172 30 15;" +
            "Static 394 173 10 14; Button 309 198 41 18; Edit 356 199 30 15; Static 392 200 17 14; Button 309 225 41 18;" +
            "Edit 356 226 30 15; Static 393 227 17 14; Button 309 256 42 18; Edit 357 257 30 15; Button 309 283 42 18;" +
            "Edit 357 284 30 15; Button 309 310 41 18; Edit 356 311 30 15; Static 309 342 13 14; Edit 329 342 74 15;" +
            "Button 420 171 40 18; Edit 468 172 38 15; Button 420 198 41 18; Edit 468 199 38 15; Button 419 225 41 18;" +
            "Edit 468 226 38 15; Static 444 257 16 14; Edit 468 257 30 15; Static 505 258 17 14; Static 442 284 18 14;" +
            "Edit 468 284 30 15; Static 505 285 17 14; Static 444 311 16 14; Edit 468 311 30 15; Static 505 312 17 14;" +
            "Static 444 338 16 14; Edit 468 338 30 15; Static 505 339 17 14")
        {
            Drawn = (p, theme, k) =>
            {
                int side = (int)(256 * k), y = (int)(31 * k), bar = (int)(278 * k), thick = (int)(19 * k), at = y + side * 2 / 5;
                p.Put(Picture.ColorField(side, side, plane, value, wide), (int)(10 * k), y);
                p.Put(plane == 4 ? Picture.LightnessStrip(thick, side) : Picture.HueStrip(thick, side), bar, y);
                foreach (int mark in new[] { (int)(268 * k), (int)(298 * k) })
                    for (int i = 0; i < (int)(9 * k); i++)
                    {
                        int half = (int)(4 * k) - i / 2;
                        p.Fill(mark + i, at - half, 1, 2 * half + 1, Picture.Gray(37));
                        if (i > 0 && half > 1) p.Fill(mark + i, at - half + 1, 1, 2 * half - 1, Picture.Gray(225));
                    }
                p.Fill((int)(309 * k), (int)(47 * k), (int)(61 * k), (int)(69 * k), Picture.Gray(54));
                p.Fill((int)(310 * k), (int)(48 * k), (int)(59 * k), (int)(34 * k), plane < 2 ? 0xD84030 : 0xFFFFFF);      // new
                p.Fill((int)(310 * k), (int)(82 * k), (int)(59 * k), (int)(33 * k), 0xFFFFFF);                             // current: white
            },
        };
    }

    // After public pictures.

    /// <summary>The Color Picker with rounded controls. It can be resized, and the field takes
    /// all the room there is, while the bar keeps its width, 21 pixels, and its distance,
    /// 15. There is a line around both, the marks touch the bar, and under the field, there
    /// are two rows of colors.</summary>
    public static MadeUpDialog NewerColorPicker(int across, int high, int plane, double value = 1)
    {
        int bar = 21 + across + 15, x = bar + 39;
        string controls = "Static " + (x + 14) + " 32 30 14; Static " + (x + 8) + " 112 44 14; ComboBox " + (x + 102) + " 154 112 24;" +
                          "Static " + (x + 134) + " 310 8 14; Edit " + (x + 152) + " 306 58 18;";
        for (int i = 0; i < 4; i++) controls += "Button " + (x + 102) + " " + (19 + 32 * i) + " 112 24; Edit " + (x + 168) + " " + (190 + 28 * i) + " 42 18;";
        for (int i = 0; i < 6; i++) controls += "Button " + x + " " + (160 + 28 * i) + " 30 14; Edit " + (x + 40) + " " + (158 + 28 * i) + " 40 18;";
        return new MadeUpDialog("the newer Color Picker, field " + across + "x" + high + " (" + plane + ")", x + 230, high + 100, true, controls)
        {
            Drawn = (p, theme, k) =>
            {
                Func<double, int> s = v => (int)Math.Round(v * k);
                int line = Picture.Gray(theme < 128 ? theme + 33 : theme - 40), ink = Picture.Gray(theme < 128 ? 214 : 40), y = s(25);
                p.Put(Picture.ColorField(s(across), s(high), plane, value), s(21), y);
                p.Put(plane == 4 ? Picture.LightnessStrip(s(21), s(high)) : Picture.HueStrip(s(21), s(high)), s(bar), y);
                p.Outline(s(21), y, s(across), s(high), line);
                p.Outline(s(bar), y, s(21), s(high), line);
                for (int i = 0; i < s(6); i++)
                    foreach (int up in new[] { -i, i })
                    {
                        p.Fill(s(bar) - 1 - i, y + s(high) * 2 / 5 + up, 1, s(2), ink);
                        p.Fill(s(bar) + s(21) + i, y + s(high) * 2 / 5 + up, 1, s(2), ink);
                    }
                p.Fill(s(x), s(49), s(59), s(30), 0xD84030);
                p.Fill(s(x), s(79), s(59), s(29), 0xFFFFFF);
                for (int i = 0; i < 2 * (across / 18); i++)
                    p.Fill(s(21 + 18 * (i / 2)), y + s(high + 17 + 20 * (i % 2)), s(16), s(16), i * 6700417 & 0xFFFFFF);
            },
        };
    }

    // Invented.

    /// <summary>A column of flat colors with their names on them, one of them white,
    /// and under it a wide gradient.</summary>
    public static MadeUpDialog Swatches()
    {
        return new MadeUpDialog("a list of colors and a gradient", 420, 400, false,
            "Static 10 8 160 14; ComboBox 10 26 240 23; Button 310 10 100 26; Button 310 44 100 26; Static 300 200 60 14;" +
            "Static 300 220 60 14; Edit 300 240 60 15")
        {
            Drawn = (p, theme, k) =>
            {
                var any = new Random(4);
                int[] colors = { 0xF4C8D0, 0xE88098, 0xFFFFFF, 0xD83058, 0xA8D8F0, 0x40A8E0, 0xF8E060 };
                for (int i = 0; i < colors.Length; i++)
                {
                    p.Fill((int)(10 * k), (int)((60 + 36 * i) * k), (int)(130 * k), (int)(36 * k) + 1, colors[i]);
                    p.Text((int)(16 * k), (int)((70 + 36 * i) * k), (int)(90 * k), (int)(14 * k), 0, any);
                }
                for (int x = 0; x < (int)(390 * k); x++)
                    p.Fill((int)(10 * k) + x, (int)(330 * k), 1, (int)(56 * k), Picture.Gray((int)(255 * x / (390 * k))));
            },
        };
    }

    /// <summary>The colors of an indexed picture, 16 by 16 of them, to click on: all
    /// grays, or all of a kind. With a line between them, or without.</summary>
    public static MadeUpDialog ColorTable(bool gray, bool line)
    {
        return new MadeUpDialog("a table of " + (gray ? "grays" : "colors") + (line ? " with lines" : ""), 400, 330, false,
            "Static 14 14 40 14; ComboBox 60 11 130 23; Button 300 12 80 26; Button 300 46 80 26; Button 300 80 80 26; Button 300 180 80 18")
        {
            Drawn = (p, theme, k) =>
            {
                int side = (int)(15 * k), x0 = (int)(14 * k), y0 = (int)(48 * k);
                for (int i = 0; i < 256; i++)
                    p.Fill(x0 + i % 16 * side, y0 + i / 16 * side, side, side,
                           gray ? Picture.Gray(i) : (i * 7 & 255) << 16 | (i * 3 & 255) << 8 | (255 - i));
                for (int i = 0; line && i <= 16; i++)
                {
                    p.Fill(x0 + i * side, y0, 1, 16 * side, Picture.Gray(Math.Max(0, theme - 45)));
                    p.Fill(x0, y0 + i * side, 16 * side, 1, Picture.Gray(Math.Max(0, theme - 45)));
                }
            },
        };
    }

    /// <summary>A book of inks: grays, with their names on them.</summary>
    public static MadeUpDialog Inks()
    {
        return new MadeUpDialog("a book of inks", 420, 340, false,
            "Static 14 14 40 14; ComboBox 60 11 240 23; Button 330 12 80 26; Button 330 46 80 26; Button 330 80 80 26; Static 250 200 100 14")
        {
            Drawn = (p, theme, k) =>
            {
                var any = new Random(12);
                for (int i = 0; i < 9; i++)
                {
                    int y = (int)((44 + 30 * i) * k), h = (int)((74 + 30 * i) * k) - y;
                    p.Fill((int)(14 * k), y, (int)(170 * k), h, Picture.Gray(235 - 24 * i));
                    p.Outline((int)(14 * k), y, (int)(170 * k), h, Picture.Gray(20));
                    p.Text((int)(24 * k), y + (int)(6 * k), (int)(60 * k), (int)(16 * k), Picture.Gray(i < 5 ? 0 : 255), any);
                }
            },
        };
    }

    /// <summary>A few pale yellows, which are as light as paper.</summary>
    public static MadeUpDialog PaleColors()
    {
        return new MadeUpDialog("a list of pale colors", 420, 300, false,
            "Static 10 8 160 14; ComboBox 10 26 240 23; Button 310 10 100 26; Button 310 44 100 26; Static 300 200 60 14")
        {
            Drawn = (p, theme, k) =>
            {
                int[] colors = { 0xFFFAB4, 0xFFF08C, 0xFFFFC8, 0xE0A040, 0xFFF6A0 };
                for (int i = 0; i < colors.Length; i++)
                    p.Fill((int)(10 * k), (int)((60 + 44 * i) * k), (int)(130 * k), (int)(44 * k) + 1, colors[i]);
            },
        };
    }

    /// <summary>With so few lines in it that it has no scroll bar.</summary>
    public static MadeUpDialog ShortList(int rows)
    {
        return new MadeUpDialog(rows == 0 ? "an empty list" : "a list with " + Wording.Count(rows, "line", "lines"), 460, 350, false,
            "Static 14 14 120 14; Button 370 12 78 26; Button 370 46 78 26; Button 370 100 78 26; Static 14 312 200 14")
        {
            Drawn = (p, theme, k) =>
            {
                p.Fill((int)(14 * k), (int)(36 * k), (int)(300 * k), (int)(260 * k), Picture.Gray(theme < 128 ? theme - 12 : 255));
                p.Outline((int)(14 * k), (int)(36 * k), (int)(300 * k), (int)(260 * k), Picture.Gray(theme < 128 ? theme + 28 : theme - 50));
                var any = new Random(14);
                for (int i = 0; i < rows; i++)
                    p.Text((int)(22 * k), (int)((40 + 21 * i) * k), (int)((230 + any.Next(50)) * k), (int)(14 * k),
                           Picture.Gray(theme < 128 ? 214 : 30), any);
            },
        };
    }

    /// <summary>Two bars with all hues, one above the other, and the marks of a range
    /// between them.</summary>
    public static MadeUpDialog HueBars()
    {
        return new MadeUpDialog("two bars with all hues", 430, 370, false,
            "Static 12 14 50 14; ComboBox 65 11 200 23; ComboBox 28 50 110 23; Static 28 88 70 14; Edit 250 88 40 15; Static 28 136 70 14;" +
            "Edit 250 136 40 15; Button 340 12 78 26; Button 340 46 78 26; Button 340 340 78 18")
        {
            Drawn = (p, theme, k) =>
            {
                foreach (int y in new[] { 280, 310 })
                    p.Put(Picture.HueBar((int)(300 * k), (int)(18 * k)), (int)(28 * k), (int)(y * k));
                p.Fill((int)(150 * k), (int)(298 * k), (int)(30 * k), (int)(12 * k) + 1, Picture.Gray(150));
            },
        };
    }

    /// <summary>With a preview so large that a part of what it shows is as large as one
    /// elsewhere.</summary>
    public static MadeUpDialog LargePreview()
    {
        return new MadeUpDialog("a dialog with a large preview", 960, 560, true,
            "Static 650 14 60 14; ComboBox 720 11 200 23; Static 650 60 60 14; Edit 720 60 50 15; Static 650 92 60 14; Edit 720 92 50 15;" +
            "Button 650 200 90 18; Button 760 520 90 26; Button 860 520 90 26") { Preview = Rect(10, 10, 620, 540) };
    }

    /// <summary>With the preview and some of the controls on a panel of another
    /// shade.</summary>
    public static MadeUpDialog OnAPanel()
    {
        string more = "";
        for (int i = 0; i < 6; i++) more += "Button 460 " + (10 + 34 * i) + " 110 26; Static 460 " + (230 + 24 * i) + " 100 14;";
        return new MadeUpDialog("a preview on a panel", 590, 400, false,
            "Static 260 30 60 14; Edit 330 30 50 15; Static 260 62 60 14; Edit 330 62 50 15; Static 260 94 60 14; ComboBox 330 90 100 23;" +
            "Static 260 126 60 14; Edit 330 126 50 15; " + more)
        {
            Preview = Rect(26, 26, 210, 240),
            Drawn = (p, theme, k) => p.Fill((int)(12 * k), (int)(12 * k), (int)(430 * k), (int)(370 * k),
                                            Picture.Gray(theme < 128 ? theme + 12 : theme - 14)),
        };
    }

    /// <summary>Hardly anything but numbers to fill in, each with a border around it that
    /// the application has drawn.</summary>
    public static MadeUpDialog Numbers()
    {
        string fields = "";
        for (int i = 0; i < 25; i++) fields += "Edit " + (250 + 50 * (i % 5)) + " " + (20 + 32 * (i / 5)) + " 34 15;";
        return new MadeUpDialog("a dialog full of numbers", 600, 250, false, fields + "Button 510 20 80 26; Button 510 54 80 26")
        { Preview = Rect(10, 10, 210, 220) };
    }

    /// <summary>Small pictures to choose from, without a gap between them, and a
    /// scroll bar.</summary>
    public static MadeUpDialog Thumbnails()
    {
        return new MadeUpDialog("a list of thumbnails", 460, 330, false,
            "Static 10 8 160 14; ScrollBar 302 30 16 280; Button 350 10 100 26; Button 350 44 100 26; Static 340 200 60 14; Edit 340 220 60 15")
        {
            Drawn = (p, theme, k) =>
            {
                int side = (int)(73 * k);
                Picture small = Picture.Photo(side, side);
                for (int i = 0; i < 12; i++) p.Put(small, (int)(10 * k) + i % 4 * side, (int)(30 * k) + i / 4 * side);
            },
        };
    }

    /// <summary>A light card with controls on it.</summary>
    public static MadeUpDialog Card()
    {
        return new MadeUpDialog("a light card with controls on it", 420, 260, false,
            "Static 10 8 160 14; Static 40 60 90 14; Edit 150 60 90 15; Static 40 90 90 14; ComboBox 150 86 90 23; Button 40 130 150 14;" +
            "Button 310 10 100 26; Button 310 44 100 26; Static 310 200 60 14; Edit 310 220 60 15; Static 10 240 200 14; Button 310 90 90 18")
        {
            Drawn = (p, theme, k) => p.Fill((int)(20 * k), (int)(40 * k), (int)(260 * k), (int)(180 * k), Picture.Gray(theme < 128 ? 205 : 255)),
        };
    }

    public static MadeUpDialog Curves(Histogram of = Histogram.OfAPhoto) { return WithGraph("Curves", 300, 300, true, of); }
    public static MadeUpDialog Levels(Histogram of = Histogram.OfAPhoto) { return WithGraph("Levels", 256, 100, false, of); }
    public static MadeUpDialog Threshold(Histogram of) { return WithGraph("Threshold", 300, 130, false, of); }

    private static MadeUpDialog WithGraph(string name, int w, int h, bool curve, Histogram of)
    {
        name += of == Histogram.WithGaps ? ", a histogram with gaps" : of == Histogram.OfAPage ? ", the histogram of a page" :
                of == Histogram.OfNothing ? ", an empty histogram" : "";
        return new MadeUpDialog(name, w + 170, h + 120, false,
            "Static 10 12 50 14; ComboBox 66 9 150 23; Static 10 42 50 14; ComboBox 66 39 150 23;" +
            "Static 40 " + (h + 88) + " 40 14; Edit 84 " + (h + 88) + " 34 15; Static 150 " + (h + 88) + " 40 14;" +
            "Button " + (w + 60) + " 10 100 26; Button " + (w + 60) + " 44 100 26; Button " + (w + 60) + " 78 100 26;" +
            "Button " + (w + 60) + " 120 78 18")
        {
            Drawn = (p, theme, k) =>
            {
                bool dark = theme < 128;
                p.Put(Picture.Graph((int)(w * k), (int)(h * k), curve, of, Picture.Gray(dark ? theme - 12 : 255),
                                    Picture.Gray(dark ? 190 : 90), Picture.Gray(dark ? theme + 22 : 205),
                                    Picture.Gray(dark ? 225 : 20)), (int)(20 * k), (int)(76 * k));
            },
        };
    }

    /// <summary>Curves in Photoshop 2026, as recorded, but for the grid, the curve, and what the
    /// histogram is of. The bars with all tones beside the graph and under it do not change with
    /// the color of the interface.</summary>
    public static MadeUpDialog CurvesOf2026(Histogram of, int grid, bool bent)
    {
        return new MadeUpDialog("Curves of 2026" + Named(of) + ", " + grid + " by " + grid + " cells, a " + (bent ? "bent" : "straight") + " curve", 671, 415, false,
            "Static 10 20 43 14; ComboBox 58 17 290 17; Static 31 51 52 14; ComboBox 87 48 134 23; Static 20 299 47 14; Static 20 317 60 14; Static 94 353 38 14;" +
            "Static 94 373 60 14; Button 270 371 112 18; Button 418 32 114 18; Button 418 65 121 18; Button 418 209 130 18; Button 418 236 91 18; Button 418 262 80 18;" +
            "Button 418 289 127 18; Button 574 16 87 26; Button 574 50 87 26; Button 574 91 87 26; Button 574 133 87 26; Button 574 167 87 26; Button 574 209 87 18")
        {
            Drawn = (p, theme, k) =>
            {
                Func<int, int> s = v => (int)Math.Round(v * k);
                p.Fill(s(95), s(78), s(352) - s(95), s(336) - s(78), Picture.Gray(theme < 128 ? theme - 35 : 0x8F));      // its outline
                p.Put(Picture.CurveOf2026(s(351) - s(96), s(335) - s(79), theme, of, grid, bent), s(96), s(79));
                p.Put(Picture.Tones(s(92) - s(89), s(335) - s(78), true), s(89), s(78));
                p.Put(Picture.Tones(s(351) - s(95), s(339) - s(336), false), s(95), s(336));
            },
        };
    }

    /// <summary>Levels in Photoshop 2026, as recorded, but for what the histogram is of.</summary>
    public static MadeUpDialog LevelsOf2026(Histogram of)
    {
        return new MadeUpDialog("Levels of 2026" + Named(of), 415, 349, false,
            "Static 10 14 43 14; ComboBox 61 11 207 17; Static 31 55 52 14; ComboBox 87 52 160 23; Static 20 82 76 14; Edit 65 223 38 15; Edit 155 223 38 15;" +
            "Edit 244 223 38 15; Static 20 257 84 14; Edit 65 310 38 15; Edit 244 310 38 15; Button 315 10 90 26; Button 315 44 90 26; Button 315 85 90 26;" +
            "Button 315 127 90 26; Button 315 209 90 18")
        {
            Drawn = (p, theme, k) =>
            {
                Histogram2026(p, theme, k, of, 24, 101, 258, 102);
                p.Put(Picture.Tones((int)(258 * k), (int)(13 * k), false), (int)(24 * k), (int)(276 * k));
            },
        };
    }

    /// <summary>And Threshold.</summary>
    public static MadeUpDialog ThresholdOf2026(Histogram of)
    {
        return new MadeUpDialog("Threshold of 2026" + Named(of), 378, 167, false, "Static 64 14 103 14; Edit 175 14 42 15; Button 290 10 78 26; Button 290 44 78 26; Button 290 85 78 18")
        { Drawn = (p, theme, k) => Histogram2026(p, theme, k, of, 14, 41, 257, 102) };
    }

    private static void Histogram2026(Picture p, int theme, double k, Histogram of, int x, int y, int w, int h)
    {
        int x0 = (int)Math.Round(x * k), y0 = (int)Math.Round(y * k), wide = (int)Math.Round(w * k), high = (int)Math.Round(h * k);
        int one = k > 1 ? (int)(2 * k) : 1;                            // the outline, as when the whole dialog is enlarged
        p.Fill(x0, y0, wide, high, Picture.Gray(theme < 128 ? theme - 17 : theme - 40));
        p.Put(Picture.HistogramOf2026(wide - 2 * one, high - 2 * one, of, theme < 128 ? theme - 14 : theme == 184 ? 0xD1 : 0xFC, theme < 128 ? 0xD1 : 0x40), x0 + one, y0 + one);
    }

    private static string Named(Histogram of)
    {
        return of == Histogram.WithGaps ? ", a histogram with gaps" : of == Histogram.OfAPage ? ", the histogram of a page" :
               of == Histogram.OfNothing ? ", an empty histogram" : ", the histogram of a photo";
    }

    /// <summary>With the field of three by three arrows that says where the picture
    /// stays.</summary>
    public static MadeUpDialog CanvasSize()
    {
        return new MadeUpDialog("Canvas Size", 380, 320, false,
            "Static 20 20 120 14; Static 40 44 50 14; Static 40 64 50 14; Static 20 100 120 14; Static 40 126 50 14;" +
            "Edit 100 126 60 15; ComboBox 170 122 90 23; Static 40 154 50 14; Edit 100 154 60 15; ComboBox 170 150 90 23;" +
            "Button 100 180 80 18; Static 40 214 50 14; Static 20 292 150 14; ComboBox 176 288 110 23;" +
            "Button 290 10 80 26; Button 290 44 80 26")
        {
            Drawn = (p, theme, k) =>
            {
                bool dark = theme < 128;
                int cell = (int)(28 * k), x0 = (int)(100 * k), y0 = (int)(204 * k);
                for (int i = 0; i < 9; i++)
                {
                    int x = x0 + i % 3 * cell, y = y0 + i / 3 * cell;
                    p.Fill(x, y, cell, cell, Picture.Gray(dark ? theme + 25 : 253));
                    p.Outline(x, y, cell, cell, Picture.Gray(dark ? theme - 20 : 150));
                    if (i == 4) p.Fill(x + cell / 4, y + cell / 4, cell / 2, cell / 2, Picture.Gray(dark ? 230 : 40));
                    else p.Fill(x + cell / 4, y + cell / 2 - 1, cell / 2, Math.Max(2, cell / 9), Picture.Gray(dark ? 214 : 60));
                }
            },
        };
    }

    /// <summary>Two outlined groups of controls.</summary>
    public static MadeUpDialog Groups()
    {
        return new MadeUpDialog("groups of controls", 420, 300, false,
            "Static 24 6 60 14; Button 30 34 150 14; Button 30 56 150 14; Button 30 78 150 14; Static 24 126 70 14;" +
            "Static 30 156 60 14; Edit 100 156 60 15; Static 30 184 60 14; ComboBox 100 180 120 23; Button 310 10 100 26;" +
            "Button 310 44 100 26")
        {
            Drawn = (p, theme, k) =>
            {
                int line = Picture.Gray(theme < 128 ? theme + 30 : theme - 40);
                p.Outline((int)(12 * k), (int)(13 * k), (int)(280 * k), (int)(94 * k), line);
                p.Outline((int)(12 * k), (int)(133 * k), (int)(280 * k), (int)(94 * k), line);
            },
        };
    }

    public static MadeUpDialog OnlyControls()
    {
        return new MadeUpDialog("nothing but controls", 199, 80, false,
            "Static 10 32 71 14; Edit 88 32 22 15; Button 128 10 61 26; Button 128 44 61 26");
    }

    /// <summary>With a window where others have their preview, of which nobody knows whether it
    /// is painted.</summary>
    public static MadeUpDialog WithAWindow()
    {
        return new MadeUpDialog("a dialog with a window of its own", 321, 311, false,
            "Liquify_D3D12Window 10 10 208 208; Static 79 226 70 14; Static 10 256 53 14; Edit 70 256 50 15; Static 131 256 35 14;" +
            "Button 233 10 78 26; Button 233 44 78 26; Button 233 78 78 18");
    }

    /// <summary>Save for Web, with a frame around the picture and a table of the colors in it.
    /// Only the text fields are windows, and the picture is dimmed with its frame.</summary>
    /// <param name="table">The colors, 256 at most.</param>
    public static MadeUpDialog SaveForWeb(int w = 1119, int h = 842, IList<int> table = null)
    {
        Func<string, int, int, int, int, string> at = (cls, x, y, wide, high) => cls + " " + x + " " + y + " " + wide + " " + high + ";";
        return new MadeUpDialog("Save for Web", w, h, true,
            at("Edit", w - 139, 661, 120, 16) + at("Edit", w - 303, 693, 58, 16) + at("Edit", w - 303, 661, 58, 16) + at("Edit", w - 101, 239, 53, 16) +
            at("Edit", w - 101, 207, 53, 16) + at("Edit", w - 101, 175, 53, 16) + at("Edit", w - 101, 111, 53, 16) + at("Edit", w - 101, 79, 55, 16) +
            at("Edit", 57, h - 64, 46, 16))
        {
            Class = StandardDialog, Preview = Rect(51, 45, w - 395, h - 180),
            Drawn = (p, theme, k) =>
            {
                Func<int, int> s = v => (int)Math.Round(v * k);
                var any = new Random(8);
                int ink = Picture.Gray(theme < 128 ? 214 : 30), field = Picture.Gray(theme < 128 ? theme - 9 : 255);
                p.Fill(s(49), s(43), s(w - 391), s(h - 121), 0x0F64D2);                                   // the frame is around the lines under the picture as well
                p.Fill(s(49) + 1, s(43) + 1, s(w - 391) - 2, s(h - 121) - 2, Picture.Gray(theme < 128 ? theme - 12 : theme - 40));
                p.Fill(s(49) + 2, s(43) + 2, s(w - 391) - 4, s(h - 121) - 4, Picture.Gray(theme));
                for (int i = 0; i < 2; i++) p.Text(s(56), s(h - 128 + 15 * i), s(40), s(12), ink, any);
                for (int i = 0; i < 4; i++) p.Text(s(58 + 60 * i), s(16), s(40), s(12), ink, any);
                for (int i = 0; i < 4; i++) p.Fill(s(14), s(18 + 26 * i), s(20), s(14), Picture.Gray(theme < 128 ? 190 : 60));
                for (int i = 0; i < 5; i++)
                {
                    p.Fill(s(w - 334), s(76 + 32 * i), s(150), s(22), field);
                    p.Text(s(w - 324), s(80 + 32 * i), s(90), s(14), ink, any);
                }
                p.Fill(s(w - 34), s(143), s(14), s(14), Picture.Gray(255));                                // the color behind transparent places
                if (table != null) p.Outline(s(w - 273), s(400), s(194), s(12 * ((table.Count + 15) / 16) + 2), Picture.Gray(theme < 128 ? theme + 39 : theme - 60));
                for (int i = 0; table != null && i < table.Count; i++)
                {
                    int x = s(w - 272) + s(12) * (i % 16), y = s(401) + s(12) * (i / 16);
                    if (y + s(11) >= p.H) continue;
                    p.Fill(x, y, s(12) - 1, s(12) - 1, table[i]);
                    if (i % 7 != 3) continue;                                                                // it is a web color, or locked
                    p.Fill(x + s(4), y + s(5), s(3), s(1), Picture.Gray(255));
                    p.Fill(x + s(5), y + s(4), s(1), s(3), Picture.Gray(255));
                }
                for (int i = 0; i < 3; i++) p.Outline(s(w - 312 + 108 * i), s(h - 37), s(100), s(24), ink);
            },
        };
    }

    /// <summary>Export As, whose picture is a page in the middle of a dark area with the zoom
    /// under it. The two tabs over it begin with a line that touches the area. At its right edge is
    /// a scroll bar that is no window.</summary>
    public static MadeUpDialog ExportAs(int w = 1200, int h = 860)
    {
        Func<int, int, int, string> edit = (x, y, wide) => "Edit " + x + " " + y + " " + wide + " 18;";
        return new MadeUpDialog("Export As", w, h, true, edit(w - 210, 194, 148) + edit(w - 210, 234, 148) + edit(w - 210, 274, 130) +
            edit(w - 210, 400, 148) + edit(w - 210, 440, 148) + edit(42, 82, 36) + edit(130, 82, 100))
        {
            Class = StandardDialog, Preview = Rect(320, 40, w - 640, h - 48),
            Drawn = (p, theme, k) =>
            {
                Func<int, int> s = v => (int)Math.Round(v * k);
                var any = new Random(6);
                int ink = Picture.Gray(theme < 128 ? 214 : 30), panel = Picture.Gray(theme < 128 ? theme - 4 : theme - 14),
                    field = Picture.Gray(theme < 128 ? theme - 8 : 255);
                foreach (int y in new[] { 24, 166, 372, 522, 624 }) p.Outline(s(w - 312), s(y), s(296), s(y == 166 ? 190 : y == 372 ? 134 : 86), panel);
                p.Outline(s(8), s(136), s(304), s(h - 144), panel);
                foreach (var c in new[] { Rect(w - 220, 189, 170, 29), Rect(w - 220, 229, 170, 29), Rect(w - 220, 269, 170, 29), Rect(w - 220, 395, 170, 29),
                                          Rect(w - 220, 435, 170, 29), Rect(32, 77, 74, 29), Rect(119, 77, 123, 29) })
                {
                    p.Fill(s(c.Left - 1), s(c.Top - 2), s(c.W + 2), s(c.H + 3), Picture.Gray(theme + 1));    // hardly to be seen, but another color
                    p.Fill(s(c.Left), s(c.Top), s(c.W), s(c.H), field);
                }
                for (int i = 0; i < 9; i++) p.Text(s(w - 280), s(50 + 66 * i), s(60), s(14), ink, any);
                p.Fill(s(9), s(185), s(302), s(64), Picture.Gray(theme < 128 ? theme + 20 : theme - 30));    // the file in the list
                p.Put(Picture.Manga(s(28), s(40)), s(53), s(197));
                p.Text(s(99), s(202), s(80), s(14), ink, any);
                p.Fill(s(320), s(38), s(w - 640), s(2), Picture.Gray(theme < 128 ? theme + 12 : theme - 12));
                p.Fill(s(w - 7), s(8), p.W - s(w - 7), s(h - 52), Picture.Gray(theme < 128 ? theme + 56 : theme - 40));
            },
        };
    }

    /// <summary>The same construction as the two above, but of a fixed size and smaller: Curves
    /// in Photoshop 2027. With a picture in it that a search would find, as it has not.</summary>
    public static MadeUpDialog CurvesOf2027()
    {
        return new MadeUpDialog("Curves", 704, 450, false, "Edit 78 385 60 16; Edit 288 385 60 16") { Class = StandardDialog, Preview = Rect(78, 97, 270, 270) };
    }

    /// <summary>The same construction again, large, and to be resized: New Document. Recorded are
    /// its size and that it has four fields. Here, they are in the details on the right. The
    /// templates on the left are a picture that a search would find.</summary>
    /// <param name="fields">Whether they are there yet.</param>
    public static MadeUpDialog NewDocument(int w = 1080, int h = 690, bool fields = true)
    {
        string x = "Edit " + (w - 280) + " ";
        return new MadeUpDialog("New Document" + (fields ? "" : " without its fields"), w, h, true,
            fields ? x + "92 240 24;" + x + "176 110 24;" + x + "236 110 24;" + x + "356 110 24" : "")
        { Class = StandardDialog, Preview = Rect(0, 46, w - 310, h - 46) };
    }

    /// <summary>With the picture in a window of its own, which is not painted, between the two
    /// scroll bars of the other large filters. It can be resized as the Filter Gallery
    /// can.</summary>
    public static MadeUpDialog Liquify(int w, int h)
    {
        Func<string, int, int, int, int, string> at = (cls, x, y, wide, high) => cls + " " + x + " " + y + " " + wide + " " + high + ";";
        return new MadeUpDialog("Liquify", w, h, true,
            at("ScrollBar", 276, h - 25, w - 706, 16) + at("ScrollBar", w - 430, 9, 16, h - 34) + at("Liquify_D3D12Window", 44, 9, w - 474, h - 34) +
            at("Edit", w - 287, 67, 62, 13) + at("Edit", w - 287, 102, 62, 13) + at("Edit", w - 102, 67, 62, 13) + at("Edit", w - 102, 102, 62, 13) +
            at("Button", w - 394, 138, 101, 16) + at("Button", w - 103, 138, 73, 16) + at("ComboBox", w - 272, 306, 244, 21) +
            at("Button", w - 312, h - 53, 100, 26) + at("Button", w - 202, h - 53, 100, 26))
        { Class = "PSFilter_WindowClass", Preview = Rect(44, 9, w - 474, h - 34) };
    }

    /// <summary>Smaller than Camera Raw is, and with a picture in it that a search would
    /// find.</summary>
    /// <param name="bars">With two scroll bars, as the Filter Gallery has them and Camera Raw
    /// has not.</param>
    public static MadeUpDialog CameraRaw(bool bars)
    {
        return new MadeUpDialog("Camera Raw" + (bars ? " with two scroll bars" : ""), 900, 500, true,
            "CRProxyPane 0 39 620 430; CRHistogram 650 40 240 122; ComboBox 700 238 144 22;" +
            (bars ? "ScrollBar 620 39 16 430; ScrollBar 200 469 420 16" : "")) { Class = "PSFilter_WindowClass", Preview = Rect(0, 39, 620, 430) };
    }

    // Of Illustrator, InDesign, and Acrobat. Recorded.

    /// <summary>A dialog of Illustrator or InDesign. All of it is drawn, but for the text fields: the
    /// buttons, the lists, which are white in a light interface, and a group around the
    /// preview.</summary>
    /// <param name="list">Where there is a list, or an empty rectangle.</param>
    public static MadeUpDialog Drawing(string name, int w, int h, string fields, Native.RECT preview, Native.RECT list = default(Native.RECT), bool resizable = false)
    {
        return new MadeUpDialog(name, w, h, resizable, fields)
        {
            Class = StandardDialog, Preview = preview, SystemMenu = false,
            Drawn = (p, theme, k) =>
            {
                Func<int, int> s = v => (int)Math.Round(v * k);
                var any = new Random(w);
                int ink = Picture.Gray(theme < 128 ? 214 : 30), line = Picture.Gray(theme < 128 ? theme - 11 : theme - 20);
                if (!list.IsEmpty)
                {
                    p.Fill(s(list.Left), s(list.Top), s(list.W), s(list.H), Picture.Gray(theme < 128 ? theme - 6 : 255));
                    p.Outline(s(list.Left), s(list.Top), s(list.W), s(list.H), line);
                    for (int i = 0; 8 + 21 * i < list.H - 20; i++) p.Text(s(list.Left + 6), s(list.Top + 5 + 21 * i), s(40 + any.Next(Math.Max(1, list.W - 60))), s(14), ink, any);
                }
                for (int i = 0; i < 2; i++)
                {
                    p.Outline(s(w - 212 + 102 * i), s(h - 41), s(92), s(26), Picture.Gray(theme < 128 ? 255 : 80));
                    p.Text(s(w - 190 + 102 * i), s(h - 35), s(40), s(14), ink, any);
                }
                if (preview.IsEmpty) return;
                Native.RECT r = Scaled(preview, k);                     // what is left of it without its picture
                p.Outline(r.Left, r.Top, r.W, r.H, line);
                p.Text(r.Left, Math.Max(1, r.Top - s(18)), s(50), s(14), ink, any);
            },
        };
    }

    public static MadeUpDialog FreeDistort() { return Drawing("Free Distort", 334, 310, "", Rect(15, 22, 304, 210)); }

    public static MadeUpDialog PhotoshopImport()
    { return Drawing("Photoshop Import Options", 369, 530, "Edit 139 72 202 123", Rect(26, 72, 98, 123)); }

    /// <summary>It can be resized, and its preview grows with it.</summary>
    public static MadeUpDialog MapArt(int w = 551, int h = 400)
    { return Drawing("Map Art", w, h, "Edit 330 13 84 16", Rect(11, 91, w - 21, h - 187), default(Native.RECT), true); }

    public static MadeUpDialog[] OfIllustrator()
    {
        return new[]
        {
            FreeDistort(), MapArt(), PhotoshopImport(),
            Drawing("Print", 682, 648, "Edit 395 536 101 16; Edit 568 506 73 16; Edit 585 475 60 16; Edit 395 506 73 16; Edit 445 444 59 16; Edit 356 444 59 16;" +
                    "Edit 446 279 73 16; Edit 315 279 73 16; Edit 426 190 137 16; Edit 315 159 46 16; Edit 63 513 109 16", Rect(15, 253, 204, 252), Rect(15, 100, 204, 140)),
            Drawing("Print, in a light interface", 680, 648, "Edit 393 536 101 16; Edit 315 279 73 16; Edit 315 159 46 16; Edit 63 513 109 16", Rect(15, 253, 204, 252), Rect(15, 100, 204, 140)),
            Drawing("Print, as wide as it was once", 824, 648, "Edit 395 536 101 16; Edit 315 279 73 16; Edit 315 159 46 16; Edit 63 513 109 16", Rect(15, 253, 204, 252), Rect(15, 100, 204, 140)),
            Drawing("PDF Import Options", 329, 508, "Edit 95 271 84 16; Edit 131 186 67 16", Rect(88, 21, 152, 152), Rect(15, 340, 299, 110)),
            Drawing("Graph Design", 343, 371, "", Rect(225, 193, 103, 100), Rect(15, 40, 196, 253)),
            Calligraphic(),
            Drawing("Art Brush Options", 607, 613, "Edit 56 23 535 16; Edit 350 54 42 16; Edit 548 54 42 16; Edit 78 200 95 16; Edit 232 200 95 16", Rect(15, 256, 289, 279)),
            Drawing("Bristle Brush Options", 396, 524, "Edit 326 412 45 16; Edit 326 369 45 16; Edit 326 326 45 16; Edit 326 283 45 16; Edit 326 240 45 16;" +
                    "Edit 326 210 45 16; Edit 57 24 322 16", Rect(41, 116, 320, 70)),
            Drawing("Pattern Brush Options", 637, 596, "Edit 570 82 39 16; Edit 372 82 39 16; Edit 77 114 53 16; Edit 78 52 531 16", Rect(15, 253, 334, 265)),
            Drawing("Scatter Brush Options", 622, 486, "Edit 549 175 45 16; Edit 345 175 45 16; Edit 549 144 45 16; Edit 345 144 45 16; Edit 549 113 45 16;" +
                    "Edit 345 113 45 16; Edit 549 82 45 16; Edit 345 82 45 16; Edit 87 52 507 16", Rect(420, 264, 130, 130)),
        };
    }

    /// <summary>It has two white boxes side by side: its strokes, and its tip.</summary>
    public static MadeUpDialog Calligraphic()
    {
        MadeUpDialog d = Drawing("Calligraphic Brush Options", 536, 372, "Edit 444 276 54 16; Edit 213 276 46 16; Edit 444 233 54 16; Edit 213 233 46 16; Edit 444 190 54 16;" +
                                 "Edit 213 190 46 16; Edit 84 25 434 16", Rect(209, 93, 200, 72));
        d.Also = Rect(127, 92, 72, 72);
        return d;
    }

    /// <summary>The page "Preview" of Print Booklet, or the first one, which has eight text fields.
    /// Both have the same size.</summary>
    public static MadeUpDialog Booklet(bool preview = true)
    {
        MadeUpDialog d = Drawing("Print Booklet", 753, 562, preview ? "" : "Edit 670 365 50 16; Edit 670 339 50 16; Edit 423 365 50 16; Edit 423 339 50 16; Edit 649 215 50 16;" +
                                 "Edit 423 241 50 16; Edit 423 215 50 16; Edit 358 128 115 16", Rect(180, 52, 558, 330), Rect(14, 14, 152, 486));
        if (preview) d.Bar = 270;
        return d;
    }

    /// <summary>Its last page has no text field, either. In the place of the preview are a few words
    /// and a line around them, which ends 50 pixels higher.</summary>
    public static MadeUpDialog BookletSummary()
    {
        MadeUpDialog d = Drawing("Print Booklet, its last page", 753, 562, "", default(Native.RECT), Rect(14, 14, 152, 486));
        Action<Picture, int, double> rest = d.Drawn;
        d.Drawn = (p, theme, k) =>
        {
            rest(p, theme, k);
            var any = new Random(9);
            foreach (Native.RECT group in new[] { Scaled(Rect(180, 52, 558, 280), k), Scaled(Rect(180, 358, 558, 80), k) })
                p.Outline(group.Left, group.Top, group.W, group.H, Picture.Gray(theme < 128 ? theme - 11 : theme - 20));
            for (int i = 0; i < 12; i++) p.Text((int)(190 * k), (int)((64 + 20 * i) * k), (int)((160 + any.Next(90)) * k), (int)(14 * k), Picture.Gray(theme < 128 ? 214 : 30), any);
        };
        return d;
    }

    /// <summary>Its preview is beside a text field that is as large, and as white.</summary>
    public static MadeUpDialog InsertMathML() { return Drawing("Insert MathML", 721, 466, "Edit 18 42 314 343", Rect(385, 41, 320, 345)); }

    public static MadeUpDialog PlacePdf()
    { return Drawing("Place PDF", 622, 361, "Edit 305 116 74 16; Edit 68 205 79 16", Rect(25, 52, 165, 145)); }

    public static MadeUpDialog[] OfInDesign()
    {
        return new[]
        {
            Drawing("Print", 568, 579, "Edit 263 143 50 16", Rect(15, 311, 140, 170), Rect(14, 102, 142, 200)), Booklet(), PlacePdf(),
            Drawing("Place InDesign Document", 652, 369, "Edit 316 121 94 16; Edit 69 195 74 16", Rect(28, 46, 155, 140)),
            Drawing("Image Import Options", 621, 455, "", Rect(15, 40, 130, 130), Rect(180, 60, 398, 120)), InsertMathML(),
        };
    }

    /// <summary>The same dialog in another language, where its texts take more room: wider, and the
    /// preview is moved to the right.</summary>
    public MadeUpDialog InAnotherLanguage(int wider, int moved)
    {
        string fields = "";
        foreach (var c in Controls) if (c.Class == "Edit") fields += "Edit " + (c.Rect.Left + moved) + " " + c.Rect.Top + " " + c.Rect.W + " " + c.Rect.H + ";";
        MadeUpDialog d = Drawing(Name, W + wider, H, fields, Rect(Preview.Left + moved, Preview.Top, Preview.W, Preview.H));
        d.Bar = Bar;
        if (!Also.IsEmpty) d.Also = Rect(Also.Left + moved, Also.Top, Also.W, Also.H);
        return d;
    }

    /// <summary>Dialogs that have the size of Place PDF and Free Distort by chance, with something
    /// else in the place of the preview: a list, text fields, a field of colors, and nothing but a
    /// few words.</summary>
    public static MadeUpDialog[] OfAKnownSizeByChance()
    {
        MadeUpDialog list = Drawing("a list", 622, 361, "Edit 305 116 74 16; Edit 460 205 79 16", default(Native.RECT), Rect(15, 30, 250, 250)),
                     fields = Drawing("text fields", 622, 361, "Edit 40 70 120 16; Edit 40 110 120 16; Edit 40 150 120 16", default(Native.RECT)),
                     colors = Drawing("a field of colors", 334, 310, "", default(Native.RECT)), words = Drawing("a few words", 334, 310, "", default(Native.RECT));
        Action<Picture, int, double> plain = colors.Drawn;
        colors.Drawn = (p, theme, k) =>
        {
            plain(p, theme, k);
            p.Put(Picture.ColorField((int)(190 * k), (int)(200 * k), 0), (int)(20 * k), (int)(30 * k));
            p.Put(Picture.HueStrip((int)(19 * k), (int)(200 * k)), (int)(222 * k), (int)(30 * k));
        };
        words.Drawn = (p, theme, k) =>
        {
            plain(p, theme, k);
            var any = new Random(5);
            for (int i = 0; i < 6; i++) p.Text((int)(30 * k), (int)((40 + 30 * i) * k), (int)(180 * k), (int)(14 * k), Picture.Gray(theme < 128 ? 214 : 30), any);
        };
        return new[] { list, fields, colors, words };
    }

    /// <summary>A dialog of InDesign with no preview, but with a list of lines, which is light in every
    /// interface, on a gray ground. A search takes it for a picture.</summary>
    public static MadeUpDialog StrokeStyles()
    {
        MadeUpDialog d = Drawing("Stroke Styles", 420, 369, "", default(Native.RECT));
        Action<Picture, int, double> rest = d.Drawn;
        d.Drawn = (p, theme, k) =>
        {
            rest(p, theme, k);
            Func<int, int> s = v => (int)Math.Round(v * k);
            var any = new Random(3);
            p.Fill(s(14), s(35), s(277), s(310), Picture.Gray(184));
            p.Fill(s(14), s(35), s(277), s(155), Picture.Gray(theme < 128 ? 227 : 255));
            for (int i = 0; i < 7; i++)
            {
                for (int j = 0; j < 5; j++) p.Fill(s(20), s(39 + 22 * i + 4 * j), s(100), s(1), 0);
                p.Text(s(126), s(38 + 22 * i), s(120 + any.Next(30)), s(17), 0, any);
            }
        };
        return d;
    }

    /// <summary>The dialogs of Acrobat. Each element is a window, and the previews are statics
    /// without a style. A label has one, and so has everything else.</summary>
    public static MadeUpDialog[] OfAcrobat()
    {
        const string more = ";Static 60 14 90 15; Edit 60 34 60 15; Button 20 60 90 18; ComboBox 20 90 90 23; Static 20 130 16 16 plain";
        return new[]
        {
            Windows("Set Page Boxes", 684, 654, "Static 354 61 300 300 plain" + more), Windows("Add Header and Footer", 881, 681, "Static 30 400 821 105 plain; Static 30 515 821 105 plain" + more),
            Windows("Add Watermark", 912, 630, "Static 482 110 400 459 plain" + more), Windows("Add Background", 831, 502, "Static 501 111 300 330 plain" + more),
            Windows("Flattener Preview", 907, 732, "Static 372 17 520 533 plain" + more), Windows("Print", 754, 514, "Static 463 103 248 306 plain" + more),
        };
    }

    private static MadeUpDialog Windows(string name, int w, int h, string controls)
    { return new MadeUpDialog(name, w, h, false, controls) { Class = StandardDialog, Pane = "GroupBox" }; }

    public static MadeUpDialog Progress()
    {
        return new MadeUpDialog("a progress window", 380, 92, false, "Static 20 14 220 14; Button 290 56 70 26")
        {
            Drawn = (p, theme, k) =>
            {
                p.Fill((int)(20 * k), (int)(38 * k), (int)(340 * k), (int)(10 * k), Picture.Gray(theme < 128 ? theme - 20 : theme - 60));
                p.Fill((int)(20 * k), (int)(38 * k), (int)(130 * k), (int)(10 * k), 0x3C8CF0);
            },
        };
    }

    // ------------------------------------------------------------ painting

    public List<DialogControl> ControlsAt(double k)
    {
        var list = new List<DialogControl>();
        foreach (var c in Controls)
            list.Add(new DialogControl { Rect = Scaled(c.Rect, k), Class = c.Class, LeftOut = c.LeftOut, Style = 0x50000000 | c.Style });
        return list;
    }

    /// <summary>The client area of the dialog, with a picture in its preview.</summary>
    public Picture Paint(int theme, double k, Picture preview)
    {
        var any = new Random(1);
        bool dark = theme < 128;
        int ink = Picture.Gray(dark ? 214 : 30), field = Picture.Gray(dark ? theme - 14 : 255),
            line = Picture.Gray(dark ? theme + 28 : theme - 50);
        var p = new Picture((int)Math.Round(W * k), (int)Math.Round(H * k), Picture.Gray(theme));
        Drawn(p, theme, k);
        if (Bar > 0)
        {
            Native.RECT bar = Scaled(Rect(Preview.Right - Bar, Preview.Bottom, Bar, 13), k);
            p.Fill(bar.Left, bar.Top, bar.W, bar.H, Picture.Gray(dark ? theme - 8 : theme + 11));
            p.Fill(bar.Left + bar.H, bar.Top + 2, 2 * bar.H, bar.H - 4, Picture.Gray(dark ? theme + 19 : theme - 30));
        }
        if (preview != null) p.Put(preview, Scaled(Preview, k).Left, Scaled(Preview, k).Top);
        if (!Also.IsEmpty)
        {
            Native.RECT tip = Scaled(Also, k);
            p.Fill(tip.Left, tip.Top, tip.W, tip.H, 0xFFFFFF);
            p.Ellipse((tip.Left + tip.Right) / 2.0, (tip.Top + tip.Bottom) / 2.0, tip.W / 3.0, tip.H / 5.0, 1.5 * k, 0);
        }
        foreach (var c in Controls)
        {
            Native.RECT r = Scaled(c.Rect, k);
            if (r.IsEmpty || c.LeftOut) continue;
            if (c.Class != "Static")
            {
                // The application draws the border of a text field around it.
                int out1 = c.Class == "Edit" ? (int)(3 * k) : 0;
                p.Fill(r.Left - out1, r.Top - out1, r.W + 2 * out1, r.H + 2 * out1, field);
                p.Outline(r.Left - out1, r.Top - out1, r.W + 2 * out1, r.H + 2 * out1, line);
            }
            if (c.Class == "ScrollBar") p.Fill(r.Left + 3, r.Top + r.H / 8, r.W - 6, r.H / 3, line);
            else p.Text(r.Left + 4, r.Top, Math.Max(6, r.W - 12), r.H, ink, any);
        }
        return p;
    }
}

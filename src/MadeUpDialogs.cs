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
//  The size and the controls of Image Size, of a blur dialog, and of Layer Style
//  are those of Photoshop 2027 at 100 % scaling, recorded from outside: window
//  classes and rectangles, and nothing else. The other dialogs are invented after
//  what they look like. Everything that is painted is invented, too, the pictures
//  in the previews included: it is drawn here, pixel by pixel, into an array.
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
    public Native.RECT Rect;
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
    public static Picture Blurred(int w, int h) { return Clouds(w, h, new[] { 110, 70 }, 1, 0); }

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
    /// upward.</summary>
    public static Picture ColorField(int w, int h, int plane)
    {
        var p = new Picture(w, h, 0);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                double across = (double)x / (w - 1), up = 1 - (double)y / (h - 1);
                p.Px[y * w + x] = plane == 0 ? Mix(0, Mix(Gray(255), Hue(0.08), across), up)
                                : plane == 1 ? Mix(0, Hue(across * 0.999), up)
                                : plane == 2 ? Mix(Gray(255), Hue(across * 0.999), up)
                                : (int)(255 * across) << 16 | 90 << 8 | (int)(255 * up);
            }
        p.Ellipse(w * 0.7, h * 0.3, w / 42.0, h / 42.0, 1, Gray(255));
        return p;
    }

    public static Picture HueStrip(int w, int h)
    {
        var p = new Picture(w, h, 0);
        for (int y = 0; y < h; y++) p.Fill(0, y, w, 1, Hue(1 - (y + 1.0) / h));
        return p;
    }

    /// <summary>A histogram, and with <paramref name="curve"/> a grid and a curve
    /// over it.</summary>
    public static Picture Graph(int w, int h, bool curve, int paper, int bars, int lines, int ink)
    {
        var any = new Random(9);
        var p = new Picture(w, h, paper);
        for (int x = 0; x < w; x++)
        {
            double t = (double)x / w, hill = Math.Exp(-Math.Pow((t - 0.35) * 5, 2)) + 0.6 * Math.Exp(-Math.Pow((t - 0.8) * 9, 2));
            int tall = (int)(h * 0.75 * hill * (0.8 + 0.2 * any.NextDouble()));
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
}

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

    /// <summary>Where the preview is, or empty.</summary>
    public Native.RECT Preview;

    /// <summary>Paints whatever else the application draws by itself. Gets the
    /// picture to paint into, the gray level of the theme, and the scaling.</summary>
    public Action<Picture, int, double> Drawn = delegate { };

    private MadeUpDialog(string name, int w, int h, bool resizable, string controls)
    {
        Name = name; W = w; H = h; Resizable = resizable;
        foreach (string line in controls.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string[] f = line.Trim().Split(' ');
            Controls.Add(new MadeUpControl { Class = f[0], Rect = Rect(int.Parse(f[1]), int.Parse(f[2]), int.Parse(f[3]), int.Parse(f[4])) });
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
            "Button 321 327 150 26; Button 479 327 150 26") { Preview = Rect(10, 10, 301, 354) };
    }

    public static MadeUpDialog Blur()
    {
        return new MadeUpDialog("a blur dialog", 321, 311, false,
            "Static 79 226 70 14; Static 10 256 53 14; Edit 70 256 50 15; Static 131 256 35 14;" +
            "Button 233 10 78 26; Button 233 44 78 26; Button 233 78 78 18")
        {
            Preview = Rect(10, 10, 213, 210),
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

    // Invented.

    public static MadeUpDialog ColorPicker(int plane)
    {
        return new MadeUpDialog("the Color Picker (" + plane + ")", 548, 330, false,
            "Static 10 8 160 14; Button 438 10 100 26; Button 438 44 100 26; Button 438 78 100 26; Button 326 160 40 14;" +
            "Edit 372 160 34 15; Static 410 160 16 14; Button 326 182 40 14; Edit 372 182 34 15; Static 410 182 16 14;" +
            "Button 326 204 40 14; Edit 372 204 34 15; Button 438 160 34 14; Edit 480 160 40 15; Button 438 182 34 14;" +
            "Edit 480 182 40 15; Static 326 290 12 14; Edit 344 290 60 15; Button 10 298 140 18")
        {
            Drawn = (p, theme, k) =>
            {
                p.Put(Picture.ColorField((int)(256 * k), (int)(256 * k), plane), (int)(10 * k), (int)(30 * k));
                p.Put(Picture.HueStrip((int)(19 * k), (int)(256 * k)), (int)(282 * k), (int)(30 * k));
                p.Fill((int)(330 * k), (int)(46 * k), (int)(60 * k), (int)(34 * k), plane < 2 ? 0xD84030 : 0xFFFFFF);      // new
                p.Fill((int)(330 * k), (int)(80 * k), (int)(60 * k), (int)(34 * k), 0xFFFFFF);                             // current: white
            },
        };
    }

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

    public static MadeUpDialog Curves() { return WithGraph("Curves", 300, 300, true); }
    public static MadeUpDialog Levels() { return WithGraph("Levels", 256, 100, false); }

    private static MadeUpDialog WithGraph(string name, int w, int h, bool curve)
    {
        return new MadeUpDialog(name, w + 170, h + 120, false,
            "Static 10 12 50 14; ComboBox 66 9 150 23; Static 10 42 50 14; ComboBox 66 39 150 23;" +
            "Static 40 " + (h + 88) + " 40 14; Edit 84 " + (h + 88) + " 34 15; Static 150 " + (h + 88) + " 40 14;" +
            "Button " + (w + 60) + " 10 100 26; Button " + (w + 60) + " 44 100 26; Button " + (w + 60) + " 78 100 26;" +
            "Button " + (w + 60) + " 120 78 18")
        {
            Drawn = (p, theme, k) =>
            {
                bool dark = theme < 128;
                p.Put(Picture.Graph((int)(w * k), (int)(h * k), curve, Picture.Gray(dark ? theme - 12 : 255),
                                    Picture.Gray(dark ? 190 : 90), Picture.Gray(dark ? theme + 22 : 205),
                                    Picture.Gray(dark ? 225 : 20)), (int)(20 * k), (int)(76 * k));
            },
        };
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
            list.Add(new DialogControl { Rect = Scaled(c.Rect, k), ScrollBar = c.Class == "ScrollBar" });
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
        if (preview != null) p.Put(preview, Scaled(Preview, k).Left, Scaled(Preview, k).Top);
        foreach (var c in Controls)
        {
            Native.RECT r = Scaled(c.Rect, k);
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

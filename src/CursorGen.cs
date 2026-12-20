using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;

// Bibata Aurora 1.2 cursor generator.
// Everything is drawn in a 256x256 design space and rendered to each target size.
public class Theme
{
    public string Name;
    public Color Fill, Line, Accent, Accent2, Accent3, OnAccent, Danger;
    public float ShadowOpacity;
    public float InnerAccent;        // width (design units) of the accent line inside body shapes; 0 = off
    public Color FillTop, FillBottom; // 3D shading of body shapes, lit from above (unset = flat Fill)
    public float Highlight;          // 0..1 strength of the soft white highlight along the top inside edge
}

public static class CursorGen
{
    // Outline half-width (design units) - a touch thinner than Bibata's 8.5.
    // Divided by Content so the outline keeps the same pixel weight in the Small sets.
    const float BaseOW = 7f;
    static float OW { get { return BaseOW / Content; } }
    static int[] Sizes = new int[] { 32, 48, 64, 96, 128 };   // 96/128 for high-DPI (150%-400%)
    // Windows' .ani loader (user32) rejects the whole file if any frame holds a 128 px image -
    // verified with LoadCursorFromFile. Animated cursors therefore stop at 96 px.
    static int[] AniSizes = new int[] { 32, 48, 64, 96 };
    const int SS = 4;                // supersampling factor: draw at 4x, then downscale

    // How big the drawing is inside the canvas. 1.0 = the "big" sets (arrow ~19x26 px at 32 px);
    // ~0.73 matches the Windows default arrow (~12x19 px). Scales from the top-left, so hotspots stay near the corner.
    static float Content = 1f;
    const float TopPad = -0.015f;   // vertical offset of the drawing (fraction of canvas); slightly up = room for the shadow below
    public static void SetContentScale(float k) { Content = k; }

    delegate void Painter(Graphics g, Theme t, float time);

    // ---------- geometry helpers ----------
    static GraphicsPath Poly(params float[] xy)
    {
        var pts = new PointF[xy.Length / 2];
        for (int i = 0; i < pts.Length; i++) pts[i] = new PointF(xy[i * 2], xy[i * 2 + 1]);
        var p = new GraphicsPath(); p.AddPolygon(pts); return p;
    }
    static GraphicsPath RRect(float x, float y, float w, float h, float r)
    {
        var p = new GraphicsPath();
        r = Math.Min(r, Math.Min(w, h) / 2f);
        float d = r * 2;
        p.AddArc(x, y, d, d, 180, 90);
        p.AddArc(x + w - d, y, d, d, 270, 90);
        p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        p.AddArc(x, y + h - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }
    static GraphicsPath Circle(float cx, float cy, float r)
    {
        var p = new GraphicsPath(); p.AddEllipse(cx - r, cy - r, r * 2, r * 2); return p;
    }
    static GraphicsPath Rot(GraphicsPath p, float deg, float cx, float cy)
    {
        var m = new Matrix(); m.RotateAt(deg, new PointF(cx, cy)); p.Transform(m); return p;
    }

    // Outline-then-fill: strokes all parts first so overlapping parts merge into one silhouette.
    static void Shape(Graphics g, Color fill, Color line, bool sharp, params GraphicsPath[] parts)
    {
        using (var b = new SolidBrush(fill)) Shape(g, b, line, sharp, parts);
    }
    static void Shape(Graphics g, Brush fill, Color line, bool sharp, params GraphicsPath[] parts)
    {
        using (var pen = new Pen(line, OW * 2))
        {
            pen.LineJoin = sharp ? LineJoin.Miter : LineJoin.Round;
            pen.MiterLimit = 8;
            foreach (var p in parts) g.DrawPath(pen, p);
        }
        foreach (var p in parts) g.FillPath(fill, p);
    }

    // ---------- animation ----------
    // Now = position in the current loop (0..1), set per frame by Render. All accent gradients use
    // FlowAngle, so in animated builds the colours flow around every cursor (one turn per loop).
    static float Now = 0f;
    static float FlowAngle { get { return 45f + Now * 360f; } }
    static float Wave { get { return (float)Math.Sin(2 * Math.PI * Now); } }            // -1..1
    static float Pulse01 { get { return (float)(0.5 - 0.5 * Math.Cos(2 * Math.PI * Now)); } } // 0..1..0
    public static bool AnimateAll = false;   // true: every cursor becomes an .ani
    const int AnimFrames = 24, AnimRate = 4;  // 24 frames x 4 jiffies = 1.6 s loop for the ambient animations

    // Vivid diagonal gradient accent (blue -> violet), mac-like vibrancy.
    static Brush Grad(Theme t, float x, float y, float w, float h)
    {
        return new LinearGradientBrush(new RectangleF(x, y, w, h), t.Accent, t.Accent2, FlowAngle);
    }
    static Color Lerp(Color a, Color b, float k)
    {
        return Color.FromArgb((int)(a.R + (b.R - a.R) * k), (int)(a.G + (b.G - a.G) * k), (int)(a.B + (b.B - a.B) * k));
    }
    static Color Tri(Theme t, float k)
    {
        return k < 0.5f ? Lerp(t.Accent, t.Accent2, k * 2) : Lerp(t.Accent2, t.Accent3, (k - 0.5f) * 2);
    }

    // Stroke-style shape: a line drawn with outline then body pen (thin mac-style glyphs).
    static void Stroke(Graphics g, Theme t, float width, params GraphicsPath[] lines)
    {
        StrokeA(g, t, width, 1f, lines);
    }
    // coreAlpha: opacity of the gradient core (the I-beam pulses it like a blinking caret)
    static void StrokeA(Graphics g, Theme t, float width, float coreAlpha, params GraphicsPath[] lines)
    {
        using (var o = new Pen(t.Line, width + OW * 2)) { o.StartCap = o.EndCap = LineCap.Round; o.LineJoin = LineJoin.Round; foreach (var p in lines) g.DrawPath(o, p); }
        using (var f = new Pen(t.Fill, width)) { f.StartCap = f.EndCap = LineCap.Round; f.LineJoin = LineJoin.Round; foreach (var p in lines) g.DrawPath(f, p); }
        if (t.InnerAccent <= 0) return;
        // thin gradient core so line glyphs (I-beam, crosshair) carry the same accent as body shapes
        using (var br = new LinearGradientBrush(new RectangleF(20, 20, 216, 216), t.Accent, t.Accent3, FlowAngle))
        {
            var blend = new ColorBlend();
            int al = (int)(255 * Math.Max(0f, Math.Min(1f, coreAlpha)));
            blend.Colors = new Color[] { Color.FromArgb(al, t.Accent), Color.FromArgb(al, t.Accent2), Color.FromArgb(al, t.Accent3) };
            blend.Positions = new float[] { 0f, 0.5f, 1f };
            br.InterpolationColors = blend;
            using (var c = new Pen(br, width * 0.42f)) { c.StartCap = c.EndCap = LineCap.Round; c.LineJoin = LineJoin.Round; foreach (var p in lines) g.DrawPath(c, p); }
        }
    }
    static GraphicsPath Seg(float x1, float y1, float x2, float y2)
    {
        var p = new GraphicsPath(); p.AddLine(x1, y1, x2, y2); return p;
    }

    // ---------- the Bibata Original arrow (from source) ----------
    // Path copied verbatim from Bibata_Cursor svg/groups/original/left_ptr.svg (see BibataHands.cs).
    // Drawn with Bibata's 17-unit mitered stroke; hotspot is Bibata's own (55,17).
    public const float TipX = 56, TipY = 19;
    const float PathTipX = 62.5f, PathTipY = 34.1f;   // the path's own tip vertex
    // Counter-clockwise tilt of the arrow (degrees), around its tip, so it points a little more up-left.
    // Hotspots stay exact: arrow cursors snap to the rendered tip pixel (TipPixel).
    // Counter-clockwise lean in degrees (negative = left). 0 = Bibata's original angle.
    // Default -3 (picked by feel from 3/4/5 test schemes); build.ps1 -Tilt overrides it.
    static float ArrowTilt = -3f;
    public static void SetTilt(float deg) { ArrowTilt = deg; }
    static GraphicsPath ArrowPath(float s)
    {
        var p = Svg(BibataArrow.LeftPtr);
        {
            // tilt, then scale, both about the tip so the hotspot stays put (stroke width is not scaled)
            var m = new Matrix(); m.Translate(PathTipX, PathTipY); m.Scale(s, s); m.Rotate(ArrowTilt); m.Translate(-PathTipX, -PathTipY);
            p.Transform(m);
        }
        return p;
    }
    static void Arrow(Graphics g, Theme t) { Body(g, t, true, ArrowPath(1f)); }
    // (hotspot note: with the thinner OW the mitered tip sits at about 56,19 - see TipX/TipY)
    static void SmallArrow(Graphics g, Theme t) { Body(g, t, true, ArrowPath(0.85f)); }
    // v1.2 badge layout: a smaller arrow with its badge / spinner centred underneath (bottom middle)
    // Proportions measured from the reference: disc radius ~0.69 x arrow height, disc's left edge on the
    // arrow's left edge, disc centre under the arrow's wing tip, disc top touching the arrow's tail.
    // The arrow is drawn ON TOP of the disc and lifted so its tail just meets the disc's top arc (no overlap);
    // the disc's left edge lines up with the arrow's left edge and its centre sits under the arrow's wing tip.
    // Layout "E" (picked from side-by-side options): disc slightly right of the arrow's wing, drawn over its tail.
    const float BadgeArrowScale = 0.43f, ArrowLift = 0f;
    const float BX = 134, BY = 170, BR = 56;
    static void BadgeArrow(Graphics g, Theme t)
    {
        var st = g.Save(); g.TranslateTransform(0, -ArrowLift);
        Body(g, t, true, ArrowPath(BadgeArrowScale));
        g.Restore(st);
    }

    static GraphicsPath Scale(GraphicsPath p, float k)
    {
        var m = new Matrix(); m.Translate(128, 128); m.Scale(k, k); m.Translate(-128, -128); p.Transform(m); return p;
    }

    static void Badge(Graphics g, Theme t, float cx, float cy, float r)
    {
        using (var b = Grad(t, cx - r, cy - r, r * 2, r * 2)) Shape(g, b, t.Line, false, Circle(cx, cy, r));
    }

    // ---------- v1.2 loaders ----------
    // Aurora swirl: six curved blades in the theme palette (blue -> purple -> pink and back), one
    // turn per loop, with outline, top gloss and the usual shadow. An original take on a swirl loader.
    static Color SwirlColor(Theme t, int k, int n)
    {
        // go blue -> purple -> pink and back so neighbouring blades always blend smoothly
        float u = k / (float)n * 2f; if (u > 1f) u = 2f - u;
        return Tri(t, u);
    }
    static GraphicsPath SwirlBlade(float cx, float cy, float r, float a0, float a1)
    {
        Func<float, float, PointF> P = (rad, deg) => new PointF(cx + rad * (float)Math.Cos(deg * Math.PI / 180), cy + rad * (float)Math.Sin(deg * Math.PI / 180));
        const float bend = 55f;   // how far each blade edge curls behind its rim point
        var p = new GraphicsPath();
        p.AddBezier(new PointF(cx, cy), P(r * 0.45f, a0 - bend), P(r * 0.85f, a0 - bend * 0.55f), P(r, a0));
        p.AddArc(cx - r, cy - r, r * 2, r * 2, a0, a1 - a0);
        p.AddBezier(P(r, a1), P(r * 0.85f, a1 - bend * 0.55f), P(r * 0.45f, a1 - bend), new PointF(cx, cy));
        p.CloseFigure();
        return p;
    }
    static void Gloss(Graphics g, float cx, float cy, float r, float strength)
    {
        var st = g.Save();
        using (var clip = Circle(cx, cy, r)) g.SetClip(clip, CombineMode.Intersect);
        var band = new RectangleF(cx - r, cy - r, r * 2, r * 2);
        using (var br = new LinearGradientBrush(band, Color.FromArgb((int)(255 * strength), 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
        {
            var cb = new ColorBlend();
            cb.Colors = new Color[] { Color.FromArgb((int)(255 * strength), 255, 255, 255), Color.FromArgb(0, 255, 255, 255), Color.FromArgb(0, 255, 255, 255) };
            cb.Positions = new float[] { 0f, 0.55f, 1f };
            br.InterpolationColors = cb;
            g.FillEllipse(br, cx - r * 0.82f, cy - r * 0.95f, r * 1.64f, r * 1.2f);
        }
        g.Restore(st);
    }
    static void Swirl(Graphics g, Theme t, float cx, float cy, float r, float time)
    {
        using (var b = new SolidBrush(t.Line)) g.FillEllipse(b, cx - r - OW, cy - r - OW, (r + OW) * 2, (r + OW) * 2);
        const int n = 6;
        float rot = time * 360f;
        for (int k = 0; k < n; k++)
        {
            float a0 = rot + k * 360f / n - 0.6f, a1 = rot + (k + 1) * 360f / n + 0.6f;
            using (var b = new SolidBrush(SwirlColor(t, k, n))) g.FillPath(b, SwirlBlade(cx, cy, r, a0, a1));
        }
        Gloss(g, cx, cy, r, 0.38f);
    }
    // Quartered disc for the Working cursor: blue / purple / pink / purple quadrants, spinning.
    static void QuarterDisc(Graphics g, Theme t, float cx, float cy, float r, float time)
    {
        using (var b = new SolidBrush(t.Line)) g.FillEllipse(b, cx - r - OW, cy - r - OW, (r + OW) * 2, (r + OW) * 2);
        var cols = new Color[] { t.Accent, t.Accent2, t.Accent3, t.Accent2 };
        float rot = time * 360f - 90f;
        for (int k = 0; k < 4; k++)
            using (var b = new SolidBrush(cols[k])) g.FillPie(b, cx - r, cy - r, r * 2, r * 2, rot + k * 90f, 90.6f);
        Gloss(g, cx, cy, r, 0.40f);
    }

    // v1.2 Unavailable: 3D red (shaded, glossy, thin accent rim) with a small "nope" wobble.
    static void Unavailable(Graphics g, Theme t)
    {
        float wob = 7f * Wave;   // degrees, around the centre (hotspot)
        var ring = new GraphicsPath(); ring.FillMode = FillMode.Alternate;
        ring.AddEllipse(128 - 90, 128 - 90, 180, 180); ring.AddEllipse(128 - 59, 128 - 59, 118, 118);
        var slash = Rot(Poly(112, 62, 144, 62, 144, 194, 112, 194), -45 + wob, 128, 128);
        Rot(ring, wob, 128, 128);
        var top = Lerp(t.Danger, Color.White, 0.22f); var bottom = Lerp(t.Danger, Color.Black, 0.28f);
        using (var shade = new LinearGradientBrush(new RectangleF(36, 36, 184, 184), top, bottom, 90f))
            Shape(g, shade, t.Line, false, ring, slash);
        var region = new Region(ring); region.Union(slash);
        var st = g.Save(); g.SetClip(region, CombineMode.Intersect);
        // thin accent rim inside the edge (pink -> purple), then a soft top gloss
        using (var ab = new LinearGradientBrush(new RectangleF(36, 36, 184, 184), t.Accent3, t.Accent2, FlowAngle))
        using (var ap = new Pen(ab, t.InnerAccent * 2 / Content))
        {
            ap.LineJoin = LineJoin.Round;
            g.DrawPath(ap, ring);
            // slash rim only inside the ring's hole, so it never draws lines across the ring
            var inner = Circle(128, 128, 59); Rot(inner, wob, 128, 128);
            var st2 = g.Save(); g.SetClip(inner, CombineMode.Intersect); g.DrawPath(ap, slash); g.Restore(st2);
        }
        using (var gb = new LinearGradientBrush(new RectangleF(36, 36, 184, 184), Color.FromArgb(120, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
        {
            var cb = new ColorBlend();
            cb.Colors = new Color[] { Color.FromArgb(120, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), Color.FromArgb(0, 255, 255, 255) };
            cb.Positions = new float[] { 0f, 0.45f, 1f };
            gb.InterpolationColors = cb;
            g.FillRectangle(gb, 36, 36, 184, 184);
        }
        g.Restore(st);
    }

    static void Spinner(Graphics g, Theme t, float cx, float cy, float r, float width, float time, bool track)
    {
        if (track)
        {
            using (var p = new Pen(t.Line, width + OW * 2)) g.DrawEllipse(p, cx - r, cy - r, r * 2, r * 2);
            using (var p = new Pen(t.Fill, width)) g.DrawEllipse(p, cx - r, cy - r, r * 2, r * 2);
        }
        // Material indeterminate arc: rotates while growing and shrinking.
        double ph = 0.5 - 0.5 * Math.Cos(2 * Math.PI * time);
        float sweep = (float)(40 + 230 * ph);
        float start = (float)(720 * time + 140 * ph) - 90 - sweep / 2;
        // colourful gradient arc: blue -> violet -> pink along its length
        int n = 28;
        for (int i = 0; i < n; i++)
        {
            float k = i / (float)(n - 1);
            using (var p = new Pen(Tri(t, k), width * 0.62f))
            {
                p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                g.DrawArc(p, cx - r, cy - r, r * 2, r * 2, start + sweep * i / n, sweep / n + 0.5f);
            }
        }
    }

    static void Glyph(Graphics g, string s, Color c, float cx, float cy, float size)
    {
        using (var f = new Font("Segoe UI", size, FontStyle.Bold, GraphicsUnit.Pixel))
        using (var b = new SolidBrush(c))
        using (var sf = new StringFormat())
        {
            sf.Alignment = StringAlignment.Center; sf.LineAlignment = StringAlignment.Center;
            g.DrawString(s, f, b, new RectangleF(cx - 60, cy - 58, 120, 120), sf);
        }
    }

    // Bibata-style solid double arrow, sharp heads, no divider bar.
    static void Resize(Graphics g, Theme t, float deg)
    {
        var arrow = Poly(128, 36, 178, 94, 142, 94, 142, 162, 178, 162, 128, 220, 78, 162, 114, 162, 114, 94, 78, 94);
        // stretches and relaxes along its own axis, around the centre (hotspot) - before rotation
        var st = new Matrix(); st.Translate(128, 128); st.Scale(1f, 0.95f + 0.06f * Pulse01); st.Translate(-128, -128); arrow.Transform(st);
        Rot(arrow, deg, 128, 128);
        Body(g, t, true, arrow);
    }

    // ---------- Bibata hands (exact) ----------
    // Paths are copied verbatim from Bibata_Cursor-main/svg/groups/hand/*.svg (GPL-3.0) - see BibataHands.cs.
    // Only Bibata's *body* path is used. Bibata's own outer silhouettes for hand1/hand2 are a
    // 17-unit-per-side outline (twice the weight of its other cursors), so instead every hand gets
    // the same OW stroke as the rest of the set. The hand shapes themselves are unchanged.
    static void DrawHand(Graphics g, Theme t, string body)
    {
        Body(g, t, false, Scale(Svg(body), 0.96f));   // 4% smaller so the shadow fits in the Small sets
    }

    // Body shape: outline + body fill + a thin accent line just inside the outline.
    // The accent is the theme's blue -> purple -> pink gradient, clipped to the inside of the shape.
    static void Body(Graphics g, Theme t, bool sharp, params GraphicsPath[] parts)
    {
        var region = new Region(parts[0]);
        var bounds = parts[0].GetBounds();
        for (int i = 1; i < parts.Length; i++) { region.Union(parts[i]); bounds = RectangleF.Union(bounds, parts[i].GetBounds()); }
        bounds.Inflate(2, 2);

        // 3D body: vertical shading, lighter at the top, darker at the bottom (light from above)
        if (t.FillTop.A > 0 && t.FillBottom.A > 0)
            using (var shade = new LinearGradientBrush(bounds, t.FillTop, t.FillBottom, 90f))
                Shape(g, shade, t.Line, sharp, parts);
        else
            Shape(g, t.Fill, t.Line, sharp, parts);

        var state = g.Save();
        g.SetClip(region, CombineMode.Intersect);

        // soft highlight just inside the top edges, fading out downward - the "glassy" Apple bevel
        if (t.Highlight > 0)
        {
            var white = Color.FromArgb((int)(255 * t.Highlight), 255, 255, 255);
            var clear = Color.FromArgb(0, 255, 255, 255);
            using (var hb = new LinearGradientBrush(bounds, white, clear, 90f))
            {
                // full-height brush: strong at the top, gone by the middle, transparent below
                var cb = new ColorBlend();
                cb.Colors = new Color[] { white, clear, clear };
                cb.Positions = new float[] { 0f, 0.5f, 1f };
                hb.InterpolationColors = cb;
                using (var hp = new Pen(hb, (t.InnerAccent + 5f) * 2 / Content)) { hp.LineJoin = sharp ? LineJoin.Miter : LineJoin.Round; foreach (var p in parts) g.DrawPath(hp, p); }
            }
        }
        if (t.InnerAccent <= 0) { g.Restore(state); return; }
        using (var br = new LinearGradientBrush(bounds, t.Accent, t.Accent3, FlowAngle))
        {
            var blend = new ColorBlend();
            blend.Colors = new Color[] { t.Accent, t.Accent2, t.Accent3 };
            blend.Positions = new float[] { 0f, 0.5f, 1f };
            br.InterpolationColors = blend;
            using (var pen = new Pen(br, t.InnerAccent * 2 / Content))
            {
                pen.LineJoin = sharp ? LineJoin.Miter : LineJoin.Round;
                pen.MiterLimit = 8;
                foreach (var p in parts) g.DrawPath(pen, p);
            }
        }
        g.Restore(state);
    }

    // Minimal SVG path-data reader: M L H V C S Q Z (absolute and relative).
    static GraphicsPath Svg(string d)
    {
        var tok = System.Text.RegularExpressions.Regex.Matches(d, @"[MmLlHhVvCcSsQqZz]|[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?");
        var p = new GraphicsPath(FillMode.Winding);
        int i = 0; char cmd = 'M';
        PointF cur = new PointF(0, 0), start = cur, lastCtl = cur;
        Func<float> num = () => float.Parse(tok[i++].Value, System.Globalization.CultureInfo.InvariantCulture);
        while (i < tok.Count)
        {
            string s = tok[i].Value;
            if (char.IsLetter(s[0]))
            {
                cmd = s[0]; i++;
                if (cmd == 'Z' || cmd == 'z') { p.CloseFigure(); cur = start; continue; }
            }
            bool rel = char.IsLower(cmd);
            float ox = rel ? cur.X : 0, oy = rel ? cur.Y : 0;
            switch (char.ToUpper(cmd))
            {
                case 'M':
                    cur = new PointF(ox + num(), oy + num()); start = cur; p.StartFigure();
                    cmd = rel ? 'l' : 'L'; break;   // extra pairs after a moveto are linetos
                case 'L': { var n = new PointF(ox + num(), oy + num()); p.AddLine(cur, n); cur = n; break; }
                case 'H': { var n = new PointF(ox + num(), cur.Y); p.AddLine(cur, n); cur = n; break; }
                case 'V': { var n = new PointF(cur.X, oy + num()); p.AddLine(cur, n); cur = n; break; }
                case 'C':
                {
                    var c1 = new PointF(ox + num(), oy + num()); var c2 = new PointF(ox + num(), oy + num());
                    var n = new PointF(ox + num(), oy + num());
                    p.AddBezier(cur, c1, c2, n); lastCtl = c2; cur = n; break;
                }
                case 'S':
                {
                    var c1 = new PointF(2 * cur.X - lastCtl.X, 2 * cur.Y - lastCtl.Y);
                    var c2 = new PointF(ox + num(), oy + num()); var n = new PointF(ox + num(), oy + num());
                    p.AddBezier(cur, c1, c2, n); lastCtl = c2; cur = n; break;
                }
                case 'Q':
                {
                    var q = new PointF(ox + num(), oy + num()); var n = new PointF(ox + num(), oy + num());
                    var c1 = new PointF(cur.X + 2f / 3 * (q.X - cur.X), cur.Y + 2f / 3 * (q.Y - cur.Y));
                    var c2 = new PointF(n.X + 2f / 3 * (q.X - n.X), n.Y + 2f / 3 * (q.Y - n.Y));
                    p.AddBezier(cur, c1, c2, n); lastCtl = q; cur = n; break;
                }
                default: i++; break;
            }
        }
        return p;
    }

    // ---------- cursor catalogue ----------
    class Def { public string File; public float Hx, Hy; public Painter Paint; public int Frames; }
    // Pointer, Help, Work, Pin, Person: all drawn on the arrow, all click at its tip.
    static bool IsArrow(Def d) { return d.Hx == TipX && d.Hy == TipY; }
    // Spinners keep their own 30 frames; with AnimateAll every other cursor gets the ambient loop.
    static int FramesOf(Def d) { return d.Frames > 0 ? d.Frames : (AnimateAll ? AnimFrames : 0); }

    static List<Def> Catalogue()
    {
        var L = new List<Def>();
        L.Add(new Def { File = "Pointer", Hx = TipX, Hy = TipY, Paint = (g, t, x) => Arrow(g, t) });
        L.Add(new Def { File = "Help", Hx = TipX, Hy = TipY, Paint = (g, t, x) => {
            BadgeArrow(g, t);
            Around(g, BX, BY, 0.95f + 0.07f * Pulse01, () => { Badge(g, t, BX, BY, BR); Glyph(g, "?", t.OnAccent, BX, BY + 3, 78); }); } });
        L.Add(new Def { File = "Work", Hx = TipX, Hy = TipY, Frames = 30, Paint = (g, t, x) => {
            // v1.2: small arrow + a spinning quartered disc in Aurora colours
            BadgeArrow(g, t); QuarterDisc(g, t, BX, BY, BR, x); } });
        L.Add(new Def { File = "Busy", Hx = 128, Hy = 120, Frames = 30, Paint = (g, t, x) =>
            Swirl(g, t, 128, 120, 84, x) });   // v1.2: original Aurora swirl loader
        L.Add(new Def { File = "Cross", Hx = 128, Hy = 128, Paint = (g, t, x) => {
            Stroke(g, t, 14, Seg(128, 34, 128, 100), Seg(128, 156, 128, 222), Seg(34, 128, 100, 128), Seg(156, 128, 222, 128));
            using (var b = Grad(t, 116, 116, 24, 24)) Shape(g, b, t.Line, false, Circle(128, 128, 9f + 4f * Pulse01)); } });
        L.Add(new Def { File = "Text", Hx = 128, Hy = 128, Paint = (g, t, x) => {
            // thin I-beam with curved serifs
            var top = new GraphicsPath(); top.AddBezier(92, 40, 111, 40, 128, 46, 128, 64);
            top.StartFigure(); top.AddBezier(164, 40, 145, 40, 128, 46, 128, 64);
            var bot = new GraphicsPath(); bot.AddBezier(92, 216, 111, 216, 128, 210, 128, 192);
            bot.StartFigure(); bot.AddBezier(164, 216, 145, 216, 128, 210, 128, 192);
            // the accent core pulses like a blinking text caret
            StrokeA(g, t, 13, 0.25f + 0.75f * (1f - Pulse01), top, bot, Seg(128, 64, 128, 192)); } });
        L.Add(new Def { File = "Handwriting", Hx = 55, Hy = 201, Paint = (g, t, x) => {
            var body = Poly(108, 40, 148, 40, 148, 190, 128, 232, 108, 190);
            var cap = Poly(108, 20, 148, 20, 148, 56, 108, 56);
            Rot(body, 45, 128, 128); Rot(cap, 45, 128, 128);
            Body(g, t, true, body);
            using (var b = Grad(t, 100, 0, 100, 100)) Shape(g, b, t.Line, true, cap); } });
        L.Add(new Def { File = "Unavailiable", Hx = 128, Hy = 128, Paint = (g, t, x) => Unavailable(g, t) });
        L.Add(new Def { File = "Vert", Hx = 128, Hy = 128, Paint = (g, t, x) => Resize(g, t, 0) });
        L.Add(new Def { File = "Horz", Hx = 128, Hy = 128, Paint = (g, t, x) => Resize(g, t, 90) });
        L.Add(new Def { File = "Dng1", Hx = 128, Hy = 128, Paint = (g, t, x) => Resize(g, t, -45) });
        L.Add(new Def { File = "Dng2", Hx = 128, Hy = 128, Paint = (g, t, x) => Resize(g, t, 45) });
        L.Add(new Def { File = "Move", Hx = 128, Hy = 128, Paint = (g, t, x) => {
            Body(g, t, true, Scale(   // breathes in and out around the centre (hotspot)
                Poly(128, 18, 170, 62, 138, 62, 138, 118, 194, 118, 194, 86, 238, 128, 194, 170, 194, 138, 138, 138, 138, 194, 170, 194,
                     128, 238, 86, 194, 118, 194, 118, 138, 62, 138, 62, 170, 18, 128, 62, 86, 62, 118, 118, 118, 118, 62, 86, 62), 0.86f + 0.04f * Pulse01)); } });
        L.Add(new Def { File = "Alternate", Hx = 128, Hy = 34, Paint = (g, t, x) => Body(g, t, true,
            Poly(128, 34, 192, 106, 144, 106, 144, 226, 112, 226, 112, 106, 64, 106)) });
        // Bibata hands, with Bibata's own hotspots (configs/normal/win_rg.build.toml)
        L.Add(new Def { File = "Link", Hx = 115, Hy = 24, Paint = (g, t, x) => DrawHand(g, t, BibataHands.PointBody) });
        L.Add(new Def { File = "Pan", Hx = 143, Hy = 81, Paint = (g, t, x) => DrawHand(g, t, BibataHands.OpenBody) });
        L.Add(new Def { File = "Grabbing", Hx = 128, Hy = 68, Paint = (g, t, x) => DrawHand(g, t, BibataHands.GrabBody) });
        L.Add(new Def { File = "Pin", Hx = TipX, Hy = TipY, Paint = (g, t, x) => {
            BadgeArrow(g, t);
            var st = g.Save(); g.TranslateTransform(0, -6f * Pulse01);   // the pin bounces
            var pin = new GraphicsPath();   // pin centred under the arrow: head centre (BX, 190), tip at (BX, 238)
            pin.AddArc(BX - 38, BY - 52, 76, 76, 150, 240); pin.AddLine(BX + 33, BY + 5, BX, BY + 54); pin.AddLine(BX, BY + 54, BX - 33, BY + 5); pin.CloseFigure();
            using (var b = Grad(t, BX - 38, BY - 52, 76, 106)) Shape(g, b, t.Line, false, pin);
            using (var b = new SolidBrush(t.OnAccent)) g.FillEllipse(b, BX - 15, BY - 29, 30, 30);
            g.Restore(st); } });
        L.Add(new Def { File = "Person", Hx = TipX, Hy = TipY, Paint = (g, t, x) => {
            BadgeArrow(g, t);
            Around(g, BX, BY, 0.95f + 0.07f * Pulse01, () => {
                Badge(g, t, BX, BY, BR);
                using (var b = new SolidBrush(t.OnAccent)) {
                    g.FillEllipse(b, BX - 16, BY - 31, 32, 32);
                    g.FillPath(b, RRect(BX - 29, BY + 6, 58, 26, 13)); } }); } });
        Painter zoomBase = (g, t, x) => {
            var handle = Rot(Poly(144, 150, 176, 150, 176, 236, 144, 236), -45, 160, 160);
            Shape(g, t.Line, t.Line, false, handle);
            Body(g, t, false, Circle(108, 108, 76)); };
        L.Add(new Def { File = "Zoom-in", Hx = 108, Hy = 108, Paint = (g, t, x) => { zoomBase(g, t, x);
            Around(g, 108, 108, 1f + 0.12f * Pulse01, () => {   // + pulses inside the lens
                using (var b = Grad(t, 72, 72, 72, 72)) { g.FillPath(b, RRect(72, 99, 72, 18, 9)); g.FillPath(b, RRect(99, 72, 18, 72, 9)); } }); } });
        L.Add(new Def { File = "Zoom-out", Hx = 108, Hy = 108, Paint = (g, t, x) => { zoomBase(g, t, x);
            Around(g, 108, 108, 1f + 0.12f * Pulse01, () => {
                using (var b = Grad(t, 72, 72, 72, 72)) g.FillPath(b, RRect(72, 99, 72, 18, 9)); }); } });
        return L;
    }

    // Draws something scaled by k around (cx, cy) - used for pulses that must not move the hotspot.
    static void Around(Graphics g, float cx, float cy, float k, Action draw)
    {
        var st = g.Save();
        g.TranslateTransform(cx, cy); g.ScaleTransform(k, k); g.TranslateTransform(-cx, -cy);
        draw();
        g.Restore(st);
    }

    // ---------- rendering ----------
    static Bitmap Render(Painter paint, Theme t, float time, int size)
    {
        // Draw at SS x the target size, then downscale: smoother, crisper edges than GDI+ AA alone.
        int big = size * SS;
        var hi = new Bitmap(big, big, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(hi))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.Transparent);
            float s = big / 256f;
            // shrink slightly so outline + shadow fit inside the canvas
            g.TranslateTransform(big * 0.03f, big * TopPad);
            g.ScaleTransform(s * 0.92f * Content, s * 0.92f * Content);
            Now = time; paint(g, t, time);
        }
        var shape = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(shape))
        using (var ia = new ImageAttributes())
        {
            ia.SetWrapMode(WrapMode.TileFlipXY);   // no dark fringe at the edges
            g.Clear(Color.Transparent);
            g.CompositingMode = CompositingMode.SourceCopy;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(hi, new Rectangle(0, 0, size, size), 0, 0, big, big, GraphicsUnit.Pixel, ia);
        }
        hi.Dispose();
        return AddShadow(shape, t.ShadowOpacity, size);
    }

    static Bitmap AddShadow(Bitmap src, float opacity, int size)
    {
        int w = src.Width, h = src.Height;
        byte[] px = GetBytes(src);
        // Two-layer, Apple-style elevation shadow:
        //   ambient - wide, soft, pushed further down: gives the "floating above the screen" depth
        //   contact - tight and dark, right under the edge: anchors the cursor so it reads as solid/3D
        float[] amb = ShadowLayer(px, w, h, Math.Max(1, (int)Math.Round(size / 13.0)), Math.Max(1, (int)Math.Round(size / 11.0)));
        float[] con = ShadowLayer(px, w, h, Math.Max(1, (int)Math.Round(size / 40.0)), Math.Max(1, (int)Math.Round(size / 42.0)));
        var outB = new byte[px.Length];
        for (int i = 0; i < w * h; i++)
        {
            float fa = px[i * 4 + 3] / 255f;
            float a1 = amb[i] * opacity, a2 = con[i] * Math.Min(1f, opacity * 1.5f);
            float sa = 1 - (1 - a1) * (1 - a2);
            float oa = fa + sa * (1 - fa);
            if (oa <= 0) continue;
            for (int c = 0; c < 3; c++) outB[i * 4 + c] = (byte)Math.Round(px[i * 4 + c] * fa / oa);
            outB[i * 4 + 3] = (byte)Math.Round(oa * 255);
        }
        var dst = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        SetBytes(dst, outB);
        src.Dispose();
        return dst;
    }
    // Alpha of the shape moved down by dy px and blurred (3x box blur of radius r ~ gaussian).
    static float[] ShadowLayer(byte[] px, int w, int h, int dy, int r)
    {
        float[] a = new float[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            int sy = y - dy;
            a[y * w + x] = (sy >= 0) ? px[(sy * w + x) * 4 + 3] / 255f : 0f;
        }
        for (int k = 0; k < 3; k++) { a = BoxH(a, w, h, r); a = BoxV(a, w, h, r); }
        return a;
    }

    static float[] BoxH(float[] a, int w, int h, int r)
    {
        var o = new float[a.Length];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        { float s = 0; for (int k = -r; k <= r; k++) { int xx = x + k; if (xx >= 0 && xx < w) s += a[y * w + xx]; } o[y * w + x] = s / (2 * r + 1); }
        return o;
    }
    static float[] BoxV(float[] a, int w, int h, int r)
    {
        var o = new float[a.Length];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        { float s = 0; for (int k = -r; k <= r; k++) { int yy = y + k; if (yy >= 0 && yy < h) s += a[yy * w + x]; } o[y * w + x] = s / (2 * r + 1); }
        return o;
    }
    static byte[] GetBytes(Bitmap b)
    {
        var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var arr = new byte[b.Width * b.Height * 4];
        for (int y = 0; y < b.Height; y++)
            System.Runtime.InteropServices.Marshal.Copy(d.Scan0 + y * d.Stride, arr, y * b.Width * 4, b.Width * 4);
        b.UnlockBits(d); return arr;
    }
    static void SetBytes(Bitmap b, byte[] arr)
    {
        var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        for (int y = 0; y < b.Height; y++)
            System.Runtime.InteropServices.Marshal.Copy(arr, y * b.Width * 4, d.Scan0 + y * d.Stride, b.Width * 4);
        b.UnlockBits(d);
    }

    // ---------- file formats ----------
    // Arrow-type cursors: put the hotspot on the arrow's real tip pixel in each rendered size
    // (leftmost visible column, topmost visible row) instead of a rounded calculation, which
    // could land 1 px right/below the tip at some sizes.
    static Point TipPixel(Bitmap im)
    {
        var px = GetBytes(im); int w = im.Width, h = im.Height, left = w, top = h;
        // only look at the top-left quarter so badges/spinners at the lower right never count
        for (int y = 0; y < h / 2; y++)
            for (int x = 0; x < w / 2; x++)
                if (px[(y * w + x) * 4 + 3] > 128) { if (x < left) left = x; if (y < top) top = y; }
        return new Point(Math.Min(left, w - 1), Math.Min(top, h - 1));
    }

    static byte[] CurFile(Bitmap[] imgs, float hx, float hy, bool snapTip = false)
    {
        var ms = new MemoryStream(); var bw = new BinaryWriter(ms);
        bw.Write((short)0); bw.Write((short)2); bw.Write((short)imgs.Length);
        var blobs = new List<byte[]>();
        foreach (var im in imgs) blobs.Add(PngImages ? Png(im) : Dib(im));
        int offset = 6 + 16 * imgs.Length;
        for (int i = 0; i < imgs.Length; i++)
        {
            int s = imgs[i].Width;
            float k = s / 256f * 0.92f * Content;
            int px = (int)Math.Round(hx * k + s * 0.03f), py = (int)Math.Round(hy * k + s * TopPad);
            if (snapTip) { var tp = TipPixel(imgs[i]); px = tp.X; py = tp.Y; }
            bw.Write((byte)(s >= 256 ? 0 : s)); bw.Write((byte)(s >= 256 ? 0 : s)); bw.Write((byte)0); bw.Write((byte)0);
            bw.Write((short)Math.Min(px, s - 1)); bw.Write((short)Math.Min(py, s - 1));
            bw.Write(blobs[i].Length); bw.Write(offset); offset += blobs[i].Length;
        }
        foreach (var b in blobs) bw.Write(b);
        return ms.ToArray();
    }
    // PNG-compressed images inside .cur/.ani entries (Vista+ format) - much smaller files.
    public static bool PngImages = false;
    static byte[] Png(Bitmap im)
    {
        using (var ms = new MemoryStream()) { im.Save(ms, ImageFormat.Png); return ms.ToArray(); }
    }

    static byte[] Dib(Bitmap im)
    {
        int w = im.Width, h = im.Height;
        var px = GetBytes(im);
        var ms = new MemoryStream(); var bw = new BinaryWriter(ms);
        int maskStride = ((w + 31) / 32) * 4;
        bw.Write(40); bw.Write(w); bw.Write(h * 2); bw.Write((short)1); bw.Write((short)32);
        bw.Write(0); bw.Write(w * h * 4 + maskStride * h); bw.Write(0); bw.Write(0); bw.Write(0); bw.Write(0);
        for (int y = h - 1; y >= 0; y--) bw.Write(px, y * w * 4, w * 4);
        bw.Write(new byte[maskStride * h]);
        return ms.ToArray();
    }
    static byte[] AniFile(List<byte[]> frames, int jiffies)
    {
        var fram = new MemoryStream(); var fw = new BinaryWriter(fram);
        fw.Write(System.Text.Encoding.ASCII.GetBytes("fram"));
        foreach (var f in frames)
        {
            fw.Write(System.Text.Encoding.ASCII.GetBytes("icon")); fw.Write(f.Length); fw.Write(f);
            if (f.Length % 2 == 1) fw.Write((byte)0);
        }
        var body = new MemoryStream(); var b = new BinaryWriter(body);
        b.Write(System.Text.Encoding.ASCII.GetBytes("ACON"));
        b.Write(System.Text.Encoding.ASCII.GetBytes("anih")); b.Write(36);
        b.Write(36); b.Write(frames.Count); b.Write(frames.Count); b.Write(0); b.Write(0); b.Write(0); b.Write(0); b.Write(jiffies); b.Write(1);
        b.Write(System.Text.Encoding.ASCII.GetBytes("LIST")); b.Write((int)fram.Length); b.Write(fram.ToArray());
        var all = new MemoryStream(); var a = new BinaryWriter(all);
        a.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); a.Write((int)body.Length); a.Write(body.ToArray());
        return all.ToArray();
    }

    // Render one cursor (by file name, e.g. "Pointer") to a bitmap - handy for comparisons.
    public static Bitmap RenderOne(string file, Theme t, int size)
    {
        foreach (var d in Catalogue()) if (d.File == file) return Render(d.Paint, t, 0.3f, size);
        throw new ArgumentException("Unknown cursor: " + file);
    }

    // Writes one horizontal sprite strip per cursor (64 px frames; 1 frame for static cursors)
    // for the animated HTML preview.
    public static string[] BuildSprites(Theme t, string spriteDir)
    {
        Directory.CreateDirectory(spriteDir);
        var names = new List<string>();
        foreach (var d in Catalogue())
        {
            int n = Math.Max(1, FramesOf(d)), s = 96;    // preview sprites, shown at 96 px
            using (var strip = new Bitmap(s * n, s, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(strip))
            {
                g.Clear(Color.Transparent);
                for (int f = 0; f < n; f++)
                    using (var im = Render(d.Paint, t, FramesOf(d) > 0 ? f / (float)n : 0.3f, s)) g.DrawImage(im, f * s, 0, s, s);
                strip.Save(Path.Combine(spriteDir, d.File + ".png"), ImageFormat.Png);
            }
            names.Add(d.File + ":" + n);
        }
        return names.ToArray();
    }

    public static void Build(Theme t, string outDir, string previewPath)
    {
        Directory.CreateDirectory(outDir);
        // clear old cursor files so switching between .cur and .ani leaves no stale copies
        foreach (var old in Directory.GetFiles(outDir, "*.cur")) File.Delete(old);
        foreach (var old in Directory.GetFiles(outDir, "*.ani")) File.Delete(old);
        var defs = Catalogue();
        int cell = 96, cols = 7, rows = (defs.Count + cols - 1) / cols;
        using (var sheet = new Bitmap(cols * cell, rows * cell))
        using (var sg = Graphics.FromImage(sheet))
        {
            sg.Clear(t.Fill.GetBrightness() > 0.5 ? Color.FromArgb(232, 234, 240) : Color.FromArgb(46, 48, 54));
            sg.InterpolationMode = InterpolationMode.NearestNeighbor;
            int idx = 0;
            foreach (var d in defs)
            {
                if (FramesOf(d) > 0)
                {
                    var frames = new List<byte[]>();
                    for (int f = 0; f < FramesOf(d); f++)
                    {
                        float time = f / (float)FramesOf(d);
                        var imgs = new Bitmap[AniSizes.Length];
                        for (int i = 0; i < AniSizes.Length; i++) imgs[i] = Render(d.Paint, t, time, AniSizes[i]);
                        frames.Add(CurFile(imgs, d.Hx, d.Hy, IsArrow(d)));
                        foreach (var im in imgs) im.Dispose();
                    }
                    File.WriteAllBytes(Path.Combine(outDir, d.File + ".ani"), AniFile(frames, d.Frames > 0 ? 2 : AnimRate));
                }
                else
                {
                    var imgs = new Bitmap[Sizes.Length];
                    for (int i = 0; i < Sizes.Length; i++) imgs[i] = Render(d.Paint, t, 0, Sizes[i]);
                    File.WriteAllBytes(Path.Combine(outDir, d.File + ".cur"), CurFile(imgs, d.Hx, d.Hy, IsArrow(d)));
                    foreach (var im in imgs) im.Dispose();
                }
                using (var pv = Render(d.Paint, t, 0.3f, 64))
                    sg.DrawImage(pv, (idx % cols) * cell + 16, (idx / cols) * cell + 16, 64, 64);
                idx++;
            }
            sheet.Save(previewPath, ImageFormat.Png);
        }
    }
}

// Draws the Respiro mark (Boreal): a graphite tile with a ring of light that fills as the next break
// approaches and ends in a point of light (the same ring as the focus clock). The app icon is the ring
// at three quarters; the tray icon is the live ring. Written in C# 5 syntax on purpose:
// tools/make-icon.ps1 compiles this same file with Windows PowerShell (Add-Type) to produce
// Assets/Respiro.ico, so the app icon and the live tray icon come from one drawing.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace Respiro.Core
{
    public enum IconState { Normal = 0, Due = 1, Paused = 2 }

    public static class IconPainter
    {
        static readonly Color Tile = Color.FromArgb(255, 18, 20, 24);
        static readonly Color TileEdge = Color.FromArgb(255, 56, 61, 70);
        static readonly Color Track = Color.FromArgb(255, 42, 47, 55);
        static readonly Color Light = Color.FromArgb(255, 61, 245, 176);
        static readonly Color LightDue = Color.FromArgb(255, 255, 92, 138);
        static readonly Color LightPaused = Color.FromArgb(255, 143, 150, 160);
        /// <summary>The user's accent (Windows or custom) instead of Boreal green; empty means Boreal.</summary>
        public static Color LightOverride = Color.Empty;

        public static Bitmap Render(int size, double level, IconState state)
        {
            Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);
                Draw(g, size, level, state);
            }
            return bmp;
        }

        /// <summary>The live tray icon: the ring fills as the next break approaches, turns pink when it is
        /// due and grey with a pause sign when paused.</summary>
        public static void Draw(Graphics g, int size, double level, IconState state)
        {
            if (level < 0) level = 0;
            if (level > 1) level = 1;
            if (state == IconState.Due) level = 1;
            const double min = 0.08;
            DrawRing(g, size, (float)(min + level * (1 - min)), state);
        }

        // ---- The app mark (R3, the break ring) --------------------------------------------------
        // The app icon, window mark and browser-extension icon are the ring at three quarters, cyan to green.
        // The tray icon (Draw, above) is the same ring, live: it fills with the countdown and changes colour
        // when a break is due or the reminders are paused.
        static readonly Color RingCyan = Color.FromArgb(255, 56, 200, 255);

        public static Bitmap RenderMark(int size)
        {
            Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);
                DrawMark(g, size);
            }
            return bmp;
        }

        /// <summary>The app mark: the ring at three quarters, cyan to green.</summary>
        public static void DrawMark(Graphics g, int size)
        {
            Color saved = LightOverride;
            LightOverride = Color.Empty; // the app icon is always Boreal
            try { DrawRing(g, size, 0.75f, IconState.Normal); }
            finally { LightOverride = saved; }
        }

        static void DrawRing(Graphics g, int size, float fraction, IconState state)
        {
            float s = size;
            bool tiny = size <= 24;
            float inset = size <= 16 ? 0.5f : s * 0.04f;
            RectangleF r = new RectangleF(inset, inset, s - inset * 2, s - inset * 2);
            Color light = state == IconState.Due ? LightDue : (state == IconState.Paused ? LightPaused : (LightOverride.IsEmpty ? Light : LightOverride));
            // Cyan to green only for the Boreal light; a custom accent, due and paused are one colour.
            bool boreal = state == IconState.Normal && LightOverride.IsEmpty;

            using (GraphicsPath tile = RoundRect(r, s * 0.22f))
            {
                using (SolidBrush b = new SolidBrush(Tile)) g.FillPath(b, tile);

                float cx = s / 2f, cy = s / 2f;
                float rad = s * (tiny ? 0.29f : 0.242f);
                float th = Math.Max(2f, s * (tiny ? 0.135f : 0.0625f));
                RectangleF box = new RectangleF(cx - rad, cy - rad, rad * 2, rad * 2);

                using (Pen track = new Pen(Track, th)) g.DrawEllipse(track, box);

                float sweep = 360f * Math.Max(0.02f, Math.Min(1f, fraction));
                RectangleF grad = new RectangleF(box.X - th / 2, box.Y - th / 2, box.Width + th, box.Height + th);
                Brush arcBrush = boreal
                    ? (Brush)new LinearGradientBrush(grad, RingCyan, light, LinearGradientMode.ForwardDiagonal)
                    : new SolidBrush(light);
                using (arcBrush)
                using (Pen arc = new Pen(arcBrush, th))
                {
                    arc.StartCap = LineCap.Round;
                    arc.EndCap = LineCap.Round;
                    if (sweep >= 359.9f) g.DrawEllipse(arc, box);
                    else g.DrawArc(arc, box, -90f, sweep);
                }

                // The point of light at the end of the arc, with a soft halo at larger sizes.
                if (state != IconState.Paused && sweep < 359.9f)
                {
                    double a = (-90.0 + sweep) * Math.PI / 180.0;
                    float hx = cx + rad * (float)Math.Cos(a), hy = cy + rad * (float)Math.Sin(a);
                    float dot = Math.Max(1.6f, th * 0.7f);
                    if (size >= 32)
                    {
                        float hr = dot + th * 1.5f;
                        using (GraphicsPath gp = new GraphicsPath())
                        {
                            gp.AddEllipse(hx - hr, hy - hr, hr * 2, hr * 2);
                            using (PathGradientBrush pg = new PathGradientBrush(gp))
                            {
                                pg.CenterColor = Color.FromArgb(150, light);
                                pg.SurroundColors = new Color[] { Color.FromArgb(0, light) };
                                g.FillPath(pg, gp);
                            }
                        }
                    }
                    if (!tiny)
                        using (SolidBrush db = new SolidBrush(light))
                            g.FillEllipse(db, hx - dot, hy - dot, dot * 2, dot * 2);
                }

                // Paused: two bars in the middle of the ring.
                if (state == IconState.Paused)
                {
                    float bw = Math.Max(1.4f, s * (tiny ? 0.08f : 0.06f)), bh = rad * 0.9f;
                    using (SolidBrush pb = new SolidBrush(Color.FromArgb(255, 230, 232, 235)))
                    {
                        g.FillRectangle(pb, cx - bw * 1.4f, cy - bh / 2, bw, bh);
                        g.FillRectangle(pb, cx + bw * 0.4f, cy - bh / 2, bw, bh);
                    }
                }

                float edge = size <= 16 ? 1f : Math.Max(1f, s * 0.03f);
                using (Pen ep = new Pen(TileEdge, edge)) g.DrawPath(ep, tile);
            }
        }

        static GraphicsPath RoundRect(RectangleF r, float rad)
        {
            GraphicsPath p = new GraphicsPath();
            float d = rad * 2;
            p.AddArc(r.Left, r.Top, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        /// <summary>Writes the multi-size app .ico (PNG-compressed entries) from the ring mark.</summary>
        public static void WriteIco(string path)
        {
            int[] sizes = new int[] { 16, 20, 24, 32, 40, 48, 64, 128, 256 };
            List<byte[]> pngs = new List<byte[]>();
            foreach (int sz in sizes)
            {
                using (Bitmap b = RenderMark(sz))
                using (MemoryStream ms = new MemoryStream())
                {
                    b.Save(ms, ImageFormat.Png);
                    pngs.Add(ms.ToArray());
                }
            }
            using (FileStream fs = new FileStream(path, FileMode.Create))
            using (BinaryWriter w = new BinaryWriter(fs))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    int sz = sizes[i];
                    w.Write((byte)(sz >= 256 ? 0 : sz));
                    w.Write((byte)(sz >= 256 ? 0 : sz));
                    w.Write((byte)0); w.Write((byte)0);
                    w.Write((short)1); w.Write((short)32);
                    w.Write(pngs[i].Length);
                    w.Write(offset);
                    offset += pngs[i].Length;
                }
                foreach (byte[] p in pngs) w.Write(p);
            }
        }
    }
}

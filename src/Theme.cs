using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Nopp
{
    static class Theme
    {
        public static readonly Color Bg = C(0x0E1013);
        public static readonly Color Card = C(0x171A1F);
        public static readonly Color Card2 = C(0x20242B);
        public static readonly Color Line = C(0x2B3039);
        public static readonly Color Text = C(0xF3F5F8);
        public static readonly Color Sub = C(0x9AA3B0);
        public static readonly Color Faint = C(0x5F6875);
        public static readonly Color Anc = C(0x5B8CFF);
        public static readonly Color Amb = C(0x2BD4A0);
        public static readonly Color OffC = C(0xB7BFCB);
        public static readonly Color Good = C(0x34D399);
        public static readonly Color Warn = C(0xF5B93E);
        public static readonly Color Bad = C(0xF87171);

        static Color C(int rgb) { return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }

        public static Color ModeColor(NoiseMode m)
        {
            switch (m)
            {
                case NoiseMode.Anc: return Anc;
                case NoiseMode.Ambient: return Amb;
                default: return OffC;
            }
        }

        public static string ModeName(NoiseMode m)
        {
            switch (m)
            {
                case NoiseMode.Anc: return "Réduction de bruit";
                case NoiseMode.Ambient: return "Son ambiant";
                default: return "Désactivé";
            }
        }

        public static string ModeHint(NoiseMode m)
        {
            switch (m)
            {
                case NoiseMode.Anc: return "Le monde extérieur s'efface";
                case NoiseMode.Ambient: return "Tu entends ce qui t'entoure";
                default: return "Isolation des embouts seulement";
            }
        }

        public static Color Mix(Color a, Color b, float t)
        {
            if (t < 0) t = 0;
            if (t > 1) t = 1;
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }

        public static Color Alpha(Color c, int a) { return Color.FromArgb(Math.Max(0, Math.Min(255, a)), c.R, c.G, c.B); }

        public static Color BatteryColor(int v)
        {
            if (v < 0) return Faint;
            if (v <= 15) return Bad;
            if (v <= 30) return Warn;
            return Good;
        }

        // ---------- Polices ----------

        static HashSet<string> families;
        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();

        static bool Has(string name)
        {
            if (families == null)
            {
                families = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                try { foreach (var f in FontFamily.Families) families.Add(f.Name); } catch { }
            }
            return families.Contains(name);
        }

        public static Font F(float pt, bool semibold = false)
        {
            string key = pt + (semibold ? "s" : "r");
            Font f;
            if (fonts.TryGetValue(key, out f)) return f;
            if (semibold && Has("Segoe UI Semibold")) f = new Font("Segoe UI Semibold", pt);
            else if (Has("Segoe UI")) f = new Font("Segoe UI", pt, semibold ? FontStyle.Bold : FontStyle.Regular);
            else f = new Font(FontFamily.GenericSansSerif, pt * 0.92f, semibold ? FontStyle.Bold : FontStyle.Regular);
            fonts[key] = f;
            return f;
        }

        // ---------- Dessin ----------

        public static float ScaleOf(Control c)
        {
            try { using (var g = c.CreateGraphics()) return Math.Max(1f, g.DpiX / 96f); }
            catch { return 1f; }
        }

        public static void Smooth(Graphics g, bool clearType = true)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = clearType ? TextRenderingHint.ClearTypeGridFit : TextRenderingHint.AntiAliasGridFit;
        }

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            if (d <= 0.5f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void FillRound(Graphics g, RectangleF r, float rad, Color c)
        {
            using (var p = Round(r, rad)) using (var b = new SolidBrush(c)) g.FillPath(b, p);
        }

        public static void StrokeRound(Graphics g, RectangleF r, float rad, Color c, float w)
        {
            using (var p = Round(r, rad)) using (var pen = new Pen(c, w)) g.DrawPath(pen, p);
        }

        public static void DrawText(Graphics g, string s, Font f, Color c, RectangleF r,
            StringAlignment h = StringAlignment.Near, StringAlignment v = StringAlignment.Near, bool wrap = false)
        {
            using (var sf = (StringFormat)StringFormat.GenericTypographic.Clone())
            using (var b = new SolidBrush(c))
            {
                if (!wrap) sf.FormatFlags |= StringFormatFlags.NoWrap;
                sf.Alignment = h;
                sf.LineAlignment = v;
                sf.Trimming = StringTrimming.EllipsisCharacter;
                g.DrawString(s, f, b, r, sf);
            }
        }

        public static SizeF Measure(Graphics g, string s, Font f)
        {
            using (var sf = new StringFormat(StringFormat.GenericTypographic))
            {
                sf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                return g.MeasureString(s, f, 10000, sf);
            }
        }

        /// <summary>Pictogramme du mode : réduction = noyau dans une bulle fermée, ambiant = ondes qui traversent, désactivé = anneau vide.</summary>
        public static void Glyph(Graphics g, NoiseMode m, RectangleF r, Color c, float stroke = -1)
        {
            float w = Math.Min(r.Width, r.Height);
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
            if (stroke < 0) stroke = Math.Max(1.25f, w * 0.085f);
            using (var pen = new Pen(c, stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var br = new SolidBrush(c))
            {
                float core = w * 0.15f;
                switch (m)
                {
                    case NoiseMode.Anc:
                        g.FillEllipse(br, cx - core, cy - core, core * 2, core * 2);
                        float ring = w * 0.38f;
                        g.DrawEllipse(pen, cx - ring, cy - ring, ring * 2, ring * 2);
                        break;
                    case NoiseMode.Ambient:
                        g.FillEllipse(br, cx - core, cy - core, core * 2, core * 2);
                        foreach (float rr in new[] { w * 0.29f, w * 0.44f })
                        {
                            g.DrawArc(pen, cx - rr, cy - rr, rr * 2, rr * 2, -38, 76);
                            g.DrawArc(pen, cx - rr, cy - rr, rr * 2, rr * 2, 142, 76);
                        }
                        break;
                    default:
                        float o = w * 0.22f;
                        g.DrawEllipse(pen, cx - o, cy - o, o * 2, o * 2);
                        break;
                }
            }
        }

        /// <summary>Icône de réglages (curseurs).</summary>
        public static void Sliders(Graphics g, RectangleF r, Color c, float stroke)
        {
            using (var pen = new Pen(c, stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var bg = new SolidBrush(Bg))
            {
                float x0 = r.X + r.Width * 0.18f, x1 = r.Right - r.Width * 0.18f;
                float[] ys = { r.Y + r.Height * 0.32f, r.Y + r.Height * 0.68f };
                float[] ks = { r.X + r.Width * 0.62f, r.X + r.Width * 0.38f };
                float kr = r.Width * 0.11f;
                for (int i = 0; i < 2; i++)
                {
                    g.DrawLine(pen, x0, ys[i], x1, ys[i]);
                    g.FillEllipse(bg, ks[i] - kr, ys[i] - kr, kr * 2, kr * 2);
                    g.DrawEllipse(pen, ks[i] - kr, ys[i] - kr, kr * 2, kr * 2);
                }
            }
        }

        public static void Bolt(Graphics g, RectangleF r, Color c)
        {
            var pts = new[]
            {
                new PointF(r.X + r.Width * 0.58f, r.Y),
                new PointF(r.X + r.Width * 0.12f, r.Y + r.Height * 0.58f),
                new PointF(r.X + r.Width * 0.48f, r.Y + r.Height * 0.58f),
                new PointF(r.X + r.Width * 0.38f, r.Bottom),
                new PointF(r.X + r.Width * 0.88f, r.Y + r.Height * 0.40f),
                new PointF(r.X + r.Width * 0.52f, r.Y + r.Height * 0.40f)
            };
            using (var b = new SolidBrush(c)) g.FillPolygon(b, pts);
        }

        /// <summary>Touches de clavier dessinées (« Ctrl » « Alt » « N »), renvoie la largeur utilisée.</summary>
        public static float Keycaps(Graphics g, List<string> parts, Font f, float x, float y, float h, float s, bool draw = true)
        {
            float start = x;
            float pad = 7 * s, gap = 5 * s;
            foreach (var p in parts)
            {
                var sz = Measure(g, p, f);
                float w = Math.Max(h, sz.Width + pad * 2);
                if (draw)
                {
                    var r = new RectangleF(x, y, w, h);
                    FillRound(g, r, 5 * s, Card2);
                    StrokeRound(g, r, 5 * s, Line, 1f * s);
                    DrawText(g, p, f, Text, r, StringAlignment.Center, StringAlignment.Center);
                }
                x += w + gap;
            }
            return x - start - gap;
        }

        public static bool LightTaskbar()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    var v = k == null ? null : k.GetValue("SystemUsesLightTheme");
                    return v is int && (int)v == 1;
                }
            }
            catch { return false; }
        }

        /// <summary>Icône de la zone de notification pour le mode courant.</summary>
        public static Bitmap TrayBitmap(NoiseMode m, bool connected, int size)
        {
            var bmp = new Bitmap(size, size);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);
                var fg = LightTaskbar() ? Color.FromArgb(28, 28, 28) : Color.White;
                if (!connected) fg = Alpha(fg, 110);
                float inset = size * 0.04f;
                Glyph(g, connected ? m : NoiseMode.Off, new RectangleF(inset, inset, size - inset * 2, size - inset * 2), fg, Math.Max(1.3f, size * 0.09f));
                if (connected && m != NoiseMode.Off)
                {
                    // Petite pastille de couleur du mode, en bas à droite.
                    float d = size * 0.34f;
                    using (var b = new SolidBrush(ModeColor(m)))
                    using (var edge = new SolidBrush(LightTaskbar() ? Color.White : Color.FromArgb(32, 32, 32)))
                    {
                        g.FillEllipse(edge, size - d - 0.5f, size - d - 0.5f, d + 1, d + 1);
                        g.FillEllipse(b, size - d, size - d, d, d);
                    }
                }
            }
            return bmp;
        }

        public static Bitmap MenuGlyph(NoiseMode m, int size)
        {
            var bmp = new Bitmap(size, size);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                Glyph(g, m, new RectangleF(1, 1, size - 2, size - 2), ModeColor(m), Math.Max(1.3f, size * 0.09f));
            }
            return bmp;
        }
    }

    static class Native
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr hWnd, int id, int fsModifiers, int vk);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr hIcon);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);

        public static bool IsWindows { get { return Environment.OSVersion.Platform == PlatformID.Win32NT; } }

        public static void DpiAware()
        {
            if (!IsWindows) return;
            try { SetProcessDPIAware(); } catch { }
        }

        public static void RoundCorners(IntPtr hwnd)
        {
            if (!IsWindows) return;
            try { int pref = 2; DwmSetWindowAttribute(hwnd, 33, ref pref, 4); } catch { }
        }

        public static void DarkTitleBar(IntPtr hwnd)
        {
            if (!IsWindows) return;
            try
            {
                int on = 1;
                DwmSetWindowAttribute(hwnd, 20, ref on, 4);
                int col = Theme.Bg.R | (Theme.Bg.G << 8) | (Theme.Bg.B << 16);
                DwmSetWindowAttribute(hwnd, 35, ref col, 4);
            }
            catch { }
        }
    }
}

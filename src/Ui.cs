using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace PowerTimer
{
    internal static class Ui
    {
        public static float Scale = 1f;

        public static readonly Color BgTop = Color.FromArgb(8, 12, 24);
        public static readonly Color BgBottom = Color.FromArgb(14, 22, 42);
        public static readonly Color Surface = Color.FromArgb(17, 25, 43);
        public static readonly Color SurfaceHi = Color.FromArgb(24, 35, 59);
        public static readonly Color SurfaceSunken = Color.FromArgb(11, 18, 33);
        public static readonly Color Border = Color.FromArgb(35, 48, 74);
        public static readonly Color BorderHi = Color.FromArgb(57, 75, 108);
        public static readonly Color Text = Color.FromArgb(243, 246, 252);
        public static readonly Color TextSoft = Color.FromArgb(203, 213, 232);
        public static readonly Color Muted = Color.FromArgb(143, 158, 185);
        public static readonly Color Dim = Color.FromArgb(92, 106, 134);
        public static readonly Color TextDim = Color.FromArgb(92, 106, 134);
        public static readonly Color Mint = Color.FromArgb(94, 234, 212);
        public static readonly Color Coral = Color.FromArgb(255, 126, 107);
        public static readonly Color Sky = Color.FromArgb(115, 169, 255);
        public static readonly Color Violet = Color.FromArgb(180, 155, 255);
        public static readonly Color Amber = Color.FromArgb(255, 194, 102);
        public static readonly Color Danger = Color.FromArgb(255, 107, 107);
        public static readonly Color Ink = Color.FromArgb(6, 16, 24);

        private static readonly Dictionary<string, Font> FontCache = new Dictionary<string, Font>();
        private static string _uiFamily;
        private static string _numFamily;

        public static void Initialize()
        {
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
            {
                Scale = Math.Max(1f, g.DpiX / 96f);
            }
            _uiFamily = ResolveFamily("Microsoft YaHei UI", "Segoe UI");
            _numFamily = ResolveFamily("Segoe UI", "Arial");
        }

        private static string ResolveFamily(string preferred, string fallback)
        {
            try
            {
                using (Font test = new Font(preferred, 10f))
                {
                    if (string.Equals(test.Name, preferred, StringComparison.OrdinalIgnoreCase)) return preferred;
                }
            }
            catch { }
            return fallback;
        }

        public static Font GetFont(float size, FontStyle style = FontStyle.Regular)
        {
            if (_uiFamily == null) Initialize();
            string key = "ui|" + size.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + "|" + (int)style;
            Font font;
            if (!FontCache.TryGetValue(key, out font))
            {
                font = new Font(_uiFamily, size, style, GraphicsUnit.Point);
                FontCache[key] = font;
            }
            return font;
        }

        public static Font NumFont(float size, FontStyle style = FontStyle.Regular)
        {
            if (_numFamily == null) Initialize();
            string key = "num|" + size.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + "|" + (int)style;
            Font font;
            if (!FontCache.TryGetValue(key, out font))
            {
                font = new Font(_numFamily, size, style, GraphicsUnit.Point);
                FontCache[key] = font;
            }
            return font;
        }

        public static int S(float value) { return (int)Math.Round(value * Scale); }
        public static float F(float value) { return value * Scale; }
        public static Rectangle R(float w, float h) { return new Rectangle(0, 0, S(w), S(h)); }
        public static Size Sz(float w, float h) { return new Size(S(w), S(h)); }
        public static Rectangle R(float x, float y, float w, float h) { return new Rectangle(S(x), S(y), S(w), S(h)); }
        public static RectangleF RF(float x, float y, float w, float h) { return new RectangleF(F(x), F(y), F(w), F(h)); }

        public static Color A(Color color, int alpha)
        {
            if (alpha < 0) alpha = 0;
            if (alpha > 255) alpha = 255;
            return Color.FromArgb(alpha, color.R, color.G, color.B);
        }

        public static Color Mix(Color a, Color b, float amount)
        {
            if (amount < 0) amount = 0;
            if (amount > 1) amount = 1;
            return Color.FromArgb(
                (int)Math.Round(a.A + (b.A - a.A) * amount),
                (int)Math.Round(a.R + (b.R - a.R) * amount),
                (int)Math.Round(a.G + (b.G - a.G) * amount),
                (int)Math.Round(a.B + (b.B - a.B) * amount));
        }

        public static Color ActionColor(PowerAction action)
        {
            switch (action)
            {
                case PowerAction.Sleep: return Sky;
                case PowerAction.Hibernate: return Violet;
                default: return Coral;
            }
        }

        public static GraphicsPath RoundPath(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float max = Math.Min(rect.Width, rect.Height) / 2f;
            if (radius > max) radius = max;
            if (radius <= 0.5f)
            {
                path.AddRectangle(rect);
                return path;
            }
            float d = radius * 2f;
            path.AddArc(rect.X, rect.Y, d, d, 180f, 90f);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270f, 90f);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0f, 90f);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        public static void FillRound(Graphics g, Color color, RectangleF rect, float radius)
        {
            using (GraphicsPath path = RoundPath(rect, radius))
            using (SolidBrush brush = new SolidBrush(color))
            {
                g.FillPath(brush, path);
            }
        }

        public static void FillRoundGradient(Graphics g, RectangleF rect, float radius, Color top, Color bottom)
        {
            using (GraphicsPath path = RoundPath(rect, radius))
            using (LinearGradientBrush brush = new LinearGradientBrush(rect, top, bottom, 90f))
            {
                brush.WrapMode = WrapMode.TileFlipXY;
                g.FillPath(brush, path);
            }
        }

        public static void DrawRound(Graphics g, Color color, float width, RectangleF rect, float radius)
        {
            using (GraphicsPath path = RoundPath(rect, radius))
            using (Pen pen = new Pen(color, width))
            {
                pen.Alignment = PenAlignment.Center;
                g.DrawPath(pen, path);
            }
        }

        public static void DrawText(Graphics g, string text, Font font, Color color, RectangleF rect, StringAlignment h = StringAlignment.Near, StringAlignment v = StringAlignment.Near)
        {
            using (StringFormat sf = (StringFormat)StringFormat.GenericTypographic.Clone())
            using (SolidBrush brush = new SolidBrush(color))
            {
                sf.Alignment = h;
                sf.LineAlignment = v;
                sf.FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip | StringFormatFlags.MeasureTrailingSpaces;
                sf.Trimming = StringTrimming.None;
                g.DrawString(text, font, brush, rect, sf);
            }
        }

        public static void DrawWrapped(Graphics g, string text, Font font, Color color, RectangleF rect, StringAlignment h = StringAlignment.Near, StringAlignment v = StringAlignment.Near)
        {
            using (StringFormat sf = new StringFormat())
            using (SolidBrush brush = new SolidBrush(color))
            {
                sf.Alignment = h;
                sf.LineAlignment = v;
                sf.Trimming = StringTrimming.None;
                sf.FormatFlags = StringFormatFlags.LineLimit;
                g.DrawString(text, font, brush, rect, sf);
            }
        }

        public static void SetQuality(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        }
    }

    internal static class Icons
    {
        public static void DrawAction(Graphics g, PowerAction action, RectangleF rect, Color color)
        {
            switch (action)
            {
                case PowerAction.Sleep: DrawMoon(g, rect, color); break;
                case PowerAction.Hibernate: DrawHibernate(g, rect, color); break;
                default: DrawPower(g, rect, color); break;
            }
        }

        public static void DrawPower(Graphics g, RectangleF r, Color color, float stroke = 2.2f)
        {
            using (Pen pen = new Pen(color, Ui.F(stroke)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                float cx = r.X + r.Width / 2f;
                float cy = r.Y + r.Height / 2f + r.Height * 0.04f;
                float rad = Math.Min(r.Width, r.Height) * 0.42f;
                RectangleF arc = new RectangleF(cx - rad, cy - rad, rad * 2f, rad * 2f);
                g.DrawArc(pen, arc, -50f, 280f);
                g.DrawLine(pen, cx, cy - rad * 1.04f, cx, cy - rad * 0.12f);
            }
        }

        private static GraphicsPath CreateCrescent(RectangleF r)
        {
            float R = Math.Min(r.Width, r.Height) * 0.46f;
            float cx = r.X + r.Width / 2f - R * 0.08f;
            float cy = r.Y + r.Height / 2f;
            float d = 0.48f * R;
            float ri = 0.84f * R;
            RectangleF outer = new RectangleF(cx - R, cy - R, 2f * R, 2f * R);
            RectangleF inner = new RectangleF(cx + d - ri, cy - ri, 2f * ri, 2f * ri);
            double cosO = (R * R + d * d - ri * ri) / (2.0 * R * d);
            float angO = (float)(Math.Acos(cosO) * 180.0 / Math.PI);
            double cosI = ((R * cosO) - d) / ri;
            float angI = (float)(Math.Acos(cosI) * 180.0 / Math.PI);
            float startO = angO;
            float sweepO = 360f - 2f * angO;
            float startI = 360f - angI;
            float sweepI = -(360f - 2f * angI);
            GraphicsPath path = new GraphicsPath();
            path.AddArc(outer, startO, sweepO);
            path.AddArc(inner, startI, sweepI);
            path.CloseFigure();
            return path;
        }

        public static void DrawMoon(Graphics g, RectangleF r, Color color)
        {
            using (GraphicsPath path = CreateCrescent(r))
            using (SolidBrush brush = new SolidBrush(color))
            {
                g.FillPath(brush, path);
            }
        }

        public static void DrawHibernate(Graphics g, RectangleF r, Color color)
        {
            float baseH = r.Height / Ui.Scale;
            Font big = Ui.NumFont(baseH * 0.47f, FontStyle.Bold);
            Font small = Ui.NumFont(baseH * 0.30f, FontStyle.Bold);
            RectangleF bigRect = new RectangleF(r.X + r.Width * 0.28f, r.Y - r.Height * 0.14f, r.Width * 0.74f, r.Height * 0.82f);
            RectangleF smallRect = new RectangleF(r.X + r.Width * 0.00f, r.Y + r.Height * 0.28f, r.Width * 0.56f, r.Height * 0.72f);
            Ui.DrawText(g, "Z", big, color, bigRect, StringAlignment.Center, StringAlignment.Center);
            Ui.DrawText(g, "z", small, color, smallRect, StringAlignment.Center, StringAlignment.Center);
        }

        public static void DrawCheck(Graphics g, RectangleF r, Color color, float stroke = 2f)
        {
            using (Pen pen = new Pen(color, Ui.F(stroke)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                PointF[] pts = new PointF[]
                {
                    new PointF(r.X + r.Width * 0.16f, r.Y + r.Height * 0.52f),
                    new PointF(r.X + r.Width * 0.42f, r.Y + r.Height * 0.76f),
                    new PointF(r.X + r.Width * 0.86f, r.Y + r.Height * 0.26f)
                };
                g.DrawLines(pen, pts);
            }
        }

        public static void DrawPlusMinus(Graphics g, RectangleF r, Color color, bool plus)
        {
            using (Pen pen = new Pen(color, Ui.F(1.9f)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                float cx = r.X + r.Width / 2f;
                float cy = r.Y + r.Height / 2f;
                float half = Math.Min(r.Width, r.Height) * 0.22f;
                g.DrawLine(pen, cx - half, cy, cx + half, cy);
                if (plus) g.DrawLine(pen, cx, cy - half, cx, cy + half);
            }
        }

        public static void DrawClock(Graphics g, RectangleF r, Color color, float stroke = 1.6f)
        {
            using (Pen pen = new Pen(color, Ui.F(stroke)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                float cx = r.X + r.Width / 2f;
                float cy = r.Y + r.Height / 2f;
                float rad = Math.Min(r.Width, r.Height) * 0.40f;
                g.DrawEllipse(pen, cx - rad, cy - rad, rad * 2f, rad * 2f);
                g.DrawLine(pen, cx, cy, cx, cy - rad * 0.56f);
                g.DrawLine(pen, cx, cy, cx + rad * 0.44f, cy + rad * 0.18f);
            }
        }

        public static void DrawShield(Graphics g, RectangleF r, Color color, Color markColor)
        {
            float x = r.X, y = r.Y, w = r.Width, h = r.Height;
            using (GraphicsPath path = new GraphicsPath())
            using (SolidBrush fill = new SolidBrush(Ui.A(color, 42)))
            using (Pen pen = new Pen(Ui.A(color, 190), Ui.F(1.5f)))
            {
                pen.LineJoin = LineJoin.Round;
                path.AddLines(new PointF[]
                {
                    new PointF(x + w * 0.50f, y + h * 0.06f),
                    new PointF(x + w * 0.88f, y + h * 0.20f),
                    new PointF(x + w * 0.84f, y + h * 0.58f),
                    new PointF(x + w * 0.68f, y + h * 0.82f),
                    new PointF(x + w * 0.50f, y + h * 0.94f),
                    new PointF(x + w * 0.32f, y + h * 0.82f),
                    new PointF(x + w * 0.16f, y + h * 0.58f),
                    new PointF(x + w * 0.12f, y + h * 0.20f)
                });
                path.CloseFigure();
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
            DrawCheck(g, new RectangleF(x + w * 0.27f, y + h * 0.30f, w * 0.46f, h * 0.38f), markColor, 1.8f);
        }

        public static void DrawAlert(Graphics g, RectangleF r, Color color)
        {
            using (Pen pen = new Pen(color, Ui.F(2f)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                float cx = r.X + r.Width / 2f;
                float cy = r.Y + r.Height / 2f;
                float rad = Math.Min(r.Width, r.Height) * 0.42f;
                g.DrawEllipse(pen, cx - rad, cy - rad, rad * 2f, rad * 2f);
                g.DrawLine(pen, cx, cy - rad * 0.50f, cx, cy + rad * 0.10f);
                g.DrawLine(pen, cx, cy + rad * 0.48f, cx, cy + rad * 0.50f);
            }
        }

        public static void DrawArrow(Graphics g, RectangleF r, Color color, float stroke = 2f)
        {
            using (Pen pen = new Pen(color, Ui.F(stroke)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                float cx = r.X + r.Width / 2f;
                float cy = r.Y + r.Height / 2f;
                g.DrawLine(pen, cx - r.Width * 0.26f, cy, cx + r.Width * 0.26f, cy);
                g.DrawLines(pen, new PointF[]
                {
                    new PointF(cx + r.Width * 0.04f, cy - r.Height * 0.20f),
                    new PointF(cx + r.Width * 0.26f, cy),
                    new PointF(cx + r.Width * 0.04f, cy + r.Height * 0.20f)
                });
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PS5DebugToast
{
    internal static class IconStore
    {
        public static readonly string[] EmbeddedNames = new string[]
        {
            "trophy", "gamepad-2", "terminal", "cpu", "shield-x",
            "video", "users", "bell", "sparkles", "list-ordered",
            "ban", "download", "mic", "cloud",
            "wifi", "star", "send", "play", "square", "refresh-cw", "zap", "clock"
        };

        private static readonly Dictionary<string, Bitmap> RawCache = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Bitmap> TintCache = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        private static readonly object CacheLock = new object();

        public static int VerifyAllEmbedded()
        {
            int count = 0;
            for (int i = 0; i < EmbeddedNames.Length; i++)
            {
                Bitmap bmp = GetRaw(EmbeddedNames[i]);
                if (bmp == null)
                {
                    throw new InvalidOperationException("Missing embedded icon resource: " + EmbeddedNames[i] + ".png");
                }
                count++;
            }
            return count;
        }

        private static Bitmap GetRaw(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }
            lock (CacheLock)
            {
                Bitmap cached;
                if (RawCache.TryGetValue(name, out cached))
                {
                    return cached;
                }
                Assembly asm = Assembly.GetExecutingAssembly();
                string resName = name + ".png";
                using (Stream s = asm.GetManifestResourceStream(resName))
                {
                    if (s == null)
                    {
                        return null;
                    }
                    using (Bitmap loaded = new Bitmap(s))
                    {
                        Bitmap copy = new Bitmap(loaded.Width, loaded.Height, PixelFormat.Format32bppArgb);
                        using (Graphics g = Graphics.FromImage(copy))
                        {
                            g.DrawImage(loaded, 0, 0, loaded.Width, loaded.Height);
                        }
                        RawCache[name] = copy;
                        return copy;
                    }
                }
            }
        }

        public static Bitmap GetTinted(string name, Color color)
        {
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }
            string key = string.Format("{0}|{1:X8}", name, color.ToArgb());
            lock (CacheLock)
            {
                Bitmap cached;
                if (TintCache.TryGetValue(key, out cached))
                {
                    return cached;
                }
                Bitmap raw = GetRaw(name);
                if (raw == null)
                {
                    return null;
                }
                Bitmap tinted = new Bitmap(raw.Width, raw.Height, PixelFormat.Format32bppArgb);
                float r = color.R / 255f;
                float g = color.G / 255f;
                float b = color.B / 255f;
                float[][] matrix = new float[][]
                {
                    new float[] { r, 0f, 0f, 0f, 0f },
                    new float[] { 0f, g, 0f, 0f, 0f },
                    new float[] { 0f, 0f, b, 0f, 0f },
                    new float[] { 0f, 0f, 0f, 1f, 0f },
                    new float[] { 0f, 0f, 0f, 0f, 1f }
                };
                using (Graphics gr = Graphics.FromImage(tinted))
                using (ImageAttributes attrs = new ImageAttributes())
                {
                    attrs.SetColorMatrix(new ColorMatrix(matrix));
                    gr.DrawImage(
                        raw,
                        new Rectangle(0, 0, raw.Width, raw.Height),
                        0, 0, raw.Width, raw.Height,
                        GraphicsUnit.Pixel,
                        attrs);
                }
                TintCache[key] = tinted;
                return tinted;
            }
        }
    }

    internal static class Theme
    {
        public static float Scale = 1.0f;

        // PlayStation-inspired deep slate palette
        public static readonly Color BgWindow = Color.FromArgb(0x0B, 0x0F, 0x16);
        public static readonly Color BgHeader = Color.FromArgb(0x10, 0x15, 0x1F);
        public static readonly Color BgCard = Color.FromArgb(0x15, 0x1B, 0x26);
        public static readonly Color BgCardAlt = Color.FromArgb(0x12, 0x17, 0x21);
        public static readonly Color BgCardHover = Color.FromArgb(0x1C, 0x24, 0x33);
        public static readonly Color BgCardPress = Color.FromArgb(0x23, 0x2D, 0x40);
        public static readonly Color BgInput = Color.FromArgb(0x1D, 0x25, 0x34);
        public static readonly Color BgDisabled = Color.FromArgb(0x1A, 0x20, 0x2C);
        public static readonly Color BorderSubtle = Color.FromArgb(0x2A, 0x34, 0x47);
        public static readonly Color BorderStrong = Color.FromArgb(0x3B, 0x48, 0x62);
        public static readonly Color TextPrimary = Color.FromArgb(0xF1, 0xF5, 0xF9);
        public static readonly Color TextSecondary = Color.FromArgb(0xCB, 0xD5, 0xE1);
        public static readonly Color TextMuted = Color.FromArgb(0x8E, 0x9E, 0xB5);
        public static readonly Color TextDisabled = Color.FromArgb(0x55, 0x62, 0x76);

        public static readonly Color AccentBlue = Color.FromArgb(0x00, 0x70, 0xD1);
        public static readonly Color AccentBlueHover = Color.FromArgb(0x2E, 0x8B, 0xFF);
        public static readonly Color AccentTeal = Color.FromArgb(0x14, 0xB8, 0xA6);
        public static readonly Color StatusGreen = Color.FromArgb(0x22, 0xC5, 0x5E);
        public static readonly Color StatusGreenBg = Color.FromArgb(0x10, 0x2C, 0x1D);
        public static readonly Color StatusRed = Color.FromArgb(0xEF, 0x44, 0x44);
        public static readonly Color StatusRedBg = Color.FromArgb(0x36, 0x15, 0x18);
        public static readonly Color StatusAmber = Color.FromArgb(0xF5, 0x9E, 0x0B);
        public static readonly Color StatusAmberBg = Color.FromArgb(0x33, 0x24, 0x0E);
        public static readonly Color StatusPurple = Color.FromArgb(0xA8, 0x55, 0xF7);

        public static readonly Color TrophyGold = Color.FromArgb(0xFB, 0xBF, 0x24);
        public static readonly Color TrophySilver = Color.FromArgb(0xCB, 0xD5, 0xE1);
        public static readonly Color TrophyBronze = Color.FromArgb(0xD9, 0x77, 0x36);
        public static readonly Color TrophyPlatinum = Color.FromArgb(0x7D, 0xD3, 0xFC);

        public static readonly Color ToastGlassBg = Color.FromArgb(0x1D, 0x24, 0x32);
        public static readonly Color TvStageTop = Color.FromArgb(0x09, 0x10, 0x1E);
        public static readonly Color TvStageBot = Color.FromArgb(0x13, 0x1F, 0x36);

        public static void InitializeDpi()
        {
            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    float scale = g.DpiX / 96.0f;
                    Scale = scale < 1.0f ? 1.0f : scale;
                }
            }
            catch
            {
                Scale = 1.0f;
            }
        }

        public static int S(int logicalPx)
        {
            return (int)Math.Round(logicalPx * Scale);
        }

        public static float SF(float logicalPx)
        {
            return logicalPx * Scale;
        }

        public static Padding SPad(int left, int top, int right, int bottom)
        {
            return new Padding(S(left), S(top), S(right), S(bottom));
        }

        public static int MeasureTextWidth(string text, Font font)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0;
            }
            Size sz = TextRenderer.MeasureText(text, font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            return sz.Width;
        }

        public static int MeasureButtonWidth(string text, Font font, int minLogicalWidth, int extraLogicalPad)
        {
            int minW = S(minLogicalWidth);
            int needed = MeasureTextWidth(text, font) + S(extraLogicalPad);
            return needed > minW ? needed : minW;
        }

        public static Color Blend(Color a, Color b, float t)
        {
            if (t < 0f) { t = 0f; }
            if (t > 1f) { t = 1f; }
            int r = (int)Math.Round(a.R + (b.R - a.R) * t);
            int g = (int)Math.Round(a.G + (b.G - a.G) * t);
            int bl = (int)Math.Round(a.B + (b.B - a.B) * t);
            return Color.FromArgb(255, Math.Max(0, Math.Min(255, r)), Math.Max(0, Math.Min(255, g)), Math.Max(0, Math.Min(255, bl)));
        }

        public static Color WithAlpha(Color c, int alpha)
        {
            return Color.FromArgb(Math.Max(0, Math.Min(255, alpha)), c.R, c.G, c.B);
        }

        public static Color CategoryColor(string category)
        {
            if (category == PresetCatalog.CatFavorites) { return TrophyGold; }
            if (category == PresetCatalog.CatFakeTrophies) { return TrophyGold; }
            if (category == PresetCatalog.CatFakeSystem) { return StatusAmber; }
            if (category == PresetCatalog.CatKernelCrash) { return AccentBlueHover; }
            if (category == PresetCatalog.CatHardwareFan) { return StatusRed; }
            if (category == PresetCatalog.CatCaptureLive) { return Color.FromArgb(0xEC, 0x48, 0x99); }
            if (category == PresetCatalog.CatSocialPsn) { return StatusPurple; }
            if (category == PresetCatalog.CatGamingSaves) { return StatusGreen; }
            if (category == PresetCatalog.CatCustom) { return AccentTeal; }
            return AccentBlue;
        }

        public static string CategoryLucideIcon(string category)
        {
            if (category == PresetCatalog.CatFavorites) { return "star"; }
            if (category == PresetCatalog.CatFakeTrophies) { return "trophy"; }
            if (category == PresetCatalog.CatFakeSystem) { return "download"; }
            if (category == PresetCatalog.CatKernelCrash) { return "terminal"; }
            if (category == PresetCatalog.CatHardwareFan) { return "cpu"; }
            if (category == PresetCatalog.CatCaptureLive) { return "video"; }
            if (category == PresetCatalog.CatSocialPsn) { return "users"; }
            if (category == PresetCatalog.CatGamingSaves) { return "gamepad-2"; }
            if (category == PresetCatalog.CatCustom) { return "sparkles"; }
            return "bell";
        }

        public static LinearGradientBrush SafeLinearGradient(Rectangle rect, Color start, Color end, float angle)
        {
            Rectangle safe = rect;
            if (safe.Width < 1) { safe.Width = 1; }
            if (safe.Height < 1) { safe.Height = 1; }
            return new LinearGradientBrush(safe, start, end, angle);
        }

        public static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                path.AddRectangle(new Rectangle(bounds.X, bounds.Y, Math.Max(1, bounds.Width), Math.Max(1, bounds.Height)));
                return path;
            }
            int diameter = radius * 2;
            if (diameter <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }
            if (diameter > bounds.Width) { diameter = bounds.Width; }
            if (diameter > bounds.Height) { diameter = bounds.Height; }
            Rectangle arc = new Rectangle(bounds.X, bounds.Y, diameter, diameter);
            path.AddArc(arc, 180, 90);
            arc.X = bounds.Right - diameter;
            path.AddArc(arc, 270, 90);
            arc.Y = bounds.Bottom - diameter;
            path.AddArc(arc, 0, 90);
            arc.X = bounds.Left;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal static class NativeMethods
    {
        private const int EM_SETCUEBANNER = 0x1501;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        [DllImport("uxtheme.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
        public static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string pszSubIdList);

        public static void SetDarkScrollbars(Control ctrl)
        {
            if (ctrl == null) { return; }
            Action apply = delegate()
            {
                try
                {
                    if (ctrl.IsHandleCreated)
                    {
                        SetWindowTheme(ctrl.Handle, "DarkMode_Explorer", null);
                    }
                }
                catch
                {
                    // Older Windows builds ignore DarkMode_Explorer gracefully.
                }
            };
            if (ctrl.IsHandleCreated)
            {
                apply();
            }
            else
            {
                ctrl.HandleCreated += delegate(object s, EventArgs e) { apply(); };
            }
        }

        public static void SetCueBanner(TextBox tb, string text)
        {
            if (tb == null) { return; }
            try
            {
                if (tb.IsHandleCreated)
                {
                    SendMessage(tb.Handle, EM_SETCUEBANNER, (IntPtr)1, text);
                }
                else
                {
                    tb.HandleCreated += delegate(object sender, EventArgs e)
                    {
                        try
                        {
                            SendMessage(tb.Handle, EM_SETCUEBANNER, (IntPtr)1, text);
                        }
                        catch { }
                    };
                }
            }
            catch { }
        }
    }
}

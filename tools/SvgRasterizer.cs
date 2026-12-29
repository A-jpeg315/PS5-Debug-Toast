using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Xml;

public static class SvgRasterizer
{
    private static readonly HashSet<string> AllowedElements = new HashSet<string>(StringComparer.Ordinal)
    {
        "svg", "path", "line", "rect", "circle", "polyline", "polygon"
    };

    public static void ValidateSvgFile(string svgPath)
    {
        XmlReaderSettings settings = new XmlReaderSettings();
        settings.DtdProcessing = DtdProcessing.Prohibit;
        settings.XmlResolver = null;
        settings.MaxCharactersInDocument = 65536;

        using (FileStream fs = File.OpenRead(svgPath))
        using (XmlReader reader = XmlReader.Create(fs, settings))
        {
            bool sawRoot = false;
            while (reader.Read())
            {
                if (reader.NodeType == XmlNodeType.Element)
                {
                    string name = reader.LocalName;
                    if (!sawRoot)
                    {
                        if (!string.Equals(name, "svg", StringComparison.Ordinal))
                        {
                            throw new InvalidDataException("Root element is not <svg>: " + name);
                        }
                        sawRoot = true;
                    }
                    if (!AllowedElements.Contains(name))
                    {
                        throw new InvalidDataException("Disallowed SVG element: " + name);
                    }
                    if (reader.HasAttributes)
                    {
                        while (reader.MoveToNextAttribute())
                        {
                            string attrName = reader.Name.ToLowerInvariant();
                            string attrVal = (reader.Value ?? "").ToLowerInvariant();
                            if (attrName.StartsWith("on"))
                            {
                                throw new InvalidDataException("Disallowed event attribute: " + attrName);
                            }
                            if (attrVal.Contains("javascript:") || attrVal.Contains("data:"))
                            {
                                throw new InvalidDataException("Disallowed URI scheme in attribute: " + attrName);
                            }
                            if (attrName != "xmlns" && (attrVal.Contains("http://") || attrVal.Contains("https://")))
                            {
                                throw new InvalidDataException("External URL reference disallowed in attribute: " + attrName);
                            }
                        }
                        reader.MoveToElement();
                    }
                }
            }
            if (!sawRoot)
            {
                throw new InvalidDataException("Empty SVG file: " + svgPath);
            }
        }
    }

    public static void RenderSvgToPng(string svgPath, string pngPath, int size, Color strokeColor)
    {
        ValidateSvgFile(svgPath);

        XmlDocument doc = new XmlDocument();
        doc.XmlResolver = null;
        XmlReaderSettings settings = new XmlReaderSettings();
        settings.DtdProcessing = DtdProcessing.Prohibit;
        settings.XmlResolver = null;
        using (FileStream fs = File.OpenRead(svgPath))
        using (XmlReader reader = XmlReader.Create(fs, settings))
        {
            doc.Load(reader);
        }

        XmlElement root = doc.DocumentElement;
        float vbW = 24f;
        float vbH = 24f;
        string vb = root.GetAttribute("viewBox");
        if (!string.IsNullOrEmpty(vb))
        {
            string[] parts = vb.Split(new char[] { ' ', ',', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 4)
            {
                vbW = ParseFloat(parts[2], 24f);
                vbH = ParseFloat(parts[3], 24f);
            }
        }
        float strokeWidth = ParseFloat(root.GetAttribute("stroke-width"), 2.0f);

        using (Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            float pad = size * 0.08f;
            float scale = Math.Min((size - pad * 2f) / vbW, (size - pad * 2f) / vbH);
            float offsetX = (size - vbW * scale) * 0.5f;
            float offsetY = (size - vbH * scale) * 0.5f;

            g.TranslateTransform(offsetX, offsetY);
            g.ScaleTransform(scale, scale);

            using (Pen pen = new Pen(strokeColor, strokeWidth))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;

                foreach (XmlNode node in root.ChildNodes)
                {
                    XmlElement el = node as XmlElement;
                    if (el == null)
                    {
                        continue;
                    }
                    string tag = el.LocalName;
                    if (tag == "path")
                    {
                        string d = el.GetAttribute("d");
                        if (!string.IsNullOrEmpty(d))
                        {
                            using (GraphicsPath path = ParsePath(d))
                            {
                                g.DrawPath(pen, path);
                            }
                        }
                    }
                    else if (tag == "line")
                    {
                        float x1 = ParseFloat(el.GetAttribute("x1"), 0f);
                        float y1 = ParseFloat(el.GetAttribute("y1"), 0f);
                        float x2 = ParseFloat(el.GetAttribute("x2"), 0f);
                        float y2 = ParseFloat(el.GetAttribute("y2"), 0f);
                        g.DrawLine(pen, x1, y1, x2, y2);
                    }
                    else if (tag == "circle")
                    {
                        float cx = ParseFloat(el.GetAttribute("cx"), 0f);
                        float cy = ParseFloat(el.GetAttribute("cy"), 0f);
                        float r = ParseFloat(el.GetAttribute("r"), 0f);
                        if (r > 0f)
                        {
                            g.DrawEllipse(pen, cx - r, cy - r, r * 2f, r * 2f);
                        }
                    }
                    else if (tag == "rect")
                    {
                        float x = ParseFloat(el.GetAttribute("x"), 0f);
                        float y = ParseFloat(el.GetAttribute("y"), 0f);
                        float w = ParseFloat(el.GetAttribute("width"), 0f);
                        float h = ParseFloat(el.GetAttribute("height"), 0f);
                        float rx = ParseFloat(el.GetAttribute("rx"), 0f);
                        float ry = ParseFloat(el.GetAttribute("ry"), rx);
                        if (w > 0f && h > 0f)
                        {
                            if (rx > 0f || ry > 0f)
                            {
                                using (GraphicsPath rp = RoundedRect(x, y, w, h, rx, ry))
                                {
                                    g.DrawPath(pen, rp);
                                }
                            }
                            else
                            {
                                g.DrawRectangle(pen, x, y, w, h);
                            }
                        }
                    }
                    else if (tag == "polyline" || tag == "polygon")
                    {
                        float[] nums = ParseAllNumbers(el.GetAttribute("points"));
                        if (nums.Length >= 4)
                        {
                            PointF[] pts = new PointF[nums.Length / 2];
                            for (int i = 0; i < pts.Length; i++)
                            {
                                pts[i] = new PointF(nums[i * 2], nums[i * 2 + 1]);
                            }
                            if (tag == "polygon")
                            {
                                g.DrawPolygon(pen, pts);
                            }
                            else
                            {
                                g.DrawLines(pen, pts);
                            }
                        }
                    }
                }
            }

            Directory.CreateDirectory(Path.GetDirectoryName(pngPath));
            bmp.Save(pngPath, ImageFormat.Png);
        }
    }

    public static void BuildAppIco(string iconSvgPath, string icoPath)
    {
        int[] sizes = new int[] { 16, 32, 48, 64, 128 };
        byte[][] pngFrames = new byte[sizes.Length][];

        string tempDir = Path.Combine(Path.GetTempPath(), "ps5toast_ico_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            for (int i = 0; i < sizes.Length; i++)
            {
                int sz = sizes[i];
                string glyphPath = Path.Combine(tempDir, string.Format("g_{0}.png", sz));
                int glyphSize = Math.Max(10, (int)Math.Round(sz * 0.68));
                RenderSvgToPng(iconSvgPath, glyphPath, glyphSize, Color.White);

                using (Bitmap bmp = new Bitmap(sz, sz, PixelFormat.Format32bppArgb))
                using (Graphics g = Graphics.FromImage(bmp))
                using (Image glyph = Image.FromFile(glyphPath))
                using (MemoryStream ms = new MemoryStream())
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.HighQuality;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                    float margin = sz >= 32 ? sz * 0.04f : 0f;
                    float boxW = sz - margin * 2f;
                    float radius = sz * 0.22f;
                    using (GraphicsPath bgPath = RoundedRect(margin, margin, boxW, boxW, radius, radius))
                    using (LinearGradientBrush grad = new LinearGradientBrush(
                        new RectangleF(0f, 0f, sz, sz),
                        Color.FromArgb(0x2E, 0x8B, 0xFF),
                        Color.FromArgb(0x00, 0x5A, 0xB8),
                        45f))
                    {
                        g.FillPath(grad, bgPath);
                    }

                    int gx = (sz - glyphSize) / 2;
                    int gy = (sz - glyphSize) / 2;
                    g.DrawImage(glyph, gx, gy, glyphSize, glyphSize);

                    bmp.Save(ms, ImageFormat.Png);
                    pngFrames[i] = ms.ToArray();
                }
            }
        }
        finally
        {
            try
            {
                Directory.Delete(tempDir, true);
            }
            catch
            {
                // Ignore temp cleanup failure.
            }
        }

        Directory.CreateDirectory(Path.GetDirectoryName(icoPath));
        using (FileStream fs = File.Create(icoPath))
        using (BinaryWriter bw = new BinaryWriter(fs))
        {
            bw.Write((ushort)0);
            bw.Write((ushort)1);
            bw.Write((ushort)sizes.Length);

            int offset = 6 + sizes.Length * 16;
            for (int i = 0; i < sizes.Length; i++)
            {
                byte dim = sizes[i] >= 256 ? (byte)0 : (byte)sizes[i];
                bw.Write(dim);
                bw.Write(dim);
                bw.Write((byte)0);
                bw.Write((byte)0);
                bw.Write((ushort)1);
                bw.Write((ushort)32);
                bw.Write((uint)pngFrames[i].Length);
                bw.Write((uint)offset);
                offset += pngFrames[i].Length;
            }

            for (int i = 0; i < sizes.Length; i++)
            {
                bw.Write(pngFrames[i]);
            }
        }
    }

    private static GraphicsPath RoundedRect(float x, float y, float w, float h, float rx, float ry)
    {
        GraphicsPath path = new GraphicsPath();
        rx = Math.Min(rx, w * 0.5f);
        ry = Math.Min(ry, h * 0.5f);
        if (rx <= 0f || ry <= 0f)
        {
            path.AddRectangle(new RectangleF(x, y, w, h));
            return path;
        }
        float dw = rx * 2f;
        float dh = ry * 2f;
        path.AddArc(x, y, dw, dh, 180f, 90f);
        path.AddArc(x + w - dw, y, dw, dh, 270f, 90f);
        path.AddArc(x + w - dw, y + h - dh, dw, dh, 0f, 90f);
        path.AddArc(x, y + h - dh, dw, dh, 90f, 90f);
        path.CloseFigure();
        return path;
    }

    private static float ParseFloat(string s, float fallback)
    {
        float v;
        if (!string.IsNullOrEmpty(s) && float.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v))
        {
            return v;
        }
        return fallback;
    }

    private static float[] ParseAllNumbers(string s)
    {
        List<float> list = new List<float>();
        if (string.IsNullOrEmpty(s))
        {
            return list.ToArray();
        }
        int pos = 0;
        while (pos < s.Length)
        {
            SkipWsComma(s, ref pos);
            if (pos >= s.Length)
            {
                break;
            }
            list.Add(ReadNumber(s, ref pos));
        }
        return list.ToArray();
    }

    private static GraphicsPath ParsePath(string d)
    {
        GraphicsPath path = new GraphicsPath();
        int pos = 0;
        char cmd = '\0';
        float cx = 0f, cy = 0f;
        float startX = 0f, startY = 0f;
        float lastCtrlX = 0f, lastCtrlY = 0f;
        char prevCmd = '\0';

        while (pos < d.Length)
        {
            SkipWsComma(d, ref pos);
            if (pos >= d.Length)
            {
                break;
            }

            char ch = d[pos];
            if ((ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z'))
            {
                cmd = ch;
                pos++;
            }
            else if (cmd == '\0')
            {
                break;
            }

            switch (cmd)
            {
                case 'M':
                case 'm':
                    {
                        float x = ReadNumber(d, ref pos);
                        float y = ReadNumber(d, ref pos);
                        if (cmd == 'm') { x += cx; y += cy; }
                        path.StartFigure();
                        cx = x; cy = y;
                        startX = x; startY = y;
                        prevCmd = cmd;
                        cmd = (cmd == 'M') ? 'L' : 'l';
                        break;
                    }
                case 'L':
                case 'l':
                    {
                        float x = ReadNumber(d, ref pos);
                        float y = ReadNumber(d, ref pos);
                        if (cmd == 'l') { x += cx; y += cy; }
                        path.AddLine(cx, cy, x, y);
                        cx = x; cy = y;
                        prevCmd = cmd;
                        break;
                    }
                case 'H':
                case 'h':
                    {
                        float x = ReadNumber(d, ref pos);
                        if (cmd == 'h') { x += cx; }
                        path.AddLine(cx, cy, x, cy);
                        cx = x;
                        prevCmd = cmd;
                        break;
                    }
                case 'V':
                case 'v':
                    {
                        float y = ReadNumber(d, ref pos);
                        if (cmd == 'v') { y += cy; }
                        path.AddLine(cx, cy, cx, y);
                        cy = y;
                        prevCmd = cmd;
                        break;
                    }
                case 'C':
                case 'c':
                    {
                        float x1 = ReadNumber(d, ref pos);
                        float y1 = ReadNumber(d, ref pos);
                        float x2 = ReadNumber(d, ref pos);
                        float y2 = ReadNumber(d, ref pos);
                        float x = ReadNumber(d, ref pos);
                        float y = ReadNumber(d, ref pos);
                        if (cmd == 'c')
                        {
                            x1 += cx; y1 += cy;
                            x2 += cx; y2 += cy;
                            x += cx; y += cy;
                        }
                        path.AddBezier(cx, cy, x1, y1, x2, y2, x, y);
                        lastCtrlX = x2; lastCtrlY = y2;
                        cx = x; cy = y;
                        prevCmd = cmd;
                        break;
                    }
                case 'S':
                case 's':
                    {
                        float x1 = (prevCmd == 'C' || prevCmd == 'c' || prevCmd == 'S' || prevCmd == 's')
                            ? (2f * cx - lastCtrlX) : cx;
                        float y1 = (prevCmd == 'C' || prevCmd == 'c' || prevCmd == 'S' || prevCmd == 's')
                            ? (2f * cy - lastCtrlY) : cy;
                        float x2 = ReadNumber(d, ref pos);
                        float y2 = ReadNumber(d, ref pos);
                        float x = ReadNumber(d, ref pos);
                        float y = ReadNumber(d, ref pos);
                        if (cmd == 's')
                        {
                            x2 += cx; y2 += cy;
                            x += cx; y += cy;
                        }
                        path.AddBezier(cx, cy, x1, y1, x2, y2, x, y);
                        lastCtrlX = x2; lastCtrlY = y2;
                        cx = x; cy = y;
                        prevCmd = cmd;
                        break;
                    }
                case 'Q':
                case 'q':
                    {
                        float qx = ReadNumber(d, ref pos);
                        float qy = ReadNumber(d, ref pos);
                        float x = ReadNumber(d, ref pos);
                        float y = ReadNumber(d, ref pos);
                        if (cmd == 'q')
                        {
                            qx += cx; qy += cy;
                            x += cx; y += cy;
                        }
                        float c1x = cx + (2f / 3f) * (qx - cx);
                        float c1y = cy + (2f / 3f) * (qy - cy);
                        float c2x = x + (2f / 3f) * (qx - x);
                        float c2y = y + (2f / 3f) * (qy - y);
                        path.AddBezier(cx, cy, c1x, c1y, c2x, c2y, x, y);
                        lastCtrlX = qx; lastCtrlY = qy;
                        cx = x; cy = y;
                        prevCmd = cmd;
                        break;
                    }
                case 'T':
                case 't':
                    {
                        float qx = (prevCmd == 'Q' || prevCmd == 'q' || prevCmd == 'T' || prevCmd == 't')
                            ? (2f * cx - lastCtrlX) : cx;
                        float qy = (prevCmd == 'Q' || prevCmd == 'q' || prevCmd == 'T' || prevCmd == 't')
                            ? (2f * cy - lastCtrlY) : cy;
                        float x = ReadNumber(d, ref pos);
                        float y = ReadNumber(d, ref pos);
                        if (cmd == 't')
                        {
                            x += cx; y += cy;
                        }
                        float c1x = cx + (2f / 3f) * (qx - cx);
                        float c1y = cy + (2f / 3f) * (qy - cy);
                        float c2x = x + (2f / 3f) * (qx - x);
                        float c2y = y + (2f / 3f) * (qy - y);
                        path.AddBezier(cx, cy, c1x, c1y, c2x, c2y, x, y);
                        lastCtrlX = qx; lastCtrlY = qy;
                        cx = x; cy = y;
                        prevCmd = cmd;
                        break;
                    }
                case 'A':
                case 'a':
                    {
                        float rx = Math.Abs(ReadNumber(d, ref pos));
                        float ry = Math.Abs(ReadNumber(d, ref pos));
                        float xAxisRot = ReadNumber(d, ref pos);
                        bool largeArc = ReadFlag(d, ref pos);
                        bool sweep = ReadFlag(d, ref pos);
                        float x = ReadNumber(d, ref pos);
                        float y = ReadNumber(d, ref pos);
                        if (cmd == 'a') { x += cx; y += cy; }
                        AddSvgArc(path, cx, cy, rx, ry, xAxisRot, largeArc, sweep, x, y);
                        cx = x; cy = y;
                        prevCmd = cmd;
                        break;
                    }
                case 'Z':
                case 'z':
                    {
                        path.CloseFigure();
                        cx = startX; cy = startY;
                        prevCmd = cmd;
                        cmd = '\0';
                        break;
                    }
                default:
                    pos++;
                    break;
            }
        }
        return path;
    }

    private static void AddSvgArc(GraphicsPath path, double x1, double y1, double rx, double ry, double angleDeg, bool largeArc, bool sweep, double x2, double y2)
    {
        if (Math.Abs(x1 - x2) < 1e-6 && Math.Abs(y1 - y2) < 1e-6)
        {
            return;
        }
        if (rx < 1e-6 || ry < 1e-6)
        {
            path.AddLine((float)x1, (float)y1, (float)x2, (float)y2);
            return;
        }

        double rad = angleDeg * Math.PI / 180.0;
        double cosA = Math.Cos(rad);
        double sinA = Math.Sin(rad);

        double dx = (x1 - x2) * 0.5;
        double dy = (y1 - y2) * 0.5;
        double x1p = cosA * dx + sinA * dy;
        double y1p = -sinA * dx + cosA * dy;

        double lambda = (x1p * x1p) / (rx * rx) + (y1p * y1p) / (ry * ry);
        if (lambda > 1.0)
        {
            double s = Math.Sqrt(lambda);
            rx *= s;
            ry *= s;
        }

        double rx2 = rx * rx;
        double ry2 = ry * ry;
        double x1p2 = x1p * x1p;
        double y1p2 = y1p * y1p;
        double num = Math.Max(0.0, rx2 * ry2 - rx2 * y1p2 - ry2 * x1p2);
        double den = rx2 * y1p2 + ry2 * x1p2;
        double factor = den > 1e-12 ? Math.Sqrt(num / den) : 0.0;
        if (largeArc == sweep)
        {
            factor = -factor;
        }

        double cxp = factor * (rx * y1p / ry);
        double cyp = factor * (-ry * x1p / rx);

        double cx = cosA * cxp - sinA * cyp + (x1 + x2) * 0.5;
        double cy = sinA * cxp + cosA * cyp + (y1 + y2) * 0.5;

        double startAngle = VectorAngle(1.0, 0.0, (x1p - cxp) / rx, (y1p - cyp) / ry);
        double deltaAngle = VectorAngle((x1p - cxp) / rx, (y1p - cyp) / ry, (-x1p - cxp) / rx, (-y1p - cyp) / ry);

        if (!sweep && deltaAngle > 0.0)
        {
            deltaAngle -= 2.0 * Math.PI;
        }
        else if (sweep && deltaAngle < 0.0)
        {
            deltaAngle += 2.0 * Math.PI;
        }

        int segments = (int)Math.Ceiling(Math.Abs(deltaAngle) / (Math.PI * 0.5));
        if (segments < 1) { segments = 1; }
        double segAngle = deltaAngle / segments;
        double alpha = (4.0 / 3.0) * Math.Tan(segAngle * 0.25);

        double t = startAngle;
        for (int i = 0; i < segments; i++)
        {
            double tNext = t + segAngle;
            double cosT = Math.Cos(t), sinT = Math.Sin(t);
            double cosN = Math.Cos(tNext), sinN = Math.Sin(tNext);

            double p1x = cosT - alpha * sinT;
            double p1y = sinT + alpha * cosT;
            double p2x = cosN + alpha * sinN;
            double p2y = sinN - alpha * cosN;

            PointF c1 = MapEllipsePoint(p1x, p1y, rx, ry, cosA, sinA, cx, cy);
            PointF c2 = MapEllipsePoint(p2x, p2y, rx, ry, cosA, sinA, cx, cy);
            PointF end = MapEllipsePoint(cosN, sinN, rx, ry, cosA, sinA, cx, cy);
            PointF start = MapEllipsePoint(cosT, sinT, rx, ry, cosA, sinA, cx, cy);

            path.AddBezier(start, c1, c2, end);
            t = tNext;
        }
    }

    private static PointF MapEllipsePoint(double px, double py, double rx, double ry, double cosA, double sinA, double cx, double cy)
    {
        double ex = rx * px;
        double ey = ry * py;
        return new PointF((float)(cosA * ex - sinA * ey + cx), (float)(sinA * ex + cosA * ey + cy));
    }

    private static double VectorAngle(double ux, double uy, double vx, double vy)
    {
        double dot = ux * vx + uy * vy;
        double mag = Math.Sqrt((ux * ux + uy * uy) * (vx * vx + vy * vy));
        if (mag < 1e-12) { return 0.0; }
        double cos = Math.Max(-1.0, Math.Min(1.0, dot / mag));
        double angle = Math.Acos(cos);
        if (ux * vy - uy * vx < 0.0) { angle = -angle; }
        return angle;
    }

    private static void SkipWsComma(string s, ref int pos)
    {
        while (pos < s.Length)
        {
            char c = s[pos];
            if (c == ' ' || c == '\t' || c == '\r' || c == '\n' || c == ',')
            {
                pos++;
            }
            else
            {
                break;
            }
        }
    }

    private static bool ReadFlag(string s, ref int pos)
    {
        SkipWsComma(s, ref pos);
        if (pos >= s.Length) { return false; }
        char c = s[pos++];
        return c == '1';
    }

    private static float ReadNumber(string s, ref int pos)
    {
        SkipWsComma(s, ref pos);
        int start = pos;
        if (pos < s.Length && (s[pos] == '-' || s[pos] == '+')) { pos++; }
        bool hasDot = false;
        while (pos < s.Length)
        {
            char c = s[pos];
            if (c >= '0' && c <= '9') { pos++; }
            else if (c == '.' && !hasDot) { hasDot = true; pos++; }
            else { break; }
        }
        if (pos < s.Length && (s[pos] == 'e' || s[pos] == 'E'))
        {
            pos++;
            if (pos < s.Length && (s[pos] == '-' || s[pos] == '+')) { pos++; }
            while (pos < s.Length && s[pos] >= '0' && s[pos] <= '9') { pos++; }
        }
        if (pos == start) { return 0f; }
        string token = s.Substring(start, pos - start);
        float v;
        if (float.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
        {
            return v;
        }
        return 0f;
    }
}

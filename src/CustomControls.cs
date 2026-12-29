using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace PS5DebugToast
{
    internal sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new DarkColorTable()) { }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Theme.TextPrimary : Theme.TextDisabled;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            Rectangle r = new Rectangle(Theme.S(4), 1, Math.Max(10, e.Item.Width - Theme.S(8)), Math.Max(10, e.Item.Height - 2));
            if (e.Item.Selected)
            {
                using (GraphicsPath p = Theme.CreateRoundedRect(r, Theme.S(5)))
                using (SolidBrush br = new SolidBrush(Theme.AccentBlue))
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    e.Graphics.FillPath(br, p);
                }
            }
            else
            {
                using (SolidBrush br = new SolidBrush(Theme.BgCard))
                {
                    e.Graphics.FillRectangle(br, e.Item.ContentRectangle);
                }
            }
        }

        private sealed class DarkColorTable : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Theme.BgCard; } }
            public override Color MenuBorder { get { return Theme.BorderStrong; } }
            public override Color MenuItemBorder { get { return Theme.AccentBlue; } }
            public override Color MenuItemSelected { get { return Theme.AccentBlue; } }
            public override Color ImageMarginGradientBegin { get { return Theme.BgCard; } }
            public override Color ImageMarginGradientMiddle { get { return Theme.BgCard; } }
            public override Color ImageMarginGradientEnd { get { return Theme.BgCard; } }
            public override Color SeparatorDark { get { return Theme.BorderSubtle; } }
            public override Color SeparatorLight { get { return Theme.BorderSubtle; } }
        }
    }

    internal sealed class ModernButton : Control
    {
        public string LucideIcon;
        public string RightBadge = null;
        public Color NormalBack;
        public Color HoverBack;
        public Color PressBack;
        public Color NormalBorder;
        public Color HoverBorder;
        public Color NormalFore;
        public int CornerRadius = 7;
        public bool Active;

        private bool _hover;
        private bool _pressed;
        private readonly Font _font;
        private readonly Font _badgeFont;

        public ModernButton(string text, Color back, Color hover, Color border, Color fore, Font font, string lucideIcon)
        {
            Text = text ?? "";
            NormalBack = back;
            HoverBack = hover;
            PressBack = Theme.Blend(hover, Color.Black, 0.16f);
            NormalBorder = border;
            HoverBorder = Theme.Blend(border, Color.White, 0.25f);
            NormalFore = fore;
            _font = font;
            _badgeFont = new Font("Segoe UI Semibold", 7.25f, FontStyle.Bold);
            LucideIcon = lucideIcon;

            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Height = Theme.S(34);
        }

        public int MeasureDesiredWidth(int minLogicalW, int extraLogicalPad)
        {
            int w = Theme.MeasureTextWidth(Text, _font);
            if (!string.IsNullOrEmpty(LucideIcon))
            {
                w += Theme.S(22);
            }
            if (!string.IsNullOrEmpty(RightBadge))
            {
                w += Theme.MeasureTextWidth(RightBadge, _badgeFont) + Theme.S(18);
            }
            int total = w + Theme.S(extraLogicalPad);
            int minW = Theme.S(minLogicalW);
            return total > minW ? total : minW;
        }

        protected override void OnTextChanged(EventArgs e)
        {
            Invalidate();
            base.OnTextChanged(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            if (!Enabled)
            {
                _hover = false;
                _pressed = false;
            }
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            if (Enabled) { _hover = true; Invalidate(); }
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            _pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (Enabled && e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_pressed) { _pressed = false; Invalidate(); }
            base.OnMouseUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;

            Color bg = !Enabled ? Theme.BgDisabled : (_pressed ? PressBack : (_hover ? HoverBack : NormalBack));
            Color bd = !Enabled ? Theme.BorderSubtle : (Active ? HoverBorder : (_hover ? HoverBorder : NormalBorder));
            Color fg = !Enabled ? Theme.TextDisabled : NormalFore;

            Rectangle rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            using (GraphicsPath path = Theme.CreateRoundedRect(rect, Theme.S(CornerRadius)))
            using (SolidBrush br = new SolidBrush(bg))
            using (Pen pen = new Pen(bd, Math.Max(1f, Theme.SF(1f))))
            {
                g.FillPath(br, path);
                g.DrawPath(pen, path);
            }

            int iconSz = Theme.S(15);
            int gap = Theme.S(6);
            int textW = Theme.MeasureTextWidth(Text, _font);
            int badgeW = !string.IsNullOrEmpty(RightBadge) ? (Theme.MeasureTextWidth(RightBadge, _badgeFont) + Theme.S(10)) : 0;

            int contentW = textW + (!string.IsNullOrEmpty(LucideIcon) ? (iconSz + (textW > 0 ? gap : 0)) : 0) + (badgeW > 0 ? (gap + badgeW) : 0);
            int x = Math.Max(Theme.S(8), (Width - contentW) / 2);

            if (!string.IsNullOrEmpty(LucideIcon))
            {
                Bitmap icon = IconStore.GetTinted(LucideIcon, fg);
                if (icon != null)
                {
                    g.DrawImage(icon, x, (Height - iconSz) / 2, iconSz, iconSz);
                }
                x += iconSz + (textW > 0 ? gap : 0);
            }

            if (textW > 0)
            {
                Rectangle tr = new Rectangle(x, 0, Math.Max(10, textW + Theme.S(4)), Height);
                TextRenderer.DrawText(g, Text, _font, tr, fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                x += textW + gap;
            }

            if (badgeW > 0)
            {
                int bh = Theme.S(18);
                Rectangle br = new Rectangle(x, (Height - bh) / 2, badgeW, bh);
                using (GraphicsPath bp = Theme.CreateRoundedRect(br, Theme.S(9)))
                using (SolidBrush bb = new SolidBrush(Color.FromArgb(Active ? 75 : 42, fg.R, fg.G, fg.B)))
                {
                    g.FillPath(bb, bp);
                }
                TextRenderer.DrawText(g, RightBadge, _badgeFont, br, fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _badgeFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class NavTabButton : Control
    {
        public bool Active;
        public string LucideIcon;
        public string BadgeText;
        private bool _hover;
        private readonly Font _font;
        private readonly Font _badgeFont;

        public NavTabButton(string text, string lucideIcon, Font font)
        {
            Text = text;
            LucideIcon = lucideIcon;
            _font = font;
            _badgeFont = new Font("Segoe UI Semibold", 7.25f, FontStyle.Bold);
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);
            Cursor = Cursors.Hand;
            Height = Theme.S(38);
            BackColor = Theme.BgWindow;
        }

        public int MeasureDesiredWidth()
        {
            int w = Theme.MeasureTextWidth(Text, _font) + Theme.S(52);
            if (!string.IsNullOrEmpty(BadgeText))
            {
                w += Theme.MeasureTextWidth(BadgeText, _badgeFont) + Theme.S(18);
            }
            return Math.Max(Theme.S(136), w);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.Clear(Theme.BgWindow);

            Color bg = Active ? Theme.AccentBlue : (_hover ? Theme.BgCardHover : Theme.BgCard);
            Color border = Active ? Theme.AccentBlueHover : (_hover ? Theme.BorderStrong : Theme.BorderSubtle);
            Color fg = Active ? Color.White : (_hover ? Theme.TextPrimary : Theme.TextMuted);

            Rectangle rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            using (GraphicsPath path = Theme.CreateRoundedRect(rect, Theme.S(8)))
            using (SolidBrush br = new SolidBrush(bg))
            using (Pen pen = new Pen(border, Math.Max(1f, Theme.SF(1f))))
            {
                g.FillPath(br, path);
                g.DrawPath(pen, path);
            }

            int iconSz = Theme.S(16);
            int gap = Theme.S(8);
            int textW = Theme.MeasureTextWidth(Text, _font);
            int badgeW = !string.IsNullOrEmpty(BadgeText) ? (Theme.MeasureTextWidth(BadgeText, _badgeFont) + Theme.S(12)) : 0;
            int totalW = iconSz + gap + textW + (badgeW > 0 ? (Theme.S(8) + badgeW) : 0);
            int sx = Math.Max(Theme.S(12), (Width - totalW) / 2);

            Bitmap icon = IconStore.GetTinted(LucideIcon, fg);
            if (icon != null)
            {
                g.DrawImage(icon, sx, (Height - iconSz) / 2, iconSz, iconSz);
            }

            int tx = sx + iconSz + gap;
            Rectangle tr = new Rectangle(tx, 0, textW + Theme.S(4), Height);
            TextRenderer.DrawText(g, Text, _font, tr, fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

            if (badgeW > 0)
            {
                int bh = Theme.S(18);
                Rectangle br = new Rectangle(tx + textW + Theme.S(8), (Height - bh) / 2, badgeW, bh);
                using (GraphicsPath bp = Theme.CreateRoundedRect(br, Theme.S(9)))
                using (SolidBrush bb = new SolidBrush(Active ? Color.FromArgb(65, 255, 255, 255) : Theme.BgInput))
                {
                    g.FillPath(bb, bp);
                }
                TextRenderer.DrawText(g, BadgeText, _badgeFont, br, Active ? Color.White : Theme.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _badgeFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class StatusPillControl : Control
    {
        public Color DotColor = Theme.TextMuted;
        public Color PillBack = Theme.BgInput;
        public Color PillFore = Theme.TextMuted;
        public Color PillBorder = Theme.BorderSubtle;
        private readonly Font _font;

        public StatusPillControl(Font font)
        {
            _font = font;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true);
            BackColor = Color.Transparent;
            Height = Theme.S(28);
            Text = "Ready";
        }

        public int MeasureDesiredWidth()
        {
            return Math.Max(Theme.S(108), Theme.MeasureTextWidth(Text, _font) + Theme.S(34));
        }

        public void SetState(string text, Color back, Color fore, Color dot)
        {
            Text = text ?? "";
            PillBack = back;
            PillFore = fore;
            DotColor = dot;
            PillBorder = Theme.WithAlpha(dot, 110);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            using (GraphicsPath p = Theme.CreateRoundedRect(rect, Height / 2))
            using (SolidBrush br = new SolidBrush(PillBack))
            using (Pen pen = new Pen(PillBorder, Math.Max(1f, Theme.SF(1f))))
            {
                g.FillPath(br, p);
                g.DrawPath(pen, p);
            }

            int dotSz = Theme.S(8);
            int dotX = Theme.S(10);
            int dotY = (Height - dotSz) / 2;
            using (SolidBrush db = new SolidBrush(DotColor))
            {
                g.FillEllipse(db, dotX, dotY, dotSz, dotSz);
            }

            int tx = dotX + dotSz + Theme.S(7);
            Rectangle tr = new Rectangle(tx, 0, Math.Max(10, Width - tx - Theme.S(8)), Height);
            TextRenderer.DrawText(g, Text, _font, tr, PillFore, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    internal sealed class InputFrame : Panel
    {
        public readonly TextBox InnerBox;
        private bool _focused;
        private int _maxChars;
        private readonly Label _counterLabel;

        public InputFrame(string initialText, Font font, string cueBanner, int maxChars)
            : this(initialText, font, cueBanner, maxChars, maxChars > 0)
        {
        }

        public InputFrame(string initialText, Font font, string cueBanner, int maxChars, bool showCounter)
        {
            _maxChars = maxChars;
            BackColor = Theme.BgInput;
            Height = Theme.S(36);
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            InnerBox = new TextBox();
            InnerBox.BorderStyle = BorderStyle.None;
            InnerBox.BackColor = Theme.BgInput;
            InnerBox.ForeColor = Theme.TextPrimary;
            InnerBox.Font = font;
            InnerBox.Text = initialText ?? "";
            if (maxChars > 0)
            {
                InnerBox.MaxLength = maxChars;
            }
            if (!string.IsNullOrEmpty(cueBanner))
            {
                NativeMethods.SetCueBanner(InnerBox, cueBanner);
            }

            if (maxChars > 0 && showCounter)
            {
                _counterLabel = new Label();
                _counterLabel.Font = new Font("Segoe UI", 7.75f, FontStyle.Regular);
                _counterLabel.ForeColor = Theme.TextMuted;
                _counterLabel.BackColor = Theme.BgInput;
                _counterLabel.AutoSize = false;
                _counterLabel.TextAlign = ContentAlignment.MiddleRight;
                Controls.Add(_counterLabel);
                InnerBox.TextChanged += delegate(object s, EventArgs e) { UpdateCounter(); };
                UpdateCounter();
            }

            InnerBox.GotFocus += delegate(object sender, EventArgs e) { _focused = true; Invalidate(); };
            InnerBox.LostFocus += delegate(object sender, EventArgs e) { _focused = false; Invalidate(); };

            Controls.Add(InnerBox);
            SizeChanged += delegate(object sender, EventArgs e) { LayoutInner(); };
            Click += delegate(object sender, EventArgs e) { InnerBox.Focus(); };
            Paint += delegate(object sender, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Color bgParent = Parent != null ? Parent.BackColor : Theme.BgWindow;
                g.Clear(bgParent);
                Rectangle rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
                Color b = _focused ? Theme.AccentBlueHover : Theme.BorderSubtle;
                float bw = _focused ? Math.Max(1.5f, Theme.SF(1.5f)) : Math.Max(1f, Theme.SF(1f));
                using (GraphicsPath path = Theme.CreateRoundedRect(rect, Theme.S(6)))
                using (SolidBrush br = new SolidBrush(Theme.BgInput))
                using (Pen pen = new Pen(b, bw))
                {
                    g.FillPath(br, path);
                    g.DrawPath(pen, path);
                }
            };
            LayoutInner();
        }

        private void UpdateCounter()
        {
            if (_counterLabel == null) { return; }
            int len = InnerBox.Text != null ? InnerBox.Text.Length : 0;
            _counterLabel.Text = string.Format("{0}/{1}", len, _maxChars);
            _counterLabel.ForeColor = len >= (int)(_maxChars * 0.9) ? Theme.StatusAmber : Theme.TextMuted;
        }

        private void LayoutInner()
        {
            int padX = Theme.S(10);
            int counterW = _counterLabel != null ? Theme.S(52) : 0;
            if (_counterLabel != null)
            {
                _counterLabel.SetBounds(Width - padX - counterW, Theme.S(4), counterW, Math.Max(12, Height - Theme.S(8)));
            }
            int rightGap = counterW > 0 ? (counterW + Theme.S(6)) : 0;
            int w = Math.Max(20, Width - padX * 2 - rightGap);
            int h = InnerBox.PreferredHeight;
            int y = Math.Max(2, (Height - h) / 2);
            InnerBox.SetBounds(padX, y, w, h);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _counterLabel != null && _counterLabel.Font != null)
            {
                _counterLabel.Font.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class DarkDropdownOption
    {
        public string Key;
        public string Label;
        public string LucideIcon;
        public Color IconColor;
        public object Tag;

        public DarkDropdownOption(string key, string label, string lucideIcon, Color iconColor, object tag)
        {
            Key = key;
            Label = label;
            LucideIcon = lucideIcon;
            IconColor = iconColor;
            Tag = tag;
        }
    }

    internal sealed class DarkDropdownControl : Control
    {
        public event EventHandler SelectedIndexChanged;

        private readonly List<DarkDropdownOption> _items = new List<DarkDropdownOption>();
        private int _selectedIndex = -1;
        private bool _hover;
        private readonly Font _font;
        private ContextMenuStrip _menu;

        public DarkDropdownControl(Font font)
        {
            _font = font;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);
            Cursor = Cursors.Hand;
            Height = Theme.S(34);
            BackColor = Theme.BgInput;
        }

        public void SetItems(List<DarkDropdownOption> items, int selectedIdx)
        {
            _items.Clear();
            if (items != null)
            {
                _items.AddRange(items);
            }
            if (_items.Count == 0)
            {
                _selectedIndex = -1;
            }
            else
            {
                _selectedIndex = Math.Max(0, Math.Min(selectedIdx, _items.Count - 1));
            }
            Invalidate();
        }

        public int ItemCount { get { return _items.Count; } }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                if (value >= -1 && value < _items.Count && value != _selectedIndex)
                {
                    _selectedIndex = value;
                    Invalidate();
                    if (SelectedIndexChanged != null)
                    {
                        SelectedIndexChanged(this, EventArgs.Empty);
                    }
                }
            }
        }

        public void SelectByKey(string key)
        {
            for (int i = 0; i < _items.Count; i++)
            {
                if (string.Equals(_items[i].Key, key, StringComparison.OrdinalIgnoreCase))
                {
                    SelectedIndex = i;
                    return;
                }
            }
        }

        public DarkDropdownOption SelectedItem
        {
            get
            {
                if (_selectedIndex >= 0 && _selectedIndex < _items.Count)
                {
                    return _items[_selectedIndex];
                }
                return null;
            }
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            OpenMenu();
        }

        private void OpenMenu()
        {
            if (_items.Count == 0) { return; }
            if (_menu != null) { _menu.Dispose(); }
            _menu = new ContextMenuStrip();
            _menu.Renderer = new DarkMenuRenderer();
            _menu.BackColor = Theme.BgCard;
            _menu.ForeColor = Theme.TextPrimary;
            _menu.ShowImageMargin = true;
            _menu.Font = _font;
            _menu.MinimumSize = new Size(Width, 0);

            for (int i = 0; i < _items.Count; i++)
            {
                int idx = i;
                DarkDropdownOption opt = _items[i];
                ToolStripMenuItem mi = new ToolStripMenuItem(opt.Label);
                mi.ForeColor = Theme.TextPrimary;
                mi.BackColor = Theme.BgCard;
                if (!string.IsNullOrEmpty(opt.LucideIcon))
                {
                    mi.Image = IconStore.GetTinted(opt.LucideIcon, opt.IconColor);
                }
                mi.Click += delegate(object s, EventArgs ev)
                {
                    SelectedIndex = idx;
                };
                _menu.Items.Add(mi);
            }
            _menu.Show(this, new Point(0, Height + Theme.S(2)));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            Color bgParent = Parent != null ? Parent.BackColor : Theme.BgHeader;
            g.Clear(bgParent);

            Rectangle rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            Color bd = _hover ? Theme.AccentBlueHover : Theme.BorderSubtle;
            using (GraphicsPath path = Theme.CreateRoundedRect(rect, Theme.S(6)))
            using (SolidBrush br = new SolidBrush(_hover ? Theme.BgCardHover : Theme.BgInput))
            using (Pen pen = new Pen(bd, Math.Max(1f, Theme.SF(1f))))
            {
                g.FillPath(br, path);
                g.DrawPath(pen, path);
            }

            int x = Theme.S(10);
            DarkDropdownOption sel = SelectedItem;
            if (sel != null && !string.IsNullOrEmpty(sel.LucideIcon))
            {
                Bitmap icon = IconStore.GetTinted(sel.LucideIcon, sel.IconColor);
                if (icon != null)
                {
                    int isz = Theme.S(15);
                    g.DrawImage(icon, x, (Height - isz) / 2, isz, isz);
                    x += isz + Theme.S(7);
                }
            }

            int chevronSpace = Theme.S(22);
            Rectangle tr = new Rectangle(x, 0, Math.Max(10, Width - x - chevronSpace), Height);
            TextRenderer.DrawText(
                g,
                sel != null ? sel.Label : "(none)",
                _font,
                tr,
                Theme.TextPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            // Crisp vector downward chevron
            int cx = Width - Theme.S(13);
            int cy = Height / 2;
            int cw = Theme.S(4);
            using (Pen cp = new Pen(Theme.TextMuted, Math.Max(1.5f, Theme.SF(1.5f))))
            {
                cp.StartCap = LineCap.Round;
                cp.EndCap = LineCap.Round;
                cp.LineJoin = LineJoin.Round;
                g.DrawLines(cp, new Point[] { new Point(cx - cw, cy - 2), new Point(cx, cy + 2), new Point(cx + cw, cy - 2) });
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _menu != null)
            {
                _menu.Dispose();
                _menu = null;
            }
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// Editable dark console selector — text input + crisp dark chevron menu.
    /// Zero Win32 white dropdown arrow square and zero stuck blue text highlight!
    /// </summary>
    internal sealed class ConsoleSelectorControl : Panel
    {
        public readonly TextBox IpBox;
        public event EventHandler ConsoleChanged;

        private readonly List<SavedConsoleEntry> _entries = new List<SavedConsoleEntry>();
        private readonly Font _font;
        private bool _focused;
        private bool _hoverChevron;
        private Rectangle _chevRect;
        private ContextMenuStrip _menu;

        public ConsoleSelectorControl(string initialText, Font font)
        {
            _font = font;
            Height = Theme.S(34);
            BackColor = Theme.BgInput;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            IpBox = new TextBox();
            IpBox.BorderStyle = BorderStyle.None;
            IpBox.BackColor = Theme.BgInput;
            IpBox.ForeColor = Theme.TextPrimary;
            IpBox.Font = font;
            IpBox.Text = initialText ?? "";
            NativeMethods.SetCueBanner(IpBox, "PS5 IP (e.g. 192.0.2.10)");

            IpBox.GotFocus += delegate(object s, EventArgs e) { _focused = true; Invalidate(); };
            IpBox.LostFocus += delegate(object s, EventArgs e) { _focused = false; Invalidate(); };
            IpBox.TextChanged += delegate(object s, EventArgs e)
            {
                if (ConsoleChanged != null) { ConsoleChanged(this, EventArgs.Empty); }
            };
            Controls.Add(IpBox);

            SizeChanged += delegate(object s, EventArgs e) { LayoutInner(); };
            MouseMove += delegate(object s, MouseEventArgs e)
            {
                bool over = _chevRect.Contains(e.Location);
                if (over != _hoverChevron)
                {
                    _hoverChevron = over;
                    Cursor = over ? Cursors.Hand : Cursors.IBeam;
                    Invalidate();
                }
            };
            MouseLeave += delegate(object s, EventArgs e)
            {
                _hoverChevron = false;
                Invalidate();
            };
            MouseClick += delegate(object s, MouseEventArgs e)
            {
                if (_chevRect.Contains(e.Location))
                {
                    OpenMenu();
                }
                else
                {
                    IpBox.Focus();
                }
            };
            Paint += OnPanelPaint;
            LayoutInner();
        }

        public void SetEntries(List<SavedConsoleEntry> entries)
        {
            _entries.Clear();
            if (entries != null) { _entries.AddRange(entries); }
            Invalidate();
        }

        private void LayoutInner()
        {
            int chevW = Theme.S(28);
            _chevRect = new Rectangle(Math.Max(0, Width - chevW), 0, chevW, Height);
            int padX = Theme.S(10);
            int w = Math.Max(30, Width - padX - chevW - Theme.S(4));
            int h = IpBox.PreferredHeight;
            IpBox.SetBounds(padX, Math.Max(2, (Height - h) / 2), w, h);
        }

        private void OpenMenu()
        {
            if (_menu != null) { _menu.Dispose(); }
            _menu = new ContextMenuStrip();
            _menu.Renderer = new DarkMenuRenderer();
            _menu.BackColor = Theme.BgCard;
            _menu.ForeColor = Theme.TextPrimary;
            _menu.Font = _font;
            _menu.MinimumSize = new Size(Math.Max(Width, Theme.S(220)), 0);

            if (_entries.Count == 0)
            {
                ToolStripMenuItem empty = new ToolStripMenuItem("No saved consoles yet — click Scan");
                empty.Enabled = false;
                _menu.Items.Add(empty);
            }
            else
            {
                for (int i = 0; i < _entries.Count; i++)
                {
                    SavedConsoleEntry entry = _entries[i];
                    string text = entry.DisplayText;
                    ToolStripMenuItem mi = new ToolStripMenuItem(text);
                    mi.ForeColor = Theme.TextPrimary;
                    mi.Image = IconStore.GetTinted("wifi", string.Equals(entry.PowerState, "Awake", StringComparison.OrdinalIgnoreCase) ? Theme.StatusGreen : Theme.AccentBlueHover);
                    mi.Click += delegate(object s, EventArgs ev)
                    {
                        IpBox.Text = text;
                        IpBox.SelectionStart = IpBox.Text.Length;
                        IpBox.SelectionLength = 0;
                    };
                    _menu.Items.Add(mi);
                }
            }
            _menu.Show(this, new Point(0, Height + Theme.S(2)));
        }

        private void OnPanelPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.BgHeader);

            Rectangle rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            Color bd = _focused ? Theme.AccentBlueHover : (_hoverChevron ? Theme.BorderStrong : Theme.BorderSubtle);
            using (GraphicsPath p = Theme.CreateRoundedRect(rect, Theme.S(6)))
            using (SolidBrush br = new SolidBrush(Theme.BgInput))
            using (Pen pen = new Pen(bd, Math.Max(1f, Theme.SF(_focused ? 1.5f : 1f))))
            {
                g.FillPath(br, p);
                g.DrawPath(pen, p);
            }

            if (_hoverChevron)
            {
                Rectangle hRect = new Rectangle(_chevRect.X + 1, 2, Math.Max(1, _chevRect.Width - 3), Math.Max(1, Height - 4));
                using (GraphicsPath hp = Theme.CreateRoundedRect(hRect, Theme.S(5)))
                using (SolidBrush hb = new SolidBrush(Theme.BgCardHover))
                {
                    g.FillPath(hb, hp);
                }
            }

            using (Pen sep = new Pen(Theme.BorderSubtle, 1f))
            {
                g.DrawLine(sep, _chevRect.X, Theme.S(7), _chevRect.X, Height - Theme.S(7));
            }

            int cx = _chevRect.X + _chevRect.Width / 2;
            int cy = Height / 2;
            int cw = Theme.S(4);
            using (Pen cp = new Pen(_hoverChevron ? Theme.TextPrimary : Theme.TextMuted, Math.Max(1.5f, Theme.SF(1.5f))))
            {
                cp.StartCap = LineCap.Round;
                cp.EndCap = LineCap.Round;
                cp.LineJoin = LineJoin.Round;
                g.DrawLines(cp, new Point[] { new Point(cx - cw, cy - 2), new Point(cx, cy + 2), new Point(cx + cw, cy - 2) });
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _menu != null)
            {
                _menu.Dispose();
                _menu = null;
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class DarkToggleSwitch : Control
    {
        public event EventHandler CheckedChanged;
        private bool _checked;
        private bool _hover;
        private readonly Font _font;

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked != value)
                {
                    _checked = value;
                    Invalidate();
                    if (CheckedChanged != null) { CheckedChanged(this, EventArgs.Empty); }
                }
            }
        }

        public DarkToggleSwitch(string text, bool initial, Font font)
        {
            Text = text ?? "";
            _checked = initial;
            _font = font;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Height = Theme.S(26);
            Width = MeasureDesiredWidth();
        }

        public int MeasureDesiredWidth()
        {
            return Theme.S(42) + (string.IsNullOrEmpty(Text) ? 0 : (Theme.S(8) + Theme.MeasureTextWidth(Text, _font) + Theme.S(4)));
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnClick(EventArgs e)
        {
            Checked = !Checked;
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int trackW = Theme.S(38);
            int trackH = Theme.S(20);
            int trackY = (Height - trackH) / 2;
            Rectangle tr = new Rectangle(0, trackY, trackW, trackH);

            Color trackBg = _checked ? (_hover ? Theme.AccentBlueHover : Theme.AccentBlue) : (_hover ? Theme.BgCardHover : Theme.BgInput);
            Color trackBd = _checked ? Theme.AccentBlueHover : Theme.BorderStrong;
            using (GraphicsPath tp = Theme.CreateRoundedRect(tr, trackH / 2))
            using (SolidBrush tb = new SolidBrush(trackBg))
            using (Pen pen = new Pen(trackBd, 1f))
            {
                g.FillPath(tb, tp);
                g.DrawPath(pen, tp);
            }

            int knobSz = Theme.S(14);
            int knobX = _checked ? (trackW - knobSz - Theme.S(3)) : Theme.S(3);
            int knobY = trackY + (trackH - knobSz) / 2;
            using (SolidBrush kb = new SolidBrush(_checked ? Color.White : Theme.TextMuted))
            {
                g.FillEllipse(kb, knobX, knobY, knobSz, knobSz);
            }

            if (!string.IsNullOrEmpty(Text))
            {
                Rectangle lr = new Rectangle(trackW + Theme.S(8), 0, Math.Max(10, Width - trackW - Theme.S(8)), Height);
                TextRenderer.DrawText(g, Text, _font, lr, _hover ? Theme.TextPrimary : Theme.TextSecondary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }
        }
    }

    internal sealed class DarkStepperControl : Control
    {
        public event EventHandler ValueChanged;

        public decimal Minimum = 0.5m;
        public decimal Maximum = 60.0m;
        public decimal Step = 0.5m;
        public string Suffix = "s";

        private decimal _value = 2.5m;
        private bool _hoverMinus;
        private bool _hoverPlus;
        private Rectangle _minusRect;
        private Rectangle _plusRect;
        private readonly Font _font;

        public decimal Value
        {
            get { return _value; }
            set
            {
                decimal clamped = value;
                if (clamped < Minimum) { clamped = Minimum; }
                if (clamped > Maximum) { clamped = Maximum; }
                if (clamped != _value)
                {
                    _value = clamped;
                    Invalidate();
                    if (ValueChanged != null) { ValueChanged(this, EventArgs.Empty); }
                }
            }
        }

        public DarkStepperControl(decimal initial, decimal min, decimal max, decimal step, string suffix, Font font)
        {
            _value = initial;
            Minimum = min;
            Maximum = max;
            Step = step;
            Suffix = suffix ?? "";
            _font = font;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);
            Height = Theme.S(34);
            Width = Theme.S(118);
            BackColor = Theme.BgInput;
            Cursor = Cursors.Hand;
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            int btnW = Theme.S(30);
            _minusRect = new Rectangle(0, 0, btnW, Height);
            _plusRect = new Rectangle(Width - btnW, 0, btnW, Height);
            base.OnSizeChanged(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool hm = _minusRect.Contains(e.Location);
            bool hp = _plusRect.Contains(e.Location);
            if (hm != _hoverMinus || hp != _hoverPlus)
            {
                _hoverMinus = hm;
                _hoverPlus = hp;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hoverMinus = false;
            _hoverPlus = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (_minusRect.Contains(e.Location))
            {
                Value = _value - Step;
            }
            else if (_plusRect.Contains(e.Location))
            {
                Value = _value + Step;
            }
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.BgCard);

            Rectangle rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            using (GraphicsPath p = Theme.CreateRoundedRect(rect, Theme.S(6)))
            using (SolidBrush br = new SolidBrush(Theme.BgInput))
            using (Pen pen = new Pen(Theme.BorderSubtle, 1f))
            {
                g.FillPath(br, p);
                g.DrawPath(pen, p);
            }

            if (_hoverMinus)
            {
                using (SolidBrush hb = new SolidBrush(Theme.BgCardHover))
                {
                    g.FillRectangle(hb, 1, 1, _minusRect.Width - 1, Height - 2);
                }
            }
            if (_hoverPlus)
            {
                using (SolidBrush hb = new SolidBrush(Theme.BgCardHover))
                {
                    g.FillRectangle(hb, _plusRect.X, 1, _plusRect.Width - 1, Height - 2);
                }
            }

            using (Pen sep = new Pen(Theme.BorderSubtle, 1f))
            {
                g.DrawLine(sep, _minusRect.Right, Theme.S(6), _minusRect.Right, Height - Theme.S(6));
                g.DrawLine(sep, _plusRect.X, Theme.S(6), _plusRect.X, Height - Theme.S(6));
            }

            TextRenderer.DrawText(g, "−", _font, _minusRect, _hoverMinus ? Theme.TextPrimary : Theme.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, "+", _font, _plusRect, _hoverPlus ? Theme.TextPrimary : Theme.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            string formatted = Step == Math.Floor(Step)
                ? (_value.ToString("0", CultureInfo.InvariantCulture) + Suffix)
                : (_value.ToString("0.0", CultureInfo.InvariantCulture) + Suffix);
            Rectangle vr = new Rectangle(_minusRect.Right, 0, Math.Max(10, _plusRect.X - _minusRect.Right), Height);
            TextRenderer.DrawText(g, formatted, _font, vr, Theme.TextPrimary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    internal sealed class PresetCardControl : Control
    {
        public PresetItem Item;
        public bool IsFavorite;
        public string HotkeyLabel;
        public Action<PresetItem, PresetCardControl> OnPrimaryClick;
        public Action<PresetItem> OnEditClick;
        public Action<PresetItem> OnFavoriteToggle;
        public Action<PresetItem> OnDeleteClick;

        private bool _hover;
        private bool _hoverEdit;
        private bool _hoverFav;
        private bool _showSent;
        private string _sentText = "SENT!";
        private System.Windows.Forms.Timer _sentTimer;
        private Rectangle _editRect;
        private Rectangle _favRect;
        private readonly Font _titleFont;
        private readonly Font _subFont;
        private readonly Font _badgeFont;

        public PresetCardControl(PresetItem item, bool isFavorite, string hotkeyLabel)
        {
            Item = item;
            IsFavorite = isFavorite;
            HotkeyLabel = hotkeyLabel;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);
            Cursor = Cursors.Hand;
            Height = Theme.S(82);
            BackColor = Theme.BgWindow;
            _titleFont = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold);
            _subFont = new Font("Segoe UI", 8.25f, FontStyle.Regular);
            _badgeFont = new Font("Segoe UI Semibold", 7.25f, FontStyle.Bold);

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Renderer = new DarkMenuRenderer();
            menu.BackColor = Theme.BgCard;
            menu.ForeColor = Theme.TextPrimary;

            ToolStripMenuItem editItem = new ToolStripMenuItem("Load in Toast Studio");
            editItem.Click += delegate(object sender, EventArgs e) { if (OnEditClick != null) { OnEditClick(Item); } };
            menu.Items.Add(editItem);

            ToolStripMenuItem favItem = new ToolStripMenuItem(isFavorite ? "Remove from Favorites" : "Add to Favorites");
            favItem.Click += delegate(object sender, EventArgs e) { if (OnFavoriteToggle != null) { OnFavoriteToggle(Item); } };
            menu.Items.Add(favItem);

            if (item.IsCustom)
            {
                ToolStripMenuItem delItem = new ToolStripMenuItem("Delete custom preset");
                delItem.Click += delegate(object sender, EventArgs e) { if (OnDeleteClick != null) { OnDeleteClick(Item); } };
                menu.Items.Add(delItem);
            }
            ContextMenuStrip = menu;
        }

        public void FlashSent(int latencyMs)
        {
            _showSent = true;
            _sentText = latencyMs > 0 ? string.Format("SENT {0}ms", latencyMs) : "SENT!";
            if (_sentTimer == null)
            {
                _sentTimer = new System.Windows.Forms.Timer();
                _sentTimer.Interval = 1400;
                _sentTimer.Tick += delegate(object sender, EventArgs e)
                {
                    _sentTimer.Stop();
                    _showSent = false;
                    Invalidate();
                };
            }
            _sentTimer.Stop();
            _sentTimer.Start();
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _hoverEdit = false; _hoverFav = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool overEdit = _hover && !_editRect.IsEmpty && _editRect.Contains(e.Location);
            bool overFav = !_favRect.IsEmpty && _favRect.Contains(e.Location);
            if (overEdit != _hoverEdit || overFav != _hoverFav)
            {
                _hoverEdit = overEdit;
                _hoverFav = overFav;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (!_favRect.IsEmpty && _favRect.Contains(e.Location))
                {
                    if (OnFavoriteToggle != null) { OnFavoriteToggle(Item); }
                }
                else if (_hover && !_editRect.IsEmpty && _editRect.Contains(e.Location))
                {
                    if (OnEditClick != null) { OnEditClick(Item); }
                }
                else
                {
                    if (OnPrimaryClick != null) { OnPrimaryClick(Item, this); }
                }
            }
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.Clear(Theme.BgWindow);

            Rectangle rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            Color fill = _hover ? Theme.BgCardHover : Theme.BgCard;
            Color catAccent = Theme.CategoryColor(Item.Category);
            Color iconAccent = PresetCatalog.ResolveIconAccent(Item);
            string lucide = PresetCatalog.ResolveIconLucide(Item);
            Color border = _showSent ? Theme.StatusGreen : (_hover ? iconAccent : Theme.BorderSubtle);

            using (GraphicsPath path = Theme.CreateRoundedRect(rect, Theme.S(9)))
            using (SolidBrush bg = new SolidBrush(fill))
            using (Pen pen = new Pen(border, Math.Max(1f, Theme.SF(_showSent ? 1.6f : 1.0f))))
            {
                g.FillPath(bg, path);

                Region oldClip = g.Clip;
                g.SetClip(path);
                using (SolidBrush stripe = new SolidBrush(catAccent))
                {
                    g.FillRectangle(stripe, 0, 0, Theme.S(4), Height);
                }
                g.Clip = oldClip;

                g.DrawPath(pen, path);
            }

            // Semantic icon chip on left
            int chipSize = Theme.S(42);
            int chipX = Theme.S(15);
            int chipY = (Height - chipSize) / 2;
            Rectangle chipRect = new Rectangle(chipX, chipY, chipSize, chipSize);
            using (GraphicsPath cp = Theme.CreateRoundedRect(chipRect, Theme.S(10)))
            using (SolidBrush cb = new SolidBrush(Theme.WithAlpha(iconAccent, 38)))
            using (Pen cpen = new Pen(Theme.WithAlpha(iconAccent, 95), 1f))
            {
                g.FillPath(cb, cp);
                g.DrawPath(cpen, cp);
            }
            Bitmap bmp = IconStore.GetTinted(lucide, iconAccent);
            if (bmp != null)
            {
                int isz = Theme.S(21);
                g.DrawImage(bmp, chipX + (chipSize - isz) / 2, chipY + (chipSize - isz) / 2, isz, isz);
            }

            // Top-right favorite star + action badge / hotkey chip
            int starSz = Theme.S(22);
            _favRect = new Rectangle(Width - starSz - Theme.S(10), Theme.S(10), starSz, starSz);
            if (_hover || IsFavorite)
            {
                Bitmap starBmp = IconStore.GetTinted("star", IsFavorite ? Theme.TrophyGold : (_hoverFav ? Theme.TextPrimary : Theme.TextMuted));
                if (starBmp != null)
                {
                    int ss = Theme.S(14);
                    g.DrawImage(starBmp, _favRect.X + (starSz - ss) / 2, _favRect.Y + (starSz - ss) / 2, ss, ss);
                }
            }

            int rightReserve = Theme.S(14) + ((_hover || IsFavorite) ? (starSz + Theme.S(4)) : 0);
            int badgeH = Theme.S(22);
            int badgeTop = Theme.S(10);

            if (_showSent)
            {
                int badgeW = Math.Max(Theme.S(64), Theme.MeasureTextWidth(_sentText, _badgeFont) + Theme.S(14));
                Rectangle badgeRect = new Rectangle(Width - badgeW - Theme.S(10), badgeTop, badgeW, badgeH);
                using (GraphicsPath bp = Theme.CreateRoundedRect(badgeRect, Theme.S(5)))
                using (SolidBrush bb = new SolidBrush(Theme.StatusGreen))
                {
                    g.FillPath(bb, bp);
                }
                TextRenderer.DrawText(g, _sentText, _badgeFont, badgeRect, Color.FromArgb(0x09, 0x1A, 0x10), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                rightReserve = badgeW + Theme.S(18);
                _editRect = Rectangle.Empty;
                _favRect = Rectangle.Empty;
            }
            else if (_hover)
            {
                int badgeW = Theme.S(44);
                _editRect = new Rectangle(_favRect.X - badgeW - Theme.S(4), badgeTop, badgeW, badgeH);
                using (GraphicsPath ep = Theme.CreateRoundedRect(_editRect, Theme.S(5)))
                using (SolidBrush eb = new SolidBrush(_hoverEdit ? Theme.AccentBlue : Theme.BgInput))
                using (Pen epen = new Pen(_hoverEdit ? Theme.AccentBlueHover : Theme.BorderStrong, 1f))
                {
                    g.FillPath(eb, ep);
                    g.DrawPath(epen, ep);
                }
                TextRenderer.DrawText(g, "Edit", _badgeFont, _editRect, Theme.TextPrimary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                rightReserve = Width - _editRect.X + Theme.S(8);
            }
            else
            {
                _editRect = Rectangle.Empty;
                if (!string.IsNullOrEmpty(HotkeyLabel))
                {
                    int hw = Theme.S(26);
                    Rectangle hr = new Rectangle(IsFavorite ? (_favRect.X - hw - Theme.S(4)) : (Width - hw - Theme.S(10)), badgeTop, hw, Theme.S(20));
                    using (GraphicsPath hp = Theme.CreateRoundedRect(hr, Theme.S(4)))
                    using (SolidBrush hb = new SolidBrush(Theme.BgInput))
                    using (Pen hpen = new Pen(Theme.BorderSubtle, 1f))
                    {
                        g.FillPath(hb, hp);
                        g.DrawPath(hpen, hp);
                    }
                    TextRenderer.DrawText(g, HotkeyLabel, _badgeFont, hr, Theme.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    rightReserve = Width - hr.X + Theme.S(8);
                }
            }

            int textX = chipRect.Right + Theme.S(13);
            int titleW = Math.Max(Theme.S(40), Width - textX - rightReserve);
            int subW = Math.Max(Theme.S(40), Width - textX - Theme.S(14));

            Rectangle titleRect = new Rectangle(textX, Theme.S(14), titleW, Theme.S(26));
            Rectangle subRect = new Rectangle(textX, Theme.S(42), subW, Theme.S(26));

            TextRenderer.DrawText(g, Item.Title, _titleFont, titleRect, Theme.TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, string.IsNullOrEmpty(Item.Subtitle) ? "(no subtitle)" : Item.Subtitle, _subFont, subRect, Theme.TextMuted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_sentTimer != null) { _sentTimer.Stop(); _sentTimer.Dispose(); _sentTimer = null; }
                _titleFont.Dispose();
                _subFont.Dispose();
                _badgeFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class IconTileGalleryControl : Control
    {
        public event EventHandler SelectionChanged;

        private string _selectedKey = "trophy";
        private int _hoverIdx = -1;
        private readonly List<Rectangle> _tileRects = new List<Rectangle>();
        private readonly Font _lblFont;

        public string SelectedKey
        {
            get { return _selectedKey; }
            set
            {
                _selectedKey = value ?? "default";
                Invalidate();
            }
        }

        public IconTileGalleryControl()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);
            BackColor = Theme.BgCard;
            Cursor = Cursors.Hand;
            Height = Theme.S(120);
            _lblFont = new Font("Segoe UI", 7.25f, FontStyle.Regular);
        }

        public int ComputeRequiredHeight(int width)
        {
            int cols = Math.Max(4, Math.Min(8, width / Theme.S(68)));
            int count = PresetCatalog.IconOptions.Length;
            int rows = (count + cols - 1) / cols;
            return rows * Theme.S(54) + Math.Max(0, rows - 1) * Theme.S(6);
        }

        private void RecomputeRects()
        {
            _tileRects.Clear();
            int count = PresetCatalog.IconOptions.Length;
            int cols = Math.Max(4, Math.Min(8, Width / Theme.S(68)));
            int gap = Theme.S(6);
            int tileW = Math.Max(Theme.S(48), (Width - gap * (cols - 1)) / cols);
            int tileH = Theme.S(54);
            for (int i = 0; i < count; i++)
            {
                int r = i / cols;
                int c = i % cols;
                _tileRects.Add(new Rectangle(c * (tileW + gap), r * (tileH + gap), tileW, tileH));
            }
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            RecomputeRects();
            base.OnSizeChanged(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int found = -1;
            for (int i = 0; i < _tileRects.Count; i++)
            {
                if (_tileRects[i].Contains(e.Location))
                {
                    found = i;
                    break;
                }
            }
            if (found != _hoverIdx)
            {
                _hoverIdx = found;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hoverIdx = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                for (int i = 0; i < _tileRects.Count && i < PresetCatalog.IconOptions.Length; i++)
                {
                    if (_tileRects[i].Contains(e.Location))
                    {
                        _selectedKey = PresetCatalog.IconOptions[i].Key;
                        Invalidate();
                        if (SelectionChanged != null) { SelectionChanged(this, EventArgs.Empty); }
                        break;
                    }
                }
            }
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.Clear(Parent != null ? Parent.BackColor : Theme.BgCard);

            if (_tileRects.Count != PresetCatalog.IconOptions.Length)
            {
                RecomputeRects();
            }

            for (int i = 0; i < PresetCatalog.IconOptions.Length; i++)
            {
                Ps5IconOption opt = PresetCatalog.IconOptions[i];
                Rectangle r = _tileRects[i];
                Rectangle drawR = new Rectangle(r.X, r.Y, Math.Max(1, r.Width - 1), Math.Max(1, r.Height - 1));
                bool selected = string.Equals(opt.Key, _selectedKey, StringComparison.OrdinalIgnoreCase);
                bool hover = (i == _hoverIdx);

                Color bg = selected ? Theme.WithAlpha(opt.Accent, 46) : (hover ? Theme.BgCardHover : Theme.BgInput);
                Color bd = selected ? opt.Accent : (hover ? Theme.BorderStrong : Theme.BorderSubtle);

                using (GraphicsPath p = Theme.CreateRoundedRect(drawR, Theme.S(7)))
                using (SolidBrush br = new SolidBrush(bg))
                using (Pen pen = new Pen(bd, Math.Max(1f, Theme.SF(selected ? 1.6f : 1f))))
                {
                    g.FillPath(br, p);
                    g.DrawPath(pen, p);
                }

                Bitmap icon = IconStore.GetTinted(opt.LucideName, selected ? opt.Accent : (hover ? Theme.TextPrimary : opt.Accent));
                if (icon != null)
                {
                    int isz = Theme.S(18);
                    g.DrawImage(icon, r.X + (r.Width - isz) / 2, r.Y + Theme.S(9), isz, isz);
                }

                Rectangle lr = new Rectangle(r.X + Theme.S(2), r.Y + Theme.S(31), Math.Max(10, r.Width - Theme.S(4)), Theme.S(18));
                TextRenderer.DrawText(g, opt.ShortLabel, _lblFont, lr, selected ? Theme.TextPrimary : Theme.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _lblFont.Dispose(); }
            base.Dispose(disposing);
        }
    }

    internal sealed class ToastPreviewControl : Control
    {
        private string _title = "";
        private string _subtitle = "";
        private string _iconKey = "trophy";
        private string _transportMode = "auto";
        private bool _forceTextOnly;
        private float _slideProgress = 1.0f;
        private System.Windows.Forms.Timer _animTimer;

        private readonly Font _labelFont;
        private readonly Font _badgeFont;
        private readonly Font _titleFont;
        private readonly Font _subFont;

        public string ToastTitle { get { return _title; } set { _title = value ?? ""; Invalidate(); } }
        public string ToastSubtitle { get { return _subtitle; } set { _subtitle = value ?? ""; Invalidate(); } }
        public string IconKey { get { return _iconKey; } set { _iconKey = value ?? "default"; Invalidate(); } }
        public string TransportMode { get { return _transportMode; } set { _transportMode = value ?? "auto"; Invalidate(); } }
        public bool ForceTextOnly { get { return _forceTextOnly; } set { _forceTextOnly = value; Invalidate(); } }

        public ToastPreviewControl()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);
            Height = Theme.S(154);
            BackColor = Theme.BgCard;
            _labelFont = new Font("Segoe UI Semibold", 8.0f, FontStyle.Bold);
            _badgeFont = new Font("Segoe UI Semibold", 7.25f, FontStyle.Bold);
            _titleFont = new Font("Segoe UI Semibold", 10.75f, FontStyle.Bold);
            _subFont = new Font("Segoe UI", 8.75f, FontStyle.Regular);
        }

        public void TriggerPopAnimation()
        {
            _slideProgress = 0.0f;
            if (_animTimer == null)
            {
                _animTimer = new System.Windows.Forms.Timer();
                _animTimer.Interval = 16;
                _animTimer.Tick += delegate(object s, EventArgs e)
                {
                    _slideProgress += 0.14f;
                    if (_slideProgress >= 1.0f)
                    {
                        _slideProgress = 1.0f;
                        _animTimer.Stop();
                    }
                    Invalidate();
                };
            }
            _animTimer.Start();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.Clear(Parent != null ? Parent.BackColor : Theme.BgCard);

            Ps5IconOption opt = PresetCatalog.FindIconByKey(_iconKey);
            bool isTrophy = string.Equals(opt.Key, "trophy", StringComparison.OrdinalIgnoreCase);
            bool isTextOnly = _forceTextOnly || string.Equals(_transportMode, "ps5upload", StringComparison.OrdinalIgnoreCase);

            // Outer PS5 TV corner stage frame
            Rectangle stageRect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            using (GraphicsPath sp = Theme.CreateRoundedRect(stageRect, Theme.S(12)))
            using (LinearGradientBrush sbg = Theme.SafeLinearGradient(stageRect, Theme.TvStageTop, Theme.TvStageBot, 135f))
            using (Pen spen = new Pen(Theme.BorderStrong, 1f))
            {
                g.FillPath(sbg, sp);

                // Subtle PS5 ambient horizon arcs inside TV preview
                Region oldClip = g.Clip;
                g.SetClip(sp);
                using (SolidBrush orb = new SolidBrush(Color.FromArgb(26, 0x00, 0x70, 0xD1)))
                {
                    g.FillEllipse(orb, stageRect.Width - Theme.S(260), -Theme.S(70), Theme.S(340), Theme.S(220));
                }
                g.Clip = oldClip;
                g.DrawPath(spen, sp);
            }

            // Stage top-left caption
            Rectangle capRect = new Rectangle(Theme.S(16), Theme.S(11), Math.Max(60, Width - Theme.S(220)), Theme.S(20));
            TextRenderer.DrawText(g, "PS5 TV SCREEN PREVIEW  ·  TOP-RIGHT OVERLAY", _labelFont, capRect, Theme.TextMuted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            // Honest transport icon-capability pill
            string capBadgeText = isTextOnly
                ? (_forceTextOnly && !string.Equals(_transportMode, "ps5upload", StringComparison.OrdinalIgnoreCase) ? "Text-Only (Bridge Fallback)" : "Text-Only (PS5Upload)")
                : "Native Icon Ready";
            Color capBadgeFg = isTextOnly ? Theme.StatusAmber : Theme.StatusGreen;
            Color capBadgeBg = isTextOnly ? Theme.StatusAmberBg : Theme.StatusGreenBg;
            int cbW = Theme.MeasureTextWidth(capBadgeText, _badgeFont) + Theme.S(20);
            Rectangle cbRect = new Rectangle(Width - cbW - Theme.S(14), Theme.S(10), cbW, Theme.S(22));
            using (GraphicsPath cbp = Theme.CreateRoundedRect(cbRect, Theme.S(11)))
            using (SolidBrush cbb = new SolidBrush(capBadgeBg))
            using (Pen cbpn = new Pen(Theme.WithAlpha(capBadgeFg, 110), 1f))
            {
                g.FillPath(cbb, cbp);
                g.DrawPath(cbpn, cbp);
            }
            TextRenderer.DrawText(g, capBadgeText, _badgeFont, cbRect, capBadgeFg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            // Eased slide-in animation offset
            float eased = 1f - (float)Math.Pow(1f - _slideProgress, 3);
            int slideOffset = (int)Math.Round((1f - eased) * Theme.S(70));

            // Authentic Prospero glassmorphic notification pill
            int cardW = Math.Min(Math.Max(Theme.S(240), Width - Theme.S(36)), Theme.S(540));
            int cardH = Theme.S(86);
            int cardX = Width - cardW - Theme.S(18) + slideOffset;
            int cardY = Theme.S(46);
            Rectangle cardRect = new Rectangle(cardX, cardY, cardW, cardH);

            Rectangle shadowRect = new Rectangle(cardRect.X + Theme.S(3), cardRect.Y + Theme.S(5), cardRect.Width, cardRect.Height);
            using (GraphicsPath shp = Theme.CreateRoundedRect(shadowRect, Theme.S(16)))
            using (SolidBrush shb = new SolidBrush(Color.FromArgb(110, 0, 0, 0)))
            {
                g.FillPath(shb, shp);
            }

            Color gradeColor = isTrophy ? DetectTrophyColor(_subtitle) : opt.Accent;
            Color cardBorder = isTextOnly
                ? Theme.WithAlpha(Theme.BorderStrong, 200)
                : (isTrophy ? Theme.WithAlpha(gradeColor, 165) : Color.FromArgb(0x45, 0x55, 0x72));
            using (GraphicsPath cp = Theme.CreateRoundedRect(cardRect, Theme.S(16)))
            using (LinearGradientBrush cbg = Theme.SafeLinearGradient(cardRect, Color.FromArgb(0x23, 0x2B, 0x3C), Color.FromArgb(0x16, 0x1B, 0x26), 90f))
            using (Pen cpen = new Pen(cardBorder, Math.Max(1.25f, Theme.SF(1.25f))))
            {
                g.FillPath(cbg, cp);
                g.DrawPath(cpen, cp);
            }

            int tx = cardRect.X + Theme.S(18);
            if (!isTextOnly)
            {
                int glowSz = Theme.S(54);
                int badgeSz = Theme.S(44);
                int glowX = cardRect.X + Theme.S(16);
                int glowY = cardRect.Y + (cardRect.Height - glowSz) / 2;
                using (SolidBrush gb = new SolidBrush(Theme.WithAlpha(gradeColor, 52)))
                {
                    g.FillEllipse(gb, glowX, glowY, glowSz, glowSz);
                }
                Rectangle br = new Rectangle(glowX + (glowSz - badgeSz) / 2, glowY + (glowSz - badgeSz) / 2, badgeSz, badgeSz);
                using (LinearGradientBrush grad = Theme.SafeLinearGradient(br, gradeColor, Theme.Blend(gradeColor, Color.Black, 0.42f), 45f))
                {
                    g.FillEllipse(grad, br);
                }
                Bitmap iconBmp = IconStore.GetTinted(opt.LucideName, isTrophy ? Color.FromArgb(0x1E, 0x15, 0x05) : Color.White);
                if (iconBmp != null)
                {
                    int isz = Theme.S(23);
                    g.DrawImage(iconBmp, br.X + (br.Width - isz) / 2, br.Y + (br.Height - isz) / 2, isz, isz);
                }
                tx = glowX + glowSz + Theme.S(14);
            }

            int tw = Math.Max(Theme.S(60), cardRect.Right - tx - Theme.S(18));
            string displayTitle = string.IsNullOrEmpty(_title.Trim()) ? "Notification Title" : _title.Trim();
            string displaySub = string.IsNullOrEmpty(_subtitle.Trim()) ? "" : _subtitle.Trim();

            if (string.IsNullOrEmpty(displaySub))
            {
                Rectangle tr = new Rectangle(tx, cardRect.Y + Theme.S(12), tw, cardRect.Height - Theme.S(24));
                TextRenderer.DrawText(g, displayTitle, _titleFont, tr, Theme.TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
            else
            {
                Rectangle tr = new Rectangle(tx, cardRect.Y + Theme.S(14), tw, Theme.S(29));
                Rectangle sr = new Rectangle(tx, cardRect.Y + Theme.S(45), tw, Theme.S(25));
                TextRenderer.DrawText(g, displayTitle, _titleFont, tr, Theme.TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, displaySub, _subFont, sr, Theme.TextMuted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        private static Color DetectTrophyColor(string sub)
        {
            string s = (sub ?? "").ToLowerInvariant();
            if (s.IndexOf("platinum", StringComparison.Ordinal) >= 0) { return Theme.TrophyPlatinum; }
            if (s.IndexOf("silver", StringComparison.Ordinal) >= 0) { return Theme.TrophySilver; }
            if (s.IndexOf("bronze", StringComparison.Ordinal) >= 0) { return Theme.TrophyBronze; }
            return Theme.TrophyGold;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_animTimer != null) { _animTimer.Stop(); _animTimer.Dispose(); _animTimer = null; }
                _labelFont.Dispose();
                _badgeFont.Dispose();
                _titleFont.Dispose();
                _subFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class SequenceStepRowControl : Control
    {
        public int StepIndex;
        public SequenceStep Step;
        public decimal EffectiveDelay;
        public bool IsActiveStep;
        public Action<SequenceStep> OnTestStep;

        private bool _hover;
        private bool _hoverTest;
        private Rectangle _testRect;
        private readonly Font _numFont;
        private readonly Font _titleFont;
        private readonly Font _subFont;
        private readonly Font _badgeFont;

        public SequenceStepRowControl(int idx, SequenceStep step, decimal defaultDelay)
        {
            StepIndex = idx;
            Step = step;
            EffectiveDelay = step.DelaySecondsOverride > 0m ? step.DelaySecondsOverride : defaultDelay;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);
            Height = Theme.S(62);
            BackColor = Theme.BgCardAlt;
            _numFont = new Font("Segoe UI Semibold", 8.25f, FontStyle.Bold);
            _titleFont = new Font("Segoe UI Semibold", 9.0f, FontStyle.Bold);
            _subFont = new Font("Segoe UI", 8.0f, FontStyle.Regular);
            _badgeFont = new Font("Segoe UI Semibold", 7.25f, FontStyle.Bold);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _hoverTest = false; Cursor = Cursors.Default; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool ot = _testRect.Contains(e.Location);
            if (ot != _hoverTest)
            {
                _hoverTest = ot;
                Cursor = ot ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && _testRect.Contains(e.Location))
            {
                if (OnTestStep != null) { OnTestStep(Step); }
            }
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.Clear(Parent != null ? Parent.BackColor : Theme.BgCardAlt);

            Rectangle rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            Color bg = IsActiveStep ? Color.FromArgb(0x16, 0x2B, 0x45) : (_hover ? Theme.BgCardHover : Theme.BgCard);
            Color bd = IsActiveStep ? Theme.AccentBlueHover : (_hover ? Theme.BorderStrong : Theme.BorderSubtle);

            using (GraphicsPath p = Theme.CreateRoundedRect(rect, Theme.S(8)))
            using (SolidBrush br = new SolidBrush(bg))
            using (Pen pen = new Pen(bd, Math.Max(1f, Theme.SF(IsActiveStep ? 1.6f : 1f))))
            {
                g.FillPath(br, p);
                g.DrawPath(pen, p);
            }

            // Step number pill
            int numSz = Theme.S(26);
            Rectangle nr = new Rectangle(Theme.S(10), (Height - numSz) / 2, numSz, numSz);
            using (SolidBrush nb = new SolidBrush(IsActiveStep ? Theme.AccentBlue : Theme.BgInput))
            {
                g.FillEllipse(nb, nr);
            }
            TextRenderer.DrawText(g, (StepIndex + 1).ToString(), _numFont, nr, IsActiveStep ? Color.White : Theme.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            // Icon chip
            Ps5IconOption opt = PresetCatalog.FindIconByKey(Step.IconKey);
            int chipSz = Theme.S(34);
            Rectangle cr = new Rectangle(nr.Right + Theme.S(9), (Height - chipSz) / 2, chipSz, chipSz);
            using (GraphicsPath cp = Theme.CreateRoundedRect(cr, Theme.S(8)))
            using (SolidBrush cb = new SolidBrush(Theme.WithAlpha(opt.Accent, 42)))
            {
                g.FillPath(cb, cp);
            }
            Bitmap bmp = IconStore.GetTinted(opt.LucideName, opt.Accent);
            if (bmp != null)
            {
                int isz = Theme.S(17);
                g.DrawImage(bmp, cr.X + (chipSz - isz) / 2, cr.Y + (chipSz - isz) / 2, isz, isz);
            }

            // Right side: delay badge + Test button
            int testW = Theme.S(48);
            int testH = Theme.S(26);
            _testRect = new Rectangle(Width - testW - Theme.S(10), (Height - testH) / 2, testW, testH);
            using (GraphicsPath tp = Theme.CreateRoundedRect(_testRect, Theme.S(5)))
            using (SolidBrush tb = new SolidBrush(_hoverTest ? Theme.AccentBlue : Theme.BgInput))
            using (Pen tpen = new Pen(_hoverTest ? Theme.AccentBlueHover : Theme.BorderStrong, 1f))
            {
                g.FillPath(tb, tp);
                g.DrawPath(tpen, tp);
            }
            TextRenderer.DrawText(g, "Test", _badgeFont, _testRect, Theme.TextPrimary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            string dText = EffectiveDelay.ToString("0.0", CultureInfo.InvariantCulture) + "s";
            int dw = Theme.MeasureTextWidth(dText, _badgeFont) + Theme.S(14);
            Rectangle dr = new Rectangle(_testRect.X - dw - Theme.S(7), (Height - Theme.S(22)) / 2, dw, Theme.S(22));
            using (GraphicsPath dp = Theme.CreateRoundedRect(dr, Theme.S(11)))
            using (SolidBrush db = new SolidBrush(Theme.BgInput))
            {
                g.FillPath(db, dp);
            }
            TextRenderer.DrawText(g, dText, _badgeFont, dr, Step.DelaySecondsOverride > 0m ? Theme.AccentTeal : Theme.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            int tx = cr.Right + Theme.S(11);
            int tw = Math.Max(Theme.S(40), dr.X - tx - Theme.S(10));
            Rectangle tr = new Rectangle(tx, Theme.S(11), tw, Theme.S(22));
            Rectangle sr = new Rectangle(tx, Theme.S(33), tw, Theme.S(19));
            TextRenderer.DrawText(g, Step.Title, _titleFont, tr, Theme.TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, string.IsNullOrEmpty(Step.Subtitle) ? "(no subtitle)" : Step.Subtitle, _subFont, sr, Theme.TextMuted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _numFont.Dispose();
                _titleFont.Dispose();
                _subFont.Dispose();
                _badgeFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class TransportModeCardControl : Control
    {
        public string ModeKey;
        public string SubtitleText;
        public string BadgeText;
        public Color AccentColor;
        public bool Selected;

        private bool _hover;
        private readonly Font _titleFont;
        private readonly Font _subFont;
        private readonly Font _badgeFont;

        public TransportModeCardControl(string modeKey, string title, string subtitle, string badge, Color accent)
        {
            ModeKey = modeKey;
            Text = title;
            SubtitleText = subtitle;
            BadgeText = badge;
            AccentColor = accent;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);
            Cursor = Cursors.Hand;
            Height = Theme.S(82);
            BackColor = Theme.BgCard;
            _titleFont = new Font("Segoe UI Semibold", 9.25f, FontStyle.Bold);
            _subFont = new Font("Segoe UI", 8.0f, FontStyle.Regular);
            _badgeFont = new Font("Segoe UI Semibold", 7.0f, FontStyle.Bold);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.BgCard);

            Rectangle rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            Color bg = Selected ? Theme.WithAlpha(AccentColor, 34) : (_hover ? Theme.BgCardHover : Theme.BgCardAlt);
            Color bd = Selected ? AccentColor : (_hover ? Theme.BorderStrong : Theme.BorderSubtle);

            using (GraphicsPath p = Theme.CreateRoundedRect(rect, Theme.S(9)))
            using (SolidBrush br = new SolidBrush(bg))
            using (Pen pen = new Pen(bd, Math.Max(1f, Theme.SF(Selected ? 1.8f : 1f))))
            {
                g.FillPath(br, p);
                g.DrawPath(pen, p);
            }

            // Radio indicator dot
            int dotSz = Theme.S(14);
            Rectangle dr = new Rectangle(Theme.S(12), Theme.S(13), dotSz, dotSz);
            using (Pen dpen = new Pen(Selected ? AccentColor : Theme.BorderStrong, 1.5f))
            {
                g.DrawEllipse(dpen, dr);
            }
            if (Selected)
            {
                Rectangle inner = new Rectangle(dr.X + Theme.S(4), dr.Y + Theme.S(4), Theme.S(6), Theme.S(6));
                using (SolidBrush db = new SolidBrush(AccentColor))
                {
                    g.FillEllipse(db, inner);
                }
            }

            int badgeW = Theme.MeasureTextWidth(BadgeText, _badgeFont) + Theme.S(12);
            Rectangle brRect = new Rectangle(Width - badgeW - Theme.S(10), Theme.S(10), badgeW, Theme.S(18));
            using (GraphicsPath bp = Theme.CreateRoundedRect(brRect, Theme.S(9)))
            using (SolidBrush bb = new SolidBrush(Theme.WithAlpha(AccentColor, 38)))
            {
                g.FillPath(bb, bp);
            }
            TextRenderer.DrawText(g, BadgeText, _badgeFont, brRect, AccentColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            Rectangle tr = new Rectangle(dr.Right + Theme.S(8), Theme.S(9), Math.Max(20, brRect.X - dr.Right - Theme.S(14)), Theme.S(22));
            TextRenderer.DrawText(g, Text, _titleFont, tr, Theme.TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            Rectangle sr = new Rectangle(Theme.S(12), Theme.S(35), Math.Max(20, Width - Theme.S(24)), Theme.S(38));
            TextRenderer.DrawText(g, SubtitleText, _subFont, sr, Theme.TextMuted, TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _titleFont.Dispose();
                _subFont.Dispose();
                _badgeFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}

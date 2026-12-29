using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace PS5DebugToast
{
    internal sealed class MainForm : Form
    {
        private readonly AppSettings _settings;
        private bool _isFullscreen;
        private Rectangle _normalRestoreBounds;
        private bool _suppressSequenceSync;
        private bool _suppressSettingsSave;
        private int _activeTabIndex;
        private PresetItem _editingCustomPreset;
        private TextBox _lastFocusedStudioBox;
        private ConsoleHealthReport _lastHealthReport;
        private readonly List<DiscoveredConsole> _discoveredConsoles = new List<DiscoveredConsole>();

        // Fonts
        private readonly Font _fontRegular;
        private readonly Font _fontSmall;
        private readonly Font _fontSmallBold;
        private readonly Font _fontBtnBold;
        private readonly Font _fontTitle;
        private readonly Font _fontSection;
        private readonly Font _fontMono;

        // Chrome
        private Panel _headerBar;
        private PictureBox _appLogoBox;
        private Label _appTitleLabel;
        private StatusPillControl _statusPill;
        private Label _consolePrefixLabel;
        private ConsoleSelectorControl _consoleSelector;
        private ModernButton _scanHeaderBtn;
        private DarkDropdownControl _transportDropdown;
        private ModernButton _probeHeaderBtn;
        private ModernButton _fullscreenBtn;
        private ModernButton _fsMinBtn;
        private ModernButton _fsCloseBtn;

        // Nav
        private Panel _navBar;
        private NavTabButton _tabPresetsBtn;
        private NavTabButton _tabStudioBtn;
        private NavTabButton _tabSeqBtn;
        private NavTabButton _tabStandaloneBtn;

        // Pages
        private Panel _contentHost;
        private Panel _pagePresets;
        private Panel _pageStudio;
        private Panel _pageSeq;
        private Panel _pageStandalone;

        // Tab 1: Preset Deck
        private readonly List<PresetItem> _customPresets = new List<PresetItem>();
        private readonly List<PresetItem> _filteredPresets = new List<PresetItem>();
        private readonly List<ModernButton> _catButtons = new List<ModernButton>();
        private string _activeCategory = PresetCatalog.CatAll;
        private Panel _presetsTopPanel;
        private Panel _catPanel;
        private Panel _actionRowPanel;
        private InputFrame _searchFrame;
        private DarkToggleSwitch _clickSendToggle;
        private ModernButton _importBtn;
        private ModernButton _exportBtn;
        private ModernButton _randomBtn;
        private Panel _cardsScrollPanel;
        private Panel _cardsCanvas;
        private Label _emptyPresetsLabel;
        private readonly Random _rng = new Random();

        // Tab 2: Toast Studio
        private Panel _studioLeftCard;
        private Panel _studioRightCard;
        private ToastPreviewControl _preview;
        private Label _trophyFillLbl;
        private ModernButton _trophyBronzeBtn;
        private ModernButton _trophySilverBtn;
        private ModernButton _trophyGoldBtn;
        private ModernButton _trophyPlatBtn;
        private ModernButton _popPreviewBtn;
        private Label _studioTitleLbl;
        private InputFrame _titleFrame;
        private Label _studioSubLbl;
        private InputFrame _subtitleFrame;
        private Label _tokenLbl;
        private readonly List<ModernButton> _tokenChips = new List<ModernButton>();
        private Label _iconGalleryLbl;
        private IconTileGalleryControl _iconGallery;
        private Label _customUriLbl;
        private InputFrame _customUriFrame;
        private ModernButton _sendCustomBtn;
        private ModernButton _savePresetBtn;
        private ModernButton _updatePresetBtn;
        private ModernButton _clearCustomBtn;
        private Label _historyHeadingLbl;
        private ModernButton _clearHistoryBtn;
        private Panel _historyScrollPanel;
        private Panel _historyCanvas;
        private readonly List<SendHistoryEntry> _history = new List<SendHistoryEntry>();

        // Tab 3: Sequence Director
        private Panel _seqLeftCard;
        private Panel _seqRightCard;
        private DarkDropdownControl _seqPresetDropdown;
        private ModernButton _saveSeqBtn;
        private ModernButton _deleteSeqBtn;
        private StatusPillControl _seqProgressPill;
        private Panel _seqTimelineScroll;
        private Panel _seqTimelineCanvas;
        private ModernButton _addStudioStepBtn;
        private Label _seqScriptHeading;
        private Label _seqHintLbl;
        private TextBox _sequenceBox;
        private Label _seqDelayLbl;
        private DarkStepperControl _delayStepper;
        private DarkToggleSwitch _loopToggle;
        private ModernButton _runSeqBtn;
        private ModernButton _stopSeqBtn;
        private readonly List<SequencePreset> _customSequences = new List<SequencePreset>();
        private readonly List<SequenceStepRowControl> _timelineRows = new List<SequenceStepRowControl>();
        private CancellationTokenSource _seqCts;
        private bool _sequenceRunning;

        // Tab 4: Standalone & Console Hub
        private Panel _hubTransportCard;
        private Panel _hubToolkitCard;
        private Panel _hubDiscoverCard;
        private Panel _hubHealthCard;
        private Label _hubTransportTitle;
        private readonly List<TransportModeCardControl> _modeCards = new List<TransportModeCardControl>();
        private Label _elfPortLbl;
        private InputFrame _elfPortFrame;
        private Label _notifyPortLbl;
        private InputFrame _notifyPortFrame;
        private Label _engineUrlLbl;
        private InputFrame _engineUrlFrame;
        private DarkToggleSwitch _allowLanToggle;
        private Label _hubToolkitTitle;
        private Label _hubToolkitDesc;
        private ModernButton _exportElfBtn;
        private ModernButton _exportJsBtn;
        private ModernButton _exportCBtn;
        private Label _hubDiscoverTitle;
        private ModernButton _scanLanBtn;
        private Panel _discoverScroll;
        private Panel _discoverCanvas;
        private Label _hubHealthTitle;
        private ModernButton _reprobeBtn;
        private ModernButton _testToastBtn;
        private Panel _healthCanvas;

        // Footer & Log
        private Panel _footerBar;
        private Label _footerStatusLabel;
        private Label _footerTransportLabel;
        private ModernButton _toggleLogBtn;
        private Panel _logDrawer;
        private Label _logHeadingLabel;
        private ModernButton _clearLogBtn;
        private TextBox _logBox;

        public MainForm(AppSettings settings)
        {
            _settings = settings ?? new AppSettings();

            _fontRegular = new Font("Segoe UI", 9.25f, FontStyle.Regular);
            _fontSmall = new Font("Segoe UI", 8.25f, FontStyle.Regular);
            _fontSmallBold = new Font("Segoe UI Semibold", 8.25f, FontStyle.Bold);
            _fontBtnBold = new Font("Segoe UI Semibold", 9.0f, FontStyle.Bold);
            _fontTitle = new Font("Segoe UI Semibold", 12.5f, FontStyle.Bold);
            _fontSection = new Font("Segoe UI Semibold", 8.25f, FontStyle.Bold);
            _fontMono = new Font("Consolas", 9.25f, FontStyle.Regular);

            Text = "PS5 Debug Toast";
            BackColor = Theme.BgWindow;
            ForeColor = Theme.TextPrimary;
            Font = _fontRegular;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimumSize = new Size(Theme.S(980), Theme.S(680));
            MinimizeBox = true;
            MaximizeBox = true;
            KeyPreview = true;
            DoubleBuffered = true;

            try
            {
                Icon assoc = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (assoc != null) { Icon = assoc; }
            }
            catch { }

            _normalRestoreBounds = ComputeInitialBounds(Screen.PrimaryScreen);
            StartPosition = FormStartPosition.Manual;
            Bounds = _normalRestoreBounds;

            _customPresets.AddRange(SettingsStore.LoadCustomPresets());
            _customSequences.AddRange(SettingsStore.LoadCustomSequences());
            _history.AddRange(SettingsStore.LoadHistory());

            // Ensure default console exists in saved list
            EnsureConsoleInSavedList(_settings.SelectedConsoleHost, _settings.SelectedConsoleName, "saved");

            BuildUi();
            PopulateSequenceDropdown(0);
            RefreshCategoryCounts();
            RebuildPresetGrid();
            RebuildHistoryList();
            RebuildSequenceTimeline(-1);
            RebuildHealthMatrix();
            RebuildDiscoverList();
            SyncModeCardsVisual();
            UpdateTabBadges();
            SwitchTab(0);
            LayoutAll();

            Shown += delegate(object sender, EventArgs e)
            {
                LayoutAll();
                ProbeConnectionAsync(false);
            };

            SizeChanged += delegate(object sender, EventArgs e)
            {
                if (WindowState != FormWindowState.Minimized)
                {
                    LayoutAll();
                }
            };

            KeyDown += HandleGlobalKeyDown;

            FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                StopSequence();
                PersistSettings();
            };
        }

        private Rectangle ComputeInitialBounds(Screen screen)
        {
            Rectangle wa = screen.WorkingArea;
            int w = Math.Min(Theme.S(1240), wa.Width - Theme.S(36));
            int h = Math.Min(Theme.S(820), wa.Height - Theme.S(36));
            int x = wa.X + (wa.Width - w) / 2;
            int y = wa.Y + (wa.Height - h) / 2;
            return new Rectangle(x, y, w, h);
        }

        private void HandleGlobalKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.F11)
            {
                e.Handled = true;
                ToggleFullscreen();
                return;
            }
            if (e.KeyCode == Keys.Escape && _isFullscreen)
            {
                e.Handled = true;
                SetFullscreen(false);
                return;
            }
            if (e.KeyCode >= Keys.F1 && e.KeyCode <= Keys.F8 && _activeTabIndex == 0 && !e.Control && !e.Alt)
            {
                int idx = (int)e.KeyCode - (int)Keys.F1;
                if (idx >= 0 && idx < _filteredPresets.Count)
                {
                    e.Handled = true;
                    PresetItem item = _filteredPresets[idx];
                    PresetCardControl card = FindPresetCard(item);
                    SendToastAsync(item.Title, item.Subtitle, item.IconUri, item.IconKey, card);
                }
            }
        }

        private void ToggleFullscreen()
        {
            SetFullscreen(!_isFullscreen);
        }

        private void SetFullscreen(bool fullscreen)
        {
            if (_isFullscreen == fullscreen) { return; }
            Screen currentScreen = Screen.FromControl(this);
            _isFullscreen = fullscreen;

            SuspendLayout();
            try
            {
                if (_isFullscreen)
                {
                    if (WindowState == FormWindowState.Normal) { _normalRestoreBounds = Bounds; }
                    FormBorderStyle = FormBorderStyle.None;
                    WindowState = FormWindowState.Normal;
                    Bounds = currentScreen.Bounds;
                    _fullscreenBtn.Text = "Exit FS";
                    _fsMinBtn.Visible = true;
                    _fsCloseBtn.Visible = true;
                }
                else
                {
                    FormBorderStyle = FormBorderStyle.Sizable;
                    WindowState = FormWindowState.Normal;
                    Bounds = _normalRestoreBounds;
                    _fullscreenBtn.Text = "Fullscreen";
                    _fsMinBtn.Visible = false;
                    _fsCloseBtn.Visible = false;
                }
            }
            finally
            {
                ResumeLayout(true);
            }
            LayoutAll();
        }

        public void SelectTabForDump(int index)
        {
            SwitchTab(index);
            LayoutAll();
        }

        public void SetFullscreenForDump(bool fullscreen)
        {
            SetFullscreen(fullscreen);
        }

        private void BuildUi()
        {
            _contentHost = new Panel();
            _contentHost.Dock = DockStyle.Fill;
            _contentHost.BackColor = Theme.BgWindow;
            _contentHost.Padding = Theme.SPad(16, 4, 16, 10);

            _pagePresets = BuildPresetsPage();
            _pageStudio = BuildStudioPage();
            _pageSeq = BuildSequencePage();
            _pageStandalone = BuildStandalonePage();

            _contentHost.Controls.Add(_pagePresets);
            _contentHost.Controls.Add(_pageStudio);
            _contentHost.Controls.Add(_pageSeq);
            _contentHost.Controls.Add(_pageStandalone);

            _navBar = BuildNavBar();
            _headerBar = BuildHeaderBar();
            _footerBar = BuildFooterBar();
            _logDrawer = BuildLogDrawer();

            Controls.Add(_contentHost);
            Controls.Add(_logDrawer);
            Controls.Add(_footerBar);
            Controls.Add(_navBar);
            Controls.Add(_headerBar);
        }

        private Panel BuildHeaderBar()
        {
            Panel bar = new Panel();
            bar.Dock = DockStyle.Top;
            bar.Height = Theme.S(64);
            bar.BackColor = Theme.BgHeader;
            bar.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Theme.BorderSubtle, 1f))
                {
                    e.Graphics.DrawLine(pen, 0, bar.Height - 1, bar.Width, bar.Height - 1);
                }
            };

            _appLogoBox = new PictureBox();
            _appLogoBox.BackColor = Theme.BgHeader;
            _appLogoBox.SizeMode = PictureBoxSizeMode.Zoom;
            _appLogoBox.Size = new Size(Theme.S(34), Theme.S(34));
            Bitmap logoBmp = new Bitmap(Theme.S(34), Theme.S(34), PixelFormat.Format32bppArgb);
            using (Graphics lg = Graphics.FromImage(logoBmp))
            {
                lg.SmoothingMode = SmoothingMode.AntiAlias;
                lg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                Rectangle lr = new Rectangle(0, 0, logoBmp.Width - 1, logoBmp.Height - 1);
                using (GraphicsPath lp = Theme.CreateRoundedRect(lr, Theme.S(9)))
                using (LinearGradientBrush grad = Theme.SafeLinearGradient(lr, Theme.AccentBlueHover, Color.FromArgb(0x00, 0x52, 0xA8), 45f))
                {
                    lg.FillPath(grad, lp);
                }
                Bitmap gp = IconStore.GetTinted("gamepad-2", Color.White);
                if (gp != null)
                {
                    int isz = Theme.S(20);
                    lg.DrawImage(gp, (logoBmp.Width - isz) / 2, (logoBmp.Height - isz) / 2, isz, isz);
                }
            }
            _appLogoBox.Image = logoBmp;

            _appTitleLabel = new Label();
            _appTitleLabel.Text = "PS5 Debug Toast";
            _appTitleLabel.Font = _fontTitle;
            _appTitleLabel.ForeColor = Theme.TextPrimary;
            _appTitleLabel.AutoSize = true;

            _statusPill = new StatusPillControl(_fontSmallBold);
            _statusPill.SetState("Standalone", Theme.BgInput, Theme.TextMuted, Theme.TextMuted);

            _consolePrefixLabel = new Label();
            _consolePrefixLabel.Text = "PS5:";
            _consolePrefixLabel.Font = _fontSmallBold;
            _consolePrefixLabel.ForeColor = Theme.TextMuted;
            _consolePrefixLabel.AutoSize = true;

            string initialConsoleDisplay = _settings.SelectedConsoleHost;
            if (!string.IsNullOrEmpty(_settings.SelectedConsoleName) &&
                !string.Equals(_settings.SelectedConsoleName, _settings.SelectedConsoleHost, StringComparison.OrdinalIgnoreCase))
            {
                initialConsoleDisplay = string.Format("{0} ({1})", _settings.SelectedConsoleName, _settings.SelectedConsoleHost);
            }
            _consoleSelector = new ConsoleSelectorControl(initialConsoleDisplay, _fontRegular);
            _consoleSelector.SetEntries(_settings.SavedConsoles);
            _consoleSelector.IpBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    ProbeConnectionAsync(true);
                }
            };
            _consoleSelector.ConsoleChanged += delegate(object s, EventArgs e)
            {
                if (_suppressSettingsSave) { return; }
                string host = ToastRouter.ExtractConsoleHost(_consoleSelector.IpBox.Text);
                string clean, err;
                if (SecurityGuard.ValidateConsoleHost(host, out clean, out err))
                {
                    _settings.SelectedConsoleHost = clean;
                }
            };

            _scanHeaderBtn = MakeDarkButton("Scan", "wifi");
            _scanHeaderBtn.Click += delegate(object s, EventArgs e)
            {
                SwitchTab(3);
                RunLanDiscoveryAsync();
            };

            _transportDropdown = new DarkDropdownControl(_fontSmallBold);
            List<DarkDropdownOption> modes = new List<DarkDropdownOption>();
            modes.Add(new DarkDropdownOption("auto", "Auto (Smart)", "zap", Theme.StatusGreen, "auto"));
            modes.Add(new DarkDropdownOption("elfldr", "Direct ELF :9021", "terminal", Theme.AccentBlueHover, "elfldr"));
            modes.Add(new DarkDropdownOption("tcp_notify", "Notify :6969", "bell", Theme.AccentTeal, "tcp_notify"));
            modes.Add(new DarkDropdownOption("ps5upload", "PS5Upload Bridge", "cloud", Theme.StatusAmber, "ps5upload"));
            _transportDropdown.SetItems(modes, 0);
            _transportDropdown.SelectByKey(_settings.TransportMode);
            _transportDropdown.SelectedIndexChanged += delegate(object s, EventArgs e)
            {
                DarkDropdownOption opt = _transportDropdown.SelectedItem;
                if (opt != null)
                {
                    SetTransportMode(opt.Key);
                }
            };

            _probeHeaderBtn = MakeDarkButton("Probe", "refresh-cw");
            _probeHeaderBtn.Click += delegate(object s, EventArgs e)
            {
                ProbeConnectionAsync(true);
            };

            _fullscreenBtn = MakeDarkButton("Fullscreen", null);
            _fullscreenBtn.Click += delegate(object s, EventArgs e)
            {
                ToggleFullscreen();
            };

            _fsMinBtn = MakeDarkButton("_", null);
            _fsMinBtn.Visible = false;
            _fsMinBtn.Click += delegate(object s, EventArgs e) { WindowState = FormWindowState.Minimized; };

            _fsCloseBtn = new ModernButton("X", Color.FromArgb(0x4A, 0x1B, 0x1B), Theme.StatusRed, Theme.StatusRed, Color.White, _fontBtnBold, null);
            _fsCloseBtn.Visible = false;
            _fsCloseBtn.Click += delegate(object s, EventArgs e) { Close(); };

            bar.Controls.Add(_appLogoBox);
            bar.Controls.Add(_appTitleLabel);
            bar.Controls.Add(_statusPill);
            bar.Controls.Add(_consolePrefixLabel);
            bar.Controls.Add(_consoleSelector);
            bar.Controls.Add(_scanHeaderBtn);
            bar.Controls.Add(_transportDropdown);
            bar.Controls.Add(_probeHeaderBtn);
            bar.Controls.Add(_fullscreenBtn);
            bar.Controls.Add(_fsMinBtn);
            bar.Controls.Add(_fsCloseBtn);
            return bar;
        }

        private Panel BuildNavBar()
        {
            Panel bar = new Panel();
            bar.Dock = DockStyle.Top;
            bar.Height = Theme.S(54);
            bar.BackColor = Theme.BgWindow;

            _tabPresetsBtn = new NavTabButton("Preset Deck", "sparkles", _fontBtnBold);
            _tabPresetsBtn.Click += delegate(object s, EventArgs e) { SwitchTab(0); };

            _tabStudioBtn = new NavTabButton("Toast Studio", "gamepad-2", _fontBtnBold);
            _tabStudioBtn.Click += delegate(object s, EventArgs e) { SwitchTab(1); };

            _tabSeqBtn = new NavTabButton("Sequence Director", "list-ordered", _fontBtnBold);
            _tabSeqBtn.Click += delegate(object s, EventArgs e) { SwitchTab(2); };

            _tabStandaloneBtn = new NavTabButton("Standalone & Console", "wifi", _fontBtnBold);
            _tabStandaloneBtn.BadgeText = "LAN";
            _tabStandaloneBtn.Click += delegate(object s, EventArgs e) { SwitchTab(3); };

            bar.Controls.Add(_tabPresetsBtn);
            bar.Controls.Add(_tabStudioBtn);
            bar.Controls.Add(_tabSeqBtn);
            bar.Controls.Add(_tabStandaloneBtn);
            return bar;
        }

        private void SwitchTab(int index)
        {
            _activeTabIndex = index;
            _pagePresets.Visible = (index == 0);
            _pageStudio.Visible = (index == 1);
            _pageSeq.Visible = (index == 2);
            _pageStandalone.Visible = (index == 3);

            _tabPresetsBtn.Active = (index == 0);
            _tabStudioBtn.Active = (index == 1);
            _tabSeqBtn.Active = (index == 2);
            _tabStandaloneBtn.Active = (index == 3);

            _tabPresetsBtn.Invalidate();
            _tabStudioBtn.Invalidate();
            _tabSeqBtn.Invalidate();
            _tabStandaloneBtn.Invalidate();

            LayoutContentPages();
        }

        private Panel BuildPresetsPage()
        {
            Panel page = new Panel();
            page.Dock = DockStyle.Fill;
            page.BackColor = Theme.BgWindow;

            _presetsTopPanel = new Panel();
            _presetsTopPanel.Dock = DockStyle.Top;
            _presetsTopPanel.Height = Theme.S(96);
            _presetsTopPanel.BackColor = Theme.BgWindow;

            _catPanel = new Panel();
            _catPanel.BackColor = Theme.BgWindow;
            for (int i = 0; i < PresetCatalog.Categories.Length; i++)
            {
                string cat = PresetCatalog.Categories[i];
                ModernButton pill = new ModernButton(cat, Theme.BgCard, Theme.BgCardHover, Theme.BorderSubtle, Theme.TextMuted, _fontSmallBold, cat == PresetCatalog.CatFavorites ? "star" : null);
                pill.CornerRadius = 15;
                pill.Tag = cat;
                pill.Click += delegate(object sender, EventArgs e)
                {
                    _activeCategory = (string)((ModernButton)sender).Tag;
                    StyleCategoryPills();
                    RebuildPresetGrid();
                };
                _catButtons.Add(pill);
                _catPanel.Controls.Add(pill);
            }

            _actionRowPanel = new Panel();
            _actionRowPanel.Height = Theme.S(42);
            _actionRowPanel.BackColor = Theme.BgWindow;

            _searchFrame = new InputFrame("", _fontRegular, "Search presets by title, subtitle, or token (F1-F8 quick-fire top 8)...", 0);
            _searchFrame.Height = Theme.S(36);
            _searchFrame.InnerBox.TextChanged += delegate(object sender, EventArgs e) { RebuildPresetGrid(); };

            _clickSendToggle = new DarkToggleSwitch("Click = Send", _settings.ClickToSend, _fontSmallBold);
            _clickSendToggle.CheckedChanged += delegate(object s, EventArgs e)
            {
                _settings.ClickToSend = _clickSendToggle.Checked;
                PersistSettings();
            };

            _importBtn = MakeDarkButton("Import", null);
            _importBtn.Click += delegate(object s, EventArgs e) { ImportCustomPresets(); };

            _exportBtn = MakeDarkButton("Export", null);
            _exportBtn.Click += delegate(object s, EventArgs e) { ExportCustomPresets(); };

            _randomBtn = new ModernButton("Random!", Theme.StatusAmber, Theme.TrophyGold, Theme.StatusAmber, Color.FromArgb(0x16, 0x11, 0x05), _fontBtnBold, "zap");
            _randomBtn.Height = Theme.S(36);
            _randomBtn.Click += delegate(object s, EventArgs e) { SendRandomPreset(); };

            _actionRowPanel.Controls.Add(_searchFrame);
            _actionRowPanel.Controls.Add(_clickSendToggle);
            _actionRowPanel.Controls.Add(_importBtn);
            _actionRowPanel.Controls.Add(_exportBtn);
            _actionRowPanel.Controls.Add(_randomBtn);

            _presetsTopPanel.Controls.Add(_catPanel);
            _presetsTopPanel.Controls.Add(_actionRowPanel);

            _cardsScrollPanel = new Panel();
            _cardsScrollPanel.Dock = DockStyle.Fill;
            _cardsScrollPanel.AutoScroll = true;
            _cardsScrollPanel.BackColor = Theme.BgWindow;
            NativeMethods.SetDarkScrollbars(_cardsScrollPanel);

            _cardsCanvas = new Panel();
            _cardsCanvas.BackColor = Theme.BgWindow;
            _cardsCanvas.Location = new Point(0, 0);
            _cardsScrollPanel.Controls.Add(_cardsCanvas);

            _emptyPresetsLabel = new Label();
            _emptyPresetsLabel.Text = "No presets match your filter. Star presets with ★ or create one in Toast Studio.";
            _emptyPresetsLabel.ForeColor = Theme.TextMuted;
            _emptyPresetsLabel.Font = _fontRegular;
            _emptyPresetsLabel.AutoSize = false;
            _emptyPresetsLabel.TextAlign = ContentAlignment.MiddleCenter;
            _emptyPresetsLabel.Height = Theme.S(80);
            _emptyPresetsLabel.Visible = false;

            page.Controls.Add(_cardsScrollPanel);
            page.Controls.Add(_presetsTopPanel);
            return page;
        }

        private Panel BuildStudioPage()
        {
            Panel page = new Panel();
            page.Dock = DockStyle.Fill;
            page.BackColor = Theme.BgWindow;

            _studioLeftCard = MakeCardPanel();
            _studioRightCard = MakeCardPanel();

            _preview = new ToastPreviewControl();
            _preview.TransportMode = _settings.TransportMode;

            // Quick Trophy row
            _trophyFillLbl = MakeFieldLabel("Quick Trophy:");
            _trophyBronzeBtn = new ModernButton("Bronze", Color.FromArgb(0x36, 0x22, 0x15), Color.FromArgb(0x4E, 0x30, 0x1D), Theme.TrophyBronze, Theme.TrophyBronze, _fontSmallBold, "trophy");
            _trophyBronzeBtn.Click += delegate(object s, EventArgs e) { FillTrophy("Bronze - Certified Skill Issue (99.9%)"); };

            _trophySilverBtn = new ModernButton("Silver", Color.FromArgb(0x25, 0x2D, 0x3A), Color.FromArgb(0x36, 0x42, 0x55), Theme.TrophySilver, Theme.TrophySilver, _fontSmallBold, "trophy");
            _trophySilverBtn.Click += delegate(object s, EventArgs e) { FillTrophy("Silver - Died to the Tutorial Boss (12.1%)"); };

            _trophyGoldBtn = new ModernButton("Gold", Color.FromArgb(0x38, 0x2C, 0x10), Color.FromArgb(0x52, 0x40, 0x15), Theme.TrophyGold, Theme.TrophyGold, _fontSmallBold, "trophy");
            _trophyGoldBtn.Click += delegate(object s, EventArgs e) { FillTrophy("Gold - Blame the Controller (4.2%)"); };

            _trophyPlatBtn = new ModernButton("Platinum", Color.FromArgb(0x13, 0x30, 0x44), Color.FromArgb(0x1B, 0x45, 0x62), Theme.TrophyPlatinum, Theme.TrophyPlatinum, _fontSmallBold, "trophy");
            _trophyPlatBtn.Click += delegate(object s, EventArgs e) { FillTrophy("Platinum - Touch Grass (Ultra Rare 0.01%)"); };

            _popPreviewBtn = MakeDarkButton("Animate", "play");
            _popPreviewBtn.Click += delegate(object s, EventArgs e) { _preview.TriggerPopAnimation(); };

            _studioTitleLbl = MakeFieldLabel("Title:");
            _titleFrame = new InputFrame("You have earned a trophy!", _fontRegular, "e.g. You have earned a trophy!", SecurityGuard.MaxTitleLength);
            _titleFrame.InnerBox.TextChanged += delegate(object s, EventArgs e) { UpdatePreview(); };
            _titleFrame.InnerBox.KeyDown += ComposerKeyDown;
            _titleFrame.InnerBox.GotFocus += delegate(object s, EventArgs e) { _lastFocusedStudioBox = _titleFrame.InnerBox; };

            _studioSubLbl = MakeFieldLabel("Subtitle:");
            _subtitleFrame = new InputFrame("Platinum - Touch Grass (Ultra Rare 0.01%)", _fontRegular, "Optional second line...", SecurityGuard.MaxSubtitleLength);
            _subtitleFrame.InnerBox.TextChanged += delegate(object s, EventArgs e) { UpdatePreview(); };
            _subtitleFrame.InnerBox.KeyDown += ComposerKeyDown;
            _subtitleFrame.InnerBox.GotFocus += delegate(object s, EventArgs e) { _lastFocusedStudioBox = _subtitleFrame.InnerBox; };
            _lastFocusedStudioBox = _subtitleFrame.InnerBox;

            _tokenLbl = MakeFieldLabel("Insert Token:");
            string[] tokens = new string[] { "{time}", "{date}", "{console}", "{ip}", "{rand100}", "{fps}" };
            for (int i = 0; i < tokens.Length; i++)
            {
                string tok = tokens[i];
                ModernButton chip = new ModernButton(tok, Theme.BgInput, Theme.BgCardHover, Theme.BorderSubtle, Theme.AccentTeal, _fontSmallBold, null);
                chip.Height = Theme.S(26);
                chip.CornerRadius = 12;
                chip.Click += delegate(object s, EventArgs e) { InsertTokenIntoStudio(tok); };
                _tokenChips.Add(chip);
                _studioLeftCard.Controls.Add(chip);
            }

            _iconGalleryLbl = MakeFieldLabel("PS5 Icon:");
            _iconGallery = new IconTileGalleryControl();
            _iconGallery.SelectedKey = "trophy";
            _iconGallery.SelectionChanged += delegate(object s, EventArgs e)
            {
                UpdateCustomUriVisibility();
                UpdatePreview();
            };

            _customUriLbl = MakeFieldLabel("Custom URI:");
            _customUriFrame = new InputFrame("", _fontRegular, "cxml://psnotification/... or https://...", SecurityGuard.MaxIconUriLength);
            _customUriFrame.InnerBox.KeyDown += ComposerKeyDown;

            _sendCustomBtn = new ModernButton("Send to PS5", Theme.AccentBlue, Theme.AccentBlueHover, Theme.AccentBlueHover, Color.White, _fontBtnBold, "send");
            _sendCustomBtn.Height = Theme.S(40);
            _sendCustomBtn.Click += delegate(object s, EventArgs e)
            {
                _preview.TriggerPopAnimation();
                SendToastAsync(_titleFrame.InnerBox.Text, _subtitleFrame.InnerBox.Text, GetSelectedStudioIconUri(), _iconGallery.SelectedKey, null);
            };

            _savePresetBtn = MakeDarkButton("Save New Preset", "star");
            _savePresetBtn.Height = Theme.S(40);
            _savePresetBtn.Click += delegate(object s, EventArgs e) { SaveCurrentAsCustomPreset(); };

            _updatePresetBtn = new ModernButton("Update Preset", Theme.AccentTeal, Color.FromArgb(0x2D, 0xD4, 0xBF), Theme.AccentTeal, Color.FromArgb(0x06, 0x1A, 0x17), _fontBtnBold, null);
            _updatePresetBtn.Height = Theme.S(40);
            _updatePresetBtn.Visible = false;
            _updatePresetBtn.Click += delegate(object s, EventArgs e) { UpdateEditingCustomPreset(); };

            _clearCustomBtn = MakeDarkButton("Clear", null);
            _clearCustomBtn.Height = Theme.S(40);
            _clearCustomBtn.Click += delegate(object s, EventArgs e)
            {
                _editingCustomPreset = null;
                _updatePresetBtn.Visible = false;
                _titleFrame.InnerBox.Text = "";
                _subtitleFrame.InnerBox.Text = "";
                _customUriFrame.InnerBox.Text = "";
                _iconGallery.SelectedKey = "default";
                UpdateCustomUriVisibility();
                UpdatePreview();
                LayoutStudioPage();
                _titleFrame.InnerBox.Focus();
            };

            _studioLeftCard.Controls.Add(_preview);
            _studioLeftCard.Controls.Add(_trophyFillLbl);
            _studioLeftCard.Controls.Add(_trophyBronzeBtn);
            _studioLeftCard.Controls.Add(_trophySilverBtn);
            _studioLeftCard.Controls.Add(_trophyGoldBtn);
            _studioLeftCard.Controls.Add(_trophyPlatBtn);
            _studioLeftCard.Controls.Add(_popPreviewBtn);
            _studioLeftCard.Controls.Add(_studioTitleLbl);
            _studioLeftCard.Controls.Add(_titleFrame);
            _studioLeftCard.Controls.Add(_studioSubLbl);
            _studioLeftCard.Controls.Add(_subtitleFrame);
            _studioLeftCard.Controls.Add(_tokenLbl);
            _studioLeftCard.Controls.Add(_iconGalleryLbl);
            _studioLeftCard.Controls.Add(_iconGallery);
            _studioLeftCard.Controls.Add(_customUriLbl);
            _studioLeftCard.Controls.Add(_customUriFrame);
            _studioLeftCard.Controls.Add(_sendCustomBtn);
            _studioLeftCard.Controls.Add(_savePresetBtn);
            _studioLeftCard.Controls.Add(_updatePresetBtn);
            _studioLeftCard.Controls.Add(_clearCustomBtn);

            // Right card: History & quick re-fire
            _historyHeadingLbl = new Label();
            _historyHeadingLbl.Text = "RECENT SEND HISTORY";
            _historyHeadingLbl.Font = _fontSection;
            _historyHeadingLbl.ForeColor = Theme.TextMuted;
            _historyHeadingLbl.AutoSize = true;

            _clearHistoryBtn = MakeDarkButton("Clear", null);
            _clearHistoryBtn.Height = Theme.S(26);
            _clearHistoryBtn.Click += delegate(object s, EventArgs e)
            {
                _history.Clear();
                try { SettingsStore.SaveHistory(_history); } catch { }
                RebuildHistoryList();
                UpdateTabBadges();
            };

            _historyScrollPanel = new Panel();
            _historyScrollPanel.AutoScroll = true;
            _historyScrollPanel.BackColor = Theme.BgCard;
            NativeMethods.SetDarkScrollbars(_historyScrollPanel);

            _historyCanvas = new Panel();
            _historyCanvas.BackColor = Theme.BgCard;
            _historyScrollPanel.Controls.Add(_historyCanvas);

            _studioRightCard.Controls.Add(_historyHeadingLbl);
            _studioRightCard.Controls.Add(_clearHistoryBtn);
            _studioRightCard.Controls.Add(_historyScrollPanel);

            page.Controls.Add(_studioLeftCard);
            page.Controls.Add(_studioRightCard);
            UpdateCustomUriVisibility();
            UpdatePreview();
            return page;
        }

        private Panel BuildSequencePage()
        {
            Panel page = new Panel();
            page.Dock = DockStyle.Fill;
            page.BackColor = Theme.BgWindow;

            _seqLeftCard = MakeCardPanel();
            _seqRightCard = MakeCardPanel();

            _seqPresetDropdown = new DarkDropdownControl(_fontRegular);
            _seqPresetDropdown.SelectedIndexChanged += delegate(object s, EventArgs e)
            {
                LoadSelectedSequencePreset();
            };

            _saveSeqBtn = MakeDarkButton("Save", "star");
            _saveSeqBtn.Click += delegate(object s, EventArgs e) { SaveCurrentSequenceAsCustom(); };

            _deleteSeqBtn = MakeDarkButton("Del", null);
            _deleteSeqBtn.Click += delegate(object s, EventArgs e) { DeleteSelectedCustomSequence(); };

            _seqProgressPill = new StatusPillControl(_fontSmallBold);
            _seqProgressPill.SetState("Idle", Theme.BgInput, Theme.TextMuted, Theme.TextMuted);

            _seqTimelineScroll = new Panel();
            _seqTimelineScroll.AutoScroll = true;
            _seqTimelineScroll.BackColor = Theme.BgCardAlt;
            NativeMethods.SetDarkScrollbars(_seqTimelineScroll);
            _seqTimelineScroll.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Theme.BorderSubtle, 1f))
                {
                    e.Graphics.DrawRectangle(p, 0, 0, Math.Max(1, _seqTimelineScroll.Width - 1), Math.Max(1, _seqTimelineScroll.Height - 1));
                }
            };

            _seqTimelineCanvas = new Panel();
            _seqTimelineCanvas.BackColor = Theme.BgCardAlt;
            _seqTimelineScroll.Controls.Add(_seqTimelineCanvas);

            _addStudioStepBtn = MakeDarkButton("+ Add Current Studio Toast as Step", "sparkles");
            _addStudioStepBtn.Height = Theme.S(36);
            _addStudioStepBtn.Click += delegate(object s, EventArgs e) { AppendStudioToastToSequence(); };

            _seqLeftCard.Controls.Add(_seqPresetDropdown);
            _seqLeftCard.Controls.Add(_saveSeqBtn);
            _seqLeftCard.Controls.Add(_deleteSeqBtn);
            _seqLeftCard.Controls.Add(_seqProgressPill);
            _seqLeftCard.Controls.Add(_seqTimelineScroll);
            _seqLeftCard.Controls.Add(_addStudioStepBtn);

            // Right card: script editor + transport controls
            _seqScriptHeading = new Label();
            _seqScriptHeading.Text = "SEQUENCE SCRIPT EDITOR  (LIVE SYNCED WITH TIMELINE)";
            _seqScriptHeading.Font = _fontSection;
            _seqScriptHeading.ForeColor = Theme.TextMuted;
            _seqScriptHeading.AutoSize = true;

            _seqHintLbl = new Label();
            _seqHintLbl.Text = "Format: Title | Subtitle | IconKey or cxml:// URI | OptionalDelaySec  (supports {time}, {console}, {ip}, {rand100}, {fps})";
            _seqHintLbl.Font = _fontSmall;
            _seqHintLbl.ForeColor = Theme.TextMuted;
            _seqHintLbl.AutoSize = false;

            _sequenceBox = new TextBox();
            _sequenceBox.Multiline = true;
            _sequenceBox.AcceptsReturn = true;
            _sequenceBox.WordWrap = false;
            _sequenceBox.ScrollBars = ScrollBars.Both;
            _sequenceBox.BackColor = Theme.BgInput;
            _sequenceBox.ForeColor = Theme.TextPrimary;
            _sequenceBox.BorderStyle = BorderStyle.FixedSingle;
            _sequenceBox.Font = _fontMono;
            NativeMethods.SetDarkScrollbars(_sequenceBox);
            _sequenceBox.TextChanged += delegate(object s, EventArgs e)
            {
                if (!_suppressSequenceSync)
                {
                    RebuildSequenceTimeline(-1);
                }
            };

            _seqDelayLbl = MakeFieldLabel("Default Delay:");
            _delayStepper = new DarkStepperControl(2.5m, 0.5m, 60.0m, 0.5m, "s", _fontSmallBold);
            _delayStepper.ValueChanged += delegate(object s, EventArgs e) { RebuildSequenceTimeline(-1); };

            _loopToggle = new DarkToggleSwitch("Loop", false, _fontSmallBold);

            _runSeqBtn = new ModernButton("Run Sequence", Theme.AccentBlue, Theme.AccentBlueHover, Theme.AccentBlueHover, Color.White, _fontBtnBold, "play");
            _runSeqBtn.Height = Theme.S(38);
            _runSeqBtn.Click += delegate(object s, EventArgs e) { StartSequence(); };

            _stopSeqBtn = new ModernButton("Stop", Theme.StatusRed, Color.FromArgb(0xDC, 0x26, 0x26), Theme.StatusRed, Color.White, _fontBtnBold, "square");
            _stopSeqBtn.Height = Theme.S(38);
            _stopSeqBtn.Enabled = false;
            _stopSeqBtn.Click += delegate(object s, EventArgs e) { StopSequence(); };

            _seqRightCard.Controls.Add(_seqScriptHeading);
            _seqRightCard.Controls.Add(_seqHintLbl);
            _seqRightCard.Controls.Add(_sequenceBox);
            _seqRightCard.Controls.Add(_seqDelayLbl);
            _seqRightCard.Controls.Add(_delayStepper);
            _seqRightCard.Controls.Add(_loopToggle);
            _seqRightCard.Controls.Add(_runSeqBtn);
            _seqRightCard.Controls.Add(_stopSeqBtn);

            page.Controls.Add(_seqLeftCard);
            page.Controls.Add(_seqRightCard);
            return page;
        }

        private Panel BuildStandalonePage()
        {
            Panel page = new Panel();
            page.Dock = DockStyle.Fill;
            page.BackColor = Theme.BgWindow;

            _hubTransportCard = MakeCardPanel();
            _hubToolkitCard = MakeCardPanel();
            _hubDiscoverCard = MakeCardPanel();
            _hubHealthCard = MakeCardPanel();

            // 1. Transport mode selector card
            _hubTransportTitle = MakeSectionHeading("STANDALONE TRANSPORT MODE  (NO PS5UPLOAD REQUIRED)");
            _hubTransportCard.Controls.Add(_hubTransportTitle);

            TransportModeCardControl cAuto = new TransportModeCardControl("auto", "Auto (Smart Cascade)", "Tries Notify :6969 → ELF :9021 → ELF :9020 → optional PS5Upload bridge.", "BEST", Theme.StatusGreen);
            TransportModeCardControl cElf = new TransportModeCardControl("elfldr", "Direct ELF Loader", "Injects an 8.5 KB one-shot ELF straight to elfldr. Full native cxml:// icons!", "ICONS", Theme.AccentBlueHover);
            TransportModeCardControl cTcp = new TransportModeCardControl("tcp_notify", "Persistent Notify :6969", "Fastest (<10ms) TCP JSON listener. Use ps5_toastd.c for native icons.", "FAST", Theme.AccentTeal);
            TransportModeCardControl cBridge = new TransportModeCardControl("ps5upload", "PS5Upload Bridge", "Legacy local HTTP engine fallback. Strips icon URIs (text-only).", "LEGACY", Theme.StatusAmber);

            _modeCards.Add(cAuto);
            _modeCards.Add(cElf);
            _modeCards.Add(cTcp);
            _modeCards.Add(cBridge);

            for (int i = 0; i < _modeCards.Count; i++)
            {
                TransportModeCardControl mc = _modeCards[i];
                mc.Click += delegate(object s, EventArgs e)
                {
                    SetTransportMode(mc.ModeKey);
                };
                _hubTransportCard.Controls.Add(mc);
            }

            _elfPortLbl = MakeFieldLabel("ELF Port:");
            _elfPortFrame = new InputFrame(_settings.ElfLoaderPort.ToString(), _fontSmallBold, "9021", 5, false);
            _elfPortFrame.Height = Theme.S(32);
            _elfPortFrame.InnerBox.TextChanged += delegate(object s, EventArgs e)
            {
                int p;
                if (int.TryParse(_elfPortFrame.InnerBox.Text.Trim(), out p) && p >= 1 && p <= 65535)
                {
                    _settings.ElfLoaderPort = p;
                }
            };

            _notifyPortLbl = MakeFieldLabel("Notify Port:");
            _notifyPortFrame = new InputFrame(_settings.TcpNotifyPort.ToString(), _fontSmallBold, "6969", 5, false);
            _notifyPortFrame.Height = Theme.S(32);
            _notifyPortFrame.InnerBox.TextChanged += delegate(object s, EventArgs e)
            {
                int p;
                if (int.TryParse(_notifyPortFrame.InnerBox.Text.Trim(), out p) && p >= 1 && p <= 65535)
                {
                    _settings.TcpNotifyPort = p;
                }
            };

            _engineUrlLbl = MakeFieldLabel("PS5Upload URL:");
            _engineUrlFrame = new InputFrame(_settings.EngineUrl, _fontSmall, "http://127.0.0.1:19113", 0);
            _engineUrlFrame.Height = Theme.S(32);
            _engineUrlFrame.InnerBox.TextChanged += delegate(object s, EventArgs e)
            {
                string norm, err;
                if (SecurityGuard.ValidateEngineUrl(_engineUrlFrame.InnerBox.Text, _allowLanToggle != null && _allowLanToggle.Checked, out norm, out err))
                {
                    _settings.EngineUrl = norm;
                }
            };

            _allowLanToggle = new DarkToggleSwitch("Allow LAN engine", _settings.AllowLanEngine, _fontSmall);
            _allowLanToggle.CheckedChanged += delegate(object s, EventArgs e)
            {
                _settings.AllowLanEngine = _allowLanToggle.Checked;
                PersistSettings();
            };

            _hubTransportCard.Controls.Add(_elfPortLbl);
            _hubTransportCard.Controls.Add(_elfPortFrame);
            _hubTransportCard.Controls.Add(_notifyPortLbl);
            _hubTransportCard.Controls.Add(_notifyPortFrame);
            _hubTransportCard.Controls.Add(_engineUrlLbl);
            _hubTransportCard.Controls.Add(_engineUrlFrame);
            _hubTransportCard.Controls.Add(_allowLanToggle);

            // 2. Companion Payload Toolkit card
            _hubToolkitTitle = MakeSectionHeading("COMPANION PAYLOAD TOOLKIT");
            _hubToolkitDesc = new Label();
            _hubToolkitDesc.UseMnemonic = false;
            _hubToolkitDesc.Text = "Export standalone PS5 payloads for autoloading, Payload Manager, or offline CLI use. One-shot .ELF exports include your current Toast Studio message & native cxml:// icon.";
            _hubToolkitDesc.Font = _fontSmall;
            _hubToolkitDesc.ForeColor = Theme.TextMuted;
            _hubToolkitDesc.AutoSize = false;

            _exportElfBtn = MakeDarkButton("Export Toast .ELF", "download");
            _exportElfBtn.Height = Theme.S(36);
            _exportElfBtn.Click += delegate(object s, EventArgs e) { ExportCurrentToastElf(); };

            _exportJsBtn = MakeDarkButton("Export Notify .JS", "terminal");
            _exportJsBtn.Height = Theme.S(36);
            _exportJsBtn.Click += delegate(object s, EventArgs e) { ExportNotifyJs(); };

            _exportCBtn = MakeDarkButton("Export ps5_toastd.c", "cpu");
            _exportCBtn.Height = Theme.S(36);
            _exportCBtn.Click += delegate(object s, EventArgs e) { ExportToastdC(); };

            _hubToolkitCard.Controls.Add(_hubToolkitTitle);
            _hubToolkitCard.Controls.Add(_hubToolkitDesc);
            _hubToolkitCard.Controls.Add(_exportElfBtn);
            _hubToolkitCard.Controls.Add(_exportJsBtn);
            _hubToolkitCard.Controls.Add(_exportCBtn);

            // 3. LAN Discovery card
            _hubDiscoverTitle = MakeSectionHeading("LAN PS5 AUTO-DISCOVERY  (DDP UDP :9302 + /24 SWEEP)");
            _scanLanBtn = new ModernButton("Scan LAN Now", Theme.AccentBlue, Theme.AccentBlueHover, Theme.AccentBlueHover, Color.White, _fontSmallBold, "wifi");
            _scanLanBtn.Height = Theme.S(32);
            _scanLanBtn.Click += delegate(object s, EventArgs e) { RunLanDiscoveryAsync(); };

            _discoverScroll = new Panel();
            _discoverScroll.AutoScroll = true;
            _discoverScroll.BackColor = Theme.BgCardAlt;
            NativeMethods.SetDarkScrollbars(_discoverScroll);
            _discoverScroll.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Theme.BorderSubtle, 1f))
                {
                    e.Graphics.DrawRectangle(p, 0, 0, Math.Max(1, _discoverScroll.Width - 1), Math.Max(1, _discoverScroll.Height - 1));
                }
            };
            _discoverCanvas = new Panel();
            _discoverCanvas.BackColor = Theme.BgCardAlt;
            _discoverScroll.Controls.Add(_discoverCanvas);

            _hubDiscoverCard.Controls.Add(_hubDiscoverTitle);
            _hubDiscoverCard.Controls.Add(_scanLanBtn);
            _hubDiscoverCard.Controls.Add(_discoverScroll);

            // 4. Live 7-service health matrix
            _hubHealthTitle = MakeSectionHeading("LIVE CONSOLE SERVICE HEALTH MATRIX");
            _reprobeBtn = MakeDarkButton("Re-Probe", "refresh-cw");
            _reprobeBtn.Height = Theme.S(30);
            _reprobeBtn.Click += delegate(object s, EventArgs e) { ProbeConnectionAsync(true); };

            _testToastBtn = new ModernButton("Send Test Toast", Theme.StatusGreen, Color.FromArgb(0x4A, 0xDE, 0x80), Theme.StatusGreen, Color.FromArgb(0x06, 0x1A, 0x0E), _fontSmallBold, "send");
            _testToastBtn.Height = Theme.S(30);
            _testToastBtn.Click += delegate(object s, EventArgs e)
            {
                SendToastAsync(
                    "PS5 Debug Toast Connected!",
                    string.Format("Sent from PC via {0} at {{time}}", ToastRouter.ModeDisplayName(_settings.TransportMode)),
                    PresetCatalog.UriTrophy,
                    "trophy",
                    null);
            };

            _healthCanvas = new Panel();
            _healthCanvas.BackColor = Theme.BgCardAlt;
            _healthCanvas.Paint += OnHealthCanvasPaint;

            _hubHealthCard.Controls.Add(_hubHealthTitle);
            _hubHealthCard.Controls.Add(_reprobeBtn);
            _hubHealthCard.Controls.Add(_testToastBtn);
            _hubHealthCard.Controls.Add(_healthCanvas);

            page.Controls.Add(_hubTransportCard);
            page.Controls.Add(_hubToolkitCard);
            page.Controls.Add(_hubDiscoverCard);
            page.Controls.Add(_hubHealthCard);
            return page;
        }

        private Panel BuildFooterBar()
        {
            Panel bar = new Panel();
            bar.Dock = DockStyle.Bottom;
            bar.Height = Theme.S(42);
            bar.BackColor = Theme.BgHeader;
            bar.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Theme.BorderSubtle, 1f))
                {
                    e.Graphics.DrawLine(pen, 0, 0, bar.Width, 0);
                }
            };

            _footerStatusLabel = new Label();
            _footerStatusLabel.Text = "Ready — standalone mode (zero PS5Upload dependency)";
            _footerStatusLabel.Font = _fontSmall;
            _footerStatusLabel.ForeColor = Theme.TextMuted;
            _footerStatusLabel.AutoSize = false;
            _footerStatusLabel.TextAlign = ContentAlignment.MiddleLeft;
            _footerStatusLabel.AutoEllipsis = true;

            _footerTransportLabel = new Label();
            _footerTransportLabel.Text = "Mode: " + ToastRouter.ModeDisplayName(_settings.TransportMode);
            _footerTransportLabel.Font = _fontSmallBold;
            _footerTransportLabel.ForeColor = Theme.AccentTeal;
            _footerTransportLabel.AutoSize = false;
            _footerTransportLabel.TextAlign = ContentAlignment.MiddleRight;

            _toggleLogBtn = MakeDarkButton("Show Log", "terminal");
            _toggleLogBtn.Height = Theme.S(28);
            _toggleLogBtn.Click += delegate(object s, EventArgs e)
            {
                _logDrawer.Visible = !_logDrawer.Visible;
                _toggleLogBtn.Text = _logDrawer.Visible ? "Hide Log" : "Show Log";
                LayoutFooter();
                LayoutContentPages();
            };

            bar.Controls.Add(_footerStatusLabel);
            bar.Controls.Add(_footerTransportLabel);
            bar.Controls.Add(_toggleLogBtn);
            return bar;
        }

        private Panel BuildLogDrawer()
        {
            Panel drawer = new Panel();
            drawer.Dock = DockStyle.Bottom;
            drawer.Height = Theme.S(172);
            drawer.Visible = false;
            drawer.BackColor = Color.FromArgb(0x09, 0x0C, 0x12);
            drawer.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Theme.BorderSubtle, 1f))
                {
                    e.Graphics.DrawLine(pen, 0, 0, drawer.Width, 0);
                }
            };

            _logHeadingLabel = new Label();
            _logHeadingLabel.Text = "ACTIVITY LOG";
            _logHeadingLabel.Font = _fontSection;
            _logHeadingLabel.ForeColor = Theme.TextMuted;
            _logHeadingLabel.AutoSize = true;

            _clearLogBtn = MakeDarkButton("Clear Log", null);
            _clearLogBtn.Height = Theme.S(26);
            _clearLogBtn.Click += delegate(object s, EventArgs e) { _logBox.Clear(); };

            _logBox = new TextBox();
            _logBox.Multiline = true;
            _logBox.ReadOnly = true;
            _logBox.ScrollBars = ScrollBars.Vertical;
            _logBox.BackColor = Color.FromArgb(0x07, 0x0A, 0x0F);
            _logBox.ForeColor = Theme.TextPrimary;
            _logBox.BorderStyle = BorderStyle.FixedSingle;
            _logBox.Font = _fontMono;
            NativeMethods.SetDarkScrollbars(_logBox);

            drawer.Controls.Add(_logHeadingLabel);
            drawer.Controls.Add(_clearLogBtn);
            drawer.Controls.Add(_logBox);
            return drawer;
        }

        // ── Layouts ──────────────────────────────────────────────────────────
        private void LayoutAll()
        {
            LayoutHeader();
            LayoutNavBar();
            LayoutFooter();
            LayoutLogDrawer();
            LayoutContentPages();
        }

        private void LayoutHeader()
        {
            if (_headerBar == null) { return; }
            int w = _headerBar.ClientSize.Width;
            int h = _headerBar.ClientSize.Height;
            int padX = Theme.S(16);
            int gap = Theme.S(7);

            int rx = w - padX;
            if (_fsCloseBtn.Visible)
            {
                _fsCloseBtn.Size = new Size(Theme.S(34), Theme.S(34));
                rx -= _fsCloseBtn.Width;
                _fsCloseBtn.Location = new Point(rx, (h - _fsCloseBtn.Height) / 2);
                rx -= gap;
            }
            if (_fsMinBtn.Visible)
            {
                _fsMinBtn.Size = new Size(Theme.S(34), Theme.S(34));
                rx -= _fsMinBtn.Width;
                _fsMinBtn.Location = new Point(rx, (h - _fsMinBtn.Height) / 2);
                rx -= gap;
            }

            _fullscreenBtn.Size = new Size(_fullscreenBtn.MeasureDesiredWidth(76, 20), Theme.S(34));
            rx -= _fullscreenBtn.Width;
            _fullscreenBtn.Location = new Point(rx, (h - _fullscreenBtn.Height) / 2);
            rx -= gap;

            _probeHeaderBtn.Size = new Size(_probeHeaderBtn.MeasureDesiredWidth(74, 18), Theme.S(34));
            rx -= _probeHeaderBtn.Width;
            _probeHeaderBtn.Location = new Point(rx, (h - _probeHeaderBtn.Height) / 2);
            rx -= gap;

            int dropW = Theme.S(164);
            _transportDropdown.SetBounds(rx - dropW, (h - Theme.S(34)) / 2, dropW, Theme.S(34));
            rx -= dropW + gap;

            _scanHeaderBtn.Size = new Size(_scanHeaderBtn.MeasureDesiredWidth(68, 18), Theme.S(34));
            rx -= _scanHeaderBtn.Width;
            _scanHeaderBtn.Location = new Point(rx, (h - _scanHeaderBtn.Height) / 2);
            rx -= gap;

            int comboW = w >= Theme.S(1200) ? Theme.S(210) : Theme.S(168);
            _consoleSelector.SetBounds(rx - comboW, (h - Theme.S(34)) / 2, comboW, Theme.S(34));
            rx -= comboW + Theme.S(6);

            _consolePrefixLabel.Location = new Point(rx - _consolePrefixLabel.PreferredWidth, (h - _consolePrefixLabel.PreferredHeight) / 2);
            rx -= _consolePrefixLabel.PreferredWidth + Theme.S(12);

            int lx = padX;
            _appLogoBox.Location = new Point(lx, (h - _appLogoBox.Height) / 2);
            lx += _appLogoBox.Width + Theme.S(10);

            _appTitleLabel.Location = new Point(lx, (h - _appTitleLabel.PreferredHeight) / 2);
            lx += _appTitleLabel.PreferredWidth + Theme.S(12);

            int maxPillW = Math.Max(Theme.S(80), rx - lx);
            int pillW = Math.Min(maxPillW, _statusPill.MeasureDesiredWidth());
            _statusPill.SetBounds(lx, (h - _statusPill.Height) / 2, pillW, _statusPill.Height);
        }

        private void LayoutNavBar()
        {
            if (_navBar == null) { return; }
            int h = _navBar.ClientSize.Height;
            int x = Theme.S(16);
            int gap = Theme.S(8);
            int y = (h - _tabPresetsBtn.Height) / 2;

            NavTabButton[] tabs = new NavTabButton[] { _tabPresetsBtn, _tabStudioBtn, _tabSeqBtn, _tabStandaloneBtn };
            for (int i = 0; i < tabs.Length; i++)
            {
                tabs[i].Width = tabs[i].MeasureDesiredWidth();
                tabs[i].Location = new Point(x, y);
                x += tabs[i].Width + gap;
            }
        }

        private void LayoutFooter()
        {
            if (_footerBar == null) { return; }
            int w = _footerBar.ClientSize.Width;
            int h = _footerBar.ClientSize.Height;
            int padX = Theme.S(16);

            _toggleLogBtn.Width = _toggleLogBtn.MeasureDesiredWidth(96, 20);
            int bx = w - padX - _toggleLogBtn.Width;
            _toggleLogBtn.Location = new Point(bx, (h - _toggleLogBtn.Height) / 2);

            int modeW = Theme.S(190);
            _footerTransportLabel.SetBounds(bx - modeW - Theme.S(14), 0, modeW, h);

            int statusW = Math.Max(Theme.S(100), _footerTransportLabel.Left - padX - Theme.S(12));
            _footerStatusLabel.SetBounds(padX, 0, statusW, h);
        }

        private void LayoutLogDrawer()
        {
            if (_logDrawer == null) { return; }
            int w = _logDrawer.ClientSize.Width;
            int h = _logDrawer.ClientSize.Height;
            int padX = Theme.S(16);
            int topY = Theme.S(8);
            _logHeadingLabel.Location = new Point(padX, topY + (Theme.S(26) - _logHeadingLabel.PreferredHeight) / 2);
            _clearLogBtn.Width = _clearLogBtn.MeasureDesiredWidth(78, 18);
            _clearLogBtn.Location = new Point(w - padX - _clearLogBtn.Width, topY);
            int boxY = topY + Theme.S(32);
            _logBox.SetBounds(padX, boxY, Math.Max(100, w - padX * 2), Math.Max(40, h - boxY - Theme.S(10)));
        }

        private void LayoutContentPages()
        {
            if (_activeTabIndex == 0)
            {
                LayoutPresetsTop();
                LayoutPresetCards();
            }
            else if (_activeTabIndex == 1)
            {
                LayoutStudioPage();
            }
            else if (_activeTabIndex == 2)
            {
                LayoutSequencePage();
            }
            else if (_activeTabIndex == 3)
            {
                LayoutStandalonePage();
            }
        }

        private void LayoutPresetsTop()
        {
            if (_presetsTopPanel == null || _catPanel == null || _actionRowPanel == null) { return; }
            int w = _presetsTopPanel.ClientSize.Width;
            if (w <= 0) { return; }

            int x = 0;
            int y = Theme.S(2);
            int pillH = Theme.S(31);
            int gapX = Theme.S(6);
            int gapY = Theme.S(6);

            for (int i = 0; i < _catButtons.Count; i++)
            {
                ModernButton pill = _catButtons[i];
                int pillW = pill.MeasureDesiredWidth(52, 22);
                if (x > 0 && x + pillW > w)
                {
                    x = 0;
                    y += pillH + gapY;
                }
                pill.SetBounds(x, y, pillW, pillH);
                x += pillW + gapX;
            }
            int catH = y + pillH;
            _catPanel.SetBounds(0, 0, w, catH);

            int actionTop = catH + Theme.S(8);
            int actionH = Theme.S(40);
            _actionRowPanel.SetBounds(0, actionTop, w, actionH);

            int rx = w;
            _randomBtn.Width = _randomBtn.MeasureDesiredWidth(94, 24);
            rx -= _randomBtn.Width;
            _randomBtn.Location = new Point(rx, (actionH - _randomBtn.Height) / 2);
            rx -= Theme.S(8);

            _exportBtn.Size = new Size(_exportBtn.MeasureDesiredWidth(66, 20), Theme.S(34));
            rx -= _exportBtn.Width;
            _exportBtn.Location = new Point(rx, (actionH - _exportBtn.Height) / 2);
            rx -= Theme.S(6);

            _importBtn.Size = new Size(_importBtn.MeasureDesiredWidth(66, 20), Theme.S(34));
            rx -= _importBtn.Width;
            _importBtn.Location = new Point(rx, (actionH - _importBtn.Height) / 2);
            rx -= Theme.S(14);

            _clickSendToggle.Width = _clickSendToggle.MeasureDesiredWidth();
            rx -= _clickSendToggle.Width;
            _clickSendToggle.Location = new Point(rx, (actionH - _clickSendToggle.Height) / 2);
            rx -= Theme.S(14);

            int searchW = Math.Max(Theme.S(140), rx);
            _searchFrame.SetBounds(0, (actionH - _searchFrame.Height) / 2, searchW, _searchFrame.Height);

            _presetsTopPanel.Height = actionTop + actionH + Theme.S(8);
        }

        private void LayoutPresetCards()
        {
            if (_cardsScrollPanel == null || _cardsCanvas == null || _cardsScrollPanel.IsDisposed) { return; }
            int scrollW = _cardsScrollPanel.ClientSize.Width;
            if (scrollW <= 0) { return; }

            int count = _filteredPresets.Count;
            if (count == 0)
            {
                _cardsCanvas.Size = new Size(scrollW, Theme.S(120));
                _emptyPresetsLabel.SetBounds(0, Theme.S(20), Math.Max(Theme.S(200), scrollW), Theme.S(80));
                return;
            }

            int gap = Theme.S(10);
            int cardH = Theme.S(82);
            int cols = scrollW >= Theme.S(1280) ? 3 : 2;
            int rows = (count + cols - 1) / cols;
            int totalH = rows * (cardH + gap) + Theme.S(8);

            bool needsVScroll = totalH > _cardsScrollPanel.ClientSize.Height;
            int contentW = scrollW;
            if (needsVScroll && !_cardsScrollPanel.VerticalScroll.Visible)
            {
                contentW -= SystemInformation.VerticalScrollBarWidth;
            }
            contentW = Math.Max(Theme.S(360), contentW - Theme.S(4));
            int colW = (contentW - gap * (cols - 1)) / cols;

            _cardsCanvas.SuspendLayout();
            try
            {
                _cardsCanvas.Size = new Size(contentW, totalH);
                int idx = 0;
                foreach (Control c in _cardsCanvas.Controls)
                {
                    PresetCardControl card = c as PresetCardControl;
                    if (card == null) { continue; }
                    int row = idx / cols;
                    int col = idx % cols;
                    card.SetBounds(col * (colW + gap), row * (cardH + gap), colW, cardH);
                    idx++;
                }
            }
            finally
            {
                _cardsCanvas.ResumeLayout(false);
            }
        }

        private void LayoutStudioPage()
        {
            if (_pageStudio == null || _studioLeftCard == null || _studioRightCard == null) { return; }
            int pw = _pageStudio.ClientSize.Width;
            int ph = _pageStudio.ClientSize.Height;
            if (pw <= 0 || ph <= 0) { return; }

            int gap = Theme.S(12);
            int leftW = Math.Max(Theme.S(520), (int)(pw * 0.64) - gap / 2);
            int rightW = Math.Max(Theme.S(260), pw - leftW - gap);
            _studioLeftCard.SetBounds(0, 0, leftW, ph);
            _studioRightCard.SetBounds(leftW + gap, 0, rightW, ph);

            // Left card layout
            int pad = Theme.S(18);
            int innerW = Math.Max(200, leftW - pad * 2);
            int y = Theme.S(16);

            _preview.SetBounds(pad, y, innerW, Theme.S(154));
            y += Theme.S(154) + Theme.S(12);

            int lblW = Theme.S(96);
            int fx = pad + lblW;
            int fw = Math.Max(140, innerW - lblW);

            // Quick trophy row
            int rowH = Theme.S(30);
            _trophyFillLbl.Location = new Point(pad, y + (rowH - _trophyFillLbl.PreferredHeight) / 2);
            int tx = fx;
            ModernButton[] tBtns = new ModernButton[] { _trophyBronzeBtn, _trophySilverBtn, _trophyGoldBtn, _trophyPlatBtn };
            for (int i = 0; i < tBtns.Length; i++)
            {
                tBtns[i].Size = new Size(tBtns[i].MeasureDesiredWidth(72, 18), rowH);
                tBtns[i].Location = new Point(tx, y);
                tx += tBtns[i].Width + Theme.S(6);
            }
            _popPreviewBtn.Size = new Size(_popPreviewBtn.MeasureDesiredWidth(76, 18), rowH);
            _popPreviewBtn.Location = new Point(pad + innerW - _popPreviewBtn.Width, y);
            y += rowH + Theme.S(10);

            int inputH = Theme.S(36);
            _studioTitleLbl.Location = new Point(pad, y + (inputH - _studioTitleLbl.PreferredHeight) / 2);
            _titleFrame.SetBounds(fx, y, fw, inputH);
            y += inputH + Theme.S(8);

            _studioSubLbl.Location = new Point(pad, y + (inputH - _studioSubLbl.PreferredHeight) / 2);
            _subtitleFrame.SetBounds(fx, y, fw, inputH);
            y += inputH + Theme.S(8);

            // Token chips
            _tokenLbl.Location = new Point(pad, y + (Theme.S(26) - _tokenLbl.PreferredHeight) / 2);
            int tokX = fx;
            for (int i = 0; i < _tokenChips.Count; i++)
            {
                ModernButton ch = _tokenChips[i];
                ch.Width = ch.MeasureDesiredWidth(48, 16);
                ch.Location = new Point(tokX, y);
                tokX += ch.Width + Theme.S(5);
            }
            y += Theme.S(26) + Theme.S(10);

            // Icon gallery
            _iconGalleryLbl.Location = new Point(pad, y + Theme.S(6));
            int galH = _iconGallery.ComputeRequiredHeight(fw);
            _iconGallery.SetBounds(fx, y, fw, galH);
            y += galH + Theme.S(10);

            if (_customUriFrame.Visible)
            {
                _customUriLbl.Location = new Point(pad, y + (inputH - _customUriLbl.PreferredHeight) / 2);
                _customUriFrame.SetBounds(fx, y, fw, inputH);
                y += inputH + Theme.S(10);
            }

            int btnY = Math.Max(y + Theme.S(4), ph - Theme.S(56));
            int bx = fx;
            _sendCustomBtn.Width = _sendCustomBtn.MeasureDesiredWidth(134, 26);
            _sendCustomBtn.Location = new Point(bx, btnY);
            bx += _sendCustomBtn.Width + Theme.S(8);

            _savePresetBtn.Width = _savePresetBtn.MeasureDesiredWidth(136, 24);
            _savePresetBtn.Location = new Point(bx, btnY);
            bx += _savePresetBtn.Width + Theme.S(8);

            if (_updatePresetBtn.Visible)
            {
                _updatePresetBtn.Width = _updatePresetBtn.MeasureDesiredWidth(114, 22);
                _updatePresetBtn.Location = new Point(bx, btnY);
                bx += _updatePresetBtn.Width + Theme.S(8);
            }

            _clearCustomBtn.Width = _clearCustomBtn.MeasureDesiredWidth(66, 20);
            _clearCustomBtn.Location = new Point(bx, btnY);

            // Right card: history
            int rPad = Theme.S(14);
            _historyHeadingLbl.Location = new Point(rPad, Theme.S(16));
            _clearHistoryBtn.Width = _clearHistoryBtn.MeasureDesiredWidth(58, 18);
            _clearHistoryBtn.Location = new Point(rightW - rPad - _clearHistoryBtn.Width, Theme.S(11));
            int hTop = Theme.S(46);
            _historyScrollPanel.SetBounds(rPad, hTop, Math.Max(80, rightW - rPad * 2), Math.Max(80, ph - hTop - rPad));
            LayoutHistoryRows();
        }

        private void LayoutSequencePage()
        {
            if (_pageSeq == null || _seqLeftCard == null || _seqRightCard == null) { return; }
            int pw = _pageSeq.ClientSize.Width;
            int ph = _pageSeq.ClientSize.Height;
            if (pw <= 0 || ph <= 0) { return; }

            int gap = Theme.S(12);
            int leftW = Math.Max(Theme.S(420), (int)(pw * 0.52) - gap / 2);
            int rightW = Math.Max(Theme.S(360), pw - leftW - gap);
            _seqLeftCard.SetBounds(0, 0, leftW, ph);
            _seqRightCard.SetBounds(leftW + gap, 0, rightW, ph);

            // Left card
            int pad = Theme.S(14);
            int topY = Theme.S(14);
            int rightEdge = leftW - pad;

            _seqProgressPill.Width = _seqProgressPill.MeasureDesiredWidth();
            _seqProgressPill.Location = new Point(rightEdge - _seqProgressPill.Width, topY + Theme.S(3));
            rightEdge -= _seqProgressPill.Width + Theme.S(8);

            _deleteSeqBtn.Size = new Size(_deleteSeqBtn.MeasureDesiredWidth(46, 14), Theme.S(34));
            _deleteSeqBtn.Location = new Point(rightEdge - _deleteSeqBtn.Width, topY);
            rightEdge -= _deleteSeqBtn.Width + Theme.S(6);

            _saveSeqBtn.Size = new Size(_saveSeqBtn.MeasureDesiredWidth(64, 18), Theme.S(34));
            _saveSeqBtn.Location = new Point(rightEdge - _saveSeqBtn.Width, topY);
            rightEdge -= _saveSeqBtn.Width + Theme.S(6);

            _seqPresetDropdown.SetBounds(pad, topY, Math.Max(Theme.S(120), rightEdge - pad), Theme.S(34));

            int tlTop = topY + Theme.S(44);
            int tlBot = ph - pad - _addStudioStepBtn.Height - Theme.S(10);
            _seqTimelineScroll.SetBounds(pad, tlTop, Math.Max(100, leftW - pad * 2), Math.Max(80, tlBot - tlTop));
            _addStudioStepBtn.SetBounds(pad, ph - pad - _addStudioStepBtn.Height, Math.Max(100, leftW - pad * 2), _addStudioStepBtn.Height);
            LayoutTimelineRows();

            // Right card
            int rPad = Theme.S(16);
            int rInnerW = Math.Max(160, rightW - rPad * 2);
            _seqScriptHeading.Location = new Point(rPad, Theme.S(16));
            _seqHintLbl.SetBounds(rPad, Theme.S(36), rInnerW, Theme.S(32));

            int botY = ph - rPad - Theme.S(38);
            int bx = rPad;
            _seqDelayLbl.Location = new Point(bx, botY + (Theme.S(38) - _seqDelayLbl.PreferredHeight) / 2);
            bx += _seqDelayLbl.PreferredWidth + Theme.S(6);
            _delayStepper.Location = new Point(bx, botY + Theme.S(2));
            bx += _delayStepper.Width + Theme.S(12);
            _loopToggle.Width = _loopToggle.MeasureDesiredWidth();
            _loopToggle.Location = new Point(bx, botY + (Theme.S(38) - _loopToggle.Height) / 2);

            int rx = rightW - rPad;
            _stopSeqBtn.Width = _stopSeqBtn.MeasureDesiredWidth(76, 20);
            _stopSeqBtn.Location = new Point(rx - _stopSeqBtn.Width, botY);
            rx -= _stopSeqBtn.Width + Theme.S(8);
            _runSeqBtn.Width = _runSeqBtn.MeasureDesiredWidth(124, 22);
            _runSeqBtn.Location = new Point(rx - _runSeqBtn.Width, botY);

            int edTop = Theme.S(72);
            _sequenceBox.SetBounds(rPad, edTop, rInnerW, Math.Max(80, botY - edTop - Theme.S(12)));
        }

        private void LayoutStandalonePage()
        {
            if (_pageStandalone == null || _hubTransportCard == null) { return; }
            int pw = _pageStandalone.ClientSize.Width;
            int ph = _pageStandalone.ClientSize.Height;
            if (pw <= 0 || ph <= 0) { return; }

            int gap = Theme.S(12);
            int colW = (pw - gap) / 2;
            int leftW = colW;
            int rightW = pw - colW - gap;

            int transportH = Math.Max(Theme.S(316), ph - Theme.S(184) - gap);
            int toolkitH = Math.Max(Theme.S(160), ph - transportH - gap);
            _hubTransportCard.SetBounds(0, 0, leftW, transportH);
            _hubToolkitCard.SetBounds(0, transportH + gap, leftW, toolkitH);

            int discoverH = Math.Max(Theme.S(200), (int)(ph * 0.43));
            int healthH = Math.Max(Theme.S(240), ph - discoverH - gap);
            _hubDiscoverCard.SetBounds(leftW + gap, 0, rightW, discoverH);
            _hubHealthCard.SetBounds(leftW + gap, discoverH + gap, rightW, healthH);

            // Transport card inner layout
            int pad = Theme.S(16);
            int innerW = Math.Max(160, leftW - pad * 2);
            _hubTransportTitle.Location = new Point(pad, Theme.S(14));

            int mg = Theme.S(10);
            int mcW = (innerW - mg) / 2;
            int mcH = Theme.S(82);
            int my = Theme.S(40);
            for (int i = 0; i < _modeCards.Count; i++)
            {
                int r = i / 2;
                int c = i % 2;
                _modeCards[i].SetBounds(pad + c * (mcW + mg), my + r * (mcH + mg), mcW, mcH);
            }

            int py = my + mcH * 2 + mg + Theme.S(14);
            _elfPortLbl.Location = new Point(pad, py + (Theme.S(32) - _elfPortLbl.PreferredHeight) / 2);
            _elfPortFrame.SetBounds(pad + _elfPortLbl.PreferredWidth + Theme.S(6), py, Theme.S(80), Theme.S(32));

            int nx = _elfPortFrame.Right + Theme.S(16);
            _notifyPortLbl.Location = new Point(nx, py + (Theme.S(32) - _notifyPortLbl.PreferredHeight) / 2);
            _notifyPortFrame.SetBounds(nx + _notifyPortLbl.PreferredWidth + Theme.S(6), py, Theme.S(80), Theme.S(32));

            int ey = py + Theme.S(42);
            _engineUrlLbl.Location = new Point(pad, ey + (Theme.S(32) - _engineUrlLbl.PreferredHeight) / 2);
            _allowLanToggle.Width = _allowLanToggle.MeasureDesiredWidth();
            int togX = leftW - pad - _allowLanToggle.Width;
            _allowLanToggle.Location = new Point(togX, ey + (Theme.S(32) - _allowLanToggle.Height) / 2);
            int efX = pad + _engineUrlLbl.PreferredWidth + Theme.S(8);
            _engineUrlFrame.SetBounds(efX, ey, Math.Max(Theme.S(120), togX - efX - Theme.S(12)), Theme.S(32));

            // Toolkit card
            _hubToolkitTitle.Location = new Point(pad, Theme.S(14));
            _hubToolkitDesc.SetBounds(pad, Theme.S(38), innerW, Theme.S(46));
            int ty = Math.Max(Theme.S(92), toolkitH - pad - Theme.S(38));
            int tGap = Theme.S(8);
            int tbW = (innerW - tGap * 2) / 3;
            _exportElfBtn.SetBounds(pad, ty, tbW, Theme.S(36));
            _exportJsBtn.SetBounds(pad + tbW + tGap, ty, tbW, Theme.S(36));
            _exportCBtn.SetBounds(pad + (tbW + tGap) * 2, ty, innerW - (tbW + tGap) * 2, Theme.S(36));

            // Discovery card
            int rInnerW = Math.Max(160, rightW - pad * 2);
            _hubDiscoverTitle.Location = new Point(pad, Theme.S(16));
            _scanLanBtn.Width = _scanLanBtn.MeasureDesiredWidth(120, 22);
            _scanLanBtn.Location = new Point(rightW - pad - _scanLanBtn.Width, Theme.S(10));
            _discoverScroll.SetBounds(pad, Theme.S(48), rInnerW, Math.Max(60, discoverH - Theme.S(48) - pad));
            LayoutDiscoverRows();

            // Health card
            _hubHealthTitle.Location = new Point(pad, Theme.S(16));
            _testToastBtn.Width = _testToastBtn.MeasureDesiredWidth(122, 22);
            _testToastBtn.Location = new Point(rightW - pad - _testToastBtn.Width, Theme.S(10));
            _reprobeBtn.Width = _reprobeBtn.MeasureDesiredWidth(82, 20);
            _reprobeBtn.Location = new Point(_testToastBtn.Left - _reprobeBtn.Width - Theme.S(6), Theme.S(10));
            _healthCanvas.SetBounds(pad, Theme.S(48), rInnerW, Math.Max(80, healthH - Theme.S(48) - pad));
            _healthCanvas.Invalidate();
        }

        // ── Category, Preset Deck & Favorites ────────────────────────────────
        private void RefreshCategoryCounts()
        {
            List<PresetItem> all = new List<PresetItem>();
            all.AddRange(PresetCatalog.BuiltInPresets);
            all.AddRange(_customPresets);

            for (int i = 0; i < _catButtons.Count; i++)
            {
                ModernButton btn = _catButtons[i];
                string cat = (string)btn.Tag;
                int count = 0;
                if (cat == PresetCatalog.CatAll)
                {
                    count = all.Count;
                }
                else if (cat == PresetCatalog.CatFavorites)
                {
                    for (int j = 0; j < all.Count; j++)
                    {
                        if (IsFavorite(all[j])) { count++; }
                    }
                }
                else
                {
                    for (int j = 0; j < all.Count; j++)
                    {
                        if (string.Equals(all[j].Category, cat, StringComparison.OrdinalIgnoreCase)) { count++; }
                    }
                }
                btn.Text = string.Format("{0} ({1})", cat, count);
            }
            StyleCategoryPills();
            if (_presetsTopPanel != null && _activeTabIndex == 0)
            {
                LayoutPresetsTop();
            }
        }

        private void StyleCategoryPills()
        {
            for (int i = 0; i < _catButtons.Count; i++)
            {
                ModernButton btn = _catButtons[i];
                string cat = (string)btn.Tag;
                bool active = string.Equals(cat, _activeCategory, StringComparison.OrdinalIgnoreCase);
                btn.Active = active;
                if (active)
                {
                    Color accent = cat == PresetCatalog.CatAll ? Theme.AccentBlue : Theme.CategoryColor(cat);
                    btn.NormalBack = accent;
                    btn.HoverBack = accent;
                    btn.NormalBorder = accent;
                    btn.HoverBorder = accent;
                    btn.NormalFore = (accent == Theme.StatusAmber || accent == Theme.StatusGreen || accent == Theme.TrophyGold || accent == Theme.AccentTeal)
                        ? Color.FromArgb(0x0D, 0x13, 0x18)
                        : Color.White;
                }
                else
                {
                    btn.NormalBack = Theme.BgCard;
                    btn.HoverBack = Theme.BgCardHover;
                    btn.NormalBorder = Theme.BorderSubtle;
                    btn.HoverBorder = Theme.BorderStrong;
                    btn.NormalFore = Theme.TextMuted;
                }
                btn.Invalidate();
            }
        }

        private bool IsFavorite(PresetItem item)
        {
            return item != null && _settings.FavoriteKeys != null && _settings.FavoriteKeys.Contains(item.UniqueKey);
        }

        private void ToggleFavorite(PresetItem item)
        {
            if (item == null) { return; }
            string key = item.UniqueKey;
            if (_settings.FavoriteKeys.Contains(key))
            {
                _settings.FavoriteKeys.Remove(key);
                SetFooterStatus(string.Format("Removed \"{0}\" from Favorites", item.Title), Theme.TextMuted);
            }
            else
            {
                _settings.FavoriteKeys.Add(key);
                SetFooterStatus(string.Format("Starred \"{0}\" to Favorites", item.Title), Theme.TrophyGold);
            }
            PersistSettings();
            RefreshCategoryCounts();
            RebuildPresetGrid();
        }

        private void RebuildPresetGrid()
        {
            _filteredPresets.Clear();
            string query = _searchFrame != null ? _searchFrame.InnerBox.Text.Trim().ToLowerInvariant() : "";

            List<PresetItem> all = new List<PresetItem>();
            all.AddRange(PresetCatalog.BuiltInPresets);
            all.AddRange(_customPresets);

            for (int i = 0; i < all.Count; i++)
            {
                PresetItem p = all[i];
                if (_activeCategory == PresetCatalog.CatFavorites)
                {
                    if (!IsFavorite(p)) { continue; }
                }
                else if (_activeCategory != PresetCatalog.CatAll && !string.Equals(p.Category, _activeCategory, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (!string.IsNullOrEmpty(query))
                {
                    bool hitTitle = p.Title != null && p.Title.ToLowerInvariant().IndexOf(query) >= 0;
                    bool hitSub = p.Subtitle != null && p.Subtitle.ToLowerInvariant().IndexOf(query) >= 0;
                    bool hitCat = p.Category != null && p.Category.ToLowerInvariant().IndexOf(query) >= 0;
                    if (!hitTitle && !hitSub && !hitCat) { continue; }
                }
                _filteredPresets.Add(p);
            }

            _cardsScrollPanel.AutoScrollPosition = new Point(0, 0);
            _cardsCanvas.SuspendLayout();
            try
            {
                List<Control> toRemove = new List<Control>();
                foreach (Control c in _cardsCanvas.Controls) { toRemove.Add(c); }
                _cardsCanvas.Controls.Clear();
                for (int i = 0; i < toRemove.Count; i++)
                {
                    if (toRemove[i] != _emptyPresetsLabel) { toRemove[i].Dispose(); }
                }

                if (_filteredPresets.Count == 0)
                {
                    _emptyPresetsLabel.Visible = true;
                    _cardsCanvas.Controls.Add(_emptyPresetsLabel);
                }
                else
                {
                    _emptyPresetsLabel.Visible = false;
                    for (int i = 0; i < _filteredPresets.Count; i++)
                    {
                        PresetItem item = _filteredPresets[i];
                        string hk = i < 8 ? ("F" + (i + 1).ToString()) : null;
                        PresetCardControl card = new PresetCardControl(item, IsFavorite(item), hk);
                        card.OnPrimaryClick = delegate(PresetItem it, PresetCardControl ctrl)
                        {
                            if (_clickSendToggle.Checked)
                            {
                                SendToastAsync(it.Title, it.Subtitle, it.IconUri, it.IconKey, ctrl);
                            }
                            else
                            {
                                LoadPresetIntoStudio(it);
                            }
                        };
                        card.OnEditClick = delegate(PresetItem it) { LoadPresetIntoStudio(it); };
                        card.OnFavoriteToggle = delegate(PresetItem it) { ToggleFavorite(it); };
                        card.OnDeleteClick = delegate(PresetItem it) { DeleteCustomPreset(it); };
                        _cardsCanvas.Controls.Add(card);
                    }
                }
            }
            finally
            {
                _cardsCanvas.ResumeLayout(false);
            }

            LayoutPresetCards();
            UpdateTabBadges();
        }

        private PresetCardControl FindPresetCard(PresetItem item)
        {
            foreach (Control c in _cardsCanvas.Controls)
            {
                PresetCardControl pc = c as PresetCardControl;
                if (pc != null && object.ReferenceEquals(pc.Item, item))
                {
                    return pc;
                }
            }
            return null;
        }

        // ── Studio, History & Presets CRUD ───────────────────────────────────
        private void FillTrophy(string subtitle)
        {
            _titleFrame.InnerBox.Text = "You have earned a trophy!";
            _subtitleFrame.InnerBox.Text = subtitle;
            _iconGallery.SelectedKey = "trophy";
            UpdateCustomUriVisibility();
            UpdatePreview();
            _preview.TriggerPopAnimation();
        }

        private void InsertTokenIntoStudio(string token)
        {
            TextBox tb = _lastFocusedStudioBox ?? _subtitleFrame.InnerBox;
            int selStart = tb.SelectionStart;
            int selLen = tb.SelectionLength;
            string current = tb.Text ?? "";
            if (current.Length - selLen + token.Length > tb.MaxLength && tb.MaxLength > 0)
            {
                SetFooterStatus("Not enough character room to insert " + token, Theme.StatusAmber);
                return;
            }
            tb.Text = current.Substring(0, selStart) + token + current.Substring(selStart + selLen);
            tb.SelectionStart = selStart + token.Length;
            tb.Focus();
        }

        private string GetSelectedStudioIconUri()
        {
            Ps5IconOption opt = PresetCatalog.FindIconByKey(_iconGallery.SelectedKey);
            if (opt.IsCustomUri)
            {
                return _customUriFrame.InnerBox.Text.Trim();
            }
            return opt.Uri;
        }

        private void UpdateCustomUriVisibility()
        {
            Ps5IconOption opt = PresetCatalog.FindIconByKey(_iconGallery != null ? _iconGallery.SelectedKey : "default");
            bool showCustom = opt.IsCustomUri;
            if (_customUriLbl != null) { _customUriLbl.Visible = showCustom; }
            if (_customUriFrame != null) { _customUriFrame.Visible = showCustom; }
            if (_activeTabIndex == 1) { LayoutStudioPage(); }
        }

        private void UpdatePreview()
        {
            if (_preview == null) { return; }
            _preview.ToastTitle = _titleFrame != null ? _titleFrame.InnerBox.Text : "";
            _preview.ToastSubtitle = _subtitleFrame != null ? _subtitleFrame.InnerBox.Text : "";
            _preview.IconKey = _iconGallery != null ? _iconGallery.SelectedKey : "default";
            _preview.TransportMode = _settings.TransportMode;
            _preview.ForceTextOnly = _settings.TransportMode == "auto" &&
                                     _lastHealthReport != null &&
                                     string.Equals(_lastHealthReport.RecommendedTransport, "ps5upload", StringComparison.OrdinalIgnoreCase);
        }

        private void LoadPresetIntoStudio(PresetItem item)
        {
            _titleFrame.InnerBox.Text = item.Title;
            _subtitleFrame.InnerBox.Text = item.Subtitle;
            Ps5IconOption match = !string.IsNullOrEmpty(item.IconKey)
                ? PresetCatalog.FindIconByKey(item.IconKey)
                : PresetCatalog.FindIconByUri(item.IconUri);
            _iconGallery.SelectedKey = match.Key;
            if (match.IsCustomUri)
            {
                _customUriFrame.InnerBox.Text = item.IconUri ?? "";
            }
            _editingCustomPreset = item.IsCustom ? item : null;
            _updatePresetBtn.Visible = item.IsCustom;
            UpdateCustomUriVisibility();
            UpdatePreview();
            SwitchTab(1);
            _preview.TriggerPopAnimation();
        }

        private void SaveCurrentAsCustomPreset()
        {
            string title = SecurityGuard.SanitizeText(_titleFrame.InnerBox.Text, SecurityGuard.MaxTitleLength);
            string sub = SecurityGuard.SanitizeText(_subtitleFrame.InnerBox.Text, SecurityGuard.MaxSubtitleLength);
            if (string.IsNullOrEmpty(title))
            {
                SetFooterStatus("Enter a Title before saving a preset.", Theme.StatusAmber);
                return;
            }
            string iconUri, err;
            if (!SecurityGuard.ValidateIconUri(GetSelectedStudioIconUri(), out iconUri, out err))
            {
                SetFooterStatus(err, Theme.StatusRed);
                return;
            }
            if (_customPresets.Count >= SecurityGuard.MaxCustomPresets)
            {
                SetFooterStatus("Custom preset limit reached.", Theme.StatusAmber);
                return;
            }
            PresetItem item = new PresetItem(PresetCatalog.CatCustom, title, sub, _iconGallery.SelectedKey, iconUri, true);
            _customPresets.Add(item);
            try
            {
                SettingsStore.SaveCustomPresets(_customPresets);
                _editingCustomPreset = item;
                _updatePresetBtn.Visible = true;
                LayoutStudioPage();
                SetFooterStatus(string.Format("Saved \"{0}\" to Custom presets", title), Theme.StatusGreen);
                AppendLog("Saved custom preset: " + title);
                RefreshCategoryCounts();
                RebuildPresetGrid();
            }
            catch (Exception ex)
            {
                _customPresets.Remove(item);
                SetFooterStatus("Could not save custom_presets.json", Theme.StatusRed);
                AppendLog("Save error: " + ex.Message);
            }
        }

        private void UpdateEditingCustomPreset()
        {
            if (_editingCustomPreset == null) { return; }
            string title = SecurityGuard.SanitizeText(_titleFrame.InnerBox.Text, SecurityGuard.MaxTitleLength);
            string sub = SecurityGuard.SanitizeText(_subtitleFrame.InnerBox.Text, SecurityGuard.MaxSubtitleLength);
            if (string.IsNullOrEmpty(title))
            {
                SetFooterStatus("Title cannot be empty.", Theme.StatusAmber);
                return;
            }
            string iconUri, err;
            if (!SecurityGuard.ValidateIconUri(GetSelectedStudioIconUri(), out iconUri, out err))
            {
                SetFooterStatus(err, Theme.StatusRed);
                return;
            }
            _editingCustomPreset.Title = title;
            _editingCustomPreset.Subtitle = sub;
            _editingCustomPreset.IconKey = _iconGallery.SelectedKey;
            _editingCustomPreset.IconUri = iconUri;
            try
            {
                SettingsStore.SaveCustomPresets(_customPresets);
                SetFooterStatus(string.Format("Updated custom preset \"{0}\"", title), Theme.StatusGreen);
                RebuildPresetGrid();
            }
            catch (Exception ex)
            {
                SetFooterStatus("Update failed: " + ex.Message, Theme.StatusRed);
            }
        }

        private void DeleteCustomPreset(PresetItem item)
        {
            _customPresets.Remove(item);
            if (object.ReferenceEquals(_editingCustomPreset, item))
            {
                _editingCustomPreset = null;
                _updatePresetBtn.Visible = false;
            }
            try
            {
                SettingsStore.SaveCustomPresets(_customPresets);
                SetFooterStatus(string.Format("Deleted custom preset \"{0}\"", item.Title), Theme.TextMuted);
            }
            catch (Exception ex)
            {
                AppendLog("Delete error: " + ex.Message);
            }
            RefreshCategoryCounts();
            RebuildPresetGrid();
        }

        private void ImportCustomPresets()
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Filter = "JSON Presets (*.json)|*.json|All Files (*.*)|*.*";
                ofd.Title = "Import Custom Presets";
                if (ofd.ShowDialog(this) != DialogResult.OK) { return; }
                try
                {
                    List<PresetItem> imported = SettingsStore.LoadCustomPresetsFromPath(ofd.FileName);
                    int added = 0;
                    for (int i = 0; i < imported.Count && _customPresets.Count < SecurityGuard.MaxCustomPresets; i++)
                    {
                        _customPresets.Add(imported[i]);
                        added++;
                    }
                    SettingsStore.SaveCustomPresets(_customPresets);
                    RefreshCategoryCounts();
                    RebuildPresetGrid();
                    SetFooterStatus(string.Format("Imported {0} custom preset(s).", added), Theme.StatusGreen);
                }
                catch (Exception ex)
                {
                    SetFooterStatus("Import failed: " + ex.Message, Theme.StatusRed);
                }
            }
        }

        private void ExportCustomPresets()
        {
            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Filter = "JSON Presets (*.json)|*.json";
                sfd.FileName = "ps5_custom_presets.json";
                sfd.Title = "Export Custom Presets";
                if (sfd.ShowDialog(this) != DialogResult.OK) { return; }
                try
                {
                    SettingsStore.SaveCustomPresetsToPath(sfd.FileName, _customPresets);
                    SetFooterStatus(string.Format("Exported {0} custom preset(s).", _customPresets.Count), Theme.StatusGreen);
                }
                catch (Exception ex)
                {
                    SetFooterStatus("Export failed: " + ex.Message, Theme.StatusRed);
                }
            }
        }

        private void SendRandomPreset()
        {
            if (_filteredPresets.Count == 0)
            {
                SetFooterStatus("No presets available in this filter.", Theme.StatusAmber);
                return;
            }
            PresetItem item = _filteredPresets[_rng.Next(_filteredPresets.Count)];
            SendToastAsync(item.Title, item.Subtitle, item.IconUri, item.IconKey, FindPresetCard(item));
        }

        private void RecordHistory(string host, ToastResult res, string title, string subtitle, string iconKey, string iconUri)
        {
            SendHistoryEntry entry = new SendHistoryEntry();
            entry.Timestamp = DateTime.Now.ToString("HH:mm:ss");
            entry.ConsoleHost = host;
            entry.Transport = res.TransportUsed ?? _settings.TransportMode;
            entry.LatencyMs = res.LatencyMs;
            entry.Ok = res.Ok;
            entry.Title = title;
            entry.Subtitle = subtitle;
            entry.IconKey = iconKey ?? "default";
            entry.IconUri = iconUri ?? "";
            entry.Detail = res.Ok ? (res.IconWarning ?? "Delivered") : (res.Err ?? "Failed");

            UiPost(delegate()
            {
                _history.Insert(0, entry);
                while (_history.Count > SecurityGuard.MaxHistoryEntries)
                {
                    _history.RemoveAt(_history.Count - 1);
                }
                try { SettingsStore.SaveHistory(_history); } catch { }
                RebuildHistoryList();
                UpdateTabBadges();
            });
        }

        private void RebuildHistoryList()
        {
            if (_historyCanvas == null) { return; }
            _historyCanvas.SuspendLayout();
            try
            {
                List<Control> old = new List<Control>();
                foreach (Control c in _historyCanvas.Controls) { old.Add(c); }
                _historyCanvas.Controls.Clear();
                for (int i = 0; i < old.Count; i++) { old[i].Dispose(); }

                if (_history.Count == 0)
                {
                    Label empty = new Label();
                    empty.UseMnemonic = false;
                    empty.Text = "No notifications sent yet.\nSend a toast to see live transport\nstatus, latency & one-click re-fire.";
                    empty.Font = _fontSmall;
                    empty.ForeColor = Theme.TextMuted;
                    empty.TextAlign = ContentAlignment.MiddleCenter;
                    empty.AutoSize = false;
                    _historyCanvas.Controls.Add(empty);
                }
                else
                {
                    for (int i = 0; i < _history.Count; i++)
                    {
                        SendHistoryEntry h = _history[i];
                        Panel row = BuildHistoryRow(h);
                        _historyCanvas.Controls.Add(row);
                    }
                }
            }
            finally
            {
                _historyCanvas.ResumeLayout(false);
            }
            LayoutHistoryRows();
        }

        private Panel BuildHistoryRow(SendHistoryEntry h)
        {
            Panel row = new Panel();
            row.Height = Theme.S(68);
            row.BackColor = Theme.BgCardAlt;
            row.Paint += delegate(object s, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, Math.Max(1, row.Width - 1), Math.Max(1, row.Height - 1));
                using (GraphicsPath p = Theme.CreateRoundedRect(r, Theme.S(7)))
                using (SolidBrush br = new SolidBrush(Theme.BgCardAlt))
                using (Pen pen = new Pen(Theme.BorderSubtle, 1f))
                {
                    g.FillPath(br, p);
                    g.DrawPath(pen, p);
                }
                Color dotCol = h.Ok ? Theme.StatusGreen : Theme.StatusRed;
                using (SolidBrush db = new SolidBrush(dotCol))
                {
                    g.FillEllipse(db, Theme.S(10), Theme.S(13), Theme.S(8), Theme.S(8));
                }
                string meta = string.Format("{0}  ·  {1}  ·  {2}ms", h.Timestamp, h.Transport, h.LatencyMs);
                TextRenderer.DrawText(g, meta, _fontSmall, new Rectangle(Theme.S(23), Theme.S(7), Math.Max(40, row.Width - Theme.S(130)), Theme.S(18)), h.Ok ? Theme.StatusGreen : Theme.StatusRed, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, h.Title, _fontSmallBold, new Rectangle(Theme.S(10), Theme.S(26), Math.Max(40, row.Width - Theme.S(115)), Theme.S(19)), Theme.TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, string.IsNullOrEmpty(h.Subtitle) ? h.Detail : h.Subtitle, _fontSmall, new Rectangle(Theme.S(10), Theme.S(45), Math.Max(40, row.Width - Theme.S(20)), Theme.S(17)), Theme.TextMuted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            };

            ModernButton refire = MakeDarkButton("Re-send", null);
            refire.Height = Theme.S(24);
            refire.Tag = "refire";
            refire.Click += delegate(object s, EventArgs e)
            {
                SendToastAsync(h.Title, h.Subtitle, h.IconUri, h.IconKey, null);
            };
            ModernButton load = MakeDarkButton("Load", null);
            load.Height = Theme.S(24);
            load.Tag = "load";
            load.Click += delegate(object s, EventArgs e)
            {
                LoadPresetIntoStudio(new PresetItem(PresetCatalog.CatCustom, h.Title, h.Subtitle, h.IconKey, h.IconUri, false));
            };
            row.SizeChanged += delegate(object s, EventArgs e)
            {
                refire.SetBounds(row.Width - Theme.S(64), Theme.S(10), Theme.S(56), Theme.S(24));
                load.SetBounds(refire.Left - Theme.S(50), Theme.S(10), Theme.S(44), Theme.S(24));
            };
            row.Controls.Add(refire);
            row.Controls.Add(load);
            return row;
        }

        private void LayoutHistoryRows()
        {
            if (_historyScrollPanel == null || _historyCanvas == null) { return; }
            int w = _historyScrollPanel.ClientSize.Width;
            if (w <= 0) { return; }
            if (_history.Count == 0 && _historyCanvas.Controls.Count == 1)
            {
                _historyCanvas.SetBounds(0, 0, w, Math.Max(Theme.S(140), _historyScrollPanel.ClientSize.Height - 4));
                _historyCanvas.Controls[0].SetBounds(Theme.S(12), Theme.S(40), Math.Max(60, w - Theme.S(24)), Theme.S(90));
                return;
            }
            int gap = Theme.S(7);
            int rowH = Theme.S(68);
            int totalH = _history.Count * (rowH + gap) + Theme.S(4);
            int cw = w;
            if (totalH > _historyScrollPanel.ClientSize.Height && !_historyScrollPanel.VerticalScroll.Visible)
            {
                cw -= SystemInformation.VerticalScrollBarWidth;
            }
            cw = Math.Max(140, cw - 2);
            _historyCanvas.Size = new Size(cw, totalH);
            int idx = 0;
            foreach (Control c in _historyCanvas.Controls)
            {
                c.SetBounds(0, idx * (rowH + gap), cw, rowH);
                idx++;
            }
        }

        // ── Sequence Director ────────────────────────────────────────────────
        private List<SequencePreset> AllSequences()
        {
            List<SequencePreset> list = new List<SequencePreset>();
            list.AddRange(PresetCatalog.SequencePresets);
            list.AddRange(_customSequences);
            return list;
        }

        private void PopulateSequenceDropdown(int selectIndex)
        {
            List<SequencePreset> all = AllSequences();
            List<DarkDropdownOption> opts = new List<DarkDropdownOption>();
            for (int i = 0; i < all.Count; i++)
            {
                SequencePreset sp = all[i];
                opts.Add(new DarkDropdownOption(i.ToString(), sp.ToString(), sp.IsCustom ? "star" : "list-ordered", sp.IsCustom ? Theme.TrophyGold : Theme.AccentBlueHover, sp));
            }
            _seqPresetDropdown.SetItems(opts, Math.Max(0, Math.Min(selectIndex, opts.Count - 1)));
            LoadSelectedSequencePreset();
            UpdateTabBadges();
        }

        private void LoadSelectedSequencePreset()
        {
            DarkDropdownOption opt = _seqPresetDropdown != null ? _seqPresetDropdown.SelectedItem : null;
            SequencePreset preset = opt != null ? opt.Tag as SequencePreset : null;
            if (preset == null) { return; }
            _suppressSequenceSync = true;
            try
            {
                _sequenceBox.Text = preset.Script;
                _delayStepper.Value = preset.DelaySeconds;
                _loopToggle.Checked = preset.Loop;
            }
            finally
            {
                _suppressSequenceSync = false;
            }
            _deleteSeqBtn.Enabled = preset.IsCustom;
            RebuildSequenceTimeline(-1);
        }

        private void RebuildSequenceTimeline(int activeStepIdx)
        {
            if (_seqTimelineCanvas == null) { return; }
            List<SequenceStep> steps = PresetCatalog.ParseSequence(_sequenceBox != null ? _sequenceBox.Text : "");
            decimal defDelay = _delayStepper != null ? _delayStepper.Value : 2.5m;

            _seqTimelineCanvas.SuspendLayout();
            try
            {
                List<Control> old = new List<Control>();
                foreach (Control c in _seqTimelineCanvas.Controls) { old.Add(c); }
                _seqTimelineCanvas.Controls.Clear();
                _timelineRows.Clear();
                for (int i = 0; i < old.Count; i++) { old[i].Dispose(); }

                for (int i = 0; i < steps.Count; i++)
                {
                    SequenceStepRowControl row = new SequenceStepRowControl(i, steps[i], defDelay);
                    row.IsActiveStep = (i == activeStepIdx);
                    row.OnTestStep = delegate(SequenceStep st)
                    {
                        SendToastAsync(st.Title, st.Subtitle, st.IconUri, st.IconKey, null);
                    };
                    _timelineRows.Add(row);
                    _seqTimelineCanvas.Controls.Add(row);
                }
            }
            finally
            {
                _seqTimelineCanvas.ResumeLayout(false);
            }
            LayoutTimelineRows();
        }

        private void HighlightActiveTimelineStep(int activeStepIdx)
        {
            for (int i = 0; i < _timelineRows.Count; i++)
            {
                bool active = (i == activeStepIdx);
                if (_timelineRows[i].IsActiveStep != active)
                {
                    _timelineRows[i].IsActiveStep = active;
                    _timelineRows[i].Invalidate();
                }
            }
        }

        private void LayoutTimelineRows()
        {
            if (_seqTimelineScroll == null || _seqTimelineCanvas == null) { return; }
            int w = _seqTimelineScroll.ClientSize.Width;
            if (w <= 0) { return; }
            int pad = Theme.S(8);
            int gap = Theme.S(6);
            int rowH = Theme.S(62);
            int totalH = pad + _timelineRows.Count * (rowH + gap) + pad;
            int cw = w;
            if (totalH > _seqTimelineScroll.ClientSize.Height && !_seqTimelineScroll.VerticalScroll.Visible)
            {
                cw -= SystemInformation.VerticalScrollBarWidth;
            }
            cw = Math.Max(140, cw - 2);
            _seqTimelineCanvas.Size = new Size(cw, Math.Max(totalH, _seqTimelineScroll.ClientSize.Height - 2));
            for (int i = 0; i < _timelineRows.Count; i++)
            {
                _timelineRows[i].SetBounds(pad, pad + i * (rowH + gap), Math.Max(100, cw - pad * 2), rowH);
            }
        }

        private void AppendStudioToastToSequence()
        {
            string t = SecurityGuard.SanitizeText(_titleFrame.InnerBox.Text, SecurityGuard.MaxTitleLength).Replace("|", "/");
            if (string.IsNullOrEmpty(t))
            {
                SetFooterStatus("Enter a Title in Toast Studio first.", Theme.StatusAmber);
                return;
            }
            string s = SecurityGuard.SanitizeText(_subtitleFrame.InnerBox.Text, SecurityGuard.MaxSubtitleLength).Replace("|", "/");
            Ps5IconOption opt = PresetCatalog.FindIconByKey(_iconGallery.SelectedKey);
            string iconField = opt.IsCustomUri ? _customUriFrame.InnerBox.Text.Trim() : opt.Key;
            string line = string.Format("{0} | {1} | {2}", t, s, iconField);
            if (!string.IsNullOrEmpty(_sequenceBox.Text) && !_sequenceBox.Text.EndsWith("\n"))
            {
                _sequenceBox.AppendText(Environment.NewLine);
            }
            _sequenceBox.AppendText(line);
            SetFooterStatus("Added step from Toast Studio.", Theme.StatusGreen);
        }

        private void SaveCurrentSequenceAsCustom()
        {
            string script = _sequenceBox.Text.Trim();
            if (string.IsNullOrEmpty(script))
            {
                SetFooterStatus("Cannot save an empty sequence.", Theme.StatusAmber);
                return;
            }
            string name = PromptSimpleName("Save Custom Sequence", "Sequence name:", "My Custom Sequence " + (_customSequences.Count + 1).ToString());
            if (string.IsNullOrEmpty(name)) { return; }
            SequencePreset sp = new SequencePreset(name, _delayStepper.Value, script, _loopToggle.Checked, true);
            _customSequences.Add(sp);
            try
            {
                SettingsStore.SaveCustomSequences(_customSequences);
                PopulateSequenceDropdown(AllSequences().Count - 1);
                SetFooterStatus("Saved custom sequence \"" + name + "\"", Theme.StatusGreen);
            }
            catch (Exception ex)
            {
                _customSequences.Remove(sp);
                SetFooterStatus("Failed to save sequence: " + ex.Message, Theme.StatusRed);
            }
        }

        private void DeleteSelectedCustomSequence()
        {
            DarkDropdownOption opt = _seqPresetDropdown.SelectedItem;
            SequencePreset preset = opt != null ? opt.Tag as SequencePreset : null;
            if (preset == null || !preset.IsCustom) { return; }
            _customSequences.Remove(preset);
            try
            {
                SettingsStore.SaveCustomSequences(_customSequences);
                PopulateSequenceDropdown(0);
                SetFooterStatus("Deleted sequence \"" + preset.Name + "\"", Theme.TextMuted);
            }
            catch (Exception ex)
            {
                SetFooterStatus("Failed to delete sequence: " + ex.Message, Theme.StatusRed);
            }
        }

        private string PromptSimpleName(string dialogTitle, string labelText, string defaultValue)
        {
            using (Form dlg = new Form())
            {
                dlg.Text = dialogTitle;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.BackColor = Theme.BgCard;
                dlg.ForeColor = Theme.TextPrimary;
                dlg.ClientSize = new Size(Theme.S(360), Theme.S(136));

                Label lbl = new Label();
                lbl.Text = labelText;
                lbl.Font = _fontRegular;
                lbl.ForeColor = Theme.TextSecondary;
                lbl.SetBounds(Theme.S(16), Theme.S(16), Theme.S(328), Theme.S(22));

                InputFrame input = new InputFrame(defaultValue, _fontRegular, "", 64);
                input.SetBounds(Theme.S(16), Theme.S(42), Theme.S(328), Theme.S(34));

                ModernButton ok = new ModernButton("Save", Theme.AccentBlue, Theme.AccentBlueHover, Theme.AccentBlueHover, Color.White, _fontBtnBold, null);
                ok.SetBounds(Theme.S(172), Theme.S(88), Theme.S(82), Theme.S(34));
                ok.Click += delegate(object s, EventArgs e) { dlg.DialogResult = DialogResult.OK; dlg.Close(); };

                ModernButton cancel = MakeDarkButton("Cancel", null);
                cancel.SetBounds(Theme.S(262), Theme.S(88), Theme.S(82), Theme.S(34));
                cancel.Click += delegate(object s, EventArgs e) { dlg.DialogResult = DialogResult.Cancel; dlg.Close(); };

                dlg.Controls.Add(lbl);
                dlg.Controls.Add(input);
                dlg.Controls.Add(ok);
                dlg.Controls.Add(cancel);

                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    return SecurityGuard.SanitizeText(input.InnerBox.Text, 64);
                }
                return null;
            }
        }

        // ── Standalone Hub: Mode, Discovery, Health & Exports ────────────────
        private void SetTransportMode(string mode)
        {
            string m = (mode ?? "auto").ToLowerInvariant();
            _settings.TransportMode = m;
            _transportDropdown.SelectByKey(m);
            SyncModeCardsVisual();
            UpdatePreview();
            if (_footerTransportLabel != null)
            {
                _footerTransportLabel.Text = "Mode: " + ToastRouter.ModeDisplayName(m);
            }
            PersistSettings();
        }

        private void SyncModeCardsVisual()
        {
            for (int i = 0; i < _modeCards.Count; i++)
            {
                _modeCards[i].Selected = string.Equals(_modeCards[i].ModeKey, _settings.TransportMode, StringComparison.OrdinalIgnoreCase);
                _modeCards[i].Invalidate();
            }
        }

        private void RebuildDiscoverList()
        {
            if (_discoverCanvas == null) { return; }
            _discoverCanvas.SuspendLayout();
            try
            {
                List<Control> old = new List<Control>();
                foreach (Control c in _discoverCanvas.Controls) { old.Add(c); }
                _discoverCanvas.Controls.Clear();
                for (int i = 0; i < old.Count; i++) { old[i].Dispose(); }

                if (_discoveredConsoles.Count == 0)
                {
                    Label lbl = new Label();
                    lbl.Text = "Click \"Scan LAN Now\" to discover PS5 consoles via UDP :9302 (DDP)\nand parallel /24 sweep for :9021, :9020, :6969, and :8084.";
                    lbl.Font = _fontSmall;
                    lbl.ForeColor = Theme.TextMuted;
                    lbl.TextAlign = ContentAlignment.MiddleCenter;
                    lbl.AutoSize = false;
                    _discoverCanvas.Controls.Add(lbl);
                }
                else
                {
                    for (int i = 0; i < _discoveredConsoles.Count; i++)
                    {
                        DiscoveredConsole dc = _discoveredConsoles[i];
                        Panel row = BuildDiscoverRow(dc);
                        _discoverCanvas.Controls.Add(row);
                    }
                }
            }
            finally
            {
                _discoverCanvas.ResumeLayout(false);
            }
            LayoutDiscoverRows();
        }

        private Panel BuildDiscoverRow(DiscoveredConsole dc)
        {
            Panel row = new Panel();
            row.Height = Theme.S(56);
            row.BackColor = Theme.BgCard;
            row.Paint += delegate(object s, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, Math.Max(1, row.Width - 1), Math.Max(1, row.Height - 1));
                using (GraphicsPath p = Theme.CreateRoundedRect(r, Theme.S(7)))
                using (SolidBrush br = new SolidBrush(Theme.BgCard))
                using (Pen pen = new Pen(Theme.BorderSubtle, 1f))
                {
                    g.FillPath(br, p);
                    g.DrawPath(pen, p);
                }
                Color dot = (dc.Notify6969Open || dc.Elf9021Open || dc.Elf9020Open) ? Theme.StatusGreen : (dc.HasDdp ? Theme.StatusAmber : Theme.TextMuted);
                using (SolidBrush db = new SolidBrush(dot))
                {
                    g.FillEllipse(db, Theme.S(11), Theme.S(24), Theme.S(8), Theme.S(8));
                }
                string title = dc.DisplayText + (string.IsNullOrEmpty(dc.SystemVersion) ? "" : ("  ·  FW " + dc.SystemVersion));
                TextRenderer.DrawText(g, title, _fontSmallBold, new Rectangle(Theme.S(26), Theme.S(8), Math.Max(40, row.Width - Theme.S(145)), Theme.S(20)), Theme.TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, dc.ServicesSummary, _fontSmall, new Rectangle(Theme.S(26), Theme.S(29), Math.Max(40, row.Width - Theme.S(145)), Theme.S(19)), Theme.TextMuted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            };

            ModernButton useBtn = new ModernButton("Select & Save", Theme.AccentBlue, Theme.AccentBlueHover, Theme.AccentBlueHover, Color.White, _fontSmallBold, null);
            useBtn.Click += delegate(object s, EventArgs e)
            {
                SelectConsoleAndSave(dc.Host, dc.Name, dc.HasDdp ? "ddp" : "lan_scan", dc.PowerState, dc.SystemVersion);
                ProbeConnectionAsync(true);
            };
            row.SizeChanged += delegate(object s, EventArgs e)
            {
                useBtn.SetBounds(row.Width - Theme.S(108), Theme.S(13), Theme.S(98), Theme.S(30));
            };
            row.Controls.Add(useBtn);
            return row;
        }

        private void LayoutDiscoverRows()
        {
            if (_discoverScroll == null || _discoverCanvas == null) { return; }
            int w = _discoverScroll.ClientSize.Width;
            if (w <= 0) { return; }
            if (_discoveredConsoles.Count == 0 && _discoverCanvas.Controls.Count == 1)
            {
                _discoverCanvas.SetBounds(0, 0, w, Math.Max(Theme.S(100), _discoverScroll.ClientSize.Height - 2));
                _discoverCanvas.Controls[0].SetBounds(Theme.S(10), Theme.S(14), Math.Max(60, w - Theme.S(20)), Math.Max(60, _discoverScroll.ClientSize.Height - Theme.S(28)));
                return;
            }
            int pad = Theme.S(8);
            int gap = Theme.S(6);
            int rowH = Theme.S(56);
            int totalH = pad + _discoveredConsoles.Count * (rowH + gap) + pad;
            int cw = w;
            if (totalH > _discoverScroll.ClientSize.Height && !_discoverScroll.VerticalScroll.Visible)
            {
                cw -= SystemInformation.VerticalScrollBarWidth;
            }
            cw = Math.Max(140, cw - 2);
            _discoverCanvas.Size = new Size(cw, Math.Max(totalH, _discoverScroll.ClientSize.Height - 2));
            for (int i = 0; i < _discoverCanvas.Controls.Count; i++)
            {
                _discoverCanvas.Controls[i].SetBounds(pad, pad + i * (rowH + gap), Math.Max(100, cw - pad * 2), rowH);
            }
        }

        private void RebuildHealthMatrix()
        {
            if (_healthCanvas != null)
            {
                _healthCanvas.Invalidate();
            }
        }

        private void OnHealthCanvasPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int w = _healthCanvas.Width;
            int h = _healthCanvas.Height;
            g.Clear(Theme.BgCardAlt);
            using (Pen bd = new Pen(Theme.BorderSubtle, 1f))
            {
                g.DrawRectangle(bd, 0, 0, Math.Max(1, w - 1), Math.Max(1, h - 1));
            }

            List<ServiceProbeResult> rows;
            if (_lastHealthReport != null && _lastHealthReport.Services.Count > 0)
            {
                rows = _lastHealthReport.Services;
            }
            else
            {
                rows = new List<ServiceProbeResult>();
                rows.Add(new ServiceProbeResult("ddp", "PS5 Discovery (DDP)", "UDP 9302", false, 0, "Pending probe"));
                rows.Add(new ServiceProbeResult("notify", "Persistent Notify", "TCP " + _settings.TcpNotifyPort.ToString(), false, 0, "Pending probe"));
                rows.Add(new ServiceProbeResult("elf_primary", "ELF Loader (Primary)", "TCP " + _settings.ElfLoaderPort.ToString(), false, 0, "Pending probe"));
                rows.Add(new ServiceProbeResult("elf_alt", "ELF Loader (Alt)", "TCP 9020", false, 0, "Pending probe"));
                rows.Add(new ServiceProbeResult("pldmgr", "Payload Manager", "TCP 8084", false, 0, "Pending probe"));
                rows.Add(new ServiceProbeResult("ftp", "FTP Server", "2121/1337", false, 0, "Pending probe"));
                rows.Add(new ServiceProbeResult("ps5upload", "PS5Upload Engine", "HTTP 19113", false, 0, "Optional fallback"));
            }

            int pad = Theme.S(10);
            int topY = Theme.S(8);
            int availH = Math.Max(Theme.S(140), h - topY - Theme.S(34));
            int rowH = Math.Max(Theme.S(26), availH / rows.Count);

            for (int i = 0; i < rows.Count; i++)
            {
                ServiceProbeResult sr = rows[i];
                int ry = topY + i * rowH;
                if (i > 0)
                {
                    using (Pen sep = new Pen(Color.FromArgb(0x1E, 0x26, 0x35), 1f))
                    {
                        g.DrawLine(sep, pad, ry, w - pad, ry);
                    }
                }

                Color dotCol = sr.Online ? Theme.StatusGreen : (sr.Key == "ps5upload" ? Theme.TextMuted : Color.FromArgb(0x4E, 0x5A, 0x70));
                using (SolidBrush db = new SolidBrush(dotCol))
                {
                    g.FillEllipse(db, pad + Theme.S(2), ry + (rowH - Theme.S(8)) / 2, Theme.S(8), Theme.S(8));
                }

                int labelW = Theme.S(155);
                TextRenderer.DrawText(g, sr.Label, _fontSmallBold, new Rectangle(pad + Theme.S(18), ry, labelW, rowH), sr.Online ? Theme.TextPrimary : Theme.TextSecondary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                int portW = Theme.S(76);
                Rectangle pr = new Rectangle(pad + Theme.S(18) + labelW, ry + (rowH - Theme.S(20)) / 2, portW, Theme.S(20));
                using (GraphicsPath pp = Theme.CreateRoundedRect(pr, Theme.S(4)))
                using (SolidBrush pb = new SolidBrush(sr.Online ? Theme.StatusGreenBg : Theme.BgInput))
                {
                    g.FillPath(pb, pp);
                }
                TextRenderer.DrawText(g, sr.PortText, _fontSmall, pr, sr.Online ? Theme.StatusGreen : Theme.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

                int msW = Theme.S(52);
                string msText = sr.Online ? (sr.LatencyMs.ToString() + "ms") : "—";
                TextRenderer.DrawText(g, msText, _fontSmallBold, new Rectangle(w - pad - msW, ry, msW, rowH), sr.Online ? Theme.StatusGreen : Theme.TextMuted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

                int detX = pr.Right + Theme.S(10);
                int detW = Math.Max(30, w - pad - msW - detX - Theme.S(6));
                TextRenderer.DrawText(g, sr.Detail, _fontSmall, new Rectangle(detX, ry, detW, rowH), sr.Online ? Theme.TextSecondary : Theme.TextMuted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            // Summary footer line
            string summary = _lastHealthReport != null ? _lastHealthReport.Summary : "Ready — click Re-Probe to check live PS5 ports.";
            Rectangle sumRect = new Rectangle(pad, h - Theme.S(28), Math.Max(40, w - pad * 2), Theme.S(22));
            TextRenderer.DrawText(g, summary, _fontSmallBold, sumRect, _lastHealthReport != null && _lastHealthReport.RecommendedTransport != "none" ? Theme.StatusGreen : Theme.TextMuted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private void ExportCurrentToastElf()
        {
            string title = SecurityGuard.SanitizeText(_titleFrame.InnerBox.Text, SecurityGuard.MaxTitleLength);
            if (string.IsNullOrEmpty(title)) { title = "PS5 Debug Toast"; }
            string sub = SecurityGuard.SanitizeText(_subtitleFrame.InnerBox.Text, SecurityGuard.MaxSubtitleLength);
            string iconUri = GetSelectedStudioIconUri();
            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Filter = "PS5 ELF Payload (*.elf)|*.elf";
                sfd.FileName = "ps5_toast_oneshot.elf";
                sfd.Title = "Export One-Shot PS5 Toast ELF";
                if (sfd.ShowDialog(this) != DialogResult.OK) { return; }
                try
                {
                    byte[] elf = Ps5ElfBuilder.BuildToastElf(title, sub, iconUri);
                    Ps5ElfBuilder.ValidateGeneratedElf(elf, title, iconUri);
                    File.WriteAllBytes(sfd.FileName, elf);
                    SetFooterStatus(string.Format("Exported {0:N0} byte ELF to {1}", elf.Length, Path.GetFileName(sfd.FileName)), Theme.StatusGreen);
                    AppendLog("Exported one-shot ELF: " + sfd.FileName);
                }
                catch (Exception ex)
                {
                    SetFooterStatus("Export ELF failed: " + ex.Message, Theme.StatusRed);
                }
            }
        }

        private void ExportNotifyJs()
        {
            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Filter = "JavaScript Payload (*.js)|*.js";
                sfd.FileName = "customPSNotify_plus.js";
                sfd.Title = "Export Persistent TCP Notify JS Payload";
                if (sfd.ShowDialog(this) != DialogResult.OK) { return; }
                try
                {
                    File.WriteAllText(sfd.FileName, CompanionPayloads.BuildCustomPsNotifyPlusJs(_settings.TcpNotifyPort), new UTF8Encoding(false));
                    SetFooterStatus("Exported " + Path.GetFileName(sfd.FileName), Theme.StatusGreen);
                    AppendLog("Exported Notify JS: " + sfd.FileName);
                }
                catch (Exception ex)
                {
                    SetFooterStatus("Export JS failed: " + ex.Message, Theme.StatusRed);
                }
            }
        }

        private void ExportToastdC()
        {
            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Filter = "C Source (*.c)|*.c";
                sfd.FileName = "ps5_toastd.c";
                sfd.Title = "Export ps5_toastd.c Source (ps5-payload-sdk)";
                if (sfd.ShowDialog(this) != DialogResult.OK) { return; }
                try
                {
                    File.WriteAllText(sfd.FileName, CompanionPayloads.BuildPs5ToastdC(_settings.TcpNotifyPort), new UTF8Encoding(false));
                    SetFooterStatus("Exported " + Path.GetFileName(sfd.FileName), Theme.StatusGreen);
                    AppendLog("Exported ps5_toastd.c: " + sfd.FileName);
                }
                catch (Exception ex)
                {
                    SetFooterStatus("Export C failed: " + ex.Message, Theme.StatusRed);
                }
            }
        }

        // ── Network Actions ──────────────────────────────────────────────────
        private void ProbeConnectionAsync(bool userTriggered)
        {
            string host = ToastRouter.ExtractConsoleHost(_consoleSelector.IpBox.Text);
            string cleanHost, err;
            if (!SecurityGuard.ValidateConsoleHost(host, out cleanHost, out err))
            {
                if (userTriggered) { SetFooterStatus(err, Theme.StatusRed); }
                SetStatusPill("Invalid IP", Theme.StatusRedBg, Theme.StatusRed, Theme.StatusRed);
                return;
            }
            int elfPort = _settings.ElfLoaderPort;
            int notifyPort = _settings.TcpNotifyPort;
            string engineUrl = _settings.EngineUrl;
            bool allowLan = _settings.AllowLanEngine;

            SetStatusPill("Probing...", Theme.BgInput, Theme.TextMuted, Theme.StatusAmber);
            _probeHeaderBtn.Enabled = false;
            _reprobeBtn.Enabled = false;

            ThreadPool.QueueUserWorkItem(delegate(object s)
            {
                ConsoleHealthReport report = Ps5LanDiscovery.ProbeConsoleHealth(cleanHost, elfPort, notifyPort, engineUrl, allowLan);
                UiPost(delegate()
                {
                    _probeHeaderBtn.Enabled = true;
                    _reprobeBtn.Enabled = true;
                    _lastHealthReport = report;
                    RebuildHealthMatrix();
                    UpdatePreview();

                    if (!string.IsNullOrEmpty(report.ConsoleName))
                    {
                        EnsureConsoleInSavedList(report.Host, report.ConsoleName, "ddp");
                        _settings.SelectedConsoleName = report.ConsoleName;
                        _suppressSettingsSave = true;
                        try
                        {
                            _consoleSelector.IpBox.Text = string.Format("{0} ({1})", report.ConsoleName, report.Host);
                        }
                        finally { _suppressSettingsSave = false; }
                        _consoleSelector.SetEntries(_settings.SavedConsoles);
                    }

                    if (report.Notify6969Open)
                    {
                        SetStatusPill(string.Format("Notify :{0}", notifyPort), Theme.StatusGreenBg, Theme.StatusGreen, Theme.StatusGreen);
                    }
                    else if (report.Elf9021Open || report.Elf9020Open)
                    {
                        int p = report.Elf9021Open ? 9021 : 9020;
                        SetStatusPill(string.Format("ELF :{0} Ready", p), Theme.StatusGreenBg, Theme.StatusGreen, Theme.StatusGreen);
                    }
                    else if (report.Ps5UploadOnline)
                    {
                        SetStatusPill(string.Format("Bridge v{0}", report.Ps5UploadVersion), Theme.StatusAmberBg, Theme.StatusAmber, Theme.StatusAmber);
                    }
                    else if (string.Equals(report.PowerState, "Standby", StringComparison.OrdinalIgnoreCase))
                    {
                        SetStatusPill("Rest Mode", Theme.StatusAmberBg, Theme.StatusAmber, Theme.StatusAmber);
                    }
                    else
                    {
                        SetStatusPill("PS5 Offline", Theme.StatusRedBg, Theme.StatusRed, Theme.StatusRed);
                    }

                    SetFooterStatus(report.Summary, report.RecommendedTransport != "none" ? Theme.StatusGreen : Theme.TextMuted);
                    if (userTriggered) { AppendLog("Probe " + cleanHost + ": " + report.Summary); }
                });
            });
        }

        private void RunLanDiscoveryAsync()
        {
            _scanLanBtn.Enabled = false;
            _scanHeaderBtn.Enabled = false;
            _scanLanBtn.Text = "Scanning...";
            SetStatusPill("Scanning LAN...", Theme.BgInput, Theme.TextMuted, Theme.StatusAmber);

            string engineUrl = _settings.EngineUrl;
            bool allowLan = _settings.AllowLanEngine;

            ThreadPool.QueueUserWorkItem(delegate(object s)
            {
                List<DiscoveredConsole> found = Ps5LanDiscovery.DiscoverAll(engineUrl, allowLan, true, delegate(string msg)
                {
                    SetFooterStatus(msg, Theme.AccentBlueHover);
                });
                UiPost(delegate()
                {
                    _scanLanBtn.Enabled = true;
                    _scanHeaderBtn.Enabled = true;
                    _scanLanBtn.Text = "Scan LAN Now";
                    _discoveredConsoles.Clear();
                    _discoveredConsoles.AddRange(found);
                    for (int i = 0; i < found.Count; i++)
                    {
                        EnsureConsoleInSavedList(found[i].Host, found[i].Name, found[i].HasDdp ? "ddp" : "lan");
                    }
                    _consoleSelector.SetEntries(_settings.SavedConsoles);
                    RebuildDiscoverList();
                    SetFooterStatus(string.Format("LAN scan complete: {0} console(s) found.", found.Count), found.Count > 0 ? Theme.StatusGreen : Theme.StatusAmber);
                    AppendLog(string.Format("LAN discovery found {0} console(s).", found.Count));
                    SetStatusPill(found.Count > 0 ? (found.Count.ToString() + " PS5 Found") : "No PS5 Found", found.Count > 0 ? Theme.StatusGreenBg : Theme.BgInput, found.Count > 0 ? Theme.StatusGreen : Theme.TextMuted, found.Count > 0 ? Theme.StatusGreen : Theme.TextMuted);
                });
            });
        }

        private void ComposerKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                _preview.TriggerPopAnimation();
                SendToastAsync(_titleFrame.InnerBox.Text, _subtitleFrame.InnerBox.Text, GetSelectedStudioIconUri(), _iconGallery.SelectedKey, null);
            }
        }

        private ToastRequestOptions BuildRequestOptions(string title, string subtitle, string iconUri)
        {
            ToastRequestOptions opts = new ToastRequestOptions();
            opts.Host = ToastRouter.ExtractConsoleHost(_consoleSelector.IpBox.Text);
            opts.ConsoleName = _settings.SelectedConsoleName;
            opts.Mode = _settings.TransportMode;
            opts.ElfLoaderPort = _settings.ElfLoaderPort;
            opts.TcpNotifyPort = _settings.TcpNotifyPort;
            opts.EngineUrl = _settings.EngineUrl;
            opts.AllowLanEngine = _settings.AllowLanEngine;
            opts.Title = title;
            opts.Subtitle = subtitle;
            opts.IconUri = iconUri;
            return opts;
        }

        private void SendToastAsync(string title, string subtitle, string iconUri, string iconKey, PresetCardControl sourceCard)
        {
            ToastRequestOptions opts = BuildRequestOptions(title, subtitle, iconUri);
            string cleanHost, err;
            if (!SecurityGuard.ValidateConsoleHost(opts.Host, out cleanHost, out err))
            {
                SetFooterStatus(err, Theme.StatusRed);
                return;
            }
            if (string.IsNullOrEmpty(SecurityGuard.SanitizeText(title, SecurityGuard.MaxTitleLength)))
            {
                SetFooterStatus("Title is required.", Theme.StatusAmber);
                return;
            }

            ThreadPool.QueueUserWorkItem(delegate(object s)
            {
                ToastResult res = ExecuteSendSync(opts, iconKey);
                if (res != null && res.Ok && sourceCard != null)
                {
                    UiPost(delegate()
                    {
                        if (!sourceCard.IsDisposed) { sourceCard.FlashSent(res.LatencyMs); }
                    });
                }
            });
        }

        private ToastResult ExecuteSendSync(ToastRequestOptions opts, string iconKey)
        {
            try
            {
                ToastResult res = ToastRouter.Send(opts);
                RecordHistory(opts.Host, res, opts.Title, opts.Subtitle, iconKey, opts.IconUri);
                if (res.Ok)
                {
                    string warnSuffix = string.IsNullOrEmpty(res.IconWarning) ? "" : (" — " + res.IconWarning);
                    SetFooterStatus(string.Format("Sent via {0} ({1}ms): \"{2}\"{3}", res.TransportUsed, res.LatencyMs, opts.Title, warnSuffix), string.IsNullOrEmpty(res.IconWarning) ? Theme.StatusGreen : Theme.StatusAmber);
                    AppendLog(string.Format("SENT [{0} {1}ms] -> {2}: {3}{4}", res.TransportUsed, res.LatencyMs, opts.Host, opts.Title, warnSuffix));
                }
                else
                {
                    string detail = !string.IsNullOrEmpty(res.Err) ? res.Err : res.RawBody;
                    SetFooterStatus(string.Format("Failed via {0}: {1}", res.TransportUsed, detail), Theme.StatusRed);
                    AppendLog(string.Format("FAILED [{0}] -> {1}: {2}", res.TransportUsed, opts.Host, detail));
                }
                return res;
            }
            catch (Exception ex)
            {
                ToastResult errRes = new ToastResult();
                errRes.Ok = false;
                errRes.TransportUsed = opts.Mode;
                errRes.Err = ex.Message;
                RecordHistory(opts.Host, errRes, opts.Title, opts.Subtitle, iconKey, opts.IconUri);
                SetFooterStatus("Error: " + ex.Message, Theme.StatusRed);
                AppendLog("ERROR -> " + opts.Host + ": " + ex.Message);
                return errRes;
            }
        }

        // ── Sequence Runner ──────────────────────────────────────────────────
        private void StartSequence()
        {
            if (_sequenceRunning) { return; }
            List<SequenceStep> steps = PresetCatalog.ParseSequence(_sequenceBox.Text);
            if (steps.Count == 0)
            {
                SetFooterStatus("Sequence has no valid steps.", Theme.StatusAmber);
                return;
            }
            string host = ToastRouter.ExtractConsoleHost(_consoleSelector.IpBox.Text);
            string cleanHost, err;
            if (!SecurityGuard.ValidateConsoleHost(host, out cleanHost, out err))
            {
                SetFooterStatus(err, Theme.StatusRed);
                return;
            }

            decimal defaultDelay = _delayStepper.Value;
            bool loop = _loopToggle.Checked;
            string mode = _settings.TransportMode;
            int elfPort = _settings.ElfLoaderPort;
            int notifyPort = _settings.TcpNotifyPort;
            string engineUrl = _settings.EngineUrl;
            bool allowLan = _settings.AllowLanEngine;
            string consoleName = _settings.SelectedConsoleName;

            _seqCts = new CancellationTokenSource();
            CancellationToken token = _seqCts.Token;
            SetSequenceState(true);
            AppendLog(string.Format("Sequence started: {0} step(s), default delay {1:0.0}s{2}.", steps.Count, defaultDelay, loop ? ", looping" : ""));

            ThreadPool.QueueUserWorkItem(delegate(object s)
            {
                try
                {
                    do
                    {
                        for (int i = 0; i < steps.Count; i++)
                        {
                            if (token.IsCancellationRequested) { break; }
                            int idx = i;
                            int total = steps.Count;
                            UiPost(delegate()
                            {
                                _seqProgressPill.SetState(string.Format("Step {0}/{1}", idx + 1, total), Theme.BgInput, Theme.AccentBlueHover, Theme.AccentBlueHover);
                                LayoutSequencePage();
                                HighlightActiveTimelineStep(idx);
                            });

                            SequenceStep step = steps[i];
                            ToastRequestOptions opts = new ToastRequestOptions();
                            opts.Host = cleanHost;
                            opts.ConsoleName = consoleName;
                            opts.Mode = mode;
                            opts.ElfLoaderPort = elfPort;
                            opts.TcpNotifyPort = notifyPort;
                            opts.EngineUrl = engineUrl;
                            opts.AllowLanEngine = allowLan;
                            opts.Title = step.Title;
                            opts.Subtitle = step.Subtitle;
                            opts.IconUri = step.IconUri;
                            ExecuteSendSync(opts, step.IconKey);

                            bool hasNext = (i < steps.Count - 1) || loop;
                            if (hasNext && !token.IsCancellationRequested)
                            {
                                int waitMs = (int)((step.DelaySecondsOverride > 0m ? step.DelaySecondsOverride : defaultDelay) * 1000m);
                                if (token.WaitHandle.WaitOne(waitMs)) { break; }
                            }
                        }
                    }
                    while (loop && !token.IsCancellationRequested);
                }
                finally
                {
                    bool cancelled = token.IsCancellationRequested;
                    UiPost(delegate()
                    {
                        SetSequenceState(false);
                        HighlightActiveTimelineStep(-1);
                        _seqProgressPill.SetState(cancelled ? "Stopped" : "Done", cancelled ? Theme.StatusAmberBg : Theme.StatusGreenBg, cancelled ? Theme.StatusAmber : Theme.StatusGreen, cancelled ? Theme.StatusAmber : Theme.StatusGreen);
                        LayoutSequencePage();
                        AppendLog(cancelled ? "Sequence stopped." : "Sequence finished.");
                    });
                }
            });
        }

        private void StopSequence()
        {
            if (_seqCts != null)
            {
                try { _seqCts.Cancel(); } catch { }
            }
        }

        private void SetSequenceState(bool running)
        {
            _sequenceRunning = running;
            _runSeqBtn.Enabled = !running;
            _stopSeqBtn.Enabled = running;
        }

        // ── Helpers ──────────────────────────────────────────────────────────
        private void EnsureConsoleInSavedList(string host, string name, string source)
        {
            if (string.IsNullOrEmpty(host)) { return; }
            for (int i = 0; i < _settings.SavedConsoles.Count; i++)
            {
                if (string.Equals(_settings.SavedConsoles[i].Host, host, StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.IsNullOrEmpty(name)) { _settings.SavedConsoles[i].Name = name; }
                    return;
                }
            }
            _settings.SavedConsoles.Add(new SavedConsoleEntry(host, name ?? "", source ?? "manual"));
        }

        private void SelectConsoleAndSave(string host, string name, string source, string power, string fw)
        {
            EnsureConsoleInSavedList(host, name, source);
            for (int i = 0; i < _settings.SavedConsoles.Count; i++)
            {
                if (string.Equals(_settings.SavedConsoles[i].Host, host, StringComparison.OrdinalIgnoreCase))
                {
                    _settings.SavedConsoles[i].PowerState = power ?? "";
                    _settings.SavedConsoles[i].SystemVersion = fw ?? "";
                }
            }
            _settings.SelectedConsoleHost = host;
            _settings.SelectedConsoleName = name ?? "";
            _suppressSettingsSave = true;
            try
            {
                _consoleSelector.IpBox.Text = (!string.IsNullOrEmpty(name) && !string.Equals(name, host, StringComparison.OrdinalIgnoreCase))
                    ? string.Format("{0} ({1})", name, host)
                    : host;
            }
            finally { _suppressSettingsSave = false; }
            _consoleSelector.SetEntries(_settings.SavedConsoles);
            PersistSettings();
        }

        private void PersistSettings()
        {
            try { SettingsStore.SaveSettings(_settings); } catch { }
        }

        private void UpdateTabBadges()
        {
            if (_tabPresetsBtn == null) { return; }
            _tabPresetsBtn.BadgeText = (PresetCatalog.BuiltInPresets.Length + _customPresets.Count).ToString();
            _tabStudioBtn.BadgeText = _history.Count > 0 ? _history.Count.ToString() : null;
            _tabSeqBtn.BadgeText = AllSequences().Count.ToString();
            _tabPresetsBtn.Invalidate();
            _tabStudioBtn.Invalidate();
            _tabSeqBtn.Invalidate();
            LayoutNavBar();
        }

        private Panel MakeCardPanel()
        {
            Panel p = new Panel();
            p.BackColor = Theme.BgCard;
            p.Paint += delegate(object s, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, Math.Max(1, p.Width - 1), Math.Max(1, p.Height - 1));
                using (GraphicsPath gp = Theme.CreateRoundedRect(r, Theme.S(10)))
                using (Pen pen = new Pen(Theme.BorderSubtle, 1f))
                {
                    g.DrawPath(pen, gp);
                }
            };
            return p;
        }

        private ModernButton MakeDarkButton(string text, string lucideIcon)
        {
            return new ModernButton(text, Theme.BgInput, Theme.BgCardHover, Theme.BorderSubtle, Theme.TextPrimary, _fontSmallBold, lucideIcon);
        }

        private Label MakeFieldLabel(string text)
        {
            Label lbl = new Label();
            lbl.UseMnemonic = false;
            lbl.Text = text;
            lbl.Font = _fontSmallBold;
            lbl.ForeColor = Theme.TextMuted;
            lbl.AutoSize = true;
            return lbl;
        }

        private Label MakeSectionHeading(string text)
        {
            Label lbl = new Label();
            lbl.UseMnemonic = false;
            lbl.Text = text;
            lbl.Font = _fontSection;
            lbl.ForeColor = Theme.TextMuted;
            lbl.AutoSize = true;
            return lbl;
        }

        private void SetStatusPill(string text, Color backColor, Color foreColor, Color dotColor)
        {
            UiPost(delegate()
            {
                if (_statusPill != null)
                {
                    _statusPill.SetState(text, backColor, foreColor, dotColor);
                    LayoutHeader();
                }
            });
        }

        private void SetFooterStatus(string text, Color color)
        {
            UiPost(delegate()
            {
                if (_footerStatusLabel != null)
                {
                    _footerStatusLabel.Text = text;
                    _footerStatusLabel.ForeColor = color;
                }
            });
        }

        private void AppendLog(string message)
        {
            UiPost(delegate()
            {
                if (_logBox != null)
                {
                    string line = string.Format("[{0}] {1}{2}", DateTime.Now.ToString("HH:mm:ss"), message, Environment.NewLine);
                    _logBox.AppendText(line);
                }
            });
        }

        private void UiPost(MethodInvoker action)
        {
            if (IsDisposed || Disposing) { return; }
            if (InvokeRequired)
            {
                try { BeginInvoke(action); } catch { }
            }
            else
            {
                action();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_appLogoBox != null && _appLogoBox.Image != null)
                {
                    _appLogoBox.Image.Dispose();
                    _appLogoBox.Image = null;
                }
                _fontRegular.Dispose();
                _fontSmall.Dispose();
                _fontSmallBold.Dispose();
                _fontBtnBold.Dispose();
                _fontTitle.Dispose();
                _fontSection.Dispose();
                _fontMono.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}

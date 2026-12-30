using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace ClickBind
{
    internal sealed class MainForm : Form
    {
        private readonly string _configPath;
        private readonly AppConfig _config;
        private readonly float _dpiScale;
        private readonly Icon _appIcon;
        private readonly Bitmap _logoBitmap;
        private readonly Font _uiFont;
        private readonly Font _uiBoldFont;
        private readonly Font _smallFont;
        private readonly Font _hotkeyFont;
        private readonly Font _coordFont;
        private readonly Font _statusFont;
        private readonly Dictionary<int, BindingItem> _hotkeyMap = new Dictionary<int, BindingItem>();
        private readonly Dictionary<int, BindingGroup> _groupHotkeyMap = new Dictionary<int, BindingGroup>();

        private NotifyIcon _trayIcon;
        private ToolStripMenuItem _trayToggleItem;
        private ToolStripMenuItem _trayGroupMenu;
        private Panel _headerPanel;
        private Label _statusPill;
        private Panel _toolbarPanel;
        private Button _btnAdd;
        private Button _btnEdit;
        private Button _btnDelete;
        private Button _btnTest;
        private Button _btnPause;
        private Panel _sidebarPanel;
        private Label _sidebarCountLabel;
        private ListBox _groupList;
        private Button _btnAddGroup;
        private Button _btnEditGroup;
        private Button _btnDeleteGroup;
        private Label _activeGroupBar;
        private ListView _listView;
        private Panel _bottomPanel;
        private CheckBox _chkRipple;
        private CheckBox _chkMinimizeToTray;
        private Label _coordLabel;
        private Label _footerStatus;
        private System.Windows.Forms.Timer _cursorTimer;

        private bool _paused;
        private bool _hotkeysSuspended;
        private bool _suppressItemCheck;
        private bool _suppressGroupSelect;
        private bool _isExiting;
        private bool _trayHintShown;
        private int _nextHotkeyId = 1001;
        private EventWaitHandle _wakeEvent;
        private RegisteredWaitHandle _wakeRegistration;

        public MainForm(EventWaitHandle wakeEvent)
            : this(wakeEvent, 0f)
        {
        }

        internal MainForm(EventWaitHandle wakeEvent, float forcedDpiScale)
        {
            _wakeEvent = wakeEvent;
            _configPath = ConfigStore.GetConfigPath();
            _config = LoadConfigSafe();
            _dpiScale = forcedDpiScale >= 1f ? forcedDpiScale : NativeMethods.GetDpiScale(IntPtr.Zero);

            _appIcon = IconFactory.CreateAppIcon();
            _logoBitmap = _appIcon.ToBitmap();
            _uiFont = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular);
            _uiBoldFont = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);
            _smallFont = new Font("Microsoft YaHei UI", 8.2f, FontStyle.Regular);
            _hotkeyFont = new Font("Consolas", 9f, FontStyle.Bold);
            _coordFont = new Font("Consolas", 9f, FontStyle.Regular);
            _statusFont = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold);

            BuildUi();
            SetupTray();
            RegisterWakeHandler();

            Load += OnFormLoad;
            FormClosing += OnFormClosing;
            Resize += OnFormResize;
        }

        private int S(int px)
        {
            return NativeMethods.ScalePx(px, _dpiScale);
        }

        private AppConfig LoadConfigSafe()
        {
            try
            {
                return ConfigStore.Load(_configPath);
            }
            catch (Exception)
            {
                AppConfig cfg = new AppConfig();
                cfg.EnsureValidGroups();
                return cfg;
            }
        }

        private void BuildUi()
        {
            Text = "ClickBind · 屏幕坐标快捷键工具";
            Icon = _appIcon;
            Font = _uiFont;
            BackColor = Color.FromArgb(244, 246, 250);
            ForeColor = Color.FromArgb(15, 23, 42);
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.CenterScreen;

            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            int targetW = Math.Min(S(1060), (int)(work.Width * 0.94));
            int targetH = Math.Min(S(580), (int)(work.Height * 0.92));
            MinimumSize = new Size(Math.Min(S(880), work.Width), Math.Min(S(460), work.Height));
            Size = new Size(Math.Max(MinimumSize.Width, targetW), Math.Max(MinimumSize.Height, targetH));

            // 1. Header bar
            _headerPanel = new Panel();
            _headerPanel.Dock = DockStyle.Top;
            _headerPanel.Height = S(72);
            _headerPanel.BackColor = Color.White;
            _headerPanel.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Color.FromArgb(226, 232, 240), 1f))
                {
                    e.Graphics.DrawLine(p, 0, _headerPanel.Height - 1, _headerPanel.Width, _headerPanel.Height - 1);
                }
            };

            int logoSize = S(40);
            PictureBox logoBox = new PictureBox();
            logoBox.Location = new Point(S(18), (_headerPanel.Height - logoSize) / 2);
            logoBox.Size = new Size(logoSize, logoSize);
            logoBox.SizeMode = PictureBoxSizeMode.StretchImage;
            logoBox.Image = _logoBitmap;

            Label titleLabel = new Label();
            titleLabel.Text = "ClickBind";
            titleLabel.Font = new Font("Microsoft YaHei UI", 12.5f, FontStyle.Bold);
            titleLabel.ForeColor = Color.FromArgb(15, 23, 42);
            titleLabel.AutoSize = true;
            titleLabel.Location = new Point(logoBox.Right + S(12), S(12));

            Label subLabel = new Label();
            subLabel.Text = "按分组管理全局快捷键，切换分组即可切换到对应点击位置";
            subLabel.Font = _smallFont;
            subLabel.ForeColor = Color.FromArgb(100, 116, 139);
            subLabel.AutoSize = true;
            subLabel.Location = new Point(logoBox.Right + S(13), S(42));

            _statusPill = new Label();
            _statusPill.AutoSize = false;
            _statusPill.Height = S(32);
            _statusPill.Width = S(168);
            _statusPill.TextAlign = ContentAlignment.MiddleCenter;
            _statusPill.Font = _statusFont;
            _statusPill.BackColor = Color.FromArgb(220, 252, 231);
            _statusPill.ForeColor = Color.FromArgb(22, 101, 52);

            _headerPanel.Controls.Add(logoBox);
            _headerPanel.Controls.Add(titleLabel);
            _headerPanel.Controls.Add(subLabel);
            _headerPanel.Controls.Add(_statusPill);

            // 2. Bottom bar
            _bottomPanel = new Panel();
            _bottomPanel.Dock = DockStyle.Bottom;
            _bottomPanel.Height = S(74);
            _bottomPanel.BackColor = Color.White;
            _bottomPanel.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Color.FromArgb(226, 232, 240), 1f))
                {
                    e.Graphics.DrawLine(p, 0, 0, _bottomPanel.Width, 0);
                    e.Graphics.DrawLine(p, 0, S(38), _bottomPanel.Width, S(38));
                }
            };

            _chkRipple = new CheckBox();
            _chkRipple.Text = "点击时显示波纹提示";
            _chkRipple.AutoSize = true;
            _chkRipple.Checked = _config.Settings.ShowRipple;
            _chkRipple.Location = new Point(S(18), S(9));
            _chkRipple.CheckedChanged += OnSettingChanged;

            _chkMinimizeToTray = new CheckBox();
            _chkMinimizeToTray.Text = "关闭窗口最小化到托盘";
            _chkMinimizeToTray.AutoSize = true;
            _chkMinimizeToTray.Checked = _config.Settings.MinimizeToTray;
            int rippleW = NativeMethods.MeasureTextWidth(_chkRipple.Text, _uiFont) + S(28);
            _chkMinimizeToTray.Location = new Point(_chkRipple.Left + rippleW + S(20), S(9));
            _chkMinimizeToTray.CheckedChanged += OnSettingChanged;

            _coordLabel = new Label();
            _coordLabel.Text = "当前鼠标: (0, 0)";
            _coordLabel.Font = _coordFont;
            _coordLabel.ForeColor = Color.FromArgb(71, 85, 105);
            _coordLabel.TextAlign = ContentAlignment.MiddleRight;
            _coordLabel.Height = S(26);
            _coordLabel.Width = NativeMethods.MeasureTextWidth("当前鼠标: (-3276, -3276)", _coordFont) + S(12);

            _footerStatus = new Label();
            _footerStatus.Text = "就绪 · 左侧点击或按切换热键即可切换分组，双击列表行可编辑绑定";
            _footerStatus.Font = _smallFont;
            _footerStatus.ForeColor = Color.FromArgb(100, 116, 139);
            _footerStatus.TextAlign = ContentAlignment.MiddleLeft;
            _footerStatus.AutoEllipsis = true;
            _footerStatus.Location = new Point(S(18), S(41));
            _footerStatus.Height = S(30);

            _bottomPanel.Controls.Add(_chkRipple);
            _bottomPanel.Controls.Add(_chkMinimizeToTray);
            _bottomPanel.Controls.Add(_coordLabel);
            _bottomPanel.Controls.Add(_footerStatus);

            // 3. Left group sidebar
            _sidebarPanel = new Panel();
            _sidebarPanel.Dock = DockStyle.Left;
            _sidebarPanel.Width = S(230);
            _sidebarPanel.BackColor = Color.FromArgb(248, 250, 252);
            _sidebarPanel.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Color.FromArgb(226, 232, 240), 1f))
                {
                    e.Graphics.DrawLine(p, _sidebarPanel.Width - 1, 0, _sidebarPanel.Width - 1, _sidebarPanel.Height);
                }
            };

            Panel sidebarHeader = new Panel();
            sidebarHeader.Dock = DockStyle.Top;
            sidebarHeader.Height = S(42);
            sidebarHeader.BackColor = Color.FromArgb(248, 250, 252);
            sidebarHeader.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Color.FromArgb(226, 232, 240), 1f))
                {
                    e.Graphics.DrawLine(p, S(12), sidebarHeader.Height - 1, sidebarHeader.Width - S(12), sidebarHeader.Height - 1);
                }
            };

            Label sidebarTitle = new Label();
            sidebarTitle.Text = "分组列表";
            sidebarTitle.Font = _uiBoldFont;
            sidebarTitle.ForeColor = Color.FromArgb(51, 65, 85);
            sidebarTitle.AutoSize = true;
            sidebarTitle.Location = new Point(S(14), S(11));

            _sidebarCountLabel = new Label();
            _sidebarCountLabel.Text = "1 组";
            _sidebarCountLabel.Font = _smallFont;
            _sidebarCountLabel.ForeColor = Color.FromArgb(100, 116, 139);
            _sidebarCountLabel.AutoSize = false;
            _sidebarCountLabel.TextAlign = ContentAlignment.MiddleRight;
            _sidebarCountLabel.Size = new Size(S(68), S(24));
            _sidebarCountLabel.Location = new Point(_sidebarPanel.Width - S(82), S(9));

            sidebarHeader.Controls.Add(sidebarTitle);
            sidebarHeader.Controls.Add(_sidebarCountLabel);

            Panel sidebarFooter = new Panel();
            sidebarFooter.Dock = DockStyle.Bottom;
            sidebarFooter.Height = S(86);
            sidebarFooter.BackColor = Color.FromArgb(248, 250, 252);
            sidebarFooter.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Color.FromArgb(226, 232, 240), 1f))
                {
                    e.Graphics.DrawLine(p, S(12), 0, sidebarFooter.Width - S(12), 0);
                }
            };

            int sbPad = S(12);
            int sbInnerW = _sidebarPanel.Width - sbPad * 2 - 1;
            int sbBtnH = S(32);

            _btnAddGroup = MakeSecondaryButton("+ 新建分组", sbPad, S(10), sbInnerW, sbBtnH);
            _btnAddGroup.BackColor = Color.FromArgb(239, 246, 255);
            _btnAddGroup.ForeColor = Color.FromArgb(29, 78, 216);
            _btnAddGroup.FlatAppearance.BorderColor = Color.FromArgb(147, 197, 253);
            _btnAddGroup.Click += OnAddGroupClick;

            int halfW = (sbInnerW - S(8)) / 2;
            _btnEditGroup = MakeSecondaryButton("编辑组", sbPad, S(48), halfW, S(28));
            _btnEditGroup.Click += OnEditGroupClick;

            _btnDeleteGroup = MakeSecondaryButton("删除组", sbPad + halfW + S(8), S(48), sbInnerW - halfW - S(8), S(28));
            _btnDeleteGroup.Click += OnDeleteGroupClick;

            sidebarFooter.Controls.Add(_btnAddGroup);
            sidebarFooter.Controls.Add(_btnEditGroup);
            sidebarFooter.Controls.Add(_btnDeleteGroup);

            _groupList = new ListBox();
            _groupList.Dock = DockStyle.Fill;
            _groupList.BorderStyle = BorderStyle.None;
            _groupList.BackColor = Color.FromArgb(248, 250, 252);
            _groupList.DrawMode = DrawMode.OwnerDrawFixed;
            _groupList.ItemHeight = S(56);
            _groupList.IntegralHeight = false;
            _groupList.DrawItem += OnDrawGroupItem;
            _groupList.SelectedIndexChanged += OnGroupSelectedIndexChanged;
            _groupList.DoubleClick += OnEditGroupClick;
            EnableDoubleBuffering(_groupList);

            _sidebarPanel.Controls.Add(_groupList);
            _sidebarPanel.Controls.Add(sidebarHeader);
            _sidebarPanel.Controls.Add(sidebarFooter);

            // 4. Right main content area
            Panel rightArea = new Panel();
            rightArea.Dock = DockStyle.Fill;
            rightArea.BackColor = Color.FromArgb(244, 246, 250);

            _toolbarPanel = new Panel();
            _toolbarPanel.Dock = DockStyle.Top;
            _toolbarPanel.Height = S(56);
            _toolbarPanel.BackColor = Color.FromArgb(244, 246, 250);

            int btnY = S(11);
            int btnH = S(34);
            int btnGap = S(8);
            int curX = S(18);

            int wAdd = Math.Max(S(112), NativeMethods.MeasureTextWidth("+ 新增绑定", _uiBoldFont) + S(26));
            _btnAdd = MakePrimaryButton("+ 新增绑定", curX, btnY, wAdd, btnH);
            _btnAdd.Click += OnAddClick;
            curX = _btnAdd.Right + btnGap;

            int wEdit = Math.Max(S(70), NativeMethods.MeasureTextWidth("编辑", _uiFont) + S(26));
            _btnEdit = MakeSecondaryButton("编辑", curX, btnY, wEdit, btnH);
            _btnEdit.Click += OnEditClick;
            curX = _btnEdit.Right + btnGap;

            int wDel = Math.Max(S(70), NativeMethods.MeasureTextWidth("删除", _uiFont) + S(26));
            _btnDelete = MakeSecondaryButton("删除", curX, btnY, wDel, btnH);
            _btnDelete.Click += OnDeleteClick;
            curX = _btnDelete.Right + btnGap;

            int wTest = Math.Max(S(94), NativeMethods.MeasureTextWidth("测试点击", _uiFont) + S(26));
            _btnTest = MakeSecondaryButton("测试点击", curX, btnY, wTest, btnH);
            _btnTest.Click += OnTestClick;

            int wPause = Math.Max(S(102), NativeMethods.MeasureTextWidth("暂停全部", _uiFont) + S(28));
            _btnPause = MakeSecondaryButton("暂停全部", S(500), btnY, wPause, btnH);
            _btnPause.Click += OnTogglePauseClick;

            _toolbarPanel.Controls.AddRange(new Control[] { _btnAdd, _btnEdit, _btnDelete, _btnTest, _btnPause });

            // Active group context strip
            Panel groupInfoHost = new Panel();
            groupInfoHost.Dock = DockStyle.Top;
            groupInfoHost.Height = S(36);
            groupInfoHost.Padding = new Padding(S(18), 0, S(18), S(8));
            groupInfoHost.BackColor = Color.FromArgb(244, 246, 250);

            _activeGroupBar = new Label();
            _activeGroupBar.Dock = DockStyle.Fill;
            _activeGroupBar.BackColor = Color.FromArgb(238, 242, 247);
            _activeGroupBar.ForeColor = Color.FromArgb(51, 65, 85);
            _activeGroupBar.Font = _smallFont;
            _activeGroupBar.TextAlign = ContentAlignment.MiddleLeft;
            _activeGroupBar.AutoEllipsis = true;
            _activeGroupBar.Padding = new Padding(S(10), 0, S(10), 0);
            _activeGroupBar.Text = "当前分组：默认分组";
            groupInfoHost.Controls.Add(_activeGroupBar);

            // ListView container
            Panel listHost = new Panel();
            listHost.Dock = DockStyle.Fill;
            listHost.Padding = new Padding(S(18), 0, S(18), S(16));
            listHost.BackColor = Color.FromArgb(244, 246, 250);

            _listView = new ListView();
            _listView.Dock = DockStyle.Fill;
            _listView.View = View.Details;
            _listView.FullRowSelect = true;
            _listView.GridLines = true;
            _listView.CheckBoxes = true;
            _listView.MultiSelect = false;
            _listView.HideSelection = false;
            _listView.ShowItemToolTips = true;
            _listView.BorderStyle = BorderStyle.FixedSingle;
            _listView.BackColor = Color.White;
            _listView.Font = _uiFont;
            EnableDoubleBuffering(_listView);

            int colEnableW = Math.Max(S(54), NativeMethods.MeasureTextWidth("启用", _uiFont) + S(22));
            int colHotkeyW = Math.Max(S(138), NativeMethods.MeasureTextWidth("Ctrl + Shift + 9", _hotkeyFont) + S(18));
            int colCoordSample = Math.Max(
                NativeMethods.MeasureTextWidth("(-1920, -1080)", _coordFont),
                NativeMethods.MeasureTextWidth("循环10点 #10", _coordFont));
            int colCoordW = Math.Max(S(112), colCoordSample + S(18));
            int colActionW = Math.Max(S(86), NativeMethods.MeasureTextWidth("左键双击", _uiFont) + S(18));
            int colRestoreW = Math.Max(S(80), NativeMethods.MeasureTextWidth("恢复鼠标", _uiFont) + S(16));
            int colStatusW = Math.Max(S(84), NativeMethods.MeasureTextWidth("权限受限", _statusFont) + S(18));

            _listView.Columns.Add("启用", colEnableW, HorizontalAlignment.Center);
            _listView.Columns.Add("名称", S(140), HorizontalAlignment.Left);
            _listView.Columns.Add("快捷键", colHotkeyW, HorizontalAlignment.Center);
            _listView.Columns.Add("屏幕坐标", colCoordW, HorizontalAlignment.Center);
            _listView.Columns.Add("点击方式", colActionW, HorizontalAlignment.Center);
            _listView.Columns.Add("恢复鼠标", colRestoreW, HorizontalAlignment.Center);
            _listView.Columns.Add("状态", colStatusW, HorizontalAlignment.Center);

            _listView.SelectedIndexChanged += delegate { UpdateActionButtons(); };
            _listView.DoubleClick += OnEditClick;
            _listView.ItemChecked += OnListItemChecked;
            _listView.KeyDown += OnListKeyDown;

            listHost.Controls.Add(_listView);

            rightArea.Controls.Add(listHost);
            rightArea.Controls.Add(groupInfoHost);
            rightArea.Controls.Add(_toolbarPanel);

            // Dock order: Fill first, then Left, then Top/Bottom
            Controls.Add(rightArea);
            Controls.Add(_sidebarPanel);
            Controls.Add(_headerPanel);
            Controls.Add(_bottomPanel);

            _cursorTimer = new System.Windows.Forms.Timer();
            _cursorTimer.Interval = 90;
            _cursorTimer.Tick += OnCursorTick;

            LayoutDynamicBars();
        }

        private Button MakePrimaryButton(string text, int x, int y, int width, int height)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.Location = new Point(x, y);
            btn.Size = new Size(width, height);
            btn.FlatStyle = FlatStyle.Flat;
            btn.BackColor = Color.FromArgb(37, 99, 235);
            btn.ForeColor = Color.White;
            btn.Font = _uiBoldFont;
            btn.FlatAppearance.BorderSize = 0;
            btn.Cursor = Cursors.Hand;
            return btn;
        }

        private Button MakeSecondaryButton(string text, int x, int y, int width, int height)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.Location = new Point(x, y);
            btn.Size = new Size(width, height);
            btn.FlatStyle = FlatStyle.Flat;
            btn.BackColor = Color.White;
            btn.ForeColor = Color.FromArgb(51, 65, 85);
            btn.Font = _uiFont;
            btn.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btn.Cursor = Cursors.Hand;
            return btn;
        }

        private static void EnableDoubleBuffering(Control control)
        {
            PropertyInfo prop = typeof(Control).GetProperty(
                "DoubleBuffered",
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (prop != null)
            {
                prop.SetValue(control, true, null);
            }
        }

        private void LayoutDynamicBars()
        {
            if (_headerPanel != null && _statusPill != null)
            {
                int pillW = Math.Max(S(156), NativeMethods.MeasureTextWidth(_statusPill.Text, _statusFont) + S(32));
                _statusPill.Width = pillW;
                _statusPill.Location = new Point(
                    _headerPanel.ClientSize.Width - pillW - S(18),
                    (_headerPanel.ClientSize.Height - _statusPill.Height) / 2);
            }

            if (_toolbarPanel != null && _btnPause != null)
            {
                _btnPause.Location = new Point(
                    _toolbarPanel.ClientSize.Width - _btnPause.Width - S(18),
                    S(11));
            }

            if (_bottomPanel != null && _coordLabel != null && _footerStatus != null)
            {
                _coordLabel.Location = new Point(
                    _bottomPanel.ClientSize.Width - _coordLabel.Width - S(18),
                    S(6));
                _footerStatus.Width = Math.Max(S(120), _bottomPanel.ClientSize.Width - S(36));
            }

            ResizeNameColumn();
        }

        private void SetupTray()
        {
            ContextMenuStrip menu = new ContextMenuStrip();

            ToolStripMenuItem showItem = new ToolStripMenuItem("显示主窗口");
            showItem.Click += delegate { RestoreFromTray(); };

            _trayGroupMenu = new ToolStripMenuItem("切换分组");

            _trayToggleItem = new ToolStripMenuItem("暂停全部热键");
            _trayToggleItem.Click += OnTogglePauseClick;

            ToolStripMenuItem exitItem = new ToolStripMenuItem("退出 ClickBind");
            exitItem.Click += delegate
            {
                _isExiting = true;
                Close();
            };

            menu.Items.Add(showItem);
            menu.Items.Add(_trayGroupMenu);
            menu.Items.Add(_trayToggleItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(exitItem);

            _trayIcon = new NotifyIcon();
            _trayIcon.Icon = _appIcon;
            _trayIcon.Text = "ClickBind · 屏幕坐标快捷键工具";
            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.Visible = true;
            _trayIcon.DoubleClick += delegate { RestoreFromTray(); };
        }

        private void RebuildTrayGroupMenu()
        {
            if (_trayGroupMenu == null)
            {
                return;
            }
            _trayGroupMenu.DropDownItems.Clear();
            string activeId = _config.ActiveGroupId;

            for (int i = 0; i < _config.Groups.Count; i++)
            {
                BindingGroup group = _config.Groups[i];
                string label = group.Name;
                if (group.HasSwitchHotkey)
                {
                    label = label + " (" + group.SwitchHotkeyText + ")";
                }
                ToolStripMenuItem item = new ToolStripMenuItem(label);
                item.Checked = (group.Id == activeId);
                string capturedId = group.Id;
                item.Click += delegate
                {
                    SwitchToGroup(capturedId, false);
                };
                _trayGroupMenu.DropDownItems.Add(item);
            }
        }

        private void RegisterWakeHandler()
        {
            if (_wakeEvent == null)
            {
                return;
            }
            _wakeRegistration = ThreadPool.RegisterWaitForSingleObject(
                _wakeEvent,
                delegate(object state, bool timedOut)
                {
                    if (!IsDisposed && IsHandleCreated)
                    {
                        try
                        {
                            BeginInvoke(new MethodInvoker(RestoreFromTray));
                        }
                        catch
                        {
                        }
                    }
                },
                null,
                -1,
                false);
        }

        private void OnFormLoad(object sender, EventArgs e)
        {
            _config.EnsureValidGroups();
            SyncHotkeysAndViews();
            LayoutDynamicBars();
            UpdateActionButtons();
            _cursorTimer.Start();

            BindingGroup active = _config.GetActiveGroup();
            int count = _config.CountBindingsInGroup(active.Id);
            if (count == 0)
            {
                SetFooter("当前分组「" + active.Name + "」暂无绑定，点击「+ 新增绑定」开始选取屏幕位置。");
            }
            else
            {
                SetFooter("已加载 " + _config.Groups.Count.ToString() + " 个分组，当前分组「" + active.Name + "」共 " + count.ToString() + " 条绑定。");
            }
        }

        private void OnFormResize(object sender, EventArgs e)
        {
            LayoutDynamicBars();
            if (WindowState == FormWindowState.Minimized)
            {
                _cursorTimer.Stop();
            }
            else if (Visible)
            {
                _cursorTimer.Start();
            }
        }

        private void ResizeNameColumn()
        {
            if (_listView == null || _listView.Columns.Count < 7)
            {
                return;
            }
            int fixedWidth = 0;
            for (int i = 0; i < _listView.Columns.Count; i++)
            {
                if (i != 1) fixedWidth += _listView.Columns[i].Width;
            }
            int remaining = _listView.ClientSize.Width - fixedWidth - S(4);
            _listView.Columns[1].Width = Math.Max(S(100), remaining);
        }

        private void OnCursorTick(object sender, EventArgs e)
        {
            if (!Visible || WindowState == FormWindowState.Minimized)
            {
                return;
            }
            NativeMethods.POINT pt;
            if (NativeMethods.GetCursorPos(out pt))
            {
                _coordLabel.Text = string.Format("当前鼠标: ({0}, {1})", pt.X, pt.Y);
            }
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (!_isExiting && _config.Settings.MinimizeToTray && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                _cursorTimer.Stop();
                if (!_trayHintShown)
                {
                    _trayHintShown = true;
                    _trayIcon.ShowBalloonTip(1800, "ClickBind 已在后台运行", "快捷键与分组切换持续生效，双击托盘图标可恢复窗口。", ToolTipIcon.Info);
                }
                return;
            }

            _cursorTimer.Stop();
            UnregisterAllHotkeys();
            SaveConfigSafe();
        }

        private void RestoreFromTray()
        {
            Show();
            if (WindowState == FormWindowState.Minimized)
            {
                WindowState = FormWindowState.Normal;
            }
            NativeMethods.ShowWindow(Handle, NativeMethods.SW_RESTORE);
            NativeMethods.SetForegroundWindow(Handle);
            Activate();
            LayoutDynamicBars();
            _cursorTimer.Start();
        }

        private void UnregisterAllHotkeys()
        {
            if (IsHandleCreated)
            {
                foreach (int id in _hotkeyMap.Keys)
                {
                    NativeMethods.UnregisterHotKey(Handle, id);
                }
                foreach (int id in _groupHotkeyMap.Keys)
                {
                    NativeMethods.UnregisterHotKey(Handle, id);
                }
            }
            _hotkeyMap.Clear();
            _groupHotkeyMap.Clear();
        }

        private string RegisterHotkeyOrReason(uint modifiers, uint vk, out int registeredId)
        {
            registeredId = 0;
            int id = _nextHotkeyId++;
            uint flags = modifiers | NativeMethods.MOD_NOREPEAT;
            if (NativeMethods.RegisterHotKey(Handle, id, flags, vk))
            {
                registeredId = id;
                return "已注册";
            }

            int err = Marshal.GetLastWin32Error();
            if (err == 1409)
            {
                return "热键冲突";
            }
            if (err == 5)
            {
                return "权限受限";
            }
            return "注册失败";
        }

        private void SyncHotkeysAndViews()
        {
            _config.EnsureValidGroups();
            UnregisterAllHotkeys();

            int activeBindingsOk = 0;
            int errorCount = 0;

            // 1. Register global switch hotkeys for ALL groups
            for (int i = 0; i < _config.Groups.Count; i++)
            {
                BindingGroup group = _config.Groups[i];
                group.HotkeyId = 0;

                if (!group.HasSwitchHotkey)
                {
                    group.SwitchStatusText = "未设置";
                    continue;
                }
                if (_paused)
                {
                    group.SwitchStatusText = "已暂停";
                    continue;
                }
                if (_hotkeysSuspended)
                {
                    group.SwitchStatusText = "编辑中";
                    continue;
                }

                int gid;
                string status = RegisterHotkeyOrReason(group.SwitchModifiers, group.SwitchVirtualKey, out gid);
                group.SwitchStatusText = status;
                if (gid != 0)
                {
                    group.HotkeyId = gid;
                    _groupHotkeyMap[gid] = group;
                }
                else
                {
                    errorCount++;
                }
            }

            // 2. Register click bindings ONLY for the active group
            BindingGroup activeGroup = _config.GetActiveGroup();
            for (int i = 0; i < _config.Bindings.Count; i++)
            {
                BindingItem item = _config.Bindings[i];
                item.HotkeyId = 0;

                if (item.GroupId != activeGroup.Id)
                {
                    item.StatusText = item.Enabled ? "未激活" : "已禁用";
                    continue;
                }
                if (!item.Enabled)
                {
                    item.StatusText = "已禁用";
                    continue;
                }
                if (_paused)
                {
                    item.StatusText = "已暂停";
                    continue;
                }
                if (_hotkeysSuspended)
                {
                    item.StatusText = "编辑中";
                    continue;
                }
                if (item.VirtualKey == 0)
                {
                    item.StatusText = "未设置";
                    continue;
                }

                int bid;
                string status = RegisterHotkeyOrReason(item.Modifiers, item.VirtualKey, out bid);
                item.StatusText = status;
                if (bid != 0)
                {
                    item.HotkeyId = bid;
                    _hotkeyMap[bid] = item;
                    activeBindingsOk++;
                }
                else
                {
                    errorCount++;
                }
            }

            RefreshGroupList();
            RefreshBindingList(activeGroup);
            UpdateActiveGroupBar(activeGroup);
            UpdateStatusPill(activeGroup, activeBindingsOk, errorCount);
            RebuildTrayGroupMenu();
            LayoutDynamicBars();
        }

        private void RefreshGroupList()
        {
            _suppressGroupSelect = true;
            _groupList.BeginUpdate();
            try
            {
                _groupList.Items.Clear();
                int selectedIdx = 0;
                for (int i = 0; i < _config.Groups.Count; i++)
                {
                    BindingGroup g = _config.Groups[i];
                    _groupList.Items.Add(g);
                    if (g.Id == _config.ActiveGroupId)
                    {
                        selectedIdx = i;
                    }
                }
                if (_groupList.Items.Count > 0)
                {
                    _groupList.SelectedIndex = selectedIdx;
                }
                _sidebarCountLabel.Text = _config.Groups.Count.ToString() + " 组";
            }
            finally
            {
                _groupList.EndUpdate();
                _suppressGroupSelect = false;
            }
            UpdateActionButtons();
        }

        private void OnDrawGroupItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _groupList.Items.Count)
            {
                return;
            }

            BindingGroup group = _groupList.Items[e.Index] as BindingGroup;
            if (group == null)
            {
                return;
            }

            Graphics g = e.Graphics;
            Rectangle bounds = e.Bounds;
            bool isActive = (group.Id == _config.ActiveGroupId);

            Color bgColor = isActive ? Color.FromArgb(239, 246, 255) : Color.FromArgb(248, 250, 252);
            using (SolidBrush bg = new SolidBrush(bgColor))
            {
                g.FillRectangle(bg, bounds);
            }

            if (isActive)
            {
                using (SolidBrush accent = new SolidBrush(Color.FromArgb(37, 99, 235)))
                {
                    g.FillRectangle(accent, bounds.X, bounds.Y + S(6), S(4), bounds.Height - S(12));
                }
            }

            using (Pen sep = new Pen(Color.FromArgb(226, 232, 240), 1f))
            {
                g.DrawLine(sep, bounds.X + S(12), bounds.Bottom - 1, bounds.Right - S(12), bounds.Bottom - 1);
            }

            int itemCount = _config.CountBindingsInGroup(group.Id);
            string countText = itemCount.ToString() + " 项";
            int countW = NativeMethods.MeasureTextWidth(countText, _smallFont) + S(8);

            Rectangle nameRect = new Rectangle(
                bounds.X + S(14),
                bounds.Y + S(7),
                bounds.Width - S(26) - countW,
                S(22));
            Rectangle countRect = new Rectangle(
                bounds.Right - S(12) - countW,
                bounds.Y + S(8),
                countW,
                S(20));

            Color nameColor = isActive ? Color.FromArgb(30, 58, 138) : Color.FromArgb(30, 41, 59);
            TextRenderer.DrawText(
                g,
                group.Name,
                isActive ? _uiBoldFont : _uiFont,
                nameRect,
                nameColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            TextRenderer.DrawText(
                g,
                countText,
                _smallFont,
                countRect,
                Color.FromArgb(100, 116, 139),
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);

            string subText = group.HasSwitchHotkey
                ? ("热键: " + group.SwitchHotkeyText)
                : "未设切换热键";
            Color subColor = Color.FromArgb(148, 163, 184);
            if (group.HasSwitchHotkey)
            {
                if (group.SwitchStatusText == "已注册")
                {
                    subColor = Color.FromArgb(22, 163, 74);
                }
                else if (group.SwitchStatusText == "已暂停")
                {
                    subColor = Color.FromArgb(217, 119, 6);
                }
                else if (group.SwitchStatusText == "热键冲突" || group.SwitchStatusText == "权限受限" || group.SwitchStatusText == "注册失败")
                {
                    subColor = Color.FromArgb(220, 38, 38);
                    subText = group.SwitchHotkeyText + " · " + group.SwitchStatusText;
                }
                else
                {
                    subColor = Color.FromArgb(100, 116, 139);
                }
            }

            Rectangle subRect = new Rectangle(
                bounds.X + S(14),
                bounds.Y + S(29),
                bounds.Width - S(26),
                S(20));
            TextRenderer.DrawText(
                g,
                subText,
                _smallFont,
                subRect,
                subColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private void RefreshBindingList(BindingGroup activeGroup)
        {
            string selectedId = GetSelectedId();
            List<BindingItem> items = _config.GetBindingsInGroup(activeGroup.Id);

            _suppressItemCheck = true;
            _listView.BeginUpdate();
            try
            {
                _listView.Items.Clear();
                for (int i = 0; i < items.Count; i++)
                {
                    BindingItem item = items[i];
                    ListViewItem row = new ListViewItem("");
                    row.Checked = item.Enabled;
                    row.Tag = item;
                    row.ToolTipText = item.BuildCoordTooltip();
                    row.UseItemStyleForSubItems = false;

                    row.SubItems.Add(item.Name);
                    ListViewItem.ListViewSubItem hkSub = row.SubItems.Add(item.HotkeyText);
                    hkSub.Font = _hotkeyFont;
                    hkSub.ForeColor = Color.FromArgb(30, 64, 175);

                    ListViewItem.ListViewSubItem coordSub = row.SubItems.Add(item.CoordText);
                    coordSub.Font = _coordFont;
                    coordSub.ForeColor = Color.FromArgb(51, 65, 85);

                    row.SubItems.Add(item.ActionText);
                    row.SubItems.Add(item.RestoreCursor ? "是" : "否");

                    ListViewItem.ListViewSubItem statusSub = row.SubItems.Add(item.StatusText);
                    statusSub.Font = _statusFont;
                    if (item.StatusText == "已注册")
                    {
                        statusSub.ForeColor = Color.FromArgb(22, 163, 74);
                    }
                    else if (item.StatusText == "热键冲突" || item.StatusText == "权限受限" || item.StatusText == "注册失败")
                    {
                        statusSub.ForeColor = Color.FromArgb(220, 38, 38);
                    }
                    else if (item.StatusText == "已暂停")
                    {
                        statusSub.ForeColor = Color.FromArgb(217, 119, 6);
                    }
                    else
                    {
                        statusSub.ForeColor = Color.FromArgb(148, 163, 184);
                    }

                    _listView.Items.Add(row);
                    if (selectedId != null && item.Id == selectedId)
                    {
                        row.Selected = true;
                        row.Focused = true;
                    }
                }
            }
            finally
            {
                _listView.EndUpdate();
                _suppressItemCheck = false;
            }
            UpdateActionButtons();
        }

        private void UpdateActiveGroupBar(BindingGroup activeGroup)
        {
            List<BindingItem> groupItems = _config.GetBindingsInGroup(activeGroup.Id);
            int enabledCount = 0;
            for (int i = 0; i < groupItems.Count; i++)
            {
                if (groupItems[i].Enabled) enabledCount++;
            }

            string switchInfo = activeGroup.HasSwitchHotkey
                ? ("切换热键：" + activeGroup.SwitchHotkeyText + "（" + activeGroup.SwitchStatusText + "）")
                : "切换热键：未设置（点左侧「编辑组」可设置）";

            _activeGroupBar.Text = string.Format(
                "当前分组：{0}  ·  {1}/{2} 项已启用  ·  {3}",
                activeGroup.Name,
                enabledCount,
                groupItems.Count,
                switchInfo);
        }

        private void UpdateStatusPill(BindingGroup activeGroup, int activeCount, int errorCount)
        {
            if (_paused)
            {
                _statusPill.Text = "已暂停监听";
                _statusPill.BackColor = Color.FromArgb(254, 243, 199);
                _statusPill.ForeColor = Color.FromArgb(146, 64, 14);
                _btnPause.Text = "恢复全部";
                _trayToggleItem.Text = "恢复全部热键";
                _trayIcon.Text = TruncateTrayText("ClickBind (已暂停)");
            }
            else if (errorCount > 0)
            {
                _statusPill.Text = string.Format("{0} · {1} 项异常", activeGroup.Name, errorCount);
                _statusPill.BackColor = Color.FromArgb(254, 226, 226);
                _statusPill.ForeColor = Color.FromArgb(153, 27, 27);
                _btnPause.Text = "暂停全部";
                _trayToggleItem.Text = "暂停全部热键";
                _trayIcon.Text = TruncateTrayText(string.Format("ClickBind [{0}] {1}生效/{2}异常", activeGroup.Name, activeCount, errorCount));
            }
            else
            {
                _statusPill.Text = string.Format("{0} · {1} 项生效", activeGroup.Name, activeCount);
                _statusPill.BackColor = Color.FromArgb(220, 252, 231);
                _statusPill.ForeColor = Color.FromArgb(22, 101, 52);
                _btnPause.Text = "暂停全部";
                _trayToggleItem.Text = "暂停全部热键";
                _trayIcon.Text = TruncateTrayText(string.Format("ClickBind [{0}] {1} 项生效", activeGroup.Name, activeCount));
            }
        }

        private static string TruncateTrayText(string text)
        {
            return text.Length > 63 ? text.Substring(0, 60) + "..." : text;
        }

        private void UpdateActionButtons()
        {
            bool hasSelection = GetSelectedBinding() != null;
            _btnEdit.Enabled = hasSelection;
            _btnDelete.Enabled = hasSelection;
            _btnTest.Enabled = hasSelection;
            _btnDeleteGroup.Enabled = _config.Groups.Count > 1;
        }

        private BindingItem GetSelectedBinding()
        {
            if (_listView.SelectedItems.Count == 0)
            {
                return null;
            }
            return _listView.SelectedItems[0].Tag as BindingItem;
        }

        private string GetSelectedId()
        {
            BindingItem item = GetSelectedBinding();
            return item != null ? item.Id : null;
        }

        private void SelectById(string id)
        {
            for (int i = 0; i < _listView.Items.Count; i++)
            {
                BindingItem item = _listView.Items[i].Tag as BindingItem;
                if (item != null && item.Id == id)
                {
                    _listView.Items[i].Selected = true;
                    _listView.Items[i].Focused = true;
                    _listView.Items[i].EnsureVisible();
                    break;
                }
            }
        }

        private void SwitchToGroup(string groupId, bool showToast)
        {
            if (groupId == _config.ActiveGroupId)
            {
                return;
            }
            BindingGroup target = _config.GetGroupById(groupId);
            if (target == null)
            {
                return;
            }
            _config.ActiveGroupId = target.Id;
            SaveConfigSafe();
            SyncHotkeysAndViews();
            SetFooter("已切换到分组「" + target.Name + "」。");

            if (showToast && !IsDisposed && IsHandleCreated)
            {
                GroupToastForm.ShowMessage("已切换到分组：" + target.Name);
            }
        }

        private void OnGroupSelectedIndexChanged(object sender, EventArgs e)
        {
            if (_suppressGroupSelect)
            {
                return;
            }
            BindingGroup selected = _groupList.SelectedItem as BindingGroup;
            if (selected != null && selected.Id != _config.ActiveGroupId)
            {
                SwitchToGroup(selected.Id, false);
            }
        }

        private void OnAddGroupClick(object sender, EventArgs e)
        {
            OpenGroupEditor(new BindingGroup(), true);
        }

        private void OnEditGroupClick(object sender, EventArgs e)
        {
            BindingGroup active = _config.GetActiveGroup();
            if (active == null)
            {
                return;
            }
            OpenGroupEditor(active, false);
        }

        private void OpenGroupEditor(BindingGroup group, bool isNew)
        {
            _hotkeysSuspended = true;
            UnregisterAllHotkeys();

            try
            {
                using (EditGroupForm dlg = new EditGroupForm(group, _config.Groups, _config.Bindings, isNew, _dpiScale))
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                    {
                        BindingGroup result = dlg.ResultGroup;
                        if (isNew)
                        {
                            _config.Groups.Add(result);
                            _config.ActiveGroupId = result.Id;
                        }
                        else
                        {
                            int idx = _config.Groups.FindIndex(delegate(BindingGroup g) { return g.Id == result.Id; });
                            if (idx >= 0)
                            {
                                _config.Groups[idx] = result;
                            }
                        }

                        SaveConfigSafe();
                        _hotkeysSuspended = false;
                        SyncHotkeysAndViews();
                        SetFooter((isNew ? "已新建并切换到分组: " : "已更新分组: ") + result.Name);
                        return;
                    }
                }
            }
            finally
            {
                _hotkeysSuspended = false;
                SyncHotkeysAndViews();
            }
        }

        private void OnDeleteGroupClick(object sender, EventArgs e)
        {
            if (_config.Groups.Count <= 1)
            {
                MessageBox.Show(this, "至少需要保留一个分组。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            BindingGroup active = _config.GetActiveGroup();
            int bindingCount = _config.CountBindingsInGroup(active.Id);
            string msg = bindingCount > 0
                ? string.Format("分组「{0}」包含 {1} 条绑定，删除后这些绑定也会一并移除。确定删除吗？", active.Name, bindingCount)
                : string.Format("确定删除分组「{0}」吗？", active.Name);

            DialogResult ans = MessageBox.Show(this, msg, "确认删除分组", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (ans != DialogResult.Yes)
            {
                return;
            }

            _config.Bindings.RemoveAll(delegate(BindingItem b) { return b.GroupId == active.Id; });
            _config.Groups.RemoveAll(delegate(BindingGroup g) { return g.Id == active.Id; });
            _config.EnsureValidGroups();
            SaveConfigSafe();
            SyncHotkeysAndViews();
            SetFooter("已删除分组「" + active.Name + "」，当前切换到「" + _config.GetActiveGroup().Name + "」。");
        }

        private void OnAddClick(object sender, EventArgs e)
        {
            BindingItem item = new BindingItem();
            item.GroupId = _config.ActiveGroupId;
            OpenEditor(item, true);
        }

        private void OnEditClick(object sender, EventArgs e)
        {
            BindingItem selected = GetSelectedBinding();
            if (selected == null)
            {
                return;
            }
            OpenEditor(selected, false);
        }

        private void OpenEditor(BindingItem item, bool isNew)
        {
            _hotkeysSuspended = true;
            UnregisterAllHotkeys();

            try
            {
                BindingGroup active = _config.GetActiveGroup();
                int nextIdx = _config.CountBindingsInGroup(active.Id) + 1;
                using (EditBindingForm dlg = new EditBindingForm(this, item, _config.Groups, _config.Bindings, active.Id, isNew, nextIdx, _dpiScale))
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                    {
                        BindingItem result = dlg.ResultItem;
                        if (isNew)
                        {
                            _config.Bindings.Add(result);
                        }
                        else
                        {
                            int idx = _config.Bindings.FindIndex(delegate(BindingItem b) { return b.Id == result.Id; });
                            if (idx >= 0)
                            {
                                _config.Bindings[idx] = result;
                            }
                        }

                        _config.ActiveGroupId = result.GroupId;
                        SaveConfigSafe();
                        _hotkeysSuspended = false;
                        SyncHotkeysAndViews();
                        SelectById(result.Id);
                        SetFooter((isNew ? "已添加绑定: " : "已更新绑定: ") + result.Name + " (" + result.HotkeyText + ")");
                        return;
                    }
                }
            }
            finally
            {
                _hotkeysSuspended = false;
                SyncHotkeysAndViews();
            }
        }

        private void OnDeleteClick(object sender, EventArgs e)
        {
            BindingItem selected = GetSelectedBinding();
            if (selected == null)
            {
                return;
            }

            DialogResult ans = MessageBox.Show(
                this,
                "确定删除绑定「" + selected.Name + "」(" + selected.HotkeyText + ") 吗？",
                "确认删除",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (ans != DialogResult.Yes)
            {
                return;
            }

            _config.Bindings.RemoveAll(delegate(BindingItem b) { return b.Id == selected.Id; });
            SaveConfigSafe();
            SyncHotkeysAndViews();
            SetFooter("已删除绑定: " + selected.Name);
        }

        private void OnTestClick(object sender, EventArgs e)
        {
            BindingItem selected = GetSelectedBinding();
            if (selected == null)
            {
                return;
            }
            TriggerBinding(selected, false);
        }

        private void OnTogglePauseClick(object sender, EventArgs e)
        {
            _paused = !_paused;
            SyncHotkeysAndViews();
            SetFooter(_paused ? "已暂停全部全局热键与分组切换热键。" : "已恢复全部全局热键。");
        }

        private void OnListItemChecked(object sender, ItemCheckedEventArgs e)
        {
            if (_suppressItemCheck)
            {
                return;
            }
            BindingItem item = e.Item.Tag as BindingItem;
            if (item == null || item.Enabled == e.Item.Checked)
            {
                return;
            }
            item.Enabled = e.Item.Checked;
            SaveConfigSafe();
            SyncHotkeysAndViews();
            SetFooter((item.Enabled ? "已启用: " : "已禁用: ") + item.Name);
        }

        private void OnListKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Delete)
            {
                OnDeleteClick(sender, e);
            }
            else if (e.KeyCode == Keys.Enter)
            {
                OnEditClick(sender, e);
            }
            else if (e.KeyCode == Keys.Insert || (e.Control && e.KeyCode == Keys.N))
            {
                OnAddClick(sender, e);
            }
        }

        private void OnSettingChanged(object sender, EventArgs e)
        {
            _config.Settings.ShowRipple = _chkRipple.Checked;
            _config.Settings.MinimizeToTray = _chkMinimizeToTray.Checked;
            SaveConfigSafe();
        }

        private void SaveConfigSafe()
        {
            try
            {
                ConfigStore.Save(_configPath, _config);
            }
            catch (Exception ex)
            {
                SetFooter("配置保存失败: " + ex.Message);
            }
        }

        private void SetFooter(string text)
        {
            if (_footerStatus != null)
            {
                _footerStatus.Text = text;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_HOTKEY && !_paused && !_hotkeysSuspended)
            {
                int id = m.WParam.ToInt32();
                BindingGroup targetGroup;
                if (_groupHotkeyMap.TryGetValue(id, out targetGroup))
                {
                    if (targetGroup.Id != _config.ActiveGroupId)
                    {
                        SwitchToGroup(targetGroup.Id, true);
                    }
                    else
                    {
                        GroupToastForm.ShowMessage("当前已在分组：" + targetGroup.Name);
                    }
                    return;
                }

                BindingItem binding;
                if (_hotkeyMap.TryGetValue(id, out binding) && binding.Enabled)
                {
                    TriggerBinding(binding, true);
                }
                return;
            }
            base.WndProc(ref m);
        }

        private void UpdateBindingRowCoord(BindingItem binding)
        {
            for (int i = 0; i < _listView.Items.Count; i++)
            {
                ListViewItem row = _listView.Items[i];
                BindingItem item = row.Tag as BindingItem;
                if (item != null && item.Id == binding.Id)
                {
                    row.SubItems[3].Text = item.CoordText;
                    row.ToolTipText = item.BuildCoordTooltip();
                    break;
                }
            }
        }

        private void TriggerBinding(BindingItem binding, bool waitModifiers)
        {
            List<BindingPoint> pts = binding.GetEffectivePoints();
            bool isCycle = binding.IsCycleMode && pts.Count > 1;
            int stepIndex = isCycle ? ((binding.NextCycleIndex % pts.Count + pts.Count) % pts.Count) : 0;
            int totalSteps = pts.Count;
            BindingPoint targetPt = pts[stepIndex];
            int x = targetPt.X;
            int y = targetPt.Y;
            int nextIndex = (stepIndex + 1) % totalSteps;

            if (isCycle)
            {
                binding.NextCycleIndex = nextIndex;
                UpdateBindingRowCoord(binding);
            }

            ClickAction action = binding.Action;
            bool restore = binding.RestoreCursor;
            uint mods = waitModifiers ? binding.Modifiers : 0;
            bool showRipple = _config.Settings.ShowRipple;
            string name = binding.Name;
            string timeText = DateTime.Now.ToString("HH:mm:ss");
            string stepTag = isCycle ? string.Format(" [{0}/{1}]", stepIndex + 1, totalSteps) : "";
            string nextHint = isCycle ? string.Format("（下次 #{0}）", nextIndex + 1) : "";

            ThreadPool.QueueUserWorkItem(delegate
            {
                Action notifyRipple = null;
                if (showRipple && !IsDisposed && IsHandleCreated)
                {
                    notifyRipple = delegate
                    {
                        if (!IsDisposed && IsHandleCreated)
                        {
                            try
                            {
                                BeginInvoke(new MethodInvoker(delegate
                                {
                                    ClickRippleForm.ShowAt(x, y);
                                }));
                            }
                            catch
                            {
                            }
                        }
                    };
                }

                bool ok = ClickExecutor.PerformClick(x, y, action, restore, mods, notifyRipple);

                if (!IsDisposed && IsHandleCreated)
                {
                    try
                    {
                        BeginInvoke(new MethodInvoker(delegate
                        {
                            if (ok)
                            {
                                SetFooter(string.Format("[{0}] 已触发: {1}{2} {3} ({4}, {5}){6}", timeText, name, stepTag, BindingItem.GetActionLabel(action), x, y, nextHint));
                            }
                            else
                            {
                                SetFooter(string.Format("[{0}] 触发受阻: {1}{2}（目标窗口可能是管理员权限）", timeText, name, stepTag));
                            }
                        }));
                    }
                    catch
                    {
                    }
                }
            });
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_wakeRegistration != null)
                {
                    _wakeRegistration.Unregister(null);
                    _wakeRegistration = null;
                }
                if (_cursorTimer != null)
                {
                    _cursorTimer.Stop();
                    _cursorTimer.Dispose();
                }
                if (_trayIcon != null)
                {
                    _trayIcon.Visible = false;
                    _trayIcon.Dispose();
                }
                if (_logoBitmap != null) _logoBitmap.Dispose();
                if (_uiFont != null) _uiFont.Dispose();
                if (_uiBoldFont != null) _uiBoldFont.Dispose();
                if (_smallFont != null) _smallFont.Dispose();
                if (_hotkeyFont != null) _hotkeyFont.Dispose();
                if (_coordFont != null) _coordFont.Dispose();
                if (_statusFont != null) _statusFont.Dispose();
                if (_appIcon != null) _appIcon.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}

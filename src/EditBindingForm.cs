using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace ClickBind
{
    internal sealed class HotkeyCaptureBox : TextBox
    {
        private uint _modifiers;
        private uint _vk;

        public uint Modifiers
        {
            get { return _modifiers; }
        }

        public uint VirtualKey
        {
            get { return _vk; }
        }

        public event EventHandler HotkeyChanged;

        public HotkeyCaptureBox()
        {
            ReadOnly = true;
            ShortcutsEnabled = false;
            BackColor = Color.White;
            TextAlign = HorizontalAlignment.Center;
            Font = new Font("Consolas", 10f, FontStyle.Bold);
            Cursor = Cursors.Hand;
            UpdateDisplay();
        }

        public void SetHotkey(uint modifiers, uint vk)
        {
            _modifiers = modifiers;
            _vk = vk;
            UpdateDisplay();
        }

        public void ClearHotkey()
        {
            _modifiers = 0;
            _vk = 0;
            UpdateDisplay();
            RaiseChanged();
        }

        private void UpdateDisplay()
        {
            if (_vk == 0)
            {
                ForeColor = Color.FromArgb(148, 163, 184);
                Text = "点击此处按下快捷键";
            }
            else
            {
                ForeColor = Color.FromArgb(15, 23, 42);
                Text = NativeMethods.FormatHotkey(_modifiers, _vk);
            }
        }

        protected override void OnEnter(EventArgs e)
        {
            base.OnEnter(e);
            BackColor = Color.FromArgb(239, 246, 255);
            if (_vk == 0)
            {
                Text = "请按下任意按键或组合键...";
            }
        }

        protected override void OnLeave(EventArgs e)
        {
            base.OnLeave(e);
            BackColor = Color.White;
            UpdateDisplay();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys keyCode = keyData & Keys.KeyCode;
            if (keyCode == Keys.Escape && (keyData & Keys.Modifiers) == Keys.None && !NativeMethods.IsKeyDown(NativeMethods.VK_LWIN) && !NativeMethods.IsKeyDown(NativeMethods.VK_RWIN))
            {
                return base.ProcessCmdKey(ref msg, keyData);
            }

            if (NativeMethods.IsModifierKey(keyCode))
            {
                return true;
            }

            uint mods = 0;
            if ((keyData & Keys.Control) == Keys.Control || NativeMethods.IsKeyDown(NativeMethods.VK_CONTROL))
            {
                mods |= NativeMethods.MOD_CONTROL;
            }
            if ((keyData & Keys.Alt) == Keys.Alt || NativeMethods.IsKeyDown(NativeMethods.VK_MENU))
            {
                mods |= NativeMethods.MOD_ALT;
            }
            if ((keyData & Keys.Shift) == Keys.Shift || NativeMethods.IsKeyDown(NativeMethods.VK_SHIFT))
            {
                mods |= NativeMethods.MOD_SHIFT;
            }
            if (NativeMethods.IsKeyDown(NativeMethods.VK_LWIN) || NativeMethods.IsKeyDown(NativeMethods.VK_RWIN))
            {
                mods |= NativeMethods.MOD_WIN;
            }

            _modifiers = mods;
            _vk = (uint)keyCode;
            UpdateDisplay();
            RaiseChanged();
            return true;
        }

        private void RaiseChanged()
        {
            EventHandler handler = HotkeyChanged;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }
    }

    internal sealed class EditBindingForm : Form
    {
        private sealed class GroupChoice
        {
            public string Id { get; set; }
            public string Name { get; set; }

            public override string ToString()
            {
                return Name;
            }
        }

        private readonly BindingItem _workingCopy;
        private readonly List<BindingGroup> _allGroups;
        private readonly List<BindingItem> _existingBindings;
        private readonly List<BindingPoint> _cyclePoints = new List<BindingPoint>();
        private readonly bool _isNew;
        private readonly Form _mainOwner;
        private readonly float _dpiScale;

        private Panel _card;
        private ComboBox _groupCombo;
        private TextBox _nameBox;
        private RadioButton _rbSingle;
        private RadioButton _rbCycle;
        private Panel _singleCoordPanel;
        private NumericUpDown _xInput;
        private NumericUpDown _yInput;
        private Panel _cycleCoordPanel;
        private ListBox _pointsList;
        private NumericUpDown _addXInput;
        private NumericUpDown _addYInput;
        private Button _btnReplacePoint;
        private Button _btnMoveUp;
        private Button _btnMoveDown;
        private Button _btnRemovePoint;
        private Label _lblHotkey;
        private HotkeyCaptureBox _hotkeyBox;
        private Button _btnClear;
        private Label _lblTip;
        private Label _lblAction;
        private ComboBox _actionCombo;
        private CheckBox _restoreCheck;
        private CheckBox _enabledCheck;
        private Label _warningLabel;
        private Button _btnSave;
        private Button _btnCancel;

        private int _margin;
        private int _cardW;
        private int _labelX;
        private int _inputX;
        private int _inputW;
        private int _controlH;
        private int _modeContentTop;
        private bool _loadingValues;

        public BindingItem ResultItem
        {
            get { return _workingCopy; }
        }

        public EditBindingForm(
            Form mainOwner,
            BindingItem source,
            List<BindingGroup> allGroups,
            List<BindingItem> existingBindings,
            string defaultGroupId,
            bool isNew,
            int suggestedIndex,
            float dpiScale)
        {
            _mainOwner = mainOwner;
            _workingCopy = source.Clone();
            _allGroups = allGroups;
            _existingBindings = existingBindings;
            _isNew = isNew;
            _dpiScale = dpiScale < 1f ? 1f : dpiScale;

            if (string.IsNullOrEmpty(_workingCopy.GroupId))
            {
                _workingCopy.GroupId = defaultGroupId;
            }
            if (_isNew && string.IsNullOrEmpty(_workingCopy.Name))
            {
                _workingCopy.Name = "点位 " + suggestedIndex.ToString();
            }

            BuildUi();
            LoadValues();
            ValidateForm(false);
        }

        private int S(int px)
        {
            return NativeMethods.ScalePx(px, _dpiScale);
        }

        private void BuildUi()
        {
            Text = _isNew ? "新增绑定" : "编辑绑定";
            Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular);
            BackColor = Color.FromArgb(244, 246, 250);
            ForeColor = Color.FromArgb(15, 23, 42);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;

            _margin = S(18);
            _cardW = S(524);
            _labelX = S(22);
            _inputX = S(116);
            _inputW = _cardW - _inputX - S(22);
            _controlH = S(32);

            _card = new Panel();
            _card.BackColor = Color.White;
            _card.Location = new Point(_margin, _margin);
            _card.Width = _cardW;
            _card.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Color.FromArgb(226, 232, 240), 1f))
                {
                    e.Graphics.DrawRectangle(p, 0, 0, _card.Width - 1, _card.Height - 1);
                }
            };

            int rowY = S(22);
            Label lblGroup = MakeLabel("所属分组", _labelX, rowY + S(5));
            _groupCombo = new ComboBox();
            _groupCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _groupCombo.Location = new Point(_inputX, rowY);
            _groupCombo.Width = _inputW;
            for (int i = 0; i < _allGroups.Count; i++)
            {
                GroupChoice choice = new GroupChoice();
                choice.Id = _allGroups[i].Id;
                choice.Name = _allGroups[i].Name;
                _groupCombo.Items.Add(choice);
            }
            _groupCombo.SelectedIndexChanged += delegate { ValidateForm(false); };
            lblGroup.Location = new Point(_labelX, _groupCombo.Top + (_groupCombo.PreferredHeight - lblGroup.PreferredHeight) / 2);

            rowY += Math.Max(_controlH, _groupCombo.PreferredHeight) + S(14);
            Label lblName = MakeLabel("名称", _labelX, rowY + S(5));
            _nameBox = new TextBox();
            _nameBox.Location = new Point(_inputX, rowY);
            _nameBox.Width = _inputW;
            lblName.Location = new Point(_labelX, _nameBox.Top + (_nameBox.PreferredHeight - lblName.PreferredHeight) / 2);

            rowY += Math.Max(_controlH, _nameBox.PreferredHeight) + S(14);
            Label lblMode = MakeLabel("点击模式", _labelX, rowY + S(2));
            _rbSingle = new RadioButton();
            _rbSingle.Text = "单点点击";
            _rbSingle.AutoSize = true;
            _rbSingle.Location = new Point(_inputX, rowY);
            _rbSingle.CheckedChanged += OnModeChanged;

            _rbCycle = new RadioButton();
            _rbCycle.Text = "多点循环（每次按键依次点击下一点）";
            _rbCycle.AutoSize = true;
            int rbSingleW = NativeMethods.MeasureTextWidth(_rbSingle.Text, Font) + S(26);
            _rbCycle.Location = new Point(_inputX + rbSingleW + S(14), rowY);
            _rbCycle.CheckedChanged += OnModeChanged;

            int modeRowH = Math.Max(_rbSingle.PreferredSize.Height, lblMode.PreferredHeight);
            lblMode.Location = new Point(_labelX, rowY + (modeRowH - lblMode.PreferredHeight) / 2);
            _modeContentTop = rowY + modeRowH + S(14);

            // Single coordinate panel
            _singleCoordPanel = new Panel();
            _singleCoordPanel.BackColor = Color.White;
            _singleCoordPanel.Location = new Point(1, _modeContentTop);
            _singleCoordPanel.Width = _cardW - 2;

            Label lblCoord = MakeLabel("屏幕坐标", _labelX, 0);
            int pickW = Math.Max(S(102), NativeMethods.MeasureTextWidth("屏幕拾取", Font) + S(26));
            int coordGap = S(8);
            int axisLabelW = Math.Max(S(16), NativeMethods.MeasureTextWidth("X", Font) + S(4));
            int numW = (_inputW - pickW - coordGap * 3 - axisLabelW * 2) / 2;
            if (numW < S(82)) numW = S(82);

            Label lblX = MakeLabel("X", _inputX, 0);
            lblX.ForeColor = Color.FromArgb(100, 116, 139);
            _xInput = new NumericUpDown();
            _xInput.Minimum = -32768;
            _xInput.Maximum = 32767;
            _xInput.Location = new Point(_inputX + axisLabelW, S(2));
            _xInput.Width = numW;

            int yAxisX = _xInput.Right + coordGap;
            Label lblY = MakeLabel("Y", yAxisX, 0);
            lblY.ForeColor = Color.FromArgb(100, 116, 139);
            _yInput = new NumericUpDown();
            _yInput.Minimum = -32768;
            _yInput.Maximum = 32767;
            _yInput.Location = new Point(yAxisX + axisLabelW, S(2));
            _yInput.Width = numW;

            int coordH = _xInput.PreferredHeight;
            lblCoord.Location = new Point(_labelX, _xInput.Top + (coordH - lblCoord.PreferredHeight) / 2);
            lblX.Location = new Point(_inputX, _xInput.Top + (coordH - lblX.PreferredHeight) / 2);
            lblY.Location = new Point(yAxisX, _xInput.Top + (coordH - lblY.PreferredHeight) / 2);

            Button btnPick = MakeSmallButton("屏幕拾取", _inputX + _inputW - pickW, _xInput.Top - S(2), pickW, coordH + S(4), true);
            btnPick.Click += OnPickSingleClick;

            _singleCoordPanel.Height = coordH + S(4);
            _singleCoordPanel.Controls.AddRange(new Control[] { lblCoord, lblX, _xInput, lblY, _yInput, btnPick });

            // Multi-point cycle panel
            _cycleCoordPanel = new Panel();
            _cycleCoordPanel.BackColor = Color.White;
            _cycleCoordPanel.Location = new Point(1, _modeContentTop);
            _cycleCoordPanel.Width = _cardW - 2;

            Label lblPoints = MakeLabel("循环点位", _labelX, S(4));
            int sideBtnW = Math.Max(S(92), NativeMethods.MeasureTextWidth("拾取替换", Font) + S(24));
            int listW = _inputW - sideBtnW - S(10);
            int sideBtnX = _inputX + listW + S(10);
            int smallBtnH = S(30);
            int sideGap = S(6);

            _pointsList = new ListBox();
            _pointsList.Location = new Point(_inputX, 0);
            _pointsList.Size = new Size(listW, S(142));
            _pointsList.Font = new Font("Consolas", 9.5f, FontStyle.Regular);
            _pointsList.IntegralHeight = false;
            _pointsList.SelectedIndexChanged += delegate { UpdatePointButtons(); };
            _pointsList.DoubleClick += OnReplacePointClick;

            int sideY = 0;
            Button btnPickAdd = MakeSmallButton("拾取添加", sideBtnX, sideY, sideBtnW, smallBtnH, true);
            btnPickAdd.Click += OnPickAddPointClick;
            sideY += smallBtnH + sideGap;

            _btnReplacePoint = MakeSmallButton("拾取替换", sideBtnX, sideY, sideBtnW, smallBtnH, false);
            _btnReplacePoint.Click += OnReplacePointClick;
            sideY += smallBtnH + sideGap;

            int halfSideW = (sideBtnW - S(6)) / 2;
            _btnMoveUp = MakeSmallButton("上移", sideBtnX, sideY, halfSideW, smallBtnH, false);
            _btnMoveUp.Click += OnMovePointUpClick;
            _btnMoveDown = MakeSmallButton("下移", sideBtnX + halfSideW + S(6), sideY, sideBtnW - halfSideW - S(6), smallBtnH, false);
            _btnMoveDown.Click += OnMovePointDownClick;
            sideY += smallBtnH + sideGap;

            _btnRemovePoint = MakeSmallButton("删除点位", sideBtnX, sideY, sideBtnW, smallBtnH, false);
            _btnRemovePoint.Click += OnRemovePointClick;

            int addRowY = _pointsList.Bottom + S(10);
            int addBtnW = Math.Max(S(74), NativeMethods.MeasureTextWidth("添加", Font) + S(26));
            int addNumW = (listW - addBtnW - coordGap * 3 - axisLabelW * 2) / 2;
            if (addNumW < S(70)) addNumW = S(70);

            Label lblAddX = MakeLabel("X", _inputX, 0);
            lblAddX.ForeColor = Color.FromArgb(100, 116, 139);
            _addXInput = new NumericUpDown();
            _addXInput.Minimum = -32768;
            _addXInput.Maximum = 32767;
            _addXInput.Location = new Point(_inputX + axisLabelW, addRowY);
            _addXInput.Width = addNumW;

            int addYAxisX = _addXInput.Right + coordGap;
            Label lblAddY = MakeLabel("Y", addYAxisX, 0);
            lblAddY.ForeColor = Color.FromArgb(100, 116, 139);
            _addYInput = new NumericUpDown();
            _addYInput.Minimum = -32768;
            _addYInput.Maximum = 32767;
            _addYInput.Location = new Point(addYAxisX + axisLabelW, addRowY);
            _addYInput.Width = addNumW;

            int addNumH = _addXInput.PreferredHeight;
            lblAddX.Location = new Point(_inputX, _addXInput.Top + (addNumH - lblAddX.PreferredHeight) / 2);
            lblAddY.Location = new Point(addYAxisX, _addXInput.Top + (addNumH - lblAddY.PreferredHeight) / 2);

            Button btnAddManual = MakeSmallButton("添加", _inputX + listW - addBtnW, _addXInput.Top - S(2), addBtnW, addNumH + S(4), false);
            btnAddManual.Click += OnAddManualPointClick;

            Label lblCycleTip = new Label();
            lblCycleTip.Text = "按快捷键第 1 次点 #1，第 2 次点 #2……到末尾后自动回到 #1";
            lblCycleTip.ForeColor = Color.FromArgb(100, 116, 139);
            lblCycleTip.Font = new Font("Microsoft YaHei UI", 8.2f, FontStyle.Regular);
            lblCycleTip.AutoSize = false;
            lblCycleTip.Location = new Point(_inputX, btnAddManual.Bottom + S(6));
            lblCycleTip.Size = new Size(_inputW, S(24));

            _cycleCoordPanel.Height = lblCycleTip.Bottom + S(2);
            _cycleCoordPanel.Controls.AddRange(new Control[]
            {
                lblPoints, _pointsList,
                btnPickAdd, _btnReplacePoint, _btnMoveUp, _btnMoveDown, _btnRemovePoint,
                lblAddX, _addXInput, lblAddY, _addYInput, btnAddManual,
                lblCycleTip
            });

            // Shared lower fields (positioned dynamically by ApplyModeLayout)
            _lblHotkey = MakeLabel("快捷键", _labelX, 0);
            int clearW = Math.Max(S(68), NativeMethods.MeasureTextWidth("清空", Font) + S(24));
            _hotkeyBox = new HotkeyCaptureBox();
            _hotkeyBox.Width = _inputW - clearW - S(10);
            _hotkeyBox.HotkeyChanged += delegate { ValidateForm(false); };

            _btnClear = MakeSmallButton("清空", 0, 0, clearW, _hotkeyBox.PreferredHeight, false);
            _btnClear.Click += delegate { _hotkeyBox.ClearHotkey(); };

            _lblTip = new Label();
            _lblTip.Text = "不同分组可使用相同快捷键；点击录制框后直接按键即可";
            _lblTip.ForeColor = Color.FromArgb(100, 116, 139);
            _lblTip.Font = new Font("Microsoft YaHei UI", 8.2f, FontStyle.Regular);
            _lblTip.AutoSize = false;
            _lblTip.Size = new Size(_inputW, S(24));

            _lblAction = MakeLabel("点击方式", _labelX, 0);
            _actionCombo = new ComboBox();
            _actionCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _actionCombo.Width = S(186);
            _actionCombo.Items.Add(BindingItem.GetActionLabel(ClickAction.LeftClick));
            _actionCombo.Items.Add(BindingItem.GetActionLabel(ClickAction.RightClick));
            _actionCombo.Items.Add(BindingItem.GetActionLabel(ClickAction.DoubleClick));
            _actionCombo.Items.Add(BindingItem.GetActionLabel(ClickAction.MiddleClick));

            _restoreCheck = new CheckBox();
            _restoreCheck.Text = "点击后恢复鼠标原位置";
            _restoreCheck.AutoSize = true;

            _enabledCheck = new CheckBox();
            _enabledCheck.Text = "启用此绑定";
            _enabledCheck.AutoSize = true;

            _card.Controls.AddRange(new Control[]
            {
                lblGroup, _groupCombo,
                lblName, _nameBox,
                lblMode, _rbSingle, _rbCycle,
                _singleCoordPanel, _cycleCoordPanel,
                _lblHotkey, _hotkeyBox, _btnClear, _lblTip,
                _lblAction, _actionCombo,
                _restoreCheck, _enabledCheck
            });

            _warningLabel = new Label();
            _warningLabel.ForeColor = Color.FromArgb(220, 38, 38);
            _warningLabel.AutoSize = false;
            _warningLabel.Size = new Size(_cardW, S(28));
            _warningLabel.TextAlign = ContentAlignment.MiddleLeft;

            int btnW = S(96);
            int btnH = S(36);

            _btnSave = new Button();
            _btnSave.Text = "保存";
            _btnSave.Size = new Size(btnW, btnH);
            _btnSave.FlatStyle = FlatStyle.Flat;
            _btnSave.BackColor = Color.FromArgb(37, 99, 235);
            _btnSave.ForeColor = Color.White;
            _btnSave.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);
            _btnSave.FlatAppearance.BorderSize = 0;
            _btnSave.Cursor = Cursors.Hand;
            _btnSave.Click += OnSaveClick;

            _btnCancel = new Button();
            _btnCancel.Text = "取消";
            _btnCancel.DialogResult = DialogResult.Cancel;
            _btnCancel.Size = new Size(btnW, btnH);
            _btnCancel.FlatStyle = FlatStyle.Flat;
            _btnCancel.BackColor = Color.White;
            _btnCancel.ForeColor = Color.FromArgb(51, 65, 85);
            _btnCancel.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            _btnCancel.Cursor = Cursors.Hand;

            Controls.Add(_card);
            Controls.Add(_warningLabel);
            Controls.Add(_btnCancel);
            Controls.Add(_btnSave);

            AcceptButton = _btnSave;
            CancelButton = _btnCancel;
        }

        private static Label MakeLabel(string text, int x, int y)
        {
            Label lbl = new Label();
            lbl.Text = text;
            lbl.AutoSize = true;
            lbl.Location = new Point(x, y);
            lbl.ForeColor = Color.FromArgb(51, 65, 85);
            return lbl;
        }

        private Button MakeSmallButton(string text, int x, int y, int width, int height, bool accent)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.Location = new Point(x, y);
            btn.Size = new Size(width, height);
            btn.FlatStyle = FlatStyle.Flat;
            if (accent)
            {
                btn.BackColor = Color.FromArgb(239, 246, 255);
                btn.ForeColor = Color.FromArgb(29, 78, 216);
                btn.FlatAppearance.BorderColor = Color.FromArgb(147, 197, 253);
            }
            else
            {
                btn.BackColor = Color.FromArgb(248, 250, 252);
                btn.ForeColor = Color.FromArgb(71, 85, 105);
                btn.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            }
            btn.Cursor = Cursors.Hand;
            return btn;
        }

        private void ApplyModeLayout()
        {
            bool cycle = _rbCycle.Checked;
            _singleCoordPanel.Visible = !cycle;
            _cycleCoordPanel.Visible = cycle;

            int activeBottom = cycle ? _cycleCoordPanel.Bottom : _singleCoordPanel.Bottom;
            int rowY = activeBottom + S(16);

            _hotkeyBox.Location = new Point(_inputX, rowY);
            int hkH = _hotkeyBox.PreferredHeight;
            _lblHotkey.Location = new Point(_labelX, _hotkeyBox.Top + (hkH - _lblHotkey.PreferredHeight) / 2);
            _btnClear.Location = new Point(_hotkeyBox.Right + S(10), _hotkeyBox.Top);
            _btnClear.Height = hkH;

            _lblTip.Location = new Point(_inputX, _hotkeyBox.Top + hkH + S(6));

            rowY = _lblTip.Bottom + S(12);
            _actionCombo.Location = new Point(_inputX, rowY);
            _lblAction.Location = new Point(_labelX, _actionCombo.Top + (_actionCombo.PreferredHeight - _lblAction.PreferredHeight) / 2);

            rowY += Math.Max(_controlH, _actionCombo.PreferredHeight) + S(14);
            _restoreCheck.Location = new Point(_inputX, rowY);
            int restoreW = NativeMethods.MeasureTextWidth(_restoreCheck.Text, Font) + S(28);
            _enabledCheck.Location = new Point(_inputX + restoreW + S(16), rowY);

            _card.Height = rowY + S(44);
            _warningLabel.Location = new Point(_margin, _card.Bottom + S(10));

            int btnY = _warningLabel.Bottom + S(8);
            _btnSave.Location = new Point(_margin + _cardW - _btnSave.Width, btnY);
            _btnCancel.Location = new Point(_btnSave.Left - _btnCancel.Width - S(10), btnY);

            ClientSize = new Size(_cardW + _margin * 2, btnY + _btnSave.Height + _margin);
        }

        private void LoadValues()
        {
            _loadingValues = true;
            try
            {
                int selectedGroupIdx = 0;
                for (int i = 0; i < _groupCombo.Items.Count; i++)
                {
                    GroupChoice choice = _groupCombo.Items[i] as GroupChoice;
                    if (choice != null && choice.Id == _workingCopy.GroupId)
                    {
                        selectedGroupIdx = i;
                        break;
                    }
                }
                if (_groupCombo.Items.Count > 0)
                {
                    _groupCombo.SelectedIndex = selectedGroupIdx;
                }

                _nameBox.Text = _workingCopy.Name;
                _xInput.Value = Math.Max(_xInput.Minimum, Math.Min(_xInput.Maximum, _workingCopy.X));
                _yInput.Value = Math.Max(_yInput.Minimum, Math.Min(_yInput.Maximum, _workingCopy.Y));

                _cyclePoints.Clear();
                if (_workingCopy.Points != null)
                {
                    for (int i = 0; i < _workingCopy.Points.Count; i++)
                    {
                        _cyclePoints.Add(_workingCopy.Points[i].Clone());
                    }
                }
                RefreshPointsList(-1);

                _rbCycle.Checked = _workingCopy.IsCycleMode;
                _rbSingle.Checked = !_workingCopy.IsCycleMode;

                _hotkeyBox.SetHotkey(_workingCopy.Modifiers, _workingCopy.VirtualKey);
                _actionCombo.SelectedIndex = Math.Max(0, Math.Min(3, (int)_workingCopy.Action));
                _restoreCheck.Checked = _workingCopy.RestoreCursor;
                _enabledCheck.Checked = _workingCopy.Enabled;
            }
            finally
            {
                _loadingValues = false;
            }

            ApplyModeLayout();
        }

        private void OnModeChanged(object sender, EventArgs e)
        {
            if (_loadingValues)
            {
                return;
            }

            if (_rbCycle.Checked && _cyclePoints.Count == 0 && (_xInput.Value != 0 || _yInput.Value != 0))
            {
                _cyclePoints.Add(new BindingPoint((int)_xInput.Value, (int)_yInput.Value));
                RefreshPointsList(0);
            }

            ApplyModeLayout();
            ValidateForm(false);
        }

        private void RefreshPointsList(int selectIndex)
        {
            _pointsList.BeginUpdate();
            try
            {
                _pointsList.Items.Clear();
                for (int i = 0; i < _cyclePoints.Count; i++)
                {
                    BindingPoint p = _cyclePoints[i];
                    _pointsList.Items.Add(string.Format("#{0}   ({1}, {2})", i + 1, p.X, p.Y));
                }
                if (_pointsList.Items.Count > 0)
                {
                    if (selectIndex < 0 || selectIndex >= _pointsList.Items.Count)
                    {
                        selectIndex = _pointsList.Items.Count - 1;
                    }
                    _pointsList.SelectedIndex = selectIndex;
                }
            }
            finally
            {
                _pointsList.EndUpdate();
            }
            UpdatePointButtons();
        }

        private void UpdatePointButtons()
        {
            int idx = _pointsList.SelectedIndex;
            bool hasSel = idx >= 0 && idx < _cyclePoints.Count;
            _btnReplacePoint.Enabled = hasSel;
            _btnRemovePoint.Enabled = hasSel;
            _btnMoveUp.Enabled = hasSel && idx > 0;
            _btnMoveDown.Enabled = hasSel && idx < _cyclePoints.Count - 1;
        }

        private string SelectedGroupId()
        {
            GroupChoice choice = _groupCombo.SelectedItem as GroupChoice;
            return choice != null ? choice.Id : _workingCopy.GroupId;
        }

        private bool PickScreenCoordinate(out Point picked)
        {
            picked = Point.Empty;
            bool mainWasVisible = _mainOwner != null && _mainOwner.Visible;
            if (mainWasVisible)
            {
                _mainOwner.Hide();
            }
            Hide();

            System.Threading.Thread.Sleep(120);
            Application.DoEvents();

            try
            {
                using (ScreenPickerForm picker = new ScreenPickerForm())
                {
                    if (picker.ShowDialog() == DialogResult.OK && picker.Confirmed)
                    {
                        picked = picker.SelectedPoint;
                        return true;
                    }
                }
            }
            finally
            {
                if (mainWasVisible)
                {
                    _mainOwner.Show();
                }
                Show();
                Activate();
            }
            return false;
        }

        private void OnPickSingleClick(object sender, EventArgs e)
        {
            Point pt;
            if (PickScreenCoordinate(out pt))
            {
                _xInput.Value = Math.Max(_xInput.Minimum, Math.Min(_xInput.Maximum, pt.X));
                _yInput.Value = Math.Max(_yInput.Minimum, Math.Min(_yInput.Maximum, pt.Y));
            }
        }

        private void OnPickAddPointClick(object sender, EventArgs e)
        {
            Point pt;
            if (PickScreenCoordinate(out pt))
            {
                _cyclePoints.Add(new BindingPoint(pt.X, pt.Y));
                RefreshPointsList(_cyclePoints.Count - 1);
                ValidateForm(false);
            }
        }

        private void OnReplacePointClick(object sender, EventArgs e)
        {
            int idx = _pointsList.SelectedIndex;
            if (idx < 0 || idx >= _cyclePoints.Count)
            {
                return;
            }
            Point pt;
            if (PickScreenCoordinate(out pt))
            {
                _cyclePoints[idx] = new BindingPoint(pt.X, pt.Y);
                RefreshPointsList(idx);
                ValidateForm(false);
            }
        }

        private void OnAddManualPointClick(object sender, EventArgs e)
        {
            _cyclePoints.Add(new BindingPoint((int)_addXInput.Value, (int)_addYInput.Value));
            RefreshPointsList(_cyclePoints.Count - 1);
            ValidateForm(false);
        }

        private void OnMovePointUpClick(object sender, EventArgs e)
        {
            int idx = _pointsList.SelectedIndex;
            if (idx <= 0 || idx >= _cyclePoints.Count)
            {
                return;
            }
            BindingPoint tmp = _cyclePoints[idx - 1];
            _cyclePoints[idx - 1] = _cyclePoints[idx];
            _cyclePoints[idx] = tmp;
            RefreshPointsList(idx - 1);
        }

        private void OnMovePointDownClick(object sender, EventArgs e)
        {
            int idx = _pointsList.SelectedIndex;
            if (idx < 0 || idx >= _cyclePoints.Count - 1)
            {
                return;
            }
            BindingPoint tmp = _cyclePoints[idx + 1];
            _cyclePoints[idx + 1] = _cyclePoints[idx];
            _cyclePoints[idx] = tmp;
            RefreshPointsList(idx + 1);
        }

        private void OnRemovePointClick(object sender, EventArgs e)
        {
            int idx = _pointsList.SelectedIndex;
            if (idx < 0 || idx >= _cyclePoints.Count)
            {
                return;
            }
            _cyclePoints.RemoveAt(idx);
            RefreshPointsList(Math.Min(idx, _cyclePoints.Count - 1));
            ValidateForm(false);
        }

        private bool ValidateForm(bool showSubmitErrors)
        {
            if (_rbCycle.Checked && _cyclePoints.Count < 2)
            {
                _warningLabel.Text = showSubmitErrors ? "多点循环模式至少需要添加 2 个点击位置。" : "";
                return false;
            }

            uint mods = _hotkeyBox.Modifiers;
            uint vk = _hotkeyBox.VirtualKey;
            string groupId = SelectedGroupId();

            if (vk == 0)
            {
                _warningLabel.Text = showSubmitErrors ? "请先设置一个快捷键。" : "";
                return false;
            }

            for (int i = 0; i < _allGroups.Count; i++)
            {
                BindingGroup g = _allGroups[i];
                if (g.SwitchModifiers == mods && g.SwitchVirtualKey == vk)
                {
                    _warningLabel.Text = "快捷键与分组「" + g.Name + "」的切换热键冲突。";
                    return false;
                }
            }

            for (int i = 0; i < _existingBindings.Count; i++)
            {
                BindingItem other = _existingBindings[i];
                if (other.Id != _workingCopy.Id && other.GroupId == groupId && other.Modifiers == mods && other.VirtualKey == vk)
                {
                    _warningLabel.Text = "快捷键与同组内的「" + other.Name + "」重复，请换一个组合。";
                    return false;
                }
            }

            _warningLabel.Text = "";
            return true;
        }

        private void OnSaveClick(object sender, EventArgs e)
        {
            if (!ValidateForm(true))
            {
                return;
            }

            bool isCycle = _rbCycle.Checked;
            int firstX = isCycle ? _cyclePoints[0].X : (int)_xInput.Value;
            int firstY = isCycle ? _cyclePoints[0].Y : (int)_yInput.Value;

            string name = _nameBox.Text.Trim();
            if (name.Length == 0)
            {
                name = isCycle
                    ? string.Format("循环 {0} 点", _cyclePoints.Count)
                    : string.Format("点位 ({0}, {1})", firstX, firstY);
            }

            _workingCopy.GroupId = SelectedGroupId();
            _workingCopy.Name = name;
            _workingCopy.IsCycleMode = isCycle;
            _workingCopy.X = firstX;
            _workingCopy.Y = firstY;
            _workingCopy.Points = new List<BindingPoint>();
            if (isCycle)
            {
                for (int i = 0; i < _cyclePoints.Count; i++)
                {
                    _workingCopy.Points.Add(_cyclePoints[i].Clone());
                }
            }
            _workingCopy.NextCycleIndex = 0;
            _workingCopy.Modifiers = _hotkeyBox.Modifiers;
            _workingCopy.VirtualKey = _hotkeyBox.VirtualKey;
            _workingCopy.Action = (ClickAction)_actionCombo.SelectedIndex;
            _workingCopy.RestoreCursor = _restoreCheck.Checked;
            _workingCopy.Enabled = _enabledCheck.Checked;

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}

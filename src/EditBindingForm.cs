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
        private readonly bool _isNew;
        private readonly Form _mainOwner;
        private readonly float _dpiScale;

        private ComboBox _groupCombo;
        private TextBox _nameBox;
        private NumericUpDown _xInput;
        private NumericUpDown _yInput;
        private HotkeyCaptureBox _hotkeyBox;
        private ComboBox _actionCombo;
        private CheckBox _restoreCheck;
        private CheckBox _enabledCheck;
        private Label _warningLabel;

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

            int margin = S(18);
            int cardW = S(500);
            int labelX = S(22);
            int inputX = S(116);
            int inputW = cardW - inputX - S(22);
            int controlH = S(32);

            Panel card = new Panel();
            card.BackColor = Color.White;
            card.Location = new Point(margin, margin);
            card.Width = cardW;
            card.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Color.FromArgb(226, 232, 240), 1f))
                {
                    e.Graphics.DrawRectangle(p, 0, 0, card.Width - 1, card.Height - 1);
                }
            };

            int rowY = S(22);
            Label lblGroup = MakeLabel("所属分组", labelX, rowY + S(5));
            _groupCombo = new ComboBox();
            _groupCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _groupCombo.Location = new Point(inputX, rowY);
            _groupCombo.Width = inputW;
            for (int i = 0; i < _allGroups.Count; i++)
            {
                GroupChoice choice = new GroupChoice();
                choice.Id = _allGroups[i].Id;
                choice.Name = _allGroups[i].Name;
                _groupCombo.Items.Add(choice);
            }
            _groupCombo.SelectedIndexChanged += delegate { ValidateForm(false); };
            lblGroup.Location = new Point(labelX, _groupCombo.Top + (_groupCombo.PreferredHeight - lblGroup.PreferredHeight) / 2);

            rowY += Math.Max(controlH, _groupCombo.PreferredHeight) + S(16);
            Label lblName = MakeLabel("名称", labelX, rowY + S(5));
            _nameBox = new TextBox();
            _nameBox.Location = new Point(inputX, rowY);
            _nameBox.Width = inputW;
            lblName.Location = new Point(labelX, _nameBox.Top + (_nameBox.PreferredHeight - lblName.PreferredHeight) / 2);

            rowY += Math.Max(controlH, _nameBox.PreferredHeight) + S(16);
            Label lblCoord = MakeLabel("屏幕坐标", labelX, rowY + S(5));

            int pickW = Math.Max(S(102), NativeMethods.MeasureTextWidth("屏幕拾取", Font) + S(26));
            int coordGap = S(8);
            int axisLabelW = Math.Max(S(16), NativeMethods.MeasureTextWidth("X", Font) + S(4));
            int numW = (inputW - pickW - coordGap * 3 - axisLabelW * 2) / 2;
            if (numW < S(82)) numW = S(82);

            Label lblX = MakeLabel("X", inputX, rowY + S(5));
            lblX.ForeColor = Color.FromArgb(100, 116, 139);
            _xInput = new NumericUpDown();
            _xInput.Minimum = -32768;
            _xInput.Maximum = 32767;
            _xInput.Location = new Point(inputX + axisLabelW, rowY);
            _xInput.Width = numW;

            int yAxisX = _xInput.Right + coordGap;
            Label lblY = MakeLabel("Y", yAxisX, rowY + S(5));
            lblY.ForeColor = Color.FromArgb(100, 116, 139);
            _yInput = new NumericUpDown();
            _yInput.Minimum = -32768;
            _yInput.Maximum = 32767;
            _yInput.Location = new Point(yAxisX + axisLabelW, rowY);
            _yInput.Width = numW;

            int coordH = _xInput.PreferredHeight;
            lblCoord.Location = new Point(labelX, _xInput.Top + (coordH - lblCoord.PreferredHeight) / 2);
            lblX.Location = new Point(inputX, _xInput.Top + (coordH - lblX.PreferredHeight) / 2);
            lblY.Location = new Point(yAxisX, _xInput.Top + (coordH - lblY.PreferredHeight) / 2);

            Button btnPick = new Button();
            btnPick.Text = "屏幕拾取";
            btnPick.Location = new Point(inputX + inputW - pickW, _xInput.Top - S(2));
            btnPick.Size = new Size(pickW, coordH + S(4));
            btnPick.FlatStyle = FlatStyle.Flat;
            btnPick.BackColor = Color.FromArgb(239, 246, 255);
            btnPick.ForeColor = Color.FromArgb(29, 78, 216);
            btnPick.FlatAppearance.BorderColor = Color.FromArgb(147, 197, 253);
            btnPick.Cursor = Cursors.Hand;
            btnPick.Click += OnPickScreenClick;

            rowY += Math.Max(controlH, coordH) + S(18);
            Label lblHotkey = MakeLabel("快捷键", labelX, rowY + S(6));
            int clearW = Math.Max(S(68), NativeMethods.MeasureTextWidth("清空", Font) + S(24));
            _hotkeyBox = new HotkeyCaptureBox();
            _hotkeyBox.Location = new Point(inputX, rowY);
            _hotkeyBox.Width = inputW - clearW - S(10);
            _hotkeyBox.HotkeyChanged += delegate { ValidateForm(false); };

            int hkH = _hotkeyBox.PreferredHeight;
            lblHotkey.Location = new Point(labelX, _hotkeyBox.Top + (hkH - lblHotkey.PreferredHeight) / 2);

            Button btnClear = new Button();
            btnClear.Text = "清空";
            btnClear.Location = new Point(_hotkeyBox.Right + S(10), _hotkeyBox.Top);
            btnClear.Size = new Size(clearW, hkH);
            btnClear.FlatStyle = FlatStyle.Flat;
            btnClear.BackColor = Color.FromArgb(248, 250, 252);
            btnClear.ForeColor = Color.FromArgb(71, 85, 105);
            btnClear.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnClear.Cursor = Cursors.Hand;
            btnClear.Click += delegate { _hotkeyBox.ClearHotkey(); };

            Label lblTip = new Label();
            lblTip.Text = "不同分组可使用相同快捷键；点击录制框后直接按键即可";
            lblTip.ForeColor = Color.FromArgb(100, 116, 139);
            lblTip.Font = new Font("Microsoft YaHei UI", 8.2f, FontStyle.Regular);
            lblTip.AutoSize = false;
            lblTip.Location = new Point(inputX, _hotkeyBox.Top + hkH + S(6));
            lblTip.Size = new Size(inputW, S(26));

            rowY = lblTip.Bottom + S(12);
            Label lblAction = MakeLabel("点击方式", labelX, rowY + S(5));
            _actionCombo = new ComboBox();
            _actionCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _actionCombo.Location = new Point(inputX, rowY);
            _actionCombo.Width = S(186);
            _actionCombo.Items.Add(BindingItem.GetActionLabel(ClickAction.LeftClick));
            _actionCombo.Items.Add(BindingItem.GetActionLabel(ClickAction.RightClick));
            _actionCombo.Items.Add(BindingItem.GetActionLabel(ClickAction.DoubleClick));
            _actionCombo.Items.Add(BindingItem.GetActionLabel(ClickAction.MiddleClick));
            lblAction.Location = new Point(labelX, _actionCombo.Top + (_actionCombo.PreferredHeight - lblAction.PreferredHeight) / 2);

            rowY += Math.Max(controlH, _actionCombo.PreferredHeight) + S(16);
            _restoreCheck = new CheckBox();
            _restoreCheck.Text = "点击后恢复鼠标原位置";
            _restoreCheck.AutoSize = true;
            _restoreCheck.Location = new Point(inputX, rowY);

            _enabledCheck = new CheckBox();
            _enabledCheck.Text = "启用此绑定";
            _enabledCheck.AutoSize = true;
            int restoreW = NativeMethods.MeasureTextWidth(_restoreCheck.Text, Font) + S(28);
            _enabledCheck.Location = new Point(inputX + restoreW + S(16), rowY);

            card.Height = rowY + S(44);
            card.Controls.AddRange(new Control[]
            {
                lblGroup, _groupCombo,
                lblName, _nameBox,
                lblCoord, lblX, _xInput, lblY, _yInput, btnPick,
                lblHotkey, _hotkeyBox, btnClear, lblTip,
                lblAction, _actionCombo,
                _restoreCheck, _enabledCheck
            });

            _warningLabel = new Label();
            _warningLabel.ForeColor = Color.FromArgb(220, 38, 38);
            _warningLabel.AutoSize = false;
            _warningLabel.Location = new Point(margin, card.Bottom + S(10));
            _warningLabel.Size = new Size(cardW, S(28));
            _warningLabel.TextAlign = ContentAlignment.MiddleLeft;

            int btnW = S(96);
            int btnH = S(36);
            int btnY = _warningLabel.Bottom + S(8);

            Button btnSave = new Button();
            btnSave.Text = "保存";
            btnSave.Location = new Point(margin + cardW - btnW, btnY);
            btnSave.Size = new Size(btnW, btnH);
            btnSave.FlatStyle = FlatStyle.Flat;
            btnSave.BackColor = Color.FromArgb(37, 99, 235);
            btnSave.ForeColor = Color.White;
            btnSave.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Cursor = Cursors.Hand;
            btnSave.Click += OnSaveClick;

            Button btnCancel = new Button();
            btnCancel.Text = "取消";
            btnCancel.DialogResult = DialogResult.Cancel;
            btnCancel.Location = new Point(btnSave.Left - btnW - S(10), btnY);
            btnCancel.Size = new Size(btnW, btnH);
            btnCancel.FlatStyle = FlatStyle.Flat;
            btnCancel.BackColor = Color.White;
            btnCancel.ForeColor = Color.FromArgb(51, 65, 85);
            btnCancel.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnCancel.Cursor = Cursors.Hand;

            ClientSize = new Size(cardW + margin * 2, btnY + btnH + margin);

            Controls.Add(card);
            Controls.Add(_warningLabel);
            Controls.Add(btnCancel);
            Controls.Add(btnSave);

            AcceptButton = btnSave;
            CancelButton = btnCancel;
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

        private void LoadValues()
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
            _hotkeyBox.SetHotkey(_workingCopy.Modifiers, _workingCopy.VirtualKey);
            _actionCombo.SelectedIndex = Math.Max(0, Math.Min(3, (int)_workingCopy.Action));
            _restoreCheck.Checked = _workingCopy.RestoreCursor;
            _enabledCheck.Checked = _workingCopy.Enabled;
        }

        private string SelectedGroupId()
        {
            GroupChoice choice = _groupCombo.SelectedItem as GroupChoice;
            return choice != null ? choice.Id : _workingCopy.GroupId;
        }

        private void OnPickScreenClick(object sender, EventArgs e)
        {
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
                        _xInput.Value = Math.Max(_xInput.Minimum, Math.Min(_xInput.Maximum, picker.SelectedPoint.X));
                        _yInput.Value = Math.Max(_yInput.Minimum, Math.Min(_yInput.Maximum, picker.SelectedPoint.Y));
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
        }

        private bool ValidateForm(bool showMissingHotkeyError)
        {
            uint mods = _hotkeyBox.Modifiers;
            uint vk = _hotkeyBox.VirtualKey;
            string groupId = SelectedGroupId();

            if (vk == 0)
            {
                _warningLabel.Text = showMissingHotkeyError ? "请先设置一个快捷键。" : "";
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

            string name = _nameBox.Text.Trim();
            if (name.Length == 0)
            {
                name = string.Format("点位 ({0}, {1})", (int)_xInput.Value, (int)_yInput.Value);
            }

            _workingCopy.GroupId = SelectedGroupId();
            _workingCopy.Name = name;
            _workingCopy.X = (int)_xInput.Value;
            _workingCopy.Y = (int)_yInput.Value;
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

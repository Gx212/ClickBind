using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace ClickBind
{
    internal sealed class EditGroupForm : Form
    {
        private readonly BindingGroup _workingCopy;
        private readonly List<BindingGroup> _allGroups;
        private readonly List<BindingItem> _allBindings;
        private readonly bool _isNew;
        private readonly float _dpiScale;

        private TextBox _nameBox;
        private HotkeyCaptureBox _hotkeyBox;
        private Label _warningLabel;

        public BindingGroup ResultGroup
        {
            get { return _workingCopy; }
        }

        public EditGroupForm(BindingGroup source, List<BindingGroup> allGroups, List<BindingItem> allBindings, bool isNew, float dpiScale)
        {
            _workingCopy = source.Clone();
            _allGroups = allGroups;
            _allBindings = allBindings;
            _isNew = isNew;
            _dpiScale = dpiScale < 1f ? 1f : dpiScale;

            if (_isNew && string.IsNullOrEmpty(_workingCopy.Name))
            {
                _workingCopy.Name = "分组 " + (allGroups.Count + 1).ToString();
            }

            BuildUi();
            _nameBox.Text = _workingCopy.Name;
            _hotkeyBox.SetHotkey(_workingCopy.SwitchModifiers, _workingCopy.SwitchVirtualKey);
            ValidateForm(false);
        }

        private int S(int px)
        {
            return NativeMethods.ScalePx(px, _dpiScale);
        }

        private void BuildUi()
        {
            Text = _isNew ? "新建分组" : "编辑分组";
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
            int cardW = S(460);
            int labelX = S(22);
            int inputX = S(124);
            int inputW = cardW - inputX - S(22);
            int clearW = S(68);
            int fieldH = S(32);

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

            int rowY = S(24);
            Label lblName = new Label();
            lblName.Text = "分组名称";
            lblName.AutoSize = true;
            lblName.ForeColor = Color.FromArgb(51, 65, 85);
            lblName.Location = new Point(labelX, rowY + S(5));

            _nameBox = new TextBox();
            _nameBox.Location = new Point(inputX, rowY);
            _nameBox.Width = inputW;
            _nameBox.TextChanged += delegate { ValidateForm(false); };
            lblName.Location = new Point(labelX, _nameBox.Top + (_nameBox.PreferredHeight - lblName.PreferredHeight) / 2);

            rowY += Math.Max(fieldH, _nameBox.PreferredHeight) + S(20);
            Label lblHotkey = new Label();
            lblHotkey.Text = "切换快捷键";
            lblHotkey.AutoSize = true;
            lblHotkey.ForeColor = Color.FromArgb(51, 65, 85);
            lblHotkey.Location = new Point(labelX, rowY + S(6));

            _hotkeyBox = new HotkeyCaptureBox();
            _hotkeyBox.Location = new Point(inputX, rowY);
            _hotkeyBox.Width = inputW - clearW - S(10);
            _hotkeyBox.HotkeyChanged += delegate { ValidateForm(false); };

            int hkH = _hotkeyBox.PreferredHeight;
            lblHotkey.Location = new Point(labelX, _hotkeyBox.Top + (hkH - lblHotkey.PreferredHeight) / 2);

            Button btnClear = new Button();
            btnClear.Text = "清空";
            btnClear.Location = new Point(inputX + _hotkeyBox.Width + S(10), _hotkeyBox.Top);
            btnClear.Size = new Size(clearW, hkH);
            btnClear.FlatStyle = FlatStyle.Flat;
            btnClear.BackColor = Color.FromArgb(248, 250, 252);
            btnClear.ForeColor = Color.FromArgb(71, 85, 105);
            btnClear.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnClear.Cursor = Cursors.Hand;
            btnClear.Click += delegate { _hotkeyBox.ClearHotkey(); };

            Label lblTip = new Label();
            lblTip.Text = "可选：按下该快捷键可在任意软件中直接切换到此分组";
            lblTip.ForeColor = Color.FromArgb(100, 116, 139);
            lblTip.Font = new Font("Microsoft YaHei UI", 8.2f, FontStyle.Regular);
            lblTip.AutoSize = false;
            lblTip.Location = new Point(inputX, _hotkeyBox.Top + hkH + S(8));
            lblTip.Size = new Size(inputW, S(36));

            card.Height = lblTip.Bottom + S(18);
            card.Controls.AddRange(new Control[]
            {
                lblName, _nameBox,
                lblHotkey, _hotkeyBox, btnClear, lblTip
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

        private bool ValidateForm(bool showEmptyName)
        {
            string name = _nameBox.Text.Trim();
            if (name.Length == 0)
            {
                _warningLabel.Text = showEmptyName ? "请输入分组名称。" : "";
                return false;
            }

            uint mods = _hotkeyBox.Modifiers;
            uint vk = _hotkeyBox.VirtualKey;
            if (vk != 0)
            {
                for (int i = 0; i < _allGroups.Count; i++)
                {
                    BindingGroup g = _allGroups[i];
                    if (g.Id != _workingCopy.Id && g.SwitchModifiers == mods && g.SwitchVirtualKey == vk)
                    {
                        _warningLabel.Text = "切换热键与分组「" + g.Name + "」重复。";
                        return false;
                    }
                }

                for (int i = 0; i < _allBindings.Count; i++)
                {
                    BindingItem b = _allBindings[i];
                    if (b.Modifiers == mods && b.VirtualKey == vk)
                    {
                        _warningLabel.Text = "该热键已被绑定项「" + b.Name + "」使用，请换一个。";
                        return false;
                    }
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

            _workingCopy.Name = _nameBox.Text.Trim();
            _workingCopy.SwitchModifiers = _hotkeyBox.Modifiers;
            _workingCopy.SwitchVirtualKey = _hotkeyBox.VirtualKey;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}

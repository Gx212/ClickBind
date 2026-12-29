using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace ClickBind
{
    internal sealed class ScreenPickerForm : Form
    {
        private readonly Rectangle _virtualBounds;
        private readonly Bitmap _snapshot;
        private readonly float _dpiScale;
        private Point _currentLocal;
        private bool _hasResult;
        private Point _selectedScreenPoint;

        public Point SelectedPoint
        {
            get { return _selectedScreenPoint; }
        }

        public bool Confirmed
        {
            get { return _hasResult; }
        }

        public ScreenPickerForm()
        {
            _dpiScale = NativeMethods.GetDpiScale(IntPtr.Zero);
            _virtualBounds = SystemInformation.VirtualScreen;
            _snapshot = new Bitmap(_virtualBounds.Width, _virtualBounds.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(_snapshot))
            {
                g.CopyFromScreen(_virtualBounds.Left, _virtualBounds.Top, 0, 0, _virtualBounds.Size, CopyPixelOperation.SourceCopy);
            }

            NativeMethods.POINT pt;
            if (NativeMethods.GetCursorPos(out pt))
            {
                _currentLocal = ClampLocal(new Point(pt.X - _virtualBounds.Left, pt.Y - _virtualBounds.Top));
            }
            else
            {
                _currentLocal = new Point(_virtualBounds.Width / 2, _virtualBounds.Height / 2);
            }

            Text = "屏幕坐标拾取";
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = _virtualBounds;
            TopMost = true;
            ShowInTaskbar = false;
            KeyPreview = true;
            DoubleBuffered = true;
            Cursor = Cursors.Cross;
        }

        private int S(int px)
        {
            return NativeMethods.ScalePx(px, _dpiScale);
        }

        private Point ClampLocal(Point p)
        {
            int x = Math.Max(0, Math.Min(_virtualBounds.Width - 1, p.X));
            int y = Math.Max(0, Math.Min(_virtualBounds.Height - 1, p.Y));
            return new Point(x, y);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Point next = ClampLocal(e.Location);
            if (next != _currentLocal)
            {
                _currentLocal = next;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Right)
            {
                _hasResult = false;
                DialogResult = DialogResult.Cancel;
                Close();
                return;
            }

            if (e.Button == MouseButtons.Left)
            {
                Point local = ClampLocal(e.Location);
                _selectedScreenPoint = new Point(local.X + _virtualBounds.Left, local.Y + _virtualBounds.Top);
                _hasResult = true;
                DialogResult = DialogResult.OK;
                Close();
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys keyCode = keyData & Keys.KeyCode;
            int step = (keyData & Keys.Shift) == Keys.Shift ? 10 : 1;

            if (keyCode == Keys.Escape)
            {
                _hasResult = false;
                DialogResult = DialogResult.Cancel;
                Close();
                return true;
            }
            if (keyCode == Keys.Enter || keyCode == Keys.Space)
            {
                _selectedScreenPoint = new Point(_currentLocal.X + _virtualBounds.Left, _currentLocal.Y + _virtualBounds.Top);
                _hasResult = true;
                DialogResult = DialogResult.OK;
                Close();
                return true;
            }

            int dx = 0;
            int dy = 0;
            if (keyCode == Keys.Left) dx = -step;
            else if (keyCode == Keys.Right) dx = step;
            else if (keyCode == Keys.Up) dy = -step;
            else if (keyCode == Keys.Down) dy = step;

            if (dx != 0 || dy != 0)
            {
                _currentLocal = ClampLocal(new Point(_currentLocal.X + dx, _currentLocal.Y + dy));
                NativeMethods.SetCursorPos(_currentLocal.X + _virtualBounds.Left, _currentLocal.Y + _virtualBounds.Top);
                Invalidate();
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.DrawImageUnscaled(_snapshot, 0, 0);

            using (SolidBrush tint = new SolidBrush(Color.FromArgb(46, 15, 23, 42)))
            {
                g.FillRectangle(tint, 0, 0, Width, Height);
            }

            int cx = _currentLocal.X;
            int cy = _currentLocal.Y;
            int screenX = cx + _virtualBounds.Left;
            int screenY = cy + _virtualBounds.Top;

            using (Pen outerLine = new Pen(Color.FromArgb(140, 15, 23, 42), Math.Max(2f, 2f * _dpiScale)))
            using (Pen innerLine = new Pen(Color.FromArgb(230, 56, 189, 248), 1f))
            {
                g.DrawLine(outerLine, cx, 0, cx, Height);
                g.DrawLine(outerLine, 0, cy, Width, cy);
                g.DrawLine(innerLine, cx, 0, cx, Height);
                g.DrawLine(innerLine, 0, cy, Width, cy);
            }

            DrawLoupe(g, cx, cy, screenX, screenY);
            DrawTopHintBanner(g, cx, cy);
        }

        private void DrawTopHintBanner(Graphics g, int cx, int cy)
        {
            Screen activeScreen = Screen.FromPoint(new Point(cx + _virtualBounds.Left, cy + _virtualBounds.Top));
            Rectangle localWork = new Rectangle(
                activeScreen.Bounds.Left - _virtualBounds.Left,
                activeScreen.Bounds.Top - _virtualBounds.Top,
                activeScreen.Bounds.Width,
                activeScreen.Bounds.Height);

            string hint = "单击左键选取位置  ·  方向键微调 1px (Shift 10px)  ·  Enter 确认  ·  右键 / Esc 取消";
            using (Font font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular))
            {
                Size measured = TextRenderer.MeasureText(
                    hint,
                    font,
                    new Size(localWork.Width - S(40), int.MaxValue),
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                int padX = S(18);
                int padY = S(9);
                int w = Math.Min(localWork.Width - S(24), measured.Width + padX * 2);
                int h = measured.Height + padY * 2;
                int x = localWork.Left + (localWork.Width - w) / 2;
                int y = localWork.Top + S(18);
                if (cy < y + h + S(20) && cx > x - S(20) && cx < x + w + S(20))
                {
                    y = localWork.Bottom - h - S(24);
                }

                Rectangle box = new Rectangle(x, y, w, h);
                using (GraphicsPath path = IconFactory.RoundedRect(box, S(8)))
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(232, 15, 23, 42)))
                using (Pen border = new Pen(Color.FromArgb(110, 148, 163, 184), 1f))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.FillPath(bg, path);
                    g.DrawPath(border, path);
                    TextRenderer.DrawText(
                        g,
                        hint,
                        font,
                        box,
                        Color.FromArgb(241, 245, 249),
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                }
            }
        }

        private void DrawLoupe(Graphics g, int cx, int cy, int screenX, int screenY)
        {
            const int sampleRadius = 8;
            const int sampleSize = sampleRadius * 2 + 1;
            int zoom = Math.Max(6, (int)Math.Round(8 * _dpiScale));
            int loupeSize = sampleSize * zoom;
            int panelPad = S(8);
            int swatchSize = S(13);

            Color pixelColor = _snapshot.GetPixel(cx, cy);
            string coordStr = string.Format("X: {0}   Y: {1}", screenX, screenY);
            string hexStr = string.Format("#{0:X2}{1:X2}{2:X2}", pixelColor.R, pixelColor.G, pixelColor.B);

            using (Font coordFont = new Font("Consolas", 9.5f, FontStyle.Bold))
            using (Font hexFont = new Font("Consolas", 8.5f, FontStyle.Regular))
            {
                Size coordSize = TextRenderer.MeasureText(coordStr, coordFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine);
                Size hexSize = TextRenderer.MeasureText(hexStr, hexFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine);
                int rowGap = S(4);
                int infoTopGap = S(7);
                int infoHeight = infoTopGap + coordSize.Height + rowGap + Math.Max(swatchSize, hexSize.Height) + S(2);
                int minPanelInner = Math.Max(loupeSize, Math.Max(coordSize.Width, swatchSize + S(6) + hexSize.Width));
                int panelW = minPanelInner + panelPad * 2;
                int panelH = loupeSize + infoHeight + panelPad * 2;

                Screen activeScreen = Screen.FromPoint(new Point(screenX, screenY));
                int localRight = activeScreen.Bounds.Right - _virtualBounds.Left;
                int localBottom = activeScreen.Bounds.Bottom - _virtualBounds.Top;
                int localLeft = activeScreen.Bounds.Left - _virtualBounds.Left;
                int localTop = activeScreen.Bounds.Top - _virtualBounds.Top;

                int offset = S(22);
                int px = cx + offset;
                int py = cy + offset;
                if (px + panelW > localRight - S(10)) px = cx - panelW - offset;
                if (py + panelH > localBottom - S(10)) py = cy - panelH - offset;
                if (px < localLeft + S(6)) px = localLeft + S(6);
                if (py < localTop + S(6)) py = localTop + S(6);

                Rectangle panelRect = new Rectangle(px, py, panelW, panelH);
                int loupeX = px + (panelW - loupeSize) / 2;
                Rectangle loupeRect = new Rectangle(loupeX, py + panelPad, loupeSize, loupeSize);

                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath panelPath = IconFactory.RoundedRect(panelRect, S(8)))
                using (SolidBrush panelBg = new SolidBrush(Color.FromArgb(242, 15, 23, 42)))
                using (Pen panelBorder = new Pen(Color.FromArgb(140, 56, 189, 248), 1.2f))
                {
                    g.FillPath(panelBg, panelPath);
                    g.DrawPath(panelBorder, panelPath);
                }

                GraphicsState saved = g.Save();
                g.SetClip(loupeRect);
                g.FillRectangle(Brushes.Black, loupeRect);
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;

                int srcX = cx - sampleRadius;
                int srcY = cy - sampleRadius;
                int srcLeft = Math.Max(0, srcX);
                int srcTop = Math.Max(0, srcY);
                int srcRight = Math.Min(_snapshot.Width, srcX + sampleSize);
                int srcBottom = Math.Min(_snapshot.Height, srcY + sampleSize);

                if (srcRight > srcLeft && srcBottom > srcTop)
                {
                    Rectangle srcRect = new Rectangle(srcLeft, srcTop, srcRight - srcLeft, srcBottom - srcTop);
                    Rectangle dstRect = new Rectangle(
                        loupeRect.X + (srcLeft - srcX) * zoom,
                        loupeRect.Y + (srcTop - srcY) * zoom,
                        srcRect.Width * zoom,
                        srcRect.Height * zoom);
                    g.DrawImage(_snapshot, dstRect, srcRect, GraphicsUnit.Pixel);
                }

                Rectangle centerPixel = new Rectangle(
                    loupeRect.X + sampleRadius * zoom,
                    loupeRect.Y + sampleRadius * zoom,
                    zoom,
                    zoom);
                using (Pen reticleOuter = new Pen(Color.White, 2f))
                using (Pen reticleInner = new Pen(Color.FromArgb(239, 68, 68), 1f))
                {
                    g.DrawRectangle(reticleOuter, centerPixel);
                    g.DrawRectangle(reticleInner, centerPixel);
                }
                g.Restore(saved);

                using (Pen loupeBorder = new Pen(Color.FromArgb(120, 148, 163, 184), 1f))
                {
                    g.DrawRectangle(loupeBorder, loupeRect);
                }

                int textX = px + panelPad;
                int textY = loupeRect.Bottom + infoTopGap;
                Rectangle coordRect = new Rectangle(textX, textY, panelW - panelPad * 2, coordSize.Height);
                TextRenderer.DrawText(g, coordStr, coordFont, coordRect, Color.White, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);

                int row2Y = textY + coordSize.Height + rowGap;
                int row2H = Math.Max(swatchSize, hexSize.Height);
                int swatchY = row2Y + (row2H - swatchSize) / 2;
                using (SolidBrush swatch = new SolidBrush(pixelColor))
                {
                    g.FillRectangle(swatch, textX, swatchY, swatchSize, swatchSize);
                    g.DrawRectangle(Pens.White, textX, swatchY, swatchSize, swatchSize);
                }
                Rectangle hexRect = new Rectangle(textX + swatchSize + S(6), row2Y, panelW - panelPad * 2 - swatchSize - S(6), row2H);
                TextRenderer.DrawText(g, hexStr, hexFont, hexRect, Color.FromArgb(203, 213, 225), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _snapshot != null)
            {
                _snapshot.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal static class LayeredWindowHelper
    {
        public static void ApplyBitmap(IntPtr handle, int left, int top, Bitmap bitmap)
        {
            IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
            IntPtr memDc = NativeMethods.CreateCompatibleDC(screenDc);
            IntPtr hBitmap = IntPtr.Zero;
            IntPtr oldBitmap = IntPtr.Zero;

            try
            {
                hBitmap = bitmap.GetHbitmap(Color.FromArgb(0));
                oldBitmap = NativeMethods.SelectObject(memDc, hBitmap);

                NativeMethods.SIZE size = new NativeMethods.SIZE(bitmap.Width, bitmap.Height);
                NativeMethods.POINT sourcePoint = new NativeMethods.POINT(0, 0);
                NativeMethods.POINT topPos = new NativeMethods.POINT(left, top);
                NativeMethods.BLENDFUNCTION blend = new NativeMethods.BLENDFUNCTION();
                blend.BlendOp = NativeMethods.AC_SRC_OVER;
                blend.BlendFlags = 0;
                blend.SourceConstantAlpha = 255;
                blend.AlphaFormat = NativeMethods.AC_SRC_ALPHA;

                NativeMethods.UpdateLayeredWindow(
                    handle,
                    screenDc,
                    ref topPos,
                    ref size,
                    memDc,
                    ref sourcePoint,
                    0,
                    ref blend,
                    NativeMethods.ULW_ALPHA);
            }
            finally
            {
                NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
                if (hBitmap != IntPtr.Zero)
                {
                    NativeMethods.SelectObject(memDc, oldBitmap);
                    NativeMethods.DeleteObject(hBitmap);
                }
                NativeMethods.DeleteDC(memDc);
            }
        }
    }

    internal sealed class ClickRippleForm : Form
    {
        private const int TotalFrames = 14;
        private readonly int _canvasSize;
        private readonly float _dpiScale;
        private readonly Point _center;
        private readonly System.Windows.Forms.Timer _timer;
        private int _frame;

        public ClickRippleForm(int centerX, int centerY)
        {
            _dpiScale = NativeMethods.GetDpiScale(IntPtr.Zero);
            _canvasSize = NativeMethods.ScalePx(96, _dpiScale);
            _center = new Point(centerX, centerY);
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            Size = new Size(_canvasSize, _canvasSize);
            Location = new Point(_center.X - _canvasSize / 2, _center.Y - _canvasSize / 2);

            _timer = new System.Windows.Forms.Timer();
            _timer.Interval = 18;
            _timer.Tick += OnTick;
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_LAYERED
                    | NativeMethods.WS_EX_TRANSPARENT
                    | NativeMethods.WS_EX_TOPMOST
                    | NativeMethods.WS_EX_TOOLWINDOW
                    | NativeMethods.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        public static void ShowAt(int x, int y)
        {
            ClickRippleForm form = new ClickRippleForm(x, y);
            form.Show();
            form.RenderFrame();
            form._timer.Start();
        }

        private void OnTick(object sender, EventArgs e)
        {
            _frame++;
            if (_frame >= TotalFrames)
            {
                _timer.Stop();
                Close();
                Dispose();
                return;
            }
            RenderFrame();
        }

        private void RenderFrame()
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }

            float t = (float)_frame / (float)TotalFrames;
            float eased = 1f - (1f - t) * (1f - t);
            float radius = (6f + eased * 34f) * _dpiScale;
            int alpha = (int)(225f * (1f - t));
            if (alpha < 0) alpha = 0;

            using (Bitmap bmp = new Bitmap(_canvasSize, _canvasSize, PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);

                    float cx = _canvasSize / 2f;
                    float cy = _canvasSize / 2f;

                    using (SolidBrush fill = new SolidBrush(Color.FromArgb(alpha / 5, 59, 130, 246)))
                    using (Pen ring = new Pen(Color.FromArgb(alpha, 37, 99, 235), (3.2f - eased * 1.4f) * _dpiScale))
                    using (Pen inner = new Pen(Color.FromArgb(alpha, 255, 255, 255), 1.4f * _dpiScale))
                    {
                        g.FillEllipse(fill, cx - radius, cy - radius, radius * 2f, radius * 2f);
                        g.DrawEllipse(ring, cx - radius, cy - radius, radius * 2f, radius * 2f);
                        if (radius > 4f * _dpiScale)
                        {
                            float innerR = radius - 2f * _dpiScale;
                            g.DrawEllipse(inner, cx - innerR, cy - innerR, innerR * 2f, innerR * 2f);
                        }
                    }

                    int dotAlpha = Math.Max(0, (int)(240f * (1f - t * 1.25f)));
                    if (dotAlpha > 0)
                    {
                        float dotR = 3.5f * _dpiScale;
                        using (SolidBrush dot = new SolidBrush(Color.FromArgb(dotAlpha, 239, 68, 68)))
                        {
                            g.FillEllipse(dot, cx - dotR, cy - dotR, dotR * 2f, dotR * 2f);
                        }
                    }
                }

                LayeredWindowHelper.ApplyBitmap(Handle, Left, Top, bmp);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _timer != null)
            {
                _timer.Stop();
                _timer.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class GroupToastForm : Form
    {
        private static GroupToastForm _currentToast;
        private readonly string _text;
        private readonly float _dpiScale;
        private readonly System.Windows.Forms.Timer _timer;
        private int _tick;

        private GroupToastForm(string text)
        {
            _text = text;
            _dpiScale = NativeMethods.GetDpiScale(IntPtr.Zero);
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;

            using (Font font = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold))
            {
                int textW = NativeMethods.MeasureTextWidth(_text, font);
                int w = textW + NativeMethods.ScalePx(42, _dpiScale);
                int h = NativeMethods.ScalePx(42, _dpiScale);
                Size = new Size(w, h);
            }

            Screen screen = Screen.FromPoint(Cursor.Position);
            Rectangle work = screen.WorkingArea;
            Location = new Point(work.Left + (work.Width - Width) / 2, work.Top + NativeMethods.ScalePx(28, _dpiScale));

            _timer = new System.Windows.Forms.Timer();
            _timer.Interval = 40;
            _timer.Tick += OnTick;
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_LAYERED
                    | NativeMethods.WS_EX_TRANSPARENT
                    | NativeMethods.WS_EX_TOPMOST
                    | NativeMethods.WS_EX_TOOLWINDOW
                    | NativeMethods.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        public static void ShowMessage(string message)
        {
            if (_currentToast != null && !_currentToast.IsDisposed)
            {
                _currentToast._timer.Stop();
                _currentToast.Close();
                _currentToast.Dispose();
                _currentToast = null;
            }

            GroupToastForm toast = new GroupToastForm(message);
            _currentToast = toast;
            toast.Show();
            toast.Render(236);
            toast._timer.Start();
        }

        private void OnTick(object sender, EventArgs e)
        {
            _tick++;
            if (_tick < 22)
            {
                return;
            }
            if (_tick >= 30)
            {
                _timer.Stop();
                if (_currentToast == this)
                {
                    _currentToast = null;
                }
                Close();
                Dispose();
                return;
            }
            int alpha = (int)(236f * (30 - _tick) / 8f);
            Render(Math.Max(0, alpha));
        }

        private void Render(int bgAlpha)
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }

            using (Bitmap bmp = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);

                    Rectangle rect = new Rectangle(1, 1, Width - 3, Height - 3);
                    int radius = rect.Height / 2;
                    using (GraphicsPath path = IconFactory.RoundedRect(rect, radius))
                    using (SolidBrush bg = new SolidBrush(Color.FromArgb(bgAlpha, 15, 23, 42)))
                    using (Pen border = new Pen(Color.FromArgb(Math.Min(bgAlpha, 150), 56, 189, 248), 1.2f))
                    {
                        g.FillPath(bg, path);
                        g.DrawPath(border, path);
                    }

                    int textAlpha = Math.Min(255, (int)(bgAlpha * 1.1f));
                    using (Font font = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold))
                    {
                        SizeF sz = g.MeasureString(_text, font);
                        float tx = (Width - sz.Width) / 2f;
                        float ty = (Height - sz.Height) / 2f;
                        using (SolidBrush fg = new SolidBrush(Color.FromArgb(textAlpha, 248, 250, 252)))
                        {
                            g.DrawString(_text, font, fg, tx, ty);
                        }
                    }
                }

                LayeredWindowHelper.ApplyBitmap(Handle, Left, Top, bmp);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _timer != null)
            {
                _timer.Stop();
                _timer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}

using System;
using System.Drawing;
using System.Windows.Forms;
using BonziPrank.Interop;

// Non-activating speech bubble floating right above the sticker.
namespace BonziPrank.Ui
{
    internal sealed class SpeechBubbleForm : Form
    {
        private readonly Label _textLabel;
        private readonly Timer _hideTimer;
        private readonly float _dpiScale = 1f;

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        public SpeechBubbleForm()
        {
            using (Graphics g = CreateGraphics())
            {
                if (g.DpiX > 0f)
                {
                    _dpiScale = g.DpiX / 96f;
                }
            }

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = Color.FromArgb(18, 12, 24);
            ForeColor = Color.White;
            ClientSize = new Size(S(290), S(96));
            Padding = new Padding(S(12), S(10), S(12), S(10));
            DoubleBuffered = true;

            _textLabel = new Label();
            _textLabel.Dock = DockStyle.Fill;
            _textLabel.BackColor = Color.Transparent;
            _textLabel.ForeColor = Color.FromArgb(242, 235, 250);
            _textLabel.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _textLabel.TextAlign = ContentAlignment.MiddleCenter;
            Controls.Add(_textLabel);

            _hideTimer = new Timer();
            _hideTimer.Interval = 5500;
            _hideTimer.Tick += delegate
            {
                _hideTimer.Stop();
                Hide();
            };
        }

        private int S(int px)
        {
            return Math.Max(1, (int)Math.Round(px * _dpiScale));
        }

        public void ShowMessage(string text, Form anchor, int stage)
        {
            if (IsDisposed || string.IsNullOrEmpty(text))
            {
                return;
            }

            _textLabel.Text = text;
            _textLabel.ForeColor = stage >= 2
                ? Color.FromArgb(255, 130, 130)
                : Color.FromArgb(240, 232, 252);
            BackColor = stage >= 2
                ? Color.FromArgb(24, 10, 14)
                : Color.FromArgb(20, 14, 28);

            FollowAnchor(anchor);

            if (!Visible)
            {
                Show();
            }
            EnsureTopMostNoActivate();
            Invalidate();

            _hideTimer.Stop();
            _hideTimer.Interval = Math.Max(4500, Math.Min(9500, text.Length * 75));
            _hideTimer.Start();
        }

        public void FollowAnchor(Form anchor)
        {
            if (anchor == null || anchor.IsDisposed)
            {
                return;
            }
            Rectangle wa = Screen.FromControl(anchor).WorkingArea;
            int x = anchor.Left + (anchor.Width - Width) / 2;
            int y = anchor.Top - Height - S(8);

            if (x < wa.Left + 8) x = wa.Left + 8;
            if (x + Width > wa.Right - 8) x = wa.Right - Width - 8;
            if (y < wa.Top + 8) y = anchor.Bottom + S(8);

            Location = new Point(x, y);
        }

        public void EnsureTopMostNoActivate()
        {
            if (!Visible || IsDisposed || !IsHandleCreated)
            {
                return;
            }
            Native.SetWindowPos(
                Handle,
                Native.HWND_TOPMOST,
                0, 0, 0, 0,
                Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(Color.FromArgb(155, 55, 190), 2f))
            {
                e.Graphics.DrawRectangle(pen, 1, 1, ClientSize.Width - 2, ClientSize.Height - 2);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _hideTimer != null)
            {
                _hideTimer.Stop();
                _hideTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}

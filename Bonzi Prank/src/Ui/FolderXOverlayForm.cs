using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using BonziPrank.Interop;

// Draws an animated crimson X directly on top of a target Desktop folder icon
// right before FolderHider makes it vanish.
namespace BonziPrank.Ui
{
    internal sealed class FolderXOverlayForm : Form
    {
        private static readonly Color KeyColor = Color.FromArgb(1, 2, 3);
        private readonly Timer _animTimer;
        private float _progress;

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

        public FolderXOverlayForm(Rectangle folderRect)
        {
            int pad = 10;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = KeyColor;
            TransparencyKey = KeyColor;
            DoubleBuffered = true;

            Bounds = new Rectangle(
                folderRect.Left - pad,
                folderRect.Top - pad,
                Math.Max(64, folderRect.Width + pad * 2),
                Math.Max(64, folderRect.Height + pad * 2));

            _animTimer = new Timer();
            _animTimer.Interval = 25;
            _animTimer.Tick += delegate
            {
                _progress = Math.Min(1f, _progress + 0.085f);
                Invalidate();
                if (_progress >= 1f)
                {
                    _animTimer.Stop();
                }
            };
            _animTimer.Start();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int m = 12;
            float x1 = m;
            float y1 = m;
            float x2 = ClientSize.Width - m;
            float y2 = ClientSize.Height - m;

            float stroke1 = Math.Min(1f, _progress * 2f);
            float stroke2 = Math.Max(0f, (_progress - 0.5f) * 2f);

            using (var shadowPen = new Pen(Color.FromArgb(14, 14, 14), 10f))
            using (var redPen = new Pen(Color.FromArgb(235, 20, 28), 6.5f))
            {
                shadowPen.StartCap = LineCap.Round;
                shadowPen.EndCap = LineCap.Round;
                redPen.StartCap = LineCap.Round;
                redPen.EndCap = LineCap.Round;

                if (stroke1 > 0f)
                {
                    float ex = x1 + (x2 - x1) * stroke1;
                    float ey = y1 + (y2 - y1) * stroke1;
                    g.DrawLine(shadowPen, x1 + 2, y1 + 2, ex + 2, ey + 2);
                    g.DrawLine(redPen, x1, y1, ex, ey);
                }
                if (stroke2 > 0f)
                {
                    float ex = x2 + (x1 - x2) * stroke2;
                    float ey = y1 + (y2 - y1) * stroke2;
                    g.DrawLine(shadowPen, x2 + 2, y1 + 2, ex + 2, ey + 2);
                    g.DrawLine(redPen, x2, y1, ex, ey);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _animTimer != null)
            {
                _animTimer.Stop();
                _animTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}

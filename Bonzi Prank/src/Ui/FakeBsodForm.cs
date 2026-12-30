using System;
using System.Drawing;
using System.Windows.Forms;

// Purely visual fake Windows BSOD overlay: animates 0% -> 100% over ~7 seconds
// and closes automatically back to the normal desktop (also dismissible with Esc).
namespace BonziPrank.Ui
{
    internal sealed class FakeBsodForm : Form
    {
        private readonly Timer _timer;
        private int _percent;

        public FakeBsodForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = SystemInformation.VirtualScreen;
            TopMost = true;
            ShowInTaskbar = false;
            BackColor = Color.FromArgb(0, 120, 215);
            ForeColor = Color.White;
            KeyPreview = true;
            DoubleBuffered = true;

            _timer = new Timer();
            _timer.Interval = 420;
            _timer.Tick += delegate
            {
                _percent += 7;
                if (_percent > 100)
                {
                    _timer.Stop();
                    Close();
                    return;
                }
                Invalidate();
            };
            _timer.Start();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();
            BringToFront();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                _timer.Stop();
                Close();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            Rectangle screen = Screen.PrimaryScreen != null
                ? Screen.PrimaryScreen.Bounds
                : ClientRectangle;

            int left = (screen.Left - Left) + (int)(screen.Width * 0.11);
            int top = (screen.Top - Top) + (int)(screen.Height * 0.16);
            int maxW = Math.Max(420, (int)(screen.Width * 0.65));

            using (var white = new SolidBrush(Color.White))
            using (var sadFont = new Font("Segoe UI Light", 86f, FontStyle.Regular))
            using (var bodyFont = new Font("Segoe UI", 21f, FontStyle.Regular))
            using (var pctFont = new Font("Segoe UI", 21f, FontStyle.Regular))
            using (var smallFont = new Font("Segoe UI", 11.5f, FontStyle.Regular))
            {
                g.DrawString(":(", sadFont, white, left, top);

                string mainMsg =
                    "Your PC ran into a problem and needs to restart. We're\n" +
                    "just collecting some error info, and then we'll restart for\n" +
                    "you.";
                g.DrawString(mainMsg, bodyFont, white, new RectangleF(left, top + 145, maxW, 130));

                g.DrawString(string.Format("{0}% complete", Math.Min(100, _percent)),
                    pctFont, white, left, top + 285);

                // Simulated QR block
                int qrX = left;
                int qrY = top + 355;
                int qrSize = 96;
                g.FillRectangle(white, qrX, qrY, qrSize, qrSize);
                using (var blue = new SolidBrush(Color.FromArgb(0, 120, 215)))
                {
                    DrawQrPattern(g, blue, qrX + 6, qrY + 6, qrSize - 12);
                }

                string detail =
                    "For more information about this issue and possible fixes, visit\n" +
                    "https://www.windows.com/stopcode\n\n" +
                    "If you call a support person, give them this info:\n" +
                    "Stop code: CRITICAL_BONZI_PROCESS_DIED";
                g.DrawString(detail, smallFont, white, qrX + qrSize + 20, qrY + 4);
            }
        }

        private static void DrawQrPattern(Graphics g, Brush brush, int x, int y, int size)
        {
            int cells = 9;
            int cell = size / cells;
            var rng = new Random(42);
            for (int r = 0; r < cells; r++)
            {
                for (int c = 0; c < cells; c++)
                {
                    bool corner = (r < 3 && c < 3) || (r < 3 && c >= cells - 3) || (r >= cells - 3 && c < 3);
                    if (corner || rng.Next(2) == 0)
                    {
                        g.FillRectangle(brush, x + c * cell, y + r * cell, cell - 1, cell - 1);
                    }
                }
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

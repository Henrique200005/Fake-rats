using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using BonziPrank.SystemFx;

// Multi-style fullscreen jumpscare flashes (~650-820ms) with distinct audio stings.
namespace BonziPrank.Ui
{
    internal sealed class JumpscareForm : Form
    {
        private readonly Image _image;
        private readonly int _variant;
        private readonly Timer _closeTimer;
        private readonly Timer _animTimer;
        private int _tickCount;

        public JumpscareForm(Image image, int variant)
        {
            _image = image;
            _variant = Math.Abs(variant) % 4;

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = SystemInformation.VirtualScreen;
            TopMost = true;
            ShowInTaskbar = false;
            BackColor = Color.Black;
            DoubleBuffered = true;

            _animTimer = new Timer();
            _animTimer.Interval = 45;
            _animTimer.Tick += delegate
            {
                _tickCount++;
                Invalidate();
            };
            _animTimer.Start();

            _closeTimer = new Timer();
            _closeTimer.Interval = _variant == 2 ? 780 : 650;
            _closeTimer.Tick += delegate
            {
                _closeTimer.Stop();
                _animTimer.Stop();
                Close();
            };
            _closeTimer.Start();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();
            BringToFront();
            JumpscareAudio.Play(_variant);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;

            bool alt = (_tickCount % 2) == 0;
            int w = ClientSize.Width;
            int h = ClientSize.Height;

            if (_variant == 0)
            {
                // Variant 0: Classic zoom + red/black strobe
                g.Clear(alt ? Color.FromArgb(65, 0, 10) : Color.Black);
                if (_image != null)
                {
                    double scale = Math.Min(1.18, 0.72 + _tickCount * 0.045);
                    int dim = (int)(Math.Min(w, h) * scale);
                    int x = (w - dim) / 2 + (alt ? -12 : 12);
                    int y = (h - dim) / 2 + (alt ? 9 : -9);
                    g.DrawImage(_image, x, y, dim, dim);
                }
            }
            else if (_variant == 1)
            {
                // Variant 1: Inverted crimson nightmare + glitch bars
                g.Clear(alt ? Color.FromArgb(20, 0, 28) : Color.FromArgb(90, 0, 0));
                if (_image != null)
                {
                    int dim = (int)(Math.Min(w, h) * 0.96);
                    int x = (w - dim) / 2 + (alt ? 16 : -16);
                    int y = (h - dim) / 2;
                    DrawInvertedRedImage(g, _image, new Rectangle(x, y, dim, dim));
                }
                DrawGlitchBars(g, w, h, _tickCount);
            }
            else if (_variant == 2)
            {
                // Variant 2: Multi-face crimson/white strobe grid
                g.Clear(alt ? Color.FromArgb(140, 10, 15) : Color.Black);
                if (_image != null)
                {
                    int cols = 3;
                    int rows = 2;
                    int cellW = w / cols;
                    int cellH = h / rows;
                    int size = Math.Min(cellW, cellH);
                    for (int r = 0; r < rows; r++)
                    {
                        for (int c = 0; c < cols; c++)
                        {
                            int jx = ((r + c + _tickCount) % 2 == 0) ? 10 : -10;
                            int x = c * cellW + (cellW - size) / 2 + jx;
                            int y = r * cellH + (cellH - size) / 2;
                            g.DrawImage(_image, x, y, size, size);
                        }
                    }
                }
            }
            else
            {
                // Variant 3: Sudden corner lunge zoom with bright flash
                g.Clear(_tickCount < 2 ? Color.FromArgb(210, 30, 30) : Color.Black);
                if (_image != null)
                {
                    float t = Math.Min(1f, _tickCount / 9f);
                    float startSize = Math.Min(w, h) * 0.25f;
                    float endSize = Math.Min(w, h) * 1.15f;
                    int size = (int)(startSize + (endSize - startSize) * t);
                    int startX = w - size - 30;
                    int startY = h - size - 30;
                    int endX = (w - size) / 2;
                    int endY = (h - size) / 2;
                    int x = (int)(startX + (endX - startX) * t);
                    int y = (int)(startY + (endY - startY) * t);
                    g.DrawImage(_image, x, y, size, size);
                }
            }
        }

        private static void DrawInvertedRedImage(Graphics g, Image img, Rectangle dest)
        {
            var cm = new ColorMatrix(new[]
            {
                new[] { -1f,  0f,  0f, 0f, 0f },
                new[] {  0f, -0.85f, 0f, 0f, 0f },
                new[] {  0f,  0f, -0.85f, 0f, 0f },
                new[] {  0f,  0f,  0f, 1f, 0f },
                new[] {  1f, 0.15f, 0.2f, 0f, 1f }
            });
            using (var attrs = new ImageAttributes())
            {
                attrs.SetColorMatrix(cm);
                g.DrawImage(img, dest, 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, attrs);
            }
        }

        private static void DrawGlitchBars(Graphics g, int w, int h, int seed)
        {
            var rng = new Random(seed * 73 + 11);
            using (var red = new SolidBrush(Color.FromArgb(140, 255, 20, 35)))
            using (var black = new SolidBrush(Color.FromArgb(170, 0, 0, 0)))
            {
                for (int i = 0; i < 8; i++)
                {
                    int y = rng.Next(0, Math.Max(1, h - 24));
                    int bh = rng.Next(6, 26);
                    g.FillRectangle(i % 2 == 0 ? red : black, 0, y, w, bh);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_closeTimer != null) _closeTimer.Dispose();
                if (_animTimer != null) _animTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}

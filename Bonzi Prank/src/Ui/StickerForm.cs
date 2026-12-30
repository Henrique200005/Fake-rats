using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using BonziPrank.Interop;

// Floating desktop sticker (Bonzi-style) that stays on top of apps/games
// without stealing focus, can be dragged anywhere, and mocks close attempts.
namespace BonziPrank.Ui
{
    internal sealed class StickerForm : Form
    {
        private static readonly Color KeyColor = Color.FromArgb(1, 2, 3);

        private readonly Bitmap _rawGorilla;
        private readonly Bitmap _stickerBitmap;
        private readonly float _dpiScale = 1f;
        private Point _dragOffset;
        private bool _dragging;

        public bool AllowClose;
        public event Action OnCloseAttempt;
        public event Action OnMovedOrShown;

        public Image RawImage
        {
            get { return _rawGorilla; }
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
                cp.ExStyle |= Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        public StickerForm()
        {
            using (Graphics g = CreateGraphics())
            {
                if (g.DpiX > 0f)
                {
                    _dpiScale = g.DpiX / 96f;
                }
            }

            _rawGorilla = LoadGorillaBitmap();
            int size = Math.Max(160, (int)Math.Round(215 * _dpiScale));
            _stickerBitmap = BuildCutoutSticker(_rawGorilla, size);

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = KeyColor;
            TransparencyKey = KeyColor;
            ClientSize = new Size(size, size);
            DoubleBuffered = true;
            Cursor = Cursors.SizeAll;

            Rectangle wa = Screen.PrimaryScreen != null
                ? Screen.PrimaryScreen.WorkingArea
                : new Rectangle(0, 0, 1280, 720);
            Location = new Point(wa.Right - Width - 28, wa.Bottom - Height - 24);

            MouseDown += HandleMouseDown;
            MouseMove += HandleMouseMove;
            MouseUp += HandleMouseUp;
        }

        public void EnsureTopMostNoActivate()
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }
            if (!Visible)
            {
                Show();
            }
            if (WindowState == FormWindowState.Minimized)
            {
                WindowState = FormWindowState.Normal;
            }
            Native.SetWindowPos(
                Handle,
                Native.HWND_TOPMOST,
                0, 0, 0, 0,
                Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        }

        private void HandleMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                _dragging = true;
                _dragOffset = e.Location;
            }
        }

        private void HandleMouseMove(object sender, MouseEventArgs e)
        {
            if (!_dragging)
            {
                return;
            }
            Point screen = PointToScreen(e.Location);
            Location = new Point(screen.X - _dragOffset.X, screen.Y - _dragOffset.Y);
            if (OnMovedOrShown != null)
            {
                OnMovedOrShown();
            }
        }

        private void HandleMouseUp(object sender, MouseEventArgs e)
        {
            _dragging = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (_stickerBitmap != null)
            {
                e.Graphics.DrawImage(_stickerBitmap, 0, 0, ClientSize.Width, ClientSize.Height);
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            EnsureTopMostNoActivate();
            if (OnMovedOrShown != null)
            {
                OnMovedOrShown();
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!AllowClose)
            {
                e.Cancel = true;
                if (OnCloseAttempt != null)
                {
                    OnCloseAttempt();
                }
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_stickerBitmap != null) _stickerBitmap.Dispose();
                if (_rawGorilla != null) _rawGorilla.Dispose();
            }
            base.Dispose(disposing);
        }

        private static Bitmap LoadGorillaBitmap()
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            string[] names = asm.GetManifestResourceNames();
            for (int i = 0; i < names.Length; i++)
            {
                if (names[i].EndsWith("bonzi.jpg", StringComparison.OrdinalIgnoreCase))
                {
                    using (Stream stream = asm.GetManifestResourceStream(names[i]))
                    {
                        if (stream != null)
                        {
                            return new Bitmap(stream);
                        }
                    }
                }
            }

            string diskPath = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory, "assets", "bonzi.jpg");
            if (File.Exists(diskPath))
            {
                return new Bitmap(diskPath);
            }

            // Fallback placeholder if image resource is missing
            var fallback = new Bitmap(256, 256);
            using (Graphics g = Graphics.FromImage(fallback))
            {
                g.Clear(Color.Black);
                using (var b = new SolidBrush(Color.Purple))
                {
                    g.FillEllipse(b, 32, 32, 192, 192);
                }
            }
            return fallback;
        }

        // Flood-fills exterior near-black pixels to KeyColor so the gorilla
        // becomes a clean floating sticker without punching holes in its eyes.
        private static Bitmap BuildCutoutSticker(Bitmap source, int targetSize)
        {
            var scaled = new Bitmap(targetSize, targetSize, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(scaled))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.DrawImage(source, 0, 0, targetSize, targetSize);
            }

            int w = scaled.Width;
            int h = scaled.Height;
            var visited = new bool[w * h];
            var queue = new Queue<int>();

            Action<int, int> enqueueIfDark = delegate(int x, int y)
            {
                if (x < 0 || y < 0 || x >= w || y >= h) return;
                int idx = y * w + x;
                if (visited[idx]) return;
                Color c = scaled.GetPixel(x, y);
                if (c.R <= 9 && c.G <= 9 && c.B <= 10 && Math.Abs(c.B - c.G) <= 4)
                {
                    visited[idx] = true;
                    queue.Enqueue(idx);
                }
            };

            for (int x = 0; x < w; x++)
            {
                enqueueIfDark(x, 0);
                enqueueIfDark(x, h - 1);
            }
            for (int y = 0; y < h; y++)
            {
                enqueueIfDark(0, y);
                enqueueIfDark(w - 1, y);
            }

            while (queue.Count > 0)
            {
                int idx = queue.Dequeue();
                int x = idx % w;
                int y = idx / w;
                scaled.SetPixel(x, y, KeyColor);

                enqueueIfDark(x + 1, y);
                enqueueIfDark(x - 1, y);
                enqueueIfDark(x, y + 1);
                enqueueIfDark(x, y - 1);
            }

            // Avoid accidental KeyColor pixels inside the character
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (!visited[y * w + x])
                    {
                        Color c = scaled.GetPixel(x, y);
                        if (c.R == KeyColor.R && c.G == KeyColor.G && c.B == KeyColor.B)
                        {
                            scaled.SetPixel(x, y, Color.FromArgb(4, 4, 5));
                        }
                    }
                }
            }

            return scaled;
        }
    }
}

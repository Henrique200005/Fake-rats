using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Media;
using System.Windows.Forms;
using BonziPrank.Interop;
using BonziPrank.SystemFx;

// Safe, non-destructive, auto-closing scary visual events for mid/late stages:
//   * FakeAlertCascade: spawns eerie Windows-style alert dialogs for ~4s.
//   * ScreenGlitchForm: brief fullscreen scanline/chromatic glitch & red vignette.
//   * FakeWipeTerminalForm: simulated terminal scrolling fake purge lines for ~5.5s.
//   * FakeCamBannerForm: purely visual "REC / CAM_01" badge (never touches real camera).
namespace BonziPrank.Ui
{
    internal sealed class FakeAlertPopupForm : Form
    {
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

        public FakeAlertPopupForm(string title, string message, Point location)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.Manual;
            Location = location;
            ClientSize = new Size(370, 128);
            TopMost = true;
            ShowInTaskbar = false;
            ControlBox = false;
            BackColor = Color.FromArgb(20, 12, 14);
            ForeColor = Color.White;

            var iconPanel = new Panel();
            iconPanel.Dock = DockStyle.Left;
            iconPanel.Width = 58;
            iconPanel.Paint += delegate(object sender, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var brush = new SolidBrush(Color.FromArgb(215, 25, 35)))
                {
                    e.Graphics.FillEllipse(brush, 12, 24, 34, 34);
                }
                using (var font = new Font("Segoe UI", 18f, FontStyle.Bold))
                using (var white = new SolidBrush(Color.White))
                {
                    e.Graphics.DrawString("!", font, white, 22, 24);
                }
            };

            var lbl = new Label();
            lbl.Dock = DockStyle.Fill;
            lbl.Padding = new Padding(4, 16, 12, 12);
            lbl.Text = message;
            lbl.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            lbl.ForeColor = Color.FromArgb(240, 220, 220);
            lbl.TextAlign = ContentAlignment.MiddleLeft;

            Controls.Add(lbl);
            Controls.Add(iconPanel);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(Color.FromArgb(180, 30, 35), 2f))
            {
                e.Graphics.DrawRectangle(pen, 1, 1, ClientSize.Width - 2, ClientSize.Height - 2);
            }
        }
    }

    internal sealed class ScreenGlitchForm : Form
    {
        private static readonly Color KeyColor = Color.FromArgb(1, 2, 3);
        private readonly Timer _animTimer;
        private readonly Timer _closeTimer;
        private readonly string _whisperText;
        private int _tick;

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

        public ScreenGlitchForm(string whisperText)
        {
            _whisperText = whisperText ?? "IT SEES YOU";

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = SystemInformation.VirtualScreen;
            TopMost = true;
            ShowInTaskbar = false;
            BackColor = KeyColor;
            TransparencyKey = KeyColor;
            DoubleBuffered = true;

            _animTimer = new Timer();
            _animTimer.Interval = 55;
            _animTimer.Tick += delegate
            {
                _tick++;
                Invalidate();
            };
            _animTimer.Start();

            _closeTimer = new Timer();
            _closeTimer.Interval = 1150;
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
            JumpscareAudio.Play(2);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            int w = ClientSize.Width;
            int h = ClientSize.Height;

            var rng = new Random(_tick * 131 + 7);

            // Red vignette border
            using (var borderPen = new Pen(Color.FromArgb(195, 25, 30), 16f))
            {
                g.DrawRectangle(borderPen, 0, 0, w, h);
            }

            // Glitch scanline strips
            using (var red = new SolidBrush(Color.FromArgb(200, 18, 28)))
            using (var purple = new SolidBrush(Color.FromArgb(130, 20, 170)))
            using (var dark = new SolidBrush(Color.FromArgb(12, 8, 14)))
            {
                for (int i = 0; i < 14; i++)
                {
                    int y = rng.Next(0, Math.Max(1, h - 22));
                    int bh = rng.Next(4, 22);
                    int x = rng.Next(0, Math.Max(1, w / 3));
                    int bw = rng.Next(w / 4, w);
                    Brush b = (i % 3 == 0) ? red : ((i % 3 == 1) ? purple : dark);
                    g.FillRectangle(b, x, y, bw, bh);
                }
            }

            if (_tick % 2 == 0)
            {
                using (var font = new Font("Consolas", 42f, FontStyle.Bold))
                using (var shadow = new SolidBrush(Color.FromArgb(14, 14, 14)))
                using (var textBrush = new SolidBrush(Color.FromArgb(240, 28, 36)))
                using (var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString(_whisperText, font, shadow, w / 2f + 4, h / 2f + 4, fmt);
                    g.DrawString(_whisperText, font, textBrush, w / 2f, h / 2f, fmt);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_animTimer != null) _animTimer.Dispose();
                if (_closeTimer != null) _closeTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class FakeWipeTerminalForm : Form
    {
        private static readonly string[] FakeLines =
        {
            "[INIT] Mounting volume C:\\ ...",
            "[OK]   Bypassing shadow copy protection...",
            "[WARN] Disabling restore point creation...",
            "[SCAN] Enumerating Desktop & Documents...",
            "[DEL]  Purging cached credentials...",
            "[DEL]  Shredding user profile index...",
            "[SYS]  Overwriting sector 0x004A1F...",
            "[SYS]  Overwriting sector 0x008C92...",
            "[NET]  Exfiltrating session token... DONE",
            "[ERR]  System integrity compromised.",
            "[LOCK] Process locked by BonziDaemon."
        };

        private readonly ListBox _list;
        private readonly Timer _stepTimer;
        private int _index;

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

        public FakeWipeTerminalForm()
        {
            Text = @"C:\Windows\System32\purge_svc.exe";
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            StartPosition = FormStartPosition.Manual;
            ClientSize = new Size(560, 280);
            TopMost = true;
            ShowInTaskbar = false;
            ControlBox = false;
            BackColor = Color.FromArgb(8, 8, 10);

            Rectangle wa = Screen.PrimaryScreen != null
                ? Screen.PrimaryScreen.WorkingArea
                : new Rectangle(0, 0, 1280, 720);
            Location = new Point(wa.Left + 48, wa.Top + 48);

            _list = new ListBox();
            _list.Dock = DockStyle.Fill;
            _list.BorderStyle = BorderStyle.None;
            _list.BackColor = Color.FromArgb(8, 8, 10);
            _list.ForeColor = Color.FromArgb(245, 70, 70);
            _list.Font = new Font("Consolas", 10f, FontStyle.Bold);
            _list.SelectionMode = SelectionMode.None;
            _list.TabStop = false;
            Controls.Add(_list);

            _stepTimer = new Timer();
            _stepTimer.Interval = 420;
            _stepTimer.Tick += delegate
            {
                if (_index < FakeLines.Length)
                {
                    _list.Items.Add(FakeLines[_index++]);
                    _list.TopIndex = Math.Max(0, _list.Items.Count - 1);
                }
                else
                {
                    _stepTimer.Stop();
                    Close();
                }
            };
            _stepTimer.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _stepTimer != null)
            {
                _stepTimer.Stop();
                _stepTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // Purely visual indicator (never accesses any hardware/camera/mic).
    internal sealed class FakeCamBannerForm : Form
    {
        private readonly Timer _blinkTimer;
        private readonly Timer _closeTimer;
        private bool _dotOn = true;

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

        public FakeCamBannerForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ClientSize = new Size(265, 38);
            TopMost = true;
            ShowInTaskbar = false;
            BackColor = Color.FromArgb(18, 10, 12);
            DoubleBuffered = true;

            Rectangle wa = Screen.PrimaryScreen != null
                ? Screen.PrimaryScreen.WorkingArea
                : new Rectangle(0, 0, 1280, 720);
            Location = new Point(wa.Right - Width - 22, wa.Top + 18);

            _blinkTimer = new Timer();
            _blinkTimer.Interval = 380;
            _blinkTimer.Tick += delegate
            {
                _dotOn = !_dotOn;
                Invalidate();
            };
            _blinkTimer.Start();

            _closeTimer = new Timer();
            _closeTimer.Interval = 4800;
            _closeTimer.Tick += delegate
            {
                _closeTimer.Stop();
                _blinkTimer.Stop();
                Close();
            };
            _closeTimer.Start();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (var pen = new Pen(Color.FromArgb(170, 25, 35), 2f))
            {
                g.DrawRectangle(pen, 1, 1, ClientSize.Width - 2, ClientSize.Height - 2);
            }

            if (_dotOn)
            {
                using (var red = new SolidBrush(Color.FromArgb(240, 30, 35)))
                {
                    g.FillEllipse(red, 12, 12, 14, 14);
                }
            }

            using (var font = new Font("Consolas", 9.5f, FontStyle.Bold))
            using (var white = new SolidBrush(Color.FromArgb(245, 225, 225)))
            {
                g.DrawString("REC  |  CAM_01 + MIC LIVE", font, white, 34, 10);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_blinkTimer != null) _blinkTimer.Dispose();
                if (_closeTimer != null) _closeTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class AlertCascadeController
    {
        private readonly List<FakeAlertPopupForm> _popups = new List<FakeAlertPopupForm>();
        private Timer _spawnTimer;
        private Timer _closeAllTimer;
        private int _step;

        private static readonly string[][] Alerts =
        {
            new[] { "Windows Security", "CRITICAL: Unknown entity has system access." },
            new[] { "System Integrity", "Error 0xDEAD001: Boot sector signature altered." },
            new[] { "Drive Monitor", "Warning: Unscheduled background wipe detected." },
            new[] { "Security Alert", "Do not look behind you." }
        };

        public bool IsActive
        {
            get { return _popups.Count > 0 || (_spawnTimer != null && _spawnTimer.Enabled); }
        }

        public void Start()
        {
            CloseAll();
            _step = 0;

            Rectangle wa = Screen.PrimaryScreen != null
                ? Screen.PrimaryScreen.WorkingArea
                : new Rectangle(0, 0, 1280, 720);

            int baseX = wa.Left + Math.Max(40, wa.Width / 2 - 220);
            int baseY = wa.Top + Math.Max(40, wa.Height / 2 - 140);

            _spawnTimer = new Timer();
            _spawnTimer.Interval = 240;
            _spawnTimer.Tick += delegate
            {
                if (_step >= Alerts.Length)
                {
                    _spawnTimer.Stop();
                    return;
                }
                string[] item = Alerts[_step];
                var pt = new Point(baseX + _step * 34, baseY + _step * 34);
                var form = new FakeAlertPopupForm(item[0], item[1], pt);
                _popups.Add(form);
                form.Show();
                try { SystemSounds.Hand.Play(); }
                catch (Exception) { }
                _step++;
            };
            _spawnTimer.Start();

            _closeAllTimer = new Timer();
            _closeAllTimer.Interval = 4200;
            _closeAllTimer.Tick += delegate { CloseAll(); };
            _closeAllTimer.Start();
        }

        public void CloseAll()
        {
            if (_spawnTimer != null)
            {
                _spawnTimer.Stop();
                _spawnTimer.Dispose();
                _spawnTimer = null;
            }
            if (_closeAllTimer != null)
            {
                _closeAllTimer.Stop();
                _closeAllTimer.Dispose();
                _closeAllTimer = null;
            }
            for (int i = 0; i < _popups.Count; i++)
            {
                try
                {
                    if (!_popups[i].IsDisposed) _popups[i].Close();
                }
                catch (Exception)
                {
                }
            }
            _popups.Clear();
        }
    }
}

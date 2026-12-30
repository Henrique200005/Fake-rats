using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using RansomPrank.Interop;

// Fake ransomware window UI. Does not encrypt anything: stays on top of the
// desktop while hiding desktop icons and blocking Task Manager / other apps.
// Enter 123 as the decryption key to unlock and restore everything.
namespace RansomPrank.Ui
{
    internal sealed class RansomForm : Form
    {
        public const int WmAppRefocus = Native.WM_APP + 1;

        // Demo address (not a real wallet; real wallets reject it).
        private const string BtcAddress = "bc1qt4n9m2k7p5r3v8w6x0y2z4c7d9f3g5h8j6l2m4";
        private const string UnlockCode = "123";
        private const int TotalSeconds = 5 * 60;

        private readonly Action _onUnlock;
        private readonly Action _onFocusLost;
        private readonly float _dpiScale = 1f;

        private readonly Panel _topBanner;
        private readonly Panel _badgeBox;
        private readonly Panel _progressBarTrack;
        private readonly Panel _progressBarFill;
        private readonly Label _liveBadgeLabel;
        private readonly Label _timerLabel;
        private readonly Label _codeStatus;
        private readonly ListBox _logList;
        private readonly TextBox _codeBox;
        private readonly Button _submit;
        private readonly Button _verifyButton;

        private readonly Timer _countdown;
        private readonly Timer _verifyTimer;

        private int _secondsLeft = TotalSeconds;
        private bool _verifying;

        public bool AllowClose;

        public RansomForm(Action onUnlock, Action onFocusLost)
        {
            _onUnlock = onUnlock;
            _onFocusLost = onFocusLost;

            using (Graphics g = CreateGraphics())
            {
                if (g.DpiX > 0f)
                {
                    _dpiScale = g.DpiX / 96f;
                }
            }

            Rectangle wa = Screen.PrimaryScreen != null
                ? Screen.PrimaryScreen.WorkingArea
                : new Rectangle(0, 0, 1280, 720);

            int width = Math.Min(S(880), Math.Max(560, wa.Width - 40));
            int height = Math.Min(S(610), Math.Max(440, wa.Height - 40));

            Text = "LOCKER // SYSTEM LOCKED";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(width, height);
            TopMost = true;
            ShowInTaskbar = false;
            ControlBox = false;
            MinimizeBox = false;
            MaximizeBox = false;
            BackColor = Color.FromArgb(10, 10, 13);
            ForeColor = Color.White;
            KeyPreview = true;
            DoubleBuffered = true;

            var root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.Padding = new Padding(2);
            root.ColumnCount = 1;
            root.RowCount = 3;
            root.BackColor = Color.Transparent;
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, S(54)));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, S(34)));

            // ---- Top alert banner ----
            _topBanner = new Panel();
            _topBanner.Dock = DockStyle.Fill;
            _topBanner.Paint += PaintTopBanner;

            var bannerTable = new TableLayoutPanel();
            bannerTable.Dock = DockStyle.Fill;
            bannerTable.ColumnCount = 2;
            bannerTable.RowCount = 1;
            bannerTable.BackColor = Color.Transparent;
            bannerTable.Padding = new Padding(S(16), 0, S(16), 0);
            bannerTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70f));
            bannerTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30f));

            Label bannerTitle = MakeLabel(
                "SECURITY ALERT  //  ENCRYPTION ACTIVE",
                11.5f, Color.FromArgb(255, 235, 235), FontStyle.Bold, ContentAlignment.MiddleLeft);

            _liveBadgeLabel = MakeLabel(
                "● LOCK ACTIVE",
                9.5f, Color.FromArgb(255, 95, 95), FontStyle.Bold, ContentAlignment.MiddleRight);

            bannerTable.Controls.Add(bannerTitle, 0, 0);
            bannerTable.Controls.Add(_liveBadgeLabel, 1, 0);
            _topBanner.Controls.Add(bannerTable);

            // ---- Main 2-column body ----
            var bodyGrid = new TableLayoutPanel();
            bodyGrid.Dock = DockStyle.Fill;
            bodyGrid.ColumnCount = 2;
            bodyGrid.RowCount = 1;
            bodyGrid.Padding = new Padding(S(16), S(14), S(16), S(10));
            bodyGrid.BackColor = Color.Transparent;
            bodyGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35f));
            bodyGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65f));

            // ---- Left column: Static padlock + Countdown + System log ----
            var leftCol = new TableLayoutPanel();
            leftCol.Dock = DockStyle.Fill;
            leftCol.ColumnCount = 1;
            leftCol.RowCount = 3;
            leftCol.Margin = new Padding(0, 0, S(12), 0);
            leftCol.BackColor = Color.Transparent;
            leftCol.RowStyles.Add(new RowStyle(SizeType.Absolute, S(130)));
            leftCol.RowStyles.Add(new RowStyle(SizeType.Absolute, S(118)));
            leftCol.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            Panel lockCard = CreateCardPanel(Color.FromArgb(17, 13, 16), Color.FromArgb(115, 24, 24));
            lockCard.Margin = new Padding(0, 0, 0, S(10));

            _badgeBox = new Panel();
            _badgeBox.Dock = DockStyle.Fill;
            _badgeBox.BackColor = Color.Transparent;
            _badgeBox.Paint += PaintLockBadge;
            lockCard.Controls.Add(_badgeBox);

            Panel timerCard = CreateCardPanel(Color.FromArgb(18, 12, 12), Color.FromArgb(130, 28, 28));
            timerCard.Margin = new Padding(0, 0, 0, S(10));
            timerCard.Padding = new Padding(S(12), S(10), S(12), S(10));

            var timerLayout = new TableLayoutPanel();
            timerLayout.Dock = DockStyle.Fill;
            timerLayout.ColumnCount = 1;
            timerLayout.RowCount = 3;
            timerLayout.BackColor = Color.Transparent;
            timerLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(20)));
            timerLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            timerLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(10)));

            Label timerCaption = MakeLabel(
                "TIME UNTIL KEY DESTRUCTION",
                8f, Color.FromArgb(200, 120, 120), FontStyle.Bold, ContentAlignment.MiddleCenter);

            _timerLabel = MakeLabel(
                "00:05:00",
                22f, Color.FromArgb(255, 196, 30), FontStyle.Bold, ContentAlignment.MiddleCenter);
            _timerLabel.Font = new Font("Consolas", 22f, FontStyle.Bold);

            _progressBarTrack = new Panel();
            _progressBarTrack.Dock = DockStyle.Fill;
            _progressBarTrack.BackColor = Color.FromArgb(38, 18, 18);
            _progressBarTrack.Margin = new Padding(S(4), S(2), S(4), 0);

            _progressBarFill = new Panel();
            _progressBarFill.Dock = DockStyle.Left;
            _progressBarFill.BackColor = Color.FromArgb(215, 32, 32);
            _progressBarTrack.Controls.Add(_progressBarFill);
            _progressBarTrack.SizeChanged += delegate { UpdateCountdownProgress(); };

            timerLayout.Controls.Add(timerCaption, 0, 0);
            timerLayout.Controls.Add(_timerLabel, 0, 1);
            timerLayout.Controls.Add(_progressBarTrack, 0, 2);
            timerCard.Controls.Add(timerLayout);

            Panel logCard = CreateCardPanel(Color.FromArgb(12, 13, 16), Color.FromArgb(55, 28, 28));
            logCard.Padding = new Padding(S(10), S(8), S(10), S(8));

            var logLayout = new TableLayoutPanel();
            logLayout.Dock = DockStyle.Fill;
            logLayout.ColumnCount = 1;
            logLayout.RowCount = 2;
            logLayout.BackColor = Color.Transparent;
            logLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(22)));
            logLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            Label logHeader = MakeLabel(
                "SYSTEM LOG",
                8.5f, Color.FromArgb(220, 80, 80), FontStyle.Bold, ContentAlignment.MiddleLeft);

            _logList = new ListBox();
            _logList.Dock = DockStyle.Fill;
            _logList.BorderStyle = BorderStyle.None;
            _logList.BackColor = Color.FromArgb(12, 13, 16);
            _logList.ForeColor = Color.FromArgb(175, 185, 195);
            _logList.Font = new Font("Consolas", 8.2f, FontStyle.Regular);
            _logList.IntegralHeight = false;
            _logList.SelectionMode = SelectionMode.None;
            _logList.TabStop = false;
            SeedLogs();

            logLayout.Controls.Add(logHeader, 0, 0);
            logLayout.Controls.Add(_logList, 0, 1);
            logCard.Controls.Add(logLayout);

            leftCol.Controls.Add(lockCard, 0, 0);
            leftCol.Controls.Add(timerCard, 0, 1);
            leftCol.Controls.Add(logCard, 0, 2);

            // ---- Right column: Notice + Ransom + Decryption ----
            var rightCol = new TableLayoutPanel();
            rightCol.Dock = DockStyle.Fill;
            rightCol.ColumnCount = 1;
            rightCol.RowCount = 4;
            rightCol.BackColor = Color.Transparent;
            rightCol.RowStyles.Add(new RowStyle(SizeType.Absolute, S(138)));
            rightCol.RowStyles.Add(new RowStyle(SizeType.Absolute, S(116)));
            rightCol.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            rightCol.RowStyles.Add(new RowStyle(SizeType.Absolute, S(46)));

            // Card 1: Title and warning
            Panel noticeCard = CreateCardPanel(Color.FromArgb(16, 13, 15), Color.FromArgb(110, 24, 24));
            noticeCard.Margin = new Padding(0, 0, 0, S(10));
            noticeCard.Padding = new Padding(S(14), S(10), S(14), S(10));

            var noticeLayout = new TableLayoutPanel();
            noticeLayout.Dock = DockStyle.Fill;
            noticeLayout.ColumnCount = 1;
            noticeLayout.RowCount = 3;
            noticeLayout.BackColor = Color.Transparent;
            noticeLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(34)));
            noticeLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(20)));
            noticeLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            Label mainTitle = MakeLabel(
                "YOUR FILES HAVE BEEN ENCRYPTED",
                15f, Color.FromArgb(242, 42, 42), FontStyle.Bold, ContentAlignment.MiddleLeft);

            Label algoSub = MakeLabel(
                "CIPHER: AES-256 + RSA-4096  |  PRIVATE KEY ISOLATED",
                8.5f, Color.FromArgb(255, 145, 55), FontStyle.Bold, ContentAlignment.MiddleLeft);

            Label bodyText = MakeLabel(
                "Documents, photos, videos and local backups have been locked.\n" +
                "Any attempt to close this notice or open Task Manager is blocked.\n" +
                "Send the amount below in Bitcoin to receive your decryption key.",
                9.5f, Color.FromArgb(210, 210, 215), FontStyle.Regular, ContentAlignment.MiddleLeft);

            noticeLayout.Controls.Add(mainTitle, 0, 0);
            noticeLayout.Controls.Add(algoSub, 0, 1);
            noticeLayout.Controls.Add(bodyText, 0, 2);
            noticeCard.Controls.Add(noticeLayout);

            // Card 2: Ransom + BTC address
            Panel ransomCard = CreateCardPanel(Color.FromArgb(15, 15, 18), Color.FromArgb(65, 65, 75));
            ransomCard.Margin = new Padding(0, 0, 0, S(10));
            ransomCard.Padding = new Padding(S(14), S(8), S(14), S(10));

            var ransomLayout = new TableLayoutPanel();
            ransomLayout.Dock = DockStyle.Fill;
            ransomLayout.ColumnCount = 1;
            ransomLayout.RowCount = 2;
            ransomLayout.BackColor = Color.Transparent;
            ransomLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(34)));
            ransomLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            var ransomTop = new TableLayoutPanel();
            ransomTop.Dock = DockStyle.Fill;
            ransomTop.ColumnCount = 2;
            ransomTop.RowCount = 1;
            ransomTop.BackColor = Color.Transparent;
            ransomTop.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55f));
            ransomTop.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45f));

            Label btcCaption = MakeLabel(
                "BITCOIN ADDRESS (BTC):",
                8.5f, Color.FromArgb(165, 165, 175), FontStyle.Bold, ContentAlignment.MiddleLeft);

            Label btcAmount = MakeLabel(
                "RANSOM: 0.05 BTC",
                12.5f, Color.FromArgb(255, 200, 35), FontStyle.Bold, ContentAlignment.MiddleRight);

            ransomTop.Controls.Add(btcCaption, 0, 0);
            ransomTop.Controls.Add(btcAmount, 1, 0);

            var addressBar = new TableLayoutPanel();
            addressBar.Dock = DockStyle.Fill;
            addressBar.ColumnCount = 2;
            addressBar.RowCount = 1;
            addressBar.BackColor = Color.FromArgb(9, 11, 12);
            addressBar.Padding = new Padding(S(6), S(6), S(6), S(6));
            addressBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 80f));
            addressBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));

            var addressBox = new TextBox();
            addressBox.Dock = DockStyle.Fill;
            addressBox.ReadOnly = true;
            addressBox.BorderStyle = BorderStyle.None;
            addressBox.Text = BtcAddress;
            addressBox.TextAlign = HorizontalAlignment.Center;
            addressBox.BackColor = Color.FromArgb(9, 11, 12);
            addressBox.ForeColor = Color.FromArgb(92, 235, 130);
            addressBox.Font = new Font("Consolas", 10.2f, FontStyle.Bold);
            addressBox.Margin = new Padding(S(4), S(10), S(6), 0);

            var copyButton = new Button();
            copyButton.Text = "COPY";
            copyButton.Dock = DockStyle.Fill;
            copyButton.FlatStyle = FlatStyle.Flat;
            copyButton.FlatAppearance.BorderColor = Color.FromArgb(80, 80, 90);
            copyButton.BackColor = Color.FromArgb(30, 32, 38);
            copyButton.ForeColor = Color.White;
            copyButton.Font = new Font("Segoe UI", 8.8f, FontStyle.Bold);
            copyButton.Cursor = Cursors.Hand;
            copyButton.Click += delegate
            {
                try
                {
                    Clipboard.SetText(BtcAddress);
                    _codeStatus.ForeColor = Color.FromArgb(120, 225, 130);
                    _codeStatus.Text = "Address copied to clipboard.";
                    AddLog("[CLIP] BTC address copied.");
                }
                catch (Exception)
                {
                }
            };

            addressBar.Controls.Add(addressBox, 0, 0);
            addressBar.Controls.Add(copyButton, 1, 0);

            ransomLayout.Controls.Add(ransomTop, 0, 0);
            ransomLayout.Controls.Add(addressBar, 0, 1);
            ransomCard.Controls.Add(ransomLayout);

            // Card 3: Decryption key
            Panel unlockCard = CreateCardPanel(Color.FromArgb(16, 14, 16), Color.FromArgb(120, 26, 26));
            unlockCard.Margin = new Padding(0, 0, 0, S(10));
            unlockCard.Padding = new Padding(S(14), S(10), S(14), S(10));

            var unlockLayout = new TableLayoutPanel();
            unlockLayout.Dock = DockStyle.Fill;
            unlockLayout.ColumnCount = 1;
            unlockLayout.RowCount = 3;
            unlockLayout.BackColor = Color.Transparent;
            unlockLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(24)));
            unlockLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            unlockLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(24)));

            Label codeCaption = MakeLabel(
                "DECRYPTION KEY:",
                9f, Color.FromArgb(200, 200, 210), FontStyle.Bold, ContentAlignment.MiddleCenter);

            var codeFlow = new FlowLayoutPanel();
            codeFlow.AutoSize = true;
            codeFlow.Anchor = AnchorStyles.None;
            codeFlow.FlowDirection = FlowDirection.LeftToRight;
            codeFlow.WrapContents = false;
            codeFlow.BackColor = Color.Transparent;

            _codeBox = new TextBox();
            _codeBox.Width = S(220);
            _codeBox.Font = new Font("Consolas", 14f, FontStyle.Bold);
            _codeBox.TextAlign = HorizontalAlignment.Center;
            _codeBox.BackColor = Color.FromArgb(24, 24, 28);
            _codeBox.ForeColor = Color.White;
            _codeBox.BorderStyle = BorderStyle.FixedSingle;
            _codeBox.Margin = new Padding(0, S(2), S(10), 0);

            _submit = new Button();
            _submit.Text = "VALIDATE KEY";
            _submit.Width = S(150);
            _submit.Height = S(34);
            _submit.FlatStyle = FlatStyle.Flat;
            _submit.FlatAppearance.BorderColor = Color.FromArgb(220, 45, 45);
            _submit.BackColor = Color.FromArgb(150, 14, 14);
            _submit.ForeColor = Color.White;
            _submit.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _submit.Cursor = Cursors.Hand;
            _submit.Click += delegate { SubmitCode(); };
            AcceptButton = _submit;

            codeFlow.Controls.Add(_codeBox);
            codeFlow.Controls.Add(_submit);

            _codeStatus = MakeLabel(
                "Enter the decryption key to restore system access.",
                9f, Color.FromArgb(150, 150, 160), FontStyle.Bold, ContentAlignment.MiddleCenter);

            unlockLayout.Controls.Add(codeCaption, 0, 0);
            unlockLayout.Controls.Add(codeFlow, 0, 1);
            unlockLayout.Controls.Add(_codeStatus, 0, 2);
            unlockCard.Controls.Add(unlockLayout);

            // Verify payment button
            _verifyButton = new Button();
            _verifyButton.Text = "I HAVE PAID - VERIFY NETWORK TRANSACTION";
            _verifyButton.Dock = DockStyle.Fill;
            _verifyButton.FlatStyle = FlatStyle.Flat;
            _verifyButton.FlatAppearance.BorderColor = Color.FromArgb(75, 75, 85);
            _verifyButton.BackColor = Color.FromArgb(26, 26, 32);
            _verifyButton.ForeColor = Color.FromArgb(230, 230, 235);
            _verifyButton.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _verifyButton.Cursor = Cursors.Hand;
            _verifyButton.Click += delegate { StartVerify(); };

            rightCol.Controls.Add(noticeCard, 0, 0);
            rightCol.Controls.Add(ransomCard, 0, 1);
            rightCol.Controls.Add(unlockCard, 0, 2);
            rightCol.Controls.Add(_verifyButton, 0, 3);

            bodyGrid.Controls.Add(leftCol, 0, 0);
            bodyGrid.Controls.Add(rightCol, 1, 0);

            // ---- Footer ----
            var footerBar = new Panel();
            footerBar.Dock = DockStyle.Fill;
            footerBar.BackColor = Color.FromArgb(15, 11, 13);
            footerBar.Padding = new Padding(S(16), 0, S(16), 0);

            Label footerText = MakeLabel(
                "SESSION ID: 7F3A-91C2-4B8E   |   DO NOT TURN OFF YOUR COMPUTER   |   DO NOT ATTEMPT TO REMOVE THIS PROGRAM",
                8f, Color.FromArgb(150, 120, 120), FontStyle.Bold, ContentAlignment.MiddleCenter);
            footerBar.Controls.Add(footerText);

            root.Controls.Add(_topBanner, 0, 0);
            root.Controls.Add(bodyGrid, 0, 1);
            root.Controls.Add(footerBar, 0, 2);
            Controls.Add(root);

            UpdateCountdownText();

            _countdown = new Timer();
            _countdown.Interval = 1000;
            _countdown.Tick += delegate { TickCountdown(); };
            _countdown.Start();

            _verifyTimer = new Timer();
            _verifyTimer.Interval = 2400;
            _verifyTimer.Tick += delegate { FinishVerify(); };
        }

        private int S(int px)
        {
            return Math.Max(1, (int)Math.Round(px * _dpiScale));
        }

        private static Label MakeLabel(
            string text, float size, Color color, FontStyle style, ContentAlignment align)
        {
            var label = new Label();
            label.Text = text;
            label.Dock = DockStyle.Fill;
            label.TextAlign = align;
            label.AutoSize = false;
            label.ForeColor = color;
            label.BackColor = Color.Transparent;
            label.Font = new Font("Segoe UI", size, style);
            label.Margin = new Padding(0);
            return label;
        }

        private static Panel CreateCardPanel(Color backColor, Color borderColor)
        {
            var panel = new Panel();
            panel.Dock = DockStyle.Fill;
            panel.BackColor = backColor;
            panel.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (var pen = new Pen(borderColor, 1f))
                {
                    e.Graphics.DrawRectangle(pen, 0, 0, panel.Width - 1, panel.Height - 1);
                }
            };
            panel.Resize += delegate { panel.Invalidate(); };
            return panel;
        }

        private void PaintTopBanner(object sender, PaintEventArgs e)
        {
            Rectangle rect = _topBanner.ClientRectangle;
            if (rect.Width <= 0 || rect.Height <= 0)
            {
                return;
            }
            using (var brush = new LinearGradientBrush(
                rect,
                Color.FromArgb(135, 12, 12),
                Color.FromArgb(52, 6, 10),
                LinearGradientMode.Horizontal))
            {
                e.Graphics.FillRectangle(brush, rect);
            }
            using (var pen = new Pen(Color.FromArgb(220, 45, 45), 2f))
            {
                e.Graphics.DrawLine(pen, 0, rect.Height - 1, rect.Width, rect.Height - 1);
            }
        }

        private void PaintLockBadge(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int w = _badgeBox.ClientSize.Width;
            int h = _badgeBox.ClientSize.Height;
            if (w <= 0 || h <= 0)
            {
                return;
            }

            float cx = w / 2f;
            float cy = h / 2f - S(6);

            // Static red circle behind the padlock
            float haloR = S(42);
            using (var haloBrush = new SolidBrush(Color.FromArgb(44, 225, 30, 30)))
            {
                g.FillEllipse(haloBrush, cx - haloR, cy - haloR, haloR * 2, haloR * 2);
            }

            // Padlock shackle
            float arcW = S(26);
            float arcH = S(24);
            using (var shacklePen = new Pen(Color.FromArgb(235, 235, 240), S(4)))
            {
                g.DrawArc(shacklePen, cx - arcW / 2f, cy - S(28), arcW, arcH, 180, 180);
                g.DrawLine(shacklePen, cx - arcW / 2f, cy - S(16), cx - arcW / 2f, cy - S(8));
                g.DrawLine(shacklePen, cx + arcW / 2f, cy - S(16), cx + arcW / 2f, cy - S(8));
            }

            // Padlock body
            float bodyW = S(42);
            float bodyH = S(32);
            RectangleF bodyRect = new RectangleF(cx - bodyW / 2f, cy - S(9), bodyW, bodyH);
            using (var bodyBrush = new LinearGradientBrush(
                bodyRect,
                Color.FromArgb(215, 32, 32),
                Color.FromArgb(125, 12, 12),
                LinearGradientMode.Vertical))
            {
                g.FillRectangle(bodyBrush, bodyRect);
            }
            using (var borderPen = new Pen(Color.FromArgb(255, 110, 110), 1.5f))
            {
                g.DrawRectangle(borderPen, bodyRect.X, bodyRect.Y, bodyRect.Width, bodyRect.Height);
            }

            // Keyhole
            float holeR = S(4);
            using (var darkBrush = new SolidBrush(Color.FromArgb(15, 10, 12)))
            {
                g.FillEllipse(darkBrush, cx - holeR, cy + S(1), holeR * 2, holeR * 2);
                g.FillRectangle(darkBrush, cx - S(2), cy + S(6), S(4), S(9));
            }

            using (var font = new Font("Consolas", 8.2f, FontStyle.Bold))
            using (var textBrush = new SolidBrush(Color.FromArgb(255, 115, 115)))
            using (var fmt = new StringFormat { Alignment = StringAlignment.Center })
            {
                g.DrawString("SYSTEM LOCKED", font, textBrush, cx, cy + S(28), fmt);
            }
        }

        private void SeedLogs()
        {
            AddLog("[SYS] Secure session initialized.");
            AddLog("[FS]  File indexing completed.");
            AddLog("[KEY] RSA-4096 key generated locally.");
            AddLog("[UI]  Desktop locked on screen.");
            AddLog("[NET] Waiting for BTC confirmation...");
        }

        private void AddLog(string line)
        {
            if (_logList == null)
            {
                return;
            }
            if (_logList.Items.Count > 24)
            {
                _logList.Items.RemoveAt(0);
            }
            _logList.Items.Add(line);
            _logList.TopIndex = Math.Max(0, _logList.Items.Count - 1);
        }

        private void TickCountdown()
        {
            if (_secondsLeft > 0)
            {
                _secondsLeft--;
            }
            UpdateCountdownText();
        }

        private void UpdateCountdownText()
        {
            if (_secondsLeft <= 0)
            {
                _timerLabel.Text = "EXPIRED";
                _timerLabel.ForeColor = Color.FromArgb(240, 45, 45);
                UpdateCountdownProgress();
                return;
            }

            int hours = _secondsLeft / 3600;
            int minutes = (_secondsLeft % 3600) / 60;
            int seconds = _secondsLeft % 60;
            _timerLabel.Text = string.Format("{0:00}:{1:00}:{2:00}", hours, minutes, seconds);
            _timerLabel.ForeColor = _secondsLeft <= 60
                ? Color.FromArgb(255, 65, 65)
                : Color.FromArgb(255, 196, 35);
            UpdateCountdownProgress();
        }

        private void UpdateCountdownProgress()
        {
            if (_progressBarTrack == null || _progressBarFill == null)
            {
                return;
            }
            int trackW = _progressBarTrack.ClientSize.Width;
            if (trackW <= 0)
            {
                return;
            }
            double ratio = Math.Max(0d, Math.Min(1d, (double)_secondsLeft / TotalSeconds));
            _progressBarFill.Width = Math.Max(0, (int)Math.Round(trackW * ratio));
        }

        private void SubmitCode()
        {
            string code = (_codeBox.Text ?? "").Trim();
            if (code == UnlockCode)
            {
                _codeStatus.ForeColor = Color.FromArgb(120, 230, 130);
                _codeStatus.Text = "Key accepted. Restoring desktop environment...";
                AddLog("[OK]  Key accepted. Unlocking...");
                _submit.Enabled = false;
                _codeBox.Enabled = false;
                if (_onUnlock != null)
                {
                    _onUnlock();
                }
                return;
            }

            _codeStatus.ForeColor = Color.FromArgb(255, 90, 90);
            _codeStatus.Text = "Invalid key! Penalty of -05:00 applied.";
            AddLog("[ERR] Invalid key (-05:00).");
            _codeBox.Clear();
            if (_secondsLeft > 300)
            {
                _secondsLeft -= 300;
            }
            else
            {
                _secondsLeft = 0;
            }
            UpdateCountdownText();
        }

        private void StartVerify()
        {
            if (_verifying)
            {
                return;
            }
            _verifying = true;
            _verifyButton.Enabled = false;
            _verifyButton.Text = "QUERYING BLOCKCHAIN...";
            AddLog("[NET] Checking BTC wallet...");
            _verifyTimer.Start();
        }

        private void FinishVerify()
        {
            _verifyTimer.Stop();
            _verifying = false;
            _verifyButton.Enabled = true;
            _verifyButton.Text = "I HAVE PAID - VERIFY NETWORK TRANSACTION";
            _codeStatus.ForeColor = Color.FromArgb(255, 90, 90);
            _codeStatus.Text = "No confirmed transaction found. Try again.";
            AddLog("[NET] Payment not detected.");
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(Color.FromArgb(165, 28, 28), 2f))
            {
                e.Graphics.DrawRectangle(pen, 1, 1, ClientSize.Width - 2, ClientSize.Height - 2);
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!AllowClose)
            {
                e.Cancel = true;
                AddLog("[LOCK] Close attempt blocked.");
                return;
            }
            _countdown.Stop();
            _verifyTimer.Stop();
            base.OnFormClosing(e);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (!AllowClose && _onFocusLost != null)
            {
                _onFocusLost();
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmAppRefocus)
            {
                if (!AllowClose && _onFocusLost != null)
                {
                    _onFocusLost();
                }
                return;
            }

            if (m.Msg == Native.WM_SYSCOMMAND && !AllowClose)
            {
                int cmd = m.WParam.ToInt32() & 0xFFF0;
                if (cmd == Native.SC_MINIMIZE || cmd == Native.SC_MAXIMIZE || cmd == Native.SC_CLOSE)
                {
                    return;
                }
            }

            base.WndProc(ref m);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();
            BringToFront();
            _codeBox.Focus();
            ActiveControl = _codeBox;
        }
    }
}

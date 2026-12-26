using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace PalServerLauncher
{
    public class MainForm : Form
    {
        private const int MaxConsoleLines = 5000;

        private readonly ServerController _controller;
        private readonly LauncherSettings _settings;

        // Colors (modern dark slate palette)
        private static readonly Color BgWindow = Color.FromArgb(24, 27, 33);
        private static readonly Color BgPanel = Color.FromArgb(32, 36, 44);
        private static readonly Color BgConsole = Color.FromArgb(14, 17, 22);
        private static readonly Color BorderColor = Color.FromArgb(50, 56, 68);
        private static readonly Color TextPrimary = Color.FromArgb(230, 234, 242);
        private static readonly Color TextMuted = Color.FromArgb(142, 152, 168);

        private static readonly Color AccentStart = Color.FromArgb(46, 160, 67);
        private static readonly Color AccentSave = Color.FromArgb(47, 129, 247);
        private static readonly Color AccentStop = Color.FromArgb(218, 54, 51);
        private static readonly Color AccentButton = Color.FromArgb(52, 59, 73);
        private static readonly Color AccentDisabled = Color.FromArgb(48, 54, 66);
        private static readonly Color TextDisabled = Color.FromArgb(148, 158, 174);

        private static readonly Color LogOutputColor = Color.FromArgb(212, 218, 228);
        private static readonly Color LogWarningColor = Color.FromArgb(229, 192, 123);
        private static readonly Color LogErrorColor = Color.FromArgb(224, 108, 117);
        private static readonly Color LogLauncherColor = Color.FromArgb(97, 175, 239);
        private static readonly Color LogSuccessColor = Color.FromArgb(152, 195, 121);

        // Controls
        private TextBox _txtServerPath;
        private Button _btnBrowse;
        private Button _btnStart;
        private Button _btnSaveStop;
        private Panel _statusDot;
        private Label _lblStatus;
        private Label _lblUptime;
        private Label _lblApiBadge;
        private Panel _iniCard;
        private TextBox _txtAdminPassword;
        private Button _btnTogglePassword;
        private CheckBox _chkRestApiEnabled;
        private TextBox _txtRestApiPort;
        private Button _btnSaveIni;
        private Button _btnMoreSettings;
        private CheckBox _chkAutoScroll;
        private Button _btnClearLog;
        private RichTextBox _rtbConsole;
        private Timer _uptimeTimer;
        private ToolTip _toolTip;

        private Color _dotColor = Color.FromArgb(130, 138, 152);
        private bool _closeAfterStop;
        private int _consoleLineCount;
        private string _loadedIniPath = string.Empty;

        public MainForm()
        {
            _settings = LauncherSettings.Load();
            _controller = new ServerController();
            _controller.LogReceived += OnControllerLogReceived;
            _controller.StateChanged += OnControllerStateChanged;
            _controller.ForceKillPromptNeeded += OnForceKillPromptNeeded;

            InitializeUi();
            LoadInitialSettings();
        }

        private void InitializeUi()
        {
            Text = "Palworld Dedicated Server Launcher";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(920, 640);
            MinimumSize = new Size(720, 460);
            BackColor = BgWindow;
            ForeColor = TextPrimary;
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            Icon = LoadAppIcon();
            AllowDrop = true;

            _toolTip = new ToolTip();

            // Root layout
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.Padding = new Padding(14);
            root.ColumnCount = 1;
            root.RowCount = 5;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));     // Feature 1: Path selector
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));     // REST API / AdminPassword settings (when INI found)
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));     // Feature 2: Buttons & status
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));     // CLI header bar
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f)); // Feature 3: Embedded CLI

            // --- Row 0: Server Folder Selector ---
            Panel pathCard = new Panel();
            pathCard.Dock = DockStyle.Fill;
            pathCard.BackColor = BgPanel;
            pathCard.Padding = new Padding(12, 10, 12, 10);
            pathCard.Margin = new Padding(0, 0, 0, 10);
            pathCard.Height = 56;
            pathCard.Paint += DrawCardBorder;

            TableLayoutPanel pathGrid = new TableLayoutPanel();
            pathGrid.Dock = DockStyle.Fill;
            pathGrid.ColumnCount = 3;
            pathGrid.RowCount = 1;
            pathGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pathGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            pathGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pathGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            Label lblFolder = new Label();
            lblFolder.Text = "Server Folder:";
            lblFolder.ForeColor = TextPrimary;
            lblFolder.AutoSize = true;
            lblFolder.Anchor = AnchorStyles.Left;
            lblFolder.Margin = new Padding(0, 0, 10, 0);

            _txtServerPath = new TextBox();
            _txtServerPath.Dock = DockStyle.Fill;
            _txtServerPath.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            _txtServerPath.BackColor = BgConsole;
            _txtServerPath.ForeColor = TextPrimary;
            _txtServerPath.BorderStyle = BorderStyle.FixedSingle;
            _txtServerPath.Font = new Font("Segoe UI", 9.5f);
            _txtServerPath.Margin = new Padding(0, 0, 10, 0);
            _txtServerPath.AllowDrop = true;
            _txtServerPath.TextChanged += delegate { RefreshApiBadge(); };
            _txtServerPath.DragEnter += OnPathDragEnter;
            _txtServerPath.DragDrop += OnPathDragDrop;

            _btnBrowse = CreateStyledButton("Browse...", AccentButton, TextPrimary, 96, 30);
            _btnBrowse.Anchor = AnchorStyles.Right;
            _btnBrowse.Margin = new Padding(0);
            _btnBrowse.Click += OnBrowseClick;

            pathGrid.Controls.Add(lblFolder, 0, 0);
            pathGrid.Controls.Add(_txtServerPath, 1, 0);
            pathGrid.Controls.Add(_btnBrowse, 2, 0);
            pathCard.Controls.Add(pathGrid);

            // --- Row 1: Controls & Status ---
            Panel ctrlCard = new Panel();
            ctrlCard.Dock = DockStyle.Fill;
            ctrlCard.BackColor = BgPanel;
            ctrlCard.Padding = new Padding(12, 10, 12, 10);
            ctrlCard.Margin = new Padding(0, 0, 0, 10);
            ctrlCard.Height = 58;
            ctrlCard.Paint += DrawCardBorder;

            TableLayoutPanel ctrlGrid = new TableLayoutPanel();
            ctrlGrid.Dock = DockStyle.Fill;
            ctrlGrid.ColumnCount = 6;
            ctrlGrid.RowCount = 1;
            ctrlGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));     // Start
            ctrlGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));     // Save/Stop
            ctrlGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));     // Dot
            ctrlGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));     // Status text
            ctrlGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f)); // Uptime spacer
            ctrlGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));     // API Badge
            ctrlGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            _btnStart = CreateStyledButton("Start", AccentStart, Color.White, 110, 34);
            _btnStart.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _btnStart.Anchor = AnchorStyles.Left;
            _btnStart.Margin = new Padding(0, 0, 10, 0);
            _btnStart.Click += OnStartClick;

            _btnSaveStop = CreateStyledButton("Save / Stop", AccentDisabled, TextDisabled, 124, 34);
            _btnSaveStop.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _btnSaveStop.Anchor = AnchorStyles.Left;
            _btnSaveStop.Enabled = false;
            _btnSaveStop.Margin = new Padding(0, 0, 18, 0);
            _btnSaveStop.Click += OnSaveStopClick;

            _statusDot = new Panel();
            _statusDot.Size = new Size(12, 12);
            _statusDot.Anchor = AnchorStyles.Left;
            _statusDot.Margin = new Padding(0, 0, 8, 0);
            _statusDot.Paint += delegate(object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush brush = new SolidBrush(_dotColor))
                {
                    e.Graphics.FillEllipse(brush, 1, 1, 10, 10);
                }
            };

            _lblStatus = new Label();
            _lblStatus.Text = "Stopped";
            _lblStatus.ForeColor = TextPrimary;
            _lblStatus.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _lblStatus.AutoSize = true;
            _lblStatus.Anchor = AnchorStyles.Left;
            _lblStatus.Margin = new Padding(0, 0, 14, 0);

            _lblUptime = new Label();
            _lblUptime.Text = string.Empty;
            _lblUptime.ForeColor = TextMuted;
            _lblUptime.AutoSize = true;
            _lblUptime.Anchor = AnchorStyles.Left;

            _lblApiBadge = new Label();
            _lblApiBadge.Text = "Save API: --";
            _lblApiBadge.ForeColor = TextMuted;
            _lblApiBadge.Font = new Font("Segoe UI", 8.75f);
            _lblApiBadge.AutoSize = true;
            _lblApiBadge.Anchor = AnchorStyles.Right;
            _lblApiBadge.Margin = new Padding(8, 0, 0, 0);
            _toolTip.SetToolTip(
                _lblApiBadge,
                "Reads PalWorldSettings.ini to determine how Save / Stop saves your world.\n" +
                "Enable RESTAPIEnabled=True and set AdminPassword for guaranteed saves before shutdown.");

            ctrlGrid.Controls.Add(_btnStart, 0, 0);
            ctrlGrid.Controls.Add(_btnSaveStop, 1, 0);
            ctrlGrid.Controls.Add(_statusDot, 2, 0);
            ctrlGrid.Controls.Add(_lblStatus, 3, 0);
            ctrlGrid.Controls.Add(_lblUptime, 4, 0);
            ctrlGrid.Controls.Add(_lblApiBadge, 5, 0);
            ctrlCard.Controls.Add(ctrlGrid);

            // --- Row 2: PalWorldSettings.ini REST API Config Card (shown when INI exists) ---
            _iniCard = new Panel();
            _iniCard.Dock = DockStyle.Fill;
            _iniCard.BackColor = BgPanel;
            _iniCard.Padding = new Padding(12, 8, 12, 8);
            _iniCard.Margin = new Padding(0, 0, 0, 10);
            _iniCard.Height = 50;
            _iniCard.Visible = false;
            _iniCard.Paint += DrawCardBorder;

            TableLayoutPanel iniGrid = new TableLayoutPanel();
            iniGrid.Dock = DockStyle.Fill;
            iniGrid.ColumnCount = 8;
            iniGrid.RowCount = 1;
            iniGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));     // Admin Password label
            iniGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f)); // Password textbox
            iniGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));     // Show/Hide button
            iniGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));     // RESTAPIEnabled checkbox
            iniGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));     // Port label
            iniGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));     // Port textbox
            iniGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));     // Save button
            iniGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));     // Gear settings button
            iniGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            Label lblAdminPw = new Label();
            lblAdminPw.Text = "Admin Password:";
            lblAdminPw.ForeColor = TextPrimary;
            lblAdminPw.AutoSize = true;
            lblAdminPw.Anchor = AnchorStyles.Left;
            lblAdminPw.Margin = new Padding(0, 0, 8, 0);

            _txtAdminPassword = new TextBox();
            _txtAdminPassword.Dock = DockStyle.Fill;
            _txtAdminPassword.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            _txtAdminPassword.BackColor = BgConsole;
            _txtAdminPassword.ForeColor = TextPrimary;
            _txtAdminPassword.BorderStyle = BorderStyle.FixedSingle;
            _txtAdminPassword.Font = new Font("Segoe UI", 9.5f);
            _txtAdminPassword.UseSystemPasswordChar = true;
            _txtAdminPassword.Margin = new Padding(0, 0, 6, 0);
            _toolTip.SetToolTip(_txtAdminPassword, "AdminPassword in PalWorldSettings.ini (required for REST API Save / Stop)");

            _btnTogglePassword = CreateStyledButton("Show", AccentButton, TextPrimary, 54, 26);
            _btnTogglePassword.Font = new Font("Segoe UI", 8.25f);
            _btnTogglePassword.Anchor = AnchorStyles.Left;
            _btnTogglePassword.Margin = new Padding(0, 0, 16, 0);
            _btnTogglePassword.Click += delegate
            {
                bool show = _txtAdminPassword.UseSystemPasswordChar;
                _txtAdminPassword.UseSystemPasswordChar = !show;
                _btnTogglePassword.Text = show ? "Hide" : "Show";
            };

            _chkRestApiEnabled = new CheckBox();
            _chkRestApiEnabled.AutoSize = false;
            _chkRestApiEnabled.Size = new Size(148, 22);
            _chkRestApiEnabled.Anchor = AnchorStyles.Left;
            _chkRestApiEnabled.Margin = new Padding(0, 0, 14, 0);
            _chkRestApiEnabled.CheckedChanged += delegate { UpdateRestApiCheckboxStyle(); };
            _toolTip.SetToolTip(_chkRestApiEnabled, "RESTAPIEnabled in PalWorldSettings.ini");
            UpdateRestApiCheckboxStyle();

            Label lblRestPort = new Label();
            lblRestPort.Text = "Port:";
            lblRestPort.ForeColor = TextPrimary;
            lblRestPort.AutoSize = true;
            lblRestPort.Anchor = AnchorStyles.Left;
            lblRestPort.Margin = new Padding(0, 0, 6, 0);

            _txtRestApiPort = new TextBox();
            _txtRestApiPort.Width = 64;
            _txtRestApiPort.Anchor = AnchorStyles.Left;
            _txtRestApiPort.BackColor = BgConsole;
            _txtRestApiPort.ForeColor = TextPrimary;
            _txtRestApiPort.BorderStyle = BorderStyle.FixedSingle;
            _txtRestApiPort.Font = new Font("Segoe UI", 9.5f);
            _txtRestApiPort.Text = "8212";
            _txtRestApiPort.Margin = new Padding(0, 0, 14, 0);
            _toolTip.SetToolTip(_txtRestApiPort, "RESTAPIPort in PalWorldSettings.ini (default 8212)");

            _btnSaveIni = CreateStyledButton("Save", AccentSave, Color.White, 76, 28);
            _btnSaveIni.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            _btnSaveIni.Anchor = AnchorStyles.Right;
            _btnSaveIni.Margin = new Padding(0, 0, 8, 0);
            _btnSaveIni.Click += OnSaveIniClick;
            _toolTip.SetToolTip(_btnSaveIni, "Save AdminPassword, RESTAPIEnabled, and RESTAPIPort to PalWorldSettings.ini");

            _btnMoreSettings = CreateStyledButton(string.Empty, AccentButton, TextPrimary, 34, 28);
            _btnMoreSettings.Anchor = AnchorStyles.Right;
            _btnMoreSettings.Margin = new Padding(0);
            _btnMoreSettings.Paint += DrawGearIcon;
            _btnMoreSettings.Click += OnMoreSettingsClick;
            _toolTip.SetToolTip(_btnMoreSettings, "Configure all other PalWorldSettings.ini options");

            iniGrid.Controls.Add(lblAdminPw, 0, 0);
            iniGrid.Controls.Add(_txtAdminPassword, 1, 0);
            iniGrid.Controls.Add(_btnTogglePassword, 2, 0);
            iniGrid.Controls.Add(_chkRestApiEnabled, 3, 0);
            iniGrid.Controls.Add(lblRestPort, 4, 0);
            iniGrid.Controls.Add(_txtRestApiPort, 5, 0);
            iniGrid.Controls.Add(_btnSaveIni, 6, 0);
            iniGrid.Controls.Add(_btnMoreSettings, 7, 0);
            _iniCard.Controls.Add(iniGrid);

            // --- Row 3: Console Header Strip ---
            TableLayoutPanel cliHeader = new TableLayoutPanel();
            cliHeader.Dock = DockStyle.Fill;
            cliHeader.Margin = new Padding(0, 2, 0, 4);
            cliHeader.ColumnCount = 3;
            cliHeader.RowCount = 1;
            cliHeader.Height = 24;
            cliHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            cliHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            cliHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            Label lblCliTitle = new Label();
            lblCliTitle.Text = "SERVER CONSOLE";
            lblCliTitle.ForeColor = TextMuted;
            lblCliTitle.Font = new Font("Segoe UI", 8.25f, FontStyle.Bold);
            lblCliTitle.AutoSize = true;
            lblCliTitle.Anchor = AnchorStyles.Left;

            _chkAutoScroll = new CheckBox();
            _chkAutoScroll.Text = "Auto-scroll";
            _chkAutoScroll.ForeColor = TextMuted;
            _chkAutoScroll.Font = new Font("Segoe UI", 8.5f);
            _chkAutoScroll.Checked = true;
            _chkAutoScroll.AutoSize = true;
            _chkAutoScroll.Anchor = AnchorStyles.Right;
            _chkAutoScroll.Margin = new Padding(0, 0, 12, 0);

            _btnClearLog = CreateStyledButton("Clear", AccentButton, TextPrimary, 60, 22);
            _btnClearLog.Font = new Font("Segoe UI", 8.25f);
            _btnClearLog.Anchor = AnchorStyles.Right;
            _btnClearLog.Margin = new Padding(0);
            _btnClearLog.Click += delegate
            {
                _rtbConsole.Clear();
                _consoleLineCount = 0;
            };

            cliHeader.Controls.Add(lblCliTitle, 0, 0);
            cliHeader.Controls.Add(_chkAutoScroll, 1, 0);
            cliHeader.Controls.Add(_btnClearLog, 2, 0);

            // --- Row 3: Embedded CLI Output ---
            Panel cliFrame = new Panel();
            cliFrame.Dock = DockStyle.Fill;
            cliFrame.BackColor = BgConsole;
            cliFrame.Padding = new Padding(8, 6, 8, 6);
            cliFrame.Margin = new Padding(0);
            cliFrame.Paint += DrawCardBorder;

            _rtbConsole = new RichTextBox();
            _rtbConsole.Dock = DockStyle.Fill;
            _rtbConsole.BackColor = BgConsole;
            _rtbConsole.ForeColor = LogOutputColor;
            _rtbConsole.BorderStyle = BorderStyle.None;
            _rtbConsole.ReadOnly = true;
            _rtbConsole.DetectUrls = false;
            _rtbConsole.WordWrap = true;
            _rtbConsole.ScrollBars = RichTextBoxScrollBars.Vertical;
            _rtbConsole.Font = new Font("Consolas", 9.5f, FontStyle.Regular);

            cliFrame.Controls.Add(_rtbConsole);

            root.Controls.Add(pathCard, 0, 0);
            root.Controls.Add(_iniCard, 0, 1);
            root.Controls.Add(ctrlCard, 0, 2);
            root.Controls.Add(cliHeader, 0, 3);
            root.Controls.Add(cliFrame, 0, 4);
            Controls.Add(root);

            DragEnter += OnPathDragEnter;
            DragDrop += OnPathDragDrop;
            FormClosing += OnMainFormClosing;

            _uptimeTimer = new Timer();
            _uptimeTimer.Interval = 1000;
            _uptimeTimer.Tick += OnUptimeTick;
        }

        private void LoadInitialSettings()
        {
            if (!string.IsNullOrEmpty(_settings.ServerDirectory))
            {
                _txtServerPath.Text = _settings.ServerDirectory;
            }
            else
            {
                // Auto-fill if launcher is placed inside a PalServer folder
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                PalServerPaths localCheck = PalServerPaths.Resolve(baseDir);
                if (localCheck.IsValid)
                {
                    _txtServerPath.Text = localCheck.RootDirectory;
                }
            }

            RefreshApiBadge();
            AppendConsoleLine("[Launcher] Ready. Select your Palworld Dedicated Server folder and click Start.", LogLauncherColor);
        }

        private void OnBrowseClick(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dlg = new FolderBrowserDialog())
            {
                dlg.Description = "Select your Palworld Dedicated Server folder (containing PalServer.exe)";
                dlg.ShowNewFolderButton = false;

                if (!string.IsNullOrWhiteSpace(_txtServerPath.Text) && Directory.Exists(_txtServerPath.Text.Trim()))
                {
                    dlg.SelectedPath = _txtServerPath.Text.Trim();
                }

                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    PalServerPaths resolved = PalServerPaths.Resolve(dlg.SelectedPath);
                    string chosenPath = resolved.IsValid ? resolved.RootDirectory : dlg.SelectedPath;
                    _txtServerPath.Text = chosenPath;
                    _settings.ServerDirectory = chosenPath;
                    _settings.Save();
                    RefreshApiBadge();
                }
            }
        }

        private void OnStartClick(object sender, EventArgs e)
        {
            string inputPath = _txtServerPath.Text.Trim();
            PalServerPaths paths = PalServerPaths.Resolve(inputPath);
            if (!paths.IsValid)
            {
                AppendConsoleLine("[Launcher] " + paths.ErrorMessage, LogErrorColor);
                MessageBox.Show(this, paths.ErrorMessage, "Server Not Found", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _settings.ServerDirectory = paths.RootDirectory;
            _settings.Save();

            if (!string.Equals(_txtServerPath.Text, paths.RootDirectory, StringComparison.OrdinalIgnoreCase))
            {
                _txtServerPath.Text = paths.RootDirectory;
            }

            RefreshApiBadge();

            string err;
            if (!_controller.Start(paths, out err))
            {
                MessageBox.Show(this, err, "Failed to Start Server", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnSaveStopClick(object sender, EventArgs e)
        {
            _controller.SaveAndStop();
        }

        private void OnControllerLogReceived(string message, LogLevel level)
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }

            Color color;
            switch (level)
            {
                case LogLevel.Warning:
                    color = LogWarningColor;
                    break;
                case LogLevel.Error:
                    color = LogErrorColor;
                    break;
                case LogLevel.Launcher:
                    color = LogLauncherColor;
                    break;
                case LogLevel.Success:
                    color = LogSuccessColor;
                    break;
                default:
                    color = LogOutputColor;
                    break;
            }

            try
            {
                BeginInvoke(new Action(delegate
                {
                    AppendConsoleLine(message, color);
                }));
            }
            catch
            {
            }
        }

        private void OnControllerStateChanged(ServerState state, int pid)
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }

            try
            {
                BeginInvoke(new Action(delegate
                {
                    ApplyStateUi(state, pid);
                    if (state == ServerState.Stopped && _closeAfterStop)
                    {
                        _closeAfterStop = false;
                        Close();
                    }
                }));
            }
            catch
            {
            }
        }

        private void OnForceKillPromptNeeded(string message)
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }

            try
            {
                BeginInvoke(new Action(delegate
                {
                    DialogResult dr = MessageBox.Show(
                        this,
                        message,
                        "Server Shutdown Timeout",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Warning);

                    if (dr == DialogResult.Yes)
                    {
                        _controller.ForceKill();
                    }
                }));
            }
            catch
            {
            }
        }

        private void ApplyStateUi(ServerState state, int pid)
        {
            switch (state)
            {
                case ServerState.Stopped:
                    _dotColor = Color.FromArgb(130, 138, 152);
                    _lblStatus.Text = "Stopped";
                    _lblUptime.Text = string.Empty;
                    _uptimeTimer.Stop();

                    _txtServerPath.Enabled = true;
                    _btnBrowse.Enabled = true;
                    SetButtonStyle(_btnBrowse, AccentButton, TextPrimary);

                    _btnStart.Enabled = true;
                    SetButtonStyle(_btnStart, AccentStart, Color.White);

                    _btnSaveStop.Enabled = false;
                    SetButtonStyle(_btnSaveStop, AccentDisabled, TextDisabled);
                    RefreshApiBadge();
                    break;

                case ServerState.Starting:
                    _dotColor = Color.FromArgb(229, 192, 123);
                    _lblStatus.Text = "Starting...";
                    _lblUptime.Text = string.Empty;
                    _uptimeTimer.Start();

                    _txtServerPath.Enabled = false;
                    _btnBrowse.Enabled = false;
                    SetButtonStyle(_btnBrowse, AccentDisabled, TextDisabled);

                    _btnStart.Enabled = false;
                    SetButtonStyle(_btnStart, AccentDisabled, TextDisabled);

                    _btnSaveStop.Enabled = true;
                    SetButtonStyle(_btnSaveStop, AccentStop, Color.White);
                    break;

                case ServerState.Running:
                    _dotColor = Color.FromArgb(63, 185, 80);
                    _lblStatus.Text = pid > 0 ? string.Format("Running (PID {0})", pid) : "Running";
                    _uptimeTimer.Start();

                    _txtServerPath.Enabled = false;
                    _btnBrowse.Enabled = false;
                    SetButtonStyle(_btnBrowse, AccentDisabled, TextDisabled);

                    _btnStart.Enabled = false;
                    SetButtonStyle(_btnStart, AccentDisabled, TextDisabled);

                    _btnSaveStop.Enabled = true;
                    SetButtonStyle(_btnSaveStop, AccentStop, Color.White);
                    break;

                case ServerState.Stopping:
                    _dotColor = Color.FromArgb(240, 136, 62);
                    _lblStatus.Text = "Saving & Stopping...";

                    _btnStart.Enabled = false;
                    SetButtonStyle(_btnStart, AccentDisabled, TextDisabled);

                    _btnSaveStop.Enabled = false;
                    SetButtonStyle(_btnSaveStop, AccentDisabled, TextDisabled);
                    break;
            }

            _statusDot.Invalidate();
        }

        private void OnUptimeTick(object sender, EventArgs e)
        {
            if (!_controller.IsRunning)
            {
                _lblUptime.Text = string.Empty;
                return;
            }
            TimeSpan up = _controller.Uptime;
            _lblUptime.Text = string.Format("Uptime {0:00}:{1:00}:{2:00}", (int)up.TotalHours, up.Minutes, up.Seconds);
        }

        private void OnMoreSettingsClick(object sender, EventArgs e)
        {
            PalServerPaths paths = PalServerPaths.Resolve(_txtServerPath.Text);
            if (!paths.IsValid || !File.Exists(paths.IniPath))
            {
                MessageBox.Show(
                    this,
                    "PalWorldSettings.ini was not found in \\Pal\\Saved\\Config\\WindowsServer\\.",
                    "Settings Not Found",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                RefreshApiBadge();
                return;
            }

            using (SettingsForm dlg = new SettingsForm(paths.IniPath, _controller.IsRunning, Icon))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK && dlg.SettingsSaved)
                {
                    _loadedIniPath = string.Empty;
                    RefreshApiBadge();
                    AppendConsoleLine("[Launcher] Saved updated settings to PalWorldSettings.ini.", LogSuccessColor);
                    if (_controller.IsRunning)
                    {
                        AppendConsoleLine("[Launcher] Restart the server for the new PalWorldSettings.ini values to take effect.", LogWarningColor);
                    }
                }
            }
        }

        private static void DrawGearIcon(object sender, PaintEventArgs e)
        {
            Control c = sender as Control;
            if (c == null)
            {
                return;
            }

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float cx = c.Width / 2f;
            float cy = c.Height / 2f;
            float outerR = 7.4f;
            float innerR = 5.2f;
            float holeR = 2.6f;
            int teeth = 8;

            Color iconColor = c.Enabled ? TextPrimary : TextDisabled;

            using (GraphicsPath gear = new GraphicsPath())
            {
                int steps = teeth * 4;
                PointF[] pts = new PointF[steps];
                for (int i = 0; i < steps; i++)
                {
                    double angle = (Math.PI * 2.0 * i) / steps;
                    int mod = i % 4;
                    float r = (mod == 1 || mod == 2) ? outerR : innerR;
                    pts[i] = new PointF(cx + (float)(Math.Cos(angle) * r), cy + (float)(Math.Sin(angle) * r));
                }
                gear.AddPolygon(pts);

                using (SolidBrush brush = new SolidBrush(iconColor))
                {
                    g.FillPath(brush, gear);
                }
            }

            using (SolidBrush holeBrush = new SolidBrush(c.BackColor))
            {
                g.FillEllipse(holeBrush, cx - holeR, cy - holeR, holeR * 2f, holeR * 2f);
            }
        }

        private void OnSaveIniClick(object sender, EventArgs e)
        {
            PalServerPaths paths = PalServerPaths.Resolve(_txtServerPath.Text);
            if (!paths.IsValid || !File.Exists(paths.IniPath))
            {
                MessageBox.Show(
                    this,
                    "PalWorldSettings.ini was not found in \\Pal\\Saved\\Config\\WindowsServer\\.",
                    "Settings Not Found",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                RefreshApiBadge();
                return;
            }

            int port;
            if (!int.TryParse(_txtRestApiPort.Text.Trim(), out port) || port < 1 || port > 65535)
            {
                MessageBox.Show(
                    this,
                    "Please enter a valid REST API port between 1 and 65535.",
                    "Invalid Port",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                _txtRestApiPort.Focus();
                return;
            }

            string password = _txtAdminPassword.Text;
            bool enabled = _chkRestApiEnabled.Checked;

            string err;
            if (!PalWorldIniSettings.SaveRestApiSettings(paths.IniPath, password, enabled, port, out err))
            {
                AppendConsoleLine("[Launcher] Failed to save PalWorldSettings.ini: " + err, LogErrorColor);
                MessageBox.Show(
                    this,
                    "Failed to save PalWorldSettings.ini:\n" + err,
                    "Save Failed",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            _loadedIniPath = string.Empty; // Force refresh from saved file
            RefreshApiBadge();

            if (enabled && string.IsNullOrEmpty(password))
            {
                AppendConsoleLine("[Launcher] Saved REST API settings, but AdminPassword is empty (REST API requires a password).", LogWarningColor);
            }
            else
            {
                AppendConsoleLine("[Launcher] Saved AdminPassword, RESTAPIEnabled, and RESTAPIPort to PalWorldSettings.ini.", LogSuccessColor);
            }

            if (_controller.IsRunning)
            {
                AppendConsoleLine("[Launcher] Restart the server for the new PalWorldSettings.ini values to take effect.", LogWarningColor);
            }
        }

        private void UpdateRestApiCheckboxStyle()
        {
            if (_chkRestApiEnabled.Checked)
            {
                _chkRestApiEnabled.Text = "REST API Enabled";
                _chkRestApiEnabled.ForeColor = LogSuccessColor;
            }
            else
            {
                _chkRestApiEnabled.Text = "REST API Disabled";
                _chkRestApiEnabled.ForeColor = LogErrorColor;
            }
        }

        private void RefreshApiBadge()
        {
            PalServerPaths paths = PalServerPaths.Resolve(_txtServerPath.Text);
            if (!paths.IsValid)
            {
                _lblApiBadge.Text = "Save API: Select valid folder";
                _lblApiBadge.ForeColor = TextMuted;
                _iniCard.Visible = false;
                _loadedIniPath = string.Empty;
                return;
            }

            PalWorldIniSettings ini = PalWorldIniSettings.LoadFromFile(paths.IniPath);
            _lblApiBadge.Text = ini.GetApiSummary();
            if (ini.CanUseRestApi)
            {
                _lblApiBadge.ForeColor = LogSuccessColor;
            }
            else if (ini.CanUseRcon)
            {
                _lblApiBadge.ForeColor = LogWarningColor;
            }
            else
            {
                _lblApiBadge.ForeColor = TextMuted;
            }

            if (ini.FileFound)
            {
                if (!string.Equals(_loadedIniPath, paths.IniPath, StringComparison.OrdinalIgnoreCase))
                {
                    _txtAdminPassword.Text = ini.AdminPassword;
                    _chkRestApiEnabled.Checked = ini.RestApiEnabled;
                    UpdateRestApiCheckboxStyle();
                    _txtRestApiPort.Text = ini.RestApiPort.ToString();
                    _loadedIniPath = paths.IniPath;
                }
                _iniCard.Visible = true;
            }
            else
            {
                _iniCard.Visible = false;
                _loadedIniPath = string.Empty;
            }
        }

        private void AppendConsoleLine(string text, Color color)
        {
            if (_consoleLineCount >= MaxConsoleLines)
            {
                // Trim oldest 500 lines to keep memory and rendering fast
                int cutIndex = _rtbConsole.GetFirstCharIndexFromLine(500);
                if (cutIndex > 0)
                {
                    _rtbConsole.ReadOnly = false;
                    _rtbConsole.Select(0, cutIndex);
                    _rtbConsole.SelectedText = string.Empty;
                    _rtbConsole.ReadOnly = true;
                    _consoleLineCount -= 500;
                }
            }

            _rtbConsole.SelectionStart = _rtbConsole.TextLength;
            _rtbConsole.SelectionLength = 0;
            _rtbConsole.SelectionColor = color;
            _rtbConsole.AppendText(text + Environment.NewLine);
            _rtbConsole.SelectionColor = LogOutputColor;
            _consoleLineCount++;

            if (_chkAutoScroll.Checked)
            {
                _rtbConsole.SelectionStart = _rtbConsole.TextLength;
                _rtbConsole.ScrollToCaret();
            }
        }

        private void OnPathDragEnter(object sender, DragEventArgs e)
        {
            if (_controller.IsRunning)
            {
                e.Effect = DragDropEffects.None;
                return;
            }
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effect = DragDropEffects.Copy;
            }
        }

        private void OnPathDragDrop(object sender, DragEventArgs e)
        {
            if (_controller.IsRunning)
            {
                return;
            }
            string[] items = (string[])e.Data.GetData(DataFormats.FileDrop);
            if (items != null && items.Length > 0)
            {
                PalServerPaths resolved = PalServerPaths.Resolve(items[0]);
                string chosen = resolved.IsValid ? resolved.RootDirectory : items[0];
                _txtServerPath.Text = chosen;
                _settings.ServerDirectory = chosen;
                _settings.Save();
                RefreshApiBadge();
            }
        }

        private void OnMainFormClosing(object sender, FormClosingEventArgs e)
        {
            if (_controller.IsRunning)
            {
                e.Cancel = true;
                if (_controller.State == ServerState.Stopping)
                {
                    _closeAfterStop = true;
                    return;
                }

                DialogResult dr = MessageBox.Show(
                    this,
                    "The Palworld server is currently running.\n\nDo you want to Save & Stop the server before exiting?",
                    "Server Running",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);

                if (dr == DialogResult.Yes)
                {
                    _closeAfterStop = true;
                    _controller.SaveAndStop();
                }
            }
            else
            {
                _controller.Dispose();
            }
        }

        private static Button CreateStyledButton(string text, Color backColor, Color foreColor, int width, int height)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.Size = new Size(width, height);
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.BackColor = backColor;
            btn.ForeColor = foreColor;
            btn.UseVisualStyleBackColor = false;
            btn.Cursor = Cursors.Hand;
            btn.Paint += delegate(object s, PaintEventArgs e)
            {
                Button b = (Button)s;
                if (!b.Enabled)
                {
                    using (SolidBrush bg = new SolidBrush(b.BackColor))
                    {
                        e.Graphics.FillRectangle(bg, b.ClientRectangle);
                    }
                    TextRenderer.DrawText(
                        e.Graphics,
                        b.Text,
                        b.Font,
                        b.ClientRectangle,
                        TextDisabled,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                }
            };
            return btn;
        }

        private static void SetButtonStyle(Button btn, Color backColor, Color foreColor)
        {
            btn.BackColor = backColor;
            btn.ForeColor = foreColor;
            btn.Cursor = btn.Enabled ? Cursors.Hand : Cursors.Default;
        }

        private static void DrawCardBorder(object sender, PaintEventArgs e)
        {
            Control c = sender as Control;
            if (c == null)
            {
                return;
            }
            using (Pen pen = new Pen(BorderColor))
            {
                e.Graphics.DrawRectangle(pen, 0, 0, c.Width - 1, c.Height - 1);
            }
        }

        private static Icon LoadAppIcon()
        {
            try
            {
                Icon exeIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (exeIcon != null)
                {
                    return exeIcon;
                }
            }
            catch
            {
            }
            return CreateAppIcon();
        }

        private static Icon CreateAppIcon()
        {
            using (Bitmap bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                using (SolidBrush bg = new SolidBrush(Color.FromArgb(26, 36, 54)))
                {
                    g.FillEllipse(bg, 1, 1, 30, 30);
                }
                using (Pen ring = new Pen(Color.FromArgb(72, 180, 232), 2.5f))
                {
                    g.DrawEllipse(ring, 2, 2, 28, 28);
                }
                using (Font f = new Font("Consolas", 11f, FontStyle.Bold))
                using (SolidBrush fg = new SolidBrush(Color.FromArgb(152, 224, 255)))
                {
                    StringFormat sf = new StringFormat();
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(">_", f, fg, new RectangleF(0, 1, 32, 30), sf);
                }

                return Icon.FromHandle(bmp.GetHicon());
            }
        }
    }
}

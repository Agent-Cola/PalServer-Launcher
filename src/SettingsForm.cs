using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PalServerLauncher
{
    public class ToggleSwitch : Control
    {
        private bool _checked;

        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked != value)
                {
                    _checked = value;
                    Invalidate();
                    EventHandler handler = CheckedChanged;
                    if (handler != null)
                    {
                        handler(this, EventArgs.Empty);
                    }
                }
            }
        }

        public ToggleSwitch()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint,
                true);
            Size = new Size(74, 26);
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            Checked = !Checked;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                Checked = !Checked;
                e.Handled = true;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Color.FromArgb(32, 36, 44));

            int h = Height - 2;
            int w = Width - 2;
            Rectangle track = new Rectangle(1, 1, w, h);

            Color trackColor = _checked ? Color.FromArgb(46, 160, 67) : Color.FromArgb(148, 52, 54);
            Color textColor = Color.White;

            using (GraphicsPath path = CreateRoundedRect(track, h / 2))
            using (SolidBrush bg = new SolidBrush(trackColor))
            {
                g.FillPath(bg, path);
            }

            if (Focused)
            {
                using (GraphicsPath focusPath = CreateRoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), (h + 2) / 2))
                using (Pen pen = new Pen(Color.FromArgb(97, 175, 239), 1f))
                {
                    g.DrawPath(pen, focusPath);
                }
            }

            int knobSize = h - 6;
            int knobX = _checked ? (track.Right - knobSize - 3) : (track.Left + 3);
            int knobY = track.Top + 3;

            using (SolidBrush knobBrush = new SolidBrush(Color.White))
            {
                g.FillEllipse(knobBrush, knobX, knobY, knobSize, knobSize);
            }

            string label = _checked ? "ON" : "OFF";
            Rectangle textRect = _checked
                ? new Rectangle(track.Left + 6, track.Top, knobX - track.Left - 8, track.Height)
                : new Rectangle(knobX + knobSize + 2, track.Top, track.Right - (knobX + knobSize) - 8, track.Height);

            using (Font f = new Font("Segoe UI", 8f, FontStyle.Bold))
            {
                TextRenderer.DrawText(
                    g,
                    label,
                    f,
                    textRect,
                    textColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
        }

        private static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    public class SettingsForm : Form
    {
        private class SettingRowItem
        {
            public SettingDef Def;
            public string InitialValue;
            public bool WasPresentInIni;
            public Panel RowPanel;
            public Control Editor;
            public string SearchText;
        }

        private class CategoryGroup
        {
            public string Name;
            public Panel HeaderPanel;
            public List<SettingRowItem> Rows;

            public CategoryGroup(string name)
            {
                Name = name;
                Rows = new List<SettingRowItem>();
            }
        }

        // Palette matching MainForm
        private static readonly Color BgWindow = Color.FromArgb(24, 27, 33);
        private static readonly Color BgPanel = Color.FromArgb(32, 36, 44);
        private static readonly Color BgRowAlt = Color.FromArgb(28, 32, 39);
        private static readonly Color BgInput = Color.FromArgb(14, 17, 22);
        private static readonly Color BorderColor = Color.FromArgb(50, 56, 68);
        private static readonly Color TextPrimary = Color.FromArgb(230, 234, 242);
        private static readonly Color TextMuted = Color.FromArgb(142, 152, 168);
        private static readonly Color TextKey = Color.FromArgb(110, 148, 194);
        private static readonly Color AccentSave = Color.FromArgb(47, 129, 247);
        private static readonly Color AccentButton = Color.FromArgb(52, 59, 73);
        private static readonly Color AccentCategory = Color.FromArgb(97, 175, 239);

        private readonly string _iniPath;
        private readonly bool _serverRunning;
        private readonly List<SettingRowItem> _allRows = new List<SettingRowItem>();
        private readonly Dictionary<string, SettingRowItem> _rowLookup = new Dictionary<string, SettingRowItem>(StringComparer.OrdinalIgnoreCase);
        private readonly List<CategoryGroup> _groups = new List<CategoryGroup>();
        private bool _isUpdatingDifficulty;

        private TextBox _txtSearch;
        private Panel _scrollHost;
        private TableLayoutPanel _contentTable;
        private Label _lblFooterInfo;
        private Button _btnSave;
        private Button _btnCancel;

        public bool SettingsSaved { get; private set; }

        public SettingsForm(string iniPath, bool serverRunning, Icon appIcon)
        {
            _iniPath = iniPath;
            _serverRunning = serverRunning;

            Text = "PalWorldSettings.ini Configuration";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(860, 650);
            MinimumSize = new Size(680, 480);
            BackColor = BgWindow;
            ForeColor = TextPrimary;
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            ShowInTaskbar = false;
            if (appIcon != null)
            {
                Icon = appIcon;
            }

            InitializeLayout();
            LoadSettingsIntoUi();
        }

        private void InitializeLayout()
        {
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.Padding = new Padding(14);
            root.ColumnCount = 1;
            root.RowCount = 3;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));     // Header + search
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f)); // Scrollable list
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));     // Footer Save / Cancel

            // --- Header ---
            Panel headerCard = new Panel();
            headerCard.Dock = DockStyle.Fill;
            headerCard.BackColor = BgPanel;
            headerCard.Padding = new Padding(12, 10, 12, 10);
            headerCard.Margin = new Padding(0, 0, 0, 10);
            headerCard.Height = 62;
            headerCard.Paint += DrawCardBorder;

            Panel headerInner = new Panel();
            headerInner.Dock = DockStyle.Fill;
            headerInner.BackColor = BgPanel;

            Panel searchSlot = new Panel();
            searchSlot.Dock = DockStyle.Right;
            searchSlot.Width = 240;
            searchSlot.BackColor = BgPanel;

            Panel searchBoxWrap = new Panel();
            searchBoxWrap.Size = new Size(230, 30);
            searchBoxWrap.Location = new Point(10, 6);
            searchBoxWrap.Anchor = AnchorStyles.Right | AnchorStyles.Top;
            searchBoxWrap.BackColor = BgInput;
            searchBoxWrap.Padding = new Padding(8, 5, 8, 4);
            searchBoxWrap.Paint += DrawCardBorder;

            Label lblFilter = new Label();
            lblFilter.Text = "Filter:";
            lblFilter.ForeColor = TextMuted;
            lblFilter.Font = new Font("Segoe UI", 8.5f);
            lblFilter.Dock = DockStyle.Left;
            lblFilter.Width = 38;
            lblFilter.TextAlign = ContentAlignment.MiddleLeft;
            lblFilter.UseMnemonic = false;

            _txtSearch = new TextBox();
            _txtSearch.Dock = DockStyle.Fill;
            _txtSearch.BackColor = BgInput;
            _txtSearch.ForeColor = TextPrimary;
            _txtSearch.BorderStyle = BorderStyle.None;
            _txtSearch.Font = new Font("Segoe UI", 9.25f);
            _txtSearch.TextChanged += delegate { ApplyFilter(); };

            searchBoxWrap.Controls.Add(_txtSearch);
            searchBoxWrap.Controls.Add(lblFilter);
            searchSlot.Controls.Add(searchBoxWrap);

            Panel titleStack = new Panel();
            titleStack.Dock = DockStyle.Fill;
            titleStack.BackColor = BgPanel;

            Label lblTitle = new Label();
            lblTitle.Text = "Server Settings (PalWorldSettings.ini)";
            lblTitle.ForeColor = TextPrimary;
            lblTitle.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
            lblTitle.AutoSize = true;
            lblTitle.Location = new Point(0, 0);
            lblTitle.UseMnemonic = false;

            Label lblSubtitle = new Label();
            lblSubtitle.Text = "Admin Password, REST API Enabled, and REST API Port are managed in the main quick config bar.";
            lblSubtitle.ForeColor = TextMuted;
            lblSubtitle.Font = new Font("Segoe UI", 8.5f);
            lblSubtitle.AutoSize = true;
            lblSubtitle.Location = new Point(0, 22);
            lblSubtitle.UseMnemonic = false;

            titleStack.Controls.Add(lblTitle);
            titleStack.Controls.Add(lblSubtitle);

            headerInner.Controls.Add(titleStack);
            headerInner.Controls.Add(searchSlot);
            headerCard.Controls.Add(headerInner);

            // --- Scrollable Settings Area ---
            Panel listFrame = new Panel();
            listFrame.Dock = DockStyle.Fill;
            listFrame.BackColor = BgPanel;
            listFrame.Padding = new Padding(1);
            listFrame.Margin = new Padding(0, 0, 0, 10);
            listFrame.Paint += DrawCardBorder;

            _scrollHost = new Panel();
            _scrollHost.Dock = DockStyle.Fill;
            _scrollHost.AutoScroll = true;
            _scrollHost.BackColor = BgPanel;

            _contentTable = new TableLayoutPanel();
            _contentTable.ColumnCount = 1;
            _contentTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            _contentTable.AutoSize = true;
            _contentTable.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            _contentTable.Location = new Point(0, 0);
            _contentTable.BackColor = BgPanel;
            _contentTable.Margin = new Padding(0);
            _contentTable.Padding = new Padding(0, 0, 0, 8);

            _scrollHost.Controls.Add(_contentTable);
            _scrollHost.Resize += delegate { SyncContentWidth(); };
            listFrame.Controls.Add(_scrollHost);

            // --- Footer ---
            Panel footer = new Panel();
            footer.Dock = DockStyle.Fill;
            footer.Height = 42;
            footer.Margin = new Padding(0);

            TableLayoutPanel footerGrid = new TableLayoutPanel();
            footerGrid.Dock = DockStyle.Fill;
            footerGrid.ColumnCount = 3;
            footerGrid.RowCount = 1;
            footerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            footerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            footerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            _lblFooterInfo = new Label();
            _lblFooterInfo.ForeColor = TextMuted;
            _lblFooterInfo.Font = new Font("Segoe UI", 8.75f);
            _lblFooterInfo.AutoSize = true;
            _lblFooterInfo.Anchor = AnchorStyles.Left;

            _btnCancel = CreateButton("Cancel", AccentButton, TextPrimary, 96, 34);
            _btnCancel.Anchor = AnchorStyles.Right;
            _btnCancel.Margin = new Padding(0, 0, 10, 0);
            _btnCancel.DialogResult = DialogResult.Cancel;

            _btnSave = CreateButton("Save", AccentSave, Color.White, 106, 34);
            _btnSave.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _btnSave.Anchor = AnchorStyles.Right;
            _btnSave.Margin = new Padding(0);
            _btnSave.Click += OnSaveClick;

            footerGrid.Controls.Add(_lblFooterInfo, 0, 0);
            footerGrid.Controls.Add(_btnCancel, 1, 0);
            footerGrid.Controls.Add(_btnSave, 2, 0);
            footer.Controls.Add(footerGrid);

            root.Controls.Add(headerCard, 0, 0);
            root.Controls.Add(listFrame, 0, 1);
            root.Controls.Add(footer, 0, 2);
            Controls.Add(root);

            CancelButton = _btnCancel;
        }

        private void LoadSettingsIntoUi()
        {
            Dictionary<string, string> iniValues;
            string loadErr;
            if (!PalWorldIniSettings.LoadAllOptions(_iniPath, out iniValues, out loadErr))
            {
                MessageBox.Show(
                    this,
                    "Could not read PalWorldSettings.ini:\n" + loadErr,
                    "Read Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }

            List<SettingDef> orderedDefs = new List<SettingDef>(SettingsSchema.All);
            Dictionary<string, SettingDef> known = SettingsSchema.BuildLookup();

            // Automatically include any extra/future keys present in the user's INI under "Other"
            foreach (KeyValuePair<string, string> pair in iniValues)
            {
                if (SettingsSchema.IsQuickConfigKey(pair.Key) || known.ContainsKey(pair.Key))
                {
                    continue;
                }

                bool looksBool = string.Equals(pair.Value, "True", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(pair.Value, "False", StringComparison.OrdinalIgnoreCase);

                SettingDef extra = new SettingDef(
                    pair.Key,
                    "Other",
                    pair.Key,
                    "Custom or newer setting detected in PalWorldSettings.ini.",
                    looksBool ? SettingControlType.Toggle : SettingControlType.Text,
                    looksBool ? SettingValueFormat.Bool : SettingValueFormat.Unquoted,
                    pair.Value,
                    null);
                orderedDefs.Add(extra);
            }

            _contentTable.SuspendLayout();
            _contentTable.Controls.Clear();
            _contentTable.RowStyles.Clear();
            _contentTable.RowCount = 0;
            _allRows.Clear();
            _rowLookup.Clear();
            _groups.Clear();

            Dictionary<string, CategoryGroup> groupMap = new Dictionary<string, CategoryGroup>(StringComparer.OrdinalIgnoreCase);

            foreach (SettingDef def in orderedDefs)
            {
                if (SettingsSchema.IsQuickConfigKey(def.Key))
                {
                    continue;
                }

                CategoryGroup group;
                if (!groupMap.TryGetValue(def.Category, out group))
                {
                    group = new CategoryGroup(def.Category);
                    group.HeaderPanel = CreateCategoryHeader(def.Category);
                    groupMap[def.Category] = group;
                    _groups.Add(group);

                    AddTableRow(group.HeaderPanel);
                }

                string val;
                bool present = iniValues.TryGetValue(def.Key, out val);
                if (!present)
                {
                    val = def.DefaultValue;
                }

                bool alt = (group.Rows.Count % 2) == 1;
                SettingRowItem item = CreateSettingRow(def, val, present, alt);
                group.Rows.Add(item);
                _allRows.Add(item);
                _rowLookup[def.Key] = item;

                AddTableRow(item.RowPanel);
            }

            WireDifficultyHandlers();

            _contentTable.ResumeLayout();
            SyncContentWidth();
            UpdateFooterText(_allRows.Count);
        }

        private void WireDifficultyHandlers()
        {
            SettingRowItem diffItem;
            if (_rowLookup.TryGetValue("Difficulty", out diffItem))
            {
                ComboBox diffCombo = diffItem.Editor as ComboBox;
                if (diffCombo != null)
                {
                    diffCombo.SelectedIndexChanged += OnDifficultySelectionChanged;
                }
            }

            foreach (SettingRowItem item in _allRows)
            {
                if (!DifficultyPresets.IsPresetKey(item.Def.Key))
                {
                    continue;
                }

                if (item.Def.ControlType == SettingControlType.Toggle)
                {
                    ToggleSwitch toggle = (ToggleSwitch)item.Editor;
                    toggle.CheckedChanged += OnPresetSettingChanged;
                }
                else if (item.Def.ControlType == SettingControlType.Dropdown)
                {
                    ComboBox combo = (ComboBox)item.Editor;
                    combo.SelectedIndexChanged += OnPresetSettingChanged;
                }
                else
                {
                    TextBox txt = (TextBox)item.Editor;
                    txt.TextChanged += OnPresetSettingChanged;
                }
            }
        }

        private void OnDifficultySelectionChanged(object sender, EventArgs e)
        {
            if (_isUpdatingDifficulty)
            {
                return;
            }

            ComboBox combo = sender as ComboBox;
            if (combo == null || combo.SelectedItem == null)
            {
                return;
            }

            string selected = combo.SelectedItem.ToString();
            Dictionary<string, string> preset;
            if (!DifficultyPresets.TryGetPreset(selected, out preset))
            {
                // "None" means custom — leave all current values untouched
                return;
            }

            _isUpdatingDifficulty = true;
            try
            {
                foreach (KeyValuePair<string, string> pair in preset)
                {
                    SettingRowItem row;
                    if (_rowLookup.TryGetValue(pair.Key, out row))
                    {
                        SetEditorValue(row, pair.Value);
                    }
                }
            }
            finally
            {
                _isUpdatingDifficulty = false;
            }
        }

        private void OnPresetSettingChanged(object sender, EventArgs e)
        {
            if (_isUpdatingDifficulty)
            {
                return;
            }

            SettingRowItem diffItem;
            if (!_rowLookup.TryGetValue("Difficulty", out diffItem))
            {
                return;
            }

            ComboBox diffCombo = diffItem.Editor as ComboBox;
            if (diffCombo == null)
            {
                return;
            }

            Dictionary<string, string> current = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (SettingRowItem item in _allRows)
            {
                if (DifficultyPresets.IsPresetKey(item.Def.Key))
                {
                    current[item.Def.Key] = GetEditorValue(item);
                }
            }

            string detected = DifficultyPresets.DetectMatchingDifficulty(current);

            _isUpdatingDifficulty = true;
            try
            {
                SelectComboValue(diffCombo, detected);
            }
            finally
            {
                _isUpdatingDifficulty = false;
            }
        }

        private static void SetEditorValue(SettingRowItem item, string value)
        {
            if (item.Def.ControlType == SettingControlType.Toggle)
            {
                ToggleSwitch toggle = (ToggleSwitch)item.Editor;
                toggle.Checked = string.Equals(value, "True", StringComparison.OrdinalIgnoreCase);
            }
            else if (item.Def.ControlType == SettingControlType.Dropdown)
            {
                ComboBox combo = (ComboBox)item.Editor;
                SelectComboValue(combo, value);
            }
            else
            {
                TextBox txt = (TextBox)item.Editor;
                txt.Text = value ?? string.Empty;
            }
        }

        private static void SelectComboValue(ComboBox combo, string value)
        {
            for (int i = 0; i < combo.Items.Count; i++)
            {
                object item = combo.Items[i];
                if (item != null && string.Equals(item.ToString(), value, StringComparison.OrdinalIgnoreCase))
                {
                    if (combo.SelectedIndex != i)
                    {
                        combo.SelectedIndex = i;
                    }
                    return;
                }
            }
        }

        private void SyncContentWidth()
        {
            if (_scrollHost == null || _contentTable == null)
            {
                return;
            }
            int avail = _scrollHost.ClientSize.Width;
            if (avail > 0)
            {
                _contentTable.MinimumSize = new Size(avail, 0);
                _contentTable.MaximumSize = new Size(avail, 0);
                _contentTable.Width = avail;
            }
        }

        private void AddTableRow(Control ctrl)
        {
            int idx = _contentTable.RowCount;
            _contentTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _contentTable.Controls.Add(ctrl, 0, idx);
            _contentTable.RowCount = idx + 1;
        }

        private Panel CreateCategoryHeader(string name)
        {
            Panel panel = new Panel();
            panel.Dock = DockStyle.Fill;
            panel.Height = 32;
            panel.BackColor = BgWindow;
            panel.Margin = new Padding(0, 6, 0, 0);
            panel.Padding = new Padding(14, 7, 14, 4);
            panel.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen pen = new Pen(BorderColor))
                {
                    e.Graphics.DrawLine(pen, 0, 0, panel.Width, 0);
                    e.Graphics.DrawLine(pen, 0, panel.Height - 1, panel.Width, panel.Height - 1);
                }
            };

            Label lbl = new Label();
            lbl.Text = name.ToUpperInvariant();
            lbl.ForeColor = AccentCategory;
            lbl.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            lbl.AutoSize = true;
            lbl.UseMnemonic = false;
            lbl.Dock = DockStyle.Left;
            lbl.TextAlign = ContentAlignment.MiddleLeft;

            panel.Controls.Add(lbl);
            return panel;
        }

        private SettingRowItem CreateSettingRow(SettingDef def, string value, bool presentInIni, bool alternate)
        {
            Color rowBg = alternate ? BgRowAlt : BgPanel;

            Panel row = new Panel();
            row.Dock = DockStyle.Fill;
            row.Height = 52;
            row.BackColor = rowBg;
            row.Margin = new Padding(0);
            row.Padding = new Padding(14, 6, 14, 6);
            row.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Color.FromArgb(40, 45, 55)))
                {
                    e.Graphics.DrawLine(pen, 12, row.Height - 1, row.Width - 12, row.Height - 1);
                }
            };

            Panel editorHost = new Panel();
            editorHost.Dock = DockStyle.Right;
            editorHost.Width = 256;
            editorHost.BackColor = rowBg;

            Control editor;
            string initialNorm;

            if (def.ControlType == SettingControlType.Toggle)
            {
                ToggleSwitch toggle = new ToggleSwitch();
                bool isOn = string.Equals(value, "True", StringComparison.OrdinalIgnoreCase);
                toggle.Checked = isOn;
                toggle.Location = new Point(editorHost.Width - toggle.Width, 7);
                toggle.Anchor = AnchorStyles.Right | AnchorStyles.Top;
                editor = toggle;
                initialNorm = isOn ? "True" : "False";
            }
            else if (def.ControlType == SettingControlType.Dropdown)
            {
                ComboBox combo = new ComboBox();
                combo.DropDownStyle = ComboBoxStyle.DropDownList;
                combo.FlatStyle = FlatStyle.Flat;
                combo.BackColor = BgInput;
                combo.ForeColor = TextPrimary;
                combo.Font = new Font("Segoe UI", 9.25f);
                combo.Width = 210;
                combo.Location = new Point(editorHost.Width - combo.Width, 8);
                combo.Anchor = AnchorStyles.Right | AnchorStyles.Top;

                bool matched = false;
                foreach (string opt in def.Options)
                {
                    combo.Items.Add(opt);
                    if (string.Equals(opt, value, StringComparison.OrdinalIgnoreCase))
                    {
                        combo.SelectedItem = opt;
                        matched = true;
                    }
                }
                if (!matched && !string.IsNullOrEmpty(value))
                {
                    combo.Items.Add(value);
                    combo.SelectedItem = value;
                }
                if (combo.SelectedIndex < 0 && combo.Items.Count > 0)
                {
                    combo.SelectedIndex = 0;
                }

                editor = combo;
                initialNorm = combo.SelectedItem != null ? combo.SelectedItem.ToString() : string.Empty;
            }
            else
            {
                TextBox txt = new TextBox();
                txt.BackColor = BgInput;
                txt.ForeColor = TextPrimary;
                txt.BorderStyle = BorderStyle.FixedSingle;
                txt.Font = new Font("Segoe UI", 9.25f);
                txt.Width = 240;
                txt.Text = value ?? string.Empty;
                txt.Location = new Point(editorHost.Width - txt.Width, 8);
                txt.Anchor = AnchorStyles.Right | AnchorStyles.Top;
                editor = txt;
                initialNorm = txt.Text;
            }

            editorHost.Controls.Add(editor);

            Panel textStack = new Panel();
            textStack.Dock = DockStyle.Fill;
            textStack.BackColor = rowBg;
            textStack.Padding = new Padding(0, 0, 12, 0);

            Label lblName = new Label();
            lblName.Text = def.Label;
            lblName.ForeColor = TextPrimary;
            lblName.Font = new Font("Segoe UI", 9.25f, FontStyle.Bold);
            lblName.AutoSize = true;
            lblName.UseMnemonic = false;
            lblName.Location = new Point(0, 0);

            Label lblKey = new Label();
            lblKey.Text = def.Key;
            lblKey.ForeColor = TextKey;
            lblKey.Font = new Font("Consolas", 8f);
            lblKey.AutoSize = true;
            lblKey.UseMnemonic = false;

            textStack.Controls.Add(lblName);
            textStack.Controls.Add(lblKey);
            lblKey.Location = new Point(lblName.PreferredWidth + 8, 3);

            Label lblDesc = new Label();
            lblDesc.Text = def.Description;
            lblDesc.ForeColor = TextMuted;
            lblDesc.Font = new Font("Segoe UI", 8.25f);
            lblDesc.UseMnemonic = false;
            lblDesc.AutoEllipsis = true;
            lblDesc.Location = new Point(0, 21);
            lblDesc.Size = new Size(textStack.Width - 12, 18);
            lblDesc.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            textStack.Controls.Add(lblDesc);

            row.Controls.Add(textStack);
            row.Controls.Add(editorHost);

            SettingRowItem item = new SettingRowItem();
            item.Def = def;
            item.InitialValue = initialNorm;
            item.WasPresentInIni = presentInIni;
            item.RowPanel = row;
            item.Editor = editor;
            item.SearchText = (def.Label + " " + def.Key + " " + def.Description + " " + def.Category).ToLowerInvariant();
            return item;
        }

        private void ApplyFilter()
        {
            string query = _txtSearch.Text.Trim().ToLowerInvariant();
            int visibleCount = 0;

            _contentTable.SuspendLayout();
            foreach (CategoryGroup group in _groups)
            {
                bool anyVisible = false;
                foreach (SettingRowItem item in group.Rows)
                {
                    bool show = query.Length == 0 || item.SearchText.Contains(query);
                    item.RowPanel.Visible = show;
                    if (show)
                    {
                        anyVisible = true;
                        visibleCount++;
                    }
                }
                group.HeaderPanel.Visible = anyVisible;
            }
            _contentTable.ResumeLayout();
            SyncContentWidth();
            UpdateFooterText(visibleCount);
        }

        private void UpdateFooterText(int visibleCount)
        {
            string suffix = _serverRunning ? " — Restart server after saving to apply changes." : " — Changes are written to PalWorldSettings.ini.";
            _lblFooterInfo.Text = string.Format("{0} setting{1}{2}", visibleCount, visibleCount == 1 ? string.Empty : "s", suffix);
        }

        private void OnSaveClick(object sender, EventArgs e)
        {
            Dictionary<string, string> updates = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (SettingRowItem item in _allRows)
            {
                string currentRaw = GetEditorValue(item);
                bool changed = !string.Equals(currentRaw, item.InitialValue, StringComparison.Ordinal);

                // Only write keys that were modified (or preserve formatting for changed keys)
                if (!changed)
                {
                    continue;
                }

                string formatted;
                if (item.Def.ValueFormat == SettingValueFormat.Bool)
                {
                    formatted = string.Equals(currentRaw, "True", StringComparison.OrdinalIgnoreCase) ? "True" : "False";
                }
                else if (item.Def.ValueFormat == SettingValueFormat.Quoted)
                {
                    formatted = PalWorldIniSettings.FormatQuotedValue(currentRaw);
                }
                else
                {
                    if (DifficultyPresets.IsDecimalPresetKey(item.Def.Key))
                    {
                        formatted = DifficultyPresets.FormatSixDecimals(currentRaw);
                    }
                    else
                    {
                        formatted = currentRaw.Trim();
                    }
                }

                updates[item.Def.Key] = formatted;
            }

            if (updates.Count == 0)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                return;
            }

            string err;
            if (!PalWorldIniSettings.SaveOptionUpdates(_iniPath, updates, out err))
            {
                MessageBox.Show(
                    this,
                    "Failed to save PalWorldSettings.ini:\n" + err,
                    "Save Failed",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            SettingsSaved = true;
            DialogResult = DialogResult.OK;
            Close();
        }

        private static string GetEditorValue(SettingRowItem item)
        {
            if (item.Def.ControlType == SettingControlType.Toggle)
            {
                ToggleSwitch toggle = (ToggleSwitch)item.Editor;
                return toggle.Checked ? "True" : "False";
            }
            if (item.Def.ControlType == SettingControlType.Dropdown)
            {
                ComboBox combo = (ComboBox)item.Editor;
                return combo.SelectedItem != null ? combo.SelectedItem.ToString() : string.Empty;
            }
            TextBox txt = (TextBox)item.Editor;
            return txt.Text;
        }

        private static Button CreateButton(string text, Color backColor, Color foreColor, int width, int height)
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
            return btn;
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
    }
}

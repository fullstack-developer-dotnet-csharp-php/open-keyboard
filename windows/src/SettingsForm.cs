using System.Diagnostics;
using System.Drawing;

namespace OpenTamilKeyboardWindows;

public sealed class SettingsForm : Form
{
    private const string RepoUrl = "https://github.com/fullstack-developer-dotnet-csharp-php/open-keyboard";
    private const string ReleasesUrl = "https://github.com/fullstack-developer-dotnet-csharp-php/open-keyboard/releases";

    private readonly AppSettings _settings;
    private List<ParsedKeymap> _allKeymaps;
    private readonly string _activeFilename;
    private readonly Func<IReadOnlyList<ParsedKeymap>?>? _onImportXml;

    private readonly Dictionary<string, bool> _enabledState = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _hotkeyState = new(StringComparer.OrdinalIgnoreCase);

    private readonly DataGridView _grid;
    private readonly TextBox _txtSearch;
    private readonly ComboBox _cmbEncoding;
    private readonly Label _lblCount;

    private readonly CheckBox _chkStartKeymapOff;
    private readonly CheckBox _chkShiftCaps;
    private readonly CheckBox _chkRightShiftSanskrit;
    private readonly CheckBox _chkCapsEnglish;
    private readonly CheckBox _chkBackspaceUndo;
    private readonly CheckBox _chkClearAutocomplete;
    private readonly CheckBox _chkLegacyShift;
    private readonly CheckBox _chkFontHints;
    private readonly CheckBox _chkStartWithWindows;

    private bool _suppressGridEvents;

    public SettingsForm(AppSettings settings, IReadOnlyList<ParsedKeymap> allKeymaps, string activeName, string activeFilename = "", Func<IReadOnlyList<ParsedKeymap>?>? onImportXml = null)
    {
        _settings = settings;
        _allKeymaps = allKeymaps.ToList();
        _activeFilename = activeFilename;
        _onImportXml = onImportXml;

        Text = "Open Tamil Keyboard — Settings & Hotkeys";
        Size = new Size(780, 620);
        MinimumSize = new Size(680, 520);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = UiTheme.Bg;
        Font = new Font("Segoe UI", 9.5f);
        UiTheme.ApplyAppIcon(this);

        // Initialize in-memory edit state so filtering never loses edits
        var disabled = new HashSet<string>(_settings.DisabledKeymaps ?? [], StringComparer.OrdinalIgnoreCase);
        var fileToHotkey = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (_settings.Hotkeys is not null)
        {
            foreach (var (digit, fname) in _settings.Hotkeys)
            {
                if (digit is >= 1 and <= 9 && !string.IsNullOrEmpty(fname))
                    fileToHotkey[fname] = $"Alt+{digit}";
            }
        }
        foreach (var km in _allKeymaps)
        {
            _enabledState[km.Info.Filename] = !disabled.Contains(km.Info.Filename);
            _hotkeyState[km.Info.Filename] = fileToHotkey.GetValueOrDefault(km.Info.Filename, "None");
        }

        // Brand Header
        var header = UiTheme.BuildBrandHeader(
            "Open Tamil Keyboard",
            "Kavin Tech Services  •  Windows 10 & 11  •  v1.3.3",
            $"Active: {activeName}");

        // Tab Control
        var tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI Semibold", 9.5f),
            Padding = new Point(16, 6),
        };

        // ─── TAB 1: Layouts & Hotkeys ───
        var tabLayouts = new TabPage("Layouts & Hotkeys")
        {
            BackColor = UiTheme.Bg,
            Padding = new Padding(16, 12, 16, 10),
        };

        var filterBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 46,
            BackColor = UiTheme.Bg,
        };

        _txtSearch = new TextBox
        {
            PlaceholderText = "Search layout name or encoding...",
            Width = 250,
            Font = new Font("Segoe UI", 9.5f),
            Location = new Point(0, 6),
            BorderStyle = BorderStyle.FixedSingle,
        };
        _txtSearch.TextChanged += (_, _) => PopulateGrid();

        var lblEnc = new Label
        {
            Text = "Encoding:",
            AutoSize = true,
            ForeColor = UiTheme.Muted,
            Font = new Font("Segoe UI", 9f),
            Location = new Point(264, 10),
        };

        _cmbEncoding = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 130,
            Font = new Font("Segoe UI", 9.25f),
            Location = new Point(328, 6),
        };
        _cmbEncoding.Items.Add("All");
        foreach (var enc in _allKeymaps.Select(k => k.Info.Encoding).Where(e => !string.IsNullOrWhiteSpace(e)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(e => e))
            _cmbEncoding.Items.Add(enc);
        _cmbEncoding.SelectedIndex = 0;
        _cmbEncoding.SelectedIndexChanged += (_, _) => PopulateGrid();

        var btnBuiltIns = UiTheme.MakeSecondaryButton("Built-ins Only", 110, 30);
        btnBuiltIns.Font = new Font("Segoe UI", 8.5f);
        btnBuiltIns.Click += (_, _) =>
        {
            foreach (var km in _allKeymaps) _enabledState[km.Info.Filename] = km.Info.IsBuiltIn;
            PopulateGrid();
        };

        var btnEnableAll = UiTheme.MakeSecondaryButton("Enable All", 90, 30);
        btnEnableAll.Font = new Font("Segoe UI", 8.5f);
        btnEnableAll.Click += (_, _) =>
        {
            foreach (var km in _allKeymaps) _enabledState[km.Info.Filename] = true;
            PopulateGrid();
        };

        void LayoutFilterBar()
        {
            int right = filterBar.ClientSize.Width;
            btnEnableAll.Location = new Point(right - btnEnableAll.Width, 4);
            btnBuiltIns.Location = new Point(btnEnableAll.Left - btnBuiltIns.Width - 8, 4);
            _cmbEncoding.Location = new Point(btnBuiltIns.Left - _cmbEncoding.Width - 12, 6);
            lblEnc.Location = new Point(_cmbEncoding.Left - lblEnc.Width - 6, 10);
            _txtSearch.Width = Math.Max(140, lblEnc.Left - 14);
            _txtSearch.Location = new Point(0, 6);
        }
        filterBar.Resize += (_, _) => LayoutFilterBar();
        filterBar.Controls.AddRange([_txtSearch, lblEnc, _cmbEncoding, btnBuiltIns, btnEnableAll]);
        LayoutFilterBar();

        // Modern DataGridView Card
        var gridCard = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(1),
        };
        gridCard.Paint += (_, e) =>
        {
            using var pen = new Pen(UiTheme.Border);
            e.Graphics.DrawRectangle(pen, 0, 0, gridCard.Width - 1, gridCard.Height - 1);
        };

        _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            BorderStyle = BorderStyle.None,
            BackgroundColor = Color.White,
            GridColor = Color.FromArgb(236, 240, 246),
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            EnableHeadersVisualStyles = false,
            RowTemplate = { Height = 32 },
            ColumnHeadersHeight = 36,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
        };
        _grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.FromArgb(244, 247, 252),
            ForeColor = UiTheme.Text,
            Font = new Font("Segoe UI Semibold", 9f),
            Padding = new Padding(6, 0, 6, 0),
        };
        _grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.White,
            ForeColor = UiTheme.Text,
            SelectionBackColor = UiTheme.AccentSoft,
            SelectionForeColor = UiTheme.Text,
            Font = new Font("Segoe UI", 9.25f),
            Padding = new Padding(6, 0, 6, 0),
        };
        _grid.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.FromArgb(250, 252, 255),
            ForeColor = UiTheme.Text,
            SelectionBackColor = UiTheme.AccentSoft,
            SelectionForeColor = UiTheme.Text,
            Font = new Font("Segoe UI", 9.25f),
            Padding = new Padding(6, 0, 6, 0),
        };

        var colOn = new DataGridViewCheckBoxColumn { HeaderText = "On", FillWeight = 10, Name = "Enabled" };
        colOn.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
        _grid.Columns.Add(colOn);
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Layout", ReadOnly = true, FillWeight = 34, Name = "Layout" });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Encoding", ReadOnly = true, FillWeight = 20, Name = "Encoding" });
        var colSource = new DataGridViewTextBoxColumn { HeaderText = "Source", ReadOnly = true, FillWeight = 16, Name = "Source" };
        colSource.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        colSource.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
        _grid.Columns.Add(colSource);
        var hkCol = new DataGridViewComboBoxColumn
        {
            HeaderText = "Hotkey (Alt+0 = Off)",
            FillWeight = 20,
            Name = "Hotkey",
            DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton,
            FlatStyle = FlatStyle.Flat,
        };
        hkCol.Items.Add("None");
        for (int d = 1; d <= 9; d++) hkCol.Items.Add($"Alt+{d}");
        _grid.Columns.Add(hkCol);

        _grid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (_grid.IsCurrentCellDirty) _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        _grid.CellValueChanged += (_, e) =>
        {
            if (_suppressGridEvents || e.RowIndex < 0) return;
            var row = _grid.Rows[e.RowIndex];
            if (row.Tag is not string fname) return;
            _enabledState[fname] = row.Cells["Enabled"].Value is true;
            var hk = row.Cells["Hotkey"].Value?.ToString() ?? "None";
            if (hk != "None")
            {
                // Keep hotkey assignments unique automatically
                foreach (var key in _hotkeyState.Keys.ToList())
                {
                    if (!string.Equals(key, fname, StringComparison.OrdinalIgnoreCase) && _hotkeyState[key] == hk)
                        _hotkeyState[key] = "None";
                }
            }
            _hotkeyState[fname] = hk;
            UpdateCountLabel();
        };

        gridCard.Controls.Add(_grid);

        var gridFooter = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 36,
            BackColor = UiTheme.Bg,
        };
        _lblCount = new Label
        {
            AutoSize = true,
            ForeColor = UiTheme.Muted,
            Font = new Font("Segoe UI", 8.75f),
            Location = new Point(2, 10),
        };
        var btnImport = UiTheme.MakeSecondaryButton("Import XML...", 116, 28);
        btnImport.Font = new Font("Segoe UI Semibold", 8.5f);
        btnImport.Location = new Point(gridFooter.ClientSize.Width - btnImport.Width, 6);
        gridFooter.Resize += (_, _) => btnImport.Location = new Point(gridFooter.ClientSize.Width - btnImport.Width, 6);
        btnImport.Click += (_, _) =>
        {
            var updated = _onImportXml?.Invoke();
            if (updated is not null)
            {
                _allKeymaps = updated.ToList();
                foreach (var km in _allKeymaps)
                {
                    _enabledState.TryAdd(km.Info.Filename, true);
                    _hotkeyState.TryAdd(km.Info.Filename, "None");
                }
                RefreshEncodingItems();
                PopulateGrid();
            }
        };
        btnImport.Visible = _onImportXml is not null;

        gridFooter.Controls.Add(_lblCount);
        gridFooter.Controls.Add(btnImport);

        tabLayouts.Controls.Add(gridCard);
        tabLayouts.Controls.Add(filterBar);
        tabLayouts.Controls.Add(gridFooter);

        // ─── TAB 2: Behavior & About ───
        var tabBehavior = new TabPage("Behavior & About")
        {
            BackColor = UiTheme.Bg,
            AutoScroll = true,
            Padding = new Padding(16, 12, 16, 12),
        };

        var behStack = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            BackColor = UiTheme.Bg,
        };

        var behaviorCard = MakeCard("Typing & Startup Behavior", 700);
        int y = 44;
        (_chkStartKeymapOff, y) = AddOptionRow(behaviorCard, y, "Always start with keymap OFF (System English)", "Keeps typing safe at login and avoids accidental Tamil in passwords.", _settings.StartKeymapOff, addDivider: true);
        (_chkShiftCaps, y) = AddOptionRow(behaviorCard, y, "Left Shift follows CapsLock (optional)", "Off (default): Left Shift = English CAPS (A–Z). On: CapsLock OFF → small, ON → CAPS.", _settings.ShiftFollowsCapsLock, addDivider: true);
        (_chkRightShiftSanskrit, y) = AddOptionRow(behaviorCard, y, "Right Shift types Sanskrit / Grantha (optional)", "Off (default): Right Shift = English small (a–z). Use dot sequences for Sanskrit/Grantha.", _settings.RightShiftTypesSanskrit, addDivider: true);
        (_chkCapsEnglish, y) = AddOptionRow(behaviorCard, y, "CapsLock ON alone types English CAPS", "Optional: turn CapsLock ON to type full uppercase English words without holding Shift.", _settings.CapsLockSwitchesToEnglish, addDivider: true);
        (_chkBackspaceUndo, y) = AddOptionRow(behaviorCard, y, "Backspace as step-by-step composition undo", "Reverts the last Tamil vowel/pulli step before deleting the previous letter.", _settings.BackspaceAsUndo, addDivider: true);
        (_chkClearAutocomplete, y) = AddOptionRow(behaviorCard, y, "Fix browser address-bar / autosuggest typing", "Clears inline autocomplete before replacing letters in Chrome, Edge, Firefox & Brave.", _settings.ClearBrowserAutocomplete, addDivider: true);
        (_chkLegacyShift, y) = AddOptionRow(behaviorCard, y, "Pass Shift straight into imported XML layouts", "Required for multi-key Shift rules in Phonetic, Bamini, OldTypewriter & Tamil99 XMLs.", _settings.LegacyShiftInImportedXml, addDivider: true);
        (_chkFontHints, y) = AddOptionRow(behaviorCard, y, "Show font hint for non-Unicode encodings", "Displays a brief reminder when activating TACE-16, Bamini, TSCII, TAB, or Vanavil.", _settings.ShowFontHints, addDivider: true);
        (_chkStartWithWindows, y) = AddOptionRow(behaviorCard, y, "Start automatically when Windows starts", "Opt-in only (unchecked by default in the installer). Keymap still starts OFF.", SettingsStore.IsStartWithWindowsEnabled(), addDivider: false);
        behaviorCard.Height = y + 12;
        behStack.Controls.Add(behaviorCard);

        // About card
        var aboutCard = MakeCard("About Kavin Tech Services", 700);
        var lblAbout = new Label
        {
            Text = "Open Tamil Keyboard for Windows (v1.3.4) — Free, offline Tamil & English desktop typing app.\n" +
                   "Proprietor & CTO: Siva Subramaniyam  •  Zero ads  •  Zero telemetry  •  Zero license checks",
            ForeColor = UiTheme.Muted,
            Font = new Font("Segoe UI", 9f),
            AutoSize = false,
            Bounds = new Rectangle(18, 44, 660, 44),
        };
        var btnUpdates = UiTheme.MakeSecondaryButton("Check for Updates", 148, 32);
        btnUpdates.Font = new Font("Segoe UI", 8.75f);
        btnUpdates.Location = new Point(18, 100);
        btnUpdates.Click += (_, _) => OpenUrl(ReleasesUrl);

        var btnGitHub = UiTheme.MakeSecondaryButton("View Source on GitHub", 162, 32);
        btnGitHub.Font = new Font("Segoe UI", 8.75f);
        btnGitHub.Location = new Point(176, 100);
        btnGitHub.Click += (_, _) => OpenUrl(RepoUrl);

        var btnFontLib = UiTheme.MakeSecondaryButton("Font Library (Unicode + TACE-16)...", 236, 32);
        btnFontLib.Font = new Font("Segoe UI", 8.75f);
        btnFontLib.Location = new Point(348, 100);
        btnFontLib.Click += (_, _) =>
        {
            using var dlg = new FontLibraryForm();
            dlg.ShowDialog(this);
        };

        aboutCard.Controls.AddRange([lblAbout, btnUpdates, btnGitHub, btnFontLib]);
        aboutCard.Height = 152;
        behStack.Controls.Add(aboutCard);

        void LayoutBehaviorCards()
        {
            int targetW = Math.Max(580, tabBehavior.ClientSize.Width - 52);
            behaviorCard.Width = targetW;
            aboutCard.Width = targetW;
            lblAbout.Width = Math.Max(400, targetW - 36);
            foreach (Control c in behaviorCard.Controls)
            {
                if (c.Tag as string == "divider")
                    c.Width = targetW - 36;
            }
        }
        tabBehavior.Resize += (_, _) => LayoutBehaviorCards();
        LayoutBehaviorCards();

        tabBehavior.Controls.Add(behStack);

        tabs.TabPages.Add(tabLayouts);
        tabs.TabPages.Add(tabBehavior);

        // Bottom Bar
        var bottomBar = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 62,
            BackColor = Color.White,
        };
        bottomBar.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = UiTheme.Border });

        var lblHint = new Label
        {
            Text = "Changes take effect immediately after clicking Save.",
            ForeColor = UiTheme.Muted,
            Font = new Font("Segoe UI", 8.75f),
            AutoSize = true,
            Location = new Point(18, 22),
        };

        var btnSave = UiTheme.MakePrimaryButton("Save Changes", 132, 36);
        btnSave.DialogResult = DialogResult.OK;
        btnSave.Click += (_, _) => SaveChanges();

        var btnCancel = UiTheme.MakeSecondaryButton("Cancel", 96, 36);
        btnCancel.DialogResult = DialogResult.Cancel;

        void LayoutButtons()
        {
            btnCancel.Location = new Point(bottomBar.ClientSize.Width - btnCancel.Width - 18, 13);
            btnSave.Location = new Point(btnCancel.Left - btnSave.Width - 10, 13);
        }
        bottomBar.Resize += (_, _) => LayoutButtons();
        LayoutButtons();

        bottomBar.Controls.AddRange([lblHint, btnSave, btnCancel]);

        var tabWrapper = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 10, 12, 0), BackColor = UiTheme.Bg };
        tabWrapper.Controls.Add(tabs);

        Controls.Add(tabWrapper);
        Controls.Add(bottomBar);
        Controls.Add(header);

        AcceptButton = btnSave;
        CancelButton = btnCancel;

        PopulateGrid();
    }

    private void RefreshEncodingItems()
    {
        var current = _cmbEncoding.SelectedItem?.ToString() ?? "All";
        _cmbEncoding.Items.Clear();
        _cmbEncoding.Items.Add("All");
        foreach (var enc in _allKeymaps.Select(k => k.Info.Encoding).Where(e => !string.IsNullOrWhiteSpace(e)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(e => e))
            _cmbEncoding.Items.Add(enc);
        var idx = _cmbEncoding.Items.IndexOf(current);
        _cmbEncoding.SelectedIndex = idx >= 0 ? idx : 0;
    }

    private void PopulateGrid()
    {
        _suppressGridEvents = true;
        _grid.Rows.Clear();

        var query = _txtSearch.Text.Trim();
        var encFilter = _cmbEncoding.SelectedItem?.ToString() ?? "All";

        foreach (var km in _allKeymaps)
        {
            if (encFilter != "All" && !km.Info.Encoding.Equals(encFilter, StringComparison.OrdinalIgnoreCase))
                continue;
            if (query.Length > 0 &&
                !km.Info.Keyboard.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                !km.Info.Encoding.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                !km.Info.Filename.Contains(query, StringComparison.OrdinalIgnoreCase))
                continue;

            var enabled = _enabledState.GetValueOrDefault(km.Info.Filename, true);
            var hk = _hotkeyState.GetValueOrDefault(km.Info.Filename, "None");
            var sourceLabel = km.Info.IsBuiltIn ? "Built-in" : "Imported";
            var idx = _grid.Rows.Add(enabled, km.Info.Keyboard, km.Info.Encoding, sourceLabel, hk);
            var row = _grid.Rows[idx];
            row.Tag = km.Info.Filename;
            if (!string.IsNullOrEmpty(_activeFilename) && km.Info.Filename.Equals(_activeFilename, StringComparison.OrdinalIgnoreCase))
            {
                row.DefaultCellStyle.BackColor = UiTheme.AccentSoft;
                row.DefaultCellStyle.ForeColor = UiTheme.AccentDark;
                row.DefaultCellStyle.Font = new Font("Segoe UI Semibold", 9.25f);
            }
        }
        _suppressGridEvents = false;
        UpdateCountLabel();
    }

    private void UpdateCountLabel()
    {
        var enabledCount = _enabledState.Values.Count(v => v);
        var hkCount = _hotkeyState.Values.Count(v => v != "None");
        _lblCount.Text = $"Showing {_grid.Rows.Count} of {_allKeymaps.Count} keymaps  •  {enabledCount} enabled  •  {hkCount} hotkey(s) assigned";
    }

    private static Panel MakeCard(string title, int width)
    {
        var card = new Panel
        {
            Width = width,
            BackColor = Color.White,
            Margin = new Padding(0, 0, 0, 14),
        };
        card.Paint += (_, e) =>
        {
            using var pen = new Pen(UiTheme.Border);
            e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
        };
        var lbl = new Label
        {
            Text = title,
            Font = new Font("Segoe UI Semibold", 11f),
            ForeColor = UiTheme.Text,
            AutoSize = true,
            Location = new Point(18, 13),
        };
        card.Controls.Add(lbl);
        return card;
    }

    private static (CheckBox Box, int NextY) AddOptionRow(Panel card, int y, string title, string desc, bool isChecked, bool addDivider)
    {
        var cb = new CheckBox
        {
            Text = title,
            Checked = isChecked,
            Font = new Font("Segoe UI Semibold", 9.5f),
            ForeColor = UiTheme.Text,
            AutoSize = true,
            Location = new Point(18, y),
            Cursor = Cursors.Hand,
        };
        var lblDesc = new Label
        {
            Text = desc,
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = UiTheme.Muted,
            AutoSize = true,
            Location = new Point(38, y + 23),
        };
        card.Controls.Add(cb);
        card.Controls.Add(lblDesc);
        if (addDivider)
        {
            var div = new Panel
            {
                Tag = "divider",
                BackColor = Color.FromArgb(238, 242, 247),
                Location = new Point(18, y + 46),
                Size = new Size(card.Width - 36, 1),
            };
            card.Controls.Add(div);
        }
        return (cb, y + 54);
    }

    private void SaveChanges()
    {
        _grid.EndEdit();

        _settings.StartKeymapOff = _chkStartKeymapOff.Checked;
        _settings.ShiftFollowsCapsLock = _chkShiftCaps.Checked;
        _settings.RightShiftTypesSanskrit = _chkRightShiftSanskrit.Checked;
        _settings.ShiftModeVersion = 2;
        _settings.CapsLockSwitchesToEnglish = _chkCapsEnglish.Checked;
        _settings.BackspaceAsUndo = _chkBackspaceUndo.Checked;
        _settings.ClearBrowserAutocomplete = _chkClearAutocomplete.Checked;
        _settings.LegacyShiftInImportedXml = _chkLegacyShift.Checked;
        _settings.ShowFontHints = _chkFontHints.Checked;
        SettingsStore.SetStartWithWindows(_chkStartWithWindows.Checked);

        var disabled = new List<string>();
        var hotkeys = new Dictionary<int, string>();

        foreach (var (fname, enabled) in _enabledState)
        {
            if (!enabled) disabled.Add(fname);
        }
        foreach (var (fname, hk) in _hotkeyState)
        {
            if (hk.StartsWith("Alt+", StringComparison.Ordinal) && int.TryParse(hk[4..], out var digit) && digit is >= 1 and <= 9)
                hotkeys[digit] = fname;
        }

        _settings.DisabledKeymaps = disabled;
        _settings.Hotkeys = hotkeys;
        SettingsStore.Save(_settings);
    }

    private static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }
}

using System.Drawing;

namespace OpenTamilKeyboardWindows;

public sealed class SettingsForm : Form
{
    private readonly AppSettings _settings;
    private readonly IReadOnlyList<ParsedKeymap> _allKeymaps;
    private readonly DataGridView _grid;
    private readonly CheckBox _chkShiftCaps;
    private readonly CheckBox _chkCapsEnglish;
    private readonly CheckBox _chkBackspaceUndo;
    private readonly CheckBox _chkLegacyShift;
    private readonly CheckBox _chkFontHints;
    private readonly CheckBox _chkStartWithWindows;

    public SettingsForm(AppSettings settings, IReadOnlyList<ParsedKeymap> allKeymaps)
    {
        _settings = settings;
        _allKeymaps = allKeymaps;

        Text = "Open Tamil Keyboard — Settings & Hotkeys";
        Size = new Size(680, 560);
        MinimumSize = new Size(600, 480);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9.5f);

        var topPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            Padding = new Padding(12, 10, 12, 6),
        };

        _chkShiftCaps = MakeCheck("Left Shift follows CapsLock (ON = English CAPS, OFF = English small)", _settings.ShiftFollowsCapsLock);
        _chkCapsEnglish = MakeCheck("CapsLock ON alone types English CAPS", _settings.CapsLockSwitchesToEnglish);
        _chkBackspaceUndo = MakeCheck("Backspace as step-by-step composition undo", _settings.BackspaceAsUndo);
        _chkLegacyShift = MakeCheck("Pass Shift straight into imported XML layouts (fixes Phonetic / Bamini / OldTypewriter / Tamil99)", _settings.LegacyShiftInImportedXml);
        _chkFontHints = MakeCheck("Show font hint when switching to non-Unicode legacy encodings", _settings.ShowFontHints);
        _chkStartWithWindows = MakeCheck("Start with Windows", SettingsStore.IsStartWithWindowsEnabled());

        topPanel.Controls.AddRange([_chkShiftCaps, _chkCapsEnglish, _chkBackspaceUndo, _chkLegacyShift, _chkFontHints, _chkStartWithWindows]);

        var labelKeymaps = new Label
        {
            Text = "Enabled Keymaps & Global Hotkeys (Alt+0 is always Off / System English):",
            Dock = DockStyle.Top,
            AutoSize = false,
            Height = 26,
            Padding = new Padding(12, 4, 12, 0),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
        };

        _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = SystemColors.Window,
        };

        _grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Enabled", FillWeight = 16, Name = "Enabled" });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Layout", ReadOnly = true, FillWeight = 32, Name = "Layout" });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Encoding", ReadOnly = true, FillWeight = 20, Name = "Encoding" });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Source", ReadOnly = true, FillWeight = 16, Name = "Source" });
        var hkCol = new DataGridViewComboBoxColumn
        {
            HeaderText = "Hotkey",
            FillWeight = 18,
            Name = "Hotkey",
            DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton,
        };
        hkCol.Items.Add("None");
        for (int d = 1; d <= 9; d++) hkCol.Items.Add($"Alt+{d}");
        _grid.Columns.Add(hkCol);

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
            var isEnabled = !disabled.Contains(km.Info.Filename);
            var hk = fileToHotkey.GetValueOrDefault(km.Info.Filename, "None");
            var rowIdx = _grid.Rows.Add(
                isEnabled,
                km.Info.Keyboard,
                km.Info.Encoding,
                km.Info.IsBuiltIn ? "Built-in" : "Imported",
                hk);
            _grid.Rows[rowIdx].Tag = km.Info.Filename;
        }

        var btnPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(12, 8, 12, 10),
            Height = 48,
        };
        var btnSave = new Button { Text = "Save", Width = 96, Height = 30, DialogResult = DialogResult.OK };
        var btnCancel = new Button { Text = "Cancel", Width = 96, Height = 30, DialogResult = DialogResult.Cancel };
        btnSave.Click += (_, _) => SaveChanges();
        btnPanel.Controls.Add(btnSave);
        btnPanel.Controls.Add(btnCancel);

        var gridWrapper = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 0, 12, 0) };
        gridWrapper.Controls.Add(_grid);

        Controls.Add(gridWrapper);
        Controls.Add(labelKeymaps);
        Controls.Add(topPanel);
        Controls.Add(btnPanel);

        AcceptButton = btnSave;
        CancelButton = btnCancel;
    }

    private static CheckBox MakeCheck(string text, bool isChecked) => new()
    {
        Text = text,
        Checked = isChecked,
        AutoSize = true,
        Margin = new Padding(2, 2, 2, 3),
    };

    private void SaveChanges()
    {
        _grid.EndEdit();

        _settings.ShiftFollowsCapsLock = _chkShiftCaps.Checked;
        _settings.CapsLockSwitchesToEnglish = _chkCapsEnglish.Checked;
        _settings.BackspaceAsUndo = _chkBackspaceUndo.Checked;
        _settings.LegacyShiftInImportedXml = _chkLegacyShift.Checked;
        _settings.ShowFontHints = _chkFontHints.Checked;
        SettingsStore.SetStartWithWindows(_chkStartWithWindows.Checked);

        var disabled = new List<string>();
        var hotkeys = new Dictionary<int, string>();

        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (row.Tag is not string fname) continue;
            var enabled = row.Cells["Enabled"].Value is true;
            if (!enabled) disabled.Add(fname);

            var hk = row.Cells["Hotkey"].Value?.ToString() ?? "None";
            if (hk.StartsWith("Alt+", StringComparison.Ordinal) && int.TryParse(hk[4..], out var digit) && digit is >= 1 and <= 9)
                hotkeys[digit] = fname; // last assignment wins if user picked duplicate digit
        }

        _settings.DisabledKeymaps = disabled;
        _settings.Hotkeys = hotkeys;
        SettingsStore.Save(_settings);
    }
}

using System.Diagnostics;
using System.Drawing;
using System.Reflection;

namespace OpenTamilKeyboardWindows;

public sealed class TrayApplicationContext : ApplicationContext
{
    private const string ReleasesUrl = "https://github.com/fullstack-developer-dotnet-csharp-php/open-keyboard/releases";

    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _menu;
    private readonly KeyboardHook _hook;
    private readonly AppSettings _settings;
    private readonly List<ParsedKeymap> _keymaps = [];
    private readonly Icon _tamilIcon;
    private readonly Icon _offIcon;
    private readonly SynchronizationContext _uiContext;
    private SettingsForm? _openSettingsForm;
    private FontLibraryForm? _openFontLibraryForm;

    private static readonly string[] BuiltInOrder =
    [
        "Tamil 26.xml",
        "Tamil 26DT.xml",
        "Simple.xml",
        "SimpleDT.xml",
        "Tamil 99.xml",
        "English.xml",
        "Tamil_TACE_Tamil26.xml",
        "Tamil_TACE_Tamil26DT.xml",
        "Tamil_TACE_Simple.xml",
        "Tamil_TACE_SimpleDT.xml",
    ];

    public TrayApplicationContext()
    {
        _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        _settings = SettingsStore.Load();
        _settings.DisabledKeymaps ??= [];
        _settings.Hotkeys ??= DefaultHotkeys();

        _tamilIcon = CreateBadgeIcon("த", UiTheme.Navy, UiTheme.Accent, UiTheme.Accent);
        _offIcon = CreateBadgeIcon("EN", Color.FromArgb(51, 65, 85), Color.White, Color.FromArgb(148, 163, 184));

        LoadAllKeymaps();

        _menu = new ContextMenuStrip
        {
            Renderer = new UiTheme.ModernMenuRenderer(),
            Font = new Font("Segoe UI", 9.5f),
            Padding = new Padding(0, 6, 0, 6),
        };
        _notifyIcon = new NotifyIcon
        {
            Icon = _offIcon,
            ContextMenuStrip = _menu,
            Visible = true,
            Text = "Open Tamil Keyboard",
        };
        _notifyIcon.DoubleClick += (_, _) => ToggleOffOrLast();

        _hook = new KeyboardHook
        {
            ShiftFollowsCapsLock = _settings.ShiftFollowsCapsLock,
            RightShiftTypesSanskrit = _settings.RightShiftTypesSanskrit,
            CapsLockSwitchesToEnglish = _settings.CapsLockSwitchesToEnglish,
            LegacyShiftInImportedXml = _settings.LegacyShiftInImportedXml,
            ClearBrowserAutocomplete = _settings.ClearBrowserAutocomplete,
            OnHotkeyDigit = HandleHotkeyDigit,
        };
        _hook.Start();

        var initialLayout = _settings.StartKeymapOff ? null : _settings.ActiveLayout;
        SelectLayout(initialLayout, showFontBalloon: false);
        RebuildMenu();
        ShowBalloon("Open Tamil Keyboard is running", GetStatusSummary());
    }

    private static Dictionary<int, string> DefaultHotkeys() => new()
    {
        [1] = "Tamil 26.xml",
        [2] = "Tamil 26DT.xml",
        [3] = "Simple.xml",
        [4] = "SimpleDT.xml",
        [5] = "Tamil 99.xml",
        [6] = "English.xml",
    };

    private void LoadAllKeymaps()
    {
        _keymaps.Clear();
        var asm = Assembly.GetExecutingAssembly();

        foreach (var filename in BuiltInOrder)
        {
            var resName = $"keymaps.{filename}";
            using var stream = asm.GetManifestResourceStream(resName);
            if (stream is null) continue;
            using var reader = new StreamReader(stream);
            _keymaps.Add(OpenXmlParser.Parse(reader.ReadToEnd(), filename, isBuiltIn: true));
        }

        // Load from portable folder next to .exe AND user AppData folder (deduped by filename, skipping embedded built-ins)
        var seenFiles = new HashSet<string>(_keymaps.Select(k => k.Info.Filename), StringComparer.OrdinalIgnoreCase);
        var extraDirs = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "keymaps"),
            SettingsStore.CustomKeymapsDir,
        };
        foreach (var dir in extraDirs)
        {
            if (!Directory.Exists(dir)) continue;
            foreach (var path in Directory.GetFiles(dir, "*.xml").OrderBy(p => p))
            {
                var fileName = Path.GetFileName(path);
                if (fileName.StartsWith("._", StringComparison.Ordinal)) continue;
                if (!seenFiles.Add(fileName)) continue;
                try
                {
                    var bytes = File.ReadAllBytes(path);
                    var km = OpenXmlParser.ValidateAndParse(bytes, fileName, isBuiltIn: false);
                    _keymaps.Add(km);
                }
                catch { }
            }
        }
    }

    private void HandleHotkeyDigit(int digit)
    {
        _uiContext.Post(_ =>
        {
            if (digit == 0)
            {
                SelectLayout(null, showFontBalloon: false);
                return;
            }
            if (_settings.Hotkeys is not null && _settings.Hotkeys.TryGetValue(digit, out var fname) && !string.IsNullOrEmpty(fname))
                SelectLayout(fname, showFontBalloon: true);
        }, null);
    }

    private void ToggleOffOrLast()
    {
        if (_hook.ActiveEngine is not null)
            SelectLayout(null, showFontBalloon: false);
        else
            SelectLayout(_settings.LastUsedLayout ?? _settings.ActiveLayout ?? "Tamil 26DT.xml", showFontBalloon: true);
    }

    private void SelectLayout(string? filename, bool showFontBalloon)
    {
        if (string.IsNullOrEmpty(filename))
        {
            _hook.ActiveEngine = null;
            _notifyIcon.Icon = _offIcon;
            _notifyIcon.Text = "Open Tamil Keyboard — Off (Alt+0..9)";
            RebuildMenu();
            return;
        }

        var km = _keymaps.FirstOrDefault(k => k.Info.Filename.Equals(filename, StringComparison.OrdinalIgnoreCase));
        if (km is null)
        {
            _hook.ActiveEngine = null;
            _notifyIcon.Icon = _offIcon;
            _notifyIcon.Text = "Open Tamil Keyboard — Off";
            RebuildMenu();
            return;
        }

        var engine = new OpenKeyboardEngine(km)
        {
            BackspaceAsUndo = _settings.BackspaceAsUndo,
        };
        _hook.ActiveEngine = engine;
        _settings.ActiveLayout = km.Info.Filename;
        _settings.LastUsedLayout = km.Info.Filename;
        SettingsStore.Save(_settings);

        var isTamil = !km.Info.Language.Equals("English", StringComparison.OrdinalIgnoreCase);
        _notifyIcon.Icon = isTamil ? _tamilIcon : _offIcon;
        var tip = $"Open Tamil Keyboard — {km.Info.Keyboard} ({km.Info.Encoding})";
        _notifyIcon.Text = tip.Length > 63 ? tip[..63] : tip;
        RebuildMenu();

        if (showFontBalloon && _settings.ShowFontHints && isTamil &&
            !km.Info.Encoding.Equals("Unicode", StringComparison.OrdinalIgnoreCase))
        {
            ShowBalloon(
                $"{km.Info.Keyboard} ({km.Info.Encoding})",
                $"Legacy encoding active. Select a matching {km.Info.Encoding} font in your editor to view text correctly.");
        }
    }

    private string GetHotkeySuffix(string filename)
    {
        if (_settings.Hotkeys is null) return "";
        var matches = _settings.Hotkeys
            .Where(kv => kv.Key is >= 1 and <= 9 && string.Equals(kv.Value, filename, StringComparison.OrdinalIgnoreCase))
            .OrderBy(kv => kv.Key)
            .Select(kv => $"Alt+{kv.Key}")
            .ToList();
        return matches.Count > 0 ? $"  [{string.Join(", ", matches)}]" : "";
    }

    private void RebuildMenu()
    {
        _menu.Items.Clear();
        var activeFile = _hook.ActiveEngine?.ParsedKeymap.Info.Filename;
        var activeName = _hook.ActiveEngine?.ParsedKeymap.Info.Keyboard ?? "Off (English)";
        var disabled = new HashSet<string>(_settings.DisabledKeymaps ?? [], StringComparer.OrdinalIgnoreCase);

        var statusHeader = new ToolStripMenuItem($"Open Tamil Keyboard  •  {activeName}")
        {
            Enabled = false,
            Font = new Font("Segoe UI Semibold", 9f),
        };
        _menu.Items.Add(statusHeader);
        _menu.Items.Add(new ToolStripSeparator());

        var offItem = new ToolStripMenuItem("Off (System English)  [Alt+0]")
        {
            Checked = activeFile is null,
            Font = new Font("Segoe UI", 9.5f, activeFile is null ? FontStyle.Bold : FontStyle.Regular),
        };
        offItem.Click += (_, _) => SelectLayout(null, showFontBalloon: false);
        _menu.Items.Add(offItem);

        _menu.Items.Add(new ToolStripSeparator());

        var builtIns = _keymaps.Where(k => k.Info.IsBuiltIn && !k.Info.Encoding.Equals("TACE", StringComparison.OrdinalIgnoreCase) && !disabled.Contains(k.Info.Filename)).ToList();
        var builtInTace = _keymaps.Where(k => k.Info.IsBuiltIn && k.Info.Encoding.Equals("TACE", StringComparison.OrdinalIgnoreCase) && !disabled.Contains(k.Info.Filename)).ToList();
        var extras = _keymaps.Where(k => !k.Info.IsBuiltIn && !disabled.Contains(k.Info.Filename)).ToList();

        foreach (var km in builtIns)
        {
            var isActive = string.Equals(activeFile, km.Info.Filename, StringComparison.OrdinalIgnoreCase);
            var item = new ToolStripMenuItem($"{km.Info.Keyboard}{GetHotkeySuffix(km.Info.Filename)}")
            {
                Checked = isActive,
                Font = new Font("Segoe UI", 9.5f, isActive ? FontStyle.Bold : FontStyle.Regular),
            };
            var targetFile = km.Info.Filename;
            item.Click += (_, _) => SelectLayout(targetFile, showFontBalloon: true);
            _menu.Items.Add(item);
        }

        if (builtInTace.Count > 0)
        {
            var taceMenu = new ToolStripMenuItem($"TACE-16 ({builtInTace.Count})");
            foreach (var km in builtInTace)
            {
                var item = new ToolStripMenuItem($"{km.Info.Keyboard} (TACE){GetHotkeySuffix(km.Info.Filename)}")
                {
                    Checked = string.Equals(activeFile, km.Info.Filename, StringComparison.OrdinalIgnoreCase),
                };
                var targetFile = km.Info.Filename;
                item.Click += (_, _) => SelectLayout(targetFile, showFontBalloon: true);
                taceMenu.DropDownItems.Add(item);
            }
            _menu.Items.Add(taceMenu);
        }

        if (extras.Count > 0)
        {
            _menu.Items.Add(new ToolStripSeparator());
            var extraRoot = new ToolStripMenuItem($"Additional Keymaps ({extras.Count})");
            var byEncoding = extras
                .GroupBy(k => string.IsNullOrWhiteSpace(k.Info.Encoding) ? "Other" : k.Info.Encoding, StringComparer.OrdinalIgnoreCase)
                .OrderBy(g => g.Key.Equals("Unicode", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ThenBy(g => g.Key);

            foreach (var group in byEncoding)
            {
                var encMenu = new ToolStripMenuItem($"{group.Key} ({group.Count()})");
                foreach (var km in group.OrderBy(k => k.Info.Keyboard))
                {
                    var item = new ToolStripMenuItem($"{km.Info.Keyboard} ({km.Info.Encoding}){GetHotkeySuffix(km.Info.Filename)}")
                    {
                        Checked = string.Equals(activeFile, km.Info.Filename, StringComparison.OrdinalIgnoreCase),
                    };
                    var targetFile = km.Info.Filename;
                    item.Click += (_, _) => SelectLayout(targetFile, showFontBalloon: true);
                    encMenu.DropDownItems.Add(item);
                }
                extraRoot.DropDownItems.Add(encMenu);
            }
            _menu.Items.Add(extraRoot);
        }

        _menu.Items.Add(new ToolStripSeparator());

        var settingsItem = new ToolStripMenuItem("Settings & Hotkeys...");
        settingsItem.Click += (_, _) => OpenSettingsDialog();
        _menu.Items.Add(settingsItem);

        var importItem = new ToolStripMenuItem("Import Custom XML Keymap...");
        importItem.Click += (_, _) => ImportCustomXml();
        _menu.Items.Add(importItem);

        var fontLibItem = new ToolStripMenuItem("Font Library (Unicode & TACE-16)...");
        fontLibItem.Click += (_, _) => OpenFontLibraryDialog();
        _menu.Items.Add(fontLibItem);

        var helpItem = new ToolStripMenuItem("Typing Guide (Shift / CapsLock)...");
        helpItem.Click += (_, _) => ShowHelpDialog();
        _menu.Items.Add(helpItem);

        var updateItem = new ToolStripMenuItem("Check for Updates...");
        updateItem.Click += (_, _) => OpenUrl(ReleasesUrl);
        _menu.Items.Add(updateItem);

        _menu.Items.Add(new ToolStripSeparator());

        var exitItem = new ToolStripMenuItem("Exit");
        exitItem.Click += (_, _) => ExitThread();
        _menu.Items.Add(exitItem);
    }

    private void OpenFontLibraryDialog()
    {
        if (_openFontLibraryForm is { IsDisposed: false })
        {
            _openFontLibraryForm.BringToFront();
            _openFontLibraryForm.Activate();
            return;
        }
        using var dlg = new FontLibraryForm();
        _openFontLibraryForm = dlg;
        dlg.ShowDialog();
        _openFontLibraryForm = null;
    }

    private void OpenSettingsDialog()
    {
        if (_openSettingsForm is { IsDisposed: false })
        {
            _openSettingsForm.Activate();
            return;
        }
        var activeName = _hook.ActiveEngine?.ParsedKeymap.Info.Keyboard ?? "Off";
        var activeFile = _hook.ActiveEngine?.ParsedKeymap.Info.Filename ?? "";
        using var form = new SettingsForm(_settings, _keymaps, activeName, activeFile, ImportCustomXmlAndReturn);
        _openSettingsForm = form;
        var result = form.ShowDialog();
        _openSettingsForm = null;

        if (result == DialogResult.OK)
        {
            _hook.ShiftFollowsCapsLock = _settings.ShiftFollowsCapsLock;
            _hook.RightShiftTypesSanskrit = _settings.RightShiftTypesSanskrit;
            _hook.CapsLockSwitchesToEnglish = _settings.CapsLockSwitchesToEnglish;
            _hook.LegacyShiftInImportedXml = _settings.LegacyShiftInImportedXml;
            _hook.ClearBrowserAutocomplete = _settings.ClearBrowserAutocomplete;
            if (_hook.ActiveEngine is not null)
                _hook.ActiveEngine.BackspaceAsUndo = _settings.BackspaceAsUndo;
            RebuildMenu();
        }
    }

    private IReadOnlyList<ParsedKeymap>? ImportCustomXmlAndReturn()
    {
        var countBefore = _keymaps.Count;
        ImportCustomXml();
        return _keymaps.Count != countBefore ? _keymaps.ToList() : null;
    }

    private void ImportCustomXml()
    {
        using var ofd = new OpenFileDialog
        {
            Title = "Import Open Keyboard XML Keymap",
            Filter = "XML Keymap Files (*.xml)|*.xml|All Files (*.*)|*.*",
        };
        if (ofd.ShowDialog() != DialogResult.OK) return;

        try
        {
            var bytes = File.ReadAllBytes(ofd.FileName);
            var filename = Path.GetFileName(ofd.FileName);
            var parsed = OpenXmlParser.ValidateAndParse(bytes, filename, isBuiltIn: false);

            Directory.CreateDirectory(SettingsStore.CustomKeymapsDir);
            var dest = Path.Combine(SettingsStore.CustomKeymapsDir, filename);
            File.WriteAllBytes(dest, bytes);

            LoadAllKeymaps();
            SelectLayout(filename, showFontBalloon: true);
            MessageBox.Show(
                $"Imported '{parsed.Info.Keyboard}' ({parsed.Info.Encoding}, {parsed.Info.RuleCount} rules) successfully.",
                "Open Tamil Keyboard",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Could not import XML:\n\n{ex.Message}",
                "Invalid Keymap XML",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    private void ShowHelpDialog()
    {
        var active = _hook.ActiveEngine?.ParsedKeymap.Info.Keyboard ?? "Off";
        var isBuiltIn = _hook.ActiveEngine?.ParsedKeymap.Info.IsBuiltIn ?? true;
        using var guide = new TypingGuideForm(active, isBuiltIn);
        guide.ShowDialog();
    }

    private string GetStatusSummary()
    {
        var active = _hook.ActiveEngine?.ParsedKeymap.Info.Keyboard ?? "Off";
        return $"Active: {active} • {_keymaps.Count} keymaps loaded • Alt+0..9 • Settings & Hotkeys available";
    }

    private void ShowBalloon(string title, string text)
    {
        _notifyIcon.BalloonTipTitle = title;
        _notifyIcon.BalloonTipText = text;
        _notifyIcon.ShowBalloonTip(2500);
    }

    private static void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch { }
    }

    private static Icon CreateBadgeIcon(string label, Color bg, Color fg, Color ring)
    {
        using var bmp = new Bitmap(48, 48);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.Clear(Color.Transparent);

        var outer = new Rectangle(1, 1, 45, 45);
        using (var path = UiTheme.RoundedRect(outer, 12))
        {
            using var brush = new SolidBrush(bg);
            g.FillPath(brush, path);
            using var pen = new Pen(ring, 2.5f);
            g.DrawPath(pen, path);
        }

        var fontSize = label.Length == 1 ? 21f : 15f;
        var fontFamily = label.Length == 1 ? "Nirmala UI" : "Segoe UI";
        using var font = new Font(fontFamily, fontSize, FontStyle.Bold, GraphicsUnit.Point);
        using var textBrush = new SolidBrush(fg);
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(label, font, textBrush, new RectangleF(0, 2, 48, 45), sf);

        var hIcon = bmp.GetHicon();
        return Icon.FromHandle(hIcon);
    }

    protected override void ExitThreadCore()
    {
        _hook.Dispose();
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _menu.Dispose();
        _tamilIcon.Dispose();
        _offIcon.Dispose();
        base.ExitThreadCore();
    }
}

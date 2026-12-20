using System.Drawing;
using System.Reflection;

namespace OpenTamilKeyboardWindows;

public sealed class TrayApplicationContext : ApplicationContext
{
    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _menu;
    private readonly KeyboardHook _hook;
    private readonly AppSettings _settings;
    private readonly List<ParsedKeymap> _keymaps = [];
    private readonly Icon _tamilIcon;
    private readonly Icon _offIcon;
    private readonly SynchronizationContext _uiContext;

    private static readonly string[] BuiltInOrder =
    [
        "Tamil 26.xml",
        "Tamil 26DT.xml",
        "Simple.xml",
        "SimpleDT.xml",
        "Tamil 99.xml",
        "English.xml",
    ];

    public TrayApplicationContext()
    {
        _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        _settings = SettingsStore.Load();
        _tamilIcon = CreateBadgeIcon("த", Color.FromArgb(29, 78, 216), Color.White);
        _offIcon = CreateBadgeIcon("EN", Color.FromArgb(100, 116, 139), Color.White);

        LoadAllKeymaps();

        _menu = new ContextMenuStrip();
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
            CapsLockSwitchesToEnglish = _settings.CapsLockSwitchesToEnglish,
            OnHotkeyDigit = HandleHotkeyDigit,
        };
        _hook.Start();

        SelectLayout(_settings.ActiveLayout);
        RebuildMenu();
        ShowBalloon("Open Tamil Keyboard is running", GetStatusSummary());
    }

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

        if (Directory.Exists(SettingsStore.CustomKeymapsDir))
        {
            foreach (var path in Directory.GetFiles(SettingsStore.CustomKeymapsDir, "*.xml").OrderBy(p => p))
            {
                try
                {
                    var bytes = File.ReadAllBytes(path);
                    var km = OpenXmlParser.ValidateAndParse(bytes, Path.GetFileName(path), isBuiltIn: false);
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
                SelectLayout(null);
                return;
            }
            var idx = digit - 1;
            if (idx >= 0 && idx < _keymaps.Count)
                SelectLayout(_keymaps[idx].Info.Filename);
        }, null);
    }

    private void ToggleOffOrLast()
    {
        if (_hook.ActiveEngine is not null)
            SelectLayout(null);
        else
            SelectLayout(_settings.ActiveLayout ?? "Tamil 26DT.xml");
    }

    private void SelectLayout(string? filename)
    {
        if (string.IsNullOrEmpty(filename))
        {
            _hook.ActiveEngine = null;
            _notifyIcon.Icon = _offIcon;
            _notifyIcon.Text = "Open Tamil Keyboard — Off (Alt+0..6)";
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

        _hook.ActiveEngine = new OpenKeyboardEngine(km);
        _settings.ActiveLayout = km.Info.Filename;
        SettingsStore.Save(_settings);

        var isTamil = !km.Info.Language.Equals("English", StringComparison.OrdinalIgnoreCase);
        _notifyIcon.Icon = isTamil ? _tamilIcon : _offIcon;
        var tip = $"Open Tamil Keyboard — {km.Info.Keyboard}";
        _notifyIcon.Text = tip.Length > 63 ? tip[..63] : tip;
        RebuildMenu();
    }

    private void RebuildMenu()
    {
        _menu.Items.Clear();
        var activeFile = _hook.ActiveEngine?.ParsedKeymap.Info.Filename;

        var offItem = new ToolStripMenuItem("Off (System English)  [Alt+0]")
        {
            Checked = activeFile is null,
        };
        offItem.Click += (_, _) => SelectLayout(null);
        _menu.Items.Add(offItem);

        _menu.Items.Add(new ToolStripSeparator());

        for (int i = 0; i < _keymaps.Count; i++)
        {
            var km = _keymaps[i];
            var hk = i < 9 ? $"  [Alt+{i + 1}]" : "";
            var label = $"{km.Info.Keyboard}{hk}";
            var item = new ToolStripMenuItem(label)
            {
                Checked = string.Equals(activeFile, km.Info.Filename, StringComparison.OrdinalIgnoreCase),
            };
            var targetFile = km.Info.Filename;
            item.Click += (_, _) => SelectLayout(targetFile);
            _menu.Items.Add(item);
        }

        _menu.Items.Add(new ToolStripSeparator());

        var shiftCapsItem = new ToolStripMenuItem("Left Shift follows CapsLock (ON=CAPS, OFF=small)")
        {
            Checked = _settings.ShiftFollowsCapsLock,
        };
        shiftCapsItem.Click += (_, _) =>
        {
            _settings.ShiftFollowsCapsLock = !_settings.ShiftFollowsCapsLock;
            _hook.ShiftFollowsCapsLock = _settings.ShiftFollowsCapsLock;
            SettingsStore.Save(_settings);
            RebuildMenu();
        };
        _menu.Items.Add(shiftCapsItem);

        var capsEnglishItem = new ToolStripMenuItem("CapsLock ON alone = English CAPS")
        {
            Checked = _settings.CapsLockSwitchesToEnglish,
        };
        capsEnglishItem.Click += (_, _) =>
        {
            _settings.CapsLockSwitchesToEnglish = !_settings.CapsLockSwitchesToEnglish;
            _hook.CapsLockSwitchesToEnglish = _settings.CapsLockSwitchesToEnglish;
            SettingsStore.Save(_settings);
            RebuildMenu();
        };
        _menu.Items.Add(capsEnglishItem);

        var startupItem = new ToolStripMenuItem("Start with Windows")
        {
            Checked = SettingsStore.IsStartWithWindowsEnabled(),
        };
        startupItem.Click += (_, _) =>
        {
            SettingsStore.SetStartWithWindows(!SettingsStore.IsStartWithWindowsEnabled());
            RebuildMenu();
        };
        _menu.Items.Add(startupItem);

        _menu.Items.Add(new ToolStripSeparator());

        var importItem = new ToolStripMenuItem("Import Custom XML Keymap...");
        importItem.Click += (_, _) => ImportCustomXml();
        _menu.Items.Add(importItem);

        var helpItem = new ToolStripMenuItem("Typing Guide (Shift / CapsLock)...");
        helpItem.Click += (_, _) => ShowHelpDialog();
        _menu.Items.Add(helpItem);

        var exitItem = new ToolStripMenuItem("Exit");
        exitItem.Click += (_, _) => ExitThread();
        _menu.Items.Add(exitItem);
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
            SelectLayout(filename);
            MessageBox.Show(
                $"Imported '{parsed.Info.Keyboard}' ({parsed.Info.RuleCount} rules) successfully.",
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
        var msg =
            $"Active Layout: {active}\n\n" +
            "Modifier Keys (Windows-only — impossible in plain XML):\n" +
            "• Normal key (no Shift) → Tamil\n" +
            "• CapsLock OFF + Left Shift + key → English small (a–z)\n" +
            "• CapsLock ON  + Left Shift + key → English CAPS (A–Z)\n" +
            "• Right Shift + q..i / m → Sanskrit / Grantha (ஸ்ரீ, க்ஷ, ஹ, ஷ, ஸ, ஜ, ஶ, ௐ, ஃ)\n\n" +
            "Global Hotkeys:\n" +
            "• Alt+0  Off (System English)\n" +
            "• Alt+1  Tamil 26\n" +
            "• Alt+2  Tamil 26DT (hg/jg/kg/lg/yg/ng → அஃ..ஒஃ)\n" +
            "• Alt+3  Simple\n" +
            "• Alt+4  SimpleDT (zl/xl/cl/vl/bl/nl → அஃ..ஒஃ)\n" +
            "• Alt+5  Tamil 99\n" +
            "• Alt+6  English\n\n" +
            "100% offline — zero internet, zero permissions, zero license checks.";
        MessageBox.Show(msg, "Open Tamil Keyboard — Windows Guide", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private string GetStatusSummary()
    {
        var active = _hook.ActiveEngine?.ParsedKeymap.Info.Keyboard ?? "Off";
        return $"Active: {active} • LShift=English (follows CapsLock) • RShift=Sanskrit • Alt+0..6";
    }

    private void ShowBalloon(string title, string text)
    {
        _notifyIcon.BalloonTipTitle = title;
        _notifyIcon.BalloonTipText = text;
        _notifyIcon.ShowBalloonTip(2500);
    }

    private static Icon CreateBadgeIcon(string label, Color bg, Color fg)
    {
        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.Clear(Color.Transparent);

        using (var brush = new SolidBrush(bg))
            g.FillEllipse(brush, 1, 1, 30, 30);

        var fontSize = label.Length == 1 ? 14f : 11f;
        var fontFamily = label.Length == 1 ? "Nirmala UI" : "Segoe UI";
        using var font = new Font(fontFamily, fontSize, FontStyle.Bold, GraphicsUnit.Point);
        using var textBrush = new SolidBrush(fg);
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(label, font, textBrush, new RectangleF(0, 1, 32, 31), sf);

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

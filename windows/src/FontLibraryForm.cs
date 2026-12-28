using System.Diagnostics;
using System.Drawing.Text;
using System.Reflection;

namespace OpenTamilKeyboardWindows;

internal sealed class FontLibraryForm : Form
{
    private const string TamilVuUrl = "https://www.tamilvu.org/";
    private readonly ListView _lvFonts;
    private readonly Label _lblPreview;
    private readonly Label _lblPreviewInfo;
    private readonly Label _lblTaceStatus;
    private readonly PrivateFontCollection _previewFonts = new();
    private readonly Dictionary<string, FontFamily> _loadedFamilies = new(StringComparer.OrdinalIgnoreCase);

    public FontLibraryForm()
    {
        Text = "Open Tamil Keyboard — Font Library (Unicode & TACE-16)";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(740, 620);
        Size = new Size(800, 670);
        BackColor = UiTheme.Bg;
        ForeColor = UiTheme.Text;
        Font = new Font("Segoe UI", 9.5f);
        UiTheme.ApplyAppIcon(this);

        LoadPreviewFonts();

        var header = new Panel { Dock = DockStyle.Top, Height = 68, BackColor = UiTheme.Navy };
        header.Controls.Add(new Label
        {
            Text = "Tamil & English Font Library (Unicode + TACE-16)",
            ForeColor = Color.White,
            Font = new Font("Segoe UI Semibold", 13.5f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(20, 12),
        });
        header.Controls.Add(new Label
        {
            Text = "Install open-license Tamil+English fonts (SIL OFL) or import TACE-16 font packs (.ttf / .otf / .zip) in 1 click.",
            ForeColor = Color.FromArgb(191, 219, 254),
            Font = new Font("Segoe UI", 9f),
            AutoSize = true,
            Location = new Point(21, 39),
        });

        var main = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16), BackColor = UiTheme.Bg };

        // Unicode Fonts Card
        var lblUniTitle = new Label
        {
            Text = "Built-in Tamil + English Unicode Fonts (SIL OFL 1.1 — Free & Open Source)",
            Font = new Font("Segoe UI Semibold", 10f, FontStyle.Bold),
            ForeColor = UiTheme.Text,
            Dock = DockStyle.Top,
            Height = 24,
        };

        _lvFonts = new ListView
        {
            Dock = DockStyle.Top,
            Height = 215,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            MultiSelect = true,
            BackColor = Color.White,
            ForeColor = UiTheme.Text,
            Font = new Font("Segoe UI", 9.25f),
        };
        _lvFonts.Columns.Add("Font", 170);
        _lvFonts.Columns.Add("Style", 160);
        _lvFonts.Columns.Add("Status", 110);
        _lvFonts.Columns.Add("Description", 300);
        _lvFonts.SelectedIndexChanged += (_, _) => UpdatePreview();

        var uniBtnRow = new Panel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(0, 8, 0, 4) };
        var btnInstallSel = UiTheme.MakePrimaryButton("Install Selected", 136, 32);
        btnInstallSel.Location = new Point(0, 6);
        btnInstallSel.Click += (_, _) => InstallSelected();

        var btnInstallAll = UiTheme.MakeSecondaryButton("Install All (8 Fonts)", 150, 32);
        btnInstallAll.Location = new Point(146, 6);
        btnInstallAll.Click += (_, _) => InstallAll();

        var btnRefresh = UiTheme.MakeSecondaryButton("Refresh", 86, 32);
        btnRefresh.Location = new Point(306, 6);
        btnRefresh.Click += (_, _) => RefreshList();

        uniBtnRow.Controls.AddRange([btnInstallSel, btnInstallAll, btnRefresh]);

        // Live Preview Panel
        var previewCard = new Panel
        {
            Dock = DockStyle.Top,
            Height = 112,
            BackColor = Color.White,
            Padding = new Padding(14),
            Margin = new Padding(0, 6, 0, 10),
        };
        previewCard.Paint += (_, e) =>
        {
            using var pen = new Pen(UiTheme.Border);
            e.Graphics.DrawRectangle(pen, 0, 0, previewCard.Width - 1, previewCard.Height - 1);
        };
        _lblPreviewInfo = new Label
        {
            Text = "Live Preview (select any font above):",
            Font = new Font("Segoe UI Semibold", 8.75f),
            ForeColor = UiTheme.Muted,
            Dock = DockStyle.Top,
            Height = 20,
        };
        _lblPreview = new Label
        {
            Text = "தமிழ் வாழ்க • Open Tamil Keyboard — 12345 (Tamil 26)",
            Font = new Font("Segoe UI", 16f),
            ForeColor = UiTheme.Text,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        previewCard.Controls.Add(_lblPreview);
        previewCard.Controls.Add(_lblPreviewInfo);

        // TACE-16 & Custom Font Pack Card
        var taceCard = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(14),
        };
        taceCard.Paint += (_, e) =>
        {
            using var pen = new Pen(UiTheme.Border);
            e.Graphics.DrawRectangle(pen, 0, 0, taceCard.Width - 1, taceCard.Height - 1);
        };

        var lblTaceTitle = new Label
        {
            Text = "TACE-16 & Custom Font Packs (Import .ttf / .otf / .zip)",
            Font = new Font("Segoe UI Semibold", 10f, FontStyle.Bold),
            ForeColor = UiTheme.Text,
            Location = new Point(14, 12),
            AutoSize = true,
        };
        _lblTaceStatus = new Label
        {
            Location = new Point(14, 38),
            Size = new Size(720, 46),
            Font = new Font("Segoe UI", 8.75f),
            ForeColor = UiTheme.Muted,
        };

        var btnImportTace = UiTheme.MakePrimaryButton("Import & Install .ttf / .otf / .zip...", 235, 34);
        btnImportTace.Location = new Point(14, 92);
        btnImportTace.Click += (_, _) => ImportCustomFonts();

        var btnDownloadTace = UiTheme.MakeSecondaryButton("Download TACE-16 Fonts (tamilvu.org) ↗", 270, 34);
        btnDownloadTace.Location = new Point(259, 92);
        btnDownloadTace.Click += (_, _) =>
        {
            try { Process.Start(new ProcessStartInfo(TamilVuUrl) { UseShellExecute = true }); }
            catch { }
        };

        taceCard.Controls.AddRange([lblTaceTitle, _lblTaceStatus, btnImportTace, btnDownloadTace]);

        // Add in reverse Dock order for DockStyle.Top stacking, with Fill last
        main.Controls.Add(taceCard);
        main.Controls.Add(previewCard);
        main.Controls.Add(uniBtnRow);
        main.Controls.Add(_lvFonts);
        main.Controls.Add(lblUniTitle);

        var bottomBar = new Panel { Dock = DockStyle.Bottom, Height = 56, BackColor = Color.White };
        bottomBar.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = UiTheme.Border });
        var btnClose = UiTheme.MakeSecondaryButton("Close", 96, 34);
        btnClose.DialogResult = DialogResult.OK;
        bottomBar.Resize += (_, _) => btnClose.Location = new Point(bottomBar.ClientSize.Width - btnClose.Width - 16, 11);
        bottomBar.Controls.Add(btnClose);

        Controls.Add(main);
        Controls.Add(bottomBar);
        Controls.Add(header);

        RefreshList();
        if (_lvFonts.Items.Count > 0) _lvFonts.Items[0].Selected = true;
    }

    private void LoadPreviewFonts()
    {
        var asm = Assembly.GetExecutingAssembly();
        var tempDir = Path.Combine(Path.GetTempPath(), "OpenTamilKeyboard_FontPreview");
        Directory.CreateDirectory(tempDir);
        foreach (var entry in FontManager.BundledFonts)
        {
            try
            {
                using var stream = asm.GetManifestResourceStream($"fonts.{entry.FileName}");
                if (stream is null) continue;
                var tempPath = Path.Combine(tempDir, entry.FileName);
                using (var fs = File.Create(tempPath)) stream.CopyTo(fs);
                _previewFonts.AddFontFile(tempPath);
            }
            catch { }
        }
        foreach (var fam in _previewFonts.Families)
            _loadedFamilies[fam.Name] = fam;
    }

    private void RefreshList()
    {
        _lvFonts.Items.Clear();
        foreach (var entry in FontManager.BundledFonts)
        {
            bool installed = FontManager.IsFontInstalled(entry);
            var item = new ListViewItem(entry.RegistryTitle.Replace(" (TrueType)", ""))
            {
                Tag = entry,
            };
            item.SubItems.Add(entry.Style);
            item.SubItems.Add(installed ? "Installed" : "Not installed");
            item.SubItems.Add(entry.Description);
            _lvFonts.Items.Add(item);
        }

        var tace = FontManager.GetInstalledTaceFonts();
        _lblTaceStatus.Text = tace.Count > 0
            ? $"Detected {tace.Count} TACE-16 font(s): {string.Join(", ", tace.Take(8))}{(tace.Count > 8 ? "..." : "")}\nNote: TACE-16 fonts from Tamil Virtual Academy (tamilvu.org) can be downloaded and imported directly below."
            : "No TACE-16 fonts (TAC-* / TACE*) detected on Windows yet.\nDownload official TACE-16 fonts from tamilvu.org (or any .ttf/.zip pack) and click Import & Install below.";
    }

    private void UpdatePreview()
    {
        if (_lvFonts.SelectedItems.Count == 0) return;
        var entry = (BundledFontEntry)_lvFonts.SelectedItems[0].Tag!;
        _lblPreviewInfo.Text = $"Live Preview — {entry.RegistryTitle} ({entry.Style}):";
        if (_loadedFamilies.TryGetValue(entry.FamilyName, out var fam))
        {
            var style = entry.FileName.Contains("Bold", StringComparison.OrdinalIgnoreCase)
                ? FontStyle.Bold
                : entry.FileName.Contains("Italic", StringComparison.OrdinalIgnoreCase)
                    ? FontStyle.Italic
                    : FontStyle.Regular;
            if (!fam.IsStyleAvailable(style)) style = FontStyle.Regular;
            _lblPreview.Font = new Font(fam, 16f, style);
        }
    }

    private void InstallSelected()
    {
        var selected = _lvFonts.SelectedItems.Cast<ListViewItem>().Select(i => (BundledFontEntry)i.Tag!).ToList();
        if (selected.Count == 0)
        {
            MessageBox.Show(this, "Select one or more fonts first.", "Font Library", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        int installed = FontManager.InstallBundledFonts(selected);
        RefreshList();
        MessageBox.Show(this, $"Installed {installed} font(s) into Windows Fonts.", "Font Library", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void InstallAll()
    {
        int installed = FontManager.InstallBundledFonts(FontManager.BundledFonts);
        RefreshList();
        MessageBox.Show(this, $"Installed all {installed} Tamil + English Unicode fonts into Windows Fonts.", "Font Library", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ImportCustomFonts()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "Select TACE-16 or Custom Font Files (.ttf, .otf, .zip)",
            Filter = "Font files & ZIPs (*.ttf;*.otf;*.zip)|*.ttf;*.otf;*.zip|All files (*.*)|*.*",
            Multiselect = true,
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        int installed = FontManager.InstallFromPaths(dlg.FileNames);
        RefreshList();
        MessageBox.Show(
            this,
            installed > 0
                ? $"Installed {installed} font(s) into Windows Fonts. Restart any open editor if needed to see them."
                : "No valid .ttf or .otf font files were found in the selection.",
            "Font Library",
            MessageBoxButtons.OK,
            installed > 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _previewFonts.Dispose();
        base.Dispose(disposing);
    }
}

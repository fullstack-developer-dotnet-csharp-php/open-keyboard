using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Win32;

namespace OpenTamilKeyboardSetup;

internal static class Program
{
    private const string AppName = "Open Tamil Keyboard";
    private const string AppVersion = "1.3.3";
    private const string ExeName = "OpenTamilKeyboard.exe";
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "OpenTamilKeyboard";
    private const string UninstallKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\OpenTamilKeyboard";
    private const string AppPathsKeyPath = @"Software\Microsoft\Windows\CurrentVersion\App Paths\OpenTamilKeyboard.exe";
    private const string FontsKeyPath = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts";

    private static readonly Color Navy = Color.FromArgb(20, 30, 43);
    private static readonly Color NavyLight = Color.FromArgb(30, 44, 62);
    private static readonly Color Accent = Color.FromArgb(46, 191, 249);
    private static readonly Color AccentDark = Color.FromArgb(14, 134, 212);
    private static readonly Color AccentSoft = Color.FromArgb(232, 246, 255);
    private static readonly Color Bg = Color.FromArgb(245, 247, 251);
    private static readonly Color Border = Color.FromArgb(224, 231, 240);
    private static readonly Color TextDark = Color.FromArgb(15, 23, 42);
    private static readonly Color TextMuted = Color.FromArgb(88, 102, 122);
    private static readonly Color Success = Color.FromArgb(16, 148, 92);
    private static readonly Color SuccessSoft = Color.FromArgb(232, 250, 241);

    private static string DefaultInstallDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), AppName);
    private static string GetInstalledExePath(string installDir) => Path.Combine(installDir, ExeName);
    private static string GetUninstallExePath(string installDir) => Path.Combine(installDir, "OpenTamilKeyboard-Setup.exe");
    private static string CommonStartMenuFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), "Programs", AppName);
    private static string CommonStartMenuShortcut =>
        Path.Combine(CommonStartMenuFolder, $"{AppName}.lnk");
    private static string CommonDesktopShortcut =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), $"{AppName}.lnk");

    private static string LegacyUserInstallDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "OpenTamilKeyboard");
    private static string LegacyUserStartShortcut =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs", $"{AppName}.lnk");
    private static string LegacyUserDesktopShortcut =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), $"{AppName}.lnk");
    private static string DataDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpenTamilKeyboard");

    [STAThread]
    private static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        ApplicationConfiguration.Initialize();

        bool isSilent = args.Any(a =>
            a.Equals("/S", StringComparison.OrdinalIgnoreCase) ||
            a.Equals("--silent", StringComparison.OrdinalIgnoreCase) ||
            a.Equals("/quiet", StringComparison.OrdinalIgnoreCase) ||
            a.Equals("/q", StringComparison.OrdinalIgnoreCase));

        if (args.Any(a => a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase)))
        {
            RunUninstall(isSilent);
            return;
        }

        if (isSilent)
        {
            try
            {
                InstallCore(DefaultInstallDir, autoStart: false, desktopShortcut: false, installFonts: true, launchNow: false);
            }
            catch
            {
                Environment.ExitCode = 1;
            }
            return;
        }

        Application.Run(new SetupForm());
    }

    private sealed class SetupForm : Form
    {
        private readonly Panel _contentPanel;
        private readonly TextBox _txtInstallDir;
        private readonly Button _btnBrowse;
        private readonly CheckBox _chkAutoStart;
        private readonly CheckBox _chkDesktopShortcut;
        private readonly CheckBox _chkInstallFonts;
        private readonly CheckBox _chkLaunchNow;
        private readonly ProgressBar _progress;
        private readonly Label _lblStatus;
        private readonly Button _btnInstall;
        private readonly Button _btnCancel;
        private string _installedDir = DefaultInstallDir;
        private bool _isFinished;

        public SetupForm()
        {
            Text = $"{AppName} Setup — v{AppVersion}";
            Size = new Size(540, 490);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Bg;
            Font = new Font("Segoe UI", 9.5f);
            try
            {
                if (Environment.ProcessPath is string p && File.Exists(p))
                    Icon = Icon.ExtractAssociatedIcon(p);
            }
            catch { }

            // ─── Brand Hero Header ───
            var header = new Panel { Dock = DockStyle.Top, Height = 104, BackColor = Navy };
            var pic = new PictureBox
            {
                Size = new Size(58, 58),
                Location = new Point(24, 22),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent,
            };
            try
            {
                if (Environment.ProcessPath is string ep && File.Exists(ep))
                {
                    using var ic = Icon.ExtractAssociatedIcon(ep);
                    if (ic is not null)
                    {
                        var bmp = new Bitmap(96, 96);
                        using var g = Graphics.FromImage(bmp);
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.DrawIcon(ic, new Rectangle(0, 0, 96, 96));
                        pic.Image = bmp;
                    }
                }
            }
            catch { }

            var lblTitle = new Label
            {
                Text = AppName,
                ForeColor = Color.White,
                Font = new Font("Segoe UI Semibold", 17f),
                AutoSize = true,
                Location = new Point(96, 20),
            };
            var lblSub = new Label
            {
                Text = $"Windows 10 & 11 Setup  •  v{AppVersion}  •  Kavin Tech Services",
                ForeColor = Color.FromArgb(182, 198, 218),
                Font = new Font("Segoe UI", 9.25f),
                AutoSize = true,
                Location = new Point(98, 56),
            };
            var accentBar = new Panel { Dock = DockStyle.Bottom, Height = 3, BackColor = Accent };
            header.Controls.AddRange([pic, lblTitle, lblSub, accentBar]);

            // ─── Main White Card ───
            _contentPanel = new Panel
            {
                Location = new Point(20, 120),
                Size = new Size(484, 234),
                BackColor = Color.White,
            };
            _contentPanel.Paint += (_, e) =>
            {
                using var pen = new Pen(Border);
                e.Graphics.DrawRectangle(pen, 0, 0, _contentPanel.Width - 1, _contentPanel.Height - 1);
            };

            // Feature chips row (FlowLayoutPanel prevents overlap at any DPI)
            var chipFlow = new FlowLayoutPanel
            {
                Location = new Point(14, 14),
                Size = new Size(456, 30),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.White,
                Margin = new Padding(0),
            };
            chipFlow.Controls.AddRange([
                MakeChip("All Users", AccentSoft, AccentDark),
                MakeChip("10 Built-in Layouts", AccentSoft, AccentDark),
                MakeChip("100% Offline", SuccessSoft, Success),
                MakeChip("No Telemetry", SuccessSoft, Success),
            ]);

            // Install path picker
            var lblDestLabel = new Label
            {
                Text = "Install location:",
                ForeColor = TextMuted,
                Font = new Font("Segoe UI Semibold", 8.5f),
                AutoSize = true,
                Location = new Point(18, 54),
            };
            _txtInstallDir = new TextBox
            {
                Text = DefaultInstallDir,
                ForeColor = TextDark,
                BackColor = Color.FromArgb(244, 247, 252),
                Font = new Font("Consolas", 8.75f),
                BorderStyle = BorderStyle.FixedSingle,
                Bounds = new Rectangle(18, 74, 356, 26),
            };
            _btnBrowse = new Button
            {
                Text = "Browse...",
                Bounds = new Rectangle(380, 73, 86, 27),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = TextDark,
                Font = new Font("Segoe UI Semibold", 8.5f),
                Cursor = Cursors.Hand,
            };
            _btnBrowse.FlatAppearance.BorderColor = Border;
            _btnBrowse.FlatAppearance.BorderSize = 1;
            _btnBrowse.Click += (_, _) =>
            {
                using var dlg = new FolderBrowserDialog
                {
                    Description = $"Choose folder to install {AppName}",
                    SelectedPath = Directory.Exists(_txtInstallDir.Text) ? _txtInstallDir.Text : DefaultInstallDir,
                    UseDescriptionForTitle = true,
                };
                if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedPath))
                {
                    var chosen = dlg.SelectedPath.Trim();
                    if (!chosen.EndsWith(AppName, StringComparison.OrdinalIgnoreCase))
                        chosen = Path.Combine(chosen, AppName);
                    _txtInstallDir.Text = chosen;
                }
            };

            _chkAutoStart = new CheckBox
            {
                Text = "Start automatically with Windows  (keymap still starts OFF)",
                Checked = false, // opt-in only
                AutoSize = true,
                Location = new Point(20, 114),
                ForeColor = TextDark,
                Cursor = Cursors.Hand,
            };
            _chkDesktopShortcut = new CheckBox
            {
                Text = "Create Desktop shortcut for all users",
                Checked = true,
                AutoSize = true,
                Location = new Point(20, 141),
                ForeColor = TextDark,
                Cursor = Cursors.Hand,
            };
            _chkInstallFonts = new CheckBox
            {
                Text = "Install Tamil + English fonts (Catamaran & Lohit Tamil, SIL OFL)",
                Checked = true,
                AutoSize = true,
                Location = new Point(20, 168),
                ForeColor = TextDark,
                Cursor = Cursors.Hand,
            };
            _chkLaunchNow = new CheckBox
            {
                Text = "Launch Open Tamil Keyboard when Finish is clicked",
                Checked = true,
                AutoSize = true,
                Location = new Point(20, 195),
                ForeColor = TextDark,
                Cursor = Cursors.Hand,
            };

            _progress = new ProgressBar
            {
                Bounds = new Rectangle(18, 228, 448, 8),
                Style = ProgressBarStyle.Marquee,
                Visible = false,
            };

            _contentPanel.Controls.AddRange([chipFlow, lblDestLabel, _txtInstallDir, _btnBrowse, _chkAutoStart, _chkDesktopShortcut, _chkInstallFonts, _chkLaunchNow, _progress]);

            // ─── Footer Bar ───
            var footer = new Panel { Dock = DockStyle.Bottom, Height = 62, BackColor = Color.White };
            footer.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Border });

            _lblStatus = new Label
            {
                Text = "Ready to install (keymap starts OFF by default)",
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 8.5f),
                AutoSize = true,
                Location = new Point(20, 22),
            };

            _btnCancel = new Button
            {
                Text = "Cancel",
                Bounds = new Rectangle(414, 14, 90, 34),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                ForeColor = TextDark,
                Cursor = Cursors.Hand,
            };
            _btnCancel.FlatAppearance.BorderColor = Border;
            _btnCancel.FlatAppearance.BorderSize = 1;
            _btnCancel.Click += (_, _) =>
            {
                if (_isFinished && _chkLaunchNow.Checked)
                {
                    var exePath = GetInstalledExePath(_installedDir);
                    if (File.Exists(exePath))
                    {
                        Process.Start(new ProcessStartInfo(exePath)
                        {
                            WorkingDirectory = _installedDir,
                            UseShellExecute = true,
                        });
                    }
                }
                Close();
            };

            _btnInstall = new Button
            {
                Text = "Install Now",
                Bounds = new Rectangle(290, 14, 114, 34),
                FlatStyle = FlatStyle.Flat,
                BackColor = AccentDark,
                ForeColor = Color.White,
                Font = new Font("Segoe UI Semibold", 9.5f),
                Cursor = Cursors.Hand,
            };
            _btnInstall.FlatAppearance.BorderSize = 0;
            _btnInstall.FlatAppearance.MouseOverBackColor = Color.FromArgb(11, 114, 181);
            _btnInstall.Click += (_, _) => PerformInstall();

            footer.Controls.AddRange([_lblStatus, _btnInstall, _btnCancel]);

            Controls.Add(_contentPanel);
            Controls.Add(footer);
            Controls.Add(header);
            AcceptButton = _btnInstall;
            CancelButton = _btnCancel;
        }

        private static Label MakeChip(string text, Color bg, Color fg) => new()
        {
            Text = text,
            BackColor = bg,
            ForeColor = fg,
            Font = new Font("Segoe UI Semibold", 8f),
            AutoSize = true,
            Padding = new Padding(8, 4, 8, 4),
            Margin = new Padding(0, 0, 8, 0),
        };

        private void PerformInstall()
        {
            var chosenDir = _txtInstallDir.Text.Trim();
            if (string.IsNullOrWhiteSpace(chosenDir))
                chosenDir = DefaultInstallDir;
            _installedDir = chosenDir;

            _txtInstallDir.Enabled = false;
            _btnBrowse.Enabled = false;
            _btnInstall.Enabled = false;
            _btnCancel.Enabled = false;
            _progress.Visible = true;
            _lblStatus.Text = "Installing for all users...";
            _lblStatus.ForeColor = AccentDark;
            Application.DoEvents();

            try
            {
                InstallCore(_installedDir, _chkAutoStart.Checked, _chkDesktopShortcut.Checked, _chkInstallFonts.Checked, launchNow: false);
                ShowFinishView();
            }
            catch (Exception ex)
            {
                _progress.Visible = false;
                _txtInstallDir.Enabled = true;
                _btnBrowse.Enabled = true;
                _btnInstall.Enabled = true;
                _btnCancel.Enabled = true;
                _lblStatus.Text = "Installation failed.";
                _lblStatus.ForeColor = Color.FromArgb(185, 28, 28);
                MessageBox.Show($"Installation failed:\n\n{ex.Message}", "Setup Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ShowFinishView()
        {
            _contentPanel.Controls.Clear();
            var lblBadge = new Label
            {
                Text = "✓  Installation Complete",
                BackColor = SuccessSoft,
                ForeColor = Success,
                Font = new Font("Segoe UI Semibold", 11.5f),
                AutoSize = true,
                Padding = new Padding(12, 6, 12, 6),
                Location = new Point(22, 24),
            };
            var fontsNote = _chkInstallFonts.Checked
                ? "\n• Fonts installed: Catamaran & Lohit Tamil (SIL OFL)  |  TACE-16 fonts: tamilvu.org"
                : "";
            var lblInfo = new Label
            {
                Text =
                    $"{AppName} v{AppVersion} is now installed for all users.\n\n" +
                    $"• Folder: {_installedDir}\n" +
                    "• Press Win and type \"Open Tamil Keyboard\" anytime\n" +
                    "• Hotkeys: Alt+0 (Off), Alt+1..6 (Layouts)" + fontsNote + "\n" +
                    "• Auto-start: " + (_chkAutoStart.Checked ? "Enabled (keymap starts OFF)" : "Disabled (opt-in in Settings)"),
                ForeColor = TextDark,
                Font = new Font("Segoe UI", 9f),
                AutoSize = false,
                Bounds = new Rectangle(24, 70, 438, 150),
            };
            _contentPanel.Controls.AddRange([lblBadge, lblInfo]);

            _isFinished = true;
            _lblStatus.Text = "Done! Click Finish to exit setup.";
            _lblStatus.ForeColor = Success;
            _btnInstall.Visible = false;
            _btnCancel.Text = "Finish";
            _btnCancel.Enabled = true;
            _btnCancel.BackColor = AccentDark;
            _btnCancel.ForeColor = Color.White;
            _btnCancel.FlatAppearance.BorderSize = 0;
            _btnCancel.FlatAppearance.MouseOverBackColor = Color.FromArgb(11, 114, 181);
            AcceptButton = _btnCancel;
            CancelButton = _btnCancel;
            _btnCancel.Focus();
        }
    }

    private static void InstallCore(string installDir, bool autoStart, bool desktopShortcut, bool installFonts, bool launchNow)
    {
        StopRunningApp();
        CleanupLegacyPerUserInstall();
        Directory.CreateDirectory(installDir);

        var installedExePath = GetInstalledExePath(installDir);
        var uninstallExePath = GetUninstallExePath(installDir);

        var asm = Assembly.GetExecutingAssembly();
        using (var src = asm.GetManifestResourceStream("payload.OpenTamilKeyboard.exe")
            ?? throw new InvalidOperationException("Embedded app payload missing."))
        using (var dst = File.Create(installedExePath))
        {
            src.CopyTo(dst);
        }

        var selfPath = Environment.ProcessPath;
        if (!string.IsNullOrEmpty(selfPath) && !string.Equals(selfPath, uninstallExePath, StringComparison.OrdinalIgnoreCase))
            File.Copy(selfPath, uninstallExePath, overwrite: true);

        var srcKeymaps = Path.Combine(AppContext.BaseDirectory, "keymaps");
        if (Directory.Exists(srcKeymaps))
        {
            var destKeymaps = Path.Combine(installDir, "keymaps");
            Directory.CreateDirectory(destKeymaps);
            foreach (var f in Directory.GetFiles(srcKeymaps, "*.xml"))
                File.Copy(f, Path.Combine(destKeymaps, Path.GetFileName(f)), overwrite: true);
        }

        if (installFonts)
            InstallBundledFonts(asm, installDir);

        Directory.CreateDirectory(DataDir);
        var settingsPath = Path.Combine(DataDir, "settings.json");
        if (!File.Exists(settingsPath))
        {
            var defaults = new
            {
                ActiveLayout = (string?)null,
                LastUsedLayout = "Tamil 26DT.xml",
                StartKeymapOff = true,
                ShiftFollowsCapsLock = false,
                RightShiftTypesSanskrit = false,
                ShiftModeVersion = 2,
                CapsLockSwitchesToEnglish = false,
                BackspaceAsUndo = true,
                LegacyShiftInImportedXml = true,
                ClearBrowserAutocomplete = true,
                ShowFontHints = true,
            };
            File.WriteAllText(settingsPath, JsonSerializer.Serialize(defaults, new JsonSerializerOptions { WriteIndented = true }));
        }

        using (var runKey = Registry.LocalMachine.CreateSubKey(RunKeyPath))
        {
            if (autoStart)
                runKey.SetValue(RunValueName, $"\"{installedExePath}\"");
            else
                runKey.DeleteValue(RunValueName, throwOnMissingValue: false);
        }

        Directory.CreateDirectory(CommonStartMenuFolder);
        CreateShortcut(CommonStartMenuShortcut, installedExePath, installDir, AppName);
        if (desktopShortcut)
            CreateShortcut(CommonDesktopShortcut, installedExePath, installDir, AppName);

        using (var appPathKey = Registry.LocalMachine.CreateSubKey(AppPathsKeyPath))
        {
            appPathKey.SetValue("", installedExePath);
            appPathKey.SetValue("Path", installDir);
        }

        using (var unKey = Registry.LocalMachine.CreateSubKey(UninstallKeyPath))
        {
            unKey.SetValue("DisplayName", AppName);
            unKey.SetValue("DisplayVersion", AppVersion);
            unKey.SetValue("Publisher", "Kavin Tech Services");
            unKey.SetValue("InstallLocation", installDir);
            unKey.SetValue("DisplayIcon", installedExePath);
            unKey.SetValue("UninstallString", $"\"{uninstallExePath}\" --uninstall");
            unKey.SetValue("QuietUninstallString", $"\"{uninstallExePath}\" --uninstall /S");
            unKey.SetValue("NoModify", 1, RegistryValueKind.DWord);
            unKey.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }

        SHChangeNotify(0x08000000, 0x0000, IntPtr.Zero, IntPtr.Zero);

        if (launchNow)
        {
            Process.Start(new ProcessStartInfo(installedExePath)
            {
                WorkingDirectory = installDir,
                UseShellExecute = true,
            });
        }
    }

    private static void InstallBundledFonts(Assembly asm, string installDir)
    {
        var windowsFontsDir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        var localFontsDir = Path.Combine(installDir, "fonts");
        Directory.CreateDirectory(localFontsDir);

        using var licenseSrc = asm.GetManifestResourceStream("fonts.LICENSE-OFL.txt");
        if (licenseSrc is not null)
        {
            using var licenseDst = File.Create(Path.Combine(localFontsDir, "LICENSE-OFL.txt"));
            licenseSrc.CopyTo(licenseDst);
        }

        var fonts = new (string ResourceName, string FileName, string RegistryName)[]
        {
            ("fonts.Catamaran-Regular.ttf", "Catamaran-Regular.ttf", "Catamaran Regular (TrueType)"),
            ("fonts.Catamaran-Bold.ttf",    "Catamaran-Bold.ttf",    "Catamaran Bold (TrueType)"),
            ("fonts.Lohit-Tamil.ttf",       "Lohit-Tamil.ttf",       "Lohit Tamil (TrueType)"),
        };

        using var fontsKey = Registry.LocalMachine.OpenSubKey(FontsKeyPath, writable: true);
        var installedAny = false;
        foreach (var (resName, fileName, regName) in fonts)
        {
            using var src = asm.GetManifestResourceStream(resName);
            if (src is null) continue;

            var localPath = Path.Combine(localFontsDir, fileName);
            using (var localDst = File.Create(localPath))
                src.CopyTo(localDst);

            var sysPath = Path.Combine(windowsFontsDir, fileName);
            try
            {
                if (!File.Exists(sysPath))
                    File.Copy(localPath, sysPath, overwrite: false);
                fontsKey?.SetValue(regName, fileName);
                AddFontResourceW(sysPath);
                installedAny = true;
            }
            catch
            {
                // Keep local copy even if system font is locked by an active app
            }
        }

        if (installedAny)
        {
            SendMessageTimeout(new IntPtr(0xFFFF), 0x001D, IntPtr.Zero, IntPtr.Zero, 0x0002, 1000, out _);
        }
    }

    private static void CleanupLegacyPerUserInstall()
    {
        TryDelete(LegacyUserStartShortcut);
        TryDelete(LegacyUserDesktopShortcut);
        using (var runKey = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true))
            runKey?.DeleteValue(RunValueName, throwOnMissingValue: false);
        Registry.CurrentUser.DeleteSubKeyTree(UninstallKeyPath, throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(AppPathsKeyPath, throwOnMissingSubKey: false);
        try { if (Directory.Exists(LegacyUserInstallDir)) Directory.Delete(LegacyUserInstallDir, recursive: true); } catch { }
    }

    private static void RunUninstall(bool isSilent)
    {
        if (!isSilent)
        {
            var confirm = MessageBox.Show(
                $"Uninstall {AppName} for all users on this PC?\n\n(Your personal settings and custom keymaps in %LocalAppData%\\OpenTamilKeyboard will be kept.)",
                $"Uninstall {AppName}",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;
        }

        try
        {
            var installDir = DefaultInstallDir;
            using (var unKeyRead = Registry.LocalMachine.OpenSubKey(UninstallKeyPath, writable: false))
            {
                var regLoc = unKeyRead?.GetValue("InstallLocation") as string;
                if (!string.IsNullOrWhiteSpace(regLoc))
                    installDir = regLoc;
            }

            StopRunningApp();
            using (var runKey = Registry.LocalMachine.OpenSubKey(RunKeyPath, writable: true))
                runKey?.DeleteValue(RunValueName, throwOnMissingValue: false);
            Registry.LocalMachine.DeleteSubKeyTree(UninstallKeyPath, throwOnMissingSubKey: false);
            Registry.LocalMachine.DeleteSubKeyTree(AppPathsKeyPath, throwOnMissingSubKey: false);

            TryDelete(CommonStartMenuShortcut);
            try { if (Directory.Exists(CommonStartMenuFolder)) Directory.Delete(CommonStartMenuFolder, recursive: true); } catch { }
            TryDelete(CommonDesktopShortcut);
            TryDelete(GetInstalledExePath(installDir));

            SHChangeNotify(0x08000000, 0x0000, IntPtr.Zero, IntPtr.Zero);

            Process.Start(new ProcessStartInfo("cmd.exe", $"/c timeout /t 2 >nul & rmdir /s /q \"{installDir}\"")
            {
                CreateNoWindow = true,
                UseShellExecute = false,
            });

            if (!isSilent)
                MessageBox.Show($"{AppName} has been uninstalled.", "Uninstall Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            if (!isSilent)
                MessageBox.Show($"Uninstall error:\n\n{ex.Message}", "Uninstall Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            else
                Environment.ExitCode = 1;
        }
    }

    private static void StopRunningApp()
    {
        foreach (var proc in Process.GetProcessesByName("OpenTamilKeyboard"))
        {
            try { proc.Kill(); proc.WaitForExit(3000); } catch { }
        }
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }

    private static void CreateShortcut(string shortcutPath, string targetPath, string workingDir, string description)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell");
        if (shellType is null) return;
        dynamic shell = Activator.CreateInstance(shellType)!;
        dynamic shortcut = shell.CreateShortcut(shortcutPath);
        shortcut.TargetPath = targetPath;
        shortcut.WorkingDirectory = workingDir;
        shortcut.Description = description;
        shortcut.IconLocation = $"{targetPath},0";
        shortcut.Save();
        Marshal.ReleaseComObject(shortcut);
        Marshal.ReleaseComObject(shell);
    }

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern int AddFontResourceW(string lpszFilename);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, uint fuFlags, uint uTimeout, out IntPtr lpdwResult);
}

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
    private const string AppVersion = "1.3.2";
    private const string ExeName = "OpenTamilKeyboard.exe";
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "OpenTamilKeyboard";
    private const string UninstallKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\OpenTamilKeyboard";
    private const string AppPathsKeyPath = @"Software\Microsoft\Windows\CurrentVersion\App Paths\OpenTamilKeyboard.exe";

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

    private static string InstallDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), AppName);
    private static string InstalledExePath => Path.Combine(InstallDir, ExeName);
    private static string UninstallExePath => Path.Combine(InstallDir, "OpenTamilKeyboard-Setup.exe");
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
                InstallCore(autoStart: false, desktopShortcut: false, launchNow: false);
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
        private readonly CheckBox _chkAutoStart;
        private readonly CheckBox _chkDesktopShortcut;
        private readonly CheckBox _chkLaunchNow;
        private readonly ProgressBar _progress;
        private readonly Label _lblStatus;
        private readonly Button _btnInstall;
        private readonly Button _btnCancel;

        public SetupForm()
        {
            Text = $"{AppName} Setup — v{AppVersion}";
            Size = new Size(540, 460);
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

            // Install path pill
            var lblDestLabel = new Label
            {
                Text = "Install location:",
                ForeColor = TextMuted,
                Font = new Font("Segoe UI Semibold", 8.5f),
                AutoSize = true,
                Location = new Point(18, 54),
            };
            var lblDest = new Label
            {
                Text = InstallDir,
                ForeColor = TextDark,
                BackColor = Color.FromArgb(244, 247, 252),
                Font = new Font("Consolas", 8.75f),
                AutoSize = false,
                Bounds = new Rectangle(18, 74, 448, 28),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 8, 0),
            };

            _chkAutoStart = new CheckBox
            {
                Text = "Start automatically with Windows  (keymap still starts OFF)",
                Checked = false, // opt-in only
                AutoSize = true,
                Location = new Point(20, 118),
                ForeColor = TextDark,
                Cursor = Cursors.Hand,
            };
            _chkDesktopShortcut = new CheckBox
            {
                Text = "Create Desktop shortcut for all users",
                Checked = true,
                AutoSize = true,
                Location = new Point(20, 147),
                ForeColor = TextDark,
                Cursor = Cursors.Hand,
            };
            _chkLaunchNow = new CheckBox
            {
                Text = "Launch Open Tamil Keyboard after installation",
                Checked = true,
                AutoSize = true,
                Location = new Point(20, 176),
                ForeColor = TextDark,
                Cursor = Cursors.Hand,
            };

            _progress = new ProgressBar
            {
                Bounds = new Rectangle(18, 210, 448, 8),
                Style = ProgressBarStyle.Marquee,
                Visible = false,
            };

            _contentPanel.Controls.AddRange([chipFlow, lblDestLabel, lblDest, _chkAutoStart, _chkDesktopShortcut, _chkLaunchNow, _progress]);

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
                DialogResult = DialogResult.Cancel,
            };
            _btnCancel.FlatAppearance.BorderColor = Border;
            _btnCancel.FlatAppearance.BorderSize = 1;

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
            _btnInstall.Enabled = false;
            _btnCancel.Enabled = false;
            _progress.Visible = true;
            _lblStatus.Text = "Installing for all users...";
            _lblStatus.ForeColor = AccentDark;
            Application.DoEvents();

            try
            {
                InstallCore(_chkAutoStart.Checked, _chkDesktopShortcut.Checked, _chkLaunchNow.Checked);
                ShowFinishView();
            }
            catch (Exception ex)
            {
                _progress.Visible = false;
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
            var lblInfo = new Label
            {
                Text =
                    $"{AppName} v{AppVersion} is now installed for all users.\n\n" +
                    "• Press Win and type \"Open Tamil Keyboard\" anytime\n" +
                    "• Check the system tray (near the clock) for the EN / த icon\n" +
                    "• Hotkeys: Alt+0 (Off), Alt+1..6 (Layouts)\n" +
                    "• Auto-start: " + (_chkAutoStart.Checked ? "Enabled (keymap starts OFF)" : "Disabled (opt-in in Settings)") + "\n" +
                    "• Uninstall anytime from Settings → Apps → Installed apps",
                ForeColor = TextDark,
                Font = new Font("Segoe UI", 9.5f),
                AutoSize = false,
                Bounds = new Rectangle(24, 72, 438, 128),
            };
            _contentPanel.Controls.AddRange([lblBadge, lblInfo]);

            _lblStatus.Text = "Done! Thank you for using Kavin Tech Services software.";
            _lblStatus.ForeColor = Success;
            _btnInstall.Visible = false;
            _btnCancel.Text = "Finish";
            _btnCancel.Enabled = true;
            _btnCancel.BackColor = AccentDark;
            _btnCancel.ForeColor = Color.White;
            _btnCancel.FlatAppearance.BorderSize = 0;
            _btnCancel.FlatAppearance.MouseOverBackColor = Color.FromArgb(11, 114, 181);
            AcceptButton = _btnCancel;
        }
    }

    private static void InstallCore(bool autoStart, bool desktopShortcut, bool launchNow)
    {
        StopRunningApp();
        CleanupLegacyPerUserInstall();
        Directory.CreateDirectory(InstallDir);

        var asm = Assembly.GetExecutingAssembly();
        using (var src = asm.GetManifestResourceStream("payload.OpenTamilKeyboard.exe")
            ?? throw new InvalidOperationException("Embedded app payload missing."))
        using (var dst = File.Create(InstalledExePath))
        {
            src.CopyTo(dst);
        }

        var selfPath = Environment.ProcessPath;
        if (!string.IsNullOrEmpty(selfPath) && !string.Equals(selfPath, UninstallExePath, StringComparison.OrdinalIgnoreCase))
            File.Copy(selfPath, UninstallExePath, overwrite: true);

        var srcKeymaps = Path.Combine(AppContext.BaseDirectory, "keymaps");
        if (Directory.Exists(srcKeymaps))
        {
            var destKeymaps = Path.Combine(InstallDir, "keymaps");
            Directory.CreateDirectory(destKeymaps);
            foreach (var f in Directory.GetFiles(srcKeymaps, "*.xml"))
                File.Copy(f, Path.Combine(destKeymaps, Path.GetFileName(f)), overwrite: true);
        }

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
                ShowFontHints = true,
            };
            File.WriteAllText(settingsPath, JsonSerializer.Serialize(defaults, new JsonSerializerOptions { WriteIndented = true }));
        }

        using (var runKey = Registry.LocalMachine.CreateSubKey(RunKeyPath))
        {
            if (autoStart)
                runKey.SetValue(RunValueName, $"\"{InstalledExePath}\"");
            else
                runKey.DeleteValue(RunValueName, throwOnMissingValue: false);
        }

        Directory.CreateDirectory(CommonStartMenuFolder);
        CreateShortcut(CommonStartMenuShortcut, InstalledExePath, InstallDir, AppName);
        if (desktopShortcut)
            CreateShortcut(CommonDesktopShortcut, InstalledExePath, InstallDir, AppName);

        using (var appPathKey = Registry.LocalMachine.CreateSubKey(AppPathsKeyPath))
        {
            appPathKey.SetValue("", InstalledExePath);
            appPathKey.SetValue("Path", InstallDir);
        }

        using (var unKey = Registry.LocalMachine.CreateSubKey(UninstallKeyPath))
        {
            unKey.SetValue("DisplayName", AppName);
            unKey.SetValue("DisplayVersion", AppVersion);
            unKey.SetValue("Publisher", "Kavin Tech Services");
            unKey.SetValue("InstallLocation", InstallDir);
            unKey.SetValue("DisplayIcon", InstalledExePath);
            unKey.SetValue("UninstallString", $"\"{UninstallExePath}\" --uninstall");
            unKey.SetValue("QuietUninstallString", $"\"{UninstallExePath}\" --uninstall /S");
            unKey.SetValue("NoModify", 1, RegistryValueKind.DWord);
            unKey.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }

        SHChangeNotify(0x08000000, 0x0000, IntPtr.Zero, IntPtr.Zero);

        if (launchNow)
        {
            Process.Start(new ProcessStartInfo(InstalledExePath)
            {
                WorkingDirectory = InstallDir,
                UseShellExecute = true,
            });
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
            StopRunningApp();
            using (var runKey = Registry.LocalMachine.OpenSubKey(RunKeyPath, writable: true))
                runKey?.DeleteValue(RunValueName, throwOnMissingValue: false);
            Registry.LocalMachine.DeleteSubKeyTree(UninstallKeyPath, throwOnMissingSubKey: false);
            Registry.LocalMachine.DeleteSubKeyTree(AppPathsKeyPath, throwOnMissingSubKey: false);

            TryDelete(CommonStartMenuShortcut);
            try { if (Directory.Exists(CommonStartMenuFolder)) Directory.Delete(CommonStartMenuFolder, recursive: true); } catch { }
            TryDelete(CommonDesktopShortcut);
            TryDelete(InstalledExePath);

            SHChangeNotify(0x08000000, 0x0000, IntPtr.Zero, IntPtr.Zero);

            Process.Start(new ProcessStartInfo("cmd.exe", $"/c timeout /t 2 >nul & rmdir /s /q \"{InstallDir}\"")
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
}

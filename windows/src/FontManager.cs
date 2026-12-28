using System.Drawing.Text;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32;

namespace OpenTamilKeyboardWindows;

internal sealed record BundledFontEntry(
    string FileName,
    string FamilyName,
    string RegistryTitle,
    string Style,
    string Description);

internal static class FontManager
{
    private const int WmFontChange = 0x001D;
    private static readonly IntPtr HwndBroadcast = new(0xFFFF);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int AddFontResourceW(string lpFileName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SendMessageTimeout(
        IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam,
        uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

    public static readonly BundledFontEntry[] BundledFonts =
    [
        new("Catamaran-Regular.ttf", "Catamaran", "Catamaran (TrueType)", "Modern Sans", "Clean contemporary Tamil + English sans-serif for UI, Office & web."),
        new("Catamaran-Bold.ttf", "Catamaran", "Catamaran Bold (TrueType)", "Modern Sans Bold", "Bold weight for headings, banners, and posters."),
        new("Lohit-Tamil.ttf", "Lohit Tamil", "Lohit Tamil (TrueType)", "Classic System", "Standard Fedora/Linux Tamil Unicode font with clear proportions."),
        new("Kavivanar-Regular.ttf", "Kavivanar", "Kavivanar (TrueType)", "Handwriting / Calligraphic", "Artistic slanted Tamil handwriting style inspired by M.A. Azeez manuscripts."),
        new("TiroTamil-Regular.ttf", "Tiro Tamil", "Tiro Tamil (TrueType)", "Literary Serif", "Traditional Madras metal-type inspired editorial serif for books & print."),
        new("TiroTamil-Italic.ttf", "Tiro Tamil", "Tiro Tamil Italic (TrueType)", "Literary Serif Italic", "Italic companion for literary quotes and classical publishing."),
        new("Pavanam-Regular.ttf", "Pavanam", "Pavanam (TrueType)", "High-Legibility Sans", "Designed for crisp Tamil + English readability at small body sizes."),
        new("MeeraInimai-Regular.ttf", "Meera Inimai", "Meera Inimai (TrueType)", "Harmonized Grotesque", "Elliptical Tamil + Latin sans-serif harmonized for bilingual documents."),
    ];

    public static bool IsElevated()
    {
        try
        {
            using var id = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch { return false; }
    }

    public static string UserFontsDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Fonts");

    public static string SystemFontsDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Fonts");

    public static bool IsFontInstalled(BundledFontEntry entry)
    {
        if (File.Exists(Path.Combine(SystemFontsDir, entry.FileName)) ||
            File.Exists(Path.Combine(UserFontsDir, entry.FileName)))
        {
            return true;
        }

        using var ifc = new InstalledFontCollection();
        return ifc.Families.Any(f => f.Name.Equals(entry.FamilyName, StringComparison.OrdinalIgnoreCase));
    }

    public static List<string> GetInstalledTaceFonts()
    {
        var results = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var ifc = new InstalledFontCollection();
        foreach (var fam in ifc.Families)
        {
            var n = fam.Name;
            if (n.StartsWith("TAC-", StringComparison.OrdinalIgnoreCase) ||
                n.StartsWith("TACE", StringComparison.OrdinalIgnoreCase) ||
                n.StartsWith("TVA", StringComparison.OrdinalIgnoreCase) ||
                n.Contains("TACE", StringComparison.OrdinalIgnoreCase))
            {
                results.Add(n);
            }
        }
        return results.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static int InstallBundledFonts(IEnumerable<BundledFontEntry> entries)
    {
        var asm = Assembly.GetExecutingAssembly();
        int count = 0;
        foreach (var entry in entries)
        {
            using var stream = asm.GetManifestResourceStream($"fonts.{entry.FileName}");
            if (stream is null) continue;
            if (InstallFontStream(stream, entry.FileName, entry.RegistryTitle))
                count++;
        }
        if (count > 0) BroadcastFontChange();
        return count;
    }

    public static int InstallFromPaths(IEnumerable<string> paths)
    {
        int count = 0;
        foreach (var path in paths)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) continue;
            var ext = Path.GetExtension(path);
            if (ext.Equals(".zip", StringComparison.OrdinalIgnoreCase))
            {
                using var archive = ZipFile.OpenRead(path);
                foreach (var entry in archive.Entries)
                {
                    var eExt = Path.GetExtension(entry.Name);
                    if (!IsSupportedFontExt(eExt)) continue;
                    using var stream = entry.Open();
                    var title = BuildFontTitle(entry.Name);
                    if (InstallFontStream(stream, entry.Name, title))
                        count++;
                }
            }
            else if (IsSupportedFontExt(ext))
            {
                using var stream = File.OpenRead(path);
                var fileName = Path.GetFileName(path);
                if (InstallFontStream(stream, fileName, BuildFontTitle(fileName)))
                    count++;
            }
        }
        if (count > 0) BroadcastFontChange();
        return count;
    }

    private static bool IsSupportedFontExt(string ext) =>
        ext.Equals(".ttf", StringComparison.OrdinalIgnoreCase) ||
        ext.Equals(".otf", StringComparison.OrdinalIgnoreCase);

    private static string BuildFontTitle(string fileName)
    {
        var baseName = Path.GetFileNameWithoutExtension(fileName).Replace('_', ' ').Replace('-', ' ');
        var suffix = Path.GetExtension(fileName).Equals(".otf", StringComparison.OrdinalIgnoreCase)
            ? "(OpenType)"
            : "(TrueType)";
        return $"{baseName} {suffix}";
    }

    private static bool InstallFontStream(Stream source, string fileName, string registryTitle)
    {
        try
        {
            bool elevated = IsElevated();
            string targetDir = elevated ? SystemFontsDir : UserFontsDir;
            Directory.CreateDirectory(targetDir);
            string destPath = Path.Combine(targetDir, fileName);

            using (var fs = File.Create(destPath))
            {
                source.CopyTo(fs);
            }

            string regValue = elevated ? fileName : destPath;
            using var root = elevated ? Registry.LocalMachine : Registry.CurrentUser;
            using var key = root.CreateSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts", writable: true);
            key?.SetValue(registryTitle, regValue, RegistryValueKind.String);

            AddFontResourceW(destPath);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void BroadcastFontChange()
    {
        SendMessageTimeout(HwndBroadcast, WmFontChange, IntPtr.Zero, IntPtr.Zero, 0x0002, 1000, out _);
    }
}

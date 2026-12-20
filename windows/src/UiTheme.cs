using System.Drawing;
using System.Drawing.Drawing2D;

namespace OpenTamilKeyboardWindows;

internal static class UiTheme
{
    public static readonly Color Navy = Color.FromArgb(20, 30, 43);          // #141E2B (matches Play Store logo)
    public static readonly Color NavyLight = Color.FromArgb(30, 44, 62);     // #1E2C3E
    public static readonly Color Accent = Color.FromArgb(46, 191, 249);      // #2EBFF9 (matches keyboard glyph)
    public static readonly Color AccentDark = Color.FromArgb(14, 134, 212);  // #0E86D4
    public static readonly Color AccentSoft = Color.FromArgb(232, 246, 255); // #E8F6FF
    public static readonly Color Bg = Color.FromArgb(245, 247, 251);         // #F5F7FB
    public static readonly Color Card = Color.White;
    public static readonly Color Border = Color.FromArgb(224, 231, 240);     // #E0E7F0
    public static readonly Color Text = Color.FromArgb(15, 23, 42);          // #0F172A
    public static readonly Color Muted = Color.FromArgb(88, 102, 122);       // #58667A
    public static readonly Color Success = Color.FromArgb(16, 148, 92);
    public static readonly Color SuccessSoft = Color.FromArgb(232, 250, 241);

    public static void ApplyAppIcon(Form form)
    {
        try
        {
            if (Environment.ProcessPath is string p && File.Exists(p))
                form.Icon = Icon.ExtractAssociatedIcon(p);
        }
        catch { }
    }

    public static Image? LoadAppLogoImage(int size)
    {
        try
        {
            if (Environment.ProcessPath is string p && File.Exists(p))
            {
                using var ic = Icon.ExtractAssociatedIcon(p);
                if (ic is not null)
                {
                    var bmp = new Bitmap(size, size);
                    using var g = Graphics.FromImage(bmp);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.DrawIcon(ic, new Rectangle(0, 0, size, size));
                    return bmp;
                }
            }
        }
        catch { }
        return null;
    }

    public static GraphicsPath RoundedRect(Rectangle bounds, int radius)
    {
        int d = Math.Max(2, radius * 2);
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static Button MakePrimaryButton(string text, int width = 128, int height = 36)
    {
        var btn = new Button
        {
            Text = text,
            Width = width,
            Height = height,
            FlatStyle = FlatStyle.Flat,
            BackColor = AccentDark,
            ForeColor = Color.White,
            Font = new Font("Segoe UI Semibold", 9.5f),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false,
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(11, 114, 181);
        btn.FlatAppearance.MouseDownBackColor = Color.FromArgb(9, 98, 156);
        return btn;
    }

    public static Button MakeSecondaryButton(string text, int width = 104, int height = 36)
    {
        var btn = new Button
        {
            Text = text,
            Width = width,
            Height = height,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.White,
            ForeColor = Text,
            Font = new Font("Segoe UI", 9.5f),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false,
        };
        btn.FlatAppearance.BorderColor = Border;
        btn.FlatAppearance.BorderSize = 1;
        btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(241, 245, 249);
        return btn;
    }

    public static Panel BuildBrandHeader(string title, string subtitle, string? badgeText = null)
    {
        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 82,
            BackColor = Navy,
            Padding = new Padding(20, 14, 20, 14),
        };

        var pic = new PictureBox
        {
            Size = new Size(46, 46),
            Location = new Point(20, 18),
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.Transparent,
            Image = LoadAppLogoImage(64),
        };
        header.Controls.Add(pic);

        var lblTitle = new Label
        {
            Text = title,
            ForeColor = Color.White,
            Font = new Font("Segoe UI Semibold", 14.5f),
            AutoSize = true,
            Location = new Point(78, 16),
            BackColor = Color.Transparent,
        };
        header.Controls.Add(lblTitle);

        var lblSub = new Label
        {
            Text = subtitle,
            ForeColor = Color.FromArgb(182, 198, 218),
            Font = new Font("Segoe UI", 9f),
            AutoSize = true,
            Location = new Point(79, 44),
            BackColor = Color.Transparent,
        };
        header.Controls.Add(lblSub);

        if (!string.IsNullOrEmpty(badgeText))
        {
            var badge = new Label
            {
                Text = badgeText,
                ForeColor = Accent,
                BackColor = NavyLight,
                Font = new Font("Segoe UI Semibold", 8.5f),
                AutoSize = true,
                Padding = new Padding(10, 5, 10, 5),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
            };
            header.Controls.Add(badge);
            header.Resize += (_, _) =>
            {
                badge.Location = new Point(header.ClientSize.Width - badge.Width - 20, (header.Height - badge.Height) / 2);
            };
            badge.Location = new Point(header.ClientSize.Width - badge.Width - 20, (header.Height - badge.Height) / 2);
        }

        // Subtle sky-blue bottom accent bar
        var bar = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 3,
            BackColor = Accent,
        };
        header.Controls.Add(bar);

        return header;
    }

    public sealed class ModernMenuRenderer : ToolStripProfessionalRenderer
    {
        public ModernMenuRenderer() : base(new ModernColorTable()) { }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? (e.Item.Selected ? AccentDark : Text) : Muted;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(4, 2, e.Item.Width - 8, e.Item.Height - 4);
            if (e.Item.Selected && e.Item.Enabled)
            {
                using var path = RoundedRect(rect, 5);
                using var brush = new SolidBrush(AccentSoft);
                g.FillPath(brush, path);
            }
        }
    }

    private sealed class ModernColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Color.White;
        public override Color ImageMarginGradientBegin => Color.White;
        public override Color ImageMarginGradientMiddle => Color.White;
        public override Color ImageMarginGradientEnd => Color.White;
        public override Color MenuBorder => Border;
        public override Color SeparatorDark => Border;
        public override Color SeparatorLight => Color.Transparent;
        public override Color CheckBackground => AccentSoft;
        public override Color CheckSelectedBackground => AccentSoft;
        public override Color CheckPressedBackground => AccentSoft;
        public override Color MenuItemBorder => Color.Transparent;
    }
}

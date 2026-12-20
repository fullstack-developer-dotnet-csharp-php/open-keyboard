using System.Drawing;

namespace OpenTamilKeyboardWindows;

public sealed class TypingGuideForm : Form
{
    public TypingGuideForm(string activeLayoutName, bool isBuiltIn)
    {
        Text = "Open Tamil Keyboard — Typing Guide";
        Size = new Size(640, 620);
        MinimumSize = new Size(560, 520);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = UiTheme.Bg;
        Font = new Font("Segoe UI", 9.5f);
        UiTheme.ApplyAppIcon(this);

        var header = UiTheme.BuildBrandHeader(
            "Typing Guide",
            "Shift, CapsLock, Sanskrit / Grantha & Quick Shortcuts",
            $"Active: {activeLayoutName}");

        var scroll = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            Padding = new Padding(18, 14, 18, 14),
            BackColor = UiTheme.Bg,
        };

        var stack = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = UiTheme.Bg,
        };

        // Card 1: Modifier Keys
        var modRows = isBuiltIn
            ? new (string, string)[]
            {
                ("Normal key (no Shift)", "Tamil (active layout)"),
                ("Left Shift + A–Z", "English CAPS (A–Z)"),
                ("Right Shift + a–z", "English small (a–z)  •  no Sanskrit on Shift"),
                ("Shift + Digits / Symbols", "Always physical Shift (< > ? : \" { } | ~ !–))"),
                ("Sanskrit (Tamil 26 / Simple)", "qg..ig (Tamil 26)  •  ql..il (Simple)"),
                ("Sanskrit (DT layouts)", "qgg..igg (Tamil 26DT)  •  qll..ill (SimpleDT)"),
            }
            : new (string, string)[]
            {
                ("Imported XML Active", "Shift + key passes directly into XML layout rules"),
                ("Space & Enter", "Commits matching XML rules before resetting buffer"),
                ("Mouse Click / Alt+Tab", "Automatically resets composition buffer"),
            };
        var cards = new List<(Panel Card, TableLayoutPanel Table)>
        {
            MakeTableCard("Modifier Keys", "How CapsLock, Left Shift, and Right Shift work", modRows, 575),
            MakeTableCard(
                "Uyir + Dot (DT Layouts)",
                "Double-tap for long vowel (ஆ, ஈ, ஊ, ஏ, ஓ)  •  Dot for uyir + ஃ",
                [
                    ("அ", "Tamil 26DT:  hg → அஃ    hh → ஆ      |      SimpleDT:  zl → அஃ    zz → ஆ"),
                    ("இ", "Tamil 26DT:  jg → இஃ    jj → ஈ      |      SimpleDT:  xl → இஃ    xx → ஈ"),
                    ("உ", "Tamil 26DT:  kg → உஃ    kk → ஊ      |      SimpleDT:  cl → உஃ    cc → ஊ"),
                    ("எ", "Tamil 26DT:  lg → எஃ    ll → ஏ      |      SimpleDT:  vl → எஃ    vv → ஏ"),
                    ("ஐ", "Tamil 26DT:  yg → ஐஃ                |      SimpleDT:  bl → ஐஃ"),
                    ("ஒ", "Tamil 26DT:  ng → ஒஃ    nn → ஓ      |      SimpleDT:  nl → ஒஃ    nn → ஓ"),
                    ("ஔ / ஃ", "Tamil 26DT:  mg → ஃ                 |      SimpleDT:  ml → ஃ"),
                ], 575),
            MakeTableCard(
                "Default Global Hotkeys",
                "Customize anytime in Settings & Hotkeys...",
                [
                    ("Alt + 0", "Off (System English)"),
                    ("Alt + 1  /  Alt + 2", "Tamil 26  /  Tamil 26DT"),
                    ("Alt + 3  /  Alt + 4", "Simple  /  SimpleDT"),
                    ("Alt + 5  /  Alt + 6", "Tamil 99  /  English"),
                    ("Double-click tray icon", "Quick toggle Off / last used layout"),
                ], 575),
        };
        foreach (var (card, _) in cards)
            stack.Controls.Add(card);

        void LayoutCards()
        {
            int w = Math.Max(490, scroll.ClientSize.Width - 40);
            foreach (var (card, tbl) in cards)
            {
                card.Width = w;
                tbl.Width = w - 32;
                tbl.PerformLayout();
                card.Height = tbl.Bottom + 16;
            }
        }
        scroll.Resize += (_, _) => LayoutCards();
        Shown += (_, _) => LayoutCards();

        scroll.Controls.Add(stack);

        var footer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 58,
            BackColor = Color.White,
            Padding = new Padding(18, 10, 18, 10),
        };
        footer.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = UiTheme.Border });

        var lblOffline = new Label
        {
            Text = "100% offline  •  Zero ads  •  Zero license checks  •  Kavin Tech Services",
            ForeColor = UiTheme.Muted,
            Font = new Font("Segoe UI", 8.75f),
            AutoSize = true,
            Location = new Point(18, 21),
        };
        var btnClose = UiTheme.MakePrimaryButton("Close", 104, 34);
        btnClose.DialogResult = DialogResult.OK;
        btnClose.Location = new Point(footer.ClientSize.Width - btnClose.Width - 18, 12);
        footer.Resize += (_, _) => btnClose.Location = new Point(footer.ClientSize.Width - btnClose.Width - 18, 12);

        footer.Controls.Add(lblOffline);
        footer.Controls.Add(btnClose);

        Controls.Add(scroll);
        Controls.Add(footer);
        Controls.Add(header);
        AcceptButton = btnClose;
        CancelButton = btnClose;
    }

    private static (Panel Card, TableLayoutPanel Table) MakeTableCard(string title, string subtitle, (string Left, string Right)[] rows, int width)
    {
        var card = new Panel
        {
            Width = width,
            BackColor = UiTheme.Card,
            Margin = new Padding(0, 0, 0, 14),
            Padding = new Padding(16, 14, 16, 12),
            AutoSize = false,
        };
        card.Paint += (_, e) =>
        {
            using var pen = new Pen(UiTheme.Border);
            e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
        };

        var lblTitle = new Label
        {
            Text = title,
            Font = new Font("Segoe UI Semibold", 11f),
            ForeColor = UiTheme.Text,
            AutoSize = true,
            Location = new Point(16, 12),
        };
        var lblSub = new Label
        {
            Text = subtitle,
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = UiTheme.Muted,
            AutoSize = true,
            Location = new Point(16, 35),
        };
        card.Controls.Add(lblTitle);
        card.Controls.Add(lblSub);

        var tbl = new TableLayoutPanel
        {
            ColumnCount = 2,
            RowCount = rows.Length,
            Location = new Point(16, 60),
            Width = width - 32,
            AutoSize = true,
            CellBorderStyle = TableLayoutPanelCellBorderStyle.Single,
            BackColor = UiTheme.Border,
        };
        tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32f));
        tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68f));

        for (int i = 0; i < rows.Length; i++)
        {
            var bg = i % 2 == 0 ? Color.White : Color.FromArgb(248, 250, 252);
            var l = new Label
            {
                Text = rows[i].Left,
                BackColor = bg,
                ForeColor = UiTheme.AccentDark,
                Font = new Font("Segoe UI Semibold", 9f),
                Dock = DockStyle.Fill,
                Padding = new Padding(8, 6, 8, 6),
                Margin = new Padding(0),
                AutoSize = true,
            };
            var r = new Label
            {
                Text = rows[i].Right,
                BackColor = bg,
                ForeColor = UiTheme.Text,
                Font = new Font("Nirmala UI", 9f),
                Dock = DockStyle.Fill,
                Padding = new Padding(8, 6, 8, 6),
                Margin = new Padding(0),
                AutoSize = true,
            };
            tbl.Controls.Add(l, 0, i);
            tbl.Controls.Add(r, 1, i);
        }
        card.Controls.Add(tbl);
        tbl.PerformLayout();
        card.Height = tbl.Bottom + 16;
        return (card, tbl);
    }
}

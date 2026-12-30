using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SellCheck {
class RecentWindow : BronzeWindow {
    // Double buffered, so the list doesn't flicker when it's redrawn.
    class SmoothList : ListView {
        public SmoothList() { SetStyle(ControlStyles.OptimizedDoubleBuffer, true); }
        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        static IntPtr plain;
        // Windows Forms can't read the app's own font back from the title row, and then quietly leaves it Windows white.
        // A Windows font on that row lets the app paint it; the titles are still written in the app's own.
        public void DarkTitles() {
            if (plain == IntPtr.Zero) plain = new Font("Segoe UI", 15 * Art.K, GraphicsUnit.Pixel).ToHfont();
            SendMessage(SendMessage(Handle, 0x101F, IntPtr.Zero, IntPtr.Zero), 0x30, plain, (IntPtr)1);
        }
    }
    static readonly Color Bg = Art.Bg, Fg = Art.Fg, Dim = Art.Dim;
    readonly Font fb = Fonts.Title(17 * Art.K), fh = Fonts.Semi(14 * Art.K);
    static readonly string[] Heads = { "Item", "Price", "What to do", "How sure", "Checked", "In shop" };
    static readonly int[] Share = { 28, 18, 16, 17, 10, 11 };
    readonly SmoothList lv;
    readonly Label none;
    readonly Button mark;
    int by = 2;
    bool down = true;
    public RecentWindow(Icon ic) {
        Text = "Recent checks";
        Icon = ic;
        CanSize = true;
        Font = Fonts.Body(15 * Art.K);
        ClientSize = new Size(Art.Px(900), Art.Px(540));
        MinimumSize = new Size(Art.Px(700), Art.Px(340));
        int top = BarHeight, pad = Art.Px(14);
        lv = new SmoothList { View = View.Details, FullRowSelect = true, HideSelection = false, BorderStyle = BorderStyle.None,
            OwnerDraw = true, BackColor = Bg, ForeColor = Fg,
            Bounds = new Rectangle(pad, top + Art.Px(8), ClientSize.Width - pad * 2, ClientSize.Height - top - Art.Px(70)),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
        lv.DrawColumnHeader += (s, e) => Head(e);
        lv.DrawItem += (s, e) => {};
        lv.DrawSubItem += (s, e) => Cell(e);
        foreach (var x in Heads) lv.Columns.Add(x, 100);
        lv.DoubleClick += (s, e) => OpenSel();
        lv.SelectedIndexChanged += (s, e) => UpdateMarkButton();
        Controls.Add(lv);
        Load += (s, e) => {
            lv.DarkTitles();
            Fit();
        };
        // Enter opens the listings and Delete removes, so the list works without a mouse
        lv.KeyDown += (s, e) => {
            if (e.KeyCode == Keys.Enter)
                OpenSel();
            else if (e.KeyCode == Keys.Delete && lv.SelectedItems.Count > 0)
                History.Remove(Sel());
            else
                return;
            e.Handled = true;
        };
        lv.Resize += (s, e) => Fit();
        lv.ColumnClick += (s, e) => {
            if (e.Column == by)
                down = !down;
            else {
                by = e.Column;
                down = by != 0;
            }
            Fill();
        };
        Controls.Add(new BronzeScrollBar(lv) { Visible = true, Size = new Size(1, 1) });
        none = new Label { Text = "Items you check in the game show up here.", ForeColor = Dim, AutoSize = true,
            Location = new Point(Art.Px(26), top + Art.Px(46)), BackColor = Bg };
        Controls.Add(none);
        none.BringToFront();
        var open = Btn("See listings", 14, 136, AnchorStyles.Left);
        open.Click += (s, e) => OpenSel();
        mark = Btn("Mark as in shop", 160, 176, AnchorStyles.Left);
        mark.Click += (s, e) => {
            var x = Sel();
            if (x.Count > 0) History.Mark(x);
        };
        var del = Btn("Remove", 346, 112, AnchorStyles.Left);
        del.Click += (s, e) => {
            var x = Sel();
            if (x.Count > 0) History.Remove(x);
        };
        var clr = Btn("Clear all", 766, 120, AnchorStyles.Right);
        clr.Click += (s, e) => {
            if (History.All.Count > 0 &&
                MessageBox.Show(this, "Remove all " + History.All.Count + " checks from this list?", Text, MessageBoxButtons.OKCancel) ==
                    DialogResult.OK)
                History.Clear();
        };
        History.Changed = () => {
            if (!IsDisposed) Fill();
        };
        FormClosed += (s, e) => History.Changed = null;
        Fill();
    }
    Button Btn(string t, int x, int w, AnchorStyles side) {
        var b = new BronzeButton { Text = t, Font = fb, Location = new Point(Art.Px(x), ClientSize.Height - Art.Px(50)),
            Size = new Size(Art.Px(w), Art.Px(36)), Anchor = AnchorStyles.Bottom | side };
        Controls.Add(b);
        return b;
    }
    // The columns always fill the list, so the title row has no bare Windows-coloured gap at its end.
    bool fitting;
    void Fit() {
        int w = lv.ClientSize.Width, used = 0;
        if (w < 100 || fitting) return;
        fitting = true;
        for (int i = 0; i < Share.Length; i++) {
            int c = i == Share.Length - 1 ? w - used : w * Share[i] / 100;
            if (lv.Columns[i].Width != c) lv.Columns[i].Width = c;
            used += c;
        }
        fitting = false;
    }
    internal bool TitlesPainted; // for the tests
    void Head(DrawListViewColumnHeaderEventArgs e) {
        TitlesPainted = true;
        var g = e.Graphics;
        var r = e.Bounds;
        using (var b = new SolidBrush(Art.Strip)) g.FillRectangle(b, r);
        using (var b = new SolidBrush(Art.Line)) {
            g.FillRectangle(b, r.X, r.Bottom - 1, r.Width, 1);
            if (e.ColumnIndex > 0) g.FillRectangle(b, r.X, r.Y + r.Height / 4, 1, r.Height / 2);
        }
        TextRenderer.DrawText(g, Heads[e.ColumnIndex], fh, new Rectangle(r.X + Art.Px(6), r.Y, r.Width - Art.Px(20), r.Height),
            e.ColumnIndex == by ? Art.Gold : Art.Link, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        if (e.ColumnIndex == by) {
            float x = r.X + Art.Px(6) + TextRenderer.MeasureText(Heads[by], fh).Width + 2 * Art.K, y = r.Y + r.Height / 2f, a = 4 * Art.K,
                  d = down ? a / 2 : -a / 2;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(Art.Gold))
                g.FillPolygon(b, new[] { new PointF(x, y - d), new PointF(x + 2 * a, y - d), new PointF(x + a, y + d) });
        }
    }
    void Cell(DrawListViewSubItemEventArgs e) {
        var r = e.ColumnIndex == 0 ? new Rectangle(e.Bounds.X, e.Bounds.Y, lv.Columns[0].Width, e.Bounds.Height) : e.Bounds;
        using (var b = new SolidBrush(e.Item.Selected ? Color.FromArgb(56, 42, 23) : Bg)) e.Graphics.FillRectangle(b, r);
        TextRenderer.DrawText(e.Graphics, e.SubItem.Text, lv.Font, new Rectangle(r.X + Art.Px(6), r.Y, r.Width - Art.Px(8), r.Height),
            e.ColumnIndex == 0 ? e.Item.ForeColor : e.SubItem.ForeColor,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
    List<Seen> Sel() { return lv.SelectedItems.Cast<ListViewItem>().Select(i => (Seen)i.Tag).ToList(); }
    void UpdateMarkButton() {
        var x = Sel();
        mark.Text = x.Count > 0 && x.All(s => s.Listed != DateTime.MinValue) ? "Not in shop" : "Mark as in shop";
    }
    void OpenSel() {
        var x = Sel();
        if (x.Count > 0) Links.Open(x[0].Url);
    }
    static string When(DateTime t) {
        return t == DateTime.MinValue  ? ""
            : t.Date == DateTime.Today ? t.ToString("h:mm tt", CultureInfo.InvariantCulture)
                                       : t.ToString("MMM d", CultureInfo.InvariantCulture);
    }
    static Color ActionColor(Seen s) {
        switch (s.Verdict) {
            case "VALUABLE":
            case "DON'T SELL THIS CHEAP":
            case "GOOD SALE": return Art.Good;
            case "Sell":
            case "Worth":
            case "Salvage":
            case "Disenchant":
            case "Check": return Art.ForAction(s.Verdict);
            case "DECENT SALE":
            case "PROBABLY WORTH SELLING": return Art.Fair;
            case "CHECK THE LISTINGS":
            case "CHECK BEFORE SELLING": return Art.Care;
            default: return Dim;
        }
    }
    void Fill() {
        var keep = new HashSet<string>(Sel().Select(s => s.Key));
        int top = lv.TopItem == null ? 0 : lv.TopItem.Index;
        lv.BeginUpdate();
        lv.Items.Clear();
        Func<Seen, IComparable> key = s => by == 0 ? (IComparable)s.Name.ToLowerInvariant()
            : by == 1                              ? History.Asked(s)
            : by == 3                              ? s.Sure
            : by == 4                              ? (IComparable)s.T
            : by == 5                              ? (IComparable)s.Listed
                                                   : s.Rank;
        var q = down ? History.All.OrderByDescending(key) : History.All.OrderBy(key);
        foreach (var s in q.ThenByDescending(s => s.T)) {
            bool shop = s.Listed != DateTime.MinValue;
            var it = new ListViewItem(s.Name) { Tag = s, UseItemStyleForSubItems = false, Selected = keep.Contains(s.Key),
                ForeColor = shop     ? Dim
                    : s.Rarity == "" ? Fg
                                     : Card.RarityColor(s.Rarity),
                BackColor = Bg };
            Action<string, Color> add = (t, col) => it.SubItems.Add(t, shop ? Dim : col, Bg, lv.Font);
            add(s.Price != "" ? s.Price : "No price", s.Price != "" ? Fg : Dim);
            add(Card.Sentence(s.Verdict), ActionColor(s));
            add(s.Sure, Card.SureColor(s.Sure));
            add(When(s.T), Dim);
            it.SubItems.Add(When(s.Listed), Art.Link, Bg, lv.Font);
            lv.Items.Add(it);
        }
        if (top > 0 && top < lv.Items.Count) try {
                lv.TopItem = lv.Items[top];
            } catch {}
        lv.EndUpdate();
        Fit();
        lv.Invalidate(true);
        none.Visible = lv.Items.Count == 0;
        UpdateMarkButton();
    }
}
}

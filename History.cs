using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace SellCheck {
// Everything checked in the last two weeks, kept in one small text file on this computer.
class Seen {
    public DateTime T;
    public string Key = "", Name = "", Verdict = "", Price = "", Url = "", Rarity = "", Sure = "";
    public DateTime Listed = DateTime.MinValue;
    public double Ex;
    public int Tone;
    public double Rank {
        get { return Math.Max(Ex, Tone == 2 ? 150 : Tone == 1 ? 3 : 0); }
    }
}

static class History {
    const int Days = 14, Most = 500; // older or extra checks are dropped
    public static string FilePath = "";
    public static List<Seen> All = new List<Seen>();
    public static Action Changed;
    static string Clean(string s) { return (s ?? "").Replace('\t', ' ').Replace('\n', ' ').Replace("\r", ""); }
    static string Id(string text) {
        using (var h = System.Security.Cryptography.SHA256.Create()) return Convert.ToBase64String(
            h.ComputeHash(Encoding.UTF8.GetBytes(System.Text.RegularExpressions.Regex.Replace(text, @"-+\s*Note:[^\n]*\s*$", "").Trim())),
            0, 12);
    }
    public static void Load(string file) {
        FilePath = file;
        All.Clear();
        try {
            foreach (var l in Files.Lines(file, 4 << 20)) {
                if (l.Length > 20000 || All.Count >= Most) continue;
                var p = l.Split(new[] { '\t' });
                DateTime t;
                double ex;
                int tone;
                if (p.Length < 8 ||
                    !DateTime.TryParseExact(p[0], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out t) ||
                    !double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out ex) || !int.TryParse(p[3], out tone))
                    continue;
                if (double.IsNaN(ex) || double.IsInfinity(ex)) ex = 0;
                if (t > DateTime.Now.AddDays(-Days) && t < DateTime.Now.AddDays(1)) {
                    var x = new Seen { T = t, Key = p[1], Ex = ex, Tone = tone, Name = p[4], Verdict = p[5], Price = p[6], Url = p[7] };
                    if (p.Length >= 11) {
                        x.Rarity = p[8];
                        x.Sure = p[9];
                        DateTime ld;
                        if (DateTime.TryParseExact(p[10], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out ld))
                            x.Listed = ld;
                    } else
                        Upgrade(x);
                    All.Add(x);
                }
            }
        } catch (Exception) {}
    }
    // Checks saved by versions before 1.2 had ranges and other verdict names.
    static void Upgrade(Seen x) {
        int i = x.Price.IndexOf(" to ");
        if (i > 0 && x.Price.Length < 30) {
            x.Price = x.Price.Substring(i + 4);
            x.Sure = "Rough guess";
        }
        if (x.Ex > 0 && x.Price != "" &&
            (x.Verdict == "WORTH SELLING" || x.Verdict == "WORTH A LITTLE" || x.Verdict == "CHECK BEFORE SELLING" ||
                x.Verdict == "DON'T SELL THIS CHEAP"))
            x.Verdict = x.Ex >= 145 ? "VALUABLE"
                : x.Ex >= 60        ? "GOOD SALE"
                : x.Ex >= 12        ? "DECENT SALE"
                : x.Ex >= 3         ? "SMALL SALE"
                                    : "LOW VALUE";
        x.Price = Short(x.Price);
    }
    // The price shown, in exalted, so different currencies sort properly.
    public static Func<PriceBook> Book;
    public static double Asked(Seen s) {
        var m = System.Text.RegularExpressions.Regex.Match(s.Price, @"([\d.,]+) (divine|chaos|exalted)");
        if (!m.Success) return -1;
        var b = Book == null ? null : Book();
        double d = b != null && b.DivEx > 0 ? b.DivEx : 291, c = b != null && b.ChaosEx > 0 ? b.ChaosEx : 12;
        return Item.Num(m.Groups[1].Value) * (m.Groups[2].Value == "divine" ? d : m.Groups[2].Value == "chaos" ? c : 1);
    }
    static string Short(string p) {
        return p.Replace("List for about ", "").Replace("Start at ", "").Replace("Average: ", "").Replace("Maybe ", "");
    }
    public static void Mark(IEnumerable<Seen> l) {
        var x = l.ToList();
        bool on = x.Any(s => s.Listed == DateTime.MinValue);
        foreach (var s in x) s.Listed = on ? DateTime.Now : DateTime.MinValue;
        Save();
    }
    public static bool Dirty; // a new check is written a moment after its card is on screen
    public static void Flush() {
        if (Dirty) Save();
    }
    static void Save() {
        Dirty = false;
        if (FilePath == "") return;
        Files.Save(FilePath,
            tmp => File.WriteAllLines(tmp,
                All.Select(
                       s => string.Join("\t",
                           new[] { s.T.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), s.Key,
                               s.Ex.ToString("0.###", CultureInfo.InvariantCulture), s.Tone.ToString(), s.Name, s.Verdict, s.Price, s.Url,
                               s.Rarity, s.Sure,
                               s.Listed == DateTime.MinValue ? ""
                                                             : s.Listed.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) }))
                    .ToArray()));
        if (Changed != null) Changed();
    }
    // Checking the same item again updates its row instead of adding another.
    public static void Add(string text, Result r) {
        string k = Id(text);
        var was = All.FirstOrDefault(s => s.Key == k);
        All.RemoveAll(s => s.Key == k);
        All.RemoveAll(s => s.T < DateTime.Now.AddDays(-Days));
        if (All.Count >= Most) All.RemoveRange(0, All.Count - Most + 1);
        All.Add(new Seen { T = DateTime.Now, Key = k, Ex = r.Ex,
            Tone = r.Tone == Tone.High ? 2
                : r.Tone == Tone.Maybe ? 1
                                       : 0,
            Name = Clean(r.Title +
                (r.Sub.Contains("  -  ") && !r.Title.Contains(r.Sub.Substring(0, r.Sub.IndexOf("  -  ")))
                        ? " (" + r.Sub.Substring(0, r.Sub.IndexOf("  -  ")) + ")"
                        : "")),
            Verdict = Clean(r.Act != "" && !r.Wait ? r.Act : r.Verdict), Price = Short(Clean(r.Price)), Url = Clean(r.Url),
            Rarity = Clean(r.Rarity), Sure = Clean(r.Sure), Listed = was == null ? DateTime.MinValue : was.Listed });
        Dirty = true;
    }
    // Empties the list and deletes the request log with it.
    public static void Clear() {
        All.Clear();
        Save();
        Sage.ClearLog();
    }
    public static void Remove(IEnumerable<Seen> l) {
        var x = l.ToList();
        All.RemoveAll(s => x.Contains(s));
        Save();
    }
}

class Recent : Framed {
    // Double buffered, so the list doesn't flicker when it's redrawn.
    class List2 : ListView {
        public List2() { SetStyle(ControlStyles.OptimizedDoubleBuffer, true); }
    }
    static readonly Color Bg = Art.Bg, Fg = Art.Fg, Dim = Art.Dim;
    readonly Font fb = Type2.Title(17 * Art.K), fh = Type2.Semi(14 * Art.K);
    static readonly string[] Heads = { "Item", "Price", "What to do", "How sure", "Checked", "In shop" };
    static readonly int[] Share = { 34, 14, 18, 13, 10, 11 };
    readonly ListView lv;
    readonly Label none;
    readonly Button mark;
    int by = 2;
    bool down = true;
    public Recent(Icon ic) {
        Text = "Recent checks";
        Icon = ic;
        CanSize = true;
        Font = Type2.Body(15 * Art.K);
        ClientSize = new Size(Art.Px(900), Art.Px(540));
        MinimumSize = new Size(Art.Px(700), Art.Px(340));
        int top = Top2, pad = Art.Px(14);
        lv = new List2 { View = View.Details, FullRowSelect = true, HideSelection = false, BorderStyle = BorderStyle.None, OwnerDraw = true,
            BackColor = Bg, ForeColor = Fg,
            Bounds = new Rectangle(pad, top + Art.Px(8), ClientSize.Width - pad * 2, ClientSize.Height - top - Art.Px(70)),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
        lv.DrawColumnHeader += (s, e) => Head(e);
        lv.DrawItem += (s, e) => {};
        lv.DrawSubItem += (s, e) => Cell(e);
        foreach (var x in Heads) lv.Columns.Add(x, 100);
        lv.DoubleClick += (s, e) => OpenSel();
        lv.SelectedIndexChanged += (s, e) => Name2();
        Controls.Add(lv);
        Load += (s, e) => Fit();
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
        Controls.Add(new BronzeScroll(lv) { Visible = true, Size = new Size(1, 1) });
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
    void Head(DrawListViewColumnHeaderEventArgs e) {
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
    void Name2() {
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
    static Color WorthC(Seen s) {
        switch (s.Verdict) {
            case "VALUABLE":
            case "DON'T SELL THIS CHEAP":
            case "GOOD SALE": return Art.Good;
            case "Sell":
            case "Worth": return Art.Good;
            case "Salvage": return Color.FromArgb(226, 150, 72);
            case "Disenchant": return Color.FromArgb(120, 170, 215);
            case "Check": return Art.Care;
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
                                     : Popup.RarityOf(s.Rarity),
                BackColor = Bg };
            Action<string, Color> add = (t, col) => it.SubItems.Add(t, shop ? Dim : col, Bg, lv.Font);
            add(s.Price != "" ? s.Price : "No price", s.Price != "" ? Fg : Dim);
            add(Popup.Sentence(s.Verdict), WorthC(s));
            add(s.Sure, Popup.SureC(s.Sure));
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
        Name2();
    }
}
}

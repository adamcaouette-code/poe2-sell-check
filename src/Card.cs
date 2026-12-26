using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;

namespace SellCheck {
class Popup : Form {
    Result r;
    Rectangle btn, rec;
    bool hot, hotRec;
    public Action ShowRecent;
    Point anchor;
    readonly System.Windows.Forms.Timer t = new System.Windows.Forms.Timer { Interval = 150 },
                                        anim = new System.Windows.Forms.Timer { Interval = 10 },
                                        away = new System.Windows.Forms.Timer { Interval = 25 };
    float S = 1;
    bool preview;
    DateTime holdUntil;
    readonly Stopwatch clock = new Stopwatch();
    Sheet card, small;
    Rectangle full;
    const double EntryMs = 120;
    double lastK;
    // the header sticks out past the card on both sides and on top
    static readonly Color Bg = Art.Bg, Strip = Art.Strip, Rule = Art.Line, Fg = Art.Fg, Dim = Art.Dim;
    const int CardW = 266, Side = 23, Above = 85, ArtW = 312;
    bool more;
    DateTime leftAt;
    // Four sizes that are clearly different: name, price, text, small print.
    static readonly float K = Type2.Scale;
    static readonly StringFormat Tight =
        new StringFormat(StringFormat.GenericTypographic) { FormatFlags = 0, Trimming = StringTrimming.None };
    readonly Font fN = Type2.Title(20 * K), fN2 = Type2.Title(17 * K), fN3 = Type2.Title(14 * K), fA = Type2.Title(27 * K),
                  fP = Type2.Semi(22 * K), fP2 = Type2.Semi(18 * K), fV = Type2.Semi(14 * K), fT = Type2.Body(14 * K),
                  fS = Type2.Body(12.5f * K);
    public Func<PriceBook> Book;
    protected override bool ShowWithoutActivation {
        get { return true; }
    }
    protected override CreateParams CreateParams {
        get {
            var c = base.CreateParams;
            c.ExStyle |= 0x08000000 | 0x80000 | 0x80 | 0x8;
            return c;
        }
    }
    public Popup() {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        BackColor = Bg;
        AutoScaleMode = AutoScaleMode.None;
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) S = g.DpiX / 96f;
        t.Tick += (s, e) => {
            if (preview) return;
            if (DateTime.Now < holdUntil) return;
            var c = Cursor.Position;
            var b = full;
            b.Inflate((int)(50 * S), (int)(50 * S));
            int d = (int)(140 * S);
            if (!b.Contains(c) && (Math.Abs(c.X - anchor.X) > d || Math.Abs(c.Y - anchor.Y) > d)) Close2();
        };
        anim.Tick += (s, e) => Step();
        // A left or right click anywhere else closes the card. This only looks at the buttons, so the click still reaches the game or the browser.
        away.Tick += (s, e) => {
            bool on = Inside(Cursor.Position);
            if (Clicked() && !on) {
                Close2();
                return;
            }
            if (anim.Enabled || r == null || r.Act == "") return;
            // details while the mouse is on the card
            if (on) {
                leftAt = DateTime.MinValue;
                if (!more) Open2(true);
            } else if (more) {
                if (leftAt == DateTime.MinValue)
                    leftAt = DateTime.Now;
                else if ((DateTime.Now - leftAt).TotalMilliseconds > 250)
                    Open2(false);
            }
        };
        MouseMove += (s, e) => {
            bool h = btn.Contains(e.Location), h2 = rec.Contains(e.Location);
            if (h != hot || h2 != hotRec) {
                hot = h;
                hotRec = h2;
                Cursor = h || h2 ? Cursors.Hand : Cursors.Default;
                Redraw();
            }
        };
        MouseClick += (s, e) => {
            if (btn.Contains(e.Location))
                OpenListings();
            else {
                bool go = rec.Contains(e.Location);
                Capture = false;
                Close2();
                if (go && ShowRecent != null) BeginInvoke(ShowRecent);
            }
        };
    }
    // also true for a quick click since the last look
    static bool Clicked() {
        bool l = Native.GetAsyncKeyState(1) != 0, r = Native.GetAsyncKeyState(2) != 0;
        return l || r;
    }
    public bool Open {
        get { return Visible; }
    }
    public Result Now {
        get { return r; }
    }
    public void Close2() {
        t.Stop();
        away.Stop();
        anim.Stop();
        Hide();
    }
    public Action<string> Browse;
    public void OpenListings() {
        if (r == null || r.Url == "") return;
        string u = r.Url;
        Capture = false;
        Close2();
        if (Browse != null) Browse(u);
    }
    // Greens for what it's worth. Yellow is only for "be careful".
    public static Color SureC(string s) { return s == "Rough guess" || s == "Check first" || s == "Average price" ? Art.Care : Art.Dim; }
    Color ToneC() {
        switch (r.Verdict) {
            case "GOOD SALE": return Art.Good;
            case "DECENT SALE": return Art.Fair;
        }
        switch (r.Tone) {
            case Tone.High: return Art.Good;
            case Tone.Maybe: return Art.Care;
            case Tone.Low: return Art.Dim;
            default: return Art.Link;
        }
    }
    static int GemAt(string x) {
        int i = Array.IndexOf(new[] { "Normal", "Magic", "Rare", "Unique", "Gem", "Currency" }, x);
        return i < 0 ? 6 : i;
    }
    // The border and the item's name carry its rarity, in colours close to the game's own.
    Color RarityC() { return RarityOf(r.Rarity); }
    public static Color RarityOf(string rarity) {
        switch (rarity) {
            case "Normal": return Color.FromArgb(200, 200, 200);
            case "Magic": return Color.FromArgb(143, 143, 255);
            case "Rare": return Color.FromArgb(242, 223, 98);
            case "Unique": return Color.FromArgb(217, 129, 74);
            case "Gem": return Color.FromArgb(60, 190, 180);
            case "Currency": return Color.FromArgb(190, 175, 140);
            default: return Color.FromArgb(105, 112, 118);
        }
    }
    public static string Sentence(string s) { return s.Length < 2 ? s : s.Substring(0, 1) + s.Substring(1).ToLowerInvariant(); }
    static void Gem2(Graphics g, Brush b, float x, float y, float d) {
        x = (int)x;
        y = (int)y;
        d = (int)d + 1;
        g.FillPolygon(
            b, new[] { new PointF(x + d / 2, y), new PointF(x + d, y + d / 2), new PointF(x + d / 2, y + d), new PointF(x, y + d / 2) });
    }
    int Lay(Graphics g, int w, bool draw) {
        int x0 = Art.Px(Side), p = x0 + (int)(14 * S), y = Art.Px(Above) + (int)(9 * S), iw = w - (int)(14 * S) * 2, rail = Art.Rail;
        var sfR = new StringFormat(Tight) { Alignment = StringAlignment.Far, FormatFlags = StringFormatFlags.NoWrap };
        Action<string, Font, Color, int, int> txt = (s, f, c, gap, ind) => {
            if (s == "") return;
            if (ind < 0) {
                float room = iw - Wide(g, r.Sure, fS) - 10 * S;
                ind = 0;
                var q = Sz(g, s, f, room);
                if (draw) using (var b = new SolidBrush(c)) g.DrawString(s, f, b, new RectangleF(p, y, room, q.Height + 2), Tight);
                y += (int)Math.Ceiling(q.Height) + (int)(gap * S);
                return;
            }
            var sz = Sz(g, s, f, iw - ind);
            if (draw) using (var b = new SolidBrush(c)) g.DrawString(s, f, b, new RectangleF(p + ind, y, iw - ind, sz.Height + 2), Tight);
            y += (int)Math.Ceiling(sz.Height) + (int)(gap * S);
        };
        Action<string, Font, Color, float> right = (s, f, c, at) => {
            if (draw) using (var b = new SolidBrush(c)) g.DrawString(s, f, b, new RectangleF(p, at, iw, 40 * S), sfR);
        };
        Action rule = () => {
            if (draw) using (var b = new SolidBrush(Rule)) g.FillRectangle(b, p, y, iw, 1);
            y += 1;
        };
        if (draw) {
            string name = r.Title != "" ? r.Title : Sentence(r.Verdict);
            int bx = Art.Px(50), bw = Art.Px(212), top = Art.Px(43), bh = Art.Px(37);
            var c = r.Title != "" ? RarityC() : Art.Gold;
            var f = Wide(g, name, fN) <= bw ? fN : Wide(g, name, fN2) <= bw ? fN2 : fN3;
            Art.Carved(g, name, f, c, new RectangleF(bx, top, bw, bh));
        }
        if (r.Act != "") {
            var hue = r.Hue == 'g' ? Art.Good
                : r.Hue == 's'     ? Color.FromArgb(226, 150, 72)
                : r.Hue == 'd'     ? Color.FromArgb(120, 170, 215)
                : r.Hue == 'y'     ? Art.Care
                : r.Hue == 'i'     ? Art.Link
                                   : Art.Dim;
            var az = Sz(g, r.Act, fA, 9999);
            var bf = Wide(g, r.Big, fP) <= iw - az.Width - 10 * S ? fP : fP2;
            if (draw) {
                using (var b = new SolidBrush(hue)) g.DrawString(r.Act, fA, b, p, y, Tight);
                if (r.Big != "")
                    using (var b = new SolidBrush(Fg))
                        g.DrawString(r.Big, bf, b, new RectangleF(p, y + (az.Height - Sz(g, r.Big, bf, 9999).Height) / 2, iw, 40 * S), sfR);
            }
            y += (int)Math.Ceiling(az.Height) + (int)(1 * S);
            txt(r.Why, fT, r.Low ? Art.Bad : Dim, 0, 0);
            y += (int)(8 * S);
        }
        if (r.Table.Count > 0) {
            int cols = r.Table[0].Length, first = (int)(62 * S), rh = (int)(22 * S);
            float cw = (iw - first) / (float)(cols - 1);
            for (int i = 0; i < r.Table.Count; i++) {
                var row = r.Table[i];
                bool head = i == 0;
                if (draw && !head) using (var b = new SolidBrush(Art.Line)) g.FillRectangle(b, p, y, iw, 1);
                if (draw)
                    for (int c = 0; c < cols; c++) {
                        var f = head ? fS : fT;
                        float ty = y + (rh - Sz(g, "1 is worth", f, 9999).Height) / 2;
                        if (c == 0) {
                            if (head) continue;
                            using (var b = new SolidBrush(row[0] == "Divine" ? Color.FromArgb(230, 217, 168)
                                           : row[0] == "Chaos"               ? Color.FromArgb(201, 138, 75)
                                                                             : Color.FromArgb(176, 160, 128)))
                                Gem2(g, b, p, y + rh / 2f - 3.5f * S, 7 * S);
                            using (var b = new SolidBrush(Fg)) g.DrawString(row[0], f, b, p + 14 * S, ty, Tight);
                        } else
                            using (var b = new SolidBrush(head ? Dim
                                           : c == cols - 1     ? Art.Gold
                                                               : Fg))
                                g.DrawString(row[c], f, b, new RectangleF(p + first + cw * (c - 1), ty, cw, rh), sfR);
                    }
                y += rh;
            }
            y += (int)(9 * S);
        }
        btn = rec = Rectangle.Empty;
        if (r.Act != "" && !more) {
            sfR.Dispose();
            return y + rail + (int)(4 * S);
        }
        if (r.Act != "") {
            rule();
            y += (int)(6 * S);
            string bs = r.Title != "" ? r.Base : "";
            if (bs != "" || r.Sure != "") {
                right(r.Sure, fS, SureC(r.Sure), y);
                txt(bs == "" ? " " : bs, fS, Dim, 5, r.Sure == "" ? 0 : -1);
            }
        }
        foreach (var l in r.Lines) {
            if (r.Wait && r.Act != "" && l.Text.StartsWith("Asking StashSage")) continue; // already said at the top
            int ind = l.Kind == 'i' || l.Kind == 'w' ? 0 : (int)(16 * S);
            if (ind > 0 && draw) {
                var col = l.Kind == '+' ? Art.Good : Art.Bad;
                using (var b = new SolidBrush(col)) {
                    int n = Art.Px(4), th = Math.Max(2, Art.Px(1.6)), cx = p, cy = y + Art.Px(9);
                    var sm = g.SmoothingMode;
                    g.SmoothingMode = SmoothingMode.None;
                    g.FillRectangle(b, cx, cy, n * 2 + th % 2, th);
                    if (l.Kind == '+') g.FillRectangle(b, cx + n - th / 2, cy + th / 2 - n, th, n * 2);
                    g.SmoothingMode = sm;
                }
            }
            txt(l.Text, fT, l.Kind == 'i' || l.Kind == 'w' ? Dim : Fg, 4, ind);
        }
        y += (int)(6 * S);
        if (r.Craft != "") {
            rule();
            y += (int)(6 * S);
            int cw = (int)Math.Ceiling(Sz(g, "Craft", fV, 9999).Width + 12 * S);
            if (draw) using (var b = new SolidBrush(r.CraftYes ? Art.Good : Dim)) g.DrawString("Craft", fV, b, p, y, Tight);
            txt(r.Craft, fT, Fg, 0, cw);
            txt(r.CraftSub, fS, Dim, 6, cw);
        }
        {
            rule();
            if (r.Url != "") {
                int bh = (int)(32 * S);
                btn = new Rectangle(x0 + rail, y, w - rail * 2, bh);
                if (draw && hot) using (var b = new SolidBrush(Color.FromArgb(44, 34, 20))) g.FillRectangle(b, btn);
                y += (int)(7 * S);
                right("press again", fS, Dim, y + 2 * S);
                txt("See matching listings", fT, Fg, 0, 0);
                y = btn.Bottom;
            } else
                y += (int)(6 * S);
            var rz = Sz(g, "Recent checks", fS, 9999);
            rec = new Rectangle(
                p + iw - (int)rz.Width - (int)(6 * S), y - (int)(3 * S), (int)rz.Width + (int)(14 * S), (int)rz.Height + (int)(6 * S));
            right("Recent checks", fS, hotRec ? Fg : Art.Link, y);
            txt(r.Source == "" ? " " : r.Source, fS, Dim, 6, 0);
        }
        var pb = Book == null ? null : Book();
        double dv = pb == null ? 0 : pb.DivEx, ch = pb == null ? 0 : pb.ChaosEx;
        if (dv > 0 && ch > 0) {
            double old = (DateTime.Now - pb.RatesAt).TotalHours;
            int top = y, th = (int)Math.Ceiling(Sz(g, "1 Divine", fS, 9999).Height), h = th + (int)(9 * S) + (old > 3 ? th : 0);
            if (draw) using (var b = new SolidBrush(Strip)) g.FillRectangle(b, x0 + rail, top, w - rail * 2, h);
            rule();
            if (draw) {
                string a = "1 Div = " + PriceBook.F(Math.Round(dv / ch, dv / ch < 10 ? 1 : 0)) + " Chaos",
                       c = "1 Chaos = " + PriceBook.F(Math.Round(ch, ch < 10 ? 1 : 0)) + " Ex";
                float ty = top + 5 * S, dot = 7 * S, cw = Sz(g, c, fS, 9999).Width, dy = ty + th / 2f - dot / 2;
                var col = Color.FromArgb(179, 166, 141);
                using (var b = new SolidBrush(Color.FromArgb(230, 217, 168))) Gem2(g, b, p, dy, dot);
                using (var b = new SolidBrush(Color.FromArgb(201, 138, 75))) Gem2(g, b, p + iw - cw - dot - 6 * S, dy, dot);
                using (var b = new SolidBrush(col)) {
                    g.DrawString(a, fS, b, p + dot + 7 * S, ty, Tight);
                    g.DrawString(c, fS, b, p + iw - cw, ty, Tight);
                }
                if (old > 3)
                    using (var b = new SolidBrush(Art.Care))
                        g.DrawString("These rates are " + (int)old + " hours old", fS, b, p, ty + th, Tight);
            }
            y = top + h;
        }
        sfR.Dispose();
        return y + rail;
    }
    float Wide(Graphics g, string s, Font f) { return Sz(g, s, f, 9999).Width; }
    static readonly Bitmap probe = new Bitmap(1, 1);
    readonly Dictionary<string, SizeF> sizes = new Dictionary<string, SizeF>();
    SizeF Sz(Graphics g, string s, Font f, float w) {
        string k = s + "\n" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(f) + "\n" + w;
        SizeF z;
        if (!sizes.TryGetValue(k, out z)) {
            if (sizes.Count > 400) sizes.Clear();
            sizes[k] = z = g.MeasureString(s, f, (int)w, Tight);
        }
        return z;
    }
    int Measure() {
        using (var g = Graphics.FromImage(probe)) {
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            return Lay(g, Art.Px(CardW), false);
        }
    }
    // The part of the window you can see. The rest is shadow, or nothing at all.
    bool Inside(Point c) {
        int x = c.X - full.X, y = c.Y - full.Y, x0 = Art.Px(Side), top = Art.Px(Above);
        return y >= top ? x >= x0 && x < x0 + Art.Px(CardW) && y < full.Height
                        : y >= Art.Px(28) && x >= Art.Px(8) && x < full.Width - Art.Px(8);
    }
    void Draw(Graphics g, int w, int h) {
        g.Clear(Color.Transparent);
        int x0 = Art.Px(Side), cw = Art.Px(CardW), top = Art.Px(Above) - Art.Px(2);
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        using (var b = new SolidBrush(Bg)) g.FillRectangle(b, x0, top, cw, h - top);
        Art.Rails(g, x0, top, cw, h - top);
        var rc = RarityC();
        using (var b = new SolidBrush(Color.FromArgb(rc.R * 4 / 5, rc.G * 4 / 5, rc.B * 4 / 5))) {
            g.FillRectangle(b, x0, top, 1, h - top);
            g.FillRectangle(b, x0 + cw - 1, top, 1, h - top);
            g.FillRectangle(b, x0, h - 1, cw, 1);
        }
        var hd = Art.Get("head" + GemAt(r.Rarity));
        Art.Put(g, hd, 0, 0, 0, 0, hd.Width, Math.Min(hd.Height, h));
        g.PixelOffsetMode = PixelOffsetMode.Default;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Lay(g, cw, true);
        g.Flush();
    }
    // Windows shows the picture itself
    protected override void OnPaint(PaintEventArgs e) {}
    protected override void OnPaintBackground(PaintEventArgs e) {}
    static void Drop(ref Sheet s) {
        if (s != null) {
            s.Dispose();
            s = null;
        }
    }
    void Paint2() {
        if (card == null || card.W != full.Width || card.H != full.Height) {
            Drop(ref card);
            card = new Sheet(full.Width, full.Height);
        }
        using (var g = Graphics.FromImage(card.Pic)) Draw(g, full.Width, full.Height);
    }
    void Redraw() {
        if (preview || r == null || anim.Enabled) return;
        Paint2();
        card.Show(Handle, full.X, full.Y, full.Width, full.Height, 255);
    }
    // Entry: a 0.12 second fade while the card grows from 96% to full size. The picture is drawn once and only stretched, so it stays smooth.
    void Step() {
        double k = Math.Min(1, clock.Elapsed.TotalMilliseconds / EntryMs);
        if (k >= 1) {
            EndEntry();
            return;
        }
        double ease = 1 - Math.Pow(1 - k, 3), z = 0.96 + 0.04 * ease;
        int w = (int)Math.Round(full.Width * z), h = (int)Math.Round(full.Height * z);
        if (small == null || small.W != full.Width || small.H != full.Height) {
            Drop(ref small);
            small = new Sheet(full.Width, full.Height);
        }
        card.Into(small, w, h);
        small.Show(Handle, anchor.X <= full.X ? full.X : full.Right - w, full.Y + (full.Height - h) / 2, w, h, (byte)(ease * 255));
    }
    void EndEntry() {
        if (!anim.Enabled) return;
        anim.Stop();
        card.Show(Handle, full.X, full.Y, full.Width, full.Height, 255);
    }
    void Place(int h) { full = new Rectangle(0, 0, Art.Px(ArtW), h); }
    public void ShowResult(Result res, Point at, bool prev) {
        anim.Stop();
        r = res;
        more = false;
        leftAt = DateTime.MinValue;
        holdUntil = res.Lines.Any(l => l.Kind == 'w') ? DateTime.Now.AddSeconds(10) : DateTime.MinValue;
        anchor = at;
        hot = hotRec = false;
        preview = prev;
        Place(Measure());
        int w = full.Width, h = full.Height;
        var a = Screen.FromPoint(at).WorkingArea;
        int gap = (int)(14 * S);
        int x = at.X + gap;
        if (x + w > a.Right) x = at.X - gap - w;
        int y = Math.Max(a.Top, Math.Min(at.Y - h / 2, a.Bottom - h));
        x = Math.Max(a.Left, x);
        full = new Rectangle(x, y, w, h);
        home = y;
        Paint2();
        if (prev) return;
        clock.Reset();
        if (!Visible) {
            Bounds = full;
            Step();
            Show();
        } else
            Step();
        Native.SetWindowPos(Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x40);
        clock.Start();
        anim.Start();
        t.Start();
        Clicked();
        away.Start();
    }
    // Loads the pictures and fonts and draws one card out of sight when the app starts, so the first real check is as quick as the rest.
    public void Warm() {
        try {
            var h = Handle;
            for (int i = 0; i < 7; i++) Art.Get("head" + i);
            ShowResult(
                new Result { Title = "Warm up", Base = "Ready", Rarity = "Rare", Verdict = "VALUABLE", Tone = Tone.High, Act = "Sell",
                    Big = "2 divine", Why = "Warm", Hue = 'g', Price = "1 divine", Drop = "Drop", Sure = "Rough guess", Craft = "Craft",
                    CraftSub = "Sub", Url = "x", Lines = { new Line('+', "Life"), new Line('-', "Speed"), new Line('i', "Info") } },
                new Point(200, 300), true);
            Step();
        } catch {}
    }
    // Opens or closes the details. The card keeps its place and only grows downwards, unless the screen ends first.
    void Open2(bool on) {
        more = on;
        leftAt = DateTime.MinValue;
        int h = Measure();
        var a = Screen.FromPoint(anchor).WorkingArea;
        full = new Rectangle(full.X, Math.Max(a.Top, Math.Min(on ? full.Y : home, a.Bottom - h)), full.Width, h);
        Redraw();
    }
    int home;
    public void Refresh2(Result res) {
        if (!Visible || r != res) return;
        anim.Stop();
        holdUntil = DateTime.Now.AddSeconds(5);
        int h = Measure();
        var a = Screen.FromPoint(anchor).WorkingArea;
        full = new Rectangle(full.X, Math.Max(a.Top, Math.Min(full.Y, a.Bottom - h)), full.Width, h);
        Redraw();
    }
    public void Shot(string file) {
        using (var b = new Bitmap(full.Width, full.Height, PixelFormat.Format32bppPArgb)) {
            using (var g = Graphics.FromImage(b)) Draw(g, full.Width, full.Height);
            b.Save(file);
        }
    }
}
}

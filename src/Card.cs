using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;

namespace SellCheck {
// The card itself: where it goes, when it closes, and how it moves. What is written on it is in CardLayout.cs.
partial class Card : Form {
    Result r;
    Rectangle listingsRow, recentLink;
    bool overListings, overRecent;
    public Action ShowRecent;
    Point anchor;
    readonly System.Windows.Forms.Timer drift = new System.Windows.Forms.Timer { Interval = 150 },
                                        anim = new System.Windows.Forms.Timer { Interval = 10 },
                                        away = new System.Windows.Forms.Timer { Interval = 25 };
    float zoom = 1;
    bool preview;
    DateTime holdUntil;
    readonly Stopwatch clock = new Stopwatch();
    Sheet card, small;
    Rectangle full;
    const double EntryMs = 120;
    // the header sticks out past the card on both sides and on top
    static readonly Color Bg = Art.Bg, Strip = Art.Strip, Rule = Art.Line, Fg = Art.Fg, Dim = Art.Dim;
    const int CardW = 266, Side = 23, Above = 85, ArtW = 312;
    bool more;
    DateTime leftAt;
    // Four sizes that are clearly different: name, price, text, small print.
    static readonly float K = Fonts.Scale;
    static readonly StringFormat Tight =
        new StringFormat(StringFormat.GenericTypographic) { FormatFlags = 0, Trimming = StringTrimming.None };
    static readonly StringFormat RightAligned =
        new StringFormat(Tight) { Alignment = StringAlignment.Far, FormatFlags = StringFormatFlags.NoWrap };
    readonly Font nameFont = Fonts.Title(20 * K), nameFontSmall = Fonts.Title(17 * K), nameFontSmallest = Fonts.Title(14 * K),
                  nameFontTwoLines = Fonts.Title(13 * K), actionFont = Fonts.Title(27 * K), priceFont = Fonts.Semi(22 * K),
                  priceFontSmall = Fonts.Semi(18 * K), labelFont = Fonts.Semi(14 * K), textFont = Fonts.Body(14 * K),
                  smallFont = Fonts.Body(12.5f * K);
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
    public Card() {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        BackColor = Bg;
        AutoScaleMode = AutoScaleMode.None;
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) zoom = g.DpiX / 96f;
        drift.Tick += (s, e) => {
            if (preview) return;
            if (DateTime.Now < holdUntil) return;
            var c = Cursor.Position;
            var b = full;
            b.Inflate((int)(50 * zoom), (int)(50 * zoom));
            int d = (int)(140 * zoom);
            if (!b.Contains(c) && (Math.Abs(c.X - anchor.X) > d || Math.Abs(c.Y - anchor.Y) > d)) Dismiss();
        };
        anim.Tick += (s, e) => Step();
        // A left or right click anywhere else closes the card. This only looks at the buttons, so the click still reaches the game or the browser.
        away.Tick += (s, e) => {
            bool on = Inside(Cursor.Position);
            if (Clicked() && !on) {
                Dismiss();
                return;
            }
            if (anim.Enabled || r == null || r.Act == "") return;
            // details while the mouse is on the card
            if (on) {
                leftAt = DateTime.MinValue;
                if (!more) ShowDetails(true);
            } else if (more) {
                if (leftAt == DateTime.MinValue)
                    leftAt = DateTime.Now;
                else if ((DateTime.Now - leftAt).TotalMilliseconds > 250)
                    ShowDetails(false);
            }
        };
        MouseMove += (s, e) => {
            bool h = listingsRow.Contains(e.Location), h2 = recentLink.Contains(e.Location);
            if (h != overListings || h2 != overRecent) {
                overListings = h;
                overRecent = h2;
                Cursor = h || h2 ? Cursors.Hand : Cursors.Default;
                Redraw();
            }
        };
        MouseClick += (s, e) => {
            if (listingsRow.Contains(e.Location))
                OpenListings();
            else {
                bool go = recentLink.Contains(e.Location);
                Capture = false;
                var run = r != null && r.OnLink != null ? r.OnLink : ShowRecent;
                Dismiss();
                if (go && run != null) BeginInvoke(run);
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
    public void Dismiss() {
        drift.Stop();
        away.Stop();
        anim.Stop();
        Hide();
    }
    public Action<string> Browse;
    public void OpenListings() {
        if (r == null || r.Url == "") return;
        string u = r.Url;
        Capture = false;
        Dismiss();
        if (Browse != null) Browse(u);
    }
    // Greens for what it's worth. Yellow is only for "be careful".
    public static Color SureColor(string s) {
        return s == "Rough guess" || s == "Check first" || s == "Average price" ? Art.Care : Art.Dim;
    }
    static int HeaderFor(string x) {
        int i = Array.IndexOf(new[] { "Normal", "Magic", "Rare", "Unique", "Gem", "Currency" }, x);
        return i < 0 ? 6 : i;
    }
    // The border and the item's name carry its rarity, in colours close to the game's own.
    Color NameColor() { return RarityColor(r.Rarity); }
    public static Color RarityColor(string rarity) {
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
    static readonly Bitmap probe = new Bitmap(1, 1);
    int Measure() {
        using (var on = Graphics.FromImage(probe)) {
            on.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            return LayOut(on, Art.Px(CardW), false);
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
        var rc = NameColor();
        using (var b = new SolidBrush(Color.FromArgb(rc.R * 4 / 5, rc.G * 4 / 5, rc.B * 4 / 5))) {
            g.FillRectangle(b, x0, top, 1, h - top);
            g.FillRectangle(b, x0 + cw - 1, top, 1, h - top);
            g.FillRectangle(b, x0, h - 1, cw, 1);
        }
        var hd = Art.Get("head" + HeaderFor(r.Rarity));
        Art.Put(g, hd, 0, 0, 0, 0, hd.Width, Math.Min(hd.Height, h));
        g.PixelOffsetMode = PixelOffsetMode.Default;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        LayOut(g, cw, true);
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
    void PaintCard() {
        if (card == null || card.W != full.Width || card.H != full.Height) {
            Drop(ref card);
            card = new Sheet(full.Width, full.Height);
        }
        using (var g = Graphics.FromImage(card.Pic)) Draw(g, full.Width, full.Height);
    }
    void Redraw() {
        if (preview || r == null || anim.Enabled) return;
        PaintCard();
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
        overListings = overRecent = false;
        preview = prev;
        Place(Measure());
        int w = full.Width, h = full.Height;
        var a = Screen.FromPoint(at).WorkingArea;
        int gap = (int)(14 * zoom);
        int x = at.X + gap;
        if (x + w > a.Right) x = at.X - gap - w;
        int y = Math.Max(a.Top, Math.Min(at.Y - h / 2, a.Bottom - h));
        x = Math.Max(a.Left, x);
        full = new Rectangle(x, y, w, h);
        home = y;
        PaintCard();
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
        drift.Start();
        Clicked();
        away.Start();
    }
    // Loads the pictures and fonts and draws one card out of sight when the app starts, so the first real check is as quick as the rest.
    public void Warm() {
        try {
            var h = Handle;
            for (int i = 0; i < 7; i++) Art.Get("head" + i);
            ShowResult(new Result { Title = "Warm up", Base = "Ready", Rarity = "Rare", Verdict = "VALUABLE", Tone = Tone.High,
                Act = "Sell", Big = "2 divine", Why = "Warm", Price = "1 divine", Drop = "Drop", Sure = "Rough guess", Craft = "Craft",
                CraftSub = "Sub", Url = "x", Lines = { new Line('+', "Life"), new Line('-', "Speed"), new Line('i', "Info") } },
                new Point(200, 300), true);
            Step();
        } catch {}
    }
    // Opens or closes the details. The card keeps its place and only grows downwards, unless the screen ends first.
    void ShowDetails(bool on) {
        more = on;
        leftAt = DateTime.MinValue;
        int h = Measure();
        var a = Screen.FromPoint(anchor).WorkingArea;
        full = new Rectangle(full.X, Math.Max(a.Top, Math.Min(on ? full.Y : home, a.Bottom - h)), full.Width, h);
        Redraw();
    }
    int home;
    public void AnswerArrived(Result res) {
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

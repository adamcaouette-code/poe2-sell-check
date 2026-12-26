using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SellCheck {
// The bronze look. Every piece is a ready-made picture; nothing is sculpted or lit while the app runs. See art/bake.py.
static class Art {
    public static readonly float K = Type2.Scale;
    static readonly Dictionary<string, Bitmap> have = new Dictionary<string, Bitmap>();
    public static readonly Color Bg = Color.FromArgb(11, 9, 7), Field = Color.FromArgb(20, 16, 12), Strip = Color.FromArgb(23, 18, 12),
                                 Line = Color.FromArgb(74, 58, 34), Bronze = Color.FromArgb(138, 109, 63),
                                 Gold = Color.FromArgb(217, 189, 132), Link = Color.FromArgb(200, 169, 106),
                                 Fg = Color.FromArgb(230, 220, 198), Dim = Color.FromArgb(163, 150, 128),
                                 Good = Color.FromArgb(127, 191, 116), Fair = Color.FromArgb(180, 199, 154),
                                 Care = Color.FromArgb(224, 173, 76), Bad = Color.FromArgb(214, 98, 74);
    public static int Px(double v) { return (int)Math.Round(v * K); }
    // Loaded once at the size this screen needs, then kept.
    public static Bitmap Get(string name) {
        Bitmap b;
        if (have.TryGetValue(name, out b)) return b;
        int tag = K <= 1.01f ? 100 : K <= 1.26f ? 125 : K <= 1.51f ? 150 : 200;
        float z = K * 100 / tag;
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name + "_" + tag + ".png")) using (
            var src = new Bitmap(s)) {
            int w = Math.Max(1, (int)Math.Round(src.Width * z)), h = Math.Max(1, (int)Math.Round(src.Height * z));
            b = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(b)) {
                if (w != src.Width) {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                }
                g.DrawImage(src, new Rectangle(0, 0, w, h), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel);
            }
        }
        return have[name] = b;
    }
    public static void Put(Graphics g, Bitmap b, int x, int y, int sx, int sy, int w, int h) {
        if (w > 0 && h > 0) g.DrawImage(b, new Rectangle(x, y, w, h), sx, sy, w, h, GraphicsUnit.Pixel);
    }
    // Braided strips down both sides and along the bottom.
    public static void Rails(Graphics g, int x, int y, int w, int h) {
        Bitmap v = Get("railv"), u = Get("railh");
        int t = v.Width;
        for (int i = 0; i < h; i += v.Height) {
            int n = Math.Min(v.Height, h - i);
            Put(g, v, x, y + i, 0, 0, t, n);
            Put(g, v, x + w - t, y + i, 0, 0, t, n);
        }
        for (int i = 0; i < w; i += u.Width) Put(g, u, x + i, y + h - u.Height, 0, 0, Math.Min(u.Width, w - i), u.Height);
    }
    public static int Rail {
        get { return Get("railv").Width; }
    }
    static void Three(Graphics g, string kind, int w) {
        Bitmap l = Get(kind + "l"), r = Get(kind + "r");
        int a = Math.Min(l.Width, w);
        Put(g, l, 0, 0, 0, 0, a, l.Height);
        if (kind == "bar") {
            var m = Get("barm");
            for (int x = l.Width; x < w; x += m.Width) Put(g, m, x, 0, 0, 0, Math.Min(m.Width, w - x), m.Height);
        }
        int b = Math.Min(r.Width, w - (w < l.Width + r.Width ? w / 3 : 0));
        Put(g, r, w - b, 0, r.Width - b, 0, b, r.Height);
    }
    public static void Bar(Graphics g, int w) { Three(g, "bar", w); }
    public static void Btn(Graphics g, int w) { Three(g, "btn", w); }
    static readonly StringFormat mid = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center,
        LineAlignment = StringAlignment.Center, FormatFlags = 0, Trimming = StringTrimming.EllipsisCharacter };
    // Letters that look cut into the metal: dark edge above, light edge below.
    public static void Carved(Graphics g, string s, Font f, Color c, RectangleF r) {
        float d = Math.Max(1, K);
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        using (var b = new SolidBrush(Color.Black)) g.DrawString(s, f, b, new RectangleF(r.X, r.Y - d, r.Width, r.Height), mid);
        using (var b = new SolidBrush(Color.FromArgb(96, 74, 44)))
            g.DrawString(s, f, b, new RectangleF(r.X, r.Y + d, r.Width, r.Height), mid);
        using (var b = new SolidBrush(c)) g.DrawString(s, f, b, r, mid);
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
    }
    public static StringFormat Mid {
        get { return mid; }
    }
}

// A picture shared directly with Windows. The card is drawn into it once; Windows does the fading and the see-through edges on its own.
class Sheet : IDisposable {
    [StructLayout(LayoutKind.Sequential)]
    struct BMI {
        public int size, w, h;
        public short planes, bits;
        public int comp, img, xp, yp, used, imp, c0;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct PT {
        public int x, y;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct BLEND {
        public byte op, flags, alpha, fmt;
    }
    [DllImport("gdi32.dll")]
    static extern IntPtr CreateDIBSection(IntPtr dc, ref BMI b, uint use, out IntPtr bits, IntPtr sec, uint off);
    [DllImport("gdi32.dll")]
    static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")]
    static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")]
    static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")]
    static extern bool DeleteObject(IntPtr o);
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool UpdateLayeredWindow(
        IntPtr h, IntPtr dst, ref PT pos, ref PT size, IntPtr src, ref PT from, uint key, ref BLEND b, uint flags);
    public readonly int W, H;
    readonly IntPtr dc, bmp, old;
    public readonly IntPtr Bits;
    public readonly Bitmap Pic;
    public Sheet(int w, int h) {
        W = w;
        H = h;
        var b = new BMI { size = 40, w = w, h = -h, planes = 1, bits = 32 };
        dc = CreateCompatibleDC(IntPtr.Zero);
        IntPtr p;
        bmp = CreateDIBSection(dc, ref b, 0, out p, IntPtr.Zero, 0);
        Bits = p;
        if (dc == IntPtr.Zero || bmp == IntPtr.Zero || p == IntPtr.Zero) {
            if (bmp != IntPtr.Zero) DeleteObject(bmp);
            if (dc != IntPtr.Zero) DeleteDC(dc);
            throw new InvalidOperationException("no memory for the card");
        }
        old = SelectObject(dc, bmp);
        Pic = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, p);
    }
    public bool Show(IntPtr win, int x, int y, int w, int h, byte alpha) {
        PT pos = new PT { x = x, y = y }, size = new PT { x = w, y = h }, z = new PT();
        var b = new BLEND { alpha = alpha, fmt = 1 };
        return UpdateLayeredWindow(win, IntPtr.Zero, ref pos, ref size, dc, ref z, 0, ref b, 2);
    }
    // A quick smooth resize of this picture into another one. About four times faster than the built-in drawing.
    public unsafe void Into(Sheet to, int w, int h) {
        // never writes past the end of the other picture
        w = Math.Max(1, Math.Min(w, to.W));
        h = Math.Max(1, Math.Min(h, to.H));
        uint *s = (uint *)Bits, d = (uint *)to.Bits;
        int sx = (W << 16) / w, sy = (H << 16) / h;
        for (int y = 0, fy = 0; y < h; y++, fy += sy) {
            int y0 = fy >> 16;
            uint v = (uint)(fy >> 11 & 31), v1 = 32 - v;
            uint *a = s + y0 * W, b = y0 + 1 < H ? a + W : a, o = d + y * to.W;
            for (int x = 0, fx = 0; x < w; x++, fx += sx) {
                int i = fx >> 16, j = i + 1 < W ? i + 1 : i;
                uint p = a[i], q = a[j], m = b[i], n = b[j];
                if (p == q && p == m && p == n) {
                    o[x] = p;
                    continue;
                }
                uint u = (uint)(fx >> 13 & 7), c0 = (8 - u) * v1, c1 = u * v1, c2 = (8 - u) * v, c3 = u * v; // the four add up to 256
                uint rb = (p & 0xFF00FF) * c0 + (q & 0xFF00FF) * c1 + (m & 0xFF00FF) * c2 + (n & 0xFF00FF) * c3,
                     ag = (p >> 8 & 0xFF00FF) * c0 + (q >> 8 & 0xFF00FF) * c1 + (m >> 8 & 0xFF00FF) * c2 + (n >> 8 & 0xFF00FF) * c3;
                o[x] = (rb >> 8 & 0xFF00FF) | (ag & 0xFF00FF00);
            }
        }
    }
    public void Dispose() {
        Pic.Dispose();
        SelectObject(dc, old);
        DeleteObject(bmp);
        DeleteDC(dc);
    }
}

class BronzeButton : Button {
    bool over, held;
    public BronzeButton() {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque,
            true);
        Cursor = Cursors.Hand;
    }
    protected override void OnMouseEnter(EventArgs e) {
        over = true;
        Invalidate();
        base.OnMouseEnter(e);
    }
    protected override void OnMouseLeave(EventArgs e) {
        over = held = false;
        Invalidate();
        base.OnMouseLeave(e);
    }
    protected override void OnMouseDown(MouseEventArgs e) {
        held = e.Button == MouseButtons.Left;
        Invalidate();
        base.OnMouseDown(e);
    }
    protected override void OnMouseUp(MouseEventArgs e) {
        held = false;
        Invalidate();
        base.OnMouseUp(e);
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        g.Clear(Art.Bg);
        Art.Btn(g, Width);
        if (over || held)
            using (var b = new SolidBrush(held ? Color.FromArgb(90, 0, 0, 0) : Color.FromArgb(34, 255, 205, 120)))
                g.FillRectangle(b, ClientRectangle);
        if (Focused && ShowFocusCues)
            using (var p = new Pen(Art.Gold))
                g.DrawRectangle(p, Art.Px(6), Art.Px(5), Width - 1 - 2 * Art.Px(6), Height - 1 - 2 * Art.Px(5));
        Art.Carved(g, Text, Font, Enabled ? Art.Gold : Art.Dim, new RectangleF(Art.Px(8), -Art.K, Width - Art.Px(16), Height));
    }
}

// A window with the bronze bar and rails in place of the normal Windows frame. Drag it by the bar; Esc or the X closes it.
class Framed : Form {
    protected bool CanSize;
    bool overX;
    readonly Font fT = Type2.Title(20 * Art.K);
    public static int Top2 {
        get { return Art.Get("barl").Height; }
    }
    public Framed() {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Art.Bg;
        ForeColor = Art.Fg;
        SetStyle(
            ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,
            true);
    }
    // can be minimised from the taskbar, and has a shadow
    protected override CreateParams CreateParams {
        get {
            var c = base.CreateParams;
            c.Style |= 0x20000 | 0x80000;
            c.ClassStyle |= 0x20000;
            return c;
        }
    }
    Rectangle X {
        get {
            int s = Art.Px(24), w = Art.Px(44);
            return new Rectangle(Width - w - s - Art.Px(4), (Top2 - s) / 2, s, s);
        }
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        g.Clear(Art.Bg);
        Art.Rails(g, 0, Top2, Width, Height - Top2);
        Art.Bar(g, Width);
        Art.Carved(g, Text, fT, Art.Gold, new RectangleF(Art.Px(80), -Art.K, Width - Art.Px(160), Top2));
        var x = X;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float m = 7.5f * Art.K;
        using (var p = new Pen(overX ? Art.Fg : Art.Link, 1.7f * Art.K)) {
            g.DrawLine(p, x.X + m, x.Y + m, x.Right - m, x.Bottom - m);
            g.DrawLine(p, x.Right - m, x.Y + m, x.X + m, x.Bottom - m);
        }
        g.SmoothingMode = SmoothingMode.None;
        using (var p = new Pen(Color.FromArgb(5, 4, 3))) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
    }
    protected override void OnMouseMove(MouseEventArgs e) {
        bool o = X.Contains(e.Location);
        if (o != overX) {
            overX = o;
            Cursor = o ? Cursors.Hand : Cursors.Default;
            Invalidate(X);
        }
        base.OnMouseMove(e);
    }
    protected override void OnMouseLeave(EventArgs e) {
        if (overX) {
            overX = false;
            Invalidate(X);
        }
        base.OnMouseLeave(e);
    }
    protected override void OnMouseClick(MouseEventArgs e) {
        if (e.Button == MouseButtons.Left && X.Contains(e.Location)) {
            Close();
            return;
        }
        base.OnMouseClick(e);
    }
    protected override bool ProcessCmdKey(ref Message m, Keys k) {
        if (k == Keys.Escape) {
            Close();
            return true;
        }
        return base.ProcessCmdKey(ref m, k);
    }
    protected override void WndProc(ref Message m) {
        if (m.Msg == 0xA3) return; // a double-click on the bar would stretch the window over the taskbar
        base.WndProc(ref m);
        if (m.Msg != 0x84 || (int)m.Result != 1) return;
        long l = m.LParam.ToInt64();
        var p = PointToClient(new Point((short)(l & 0xFFFF), (short)((l >> 16) & 0xFFFF)));
        int e = Art.Px(7);
        if (CanSize) {
            bool le = p.X < e, ri = p.X >= Width - e, bo = p.Y >= Height - e, to = p.Y < Art.Px(4);
            int r = to ? (le ? 13 : ri ? 14 : 12) : bo ? (le ? 16 : ri ? 17 : 15) : le ? 10 : ri ? 11 : 0;
            if (r != 0) {
                m.Result = (IntPtr)r;
                return;
            }
        }
        if (p.Y < Top2 && !X.Contains(p)) m.Result = (IntPtr)2;
    }
}

// A slim bronze scroll bar laid over the list's own, which Windows can only draw in white or grey.
class BronzeScroll : Control {
    [StructLayout(LayoutKind.Sequential)]
    struct SI {
        public int size, mask, min, max, page, pos, track;
    }
    [DllImport("user32.dll")]
    static extern bool GetScrollInfo(IntPtr h, int bar, ref SI s);
    [DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    readonly ListView lv;
    readonly Timer look = new Timer { Interval = 30 };
    SI now;
    int grab = -1;
    bool over;
    public BronzeScroll(ListView v) {
        lv = v;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque,
            true);
        SetStyle(ControlStyles.Selectable, false);
        look.Tick += (s, e) => Look();
        look.Start();
    }
    protected override void Dispose(bool d) {
        look.Dispose();
        base.Dispose(d);
    }
    SI Read() {
        var s = new SI { size = 28, mask = 0x17 };
        GetScrollInfo(lv.Handle, 1, ref s);
        return s;
    }
    void Look() {
        if (!lv.IsHandleCreated || !lv.Visible) return;
        var s = Read();
        int w = SystemInformation.VerticalScrollBarWidth;
        bool need = lv.ClientSize.Width < lv.Width;
        var want = new Rectangle(lv.Right - w, lv.Top, w, lv.Height);
        if (Bounds != want) Bounds = want;
        if (Visible != need) Visible = need;
        if (need && Parent.Controls.GetChildIndex(this) > Parent.Controls.GetChildIndex(lv)) BringToFront();
        if (s.pos != now.pos || s.max != now.max || s.page != now.page) {
            now = s;
            Invalidate();
        }
    }
    int Range {
        get { return Math.Max(1, now.max - now.min + 1); }
    }
    int Knob {
        get { return Math.Max(Art.Px(28), (int)((long)Height *now.page / Range)); }
    }
    int At {
        get {
            int free = Math.Max(1, Range - now.page);
            return (int)((long)(Height - Knob) * Math.Min(now.pos, free) / free);
        }
    }
    // the list counts rows; it scrolls in pixels
    void To(int pos) {
        now = Read();
        pos = Math.Max(0, Math.Min(Range - now.page, pos));
        if (pos == now.pos || lv.Items.Count == 0) return;
        SendMessage(lv.Handle, 0x1014, IntPtr.Zero, (IntPtr)((pos - now.pos) * lv.GetItemRect(0).Height));
        now = Read();
        Invalidate();
    }
    protected override void OnMouseDown(MouseEventArgs e) {
        if (e.Button != MouseButtons.Left) return;
        int a = At;
        if (e.Y >= a && e.Y < a + Knob)
            grab = e.Y - a;
        else
            To(now.pos + (e.Y < a ? -now.page : now.page));
        Invalidate();
    }
    protected override void OnMouseMove(MouseEventArgs e) {
        if (grab >= 0) To((int)Math.Round((double)(e.Y - grab) * (Range - now.page) / Math.Max(1, Height - Knob)));
    }
    protected override void OnMouseUp(MouseEventArgs e) {
        grab = -1;
        Invalidate();
    }
    protected override void OnMouseEnter(EventArgs e) {
        over = true;
        Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e) {
        over = false;
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        g.Clear(Art.Bg);
        int w = Art.Px(8), x = (Width - w) / 2;
        using (var b = new SolidBrush(Art.Strip)) g.FillRectangle(b, x, 0, w, Height);
        using (var b = new SolidBrush(over || grab >= 0 ? Art.Bronze : Color.FromArgb(94, 73, 42))) g.FillRectangle(b, x, At, w, Knob);
    }
}
}

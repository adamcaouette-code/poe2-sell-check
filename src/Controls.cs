using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SellCheck {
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

// A tick box in the same metal colours. Space ticks it, and it shows when the keyboard is on it.
class BronzeCheck : CheckBox {
    public BronzeCheck() {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque,
            true);
        Cursor = Cursors.Hand;
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        g.Clear(Art.Bg);
        int s = Art.Px(20), y = (Height - s) / 2;
        using (var b = new SolidBrush(Art.Field)) g.FillRectangle(b, 1, y, s, s);
        using (var p = new Pen(Focused ? Art.Gold : Art.Bronze)) g.DrawRectangle(p, 1, y, s, s);
        if (Checked) {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = new Pen(Art.Gold, 2.4f * Art.K))
                g.DrawLines(p, new[] { new PointF(1 + s * .2f, y + s * .52f), new PointF(1 + s * .42f, y + s * .74f),
                    new PointF(1 + s * .82f, y + s * .28f) });
            g.SmoothingMode = SmoothingMode.None;
        }
        var at = new Rectangle(s + Art.Px(10), 0, Width - s - Art.Px(10), Height);
        TextRenderer.DrawText(g, Text, Font, at, Art.Fg, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        if (Focused && ShowFocusCues) {
            var size = TextRenderer.MeasureText(g, Text, Font);
            using (var p = new Pen(Art.Gold)) g.DrawRectangle(p, at.X - 2, (Height - size.Height) / 2 - 1, size.Width + 2, size.Height + 1);
        }
    }
}

// A window with the bronze bar and rails in place of the normal Windows frame. Drag it by the bar; Esc or the X closes it.
class BronzeWindow : Form {
    protected bool CanSize;
    bool overX;
    readonly Font fT = Fonts.Title(20 * Art.K);
    public static int BarHeight {
        get { return Art.Get("barl").Height; }
    }
    public BronzeWindow() {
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
            return new Rectangle(Width - w - s - Art.Px(4), (BarHeight - s) / 2, s, s);
        }
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        g.Clear(Art.Bg);
        Art.Rails(g, 0, BarHeight, Width, Height - BarHeight);
        Art.Bar(g, Width);
        Art.Carved(g, Text, fT, Art.Gold, new RectangleF(Art.Px(80), -Art.K, Width - Art.Px(160), BarHeight));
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
        if (p.Y < BarHeight && !X.Contains(p)) m.Result = (IntPtr)2;
    }
}

// A slim bronze scroll bar laid over the list's own, which Windows can only draw in white or grey.
class BronzeScrollBar : Control {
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
    public BronzeScrollBar(ListView v) {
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

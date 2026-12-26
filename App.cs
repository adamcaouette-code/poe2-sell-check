using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly:AssemblyTitle("PoE2 Sell Check")]
[assembly:AssemblyVersion("2.0.1.0")]
[assembly:AssemblyFileVersion("2.0.1.0")]
[assembly:DefaultDllImportSearchPaths(
    DllImportSearchPath.System32)] // Windows libraries only ever come from Windows itself, never from the folder this was downloaded to

namespace SellCheck {

static class Native {
    [StructLayout(LayoutKind.Sequential)]
    public struct KEYBDINPUT {
        public ushort vk, scan;
        public uint flags, time;
        public IntPtr extra;
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct MOUSEINPUT {
        public int dx, dy;
        public uint data, flags, time;
        public IntPtr extra;
    }
    [StructLayout(LayoutKind.Explicit)]
    public struct UN {
        [FieldOffset(0)]
        public MOUSEINPUT mi;
        [FieldOffset(0)]
        public KEYBDINPUT ki;
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct INPUT {
        public uint type;
        public UN u;
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct MSLL {
        public int x, y;
        public uint data, flags, time;
        public IntPtr extra;
    }
    public delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint SendInput(uint n, INPUT[] i, int size);
    [DllImport("user32.dll")]
    public static extern uint MapVirtualKey(uint code, uint type);
    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")]
    public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")]
    public static extern IntPtr SetWindowsHookEx(int id, HookProc p, IntPtr mod, uint thread);
    [DllImport("user32.dll")]
    public static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")]
    public static extern IntPtr CallNextHookEx(IntPtr h, int c, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr GetModuleHandle(string n);
    [DllImport("user32.dll")]
    public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);
    [StructLayout(LayoutKind.Sequential)]
    public struct MSG {
        public IntPtr hwnd;
        public uint message;
        public IntPtr w, l;
        public uint time;
        public int x, y;
    }
    [DllImport("user32.dll")]
    public static extern int GetMessage(out MSG m, IntPtr h, uint min, uint max);
    [DllImport("user32.dll")]
    public static extern bool PeekMessage(out MSG m, IntPtr h, uint min, uint max, uint remove);
    [DllImport("user32.dll")]
    public static extern bool PostThreadMessage(uint thread, uint msg, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll")]
    public static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")]
    public static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")]
    public static extern bool AddClipboardFormatListener(IntPtr h);
    [DllImport("user32.dll")]
    public static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
    [DllImport("user32.dll")]
    public static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")]
    public static extern bool AllowSetForegroundWindow(int pid);
    [DllImport("user32.dll")]
    public static extern bool ClipCursor(IntPtr none);
    [DllImport("user32.dll")]
    public static extern bool ReleaseCapture();
    public static bool AnyMouseButton() {
        foreach (int k in new[] { 1, 2, 4, 5, 6 })
            if ((GetAsyncKeyState(k) & 0x8000) != 0) return true;
        return false;
    }
    static INPUT Key(ushort vk, bool up) {
        var i = new INPUT { type = 1 };
        i.u.ki = new KEYBDINPUT { vk = vk, scan = (ushort)MapVirtualKey(vk, 0), flags = up ? 2u : 0u };
        return i;
    }
    static uint Send(params INPUT[] a) { return SendInput((uint)a.Length, a, Marshal.SizeOf(typeof(INPUT))); }
    // The only input this program ever sends: one Ctrl+C.
    public static bool CtrlC() {
        bool ok = Send(Key(0x11, false), Key(0x43, false), Key(0x43, true)) == 3;
        Thread.Sleep(15);
        Send(Key(0x11, true));
        return ok;
    }
    static IntPtr gameWin;
    static uint gamePid;
    public static bool GameInFront() {
        var h = GetForegroundWindow();
        if (h == IntPtr.Zero) return false;
        uint pid;
        GetWindowThreadProcessId(h, out pid);
        if (h == gameWin && pid == gamePid) return true;
        var s = new StringBuilder(256);
        GetWindowText(h, s, 256);
        if (s.ToString().Trim() != "Path of Exile 2") return false;
        try {
            using (var p = Process.GetProcessById((int)pid)) if (!p.ProcessName.StartsWith(
                                                                     "PathOfExile", StringComparison.OrdinalIgnoreCase)) return false;
        } catch {
            return false;
        }
        gameWin = h;
        gamePid = pid;
        return true;
    }
}

// The mouse button is watched on its own thread, so nothing else this program does can slow the mouse down in the game.
class MouseWatch {
    readonly Action pressed;
    readonly Native.HookProc proc;
    Thread th;
    uint tid;
    IntPtr hook;
    string want = "";
    volatile bool held;
    DateTime heldAt;
    // True while the button is down and only this program knows about it.
    public bool Held {
        get { return held && (DateTime.Now - heldAt).TotalSeconds < 3; }
    }
    public MouseWatch(Action onPress) {
        pressed = onPress;
        proc = Hook;
    }
    public bool On {
        get { return th != null; }
    }
    public bool Start(string trigger) {
        if (th != null) return true;
        want = trigger;
        held = false;
        bool ok = false;
        using (var ready = new ManualResetEvent(false)) {
            th = new Thread(() => {
                Native.MSG m;
                tid = Native.GetCurrentThreadId();
                Native.PeekMessage(out m, IntPtr.Zero, 0, 0, 0);
                hook = Native.SetWindowsHookEx(14, proc, Native.GetModuleHandle(null), 0);
                ok = hook != IntPtr.Zero;
                ready.Set();
                if (ok) {
                    while (Native.GetMessage(out m, IntPtr.Zero, 0, 0) > 0) {}
                    Native.UnhookWindowsHookEx(hook);
                    hook = IntPtr.Zero;
                }
            }) { IsBackground = true, Priority = ThreadPriority.AboveNormal };
            th.Start();
            ready.WaitOne();
        }
        if (!ok) th = null;
        return ok;
    }
    public void Stop() {
        if (th == null) return;
        Native.PostThreadMessage(tid, 0x12, IntPtr.Zero, IntPtr.Zero);
        th.Join(1000);
        th = null;
    }
    IntPtr Hook(int c, IntPtr w, IntPtr l) {
        int m = (int)w;
        if (c >= 0 && m >= 0x207 && m <= 0x20C && m != 0x20A) {
            string b = m <= 0x209 ? "Mouse:M" : "Mouse:" + (((Native.MSLL)Marshal.PtrToStructure(l, typeof(Native.MSLL))).data >> 16);
            // Never hide a release whose press went to the game: Windows would think the button is still down and stop all clicks.
            if (b == want) {
                if (m == 0x207 || m == 0x20B) {
                    held = true;
                    heldAt = DateTime.Now;
                    pressed();
                    return (IntPtr)1;
                }
                if (held) {
                    held = false;
                    return (IntPtr)1;
                }
            }
        }
        return Native.CallNextHookEx(hook, c, w, l);
    }
}

class Config {
    public string Trigger = "", League = "", Key = "";
    public double Min = 10;
    readonly string f;
    public Config(string file) {
        f = file;
        foreach (var l in Files.Lines(f, 64 << 10)) {
            int i = l.IndexOf('=');
            if (i < 0) continue;
            string k = l.Substring(0, i), v = l.Substring(i + 1);
            double mn;
            if (k == "trigger" && TriggerOk(v))
                Trigger = v;
            else if (k == "league" && LeagueOk(v))
                League = v;
            else if (k == "stashsage" && v.Length < 8192)
                Key = Sage.Unlock(v);
            else if (k == "min" &&
                double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out mn) &&
                mn >= 0 && mn <= 1e6)
                Min = mn;
        }
    }
    // Settings come from a file anyone can edit, so only values this program could have written itself are used.
    public static bool TriggerOk(string t) {
        if (t == "Mouse:1" || t == "Mouse:2" || t == "Mouse:M") return true;
        Keys k;
        return t.StartsWith("Key:") && t.Length < 40 && Enum.TryParse(t.Substring(4), out k) && k.ToString() == t.Substring(4) &&
            (k & Keys.Modifiers) == 0 && !Settings.Bad.Contains(k);
    }
    public static bool LeagueOk(string l) { return l.Length <= 100 && !l.Any(char.IsControl); }
    public bool Save() {
        string k;
        try {
            k = Sage.Lock(Key);
        } catch (Exception) {
            return false;
        }
        return Files.Save(f,
            tmp => File.WriteAllLines(tmp,
                new[] { "trigger=" + Trigger, "league=" + League, "stashsage=" + k,
                    "min=" + Min.ToString(System.Globalization.CultureInfo.InvariantCulture) }));
    }
    public static string Nice(string t) {
        return t == "Mouse:1"      ? "Mouse side button (back)"
            : t == "Mouse:2"       ? "Mouse side button (forward)"
            : t == "Mouse:M"       ? "Middle mouse button"
            : t.StartsWith("Key:") ? t.Substring(4)
                                   : "none";
    }
}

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

class Settings : Framed {
    readonly Button key;
    readonly TextBox sage;
    readonly ComboBox league;
    public string SageKey {
        get { return sage.Text.Trim(); }
    }
    readonly Label msg;
    string trig;
    bool wait;
    public string Trigger {
        get { return trig; }
    }
    public string League {
        get { return league.Text; }
    }
    public static readonly HashSet<Keys> Bad = new HashSet<Keys> { Keys.ControlKey, Keys.ShiftKey, Keys.Menu, Keys.LWin, Keys.RWin,
        Keys.Escape, Keys.Enter, Keys.C, Keys.Space, Keys.Capital, Keys.Tab };
    readonly ComboBox floor;
    static readonly double[] Floors = { 1, 3, 5, 10, 25, 50, 100 };
    public double Min {
        get { return Floors[Math.Max(0, floor.SelectedIndex)]; }
    }
    public Settings(string t, string lg, string sk, double min, Icon ic) {
        trig = t;
        Text = "Sell Check " + Program.Ver;
        Icon = ic;
        Font = Type2.Body(15 * Art.K);
        ClientSize = new Size(Art.Px(430), Art.Px(502));
        KeyPreview = true;
        var f13 = Type2.Body(13 * Art.K);
        var fb = Type2.Title(17 * Art.K);
        int L = 24, W = 382;
        Say("Button that checks an item (click it to change)", L, 62, Art.Fg, Font);
        key = new BronzeButton { Bounds = At(L, 88, W, 36), Font = fb };
        key.Click += (s, e) => {
            wait = true;
            Cap();
        };
        Controls.Add(key);
        Say("Pick one the game doesn't use, like a mouse side button.", L, 129, Art.Dim, f13);
        Say("League", L, 162, Art.Fg, Font);
        league = new DarkCombo { Font = Font, Text = lg };
        Box(league, L, 186, W);
        Say("Lowest price worth selling", L, 232, Art.Fg, Font);
        floor = new DarkCombo { Font = Font, DropDownStyle = ComboBoxStyle.DropDownList };
        foreach (var v in Floors) floor.Items.Add(v.ToString("0") + " exalted");
        int near = 0;
        for (int i = 0; i < Floors.Length; i++)
            if (Math.Abs(Floors[i] - min) < Math.Abs(Floors[near] - min)) near = i;
        floor.SelectedIndex = near;
        Box(floor, L, 256, W);
        Say("StashSage key (optional)", L, 302, Art.Fg, Font);
        sage = new TextBox { BorderStyle = BorderStyle.None, UseSystemPasswordChar = true, Text = sk, Font = Font };
        Box(sage, L, 326, W);
        Say("Adds prices for rares. Sends the item's text to StashSage.", L, 364, Art.Dim, f13);
        var get = Say("How to get a free key", L, 384, Art.Link, f13);
        get.Cursor = Cursors.Hand;
        get.Click += (s, e) => { Links.Open(Links.SageHelp); };
        msg = new Label { Bounds = At(L - 3, 410, W, 40), ForeColor = Art.Bad, Font = f13, BackColor = Art.Bg };
        Controls.Add(msg);
        var ok = new BronzeButton { Text = "Save", Bounds = At(L + W - 120, 450, 120, 36), Font = fb };
        ok.Click += (s, e) => {
            if (trig == "") {
                msg.Text = "Choose a button first.";
                return;
            }
            if (league.Text.Trim() == "" || !Config.LeagueOk(league.Text.Trim())) {
                msg.Text = "Choose your league.";
                return;
            }
            if (SageKey != "" && !Sage.KeyOk(SageKey)) {
                msg.Text = "That StashSage key doesn't look right. Paste it again.";
                return;
            }
            var names = league.Items.Cast<object>().Select(x => x.ToString()).ToList();
            if (names.Count > 0) {
                var hit = names.FirstOrDefault(x => string.Equals(x, league.Text.Trim(), StringComparison.OrdinalIgnoreCase));
                if (hit == null) {
                    msg.Text = "That league isn't on poe.ninja. Pick yours from the list.";
                    return;
                }
                league.Text = hit;
            }
            DialogResult = DialogResult.OK;
        };
        Controls.Add(ok);
        MouseEventHandler mh = (s, e) => {
            if (!wait) return;
            string m = e.Button == MouseButtons.XButton1 ? "Mouse:1"
                : e.Button == MouseButtons.XButton2      ? "Mouse:2"
                : e.Button == MouseButtons.Middle        ? "Mouse:M"
                                                         : "";
            if (m != "") {
                trig = m;
                wait = false;
                Cap();
            }
        };
        MouseDown += mh;
        foreach (Control c in Controls) {
            c.MouseDown += mh;
            foreach (Control d in c.Controls) d.MouseDown += mh;
        }
        Cap();
        Shown += (s, e) => new Thread(() => {
            try {
                var l = PriceBook.Leagues();
                BeginInvoke((Action)(() => {
                    string cur = league.Text;
                    league.Items.AddRange(l.ToArray());
                    league.Text = cur != "" ? cur : l[0];
                }));
            } catch (Exception) {
                try {
                    BeginInvoke((Action)(() => {
                        if (league.Text == "") league.Text = "Conquerors of Wraeclast";
                        msg.Text = "Couldn't load the league list from poe.ninja. Check your internet.";
                    }));
                } catch {}
            }
        }) { IsBackground = true }
                               .Start();
    }
    static Rectangle At(int x, int y, int w, int h) { return new Rectangle(Art.Px(x), Art.Px(y), Art.Px(w), Art.Px(h)); }
    Label Say(string t, int x, int y, Color c, Font f) {
        var l = new Label { Text = t, Location = new Point(Art.Px(x) - 3, Art.Px(y)), AutoSize = true, ForeColor = c, Font = f,
            BackColor = Art.Bg };
        Controls.Add(l);
        return l;
    }
    // A dark sunken box around a text field.
    void Box(Control c, int x, int y, int w) {
        var p = new Panel { Bounds = At(x, y, w, 34), BackColor = Art.Field };
        c.BackColor = Art.Field;
        c.ForeColor = Art.Fg;
        p.Controls.Add(c);
        bool cb = c is ComboBox;
        c.SetBounds(cb ? 1 : Art.Px(9), 0, p.Width - (cb ? 2 : Art.Px(18)), c.Height);
        c.Top = (p.Height - c.Height) / 2;
        p.Click += (s, e) => c.Focus();
        p.Paint += (s, e) => {
            using (var a = new Pen(c.Focused ? Art.Bronze : Art.Line)) e.Graphics.DrawRectangle(a, 0, 0, p.Width - 1, p.Height - 1);
        };
        c.GotFocus += (s, e) => p.Invalidate();
        c.LostFocus += (s, e) => p.Invalidate();
        Controls.Add(p);
    }
    class DarkCombo : ComboBox {
        public DarkCombo() {
            DropDownStyle = ComboBoxStyle.DropDown;
            FlatStyle = FlatStyle.Flat;
            DrawMode = DrawMode.OwnerDrawFixed;
            MaxDropDownItems = 10;
        }
        protected override void OnFontChanged(EventArgs e) {
            base.OnFontChanged(e);
            ItemHeight = Art.Px(24);
        }
        // Windows paints a light border and arrow box; these go over the top.
        protected override void WndProc(ref Message m) {
            base.WndProc(ref m);
            if (m.Msg != 0xF) return;
            using (var g = Graphics.FromHwnd(Handle)) {
                int w = SystemInformation.VerticalScrollBarWidth + 3;
                using (var b = new SolidBrush(Art.Field)) g.FillRectangle(b, Width - w, 0, w, Height);
                using (var p = new Pen(Art.Field, 1)) for (int i = 0; i < 2; i++)
                    g.DrawRectangle(p, i, i, Width - 1 - 2 * i, Height - 1 - 2 * i);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float x = Width - w / 2f - 2, y = Height / 2f - 2 * Art.K, a = 4.5f * Art.K;
                using (var b = new SolidBrush(Art.Link))
                    g.FillPolygon(b, new[] { new PointF(x - a, y), new PointF(x + a, y), new PointF(x, y + a) });
            }
        }
        protected override void OnDrawItem(DrawItemEventArgs e) {
            if (e.Index < 0) return;
            bool on = (e.State & DrawItemState.Selected) != 0;
            using (var b = new SolidBrush(on ? Color.FromArgb(62, 47, 26) : Art.Field)) e.Graphics.FillRectangle(b, e.Bounds);
            TextRenderer.DrawText(e.Graphics, Items[e.Index].ToString(), Font, e.Bounds, on ? Art.Gold : Art.Fg,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
        }
    }
    void Cap() {
        key.Text = wait ? "Press a key or mouse button now..." : trig == "" ? "Click here, then press your button" : Config.Nice(trig);
        msg.Text = "";
    }
    protected override bool ProcessCmdKey(ref Message m, Keys k) {
        if (!wait) return base.ProcessCmdKey(ref m, k);
        var code = k & Keys.KeyCode;
        if (code == Keys.Escape) {
            wait = false;
            Cap();
            return true;
        }
        if (Bad.Contains(code) || (k & Keys.Modifiers) != 0) {
            msg.Text = "Use a single key, without Ctrl, Shift or Alt.";
            return true;
        }
        trig = "Key:" + code;
        wait = false;
        Cap();
        return true;
    }
}

class Main2 : Form {
    readonly Config cfg;
    PriceBook pb;
    readonly string pdir;
    readonly Popup pop = new Popup();
    readonly NotifyIcon tray;
    readonly System.Windows.Forms.Timer watch = new System.Windows.Forms.Timer { Interval = 300 },
                                        poll = new System.Windows.Forms.Timer { Interval = 15 },
                                        after = new System.Windows.Forms.Timer { Interval = 200 };
    bool reg, front, paused, setup;
    readonly MouseWatch mouse;
    ClipKeep before;
    int tries;
    bool carried, late, told; /* told: the "key is taken" message has been shown */
    uint seq, itemSeq;
    string lastText = "", itemText = "";
    readonly Stopwatch waited = new Stopwatch();
    Point at;
    readonly Icon icon;
    Recent recent;
    protected override void SetVisibleCore(bool v) { base.SetVisibleCore(false); }
    public Main2(string dir, string note) {
        var h = Handle;
        cfg = new Config(Path.Combine(dir, "settings.txt"));
        Sage.LogFile = Path.Combine(dir, "stashsage.log");
        pdir = Path.Combine(dir, "prices");
        pb = new PriceBook(pdir);
        pop.Book = () => pb;
        icon = MakeIcon();
        History.Load(Path.Combine(dir, "history.tsv"));
        mouse = new MouseWatch(() => {
            try {
                BeginInvoke((Action)Press);
            } catch {}
        });
        var menu = new ContextMenuStrip();
        menu.Items.Add("Recent checks", null, (s, e) => ShowRecent());
        menu.Items.Add("Settings", null, (s, e) => Setup());
        menu.Items.Add("Check the item I copied", null, (s, e) => {
            uint n;
            var t = ClipKeep.Text(out n);
            at = Cursor.Position;
            Finish(t, Item.Parse(t), true);
        });
        var pa = new ToolStripMenuItem("Pause") { CheckOnClick = true };
        pa.Click += (s, e) => { paused = pa.Checked; };
        menu.Items.Add(pa);
        menu.Items.Add("About", null,
            (s, e) => MessageBox.Show(
                "This product isn't affiliated with or endorsed by Grinding Gear Games in any way.\n\nPrices: poe.ninja\nRare estimates: StashSage\nTier data: Path of Building Community\nTrade stat list: Exiled Exchange 2 (MIT License, (c) 2020 Alexander Drozdov)",
                "PoE2 Sell Check " + Program.Ver));
        menu.Items.Add("Exit", null, (s, e) => Quit());
        tray = new NotifyIcon { Icon = icon, Text = "PoE2 Sell Check " + Program.Ver, Visible = true, ContextMenuStrip = menu };
        tray.DoubleClick += (s, e) => ShowRecent();
        pop.Warm();
        pop.Browse = Browse;
        History.Book = () => pb;
        pop.ShowRecent = ShowRecent;
        go.Tick += (s, e) => Go();
        watch.Tick += (s, e) => Watch();
        poll.Tick += (s, e) => Poll();
        after.Tick += (s, e) => After();
        Native.AddClipboardFormatListener(h);
        if (cfg.Trigger == "" || cfg.League == "") {
            if (!Setup()) {
                Quit();
                Environment.Exit(0);
            }
        } else
            Start();
        watch.Start();
        // without it, an update closes this copy the slower way
        try {
            quitSignal = new EventWaitHandle(false, EventResetMode.AutoReset, "PoE2SellCheck.Quit");
            quitSignal.Reset();
            new Thread(() => {
                quitSignal.WaitOne();
                try {
                    BeginInvoke((Action)Quit);
                } catch {}
            }) { IsBackground = true }
                .Start();
        } catch (Exception) {}
        TestKey(false);
        if (note != "") tray.ShowBalloonTip(5000, "PoE2 Sell Check", note, ToolTipIcon.None);
    }
    EventWaitHandle quitSignal;
    // At startup only a problem is worth a message. After saving Settings you want to know either way.
    void TestKey(bool always) {
        if (cfg.Key == "") return;
        string k = cfg.Key, lg = cfg.League;
        new Thread(() => {
            bool ok;
            var m = Sage.Test(k, lg, out ok);
            if (ok && !always) return;
            try {
                BeginInvoke((Action)(() => tray.ShowBalloonTip(8000, ok ? "StashSage is working" : "StashSage problem", m,
                                         ok ? ToolTipIcon.Info : ToolTipIcon.Warning)));
            } catch {}
        }) { IsBackground = true }
            .Start();
    }
    void Start() {
        pb.Load(cfg.League);
        pb.RefreshIfOld(cfg.League, null);
        var p = pb;
        string lg = cfg.League;
        new Thread(() => Program.WarmLogic(p, lg)) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start();
    }
    // for the tests
    internal Popup Card {
        get { return pop; }
    }
    internal bool HotkeyOn {
        get { return reg; }
    }
    internal bool Waiting {
        get { return poll.Enabled; }
    }
    internal bool Idle {
        get { return !poll.Enabled && before == null; }
    }
    internal void Quit() {
        poll.Stop();
        for (int i = 0; i < 10; i++) {
            After();
            if (before == null) break;
            Thread.Sleep(20);
        }
        after.Stop();
        Unhook();
        tray.Visible = false;
        Application.Exit();
    }
    bool Setup() {
        if (setup) return true;
        setup = true;
        Unhook();
        try {
            using (var f = new Settings(cfg.Trigger, cfg.League, cfg.Key, cfg.Min, icon)) {
                if (f.ShowDialog() != DialogResult.OK) return false;
                cfg.Trigger = f.Trigger;
                cfg.League = f.League.Trim();
                cfg.Key = f.SageKey;
                cfg.Min = f.Min;
                if (!cfg.Save())
                    MessageBox.Show(
                        "Your settings work for now, but they couldn't be saved. Check that your disk isn't full.", "PoE2 Sell Check");
            }
        } finally {
            setup = false;
        }
        pb = new PriceBook(pdir);
        Start();
        told = false;
        TestKey(true);
        tray.ShowBalloonTip(
            5000, "PoE2 Sell Check is running", "In the game, hover an item and press: " + Config.Nice(cfg.Trigger), ToolTipIcon.None);
        return true;
    }
    static Icon MakeIcon() {
        using (var b = new Bitmap(32, 32)) {
            using (var g = Graphics.FromImage(b)) {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                using (var br = new SolidBrush(Color.FromArgb(200, 155, 70))) g.FillEllipse(br, 2, 2, 28, 28);
                using (var p = new Pen(Color.FromArgb(40, 30, 15), 4))
                    g.DrawLines(p, new[] { new Point(9, 16), new Point(14, 22), new Point(23, 10) });
            }
            return Icon.FromHandle(b.GetHicon());
        }
    }
    // The button is only taken over while Path of Exile 2 is the active window, so it works normally everywhere else.
    void Watch() {
        bool was = front;
        front = !setup && !paused && Native.GameInFront();
        if (!front) {
            if (was) {
                pop.Close2();
                After();
            }
            if (mouse.Held) return;
            if (reg || mouse.On) Unhook();
            return;
        }
        if (!was) pb.RefreshIfOld(cfg.League, null); // fresh prices are ready before the first check
        if (cfg.Trigger.StartsWith("Key:")) {
            if (!reg) {
                Keys k;
                if (Enum.TryParse(cfg.Trigger.Substring(4), out k)) {
                    reg = Native.RegisterHotKey(Handle, 1, 0x4000, (uint)k);
                    if (reg)
                        told = false;
                    else if (!told) {
                        told = true;
                        tray.ShowBalloonTip(6000, "That key is taken",
                            "Another program uses " + Config.Nice(cfg.Trigger) + ". Close it, or pick another key in Settings.",
                            ToolTipIcon.Warning);
                    } /* tried again every moment, so it works as soon as the key is free */
                }
            }
        } else if (cfg.Trigger != "" && !mouse.On)
            mouse.Start(cfg.Trigger);
    }
    // Opens the browser only after the card is gone and every mouse button has been let go, and never on the thread that handles clicks.
    readonly System.Windows.Forms.Timer go = new System.Windows.Forms.Timer { Interval = 25 };
    string goUrl = "";
    DateTime goAt;
    void Browse(string url) {
        goUrl = url;
        goAt = DateTime.Now;
        go.Start();
    }
    void Go() {
        double ms = (DateTime.Now - goAt).TotalMilliseconds;
        if ((mouse.Held || Native.AnyMouseButton()) && ms < 1500) return;
        go.Stop();
        string u = goUrl;
        var th = new Thread(() => {
            try {
                Native.AllowSetForegroundWindow(-1);
            } catch {}
            if (!Links.Open(u)) {
                Sage.Note("a link was not opened");
                return;
            }
            // the game can leave the mouse fenced in on its own screen
            Thread.Sleep(1500);
            bool still = Native.GameInFront();
            if (!still) Native.ClipCursor(IntPtr.Zero);
            Sage.Note("listings opened after " + ms.ToString("0") + " ms, game still in front: " + (still ? "yes" : "no") +
                ", mouse button down: " + (Native.AnyMouseButton() ? "yes" : "no"));
        }) { IsBackground = true };
        th.SetApartmentState(ApartmentState.STA);
        th.Start();
    }
    void Unhook() {
        if (reg) {
            Native.UnregisterHotKey(Handle, 1);
            reg = false;
        }
        mouse.Stop();
    }
    void ShowRecent() {
        if (recent == null || recent.IsDisposed) {
            recent = new Recent(icon);
            recent.Show();
        } else {
            if (recent.WindowState == FormWindowState.Minimized) recent.WindowState = FormWindowState.Normal;
            recent.Activate();
        }
    }
    protected override void WndProc(ref Message m) {
        if (m.Msg == 0x312)
            Press();
        else if (m.Msg == 0x31D && poll.Enabled)
            Poll();
        base.WndProc(ref m);
    }
    // Jobs that can wait until the card is on screen: give the clipboard back, and save the check.
    void After() {
        // a newer check is still waiting for the game
        after.Stop();
        if (poll.Enabled) {
            after.Start();
            return;
        }
        History.Flush();
        if (before == null) return;
        // another program has the clipboard open, so try again shortly
        if (before.Put(Handle, itemSeq, itemText) == ClipKeep.Back.Busy && ++tries < 10) {
            after.Start();
            return;
        }
        Forget();
    }
    // Stops waiting for the game. Whatever is on the clipboard now is left alone.
    void GiveUp() {
        poll.Stop();
        late = false;
        if (!carried) Forget();
        after.Start();
    }
    void Forget() {
        if (before != null) before.Dispose();
        before = null;
        itemText = "";
        tries = 0;
    }
    void Press() {
        if ((poll.Enabled && !late) || !Native.GameInFront()) return;
        if (late) {
            Poll();
            if (!poll.Enabled) return;
            GiveUp();
        }
        at = Cursor.Position;
        if (after.Enabled) After();
        carried = before != null;
        if (!carried) {
            before = ClipKeep.Take(Handle);
            if (before != null && before.TooBig) Sage.Note("the clipboard held something too big to put back");
        }
        seq = Native.GetClipboardSequenceNumber();
        waited.Restart();
        poll.Start();
        Native.CtrlC();
    }
    // The game answers by putting the item's text on the clipboard, and Windows says so right away. After 0.7 seconds the card says no item was found,
    // but a slow answer is still welcome for 3 seconds, and only then does the wait end.
    const int NoItemMs = 700, GiveUpMs = 3000;
    void Poll() {
        string t = null;
        Item it = null;
        uint got = 0;
        bool changed = Native.GetClipboardSequenceNumber() != seq;
        long ms = waited.ElapsedMilliseconds;
        if (changed) {
            t = ClipKeep.Text(out got);
            try {
                it = Item.Parse(t);
            } catch {
                GiveUp();
                throw;
            }
        }
        if (it == null) {
            // something else was copied, or it's too late
            if (late) {
                if ((changed && t != null) || ms > GiveUpMs || !Native.GameInFront()) GiveUp();
                return;
            }
            if (ms >= NoItemMs) {
                late = true;
                Finish(null, null, false);
            }
            return;
        }
        poll.Stop();
        late = false;
        itemSeq = got;
        itemText = t;
        Finish(t, it, false);
        after.Start();
    }
    void Finish(string t, Item it, bool manual) {
        if (it == null) t = null;
        if (t != null && pop.Open && t == lastText && !manual) {
            pop.OpenListings();
            return;
        }
        pb.RefreshIfOld(cfg.League, null);
        Result r;
        if (t == null)
            r = new Result { Tone = Tone.Info, Verdict = "NO ITEM FOUND",
                Lines = {
                    new Line('i',
                        "Hover the item so its details show, then press your button. If this keeps happening, start the game normally, not as administrator.")
                } };
        else
            try {
                r = Brain.Check(it, pb, cfg.League);
            } catch (Exception e) {
                r = new Result { Tone = Tone.Info, Verdict = "COULDN'T READ THIS ITEM",
                    Lines = { new Line('i', "Something in its text wasn't what I expected (" + e.GetType().Name + ").") } };
            }
        lastText = t ?? "";
        bool rare = it != null && it.Rarity == "Rare" && !it.Unid;
        if (rare && cfg.Key == "" && it.Class != "Waystones") {
            r.NoPrice = "No price without a StashSage key. Look at listings first";
            r.Lines.Add(new Line('i', "Want a price here? Add a free StashSage key in Settings."));
        }
        var known = rare && cfg.Key != "" ? Sage.Known(t, cfg.League) : null;
        if (known != null)
            Sage.Apply(r, known, it, pb);
        else if (rare && !Sage.Can(it.Class)) {
            if (it.Class != "Waystones") {
                r.NoPrice = "StashSage can't price this type yet. Look at listings";
                r.Lines.Add(new Line('i', "StashSage doesn't price this type of item yet."));
            }
        } else if (rare && cfg.Key != "") {
            r.Lines.Add(new Line('w', "Asking StashSage for a price..."));
            r.Wait = true;
            double mn = cfg.Min;
            bool noMs = it.Class == "Boots" && !it.Mods.Any(m => m.Key == "#% increased movement speed");
            string k = cfg.Key, lg = cfg.League;
            var rr = r;
            var pp = pb;
            new Thread(() => {
                var e = Sage.Ask(t, lg, k, noMs, it.Class);
                try {
                    BeginInvoke((Action)(() => {
                        Sage.Apply(rr, e, it, pp);
                        Brain.Decide(rr, it, pp, mn);
                        pop.Refresh2(rr);
                        History.Add(t, rr);
                        after.Start();
                    }));
                } catch {}
            }) { IsBackground = true }
                .Start();
        }
        if (it != null && it.Rarity == "Magic" && cfg.Key != "" && r.Price == "" && r.Source == "")
            r.Source = "StashSage only prices rares";
        Brain.Decide(r, it, pb, cfg.Min);
        pop.ShowResult(r, at, false);
        if (it != null && r.Tone != Tone.Info || r.Url != "") {
            History.Add(t, r);
            after.Start();
        }
    }
}

static class Program {
    public static string Ver {
        get { return Assembly.GetExecutingAssembly().GetName().Version.ToString(3); }
    }
    static string Dir {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PoE2SellCheck"); }
    }
    static void Shortcut(string exe) {
        try {
            var t = Type.GetTypeFromProgID("WScript.Shell");
            var sh = Activator.CreateInstance(t);
            string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "PoE2 Sell Check.lnk");
            var s = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
            s.GetType().InvokeMember("TargetPath", BindingFlags.SetProperty, null, s, new object[] { exe });
            s.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, s, null);
            if (File.Exists(lnk)) return;
        } catch {}
        try {
            File.WriteAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "PoE2 Sell Check.url"),
                "[InternetShortcut]\r\nURL=" + new Uri(exe).AbsoluteUri + "\r\nIconFile=" + exe + "\r\nIconIndex=0\r\n");
        } catch {}
    }
    // Opened from anywhere else (a download, a zip): replace the installed copy with this one, then run that.
    static bool InstallAndRun() {
        string self = Assembly.GetExecutingAssembly().Location, target = Path.Combine(Dir, "PoE2SellCheck.exe");
        if (string.Equals(Path.GetFullPath(self), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase)) return false;
        // two copies opened together take turns
        using (var one = new Mutex(false, "PoE2SellCheck.Install")) {
            try {
                if (!one.WaitOne(20000)) return true;
            } catch (AbandonedMutexException) {}
            try {
                bool had = File.Exists(target);
                var there = Installer.VersionOf(target);
                if (there > Assembly.GetExecutingAssembly().GetName().Version) {
                    MessageBox.Show(
                        "You already have a newer version (" + there.ToString(3) + "). Opening that one instead of " + Ver + ".",
                        "PoE2 Sell Check");
                    Installer.Launch(target, "", null);
                    return true;
                }
                Installer.StopRunning(target);
                string why;
                byte[] bytes;
                try {
                    bytes = File.ReadAllBytes(self);
                } catch (Exception) {
                    MessageBox.Show("Couldn't read this file. Unzip it first, then open it again.", "PoE2 Sell Check");
                    return true;
                }
                if (!Installer.Replace(bytes, target, 10, out why)) {
                    if (there > new Version(0, 0)) Installer.Launch(target, "", null); // the old version is untouched, so it keeps working
                    MessageBox.Show("Couldn't install version " + Ver + ": " + why + "." +
                            (had ? "\n\nYour old version is still there. Right-click the gold coin near the clock, choose Exit, then open this again."
                                 : ""),
                        "PoE2 Sell Check");
                    return true;
                }
                if (!Installer.Launch(target, had ? "--updated" : "", bytes)) {
                    bool back = Installer.Restore(target) && Installer.Launch(target, "", null);
                    MessageBox.Show("Version " + Ver + " didn't start." +
                            (back ? " Your old version is back." : " Your antivirus may have blocked it."),
                        "PoE2 Sell Check");
                    return true;
                }
                if (!had) Shortcut(target);
                return true;
            } finally {
                try {
                    one.ReleaseMutex();
                } catch (Exception) {}
            }
        }
    }
    static IEnumerable<string> Res(string name) {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)) using (
            var sr = new StreamReader(s, Encoding.UTF8)) {
            string l;
            while ((l = sr.ReadLine()) != null) yield return l;
        }
    }
    internal static void LoadIds() {
        foreach (var l in Res("stats.txt")) {
            int i = l.IndexOf('\t');
            if (i > 0) Brain.TradeIds[l.Substring(0, i)] = l.Substring(i + 1);
        }
        foreach (var l in Res("weapons.txt")) {
            var p = l.Split(new[] { '\t' });
            var v = p.Skip(1).Select(x => Item.Num(x)).ToArray();
            if (p[0][0] == '@') {
                int id = int.Parse(p[0].Substring(1));
                List<double[]> t;
                if (!Brain.Tiers.TryGetValue(id, out t)) Brain.Tiers[id] = t = new List<double[]>();
                t.Add(v);
            } else
                Brain.Weapons[p[0]] = v;
        }
        foreach (var l in Res("gear.txt")) {
            var p = l.Split(new[] { '\t' });
            if (p[0] == "S") {
                string k = p[1] + "/" + p[2];
                List<double[]> t;
                if (!Brain.Best.TryGetValue(k, out t)) Brain.Best[k] = t = new List<double[]>();
                t.Add(new[] { Item.Num(p[3]), Item.Num(p[4]) });
            } else
                Brain.DefCap[p[1]] = p.Skip(2)
                                         .Select(x => {
                                             var q = x.Split(new[] { ':' });
                                             return new[] { Item.Num(q[0]), Item.Num(q[1]) };
                                         })
                                         .ToList();
        }
        foreach (var l in Res("coins.txt")) {
            var p = l.Split(new[] { '\t' });
            if (p.Length == 4) Brain.Coins2[p[0] + p[1]] = new[] { Item.Num(p[2]), Item.Num(p[3]) };
        }
        foreach (var l in Res("bases.txt")) {
            var p = l.Split(new[] { '\t' });
            if (p.Length == 3) Brain.Bases[p[0]] = new KeyValuePair<int, string>(int.Parse(p[1]), p[2]);
        }
    }
    // Runs one of each kind of item through the pricing out of sight, so Windows has the code ready before your first check.
    public static void WarmLogic(PriceBook pb, string league) {
        foreach (var t in new
            [] {
                "Item Class: Boots\nRarity: Rare\nWarm Up\nRough Greaves\n--------\nArmour: 100\n--------\nItem Level: 82\n--------\n{ Prefix Modifier \"A\" (Tier: 1) }\n35% increased Movement Speed\n{ Prefix Modifier \"B\" (Tier: 1) }\n+120(110-129) to maximum Life\n{ Suffix Modifier \"C\" (Tier: 2) }\n+41(41-45)% to Fire Resistance",
                "Item Class: Bows\nRarity: Magic\nA Crude Bow of B\n--------\nPhysical Damage: 10-20\nAttacks per Second: 1.20\n--------\nItem Level: 82\n--------\n{ Prefix Modifier \"A\" (Tier: 1) }\n170% increased Physical Damage\nAdds 10 to 20 Physical Damage",
                "Item Class: Belts\nRarity: Unique\nHeadhunter\nHeavy Belt\n--------\nItem Level: 82\n--------\n{ Unique Modifier }\n+50(40-60) to maximum Life"
            })
            try {
                Brain.Check(Item.Parse(t), pb, league);
            } catch {}
        try {
            var r = new Result();
            var it = new Item();
            Sage.Apply(r,
                Sage.Parse(
                    "{\"xgb\":{\"predictions\":{\"xgb\":9}},\"knn\":{\"neighbors\":[{\"price_exalts\":8,\"price_simple\":\"8e\",\"mods\":[\"x\"]}]}}",
                    true),
                it, pb);
        } catch {}
    }
    // Says what kind of problem it was and where in this program, without file paths, item text or anything from the clipboard.
    public static string Trouble(Exception e) {
        string at = "";
        try {
            var f = new System.Diagnostics.StackTrace(e, false).GetFrames();
            if (f != null)
                foreach (var x in f) {
                    var m = x.GetMethod();
                    if (m != null && m.DeclaringType != null && m.DeclaringType.Namespace == "SellCheck") {
                        at = m.DeclaringType.Name + "." + m.Name;
                        break;
                    }
                }
        } catch {}
        return "Something went wrong, but the app is still running.\n\nIf it keeps happening, report it on the project's GitHub page with this:\n" +
            e.GetType().Name + (at == "" ? "" : " in " + at) + ", version " + Ver;
    }
    [STAThread]
    static int Main(string[] a) {
        // no text can keep a pattern busy for longer than this
        AppDomain.CurrentDomain.SetData("REGEX_DEFAULT_MATCH_TIMEOUT", TimeSpan.FromSeconds(2));
        // no pauses to tidy memory while you play
        try {
            System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency;
        } catch {}
        try {
            Native.SetProcessDPIAware();
        } catch {}
        bool shown = false;
        Application.ThreadException += (s, e) => {
            if (shown) return;
            shown = true;
            MessageBox.Show(Trouble(e.Exception), "PoE2 Sell Check");
            shown = false;
        };
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        LoadIds();
#if DEV_BUILD
        if (a.Length == 2 && a[0] == "--audit") {
            foreach (var l in File.ReadAllLines(a[1])) {
                var p = l.Split(new[] { '\t' });
                Console.WriteLine(Brain.Audit(p[0], p[1].Replace("|", "\n")));
            }
            return 0;
        }
        // --test <price folder> <item file>... : prints verdicts and saves pictures
        if (a.Length >= 3 && a[0] == "--test") {
            var pb = new PriceBook(a[1]);
            pb.Load("Conquerors of Wraeclast");
            using (var p = new Popup { Book = () => pb }) foreach (var f in a.Skip(2)) {
                if (Item.Parse(File.ReadAllText(f)) == null) {
                    Console.WriteLine("== " + f + " not an item");
                    continue;
                }
                var r = Brain.Check(Item.Parse(File.ReadAllText(f)), pb, "Conquerors of Wraeclast");
                Brain.Decide(r, Item.Parse(File.ReadAllText(f)), pb, 10);
                Console.WriteLine("== " + Path.GetFileName(f) + "\n" + r.Verdict + " | " + r.Price + " | " + r.Title + " | " + r.Sub);
                foreach (var l in r.Lines) Console.WriteLine("  " + l.Kind + " " + l.Text);
                Console.WriteLine("  " + Uri.UnescapeDataString(r.Url));
                p.ShowResult(r, new Point(100, 300), true);
                p.Shot(f + ".png");
            }
            return 0;
        }
#endif
        Directory.CreateDirectory(Dir);
        if (InstallAndRun()) return 0;
        bool first;
        using (var mx = new Mutex(true, "PoE2SellCheck", out first)) {
            if (!first) {
                MessageBox.Show("PoE2 Sell Check is already running. Look for the gold coin near the clock.", "PoE2 Sell Check");
                return 0;
            }
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PoE2SellCheck");
            Directory.CreateDirectory(dir);
            Installer.Tidy(Path.Combine(dir, "PoE2SellCheck.exe"));
            var m = new Main2(dir, a.Length > 0 && a[0] == "--updated" ? "Updated to version " + Ver + ". Your settings were kept." : "");
            Application.Run();
            GC.KeepAlive(m);
        }
        return 0;
    }
}
}

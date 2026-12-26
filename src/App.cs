using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace SellCheck {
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
}

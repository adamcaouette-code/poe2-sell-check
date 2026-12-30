using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace SellCheck {
class App : Form {
    readonly Config cfg;
    PriceBook prices;
    readonly string priceFolder;
    readonly Card card = new Card();
    readonly NotifyIcon tray;
    readonly System.Windows.Forms.Timer watch = new System.Windows.Forms.Timer { Interval = 300 },
                                        poll = new System.Windows.Forms.Timer { Interval = 15 },
                                        after = new System.Windows.Forms.Timer { Interval = 200 };
    bool hotkeyOn, front, paused, setup;
    readonly MouseWatch mouse;
    readonly Gear gear;
    bool comparing, compareKeyOn;
    ClipKeep before;
    int tries;
    bool carried, late, keyTakenShown;
    uint seq, itemSeq;
    string lastText = "", itemText = "";
    readonly Stopwatch waited = new Stopwatch();
    Point at;
    readonly Icon icon;
    RecentWindow recent;
    protected override void SetVisibleCore(bool v) { base.SetVisibleCore(false); }
    public App(string dir, string note) {
        var h = Handle;
        cfg = new Config(Path.Combine(dir, "settings.txt"));
        Sage.LogFile = Path.Combine(dir, "stashsage.log");
        priceFolder = Path.Combine(dir, "prices");
        prices = new PriceBook(priceFolder);
        card.Book = () => prices;
        icon = MakeIcon();
        History.Load(Path.Combine(dir, "history.tsv"));
        Builds.Load(Path.Combine(dir, "builds.txt"));
        gear = new Gear(Path.Combine(dir, "gear.txt"));
        mouse = new MouseWatch(ctrl => {
            try {
                BeginInvoke((Action)(() => Press(ctrl)));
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
        menu.Items.Add(GearMenu());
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
        card.TextScale = Config.TextScales[cfg.TextSize];
        card.Warm();
        card.Browse = Browse;
        History.Book = () => prices;
        card.ShowRecent = ShowRecent;
        browseTimer.Tick += (s, e) => OpenBrowser();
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
        prices.Load(cfg.League);
        prices.RefreshIfOld(cfg.League, null);
        var p = prices;
        string lg = cfg.League;
        new Thread(() => Program.WarmLogic(p, lg)) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start();
    }
    // for the tests
    internal Card Card {
        get { return card; }
    }
    internal bool HotkeyOn {
        get { return hotkeyOn; }
    }
    internal bool CompareKeyOn {
        get { return compareKeyOn; }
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
            using (var f = new SettingsWindow(cfg.Trigger, cfg.League, cfg.Key, cfg.Min, icon, cfg.Build, cfg.Focus, cfg.TextSize)) {
                if (f.ShowDialog() != DialogResult.OK) return false;
                cfg.TextSize = f.TextSize;
                card.TextScale = Config.TextScales[cfg.TextSize];
                if (f.StartWithWindows != Startup.On && !Startup.Set(f.StartWithWindows, Assembly.GetExecutingAssembly().Location))
                    MessageBox.Show("Couldn't change Start with Windows. Your antivirus may have blocked it.", "PoE2 Sell Check");
                cfg.Trigger = f.Trigger;
                cfg.League = f.League.Trim();
                cfg.Key = f.SageKey;
                cfg.Min = f.Min;
                cfg.Build = f.BuildName;
                cfg.Focus = f.Focus;
                if (!cfg.Save())
                    MessageBox.Show(
                        "Your settings work for now, but they couldn't be saved. Check that your disk isn't full.", "PoE2 Sell Check");
            }
        } finally {
            setup = false;
        }
        prices = new PriceBook(priceFolder);
        Start();
        keyTakenShown = false;
        TestKey(true);
        tray.ShowBalloonTip(5000, "PoE2 Sell Check is running",
            "In the game, hover an item and press: " + Config.Nice(cfg.Trigger) + ". Hold Ctrl too to compare it with your gear.",
            ToolTipIcon.None);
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
                card.Dismiss();
                After();
            }
            if (mouse.Held) return;
            if (hotkeyOn || mouse.On) Unhook();
            return;
        }
        if (!was) prices.RefreshIfOld(cfg.League, null); // fresh prices are ready before the first check
        if (cfg.Trigger.StartsWith("Key:"))
            TakeHotkey();
        else if (cfg.Trigger != "" && !mouse.On)
            mouse.Start(cfg.Trigger);
    }
    // Tried again every moment while the game is in front, so a key another program holds starts working as soon as it's free.
    void TakeHotkey() {
        Keys k;
        if (hotkeyOn || !Enum.TryParse(cfg.Trigger.Substring(4), out k)) return;
        hotkeyOn = Native.RegisterHotKey(Handle, 1, 0x4000, (uint)k); // 0x4000: holding the key down counts once
        // no message if only this one is taken: checking prices still works
        if (hotkeyOn) compareKeyOn = Native.RegisterHotKey(Handle, 2, 0x4000 | 2, (uint)k);
        if (hotkeyOn) {
            keyTakenShown = false;
        } else if (!keyTakenShown) {
            keyTakenShown = true;
            tray.ShowBalloonTip(6000, "That key is taken",
                "Another program uses " + Config.Nice(cfg.Trigger) + ". Close it, or pick another key in Settings.", ToolTipIcon.Warning);
        }
    }
    // Opens the browser only after the card is gone and every mouse button has been let go, and never on the thread that handles clicks.
    readonly System.Windows.Forms.Timer browseTimer = new System.Windows.Forms.Timer { Interval = 25 };
    string goUrl = "";
    DateTime goAt;
    void Browse(string url) {
        goUrl = url;
        goAt = DateTime.Now;
        browseTimer.Start();
    }
    void OpenBrowser() {
        double ms = (DateTime.Now - goAt).TotalMilliseconds;
        if ((mouse.Held || Native.AnyMouseButton()) && ms < 1500) return;
        browseTimer.Stop();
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
        if (hotkeyOn) {
            Native.UnregisterHotKey(Handle, 1);
            hotkeyOn = false;
        }
        if (compareKeyOn) {
            Native.UnregisterHotKey(Handle, 2);
            compareKeyOn = false;
        }
        mouse.Stop();
    }
    void ShowRecent() {
        if (recent == null || recent.IsDisposed) {
            recent = new RecentWindow(icon);
            recent.Show();
        } else {
            if (recent.WindowState == FormWindowState.Minimized) recent.WindowState = FormWindowState.Normal;
            recent.Activate();
        }
    }
    protected override void WndProc(ref Message m) {
        if (m.Msg == 0x312)
            Press((int)m.WParam == 2);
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
    void Press(bool ctrl) {
        if ((poll.Enabled && !late) || !Native.GameInFront()) return;
        if (late) {
            Poll();
            if (!poll.Enabled) return;
            GiveUp();
        }
        comparing = ctrl;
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
        after.Start(); // first, so the clipboard is given back even if showing the card fails
        Finish(t, it, false);
    }
    // Shows the card for what was copied. manual: picked from the menu, so the same item twice doesn't mean "open the listings".
    void Finish(string text, Item it, bool manual) {
        if (comparing && it != null && !manual) {
            lastText = ""; // a plain press on the same item still checks its price
            card.ShowResult(CompareWithGear(text, it), at, false);
            return;
        }
        if (it != null && card.Open && text == lastText && !manual) {
            card.OpenListings();
            return;
        }
        lastText = it != null ? text : "";
        prices.RefreshIfOld(cfg.League, null);
        var r = it == null ? NoItem() : Judge(it);
        if (it != null && it.Rarity == "Rare" && !it.Unid) PriceRare(r, it, text);
        if (it != null && it.Rarity == "Magic" && cfg.Key != "" && r.Price == "" && r.Source == "")
            r.Source = "StashSage only prices rares";
        Brain.Decide(r, it, prices, cfg.Min);
        card.ShowResult(r, at, false);
        if (it != null && (r.Tone != Tone.Info || r.Url != "")) {
            History.Add(text, r);
            after.Start();
        }
    }
    // Ctrl and the button: saves the item if you're wearing nothing in its place yet, and compares it with your gear otherwise.
    internal Result CompareWithGear(string text, Item it) {
        var b = Builds.Find(cfg.Build);
        try {
            var slots = gear.SlotsFor(it);
            if (slots.Length == 0)
                return new Result { Gear = true, Verdict = "CAN'T COMPARE THIS",
                    Lines = { new Line('i', "Comparing works for gear, jewels, charms and life and mana flasks.") } };
            if (it.Unid)
                return new Result { Gear = true, Title = it.Name, Rarity = it.Rarity, Base = it.Class, Act = "Identify", Big = "first",
                    Why = "Its mods are still hidden" };
            string same = gear.Wearing(it, text);
            if (same != "")
                return Wear(same, text, it, Gear.Same(gear.TextAt(same)) == Gear.Same(text) ? "You're wearing this" : "Updated in your gear");
            string free = slots.FirstOrDefault(s => gear.At(s) == null);
            if (free != null) return Wear(free, text, it, "Added to your gear");
            var a = Compare.Best(it, slots, gear, b, cfg.Focus);
            a.Card.Gear = true;
            if (a.Slot != "") {
                a.Card.Link = "I'm wearing this now";
                a.Card.OnLink = () => { card.ShowResult(Wear(a.Slot, text, it, "Swapped in your gear"), at, false); };
            }
            return a.Card;
        } catch (Exception e) {
            return new Result { Gear = true, Verdict = "COULDN'T READ THIS ITEM",
                Lines = { new Line('i', "Something in its text wasn't what I expected (" + e.GetType().Name + ").") } };
        }
    }
    // Saves a piece as worn, with a way back.
    Result Wear(string slot, string text, Item it, string said) {
        string was = gear.TextAt(slot);
        bool changed = Gear.Same(was) != Gear.Same(text), ok = !changed || gear.Set(slot, text);
        var r = new Result { Gear = true, Title = it.Name, Rarity = it.Rarity, Base = it.Base != it.Name ? it.Base : it.Class,
            Act = "Saved", Big = Gear.Name(slot), Good = { said }, Why = gear.Count + (gear.Count == 1 ? " item saved" : " items saved") };
        if (!ok) r.Lines.Add(new Line('-', "It couldn't be saved to disk. Check that your disk isn't full."));
        r.Lines.Add(new Line('i',
            "Ctrl and your button on another " + (slot.StartsWith("Ring") ? "ring" : Gear.Name(slot)) + " compares it with this one."));
        if (slot.StartsWith("Jewel")) r.Lines.Add(new Line('i', "Save your weakest jewel: new ones are compared with it."));
        r.Link = changed ? "Undo" : "Take it out";
        r.OnLink = () => {
            gear.Set(slot, changed ? was : null);
            tray.ShowBalloonTip(3000, "PoE2 Sell Check",
                gear.At(slot) == null ? "Your " + Gear.Name(slot) + " slot is empty again." : "Back to " + gear.At(slot).Name + ".",
                ToolTipIcon.None);
        };
        return r;
    }
    // "My gear" in the menu by the clock lists what's saved. Clicking a piece takes it out.
    ToolStripMenuItem GearMenu() {
        var m = new ToolStripMenuItem("My gear");
        m.DropDownItems.Add("..."); // so the arrow shows
        m.DropDownOpening += (s, e) => {
            m.DropDownItems.Clear();
            foreach (var x in Gear.Slots) {
                string slot = x;
                var it = gear.At(slot);
                if (it == null && slot.StartsWith("Charm") && slot != "Charm1") continue; // one empty line is enough
                var row = new ToolStripMenuItem(
                    Card.Sentence(Gear.Name(slot)) + ": " + (it == null ? "empty" : it.Name.Replace("&", "&&"))) { Enabled = it != null };
                row.ToolTipText = "Click to take it out";
                row.Click += (a, b) => gear.Set(slot, null);
                m.DropDownItems.Add(row);
            }
        };
        return m;
    }
    static Result NoItem() {
        return new Result { Tone = Tone.Info, Verdict = "NO ITEM FOUND",
            Lines = { new Line('i',
                "Hover the item so its details show, then press your button. " +
                    "If this keeps happening, start the game normally, not as administrator.") } };
    }
    Result Judge(Item it) {
        try {
            return Brain.Check(it, prices, cfg.League);
        } catch (Exception e) {
            return new Result { Tone = Tone.Info, Verdict = "COULDN'T READ THIS ITEM",
                Lines = { new Line('i', "Something in its text wasn't what I expected (" + e.GetType().Name + ").") } };
        }
    }
    // A rare's price comes from StashSage: from the last half hour, or asked for now while the card already shows.
    void PriceRare(Result r, Item it, string text) {
        if (cfg.Key == "") {
            if (it.Class == "Waystones") return;
            r.NoPrice = "Needs a StashSage key for a price";
            r.Lines.Add(new Line('i', "Want a price here? Add a free StashSage key in Settings."));
            return;
        }
        var known = Sage.Known(text, cfg.League);
        if (known != null) {
            Sage.Apply(r, known, it, prices);
            return;
        }
        if (!Sage.Can(it.Class, it.Base)) {
            if (it.Class == "Waystones") return;
            r.NoPrice = "StashSage can't price this type yet";
            r.Lines.Add(new Line('i', "StashSage doesn't price this type of item yet."));
            return;
        }
        r.Lines.Add(new Line('w', "Asking StashSage for a price..."));
        r.Wait = true;
        // Settings can change while the answer is on its way, so it's judged with the ones from now.
        double min = cfg.Min;
        string key = cfg.Key, league = cfg.League;
        var book = prices;
        bool noMs = it.Class == "Boots" && !it.Mods.Any(m => m.Key == "#% increased movement speed");
        var ask = new Thread(() => {
            var e = Sage.Ask(text, league, key, noMs, it.Class, it.Base);
            try {
                BeginInvoke((Action)(() => {
                    Sage.Apply(r, e, it, book);
                    Brain.Decide(r, it, book, min);
                    card.AnswerArrived(r);
                    History.Add(text, r);
                    after.Start();
                }));
            } catch {} // the program is closing
        }) { IsBackground = true };
        ask.Start();
    }
}
}

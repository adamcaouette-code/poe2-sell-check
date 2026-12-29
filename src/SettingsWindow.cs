using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace SellCheck {
class SettingsWindow : BronzeWindow {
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
    readonly ComboBox build, focus;
    readonly Label looksFor;
    const string NoBuild = "None";
    public string BuildName {
        get { return build.SelectedIndex > 0? build.Text : ""; }
    }
    public Compare.Focus Focus {
        get { return (Compare.Focus)Math.Max(0, focus.SelectedIndex); }
    }
    readonly ComboBox size;
    public int TextSize {
        get { return Math.Max(0, size.SelectedIndex); }
    }
    readonly CheckBox boot;
    public bool StartWithWindows {
        get { return boot.Checked; }
    }
    public SettingsWindow(string t, string lg, string sk, double min, Icon ic, string bn, Compare.Focus fo, int textSize = 0) {
        trig = t;
        Text = "Sell Check " + Program.Ver;
        Icon = ic;
        Font = Fonts.Body(15 * Art.K);
        ClientSize = new Size(Art.Px(840), Art.Px(510));
        KeyPreview = true;
        var f13 = Fonts.Body(13 * Art.K);
        var fb = Fonts.Title(17 * Art.K);
        int L = 24, W = 382, R = L + W + 28;
        Say("Button that checks an item (click it to change)", L, 62, Art.Fg, Font);
        key = new BronzeButton { Bounds = At(L, 88, W, 36), Font = fb };
        key.Click += (s, e) => {
            wait = true;
            CapVerdict();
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
        // a LinkLabel, so it can be reached and opened from the keyboard
        var get = new LinkLabel { Text = "How to get a free key", Location = new Point(Art.Px(L) - 3, Art.Px(384)), AutoSize = true,
            Font = f13, BackColor = Art.Bg, LinkColor = Art.Link, ActiveLinkColor = Art.Fg, LinkBehavior = LinkBehavior.HoverUnderline };
        get.LinkClicked += (s, e) => { Links.Open(Links.SageHelp); };
        Controls.Add(get);
        // the right side: comparing gear
        Say("Build to compare your gear with", R, 62, Art.Fg, Font);
        build = new DarkCombo { Font = Font, DropDownStyle = ComboBoxStyle.DropDownList };
        Box(build, R, 88, W - 122);
        var import = new BronzeButton { Text = "Import", Bounds = At(R + W - 112, 87, 112, 36), Font = fb };
        import.Click += (s, e) => ImportBuild();
        Controls.Add(import);
        Say("Import a guide's .build file, or a zip with several.", R, 129, Art.Dim, f13);
        Say("Stats it looks for, most important first", R, 162, Art.Fg, Font);
        looksFor = new Label { Bounds = At(R - 3, 188, W, 104), ForeColor = Art.Dim, Font = f13, BackColor = Art.Bg, UseMnemonic = false };
        Controls.Add(looksFor);
        build.SelectedIndexChanged += (s, e) => ShowStats();
        ListBuilds(bn);
        Say("What matters most to you", R, 302, Art.Fg, Font);
        focus = new DarkCombo { Font = Font, DropDownStyle = ComboBoxStyle.DropDownList };
        focus.Items.AddRange(Compare.FocusNames);
        focus.SelectedIndex = (int)fo;
        Box(focus, R, 326, W);
        Say("In the game, hold Ctrl and press your button to compare.", R, 364, Art.Dim, f13);
        Say("Your first of each is saved. For jewels, save your weakest.", R, 384, Art.Dim, f13);
        // a row for the app itself, under both sides
        Say("Card text size", L, 423, Art.Fg, Font);
        size = new DarkCombo { Font = Font, DropDownStyle = ComboBoxStyle.DropDownList };
        size.Items.AddRange(new object[] { "Normal", "Large", "Larger" });
        size.SelectedIndex = Math.Max(0, Math.Min(2, textSize));
        Box(size, L + 150, 416, W - 150);
        boot = new BronzeCheck { Text = "Start with Windows", Checked = Startup.On, Bounds = At(R, 416, W, 34), Font = Font };
        Controls.Add(boot);
        msg = new Label { Bounds = At(L - 3, 458, W, 44), ForeColor = Art.Bad, Font = f13, BackColor = Art.Bg };
        Controls.Add(msg);
        var ok = new BronzeButton { Text = "Save", Bounds = At(R + W - 120, 462, 120, 36), Font = fb };
        ok.Click += (s, e) => {
            msg.Text = Problem();
            if (msg.Text == "") DialogResult = DialogResult.OK;
        };
        Controls.Add(ok);
        AcceptButton = ok; // Enter saves
        MouseEventHandler mh = (s, e) => {
            if (!wait) return;
            string m = e.Button == MouseButtons.XButton1 ? "Mouse:1"
                : e.Button == MouseButtons.XButton2      ? "Mouse:2"
                : e.Button == MouseButtons.Middle        ? "Mouse:M"
                                                         : "";
            if (m != "") {
                trig = m;
                wait = false;
                CapVerdict();
            }
        };
        MouseDown += mh;
        foreach (Control c in Controls) {
            c.MouseDown += mh;
            foreach (Control d in c.Controls) d.MouseDown += mh;
        }
        CapVerdict();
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
    void ListBuilds(string pick) {
        build.Items.Clear();
        build.Items.Add(NoBuild);
        foreach (var b in Builds.All) build.Items.Add(b.Name);
        build.SelectedIndex = Math.Max(0, Builds.All.FindIndex(b => b.Name == pick) + 1);
        ShowStats();
    }
    void ShowStats() {
        var b = build.SelectedIndex > 0 ? Builds.All[build.SelectedIndex - 1] : null;
        looksFor.Text = b == null ? "Pick or import a build to see its stats here. Without one, all useful stats count the same."
                                  : string.Join(", ", b.Top().Take(16).ToArray());
    }
    void ImportBuild() {
        using (var d = new OpenFileDialog { Title = "Pick a build", Filter = "Builds (*.build, *.zip)|*.build;*.zip", Multiselect = true,
            RestoreDirectory = true }) {
            // where the game keeps its own
            string games = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"My Games\Path of Exile 2\BuildPlanner");
            if (System.IO.Directory.Exists(games) && System.IO.Directory.GetFiles(games, "*.build").Length > 0) d.InitialDirectory = games;
            if (d.ShowDialog(this) != DialogResult.OK) return;
            string problem;
            var got = Builds.Import(d.FileNames, out problem);
            msg.Text = problem;
            if (got.Count == 0) return;
            ListBuilds(got[0].Name);
            if (problem == "" && got.Count > 1) msg.Text = got.Count + " builds imported. Pick the one you're on from the list.";
        }
    }
    // What still has to be fixed before saving, or "".
    string Problem() {
        string lg = league.Text.Trim();
        if (trig == "") return "Choose a button first.";
        if (lg == "" || !Config.LeagueOk(lg)) return "Choose your league.";
        if (SageKey != "" && !Sage.KeyOk(SageKey)) return "That StashSage key doesn't look right. Paste it again.";
        var names = league.Items.Cast<object>().Select(x => x.ToString()).ToList();
        if (names.Count == 0) return ""; // the list couldn't be loaded, so there's nothing to compare with
        var hit = names.FirstOrDefault(x => string.Equals(x, lg, StringComparison.OrdinalIgnoreCase));
        if (hit == null) return "That league isn't on poe.ninja. Pick yours from the list.";
        league.Text = hit;
        return "";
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
    void CapVerdict() {
        key.Text = wait ? "Press a key or mouse button now..." : trig == "" ? "Click here, then press your button" : Config.Nice(trig);
        msg.Text = "";
    }
    protected override bool ProcessCmdKey(ref Message m, Keys k) {
        if (!wait) return base.ProcessCmdKey(ref m, k);
        var code = k & Keys.KeyCode;
        if (code == Keys.Escape) {
            wait = false;
            CapVerdict();
            return true;
        }
        if (Bad.Contains(code) || (k & Keys.Modifiers) != 0) {
            msg.Text = "Use a single key, without Ctrl, Shift or Alt.";
            return true;
        }
        trig = "Key:" + code;
        wait = false;
        CapVerdict();
        return true;
    }
}
}

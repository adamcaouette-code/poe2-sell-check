// Regression and security tests. Build with "./build.sh tests", then run tests/Regression.exe on Windows (or Wine) from the project folder.
// Everything here is made up: the passwords, the keys and the server. Nothing leaves this computer.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace SellCheck.Tests {
static class Clip {
    [DllImport("user32.dll")]
    static extern bool OpenClipboard(IntPtr h);
    [DllImport("user32.dll")]
    static extern bool CloseClipboard();
    [DllImport("user32.dll")]
    static extern bool EmptyClipboard();
    [DllImport("user32.dll")]
    public static extern bool IsClipboardFormatAvailable(uint f);
    [DllImport("user32.dll")]
    static extern IntPtr GetClipboardData(uint f);
    [DllImport("user32.dll")]
    static extern IntPtr SetClipboardData(uint f, IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern uint RegisterClipboardFormat(string n);
    [DllImport("kernel32.dll")]
    static extern IntPtr GlobalAlloc(uint f, UIntPtr n);
    [DllImport("kernel32.dll")]
    static extern IntPtr GlobalLock(IntPtr h);
    [DllImport("kernel32.dll")]
    static extern bool GlobalUnlock(IntPtr h);
    [DllImport("kernel32.dll")]
    static extern UIntPtr GlobalSize(IntPtr h);
    static void Open(IntPtr w) {
        for (int i = 0; i < 100; i++) {
            if (OpenClipboard(w)) return;
            Thread.Sleep(20);
        }
        throw new Exception("clipboard stayed busy");
    }
    public static uint F(string n) { return RegisterClipboardFormat(n); }
    public static KeyValuePair<uint, byte[]> Text(string s) {
        return new KeyValuePair<uint, byte[]>(13, Encoding.Unicode.GetBytes(s + "\0"));
    }
    public static KeyValuePair<uint, byte[]> Raw(uint f, byte[] b) { return new KeyValuePair<uint, byte[]>(f, b); }
    public static void Set(IntPtr w, params KeyValuePair<uint, byte[]>[] parts) {
        Open(w);
        try {
            EmptyClipboard();
            foreach (var p in parts) {
                IntPtr h = GlobalAlloc(2, (UIntPtr)(uint)Math.Max(1, p.Value.Length)), a = GlobalLock(h);
                Marshal.Copy(p.Value, 0, a, p.Value.Length);
                GlobalUnlock(h);
                SetClipboardData(p.Key, h);
            }
        } finally {
            CloseClipboard();
        }
    }
    public static byte[] Get(IntPtr w, uint f) {
        Open(w);
        try {
            if (!IsClipboardFormatAvailable(f)) return null;
            IntPtr h = GetClipboardData(f);
            if (h == IntPtr.Zero) return new byte[0];
            var b = new byte[(int)GlobalSize(h).ToUInt32()];
            IntPtr p = GlobalLock(h);
            Marshal.Copy(p, b, 0, b.Length);
            GlobalUnlock(h);
            return b;
        } finally {
            CloseClipboard();
        }
    }
    public static string Str(IntPtr w) {
        var b = Get(w, 13);
        return b == null ? null : Encoding.Unicode.GetString(b).Split('\0')[0];
    }
}

// A stand-in for StashSage and poe.ninja on this computer. Each test says what it should answer.
class Server : IDisposable {
    readonly TcpListener l = new TcpListener(IPAddress.Loopback, 0);
    public Func<string, string, byte[]> Answer;
    public Action<NetworkStream> Raw;
    public readonly List<string> Heads = new List<string>(), Bodies = new List<string>();
    bool stop;
    public string Url {
        get { return "http://127.0.0.1:" + ((IPEndPoint)l.LocalEndpoint).Port; }
    }
    public Server() {
        l.Start();
        new Thread(() => {
            while (!stop) {
                try {
                    var c = l.AcceptTcpClient();
                    new Thread(() => {
                        try {
                            One(c);
                        } catch {
                        } finally {
                            c.Close();
                        }
                    }) { IsBackground = true }
                        .Start();
                } catch {}
            }
        }) { IsBackground = true }
            .Start();
    }
    void One(TcpClient c) {
        var s = c.GetStream();
        var head = new StringBuilder();
        int b;
        while (!head.ToString().EndsWith("\r\n\r\n") && (b = s.ReadByte()) >= 0) head.Append((char)b);
        string h = head.ToString();
        int len = 0;
        foreach (var x in h.Split('\n'))
            if (x.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) len = int.Parse(x.Substring(15).Trim());
        var body = new byte[len];
        int n = 0;
        while (n < len) {
            int k = s.Read(body, n, len - n);
            if (k <= 0) break;
            n += k;
        }
        string t = Encoding.UTF8.GetString(body);
        lock (Heads) {
            Heads.Add(h);
            Bodies.Add(t);
        }
        if (Raw != null) {
            Raw(s);
            return;
        }
        var a = Answer(h.Split('\r')[0], t);
        s.Write(a, 0, a.Length);
        s.Flush();
    }
    public static byte[] Http(int code, string body, string extra = "") { return Http(code, Encoding.UTF8.GetBytes(body), extra); }
    public static byte[] Http(int code, byte[] body, string extra = "") {
        return Encoding.ASCII
            .GetBytes("HTTP/1.1 " + code + " X\r\n" + extra + "Content-Type: application/json\r\nContent-Length: " + body.Length +
                "\r\nConnection: close\r\n\r\n")
            .Concat(body)
            .ToArray();
    }
    public void Dispose() {
        stop = true;
        l.Stop();
    }
}

static class Run {
    static int good, bad;
    static string area = "";
    static readonly CultureInfo IC = CultureInfo.InvariantCulture;
    static void Area(string s) {
        area = s;
        Console.WriteLine("\n" + s);
    }
    static void Is(bool ok, string what) {
        if (ok)
            good++;
        else
            bad++;
        Console.WriteLine((ok ? "  ok    " : "  FAIL  ") + what);
    }
    static void Try(string what, Action a) {
        try {
            a();
        } catch (Exception e) {
            Is(false, what + " threw " + e.GetType().Name + ": " + e.Message);
        }
    }
    const string FakeKey = "synthetic-key-0123456789-not-real", Secret = "Synthetic-Passw0rd-not-real";
    static string tmp;
    static string Item(string name) { return File.ReadAllText(Path.Combine(Path.Combine("tests", "items"), name + ".txt")); }

    [STAThread]
    static int Main(string[] a) {
        if (a.Length > 0 && a[0] == "--sleep") {
            Thread.Sleep(30000);
            return 0;
        }
        AppDomain.CurrentDomain.SetData("REGEX_DEFAULT_MATCH_TIMEOUT", TimeSpan.FromSeconds(2));
        Program.LoadIds();
        tmp = Path.Combine(Path.GetTempPath(), "sellcheck-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmp);
        Startup.Folder = Path.Combine(tmp, "startup"); // never the real Startup folder
        Directory.CreateDirectory(Startup.Folder);
        if (a.Length > 0 && a[0] == "--app") {
            WholeApp();
            return bad;
        }
        if (a.Length > 2 && a[0] == "--dump") {
            Dump(a[1], a[2]);
            return 0;
        }
        foreach (var f in Directory.GetFiles(Path.Combine("tests", "prices"))) File.SetLastWriteTime(f, DateTime.Now);
        if (a.Length > 0 && a[0] == "--decisions") { // no clipboard and no key presses, so it's safe while the game is open
            Try("decisions", Decisions);
            Console.WriteLine(bad + " failed");
            return bad;
        }
        if (a.Length > 0 && a[0] == "--golden") {
            Golden(true);
            return 0;
        }
        try {
            Try("pricing", Pricing);
            Try("decisions", Decisions);
            Try("clipboard", Clipboard2);
            Try("malformed", Malformed);
            Try("credentials", Keys2);
            Try("network", Network);
            Try("files", Files2);
            Try("install", Install);
            Try("input", Input);
            Try("links", Links2);
            Try("compare", Compare2);
            Try("flasks, charms and jewels", Vials);
            Try("start with Windows", StartWithWindows);
            Try("card text size", TextSize);
            Try("windows", Windows);
            Try("speed", Speed);
            Try("app", WholeApp);
        } finally {
            try {
                Directory.Delete(tmp, true);
            } catch {}
        }
        Console.WriteLine("\n" + good + " passed, " + bad + " failed, on " + Environment.OSVersion + ", .NET " + Environment.Version);
        return bad == 0 ? 0 : 1;
    }

    // 1 and 14. golden.tsv holds saved answers, last reviewed for 2.0.3. It catches accidental changes. It does not show that a price is right.
    // Each sample is priced with two sets of estimates: one pair close together, one far apart.
    static string One(string f, PriceBook pb) {
        string text = File.ReadAllText(f);
        var it = SellCheck.Item.Parse(text);
        if (it == null) return "not an item";
        bool rare = it.Rarity == "Rare" && !it.Unid && Sage.Can(it.Class);
        var all = new List<string>();
        foreach (var b in rare ? new[] { 300.0, 90 } : new[] { 0.0 }) {
            it = SellCheck.Item.Parse(text);
            var r = Brain.Check(it, pb, "Test League");
            if (rare) Sage.Apply(r, new Estimate { A = 400, B = b, DivEx = 240, ChaosEx = 11, Count = 3, Cur = 'd' }, it, pb);
            Brain.Decide(r, it, pb, 10);
            all.Add(string.Join(" | ",
                new[] { r.Verdict, r.Price, r.Act, r.Big, r.Why, r.Craft,
                    string.Join(" / ", r.Lines.Select(l => l.Kind + l.Text).ToArray()), r.Url }));
        }
        return string.Join(" || ", all.ToArray()).Replace('\n', ' ').Replace('\t', ' ');
    }
    static void Golden(bool write) {
        var pb = new PriceBook(Path.Combine("tests", "prices"));
        pb.Load("Test League");
        var now = Directory.GetFiles(Path.Combine("tests", "items"), "*.txt")
                      .OrderBy(f => f, StringComparer.Ordinal)
                      .Select(f => Path.GetFileName(f) + "\t" + One(f, pb))
                      .ToArray();
        string g = Path.Combine("tests", "golden.tsv");
        if (write) {
            File.WriteAllText(g, string.Join("\n", now) + "\n", new UTF8Encoding(false));
            Console.WriteLine(now.Length + " answers saved");
            return;
        }
        var was = File.ReadAllText(g).Replace("\r", "").Trim().Split('\n');
        int same = 0;
        for (int i = 0; i < Math.Min(was.Length, now.Length); i++)
            if (Uri.UnescapeDataString(was[i]) == Uri.UnescapeDataString(now[i]))
                same++; // Windows leaves ( ) in links, Wine writes %28 %29
            else
                Console.WriteLine("    was " + was[i] + "\n    now " + now[i]);
        Is(same == was.Length && was.Length == now.Length,
            same + " of " + was.Length + " items get the saved answers, prices and trade links");
        Is(!pb.Empty && pb.DivEx > 0, "prices load from saved lists");
    }
    static void Pricing() {
        Area("1, 14  Price checking");
        Golden(false);
    }

    // What the card tells you to do. Breaking an item can't be undone, so that needs a real price.
    static Result Decide(string text, Estimate e, PriceBook pb, string noPrice = "", double min = 10) {
        var it = SellCheck.Item.Parse(text);
        var r = Brain.Check(it, pb, "Test League");
        r.NoPrice = noPrice;
        if (e != null) Sage.Apply(r, e, it, pb);
        Brain.Decide(r, it, pb, min);
        return r;
    }
    static void Decisions() {
        Area("What to do");
        var pb = new PriceBook(Path.Combine("tests", "prices"));
        pb.Load("Test League");
        var none = new PriceBook(Path.Combine(tmp, "noprices"));
        none.Load("Test League");
        string good = Item("B_boots_MS");
        Func<double, double, Estimate> est = (x, y) => new Estimate { A = x, B = y, DivEx = 291, ChaosEx = 12.3, Count = 3, Cur = 'd' };
        string weak =
            "Item Class: Boots\nRarity: Rare\nDread Trail\nDunerunner Sandals\n--------\nQuality: +20%\nEvasion Rating: 100\n--------\nItem Level: 80\n--------\n{ Prefix Modifier \"A\" (Tier: 5) }\n+40(30-49) to maximum Life";
        Func<Result, bool> scrap = r => r.Act == "Disenchant" || r.Act == "Salvage" || r.Act == "Vendor";
        var a = Decide(weak, new Estimate { Error = "Couldn't reach StashSage (Timeout)." }, pb);
        Is(a.Act == "Check" && a.Why.Contains("Couldn't reach StashSage"), "StashSage didn't answer: says Check and why, never scrap");
        a = Decide(weak, null, pb, "Needs a StashSage key for a price");
        Is(a.Act == "Check" && a.Why.Contains("key"), "no StashSage key: says Check and why");
        Is(Decide(weak, null, pb).Act == "Check", "no price for any other reason: says Check");
        a = Decide(good, est(600, 620), none);
        Is(a.Act == "Sell" && a.Big == "2 divine", "2 divine boots while the currency prices are missing: says Sell");
        a = Decide(good, est(600, 620), pb);
        Is(a.Act == "Sell" && a.Big == "2 divine", "and the same with them");
        a = Decide(weak, est(5, 120), pb);
        Is(a.Act == "Check" && a.Big == "5 to 120 exalted" && a.Why != "",
            "estimates of 5 and 120 exalted: says Check and shows both (" + a.Big + ", " + a.Why + ")");
        Is(scrap(Decide(weak, est(5, 8), pb)), "estimates of 5 and 8 exalted, both under the minimum: scrap");
        Is(scrap(Decide(weak, est(4, 4), pb)) && scrap(Decide(weak, est(0.3, 0.4), pb)), "a real low price: scrap");
        int rares = 0, bad2 = 0;
        foreach (var f in Directory.GetFiles(Path.Combine("tests", "items"), "*.txt")) {
            var it = SellCheck.Item.Parse(File.ReadAllText(f));
            if (it == null || it.Rarity != "Rare" || it.Class == "Waystones") continue;
            rares++;
            foreach (var p in new[] { pb, none })
                if (scrap(Decide(File.ReadAllText(f), null, p))) bad2++;
        }
        Is(bad2 == 0, "none of the " + rares + " sample rares is scrapped without a price");
        Func<int, Estimate> near = n => {
            var e = est(100, 100);
            for (int i = 0; i < n; i++) e.Each.Add(new KeyValuePair<char, double>('e', 100));
            return e;
        };
        Is(Decide(good, near(2), pb).Sure == "Rough guess", "two similar listings: never more than a rough guess");
        Is(Decide(good, near(3), pb).Sure == "Estimates agree", "three: can say the estimates agree");
        var stale = new PriceBook(Path.Combine("tests", "prices"));
        stale.Load("Test League");
        stale.RatesAt = DateTime.Now.AddHours(-5);
        Is(Decide(good, new Estimate { A = 1000, B = 1000, DivEx = 500, ChaosEx = 12, Count = 3, Cur = 'd' }, stale).Big == "2 divine",
            "rates over 3 hours old: StashSage's are used");
        Doubts(pb, est, scrap);
        Rates();
        Leftovers(pb);
        CutShort();
    }

    // A refused list leaves the old one, and its file, in place.
    static void CutShort() {
        Area("Cut-short price lists");
        var now = DateTime.Now;
        Func<int, bool, double, PriceBook.Part> part = (rows, rated, hours) => new PriceBook.Part {
            L = Enumerable.Range(0, rows).Select(i => new Price()).ToList(), At = now.AddHours(-hours),
            Rates = rated ? new Dictionary<string, double> { { "exalted", 400 } } : null
        };
        Func<PriceBook.Part, PriceBook.Part, bool> taken = (had, fresh) => PriceBook.Refusal(had, fresh, now) == null;
        var full = part(100, true, 2);
        Is(!taken(full, part(3, true, 0)), "a few rows don't replace a full list");
        Is(taken(full, part(97, true, 0)), "a list of about the same size is taken");
        Is(taken(full, part(50, true, 0)) && !taken(full, part(49, true, 0)), "half the rows is taken, fewer is not");
        Is(!taken(full, part(100, false, 0)), "a list that lost its exchange rates is refused");
        Is(taken(part(100, false, 2), part(100, false, 0)), "a list that never had rates doesn't need them");
        Is(taken(part(100, true, 25), part(3, false, 0)), "after 24 hours a list that really shrank is taken");
        Is(!taken(part(100, true, 25), part(0, true, 0)), "an empty list is refused at any age");
        Is(taken(null, part(3, false, 0)), "the first list ever is taken");
    }

    // Every value on the card is poe.ninja's own, at the rates of the list it came from.
    static void Rates() {
        Area("Exact currency values");
        Func<string, string, string, PriceBook> book = (dir, core, unique) => {
            string d = Path.Combine(tmp, dir);
            Directory.CreateDirectory(d);
            File.WriteAllText(Path.Combine(d, "Test_League.Currency.json"),
                "{\"core\":" + core + ",\"items\":[{\"id\":\"e\",\"name\":\"Exalted Orb\"},{\"id\":\"d\",\"name\":\"Divine Orb\"}," +
                    "{\"id\":\"c\",\"name\":\"Chaos Orb\"}],\"lines\":" +
                    (core.Contains("\"divine\"")
                            ? "[{\"id\":\"e\",\"primaryValue\":0.0025},{\"id\":\"d\",\"primaryValue\":1},{\"id\":\"c\",\"primaryValue\":0.05}]}"
                            : "[{\"id\":\"e\",\"primaryValue\":1},{\"id\":\"d\",\"primaryValue\":200},{\"id\":\"c\",\"primaryValue\":20}]}"));
            File.WriteAllText(Path.Combine(d, "Test_League.UniqueWeapons.json"), unique);
            var x = new PriceBook(d);
            x.Load("Test League");
            return x;
        };
        Func<string, double, string> uni = (core, v) => "{" + core + "\"lines\":[{\"name\":\"The Sentry\",\"baseType\":\"Gothic Quarterstaff\",\"primaryValue\":" +
            v.ToString(CultureInfo.InvariantCulture) + ",\"listingCount\":50}]}";
        const string Now = "{\"primary\":\"divine\",\"rates\":{\"exalted\":400,\"chaos\":20}}",
                     Own = "\"core\":{\"primary\":\"divine\",\"rates\":{\"exalted\":300,\"chaos\":15}},";
        string staff = "Item Class: Quarterstaves\nRarity: Unique\nThe Sentry\nGothic Quarterstaff\n--------\nItem Level: 82";
        var two = book("rates", Now, uni(Own, 0.08));
        var p = two.Uniques("The Sentry", "Gothic Quarterstaff")[0];
        Is(two.In(p, "exalted") == 24 && two.Fmt(p) == "1.2 chaos" && two.DivEx == 400,
            "a price is converted with its own list's rates, the rate strip keeps the Currency list's (" + two.In(p, "exalted") + ")");
        var r = Decide(staff, null, two);
        Is(r.Ask.Text == "24 exalted" && r.Lines.Any(l => l.Text == "poe.ninja's value: 1.2 chaos."),
            "a market price is asked in whole orbs, not rounded to 25, and the exact value is shown (" + r.Ask.Text + ")");
        r = Decide(staff, null, book("tiny", Now, uni(Own, 0.0005)), "", 1);
        Is(r.Price == "Under 1 exalted" && r.Ask.Ex < 0.2, "0.15 exalted isn't listed for 1 exalted (" + r.Price + ")");
        r = Decide(staff.Replace("Item Level", "Corrupted\n--------\nItem Level"), null, two);
        Is(r.Doubt != "" || r.Act == "Check", "a corrupted unique priced from clean copies is not acted on");
        var hc = book("hardcore", "{\"primary\":\"exalted\",\"rates\":{}}", uni("\"core\":{\"primary\":\"exalted\",\"rates\":{}},", 100));
        p = hc.Uniques("The Sentry", "Gothic Quarterstaff")[0];
        Is(hc.In(p, "exalted") == 100 && hc.In(p, "divine") == 0.5 && hc.DivEx == 200,
            "a league counted in exalted isn't read as divine (" + hc.In(p, "exalted") + " ex)");
        var real = new PriceBook(Path.Combine("tests", "prices"));
        real.Load("Test League");
        Is(real.In(real.Exchange("Exalted Orb"), "exalted") == 1, "one Exalted Orb is exactly 1 exalted");
        Is(PriceBook.Short(19.73) == "19.7" && PriceBook.Short(1.256) == "1.26" && PriceBook.Short(0.012345) == "0.0123" &&
                PriceBook.Short(12345.6) == "12,346",
            "values are shown with three digits");
        Is(SellCheck.Item.Parse("Item Class: Stackable Currency\nRarity: Currency\nExalted Orb\n--------\nStack Size: 1\u00a0240/20").Stack == 1240,
            "a stack size with any thousands separator is read");
    }

    // The rest of the outside review.
    static void Leftovers(PriceBook pb) {
        Area("Outside review, remaining points");
        const string Head = "Item Class: ";
        var charm = Decide(Head + "Charms\nRarity: Magic\nSturdy Silver Charm of the Practitioner\n--------\nItem Level: 80\n--------\n" +
            "+320 to maximum Life\nGains 0.25 Charges per Second\n20% increased Charges\n15% reduced Charges per use", null, pb);
        Is(charm.Act != "Vendor", "a charm copied without mod headers isn't vendored for having no tiers (" + charm.Act + ")");
        var jewel = SellCheck.Item.Parse(Head + "Jewels\nRarity: Unique\nMegalomaniac\nDiamond\n--------\nItem Level: 82\n--------\nAllocates Void");
        Is(jewel.Mods.Any(m => m.Text == "Allocates Void"), "a plain copy keeps its text-only mods");
        Is(SellCheck.Item.Parse(Head + "Quarterstaves\nRarity: Magic\nRunemastered Gothic Quarterstaff of Skill").Base
                .StartsWith("Runemastered "),
            "a magic Runemastered item keeps the word");
        Is(Decide(Item("FracturedItem"), null, pb).Lines.Any(l => l.Text.Contains("doesn't ask for the fracture")),
            "the card says the search skips the fracture");
        var belt = Decide(Head + "Belts\nRarity: Rare\nA B\nHeavy Belt\n--------\nItem Level: 82\n--------\n" +
            "{ Suffix Modifier \"a\" (Tier: 1) }\n+36 to Strength", null, pb);
        Is(belt.Lines.Any(l => l.Text.StartsWith("Great: ") && l.Text.Contains("strength")), "the best Strength roll on a belt counts as great");
        var r = new Result { Ex = 10.4, Price = "List for about 10 exalted", Ask = new Money(10, "exalted", 10) };
        Brain.Decide(r, SellCheck.Item.Parse(Item("7_junk")), pb, 10.2);
        Is(r.Act == "Sell" || r.Act == "Check", "10.4 exalted isn't under a 10.2 minimum just because it reads 10 (" + r.Act + ")");
    }

    // Writes what the card says for every listed price, so a separate script can check it against poe.ninja's own files.
    static void Dump(string dir, string league) {
        Console.OutputEncoding = new UTF8Encoding(false);
        var pb = new PriceBook(dir);
        pb.Load(league);
        Func<Dictionary<string, object>, string> json = d => new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(d);
        Func<string, IDictionary<string, object>> read = type => {
            string f = Path.Combine(dir, Regex.Replace(league, "[^A-Za-z0-9]", "_") + "." + type + ".json");
            return File.Exists(f) ? (IDictionary<string, object>)Net.Json(File.ReadAllText(f), Net.NinjaMax) : null;
        };
        foreach (var type in PriceBook.ExchangeLists) {
            var o = read(type);
            if (o == null) continue;
            foreach (IDictionary<string, object> i in (object[])o["items"]) {
                string name = (string)i["name"];
                if (pb.Exchange(name) == null) continue;
                foreach (int n in new[] { 1, 2, 3, 7, 10, 19, 20, 40, 137, 1000, 5000, 123456 }) {
                    var it = SellCheck.Item.Parse("Item Class: Stackable Currency\nRarity: Currency\n" + name + "\n--------\nStack Size: " +
                        n.ToString("#,0", IC) + "/20");
                    var r = Brain.Check(it, pb, league);
                    Brain.Decide(r, it, pb, 1);
                    Console.WriteLine(json(new Dictionary<string, object> { { "kind", "exchange" }, { "list", type }, { "name", name },
                        { "stack", n }, { "amount", r.Amount }, { "big", r.Big }, { "table", r.Table } }));
                }
            }
        }
        foreach (var type in PriceBook.ItemLists) {
            var o = read(type);
            if (o == null || type == "PrecursorTablets") continue;
            var seen = new HashSet<string>();
            foreach (IDictionary<string, object> l in (object[])o["lines"]) {
                string name = (string)l["name"], bas = (string)l["baseType"];
                bool cor = l.ContainsKey("corrupted") && Convert.ToBoolean(l["corrupted"]);
                if (!seen.Add(name + "|" + bas + "|" + cor)) continue;
                var it = SellCheck.Item.Parse("Item Class: Rings\nRarity: Unique\n" + name + "\n" + bas + "\n--------\nItem Level: 82" +
                    (cor ? "\n--------\nCorrupted" : ""));
                var r = Brain.Check(it, pb, league);
                Brain.Decide(r, it, pb, 1);
                Console.WriteLine(json(new Dictionary<string, object> { { "kind", "unique" }, { "list", type }, { "name", name }, { "base", bas },
                    { "corrupted", cor }, { "price", r.Price }, { "ask", r.Ask == null ? "" : r.Ask.Text }, { "drop", r.Drop },
                    { "value", r.Lines.Select(x => x.Text).FirstOrDefault(x => x.StartsWith("poe.ninja's value")) ?? "" } }));
            }
        }
    }

    // Found by an outside review of 2.0.2: ways a good item could still be scrapped or priced wrong.
    static void Doubts(PriceBook pb, Func<double, double, Estimate> est, Func<Result, bool> scrap) {
        Area("When in doubt, don't scrap");
        string boots = Item("1_open_suffix"), slow = Item("6_no_speed");
        Is(Decide(boots, est(5, 5), pb).Act == "Check", "strong mods with a low price: Check, not Disenchant");
        Is(Decide(Item("HighDamageRareItem"), est(5, 5), pb, "", 1).Act == "Check", "the same when the scrap is worth more than the price");
        Is(Decide(Item("rare_hidden"), est(4, 5), pb).Act == "Check", "a mod is still hidden: Check");
        Is(Decide(Item("boots67"), est(5, 0), pb).Act == "Check", "only one estimate: Check");
        Is(!scrap(Decide(Item("dq_rareq20"), est(5, 120), pb, "", 5)), "5 and 120 exalted, and scrap worth 9: not scrapped");
        int lost = 0, jumps = 0, n = 0;
        foreach (var f in Directory.GetFiles(Path.Combine("tests", "items"), "*.txt")) {
            string t = File.ReadAllText(f);
            var it = SellCheck.Item.Parse(t);
            if (it == null || it.Rarity != "Rare" || it.Unid || it.Class == "Waystones") continue;
            foreach (double min in new double[] { 1, 10, 25 })
                foreach (double lo in new double[] { 0.5, 3, 9, 20 })
                    foreach (double gap in new[] { 1.1, 1.99, 2.01, 3.9, 4.1, 12, 100 }) {
                        n++;
                        foreach (var x in new[] { est(lo, lo * gap), est(lo * gap, lo) }) {
                            var r = Decide(t, x, pb, "", min);
                            // fine only when the scrap itself is worth more than either estimate
                            double worth = r.Why.StartsWith("Gives ") ? SellCheck.Item.Num(r.Big.Split(' ')[0]) + 0.5 : 0;
                            if (!r.Junk && scrap(r) && lo * gap >= Math.Max(min, worth)) lost++;
                        }
                    }
            var a1 = Decide(t, est(100, 199.9), pb);
            var a2 = Decide(t, est(100, 200.1), pb);
            if (Math.Abs(a1.Ask.Ex - a2.Ask.Ex) > a1.Ask.Ex * 0.15) jumps++;
        }
        Is(lost == 0, "in " + n * 2 + " combinations, nothing is scrapped while an estimate is worth more than that");
        Is(jumps == 0, "a tiny change in an estimate is a tiny change in the price, on every sample rare");
        var w = Decide(boots, est(35, 3593), pb);
        Is(w.Act == "Check" && w.Big == "3 to 290 chaos", "35 and 3,593 exalted: Check, with both ends (" + w.Big + ")");

        // the coin sellers use
        Func<string, double, string> near = (posted, ex) =>
            "{\"price_exalts\":" + ex.ToString(CultureInfo.InvariantCulture) + ",\"price_simple\":\"" + posted + "\"}";
        Func<string[], Result> sell = p => {
            var e = Sage.Parse(
                "{\"currency_conversions\":{\"divine_to_exalt\":200,\"chaos_to_exalt\":11},\"xgb\":{\"predictions\":{\"xgb\":200}},\"knn\":{\"neighbors\":[" +
                    string.Join(",", p.Select(x => near(x, 200)).ToArray()) + "]}}",
                false);
            return Decide(boots, e, pb);
        };
        var same = sell(new[] { "200e", "200e", "200e" });
        var one = sell(new[] { "1d", "200e", "200e" });
        var most = sell(new[] { "1d", "1d", "200e" });
        Is(same.Lo == 200 && same.Hi == 200 && one.Lo == 200 && one.Hi == 200, "one seller using divine doesn't change the price");
        Is(most.Lo == 200 && Math.Abs(most.Hi - pb.DivEx) < 0.01, "listings in divine follow today's rate, the model's estimate doesn't");

        // uniques
        Func<string, string> sentry = b => "Item Class: Quarterstaves\nRarity: Unique\nThe Sentry\n" + b +
            "\n--------\nItem Level: 82\n--------\n{ Unique Modifier }\n50% increased Physical Damage";
        string d = Path.Combine(tmp, "versions");
        Directory.CreateDirectory(d);
        File.Copy(Path.Combine("tests", "prices", "Test_League.Currency.json"), Path.Combine(d, "Test_League.Currency.json"), true);
        Func<string, double, int, string> row = (b, v, fix) => "{\"name\":\"The Sentry\",\"baseType\":\"" + b +
            "\",\"primaryValue\":" + v.ToString(CultureInfo.InvariantCulture) +
            ",\"listingCount\":50,\"explicitModifiers\":[{\"text\":\"#% increased Physical Damage\"" +
            (fix == 0
                    ? ",\"optional\":true},{\"text\":\"a\",\"optional\":true},{\"text\":\"b\",\"optional\":true},{\"text\":\"c\",\"optional\":true"
                    : "") +
            "}]}";
        Func<string, PriceBook> list = rows => {
            File.WriteAllText(Path.Combine(d, "Test_League.UniqueWeapons.json"), "{\"lines\":[" + rows + "]}");
            var x = new PriceBook(d);
            x.Load("Test League");
            return x;
        };
        const string Plain = "Gothic Quarterstaff", Better = "Runemastered Gothic Quarterstaff";
        var both = list(row(Plain, 0.001, 1) + "," + row(Better, 0.5, 1));
        Is(scrap(Decide(sentry(Plain), null, both)) && Decide(sentry(Better), null, both).Act == "Sell",
            "each version of a unique gets its own price");
        Is(Decide(sentry("Superior " + Better), null, both).Act == "Sell", "quality in the name doesn't get in the way");
        var gone = Decide(sentry(Better), null, list(row(Plain, 0.001, 1)));
        Is(gone.Act == "Check" && gone.Ask == null && gone.Lines.Any(l => l.Text.Contains("on " + Plain)),
            "a version without a price: Check, with the other version only for comparison");
        Is(Decide(sentry(Plain), null, list(row(Better, 0.5, 1))).Act == "Check", "and the other way round");
        Is(Decide(sentry(Plain), null, list(row(Plain, 0.001, 0)), "", 1).Act == "Check",
            "copies with different mods: Check, even if the average is junk");

        // tablets
        string white = Item("tab_white"), old = Item("TwoLineOneImplicitItem");
        string td = Path.Combine(tmp, "tablets");
        Directory.CreateDirectory(td);
        File.Copy(Path.Combine("tests", "prices", "Test_League.Currency.json"), Path.Combine(td, "Test_League.Currency.json"), true);
        File.WriteAllText(Path.Combine(td, "Test_League.PrecursorTablets.json"),
            "{\"lines\":[" +
                string.Join(",",
                    new[] { "Normal", "Rare" }
                        .Select(v => "{\"name\":\"Delirium Tablet\",\"baseType\":\"Delirium Tablet\",\"variant\":\"" + v +
                                "\",\"primaryValue\":0.2,\"listingCount\":50}")
                        .ToArray()) +
                "]}");
        var tb = new PriceBook(td);
        tb.Load("Test League");
        Is(Decide(white, null, tb).Act == "Sell", "a full plain tablet: Sell");
        var used = Decide(white.Replace("10 uses", "4 uses"), null, tb);
        Is(used.Act == "Check" && used.Why.Contains("4 uses"), "a tablet with 4 uses left: Check, and says so");
        Is(Decide(old, null, tb).Act == "Check" && Decide(old, est(2, 3), tb).Act == "Check",
            "a rare tablet: Check, never sold or scrapped on an average");

        // reading the mods
        Func<string, string> url = t => Uri.UnescapeDataString(Decide(t, est(100, 120), pb).Url);
        string wand = Item("W_wand");
        Is(url(wand.Replace("+4 to", "+4(4) to")) == url(wand), "+4(4) is read as +4");
        Is(url(boots.Replace("35% inc", "35(35)% inc")) == url(boots), "35(35)% movement speed is read as 35%");
        Func<string, string, string, string> made = (c, b, m) => "Item Class: " + c + "\nRarity: Rare\nA B\n" + b +
            "\n--------\nItem Level: 82\n--------\n{ Suffix Modifier \"a\" (Tier: 1) }\n" + m;
        Is(Decide(made("Gloves", "Fine Bracers", "+2 to Level of all Projectile Skills"), est(100, 120), pb)
                .Lines.Any(l => l.Text.Contains("+2 projectile skill")),
            "projectile levels on gloves aren't called melee");
        Is(!Decide(made("Gloves", "Fine Bracers",
                       "+1 to Level of all Projectile Skills\n{ Suffix Modifier \"b\" (Tier: 1) }\n+1 to Level of all Melee Skills"),
               est(100, 120), pb)
                .Lines.Any(l => l.Text.Contains("+2 ")),
            "levels of different skill types aren't added together");
        Is(Decide(made("Helmets", "Divine Crown", "+40 to Spirit"), est(100, 120), pb)
                .Lines.Any(l => l.Text.Contains("Top tier: +40 to Spirit")),
            "a strong mod this slot has no score for is still shown");
        Is(Decide(made("Jewels", "Emerald", "25% increased Effect of Prefixes"), est(100, 120), pb).Miss == "",
            "a jewel mod the rules can't judge isn't held against it");
        Is(scrap(Decide(Item("cur_div"), null, pb)) == false && !Decide(Item("cur_div"), null, pb).Amount.StartsWith("0 "),
            "currency is never worth 0 because a rate is missing");

        // searches
        string six = made("Boots", "Tasalian Greaves",
            "25% increased Movement Speed" +
                string.Concat(new[] { "+125 to maximum Life", "+100 to maximum Mana", "+43% to Fire Resistance", "+43% to Cold Resistance",
                    "+25% to Chaos Resistance" }
                                  .Select(m => "\n{ Prefix Modifier \"b\" (Tier: 1) }\n" + m)
                                  .ToArray()));
        Is(Regex.IsMatch(url(six), "stat_2250533757\",\"value\":{\"min\":2\\d},\"disabled\":false"),
            "movement speed is always part of the search for boots");
        Is(url(Item("BowThreeAugments")).Contains("\"rune_sockets\":{\"min\":3}"), "an extra socket is part of the search");
        Is(Uri.UnescapeDataString(Decide(Item("sm_d_charm_good"), null, pb).Url).Contains("\"min\":0.21"),
            "0.25 charges per second isn't rounded down to nothing");

        // weak spots of StashSage
        var sh = Decide(made("Targes", "Grand Targe", "+160 to maximum Life"), est(40, 42), pb);
        Is(sh.Act == "Sell" && sh.Sure == "Rough guess" && sh.Why.StartsWith("Rough guess."),
            "types StashSage is weak at say it's a rough guess");
        Is(!Decide(boots, est(40, 42), pb).Why.StartsWith("Rough guess"), "others don't");

        // gear for leveling
        Func<string, string, int, int, string, string[], string> gear = (c, b, need, il, props, mods) => "Item Class: " + c +
            "\nRarity: Rare\nA B\n" + b + "\n--------\n" + props + "Requires: Level " + need + "\n--------\nItem Level: " + il +
            "\n--------\n" + string.Join("\n", mods.Select(m => "{ Prefix Modifier \"a\" (Tier: 4) }\n" + m).ToArray());
        string[] fine = { "20% increased Movement Speed", "+80 to maximum Life", "+30% to Fire Resistance", "+28% to Cold Resistance" };
        var lev = Decide(gear("Boots", "Rough Greaves", 30, 81, "", fine), est(3, 4), pb, "", 25);
        Is(lev.Act == "Check" && lev.Why == "Strong for level 30" && lev.Big == "",
            "strong level 30 boots with a high item level: Check, not scrap (" + lev.Act + ")");
        Is(Uri.UnescapeDataString(lev.Url).Contains("\"req_filters\":{\"filters\":{\"lvl\":{\"max\":33}}}"),
            "their listings only show gear up to level 33");
        Is(lev.Lines[0].Text.Contains("20% movement speed") && lev.Lines[1].Text.Contains("about 3 exalted") &&
                lev.Lines.Any(l => l.Text.StartsWith("For the end game: only 20%")),
            "the card says what's good for the level, what StashSage says, and what's missing for the end game");
        Is(Decide(gear("Boots", "Rough Greaves", 30, 81, "", fine), null, pb, "none").Why == "Strong for level 30",
            "the same without a StashSage key");
        var end2 = Decide(gear("Boots", "Rough Greaves", 65, 81, "", fine), est(3, 4), pb, "", 25);
        Is(scrap(end2) && !end2.Url.Contains("req_filters"), "the same mods needing level 65: judged as end-game gear");
        Is(scrap(Decide(gear("Boots", "Rough Greaves", 30, 81, "",
                            new[] { "10% increased Movement Speed", "+20 to maximum Life", "+12% to Fire Resistance" }),
               est(3, 4), pb, "", 25)),
            "weak level 30 boots: still scrap");
        Is(scrap(Decide(gear("Boots", "Rough Greaves", 30, 81, "", fine.Skip(1).ToArray()), est(3, 4), pb, "", 25)),
            "level 30 boots without movement speed: still scrap");
        Func<int, string> bow = top => gear("Bows", "Shortbow", 30, 81,
            "Physical Damage: 40-" + top + "\nAttacks per Second: 1.4\n--------\n", new[] { "80% increased Physical Damage" });
        Is(Decide(bow(90), est(3, 4), pb, "", 25).Why == "Strong for level 30" && scrap(Decide(bow(42), est(3, 4), pb, "", 25)),
            "a level 30 bow needs strong damage for its level");
        Is(Decide(Item("NewExplicitTypeDefinitions"), est(100, 120), pb).Act == "Sell",
            "good end-game gear that needs level 60 keeps its price");

        string ring = gear("Rings", "Ruby Ring", 45, 81, "",
            new[] { "+100 to maximum Life", "+40% to Lightning Resistance", "+40% to Cold Resistance", "+20% to Fire Resistance",
                "+130 to maximum Mana" });
        Is(Decide(ring, est(100, 120), pb).Act == "Sell", "a ring that only needs level 45 but is good for the end game keeps its price");

        // from a real check: StashSage says 28 and 20 exalted for gloves nobody would buy
        Func<string, string> mitts = extra =>
            "Item Class: Gloves\nRarity: Rare\nTorment Mitts\nOpulent Gloves\n--------\nEnergy Shield: 59 (augmented)\n--------\nRequires: Level 70, 87 Int\n--------\nItem Level: 80\n--------\n" +
            "{ Prefix Modifier \"a\" (Tier: 9) }\n+11 to maximum Energy Shield\n{ Suffix Modifier \"b\" (Tier: 6) }\n+19 to Dexterity\n{ Suffix Modifier \"c\" (Tier: 8) }\n+6% to Fire Resistance\n{ Suffix Modifier \"d\" (Tier: 7) }\n+10% to Cold Resistance" +
            extra;
        var junk = Decide(mitts(""), est(28.4, 20), pb, "", 25);
        Is(junk.Act == "Disenchant" && junk.Why == "Unlikely to sell for 25 exalted",
            "low rolls that StashSage prices at 25 exalted: Disenchant (" + junk.Act + ", " + junk.Why + ")");
        Is(junk.Reason(x => true) == "Low rolls, nothing buyers want", "and it says why");
        Func<double[], Result> listed = l => {
            var e = est(2100, 10);
            foreach (var v in l) e.Each.Add(new KeyValuePair<char, double>('e', v));
            return Decide(mitts(""), e, pb, "", 25);
        };
        Is(scrap(listed(new double[] { 20, 1, 10 })), "a high model guess, but every similar listing is cheap: scrap");
        Is(listed(new double[] { 20, 1, 500 }).Act == "Check", "one expensive listing: Check");
        Is(listed(new double[] { 20, 1 }).Act == "Check", "only two listings: Check");
        Is(Decide(mitts(""), est(5, 120), pb, "", 25).Act == "Check", "and one far above it is enough");
        Is(Decide(mitts(""), est(284, 200), pb, "", 25).Act == "Check", "the same with a price far above the minimum: Check");
        Is(Decide(mitts(""), null, pb, "none", 25).Act == "Check", "the same without a price: Check");
        foreach (var good in new[] { "+110 to maximum Life", "+2 to Level of all Melee Skills", "Some Mod Nobody Has Seen Before 5" })
            Is(!Decide(mitts("\n{ Prefix Modifier \"e\" (Tier: 3) }\n" + good), est(28.4, 20), pb, "", 25).Junk,
                "with \"" + good + "\" it isn't called worthless");

        // the short reason on the small card
        Func<string, string> why = t => Decide(t, est(100, 120), pb).Reason(x => x.Length <= 36);
        Is(why(boots) == "T1 speed, T1 life, good res", "the reason for good boots: " + why(boots));
        Is(why(slow) == "T1 life, but no movement speed", "what's good and what's missing: " + why(slow));
        Is(why(Item("BowThreeAugments")).StartsWith("Great DPS"), "a strong bow: " + why(Item("BowThreeAugments")));
        Is(why(Item("RareItem")) == "Low DPS", "a weak bow: " + why(Item("RareItem")));
        Is(lev.Reason(x => true) == "Good speed, res, life", "leveling gear: " + lev.Reason(x => true));
        var twice = new Result { Why = "Missing good movement speed", Bad = "no movement speed" };
        twice.Good.Add("T1 life");
        Is(twice.Reason(x => true) == "T1 life", "what's missing isn't said twice");
        int tooLong = Directory.GetFiles(Path.Combine("tests", "items"), "*.txt").Count(f => {
            var i = SellCheck.Item.Parse(File.ReadAllText(f));
            return i != null && Brain.Check(i, pb, "x").Reason(x => x.Length <= 36).Length > 36;
        });
        Is(tooLong == 0, "every sample's reason fits on one line");

        // what the card says
        Func<Result, string> said = r => r.Why + " " + string.Join(" ", r.Lines.Select(l => l.Text).ToArray());
        var both2 = Decide(slow, est(9, 30), pb, "", 25);
        Is(both2.Big == "9 to 30 exalted" && !said(both2).Contains("this price") && both2.Lines[0].Text.Contains("Only one is high enough"),
            "a card with two ends never talks about one price, and gives the reason first");
        Is(!said(Decide(boots, est(18, 26), pb, "", 25)).Contains("Middle of"),
            "the same when they're close but on both sides of the minimum");
        Is(said(Decide(boots, est(35, 3593), pb)).Contains("too far apart"), "far apart says so");
        Is(Decide(sentry(Plain), null, list(row(Plain, 0.001, 0)), "", 1).Big.StartsWith("avg. "), "an average is marked as one");
        int ranges = 0, asks = 0;
        for (int v = 1; v < 3000; v++)
            foreach (var c in new[] { "exalted", "chaos", "divine" }) {
                string drop = Coins.Drop(v + " " + c, pb.DivEx, pb.ChaosEx);
                if (drop.Contains("-")) ranges++;
                if (drop.EndsWith(c) && SellCheck.Item.Num(drop.Split(' ')[0]) >= v) asks++;
            }
        Is(ranges == 0 && asks == 0, "the second price is always one number, below the first");
    }

    // The real program in front of a stand-in game window: many checks in a row, a slow game, and a key another program holds.
    [DllImport("user32.dll")]
    static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")]
    static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")]
    static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr w, out uint pid);
    static bool Until(int ms, Func<bool> ok) {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < ms) {
            Application.DoEvents();
            if (ok()) return true;
            Thread.Sleep(5);
        }
        return ok();
    }
    static void WholeApp() {
        Area("The whole app, with a stand-in game");
        string fake = Path.Combine("tests", "PathOfExileFake.exe"), dir = Path.Combine(tmp, "app2"), prices = Path.Combine(dir, "prices");
        if (!File.Exists(fake)) {
            Console.WriteLine("  skip  tests/PathOfExileFake.exe is missing");
            return;
        }
        Directory.CreateDirectory(prices);
        foreach (var t in PriceBook.ExchangeLists.Concat(PriceBook.ItemLists))
            File.WriteAllText(Path.Combine(prices, "Test_League." + t + ".json"), "{}");
        foreach (var f in Directory.GetFiles(Path.Combine("tests", "prices"))) {
            string to = Path.Combine(prices, Path.GetFileName(f));
            File.Copy(f, to, true);
            File.SetLastWriteTime(to, DateTime.Now);
        } // fresh, so nothing is downloaded
        File.WriteAllLines(Path.Combine(dir, "settings.txt"), new[] { "trigger=Key:F5", "league=Test League", "stashsage=", "min=10" });
        string[] files = { "uni_runemastered", "cur_regal", "B_boots_MS" }, names = { "Nightfall", "Regal Orb", "Dread Trail" };
        using (var game = Process.Start(new ProcessStartInfo(Path.GetFullPath(fake),
                   string.Join(" ",
                       files.Select(f => "\"" + Path.GetFullPath(Path.Combine(Path.Combine("tests", "items"), f + ".txt")) + "\"")
                           .ToArray())) { UseShellExecute = false, WorkingDirectory = tmp })) using (var me = new Form()) {
            App app = null;
            try {
                Until(20000, () => {
                    game.Refresh();
                    return game.MainWindowHandle != IntPtr.Zero;
                });
                IntPtr win = game.MainWindowHandle, mine = me.Handle;
                bool taken = RegisterHotKey(mine, 9, 0, 0x74);
                app = new App(dir, "");
                Until(15000, () => {
                    SetForegroundWindow(win);
                    return Native.GameInFront();
                });
                if (!Native.GameInFront()) {
                    Is(false, "the stand-in game could be brought to the front");
                    return;
                }
                Until(1500, () => false);
                Is(taken && !app.HotkeyOn, "a key held by another program isn't taken over");
                UnregisterHotKey(mine, 9);
                Is(Until(3000, () => app.HotkeyOn), "and it starts working as soon as that program lets go");
                Action press = () => SendMessage(app.Handle, 0x312, IntPtr.Zero, IntPtr.Zero);
                Func<string, bool> card = n => app.Card.Open && app.Card.Now != null && app.Card.Now.Title == n;
                Func<string, bool> back = t => {
                    Until(3000, () => app.Idle);
                    return Clip.Str(mine) == t;
                }; /* looks once, after the app is done, so the test itself never holds the clipboard while the game needs it */
                int missed = 0, lost = 0;
                var times = new List<double>();
                for (int i = 0; i < 100; i++) {
                    int k = i % 3;
                    SendMessage(win, 0x8001, (IntPtr)k, IntPtr.Zero);
                    Clip.Set(mine, Clip.Text("my text " + i));
                    app.Card.Dismiss();
                    var sw = Stopwatch.StartNew();
                    press();
                    if (Until(2000, () => card(names[k])))
                        times.Add(sw.Elapsed.TotalMilliseconds);
                    else
                        missed++;
                    if (!back("my text " + i)) lost++;
                    if (missed > 5) break;
                }
                times.Sort();
                Is(missed == 0 && lost == 0,
                    "100 checks in a row: " + missed + " missed, clipboard lost " + lost + " times, typical " +
                        (times.Count > 0 ? times[times.Count / 2].ToString("0") : "?") + " ms");
                SendMessage(win, 0x8001, IntPtr.Zero, IntPtr.Zero);
                SendMessage(win, 0x8002, (IntPtr)1500, IntPtr.Zero);
                Clip.Set(mine, Clip.Text("slow test"));
                app.Card.Dismiss();
                press();
                Is(Until(1200, () => app.Card.Open && app.Card.Now.Verdict == "NO ITEM FOUND"), "a slow game: says so after 0.7 seconds");
                Is(Until(2500, () => card("Nightfall")), "and still shows the item when it answers after 1.5 seconds");
                Is(back("slow test"), "and gives the clipboard back");
                SendMessage(win, 0x8002, (IntPtr)1500, IntPtr.Zero);
                app.Card.Dismiss();
                press();
                Until(900, () => false);
                Clip.Set(mine, Clip.Text("copied meanwhile"));
                Until(300, () => false);
                Is(Clip.Str(mine) == "copied meanwhile", "something you copy while it waits is left alone");
                Until(3500, () => false);
                SendMessage(win, 0x8002, (IntPtr)6000, IntPtr.Zero);
                Clip.Set(mine, Clip.Text("very slow"));
                app.Card.Dismiss();
                press();
                Until(3600, () => false);
                Is(!app.Waiting && Clip.Str(mine) == "very slow", "it stops waiting after 3 seconds");
                SendMessage(win, 0x8002, IntPtr.Zero, IntPtr.Zero);
                Until(3000, () => false);
                app.Card.Dismiss();
                press();
                Is(Until(2000, () => card("Nightfall")), "and the next check works as usual");
                Is(app.CompareKeyOn, "Ctrl and the button is taken over too");
                SendMessage(win, 0x8001, (IntPtr)2, IntPtr.Zero);
                Clip.Set(mine, Clip.Text("compare test"));
                app.Card.Dismiss();
                Action ctrlPress = () => {
                    keybd_event(0x11, 0, 0, UIntPtr.Zero);
                    Until(100, () => false);
                    SendMessage(app.Handle, 0x312, (IntPtr)2, IntPtr.Zero);
                };
                ctrlPress();
                Is(Until(2000, () => card("Dread Trail") && app.Card.Now.Act == "Saved"), "holding Ctrl saves the first boots as worn");
                Is((Native.GetAsyncKeyState(0x11) & 0x8000) != 0, "and Ctrl still counts as held");
                keybd_event(0x11, 0, 2, UIntPtr.Zero);
                Is(back("compare test"), "and gives the clipboard back");
                app.Card.Now.OnLink();
                Is(!File.ReadAllText(Path.Combine(dir, "gear.txt")).Contains("Boots1"), "Undo takes them out again");
                press();
                Is(Until(2000, () => card("Dread Trail") && app.Card.Now.Act != "Saved" && !app.Card.Now.Gear),
                    "a plain press on the same item still checks its price");
                back("");
                // last use of the card: a disposed one can't be drawn, so showing the answer fails
                int failed = 0;
                System.Threading.ThreadExceptionEventHandler caught = (s, e) => failed++;
                Application.ThreadException += caught;
                SendMessage(win, 0x8001, IntPtr.Zero, IntPtr.Zero);
                Clip.Set(mine, Clip.Text("card fails"));
                app.Card.Dispose();
                press();
                Until(2000, () => failed > 0);
                Is(failed > 0 && back("card fails"), "the clipboard comes back even if showing the card fails");
                Application.ThreadException -= caught;
                string flog = Path.Combine(tmp, "fake.log");
                if (missed > 0) {
                    uint pid;
                    GetWindowThreadProcessId(GetForegroundWindow(), out pid);
                    Console.WriteLine("        in front: process " + pid + ", game: " + game.Id +
                        ", me: " + Process.GetCurrentProcess().Id + ". What the game saw: " +
                        (File.Exists(flog) ? string.Join(", ", File.ReadAllLines(flog).Take(40).ToArray()) : "nothing"));
                }
                int grumbles = File.Exists(flog) ? File.ReadAllLines(flog).Count(l => l.Contains("copy failed")) : 0;
                Is(grumbles <= 3, "the game reported " + grumbles + " clipboard clashes in about 105 copies (none lost an item)");
            } finally {
                if (app != null) app.Quit();
                try {
                    game.Kill();
                    game.WaitForExit(3000);
                } catch {}
            }
        }
    }

    // 2, 3 and 4
    static void Clipboard2() {
        Area("2, 3, 4  Clipboard");
        using (var form = new Form()) {
            IntPtr w = form.Handle;
            uint hide = Clip.F("ExcludeClipboardContentFromMonitorProcessing"), hist = Clip.F("CanIncludeInClipboardHistory"),
                 cloud = Clip.F("CanUploadToCloudClipboard"), html = Clip.F("HTML Format"), png = Clip.F("PNG");
            var no = BitConverter.GetBytes(0);
            var yes = BitConverter.GetBytes(1);
            string item = "Item Class: Boots\r\nRarity: Rare";
            // What the program does around one item check.
            Func<Action, ClipKeep.Back> check = between => {
                using (var k = ClipKeep.Take(w)) {
                    Clip.Set(w, Clip.Text(item));
                    uint seq;
                    string t = ClipKeep.Text(out seq);
                    if (between != null) between();
                    return k == null ? ClipKeep.Back.Done : k.Put(w, seq, t);
                }
            };
            Clip.Set(w, Clip.Text("my notes"), Clip.Raw(html, Encoding.ASCII.GetBytes("<b>my notes</b>")));
            Is(check(null) == ClipKeep.Back.Done && Clip.Str(w) == "my notes" && Clip.Get(w, html) != null,
                "ordinary text and its formatting come back");
            Is(Clip.Get(w, hide) == null && Clip.Get(w, hist) == null && Clip.Get(w, cloud) == null,
                "ordinary text gets no privacy markers it didn't have");
            Clip.Set(w, Clip.Text(Secret), Clip.Raw(hide, no), Clip.Raw(hist, no), Clip.Raw(cloud, no));
            using (var k = ClipKeep.Take(w)) Is(k.Protected, "a password manager's copy is recognised as protected");
            check(null);
            Is(Clip.Str(w) == Secret, "the password comes back");
            Is(Clip.Get(w, hide) != null, "ExcludeClipboardContentFromMonitorProcessing comes back");
            Is((Clip.Get(w, hist) ?? yes)[0] == 0, "CanIncludeInClipboardHistory = 0 comes back");
            Is((Clip.Get(w, cloud) ?? yes)[0] == 0, "CanUploadToCloudClipboard = 0 comes back");
            foreach (var one in new[] { hide, hist, cloud }) {
                Clip.Set(w, Clip.Text(Secret), Clip.Raw(one, no));
                check(null);
                check(null);
                Is(Clip.Str(w) == Secret && Clip.Get(w, one) != null && Clip.Get(w, one)[0] == 0,
                    "one marker alone survives two checks in a row");
            }
            Clip.Set(w, Clip.Text("allowed"), Clip.Raw(hist, yes));
            using (var k = ClipKeep.Take(w)) Is(!k.Protected, "a marker that says yes isn't treated as protected");
            Clip.Set(w, Clip.Text(Secret), Clip.Raw(hist, new byte[] { 1 }));
            using (var k = ClipKeep.Take(w)) Is(k.Protected, "a marker that can't be read counts as protected");
            uint n;
            Clip.Set(w, Clip.Text("Item Class: Boots\r\n" + Secret), Clip.Raw(hide, no));
            Is(ClipKeep.Text(out n) == "", "protected text is never read as an item");
            Clip.Set(w, Clip.Text("old"));
            Is(check(() => Clip.Set(w, Clip.Text("newer copy"))) == ClipKeep.Back.Newer && Clip.Str(w) == "newer copy",
                "something copied during the check is never overwritten");
            Clip.Set(w, Clip.Text("old"));
            Is(check(() => Clip.Set(w, Clip.Text(Secret), Clip.Raw(hide, no))) == ClipKeep.Back.Newer && Clip.Str(w) == Secret &&
                    Clip.Get(w, hide) != null,
                "a password copied during the check is left alone, marker included");
            Clip.Set(w, Clip.Text("old"));
            Is(check(() => Clip.Set(w, Clip.Raw(png, new byte[100]))) == ClipKeep.Back.Newer && Clip.Get(w, png) != null,
                "a picture copied during the check is left alone");
            // Another program that copies the slow way (announce first, deliver after) must never be blocked or lose its copy.
            int lost = 0, miss = 0;
            var gate = new AutoResetEvent(false);
            var other = new Thread(() => {
                while (true) {
                    while (!gate.WaitOne(0)) {
                        Application.DoEvents();
                        Thread.Sleep(1);
                    }
                    try {
                        Clipboard.SetText(item);
                    } catch (ExternalException) {
                        Interlocked.Increment(ref lost);
                    }
                }
            }) { IsBackground = true };
            other.SetApartmentState(ApartmentState.STA);
            other.Start();
            for (int i = 0; i < 60; i++) {
                Clip.Set(w, Clip.Text("mine " + i));
                using (var k = ClipKeep.Take(w)) {
                    uint was = Native.GetClipboardSequenceNumber(), seq = 0;
                    string t = null;
                    gate.Set();
                    var sw = Stopwatch.StartNew();
                    while (sw.ElapsedMilliseconds < 2000 && t != item) {
                        if (Native.GetClipboardSequenceNumber() != was) t = ClipKeep.Text(out seq);
                        Application.DoEvents();
                        if (t != item) Thread.Sleep(15);
                    }
                    if (t != item) miss++;
                    Thread.Sleep(60);
                    if (k.Put(w, seq, t) != ClipKeep.Back.Done || Clip.Str(w) != "mine " + i) miss++;
                }
            }
            Is(lost == 0 && miss == 0,
                "60 checks against a program that copies in two steps: " + lost + " of its copies failed, " + miss + " checks missed");
            var shot = new byte[40 + 3840 * 2160 * 4];
            shot[0] = 40;
            shot[shot.Length - 5] = 77;
            Clip.Set(w, Clip.Raw(8, shot));
            check(null);
            var back = Clip.Get(w, 8);
            Is(back != null && back.Length >= shot.Length && back[shot.Length - 5] == 77, "a 4K screenshot (32 MB) comes back whole");
            back = null;
            Clip.Set(w, Clip.Raw(8, new byte[110 << 20]), Clip.Text("caption"));
            using (var k = ClipKeep.Take(w))
                Is(k.TooBig && k.Bytes < 1 << 20, "a 110 MB picture is skipped without being copied, the text with it is kept");
            check(null);
            Is(Clip.Str(w) == "caption", "and the text comes back");
            Clip.Set(w, Clip.Raw(8, new byte[90 << 20]), Clip.Raw(png, new byte[31 << 20]), Clip.Raw(html, new byte[8 << 20]));
            using (var k = ClipKeep.Take(w)) Is(k.Bytes <= ClipKeep.MaxTotal && k.TooBig, "everything together stays under 128 MB");
            shot = null;
            Clip.Set(w, Clip.Text(new string('x', 200000)));
            Is(ClipKeep.Text(out n) == "", "very long text is not read as an item");
            check(null);
            Is((Clip.Str(w) ?? "").Length == 200000, "but it still comes back");
            Clip.Set(w, Clip.Raw(13, new byte[] { 65, 0 })); // no terminator. Fewer than 2 bytes crashes inside SetClipboardData on Windows 10
            Is((ClipKeep.Text(out n) ?? "").Length <= 1, "broken text is handled");
            check(null);
            Clip.Set(w);
            using (var k = ClipKeep.Take(w)) Is(k == null, "an empty clipboard is fine");
            var gone = ClipKeep.Take(w);
            if (gone != null) gone.Dispose();
            Clip.Set(w, Clip.Text("a"));
            gone = ClipKeep.Take(w);
            gone.Dispose();
            gone.Dispose();
            Is(gone.Bytes == 0 && gone.Put(w, 0, "") == ClipKeep.Back.Done, "memory is released, and releasing twice is safe");
            Clip.Set(w, Clip.Text(new string('y', 1000000)));
            long before = Process.GetCurrentProcess().PrivateMemorySize64;
            for (int i = 0; i < 150; i++) check(null);
            GC.Collect();
            GC.WaitForPendingFinalizers();
            long grew = (Process.GetCurrentProcess().PrivateMemorySize64 - before) >> 20;
            Is(grew < 60, "150 checks with 2 MB on the clipboard don't leak (grew " + grew + " MB, would be about 300)");
            Clip.Set(w, Clip.Text("done"));
        }
    }

    // 5
    static void Malformed() {
        Area("5  Malformed items");
        var pb = new PriceBook(Path.Combine("tests", "prices"));
        pb.Load("Test League");
        string head = "Item Class: Boots\nRarity: Rare\nA\nRough Greaves\n--------\n";
        foreach (var t in new[] { null, "", "hello", "Item Class:", "Rarity: Rare", head, head + "Item Level: 99999999999999999999",
                     head + "Item Level: 80\n--------\n{ Prefix Modifier \"A\" (Tier: 99999999999) }\n+1 to maximum Life",
                     "Item Class: Stackable Currency\nRarity: Currency\nChaos Orb\n--------\nStack Size: 999999999999999999/20",
                     "Item Class: Waystones\nRarity: Rare\nX\nWaystone (Tier 99999999999)\n--------\nItem Level: 80",
                     head + "Grants Skill: Level 99999999999 Fireball", head + "Attacks per Second: " + new string('9', 400) })
            try {
                var it = SellCheck.Item.Parse(t);
                if (it != null) Brain.Decide(Brain.Check(it, pb, "Test League"), it, pb, 10);
                good++;
            } catch (Exception e) {
                Is(false, "threw " + e.GetType().Name + " on: " + (t ?? "null").Replace("\n", "\\n"));
            }
        Is(SellCheck.Item.Parse("Item Class: Boots\n" + new string('a', 40000)) == null, "text too long to be an item is refused");
        Is(SellCheck.Item.Parse("Item Class: Boots\n" + string.Join("\n", Enumerable.Repeat("x", 500).ToArray())) == null,
            "too many lines are refused");
        var src = Directory.GetFiles(Path.Combine("tests", "items"), "*.txt").Select(File.ReadAllText).ToArray();
        var rnd = new Random(7);
        int crashes = 0, seen = 0;
        string first = "";
        var sw = Stopwatch.StartNew();
        long worst = 0;
        for (int i = 0; i < 4000; i++) {
            var s = new StringBuilder(src[rnd.Next(src.Length)]);
            for (int k = rnd.Next(1, 12); k > 0 && s.Length > 30; k--) {
                int at = rnd.Next(12, s.Length);
                switch (rnd.Next(5)) {
                    case 0: s.Remove(at, Math.Min(rnd.Next(1, 40), s.Length - at)); break;
                    case 1: s.Insert(at, "0123456789()-%+\n{}~\t\u2014"[rnd.Next(21)]); break;
                    case 2: s.Insert(at, new string('9', rnd.Next(1, 40))); break;
                    case 3: s[at] = (char)rnd.Next(1, 700); break;
                    default: s.Insert(at, new string(" -("[rnd.Next(3)], rnd.Next(1, 300))); break;
                }
            }
            long t0 = sw.ElapsedMilliseconds;
            try {
                var it = SellCheck.Item.Parse(s.ToString());
                if (it != null) {
                    seen++;
                    Brain.Decide(Brain.Check(it, pb, "Test League"), it, pb, 10);
                }
                Sage.Outgoing(s.ToString());
            } catch (Exception e) {
                crashes++;
                if (first == "") first = e.ToString();
            }
            worst = Math.Max(worst, sw.ElapsedMilliseconds - t0);
        }
        Is(crashes == 0,
            "4,000 scrambled items (" + seen + " still read as items), " + crashes + " crashes" + (first == "" ? "" : "\n" + first));
        Is(worst < 1500, "slowest one took " + worst + " ms");
    }

    static string LogText() {
        try {
            return File.ReadAllText(Sage.LogFile);
        } catch {
            return "";
        }
    }
    const string Answer =
        "{\"release\":{\"training_data_as_of\":\"2026-12-22T14:06:02+00:00\"},\"currency_conversions\":{\"divine_to_exalt\":240,\"chaos_to_exalt\":11},\"xgb\":{\"predictions\":{\"xgb\":500}},\"knn\":{\"neighbors\":[{\"price_exalts\":480,\"price_simple\":\"2d\",\"mods\":[]}]}}";
    static Estimate Ask(Server s, string text, string key = FakeKey) {
        Environment.SetEnvironmentVariable("SELLCHECK_TEST_API", s.Url);
        return Sage.Ask(text, "Test League", key, false, "Boots");
    }
    static int turn;
    static string Fresh() {
        return "Item Class: Boots\r\nRarity: Rare\r\nDread Trail\r\nDunerunner Sandals\r\n--------\r\nItem Level: " + (10 + turn++) +
            "\r\n--------\r\n{ Prefix Modifier \"A\" (Tier: 1) }\r\n+100(90-110) to maximum Life";
    }

    // 6
    static void Keys2() {
        Area("6  StashSage key");
        Sage.LogFile = Path.Combine(tmp, "stashsage.log");
        bool ok;
        string locked = Sage.Lock(FakeKey);
        Is(locked != "" && !locked.Contains(FakeKey) && Sage.Unlock(locked) == FakeKey,
            "the key is encrypted and can be read back by this Windows user");
        Is(Sage.Unlock("not base64!") == "" && Sage.Unlock(Convert.ToBase64String(new byte[64])) == "",
            "a damaged stored key gives no key instead of a crash");
        string set = Path.Combine(tmp, "settings.txt");
        var c = new Config(set) { Trigger = "Mouse:1", League = "Test League", Key = FakeKey, Min = 25 };
        Is(c.Save() && !File.ReadAllText(set).Contains(FakeKey) && !File.Exists(set + ".new"), "settings.txt never holds the key itself");
        var d = new Config(set);
        Is(d.Key == FakeKey && d.Trigger == "Mouse:1" && d.League == "Test League" && d.Min == 25, "settings are read back");
        using (var s = new Server()) {
            s.Answer = (l, b) => Server.Http(401, "{\"error\":{\"code\":\"unauthorized\",\"message\":\"" + FakeKey + "\"}}");
            Is(Ask(s, Fresh()).Error.Contains("didn't accept your key"), "a wrong key gets a clear message");
            s.Answer = (l, b) => Server.Http(403, "{\"error\":{\"code\":\"key_expired\"}}");
            Is(Ask(s, Fresh()).Error.Contains("didn't accept your key"), "an expired key gets a clear message");
            s.Answer = (l, b) => Server.Http(500, "{\"error\":{\"code\":\"" + FakeKey + "\"}}");
            var e = Ask(s, Fresh());
            Is(!e.Error.Contains("synthetic") && !e.Code.Contains("synthetic"),
                "a server that echoes the key back can't get it into a message");
            s.Answer = (l, b) => Server.Http(200, FakeKey + " not json");
            e = Ask(s, Fresh());
            Is(e.Error != "" && !e.Error.Contains("synthetic"), "nor through a broken answer");
            string m = Sage.Test(FakeKey, "Test League", out ok);
            Is(!ok && !m.Contains("synthetic"), "nor through the key test");
            int n = s.Heads.Count;
            Is(Ask(s, Fresh(), "").Error != "" && Ask(s, Fresh(), "bad\r\nX-Evil: 1").Error != "" &&
                    Ask(s, Fresh(), new string('k', 600)).Error != "" && s.Heads.Count == n,
                "a missing or malformed key is never sent");
        }
        Is(LogText().Length > 0 && !LogText().Contains("synthetic"), "the log has the requests but not the key");
    }

    // 7, 8 and 9
    static void Network() {
        Area("7, 8, 9  Network");
        var ep = new[] { "http://" + Net.SageHost + "/", "https://" + Net.SageHost + ".evil.example/", "https://evil.example/",
            "https://user@" + Net.SageHost + "/", "https://" + Net.SageHost + ":444/", "https://" + Net.NinjaHost + "/",
            "http://127.0.0.1.evil.example/", "http://localhost/", "file:///c:/x" };
        Is(ep.All(u => {
            try {
                Net.Open(u, Net.SageHost, 1000);
                return false;
            } catch (NetProblem) {
                return true;
            }
        }),
            "only https://" + Net.SageHost + " is accepted for the key");
        Is(Net.Approved(new Uri("https://" + Net.SageHost + "/predict"), Net.SageHost), "and that one works");
        using (var other = new Server { Answer = (l, b) => Server.Http(200, Answer) }) using (var s = new Server()) {
            foreach (int code in new[] { 301, 302, 303, 307, 308 }) {
                s.Answer = (l, b) => Server.Http(code, "", "Location: " + other.Url + "/steal\r\n");
                var e = Ask(s, Fresh());
                Is(e.Error != "" && other.Heads.Count == 0, code + " redirect: not followed, key and item stay put");
            }
            s.Answer = (l, b) => Server.Http(200, Answer);
            var g = Ask(s, Fresh() + "\r\n--------\r\nNote: ~b/o 5 divine my private note");
            Is(g.Error == "" && g.A == 500 && g.B == 480 && g.Cur == 'd', "a normal answer still works");
            Is(s.Bodies.Last().Contains("maximum Life") && !s.Bodies.Last().Contains("private note") && !s.Bodies.Last().Contains("Note:"),
                "the seller's note is not sent");
            Ask(s, Fresh() + "\r\n\r\nDear diary, " + Secret);
            Is(!s.Bodies.Last().Contains("diary") && !s.Bodies.Last().Contains(Secret), "text pasted after an item is not sent");
            string one = Fresh(), clean = Sage.Outgoing(one); // each Fresh() is a different item
            foreach (var tail in new[] { "\n\n- my list\nsecret", "\n\n{\"token\": 1}\nsecret", "\n\n{ \"other\" : 42 }\nsecret",
                         "\n\n{ unrelated }\nsecret", "\n\n--------\nsecret", "\nNote: ~b/o 1 divine\nsecret" }) {
                var sent = Sage.Outgoing(one + tail);
                Is(sent.StartsWith(clean) && !sent.Contains("secret"), "not sent after an item: " + tail.Trim().Split('\n')[0]);
            }
            int n = s.Heads.Count;
            Is(Ask(s, "my bank details " + Secret).Error != "" && Ask(s, "Rarity: Rare\n" + Secret).Error != "" && s.Heads.Count == n,
                "text that isn't an item is not sent at all");
            Is(s.Heads.All(h => !h.Contains("Authorization") && !h.Contains("Cookie")), "no cookies or Windows login are sent");
            foreach (var f in Directory.GetFiles(Path.Combine("tests", "items"), "*.txt")) {
                string t = File.ReadAllText(f);
                var it = SellCheck.Item.Parse(t);
                if (it == null || it.Rarity != "Rare" || it.Class == "" || it.ILvl == 0) continue;
                var x = SellCheck.Item.Parse(Sage.Outgoing(t));
                if (x == null || x.Mods.Count != it.Mods.Count || x.Base != it.Base || x.Props.Count != it.Props.Count) {
                    Is(false, "sending " + Path.GetFileName(f) + " would lose part of the item");
                }
            }
            Is(true, "real items are sent with every modifier and property");
            foreach (var c in new[] { "Targes", "Tower Shields", "Crest Shields", "Shields" }) {
                Ask(s,
                    "Item Class: " + c +
                        "\r\nRarity: Rare\r\nKraken Bulwark\r\nGrand Targe\r\n--------\r\nItem Level: 80\r\n--------\r\n+" +
                        (100 + s.Heads.Count) + " to maximum Life");
                Is(s.Bodies.Last().Contains("Item Class: Shields\\n"), c + " are sent under the name StashSage knows");
            }
            Is(Sage.Outgoing(Fresh().Replace("Item Class: Boots", "Item Class: Bucklers")).StartsWith("Item Class: Bucklers\n"),
                "Bucklers keep their own name");
            foreach (var bad2 in new[] { "", "null", "[]", "{", "<html>", "{\"xgb\":[],\"knn\":5}",
                         "{\"xgb\":{\"predictions\":{\"xgb\":1e400}}}",
                         "{\"xgb\":{\"predictions\":{\"xgb\":-5}},\"knn\":{\"neighbors\":[null,3,{\"price_exalts\":\"NaN\"}]}}",
                         string.Concat(Enumerable.Repeat("[", 5000).ToArray()) }) {
                s.Answer = (l, b) => Server.Http(200, bad2);
                var e = Ask(s, Fresh());
                Is(e.Error != "", "malformed answer handled: " + (bad2.Length > 40 ? bad2.Substring(0, 40) + "..." : bad2));
            }
            s.Raw = x => {
                var h = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 500\r\n\r\n{\"xgb\"");
                x.Write(h, 0, h.Length);
            };
            Is(Ask(s, Fresh()).Error != "", "an answer cut off halfway is handled");
            s.Raw = null;
            Func<byte[], byte[]> zip = b => {
                using (var ms = new MemoryStream()) {
                    using (var z = new GZipStream(ms, CompressionMode.Compress)) z.Write(b, 0, b.Length);
                    return ms.ToArray();
                }
            };
            s.Answer = (l, b) => Server.Http(200, zip(Encoding.UTF8.GetBytes(Answer)), "Content-Encoding: gzip\r\n");
            Is(Ask(s, Fresh()).A == 500, "a compressed answer works");
            var bomb = zip(new byte[200 << 20]);
            long mem = GC.GetTotalMemory(true);
            s.Answer = (l, b) => Server.Http(200, bomb, "Content-Encoding: gzip\r\n");
            var be = Ask(s, Fresh());
            Is(be.Error.Contains("too big"), "a " + (bomb.Length >> 10) + " KB answer that unpacks to 200 MB is stopped at 4 MB");
            Is(GC.GetTotalMemory(true) - mem < 20 << 20, "without filling memory");
            s.Answer = (l, b) => Server.Http(200, new byte[6 << 20]);
            Is(Ask(s, Fresh()).Error.Contains("too big"), "a 6 MB answer is refused");
            s.Answer = (l, b) => Server.Http(500, zip(new byte[50 << 20]), "Content-Encoding: gzip\r\n");
            Is(Ask(s, Fresh()).Error != "", "an oversized error page is handled");
            s.Raw = x => {
                var h = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 100000\r\n\r\n");
                x.Write(h, 0, h.Length);
                for (int i = 0; i < 100; i++) {
                    x.WriteByte(32);
                    x.Flush();
                    Thread.Sleep(100);
                }
            };
            var sw = Stopwatch.StartNew();
            string why = "";
            try {
                var r = Net.Open(s.Url + "/", Net.SageHost, 1500);
                using (var resp = r.GetResponse()) Net.Body(r, resp, 1 << 20, 1500);
            } catch (Exception e) {
                why = Net.Why(e);
            }
            Is(why != "" && sw.ElapsedMilliseconds < 4000,
                "a server that trickles its answer is cut off (" + why + ", " + sw.ElapsedMilliseconds + " ms)");
            s.Raw = x => {
                var h = Encoding.ASCII.GetBytes("HTTP/1.1 500 X\r\nContent-Length: 60000\r\n\r\n");
                x.Write(h, 0, h.Length);
                for (int i = 0; i < 200; i++) {
                    x.WriteByte(32);
                    x.Flush();
                    Thread.Sleep(100);
                }
            };
            sw.Restart();
            Net.Limit = 1500;
            var te = Ask(s, Fresh());
            Net.Limit = 30000;
            Is(te.Error != "" && sw.ElapsedMilliseconds < 7000,
                "an error page that trickles in is cut off too (" + te.Error + " " + sw.ElapsedMilliseconds + " ms with one retry)");
            s.Raw = x => Thread.Sleep(6000);
            sw.Restart();
            why = "";
            try {
                var r = Net.Open(s.Url + "/", Net.SageHost, 1000);
                r.GetResponse();
            } catch (Exception e) {
                why = Net.Why(e);
            }
            Is(why == "Timeout" && sw.ElapsedMilliseconds < 4000, "a silent server times out");
            s.Raw = null;
            s.Answer = (l, b) => l.Contains("/a") ? Server.Http(302, "", "Location: https://evil.example/x\r\n")
                                                  : Server.Http(302, "", "Location: /loop\r\n");
            foreach (var p in new[] { "/a", "/loop" }) {
                why = "";
                try {
                    Net.Public(s.Url + p);
                } catch (Exception e) {
                    why = Net.Why(e);
                }
                Is(why != "", "poe.ninja redirect " + (p == "/a" ? "to another site" : "loop") + " refused (" + why + ")");
            }
        }
        Environment.SetEnvironmentVariable("SELLCHECK_TEST_API", "http://127.0.0.1:1");
        Is(Sage.Ask(Fresh(), "Test League", FakeKey, false, "Boots").Error.StartsWith("Couldn't reach StashSage"),
            "no connection gives a clear message");
        Environment.SetEnvironmentVariable("SELLCHECK_TEST_API", "http://evil.example");
        Is(Sage.Ask(Fresh(), "Test League", FakeKey, false, "Boots").Error.Contains("not allowed"),
            "even a test build only talks to this computer");
        Environment.SetEnvironmentVariable("SELLCHECK_TEST_API", null);
    }

    // 10
    static void Files2() {
        Area("10  Settings, history and log files");
        string set = Path.Combine(tmp, "s.txt"), h = Path.Combine(tmp, "history.tsv");
        var rnd = new Random(3);
        var junk = new byte[5000];
        rnd.NextBytes(junk);
        foreach (var t in new[] { junk, new byte[0],
                     Encoding.UTF8.GetBytes(
                         "trigger=Mouse:9\nleague=" + new string('L', 5000) + "\nstashsage=????\nmin=NaN\n=\n===\nmin=-4\nmin=1e300"),
                     Encoding.UTF8.GetBytes("trigger=Key:C\nmin=Infinity"), new byte[1 << 20] }) {
            File.WriteAllBytes(set, t);
            var c = new Config(set);
            Is(c.Trigger == "" && c.League == "" && c.Key == "" && c.Min == 10, "damaged settings fall back to safe values");
        }
        File.WriteAllText(set, "trigger=Key:F5\r\nleague=Conquerors of Wraeclast\r\nstashsage=" + Sage.Lock(FakeKey) + "\r\nmin=25\r\n");
        var ok = new Config(set);
        Is(ok.Trigger == "Key:F5" && ok.League == "Conquerors of Wraeclast" && ok.Key == FakeKey && ok.Min == 25,
            "settings from version 2.0.0 still work");
        File.WriteAllText(set, "trigger=Mouse:1\r\nleague=Standard\r\nstashsage=\r\n");
        ok = new Config(set);
        ok.Build = "Late - Test";
        ok.Focus = Compare.Focus.Damage;
        ok.Save();
        ok = new Config(set);
        Is(ok.Build == "Late - Test" && ok.Focus == Compare.Focus.Damage, "the chosen build and what matters most are remembered");
        Is(ok.Trigger == "Mouse:1" && ok.Min == 10, "and from older versions");
        string now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", IC),
               row = now +
            "\tkey1\t5\t2\tNightfall\tSell\t10 divine\thttps://www.pathofexile.com/trade2/search/poe2/X?q=1\tUnique\tMarket price\t";
        foreach (var t in new[] { junk, new byte[0], new byte[5 << 20] }) {
            File.WriteAllBytes(h, t);
            History.Load(h);
            Is(History.All.Count == 0, "damaged history loads as empty");
        }
        File.WriteAllText(h,
            "junk\n" + row + "\n" + now +
                "\tk\tNaN\t2\tA\tB\tC\tfile:///c:/windows\n9999-01-01 00:00:00\tk2\t1\t1\ta\tb\tc\td\n2020-01-01 00:00:00\tk3\t1\t1\ta\tb\tc\td\n" +
                now + "\tshort\n");
        History.Load(h);
        Is(History.All.Count == 2 && History.All[0].Name == "Nightfall", "good rows are kept; broken, old and future ones are dropped");
        Is(!Links.Ok(History.All[1].Url), "a bad link in the file can't be opened");
        File.WriteAllText(h, row.Replace("10 divine", new string('1', 101)) + "\n");
        History.Load(h);
        Is(History.All.Count == 0, "a row with a huge price is not loaded");
        var book = History.Book;
        History.Book = null;
        Is(History.Asked(new Seen { Price = "2 divine" }) == -1 && History.Asked(new Seen { Price = "3 chaos" }) == -1 &&
                History.Asked(new Seen { Price = "12 exalted" }) == 12,
            "without exchange rates no rate is made up when sorting");
        History.Book = book;
        File.WriteAllLines(h, Enumerable.Range(0, 900).Select(i => row.Replace("key1", "k" + i)).ToArray());
        History.Load(h);
        for (int i = 0; i < 30; i++)
            History.Add("Item Class: Boots\n" + i, new Result { Title = "A\tB\nC", Rarity = "Rare\t", Sure = "x\ty" });
        History.Flush();
        Is(History.All.Count <= 500 && File.ReadAllLines(h).Length <= 500, "history never holds more than 500 checks");
        Is(File.ReadAllLines(h).All(l => l.Split('\t').Length == 11), "text with tabs can't break the file");
        History.All[0].T = DateTime.Now.AddDays(-20);
        History.Add("Item Class: Boots\nnew", new Result { Title = "N" });
        Is(History.All.All(s => s.T > DateTime.Now.AddDays(-15)),
            "checks older than two weeks are dropped while it runs, not only at the start");
        Sage.LogFile = Path.Combine(tmp, "l.log");
        File.WriteAllBytes(Sage.LogFile, new byte[3 << 20]);
        Sage.Note("first");
        Is(new FileInfo(Sage.LogFile).Length < 1000, "an oversized log is replaced");
        for (int i = 0; i < 260; i++) Sage.Note("line " + i + "\r\nfake line " + new string('z', 2000));
        var log = File.ReadAllLines(Sage.LogFile);
        Is(log.Length <= 200 && log.All(l => l.Length < 360), "the log stays at 200 short lines, and text can't start a new line in it");
        History.Clear();
        Is(File.ReadAllText(h).Trim() == "" && !File.Exists(Sage.LogFile), "Clear all empties the history file and deletes the log");
        Is(Directory.GetFiles(tmp, "*.new").Length == 0, "no temporary files are left behind");
        using (new FileStream(h, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) {
            History.Load(h);
            History.Add("Item Class: X\n", new Result { Title = "T" });
            History.Flush();
        }
        Is(true, "a locked history file doesn't crash the program");
        string msg = Program.Trouble(new Exception(@"C:\Users\someone\" + Secret));
        Is(!msg.Contains(Secret) && !msg.Contains("Users") && !msg.Contains("Claude"), "the error window shows no paths or private text");
    }

    // 11
    static void Install() {
        Area("11  Installing and updating");
        string dir = Path.Combine(tmp, "app"), target = Path.Combine(dir, "PoE2SellCheck.exe"), why,
               self = System.Reflection.Assembly.GetExecutingAssembly().Location;
        var rel = File.Exists("PoE2SellCheck.exe") ? File.ReadAllBytes("PoE2SellCheck.exe") : null;
        var one = Encoding.ASCII.GetBytes("version one");
        var two = Encoding.ASCII.GetBytes("version two");
        Is(Installer.Replace(one, target, 1, out why) && File.ReadAllText(target) == "version one",
            "first install works in a folder that didn't exist");
        File.WriteAllText(Path.Combine(dir, "settings.txt"), "keep me");
        Is(Installer.Replace(two, target, 1, out why) && File.ReadAllText(target) == "version two" &&
                File.ReadAllText(Path.Combine(dir, "settings.txt")) == "keep me",
            "an update replaces the program and keeps settings");
        Is(Directory.GetFiles(dir, "*.new").Length == 0, "no half-written files are left");
        using (new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.Read))
            Is(!Installer.Replace(one, target, 2, out why) && why.Contains("in use"), "a locked old version gives a clear message");
        Is(File.ReadAllText(target) == "version two" && Directory.GetFiles(dir, "*.new").Length == 0, "and is left exactly as it was");
        Is(!Installer.Launch(target, "", one), "a file that isn't the one just written is not started");
        Is(!Installer.Launch(Path.Combine(dir, "missing.exe"), "", null), "a missing file is handled");
        Is(Installer.VersionOf(target) == new Version(0, 0) && Installer.VersionOf(self) == new Version(0, 0),
            "another program in its place isn't mistaken for a newer version");
        if (rel != null) {
            Installer.Replace(rel, target, 1, out why);
            Is(Installer.VersionOf(target) >= new Version(2, 0, 1), "the real program is recognised");
            Installer.Replace(two, target, 1, out why);
            Is(File.ReadAllText(target) == "version two" && Installer.Restore(target) &&
                    Installer.VersionOf(target) >= new Version(2, 0, 1),
                "a bad update can be rolled back to the version before it");
        } else
            Console.WriteLine("  skip  rollback (build PoE2SellCheck.exe first)");
        string cut = Path.Combine(dir, "PoE2SellCheck." + Guid.NewGuid().ToString("N") + ".new");
        File.WriteAllText(cut, "half");
        File.SetLastWriteTime(cut, DateTime.Now.AddHours(-1));
        File.WriteAllText(target + ".new", "x");
        File.WriteAllText(target + ".old", "x");
        Installer.Tidy(target);
        Is(!File.Exists(cut) && !File.Exists(target + ".new") && !File.Exists(target + ".old") && File.Exists(target),
            "leftovers from an interrupted update are cleaned up");
        string away = Path.Combine(tmp, "elsewhere");
        Directory.CreateDirectory(away);
        string twin = Path.Combine(away, "PoE2SellCheck.exe");
        File.Copy(self, twin);
        using (var p = Process.Start(new ProcessStartInfo(twin, "--sleep") { UseShellExecute = false, CreateNoWindow = true })) {
            Thread.Sleep(1500);
            Is(Installer.Same(Installer.PathOf(p.Id), twin), "a program's real location can be read");
            Installer.StopRunning(target);
            Is(!p.HasExited, "another program with the same name is left running");
            Installer.StopRunning(twin);
            Is(p.WaitForExit(5000), "the installed copy is closed for an update");
        }
    }

    // 12 (the buttons themselves are tested against a stand-in game window)
    static void Input() {
        Area("12  Buttons");
        Is(new[] { "Mouse:1", "Mouse:2", "Mouse:M", "Key:F5", "Key:Insert", "Key:NumPad0", "Key:OemMinus", "Key:D5" }.All(Config.TriggerOk),
            "every button Settings can save is accepted");
        Is(!new[] { "", "Mouse:3", "Key:", "Key:C", "Key:ControlKey", "Key:Escape", "Key:65", "Key:F5, Shift", "Key:nope", "x" }.Any(
               Config.TriggerOk),
            "anything else in the file is ignored");
    }

    static void Links2() {
        Area("Links");
        Is(new[] { Links.SageHelp, "https://www.pathofexile.com/trade2/search/poe2/Conquerors%20of%20Wraeclast?q=%7B%22query%22%3A1%7D" }
                .All(Links.Ok),
            "trade links and the StashSage help page open");
        Is(!new[] { null, "", "http://www.pathofexile.com/trade2/search/poe2/X",
            "https://www.pathofexile.com.evil.example/trade2/search/poe2/X",
            "https://evil.example/https://www.pathofexile.com/trade2/search/poe2/", "https://user@www.pathofexile.com/trade2/search/poe2/X",
            "https://www.pathofexile.com@evil.example/trade2/search/poe2/X", "https://www.pathofexile.com:8443/trade2/search/poe2/X",
            "https://www.pathofexile.com/logout", "https://www.pathofexile.com/trade2/search/poe2/../../../logout",
            "file:///c:/windows/system32/calc.exe", "calc.exe", "javascript:alert(1)",
            "https://www.pathofexile.com/trade2/search/poe2/X\" --flag", Links.SageHelp + "x",
            "https://www.pathofexile.com/trade2/search/poe2/" + new string('a', 20000) }
                .Any(Links.Ok),
            "everything else is refused");
    }

    // Comparing gear. The build and the items are made up.
    static string Gear2(string cls, string name, string b, string props, params string[] mods) {
        return "Item Class: " + cls + "\nRarity: Rare\n" + name + "\n" + b + "\n--------\n" + props +
            "\n--------\nItem Level: 82\n--------\n" +
            string.Join("\n", mods.Select(m => m.EndsWith("(rune)") ? m : "{ Prefix Modifier \"x\" (Tier: 2) }\n" + m).ToArray());
    }
    const string Json = "{\"name\":\"Late - Test\\tPoison\",\"inventory_slots\":[" +
        "{\"inventory_id\":\"Weapon1\",\"additional_text\":\"Ritual Dagger\\n1. 155% increased Physical Damage\\n2. Adds 98 to 183 Chaos damage\\n3. +4 to Level of all Melee Skills\"}," +
        "{\"inventory_id\":\"Gloves1\",\"additional_text\":\"<m>{<red>{War Wraps}}\\n1. +140 to maximum Life\\n2. 30% increased Magnitude of Poison you inflict\\n3. +31% to Fire Resistance\\n4. 80% increased Evasion and Energy Shield\"}," +
        "{\"inventory_id\":\"Boots1\",\"additional_text\":\"Stat Priority\\n1. Movement Speed\\n2. Life > resistances\"}," +
        "{\"inventory_id\":\"Belt1\",\"unique_name\":\"Headhunter\"},{\"inventory_id\":\"..\\\\evil\",\"unique_name\":\"x\"},7,null]}";
    static void Compare2() {
        Area("Comparing gear");
        string dir = Path.Combine(tmp, "cmp"), bf = Path.Combine(dir, "a.build"), store = Path.Combine(dir, "builds.txt"), why;
        Directory.CreateDirectory(dir);
        Builds.Load(store);
        File.WriteAllText(bf, Json);
        var got = Builds.Import(new[] { bf }, out why);
        Is(got.Count == 1 && why == "" && got[0].Name == "Late - Test Poison", "a .build file is read, and its name is cleaned");
        Builds.Load(store);
        var b = Builds.Find("Late - Test Poison");
        Is(b != null && b.WantsIn("Weapon1", "wep:chaos") && b.WantsIn("Offhand1", "lvl:melee") && b.WantsIn("Weapon1", "lvl:") &&
                !b.WantsIn("Weapon1", "lvl:minion") && b.WantsIn("Gloves1", "poison") && b.WantsIn("Gloves1", "def:es") &&
                b.WeaponTypes.SetEquals(new[] { "Dagger" }),
            "its stats are kept after a restart");
        Is(b.WantsIn("Boots1", "ms") && b.WantsIn("Boots1", "life") && b.WantsIn("Boots1", "cold"),
            "a guide that only lists stats in words works too");
        Is(b.Uniques("Belt1").Single() == "Headhunter" && b.Asks.All(a => a[0] != "..\\evil"), "unknown slot names are dropped");
        var many = Builds.Read("{\"inventory_slots\":[" + string.Join(",", Enumerable.Repeat("{\"inventory_id\":\"Belt1\",\"unique_name\":\"Headhunter\"}", 1000).ToArray()) + "]}", "many");
        Is(many != null && many.Asks.Count <= 400, "a build can't pile up thousands of uniques");

        string zip = Path.Combine(dir, "b.zip");
        using (var z = new ZipArchive(File.Create(zip), ZipArchiveMode.Create)) {
            Action<string, string> add = (n, t) => { using (var w = new StreamWriter(z.CreateEntry(n).Open())) w.Write(t); };
            add("../../one.build", Json.Replace("Late - Test\\tPoison", "One"));
            add("two.build", Json.Replace("Late - Test\\tPoison", "Two"));
            add("big.build", Json.Replace("Late - Test\\tPoison", "Big") + new string(' ', 3 << 20));
            add("run.exe", Json.Replace("Late - Test\\tPoison", "Exe"));
        }
        int files = Directory.GetFiles(tmp, "*", SearchOption.AllDirectories).Length;
        got = Builds.Import(new[] { zip }, out why);
        Is(got.Select(x => x.Name).SequenceEqual(new[] { "One", "Two" }),
            "a zip gives every build in it, and skips huge ones and other files");
        Is(Directory.GetFiles(tmp, "*", SearchOption.AllDirectories).Length == files, "nothing in a zip is written to disk");
        int had = Builds.All.Count;
        foreach (var t in new[] { "", "{", "[]", "{\"inventory_slots\":3}", "{\"inventory_slots\":[]}", new string('[', 5000),
                     "PK\u0003\u0004 broken",
                     "{\"name\":[1],\"inventory_slots\":[{\"inventory_id\":5},{\"inventory_id\":\"Ring1\",\"additional_text\":{}}]}" })
            foreach (var n in new[] { "bad.build", "bad.zip" }) {
                string f = Path.Combine(dir, n);
                File.WriteAllText(f, t);
                if (Builds.Import(new[] { f }, out why).Count > 0 || why == "") Is(false, "damaged build accepted: " + t);
            }
        Is(Builds.All.Count == had, "damaged build files are refused and change nothing");
        File.WriteAllText(store, "BUILD\nx\ty\nBUILD\tOk\nRing1\tM\t+80 to maximum Life\nNope\tM\tx\nRing1\tZ\tx\n");
        Builds.Load(store);
        Is(Builds.All.Count == 1 && Builds.All[0].Asks.Count == 1, "a damaged list of builds keeps the good lines");

        string old = Gear2("Daggers", "Old Fang", "Ritual Dagger", "Physical Damage: 100-200\nAttacks per Second: 1.50",
                   "100% increased Physical Damage", "+2 to Level of all Melee Skills"),
               off =
                   Gear2("Daggers", "Weak Fang", "Ritual Dagger", "Physical Damage: 50-100\nAttacks per Second: 1.50", "+20 to Dexterity"),
               paw = Gear2("Gloves", "Paw", "War Wraps", "Evasion Rating: 300\nEnergy Shield: 80", "+100 to maximum Life",
                   "+31% to Fire Resistance", "30% increased Magnitude of Poison you inflict");
        string gf = Path.Combine(dir, "gear.txt");
        var g = new Gear(gf);
        g.Set("Weapon1", old);
        g.Set("Offhand1", off);
        g.Set("Gloves1", paw + "\n--------\nNote: ~price 1 divine");
        File.AppendAllText(gf, "junk\nRing1\t!!!\nEvil\tAAAA\n");
        g = new Gear(gf);
        Is(g.Count == 3 && g.At("Gloves1").Name == "Paw" && !g.TextAt("Gloves1").Contains("Note:"),
            "gear is still there after a restart, without price notes, and damaged lines are skipped");
        Func<string, Compare.Focus, Compare.Answer> go = (t, f) => {
            var it = SellCheck.Item.Parse(t);
            return Compare.Best(it, g.SlotsFor(it), g, b, f);
        };
        var a1 =
            go(Gear2("Daggers", "Chaos Fang", "Storm Dagger", "Physical Damage: 60-110\nChaos Damage: 60-120\nAttacks per Second: 1.50",
                   "Adds 60 to 120 Chaos damage", "+3 to Level of all Melee Skills"),
                0);
        Is(a1.Card.Act == "Swap" && a1.Slot == "Offhand1" && a1.Card.Big.StartsWith("+"),
            "a better dagger that isn't the guide's says Swap, and names the weaker of the two");
        a1 = go(Gear2("Daggers", "Bolt Fang", "Ritual Dagger", "Lightning Damage: 10-400\nAttacks per Second: 1.50",
                    "Adds 10 to 400 Lightning Damage"),
            0);
        Is(a1.Card.Act == "Keep", "high DPS of a kind the build can't use says Keep, even on the guide's own base: " + a1.Card.Big);
        a1 = go(Gear2("One Hand Maces", "Bonk", "Wooden Club", "Physical Damage: 500-900\nAttacks per Second: 1.50",
                    "150% increased Physical Damage"),
            0);
        Is(a1.Card.Act == "Keep" && a1.Card.Big == "wrong type", "a mace isn't suggested to a dagger build");
        string grip = Gear2("Gloves", "Grip", "Polished Bracers", "Evasion Rating: 320\nEnergy Shield: 90", "+140 to maximum Life",
            "45% increased Magnitude of Poison you inflict", "+30% to Fire Resistance");
        a1 = go(grip, 0);
        Is(a1.Card.Act == "Swap" && a1.Card.Lines.Any(l => l.Kind == '+' && l.Text == "40 life"),
            "better gloves say Swap, with what's gained");
        a1 = go(grip.Replace("+30% to Fire Resistance", "+20 to maximum Mana").Replace("+140", "+180"), 0);
        Is(a1.Card.Act == "Keep" && a1.Card.Good[0].Contains("31% fire res"), "and Keep if a big resistance would go: " + a1.Card.Good[0]);
        a1 = go(paw.Replace("Paw", "Twin"), 0);
        Is(a1.Card.Act == "Keep" && a1.Card.Lines[0].Text == "They have the same stats.", "an equal item says Keep");
        string trade = paw.Replace("Paw", "Tank").Replace("30% increased Magnitude of Poison you inflict", "+45% to Cold Resistance");
        Is(go(trade, Compare.Focus.Defence).Points > go(trade, Compare.Focus.Damage).Points, "what matters most to you changes the answer");
        var bare = new Gear(Path.Combine(dir, "none.txt"));
        bare.Set("Weapon1",
            Gear2("Daggers", "Runed", "Ritual Dagger", "Physical Damage: 120-240\nAttacks per Second: 1.50",
                "100% increased Physical Damage", "40% increased Physical Damage (rune)"));
        var same = SellCheck.Item.Parse(Gear2(
            "Daggers", "Plain", "Ritual Dagger", "Physical Damage: 100-200\nAttacks per Second: 1.50", "100% increased Physical Damage"));
        a1 = Compare.Best(same, new[] { "Weapon1" }, bare, null, 0);
        Is(a1.Card.Big == "same DPS", "runes on your own weapon don't make a new one look worse: " + a1.Card.Big);
        g.Set("Belt1",
            "Item Class: Belts\nRarity: Unique\nHeadhunter\nHeavy Belt\n--------\nItem Level: 82\n--------\n{ Unique Modifier }\n+50 to maximum Life");
        a1 = go(Gear2("Belts", "Rope", "Heavy Belt", "x: y", "+200 to maximum Life", "+45% to Fire Resistance"), 0);
        Is(a1.Card.Act == "Keep", "a unique the build uses is kept");
        foreach (var f in Directory.GetFiles(Path.Combine("tests", "items"), "*.txt")) {
            string t = File.ReadAllText(f);
            var it = SellCheck.Item.Parse(t);
            if (it == null) continue;
            var sl = g.SlotsFor(it);
            if (sl.Length == 0 || it.Unid) continue;
            var one = new Gear(Path.Combine(dir, "each.txt"));
            foreach (var s in sl) one.Set(s, t);
            var r = Compare.Best(it, sl, one, b, 0);
            if (r.Card.Act == "Swap" || r.Points > 0.01) Is(false, Path.GetFileName(f) + " beats itself");
        }
        Is(true, "no saved item beats itself");
    }

    static string Vial(string cls, string name, string props, params string[] mods) {
        return "Item Class: " + cls + "\nRarity: Magic\n" + name + "\n--------\n" + props +
            "\n--------\nItem Level: 80\n--------\n" + string.Join("", mods.Select(m => "{ Suffix Modifier \"x\" (Tier: 1) }\n" + m + "\n").ToArray());
    }
    static string Flask(string name, int life, int charges, params string[] mods) {
        return Vial("Life Flasks", name, "Recovers " + life + " (augmented) Life over 3 Seconds\nConsumes 10 of " + charges +
            " Charges on use\nCurrently has " + charges + " Charges", mods);
    }
    static string Charm(string name, string lasts, params string[] mods) {
        return Vial("Charms", name, "Lasts " + lasts + " Seconds\nConsumes 20 of 40 Charges on use\nCurrently has 0 Charges", mods);
    }
    static void Vials() {
        Area("Comparing flasks, charms and jewels");
        string dir = Path.Combine(tmp, "vials"), file = Path.Combine(dir, "gear.txt");
        Directory.CreateDirectory(dir);
        var g = new Gear(file);
        Func<string, Item> read = t => SellCheck.Item.Parse(t);
        string life = Flask("Ultimate Life Flask of the Ox", 500, 60, "Gains 0.25 Charges per Second");
        Is(g.SlotsFor(read(life)).Single() == "Flask1" &&
                g.SlotsFor(read(Item("sm_g_flask"))).Single() == "Flask2",
            "life and mana flasks each have their own place");
        g.Set("Flask1", life);
        Is(g.Wearing(read(life), life.Replace("Currently has 60", "Currently has 3")) == "Flask1", "a used flask is still your flask");
        Func<string, Compare.Answer> go = t => {
            var it = read(t);
            return Compare.Best(it, g.SlotsFor(it), g, null, 0);
        };
        var a = go(Flask("Saturated Life Flask", 640, 60, "Gains 0.25 Charges per Second"));
        Is(a.Card.Act == "Swap" && a.Card.Lines.Any(l => l.Text == "640 life recovered (yours 500)"),
            "a flask that is better or equal in everything says Swap");
        Is(go(Flask("Small Life Flask", 300, 60, "Gains 0.25 Charges per Second")).Card.Act == "Keep", "worse in everything says Keep");
        Is(go(Flask("Twin Life Flask", 500, 60, "Gains 0.25 Charges per Second")).Card.Big == "the same", "the same stats say Keep");
        a = go(Flask("Big Life Flask", 640, 30, "Gains 0.25 Charges per Second"));
        Is(a.Card.Act == "Check" && a.Card.Big == "your call" && a.Card.Lines.Any(l => l.Kind == '+') && a.Card.Lines.Any(l => l.Kind == '-'),
            "better here and worse there is left to you, with both listed");
        a = go(Flask("Quick Life Flask", 500, 60, "Gains 0.25 Charges per Second", "20% reduced Charges per use")
                   .Replace("Consumes 10", "Consumes 8"));
        Is(a.Card.Act == "Swap", "fewer charges per use counts as good");
        a = go(Flask("Odd Life Flask", 500, 60, "Gains 0.25 Charges per Second", "20% reduced Something Unknown"));
        Is(a.Card.Act == "Check", "a reduced mod it can't judge is never called better or worse");

        string silver = Charm("Silver Charm of the Ox", "3.00", "Gains 0.15 Charges per Second");
        g.Set(g.SlotsFor(read(silver))[0], silver);
        string thaw = Charm("Thawing Charm of the Ox", "3.00", "Gains 0.15 Charges per Second");
        Is(g.SlotsFor(read(thaw)).Single() == "Charm2", "a charm of another kind gets its own place");
        g.Set("Charm2", thaw);
        a = go(Charm("Lasting Thawing Charm", "4.00", "Gains 0.15 Charges per Second"));
        Is(a.Slot == "Charm2" && a.Card.Act == "Swap" && a.Card.Base.Contains("Thawing"), "a charm is compared with the one of its kind");
        foreach (var k in new[] { "Stone", "Ruby", "Sapphire", "Topaz" })
            g.Set(g.SlotsFor(read(Charm(k + " Charm of the Ox", "3.00")))[0], Charm(k + " Charm of the Ox", "3.00"));
        a = go(Charm("Golden Charm of the Ox", "9.00"));
        Is(a.Slot == "" && a.Card.Act == "Check" && a.Card.Big == "new effect",
            "with every place taken by other kinds, nothing is picked for you: " + a.Card.Big);
        var again = new Gear(file);
        Is(again.Count == 7 && again.At("Charm6") != null, "flasks and charms are still there after a restart");

        Is(g.SlotsFor(read(Item("jewel_rare"))).Single() == "Jewel1", "one jewel is kept to compare with");
        g.Set("Jewel1", Item("jewel_rare"));
        a = go(Item("jewel_good"));
        Is(a.Card.Act == "Check" && a.Card.Lines.Any(l => l.Text.Contains("many sockets")), "different jewel mods are your call: " + a.Card.Big);
        a = go(Item("jewel_rare").Replace("15(5-15)%", "9(5-15)%"));
        Is(a.Card.Act == "Keep", "the same jewel with a lower roll says Keep: " + a.Card.Big);
        a = go(Item("uni_megalomaniac"));
        Is(a.Card.Act == "Check" && a.Card.Good[0] == "can't score a unique's effect", "a unique jewel is never judged");
        using (var card = new Card()) {
            card.ShowResult(a.Card, new Point(100, 100), true);
            string png = Path.Combine(dir, "card.png");
            card.Shot(png);
            Is(new FileInfo(png).Length > 1000, "and its card draws");
        }
    }
    static string Target(string lnk) {
        var t = Type.GetTypeFromProgID("WScript.Shell");
        var s = t.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, Activator.CreateInstance(t),
            new object[] { lnk });
        return (string)s.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.GetProperty, null, s, null);
    }
    static Func<bool> BootBox(double min) {
        return () => {
            using (var f = new SettingsWindow("Mouse:1", "Test League", "", min, SystemIcons.Application, "", 0)) return f.StartWithWindows;
        };
    }
    static void StartWithWindows() {
        Area("Start with Windows");
        string lnk = Path.Combine(Startup.Folder, "PoE2 Sell Check.lnk"), one = Path.GetFullPath(Path.Combine("tests", "Regression.exe")),
               two = Path.GetFullPath(Path.Combine("tests", "PathOfExileFake.exe"));
        var box = BootBox(10);
        Is(!Startup.On && !box(), "it is off until you tick it");
        Is(Startup.Set(true, one) && File.Exists(lnk) && string.Equals(Target(lnk), one, StringComparison.OrdinalIgnoreCase),
            "ticking it puts a shortcut to the program in the Startup folder");
        Is(box(), "and the box shows it");
        Is(Startup.Set(true, two) && string.Equals(Target(lnk), two, StringComparison.OrdinalIgnoreCase),
            "writing it again repairs a shortcut that points somewhere old");
        Is(Startup.Set(false, two) && !File.Exists(lnk) && !box(), "unticking it removes the shortcut");
        Is(Startup.Set(false, two), "and unticking twice is fine");
        string was = Startup.Folder;
        Startup.Folder = Path.Combine(tmp, "no", "such", "folder");
        Is(!Startup.Set(true, one), "a folder that can't be written to is reported");
        Startup.Folder = was;
    }
    static void TextSize() {
        Area("Card text size");
        string f = Path.Combine(tmp, "size.txt");
        var c = new Config(f);
        Is(c.TextSize == 0, "normal unless you choose otherwise");
        c.TextSize = 2;
        c.Save();
        Is(new Config(f).TextSize == 2, "the choice is remembered");
        File.WriteAllText(f, "textsize=99\n");
        Is(new Config(f).TextSize == 0, "a made-up size is ignored");
        using (var w = new SettingsWindow("Mouse:1", "Test League", "", 10, SystemIcons.Application, "", 0, 1))
            Is(w.TextSize == 1, "Settings shows the chosen size");
        var full = typeof(Card).GetField("full", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var inside = typeof(Card).GetMethod("Inside", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var res = new Result { Title = "Dread Trail", Rarity = "Rare", Act = "Sell", Big = "120 exalted", Lines = { new Line('+', "Life") } };
        var area = Screen.FromPoint(new Point(100, 100)).WorkingArea;
        using (var card = new Card()) {
            card.ShowResult(res, new Point(100, 100), true);
            var small = (Rectangle)full.GetValue(card);
            card.TextScale = Config.TextScales[2];
            card.ShowResult(res, new Point(100, 100), true);
            var big = (Rectangle)full.GetValue(card);
            Is(Math.Abs(big.Width - small.Width * 1.3) <= 1 && Math.Abs(big.Height - small.Height * 1.3) <= 1,
                "a larger card grows as a whole, so nothing is cut off: " + small.Size + " to " + big.Size);
            Is(area.Contains(big), "and stays on the screen");
            Is((bool)inside.Invoke(card, new object[] { new Point(big.X + big.Width / 2, big.Bottom - 8) }) &&
                    !(bool)inside.Invoke(card, new object[] { new Point(big.X + big.Width / 2, big.Bottom + 8) }),
                "the mouse is followed at the new size");
        }
    }
    // The card's height with rates made from these two numbers (exalted and chaos for one divine).
    static int RateCard(string exalted, string chaos) {
        string dir = Path.Combine(tmp, "rates" + exalted);
        Directory.CreateDirectory(dir);
        string src = Path.Combine(Path.Combine("tests", "prices"), "Test_League.Currency.json");
        File.WriteAllText(Path.Combine(dir, "Test_League.Currency.json"),
            File.ReadAllText(src).Replace("291.3", exalted).Replace("23.73", chaos));
        var pb = new PriceBook(dir);
        pb.Load("Test League");
        var full = typeof(Card).GetField("full", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        using (var card = new Card { Book = () => pb }) {
            card.ShowResult(new Result { Title = "Chaos Orb", Rarity = "Currency" }, new Point(100, 100), true);
            return ((Rectangle)full.GetValue(card)).Height;
        }
    }
    static void Windows() {
        Area("Windows");
        Is(RateCard("999999999999", "1234567") > RateCard("291.3", "23.73"),
            "exchange rates too long to sit side by side go on two lines");
        History.FilePath = "";
        History.All.Clear();
        History.All.Add(new Seen { T = DateTime.Now, Key = "a", Name = "Thing", Verdict = "Sell", Price = "1 exalted" });
        using (var w = new RecentWindow(SystemIcons.Application) { ShowInTaskbar = false }) {
            w.Show();
            Until(1500, () => w.TitlesPainted);
            Is(w.TitlesPainted, "the list's title row is painted dark, not left Windows white");
            var list = w.Controls.OfType<ListView>().Single();
            list.Items[0].Selected = true;
            SendMessage(list.Handle, 0x100, (IntPtr)(int)Keys.Delete, IntPtr.Zero);
            Is(History.All.Count == 0, "Delete removes the chosen check");
        }
    }

    // 13
    static void Speed() {
        Area("13  Speed");
        Func<int, Action, double> ms = (n, a) => {
            var t = new List<double>();
            for (int i = 0; i < n; i++) {
                var sw = Stopwatch.StartNew();
                a();
                t.Add(sw.Elapsed.TotalMilliseconds);
            }
            t.Sort();
            return t[t.Count / 2];
        };
        var pb = new PriceBook(Path.Combine("tests", "prices"));
        pb.Load("Test League");
        string item = Item("B_boots_MS");
        var it = SellCheck.Item.Parse(item);
        double p1 = ms(200, () => {
            var x = SellCheck.Item.Parse(item);
            Brain.Decide(Brain.Check(x, pb, "Test League"), x, pb, 10);
        }), p2 = ms(200, () => Sage.Outgoing(item));
        using (var f = new Form()) {
            IntPtr w = f.Handle;
            Clip.Set(w, Clip.Text("some notes"));
            double c1 = ms(50, () => {
                using (var k = ClipKeep.Take(w)) {}
            });
            Clip.Set(w, Clip.Raw(8, new byte[40 + 3840 * 2160 * 4]));
            double c2 = ms(9, () => {
                using (var k = ClipKeep.Take(w)) {}
            });
            Clip.Set(w, Clip.Text("done"));
            Console.WriteLine(string.Format(IC,
                "        read and price an item {0:0.00} ms, prepare it for StashSage {1:0.00} ms, copy text from the clipboard {2:0.00} ms, copy a 4K screenshot {3:0.0} ms",
                p1, p2, c1, c2));
            Is(p1 < 20 && p2 < 5 && c1 < 5 && c2 < 80, "all within limits");
        }
    }
}
}

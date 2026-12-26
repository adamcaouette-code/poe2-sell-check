using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace SellCheck {

public class Mod {
    public string Kind = "", Text = "", Key = "";
    public int Tier;
    public double[] V = new double[0];
    public double Roll = -1;
    public bool Fractured;
}

public class Item {
    public string Class = "", Rarity = "", Name = "", Base = "", AskCur = "";
    public int ILvl, Stack = 1, Prefixes, Suffixes, Hidden;
    public double AskN;
    public bool Unid, Corrupted, Twice, Mirrored, Sanctified, Exceptional;
    public int SkillLv;
    public string Skill = "";
    public Dictionary<string, string> Props = new Dictionary<string, string>();
    public List<Mod> Mods = new List<Mod>();
    static readonly CultureInfo IC = CultureInfo.InvariantCulture;
    // the default of 15 makes Windows rebuild the same text patterns on every check
    static Item() { Regex.CacheSize = 400; }
    public static double Num(string s) {
        double d;
        return double.TryParse(s.Replace(",", ""), NumberStyles.Float, IC, out d) ? d : 0;
    }

    // A whole number from the item's text, kept within sensible bounds.
    public static int Int(string s, int max) {
        double d = Num(s);
        return d > max ? max : d < 0 ? 0 : (int)d;
    }

    public static Item Parse(string text) {
        if (text == null || text.Length > 32768) return null; // the longest real items are under 2,000 characters
        text = text.Replace("\r", "").Trim();
        if (!text.StartsWith("Item Class:") && !text.StartsWith("Rarity:")) return null;
        var size = text.Split('\n');
        if (size.Length > 400) return null;
        foreach (var l in size)
            if (l.Length > 1000) return null;
        var secs = Regex.Split(text, "\n-{4,}\n?").Select(s => s.Split('\n').Select(l => l.Trim()).Where(l => l != "").ToList()).ToList();
        var it = new Item();
        var names = new List<string>();
        foreach (var l in secs[0]) {
            if (l.StartsWith("Item Class:"))
                it.Class = l.Substring(11).Trim();
            else if (l.StartsWith("Rarity:"))
                it.Rarity = l.Substring(7).Trim();
            else if (!l.StartsWith("You cannot use"))
                names.Add(l);
        }
        if (names.Count > 0) {
            it.Name = names[0];
            string b = names[names.Count - 1];
            if (it.Rarity != "Currency")
                while (Regex.IsMatch(b, "^(Superior|Exceptional) ")) {
                    if (b[0] == 'E') it.Exceptional = true;
                    b = b.Substring(b.IndexOf(' ') + 1);
                }
            it.Base = b;
        }
        it.Unid = secs.Skip(1).Any(s => s.Any(l => l.StartsWith("Unidentified")));
        it.Corrupted = secs.Skip(1).Any(s => s.Any(l => l == "Corrupted" || l == "Twice Corrupted"));
        it.Twice = secs.Skip(1).Any(s => s.Any(l => l == "Twice Corrupted"));
        it.Mirrored = secs.Skip(1).Any(s => s.Any(l => l == "Mirrored"));
        it.Sanctified = secs.Skip(1).Any(s => s.Any(l => l == "Sanctified"));
        if (it.Rarity == "Magic") {
            string b = Brain.FindBase(it.Name);
            if (b != "") it.Base = b;
        }
        bool advanced = text.Contains("Modifier \"") || text.Contains("{ ");
        bool afterIlvl = false;
        foreach (var s in secs.Skip(1)) {
            Mod head = null;
            foreach (var raw in s) {
                Match m;
                if (raw.StartsWith("Note:")) {
                    if ((m = Regex.Match(raw, @"~(?:b/o|price)\s+([\d\.,]+)\s+([A-Za-z\-]+)")).Success) {
                        it.AskN = Num(m.Groups[1].Value);
                        it.AskCur = m.Groups[2].Value.ToLowerInvariant();
                    }
                    continue;
                }
                if (raw.StartsWith("Grants Skill:")) {
                    if ((m = Regex.Match(raw, @"Level (\d+)\s+(.+)$")).Success) {
                        it.SkillLv = Int(m.Groups[1].Value, 1000);
                        it.Skill = m.Groups[2].Value;
                    }
                    continue;
                }
                if (raw == "Desecrated Prefix" || raw == "Desecrated Suffix") {
                    it.Hidden++;
                    continue;
                }
                if ((m = Regex.Match(raw, @"^Item Level:\s*(\d+)")).Success) {
                    it.ILvl = Int(m.Groups[1].Value, 1000);
                    afterIlvl = true;
                    continue;
                }
                if ((m = Regex.Match(raw, @"^Stack Size:\s*([\d,\.]+)\s*/")).Success) {
                    it.Stack = Math.Max(1, Int(Regex.Replace(m.Groups[1].Value, @"[,\.]", ""), 10000000));
                    continue;
                }
                if (raw.StartsWith("{")) {
                    head = new Mod { Kind = raw.Contains("Implicit") ? "implicit"
                            : raw.Contains("Prefix")                 ? "prefix"
                            : raw.Contains("Suffix")                 ? "suffix"
                                                                     : "unique" };
                    if ((m = Regex.Match(raw, @"\(Tier: (\d+)\)")).Success) head.Tier = Int(m.Groups[1].Value, 1000);
                    if (head.Kind == "prefix")
                        it.Prefixes++;
                    else if (head.Kind == "suffix")
                        it.Suffixes++;
                    continue;
                }
                if (!afterIlvl) {
                    if ((m = Regex.Match(raw, @"^([A-Za-z ]+):\s*(.+)$")).Success) it.Props[m.Groups[1].Value] = m.Groups[2].Value;
                    continue;
                }
                if (raw.StartsWith("(")) continue;
                string kind = head != null ? head.Kind : "";
                if ((m = Regex.Match(raw, @"\s*\((rune|enchant|implicit|fractured|desecrated|crafted|mutated)\)$")).Success &&
                    (m.Groups[1].Value == "rune" || m.Groups[1].Value == "enchant" || m.Groups[1].Value == "implicit"))
                    kind = m.Groups[1].Value;
                bool frac = raw.Contains("(fractured)");
                if (kind == "") {
                    if (advanced || !Regex.IsMatch(raw, @"\d")) continue;
                    kind = "explicit";
                }
                it.Mods.Add(MakeMod(raw, kind, head == null ? 0 : head.Tier, frac));
            }
        }
        return it;
    }
    static Mod MakeMod(string raw, string kind, int tier, bool frac) {
        string t = raw;
        double sum = 0;
        int n = 0;
        while (Regex.IsMatch(t, @"\s*\((rune|enchant|implicit|fractured|desecrated|crafted|mutated|augmented|unmet)\)$"))
            t = Regex.Replace(t, @"\s*\([a-z]+\)$", "");
        t = Regex.Replace(t, @"\s+—\s+Unscalable Value$", "").Replace("(...)", "");
        foreach (Match m in Regex.Matches(t, @"(-?\d+(?:\.\d+)?)\((-?\d+(?:\.\d+)?)-(-?\d+(?:\.\d+)?)\)")) {
            double v = Num(m.Groups[1].Value), a = Num(m.Groups[2].Value), b = Num(m.Groups[3].Value);
            if (a != b) {
                sum += Math.Max(0, Math.Min(1, (v - a) / (b - a)));
                n++;
            }
        }
        t = Regex.Replace(t, @"(\d)\(-?[\d\.]+--?[\d\.]+\)", "$1");
        var vals = Regex.Matches(t, @"\d+(?:\.\d+)?").Cast<Match>().Select(x => Num(x.Value)).ToArray();
        string key = Regex.Replace(t, @"[+]?\d+(?:\.\d+)?", "#").ToLowerInvariant();
        return new Mod { Kind = kind, Text = t, Key = key, Tier = tier, V = vals, Roll = n > 0 ? sum / n : -1, Fractured = frac };
    }
    static double[] Range(string s) {
        double lo = 0, hi = 0;
        foreach (Match m in Regex.Matches(s, @"(\d[\d,]*)-(\d[\d,]*)")) {
            lo += Num(m.Groups[1].Value);
            hi += Num(m.Groups[2].Value);
        }
        return new[] { lo, hi };
    }
    // Buyers judge gear at 20% quality, because anyone can add it. Corrupted and mirrored items are stuck as they are.
    public bool Fixed {
        get { return Corrupted || Mirrored || Sanctified; }
    }
    public int Sockets(char kind) {
        string v;
        return Props.TryGetValue("Sockets", out v) ? v.Count(c => c == kind) : 0;
    }
    public double QScale {
        get {
            double q = Prop("Quality");
            return Fixed || q >= 20 ? 1 : 1.2 / (1 + q / 100);
        }
    }
    public double Dps(bool atMaxQuality) {
        double tot = 0;
        string aps;
        if (!Props.TryGetValue("Attacks per Second", out aps)) return 0;
        foreach (var p in Props)
            if (p.Key.EndsWith("Damage")) {
                var r = Range(p.Value);
                tot += (r[0] + r[1]) / 2 * (atMaxQuality && p.Key == "Physical Damage" ? QScale : 1);
            }
        return tot * Num(Regex.Match(aps, @"[\d\.]+").Value);
    }
    public double Prop(string k) {
        string v;
        return Props.TryGetValue(k, out v) ? Num(Regex.Match(v, @"[\d,\.]+").Value) : 0;
    }
    public bool Explicit(Mod m) { return m.Kind == "prefix" || m.Kind == "suffix" || m.Kind == "explicit"; }
}

public class Price {
    public string Name, Base, Type, LowName = "", LowBase = "";
    public DateTime At;
    public double Value, Change, Recent;
    public int Listings = -1;
    public double Volume;
    public bool Corrupted;
    public string Variant = "";
    // how many mods every copy has, how many only some have, and the text of the first kind
    public int Always, Random;
    public HashSet<string> Fixed = new HashSet<string>();
    public bool Varies {
        get { return Random >= 4 || (Random >= 3 && Always <= 1); }
    }
}

// One price: how many, of which coin, and what that is in exalted. Kept as numbers, so nothing has to be read back out of the text on the card.
public class Money {
    public readonly double Count, Ex;
    public readonly string Coin;
    public Money(double count, string coin, double ex) {
        Count = count;
        Coin = coin;
        Ex = ex;
    }
    public string Text {
        get { return Count.ToString("#,0", CultureInfo.InvariantCulture) + " " + Coin; }
    }
}

// Prices you can actually set in the shop: one currency, whole orbs.
public static class Coins {
    static readonly string[] Names = { "divine", "chaos", "exalted" };
    static double Nice(double x) {
        return x < 20  ? Math.Round(x, MidpointRounding.AwayFromZero)
            : x < 100  ? Math.Round(x / 5) * 5
            : x < 500  ? Math.Round(x / 10) * 10
            : x < 2000 ? Math.Round(x / 50) * 50
                       : Math.Round(x / 100) * 100;
    }
    // prefer: the currency sellers of similar items use ('d', 'c', 'e'), or ' ' to choose by size.
    public static string Ask(double ex, double divEx, double chaosEx, char prefer) {
        var m = Quote(ex, divEx, chaosEx, prefer);
        return m == null ? "" : m.Text;
    }
    public static Money Quote(double ex, double divEx, double chaosEx, char prefer) {
        if (ex <= 0) return null;
        if (divEx <= 0 || chaosEx <= 0) {
            divEx = 1e12;
            chaosEx = 1e11;
            prefer = 'e';
        }
        if (prefer != 'd' && prefer != 'c' && prefer != 'e') prefer = ex >= divEx * 0.95 ? 'd' : ex >= chaosEx * 5 ? 'c' : 'e';
        double[] rate = { divEx, chaosEx, 1 };
        for (int i = prefer == 'd' ? 0 : prefer == 'c' ? 1 : 2; i < 3; i++) {
            double x = ex / rate[i], n = Nice(x);
            if (n >= 1 && (i == 2 || Math.Abs(n - x) / x <= 0.1)) return new Money(n, Names[i], n * rate[i]);
        }
        return new Money(1, "exalted", 1);
    }
    // 10-15% under a list price in whole orbs: "35 exalted" -> "30-31 exalted", "2 divine" -> "40-43 chaos".
    public static string Drop(string ask, double divEx, double chaosEx) {
        var p = ask.Split(' ');
        if (p.Length != 2) return "";
        double n = Item.Num(p[0]);
        int i = Array.IndexOf(Names, p[1]);
        if (i < 0 || n <= 0) return "";
        double lo = Math.Ceiling(n * 0.85 - 1e-9), hi = Math.Floor(n * 0.9 + 1e-9);
        if (lo > hi) {
            // one whole orb less, when that's close to 10-15%
            double near = Math.Round(n * 0.875 + 0.001, MidpointRounding.AwayFromZero), cut = 1 - near / n;
            if (near >= 1 && cut >= 0.07 && cut <= 0.18)
                lo = hi = near;
            else if (i == 2) {
                if (n <= 1) return "";
                lo = hi = n - 1;
            } else {
                double r = i == 0 ? (chaosEx > 0 ? divEx / chaosEx : 0) : chaosEx;
                if (r <= 0) return "";
                i++;
                lo = Math.Max(1, Math.Round(n * r * 0.85));
                hi = Math.Max(lo, Math.Round(n * r * 0.9));
            }
        }
        return lo.ToString("#,0", CultureInfo.InvariantCulture) + (hi > lo ? "-" + hi.ToString("#,0", CultureInfo.InvariantCulture) : "") +
            " " + Names[i];
    }
    public static string DropLine(string ask, double divEx, double chaosEx) {
        string d = Drop(ask, divEx, chaosEx);
        return d == "" ? "" : "No sale in a day? Drop to " + d;
    }
    // Two prices in the same currency, like "10 to 35 exalted".
    public static string Span(double lo, double hi, double divEx, double chaosEx, char prefer) {
        Money top;
        return Span(lo, hi, divEx, chaosEx, prefer, out top);
    }
    // top: the higher of the two.
    public static string Span(double lo, double hi, double divEx, double chaosEx, char prefer, out Money top) {
        top = null;
        if (divEx <= 0 || chaosEx <= 0) {
            divEx = 1e12;
            chaosEx = 1e11;
            prefer = 'e';
        }
        if (prefer != 'd' && prefer != 'c' && prefer != 'e') prefer = lo >= divEx * 0.95 ? 'd' : hi >= chaosEx * 5 ? 'c' : 'e';
        double[] rate = { divEx, chaosEx, 1 };
        for (int i = prefer == 'd' ? 0 : prefer == 'c' ? 1 : 2; i < 3; i++) {
            double a = Nice(lo / rate[i]), b = Nice(hi / rate[i]);
            if (i < 2 && (a < 1 || b - a < 1 || Math.Abs(a - lo / rate[i]) / (lo / rate[i]) > 0.25)) continue;
            a = Math.Max(1, a);
            b = Math.Max(1, b);
            top = new Money(b, Names[i], b * rate[i]);
            return (a == b ? "" : a.ToString("#,0", CultureInfo.InvariantCulture) + " to ") +
                b.ToString("#,0", CultureInfo.InvariantCulture) + " " + Names[i];
        }
        return "";
    }
}

public class PriceBook {
    public static readonly string[] Ex = { "Currency", "Fragments", "Abyss", "UncutGems", "LineageSupportGems", "Essences", "SoulCores",
        "Idols", "Runes", "Ritual", "Expedition", "Delirium", "Breach", "Verisium", "Forgemarks" };
    public static readonly string[] St = { "UniqueWeapons", "UniqueArmours", "UniqueAccessories", "UniqueFlasks", "UniqueCharms",
        "UniqueJewels", "UniqueSanctumRelics", "UniqueTablets", "PrecursorTablets" };
    const string Host = "https://poe.ninja/poe2/api/economy/";
    readonly string dir;
    readonly object gate = new object();
    List<Price> all = new List<Price>();
    Dictionary<string, double> rates = new Dictionary<string, double>();
    string primary = "divine";
    public DateTime Updated = DateTime.MinValue;
    public string Error = "";
    int busy;
    DateTime lastTry = DateTime.MinValue;
    public PriceBook(string cacheDir) {
        dir = cacheDir;
        Directory.CreateDirectory(dir);
    }

    static string Safe(string s) { return Regex.Replace(s, "[^A-Za-z0-9]", "_"); }
    string FileFor(string league, string type) { return Path.Combine(dir, Safe(league) + "." + type + ".json"); }
    static string Get(string url) { return Net.Public(url); }
    public static List<string> Leagues() {
        var o = Net.Json(Get(Host + "leagues"), Net.NinjaMax) as object[];
        var l = (o ?? new object[0])
                    .OfType<IDictionary<string, object>>()
                    .Select(x => S(x, "id"))
                    .Where(x => x != "" && x.Length <= 100)
                    .Take(100)
                    .ToList();
        if (l.Count == 0) throw new NetProblem("empty answer");
        return l;
    }
    static string S(IDictionary<string, object> d, string k) {
        object v;
        return d.TryGetValue(k, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : "";
    }
    static double D(IDictionary<string, object> d, string k) {
        object v;
        if (!d.TryGetValue(k, out v) || v == null) return 0;
        try {
            double n = Convert.ToDouble(v, CultureInfo.InvariantCulture);
            return double.IsNaN(n) || double.IsInfinity(n) || Math.Abs(n) > 1e15 ? 0 : n;
        } catch {
            return 0;
        }
    }
    static IDictionary<string, object> O(IDictionary<string, object> d, string k) {
        object v;
        return d.TryGetValue(k, out v) ? v as IDictionary<string, object> : null;
    }
    static object[] A(IDictionary<string, object> d, string k) {
        object v;
        return d.TryGetValue(k, out v) && v is object[] ? (object[])v : new object[0];
    }

    // "[Resistances|Fire Resistance]" -> "Fire Resistance", numbers and ranges -> "#", so it can be compared with the item's own text.
    public static string ModKey(string t) {
        t = Regex.Replace(t, @"\[([^\]\|]*\|)?([^\]]*)\]", "$2");
        t = Regex.Replace(t, @"[+]?\(-?[\d\.]+--?[\d\.]+\)", "#");
        return Regex.Replace(t, @"[+]?\d+(?:\.\d+)?", "#").Trim().ToLowerInvariant();
    }
    static void ReadMods(IDictionary<string, object> l, Price p) {
        foreach (var o in A(l, "explicitModifiers")) {
            var m = o as IDictionary<string, object>;
            if (m == null) continue;
            if (S(m, "optional") == "True") {
                p.Random++;
                continue;
            }
            p.Always++;
            foreach (var t in S(m, "text").Split('\n')) p.Fixed.Add(ModKey(t));
        }
    }

    // One poe.ninja list: its prices, when they were fetched, and the exchange rates that came with it.
    class Part {
        public List<Price> L = new List<Price>();
        public Dictionary<string, double> Rates;
        public string Primary = "divine";
        public DateTime At;
    }
    readonly Dictionary<string, Part> parts = new Dictionary<string, Part>();
    readonly Dictionary<string, DateTime> failed = new Dictionary<string, DateTime>();
    Dictionary<string, Price> exch = new Dictionary<string, Price>();
    Dictionary<string, List<Price>> uniq = new Dictionary<string, List<Price>>();
    public DateTime RatesAt = DateTime.MinValue; // how old the currency rates are, which can differ from the other lists
    static Part Read(string type, string json, DateTime at) {
        var root = Net.Json(json, Net.NinjaMax) as IDictionary<string, object>;
        if (root == null) throw new NetProblem("answer not readable");
        var core = O(root, "core");
        var part = new Part { At = at };
        bool ex = Array.IndexOf(Ex, type) >= 0;
        var names = new Dictionary<string, string>();
        if (core != null) {
            part.Primary = S(core, "primary");
            part.Rates = new Dictionary<string, double>();
            var r = O(core, "rates");
            if (r != null)
                foreach (var k in r.Keys) part.Rates[k] = D(r, k);
        }
        foreach (IDictionary<string, object> i in A(root, "items")) names[S(i, "id")] = S(i, "name");
        foreach (IDictionary<string, object> l in A(root, "lines")) {
            var p = new Price { Type = type, Value = D(l, "primaryValue"), At = at };
            var sp = O(l, ex ? "sparkline" : "sparkLine");
            if (sp != null) {
                p.Change = D(sp, "totalChange");
                var pts = A(sp, "data");
                if (pts.Length >= 7 && pts[4] != null && pts[6] != null) {
                    double a0 = 100 + Convert.ToDouble(pts[4], CultureInfo.InvariantCulture),
                           a1 = 100 + Convert.ToDouble(pts[6], CultureInfo.InvariantCulture);
                    if (a0 > 0) p.Recent = (a1 / a0 - 1) * 100;
                }
            }
            if (ex) {
                string nm;
                if (!names.TryGetValue(S(l, "id"), out nm)) continue;
                p.Name = nm;
                p.Base = "";
                p.Volume = D(l, "volumePrimaryValue");
            } else {
                p.Name = S(l, "name");
                p.Base = S(l, "baseType");
                p.Listings = (int)D(l, "listingCount");
                p.Variant = S(l, "variant");
                p.Corrupted = S(l, "corrupted") == "True";
                ReadMods(l, p);
            }
            p.LowName = N(p.Name);
            p.LowBase = N(p.Base);
            if (p.Value > 0) part.L.Add(p);
        }
        return part;
    }
    public void Load(string league) {
        var types = Ex.Concat(St).ToArray();
        var got = new Part[types.Length];
        System.Threading.Tasks.Parallel.For(0, types.Length, i => {
            var f = FileFor(league, types[i]);
            var fi = new FileInfo(f);
            if (!fi.Exists || fi.Length > Net.NinjaMax) return;
            try {
                got[i] = Read(types[i], File.ReadAllText(f), File.GetLastWriteTime(f));
            } catch (Exception) {
                Error = "Could not read some saved prices.";
            }
        });
        lock (gate) {
            parts.Clear();
            for (int i = 0; i < types.Length; i++)
                if (got[i] != null) parts[types[i]] = got[i];
        }
        Build();
    }
    // Puts the lists together, with an index by name so a lookup doesn't walk through every price.
    void Build() {
        lock (gate) {
            var list = new List<Price>();
            var ix = new Dictionary<string, Price>();
            var un = new Dictionary<string, List<Price>>();
            Dictionary<string, double> rt = null;
            string prim = "divine";
            DateTime newest = DateTime.MinValue, ra = DateTime.MinValue;
            foreach (var type in Ex.Concat(St)) {
                Part p;
                if (!parts.TryGetValue(type, out p)) continue;
                if (rt == null && p.Rates != null && p.Rates.Count > 0) {
                    rt = p.Rates;
                    prim = p.Primary;
                    ra = p.At;
                }
                if (p.At > newest) newest = p.At;
                list.AddRange(p.L);
                foreach (var x in p.L)
                    if (x.Listings < 0) {
                        if (!ix.ContainsKey(x.LowName)) ix[x.LowName] = x;
                    } else if (x.Type != "PrecursorTablets") {
                        List<Price> l;
                        if (!un.TryGetValue(x.LowName, out l)) un[x.LowName] = l = new List<Price>();
                        l.Add(x);
                    }
            }
            all = list;
            exch = ix;
            uniq = un;
            rates = rt ?? new Dictionary<string, double>();
            primary = prim;
            Updated = newest;
            RatesAt = ra;
        }
    }
    // Prices change about hourly at the source, so each list is fetched at most once an hour, only when the tool is in use. A list that failed is tried again after a few minutes; the others aren't.
    List<string> Old() {
        lock (gate) return Ex.Concat(St)
            .Where(t => {
                Part p;
                DateTime f;
                return !(parts.TryGetValue(t, out p) && (DateTime.Now - p.At).TotalMinutes < 60) &&
                    !(parts.Count > 0 && failed.TryGetValue(t, out f) && (DateTime.Now - f).TotalMinutes < 15);
            })
            .ToList();
    }
    public void RefreshIfOld(string league, Action done) {
        if ((DateTime.Now - lastTry).TotalMinutes < 5) return;
        var need = Old();
        if (need.Count == 0) return;
        if (Interlocked.Exchange(ref busy, 1) == 1) return;
        lastTry = DateTime.Now;
        new Thread(() => {
            try {
                int ok = 0;
                string err = "";
                foreach (var t in need) {
                    try {
                        var body = Get(Host + (Ex.Contains(t) ? "exchange/current/overview" : "stash/current/item/overview") +
                            "?league=" + Uri.EscapeDataString(league) + "&type=" + t);
                        var part = Read(t, body, DateTime.Now);
                        Part had;
                        lock (gate) parts.TryGetValue(t, out had);
                        // never swap good prices for nothing
                        if (part.L.Count == 0 && had != null && had.L.Count > 0) throw new NetProblem("poe.ninja sent an empty list");
                        string f = FileFor(league, t);
                        Files.Save(f, tmp => File.WriteAllText(tmp, body));
                        lock (gate) {
                            parts[t] = part;
                            failed.Remove(t);
                        }
                        ok++;
                        if (t == "Currency") Build();
                    } catch (Exception e) {
                        err = Net.Why(e);
                        lock (gate) failed[t] = DateTime.Now;
                        if (ok == 0 && t != need[0]) break;
                    }
                    Thread.Sleep(300);
                }
                Error = ok == 0 ? "Could not reach poe.ninja: " + err : "";
                Build();
            } catch (Exception) {
            } finally {
                Interlocked.Exchange(ref busy, 0);
            }
            if (done != null) done();
        }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }
            .Start();
    }
    public bool Busy {
        get { return busy == 1; }
    }
    public bool Empty {
        get { lock (gate) return all.Count == 0; }
    }
    static string N(string s) { return s.Replace('\u2019', '\'').Trim().ToLowerInvariant(); }
    public Price Exchange(string name) {
        string n = N(name);
        Price p;
        lock (gate) return exch.TryGetValue(n, out p) ? p : null;
    }
    static List<Price> Exact(List<Price> l, string bas) {
        string b = N(bas);
        var e = l.Where(p => p.LowBase == b).ToList();
        return e.Count > 0 ? e : l;
    }
    // Runeforged and Runemastered copies are separate entries, often worth far more, so the exact base always wins.
    public List<Price> Uniques(string name, string bas) {
        string nb = N(bas);
        lock (gate) {
            List<Price> l;
            if (!uniq.TryGetValue(N(name), out l)) return new List<Price>();
            var b = l.Where(p => bas == "" || p.Base == "" || nb.EndsWith(p.LowBase, StringComparison.Ordinal)).ToList();
            return Exact(b.Count > 0 ? b : l, bas);
        }
    }
    public List<Price> UniquesOnBase(string bas) {
        string nb = N(bas);
        lock (gate) return Exact(all.Where(p => p.Listings >= 0 && p.Type != "PrecursorTablets" && p.Base != "" &&
                                            nb.EndsWith(p.LowBase, StringComparison.Ordinal))
                                     .ToList(),
            bas)
            .OrderByDescending(p => p.Value)
            .ToList();
    }
    public bool SameBase(Price p, string bas) { return p.LowBase == N(bas); }
    public Price Tablet(Item it) {
        string t = (N(it.Base) + " " + N(it.Name)).Replace("precursor ", "");
        lock (gate) return all.FirstOrDefault(p => p.Type == "PrecursorTablets" && p.Variant == it.Rarity && t.Contains(p.LowBase));
    }
    public double DivEx {
        get {
            double d = In(1, "divine");
            return d > 0? In(1, "exalted") / d : 0;
        }
    }
    public double ChaosEx {
        get {
            double c = In(1, "chaos");
            return c > 0? In(1, "exalted") / c : 0;
        }
    }
    public string Ask(double v) { return Coins.Ask(In(v, "exalted"), DivEx, ChaosEx, ' '); }
    public Money Quote(double v) { return Coins.Quote(In(v, "exalted"), DivEx, ChaosEx, ' '); }
    public double In(double v, string cur) {
        lock (gate) {
            if (cur == primary) return v;
            double r;
            if (rates.TryGetValue(cur, out r)) return v * r;
            // no rate given: use the orb's own price
            Price p;
            return exch.TryGetValue(cur + " orb", out p) && p.Value > 0 ? v / p.Value : 0;
        }
    }
    public static string F(double v) {
        return v >= 100 ? v.ToString("#,0", CultureInfo.InvariantCulture)
            : v >= 10   ? v.ToString("0", CultureInfo.InvariantCulture)
            : v >= 1    ? v.ToString("0.#", CultureInfo.InvariantCulture)
                        : v.ToString("0.##", CultureInfo.InvariantCulture);
    }
    public string Fmt(double v) {
        double d = In(v, "divine"), c = In(v, "chaos"), e = In(v, "exalted");
        if (d >= 1) return F(d) + " divine";
        if (c >= 1) return F(c) + " chaos";
        if (e >= 0.01) return F(e) + " exalted";
        return "almost nothing";
    }
}

public enum Tone { Low, Maybe, High, Info }
// '+' good  '-' missing  'i' note
public class Line {
    public string Text;
    public char Kind;
    public Line(char k, string t) {
        Kind = k;
        Text = t;
    }
}
// Table: first row is the headings
public class Result {
    public Tone Tone;
    public double Ex;
    public string Verdict = "", Price = "", Title = "", Sub = "", Rarity = "", Base = "", Drop = "", Source = "", Craft = "", CraftSub = "",
                  Sure = "";
    public string Miss = "", Act = "", Big = "", Why = "", NoPrice = "", Amount = "";
    public Money Ask, High;
    public char Hue = ' ';
    public bool CraftYes, Fits, Scored, Wait;
    public bool Low;
    public int GoodMods, TopMods;
    public List<Line> Lines = new List<Line>();
    public string Url = "", UrlLabel = "";
    public List<string[]> Table = new List<string[]>();
}

public class Stat {
    public string Id, Label;
    public double Good, Great;
    public Stat(string id, string label, double g, double gr) {
        Id = id;
        Label = label;
        Good = g;
        Great = gr;
    }
}
public class Slot {
    public string Cat;
    public string[] Must;
    public string MustText;
    public Stat[] Stats;
}

public static class Brain {
    public static Dictionary<string, string> TradeIds = new Dictionary<string, string>();
    // Each weapon base (damage, speed, mod table, best of its kind) and the best damage mods by item level. See mkweapons.py.
    public static Dictionary<string, double[]> Weapons = new Dictionary<string, double[]>();
    public static Dictionary<int, List<double[]>> Tiers = new Dictionary<int, List<double[]>>();
    // The highest DPS this base could have at this item level: perfect rolls, 20% quality, no runes. 0 if unknown.
    public static double MaxDps(string bas, int ilvl, out double top) {
        double[] b;
        List<double[]> t;
        top = 0;
        if (ilvl <= 0 || !Weapons.TryGetValue(bas, out b) || !Tiers.TryGetValue((int)b[3], out t)) return 0;
        top = b[4];
        double[] m = null;
        foreach (var x in t)
            if (x[0] <= ilvl) m = x;
        if (m == null) m = new double[8];
        double best = 0;
        // three prefixes, plus attack speed
        for (int i = 0; i < 64; i++) {
            int n = 0;
            for (int k = 0; k < 6; k++) n += i >> k & 1;
            if (n != 3) continue;
            Func<int, double> v = k => (i >> k & 1) == 1 ? m[k + 1] : 0;
            best = Math.Max(best, ((b[0] + v(0)) * (1 + v(1) + v(2)) * 1.2 + b[1] + v(3) + v(4) + v(5)) * b[2] * (1 + m[7]));
        }
        return best;
    }
    // Best total each stat can reach by item level, and each armour base's share of the best defence for its kind. See mkgear.py.
    public static Dictionary<string, List<double[]>> Best = new Dictionary<string, List<double[]>>(),
                                                     DefCap = new Dictionary<string, List<double[]>>();
    static double At(Dictionary<string, List<double[]>> d, string k, int ilvl, out double end) {
        List<double[]> l;
        end = 0;
        if (!d.TryGetValue(k, out l)) return 0;
        double v = 0;
        foreach (var x in l) {
            if (x[0] <= ilvl) v = x[1];
            end = x[1];
        }
        return v;
    }
    // Lowers a slot's cutoffs to what this base and item level allow. Returns the end-game cutoffs that changed.
    static Dictionary<string, double> Fit(Item it, Slot sl) {
        var was = new Dictionary<string, double>();
        if (it.Rarity != "Rare" || it.ILvl <= 0) return was;
        string cls = DefKey(it.Class);
        foreach (var x in sl.Stats) {
            if (x.Id == "dps") continue;
            double end, v = x.Id == "def" ? At(DefCap, it.Base, it.ILvl, out end) : At(Best, cls + "/" + x.Id, it.ILvl, out end);
            if (v <= 0 || end <= 0) continue;
            if (x.Id == "def") end = 1;
            double g = x.Good;
            if (x.Id == "lvl" || x.Id == "charm" || x.Id == "tlimit" || x.Id == "maxres") {
                x.Good = Math.Min(x.Good, v);
                x.Great = Math.Min(x.Great, Math.Max(v, x.Good));
            } else if (v / end < 0.97) {
                double k = v / end;
                x.Good = x.Id == "basecrit" || x.Id == "def" ? x.Good * k : Math.Ceiling(x.Good * k);
                x.Great = x.Id == "basecrit" || x.Id == "def" ? x.Great * k : Math.Ceiling(x.Great * k);
            }
            // movement speed comes in steps of 5
            if (x.Id == "ms") {
                x.Good = Math.Min(g, Math.Ceiling(x.Good / 5) * 5);
                x.Great = Math.Max(x.Good, Math.Ceiling(x.Great / 5) * 5);
            }
            if (x.Good < g) was[x.Id] = g;
        }
        return was;
    }
    // Coin mods and the lowest and highest each can roll.
    public static Dictionary<string, double[]> Coins2 = new Dictionary<string, double[]>();
    // Every base item with the level it needs and its type.
    public static Dictionary<string, KeyValuePair<int, string>> Bases = new Dictionary<string, KeyValuePair<int, string>>();
    public static string FindBase(string name) {
        string best = "";
        foreach (var b in Bases.Keys)
            if (b.Length > best.Length && Whole(name, b)) best = b;
        return best;
    }
    static bool Whole(string s, string w) {
        for (int i = s.IndexOf(w, StringComparison.Ordinal); i >= 0; i = s.IndexOf(w, i + 1, StringComparison.Ordinal))
            if ((i == 0 || char.IsWhiteSpace(s[i - 1])) && (i + w.Length == s.Length || char.IsWhiteSpace(s[i + w.Length]))) return true;
        return false;
    }
    static bool TopBase(string b) {
        KeyValuePair<int, string> v;
        if (!Bases.TryGetValue(b, out v)) return false;
        return v.Key >= Bases.Values.Where(x => x.Value == v.Value).Max(x => x.Key) - 5;
    }
    static int NormalSockets(string c) {
        switch (c) {
            case "Body Armours":
            case "Two Hand Axes":
            case "Two Hand Maces":
            case "Two Hand Swords":
            case "Crossbows":
            case "Bows":
            case "Quarterstaves":
            case "Staves":
            case "Talismans":
            case "Traps": return 2;
            case "Rings":
            case "Amulets":
            case "Belts":
            case "Quivers": return 0;
            default: return SlotFor(c) != null || c == "Claws" ? 1 : 0;
        }
    }
    // Cutoffs come from the game's own modifier tiers (Path of Building data, checked by audit.py).
    // Good = the second-best tier, Great = the best. Stats with seven or more tiers get one extra tier of slack.
    // Defences are scored as a share of the best this slot can reach, DPS as a share of a near-perfect weapon.
    // armour, evasion, energy shield, runic ward
    static readonly Dictionary<string, double[]> MaxDef =
        new Dictionary<string, double[]> { { "Body Armours", new double[] { 2948, 2749, 898, 1570 } },
            { "Helmets", new double[] { 1728, 1588, 528, 725 } }, { "Boots", new double[] { 1128, 1034, 343, 575 } },
            { "Gloves", new double[] { 1095, 1005, 331, 400 } }, { "Shields", new double[] { 1363, 1141, 207, 555 } },
            { "Foci", new double[] { 1363, 1141, 526, 515 } } };
    static string DefKey(string c) { return c.EndsWith("Shields") || c == "Targes" || c == "Bucklers" ? "Shields" : c; }
    public static double DefPct(Item it) {
        double[] m;
        if (!MaxDef.TryGetValue(DefKey(it.Class), out m)) return 0;
        return 100 *
            (it.QScale * (it.Prop("Armour") / m[0] + it.Prop("Evasion Rating") / m[1] + it.Prop("Energy Shield") / m[2]) +
                it.Prop("Runic Ward") / m[3]);
    }
    static Stat S(string id, string label, double g, double gr) { return new Stat(id, label, g, gr); }
    static Slot SlotFor(string c) {
        Stat res = S("res", "elemental resistance", 70, 100), chaos = S("chaos", "chaos resistance", 20, 24),
             rar = S("rarity", "item rarity", 15, 25), def = S("def", "defences", 45, 62);
        Stat eflat = S("eflat", "added elemental attack damage", 23, 28), pflat = S("pflat", "added physical attack damage", 14, 18);
        switch (c) {
            case "Boots":
                return new Slot { Cat = "armour.boots", Must = new[] { "ms" }, MustText = "movement speed (buyers want 25-30%+)",
                    Stats = new[] { S("ms", "movement speed", 25, 30), S("life", "life", 100, 120), S("mana", "mana", 80, 90), res, chaos,
                        rar, def } };
            case "Gloves":
                return new Slot { Cat = "armour.gloves",
                    Stats = new[] { S("life", "life", 100, 120), S("mana", "mana", 80, 90), res, chaos, rar, def,
                        S("as", "attack speed", 11, 14), S("crit", "critical hit chance", 25, 30), S("lvl", "melee skill levels", 1, 2),
                        eflat, pflat } };
            case "Helmets":
                return new Slot { Cat = "armour.helmet",
                    Stats = new[] { S("life", "life", 120, 140), S("mana", "mana", 90, 105), res, chaos, rar, def,
                        S("lvl", "minion skill levels", 1, 2), S("crit", "critical hit chance", 25, 30) } };
            case "Body Armours":
                return new Slot { Cat = "armour.chest", Must = new[] { "def", "spirit" },
                    MustText = "high armour, evasion, energy shield or ward, or Spirit",
                    Stats = new[] { S("life", "life", 180, 200), S("mana", "mana", 125, 150), res, chaos, rar, def,
                        S("spirit", "Spirit", 51, 54), S("lvl", "spell levels", 1, 1), S("cs", "cast speed", 17, 19), eflat, pflat,
                        S("eledmg", "spell or elemental damage", 29, 35), S("crit", "spell critical chance", 19, 22),
                        S("critd", "critical damage", 22, 26) } };
            case "Shields":
            case "Tower Shields":
            case "Targes":
            case "Crest Shields":
            case "Bucklers":
                return new Slot { Cat = c == "Targes" ? "armour.targe"
                        : c == "Crest Shields"        ? "armour.crestshield"
                        : c == "Bucklers"             ? "armour.buckler"
                        : c == "Tower Shields"        ? "armour.towershield"
                                                      : "armour.shield",
                    Stats = new[] { S("life", "life", 140, 160), res, chaos, def, S("block", "block chance", 20, 25),
                        S("maxres", "maximum resistance", 2, 3) } };
            case "Amulets":
                return new Slot { Cat = "accessory.amulet", Must = new[] { "lvl", "spirit", "life" },
                    MustText = "+2 skill levels, 38+ Spirit or 100+ life",
                    Stats = new[] { S("lvl", "skill levels", 2, 3), S("spirit", "Spirit", 38, 47), S("life", "life", 100, 120),
                        S("mana", "mana", 150, 165), res, chaos, rar, S("attr", "attributes", 57, 63),
                        S("crit", "critical hit chance", 30, 35), S("critd", "critical damage", 30, 35), S("cs", "cast speed", 19, 21),
                        S("incdef", "% armour/evasion/energy shield", 33, 39), S("jdef", "energy shield", 62, 71),
                        S("eledmg", "spell damage", 33, 39) } };
            case "Rings":
                return new Slot { Cat = "accessory.ring",
                    Stats = new[] { S("life", "life", 80, 100), S("mana", "mana", 125, 150), res, chaos, rar,
                        S("attr", "attributes", 31, 45), S("lvl", "spell levels", 1, 1), S("cs", "cast speed", 17, 19), eflat, pflat,
                        S("eledmg", "spell or elemental damage", 29, 35), S("crit", "spell critical chance", 19, 22),
                        S("critd", "critical damage", 22, 26), S("jdef", "evasion", 142, 175) } };
            case "Belts":
                return new Slot { Cat = "accessory.belt",
                    Stats = new[] { S("life", "life", 120, 140), S("mana", "mana", 80, 90), res, chaos, S("attr", "strength", 31, 45),
                        S("charm", "charm slots", 1, 2), S("lvl", "minion skill levels", 1, 2), S("jdef", "energy shield", 62, 71),
                        S("jarm", "armour", 226, 268) } };
            case "Quivers":
                return new Slot { Cat = "armour.quiver", Must = new[] { "as", "lvl", "eflat", "pflat", "crit", "critd", "bowdmg", "proj" },
                    MustText = "a top-tier attack mod, like attack speed, critical damage or projectile levels",
                    Stats = new[] { S("as", "attack speed", 11, 14), S("lvl", "projectile skill levels", 1, 1),
                        S("eflat", "added elemental attack damage", 20, 24), pflat, S("critd", "critical damage", 30, 35),
                        S("crit", "critical hit chance", 30, 35), S("bowdmg", "damage with bow skills", 36, 41),
                        S("proj", "chance for an extra projectile", 25, 41) } };
            case "Wands": return Caster("weapon.wand", new double[] { 3, 4, 47, 52, 71, 95, 25, 28, 25, 28, 54, 60, 30, 35, 105, 125 });
            case "Staves": return Caster("weapon.staff", new double[] { 4, 5, 77, 88, 130, 170, 49, 55, 38, 43, 80, 90, 45, 53, 209, 249 });
            case "Foci": return Caster("armour.focus", new double[] { 1, 1, 18, 20, 50, 75, 24, 28, 22, 25, 47, 54, 25, 30, 105, 125 });
            case "Sceptres":
                return new Slot { Cat = "weapon.sceptre", Must = new[] { "spiritpct", "lvl", "allies" },
                    MustText = "50%+ increased Spirit, +3 minion levels or high ally damage",
                    Stats = new[] { S("spiritpct", "increased Spirit", 51, 56), S("lvl", "minion skill levels", 3, 4),
                        S("allies", "damage for allies", 75, 90), S("mana", "mana", 105, 125) } };
            case "Bows": return Wep("weapon.bow", 290, 420, 3, 4, 14, 17, 73, 87);
            case "Crossbows": return Wep("weapon.crossbow", 450, 650, 4, 5, 14, 17, 100, 120);
            case "Quarterstaves": return Wep("weapon.warstaff", 440, 630, 4, 5, 23, 26, 100, 120);
            case "Talismans": return Wep("weapon.talisman", 460, 670, 4, 5, 23, 26, 100, 120);
            case "Traps": {
                var t = Wep("weapon.trap", 445, 645, 4, 5, 14, 17, 100, 120);
                t.Stats = t.Stats.Where(x => x.Id != "proj")
                              .Concat(new[] { S("tcd", "trap cooldown speed", 24, 32), S("tlimit", "trap limit", 2, 3) })
                              .ToArray();
                return t;
            }
            case "Spears": return Wep("weapon.spear", 390, 570, 3, 4, 23, 26, 73, 87);
            case "Flails": return Wep("weapon.flail", 320, 465, 3, 4, 23, 26, 73, 87);
            case "One Hand Maces": return Wep("weapon.onemace", 370, 540, 3, 4, 23, 26, 73, 87);
            case "One Hand Swords": return Wep("weapon.onesword", 385, 560, 3, 4, 23, 26, 73, 87);
            case "One Hand Axes": return Wep("weapon.oneaxe", 350, 505, 3, 4, 23, 26, 73, 87);
            case "Daggers": return Wep("weapon.dagger", 350, 505, 3, 4, 23, 26, 73, 87);
            case "Claws": return Wep("weapon.claw", 375, 540, 3, 4, 23, 26, 73, 87);
            case "Two Hand Maces": return Wep("weapon.twomace", 460, 670, 4, 5, 23, 26, 100, 120);
            case "Two Hand Swords": return Wep("weapon.twosword", 450, 650, 4, 5, 23, 26, 100, 120);
            case "Two Hand Axes": return Wep("weapon.twoaxe", 425, 615, 4, 5, 23, 26, 100, 120);
        }
        return null;
    }
    static Slot Wep(string cat, double g, double gr, double l, double lg, double a, double ag, double e, double eg) {
        return new Slot { Cat = cat, Must = new[] { "dps" }, MustText = "high total DPS (about " + g + "+)",
            Stats =
                new[] { S("dps", "total DPS", g, gr), S("lvl", "skill levels", l, lg), S("basecrit", "base critical hit chance", 3.1, 3.8),
                    S("crit", "critical hit chance", 47, 57), S("critd", "critical damage", 20, 23), S("as", "attack speed", a, ag),
                    S("eleatk", "elemental attack damage", e, eg), S("proj", "chance for an extra projectile", 125, 175) } };
    }
    static Slot Caster(string cat, double[] v) {
        return new Slot { Cat = cat, Must = new[] { "lvl", "spellmore", "spell", "extra" },
            MustText = "top spell levels, spell damage or extra damage",
            Stats = new[] { S("lvl", "spell levels", v[0], v[1]), S("spellmore", "more spell damage", v[2], v[3]),
                S("spell", "increased damage", v[4], v[5]), S("extra", "damage gained as extra", v[6], v[7]),
                S("cs", "cast speed", v[8], v[9]), S("crit", "spell critical chance", v[10], v[11]),
                S("critd", "critical damage", v[12], v[13]), S("mana", "mana", v[14], v[15]), S("def", "defences", 45, 62),
                S("res", "elemental resistance", 70, 100), S("chaos", "chaos resistance", 20, 24) } };
    }

    // Which scored stat a mod line feeds, and by how much. Runes are skipped because a buyer can add their own.
    static void Feed(Item it, Mod m, Dictionary<string, double> t, HashSet<Mod> used) {
        string k = m.Key;
        double v = m.V.Length > 0 ? m.V[0] : 0;
        Action<string, double> a = (id, x) => {
            double o;
            t.TryGetValue(id, out o);
            t[id] = o + x;
            used.Add(m);
        };
        if (k.Contains("reduced") || k.StartsWith("-")) return;
        if (k == "#% increased movement speed")
            a("ms", v);
        else if (k == "# to maximum life")
            a("life", v);
        else if (k == "# to maximum mana")
            a("mana", v);
        else if (Regex.IsMatch(k, @"^#% to (fire|cold|lightning) resistance$"))
            a("res", v);
        else if (Regex.IsMatch(k, @"^#% to (fire|cold|lightning) and (fire|cold|lightning) resistances$"))
            a("res", v * 2);
        else if (k == "#% to all elemental resistances")
            a("res", v * 3);
        else if (Regex.IsMatch(k, @"^#% to (fire|cold|lightning) and chaos resistances$")) {
            a("res", v);
            a("chaos", v);
        } else if (k == "#% to chaos resistance")
            a("chaos", v);
        else if (k == "# to spirit")
            a("spirit", v);
        else if (k == "#% increased spirit")
            a("spiritpct", v);
        else if (k == "#% increased rarity of items found")
            a("rarity", v);
        else if (k.StartsWith("# to level of all ") && k.EndsWith("skills"))
            a("lvl", v);
        else if (Regex.IsMatch(k, @"^#% increased attack speed( with .*)?$"))
            a("as", v);
        else if (k == "#% increased cast speed")
            a("cs", v);
        else if (k == "#% to critical hit chance")
            a("basecrit", v);
        else if (Regex.IsMatch(k, @"^#% increased critical hit chance( for (spells|attacks))?$"))
            a("crit", v);
        else if (Regex.IsMatch(k, @"^#% (increased|to) critical (spell )?damage bonus( for attack damage| for spell damage)?$"))
            a("critd", v);
        else if (k == "#% more spell damage")
            a("spellmore", v);
        else if (k == "#% increased elemental damage with attacks")
            a("eleatk", v);
        else if (k == "#% increased damage with bow skills")
            a("bowdmg", v);
        else if (k == "bow attacks have #% surpassing chance to fire an additional projectile")
            a("proj", v);
        else if (k == "#% increased block chance")
            a("block", v);
        else if (Regex.IsMatch(k, @"^#% to maximum (fire|cold|lightning|chaos) resistance$"))
            a("maxres", v);
        else if (k == "#% to all maximum elemental resistances")
            a("maxres", v * 2);
        else if (Regex.IsMatch(k, @"^#% increased (spell|spell physical|fire|cold|lightning|chaos|elemental) damage$"))
            a(it.Class == "Rings" || it.Class == "Amulets" || it.Class == "Body Armours" ? "eledmg" : "spell", v);
        else if (Regex.IsMatch(k, @"^gain #% of .*damage as extra"))
            a("extra", v);
        else if (Regex.IsMatch(k, @"^allies in your presence deal #% increased"))
            a("allies", v);
        else if (Regex.IsMatch(k, @"^adds # to # \w+ damage to attacks$") && m.V.Length > 1)
            a(k.Contains("physical") ? "pflat" : "eflat", (m.V[0] + m.V[1]) / 2);
        else if (Regex.IsMatch(k, @"^# to (strength|dexterity|intelligence)$"))
            a("attr", v);
        else if (Regex.IsMatch(k, @"^# to (strength|dexterity|intelligence) and "))
            a("attr", v * 2);
        else if (k == "#% increased cooldown recovery rate for throwing traps")
            a("tcd", v);
        else if (k == "# to trap limit")
            a("tlimit", v);
        else if (k == "# to all attributes")
            a("attr", v * 3);
        else if (Regex.IsMatch(k, @"^#% increased (armour|evasion rating|energy shield|maximum energy shield)$") && it.Class == "Amulets")
            a("incdef", v);
        else if (k.Contains("charm slot") && it.Explicit(m))
            a("charm", v);
        else if (it.Class == "Belts" && k == "# to armour")
            a("jarm", v);
        else if ((it.Class == "Rings" || it.Class == "Amulets" || it.Class == "Belts") &&
            Regex.IsMatch(k, @"^# to (evasion rating|maximum energy shield)$"))
            a("jdef", v);
        // already counted in the item's own DPS or defence totals
        else if (
            Regex.IsMatch(k,
                @"^adds # to # \w+ damage$|^#% increased physical damage$|^#% increased (armour|evasion|energy shield)( rating)?(, evasion| and evasion| and energy shield)*( rating)?$|^# to (armour|evasion rating|maximum energy shield|maximum runic ward)$"))
            used.Add(m);
    }
    static bool Feeds(Item it, Mod m, string id) {
        var t = new Dictionary<string, double>();
        Feed(it, m, t, new HashSet<Mod>());
        return t.ContainsKey(id);
    }
    static double Val(Mod m) { return m.V.Length == 0 ? 0 : m.V.Length > 1 && m.Key.StartsWith("adds") ? (m.V[0] + m.V[1]) / 2 : m.V[0]; }
    static readonly Regex Dull = new Regex(
        @"light radius|stun|attribute requirement|thorns|accuracy|bleeding|poison|ignite|freeze|\bshock|flask|mana regeneration|life regeneration|per enemy killed|leech|charm|to (strength|dexterity|intelligence)$");

    // Lists the item's other mods on the trade page too, switched off, so any of them can be ticked by hand.
    static void Rest(Item it, IDictionary<string, object> q) {
        var groups = q["stats"] as List<object>;
        if (groups == null || groups.Count == 0) return;
        var and = (List<object>)((Dictionary<string, object>)groups[0])["filters"];
        var have = new HashSet<string>();
        foreach (Dictionary<string, object> g in groups)
            foreach (Dictionary<string, object> f in (List<object>)g["filters"]) have.Add((string)f["id"]);
        int n = 0;
        foreach (var m in it.Mods.Where(m => it.Explicit(m) && TradeIds.ContainsKey(m.Key))) {
            var ids = Ids(m.Key).Split(',');
            if (ids.Any(have.Contains) || n >= 8) continue;
            have.Add(ids[0]);
            var f = SF(ids[0], m.V.Length == 1 && !Regex.IsMatch(m.Key, "reduced|less") ? m.V[0] * 0.85 : 0);
            f["disabled"] = true;
            and.Add(f);
            n++;
        }
    }
    static string U(string league, IDictionary<string, object> q) {
        // the same shape on every link
        if (!q.ContainsKey("filters")) q["filters"] = new Dictionary<string, object>();
        if (!q.ContainsKey("stats")) q["stats"] = Stats();
        var body = new Dictionary<string, object> { { "query", q }, { "sort", new Dictionary<string, object> { { "price", "asc" } } } };
        return "https://www.pathofexile.com/trade2/search/poe2/" + Uri.EscapeDataString(league) +
            "?q=" + Uri.EscapeDataString(new JavaScriptSerializer().Serialize(body));
    }
    static Dictionary<string, object> Q() {
        return new Dictionary<string, object> { { "status", new Dictionary<string, object> { { "option", "securable" } } } };
    }
    static Dictionary<string, object> Opt(string o) { return new Dictionary<string, object> { { "option", o } }; }
    static Dictionary<string, object> Min(double v) { return new Dictionary<string, object> { { "min", v } }; }
    static Dictionary<string, object> Fil(Dictionary<string, object> f) { return new Dictionary<string, object> { { "filters", f } }; }
    static string Ids(string key) {
        string v;
        return TradeIds.TryGetValue(key, out v) ? v : null;
    }
    // Some mods have two trade IDs (on the item itself, or on the character). Those are searched as "either one".
    static void AddStat(List<object> and, List<object> groups, string ids, double min) {
        var a = ids.Split(',');
        if (a.Length == 1) {
            and.Add(SF(a[0], min));
            return;
        }
        groups.Add(new Dictionary<string, object> { { "type", "count" }, { "value", Min(1) },
            { "filters", a.Select(x => (object)SF(x, min)).ToList() } });
    }
    static Dictionary<string, object> SF(string id, double min) {
        return new Dictionary<string, object> { { "id", id },
            { "value", Math.Floor(min) > 0 ? Min(Math.Floor(min)) : new Dictionary<string, object>() }, { "disabled", false } };
    }

    // Corrupted copies are cheaper, so an item that isn't corrupted is only compared with others that aren't.
    static void Same(Item it, Dictionary<string, object> filters) {
        if (!it.Corrupted)
            filters["misc_filters"] = Fil(new Dictionary<string, object> { { "corrupted", Opt("false") } });
        else if (!it.Twice)
            filters["misc_filters"] = Fil(new Dictionary<string, object> { { "twice_corrupted", Opt("false") } });
    }
    static List<object> Stats(params object[] and) {
        return new List<object> { new Dictionary<string, object> { { "type", "and" }, { "filters", and.ToList() } } };
    }

    static string RareUrl(Item it, Slot sl, Dictionary<string, double> tot, List<Stat> hits, HashSet<Mod> used, string league, bool noMs,
        string type = "", List<Mod> pick = null) {
        var q = Q();
        var stats = new List<object>();
        var groups = new List<object>();
        var eq = new Dictionary<string, object>();
        int n = 0;
        bool blue = it.Rarity == "Magic" && sl != null;
        if (blue)
            foreach (var m in it.Mods.Where(m => it.Explicit(m) && TradeIds.ContainsKey(m.Key) && !Dull.IsMatch(m.Key))
                         .OrderBy(m => m.Tier == 0 ? 99 : m.Tier)
                         .Take(2)) {
                AddStat(stats, groups, Ids(m.Key), Val(m) <= 10 ? Val(m) : Val(m) * 0.95);
                n++;
            }
        else
            foreach (var h in hits.OrderByDescending(x => tot[x.Id] / x.Good)) {
                if (n >= 4) break;
                double v = tot[h.Id] * 0.85;
                if (h.Id == "life")
                    stats.Add(SF("pseudo.pseudo_total_life", v));
                else if (h.Id == "mana")
                    stats.Add(SF("pseudo.pseudo_total_mana", v));
                else if (h.Id == "res")
                    stats.Add(SF("pseudo.pseudo_total_elemental_resistance", v));
                else if (h.Id == "chaos")
                    stats.Add(SF("pseudo.pseudo_total_chaos_resistance", v));
                else if (h.Id == "dps")
                    eq["dps"] = Min(Math.Floor(tot["dps"] * 0.9));
                else if (h.Id == "def") {
                    double qs = it.QScale * 0.9;
                    if (it.Prop("Energy Shield") > 0) eq["es"] = Min(Math.Floor(it.Prop("Energy Shield") * qs));
                    if (it.Prop("Runic Ward") > 0) eq["ward"] = Min(Math.Floor(it.Prop("Runic Ward") * 0.9));
                    if (it.Prop("Armour") > 0) eq["ar"] = Min(Math.Floor(it.Prop("Armour") * qs));
                    if (it.Prop("Evasion Rating") > 0) eq["ev"] = Min(Math.Floor(it.Prop("Evasion Rating") * qs));
                } else {
                    var best = it.Mods.Where(m => it.Explicit(m) && Feeds(it, m, h.Id) && TradeIds.ContainsKey(m.Key))
                                   .OrderByDescending(m => m.V.Length > 0 ? m.V[0] : 0)
                                   .FirstOrDefault();
                    if (best == null) continue;
                    double b = Val(best);
                    AddStat(stats, groups, Ids(best.Key), h.Id == "lvl" || h.Id == "ms" ? b : b * 0.85);
                }
                n++;
            }
        if ((n == 0 || sl == null) && it.Class != "Waystones")
            foreach (var m in pick != null ? pick.Where(m => TradeIds.ContainsKey(m.Key)).Take(3)
                                           : it.Mods.Where(m => it.Explicit(m) && TradeIds.ContainsKey(m.Key) && !Dull.IsMatch(m.Key))
                                                 .OrderBy(m => m.Tier == 0 ? 99 : m.Tier)
                                                 .ThenByDescending(m => m.Roll)
                                                 .Take(3))
                AddStat(stats, groups, Ids(m.Key), m.V.Length == 1 ? Val(m) * 0.85 : 0);
        groups.Insert(0, new Dictionary<string, object> { { "type", "and" }, { "filters", stats } });
        if (noMs)
            groups.Add(new Dictionary<string, object> { { "type", "not" },
                { "filters", new List<object> { SF("explicit.stat_2250533757", 0) } } });
        q["stats"] = groups;
        var tf = new Dictionary<string, object> { { "rarity", Opt(blue ? "magic" : "nonunique") } };
        if (blue && it.ILvl >= 80) tf["ilvl"] = Min(it.ILvl >= 82 ? 82 : 80);
        string cat = sl != null ? sl.Cat : it.Class == "Charms" ? "flask.charm" : null;
        var ws = Regex.Match(it.Base + " " + it.Name, @"Waystone \(Tier \d+\)");
        if (cat != null)
            tf["category"] = Opt(cat);
        else if (ws.Success)
            q["type"] = ws.Value;
        else if (type != "")
            q["type"] = type;
        else if (it.Rarity != "Magic" || Bases.ContainsKey(it.Base))
            q["type"] = it.Base;
        var f = new Dictionary<string, object> { { "type_filters", Fil(tf) } };
        if (eq.Count > 0) f["equipment_filters"] = Fil(eq);
        Same(it, f);
        q["filters"] = f;
        Rest(it, q);
        return U(league, q);
    }

    // One scale for everything, so the headline always matches the price.
    public static void Worth(Result r, PriceBook pb, double ex) {
        r.Ex = ex;
        double d = pb.DivEx > 0 ? pb.DivEx : 300, c = pb.ChaosEx > 0 ? pb.ChaosEx : 12;
        if (ex >= d * 0.5) {
            r.Tone = Tone.High;
            r.Verdict = "VALUABLE";
        } else if (ex >= c) {
            r.Tone = Tone.Maybe;
            r.Verdict = ex >= c * 5 ? "GOOD SALE" : "DECENT SALE";
        } else {
            r.Tone = Tone.Low;
            r.Verdict = ex >= 3 ? "SMALL SALE" : "LOW VALUE";
        }
    }
    // Whatever the estimate, an item without the thing buyers look for first isn't called valuable.
    public static void Cap(Result r) {
        if (r.Miss != "" && r.Verdict == "VALUABLE") {
            r.Tone = Tone.Maybe;
            r.Verdict = "CHECK BEFORE SELLING";
            if (!r.Lines.Any(l => l.Text.EndsWith("Check the listings first.")))
                r.Lines.Add(new Line('i', "The estimate is high for something missing " + r.Miss + ". Check the listings first."));
        }
    }
    // "8 to 120 exalted" becomes "Start at 120 exalted", with the low end underneath: one number to type in.
    public static string Start(Result r, string span, Money top) {
        var m = Regex.Match(span, @"^(\S+) to (\S+) (\w+)$");
        if (!m.Success) return "";
        r.Ask = top;
        r.Price = "Start at " + m.Groups[2].Value + " " + m.Groups[3].Value;
        r.Drop = "Could be as low as " + m.Groups[1].Value + " " + m.Groups[3].Value;
        r.Sure = "Rough guess";
        return m.Groups[2].Value + " " + m.Groups[3].Value;
    }
    // If the item already has a price on it, compare that with the estimate.
    public static void CheckAsk(Result r, Item it, PriceBook pb, double lo, double hi) {
        r.Lines.RemoveAll(l => l.Text.StartsWith("You're asking "));
        if (it.AskN <= 0 || lo <= 0) return;
        double rate = it.AskCur == "divine" ? pb.DivEx : it.AskCur == "chaos" ? pb.ChaosEx : it.AskCur == "exalted" ? 1 : 0;
        if (rate <= 0) return;
        double ask = it.AskN * rate;
        string t = "You're asking " + it.AskN.ToString("0.##", CultureInfo.InvariantCulture) + " " + it.AskCur;
        r.Lines.Insert(0,
            ask<lo * 0.7 ? new Line('-', t + ". That looks too low.") : ask> hi * 1.5
                ? new Line('i', t + ", which is well above the estimate.")
                : new Line('+', t + ", which fits the estimate."));
    }
    static string Source(Price p) {
        double h = (DateTime.Now - p.At).TotalHours;
        return "poe.ninja" + (h > 6 ? ", " + (int)h + " hours old" : "");
    }
    static string NoPrices(PriceBook pb, string other) {
        return !pb.Empty ? other
            : pb.Busy    ? "Prices are still downloading. Try again in a few seconds."
                         : "No prices loaded yet. " + pb.Error;
    }

    public static Result Check(Item it, PriceBook pb, string league) {
        var r = new Result { Title = it.Name,
            Sub = (it.Base != it.Name ? it.Base + "  -  " : "") + (it.Rarity == "Gem" || it.Rarity == "Currency" ? "" : it.Rarity + " ") +
                it.Class,
            Rarity = it.Rarity, Base = it.Base != it.Name ? it.Base : it.Class };
        if (it.Rarity == "Unique") return Unique(it, pb, league, r);
        var ex = it.Rarity == "Rare" || it.Rarity == "Magic" ? null : pb.Exchange(it.Name) ?? pb.Exchange(it.Base);
        if (ex != null) {
            // a Chaos Orb is never shown as "1 chaos"
            double tot = ex.Value * it.Stack;
            Worth(r, pb, pb.In(tot, "exalted"));
            r.Sure = pb.In(ex.Volume, "divine") < 5 ? "Rough guess" : "Market price";
            r.Price = pb.Fmt(tot);
            foreach (var c in new[] { "divine", "chaos", "exalted" })
                if (ex.LowName == c + " orb" && r.Price.EndsWith(" " + c)) {
                    string other = c == "chaos" ? "exalted" : "chaos";
                    r.Price = PriceBook.F(pb.In(tot, other)) + " " + other;
                }
            r.Amount = r.Price;
            r.Price += it.Stack > 1 ? " for all " + it.Stack : " each";
            Convert3(r, ex, it.Stack, pb);
            r.Lines.Add(new Line('i', "Sell on the Currency Exchange. " + Trend(ex)));
            if (pb.In(ex.Volume, "divine") < 5) r.Lines.Add(new Line('i', "Very few of these trade, so the price is shaky."));
            r.Source = Source(ex);
            return r;
        }
        if (it.Rarity == "Gem") return Gem(it, pb, league, r);
        var tab = pb.Tablet(it);
        if (tab != null) return Tablet(it, tab, pb, league, r);
        if (it.Unid && it.Class != "Waystones") {
            r.Tone = Tone.Info;
            r.Verdict = "IDENTIFY IT FIRST";
            r.Lines.Add(new Line('i', "The mods decide the price, and they're still hidden."));
            return r;
        }
        if (it.Name.StartsWith("Prospero's Coin")) return Coin(it, league, r);
        if (it.Class == "Waystones" || Regex.IsMatch(it.Base + " " + it.Name, @"Waystone \(Tier \d+\)")) return Waystone(it, league, r);
        if (Regex.IsMatch(it.Class, "Flasks|Charms")) return Vial(it, pb, league, r);
        if (it.Class == "Relics" || Regex.IsMatch(it.Name, " Relic( |$)")) return Relic(it, league, r);
        if (Regex.IsMatch(it.Name, "Barya$|^Inscribed Ultimatum$")) return Trial(it, league, r);
        if (it.Rarity == "Rare" || it.Rarity == "Magic") return Rare(it, pb, league, r);
        if (it.Rarity == "Normal" && SlotFor(it.Class) != null) return White(it, pb, league, r);
        r.Tone = Tone.Info;
        r.Verdict = "CHECK THE LISTINGS";
        r.Lines.Add(new Line('i', NoPrices(pb, "Nobody publishes a price for this one. The listings are the best guide.")));
        var q = Q();
        var ws = Regex.Match(it.Base, @"Waystone \(Tier \d+\)");
        q["type"] = ws.Success ? ws.Value : it.Base;
        var f = new Dictionary<string, object> { { "type_filters", Fil(new Dictionary<string, object>()) } };
        Same(it, f);
        q["filters"] = f;
        q["stats"] = Stats();
        r.Url = U(league, q);
        return r;
    }
    // What one is worth in each main currency, and how many it takes to buy one of them. Buying rounds up, because you can't trade part of an orb.
    static void Convert3(Result r, Price ex, int stack, PriceBook pb) {
        string me = ex.LowName;
        var rows = new List<string[]>();
        foreach (var c in new[] { "divine", "chaos", "exalted" }) {
            if (me == c + " orb") continue;
            double v = pb.In(ex.Value, c);
            if (v <= 0) continue;
            double need = 1 / v;
            string name = char.ToUpperInvariant(c[0]) + c.Substring(1),
                   n = v >= 0.995 ? "Just 1" : Math.Ceiling(need - 0.005).ToString("#,0", CultureInfo.InvariantCulture);
            rows.Add(stack > 1 ? new[] { name, Small(v), Small(v * stack), n } : new[] { name, Small(v), n });
        }
        if (rows.Count == 0) return;
        r.Table.Add(stack > 1 ? new[] { "", "1 is worth", "Your " + stack.ToString("#,0", CultureInfo.InvariantCulture), "To get 1" }
                              : new[] { "", "1 is worth", "To get 1" });
        r.Table.AddRange(rows);
    }
    static string Small(double v) {
        if (v >= 100) return v.ToString("#,0", CultureInfo.InvariantCulture);
        if (v >= 10) return v.ToString("0.#", CultureInfo.InvariantCulture);
        if (v >= 1) return v.ToString("0.##", CultureInfo.InvariantCulture);
        if (v < 0.0001) return "under 0.0001";
        // two meaningful digits, like 0.0034
        int d = (int)Math.Ceiling(-Math.Log10(v)) + 1;
        return v.ToString("0." + new string('#', Math.Min(6, d)), CultureInfo.InvariantCulture);
    }
    static string Trend(Price p) {
        double c = p.Change;
        return Math.Abs(c) < 10 ? "Price is steady this week."
                                : (c > 0 ? "Up " : "Down ") + Math.Abs(c).ToString("#,0", CultureInfo.InvariantCulture) + "% this week" +
                (c < 0 && p.Recent <= -5         ? " and still falling."
                        : c > 0 && p.Recent >= 5 ? " and still rising."
                                                 : ".");
    }

    // White items sell as something to craft on, or to gamble on with an Orb of Chance.
    static readonly Dictionary<string, string> Gamble = new Dictionary<string, string> { { "Heavy Belt", "Headhunter" },
        { "Utility Belt", "Mageblood" }, { "Stellar Amulet", "Astramentis" } };
    static Result White(Item it, PriceBook pb, string league, Result r) {
        int so = it.Sockets('S'), norm = NormalSockets(it.Class);
        double ql = it.Prop("Quality");
        bool jewel = it.Class == "Rings" || it.Class == "Amulets" || it.Class == "Belts", extra = norm > 0 && so > norm, over = ql > 20,
             top = TopBase(it.Base);
        string un;
        Price win = !it.Fixed && Gamble.TryGetValue(it.Base, out un)
            ? pb.Uniques(un, it.Base).OrderByDescending(p => p.Value).FirstOrDefault()
            : null;
        if (win != null && pb.In(win.Value, "divine") < 5) win = null;
        var big = win != null || it.Fixed
            ? null
            : pb.UniquesOnBase(it.Base).FirstOrDefault(p => pb.SameBase(p, it.Base) && pb.In(p.Value, "divine") >= 20);
        r.Tone = Tone.Low;
        r.Verdict = "LOW VALUE";
        Action maybe = () => {
            if (r.Tone == Tone.Low) {
                r.Tone = Tone.Maybe;
                r.Verdict = "CHECK THE LISTINGS";
            }
        };
        if (extra || over || it.Exceptional) {
            r.Tone = Tone.High;
            r.Verdict = "DON'T SELL THIS CHEAP";
            if (extra) r.Lines.Add(new Line('+', so + " sockets. The usual number is " + norm + "."));
            if (over) r.Lines.Add(new Line('+', ql.ToString("0") + "% quality. The usual limit is 20%."));
            if (!extra && !over) r.Lines.Add(new Line('+', "Exceptional base."));
            r.Lines.Add(new Line('i', "Crafters pay extra for these, so check the listings before you price it."));
        }
        if (win != null) {
            maybe();
            r.Lines.Add(new Line('+', "People buy plain ones to gamble for a " + win.Name + " (" + pb.Fmt(win.Value) + ")."));
        }
        if (it.ILvl >= 80 && (top || jewel)) {
            maybe();
            r.Lines.Add(new Line('+',
                "Item level " + it.ILvl + (jewel ? ". Crafters want 80 or higher." : " on one of the best bases. Crafters buy these.")));
        }
        if (it.SkillLv >= 20) {
            maybe();
            r.Lines.Add(new Line('+', "Comes with level " + it.SkillLv + " " + it.Skill + "."));
        }
        if (big != null) {
            maybe();
            r.Lines.Add(
                new Line('i', big.Name + " (" + pb.Fmt(big.Value) + ") uses this base, so plain ones may sell to people trying for it."));
        }
        if (r.Tone == Tone.High && it.ILvl > 0 && it.ILvl < 75)
            r.Lines.Add(new Line('-', "Item level " + it.ILvl + " is low, which cuts the price."));
        if (r.Tone == Tone.Low)
            r.Lines.Add(
                new Line('-', "Plain white items mostly sell at item level 80+ on the best bases, or with extra sockets or quality."));
        Locked(it, r);
        r.Lines = r.Lines.OrderBy(l => l.Kind == 'i').ToList();
        var q = Q();
        q["type"] = it.Base;
        q["stats"] = Stats();
        var tf = new Dictionary<string, object> { { "rarity", Opt("normal") } };
        int il = it.ILvl >= 82 ? 82 : it.ILvl >= 80 ? 80 : it.ILvl >= 75 ? 75 : 0;
        if (il > 0) tf["ilvl"] = Min(il);
        if (over) tf["quality"] = Min(ql);
        var f = new Dictionary<string, object> { { "type_filters", Fil(tf) } };
        if (extra) f["equipment_filters"] = Fil(new Dictionary<string, object> { { "rune_sockets", Min(so) } });
        Same(it, f);
        q["filters"] = f;
        r.Url = U(league, q);
        return r;
    }

    static Result Gem(Item it, PriceBook pb, string league, Result r) {
        int lv = (int)it.Prop("Level"), so = it.Sockets('G');
        double ql = it.Prop("Quality");
        var orb = pb.Exchange("Perfect Jeweller's Orb");
        if (lv >= 19) r.Lines.Add(new Line('+', "Level " + lv + "."));
        if (ql >= 16) r.Lines.Add(new Line('+', ql.ToString("0") + "% quality."));
        if (so >= 5)
            r.Lines.Add(
                new Line('+', so + " sockets." + (orb != null ? " The orb for the fifth costs about " + pb.Fmt(orb.Value) + "." : "")));
        if (r.Lines.Count > 0) {
            r.Tone = Tone.Maybe;
            r.Verdict = "CHECK THE LISTINGS";
        } else {
            r.Tone = Tone.Low;
            r.Verdict = "PROBABLY LOW VALUE";
            r.Lines.Add(new Line('-', "Buyers mostly look for level 19+, 16%+ quality or 5 sockets."));
        }
        Locked(it, r);
        var q = Q();
        q["type"] = it.Name;
        q["stats"] = Stats();
        var f = new Dictionary<string, object>();
        Same(it, f);
        var mf = f.ContainsKey("misc_filters") ? (Dictionary<string, object>)((Dictionary<string, object>)f["misc_filters"])["filters"]
                                               : new Dictionary<string, object>();
        if (lv >= 19) mf["gem_level"] = Min(lv);
        if (so >= 5) mf["gem_sockets"] = Min(so);
        f["misc_filters"] = Fil(mf);
        if (ql >= 16) f["type_filters"] = Fil(new Dictionary<string, object> { { "quality", Min(ql) } });
        q["filters"] = f;
        r.Url = U(league, q);
        return r;
    }

    static Result Tablet(Item it, Price p, PriceBook pb, string league, Result r) {
        double ex = pb.In(p.Value, "exalted");
        Worth(r, pb, ex);
        r.Ask = pb.Quote(p.Value);
        r.Price = "List for about " + pb.Ask(p.Value);
        r.Sure = p.Listings < 10 ? "Rough guess" : it.Rarity == "Normal" ? "Market price" : "Average price";
        bool plain = it.Rarity == "Normal";
        if (!plain)
            r.Lines.Add(new Line('i',
                "poe.ninja's average for a " + it.Rarity.ToLowerInvariant() + " " + p.Base + " is " + pb.Ask(p.Value) +
                    ". Mods can move yours up or down."));
        if (p.Listings < 10) r.Lines.Add(new Line('i', "Only " + p.Listings + " listed, so the price is shaky."));
        AddDrop(r, pb, p.Value);
        r.Lines.Add(new Line('i', Trend(p)));
        Locked(it, r);
        if (plain) r.Source = Source(p);
        CheckAsk(r, it, pb, ex, ex);
        if (plain) {
            var q = Q();
            q["type"] = p.Base;
            q["stats"] = Stats();
            var f =
                new Dictionary<string, object> { { "type_filters", Fil(new Dictionary<string, object> { { "rarity", Opt("normal") } }) } };
            Same(it, f);
            q["filters"] = f;
            r.Url = U(league, q);
        } else
            r.Url = RareUrl(it, null, new Dictionary<string, double>(), new List<Stat>(), new HashSet<Mod>(), league, false, p.Base);
        return r;
    }
    static void AddDrop(Result r, PriceBook pb, double v) {
        string d = Coins.DropLine(pb.Ask(v), pb.DivEx, pb.ChaosEx);
        if (r.Price.StartsWith("List for about ")) r.Drop = d;
    }
    static void Locked(Item it, Result r) {
        if (it.Hidden > 0)
            r.Lines.Add(new Line('i',
                it.Hidden + " of its mods " + (it.Hidden == 1 ? "is" : "are") + " still hidden. Revealing " +
                    (it.Hidden == 1 ? "it" : "them") + " can change the price a lot."));
        if (it.Fixed)
            r.Lines.Add(new Line('i',
                (it.Corrupted         ? "Corrupted"
                        : it.Mirrored ? "Mirrored"
                                      : "Sanctified") +
                    ", so buyers can't improve it."));
    }

    static Result Unique(Item it, PriceBook pb, string league, Result r) {
        if (it.Unid) {
            var c = pb.UniquesOnBase(it.Base).GroupBy(p => p.Name).Select(g => g.First()).ToList();
            r.Tone = Tone.Info;
            r.Verdict = "IDENTIFY IT FIRST";
            if (c.Count > 0) {
                r.Lines.Add(new Line('i', c.Count == 1 ? "The only unique poe.ninja lists on this base:" : "Uniques on this base:"));
                foreach (var p in c.Take(5)) r.Lines.Add(new Line('i', p.Name + ": " + pb.Fmt(p.Value)));
                if (pb.In(c[0].Value, "divine") >= 1) r.Tone = Tone.High;
            }
            return r;
        }
        var m = pb.Uniques(it.Name, it.Base);
        if (m.Any(p => p.Corrupted == it.Corrupted)) m = m.Where(p => p.Corrupted == it.Corrupted).ToList();
        bool varies = m.Any(p => p.Varies || (p.Always + p.Random == 0 && it.Mods.Any(x => x.Kind == "unique")));
        var own = new List<Mod>();
        var groups = Stats();
        if (varies) {
            own = it.Mods
                      .Where(x => x.Kind != "rune" && x.Kind != "enchant" && x.Kind != "implicit" &&
                              !m.Any(p => p.Fixed.Contains(PriceBook.ModKey(x.Text))))
                      .ToList();
            if (own.Any(x => TradeIds.ContainsKey(x.Key))) own = own.Where(x => TradeIds.ContainsKey(x.Key)).ToList();
            // most of its mods have to match, so there's something to compare with
            var ids = own.Where(x => TradeIds.ContainsKey(x.Key)).Take(5).ToList();
            if (ids.Count > 0)
                groups.Add(new Dictionary<string, object> { { "type", "count" },
                    { "value", Min(ids.Count <= 2 ? ids.Count : (ids.Count + 2) / 2) },
                    { "filters",
                        ids.SelectMany(x => Ids(x.Key).Split(',').Select(id => (object)SF(id,
                                                                             x.V.Length != 1    ? 0
                                                                                 : x.V[0] <= 10 ? x.V[0]
                                                                                                : x.V[0] * 0.85)))
                            .ToList() } });
        }
        var q = Q();
        q["name"] = it.Name;
        q["type"] = it.Base;
        q["stats"] = groups;
        var f = new Dictionary<string, object>();
        Same(it, f);
        q["filters"] = f;
        r.Url = U(league, q);
        if (m.Count == 0) {
            r.Tone = Tone.Info;
            r.Verdict = "NO PRICE FOUND";
            r.Lines.Add(new Line('i', NoPrices(pb, "It may be rare or new. Check live listings before selling.")));
            return r;
        }
        double lo = pb.In(m.Min(p => p.Value), "exalted"), hi = pb.In(m.Max(p => p.Value), "exalted");
        int lst = m.Sum(p => p.Listings);
        Worth(r, pb, hi);
        if (varies) {
            r.Ask = pb.Quote(m[0].Value);
            r.Price = "Average: " + pb.Ask(m[0].Value);
            r.Sure = "Average price";
            if (r.Tone == Tone.Low) {
                r.Tone = Tone.Maybe;
                r.Verdict = "CHECK THE LISTINGS";
            }
            r.Lines.Add(new Line(
                '-', "Copies of this unique come with different mods, so yours could be worth far more or less than the average."));
            foreach (var x in own.Take(5)) r.Lines.Add(new Line('i', "Yours: " + x.Text));
            if (own.Any(x => TradeIds.ContainsKey(x.Key)))
                r.Lines.Add(new Line('i',
                    "The button below finds copies with " +
                        (own.Count > 2           ? "most of these mods."
                                : own.Count == 2 ? "both mods."
                                                 : "that mod.")));
        } else {
            Money top;
            string span = Coins.Span(lo, hi, pb.DivEx, pb.ChaosEx, ' ', out top);
            r.Ask = pb.Quote(m[0].Value);
            r.Price = "List for about " + pb.Ask(m[0].Value);
            r.Sure = lst < 10 ? "Rough guess" : "Market price";
            if (hi > lo * 1.3) Start(r, span, top);
            if (hi > lo * 1.3) r.Lines.Add(new Line('i', "This unique has " + m.Count + " versions with different prices."));
            var rolls = it.Mods.Where(x => x.Roll >= 0 && x.Kind != "rune" && x.Kind != "enchant").ToList();
            if (rolls.Count > 0) {
                double avg = rolls.Average(x => x.Roll);
                if (avg >= 0.8) {
                    r.Lines.Add(new Line('+', "High rolls (" + (avg * 100).ToString("0") + "% of max). It may sell for more than this."));
                    if (r.Tone == Tone.Low) {
                        r.Tone = Tone.Maybe;
                        r.Verdict = "CHECK THE LISTINGS";
                    }
                } else if (avg <= 0.3)
                    r.Lines.Add(new Line('-', "Low rolls (" + (avg * 100).ToString("0") + "% of max). Price it a bit below this."));
                else
                    r.Lines.Add(new Line('i', "Average rolls (" + (avg * 100).ToString("0") + "% of max)."));
            }
            var shard = m[0].Type == "UniqueWeapons" || m[0].Type == "UniqueArmours" || m[0].Type == "UniqueAccessories"
                ? pb.Exchange("Chance Shard")
                : null;
            if (shard != null && !it.Fixed && r.Tone == Tone.Low && hi < pb.In(shard.Value, "exalted") * 1.5)
                r.Lines.Add(new Line('+', "Easier: disenchant it. The Chance Shard sells for about " + pb.Fmt(shard.Value) + "."));
        }
        if (it.Corrupted && !m.Any(p => p.Corrupted)) r.Lines.Add(new Line('i', "Yours is corrupted, which can change the price a lot."));
        if (it.Hidden > 0) Locked(it, r);
        AddDrop(r, pb, m[0].Value);
        r.Lines.Add(new Line('i', Trend(m[0])));
        if (lst < 10) r.Lines.Add(new Line('i', "Only " + lst + " listed, so the price is shaky."));
        r.Source = Source(m[0]);
        if (!varies) CheckAsk(r, it, pb, lo, hi);
        return r;
    }

    static string DefText(Item it) {
        var p = new List<string>();
        foreach (var k in new[] { "Armour", "Evasion Rating", "Energy Shield", "Runic Ward" })
            if (it.Prop(k) > 0) p.Add(it.Prop(k).ToString("0") + " " + (k == "Evasion Rating" ? "evasion" : k.ToLowerInvariant()));
        return string.Join(", ", p.ToArray());
    }
    static string V(Stat s, double v) {
        string n = v.ToString(s.Id == "basecrit" ? "0.#" : "0", CultureInfo.InvariantCulture);
        return s.Id == "dps"                                                                            ? n + " total DPS"
            : s.Id == "life" || s.Id == "mana" || s.Id == "spirit" || s.Id == "attr"                    ? "+" + n + " " + s.Label
            : s.Id == "lvl" || s.Id == "tlimit"                                                         ? "+" + n + " " + s.Label
            : s.Id == "eflat" || s.Id == "pflat" || s.Id == "charm" || s.Id == "jdef" || s.Id == "jarm" ? n + " " + s.Label
                                                                                                        : n + "% " + s.Label;
    }

    // When one mod supplies the whole stat, say which tier it is (1 is best) and where it rolled inside that tier.
    static string Grade(Item it, string id) {
        if (id == "dps" || id == "def") return "";
        var src = it.Mods.Where(m => m.Kind != "rune" && m.Kind != "enchant" && Feeds(it, m, id)).ToList();
        if (src.Count != 1 || src[0].Tier == 0) return "";
        double r = src[0].Roll;
        return " (tier " + src[0].Tier + (r < 0 ? "" : r <= 0.34 ? ", low roll" : r >= 0.67 ? ", high roll" : "") + ")";
    }

    public static string Audit(string cls, string text) {
        var it = Item.Parse("Item Class: " + cls + "\nRarity: Rare\nX\nY\n--------\nItem Level: 82\n--------\n" + text);
        var sl = SlotFor(cls);
        var t = new Dictionary<string, double>();
        var u = new HashSet<Mod>();
        foreach (var m in it.Mods) Feed(it, m, t, u);
        var g = sl.Stats.Where(x => t.ContainsKey(x.Id))
                    .Select(x => x.Id + ":" +
                            (t[x.Id] >= x.Great         ? 2
                                    : t[x.Id] >= x.Good ? 1
                                                        : 0))
                    .ToArray();
        string ids = string.Join(",", it.Mods.Select(m => TradeIds.ContainsKey(m.Key) ? "id" : "NOID").Distinct().ToArray());
        return (g.Length > 0                                   ? string.Join(" ", g)
                       : it.Mods.All(m => u.Contains(m))       ? "indirect"
                       : it.Mods.Any(m => Dull.IsMatch(m.Key)) ? "dull"
                                                               : "unscored") +
            "\t" + ids + "\t" + string.Join(" ", t.Keys.Where(k => !sl.Stats.Any(x => x.Id == k)).ToArray());
    }

    // One plain crafting suggestion with the basic orbs, only when the answer is clear. Runs again once a price is known.
    public static void Craft(Result r, Item it, PriceBook pb) {
        r.Craft = r.CraftSub = "";
        r.CraftYes = false;
        int n = it.Prefixes + it.Suffixes;
        if (n == 0 || it.Unid || it.Hidden > 0 || SlotFor(it.Class) == null) return;
        Func<string[], string> cost = o => {
            double t = 0;
            foreach (var x in o) {
                var p = pb.Exchange(x);
                if (p == null) return "";
                t += pb.In(p.Value, "exalted");
            }
            return " Costs about " + PriceBook.F(t) + " exalted";
        };
        if (it.Rarity == "Magic") {
            if (it.Fixed || r.TopMods == 0 || it.ILvl < 80) return;
            r.CraftYes = true;
            if (n == 1) {
                r.Craft = "Good base: Augmentation, then Regal";
                r.CraftSub = "Adds 2 random mods." + cost(new[] { "Orb of Augmentation", "Regal Orb" });
            } else {
                r.Craft = "Good base: 1 Regal Orb";
                r.CraftSub = "Makes it rare and adds 1 random mod." + cost(new[] { "Regal Orb" });
            }
            return;
        }
        if (it.Rarity != "Rare") return;
        bool rich = r.Tone == Tone.High, full = n >= 6;
        if (it.Fixed || full) {
            if (rich) {
                r.Craft = "No, sell it as it is";
                r.CraftSub = it.Fixed ? (it.Corrupted         ? "Corrupted"
                                                : it.Mirrored ? "Mirrored"
                                                              : "Sanctified") +
                        ", so it can't be changed"
                                      : "No room left to add a mod";
            }
            return;
        }
        if (!r.Fits || r.GoodMods < 2 || (it.ILvl > 0 && it.ILvl < 65) || (r.Ex > 0 && r.Ex < 1)) return;
        r.CraftYes = true;
        r.Craft = rich ? "Sell it, or gamble 1 Exalted Orb" : "Worth a gamble: 1 Exalted Orb";
        r.CraftSub = "Adds 1 random " +
            (it.Prefixes >= 3          ? "suffix"
                    : it.Suffixes >= 3 ? "prefix"
                                       : "mod") +
            "." + cost(new[] { "Exalted Orb" });
    }

    static string Want(Item it, Slot sl, Dictionary<string, double> tot, Dictionary<string, double> full, string forLv) {
        Func<string, string> g = id => sl.Stats.First(x => x.Id == id).Good.ToString("0");
        if (it.Class == "Amulets" && full.Count > 0)
            return "Missing +" + g("lvl") + " skill levels, " + g("spirit") + "+ Spirit or " + g("life") + "+ life, which is what's good" +
                forLv + ".";
        if (it.Class != "Body Armours" || !tot.ContainsKey("def") || tot["def"] <= 0) return "";
        double k = sl.Stats.First(x => x.Id == "def").Good / tot["def"];
        var p = new List<string>();
        foreach (var n in new[] { "Armour", "Evasion Rating", "Energy Shield", "Runic Ward" })
            if (it.Prop(n) > 0) {
                double v = it.Prop(n) * k;
                p.Add((v >= 200 ? Math.Round(v / 10) * 10 : Math.Round(v)).ToString("0") + "+ " +
                    (n == "Evasion Rating" ? "evasion" : n.ToLowerInvariant()));
            }
        return "Only " + DefText(it) + ". " +
            (full.ContainsKey("def") ? "A good one with this base and item level " + it.ILvl + " has about " : "Buyers want about ") +
            string.Join(", ", p.ToArray()) + ".";
    }
    // ---- One clear thing to do with the item. ----
    static double Worth1(PriceBook pb, string orb) {
        var p = pb.Exchange(orb);
        return p == null ? 0 : pb.In(p.Value, "exalted");
    }
    // What breaking the item down gives: quality pays one orb per 5%, sockets one Artificer's Shard each, a rare one Regal Shard (two with six mods), a unique one Chance Shard. Ten shards make an orb.
    static void Scrap(Item it, PriceBook pb, out string act, out string big, out string what, out double val) {
        act = "Vendor";
        big = "";
        what = "";
        val = 0;
        bool caster = it.Class == "Wands" || it.Class == "Staves" || it.Class == "Sceptres",
             gear = SlotFor(it.Class) != null && !Regex.IsMatch(it.Class, "Rings|Amulets|Belts|Quivers"),
             arm = gear && (MaxDef.ContainsKey(DefKey(it.Class)));
        int units = gear ? (int)(it.Prop("Quality") / 5) : 0, so = gear ? it.Sockets('S') : 0;
        string orb = arm ? "Armourer's Scrap"
            : caster     ? "Arcanist's Etcher"
                         : "Blacksmith's Whetstone",
               nm = arm ? "scrap"
            : caster    ? "etcher"
                        : "whetstone";
        double sv = units * Worth1(pb, orb) + so * Worth1(pb, "Artificer's Orb") / 10;
        int n = it.Rarity == "Unique" ? 1 : it.Rarity == "Rare" ? it.Prefixes + it.Suffixes >= 6 ? 2 : 1 : 0;
        double dv = it.Rarity == "Unique" ? Worth1(pb, "Orb of Chance") / 10 : n * Worth1(pb, "Regal Orb") / 10;
        if (it.Class == "Waystones") n = 0;
        if (units + so > 0 && (sv >= dv || n == 0)) {
            act = "Salvage";
            val = sv;
            what = (units > 0 ? units + " " + nm + (units == 1 ? "" : "s") : "") + (units > 0 && so > 0 ? " and " : "") +
                (so > 0 ? so + " socket shard" + (so == 1 ? "" : "s") : "");
        } else if (n > 0) {
            act = "Disenchant";
            val = dv;
            what = n + (it.Rarity == "Unique" ? " Chance" : " Regal") + " Shard" + (n == 1 ? "" : "s");
        }
        big = act == "Vendor"  ? "for gold"
            : val >= 0.95      ? PriceBook.F(Math.Round(val)) + " exalted"
            : act == "Salvage" ? units > 0 ? "under 1 ex" : so + (so == 1 ? " shard" : " shards")
                               : n + (n == 1 ? " shard" : " shards");
    }
    // min: the lowest price, in exalted, that's worth a shop slot and the wait.
    public static void Decide(Result r, Item it, PriceBook pb, double min) {
        r.Act = r.Big = r.Why = "";
        r.Low = false;
        r.Hue = 'n';
        if (it == null) return;
        Action<string, char, string, string> set = (a, h, b, w) => {
            r.Act = a;
            r.Hue = h;
            r.Big = b;
            r.Why = w;
        };
        if (r.Wait) {
            set("Checking", 'i', "", "Asking StashSage for a price...");
            return;
        }
        if (r.Verdict == "IDENTIFY IT FIRST") {
            set("Identify", 'i', "", r.Tone == Tone.High ? "It could be worth a lot" : "Its mods are still hidden");
            return;
        }
        if (r.Amount != "") {
            set("Worth", 'g', r.Amount, it.Stack > 1 ? "That's for all " + it.Stack : "For one. Sell on the Currency Exchange");
            return;
        }
        string act, big, what;
        double val;
        Scrap(it, pb, out act, out big, out what, out val);
        double ex = r.Ask == null ? 0 : r.Ask.Ex, hi = r.High == null ? 0 : r.High.Ex, half = pb.DivEx > 0 ? pb.DivEx * 0.5 : 145;
        string price = r.Ask == null ? "" : r.Ask.Text;
        bool look = r.Verdict.StartsWith("CHECK") || r.Verdict.StartsWith("DON'T") || r.Verdict == "PROBABLY WORTH SELLING" ||
            r.Verdict == "NO PRICE FOUND";
        if (it.Class == "Waystones" && !look) {
            set("Run it", 'n', "", "Too low to sell for much");
            return;
        }
        if (ex <= 0) {
            if (look) {
                set("Check", 'y', "",
                    r.Verdict.StartsWith("DON'T") ? "Could be worth a lot. Look first"
                        : r.NoPrice != ""         ? r.NoPrice
                                                  : "No set price. Look at listings first");
                return;
            }
            // no price isn't the same as worthless, and breaking an item can't be undone
            if (it.Rarity == "Rare") {
                set("Check", 'y', "", r.NoPrice != "" ? r.NoPrice : "No price for this one. Look at listings first");
                return;
            }
            set(act,
                act == "Salvage"          ? 's'
                    : act == "Disenchant" ? 'd'
                                          : 'n',
                big, what == "" ? "Not worth selling" : "Gives " + what + ". Not worth selling");
            return;
        }
        // scrapping can't be undone
        if (ex < min && hi >= Math.Min(half, Math.Max(20, min * 2))) {
            set("Check", 'y', r.High.Text + "?",
                "Other estimate: " + (r.Price.StartsWith("Under") ? "under 1 exalted" : price) + ". Look first");
            return;
        }
        if (ex >= min && ex >= val) {
            if (r.Price.StartsWith("Average"))
                set("Check", 'y', price, "That's the average. Yours has its own mods");
            else if (hi >= half && hi > ex * 2)
                set("Check", 'y', price.Replace(" ", "+ "), "Prices disagree. Look at listings first");
            else if (look || r.Sure == "Check first")
                set("Check", 'y', price, r.Miss != "" ? "Missing " + r.Miss + ". Check first" : "Look at listings first");
            else
                set("Sell", 'g', price, r.Drop != "" ? r.Drop : r.Sure);
            if (r.Lines.Any(l => l.Kind == '-' && l.Text.StartsWith("You're asking "))) {
                r.Why = r.Lines.First(l => l.Text.StartsWith("You're asking ")).Text.Replace(". That looks too low.", ". Too low!");
                r.Low = true;
            }
            return;
        }
        string sell = r.Price.StartsWith("Under") ? "under 1 exalted" : "about " + price;
        set(act,
            act == "Salvage"          ? 's'
                : act == "Disenchant" ? 'd'
                                      : 'n',
            big, ex < min ? "Only sells for " + sell : "Gives " + what + ". Sells: " + price);
    }

    // Waystones: only the top tiers sell, and then for the bonuses on them rather than the mods themselves. The cutoffs are a judgement call from guides, not prices.
    static readonly string[][] WayStats = { new[] { "Waystone Drop Chance", "waystone drop chance", "map_bonus", "100", "140" },
        new[] { "Monster Effectiveness", "monster effectiveness", "", "35", "50" },
        new[] { "Pack Size", "pack size", "map_packsize", "25", "35" }, new[] { "Item Rarity", "item rarity", "map_iir", "45", "65" },
        new[] { "Monster Rarity", "monster rarity", "", "35", "50" },
        new[] { "Rare Monsters", "more rare monsters", "map_rare_monsters", "50", "70" } };
    static Result Waystone(Item it, string league, Result r) {
        var tm = Regex.Match(it.Base + " " + it.Name, @"Waystone \(Tier (\d+)\)");
        int tier = tm.Success ? Item.Int(tm.Groups[1].Value, 1000) : 0;
        r.Base = tm.Success && it.Name != tm.Value ? tm.Value : "Waystone";
        r.Source = "No price data for waystones";
        int pts = 0;
        var mf = new Dictionary<string, object>();
        if (tier > 0) mf["map_tier"] = new Dictionary<string, object> { { "min", tier }, { "max", tier } };
        if (tier < 14) {
            r.Tone = Tone.Low;
            r.Verdict = "LOW VALUE";
            r.Lines.Add(new Line('-', "Tier " + tier + ". Buyers mostly want tier 15 and 16."));
            r.Lines.Add(new Line('i', "Run it, or combine three into the next tier at the Forgemaster's Bench."));
        } else {
            r.Lines.Add(new Line(tier >= 15 ? '+' : 'i',
                "Tier " + tier +
                    (tier == 16          ? ", which mostly comes from corrupting a tier 15."
                            : tier == 14 ? ". One step below what most buyers want."
                                         : ".")));
            foreach (var w in WayStats) {
                double v = it.Prop(w[0]);
                if (v <= 0) continue;
                double g = Item.Num(w[3]), gr = Item.Num(w[4]);
                int p = v >= gr ? 2 : v >= g ? 1 : 0;
                pts += p;
                if (p > 0) {
                    r.Lines.Add(new Line('+', (p == 2 ? "Great: " : "") + "+" + v.ToString("0") + "% " + w[1]));
                }
            }
            if (it.Unid) {
                r.Tone = Tone.Info;
                r.Verdict = "IDENTIFY IT FIRST";
                r.Lines.Add(new Line('i', "Its bonuses are still hidden."));
            } else if (it.Rarity != "Rare" && pts == 0) {
                r.Tone = Tone.Low;
                r.Verdict = "LOW VALUE";
                r.Lines.Add(new Line('i', "Plain ones mostly sell in stacks. Making it rare adds the bonuses people pay for."));
            } else if (tier >= 15 && pts >= 3) {
                r.Tone = Tone.Maybe;
                r.Verdict = "PROBABLY WORTH SELLING";
            } else if (pts >= 1) {
                r.Tone = Tone.Maybe;
                r.Verdict = "CHECK THE LISTINGS";
            } else {
                r.Tone = Tone.Low;
                r.Verdict = "PROBABLY LOW VALUE";
                r.Lines.Add(new Line('-', "None of its bonuses are high. Better to run it than sell it."));
            }
        }
        // the three bonuses that stand out most, a little under your numbers
        var q = Q();
        q["type"] = tm.Success ? tm.Value : it.Base;
        q["stats"] = Stats();
        var f =
            new Dictionary<string, object> { { "type_filters", Fil(new Dictionary<string, object> { { "rarity", Opt("nonunique") } }) } };
        foreach (var w in WayStats.Where(w => w[2] != "" && it.Prop(w[0]) > 0)
                     .OrderByDescending(w => it.Prop(w[0]) / Item.Num(w[3]))
                     .Take(3))
            mf[w[2]] = Min(Math.Floor(it.Prop(w[0]) * 0.85));
        if (mf.Count > 0) f["map_filters"] = Fil(mf);
        q["filters"] = f;
        Rest(it, q);
        r.Url = U(league, q);
        return r;
    }

    // Life flasks, mana flasks and charms. Tier 1 is the best roll.
    static readonly Regex VialGood = new Regex(
        @"charges per second|reduced charges per use|increased recovery rate|increased amount recovered|more recovery if used while on low|recovery applied instantly|^instant recovery|recover # (life|mana) when used|also grants # guard|increased duration$|chance to gain a charge");
    static Result Vial(Item it, PriceBook pb, string league, Result r) {
        bool charm = it.Class == "Charms";
        var bm = Regex.Match(it.Name, @"(\w+) (Charm|Life Flask|Mana Flask)\b");
        string bas = bm.Success ? bm.Value : it.Base;
        r.Base = bas == it.Name ? it.Class : bas;
        r.Source = "No price data for " + (charm ? "charms" : "flasks");
        double ql = it.Prop("Quality");
        var mods = it.Mods.Where(m => it.Explicit(m)).ToList();
        var good = mods.Where(m => VialGood.IsMatch(m.Key)).ToList();
        int top = good.Count(m => m.Tier > 0 && m.Tier <= 2);
        bool end = charm || Regex.IsMatch(bas, "^(Ultimate|Transcendent)");
        foreach (var m in mods.OrderBy(m => !good.Contains(m)).ThenBy(m => m.Tier))
            r.Lines.Add(new Line(good.Contains(m) ? m.Tier > 0 && m.Tier <= 2 ? '+' : 'i' : '-',
                (good.Contains(m) ? m.Tier > 0 && m.Tier <= 2 ? "Top mod: " : "Useful: " : "Not in demand: ") + m.Text +
                    (m.Tier > 0 ? " (tier " + m.Tier + ")" : "")));
        if (!charm && !end) r.Lines.Add(new Line('-', "Buyers mostly want Ultimate flasks. This is a lower base."));
        if (ql > 20) r.Lines.Add(new Line('+', ql.ToString("0") + "% quality. The usual limit is 20%."));
        if (end && good.Count >= 2 && top >= 1 || end && ql > 20) {
            r.Tone = Tone.Maybe;
            r.Verdict = top >= 2 ? "PROBABLY WORTH SELLING" : "CHECK THE LISTINGS";
        } else if (end && it.Rarity == "Normal" && it.ILvl >= 82) {
            r.Tone = Tone.Maybe;
            r.Verdict = "CHECK THE LISTINGS";
            r.Lines.Add(new Line('+', "Item level " + it.ILvl + ", so it can roll the best mods."));
        } else {
            r.Tone = Tone.Low;
            r.Verdict = "PROBABLY LOW VALUE";
            if (end)
                r.Lines.Add(new Line('i',
                    mods.Count == 0 ? "Plain ones are common. Buyers want two good mods."
                                    : "Buyers want two good mods, with at least one at tier 1 or 2."));
        }
        Locked(it, r);
        var and = new List<object>();
        var either = new List<object>();
        foreach (var m in good.Where(m => TradeIds.ContainsKey(m.Key)))
            AddStat(and, either, Ids(m.Key), m.V.Length == 1 && !m.Key.Contains("reduced") ? m.V[0] >= 1 ? m.V[0] * 0.85 : 0 : 0);
        either.Insert(0, new Dictionary<string, object> { { "type", "and" }, { "filters", and } });
        var q = Q();
        q["type"] = bas;
        q["stats"] = either;
        var f = new Dictionary<string, object> { { "type_filters",
            Fil(new Dictionary<string, object> { { "rarity", Opt(it.Rarity == "Normal" ? "normal" : "nonunique") } }) } };
        Same(it, f);
        q["filters"] = f;
        Rest(it, q);
        r.Url = U(league, q);
        return r;
    }

    // Relics for the Trial of the Sekhemas. Honour resistance is what runners look for first.
    static Result Relic(Item it, string league, Result r) {
        var bm = Regex.Match(it.Name, @"(\w+) Relic\b");
        string bas = bm.Success ? bm.Value : it.Base;
        r.Base = bas == it.Name ? "Relic" : bas;
        r.Source = "No price data for relics";
        bool small = Regex.IsMatch(bas, "^(Urn|Seal)"), large = Regex.IsMatch(bas, "^(Vase|Coffer|Incense)");
        int pts = 0;
        foreach (var m in it.Mods.Where(m => it.Explicit(m))) {
            double v = m.V.Length > 0 ? m.V[0] : 0,
                   need = m.Key == "#% to honour resistance" ? small ? 17 : 31
                : m.Key == "#% to maximum honour resistance" ? 4
                : m.Key == "#% increased maximum honour"     ? small ? 22 : 35
                                                             : 0;
            bool want = need > 0, high = want && v >= need;
            pts += high ? 2 : want ? 1 : 0;
            r.Lines.Add(new Line(high ? '+' : 'i', (high ? "High roll: " : want ? "Useful: " : "") + m.Text));
        }
        r.Tone = pts >= 2 ? Tone.Maybe : Tone.Low;
        r.Verdict = pts >= 2 ? "CHECK THE LISTINGS" : "PROBABLY LOW VALUE";
        if (pts < 2) r.Lines.Add(new Line('-', "Buyers look for high honour resistance or maximum honour first."));
        var and = new List<object>();
        var either = new List<object>();
        foreach (var m in it.Mods.Where(m => it.Explicit(m) && TradeIds.ContainsKey(m.Key)).Take(2))
            AddStat(and, either, Ids(m.Key), m.V.Length == 1 ? m.V[0] * 0.9 : 0);
        either.Insert(0, new Dictionary<string, object> { { "type", "and" }, { "filters", and } });
        var q = Q();
        q["type"] = bas;
        q["stats"] = either;
        q["filters"] =
            new Dictionary<string, object> { { "type_filters", Fil(new Dictionary<string, object> { { "rarity", Opt("nonunique") } }) } };
        Rest(it, q);
        r.Url = U(league, q);
        return r;
    }

    // Keys for the ascension trials. What matters is how many ascendancy points the level gives; a lower level for the same points is easier, so it's worth more.
    static Result Trial(Item it, string league, Result r) {
        int lv = (int)it.Prop("Area Level"), n = (int)it.Prop("Number of Trials");
        bool ult = it.Name.Contains("Ultimatum");
        int[] steps = ult ? new[] { 1, 60, 75 } : new[] { 1, 45, 60, 75 };
        int pt = lv <= 0 ? 0 : steps.Count(s => lv >= s), lo = pt > 0 ? steps[pt - 1] : 0;
        r.Base = it.Class == it.Name ? "Trial key" : it.Class;
        r.Source = "No price data for trial keys";
        r.Tone = Tone.Info;
        r.Verdict = "CHECK THE LISTINGS";
        if (lv > 0)
            r.Lines.Add(new Line(
                pt == steps.Length ? '+' : 'i', "Area level " + lv + (n > 0 ? ", " + n + (n == 1 ? " trial." : " trials.") : ".")));
        if (pt == steps.Length)
            r.Lines.Add(new Line('+',
                "High enough for the last ascendancy points." +
                    (lv <= lo + 2 ? " It's also close to the lowest level that gives them, which makes it easier." : "")));
        else if (pt > 0) {
            r.Tone = Tone.Low;
            r.Verdict = "PROBABLY LOW VALUE";
            r.Lines.Add(new Line('-', "Too low for the last ascendancy points. That takes area level " + steps[steps.Length - 1] + "."));
        }
        var q = Q();
        q["type"] = it.Name;
        q["stats"] = Stats();
        if (lv > 0)
            q["filters"] = new Dictionary<string, object> { { "misc_filters",
                Fil(new Dictionary<string, object> { { "area_level",
                    new Dictionary<string, object> { { "min", lo }, { "max", lv } } } }) } };
        r.Url = U(league, q);
        return r;
    }
    static string Rolled(double x) { return x >= 0.67 ? "high roll" : x <= 0.34 ? "low roll" : "middle roll"; }
    // Prospero's Coins: one ordinary prefix, and a suffix borrowed from another class. Nobody publishes prices for them, so this grades the rolls and finds the same suffix on the trade site.
    static Result Coin(Item it, string league, Result r) {
        int d = it.Name.IndexOf(" - ");
        r.Title = d > 0 ? it.Name.Substring(d + 3) : it.Name;
        r.Base = "Prospero's Coin";
        r.Sub = d > 0 ? "Prospero's Coin  -  " + it.Class : it.Class;
        r.Tone = Tone.Info;
        r.Verdict = "CHECK THE LISTINGS";
        r.Source = "No price data for coins yet";
        var and = new List<object>();
        var either = new List<object>();
        var seen = new HashSet<string>();
        double pre = -1, suf = -1;
        string pt = "", st = "";
        foreach (var m in it.Mods) {
            double[] g;
            bool p = m.Kind == "prefix" || (m.Kind != "suffix" && Coins2.ContainsKey("P" + m.Key));
            double x = Coins2.TryGetValue((p ? "P" : "S") + m.Key, out g) && g[1] > g[0] && m.V.Length > 0
                ? Math.Max(0, Math.Min(1, (m.V[0] - g[0]) / (g[1] - g[0])))
                : -1;
            if (x < 0 && !p) x = m.Roll;
            if (p) {
                pre = x;
                pt = m.Text;
            } else {
                st += (st == "" ? "" : " / ") + m.Text;
                if (x >= 0) suf = x;
                if (TradeIds.ContainsKey(m.Key) && and.Count < 2 && seen.Add(Ids(m.Key)))
                    AddStat(and, either, Ids(m.Key), m.V.Length == 1 && !Regex.IsMatch(m.Key, "reduced|less") ? m.V[0] * 0.85 : 0);
            }
        }
        // the roll can sit on the suffix's second line
        foreach (var m in it.Mods.Where(
                     m => m.V.Length == 1 && m.V[0] >= 2 && !Regex.IsMatch(m.Key, "reduced|less") && TradeIds.ContainsKey(m.Key)))
            foreach (Dictionary<string, object> f in and)
                if ((string)f["id"] == Ids(m.Key) && ((Dictionary<string, object>)f["value"]).Count == 0)
                    f["value"] = Min(Math.Floor(m.V[0] * 0.85));
        Func<double, char> k = x => x >= 0.67 ? '+' : x >= 0 && x <= 0.34 ? '-' : 'i';
        if (st != "") r.Lines.Add(new Line(k(suf), "Suffix: " + st + (suf >= 0 ? " (" + Rolled(suf) + ")" : "")));
        if (pt != "") r.Lines.Add(new Line(k(pre), "Prefix: " + pt + (pre >= 0 ? " (" + Rolled(pre) + ")" : "")));
        r.Lines.Add(new Line('i',
            "The suffix matters most. The button below finds coins with " +
                (and.Count + either.Count > 0 ? "the same one." : "the same base, because the trade site can't search this suffix.")));
        var q = Q();
        q["type"] = "Prospero's Coin";
        either.Insert(0, new Dictionary<string, object> { { "type", "and" }, { "filters", and } });
        q["stats"] = either;
        q["filters"] =
            new Dictionary<string, object> { { "type_filters", Fil(new Dictionary<string, object> { { "rarity", Opt("nonunique") } }) } };
        Rest(it, q);
        r.Url = U(league, q);
        return r;
    }

    // Jewels: buyers want several mods that suit one kind of build, with rolls close to the top.
    static readonly Dictionary<string, Regex> Themes = new Dictionary<string, Regex> {
        { "a spell build",
            new Regex(
                @"^#% increased (spell|cold|chaos|lightning|fire|elemental) damage$|^#% increased cast speed$|^damage penetrates|magnitude of shock|^herald skills deal|^triggered spells deal|curse magnitudes") },
        { "an attack build",
            new Regex(
                @"^#% increased (attack|melee|projectile|global physical|cold|lightning|fire|elemental|trap) damage$|^#% increased damage with (bows|crossbows|spears|quarterstaves|maces|swords|daggers)$|^#% increased attack speed$|^damage penetrates|magnitude of (poison|bleeding)|(ignite|impale) magnitude|equipped quiver|rage on melee hit|^empowered attacks deal|^herald skills deal") },
        { "a minion build",
            new Regex(
                @"^(minions|companions) (deal|have) #% increased (damage|critical damage bonus|attack and cast speed|critical hit chance)$") }
    };
    static readonly Regex AnyBuild = new Regex(
        @"^#% increased critical damage bonus$|rare and unique enemies|^#% increased movement speed$|^recover #% of maximum (life|mana) on kill|^#% increased (maximum energy shield|armour|evasion rating|area of effect|cooldown recovery rate)$|damage taken recouped as life|magnitude of (damaging )?ailments|^upgrades radius to large|increased effect of (notable|small) passive skills in radius");
    static readonly Regex Radius = new Regex(@"^(notable |small )?passive skills in radius also grant ");
    static List<Mod> Jewel(Item it, Result r) {
        var mods = it.Mods.Where(m => it.Explicit(m)).ToList();
        Func<Mod, string> key = m => Radius.Replace(m.Key, "");
        var best = Themes.OrderByDescending(t => mods.Count(m => t.Value.IsMatch(key(m)))).First();
        int fit = mods.Count(m => best.Value.IsMatch(key(m)));
        var good = mods.Where(m => (fit > 0 && best.Value.IsMatch(key(m))) || AnyBuild.IsMatch(key(m))).ToList();
        int n = good.Count;
        var rolls = good.Where(m => m.Roll >= 0).ToList();
        double avg = rolls.Count > 0 ? rolls.Average(m => m.Roll) : 0.5;
        string who = fit > 0 ? best.Key : "most builds";
        r.Lines.Add(new Line(n >= 3 ? '+'
                : n >= 2            ? 'i'
                                    : '-',
            n == 0       ? "None of its mods are ones buyers usually look for."
                : n == 1 ? "Only 1 of its " + mods.Count + " mods is one buyers usually look for."
                         : n + " of its " + mods.Count + " mods suit " + who + "."));
        foreach (var m in good.OrderByDescending(m => m.Roll).Concat(mods.Where(m => !good.Contains(m))).Take(5)) {
            bool g = good.Contains(m);
            r.Lines.Add(new Line(!g                 ? '-'
                    : m.Roll >= 0 && m.Roll <= 0.34 ? 'i'
                                                    : '+',
                (g ? "" : "Filler: ") + m.Text + (g && m.Roll >= 0 ? " (" + Rolled(m.Roll) + ")" : "")));
        }
        if (n >= 4 && avg >= 0.4) {
            r.Tone = Tone.High;
            r.Verdict = "DON'T SELL THIS CHEAP";
        } else if (n >= 3) {
            r.Tone = Tone.Maybe;
            r.Verdict = "PROBABLY WORTH SELLING";
        } else if (n == 2) {
            r.Tone = Tone.Maybe;
            r.Verdict = "CHECK BEFORE SELLING";
        } else {
            r.Tone = Tone.Low;
            r.Verdict = "PROBABLY LOW VALUE";
        }
        if (n >= 3 && avg <= 0.34) r.Lines.Add(new Line('-', "The rolls are low, which cuts the price a lot on jewels."));
        r.Scored = true;
        r.GoodMods = n;
        r.Miss = n <= 1 ? "the mods buyers want" : "";
        return good.OrderByDescending(m => m.Roll).ToList();
    }

    static Result Rare(Item it, PriceBook pb, string league, Result r) {
        var sl = SlotFor(it.Class);
        var tot = new Dictionary<string, double>();
        var used = new HashSet<Mod>();
        foreach (var m in it.Mods.Where(m => m.Kind != "rune" && m.Kind != "enchant")) Feed(it, m, tot, used);
        double dps = it.Dps(true);
        if (dps > 0) tot["dps"] = dps;
        double df = DefPct(it);
        if (df > 0) tot["def"] = df;
        // Safety net: strong mods the rules don't know about should never be called junk.
        var odd = it.Mods.Where(m => it.Explicit(m) && !used.Contains(m) && m.Tier == 1 && !Dull.IsMatch(m.Key)).ToList();
        if (sl == null) {
            r.Tone = Tone.Info;
            r.Verdict = "CHECK THE LISTINGS";
            r.Lines.Add(
                new Line('i', "No scoring for " + it.Class.ToLowerInvariant() + " yet, so look at what similar ones are listed for."));
            if (it.Class == "Jewels") {
                r.Lines.Clear();
                var good = Jewel(it, r);
                Locked(it, r);
                r.Url = RareUrl(it, null, tot, new List<Stat>(), used, league, false, "", good.Count > 0 ? good : null);
                return r;
            }
            if (it.Class != "Waystones")
                foreach (var m in it.Mods.Where(m => it.Explicit(m) && m.Tier == 1).Take(3))
                    r.Lines.Add(new Line('+', "Top tier: " + m.Text));
            Locked(it, r);
            r.Url = RareUrl(it, null, tot, new List<Stat>(), used, league, false);
            return r;
        }
        var full = Fit(it, sl); // the end-game cutoffs, for stats where this item level can't reach them
        var hits = sl.Stats.Where(s => tot.ContainsKey(s.Id) && tot[s.Id] >= s.Good).ToList();
        var young = hits.Where(h => full.ContainsKey(h.Id) && tot[h.Id] < full[h.Id]).ToList();
        string forLv = " at item level " +
            it.ILvl; // A weapon is judged against what its own base and item level allow, not only against end-game ones.
        bool wep = sl.Stats[0].Id == "dps";
        double endGood = wep ? sl.Stats[0].Good : 0, topDps = 0,
               maxDps = wep && it.Rarity == "Rare" ? MaxDps(it.Base, it.ILvl, out topDps) : 0,
               share = maxDps > 0 && topDps > 0 ? Math.Min(1, maxDps / topDps) : 1;
        bool lower = share < 0.93;
        double okDps = lower ? Math.Round(endGood * share / 5) * 5 : endGood;
        bool early = lower && dps >= okDps && dps < endGood;
        if (early) hits.Add(sl.Stats[0]);
        int pts = hits.Sum(s => tot[s.Id] >= s.Great ? 2 : 1);
        bool must = sl.Must == null || sl.Must.Any(id => hits.Any(h => h.Id == id));
        bool noMs = it.Class == "Boots" && !tot.ContainsKey("ms");
        if (!must)
            r.Lines.Add(new Line('-',
                noMs                      ? "No movement speed"
                    : it.Class == "Boots" ? "Only " + tot["ms"].ToString("0") + "% movement speed. " +
                        (full.ContainsKey("ms") ? "A good one" + forLv + " has " + sl.Stats[0].Good.ToString("0") + "%+."
                                                : "Buyers want 25-30%+.")
                    : Want(it, sl, tot, full, forLv) != "" ? Want(it, sl, tot, full, forLv)
                    : wep                                  ? "Only " + dps.ToString("0") + " total DPS. " +
                        (lower ? "A good one with this base and item level " + it.ILvl + " has about " + okDps.ToString("0") + "+."
                               : "Buyers want about " + endGood.ToString("0") + "+.")
                          : "Missing " + sl.MustText + "."));
        // Jewellery that only has defences and attributes: nothing most builds look for. A base's own resistance is too small to count.
        string[] basics = it.Class == "Rings"
            ? new[] { "life", "mana", "res", "chaos", "rarity", "lvl", "cs", "eflat", "pflat", "eledmg", "crit", "critd" }
            : it.Class == "Belts" ? new[] { "life", "mana", "res", "chaos", "charm", "lvl" }
                                  : null;
        bool bare = basics != null && odd.Count == 0 &&
            !sl.Stats.Any(x => basics.Contains(x.Id) && tot.ContainsKey(x.Id) && tot[x.Id] >= x.Good * 0.6);
        string need = it.Class == "Rings" ? "life, resistances or damage" : "life or resistances";
        if (bare) r.Lines.Add(new Line('-', "No good " + need + ", which is what most buyers want."));
        r.Scored = true;
        r.Miss = bare                    ? need
            : must                       ? ""
            : it.Class == "Boots"        ? "good movement speed"
            : wep                        ? "good DPS"
            : it.Class == "Body Armours" ? "high defences"
                                         : "a key mod buyers want";
        if (early) {
            int lv = 0;
            string rq;
            if (it.Props.TryGetValue("Requires", out rq)) {
                var lm = Regex.Match(rq, @"Level (\d+)");
                if (lm.Success) lv = Item.Int(lm.Groups[1].Value, 1000);
            }
            r.Lines.Add(new Line('+', dps.ToString("0") + " total DPS, strong for this base at item level " + it.ILvl));
            r.Lines.Add(new Line('i',
                "End-game buyers want about " + endGood.ToString("0") + "+" +
                    (lv > 0 && lv < 70 ? ", so this suits someone leveling (level " + lv + "+)." : ".")));
        }
        foreach (var h in hits.Where(h => !(early && h.Id == "dps")).OrderByDescending(h => tot[h.Id] / h.Good).Take(5))
            r.Lines.Add(
                new Line('+', (tot[h.Id] >= h.Great ? "Great: " : "") + (h.Id == "def" ? DefText(it) : V(h, tot[h.Id])) + Grade(it, h.Id)));
        if (young.Count > 0)
            r.Lines.Add(new Line('i',
                (young.Count == hits.Count && !early && must ? "Good for item level " + it.ILvl + ", but end-game" : "End-game") +
                    " buyers want " +
                    string.Join(" and ",
                        young.Take(2)
                            .Select(h => h.Id == "def" ? "higher defences"
                                                       : V(h, full[h.Id]).Replace(" " + h.Label, "").TrimStart(h.Id == "lvl" ? '~' : '+') +
                                        (h.Id == "lvl" ? " " : "+ ") + h.Label)
                            .ToArray()) +
                    "."));
        foreach (var st in sl.Stats
                     .Where(x => tot.ContainsKey(x.Id) && tot[x.Id] >= x.Good * 0.5 && tot[x.Id] < x.Good && x.Id != "ms" &&
                             x.Id != "dps" && !(x.Id == "def" && !must && it.Class == "Body Armours"))
                     .OrderByDescending(x => tot[x.Id] / x.Good)
                     .Take(2))
            r.Lines.Add(new Line('i', "Just okay: " + (st.Id == "def" ? DefText(it) : V(st, tot[st.Id])) + Grade(it, st.Id)));
        foreach (var m in odd.Take(2)) r.Lines.Add(new Line('+', "Top tier: " + m.Text));
        if (hits.Count == 0 && odd.Count == 0) r.Lines.Add(new Line('-', "None of the mods reach what buyers look for."));
        int so = it.Sockets('S'), norm = NormalSockets(it.Class), eff = pts + odd.Count;
        if (norm > 0 && so > norm) {
            eff++;
            r.Lines.Add(new Line('+', so + " sockets. The usual number is " + norm + "."));
        }
        // On weapons and body armour the headline number alone can carry the price.
        if (it.Class != "Boots" && sl.Must != null)
            foreach (var h in hits)
                if ((h.Id == "dps" && !early) || (it.Class == "Body Armours" && h.Id == "def" && !young.Contains(h)))
                    eff += tot[h.Id] >= h.Great ? (h.Id == "dps" ? 3 : 2) : 1;
        int endEff = eff - young.Sum(h => tot[h.Id] >= h.Great ? 2 : 1); // only end-game rolls can earn the top verdict
        if (must && eff >= 5 && !bare && !early && endEff >= (young.Count > 0 ? 4 : 5)) {
            r.Tone = Tone.High;
            r.Verdict = "DON'T SELL THIS CHEAP";
        } else if (must && eff >= 3 && !bare) {
            r.Tone = Tone.Maybe;
            r.Verdict = "PROBABLY WORTH SELLING";
        } else if (endEff >= 5 || odd.Count >= 2 || (sl.Must != null && must)) {
            r.Tone = Tone.Maybe;
            r.Verdict = "CHECK BEFORE SELLING";
        } else {
            r.Tone = Tone.Low;
            r.Verdict = "PROBABLY LOW VALUE";
        }
        var tops =
            it.Rarity != "Magic" ? new List<Mod>() : it.Mods.Where(m => it.Explicit(m) && m.Tier == 1 && !Dull.IsMatch(m.Key)).ToList();
        if (tops.Count > 0) {
            foreach (var m in tops.Where(m => !odd.Contains(m) && !hits.Any(h => h.Id != "dps" && h.Id != "def" && Feeds(it, m, h.Id))))
                r.Lines.Add(new Line('+', "Top tier: " + m.Text));
            if (it.ILvl >= 80)
                r.Lines.Add(new Line('+', "Item level " + it.ILvl + ", which crafters want."));
            else if (it.ILvl > 0 && it.ILvl < 75)
                r.Lines.Add(new Line('-', "Item level " + it.ILvl + ". Crafters usually want 80+."));
            r.Lines.Add(new Line('i', "Blue items with a top mod can sell as crafting bases."));
            if (r.Tone == Tone.Low && it.ILvl >= 75) {
                r.Tone = Tone.Maybe;
                r.Verdict = "CHECK BEFORE SELLING";
            }
        }
        Locked(it, r);
        r.Url = RareUrl(it, sl, tot, hits, used, league, noMs);
        r.Fits = must;
        r.GoodMods = hits.Count + odd.Count;
        r.TopMods = tops.Count;
        Craft(r, it, pb);
        return r;
    }
}
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace SellCheck {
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

public class PriceBook {
    public static readonly string[] ExchangeLists = { "Currency", "Fragments", "Abyss", "UncutGems", "LineageSupportGems", "Essences",
        "SoulCores", "Idols", "Runes", "Ritual", "Expedition", "Delirium", "Breach", "Verisium", "Forgemarks" };
    public static readonly string[] ItemLists = { "UniqueWeapons", "UniqueArmours", "UniqueAccessories", "UniqueFlasks", "UniqueCharms",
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
                    .Select(x => Text(x, "id"))
                    .Where(x => x != "" && x.Length <= 100)
                    .Take(100)
                    .ToList();
        if (l.Count == 0) throw new NetProblem("empty answer");
        return l;
    }
    static string Text(IDictionary<string, object> d, string k) {
        object v;
        return d.TryGetValue(k, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : "";
    }
    static double Number(IDictionary<string, object> d, string k) {
        object v;
        if (!d.TryGetValue(k, out v) || v == null) return 0;
        try {
            double n = Convert.ToDouble(v, CultureInfo.InvariantCulture);
            return double.IsNaN(n) || double.IsInfinity(n) || Math.Abs(n) > 1e15 ? 0 : n;
        } catch {
            return 0;
        }
    }
    static IDictionary<string, object> Child(IDictionary<string, object> d, string k) {
        object v;
        return d.TryGetValue(k, out v) ? v as IDictionary<string, object> : null;
    }
    static object[] List(IDictionary<string, object> d, string k) {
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
        foreach (var o in List(l, "explicitModifiers")) {
            var m = o as IDictionary<string, object>;
            if (m == null) continue;
            if (Text(m, "optional") == "True") {
                p.Random++;
                continue;
            }
            p.Always++;
            foreach (var t in Text(m, "text").Split('\n')) p.Fixed.Add(ModKey(t));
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
    Dictionary<string, Price> byName = new Dictionary<string, Price>();
    Dictionary<string, List<Price>> uniques = new Dictionary<string, List<Price>>();
    public DateTime RatesAt = DateTime.MinValue; // how old the currency rates are, which can differ from the other lists
    static Part Read(string type, string json, DateTime at) {
        var root = Net.Json(json, Net.NinjaMax) as IDictionary<string, object>;
        if (root == null) throw new NetProblem("answer not readable");
        var core = Child(root, "core");
        var part = new Part { At = at };
        bool ex = Array.IndexOf(ExchangeLists, type) >= 0;
        var names = new Dictionary<string, string>();
        if (core != null) {
            part.Primary = Text(core, "primary");
            part.Rates = new Dictionary<string, double>();
            var r = Child(core, "rates");
            if (r != null)
                foreach (var k in r.Keys) part.Rates[k] = Number(r, k);
        }
        foreach (IDictionary<string, object> i in List(root, "items")) names[Text(i, "id")] = Text(i, "name");
        foreach (IDictionary<string, object> l in List(root, "lines")) {
            var p = new Price { Type = type, Value = Number(l, "primaryValue"), At = at };
            var sp = Child(l, ex ? "sparkline" : "sparkLine");
            if (sp != null) {
                p.Change = Number(sp, "totalChange");
                var pts = List(sp, "data");
                if (pts.Length >= 7 && pts[4] != null && pts[6] != null) {
                    double a0 = 100 + Convert.ToDouble(pts[4], CultureInfo.InvariantCulture),
                           a1 = 100 + Convert.ToDouble(pts[6], CultureInfo.InvariantCulture);
                    if (a0 > 0) p.Recent = (a1 / a0 - 1) * 100;
                }
            }
            if (ex) {
                string nm;
                if (!names.TryGetValue(Text(l, "id"), out nm)) continue;
                p.Name = nm;
                p.Base = "";
                p.Volume = Number(l, "volumePrimaryValue");
            } else {
                p.Name = Text(l, "name");
                p.Base = Text(l, "baseType");
                p.Listings = (int)Number(l, "listingCount");
                p.Variant = Text(l, "variant");
                p.Corrupted = Text(l, "corrupted") == "True";
                ReadMods(l, p);
            }
            p.LowName = Plain(p.Name);
            p.LowBase = Plain(p.Base);
            if (p.Value > 0) part.L.Add(p);
        }
        return part;
    }
    public void Load(string league) {
        var types = ExchangeLists.Concat(ItemLists).ToArray();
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
            foreach (var type in ExchangeLists.Concat(ItemLists)) {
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
            byName = ix;
            uniques = un;
            rates = rt ?? new Dictionary<string, double>();
            primary = prim;
            Updated = newest;
            RatesAt = ra;
        }
    }
    // Prices change about hourly at the source, so each list is fetched at most once an hour, only when the tool is in use. A list that failed is tried again after a few minutes; the others aren't.
    List<string> Old() {
        lock (gate) return ExchangeLists.Concat(ItemLists)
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
                        var body = Get(Host + (ExchangeLists.Contains(t) ? "exchange/current/overview" : "stash/current/item/overview") +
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
    static string Plain(string s) { return s.Replace('\u2019', '\'').Trim().ToLowerInvariant(); }
    public Price Exchange(string name) {
        string n = Plain(name);
        Price p;
        lock (gate) return byName.TryGetValue(n, out p) ? p : null;
    }
    static List<Price> Exact(List<Price> l, string bas) {
        string b = Plain(bas);
        var e = l.Where(p => p.LowBase == b).ToList();
        return e.Count > 0 ? e : l;
    }
    // Runeforged and Runemastered copies are separate entries, often worth far more, so the exact base always wins.
    // A version without a price of its own gets none here, because another version's says nothing about it.
    public List<Price> Uniques(string name, string bas) {
        string nb = Regex.Replace(Plain(bas), "^(superior|exceptional) ", "");
        lock (gate) {
            List<Price> l;
            if (!uniques.TryGetValue(Plain(name), out l)) return new List<Price>();
            return bas == "" ? l.ToList() : l.Where(p => p.Base == "" || p.LowBase == nb).ToList();
        }
    }
    public List<Price> UniquesOnBase(string bas) {
        string nb = Plain(bas);
        lock (gate) return Exact(all.Where(p => p.Listings >= 0 && p.Type != "PrecursorTablets" && p.Base != "" &&
                                            nb.EndsWith(p.LowBase, StringComparison.Ordinal))
                                     .ToList(),
            bas)
            .OrderByDescending(p => p.Value)
            .ToList();
    }
    public bool SameBase(Price p, string bas) { return p.LowBase == Plain(bas); }
    public Price Tablet(Item it) {
        string t = (Plain(it.Base) + " " + Plain(it.Name)).Replace("precursor ", "");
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
            return byName.TryGetValue(cur + " orb", out p) && p.Value > 0 ? v / p.Value : 0;
        }
    }
    public static string Short(double v) {
        return v >= 100 ? v.ToString("#,0", CultureInfo.InvariantCulture)
            : v >= 10   ? v.ToString("0", CultureInfo.InvariantCulture)
            : v >= 1    ? v.ToString("0.#", CultureInfo.InvariantCulture)
                        : v.ToString("0.##", CultureInfo.InvariantCulture);
    }
    public string Fmt(double v) {
        double d = In(v, "divine"), c = In(v, "chaos"), e = In(v, "exalted");
        if (d >= 1) return Short(d) + " divine";
        if (c >= 1) return Short(c) + " chaos";
        if (e >= 0.01) return Short(e) + " exalted";
        return "almost nothing";
    }
}
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace SellCheck {
// Price estimates for rares from StashSage's hosted API. One request per button press, only when the user has added a key.
public class Estimate {
    public double A, B, DivEx, ChaosEx;
    public int Count, Dropped;
    public char Cur = ' ';
    public DateTime AsOf = DateTime.MinValue;
    public List<string> Near = new List<string>();
    // Each similar item: the currency its seller uses, and its price in exalted at StashSage's own rates.
    public List<KeyValuePair<char, double>> Each = new List<KeyValuePair<char, double>>();
    // The middle price of the similar items at today's rates. One posted in divine stays the same number of divine, whatever the rate was then.
    public double Similar(double divEx, double chaosEx) {
        if (Each.Count == 0) return B;
        return Sage.Median(Today(divEx, chaosEx));
    }
    public List<double> Today(double divEx, double chaosEx) {
        return Each.Select(x => x.Key == 'd' && DivEx > 0 && divEx > 0  ? x.Value / DivEx * divEx
                              : x.Key == 'c' && ChaosEx > 0 && chaosEx > 0 ? x.Value / ChaosEx * chaosEx
                                                                           : x.Value)
            .ToList();
    }
    public string Error = "", Code = "";
}

public static class Sage {
#if DEV_BUILD // test builds only: a stand-in server on this computer. Net.Approved refuses anything else.
    static string Host {
        get { return Environment.GetEnvironmentVariable("SELLCHECK_TEST_API") ?? "https://" + Net.SageHost; }
    }
#else
    const string Host = "https://" + Net.SageHost;
#endif
    // The key is stored encrypted for this Windows user, not as plain text.
    public static string Lock(string k) {
        return !KeyOk(k) ? ""
                         : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(k), null, DataProtectionScope.CurrentUser));
    }
    public static string Unlock(string s) {
        try {
            return s == ""
                ? ""
                : Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(s), null, DataProtectionScope.CurrentUser));
        } catch {
            return "";
        }
    }
    // Plain characters only, so a bad paste can't add anything to the request.
    public static bool KeyOk(string k) {
        if (string.IsNullOrEmpty(k) || k.Length > 512) return false;
        foreach (char c in k)
            if (c <= ' ' || c > '~') return false;
        return true;
    }

    // A short record of each request (no key, no item text) so problems can be traced.
    public static string LogFile = "";
    static void Log(string what) {
        if (LogFile == "") return;
        what = Regex.Replace(what, @"[\x00-\x1f\x7f]", " ");
        if (what.Length > 300) what = what.Substring(0, 300);
        try {
            var l = Files.Lines(LogFile, 256 << 10).ToList();
            if (l.Count >= 200) l.RemoveRange(0, l.Count - 199);
            l.Add(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " v" + Program.Ver + " " + what);
            File.WriteAllLines(LogFile, l.ToArray());
        } catch {}
    }
    public static void Note(string what) { lock (saved) Log(what); }
    public static void ClearLog() {
        lock (saved) {
            try {
                if (LogFile != "") File.Delete(LogFile);
            } catch (Exception) {}
        }
    }
    static HttpWebRequest Req(string path, string key) {
        // send the item at once instead of waiting to fill a packet
        if (!KeyOk(key)) throw new NetProblem("key not usable");
        ServicePointManager.Expect100Continue = false;
        ServicePointManager.UseNagleAlgorithm = false;
        var r = Net.Open(Host + path, Net.SageHost, 20000);
        r.Headers["X-API-Key"] = key;
        return r;
    }
    // Used when settings are saved: does the key work, and is the league covered?
    public static string Test(string key, string league, out bool ok) {
        ok = false;
        string msg;
        try {
            var o = Net.Json(Net.Private(Req("/leagues", key), Net.SageMax), Net.SageMax);
            ok = Arr(Get(o, "leagues"))
                     .Any(l => string.Equals(Get(l, "id") as string, league, StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(Get(l, "label") as string, league, StringComparison.OrdinalIgnoreCase));
            msg = ok ? "StashSage is connected and covers your league. Rares will show a price."
                     : "Your StashSage key works, but it doesn't list your league (" + league + ").";
        } catch (WebException x) {
            msg = Explain(x).Error;
        } catch (Exception x) {
            msg = Trouble(x);
        }
        Log("key test: " + msg);
        return msg;
    }
    static string Trouble(Exception x) {
        string w = Net.Why(x);
        return w == "key not usable" ? "That StashSage key doesn't look right. Paste it again in Settings."
                                     : "Couldn't use StashSage's answer (" + w + ").";
    }
    static Estimate Explain(WebException x) {
        var h = x.Response as HttpWebResponse;
        int c = h == null ? 0 : (int)h.StatusCode;
        string code = "";
        // Only a short plain word is taken from the server's answer.
        if (h != null) try {
                using (h) using (var s = h.GetResponseStream()) {
                    var b = new byte[Net.ErrorMax];
                    int n = 0, got;
                    while (n < b.Length && (got = s.Read(b, n, b.Length - n)) > 0) n += got;
                    code = Get(Net.Json(Encoding.UTF8.GetString(b, 0, n), Net.ErrorMax), "error.code") as string ?? "";
                    if (!Regex.IsMatch(code, "^[a-z_]{1,40}$")) code = "";
                }
            } catch {}
        return new Estimate { Code = c + " " + code + (c == 0 ? x.Status.ToString() : ""),
            Error = c == 401 || c == 403   ? "StashSage didn't accept your key. Check it in Settings."
                : code == "no_model"       ? "StashSage doesn't price this type of item yet."
                : code == "invalid_league" ? "StashSage doesn't cover your league."
                : c == 429                 ? "Too many StashSage checks in a minute. Wait a moment and try again."
                : c == 0                   ? "Couldn't reach StashSage (" + x.Status + ")."
                                           : "StashSage had a problem (" + c + " " + code + ")." };
    }
    static object Get(object o, string path) {
        foreach (var p in path.Split(new[] { '.' })) {
            var d = o as IDictionary<string, object>;
            object v;
            if (d == null || !d.TryGetValue(p, out v)) return null;
            o = v;
        }
        return o;
    }
    static double Num(object o) {
        if (o == null) return 0;
        if (!(o is int || o is long || o is decimal || o is double || o is string)) return 0;
        try {
            double d = Convert.ToDouble(o, CultureInfo.InvariantCulture);
            return double.IsNaN(d) || Math.Abs(d) > 1e9 ? 0 : d;
        } catch {
            return 0;
        }
    }
    static object[] Arr(object o) { return o as object[] ?? new object[0]; }
    static bool HasMs(object n) {
        foreach (var m in Arr(Get(n, "mods"))) {
            if (m is string) {
                if (Regex.IsMatch((string)m, "movement speed", RegexOptions.IgnoreCase) && Regex.IsMatch((string)m, "[1-9]")) return true;
                continue;
            }
            string t = Get(m, "pattern") as string ?? Get(m, "display") as string ?? "";
            if (t.IndexOf("movement speed", StringComparison.OrdinalIgnoreCase) >= 0 &&
                (Get(m, "value") == null || Num(Get(m, "value")) > 0))
                return true;
        }
        return false;
    }
    public static double Median(List<double> v) {
        v.Sort();
        int n = v.Count;
        return n == 0 ? 0 : n % 2 == 1 ? v[n / 2] : (v[n / 2 - 1] + v[n / 2]) / 2;
    }

    // "8d" or "3100e": what the seller of a similar item actually asks for it.
    static bool Posted(object o, out double n, out char cur) {
        n = 0;
        cur = ' ';
        var m = Regex.Match(o as string ?? "", @"^\s*([\d\.,]+)\s*([dec])[a-z]*\s*$", RegexOptions.IgnoreCase);
        if (!m.Success) return false;
        n = Item.Num(m.Groups[1].Value);
        cur = char.ToLowerInvariant(m.Groups[2].Value[0]);
        return n > 0;
    }

    public static Estimate Parse(string json, bool noMs) {
        var o = Net.Json(json, Net.SageMax);
        var e = new Estimate();
        e.DivEx = Num(Get(o, "currency_conversions.divine_to_exalt"));
        e.ChaosEx = Num(Get(o, "currency_conversions.chaos_to_exalt"));
        e.A = Num(Get(o, "xgb.predictions.xgb"));
        DateTime t;
        if (DateTime.TryParse(Get(o, "release.training_data_as_of") as string ?? Get(o, "release.build_date") as string ?? "",
                CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out t))
            e.AsOf = t;
        var all = Arr(Get(o, "knn.neighbors")).Take(200).Where(n => Num(Get(n, "price_exalts")) > 0).ToList();
        var use = noMs ? all.Where(n => !HasMs(n)).ToList() : all;
        e.Dropped = all.Count - use.Count;
        e.Count = use.Count;
        e.B = Median(use.Select(n => Num(Get(n, "price_exalts"))).ToList());
        // Sellers' own currency: list yours the same way. It only decides how the price is written, not what it is.
        var cur = new List<char>();
        foreach (var n in use) {
            double v;
            char c;
            bool posted = Posted(Get(n, "price_simple"), out v, out c);
            e.Each.Add(new KeyValuePair<char, double>(posted ? c : 'e', Num(Get(n, "price_exalts"))));
            if (!posted) continue;
            cur.Add(c);
            e.Near.Add(v.ToString("#,0.##", CultureInfo.InvariantCulture) + " " + (c == 'd' ? "divine" : c == 'c' ? "chaos" : "exalted"));
        }
        if (cur.Count > 0) e.Cur = cur.GroupBy(c => c).OrderByDescending(g => g.Count()).First().Key;
        if (e.A <= 0 && e.B <= 0) e.Error = "StashSage had no price for this item.";
        return e;
    }
    // The same item is only sent once every half hour.
    static readonly Dictionary<string, KeyValuePair<DateTime, Estimate>> saved = new Dictionary<string, KeyValuePair<DateTime, Estimate>>();
    // Bases StashSage has said it can't price. They aren't sent again for half an hour. Its models for waystones do no better than guessing.
    static readonly Dictionary<string, DateTime> cant = new Dictionary<string, DateTime>();
    public static bool Can(string cls, string bas = "") {
        DateTime t;
        lock (saved) return cls != "Waystones" && !(cant.TryGetValue(cls + "|" + bas, out t) && (DateTime.Now - t).TotalMinutes < 30);
    }
    static string Id(string item, string league) { return league + "\n" + Item.WithoutNote(item); }
    public static Estimate Known(string item, string league) {
        lock (saved) {
            KeyValuePair<DateTime, Estimate> v;
            return saved.TryGetValue(Id(item, league), out v) && (DateTime.Now - v.Key).TotalMinutes < 30 ? v.Value : null;
        }
    }
    public static Estimate Ask(string item, string league, string key, bool noMs, string cls, string bas = "") {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Estimate e = Known(item, league);
        if (e != null) return e;
        // the free server can be asleep, so a failed first try gets one more
        for (int attempt = 0; attempt < 2; attempt++) {
            e = Once(item, league, key, noMs);
            if (!(e.Code.StartsWith("0 ") || e.Code.StartsWith("502") || e.Code.StartsWith("503"))) break;
            System.Threading.Thread.Sleep(800);
        }
        Log(cls + ": " +
            (e.Error != "" ? "FAILED [" + e.Code + "] " + e.Error
                           : "ok, model " + e.A.ToString("0.#", CultureInfo.InvariantCulture) + " ex, similar items " +
                        e.B.ToString("0.#", CultureInfo.InvariantCulture) + " ex from " + e.Count +
                        (e.Dropped > 0 ? " (left out " + e.Dropped + ")" : "") + (e.Cur != ' ' ? ", listed in " + e.Cur : "") +
                        (e.AsOf != DateTime.MinValue ? ", data from " + e.AsOf.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "")) +
            ", " + sw.ElapsedMilliseconds + " ms" + (item.Contains("Modifier \"") ? "" : ", no tiers in the item text"));
        if (e.Code.EndsWith("no_model")) lock (saved) cant[cls + "|" + bas] = DateTime.Now;
        if (e.Error == "") lock (saved) {
                if (saved.Count > 500) saved.Clear();
                saved[Id(item, league)] = new KeyValuePair<DateTime, Estimate>(DateTime.Now, e);
            }
        return e;
    }
    // The game splits shields into three types. StashSage prices them all, but only knows them as "Shields". Bucklers are separate in both.
    static string SageClass(string c) { return c == "Targes" || c == "Tower Shields" || c == "Crest Shields" ? "Shields" : c; }
    // What the game writes about an item as a whole. After a gap and a line of dashes, only these follow.
    static readonly string[] Flags = { "--------", "Corrupted", "Twice Corrupted", "Mirrored", "Sanctified", "Fractured Item" };
    // "{ Prefix Modifier \"Hale\" (Tier: 1) }". A pasted {"key": ...} or { note } isn't one.
    static bool ModHeader(string l) {
        return l.StartsWith("{ ") && l.EndsWith(" }") && !l.Contains("\":") && (l.Contains(" Modifier") || l.Contains(" Enhancement"));
    }
    // Exactly what is sent about an item: the game's own text, without the seller's note, control characters, or anything pasted after the item. "" if it isn't an item.
    public static string Outgoing(string item) {
        var it = Item.Parse(item);
        if (it == null || it.Class == "" || it.ILvl <= 0) return "";
        var keep = new List<string>();
        bool gap = false, closing = false;
        foreach (var raw in item.Replace("\r", "").Trim().Split('\n')) {
            // the game leaves blank lines only before a modifier's header, or before the dashes that lead to its flags
            string l = Regex.Replace(raw, @"[\x00-\x1f\x7f]", " ").Trim();
            if (l == "") {
                gap = true;
                continue;
            }
            if (gap && l == "--------") closing = true;
            if (closing && Array.IndexOf(Flags, l) < 0 && !l.StartsWith("Note:")) break;
            if (gap && !closing && !ModHeader(l)) break;
            gap = false;
            // the seller's note is the last thing the game writes
            if (l.StartsWith("Note:")) break;
            keep.Add(l);
        }
        while (keep.Count > 0 && keep[keep.Count - 1].Trim('-') == "") keep.RemoveAt(keep.Count - 1);
        int at = keep.FindIndex(l => l.StartsWith("Item Class:"));
        if (at >= 0) keep[at] = "Item Class: " + SageClass(it.Class);
        return string.Join("\n", keep.ToArray());
    }
    static Estimate Once(string item, string league, string key, bool noMs) {
        try {
            item = Outgoing(item);
            if (item == "")
                return new Estimate { Code = "NotSent", Error = "This doesn't look like an item, so it wasn't sent to StashSage." };
            var r = Req("/predict", key);
            r.Method = "POST";
            r.ContentType = "application/json";
            var b = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(
                new Dictionary<string, object> { { "item_text", item }, { "league", league }, { "source", "poe2-sell-check" } }));
            using (var s = r.GetRequestStream()) s.Write(b, 0, b.Length);
            return Parse(Net.Private(r, Net.SageMax), noMs);
        } catch (WebException x) {
            return Explain(x);
        } catch (Exception x) {
            return new Estimate { Code = x.GetType().Name, Error = Trouble(x) };
        }
    }
    static string Join(List<string> l) {
        var u = l.Select(x => x.Substring(x.IndexOf(' '))).Distinct().ToList();
        if (u.Count == 1) l = l.Select((x, i) => i < l.Count - 1 ? x.Substring(0, x.IndexOf(' ')) : x).ToList();
        return l.Count == 1 ? l[0] : string.Join(", ", l.Take(l.Count - 1).ToArray()) + " and " + l[l.Count - 1];
    }
    public const string OneEstimate = "Only one estimate. Check the listings first.",
                        StrongButLow = "The mods look strong, but the estimate is low. Look at the listings first.";
    // Kinds of items StashSage's own scores say it's weak at: under 0.25 on a scale where 1 is perfect and 0 is no better than guessing the average. From its public model list, December 27, 2026.
    static readonly HashSet<string> Weak = new HashSet<string> { "Shields", "Tower Shields", "Crest Shields", "Targes", "Bucklers", "Traps",
        "Tablet", "One Hand Swords", "Two Hand Swords", "Talismans", "Daggers", "Spears" };
    public static bool Shaky(Item it) {
        bool ar = it.Prop("Armour") > 0, ev = it.Prop("Evasion Rating") > 0, es = it.Prop("Energy Shield") > 0;
        return Weak.Contains(it.Class) || (it.Class == "Jewels" && it.Base != "Sapphire" && it.Base != "Time-Lost Sapphire") ||
            (it.Class == "Helmets" && (ar && ev || ar && es || ev && !es)) || (it.Class == "Body Armours" && ar && ev);
    }
    static string ShakyName(Item it) {
        return it.Class == "Tablet"      ? "tablets"
            : it.Class == "Helmets"      ? "this kind of helmet"
            : it.Class == "Body Armours" ? "this kind of body armour"
            : it.Class == "Jewels"       ? "this kind of jewel"
                                         : it.Class.ToLowerInvariant();
    }
    // Turns StashSage's two estimates into one price you can actually list, and says so plainly when they disagree.
    public static void Apply(Result r, Estimate e, Item it, PriceBook pb) {
        r.Wait = false;
        r.NoPrice = "";
        r.Lines.RemoveAll(l => l.Kind == 'w' || (e.Error == "" && l.Text.StartsWith("No scoring for ")));
        if (e.Error != "") {
            r.NoPrice = e.Error;
            r.Lines.Add(new Line('i', e.Error));
            return;
        }
        // poe.ninja's rates, unless they're old enough for the card to say so and StashSage sent its own
        bool old = (DateTime.Now - pb.RatesAt).TotalHours > 3;
        double divEx = pb.DivEx > 0 && !(old && e.DivEx > 0) ? pb.DivEx : e.DivEx,
               chaosEx = pb.ChaosEx > 0 && !(old && e.ChaosEx > 0) ? pb.ChaosEx : e.ChaosEx;
        double a = e.A, b = e.Similar(divEx, chaosEx);
        bool two = a > 0 && b > 0;
        double lo = two ? Math.Min(a, b) : Math.Max(a, b), hi = Math.Max(a, b);
        r.One = !two;
        r.Lo = two ? lo : 0;
        r.Hi = two ? hi : 0;
        r.Listed = e.Each.Count >= 3 ? e.Today(divEx, chaosEx).Max() : 0;
        var was = r.Tone;
        // Close together: the middle. Further apart, the mods decide which one the price stays near. Each rule starts where the last one ended, so a tiny change in an estimate is a tiny change in the price.
        bool close = two && hi <= lo * 2, split = two && !close, weak = r.Scored && (r.Miss != "" || (was == Tone.Low && r.GoodMods < 2)),
             strong = !weak && was == Tone.High;
        double middle = Math.Sqrt(lo * hi),
               list = !split ? middle
            : weak           ? lo * Math.Sqrt(2)
            : strong         ? hi / Math.Sqrt(2)
                             : Math.Min(middle, lo * 2);
        char cur =
            e.Cur == 'd' && list >= divEx * 0.95 || e.Cur == 'c' && list >= chaosEx || e.Cur == 'e' && !(divEx > 0 && list >= divEx * 0.95)
            ? e.Cur
            : ' ';
        r.Ask = Coins.Quote(list, divEx, chaosEx, cur);
        string ask = r.Ask.Text, span = Coins.Span(lo, hi, divEx, chaosEx, cur);
        Brain.Worth(r, pb, list, divEx, chaosEx);
        r.Drop = Coins.DropLine(ask, divEx, chaosEx);
        r.Price = "List for about " + ask;
        if (hi < 0.75) {
            r.Ask = new Money(0.5, "exalted", 0.5);
            r.Price = "Under 1 exalted";
            r.Drop = "Not worth a slot in your shop";
            r.Sure = two ? "Estimates agree" : "Rough guess";
        } else if (close) {
            bool even = hi <= lo * 1.4 || !span.Contains(" to ");
            r.Sure = even ? "Estimates agree" : "Fairly sure";
            if (!even) r.Lines.Add(new Line('i', "Middle of two estimates (" + span + ")."));
        } else if (split) {
            r.Sure = "Rough guess";
            string why = strong   ? "Its mods are strong, so this price is near the higher one."
                : !weak           ? "This price stays near the lower one."
                : r.Miss != ""    ? "It's missing " + r.Miss + ", so this price is near the lower one."
                : r.GoodMods == 1 ? "It only has one strong mod, so this price is near the lower one."
                                  : "It has no strong mods, so this price is near the lower one.";
            r.Lines.Add(new Line('i', "Two estimates disagree (" + span + "). " + why));
        } else {
            r.Sure = "Rough guess";
            r.Lines.Add(new Line('i', OneEstimate));
        }
        if (Shaky(it)) {
            r.Shaky = true;
            if (r.Sure == "Estimates agree" || r.Sure == "Fairly sure") r.Sure = "Rough guess";
            r.Lines.Add(new Line('i', "StashSage is weak at pricing " + ShakyName(it) + "."));
        }
        // the middle of one or two listings is just what those sellers typed
        if (e.Each.Count == 1 || e.Each.Count == 2) {
            if (r.Sure == "Estimates agree" || r.Sure == "Fairly sure") r.Sure = "Rough guess";
            r.Lines.Add(new Line('i', "Only " + (e.Each.Count == 1 ? "one similar item" : "two similar items") + " to compare with."));
        }
        if (was == Tone.High && r.Tone == Tone.Low) {
            r.Sure = "Check first";
            r.Lines.Add(new Line('i', StrongButLow));
        }
        if (e.Near.Count > 0)
            r.Lines.Add(new Line(
                'i', (e.Near.Count == 1 ? "A similar item is listed for " : "Similar items are listed for ") + Join(e.Near) + "."));
        if (e.Dropped > 0) r.Lines.Add(new Line('i', "Left out " + e.Dropped + " similar boots that have movement speed."));
        double days = e.AsOf == DateTime.MinValue ? 0 : (DateTime.UtcNow - e.AsOf.ToUniversalTime()).TotalDays;
        r.Source = "StashSage" +
            (e.AsOf == DateTime.MinValue
                    ? ""
                    : ", " + e.AsOf.ToLocalTime().ToString("MMM d", CultureInfo.InvariantCulture) + (days >= 4 ? " (old)" : ""));
        Brain.CapVerdict(r);
        Brain.CheckAsk(r, it, pb, lo, split && !strong ? list : hi);
        Brain.Craft(r, it, pb);
    }
}
}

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
    static double Median(List<double> v) {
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
        // Sellers' own currency: list yours the same way, because StashSage's exchange rates can be days old.
        var cur = new List<char>();
        foreach (var n in use) {
            double v;
            char c;
            if (!Posted(Get(n, "price_simple"), out v, out c)) continue;
            cur.Add(c);
            e.Near.Add(v.ToString("#,0.##", CultureInfo.InvariantCulture) + " " + (c == 'd' ? "divine" : c == 'c' ? "chaos" : "exalted"));
        }
        if (cur.Count > 0) e.Cur = cur.GroupBy(c => c).OrderByDescending(g => g.Count()).First().Key;
        if (e.A <= 0 && e.B <= 0) e.Error = "StashSage had no price for this item.";
        return e;
    }
    // The same item is only sent once every half hour.
    static readonly Dictionary<string, KeyValuePair<DateTime, Estimate>> saved = new Dictionary<string, KeyValuePair<DateTime, Estimate>>();
    // Item types StashSage has said it can't price. They aren't sent again until the program restarts.
    static readonly HashSet<string> cant = new HashSet<string> { "Waystones" };
    public static bool Can(string cls) { lock (saved) return !cant.Contains(cls); }
    static string Id(string item, string league) { return league + "\n" + Item.WithoutNote(item); }
    public static Estimate Known(string item, string league) {
        lock (saved) {
            KeyValuePair<DateTime, Estimate> v;
            return saved.TryGetValue(Id(item, league), out v) && (DateTime.Now - v.Key).TotalMinutes < 30 ? v.Value : null;
        }
    }
    public static Estimate Ask(string item, string league, string key, bool noMs, string cls) {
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
        if (e.Code.EndsWith("no_model")) lock (saved) cant.Add(cls);
        if (e.Error == "") lock (saved) {
                if (saved.Count > 500) saved.Clear();
                saved[Id(item, league)] = new KeyValuePair<DateTime, Estimate>(DateTime.Now, e);
            }
        return e;
    }
    // The game splits shields into three types. StashSage prices them all, but only knows them as "Shields". Bucklers are separate in both.
    static string SageClass(string c) { return c == "Targes" || c == "Tower Shields" || c == "Crest Shields" ? "Shields" : c; }
    // Exactly what is sent about an item: the game's own text, without the seller's note, control characters, or anything pasted after the item. "" if it isn't an item.
    public static string Outgoing(string item) {
        var it = Item.Parse(item);
        if (it == null || it.Class == "" || it.ILvl <= 0) return "";
        var keep = new List<string>();
        bool gap = false;
        foreach (var raw in item.Replace("\r", "").Trim().Split('\n')) {
            // the game only leaves blank lines between modifiers
            string l = Regex.Replace(raw, @"[\x00-\x1f\x7f]", " ").Trim();
            if (l == "") {
                gap = true;
                continue;
            }
            if (gap && l[0] != '{' && l[0] != '-') break;
            gap = false;
            if (!l.StartsWith("Note:")) keep.Add(l);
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
    // Turns StashSage's two estimates into one price you can actually list, and says so plainly when they disagree.
    public static void Apply(Result r, Estimate e, Item it, PriceBook pb) {
        r.Wait = false;
        r.High = null;
        r.NoPrice = "";
        r.Lines.RemoveAll(l => l.Kind == 'w' || (e.Error == "" && l.Text.StartsWith("No scoring for ")));
        if (e.Error != "") {
            r.NoPrice = e.Error;
            r.Lines.Add(new Line('i', e.Error));
            return;
        }
        bool two = e.A > 0 && e.B > 0;
        double lo = two ? Math.Min(e.A, e.B) : Math.Max(e.A, e.B), hi = Math.Max(e.A, e.B);
        bool close = two && hi <= lo * 2;
        double list = close ? Math.Sqrt(lo * hi) : hi;
        // Everything is turned into today's exalted first. A price sellers set in divine stays the same number of divine, whatever StashSage's older rate was.
        double divEx = pb.DivEx > 0 ? pb.DivEx : e.DivEx, chaosEx = pb.ChaosEx > 0 ? pb.ChaosEx : e.ChaosEx;
        Func<double, double> live = x => e.Cur == 'd' && e.DivEx > 0 ? x / e.DivEx * divEx
            : e.Cur == 'c' && e.ChaosEx > 0                          ? x / e.ChaosEx * chaosEx
                                                                     : x;
        lo = live(lo);
        hi = live(hi);
        list = live(list);
        char cur = e.Cur == 'e' && divEx > 0 && list >= divEx * 0.95 ? ' ' : e.Cur;
        var was = r.Tone;
        // The two estimates often disagree, and the high one can be three sellers asking too much. Only an item with strong mods gets to use it.
        bool weak = r.Scored && (r.Miss != "" || (was == Tone.Low && r.GoodMods < 2)), mid = !weak && was != Tone.High,
             split = two && !close && (weak || mid);
        if (split) {
            list = weak ? lo : Math.Min(Math.Sqrt(lo * hi), lo * 2);
            cur = cur == 'd' && list < divEx * 0.95 ? ' ' : cur == 'c' && list < chaosEx ? ' ' : cur;
        }
        Money top;
        r.Ask = Coins.Quote(list, divEx, chaosEx, cur);
        string ask = r.Ask.Text, span = Coins.Span(lo, hi, divEx, chaosEx, cur, out top), dropLine = Coins.DropLine(ask, divEx, chaosEx);
        Brain.Worth(r, pb, two && !split ? Math.Sqrt(lo * hi) : list);
        r.Drop = dropLine;
        bool even = hi <= lo * 1.4 || !span.Contains(" to ");
        if (hi < 0.75) {
            r.Ask = new Money(0.5, "exalted", 0.5);
            r.Price = "Under 1 exalted";
            r.Drop = "Not worth a slot in your shop";
            r.Sure = "Estimates agree";
        } else if (close) {
            r.Price = "List for about " + ask;
            r.Sure = even ? "Estimates agree" : "Fairly sure";
            if (!even) r.Lines.Add(new Line('i', "Middle of two estimates (" + span + ")."));
        } else if (split) {
            r.Price = "List for about " + ask;
            r.Sure = "Rough guess";
            r.High = Coins.Quote(hi, divEx, chaosEx, ' ');
            string high = r.High.Text;
            r.Lines.Add(new Line('i',
                (weak ? "One estimate said " + high + ", but this " +
                            (r.Miss != ""             ? "is missing " + r.Miss
                                    : r.GoodMods == 1 ? "only has one strong mod"
                                                      : "has no strong mods") +
                            ", so I used the lower one."
                      : "Estimates disagree, up to " + high + ". This price stays near the lower one.") +
                    (hi >= divEx * 0.5 && divEx > 0 ? " Check the listings first." : "")));
        } else if (two && span.Contains(" to ")) {
            string start = Brain.Start(r, span, top), next = Coins.Drop(start, divEx, chaosEx);
            r.Lines.Add(new Line('i', "Two estimates disagree. No sale in a day? Try " + next + ", then keep coming down."));
        } else {
            r.Price = "List for about " + ask;
            r.Sure = "Rough guess";
            r.Lines.Add(
                new Line('i', two ? "Two estimates disagree. Check the listings first." : "Only one estimate. Check the listings first."));
        }
        if (was == Tone.High && r.Tone == Tone.Low) {
            r.Sure = "Check first";
            r.Lines.Add(new Line('i', "The mods look strong, but the estimate is low. Look at the listings first."));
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
        Brain.CheckAsk(r, it, pb, lo, split ? list : hi);
        Brain.Craft(r, it, pb);
    }
}
}

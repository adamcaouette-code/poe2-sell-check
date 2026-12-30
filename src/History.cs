using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace SellCheck {
// Everything checked in the last two weeks, kept in one small text file on this computer.
class Seen {
    public DateTime T;
    public string Key = "", Name = "", Verdict = "", Price = "", Url = "", Rarity = "", Sure = "";
    public DateTime Listed = DateTime.MinValue;
    public double Ex;
    public int Tone;
    public double Rank {
        get { return Math.Max(Ex, Tone == 2 ? 150 : Tone == 1 ? 3 : 0); }
    }
}

static class History {
    const int Days = 14, Most = 500; // older or extra checks are dropped
    public static string FilePath = "";
    public static List<Seen> All = new List<Seen>();
    public static Action Changed;
    static string Clean(string s) { return (s ?? "").Replace('\t', ' ').Replace('\n', ' ').Replace("\r", ""); }
    static string Id(string text) {
        using (var h = System.Security.Cryptography.SHA256.Create()) return Convert.ToBase64String(
            h.ComputeHash(Encoding.UTF8.GetBytes(Item.WithoutNote(text))), 0, 12);
    }
    public static void Load(string file) {
        FilePath = file;
        All.Clear();
        try {
            foreach (var l in Files.Lines(file, 4 << 20)) {
                if (l.Length > 20000 || All.Count >= Most) continue;
                var p = l.Split(new[] { '\t' });
                DateTime t;
                double ex;
                int tone;
                if (p.Length < 8 || p[6].Length > 100 || // real prices are short, and a huge one would stall sorting
                    !DateTime.TryParseExact(p[0], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out t) ||
                    !double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out ex) || !int.TryParse(p[3], out tone))
                    continue;
                if (double.IsNaN(ex) || double.IsInfinity(ex)) ex = 0;
                if (t > DateTime.Now.AddDays(-Days) && t < DateTime.Now.AddDays(1)) {
                    var x = new Seen { T = t, Key = p[1], Ex = ex, Tone = tone, Name = p[4], Verdict = p[5], Price = p[6], Url = p[7] };
                    if (p.Length >= 11) {
                        x.Rarity = p[8];
                        x.Sure = p[9];
                        DateTime ld;
                        if (DateTime.TryParseExact(p[10], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out ld))
                            x.Listed = ld;
                    } else
                        Upgrade(x);
                    All.Add(x);
                }
            }
        } catch (Exception) {}
    }
    // Checks saved by versions before 1.2 had ranges and other verdict names.
    static void Upgrade(Seen x) {
        int i = x.Price.IndexOf(" to ");
        if (i > 0 && x.Price.Length < 30) {
            x.Price = x.Price.Substring(i + 4);
            x.Sure = "Rough guess";
        }
        if (x.Ex > 0 && x.Price != "" &&
            (x.Verdict == "WORTH SELLING" || x.Verdict == "WORTH A LITTLE" || x.Verdict == "CHECK BEFORE SELLING" ||
                x.Verdict == "DON'T SELL THIS CHEAP"))
            x.Verdict = x.Ex >= 145 ? "VALUABLE"
                : x.Ex >= 60        ? "GOOD SALE"
                : x.Ex >= 12        ? "DECENT SALE"
                : x.Ex >= 3         ? "SMALL SALE"
                                    : "LOW VALUE";
        x.Price = Short(x.Price);
    }
    // The price shown, in exalted, so different currencies sort properly.
    public static Func<PriceBook> Book;
    public static double Asked(Seen s) {
        var m = System.Text.RegularExpressions.Regex.Match(s.Price, @"([\d.,]+) (divine|chaos|exalted)");
        if (!m.Success) return -1;
        var b = Book == null ? null : Book();
        string cur = m.Groups[2].Value;
        double rate = cur == "exalted" ? 1 : b == null ? 0 : cur == "divine" ? b.DivEx : b.ChaosEx;
        return rate > 0 ? Item.Num(m.Groups[1].Value) * rate : -1; // without a rate the price is unknown, never guessed
    }
    static string Short(string p) {
        return p.Replace("List for about ", "").Replace("Start at ", "").Replace("Average: ", "").Replace("Maybe ", "");
    }
    public static void Mark(IEnumerable<Seen> l) {
        var x = l.ToList();
        bool on = x.Any(s => s.Listed == DateTime.MinValue);
        foreach (var s in x) s.Listed = on ? DateTime.Now : DateTime.MinValue;
        Save();
    }
    public static bool Dirty; // a new check is written a moment after its card is on screen
    public static void Flush() {
        if (Dirty) Save();
    }
    static void Save() {
        Dirty = false;
        if (FilePath == "") return;
        Files.Save(FilePath,
            tmp => File.WriteAllLines(tmp,
                All.Select(
                       s => string.Join("\t",
                           new[] { s.T.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), s.Key,
                               s.Ex.ToString("0.###", CultureInfo.InvariantCulture), s.Tone.ToString(), s.Name, s.Verdict, s.Price, s.Url,
                               s.Rarity, s.Sure,
                               s.Listed == DateTime.MinValue ? ""
                                                             : s.Listed.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) }))
                    .ToArray()));
        if (Changed != null) Changed();
    }
    // Checking the same item again updates its row instead of adding another.
    public static void Add(string text, Result r) {
        string k = Id(text);
        var was = All.FirstOrDefault(s => s.Key == k);
        All.RemoveAll(s => s.Key == k);
        All.RemoveAll(s => s.T < DateTime.Now.AddDays(-Days));
        if (All.Count >= Most) All.RemoveRange(0, All.Count - Most + 1);
        All.Add(new Seen { T = DateTime.Now, Key = k, Ex = r.Ex,
            Tone = r.Tone == Tone.High ? 2
                : r.Tone == Tone.Maybe ? 1
                                       : 0,
            Name = Clean(r.Title +
                (r.Sub.Contains("  -  ") && !r.Title.Contains(r.Sub.Substring(0, r.Sub.IndexOf("  -  ")))
                        ? " (" + r.Sub.Substring(0, r.Sub.IndexOf("  -  ")) + ")"
                        : "")),
            Verdict = Clean(r.Act != "" && !r.Wait ? r.Act : r.Verdict), Price = Short(Clean(r.Price)), Url = Clean(r.Url),
            Rarity = Clean(r.Rarity), Sure = Clean(r.Sure), Listed = was == null ? DateTime.MinValue : was.Listed });
        Dirty = true;
    }
    // Empties the list and deletes the request log with it.
    public static void Clear() {
        All.Clear();
        Save();
        Sage.ClearLog();
    }
    public static void Remove(IEnumerable<Seen> l) {
        var x = l.ToList();
        All.RemoveAll(s => x.Contains(s));
        Save();
    }
}
}

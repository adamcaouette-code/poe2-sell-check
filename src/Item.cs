using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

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
    public int Uses; // left on a tablet
    // The level a character needs to use it. 0 if it doesn't say.
    public int Level {
        get {
            string s;
            var m = Regex.Match(Props.TryGetValue("Requires", out s) ? s : "", @"Level (\d+)");
            return m.Success ? Int(m.Groups[1].Value, 1000) : 0;
        }
    }
    public bool Plain; // copied without the lines that tell which mod is which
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

    // The item's text without the price note at its end. Putting a price on an item doesn't make it a different item.
    static readonly Regex Note = new Regex(@"-+\s*Note:[^\n]*\s*$");
    public static string WithoutNote(string text) { return Note.Replace(text, "").Trim(); }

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
            // a premium version of a base the tables don't list isn't the plain one
            foreach (var p in new[] { "Runemastered ", "Runeforged " })
                if (b != "" && it.Name.Contains(p + b)) it.Base = p + b;
        }
        bool advanced = text.Contains("Modifier \"") || text.Contains("{ ");
        it.Plain = !advanced && (it.Rarity == "Rare" || it.Rarity == "Magic");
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
                if ((m = Regex.Match(raw, @"^Stack Size:\s*(\d[\d,\.\s]*)/")).Success) {
                    it.Stack = Math.Max(1, Int(Regex.Replace(m.Groups[1].Value, @"\D", ""), 10000000));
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
                    if ((m = Regex.Match(raw, @"^([A-Za-z ]+):\s*(.+)$")).Success ||
                        (m = Regex.Match(raw, @"^(Recovers|Lasts|Consumes) (\d.*)$")).Success)
                        it.Props[m.Groups[1].Value] = m.Groups[2].Value;
                    continue;
                }
                if (raw.StartsWith("(")) continue;
                if ((m = Regex.Match(raw, @"^(\d+) uses? remaining$")).Success) it.Uses = Int(m.Groups[1].Value, 1000);
                string kind = head != null ? head.Kind : "";
                if ((m = Regex.Match(raw, @"\s*\((rune|enchant|implicit|fractured|desecrated|crafted|mutated)\)$")).Success &&
                    (m.Groups[1].Value == "rune" || m.Groups[1].Value == "enchant" || m.Groups[1].Value == "implicit"))
                    kind = m.Groups[1].Value;
                bool frac = raw.Contains("(fractured)");
                if (kind == "") {
                    if (advanced || !Regex.IsMatch(raw, @"\d") && !raw.StartsWith("Allocates ")) continue;
                    kind = "explicit";
                }
                it.Mods.Add(MakeMod(raw, kind, head == null ? 0 : head.Tier, frac));
            }
        }
        return it;
    }
    // One mod on its own, the way a build file writes it.
    public static Mod ReadMod(string line) { return MakeMod(line, "explicit", 0, false); }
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
        t = Regex.Replace(t, @"(\d)\(-?[\d\.]+(?:--?[\d\.]+)?\)", "$1"); // "+4(3-5)" and "+4(4)" are both +4
        var vals = Regex.Matches(t, @"\d+(?:\.\d+)?").Cast<Match>().Select(x => Num(x.Value)).ToArray();
        string key = Regex.Replace(t, @"[+]?\d+(?:\.\d+)?", "#").ToLowerInvariant();
        return new Mod { Kind = kind, Text = t, Key = key, Tier = tier, V = vals, Roll = n > 0 ? sum / n : -1, Fractured = frac };
    }
    // The average hit of one damage type on a weapon, like "Physical Damage".
    public double Hit(string kind) {
        string v;
        if (!Props.TryGetValue(kind, out v)) return 0;
        var r = Range(v);
        return (r[0] + r[1]) / 2;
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
}

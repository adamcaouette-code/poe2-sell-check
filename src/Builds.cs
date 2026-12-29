using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace SellCheck {
// What a guide asks for: which stats, in which slots. Its exact items don't matter, except for uniques, which are kept by name.
class Build {
    public string Name = "";
    // One line per thing it lists: slot, kind (M a mod, W words, U a unique, B a base), text
    public List<string[]> Asks = new List<string[]>();
    readonly Dictionary<string, HashSet<string>> bySlot = new Dictionary<string, HashSet<string>>();
    readonly Dictionary<string, int> slots = new Dictionary<string, int>();
    public readonly Dictionary<string, double> Asked =
        new Dictionary<string, double>(); // the number it gives for mods this app doesn't know
    public readonly HashSet<string> WeaponTypes = new HashSet<string>(), Levels = new HashSet<string>();
    readonly Dictionary<string, List<string>> uniques = new Dictionary<string, List<string>>();

    // Both rings and both hands are looked at together: a stat wanted on one is just as good on the other.
    public static string Family(string slot) { return slot == "Offhand1" ? "Weapon1" : slot == "Ring2" ? "Ring1" : slot; }
    public static Traits.Place PlaceOf(string slot, string type) {
        return Family(slot) == "Weapon1"
            ? (Regex.IsMatch(type, "Shield|Buckler|Targe|Focus")                                      ? Traits.Place.Armour
                      : Regex.IsMatch(type, "Wand|Staff|Sceptre|Quiver") && !type.Contains("Quarter") ? Traits.Place.Other
                                                                                                      : Traits.Place.Weapon)
            : Regex.IsMatch(slot, "^(Helm|Body|Gloves|Boots)") ? Traits.Place.Armour
                                                               : Traits.Place.Other;
    }
    static string TypeOf(string b) {
        KeyValuePair<int, string> t;
        return Brain.Bases.TryGetValue(b, out t) ? t.Value : "";
    }
    // Works out the wanted stats from the lines above.
    public void Learn() {
        foreach (var g in Asks.GroupBy(a => a[0])) {
            string fam = Family(g.Key), type = g.Where(a => a[1] == "B").Select(a => TypeOf(a[2])).FirstOrDefault(t => t != "") ?? "";
            var at = PlaceOf(g.Key, type);
            if (fam == "Weapon1" && type != "") WeaponTypes.Add(type);
            if (!bySlot.ContainsKey(fam)) bySlot[fam] = new HashSet<string>();
            var here = new HashSet<string>();
            foreach (var a in g) {
                if (a[1] == "U") {
                    if (!uniques.ContainsKey(fam)) uniques[fam] = new List<string>();
                    uniques[fam].Add(a[2]);
                } else if (a[1] == "W")
                    here.UnionWith(Traits.FromWords(a[2], at));
                else if (a[1] == "M")
                    foreach (var t in Traits.Of(Item.ReadMod(a[2]), at)) {
                        if (t.Value < 0) continue;
                        here.Add(t.Key);
                        if (t.Key.StartsWith("g:") && t.Value > 0) Asked[t.Key] = t.Value;
                    }
            }
            foreach (var id in here) {
                bySlot[fam].Add(id);
                int n;
                slots.TryGetValue(id, out n);
                slots[id] = n + 1;
                if (id.StartsWith("lvl:")) Levels.Add(id.Substring(4));
            }
        }
    }
    static bool Covers(string wide, string type) {
        return wide == "" || wide == type || type.EndsWith(" " + wide) || (wide == "attack" && (type == "melee" || type == "projectile"));
    }
    // "+2 to all skills" helps a build that asks for melee levels, and so does a stat under a slightly different name.
    IEnumerable<string> Same(string id) {
        yield return id;
        int i = id.IndexOf(':');
        string kind = i < 0 ? "" : id.Substring(0, i), what = id.Substring(i + 1);
        if (kind == "lvl")
            foreach (var l in Levels)
                if (l != what && Covers(what, l)) yield return "lvl:" + l;
        if (kind == "def" || kind == "flat" || kind == "inc")
            foreach (var k in new[] { "def:", "flat:", "inc:" })
                if (k != kind + ":") yield return k + what;
        if (kind == "add" || kind == "wep") yield return (kind == "add" ? "wep:" : "add:") + what;
        if (id == "as") yield return "wep:speed";
        if (id == "wep:speed") yield return "as";
        if (id == "wep:physical") yield return "wep:inc";
        if (id == "wep:inc") yield return "wep:physical";
        if (id == "defl") yield return "deflpct";
        if (id == "deflpct") yield return "defl";
    }
    public bool WantsIn(string slot, string id) {
        HashSet<string> h;
        return bySlot.TryGetValue(Family(slot), out h) && Same(id).Any(h.Contains);
    }
    // In how many slots the guide asks for it.
    public int Slots(string id) {
        int n;
        return Same(id).Select(x => slots.TryGetValue(x, out n) ? n : 0).DefaultIfEmpty(0).Max();
    }
    public List<string> Uniques(string slot) {
        List<string> u;
        return uniques.TryGetValue(Family(slot), out u) ? u : new List<string>();
    }
    // The stats it leans on most, best first, in a few words each.
    public List<string> Top() {
        return slots.Keys.Where(x => !x.StartsWith("g:"))
            .GroupBy(TopName)
            .OrderByDescending(g => g.Sum(x => slots[x] * Importance(x)) / (g.Key == "resistances" ? 2 : 1))
            .ThenBy(g => g.Key)
            .Select(g => g.Key)
            .ToList();
    }
    static string TopName(string id) {
        int i = id.IndexOf(':');
        string kind = i < 0 ? "" : id.Substring(0, i), what = id.Substring(i + 1);
        if (id == "wep:speed" || id == "as") return "attack speed";
        if (id == "wep:inc") return "physical damage";
        if (kind == "wep" || kind == "add") return what + " damage";
        if (kind == "def" || kind == "flat" || kind == "inc")
            return what == "ar" ? "armour" : what == "ev" ? "evasion" : what == "es" ? "energy shield" : "runic ward";
        if (id == "fire" || id == "cold" || id == "lightning") return "resistances";
        if (id == "defl" || id == "deflpct") return "deflection";
        return Regex.Replace(Traits.Get(id).Text, "^#%? (to |increased )?", "");
    }
    static double Importance(string id) {
        return id.StartsWith("wep:") ? 2 : id.StartsWith("def:") ? 0.9 : id == "ms" ? 1 : Traits.Get(id).Weight;
    }
}

// The builds you imported, kept in one text file on this computer.
static class Builds {
    const int Most = 40, MostLines = 400, FileMax = 256 << 10, ZipMax = 4 << 20;
    public static List<Build> All = new List<Build>();
    static string file = "";
    static string Clean(string s, int max) {
        s = Regex.Replace(new string((s ?? "").Select(c => char.IsControl(c) ? ' ' : c).ToArray()), " +", " ").Trim();
        return s.Length > max ? s.Substring(0, max) : s;
    }
    public static Build Find(string name) { return All.FirstOrDefault(b => b.Name == name); }
    public static void Load(string f) {
        file = f;
        All = new List<Build>();
        Build b = null;
        foreach (var l in Files.Lines(f, 2 << 20)) {
            var p = l.Split('\t');
            if (p.Length == 2 && p[0] == "BUILD") {
                if (All.Count >= Most) break;
                All.Add(b = new Build { Name = Clean(p[1], 80) });
            } else if (p.Length == 3 && b != null && SlotOk(p[0]) && p[1].Length == 1 && "MWUB".Contains(p[1]) && b.Asks.Count < MostLines)
                b.Asks.Add(new[] { p[0], p[1], Clean(p[2], 200) });
        }
        foreach (var x in All) x.Learn();
    }
    static bool Save() {
        return Files.Save(file,
            tmp => File.WriteAllLines(tmp,
                All.SelectMany(b => new[] { "BUILD\t" + b.Name }.Concat(b.Asks.Select(a => string.Join("\t", a)))).ToArray(),
                new UTF8Encoding(false)));
    }
    static bool SlotOk(string s) {
        return Regex.IsMatch(s, "^(Weapon1|Offhand1|Helm1|BodyArmour1|Gloves1|Boots1|Amulet1|Belt1|Ring1|Ring2)$");
    }

    // Reads one of the game's own .build files. They're made by strangers, so nothing in them is trusted: only slot names and plain text are taken.
    public static Build Read(string json, string fallback) {
        var root =
            new JavaScriptSerializer { MaxJsonLength = FileMax, RecursionLimit = 20 }.DeserializeObject(json) as Dictionary<string, object>;
        object v;
        if (root == null || !root.TryGetValue("inventory_slots", out v) || !(v is object[])) return null;
        object name;
        var b = new Build { Name = Clean(root.TryGetValue("name", out name) ? name as string : "", 80) };
        // the game cuts long names, often in the middle of a bracket
        string whole = Regex.Replace(b.Name, @"\s*\[[^\]]*$", "").Trim();
        b.Name = whole == b.Name && whole.Length >= 40 && whole.Contains(" ") ? whole.Substring(0, whole.LastIndexOf(' ')) : whole;
        if (b.Name == "") b.Name = Clean(fallback, 80);
        foreach (var o in (object[])v) {
            var s = o as Dictionary<string, object>;
            object id, t;
            if (s == null || !s.TryGetValue("inventory_id", out id) || !(id is string) || !SlotOk((string)id)) continue;
            string slot = (string)id;
            if (s.TryGetValue("unique_name", out t) && t is string && Clean((string)t, 80) != "" && b.Asks.Count < MostLines)
                b.Asks.Add(new[] { slot, "U", Clean((string)t, 80) });
            if (!s.TryGetValue("additional_text", out t) || !(t is string)) continue;
            // colours and sizes are written like <red>{words}
            string text = Regex.Replace((string)t, @"<[\w:]+>\{|\}", "");
            foreach (var raw in text.Split('\n').Take(40)) {
                string l = Clean(Regex.Replace(raw, @"^\s*(\d+[.)]|[-*•])\s*", ""), 200);
                if (l == "" || b.Asks.Count >= MostLines) continue;
                if (Brain.Bases.ContainsKey(l))
                    b.Asks.Add(new[] { slot, "B", l });
                else if (Regex.IsMatch(l, @"\d") && !Regex.IsMatch(l, "[>/]"))
                    b.Asks.Add(new[] { slot, "M", l });
                else
                    b.Asks.Add(new[] { slot, "W", l });
            }
        }
        if (!b.Asks.Any(a => a[1] != "B")) return null;
        b.Learn();
        return b;
    }
    static byte[] AtMost(Stream s, int max) {
        using (var m = new MemoryStream()) {
            var buf = new byte[8192];
            int n;
            while ((n = s.Read(buf, 0, buf.Length)) > 0) {
                if (m.Length + n > max) return null;
                m.Write(buf, 0, n);
            }
            return m.ToArray();
        }
    }
    static Build Try(byte[] b, string name) {
        if (b == null) return null;
        try {
            return Read(new UTF8Encoding(false).GetString(b).TrimStart('\uFEFF'), Path.GetFileNameWithoutExtension(name));
        } catch (Exception) {
            return null; // not a build
        }
    }
    // Takes .build files, or a zip with some in it. The zip is read in memory and nothing in it is ever written to disk.
    public static List<Build> Import(IEnumerable<string> paths, out string problem) {
        var got = new List<Build>();
        problem = "";
        foreach (var p in paths.Take(Most)) {
            try {
                using (var f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) {
                    if (f.Length > ZipMax) continue;
                    if (!p.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) {
                        got.Add(Try(AtMost(f, FileMax), Path.GetFileName(p)));
                        continue;
                    }
                    using (var z = new ZipArchive(f,
                               ZipArchiveMode.Read)) foreach (var e in z.Entries
                                                                  .Where(e => e.Name.EndsWith(".build", StringComparison.OrdinalIgnoreCase))
                                                                  .Take(Most)) using (var s = e.Open())
                        got.Add(Try(AtMost(s, FileMax), e.Name));
                }
            } catch (Exception) {} // counted as nothing found
        }
        got.RemoveAll(b => b == null);
        if (got.Count == 0) {
            problem = "No build found in that file. It needs gear in it.";
            return got;
        }
        foreach (var b in got) All.RemoveAll(x => x.Name == b.Name);
        All.InsertRange(0, got.GroupBy(b => b.Name).Select(g => g.Last()));
        if (All.Count > Most) All.RemoveRange(Most, All.Count - Most);
        if (!Save()) problem = "Imported, but it couldn't be saved. Check that your disk isn't full.";
        return got;
    }
}
}

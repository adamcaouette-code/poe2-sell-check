using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace SellCheck {
// One thing gear can give you, like life or fire resistance.
class Trait {
    public string Id, Text, Short; // Text and Short hold a # where the number goes
    public double Strong;          // about what one strong mod gives
    public double Weight;          // how much a strong mod of it matters, before looking at the build
    public char Group;             // D damage, S staying alive, U everything else
}

// Turns mods into traits, so two items can be compared, and so a build's wanted mods and an item's real ones use the same words.
static class Traits {
    public enum Place { Weapon, Armour, Other }
    static readonly Dictionary<string, Trait> known = new Dictionary<string, Trait>();
    static void T(string id, char group, double strong, double weight, string text, string shorter = "") {
        known[id] =
            new Trait { Id = id, Group = group, Strong = strong, Weight = weight, Text = text, Short = shorter == "" ? text : shorter };
    }
    static Traits() {
        T("life", 'S', 100, 1, "# life");
        T("lifepct", 'S', 8, 1, "#% maximum life", "#% life");
        foreach (var e in new[] { "fire", "cold", "lightning" }) T(e, 'S', 35, 0.8, "#% " + e + " resistance", "#% " + e + " res");
        T("chaos", 'S', 20, 0.8, "#% chaos resistance", "#% chaos res");
        T("maxres", 'S', 2, 1.4, "#% maximum resistances", "#% max res");
        T("defl", 'S', 24, 0.8, "#% of evasion as deflection", "#% deflection");
        T("deflpct", 'S', 10, 0.6, "#% deflection rating", "#% deflection");
        T("flat:ar", 'S', 200, 0.4, "# armour");
        T("flat:ev", 'S', 150, 0.4, "# evasion");
        T("flat:es", 'S', 60, 0.5, "# energy shield", "# ES");
        T("inc:ar", 'S', 33, 0.6, "#% increased armour", "#% armour");
        T("inc:ev", 'S', 33, 0.6, "#% increased evasion", "#% evasion");
        T("inc:es", 'S', 33, 0.6, "#% increased energy shield", "#% ES");
        T("block", 'S', 25, 0.8, "#% block chance", "#% block");
        T("stun", 'S', 200, 0.2, "# stun threshold");
        T("regen", 'S', 15, 0.3, "# life regeneration", "# life regen");
        T("def:ar", 'S', 1, 0, "# armour");
        T("def:ev", 'S', 1, 0, "# evasion");
        T("def:es", 'S', 1, 0, "# energy shield", "# ES");
        T("def:ward", 'S', 1, 0, "# runic ward", "# ward");
        T("ms", 'U', 30, 2, "#% movement speed", "#% move speed");
        T("spirit", 'U', 45, 1.2, "# Spirit");
        T("spiritpct", 'U', 50, 1.2, "#% increased Spirit", "#% Spirit");
        T("mana", 'U', 90, 0.3, "# mana");
        T("rarity", 'U', 18, 0.4, "#% item rarity", "#% rarity");
        foreach (var a in new[] { "Strength", "Dexterity", "Intelligence" }) T(a.ToLowerInvariant(), 'U', 30, 0.25, "# " + a);
        T("lifekill", 'U', 20, 0.15, "# life per kill");
        T("manakill", 'U', 20, 0.1, "# mana per kill");
        T("leech", 'U', 7, 0.3, "#% leech");
        T("sockets", 'U', 1, 0.3, "# rune socket");
        T("as", 'D', 14, 0.9, "#% attack speed");
        T("cs", 'D', 20, 0.8, "#% cast speed");
        T("accuracy", 'D', 300, 0.3, "# accuracy");
        T("crit", 'D', 35, 0.6, "#% critical hit chance", "#% crit chance");
        T("basecrit", 'D', 3, 0.8, "#% to critical hit chance", "#% base crit");
        T("critd", 'D', 30, 0.6, "#% critical damage", "#% crit damage");
        T("add:physical", 'D', 14, 0.9, "# added physical damage", "# added phys");
        T("add:chaos", 'D', 14, 0.9, "# added chaos damage", "# added chaos");
        foreach (var e in new[] { "fire", "cold", "lightning" }) T("add:" + e, 'D', 24, 0.6, "# added " + e + " damage", "# added " + e);
        T("eleatk", 'D', 80, 0.6, "#% elemental attack damage", "#% ele damage");
        T("extra", 'D', 25, 0.9, "#% of damage as extra", "#% extra damage");
        T("poison", 'D', 30, 0.9, "#% poison magnitude", "#% poison");
        T("wither", 'D', 30, 0.8, "#% withered magnitude", "#% withered");
        T("ailment", 'D', 20, 0.9, "#% ailment magnitude", "#% ailments");
        T("faster", 'D', 14, 0.9, "#% faster damaging ailments", "#% faster ailments");
        // On a weapon these are already part of its DPS. They're listed, but not counted a second time.
        T("wep:speed", 'D', 1, 0, "#% attack speed");
        T("wep:inc", 'D', 1, 0, "#% physical damage", "#% phys damage");
        foreach (var e in new[] { "physical", "fire", "cold", "lightning", "chaos" })
            T("wep:" + e, 'D', 1, 0, "# added " + e + " damage", "# added " + e);
    }
    // Skill levels and "increased damage" come in too many kinds to list. Anything else is kept under its own words.
    public static Trait Get(string id) {
        Trait t;
        if (known.TryGetValue(id, out t)) return t;
        if (id.StartsWith("lvl:")) {
            string k = id.Substring(4);
            string s = "# " + (k == "" ? "" : k + " ") + "skill levels";
            return new Trait { Id = id, Group = 'D', Strong = 2, Weight = 1, Text = s, Short = s.Replace(" skill", "") };
        }
        if (id.StartsWith("dmg:")) {
            string s = "#% " + id.Substring(4) + " damage";
            return new Trait { Id = id, Group = 'D', Strong = 25, Weight = 0.7, Text = s, Short = s };
        }
        return new Trait { Id = id, Group = 'U', Strong = 1, Weight = 0.5, Text = id.Substring(2), Short = id.Substring(2) };
    }
    public static string Say(string pattern, double v) {
        string n = Math.Round(v, v < 10 ? 1 : 0).ToString("0.#", CultureInfo.InvariantCulture);
        string s = new Regex("#").Replace(pattern, n, 1);
        return n == "1" ? s.Replace("skill levels", "skill level").Replace(" levels", " level") : pattern == "# rune socket" ? s + "s" : s;
    }

    static readonly string[] Ele = { "fire", "cold", "lightning" };
    static readonly Regex
        Damage = new Regex(@"^#% increased ([a-z ]*?) ?damage( with [a-z ]+)?$"),
        Level = new Regex(@"^# to level of all (.*?) ?skills$"),
        LocalDef =
            new Regex(@"^#% increased (armour|evasion|energy shield)( rating)?(, evasion| and evasion| and energy shield)*( rating)?$"),
        Added = new Regex(@"^adds # to # (physical|fire|cold|lightning|chaos) damage( to attacks)?$");
    static KeyValuePair<string, double> P(string id, double v) { return new KeyValuePair<string, double>(id, v); }
    // What one mod gives. Numbers for local weapon damage and defences are only there to say that the mod is on it.
    public static List<KeyValuePair<string, double>> Of(Mod m, Place at) {
        var o = new List<KeyValuePair<string, double>>();
        string k = m.Key;
        double v = m.V.Length > 0 ? m.V[0] : 0;
        if (k.StartsWith("-")) {
            k = k.Substring(1);
            v = -v;
        }
        if (k.Contains("#% reduced ")) {
            k = k.Replace("#% reduced ", "#% increased ");
            v = -v;
        }
        Match x;
        if (k == "# to maximum life")
            o.Add(P("life", v));
        else if (k == "#% increased maximum life")
            o.Add(P("lifepct", v));
        else if (k == "# to maximum mana")
            o.Add(P("mana", v));
        else if ((x = Regex.Match(k, @"^#% to (\w+)( and (\w+))? resistances?$")).Success) {
            foreach (var e in new[] { x.Groups[1].Value, x.Groups[3].Value })
                if (e == "chaos" || Ele.Contains(e)) o.Add(P(e, v));
        } else if (k == "#% to all elemental resistances")
            o.AddRange(Ele.Select(e => P(e, v)));
        else if (Regex.IsMatch(k, @"^#% to (maximum \w+ resistance|all maximum (elemental )?resistances)$"))
            o.Add(P("maxres", k.Contains(" all ") ? v * 2 : v));
        else if (Regex.IsMatch(k, "deflection rating equal to #% of evasion"))
            o.Add(P("defl", v));
        else if (k == "#% increased deflection rating")
            o.Add(P("deflpct", v));
        else if (k == "#% increased block chance")
            o.Add(P("block", v));
        else if (k == "# to stun threshold")
            o.Add(P("stun", v));
        else if (k == "# life regeneration per second")
            o.Add(P("regen", v));
        else if (k == "#% increased movement speed")
            o.Add(P("ms", v));
        else if (k == "# to spirit")
            o.Add(P("spirit", v));
        else if (k == "#% increased spirit")
            o.Add(P("spiritpct", v));
        else if (k == "#% increased rarity of items found")
            o.Add(P("rarity", v));
        else if (k == "# to all attributes")
            o.AddRange(new[] { "strength", "dexterity", "intelligence" }.Select(a => P(a, v)));
        else if ((x = Regex.Match(k, @"^# to (strength|dexterity|intelligence)( and (strength|dexterity|intelligence))?$")).Success) {
            o.Add(P(x.Groups[1].Value, v));
            if (x.Groups[3].Success) o.Add(P(x.Groups[3].Value, v));
        } else if (k == "gain # life per enemy killed")
            o.Add(P("lifekill", v));
        else if (k == "gain # mana per enemy killed")
            o.Add(P("manakill", v));
        else if (Regex.IsMatch(k, @"^leeche?s? #% of "))
            o.Add(P("leech", v));
        else if ((x = Level.Match(k)).Success)
            o.Add(P("lvl:" + x.Groups[1].Value, v));
        else if (Regex.IsMatch(k, @"^#% increased attack speed$"))
            o.Add(P(at == Place.Weapon ? "wep:speed" : "as", v));
        else if (k == "#% increased cast speed")
            o.Add(P("cs", v));
        else if (k == "# to accuracy rating")
            o.Add(P("accuracy", v));
        else if (k == "#% to critical hit chance")
            o.Add(P("basecrit", v));
        else if (Regex.IsMatch(k, @"^#% increased critical hit chance( for (spells|attacks))?$"))
            o.Add(P("crit", v));
        else if (Regex.IsMatch(k, @"^#% (increased|to) critical (spell )?damage bonus( for attack damage| for spell damage)?$"))
            o.Add(P("critd", v));
        else if (k == "#% increased elemental damage with attacks")
            o.Add(P("eleatk", v));
        else if (k == "#% increased physical damage" && at == Place.Weapon)
            o.Add(P("wep:inc", v));
        else if ((x = Added.Match(k)).Success && m.V.Length > 1)
            o.Add(P((at == Place.Weapon && !x.Groups[2].Success ? "wep:" : "add:") + x.Groups[1].Value, (m.V[0] + m.V[1]) / 2));
        else if (Regex.IsMatch(k, @"^gain #% of .*damage as extra"))
            o.Add(P("extra", v));
        else if (k.Contains("magnitude of poison"))
            o.Add(P("poison", v));
        else if (k.Contains("withered magnitude") || k.Contains("magnitude of withered"))
            o.Add(P("wither", v));
        else if (Regex.IsMatch(k, @"magnitude of (damaging )?ailments"))
            o.Add(P("ailment", v));
        else if (Regex.IsMatch(k, @"^damaging ailments deal damage #% faster"))
            o.Add(P("faster", v));
        else if ((x = Damage.Match(k)).Success)
            o.Add(P("dmg:" + (x.Groups[1].Value == "" ? "all" : x.Groups[1].Value), v));
        else if (LocalDef.IsMatch(k) || Regex.IsMatch(k, "^#% increased maximum energy shield$")) {
            foreach (var d in DefKinds(k)) o.Add(P((at == Place.Armour ? "def:" : "inc:") + d, v));
        } else if (Regex.IsMatch(k, @"^# to (armour|evasion rating|maximum energy shield|maximum runic ward)$")) {
            foreach (var d in DefKinds(k)) o.Add(P((at == Place.Armour || d == "ward" ? "def:" : "flat:") + d, v));
        } else
            o.Add(P("g:" + k, v));
        return o;
    }
    static IEnumerable<string> DefKinds(string k) {
        if (k.Contains("armour")) yield return "ar";
        if (k.Contains("evasion")) yield return "ev";
        if (k.Contains("energy shield")) yield return "es";
        if (k.Contains("ward")) yield return "ward";
    }
    // Guides often write a plain list, like "Life > resistances". Those words count too.
    static readonly string[][] Words = { new[] { @"move(ment)? speed", "ms" }, new[] { @"\blife\b(?! (per|on|regen))", "life" },
        new[] { @"\bspirit\b", "spirit" }, new[] { @"chaos res", "chaos" },
        new[] { @"(?<!chaos )\bres(istance)?s?\b", "fire cold lightning" }, new[] { @"attack speed", "as" }, new[] { @"cast speed", "cs" },
        new[] { @"crit(ical)?( hit| strike)? chance", "crit" }, new[] { @"crit(ical)? (damage|multi)", "critd" },
        new[] { @"\brarity\b", "rarity" }, new[] { @"\bmana\b(?! (per|on))", "mana" }, new[] { @"\baccuracy\b", "accuracy" },
        new[] { @"\bstrength\b", "strength" }, new[] { @"\bdexterity\b", "dexterity" }, new[] { @"\bintelligence\b", "intelligence" },
        new[] { @"\bevasion\b", "def:ev" }, new[] { @"energy shield", "def:es" }, new[] { @"(?<!body )\barmou?r\b", "def:ar" },
        new[] { @"phys(ical)?( damage| dps)", "wep:physical" }, new[] { @"chaos damage", "wep:chaos" }, new[] { @"poison", "poison" },
        new[] { @"withered", "wither" }, new[] { @"ailment", "ailment" }, new[] { @"deflect", "defl" }, new[] { @"block", "block" } };
    public static IEnumerable<string> FromWords(string line, Place at) {
        string s = line.ToLowerInvariant();
        var lv = Regex.Match(s, @"(\w+)?\s*skill levels?|level of (?:all )?(\w+)? ?skills?");
        if (lv.Success) {
            string k = lv.Groups[1].Value + lv.Groups[2].Value;
            yield return "lvl:" +
                (new[] { "melee", "attack", "projectile", "spell", "minion", "fire", "cold", "lightning", "chaos", "physical" }.Contains(k)
                        ? k
                        : "");
        }
        foreach (var w in Words)
            if (Regex.IsMatch(s, w[0]))
                foreach (var id in w[1].Split(' ')) {
                    if (at != Place.Weapon && id.StartsWith("wep:"))
                        yield return "add:" + id.Substring(4);
                    else if (at == Place.Weapon && id == "as")
                        yield return "wep:speed";
                    else if (at != Place.Armour && id.StartsWith("def:"))
                        yield return "flat:" + id.Substring(4);
                    else
                        yield return id;
                }
    }
}
}

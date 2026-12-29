using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace SellCheck {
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

// What makes gear good: every base, the best rolls at each item level, and the cutoffs buyers use.
public static partial class Brain {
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
    // The highest mod level an item for a character of this level can have: a mod adds 80% of its level to what the item needs.
    static int ModLevelFor(int level) { return (int)((level + 0.99) / 0.8); }
    // The highest DPS any weapon of this type could have for a character of this level. Runeforged ones aren't leveling gear, whatever they need.
    static double BestDpsAtLevel(string bas, int level) {
        KeyValuePair<int, string> me;
        if (!Bases.TryGetValue(bas, out me)) return 0;
        double top;
        return Bases.Where(b => b.Value.Value == me.Value && b.Value.Key <= level && !b.Key.StartsWith("Rune"))
            .Select(b => MaxDps(b.Key, ModLevelFor(level), out top))
            .DefaultIfEmpty(0)
            .Max();
    }
    // Best total each stat can reach by item level, and each armour base's share of the best defence for its kind. See mkgear.py.
    public static Dictionary<string, List<double[]>> Best = new Dictionary<string, List<double[]>>(),
                                                     DefCap = new Dictionary<string, List<double[]>>();
    static double BestAt(Dictionary<string, List<double[]>> d, string k, int ilvl, out double end) {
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
    static Dictionary<string, double> FitToItemLevel(Item it, Slot sl) {
        var was = new Dictionary<string, double>();
        if (it.Rarity != "Rare" || it.ILvl <= 0) return was;
        string cls = DefKey(it.Class);
        foreach (var x in sl.Stats) {
            if (x.Id == "dps") continue;
            double end, v = x.Id == "def" ? BestAt(DefCap, it.Base, it.ILvl, out end) : BestAt(Best, cls + "/" + x.Id, it.ILvl, out end);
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
    public static Dictionary<string, double[]> CoinRolls = new Dictionary<string, double[]>();
    // Every base item with the level it needs and its type.
    public static Dictionary<string, KeyValuePair<int, string>> Bases = new Dictionary<string, KeyValuePair<int, string>>();
    public static string FindBase(string name) {
        string best = "";
        foreach (var b in Bases.Keys)
            if (b.Length > best.Length && ContainsWord(name, b)) best = b;
        return best;
    }
    static bool ContainsWord(string s, string w) {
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
             rar = S("rarity", "item rarity", 15, c == "Boots" || c == "Gloves" ? 18 : 25), // 18 is the most those two can roll
            def = S("def", "defences", 45, 62);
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
                    Stats = new[] { S("life", "life", 120, 140), S("mana", "mana", 80, 90), res, chaos, S("attr", "strength", 31, 36),
                        S("charm", "charm slots", 1, 2), S("lvl", "minion skill levels", 1, 2), S("jdef", "energy shield", 62, 71),
                        S("jarm", "armour", 226, 268) } };
            case "Quivers":
                return new Slot { Cat = "armour.quiver", Must = new[] { "as", "lvl", "eflat", "pflat", "crit", "critd", "bowdmg", "proj" },
                    MustText = "a top-tier attack mod, like attack speed, critical damage or projectile levels",
                    Stats = new[] { S("as", "attack speed", 11, 14), S("lvl", "projectile skill levels", 1, 1),
                        S("eflat", "added elemental attack damage", 20, 24), pflat, S("critd", "critical damage", 30, 35),
                        S("crit", "critical hit chance", 30, 35), S("bowdmg", "damage with bow skills", 36, 41),
                        S("proj", "chance for an extra projectile", 25, 41) } };
            case "Wands": return CasterSlot("weapon.wand", new double[] { 3, 4, 47, 52, 71, 95, 25, 28, 25, 28, 54, 60, 30, 35, 105, 125 });
            case "Staves":
                return CasterSlot("weapon.staff", new double[] { 4, 5, 77, 88, 130, 170, 49, 55, 38, 43, 80, 90, 45, 53, 209, 249 });
            case "Foci": return CasterSlot("armour.focus", new double[] { 1, 1, 18, 20, 50, 75, 24, 28, 22, 25, 47, 54, 25, 30, 105, 125 });
            case "Sceptres":
                return new Slot { Cat = "weapon.sceptre", Must = new[] { "spiritpct", "lvl", "allies" },
                    MustText = "50%+ increased Spirit, +3 minion levels or high ally damage",
                    Stats = new[] { S("spiritpct", "increased Spirit", 51, 56), S("lvl", "minion skill levels", 3, 4),
                        S("allies", "damage for allies", 75, 90), S("mana", "mana", 105, 125) } };
            case "Bows": return WeaponSlot("weapon.bow", 290, 420, 3, 4, 14, 17, 73, 87);
            case "Crossbows": return WeaponSlot("weapon.crossbow", 450, 650, 4, 5, 14, 17, 100, 120);
            case "Quarterstaves": return WeaponSlot("weapon.warstaff", 440, 630, 4, 5, 23, 26, 100, 120);
            case "Talismans": return WeaponSlot("weapon.talisman", 460, 670, 4, 5, 23, 26, 100, 120);
            case "Traps": {
                var t = WeaponSlot("weapon.trap", 445, 645, 4, 5, 14, 17, 100, 120);
                t.Stats = t.Stats.Where(x => x.Id != "proj")
                              .Concat(new[] { S("tcd", "trap cooldown speed", 24, 32), S("tlimit", "trap limit", 2, 3) })
                              .ToArray();
                return t;
            }
            case "Spears": return WeaponSlot("weapon.spear", 390, 570, 3, 4, 23, 26, 73, 87);
            case "Flails": return WeaponSlot("weapon.flail", 320, 465, 3, 4, 23, 26, 73, 87);
            case "One Hand Maces": return WeaponSlot("weapon.onemace", 370, 540, 3, 4, 23, 26, 73, 87);
            case "One Hand Swords": return WeaponSlot("weapon.onesword", 385, 560, 3, 4, 23, 26, 73, 87);
            case "One Hand Axes": return WeaponSlot("weapon.oneaxe", 350, 505, 3, 4, 23, 26, 73, 87);
            case "Daggers": return WeaponSlot("weapon.dagger", 350, 505, 3, 4, 23, 26, 73, 87);
            case "Claws": return WeaponSlot("weapon.claw", 375, 540, 3, 4, 23, 26, 73, 87);
            case "Two Hand Maces": return WeaponSlot("weapon.twomace", 460, 670, 4, 5, 23, 26, 100, 120);
            case "Two Hand Swords": return WeaponSlot("weapon.twosword", 450, 650, 4, 5, 23, 26, 100, 120);
            case "Two Hand Axes": return WeaponSlot("weapon.twoaxe", 425, 615, 4, 5, 23, 26, 100, 120);
        }
        return null;
    }
    static Slot WeaponSlot(string cat, double g, double gr, double l, double lg, double a, double ag, double e, double eg) {
        return new Slot { Cat = cat, Must = new[] { "dps" }, MustText = "high total DPS (about " + g + "+)",
            Stats =
                new[] { S("dps", "total DPS", g, gr), S("lvl", "skill levels", l, lg), S("basecrit", "base critical hit chance", 3.1, 3.8),
                    S("crit", "critical hit chance", 47, 57), S("critd", "critical damage", 20, 23), S("as", "attack speed", a, ag),
                    S("eleatk", "elemental attack damage", e, eg), S("proj", "chance for an extra projectile", 125, 175) } };
    }
    static Slot CasterSlot(string cat, double[] v) {
        return new Slot { Cat = cat, Must = new[] { "lvl", "spellmore", "spell", "extra" },
            MustText = "top spell levels, spell damage or extra damage",
            Stats = new[] { S("lvl", "spell levels", v[0], v[1]), S("spellmore", "more spell damage", v[2], v[3]),
                S("spell", "increased damage", v[4], v[5]), S("extra", "damage gained as extra", v[6], v[7]),
                S("cs", "cast speed", v[8], v[9]), S("crit", "spell critical chance", v[10], v[11]),
                S("critd", "critical damage", v[12], v[13]), S("mana", "mana", v[14], v[15]), S("def", "defences", 45, 62),
                S("res", "elemental resistance", 70, 100), S("chaos", "chaos resistance", 20, 24) } };
    }

    // Which scored stat a mod line feeds, and by how much. Runes are skipped because a buyer can add their own.
    static void AddModTo(Item it, Mod m, Dictionary<string, double> t, HashSet<Mod> used) {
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
        AddModTo(it, m, t, new HashSet<Mod>());
        return t.ContainsKey(id);
    }
    static double ModValue(Mod m) {
        return m.V.Length == 0 ? 0 : m.V.Length > 1 && m.Key.StartsWith("adds") ? (m.V[0] + m.V[1]) / 2 : m.V[0];
    }
    static readonly Regex Dull = new Regex(
        @"light radius|stun|attribute requirement|thorns|accuracy|bleeding|poison|ignite|freeze|\bshock|flask|mana regeneration|life regeneration|per enemy killed|leech|charm|to (strength|dexterity|intelligence)$");
}
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace SellCheck {
// Rares, magic items and jewels, judged by their mods.
public static partial class Brain {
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

    static bool TopTier(Item it, string id) { return Grade(it, id).StartsWith(" (tier 1"); }
    // The name of a stat in as few words as possible.
    static string ShortName(Item it, Stat s) {
        switch (s.Id) {
            case "dps": return "DPS";
            case "def": {
                double ar = it.Prop("Armour"), ev = it.Prop("Evasion Rating"), es = it.Prop("Energy Shield");
                return (ar > 0 ? 1 : 0) + (ev > 0 ? 1 : 0) + (es > 0 ? 1 : 0) != 1 ? "defences"
                    : ar > 0                                                       ? "armour"
                    : ev > 0                                                       ? "evasion"
                                                                                   : "energy shield";
            }
            case "ms": return "speed";
            case "res": return "res";
            case "chaos": return "chaos res";
            case "rarity": return "rarity";
            case "lvl": return "skill levels";
            case "basecrit":
            case "crit": return "crit chance";
            case "critd": return "crit damage";
            case "eflat": return "added damage";
            case "pflat": return "added phys";
            case "maxres": return "max res";
            case "eleatk": return "ele damage";
            case "spell":
            case "spellmore":
            case "extra": return "spell damage";
            case "proj": return "extra projectile";
            case "spiritpct": return "Spirit";
            case "incdef": return "defences";
        }
        return s.Label.Length <= 18 ? s.Label : "damage";
    }
    public static string Audit(string cls, string text) {
        var it = Item.Parse("Item Class: " + cls + "\nRarity: Rare\nX\nY\n--------\nItem Level: 82\n--------\n" + text);
        var sl = SlotFor(cls);
        var t = new Dictionary<string, double>();
        var u = new HashSet<Mod>();
        foreach (var m in it.Mods) AddModTo(it, m, t, u);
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
            return " Costs about " + PriceBook.Short(t) + " exalted";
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

    static string WhatIsMissing(Item it, Slot sl, Dictionary<string, double> tot, Dictionary<string, double> full, string forLv) {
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
    static readonly Regex OddJewel = new Regex(@"effect of (prefixes|suffixes)");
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
                (g                                ? ""
                        : OddJewel.IsMatch(m.Key) ? "Unusual: "
                                                  : "Filler: ") +
                    m.Text + (g && m.Roll >= 0 ? " (" + Rolled(m.Roll) + ")" : "")));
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
        if (n >= 2) r.Good.Add(n + " wanted mods");
        if (n >= 2 && avg >= 0.67) r.Good.Add("high rolls");
        r.Bad = n == 0 ? "no wanted mods" : n == 1 ? "only 1 wanted mod" : avg <= 0.34 ? "low rolls" : "";
        // Mods that change the jewel's other mods. The rules can't put a value on those, so they don't get to call it junk.
        if (mods.Any(m => OddJewel.IsMatch(m.Key))) {
            r.Miss = r.Bad = "";
            r.Good.Insert(0, "unusual mod");
            r.Lines.Add(new Line('i', "It changes the effect of its own mods, which these rules can't judge."));
            if (r.Tone == Tone.Low) {
                r.Tone = Tone.Maybe;
                r.Verdict = "CHECK BEFORE SELLING";
            }
        }
        return good.OrderByDescending(m => m.Roll).ToList();
    }

    // A strong mod that was read, but that this kind of item has no score for.
    static bool Wasted(Item it, Mod m, Slot sl) {
        return sl != null && new[] { "spirit", "maxres" }.Any(id => Feeds(it, m, id) && !sl.Stats.Any(x => x.Id == id));
    }
    // Levels of different skill types don't add up: +2 melee and +1 minion is +2, not +3. General ones count for every type they cover.
    static void SkillLevels(Item it, Slot sl, Dictionary<string, double> tot) {
        var l = it.Mods.Where(m => m.Kind != "rune" && m.Kind != "enchant" && m.V.Length > 0)
                    .Select(m => new { M = Regex.Match(m.Key, "^# to level of all (.*?) ?skills$"), V = m.V[0] })
                    .Where(x => x.M.Success)
                    .Select(x => new { Type = x.M.Groups[1].Value, x.V })
                    .ToList();
        if (l.Count == 0 || !tot.ContainsKey("lvl")) return;
        Func<string, string, bool> covers = (wide, type) =>
            wide == "" || wide == type || type.EndsWith(" " + wide) || (wide == "attack" && (type == "melee" || type == "projectile"));
        var best = l.Select(x => x.Type)
                       .Distinct()
                       .Select(t => new { Type = t, Sum = l.Where(x => covers(x.Type, t)).Sum(x => x.V) })
                       .OrderByDescending(x => x.Sum)
                       .First();
        tot["lvl"] = best.Sum;
        var s = sl == null ? null : sl.Stats.FirstOrDefault(x => x.Id == "lvl");
        if (s != null) s.Label = (best.Type == "" ? "" : best.Type + " ") + "skill levels";
    }
    // Every mod was read and understood, and all of them together don't come close to one good one. Kept narrow, because this can lead to scrapping.
    static bool Worthless(Item it, Slot sl, Dictionary<string, double> tot, HashSet<Mod> used) {
        if (it.Rarity != "Rare" || it.Hidden > 0 || it.Plain || it.Mods.Count == 0) return false;
        if (it.Mods.Any(m => it.Explicit(m) && !used.Contains(m) && !Dull.IsMatch(m.Key))) return false;
        double sum = 0;
        foreach (var s in sl.Stats.Where(x => tot.ContainsKey(x.Id))) {
            double part = tot[s.Id] / s.Good;
            if (part >= 1 || (s.Id == "dps" && part >= 0.5)) return false;
            if (s.Id != "dps" && s.Id != "def") sum += part; // those two are mostly the base
        }
        return sum < 0.8;
    }
    // Gear for leveling: judged against the best a character of that level could have, whatever its own item level is.
    // Gives the stats that stand out, or null if it's not special. A weapon needs strong damage, other gear needs three good stats with the key one among them.
    static List<Stat> StrongForItsLevel(Item it, Dictionary<string, double> tot) {
        if (it.Rarity != "Rare" || it.Level < 10 || it.Level > 60) return null;
        var sl = SlotFor(it.Class);
        int own = it.ILvl;
        it.ILvl = ModLevelFor(it.Level);
        FitToItemLevel(it, sl);
        it.ILvl = own;
        var hits = sl.Stats.Where(s => s.Id != "dps" && tot.ContainsKey(s.Id) && tot[s.Id] >= s.Good)
                       .OrderByDescending(s => sl.Must != null && sl.Must.Contains(s.Id))
                       .ThenByDescending(s => tot[s.Id] / s.Good)
                       .ToList();
        if (sl.Stats[0].Id == "dps") {
            double best = BestDpsAtLevel(it.Base, it.Level);
            if (best <= 0 || !tot.ContainsKey("dps") || tot["dps"] < best * 0.4) return null;
            sl.Stats[0].Good = best * 0.4;
            hits.Insert(0, sl.Stats[0]);
            return hits;
        }
        return hits.Count >= 3 && (sl.Must == null || sl.Must.Any(id => hits.Any(h => h.Id == id))) ? hits : null;
    }
    static Result Rare(Item it, PriceBook pb, string league, Result r) {
        var sl = SlotFor(it.Class);
        var tot = new Dictionary<string, double>();
        var used = new HashSet<Mod>();
        foreach (var m in it.Mods.Where(m => m.Kind != "rune" && m.Kind != "enchant")) AddModTo(it, m, tot, used);
        SkillLevels(it, sl, tot);
        double dps = it.Dps(true);
        if (dps > 0) tot["dps"] = dps;
        double df = DefPct(it);
        if (df > 0) tot["def"] = df;
        // Safety net: strong mods the rules don't know about should never be called junk.
        var odd =
            it.Mods.Where(m => it.Explicit(m) && m.Tier == 1 && !Dull.IsMatch(m.Key) && (!used.Contains(m) || Wasted(it, m, sl))).ToList();
        if (sl == null) {
            r.Tone = Tone.Info;
            r.Verdict = "CHECK THE LISTINGS";
            r.Lines.Add(
                new Line('i', "No scoring for " + it.Class.ToLowerInvariant() + " yet, so look at what similar ones are listed for."));
            if (it.Class == "Jewels") {
                r.Lines.Clear();
                var good = Jewel(it, r);
                AddLockedNotes(it, r);
                r.Url = RareUrl(it, null, tot, new List<Stat>(), used, league, false, "", good.Count > 0 ? good : null);
                return r;
            }
            if (it.Class != "Waystones")
                foreach (var m in it.Mods.Where(m => it.Explicit(m) && m.Tier == 1).Take(3))
                    r.Lines.Add(new Line('+', "Top tier: " + m.Text));
            AddLockedNotes(it, r);
            r.Url = RareUrl(it, null, tot, new List<Stat>(), used, league, false);
            return r;
        }
        var full = FitToItemLevel(it, sl); // the end-game cutoffs, for stats where this item level can't reach them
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
                    : WhatIsMissing(it, sl, tot, full, forLv) != "" ? WhatIsMissing(it, sl, tot, full, forLv)
                    : wep                                           ? "Only " + dps.ToString("0") + " total DPS. " +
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
            int lv = it.Level;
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
        AddLockedNotes(it, r);
        var named = new HashSet<string>();
        foreach (var h in hits.OrderByDescending(h => sl.Must != null && sl.Must.Contains(h.Id))
                     .ThenByDescending(h => TopTier(it, h.Id))
                     .ThenByDescending(h => tot[h.Id] / h.Good)) {
            string rank = TopTier(it, h.Id) ? "T1 " : tot[h.Id] >= h.Great ? "great " : h.Id == "dps" || h.Id == "def" ? "high " : "good ";
            if (named.Add(ShortName(it, h))) r.Good.Add(rank + ShortName(it, h));
        }
        if (so > norm && norm > 0) r.Good.Add("extra socket");
        if ((odd.Count > 0 || tops.Count > 0) && !r.Good.Any(x => x.StartsWith("T1 "))) r.Good.Insert(Math.Min(1, r.Good.Count), "T1 mod");
        r.Bad = bare                              ? "no life or res"
            : !must && noMs                       ? "no movement speed"
            : !must && it.Class == "Boots"        ? "low movement speed"
            : !must && wep                        ? "low DPS"
            : !must && it.Class == "Body Armours" ? "low defences"
            : !must                               ? "no key mod"
            : r.Good.Count == 0                   ? "no strong mods"
                                                  : "";
        // already good for the end game: its price stands, whatever level it needs
        var strong = bare || (must && !early && r.Tone != Tone.Low) ? null : StrongForItsLevel(it, tot);
        if (strong != null) {
            r.Leveling = it.Level;
            r.Good = strong.Select(h => ShortName(it, h)).ToList();
            r.Good[0] = (strong[0].Id == "dps" ? "high " : "good ") + r.Good[0];
            r.Bad = "";
            // what's good is said once, for its own level. What's left is what it's missing for the end game.
            var said = strong.Select(h => h.Id == "def" ? DefText(it) : V(h, tot[h.Id])).ToList();
            r.Lines.RemoveAll(l => l.Text.StartsWith("End-game buyers want about ") || l.Text.StartsWith("None of the mods reach") ||
                    l.Text.Contains(" total DPS, strong for this base") ||
                    (l.Kind != '-' && !l.Text.Contains("buyers want") && said.Any(x => l.Text.Contains(x))));
            foreach (var l in r.Lines.Where(
                         l => l.Kind == '-' && (l.Text.StartsWith("Only ") || l.Text.StartsWith("No ") || l.Text.StartsWith("Missing "))))
                l.Text = "For the end game: " + char.ToLowerInvariant(l.Text[0]) + l.Text.Substring(1);
            r.Lines.Insert(0,
                new Line('+',
                    "Strong for level " + it.Level + ": " +
                        string.Join(", ",
                            strong.Take(3)
                                .Select(h => h.Id == "dps" ? dps.ToString("0") + " total DPS"
                                        : h.Id == "def"    ? DefText(it)
                                                           : V(h, tot[h.Id]))
                                .ToArray())));
        }
        r.Junk = strong == null && odd.Count == 0 && tops.Count == 0 && !(norm > 0 && so > norm) && Worthless(it, sl, tot, used);
        if (r.Junk) {
            r.Good.Clear();
            r.Bad = "low rolls, nothing buyers want";
        }
        r.Url = RareUrl(it, sl, tot, strong ?? hits, used, league, noMs, "", null, strong != null ? it.Level + 3 : 0);
        r.Fits = must;
        r.GoodMods = hits.Count + odd.Count;
        r.TopMods = tops.Count;
        Craft(r, it, pb);
        return r;
    }
}
}

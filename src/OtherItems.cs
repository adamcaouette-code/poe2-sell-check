using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace SellCheck {
// Items nobody publishes prices for: waystones, flasks, charms, relics, trial keys and coins.
public static partial class Brain {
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
        var q = NewQuery();
        q["type"] = tm.Success ? tm.Value : it.Base;
        q["stats"] = Stats();
        var f = new Dictionary<string, object> { { "type_filters",
            Filters(new Dictionary<string, object> { { "rarity", Option("nonunique") } }) } };
        foreach (var w in WayStats.Where(w => w[2] != "" && it.Prop(w[0]) > 0)
                     .OrderByDescending(w => it.Prop(w[0]) / Item.Num(w[3]))
                     .Take(3))
            mf[w[2]] = AtLeast(Math.Floor(it.Prop(w[0]) * 0.85));
        if (mf.Count > 0) f["map_filters"] = Filters(mf);
        q["filters"] = f;
        AddOtherMods(it, q);
        r.Url = TradeUrl(league, q);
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
        // without the mod headers there are no tiers, so two good mods are reason enough to look
        if (end && good.Count >= 2 && (top >= 1 || it.Plain) || end && ql > 20) {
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
        AddLockedNotes(it, r);
        var and = new List<object>();
        var either = new List<object>();
        foreach (var m in good.Where(m => TradeIds.ContainsKey(m.Key)))
            AddStat(and, either, TradeId(m.Key), m.V.Length == 1 && !m.Key.Contains("reduced") ? m.V[0] * 0.85 : 0, Decimals(m));
        either.Insert(0, new Dictionary<string, object> { { "type", "and" }, { "filters", and } });
        var q = NewQuery();
        q["type"] = bas;
        q["stats"] = either;
        var f = new Dictionary<string, object> { { "type_filters",
            Filters(new Dictionary<string, object> { { "rarity", Option(it.Rarity == "Normal" ? "normal" : "nonunique") } }) } };
        SameCorruption(it, f);
        q["filters"] = f;
        AddOtherMods(it, q);
        r.Url = TradeUrl(league, q);
        return r;
    }

    // Relics for the Trial of the Sekhemas. Honour resistance is what runners look for first.
    static Result Relic(Item it, string league, Result r) {
        var bm = Regex.Match(it.Name, @"(\w+) Relic\b");
        string bas = bm.Success ? bm.Value : it.Base;
        r.Base = bas == it.Name ? "Relic" : bas;
        r.Source = "No price data for relics";
        bool small = Regex.IsMatch(bas, "^(Urn|Seal)");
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
            AddStat(and, either, TradeId(m.Key), m.V.Length == 1 ? m.V[0] * 0.9 : 0);
        either.Insert(0, new Dictionary<string, object> { { "type", "and" }, { "filters", and } });
        var q = NewQuery();
        q["type"] = bas;
        q["stats"] = either;
        q["filters"] = new Dictionary<string, object> { { "type_filters",
            Filters(new Dictionary<string, object> { { "rarity", Option("nonunique") } }) } };
        AddOtherMods(it, q);
        r.Url = TradeUrl(league, q);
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
        var q = NewQuery();
        q["type"] = it.Name;
        q["stats"] = Stats();
        if (lv > 0)
            q["filters"] = new Dictionary<string, object> { { "misc_filters",
                Filters(new Dictionary<string, object> { { "area_level",
                    new Dictionary<string, object> { { "min", lo }, { "max", lv } } } }) } };
        r.Url = TradeUrl(league, q);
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
            bool p = m.Kind == "prefix" || (m.Kind != "suffix" && CoinRolls.ContainsKey("P" + m.Key));
            double x = CoinRolls.TryGetValue((p ? "P" : "S") + m.Key, out g) && g[1] > g[0] && m.V.Length > 0
                ? Math.Max(0, Math.Min(1, (m.V[0] - g[0]) / (g[1] - g[0])))
                : -1;
            if (x < 0 && !p) x = m.Roll;
            if (p) {
                pre = x;
                pt = m.Text;
            } else {
                st += (st == "" ? "" : " / ") + m.Text;
                if (x >= 0) suf = x;
                if (TradeIds.ContainsKey(m.Key) && and.Count < 2 && seen.Add(TradeId(m.Key)))
                    AddStat(and, either, TradeId(m.Key), m.V.Length == 1 && !Regex.IsMatch(m.Key, "reduced|less") ? m.V[0] * 0.85 : 0);
            }
        }
        // the roll can sit on the suffix's second line
        foreach (var m in it.Mods.Where(
                     m => m.V.Length == 1 && m.V[0] >= 2 && !Regex.IsMatch(m.Key, "reduced|less") && TradeIds.ContainsKey(m.Key)))
            foreach (Dictionary<string, object> f in and)
                if ((string)f["id"] == TradeId(m.Key) && ((Dictionary<string, object>)f["value"]).Count == 0)
                    f["value"] = AtLeast(Math.Floor(m.V[0] * 0.85));
        Func<double, char> k = x => x >= 0.67 ? '+' : x >= 0 && x <= 0.34 ? '-' : 'i';
        if (st != "") r.Lines.Add(new Line(k(suf), "Suffix: " + st + (suf >= 0 ? " (" + Rolled(suf) + ")" : "")));
        if (pt != "") r.Lines.Add(new Line(k(pre), "Prefix: " + pt + (pre >= 0 ? " (" + Rolled(pre) + ")" : "")));
        r.Lines.Add(new Line('i',
            "The suffix matters most. The button below finds coins with " +
                (and.Count + either.Count > 0 ? "the same one." : "the same base, because the trade site can't search this suffix.")));
        var q = NewQuery();
        q["type"] = "Prospero's Coin";
        either.Insert(0, new Dictionary<string, object> { { "type", "and" }, { "filters", and } });
        q["stats"] = either;
        q["filters"] = new Dictionary<string, object> { { "type_filters",
            Filters(new Dictionary<string, object> { { "rarity", Option("nonunique") } }) } };
        AddOtherMods(it, q);
        r.Url = TradeUrl(league, q);
        return r;
    }
}
}

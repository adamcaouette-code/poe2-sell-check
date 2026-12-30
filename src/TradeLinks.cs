using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace SellCheck {
// Builds the trade site searches behind "See matching listings".
public static partial class Brain {
    // Lists the item's other mods on the trade page too, switched off, so any of them can be ticked by hand.
    static void AddOtherMods(Item it, IDictionary<string, object> q) {
        var groups = q["stats"] as List<object>;
        if (groups == null || groups.Count == 0) return;
        var and = (List<object>)((Dictionary<string, object>)groups[0])["filters"];
        var have = new HashSet<string>();
        foreach (Dictionary<string, object> g in groups)
            foreach (Dictionary<string, object> f in (List<object>)g["filters"]) have.Add((string)f["id"]);
        int n = 0;
        foreach (var m in it.Mods.Where(m => it.Explicit(m) && TradeIds.ContainsKey(m.Key))) {
            var ids = TradeId(m.Key).Split(',');
            if (ids.Any(have.Contains) || n >= 8) continue;
            have.Add(ids[0]);
            var f = StatFilter(ids[0], m.V.Length == 1 && !Regex.IsMatch(m.Key, "reduced|less") ? m.V[0] * 0.85 : 0, Decimals(m));
            f["disabled"] = true;
            and.Add(f);
            n++;
        }
    }
    static string TradeUrl(string league, IDictionary<string, object> q) {
        // the same shape on every link
        if (!q.ContainsKey("filters")) q["filters"] = new Dictionary<string, object>();
        if (!q.ContainsKey("stats")) q["stats"] = Stats();
        var body = new Dictionary<string, object> { { "query", q }, { "sort", new Dictionary<string, object> { { "price", "asc" } } } };
        return "https://www.pathofexile.com/trade2/search/poe2/" + Uri.EscapeDataString(league) +
            "?q=" + Uri.EscapeDataString(new JavaScriptSerializer().Serialize(body));
    }
    static Dictionary<string, object> NewQuery() {
        return new Dictionary<string, object> { { "status", new Dictionary<string, object> { { "option", "securable" } } } };
    }
    static Dictionary<string, object> Option(string o) { return new Dictionary<string, object> { { "option", o } }; }
    static Dictionary<string, object> AtLeast(double v) { return new Dictionary<string, object> { { "min", v } }; }
    static Dictionary<string, object> Filters(Dictionary<string, object> f) { return new Dictionary<string, object> { { "filters", f } }; }
    static bool Decimals(Mod m) { return m.V.Length == 1 && m.V[0] % 1 != 0; }
    static string TradeId(string key) {
        string v;
        return TradeIds.TryGetValue(key, out v) ? v : null;
    }
    // Some mods have two trade IDs (on the item itself, or on the character). Those are searched as "either one".
    static void AddStat(List<object> and, List<object> groups, string ids, double min, bool exact = false) {
        var a = ids.Split(',');
        if (a.Length == 1) {
            and.Add(StatFilter(a[0], min, exact));
            return;
        }
        groups.Add(new Dictionary<string, object> { { "type", "count" }, { "value", AtLeast(1) },
            { "filters", a.Select(x => (object)StatFilter(x, min, exact)).ToList() } });
    }
    // exact: the mod itself has decimals, like 0.25 charges per second, so rounding down would lose too much.
    static Dictionary<string, object> StatFilter(string id, double min, bool exact = false) {
        min = exact ? Math.Floor(min * 100 + 1e-9) / 100 : Math.Floor(min);
        return new Dictionary<string, object> { { "id", id }, { "value", min > 0 ? AtLeast(min) : new Dictionary<string, object>() },
            { "disabled", false } };
    }

    // Corrupted copies are cheaper, so an item that isn't corrupted is only compared with others that aren't.
    static void SameCorruption(Item it, Dictionary<string, object> filters) {
        if (!it.Corrupted)
            filters["misc_filters"] = Filters(new Dictionary<string, object> { { "corrupted", Option("false") } });
        else if (!it.Twice)
            filters["misc_filters"] = Filters(new Dictionary<string, object> { { "twice_corrupted", Option("false") } });
    }
    static List<object> Stats(params object[] and) {
        return new List<object> { new Dictionary<string, object> { { "type", "and" }, { "filters", and.ToList() } } };
    }

    static string RareUrl(Item it, Slot sl, Dictionary<string, double> tot, List<Stat> hits, HashSet<Mod> used, string league, bool noMs,
        string type = "", List<Mod> pick = null, int maxLevel = 0) {
        var q = NewQuery();
        var stats = new List<object>();
        var groups = new List<object>();
        var eq = new Dictionary<string, object>();
        int n = 0;
        bool blue = it.Rarity == "Magic" && sl != null;
        if (blue)
            foreach (var m in it.Mods.Where(m => it.Explicit(m) && TradeIds.ContainsKey(m.Key) && !Dull.IsMatch(m.Key))
                         .OrderBy(m => m.Tier == 0 ? 99 : m.Tier)
                         .Take(2)) {
                AddStat(stats, groups, TradeId(m.Key), ModValue(m) <= 10 ? ModValue(m) : ModValue(m) * 0.95);
                n++;
            }
        else
            // what buyers look for first always gets one of the four places
            foreach (var h in hits.OrderByDescending(x => sl != null && sl.Must != null && sl.Must.Contains(x.Id))
                         .ThenByDescending(x => tot[x.Id] / x.Good)) {
                if (n >= 4) break;
                double v = tot[h.Id] * 0.85;
                if (h.Id == "life")
                    stats.Add(StatFilter("pseudo.pseudo_total_life", v));
                else if (h.Id == "mana")
                    stats.Add(StatFilter("pseudo.pseudo_total_mana", v));
                else if (h.Id == "res")
                    stats.Add(StatFilter("pseudo.pseudo_total_elemental_resistance", v));
                else if (h.Id == "chaos")
                    stats.Add(StatFilter("pseudo.pseudo_total_chaos_resistance", v));
                else if (h.Id == "dps")
                    eq["dps"] = AtLeast(Math.Floor(tot["dps"] * 0.9));
                else if (h.Id == "def") {
                    double qs = it.QScale * 0.9;
                    if (it.Prop("Energy Shield") > 0) eq["es"] = AtLeast(Math.Floor(it.Prop("Energy Shield") * qs));
                    if (it.Prop("Runic Ward") > 0) eq["ward"] = AtLeast(Math.Floor(it.Prop("Runic Ward") * 0.9));
                    if (it.Prop("Armour") > 0) eq["ar"] = AtLeast(Math.Floor(it.Prop("Armour") * qs));
                    if (it.Prop("Evasion Rating") > 0) eq["ev"] = AtLeast(Math.Floor(it.Prop("Evasion Rating") * qs));
                } else {
                    var best = it.Mods.Where(m => it.Explicit(m) && Feeds(it, m, h.Id) && TradeIds.ContainsKey(m.Key))
                                   .OrderByDescending(m => m.V.Length > 0 ? m.V[0] : 0)
                                   .FirstOrDefault();
                    if (best == null) continue;
                    double b = ModValue(best);
                    AddStat(stats, groups, TradeId(best.Key), h.Id == "lvl" || h.Id == "ms" ? b : b * 0.85, Decimals(best));
                }
                n++;
            }
        if ((n == 0 || sl == null) && it.Class != "Waystones")
            foreach (var m in pick != null ? pick.Where(m => TradeIds.ContainsKey(m.Key)).Take(3)
                                           : it.Mods.Where(m => it.Explicit(m) && TradeIds.ContainsKey(m.Key) && !Dull.IsMatch(m.Key))
                                                 .OrderBy(m => m.Tier == 0 ? 99 : m.Tier)
                                                 .ThenByDescending(m => m.Roll)
                                                 .Take(3))
                AddStat(stats, groups, TradeId(m.Key), m.V.Length == 1 ? ModValue(m) * 0.85 : 0, Decimals(m));
        groups.Insert(0, new Dictionary<string, object> { { "type", "and" }, { "filters", stats } });
        if (noMs)
            groups.Add(new Dictionary<string, object> { { "type", "not" },
                { "filters", new List<object> { StatFilter("explicit.stat_2250533757", 0) } } });
        q["stats"] = groups;
        var tf = new Dictionary<string, object> { { "rarity", Option(blue ? "magic" : "nonunique") } };
        if (blue && it.ILvl >= 80) tf["ilvl"] = AtLeast(it.ILvl >= 82 ? 82 : 80);
        string cat = sl != null ? sl.Cat : it.Class == "Charms" ? "flask.charm" : null;
        var ws = Regex.Match(it.Base + " " + it.Name, @"Waystone \(Tier \d+\)");
        if (cat != null)
            tf["category"] = Option(cat);
        else if (ws.Success)
            q["type"] = ws.Value;
        else if (type != "")
            q["type"] = type;
        else if (it.Rarity != "Magic" || Bases.ContainsKey(it.Base))
            q["type"] = it.Base;
        var f = new Dictionary<string, object> { { "type_filters", Filters(tf) } };
        int extra = it.Sockets('S');
        if (sl != null && NormalSockets(it.Class) > 0 && extra > NormalSockets(it.Class)) eq["rune_sockets"] = AtLeast(extra);
        if (eq.Count > 0) f["equipment_filters"] = Filters(eq);
        // leveling gear is only worth comparing with what the same character could use
        if (maxLevel > 0)
            f["req_filters"] =
                Filters(new Dictionary<string, object> { { "lvl", new Dictionary<string, object> { { "max", maxLevel } } } });
        SameCorruption(it, f);
        q["filters"] = f;
        AddOtherMods(it, q);
        return TradeUrl(league, q);
    }
}
}

using System;
using System.Collections.Generic;
using System.Linq;

namespace SellCheck {
// Items with a market price: uniques, tablets, gems, and plain bases.
public static partial class Brain {
    // White items sell as something to craft on, or to gamble on with an Orb of Chance.
    static readonly Dictionary<string, string> Gamble = new Dictionary<string, string> { { "Heavy Belt", "Headhunter" },
        { "Utility Belt", "Mageblood" }, { "Stellar Amulet", "Astramentis" } };
    static Result White(Item it, PriceBook pb, string league, Result r) {
        int so = it.Sockets('S'), norm = NormalSockets(it.Class);
        double ql = it.Prop("Quality");
        bool jewel = it.Class == "Rings" || it.Class == "Amulets" || it.Class == "Belts", extra = norm > 0 && so > norm, over = ql > 20,
             top = TopBase(it.Base);
        string un;
        Price win = !it.Fixed && Gamble.TryGetValue(it.Base, out un)
            ? pb.Uniques(un, it.Base).OrderByDescending(p => p.Value).FirstOrDefault()
            : null;
        bool noList = win == null && !it.Fixed && Gamble.ContainsKey(it.Base);
        if (win != null && pb.In(win, "divine") < 5) win = null;
        var big = win != null || it.Fixed
            ? null
            : pb.UniquesOnBase(it.Base).FirstOrDefault(p => pb.SameBase(p, it.Base) && pb.In(p, "divine") >= 20);
        r.Tone = Tone.Low;
        r.Verdict = "LOW VALUE";
        Action maybe = () => {
            if (r.Tone == Tone.Low) {
                r.Tone = Tone.Maybe;
                r.Verdict = "CHECK THE LISTINGS";
            }
        };
        if (extra || over || it.Exceptional) {
            r.Tone = Tone.High;
            r.Verdict = "DON'T SELL THIS CHEAP";
            if (extra) r.Lines.Add(new Line('+', so + " sockets. The usual number is " + norm + "."));
            if (over) r.Lines.Add(new Line('+', ql.ToString("0") + "% quality. The usual limit is 20%."));
            if (!extra && !over) r.Lines.Add(new Line('+', "Exceptional base."));
            r.Lines.Add(new Line('i', "Crafters pay extra for these, so check the listings before you price it."));
        }
        if (win != null) {
            maybe();
            r.Lines.Add(new Line('+', "People buy plain ones to gamble for a " + win.Name + " (" + pb.Fmt(win) + ")."));
        }
        if (noList) {
            maybe();
            r.Lines.Add(
                new Line('i', "People buy plain ones to gamble for a " + Gamble[it.Base] + ", but its price is missing right now."));
        }
        if (it.Base.StartsWith("Runemastered ")) {
            maybe();
            r.Lines.Add(new Line('i', "Runemastered bases can be worth far more than plain ones."));
        }
        if (it.ILvl >= 80 && (top || jewel)) {
            maybe();
            r.Lines.Add(new Line('+',
                "Item level " + it.ILvl + (jewel ? ". Crafters want 80 or higher." : " on one of the best bases. Crafters buy these.")));
        }
        if (it.SkillLv >= 20) {
            maybe();
            r.Lines.Add(new Line('+', "Comes with level " + it.SkillLv + " " + it.Skill + "."));
            r.Lines.Add(new Line('i', "The search doesn't filter on that skill's level. Check it by hand."));
        }
        if (big != null) {
            maybe();
            r.Lines.Add(
                new Line('i', big.Name + " (" + pb.Fmt(big) + ") uses this base, so plain ones may sell to people trying for it."));
        }
        if (r.Tone == Tone.High && it.ILvl > 0 && it.ILvl < 75)
            r.Lines.Add(new Line('-', "Item level " + it.ILvl + " is low, which cuts the price."));
        if (r.Tone == Tone.Low)
            r.Lines.Add(
                new Line('-', "Plain white items mostly sell at item level 80+ on the best bases, or with extra sockets or quality."));
        AddLockedNotes(it, r);
        r.Lines = r.Lines.OrderBy(l => l.Kind == 'i').ToList();
        var q = NewQuery();
        q["type"] = it.Base;
        q["stats"] = Stats();
        var tf = new Dictionary<string, object> { { "rarity", Option("normal") } };
        int il = it.ILvl >= 82 ? 82 : it.ILvl >= 80 ? 80 : it.ILvl >= 75 ? 75 : 0;
        if (il > 0) tf["ilvl"] = AtLeast(il);
        if (over) tf["quality"] = AtLeast(ql);
        var f = new Dictionary<string, object> { { "type_filters", Filters(tf) } };
        if (extra) f["equipment_filters"] = Filters(new Dictionary<string, object> { { "rune_sockets", AtLeast(so) } });
        SameCorruption(it, f);
        q["filters"] = f;
        r.Url = TradeUrl(league, q);
        return r;
    }

    static Result Gem(Item it, PriceBook pb, string league, Result r) {
        int lv = (int)it.Prop("Level"), so = it.Sockets('G');
        double ql = it.Prop("Quality");
        var orb = pb.Exchange("Perfect Jeweller's Orb");
        if (lv >= 19) r.Lines.Add(new Line('+', "Level " + lv + "."));
        if (ql >= 16) r.Lines.Add(new Line('+', ql.ToString("0") + "% quality."));
        if (so >= 5)
            r.Lines.Add(
                new Line('+', so + " sockets." + (orb != null ? " The orb for the fifth costs about " + pb.Fmt(orb) + "." : "")));
        if (r.Lines.Count > 0) {
            r.Tone = Tone.Maybe;
            r.Verdict = "CHECK THE LISTINGS";
        } else {
            r.Tone = Tone.Low;
            r.Verdict = "PROBABLY LOW VALUE";
            r.Lines.Add(new Line('-', "Buyers mostly look for level 19+, 16%+ quality or 5 sockets."));
        }
        AddLockedNotes(it, r);
        var q = NewQuery();
        q["type"] = it.Name;
        q["stats"] = Stats();
        var f = new Dictionary<string, object>();
        SameCorruption(it, f);
        var mf = f.ContainsKey("misc_filters") ? (Dictionary<string, object>)((Dictionary<string, object>)f["misc_filters"])["filters"]
                                               : new Dictionary<string, object>();
        if (lv >= 19) mf["gem_level"] = AtLeast(lv);
        if (so >= 5) mf["gem_sockets"] = AtLeast(so);
        f["misc_filters"] = Filters(mf);
        if (ql >= 16) f["type_filters"] = Filters(new Dictionary<string, object> { { "quality", AtLeast(ql) } });
        q["filters"] = f;
        r.Url = TradeUrl(league, q);
        return r;
    }

    static Result Tablet(Item it, Price p, PriceBook pb, string league, Result r) {
        double ex = pb.In(p, "exalted");
        Worth(r, pb, ex, pb.DivExOf(p), pb.ChaosExOf(p));
        r.Ask = pb.Quote(p);
        r.Price = ListFor(pb, p);
        r.Sure = p.Listings < 10 ? "Rough guess" : it.Rarity == "Normal" ? "Market price" : "Average price";
        bool plain = it.Rarity == "Normal";
        r.Varies = !plain;
        if (it.Uses > 0 && it.Uses < 10) {
            r.Doubt = "Only " + it.Uses + (it.Uses == 1 ? " use" : " uses") + " left";
            r.Lines.Add(new Line(
                '-', it.Uses + (it.Uses == 1 ? " use" : " uses") + " left. The price is for full ones, and a new plain one has 10."));
        }
        if (!plain)
            r.Lines.Add(new Line('i',
                "poe.ninja's average for a " + it.Rarity.ToLowerInvariant() + " " + p.Base + " is " + pb.Fmt(p) +
                    ". Mods can move yours up or down."));
        if (p.Listings < 10) r.Lines.Add(new Line('i', "Only " + p.Listings + " listed, so the price is shaky."));
        if (plain) r.Lines.Add(new Line('i', "poe.ninja's value: " + pb.Fmt(p) + "."));
        AddDrop(r, pb, p);
        r.Lines.Add(new Line('i', Trend(p)));
        AddLockedNotes(it, r);
        if (plain) r.Source = Source(p);
        CheckAsk(r, it, pb, ex, ex);
        if (plain) {
            var q = NewQuery();
            q["type"] = p.Base;
            q["stats"] = Stats();
            var f = new Dictionary<string, object> { { "type_filters",
                Filters(new Dictionary<string, object> { { "rarity", Option("normal") } }) } };
            SameCorruption(it, f);
            q["filters"] = f;
            r.Url = TradeUrl(league, q);
        } else
            r.Url = RareUrl(it, null, new Dictionary<string, double>(), new List<Stat>(), new HashSet<Mod>(), league, false, p.Base);
        return r;
    }
    static string ListFor(PriceBook pb, Price p) {
        return pb.In(p, "exalted") < 0.75 ? "Under 1 exalted" : "List for about " + pb.Ask(p);
    }
    static void AddDrop(Result r, PriceBook pb, Price p) {
        string d = Coins.DropLine(pb.Ask(p), pb.DivExOf(p), pb.ChaosExOf(p));
        if (r.Price.StartsWith("List for about ")) r.Drop = d;
    }
    static void AddLockedNotes(Item it, Result r) {
        if (it.Mods.Any(m => m.Fractured))
            r.Lines.Add(new Line('i', "The search doesn't ask for the fracture. Compare that by hand."));
        if (it.Hidden > 0)
            r.Lines.Add(new Line('i',
                it.Hidden + " of its mods " + (it.Hidden == 1 ? "is" : "are") + " still hidden. Revealing " +
                    (it.Hidden == 1 ? "it" : "them") + " can change the price a lot."));
        if (it.Fixed)
            r.Lines.Add(new Line('i',
                (it.Corrupted         ? "Corrupted"
                        : it.Mirrored ? "Mirrored"
                                      : "Sanctified") +
                    ", so buyers can't improve it."));
    }

    static Result Unique(Item it, PriceBook pb, string league, Result r) {
        if (it.Unid) {
            var c = pb.UniquesOnBase(it.Base).GroupBy(p => p.Name).Select(g => g.First()).ToList();
            r.Tone = Tone.Info;
            r.Verdict = "IDENTIFY IT FIRST";
            if (c.Count > 0) {
                r.Lines.Add(new Line('i', c.Count == 1 ? "The only unique poe.ninja lists on this base:" : "Uniques on this base:"));
                foreach (var p in c.Take(5)) r.Lines.Add(new Line('i', p.Name + ": " + pb.Fmt(p)));
                if (pb.In(c[0], "divine") >= 1) r.Tone = Tone.High;
            }
            return r;
        }
        var m = pb.Uniques(it.Name, it.Base).Where(p => pb.In(p, "exalted") > 0).ToList(); // no rate, no price
        if (it.Corrupted && m.Count > 0 && !m.Any(p => p.Corrupted)) r.Doubt = "Only uncorrupted ones have a price";
        if (m.Any(p => p.Corrupted == it.Corrupted))
            m = m.Where(p => p.Corrupted == it.Corrupted).ToList();
        else if (m.Count > 0 && !it.Corrupted)
            r.Doubt = "Only corrupted ones have a price";
        bool varies = m.Any(p => p.Varies || (p.Always + p.Random == 0 && it.Mods.Any(x => x.Kind == "unique")));
        var own = new List<Mod>();
        var groups = Stats();
        if (varies) {
            own = it.Mods
                      .Where(x => x.Kind != "rune" && x.Kind != "enchant" && x.Kind != "implicit" &&
                              !m.Any(p => p.Fixed.Contains(PriceBook.ModKey(x.Text))))
                      .ToList();
            if (own.Any(x => TradeIds.ContainsKey(x.Key))) own = own.Where(x => TradeIds.ContainsKey(x.Key)).ToList();
            // most of its mods have to match, so there's something to compare with
            var ids = own.Where(x => TradeIds.ContainsKey(x.Key)).Take(5).ToList();
            if (ids.Count > 0)
                groups.Add(new Dictionary<string, object> { { "type", "count" },
                    { "value", AtLeast(ids.Count <= 2 ? ids.Count : (ids.Count + 2) / 2) },
                    { "filters",
                        ids.SelectMany(x => TradeId(x.Key).Split(',').Select(id => (object)StatFilter(id,
                                                                                 x.V.Length != 1    ? 0
                                                                                     : x.V[0] <= 10 ? x.V[0]
                                                                                                    : x.V[0] * 0.85)))
                            .ToList() } });
        }
        var q = NewQuery();
        q["name"] = it.Name;
        q["type"] = it.Base;
        q["stats"] = groups;
        var f = new Dictionary<string, object>();
        SameCorruption(it, f);
        q["filters"] = f;
        r.Url = TradeUrl(league, q);
        if (m.Count == 0) {
            r.Tone = Tone.Info;
            r.Verdict = "NO PRICE FOUND";
            var others = pb.Uniques(it.Name, "").OrderByDescending(p => p.Value).Take(3).ToList();
            r.Lines.Add(new Line('i',
                NoPrices(pb,
                    others.Count > 0 ? "This version has no price of its own. Check live listings before selling."
                                     : "It may be rare or new. Check live listings before selling.")));
            foreach (var p in others) r.Lines.Add(new Line('i', "For comparison, on " + p.Base + ": " + pb.Fmt(p) + "."));
            return r;
        }
        double lo = m.Min(p => pb.In(p, "exalted")), hi = m.Max(p => pb.In(p, "exalted"));
        double divEx = pb.DivExOf(m[0]), chaosEx = pb.ChaosExOf(m[0]);
        int lst = m.Sum(p => p.Listings);
        Worth(r, pb, hi, divEx, chaosEx);
        if (varies) {
            r.Varies = true;
            r.Ask = pb.Quote(m[0]);
            r.Price = "Average: " + pb.Ask(m[0]);
            r.Sure = "Average price";
            if (r.Tone == Tone.Low) {
                r.Tone = Tone.Maybe;
                r.Verdict = "CHECK THE LISTINGS";
            }
            r.Lines.Add(new Line('-', "Depending on those, it could be worth far more or less than the average."));
            foreach (var x in own.Take(5)) r.Lines.Add(new Line('i', "Yours: " + x.Text));
            if (own.Any(x => TradeIds.ContainsKey(x.Key)))
                r.Lines.Add(new Line('i',
                    "The button below finds copies with " +
                        (own.Count > 2           ? "most of these mods."
                                : own.Count == 2 ? "both mods."
                                                 : "that mod.")));
        } else {
            Money top;
            string span = Coins.Span(lo, hi, divEx, chaosEx, ' ', out top, true);
            r.Ask = pb.Quote(m[0]);
            r.Price = ListFor(pb, m[0]);
            r.Sure = lst < 10 ? "Rough guess" : "Market price";
            if (hi > lo * 1.3) Start(r, span, top);
            if (hi > lo * 1.3 && lo < 0.75 && span.Contains(" to ")) r.Drop = "Could be worth under 1 exalted";
            if (hi > lo * 1.3) r.Lines.Add(new Line('i', "This unique has " + m.Count + " versions with different prices."));
            var rolls = it.Mods.Where(x => x.Roll >= 0 && x.Kind != "rune" && x.Kind != "enchant").ToList();
            if (rolls.Count > 0) {
                double avg = rolls.Average(x => x.Roll);
                if (avg >= 0.8) {
                    r.Good.Add("high rolls");
                    r.Lines.Add(new Line('+', "High rolls (" + (avg * 100).ToString("0") + "% of max). It may sell for more than this."));
                    if (r.Tone == Tone.Low) {
                        r.Tone = Tone.Maybe;
                        r.Verdict = "CHECK THE LISTINGS";
                    }
                } else if (avg <= 0.3) {
                    r.Bad = "low rolls";
                    r.Lines.Add(new Line('-', "Low rolls (" + (avg * 100).ToString("0") + "% of max). Price it a bit below this."));
                } else
                    r.Lines.Add(new Line('i', "Average rolls (" + (avg * 100).ToString("0") + "% of max)."));
            }
            var shard = m[0].Type == "UniqueWeapons" || m[0].Type == "UniqueArmours" || m[0].Type == "UniqueAccessories"
                ? pb.Exchange("Chance Shard")
                : null;
            if (shard != null && !it.Fixed && r.Tone == Tone.Low && hi < pb.In(shard, "exalted") * 1.5)
                r.Lines.Add(new Line('+', "Easier: disenchant it. The Chance Shard sells for about " + pb.Fmt(shard) + "."));
        }
        if (it.Corrupted && !m.Any(p => p.Corrupted)) r.Lines.Add(new Line('i', "Yours is corrupted, which can change the price a lot."));
        if (it.Hidden > 0) AddLockedNotes(it, r);
        AddDrop(r, pb, m[0]);
        r.Lines.Add(new Line('i', "poe.ninja's value: " + pb.Fmt(m[0]) + (varies ? " on average." : ".")));
        r.Lines.Add(new Line('i', Trend(m[0])));
        if (lst < 10) r.Lines.Add(new Line('i', "Only " + lst + " listed, so the price is shaky."));
        r.Source = Source(m[0]);
        if (!varies) CheckAsk(r, it, pb, lo, hi);
        return r;
    }
}
}

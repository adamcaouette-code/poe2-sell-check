using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace SellCheck {
// Works out what an item is and hands it to the part that knows how to judge it.
public static partial class Brain {
    // One scale for everything, so the headline always matches the price.
    public static void Worth(Result r, PriceBook pb, double ex) {
        r.Ex = ex;
        double d = pb.DivEx > 0 ? pb.DivEx : 300, c = pb.ChaosEx > 0 ? pb.ChaosEx : 12;
        if (ex >= d * 0.5) {
            r.Tone = Tone.High;
            r.Verdict = "VALUABLE";
        } else if (ex >= c) {
            r.Tone = Tone.Maybe;
            r.Verdict = ex >= c * 5 ? "GOOD SALE" : "DECENT SALE";
        } else {
            r.Tone = Tone.Low;
            r.Verdict = ex >= 3 ? "SMALL SALE" : "LOW VALUE";
        }
    }
    // Whatever the estimate, an item without the thing buyers look for first isn't called valuable.
    public static void CapVerdict(Result r) {
        if (r.Miss != "" && r.Verdict == "VALUABLE") {
            r.Tone = Tone.Maybe;
            r.Verdict = "CHECK BEFORE SELLING";
            if (!r.Lines.Any(l => l.Text.EndsWith("Check the listings first.")))
                r.Lines.Add(new Line('i', "The estimate is high for something missing " + r.Miss + ". Check the listings first."));
        }
    }
    // "8 to 120 exalted" becomes "Start at 120 exalted", with the low end underneath: one number to type in.
    public static string Start(Result r, string span, Money top) {
        var m = Regex.Match(span, @"^(\S+) to (\S+) (\w+)$");
        if (!m.Success) return "";
        r.Ask = top;
        r.Price = "Start at " + m.Groups[2].Value + " " + m.Groups[3].Value;
        r.Drop = "Could be as low as " + m.Groups[1].Value + " " + m.Groups[3].Value;
        r.Sure = "Rough guess";
        return m.Groups[2].Value + " " + m.Groups[3].Value;
    }
    // If the item already has a price on it, compare that with the estimate.
    public static void CheckAsk(Result r, Item it, PriceBook pb, double lo, double hi) {
        r.Lines.RemoveAll(l => l.Text.StartsWith("You're asking "));
        if (it.AskN <= 0 || lo <= 0) return;
        double rate = it.AskCur == "divine" ? pb.DivEx : it.AskCur == "chaos" ? pb.ChaosEx : it.AskCur == "exalted" ? 1 : 0;
        if (rate <= 0) return;
        double ask = it.AskN * rate;
        string t = "You're asking " + it.AskN.ToString("0.##", CultureInfo.InvariantCulture) + " " + it.AskCur;
        r.Lines.Insert(0,
            ask<lo * 0.7 ? new Line('-', t + ". That looks too low.") : ask> hi * 1.5
                ? new Line('i', t + ", which is well above the estimate.")
                : new Line('+', t + ", which fits the estimate."));
    }
    static string Source(Price p) {
        double h = (DateTime.Now - p.At).TotalHours;
        return "poe.ninja" + (h > 6 ? ", " + (int)h + " hours old" : "");
    }
    static string NoPrices(PriceBook pb, string other) {
        return !pb.Empty ? other
            : pb.Busy    ? "Prices are still downloading. Try again in a few seconds."
                         : "No prices loaded yet. " + pb.Error;
    }

    public static Result Check(Item it, PriceBook pb, string league) {
        var r = new Result { Title = it.Name,
            Sub = (it.Base != it.Name ? it.Base + "  -  " : "") + (it.Rarity == "Gem" || it.Rarity == "Currency" ? "" : it.Rarity + " ") +
                it.Class,
            Rarity = it.Rarity, Base = it.Base != it.Name ? it.Base : it.Class };
        if (it.Rarity == "Unique") return Unique(it, pb, league, r);
        var ex = it.Rarity == "Rare" || it.Rarity == "Magic" ? null : pb.Exchange(it.Name) ?? pb.Exchange(it.Base);
        if (ex != null) {
            // a Chaos Orb is never shown as "1 chaos"
            double tot = ex.Value * it.Stack;
            Worth(r, pb, pb.In(tot, "exalted"));
            r.Sure = pb.In(ex.Volume, "divine") < 5 ? "Rough guess" : "Market price";
            r.Price = pb.Fmt(tot);
            foreach (var c in new[] { "divine", "chaos", "exalted" })
                if (ex.LowName == c + " orb" && r.Price.EndsWith(" " + c)) {
                    string other = c == "chaos" ? "exalted" : "chaos";
                    if (pb.In(tot, other) <= 0) other = other == "chaos" ? "exalted" : "divine"; // no rate for that one
                    if (pb.In(tot, other) > 0) r.Price = PriceBook.Short(pb.In(tot, other)) + " " + other;
                }
            r.Amount = r.Price;
            r.Price += it.Stack > 1 ? " for all " + it.Stack : " each";
            AddCurrencyTable(r, ex, it.Stack, pb);
            r.Lines.Add(new Line('i', "Sell on the Currency Exchange. " + Trend(ex)));
            if (pb.In(ex.Volume, "divine") < 5) r.Lines.Add(new Line('i', "Very few of these trade, so the price is shaky."));
            r.Source = Source(ex);
            return r;
        }
        if (it.Rarity == "Gem") return Gem(it, pb, league, r);
        var tab = pb.Tablet(it);
        if (tab != null) return Tablet(it, tab, pb, league, r);
        if (it.Unid && it.Class != "Waystones") {
            r.Tone = Tone.Info;
            r.Verdict = "IDENTIFY IT FIRST";
            r.Lines.Add(new Line('i', "The mods decide the price, and they're still hidden."));
            return r;
        }
        if (it.Name.StartsWith("Prospero's Coin")) return Coin(it, league, r);
        if (it.Class == "Waystones" || Regex.IsMatch(it.Base + " " + it.Name, @"Waystone \(Tier \d+\)")) return Waystone(it, league, r);
        if (Regex.IsMatch(it.Class, "Flasks|Charms")) return Vial(it, pb, league, r);
        if (it.Class == "Relics" || Regex.IsMatch(it.Name, " Relic( |$)")) return Relic(it, league, r);
        if (Regex.IsMatch(it.Name, "Barya$|^Inscribed Ultimatum$")) return Trial(it, league, r);
        if (it.Rarity == "Rare" || it.Rarity == "Magic") return Rare(it, pb, league, r);
        if (it.Rarity == "Normal" && SlotFor(it.Class) != null) return White(it, pb, league, r);
        r.Tone = Tone.Info;
        r.Verdict = "CHECK THE LISTINGS";
        r.Lines.Add(new Line('i', NoPrices(pb, "Nobody publishes a price for this one. The listings are the best guide.")));
        var q = NewQuery();
        var ws = Regex.Match(it.Base, @"Waystone \(Tier \d+\)");
        q["type"] = ws.Success ? ws.Value : it.Base;
        var f = new Dictionary<string, object> { { "type_filters", Filters(new Dictionary<string, object>()) } };
        SameCorruption(it, f);
        q["filters"] = f;
        q["stats"] = Stats();
        r.Url = TradeUrl(league, q);
        return r;
    }
    // What one is worth in each main currency, and how many it takes to buy one of them. Buying rounds up, because you can't trade part of an orb.
    static void AddCurrencyTable(Result r, Price ex, int stack, PriceBook pb) {
        string me = ex.LowName;
        var rows = new List<string[]>();
        foreach (var c in new[] { "divine", "chaos", "exalted" }) {
            if (me == c + " orb") continue;
            double v = pb.In(ex.Value, c);
            if (v <= 0) continue;
            double need = 1 / v;
            string name = char.ToUpperInvariant(c[0]) + c.Substring(1),
                   n = v > 1.005 ? "under 1" : Math.Ceiling(need - 0.005).ToString("#,0", CultureInfo.InvariantCulture);
            rows.Add(stack > 1 ? new[] { name, Small(v), Small(v * stack), n } : new[] { name, Small(v), n });
        }
        if (rows.Count == 0) return;
        r.Table.Add(stack > 1 ? new[] { "", "1 is worth", "Your " + stack.ToString("#,0", CultureInfo.InvariantCulture), "Cost of 1" }
                              : new[] { "", "1 is worth", "Cost of 1" });
        r.Table.AddRange(rows);
    }
    static string Small(double v) {
        if (v >= 100) return v.ToString("#,0", CultureInfo.InvariantCulture);
        if (v >= 10) return v.ToString("0.#", CultureInfo.InvariantCulture);
        if (v >= 1) return v.ToString("0.##", CultureInfo.InvariantCulture);
        if (v < 0.0001) return "under 0.0001";
        // two meaningful digits, like 0.0034
        int d = (int)Math.Ceiling(-Math.Log10(v)) + 1;
        return v.ToString("0." + new string('#', Math.Min(6, d)), CultureInfo.InvariantCulture);
    }
    static string Trend(Price p) {
        double c = p.Change;
        return Math.Abs(c) < 10 ? "Price is steady this week."
                                : (c > 0 ? "Up " : "Down ") + Math.Abs(c).ToString("#,0", CultureInfo.InvariantCulture) + "% this week" +
                (c < 0 && p.Recent <= -5         ? " and still falling."
                        : c > 0 && p.Recent >= 5 ? " and still rising."
                                                 : ".");
    }
}
}

using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace SellCheck {
// Turns all of that into one clear thing to do.
public static partial class Brain {
    // ---- One clear thing to do with the item. ----
    static double Worth1(PriceBook pb, string orb) {
        var p = pb.Exchange(orb);
        return p == null ? 0 : pb.In(p.Value, "exalted");
    }
    // What breaking the item down gives: quality pays one orb per 5%, sockets one Artificer's Shard each, a rare one Regal Shard (two with six mods), a unique one Chance Shard. Ten shards make an orb.
    static void Scrap(Item it, PriceBook pb, out string act, out string big, out string what, out double val) {
        act = "Vendor";
        big = "";
        what = "";
        val = 0;
        bool caster = it.Class == "Wands" || it.Class == "Staves" || it.Class == "Sceptres",
             gear = SlotFor(it.Class) != null && !Regex.IsMatch(it.Class, "Rings|Amulets|Belts|Quivers"),
             arm = gear && (MaxDef.ContainsKey(DefKey(it.Class)));
        int units = gear ? (int)(it.Prop("Quality") / 5) : 0, so = gear ? it.Sockets('S') : 0;
        string orb = arm ? "Armourer's Scrap"
            : caster     ? "Arcanist's Etcher"
                         : "Blacksmith's Whetstone",
               nm = arm ? "scrap"
            : caster    ? "etcher"
                        : "whetstone";
        double sv = units * Worth1(pb, orb) + so * Worth1(pb, "Artificer's Orb") / 10;
        int n = it.Rarity == "Unique" ? 1 : it.Rarity == "Rare" ? it.Prefixes + it.Suffixes >= 6 ? 2 : 1 : 0;
        double dv = it.Rarity == "Unique" ? Worth1(pb, "Orb of Chance") / 10 : n * Worth1(pb, "Regal Orb") / 10;
        if (it.Class == "Waystones") n = 0;
        if (units + so > 0 && (sv >= dv || n == 0)) {
            act = "Salvage";
            val = sv;
            what = (units > 0 ? units + " " + nm + (units == 1 ? "" : "s") : "") + (units > 0 && so > 0 ? " and " : "") +
                (so > 0 ? so + " socket shard" + (so == 1 ? "" : "s") : "");
        } else if (n > 0) {
            act = "Disenchant";
            val = dv;
            what = n + (it.Rarity == "Unique" ? " Chance" : " Regal") + " Shard" + (n == 1 ? "" : "s");
        }
        big = act == "Vendor"  ? "for gold"
            : val >= 0.95      ? PriceBook.F(Math.Round(val)) + " exalted"
            : act == "Salvage" ? units > 0 ? "under 1 ex" : so + (so == 1 ? " shard" : " shards")
                               : n + (n == 1 ? " shard" : " shards");
    }
    // min: the lowest price, in exalted, that's worth a shop slot and the wait.
    public static void Decide(Result r, Item it, PriceBook pb, double min) {
        r.Act = r.Big = r.Why = "";
        r.Low = false;
        r.Hue = 'n';
        if (it == null) return;
        Action<string, char, string, string> set = (a, h, b, w) => {
            r.Act = a;
            r.Hue = h;
            r.Big = b;
            r.Why = w;
        };
        if (r.Wait) {
            set("Checking", 'i', "", "Asking StashSage for a price...");
            return;
        }
        if (r.Verdict == "IDENTIFY IT FIRST") {
            set("Identify", 'i', "", r.Tone == Tone.High ? "It could be worth a lot" : "Its mods are still hidden");
            return;
        }
        if (r.Amount != "") {
            set("Worth", 'g', r.Amount, it.Stack > 1 ? "That's for all " + it.Stack : "For one. Sell on the Currency Exchange");
            return;
        }
        string act, big, what;
        double val;
        Scrap(it, pb, out act, out big, out what, out val);
        double ex = r.Ask == null ? 0 : r.Ask.Ex, hi = r.High == null ? 0 : r.High.Ex, half = pb.DivEx > 0 ? pb.DivEx * 0.5 : 145;
        string price = r.Ask == null ? "" : r.Ask.Text;
        bool look = r.Verdict.StartsWith("CHECK") || r.Verdict.StartsWith("DON'T") || r.Verdict == "PROBABLY WORTH SELLING" ||
            r.Verdict == "NO PRICE FOUND";
        if (it.Class == "Waystones" && !look) {
            set("Run it", 'n', "", "Too low to sell for much");
            return;
        }
        if (ex <= 0) {
            if (look) {
                set("Check", 'y', "",
                    r.Verdict.StartsWith("DON'T") ? "Could be worth a lot. Look first"
                        : r.NoPrice != ""         ? r.NoPrice
                                                  : "No set price. Look at listings first");
                return;
            }
            // no price isn't the same as worthless, and breaking an item can't be undone
            if (it.Rarity == "Rare") {
                set("Check", 'y', "", r.NoPrice != "" ? r.NoPrice : "No price for this one. Look at listings first");
                return;
            }
            set(act,
                act == "Salvage"          ? 's'
                    : act == "Disenchant" ? 'd'
                                          : 'n',
                big, what == "" ? "Not worth selling" : "Gives " + what + ". Not worth selling");
            return;
        }
        // scrapping can't be undone
        if (ex < min && hi >= Math.Min(half, Math.Max(20, min * 2))) {
            set("Check", 'y', r.High.Text + "?",
                "Other estimate: " + (r.Price.StartsWith("Under") ? "under 1 exalted" : price) + ". Look first");
            return;
        }
        if (ex >= min && ex >= val) {
            if (r.Price.StartsWith("Average"))
                set("Check", 'y', price, "That's the average. Yours has its own mods");
            else if (hi >= half && hi > ex * 2)
                set("Check", 'y', price.Replace(" ", "+ "), "Prices disagree. Look at listings first");
            else if (look || r.Sure == "Check first")
                set("Check", 'y', price, r.Miss != "" ? "Missing " + r.Miss + ". Check first" : "Look at listings first");
            else
                set("Sell", 'g', price, r.Drop != "" ? r.Drop : r.Sure);
            if (r.Lines.Any(l => l.Kind == '-' && l.Text.StartsWith("You're asking "))) {
                r.Why = r.Lines.First(l => l.Text.StartsWith("You're asking ")).Text.Replace(". That looks too low.", ". Too low!");
                r.Low = true;
            }
            return;
        }
        string sell = r.Price.StartsWith("Under") ? "under 1 exalted" : "about " + price;
        set(act,
            act == "Salvage"          ? 's'
                : act == "Disenchant" ? 'd'
                                      : 'n',
            big, ex < min ? "Only sells for " + sell : "Gives " + what + ". Sells: " + price);
    }
}
}

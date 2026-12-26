using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace SellCheck {
// Turns all of that into one clear thing to do.
public static partial class Brain {
    // ---- One clear thing to do with the item. ----
    static double ValueOf(PriceBook pb, string orb) {
        var p = pb.Exchange(orb);
        return p == null ? 0 : pb.In(p.Value, "exalted");
    }
    // What breaking the item down gives: quality pays one orb per 5%, sockets one Artificer's Shard each, a rare one Regal Shard (two with six mods), a unique one Chance Shard. Ten shards make an orb.
    class Scrapped {
        public string Act = "Vendor", Big = "for gold", Gives = "";
        public double Value; // in exalted
    }
    static Scrapped Scrap(Item it, PriceBook pb) {
        bool caster = it.Class == "Wands" || it.Class == "Staves" || it.Class == "Sceptres";
        bool gear = SlotFor(it.Class) != null && !Regex.IsMatch(it.Class, "Rings|Amulets|Belts|Quivers");
        bool armour = gear && MaxDef.ContainsKey(DefKey(it.Class));
        string orb = armour ? "Armourer's Scrap"
            : caster        ? "Arcanist's Etcher"
                            : "Blacksmith's Whetstone",
               orbShort = armour ? "scrap"
            : caster             ? "etcher"
                                 : "whetstone";
        int orbs = gear ? (int)(it.Prop("Quality") / 5) : 0, sockets = gear ? it.Sockets('S') : 0;
        double salvage = orbs * ValueOf(pb, orb) + sockets * ValueOf(pb, "Artificer's Orb") / 10;

        bool unique = it.Rarity == "Unique";
        int shards = unique ? 1 : it.Rarity != "Rare" ? 0 : it.Prefixes + it.Suffixes >= 6 ? 2 : 1;
        double disenchant = shards * ValueOf(pb, unique ? "Orb of Chance" : "Regal Orb") / 10;
        if (it.Class == "Waystones") shards = 0;

        if (orbs + sockets > 0 && (salvage >= disenchant || shards == 0)) {
            string fromQuality = orbs > 0 ? Many(orbs, orbShort) : "", fromSockets = sockets > 0 ? Many(sockets, "socket shard") : "";
            string worth = salvage >= 0.95 ? PriceBook.Short(Math.Round(salvage)) + " exalted"
                : orbs > 0                 ? "under 1 ex"
                                           : Many(sockets, "shard");
            return new Scrapped { Act = "Salvage", Value = salvage, Big = worth,
                Gives = fromQuality + (fromQuality != "" && fromSockets != "" ? " and " : "") + fromSockets };
        }
        if (shards > 0) {
            string worth = disenchant >= 0.95 ? PriceBook.Short(Math.Round(disenchant)) + " exalted" : Many(shards, "shard");
            return new Scrapped { Act = "Disenchant", Value = disenchant, Big = worth,
                Gives = Many(shards, unique ? "Chance Shard" : "Regal Shard") };
        }
        return new Scrapped();
    }
    static string Many(int n, string what) { return n + " " + what + (n == 1 ? "" : "s"); }
    // min: the lowest price, in exalted, that's worth a shop slot and the wait.
    public static void Decide(Result r, Item it, PriceBook pb, double min) {
        r.Act = r.Big = r.Why = "";
        r.Low = false;
        if (it == null) return;
        // First, the cases where there's nothing to weigh up.
        if (r.Wait) {
            Say(r, "Checking", "", "Asking StashSage for a price...");
            return;
        }
        if (r.Verdict == "IDENTIFY IT FIRST") {
            Say(r, "Identify", "", r.Tone == Tone.High ? "It could be worth a lot" : "Its mods are still hidden");
            return;
        }
        if (r.Amount != "") {
            Say(r, "Worth", r.Amount, it.Stack > 1 ? "That's for all " + it.Stack : "For one. Sell on the Currency Exchange");
            return;
        }
        bool look = r.Verdict.StartsWith("CHECK") || r.Verdict.StartsWith("DON'T") || r.Verdict == "PROBABLY WORTH SELLING" ||
            r.Verdict == "NO PRICE FOUND"; // its mods or base say it's worth a look
        if (it.Class == "Waystones" && !look) {
            Say(r, "Run it", "", "Too low to sell for much");
            return;
        }
        var scrap = Scrap(it, pb);
        if (r.Ask == null || r.Ask.Ex <= 0) {
            WithoutPrice(r, it, look, scrap);
            return;
        }

        double ex = r.Ask.Ex, high = r.High == null ? 0 : r.High.Ex, halfDivine = pb.DivEx > 0 ? pb.DivEx * 0.5 : 145;
        string price = r.Ask.Text;
        bool under1 = r.Price.StartsWith("Under");
        // One estimate says it's junk, the other says it isn't. Scrapping can't be undone.
        if (ex < min && high >= Math.Min(halfDivine, Math.Max(20, min * 2))) {
            Say(r, "Check", r.High.Text + "?", "Other estimate: " + (under1 ? "under 1 exalted" : price) + ". Look first");
            return;
        }
        if (ex < min || ex < scrap.Value) {
            string sell = under1 ? "under 1 exalted" : "about " + price;
            Say(r, scrap.Act, scrap.Big, ex < min ? "Only sells for " + sell : "Gives " + scrap.Gives + ". Sells: " + price);
            return;
        }
        if (r.Price.StartsWith("Average"))
            Say(r, "Check", price, "That's the average. Yours has its own mods");
        else if (high >= halfDivine && high > ex * 2)
            Say(r, "Check", price.Replace(" ", "+ "), "Prices disagree. Look at listings first");
        else if (look || r.Sure == "Check first")
            Say(r, "Check", price, r.Miss != "" ? "Missing " + r.Miss + ". Check first" : "Look at listings first");
        else
            Say(r, "Sell", price, r.Drop != "" ? r.Drop : r.Sure);
        // Already in the shop for too little: nothing on the card matters more than that.
        var asking = r.Lines.FirstOrDefault(l => l.Text.StartsWith("You're asking "));
        if (asking != null && asking.Kind == '-') {
            r.Why = asking.Text.Replace(". That looks too low.", ". Too low!");
            r.Low = true;
        }
    }
    static void Say(Result r, string act, string big, string why) {
        r.Act = act;
        r.Big = big;
        r.Why = why;
    }
    // No price isn't the same as worthless, and breaking an item can't be undone. So a rare is never scrapped here.
    static void WithoutPrice(Result r, Item it, bool look, Scrapped scrap) {
        if (look && r.Verdict.StartsWith("DON'T"))
            Say(r, "Check", "", "Could be worth a lot. Look first");
        else if (r.NoPrice != "" && (look || it.Rarity == "Rare"))
            Say(r, "Check", "", r.NoPrice);
        else if (look)
            Say(r, "Check", "", "No set price. Look at listings first");
        else if (it.Rarity == "Rare")
            Say(r, "Check", "", "No price found. Check the listings");
        else
            Say(r, scrap.Act, scrap.Big, scrap.Gives == "" ? "Not worth selling" : "Gives " + scrap.Gives + ". Not worth selling");
    }
}
}

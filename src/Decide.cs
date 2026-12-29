using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace SellCheck {
// Turns all of that into one clear thing to do.
public static partial class Brain {
    // ---- One clear thing to do with the item. ----
    static double ValueOf(PriceBook pb, string orb) {
        var p = pb.Exchange(orb);
        return p == null ? 0 : pb.In(p, "exalted");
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
            string worth = salvage >= 0.95 ? PriceBook.Short(salvage) + " exalted"
                : orbs > 0                 ? "under 1 ex"
                                           : Many(sockets, "shard");
            return new Scrapped { Act = "Salvage", Value = salvage, Big = worth,
                Gives = fromQuality + (fromQuality != "" && fromSockets != "" ? " and " : "") + fromSockets };
        }
        if (shards > 0) {
            string worth = disenchant >= 0.95 ? PriceBook.Short(disenchant) + " exalted" : Many(shards, "shard");
            return new Scrapped { Act = "Disenchant", Value = disenchant, Big = worth,
                Gives = Many(shards, unique ? "Chance Shard" : "Regal Shard") };
        }
        return new Scrapped();
    }
    static string Many(int n, string what) { return n + " " + what + (n == 1 ? "" : "s"); }
    // min: the lowest price, in exalted, that's worth a shop slot and the wait.
    public static void Decide(Result r, Item it, PriceBook pb, double min) {
        Choose(r, it, pb, min);
        // Already in the shop for too little: nothing on the card matters more than that.
        var asking = r.Lines.FirstOrDefault(l => l.Text.StartsWith("You're asking "));
        if (asking != null && asking.Kind == '-') {
            r.Why = asking.Text.Replace(". That looks too low.", ". Too low!");
            r.Low = true;
        }
        Explain(r);
    }
    static void Choose(Result r, Item it, PriceBook pb, double min) {
        r.Act = r.Big = r.Why = "";
        r.Low = false;
        if (it == null) return;
        // First, the cases where there's nothing to weigh up.
        if (r.Wait) {
            Say(r, "Pricing", "", "Asking StashSage for a price...");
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
        // StashSage doesn't look at level, so its price would be misleading here.
        if (r.Leveling > 0) {
            Say(r, "Check", "", "Strong for level " + r.Leveling);
            return;
        }
        if (r.Ask == null || r.Ask.Ex <= 0) {
            WithoutPrice(r, it, look, scrap);
            return;
        }

        string price = r.Price.StartsWith("Under") ? "under 1 exalted" : r.Ask.Text;
        double ex = r.Ask.Ex, floor = Math.Max(min, scrap.Value), halfDivine = pb.DivEx > 0 ? pb.DivEx * 0.5 : double.MaxValue;
        bool two = r.Lo > 0 && r.Hi > 0;
        string range = two ? Coins.Span(r.Lo, r.Hi, pb.DivEx, pb.ChaosEx, ' ') : "";
        // Nobody buys these, whatever sellers ask. Only a price far above the minimum is worth a second look.
        if (r.Junk && r.Doubt == "" && scrap.Act != "") {
            // real listings that are all cheap outweigh a model that guessed far higher
            bool cheap = r.Listed > 0 && Math.Max(ex, r.Listed) <= floor * 3, high = r.Hi > floor * 3;
            if (cheap || Math.Max(ex, r.Hi) <= floor * 3) {
                Say(r, scrap.Act, scrap.Big,
                    ex < min ? "Only sells for " + (price.StartsWith("under") ? "" : "about ") + price : "Unlikely to sell for " + price);
                if (high)
                    r.Lines.Insert(0, new Line('i', "StashSage's model guessed far higher, but similar items are listed for much less."));
                else if (ex >= min)
                    r.Lines.Insert(0, new Line('i', "StashSage goes by what sellers ask, and people ask that much for bad items too."));
            } else
                Say(r, "Check", two ? range : price, "That's high for these mods");
            return;
        }
        string doubt = r.Doubt != "" ? r.Doubt : r.Varies ? "Yours has its own mods" : "";
        // an average isn't what this one is worth, so it never looks like a price
        string shown = r.Price.StartsWith("Average") ? "avg. " + price : price;
        // Nothing is scrapped because of rounding: the estimate as it came has to be under the line too.
        if (Math.Max(ex, r.Ex) < floor) {
            // Breaking an item can't be undone, so any real doubt comes first.
            if (two && r.Hi >= floor) {
                Say(r, "Check", range, "Estimates disagree");
                return;
            }
            if (doubt == "")
                doubt = it.Hidden > 0         ? "It has a hidden mod"
                    : r.Sure == "Check first" ? "Strong mods, low price"
                    : look                    ? "It has something special"
                    : r.One                   ? "Only one estimate"
                    : it.Plain                ? "Its mod details are missing"
                                              : "";
            if (doubt != "")
                Say(r, "Check", shown, doubt);
            else
                Say(r, scrap.Act, scrap.Big,
                    ex < min ? "Only sells for " + (price.StartsWith("under") ? "" : "about ") + price
                             : "Gives " + scrap.Gives + ". Sells: " + price);
            return;
        }
        if (doubt != "")
            Say(r, "Check", shown, doubt);
        else if (two && r.Hi > r.Lo * (r.Hi >= halfDivine ? 3 : 4))
            Say(r, "Check", range, "Estimates are far apart");
        else if (look || r.Sure == "Check first")
            Say(r, "Check", price, r.Miss != "" ? "Missing " + r.Miss : "Its mods are worth a closer look");
        else
            Say(r, "Sell", price,
                r.Drop == ""  ? r.Sure
                    : r.Shaky ? "Rough guess. " + r.Drop.Replace(" in a day? Drop to ", "? Try ")
                              : r.Drop);
    }
    // The explanation behind the card's reason comes first when it's opened, and says nothing the card already says.
    static void Explain(Result r) {
        if (r.Leveling > 0 && r.Act == "Check") {
            r.Lines.RemoveAll(l => l.Text.StartsWith("Two estimates disagree") || l.Text.StartsWith("Middle of two estimates"));
            r.Lines.Insert(1,
                new Line('i',
                    (r.Ask == null ? "StashSage" : "StashSage says about " + r.Ask.Text + ", but it") +
                        " doesn't look at level. The listings only show gear for level " + (r.Leveling + 3) + " or lower."));
        }
        r.Lines.RemoveAll(l => l.Text == Sage.OneEstimate || l.Text == Sage.StrongButLow);
        int i = r.Lines.FindIndex(l => l.Text.StartsWith("Two estimates disagree") || l.Text.StartsWith("Middle of two estimates"));
        if (i < 0) return;
        var why = r.Lines[i];
        bool range = r.Act == "Check" && r.Big.Contains(" to ");
        if (!range && why.Text.StartsWith("Middle")) return;
        r.Lines.RemoveAt(i);
        // the card shows both ends then, not one price
        if (range)
            why = new Line('i',
                "StashSage's two estimates are " + r.Big.Replace(" to ", " and ") +
                    (r.Why == "Estimates disagree" ? ". Only one is high enough to sell." : ", too far apart to pick one price."));
        r.Lines.Insert(r.Lines.Count > 0 && r.Lines[0].Text.StartsWith("You're asking ") ? 1 : 0, why);
    }
    static void Say(Result r, string act, string big, string why) {
        r.Act = act;
        r.Big = big;
        r.Why = why;
    }
    // No price isn't the same as worthless, and breaking an item can't be undone. So a rare is never scrapped here.
    static void WithoutPrice(Result r, Item it, bool look, Scrapped scrap) {
        if (look && r.Verdict.StartsWith("DON'T"))
            Say(r, "Check", "", "Could be worth a lot");
        else if (r.NoPrice != "" && (look || it.Rarity == "Rare"))
            Say(r, "Check", "", r.NoPrice);
        else if (look)
            Say(r, "Check", "", "No set price");
        else if (it.Rarity == "Rare")
            Say(r, "Check", "", "No price found");
        else
            Say(r, scrap.Act, scrap.Big, scrap.Gives == "" ? "Not worth selling" : "Gives " + scrap.Gives + ". Not worth selling");
    }
}
}

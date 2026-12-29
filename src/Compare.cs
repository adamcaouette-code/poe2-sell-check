using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace SellCheck {
// Puts a new item next to the one you're wearing and says which suits your build better.
// It goes by the stats the build asks for, never by whether an item is the exact one from the guide.
static class Compare {
    public enum Focus { Build, Damage, Defence }
    public static readonly string[] FocusNames = { "What my build asks for", "More damage", "Staying alive" };

    // An item as a list of stats. Runes are left out, because you can put your own in either one, and quality counts as 20%.
    class Side {
        public Item It;
        public Traits.Place At;
        public Dictionary<string, double> V = new Dictionary<string, double>();
        public Dictionary<string, double> Dps = new Dictionary<string, double>(); // by damage type
        public bool Runes;
        public double AllDps {
            get { return Dps.Values.Sum(); }
        }
        public double Get(string id) {
            double v;
            return V.TryGetValue(id, out v) ? v : 0;
        }
    }
    static bool IsRune(Mod m) { return m.Kind == "rune"; }
    static Side Read(Item it) {
        var s = new Side { It = it,
            At = it.Props.ContainsKey("Attacks per Second") ? Traits.Place.Weapon
                : Brain.DefPct(it) > 0                      ? Traits.Place.Armour
                                                            : Traits.Place.Other };
        s.Runes = it.Mods.Any(IsRune);
        var rune = new Dictionary<string, double>();
        foreach (var m in it.Mods)
            foreach (var t in Traits.Of(m, s.At)) {
                var d = IsRune(m) ? rune : s.V;
                double o;
                d.TryGetValue(t.Key, out o);
                d[t.Key] = o + t.Value;
            }
        Func<string, double> r = k => rune.ContainsKey(k) ? rune[k] : 0;
        // what a local "increased" from runes added, taken back out
        Func<double, double, double> without = (inc, extra) => (100 + inc) / (100 + inc + extra);
        if (s.At == Traits.Place.Weapon) {
            string aps;
            it.Props.TryGetValue("Attacks per Second", out aps);
            double speed = Item.Num(Regex.Match(aps ?? "", @"[\d\.]+").Value) * without(s.Get("wep:speed"), r("wep:speed"));
            foreach (var e in new[] { "Physical", "Fire", "Cold", "Lightning", "Chaos", "Elemental" }) {
                double hit = it.Hit(e + " Damage");
                if (e == "Physical")
                    hit *= it.QScale * without(s.Get("wep:inc"), r("wep:inc"));
                else
                    hit = Math.Max(0, hit - r("wep:" + e.ToLowerInvariant()));
                if (hit > 0) s.Dps[e.ToLowerInvariant()] = hit * speed;
            }
        }
        if (s.At == Traits.Place.Armour) {
            // each defence is raised by every mod that names it
            Func<string, bool, double> inc = (d, fromRune) => it.Mods.Where(m => IsRune(m) == fromRune && m.Key.StartsWith("#% increased "))
                                                                  .SelectMany(m => Traits.Of(m, s.At))
                                                                  .Where(t => t.Key == "def:" + d)
                                                                  .Sum(t => t.Value);
            foreach (var d in new[] { new[] { "ar", "Armour" }, new[] { "ev", "Evasion Rating" }, new[] { "es", "Energy Shield" },
                         new[] { "ward", "Runic Ward" } }) {
                double v = it.Prop(d[1]) * (d[0] == "ward" ? 1 : it.QScale) * without(inc(d[0], false), inc(d[0], true));
                s.V.Remove("def:" + d[0]);
                if (v > 0) s.V["def:" + d[0]] = Math.Round(v);
            }
        }
        int holes = it.Sockets('S');
        if (holes > 0) s.V["sockets"] = holes;
        return s;
    }

    // How much a stat matters in this slot, from 0 up. The build decides; anything it never mentions counts for little.
    static double Wanted(string id, string slot, Build b, Focus f) {
        var t = Traits.Get(id);
        double w;
        if (b == null)
            w = id.StartsWith("g:") ? 0 : 1;
        else if (b.WantsIn(slot, id))
            w = 1;
        else if (b.Slots(id) > 0)
            w = 0.5 + 0.1 * Math.Min(4, b.Slots(id));
        else if (id.StartsWith("g:"))
            w = 0;
        else if (id == "ms")
            w = 1;
        else
            w = Regex.IsMatch(id, "^(life|lifepct|fire|cold|lightning|chaos|maxres|def:.*)$") ? 0.6
                : t.Group == 'S' || t.Group == 'U'                                            ? 0.3
                                                                                              : 0.1;
        return w * (f == Focus.Build || t.Group == 'U' ? 1 : (t.Group == 'D') == (f == Focus.Damage) ? 1.7 : 0.6);
    }
    class Change {
        public string Id;
        public double By, Points;
        public string Line, Short;
    }
    // The damage types a build's weapons ask for. Empty if it doesn't say, and then every type counts.
    static HashSet<string> Kinds(Build b) {
        var k = new HashSet<string>();
        if (b == null) return k;
        var all = new[] { "physical", "fire", "cold", "lightning", "chaos" };
        k.UnionWith(all.Where(e => b.WantsIn("Weapon1", "wep:" + e)));
        bool ele = k.Overlaps(new[] { "fire", "cold", "lightning" }) || b.WantsIn("Weapon1", "eleatk");
        if (k.Count > 0 && ele) k.UnionWith(new[] { "fire", "cold", "lightning", "elemental" });
        return k;
    }
    // The DPS that helps the build. A poison build gets little out of lightning damage, however high the number is.
    static double UsefulDps(Side s, Build b) {
        var k = Kinds(b);
        return s.Dps.Sum(d => d.Value * (k.Count == 0 || k.Contains(d.Key) ? 1 : 0.2));
    }
    static List<Change> Changes(Side nu, Side old, string slot, Build b, Focus f) {
        var o = new List<Change>();
        double d1 = nu.AllDps, d0 = old.AllDps, focus = f == Focus.Damage ? 1.7 : f == Focus.Defence ? 0.6 : 1;
        if (d1 > 0 || d0 > 0) {
            double u1 = UsefulDps(nu, b), u0 = UsefulDps(old, b);
            o.Add(new Change { Id = "dps", By = d1 - d0, Points = 5 * focus * (u1 - u0) / Math.Max(Math.Max(u1, u0), 1),
                Line = "Weapon DPS: " + d0.ToString("0", CultureInfo.InvariantCulture) + " to " +
                    d1.ToString("0", CultureInfo.InvariantCulture),
                Short = (u1 - u0) * (d1 - d0) < 0 ? "DPS your build uses"
                                                  : Math.Abs(Math.Round(d1 - d0)).ToString("0", CultureInfo.InvariantCulture) + " DPS" });
        }
        // evasion, energy shield and so on, as a share of what this kind of item can have
        double total = 0, best = 0;
        var defs = new Dictionary<string, double>();
        foreach (var d in new[] { "ar", "ev", "es", "ward" }) {
            string id = "def:" + d;
            double worth = (d == "es" ? 3 : d == "ward" ? 2 : 1) * Wanted(id, slot, b, f), n = nu.Get(id) * worth, w = old.Get(id) * worth;
            defs[id] = n - w;
            total += n - w;
            best += Math.Max(n, w);
        }
        double size = slot == "BodyArmour1" ? 3 : 1.5;
        var generic = new HashSet<string>();
        foreach (var id in nu.V.Keys.Union(old.V.Keys)) {
            double by = nu.Get(id) - old.Get(id);
            if (Math.Abs(by) < 0.05) continue;
            var t = Traits.Get(id);
            double strong = t.Strong, asked;
            if (b != null && b.Asked.TryGetValue(id, out asked)) strong = asked;
            double p = defs.ContainsKey(id) ? (best > 0 ? size * focusOf(f) * defs[id] / best : 0)
                                            : t.Weight * Wanted(id, slot, b, f) * by / strong;
            o.Add(new Change { Id = id, By = by, Points = p, Line = Cap(Traits.Say(t.Text, Math.Abs(by))),
                Short = Traits.Say(t.Short, Math.Abs(by)) });
        }
        return o;
    }
    static double focusOf(Focus f) { return f == Focus.Defence ? 1.7 : f == Focus.Damage ? 0.6 : 1; }
    static string Cap(string s) { return s == "" ? s : char.ToUpperInvariant(s[0]) + s.Substring(1); }

    // How many of its own mods give something the build asks for.
    static int Hits(Item it, Side s, string slot, Build b) {
        return it.Mods.Count(m => it.Explicit(m) && Traits.Of(m, s.At).Any(t => t.Value > 0 && b.Slots(t.Key) > 0));
    }
    static string TypeOf(Item it) {
        KeyValuePair<int, string> t;
        return Brain.Bases.TryGetValue(it.Base, out t) ? t.Value : "";
    }

    public class Answer {
        public Result Card;
        public string Slot = "";
        public double Points;
    }
    const double Enough = 0.3; // about a third of one strong mod. Less than that isn't worth a swap.

    // The best place for the new item, out of the slots it fits. Every slot in the list holds something.
    public static Answer Best(Item nu, IEnumerable<string> slots, Gear gear, Build b, Focus f) {
        if (Regex.IsMatch(nu.Class, "^(Life Flasks|Mana Flasks|Charms|Jewels)$")) return Plain(nu, slots.First(), gear, b);
        return slots.Select(s => One(nu, gear.At(s), s, b, f, gear)).OrderByDescending(a => a.Points).First();
    }
    static Answer One(Item nu, Item old, string slot, Build b, Focus f, Gear gear) {
        var n = Read(nu);
        var o = Read(old);
        var ch = Changes(n, o, slot, b, f).OrderByDescending(c => Math.Abs(c.Points)).ToList();
        double points = ch.Sum(c => c.Points);
        var r = new Result { Title = nu.Name, Rarity = nu.Rarity, Tone = Tone.Info, Verdict = "COMPARED",
            Base = "Compared with " + old.Name +
                (Build.Family(slot) == "Weapon1" || Build.Family(slot) == "Ring1" ? ", " + Gear.Name(slot) : ""),
            Source = b == null ? "No build picked" : ShortName(b.Name) };
        var gains = ch.Where(c => c.Points > 0.03).ToList();
        var losses = ch.Where(c => c.Points < -0.03).ToList();
        var dps = ch.FirstOrDefault(c => c.Id == "dps");
        double pct = dps == null || o.AllDps <= 0 ? 0 : 100 * dps.By / o.AllDps;
        string dpsText = dps == null || o.AllDps <= 0 ? ""
            : Math.Abs(pct) < 1                       ? "same DPS"
                                                      : (pct > 0 ? "+" : "-") + Math.Abs(pct).ToString("0") + "% DPS";
        if (dps != null && dps.By > 0 && dps.Points < 0) dpsText = "wrong damage";
        var uniques = b == null ? new List<string>() : b.Uniques(slot);
        bool nuStar = nu.Rarity == "Unique" && uniques.Contains(nu.Name), oldStar = old.Rarity == "Unique" && uniques.Contains(old.Name);
        string bigLoss = new[] { "fire", "cold", "lightning", "chaos" }
                             .Select(id => ch.FirstOrDefault(c => c.Id == id && c.By <= -20))
                             .Where(c => c != null)
                             .OrderBy(c => c.By)
                             .Select(c => c.Short)
                             .FirstOrDefault();
        string type = TypeOf(nu), oldType = TypeOf(old);
        bool wrongType =
            Build.Family(slot) == "Weapon1" && type != "" && b != null && b.WeaponTypes.Count > 0 && !b.WeaponTypes.Contains(type);

        if (wrongType) {
            points = -50;
            r.Act = "Keep";
            r.Big = "wrong type";
            r.Good.Add("your build uses " + string.Join(" or ", b.WeaponTypes.Select(t => t.ToLowerInvariant() + "s").ToArray()));
        } else if (nuStar && !oldStar) {
            points = 100;
            r.Act = "Swap";
            r.Big = dpsText;
            r.Good.Add("a unique your build uses");
            r.Why = Listing("Loses ", losses);
        } else if (oldStar && !nuStar) {
            points = -100;
            r.Act = "Keep";
            r.Big = dpsText;
            r.Good.Add("yours is a unique your build uses");
        } else if (nu.Name != old.Name && (nu.Rarity == "Unique" || old.Rarity == "Unique")) {
            points = Math.Min(points, 0) - 10; // another slot that can be judged comes first
            r.Act = "Check";
            r.Big = dpsText;
            r.Good.Add("can't score a unique's effect");
            r.Why = Listing("Loses ", losses);
        } else if (type != oldType && Build.Family(slot) == "Weapon1" && b == null) {
            points = -10;
            r.Act = "Check";
            r.Big = "different type";
            r.Good.Add("not the same kind of weapon");
        } else if (points >= Enough && bigLoss != null) {
            r.Act = "Keep";
            r.Big = "for now";
            r.Good.Add("better, but loses " + bigLoss);
            r.Why = "Swap if you can get that elsewhere";
        } else if (points >= Enough) {
            r.Act = "Swap";
            r.Big = dpsText != "" ? dpsText : "better stats";
            Lead(r, "gains ", gains);
            r.Why = losses.Count == 0 ? "Loses nothing that matters" : Listing("Loses ", losses);
        } else {
            r.Act = "Keep";
            r.Big = dpsText != "" ? dpsText : points > -Enough ? "about the same" : "worse stats";
            if (losses.Count > 0)
                Lead(r, "loses ", losses);
            else
                r.Good.Add("too small a change to matter");
            r.Why = Listing("Gains ", gains);
        }

        // Everything that changes, the parts that matter most first. What the build doesn't care about comes last.
        const int most = 9;
        foreach (var c in ch.Take(most)) r.Lines.Add(new Line(c.By > 0 ? '+' : '-', c.Line));
        if (ch.Count > most)
            r.Lines.Add(new Line('i', "And " + (ch.Count - most) + " smaller change" + (ch.Count == most + 1 ? "" : "s") + "."));
        if (ch.Count == 0) r.Lines.Add(new Line('i', "They have the same stats."));
        if (b != null) {
            int hn = Hits(nu, n, slot, b), ho = Hits(old, o, slot, b);
            r.Lines.Add(new Line('i', "Wanted mods: " + hn + " on this, " + ho + " on yours."));
            if (uniques.Count > 0 && !nuStar && !oldStar)
                r.Lines.Add(new Line('i', "The guide uses " + string.Join(" or ", uniques.ToArray()) + " here."));
        } else
            r.Lines.Add(new Line('i', "Import your build in Settings for advice that fits it."));
        var kinds = Kinds(b);
        var other = n.Dps.Where(d => kinds.Count > 0 && !kinds.Contains(d.Key)).OrderByDescending(d => d.Value).ToList();
        if (other.Count > 0 && other.Sum(d => d.Value) > n.AllDps * 0.2)
            r.Lines.Add(new Line('i', "Much of its DPS is " + other[0].Key + ", which your build's weapons don't use."));
        int top = Gear.Slots.Select(s => gear.At(s)).Where(x => x != null).Select(x => x.Level).DefaultIfEmpty(0).Max();
        if (nu.Level > top) r.Lines.Add(new Line('i', "Needs level " + nu.Level + "."));
        if (nu.Hidden > 0) r.Lines.Add(new Line('i', "It still has a hidden mod."));
        bool q = nu.QScale > 1 || old.QScale > 1;
        if (n.Runes || o.Runes || (q && (dps != null || n.At == Traits.Place.Armour)))
            r.Lines.Add(new Line(
                'i', (n.Runes || o.Runes ? "Runes not counted" + (q ? ", both at 20% quality." : ".") : "Both counted at 20% quality.")));
        return new Answer { Card = r, Slot = slot, Points = points };
    }
    // ---- Flasks, charms and jewels ----
    // Nothing here says how much one stat is worth against another, so no weights are made up: Swap or Keep only when one item
    // is at least as good in every way. Anything else is your call, with what you'd gain and lose.
    class Stat {
        public double V; // higher is always better
        public string Text, Amount; // Amount is just the number, to put beside the other item's
    }
    static double[] Nums(string s) {
        return Regex.Matches(Regex.Replace(s ?? "", @"\([a-z]+\)", ""), @"\d+(?:\.\d+)?").Cast<Match>().Select(m => Item.Num(m.Value))
            .ToArray();
    }
    static string N(double v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }
    static Dictionary<string, Stat> Stats(Item it) {
        var d = new Dictionary<string, Stat>();
        string p;
        var shown = new List<string>(); // mods the item's own numbers already include
        if (it.Props.TryGetValue("Recovers", out p) && Nums(p).Length > 0) {
            var v = Nums(p);
            d["amount"] = new Stat { V = v[0], Amount = N(v[0]), Text = N(v[0]) + (p.Contains("Mana") ? " mana" : " life") + " recovered" };
            double secs = v.Length > 1 ? v[1] : 0; // none means at once
            d["seconds"] = new Stat { V = -secs, Amount = secs == 0 ? "at once" : N(secs) + " s", Text = secs == 0 ? "recovers at once" : "recovers over " + N(secs) + " s" };
            shown.Add("amount recovered|recovery rate");
        }
        if (it.Props.TryGetValue("Lasts", out p) && Nums(p).Length > 0) {
            d["lasts"] = new Stat { V = Nums(p)[0], Amount = N(Nums(p)[0]) + " s", Text = "lasts " + N(Nums(p)[0]) + " s" };
            shown.Add("duration$");
        }
        if (it.Props.TryGetValue("Consumes", out p) && Nums(p).Length > 1 && Nums(p)[0] > 0) {
            var v = Nums(p);
            double uses = Math.Floor(v[1] / v[0]);
            d["uses"] = new Stat { V = uses, Amount = N(uses), Text = N(uses) + (uses == 1 ? " use" : " uses") + " when full" };
            shown.Add("charges per use|(increased|reduced) charges$");
        }
        foreach (var m in it.Mods.Where(m => m.Kind != "rune")) {
            if (shown.Any(s => Regex.IsMatch(m.Key, s))) continue;
            double v = m.V.Length > 0 ? m.V.Sum() : 1;
            if (m.Key.Contains("reduced ")) v = -v;
            if (m.Key.Contains("charges per use")) v = -v;
            Stat had;
            d[m.Key] = new Stat { V = v + (d.TryGetValue(m.Key, out had) ? had.V : 0), Text = m.Text,
                Amount = string.Join(" to ", m.V.Select(N).ToArray()) };
        }
        return d;
    }
    // "Reduced" and "taken" can be good or bad depending on what they're about. Only charges per use is certain.
    static bool Unclear(string key) { return Regex.IsMatch(key, "reduced |less | taken") && !key.Contains("charges per use"); }

    static Answer Plain(Item nu, string slot, Gear gear, Build b) {
        var old = gear.At(slot);
        bool charm = nu.Class == "Charms", jewel = nu.Class == "Jewels";
        var r = new Result { Title = nu.Name, Rarity = nu.Rarity, Tone = Tone.Info, Verdict = "COMPARED", Act = "Check", Big = "your call",
            Base = "Compared with " + old.Name, Source = !jewel ? "" : b == null ? "No build picked" : ShortName(b.Name) };
        var a = new Answer { Card = r, Slot = slot };
        if (charm && Gear.Kind(nu) != Gear.Kind(old)) {
            // every place is taken by another kind, and it isn't known which one you'd give up
            a.Slot = "";
            r.Base = "No " + Gear.Kind(nu) + " in your gear";
            r.Big = "new effect";
            r.Good.Add("none of your charms is this kind");
            return a;
        }
        var n = Stats(nu);
        var o = Stats(old);
        var gains = new List<string>();
        var losses = new List<string>();
        bool unclear = false;
        foreach (var k in n.Keys.Union(o.Keys)) {
            Stat x, y;
            n.TryGetValue(k, out x);
            o.TryGetValue(k, out y);
            double by = (x == null ? 0 : x.V) - (y == null ? 0 : y.V);
            if (Math.Abs(by) < 0.001) continue;
            unclear |= Unclear(k);
            string line = x == null ? "missing: " + y.Text : y == null ? x.Text : x.Text + " (yours " + y.Amount + ")";
            (by > 0 ? gains : losses).Add(Cap(line));
            r.Lines.Add(new Line(by > 0 ? '+' : '-', Cap(line)));
        }
        bool radius = jewel && nu.Base.StartsWith("Time-Lost") != old.Base.StartsWith("Time-Lost");
        if (nu.Name != old.Name && (nu.Rarity == "Unique" || old.Rarity == "Unique")) {
            r.Good.Add("can't score a unique's effect");
        } else if (radius) {
            r.Good.Add("a Time-Lost jewel works differently");
        } else if (unclear) {
            r.Good.Add("can't tell if a mod helps or hurts");
        } else if (gains.Count > 0 && losses.Count > 0) {
            r.Good.Add("better in some ways, worse in others");
        } else if (gains.Count > 0) {
            r.Act = "Swap";
            r.Big = "better";
            r.Good.Add("nothing is worse than yours");
            a.Points = 1;
        } else {
            r.Act = "Keep";
            r.Big = losses.Count > 0 ? "worse" : "the same";
            r.Good.Add(losses.Count > 0 ? "nothing is better than yours" : "same stats as yours");
            a.Points = losses.Count > 0 ? -1 : 0;
        }
        if (r.Lines.Count == 0) r.Lines.Add(new Line('i', "They have the same stats."));
        if (jewel) {
            if (b != null)
                r.Lines.Add(new Line('i', "Wanted mods: " + Hits(nu, new Side { At = Traits.Place.Other }, slot, b) +
                    " on this, " + Hits(old, new Side { At = Traits.Place.Other }, slot, b) +
                    " on yours."));
            r.Lines.Add(new Line('i', "Jewels go in many sockets. This is against the one you saved."));
        }
        if (nu.Level > old.Level) r.Lines.Add(new Line('i', "Needs level " + nu.Level + "."));
        return a;
    }
    static void Lead(Result r, string verb, List<Change> l) {
        r.Good.Add(verb + l[0].Short);
        r.Good.AddRange(l.Skip(1).Take(2).Select(c => c.Short));
    }
    static string Listing(string verb, List<Change> l) {
        if (l.Count == 0) return "";
        string s = verb + l[0].Short;
        return l.Count > 1 && s.Length + l[1].Short.Length < 36 ? s + ", " + l[1].Short : s;
    }
    // "FINAL FORM - SPUD'S Poison Assassin" is "FINAL FORM" on the card.
    public static string ShortName(string s) {
        int i = s.IndexOf(" - ");
        if (i > 3) s = s.Substring(0, i);
        return s.Length > 21 ? s.Substring(0, 20).Trim() + "…" : s;
    }
}
}

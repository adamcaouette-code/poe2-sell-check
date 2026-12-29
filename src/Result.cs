using System;
using System.Collections.Generic;
using System.Linq;

namespace SellCheck {
public enum Tone { Low, Maybe, High, Info }

// '+' good  '-' missing  'i' note
public class Line {
    public string Text;
    public char Kind;
    public Line(char k, string t) {
        Kind = k;
        Text = t;
    }
}

// Table: first row is the headings
public class Result {
    public Tone Tone;
    public double Ex;
    public string Verdict = "", Price = "", Title = "", Sub = "", Rarity = "", Base = "", Drop = "", Source = "", Craft = "", CraftSub = "",
                  Sure = "";
    public string Miss = "", Act = "", Big = "", Why = "", NoPrice = "", Amount = "";
    public Money Ask;
    // A rare's two estimates, in exalted, as they came: nothing rounded. 0 if there weren't two.
    public double Lo, Hi;
    // The most any of the similar items is listed for, when there are at least three of them. 0 otherwise.
    public double Listed;
    // Why the price can't be trusted enough to act on, in the words the card uses. Such an item is never scrapped.
    public string Doubt = "";
    // Why, in a few words for the small card: what's good about it, best first, and what's missing.
    public List<string> Good = new List<string>();
    public string Bad = "";
    // As many good things as fit on one line, and what's missing: "T1 life, good res, but no movement speed".
    public string Reason(Func<string, bool> fits) {
        string bad = Why.StartsWith("Missing ") ? "" : Bad; // the next line says it then
        for (int n = Math.Min(3, Good.Count); n >= 0; n--) {
            string s = string.Join(", ", Good.Take(n).ToArray());
            if (bad != "") s += (n > 0 ? ", but " : "") + bad;
            if (s == "") return "";
            s = char.ToUpperInvariant(s[0]) + s.Substring(1);
            if (n == 0 || fits(s)) return s;
        }
        return "";
    }
    // The level it's needed at, when it's strong for that level but not for the end game. 0 otherwise.
    public int Leveling;
    // Nothing on it that anyone would pay for. StashSage's prices are what sellers ask, so even these get one.
    public bool Junk;
    // Varies: the price is an average of copies with different mods. Shaky: StashSage is weak at this kind of item.
    public bool Varies, Shaky, One;
    public bool CraftYes, Fits, Scored, Wait;
    public bool Low;
    public int GoodMods, TopMods;
    public List<Line> Lines = new List<Line>();
    // A link in the bottom corner in place of "Recent checks", and what it does. Cards that compare gear have one.
    public string Link = "";
    public Action OnLink;
    public bool Gear;
    public string Url = "";
    public List<string[]> Table = new List<string[]>();
}
}

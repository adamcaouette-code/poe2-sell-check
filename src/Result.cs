using System.Collections.Generic;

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
    // Why the price can't be trusted enough to act on, in the words the card uses. Such an item is never scrapped.
    public string Doubt = "";
    // The level it's needed at, when it's strong for that level but not for the end game. 0 otherwise.
    public int Leveling;
    // Varies: the price is an average of copies with different mods. Shaky: StashSage is weak at this kind of item.
    public bool Varies, Shaky, One;
    public bool CraftYes, Fits, Scored, Wait;
    public bool Low;
    public int GoodMods, TopMods;
    public List<Line> Lines = new List<Line>();
    public string Url = "";
    public List<string[]> Table = new List<string[]>();
}
}

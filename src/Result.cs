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
    public Money Ask, High;
    public char Hue = ' ';
    public bool CraftYes, Fits, Scored, Wait;
    public bool Low;
    public int GoodMods, TopMods;
    public List<Line> Lines = new List<Line>();
    public string Url = "", UrlLabel = "";
    public List<string[]> Table = new List<string[]>();
}
}

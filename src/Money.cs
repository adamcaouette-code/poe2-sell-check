using System;
using System.Globalization;

namespace SellCheck {
// One price: how many, of which coin, and what that is in exalted. Kept as numbers, so nothing has to be read back out of the text on the card.
public class Money {
    public readonly double Count, Ex;
    public readonly string Coin;
    public Money(double count, string coin, double ex) {
        Count = count;
        Coin = coin;
        Ex = ex;
    }
    public string Text {
        get { return Count.ToString("#,0", CultureInfo.InvariantCulture) + " " + Coin; }
    }
}

// Prices you can actually set in the shop: one currency, whole orbs.
public static class Coins {
    static readonly string[] Names = { "divine", "chaos", "exalted" };
    static double Nice(double x) {
        return x < 20  ? Math.Round(x, MidpointRounding.AwayFromZero)
            : x < 100  ? Math.Round(x / 5) * 5
            : x < 500  ? Math.Round(x / 10) * 10
            : x < 2000 ? Math.Round(x / 50) * 50
                       : Math.Round(x / 100) * 100;
    }
    // prefer: the currency sellers of similar items use ('d', 'c', 'e'), or ' ' to choose by size.
    public static string Ask(double ex, double divEx, double chaosEx, char prefer) {
        var m = Quote(ex, divEx, chaosEx, prefer);
        return m == null ? "" : m.Text;
    }
    public static Money Quote(double ex, double divEx, double chaosEx, char prefer) {
        if (ex <= 0) return null;
        if (divEx <= 0 || chaosEx <= 0) {
            divEx = 1e12;
            chaosEx = 1e11;
            prefer = 'e';
        }
        if (prefer != 'd' && prefer != 'c' && prefer != 'e') prefer = ex >= divEx * 0.95 ? 'd' : ex >= chaosEx * 5 ? 'c' : 'e';
        double[] rate = { divEx, chaosEx, 1 };
        for (int i = prefer == 'd' ? 0 : prefer == 'c' ? 1 : 2; i < 3; i++) {
            double x = ex / rate[i], n = Nice(x);
            if (n >= 1 && (i == 2 || Math.Abs(n - x) / x <= 0.1)) return new Money(n, Names[i], n * rate[i]);
        }
        return new Money(1, "exalted", 1);
    }
    // One price to type in, 10-15% under the first one, in whole orbs: "35 exalted" -> "30 exalted", "2 divine" -> "42 chaos".
    public static string Drop(string ask, double divEx, double chaosEx) {
        var p = ask.Split(' ');
        if (p.Length != 2) return "";
        double n = Item.Num(p[0]);
        int i = Array.IndexOf(Names, p[1]);
        if (i < 0 || n <= 0) return "";
        double lo = Math.Ceiling(n * 0.85 - 1e-9), hi = Math.Floor(n * 0.9 + 1e-9);
        if (lo > hi) {
            // one whole orb less, when that's close to 10-15%
            double near = Math.Round(n * 0.875 + 0.001, MidpointRounding.AwayFromZero), cut = 1 - near / n;
            if (near >= 1 && cut >= 0.07 && cut <= 0.18)
                lo = hi = near;
            else if (i == 2) {
                if (n <= 1) return "";
                lo = hi = n - 1;
            } else {
                double r = i == 0 ? (chaosEx > 0 ? divEx / chaosEx : 0) : chaosEx;
                if (r <= 0) return "";
                i++;
                lo = Math.Max(1, Math.Round(n * r * 0.85));
                hi = Math.Max(lo, Math.Round(n * r * 0.9));
            }
        }
        double one = Math.Floor((lo + hi) / 2), round = Math.Round((lo + hi) / 10) * 5; // the nearest multiple of 5, when that fits
        if (round >= lo && round <= hi) one = round;
        return one.ToString("#,0", CultureInfo.InvariantCulture) + " " + Names[i];
    }
    public static string DropLine(string ask, double divEx, double chaosEx) {
        string d = Drop(ask, divEx, chaosEx);
        return d == "" ? "" : "No sale in a day? Drop to " + d;
    }
    // Two prices in the same currency, like "10 to 35 exalted".
    public static string Span(double lo, double hi, double divEx, double chaosEx, char prefer) {
        Money top;
        return Span(lo, hi, divEx, chaosEx, prefer, out top);
    }
    // top: the higher of the two.
    public static string Span(double lo, double hi, double divEx, double chaosEx, char prefer, out Money top) {
        top = null;
        if (divEx <= 0 || chaosEx <= 0) {
            divEx = 1e12;
            chaosEx = 1e11;
            prefer = 'e';
        }
        if (prefer != 'd' && prefer != 'c' && prefer != 'e') prefer = lo >= divEx * 0.95 ? 'd' : hi >= chaosEx * 5 ? 'c' : 'e';
        double[] rate = { divEx, chaosEx, 1 };
        for (int i = prefer == 'd' ? 0 : prefer == 'c' ? 1 : 2; i < 3; i++) {
            double a = Nice(lo / rate[i]), b = Nice(hi / rate[i]);
            if (i < 2 && (a < 1 || b - a < 1 || Math.Abs(a - lo / rate[i]) / (lo / rate[i]) > 0.25)) continue;
            a = Math.Max(1, a);
            b = Math.Max(1, b);
            top = new Money(b, Names[i], b * rate[i]);
            return (a == b ? "" : a.ToString("#,0", CultureInfo.InvariantCulture) + " to ") +
                b.ToString("#,0", CultureInfo.InvariantCulture) + " " + Names[i];
        }
        return "";
    }
}
}

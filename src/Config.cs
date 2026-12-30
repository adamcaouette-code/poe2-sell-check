using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace SellCheck {
class Config {
    public string Trigger = "", League = "", Key = "", Build = "";
    public Compare.Focus Focus;
    public double Min = 10;
    public int TextSize; // 0 normal, 1 large, 2 larger
    public static readonly double[] TextScales = { 1, 1.15, 1.3 };
    readonly string f;
    public Config(string file) {
        f = file;
        foreach (var l in Files.Lines(f, 64 << 10)) {
            int i = l.IndexOf('=');
            if (i < 0) continue;
            string k = l.Substring(0, i), v = l.Substring(i + 1);
            double mn;
            if (k == "trigger" && TriggerOk(v))
                Trigger = v;
            else if (k == "league" && LeagueOk(v))
                League = v;
            else if (k == "stashsage" && v.Length < 8192)
                Key = Sage.Unlock(v);
            else if (k == "build" && LeagueOk(v))
                Build = v;
            else if (k == "textsize" && (v == "1" || v == "2"))
                TextSize = v[0] - '0';
            else if (k == "focus" && (v == "Damage" || v == "Defence"))
                Focus = v == "Damage" ? Compare.Focus.Damage : Compare.Focus.Defence;
            else if (k == "min" &&
                double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out mn) &&
                mn >= 0 && mn <= 1e6)
                Min = mn;
        }
    }
    // Settings come from a file anyone can edit, so only values this program could have written itself are used.
    public static bool TriggerOk(string t) {
        if (t == "Mouse:1" || t == "Mouse:2" || t == "Mouse:M") return true;
        Keys k;
        return t.StartsWith("Key:") && t.Length < 40 && Enum.TryParse(t.Substring(4), out k) && k.ToString() == t.Substring(4) &&
            (k & Keys.Modifiers) == 0 && !SettingsWindow.Bad.Contains(k);
    }
    public static bool LeagueOk(string l) { return l.Length <= 100 && !l.Any(char.IsControl); }
    public bool Save() {
        string k;
        try {
            k = Sage.Lock(Key);
        } catch (Exception) {
            return false;
        }
        return Files.Save(f,
            tmp => File.WriteAllLines(tmp,
                new[] { "trigger=" + Trigger, "league=" + League, "stashsage=" + k,
                    "min=" + Min.ToString(System.Globalization.CultureInfo.InvariantCulture), "build=" + Build, "focus=" + Focus,
                    "textsize=" + TextSize }));
    }
    public static string Nice(string t) {
        return t == "Mouse:1"      ? "Mouse side button (back)"
            : t == "Mouse:2"       ? "Mouse side button (forward)"
            : t == "Mouse:M"       ? "Middle mouse button"
            : t.StartsWith("Key:") ? t.Substring(4)
                                   : "none";
    }
}
}

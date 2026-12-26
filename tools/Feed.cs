using System;
using System.IO;
using System.Reflection;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
class T {
    static void Main(string[] a) {
        var asm = Assembly.LoadFrom(a[0]);
        var F = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
        var P = asm.GetType("SellCheck.Item").GetMethod("Parse");
        var feed = asm.GetType("SellCheck.Brain").GetMethod("Feed", F);
        var mt = asm.GetType("SellCheck.Mod");
        var hs = typeof(HashSet<>).MakeGenericType(mt);
        var o = new StreamWriter(a[2]);
        foreach (var l in File.ReadAllLines(a[1])) {
            var p = l.Split('\t');
            var it = P.Invoke(null,
                new object[] { "Item Class: " + p[1] +
                    "\nRarity: Rare\nX\nY\n--------\nItem Level: 82\n--------\n{ Prefix Modifier \"x\" (Tier: 1) }\n" +
                    p[2].Replace("|", "\n") });
            var d = new Dictionary<string, double>();
            foreach (var m in (IEnumerable)it.GetType().GetField("Mods").GetValue(it))
                feed.Invoke(null, new object[] { it, m, d, Activator.CreateInstance(hs) });
            o.WriteLine(p[0] + "\t" +
                string.Join(";", d.Select(x => x.Key + "=" + x.Value.ToString(System.Globalization.CultureInfo.InvariantCulture))));
        }
        o.Close();
    }
}

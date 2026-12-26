using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("PoE2 Sell Check")]
[assembly: AssemblyVersion("2.0.1.0")]
[assembly: AssemblyFileVersion("2.0.1.0")]
// Windows libraries only ever come from Windows itself, never from the folder this was downloaded to.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace SellCheck {
static class Program {
    public static string Ver {
        get { return Assembly.GetExecutingAssembly().GetName().Version.ToString(3); }
    }
    static string Dir {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PoE2SellCheck"); }
    }
    static void Shortcut(string exe) {
        try {
            var t = Type.GetTypeFromProgID("WScript.Shell");
            var sh = Activator.CreateInstance(t);
            string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "PoE2 Sell Check.lnk");
            var s = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
            s.GetType().InvokeMember("TargetPath", BindingFlags.SetProperty, null, s, new object[] { exe });
            s.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, s, null);
            if (File.Exists(lnk)) return;
        } catch {}
        try {
            File.WriteAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "PoE2 Sell Check.url"),
                "[InternetShortcut]\r\nURL=" + new Uri(exe).AbsoluteUri + "\r\nIconFile=" + exe + "\r\nIconIndex=0\r\n");
        } catch {}
    }
    // Opened from anywhere else (a download, a zip): replace the installed copy with this one, then run that.
    static bool InstallAndRun() {
        string self = Assembly.GetExecutingAssembly().Location, target = Path.Combine(Dir, "PoE2SellCheck.exe");
        if (string.Equals(Path.GetFullPath(self), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase)) return false;
        // two copies opened together take turns
        using (var one = new Mutex(false, "PoE2SellCheck.Install")) {
            try {
                if (!one.WaitOne(20000)) return true;
            } catch (AbandonedMutexException) {}
            try {
                bool had = File.Exists(target);
                var there = Installer.VersionOf(target);
                if (there > Assembly.GetExecutingAssembly().GetName().Version) {
                    MessageBox.Show(
                        "You already have a newer version (" + there.ToString(3) + "). Opening that one instead of " + Ver + ".",
                        "PoE2 Sell Check");
                    Installer.Launch(target, "", null);
                    return true;
                }
                Installer.StopRunning(target);
                string why;
                byte[] bytes;
                try {
                    bytes = File.ReadAllBytes(self);
                } catch (Exception) {
                    MessageBox.Show("Couldn't read this file. Unzip it first, then open it again.", "PoE2 Sell Check");
                    return true;
                }
                if (!Installer.Replace(bytes, target, 10, out why)) {
                    if (there > new Version(0, 0)) Installer.Launch(target, "", null); // the old version is untouched, so it keeps working
                    MessageBox.Show("Couldn't install version " + Ver + ": " + why + "." +
                            (had ? "\n\nYour old version is still there. Right-click the gold coin near the clock, choose Exit, then open this again."
                                 : ""),
                        "PoE2 Sell Check");
                    return true;
                }
                if (!Installer.Launch(target, had ? "--updated" : "", bytes)) {
                    bool back = Installer.Restore(target) && Installer.Launch(target, "", null);
                    MessageBox.Show("Version " + Ver + " didn't start." +
                            (back ? " Your old version is back." : " Your antivirus may have blocked it."),
                        "PoE2 Sell Check");
                    return true;
                }
                if (!had) Shortcut(target);
                return true;
            } finally {
                try {
                    one.ReleaseMutex();
                } catch (Exception) {}
            }
        }
    }
    static IEnumerable<string> Res(string name) {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)) using (
            var sr = new StreamReader(s, Encoding.UTF8)) {
            string l;
            while ((l = sr.ReadLine()) != null) yield return l;
        }
    }
    internal static void LoadIds() {
        foreach (var l in Res("stats.txt")) {
            int i = l.IndexOf('\t');
            if (i > 0) Brain.TradeIds[l.Substring(0, i)] = l.Substring(i + 1);
        }
        foreach (var l in Res("weapons.txt")) {
            var p = l.Split(new[] { '\t' });
            var v = p.Skip(1).Select(x => Item.Num(x)).ToArray();
            if (p[0][0] == '@') {
                int id = int.Parse(p[0].Substring(1));
                List<double[]> t;
                if (!Brain.Tiers.TryGetValue(id, out t)) Brain.Tiers[id] = t = new List<double[]>();
                t.Add(v);
            } else
                Brain.Weapons[p[0]] = v;
        }
        foreach (var l in Res("gear.txt")) {
            var p = l.Split(new[] { '\t' });
            if (p[0] == "S") {
                string k = p[1] + "/" + p[2];
                List<double[]> t;
                if (!Brain.Best.TryGetValue(k, out t)) Brain.Best[k] = t = new List<double[]>();
                t.Add(new[] { Item.Num(p[3]), Item.Num(p[4]) });
            } else
                Brain.DefCap[p[1]] = p.Skip(2)
                                         .Select(x => {
                                             var q = x.Split(new[] { ':' });
                                             return new[] { Item.Num(q[0]), Item.Num(q[1]) };
                                         })
                                         .ToList();
        }
        foreach (var l in Res("coins.txt")) {
            var p = l.Split(new[] { '\t' });
            if (p.Length == 4) Brain.Coins2[p[0] + p[1]] = new[] { Item.Num(p[2]), Item.Num(p[3]) };
        }
        foreach (var l in Res("bases.txt")) {
            var p = l.Split(new[] { '\t' });
            if (p.Length == 3) Brain.Bases[p[0]] = new KeyValuePair<int, string>(int.Parse(p[1]), p[2]);
        }
    }
    // Runs one of each kind of item through the pricing out of sight, so Windows has the code ready before your first check.
    public static void WarmLogic(PriceBook pb, string league) {
        foreach (var t in new
            [] {
                "Item Class: Boots\nRarity: Rare\nWarm Up\nRough Greaves\n--------\nArmour: 100\n--------\nItem Level: 82\n--------\n{ Prefix Modifier \"A\" (Tier: 1) }\n35% increased Movement Speed\n{ Prefix Modifier \"B\" (Tier: 1) }\n+120(110-129) to maximum Life\n{ Suffix Modifier \"C\" (Tier: 2) }\n+41(41-45)% to Fire Resistance",
                "Item Class: Bows\nRarity: Magic\nA Crude Bow of B\n--------\nPhysical Damage: 10-20\nAttacks per Second: 1.20\n--------\nItem Level: 82\n--------\n{ Prefix Modifier \"A\" (Tier: 1) }\n170% increased Physical Damage\nAdds 10 to 20 Physical Damage",
                "Item Class: Belts\nRarity: Unique\nHeadhunter\nHeavy Belt\n--------\nItem Level: 82\n--------\n{ Unique Modifier }\n+50(40-60) to maximum Life"
            })
            try {
                Brain.Check(Item.Parse(t), pb, league);
            } catch {}
        try {
            var r = new Result();
            var it = new Item();
            Sage.Apply(r,
                Sage.Parse(
                    "{\"xgb\":{\"predictions\":{\"xgb\":9}},\"knn\":{\"neighbors\":[{\"price_exalts\":8,\"price_simple\":\"8e\",\"mods\":[\"x\"]}]}}",
                    true),
                it, pb);
        } catch {}
    }
    // Says what kind of problem it was and where in this program, without file paths, item text or anything from the clipboard.
    public static string Trouble(Exception e) {
        string at = "";
        try {
            var f = new System.Diagnostics.StackTrace(e, false).GetFrames();
            if (f != null)
                foreach (var x in f) {
                    var m = x.GetMethod();
                    if (m != null && m.DeclaringType != null && m.DeclaringType.Namespace == "SellCheck") {
                        at = m.DeclaringType.Name + "." + m.Name;
                        break;
                    }
                }
        } catch {}
        return "Something went wrong, but the app is still running.\n\nIf it keeps happening, report it on the project's GitHub page with this:\n" +
            e.GetType().Name + (at == "" ? "" : " in " + at) + ", version " + Ver;
    }
    [STAThread]
    static int Main(string[] a) {
        // no text can keep a pattern busy for longer than this
        AppDomain.CurrentDomain.SetData("REGEX_DEFAULT_MATCH_TIMEOUT", TimeSpan.FromSeconds(2));
        // no pauses to tidy memory while you play
        try {
            System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency;
        } catch {}
        try {
            Native.SetProcessDPIAware();
        } catch {}
        bool shown = false;
        Application.ThreadException += (s, e) => {
            if (shown) return;
            shown = true;
            MessageBox.Show(Trouble(e.Exception), "PoE2 Sell Check");
            shown = false;
        };
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        LoadIds();
#if DEV_BUILD
        if (a.Length == 2 && a[0] == "--audit") {
            foreach (var l in File.ReadAllLines(a[1])) {
                var p = l.Split(new[] { '\t' });
                Console.WriteLine(Brain.Audit(p[0], p[1].Replace("|", "\n")));
            }
            return 0;
        }
        // --test <price folder> <item file>... : prints verdicts and saves pictures
        if (a.Length >= 3 && a[0] == "--test") {
            var pb = new PriceBook(a[1]);
            pb.Load("Conquerors of Wraeclast");
            using (var p = new Popup { Book = () => pb }) foreach (var f in a.Skip(2)) {
                if (Item.Parse(File.ReadAllText(f)) == null) {
                    Console.WriteLine("== " + f + " not an item");
                    continue;
                }
                var r = Brain.Check(Item.Parse(File.ReadAllText(f)), pb, "Conquerors of Wraeclast");
                Brain.Decide(r, Item.Parse(File.ReadAllText(f)), pb, 10);
                Console.WriteLine("== " + Path.GetFileName(f) + "\n" + r.Verdict + " | " + r.Price + " | " + r.Title + " | " + r.Sub);
                foreach (var l in r.Lines) Console.WriteLine("  " + l.Kind + " " + l.Text);
                Console.WriteLine("  " + Uri.UnescapeDataString(r.Url));
                p.ShowResult(r, new Point(100, 300), true);
                p.Shot(f + ".png");
            }
            return 0;
        }
#endif
        Directory.CreateDirectory(Dir);
        if (InstallAndRun()) return 0;
        bool first;
        using (var mx = new Mutex(true, "PoE2SellCheck", out first)) {
            if (!first) {
                MessageBox.Show("PoE2 Sell Check is already running. Look for the gold coin near the clock.", "PoE2 Sell Check");
                return 0;
            }
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PoE2SellCheck");
            Directory.CreateDirectory(dir);
            Installer.Tidy(Path.Combine(dir, "PoE2SellCheck.exe"));
            var m = new Main2(dir, a.Length > 0 && a[0] == "--updated" ? "Updated to version " + Ver + ". Your settings were kept." : "");
            Application.Run();
            GC.KeepAlive(m);
        }
        return 0;
    }
}
}

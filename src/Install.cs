using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace SellCheck {
// Copies this program into the user's own app folder and starts it from there. It never needs administrator rights and never downloads anything.
// The old version stays in place until the new one is fully written and checked, then they are swapped in one step.
static class Installer {
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool MoveFileEx(string from, string to, uint flags);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool QueryFullProcessImageName(IntPtr h, uint flags, StringBuilder s, ref uint n);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll")]
    static extern bool CloseHandle(IntPtr h);
    static string Hash(Stream s) { using (var h = SHA256.Create()) return Convert.ToBase64String(h.ComputeHash(s)); }
    static string Hash(byte[] b) { using (var h = SHA256.Create()) return Convert.ToBase64String(h.ComputeHash(b)); }
    // The version of an installed copy, or 0.0 if the file isn't this program at all.
    public static Version VersionOf(string f) {
        try {
            var n = AssemblyName.GetAssemblyName(f);
            return n.Name == "PoE2SellCheck" ? n.Version : new Version(0, 0);
        } catch (Exception) {
            return new Version(0, 0);
        }
    }

    // The file a running process was started from, or "" when Windows won't say.
    public static string PathOf(int pid) {
        // only asks for basic information
        IntPtr h = OpenProcess(0x1000, false, pid);
        if (h == IntPtr.Zero) return "";
        try {
            var s = new StringBuilder(2048);
            uint n = (uint)s.Capacity;
            return QueryFullProcessImageName(h, 0, s, ref n) ? s.ToString() : "";
        } finally {
            CloseHandle(h);
        }
    }
    public static bool Same(string a, string b) {
        try {
            return a != "" && b != "" && string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
        } catch (Exception) {
            return false;
        }
    }
    // Asks the installed copy to close. It's only ended by force if it doesn't, and only when it really was started from the installed file. Another program that happens to share the name is left alone.
    public static void StopRunning(string target) {
        try {
            using (var q = EventWaitHandle.OpenExisting("PoE2SellCheck.Quit")) q.Set();
        } catch (Exception) {}
        int me;
        using (var p = Process.GetCurrentProcess()) me = p.Id;
        foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(target))) using (p) {
                try {
                    if (p.Id == me || !Same(PathOf(p.Id), target)) continue;
                    if (!p.WaitForExit(2500) && Same(PathOf(p.Id), target)) {
                        p.Kill();
                        p.WaitForExit(3000);
                    }
                } catch (Exception) {}
            }
    }

    // Puts the new program in place of the old one. If anything goes wrong the old one is still there, unchanged.
    public static bool Replace(byte[] program, string target, int tries, out string why) {
        why = "";
        string dir = Path.GetDirectoryName(target),
               part = Path.Combine(dir, Path.GetFileNameWithoutExtension(target) + "." + Guid.NewGuid().ToString("N") + ".new"),
               want = Hash(program);
        try {
            Directory.CreateDirectory(dir);
            // on the disk, not just in memory
            using (var s = new FileStream(part, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                s.Write(program, 0, program.Length);
                s.Flush(true);
            }
            using (var s = new FileStream(part, FileMode.Open, FileAccess.Read, FileShare.Read)) if (Hash(s) != want) {
                why = "the copy didn't match";
                return false;
            }
            if (File.Exists(target) && VersionOf(target) > new Version(0, 0)) try {
                    File.Copy(target, target + ".old", true);
                } catch (Exception) {}
            // replace in one step, and wait until it's written
            for (int i = 0; i < tries; i++) {
                if (MoveFileEx(part, target, 1 | 8)) return true;
                int e = Marshal.GetLastWin32Error();
                why = e == 5 || e == 32 ? "the old version is still in use" : "Windows error " + e;
                Thread.Sleep(300);
            }
            return false;
        } catch (Exception x) {
            why = x is UnauthorizedAccessException ? "Windows didn't allow it"
                : x is IOException                 ? "the disk may be full or busy"
                                                   : x.GetType().Name;
            return false;
        } finally {
            try {
                File.Delete(part);
            } catch (Exception) {}
        }
    }
    // Starts the installed copy, but only if it's exactly the file that was just written. It can't be changed between the check and the start.
    public static bool Launch(string target, string args, byte[] program) {
        try {
            using (var hold = new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.Read)) {
                if (program != null && Hash(hold) != Hash(program)) return false;
                using (Process.Start(new ProcessStartInfo(
                    target, args) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(target) })) return true;
            }
        } catch (Exception) {
            return false;
        }
    }
    public static void Shortcut(string lnk, string exe) {
        var t = Type.GetTypeFromProgID("WScript.Shell");
        var sh = Activator.CreateInstance(t);
        var s = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
        s.GetType().InvokeMember("TargetPath", BindingFlags.SetProperty, null, s, new object[] { exe });
        s.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, s, null);
    }
    // Goes back to the version from before the last update.
    public static bool Restore(string target) {
        string old = target + ".old";
        return VersionOf(old) > new Version(0, 0) && MoveFileEx(old, target, 1 | 8);
    }
    // Leftovers from an update that was cut off, and the spare copy once this version is running.
    public static void Tidy(string target) {
        try {
            foreach (var f in Directory.GetFiles(Path.GetDirectoryName(target), Path.GetFileNameWithoutExtension(target) + ".*.new")) try {
                    if (File.GetLastWriteTime(f) < DateTime.Now.AddMinutes(-2)) File.Delete(f);
                } catch (Exception) {}
        } catch (Exception) {}
        // ".new" is the name versions before 2.0.1 used
        try {
            File.Delete(target + ".old");
            File.Delete(target + ".new");
        } catch (Exception) {}
    }
}
// "Start with Windows" is a shortcut in this user's own Startup folder. The file being there is the setting, so nothing else
// has to be kept in step, and deleting the shortcut by hand unticks the box. The installed program keeps its path across updates.
static class Startup {
    public static string Folder = Environment.GetFolderPath(Environment.SpecialFolder.Startup); // the tests point this somewhere else
    static string Link {
        get { return Folder == "" ? "" : Path.Combine(Folder, "PoE2 Sell Check.lnk"); }
    }
    public static bool On {
        get { return File.Exists(Link); }
    }
    // False if it couldn't be done. Writing it again repairs a shortcut that points somewhere old.
    public static bool Set(bool on, string exe) {
        try {
            if (!on)
                File.Delete(Link);
            else
                Installer.Shortcut(Link, exe);
            return On == on;
        } catch (Exception) {
            return false;
        }
    }
}
}

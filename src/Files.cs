using System;
using System.IO;

namespace SellCheck {
static class Files {
    // Reads a small text file. A missing, locked or oversized file gives no lines instead of an error.
    public static string[] Lines(string f, long max) {
        try {
            var i = new FileInfo(f);
            return i.Exists && i.Length <= max ? File.ReadAllLines(f) : new string[0];
        } catch (Exception) {
            return new string[0];
        }
    }
    // Writes a whole new file next to the old one, then swaps them in one step, so an interrupted save never leaves half a file.
    public static bool Save(string f, Action<string> write) {
        string tmp = f + ".new";
        try {
            write(tmp);
            if (File.Exists(f))
                File.Replace(tmp, f, null);
            else
                File.Move(tmp, f);
            return true;
        } catch (Exception) {
            try {
                File.Delete(tmp);
            } catch {}
            return false;
        }
    }
}
}
